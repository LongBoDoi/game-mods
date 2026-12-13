using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace RelayNet
{
    /// <summary>
    /// The PredictActions setting: on an online client, your own pick-ups, put-downs and throws
    /// show at once instead of one round trip later.
    ///
    /// The host runs the kitchen. A client's pick-up is a ChefEventMessage (PickUp) to the host,
    /// and the item only moves when the host's answer comes back and calls
    /// ClientPlayerAttachmentCarrier.CarryItem; a put-down (Place) waits the same way for
    /// TakeItem. This class never changes that: no game state is touched, and the host still
    /// decides everything. When the request goes out, it hides the item's meshes where they are
    /// and draws a copy of them (meshes and materials only, no colliders or scripts) where the
    /// item is about to be, already in the look it will have there (an item's carried meshes in
    /// the hand, a choppable item's counter mesh on a counter) and turned the way the host will
    /// turn it. As soon as the host's answer moves the real item, the copy goes and the real
    /// meshes show again, in the same frame and before the game's own code runs. The chef's
    /// holding pose and the pick-up / put-down sound follow the guess too, and the sound is not
    /// played again when the host agrees, so a right guess shows no second action. If the host
    /// says no (the other player took it first, the counter refused it), no answer comes, and
    /// after about two round trips (plus a margin) the copy goes, the item shows where it really
    /// is, and a refused pick-up can be pressed again at once. When the host swaps the item for
    /// a new object before handing it over (the last chop on a chopping board), the guess follows
    /// the new object on that station and still counts as right. Only real refusals count as
    /// "undone" and get a log line with the reason.
    ///
    /// Only what can be known in advance is predicted: an item lying loose or on a counter, or
    /// the top plate of a clean plate stack, carried to the hand; what a crate or dispenser
    /// hands out (drawn from its prefab); an item put on an empty counter that accepts it, a
    /// plate put down under food lying on a counter, and food going into a plate, pan, pot or
    /// mixer (on a counter or loose), where the host destroys the carried item. A throw plays the
    /// chef's swing and whoosh at release; the item itself still leaves the hand on the host's
    /// answer. Bins, sinks, pouring a pan and catches keep the normal path. Only the client needs
    /// it; on the host (no delay) and offline it does nothing.
    /// </summary>
    internal static class Prediction
    {
        private const float MinWait = 0.3f, MaxWait = 1.2f, DefaultWait = 0.6f, Margin = 0.25f;   // margin: the host's frame and send timing on top of the measured round trip
        private const float ThrowWindow = 3f;   // how long a throw shown early still stands in for the host's own throw effects

        private sealed class Guess
        {
            internal ClientPlayerAttachmentCarrier Carrier;
            internal GameObject Item;       // null for a crate guess: the host has not made the item yet
            internal GameObject Prefab;     // pick-up from a crate or dispenser: what it hands out
            internal bool PickUp;           // else a put-down
            internal bool AnyPlate;         // pick-up from a clean plate stack: any plate the host hands over is right
            internal bool Into;             // put-down into a plate, pan, pot or mixer: the host destroys the item
            internal bool Turned;           // put-down: the copy faces Turn, as the host turns the item on the counter
            internal Quaternion Turn;
            internal ClientAttachStation Source;   // pick-up: the station the item lay on, if any
            internal Transform Spot;        // where the copy is drawn
            internal GameObject Copy;
            internal readonly List<Renderer> Hidden = new List<Renderer>();
            internal float Deadline, Wait;
        }

        private sealed class Throw
        {
            internal ClientPlayerControlsImpl_Default Controls;
            internal GameObject Item;
            internal float Until;
        }

        private static readonly List<Guess> guesses = new List<Guess>();
        private static readonly List<Throw> throws = new List<Throw>();
        private static Func<bool> isInSession, isHost;
        private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private static readonly List<Renderer> renderers = new List<Renderer>();
        private static readonly Dictionary<Renderer, bool> shown = new Dictionary<Renderer, bool>();
        private static readonly FieldInfo HandsField = AccessTools.Field(typeof(ClientPlayerAttachmentCarrier), "m_attachmentCarrier");
        private static readonly FieldInfo HeldState = AccessTools.Field(typeof(MeshVisibilityBase<HeldItemMeshVisibility.VisState>), "m_state");
        private static readonly FieldInfo HeldStates = AccessTools.Field(typeof(MeshVisibilityBase<HeldItemMeshVisibility.VisState>), "m_stateValues");
        private static readonly FieldInfo IngredientState = AccessTools.Field(typeof(MeshVisibilityBase<IngredientMeshVisibility.VisState>), "m_state");
        private static readonly FieldInfo IngredientStates = AccessTools.Field(typeof(MeshVisibilityBase<IngredientMeshVisibility.VisState>), "m_stateValues");
        private static readonly FieldInfo ProgressField = AccessTools.Field(typeof(ClientWorkableItem), "m_progress");
        private static readonly FieldInfo PickupStampField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_lastPickupTimestamp");
        private static readonly FieldInfo SwingField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_throwTriggerCallback");

        internal static int Predicted, Confirmed, Undone;

        // The chef whose guess the host's answer just confirmed, and the frame: its sound already played.
        private static GameObject quietChef;
        private static int quietFrame = -1;

        // The last guess undone by its deadline, and the slowest answer that still came after one
        // (seconds): Wait() covers it, so a host that stalls now and then stops undoing right guesses.
        private static Guess timedOut;
        private static float slowAnswer;

        internal static void Patch(Harmony harmony)
        {
            // Everything this reads is checked before anything is patched: a game build without
            // one of them leaves PredictActions off as a whole instead of half working.
            Need(HandsField, "ClientPlayerAttachmentCarrier.m_attachmentCarrier");
            Need(HeldState, "MeshVisibilityBase.m_state");
            Need(HeldStates, "MeshVisibilityBase.m_stateValues");
            Need(IngredientState, "MeshVisibilityBase.m_state");
            Need(IngredientStates, "MeshVisibilityBase.m_stateValues");
            Need(ProgressField, "ClientWorkableItem.m_progress");
            Need(PickupStampField, "ClientPlayerControlsImpl_Default.m_lastPickupTimestamp");
            Need(SwingField, "ClientPlayerControlsImpl_Default.m_throwTriggerCallback");
            Type status = AccessTools.TypeByName("ConnectionStatus");
            Type messenger = AccessTools.TypeByName("ClientMessenger");
            Type eventType = typeof(ChefEventMessage.ChefEventType);
            Type carrier = typeof(ClientPlayerAttachmentCarrier);
            MethodInfo pickUp = AccessTools.Method(messenger, "ChefEventMessage", new[] { eventType, typeof(GameObject), typeof(GameObject) });
            MethodInfo place = AccessTools.Method(messenger, "ChefEventMessage", new[] { eventType, typeof(GameObject), typeof(MonoBehaviour) });
            MethodInfo carry = AccessTools.Method(carrier, "CarryItem", new[] { typeof(GameObject) });
            MethodInfo take = AccessTools.Method(carrier, "TakeItem", new[] { typeof(PlayerAttachTarget) });
            MethodInfo holding = AccessTools.Method(typeof(PlayerAnimationDecisions), "IsHoldingSomething");
            MethodInfo carrySound = AccessTools.Method(typeof(ClientPlayerControlsImpl_Default), "OnCarriedItemChanged");
            MethodInfo doThrow = AccessTools.Method(typeof(ClientPlayerControlsImpl_Default), "DoThrow", new[] { typeof(GameObject) });
            Need(pickUp, "ClientMessenger.ChefEventMessage(GameObject)");
            Need(place, "ClientMessenger.ChefEventMessage(MonoBehaviour)");
            Need(carry, "ClientPlayerAttachmentCarrier.CarryItem");
            Need(take, "ClientPlayerAttachmentCarrier.TakeItem");
            Need(holding, "PlayerAnimationDecisions.IsHoldingSomething");
            Need(carrySound, "ClientPlayerControlsImpl_Default.OnCarriedItemChanged");
            Need(doThrow, "ClientPlayerControlsImpl_Default.DoThrow");

            isInSession = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.Method(status, "IsInSession"));
            isHost = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.Method(status, "IsHost"));

            harmony.Patch(pickUp, prefix: new HarmonyMethod(typeof(Prediction), "BeforePickUp"));
            harmony.Patch(place, prefix: new HarmonyMethod(typeof(Prediction), "BeforePlace"));
            harmony.Patch(carry, prefix: new HarmonyMethod(typeof(Prediction), "BeforeCarryItem"));
            harmony.Patch(take, prefix: new HarmonyMethod(typeof(Prediction), "BeforeTakeItem"));
            // The rest of the action, shown with the guess: the chef's arms and the sound.
            harmony.Patch(holding, postfix: new HarmonyMethod(typeof(Prediction), "AfterIsHolding"));
            harmony.Patch(carrySound, prefix: new HarmonyMethod(typeof(Prediction), "BeforeCarrySound"));
            harmony.Patch(doThrow, prefix: new HarmonyMethod(typeof(Prediction), "BeforeDoThrow"));
            ready = true;
        }

        private static void Need(MemberInfo member, string name)
        {
            if (member == null) throw new MissingMemberException(name);
        }

        /// <summary>False when the game code differs from what this was written against.</summary>
        private static bool ready;

        private static bool Active
        {
            get { return ready && Plugin.PredictActions.Value && isInSession() && !isHost(); }
        }

        // ---- requests going out ----------------------------------------------------------------

        private static void BeforePickUp(ChefEventMessage.ChefEventType _type, GameObject _chef, GameObject _object)
        {
            if (_type == ChefEventMessage.ChefEventType.Throw) { BeforeThrow(_chef, _object); return; }
            if (_type != ChefEventMessage.ChefEventType.PickUp || _chef == null || _object == null) return;
            try
            {
                if (!Active) return;
                ClientPlayerAttachmentCarrier carrier = _chef.GetComponent<ClientPlayerAttachmentCarrier>();
                PlayerAttachmentCarrier hands = carrier != null ? HandsField.GetValue(carrier) as PlayerAttachmentCarrier : null;
                if (carrier == null || hands == null || carrier.InspectCarriedItem() != null) return;

                // The item the host will hand over, when it can be known now.
                IClientHandlePickup handler = PlayerControlsHelper.GetControllingPickupHandler_Client(_object);
                Guess g = new Guess { Carrier = carrier, PickUp = true };
                if (handler is ClientCarryableItem)
                {
                    g.Item = ((ClientCarryableItem)handler).gameObject;
                    g.Source = StationHolding(g.Item);
                }
                else if (handler is ClientAttachStation)
                {
                    g.Source = (ClientAttachStation)handler;
                    g.Item = g.Source.InspectItem();
                    // A plate stack on a counter: the station hands the request to the stack, as on the host.
                    ClientCleanPlateStack stack = g.Item != null ? g.Item.GetComponent(typeof(IClientHandlePickup)) as ClientCleanPlateStack : null;
                    if (stack != null) handler = stack;
                }

                if (handler is ClientCleanPlateStack)
                {
                    // The host hands over its top plate (ServerCleanPlateStack.HandlePickup). Only
                    // that plate's meshes hide; the others are separate objects and stay. No
                    // Source: the stack is not the plate's station, and Replaced() would then take
                    // any CarryItem for a yes.
                    ClientStack plates = ((Component)handler).GetComponent<ClientStack>();
                    g.Item = plates != null ? plates.InspectTopOfStack() : null;
                    g.Source = null;
                    g.AnyPlate = true;
                    if (g.Item == null || Pending(g.Item)) return;
                }
                else if (handler is ClientPickupItemSpawner)
                {
                    // A crate or dispenser: the host spawns this prefab into the hand. The copy is
                    // drawn from the prefab itself; a container's look depends on its contents at
                    // run time, so those keep the normal path.
                    g.Prefab = ((ClientPickupItemSpawner)handler).GetItemPrefab();
                    // A prefab carries only the shared components (the Client* ones are added at
                    // spawn), so a container shows as IngredientContainer here, and the hand used
                    // is the default one; a backpack (worn on the back) is left out.
                    if (g.Prefab == null || g.Prefab.GetComponent<IngredientContainer>() != null || g.Prefab.GetComponent<Backpack>() != null) return;
                }
                else if (g.Item == null || Pending(g.Item) || !HandsOverItself(g.Item)) return;

                GameObject shape = g.Item != null ? g.Item : g.Prefab;
                IHandleAttachTarget target = shape.GetComponent(typeof(IHandleAttachTarget)) as IHandleAttachTarget;
                g.Spot = hands.GetAttachPoint(target != null ? target.PlayerAttachTarget : PlayerAttachTarget.Default);
                if (g.Spot == null) return;
                Begin(g, shape);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("PredictActions (nhặt): " + error.Message);
            }
        }

        private static void BeforePlace(ChefEventMessage.ChefEventType _type, GameObject _chef, MonoBehaviour _object)
        {
            if (_type != ChefEventMessage.ChefEventType.Place || _chef == null || _object == null) return;
            try
            {
                if (!Active) return;
                ClientPlayerAttachmentCarrier carrier = _chef.GetComponent<ClientPlayerAttachmentCarrier>();
                if (carrier == null) return;
                GameObject item = carrier.InspectCarriedItem();
                if (item == null || Pending(item)) return;

                Vector3 forward = _chef.transform.forward;
                Vector2 direction = new Vector2(forward.x, forward.z).normalized;
                PlacementContext context = new PlacementContext(PlacementContext.Source.Player);
                // ServerAttachStation.GetRotationOnSurface: the item faces the way the chef faces.
                Guess g = new Guess { Carrier = carrier, Item = item, Turned = true,
                    Turn = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y), Vector3.up) };
                ClientAttachStation station = _object as ClientAttachStation;
                if (station != null)
                {
                    // The same question the host asks (AttachStation.CalculatePlacementType); on a
                    // client it can only answer OntoEmpty, UnderOccupant, OntoOccupant or both.
                    if (!station.CanHandlePlacement(carrier, direction, context)) return;
                    GameObject occupant = station.InspectItem();
                    Component handler = occupant != null ? occupant.GetComponent(typeof(IClientHandlePlacement)) : null;
                    if (occupant == null || handler == null)
                        g.Spot = station.GetAttachPoint(item);   // an empty counter, or a plate put down under food lying there
                    else if (GoesInto(item, handler))
                    {
                        g.Spot = occupant.transform;
                        g.Into = true;
                    }
                }
                else if (_object.GetType() == typeof(ClientPlacementContainer) && GoesInto(item, _object)
                    && ((ClientPlacementContainer)_object).CanHandlePlacement(carrier, direction, context))
                {
                    g.Spot = _object.transform;   // a plate or pan standing loose
                    g.Into = true;
                }
                if (g.Spot == null) return;
                Begin(g, item);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("PredictActions (đặt): " + error.Message);
            }
        }

        /// <summary>
        /// Food going into the plate, pan, pot or mixer <paramref name="handler"/> belongs to, the
        /// way the host's ServerPlacementContainer does it: the carried item's
        /// IngredientToContainerBehaviour / ItemToContainerBehaviour moves its order into the
        /// container and destroys it, and the chef's hands empty (TakeItem). A carried container
        /// (pouring a pan, a plate onto food) stays in the hand and never gets a TakeItem, and a
        /// tray or preparation container decides differently, so those are left out.
        /// </summary>
        private static bool GoesInto(GameObject item, Component handler)
        {
            if (handler == null || handler.GetType() != typeof(ClientPlacementContainer)) return false;
            if (item.GetComponent(typeof(IClientHandlePlacement)) != null || item.GetComponent(typeof(IIngredientContents)) != null) return false;
            Component transfer = item.GetComponent(typeof(IContainerTransferBehaviour));
            return transfer is IngredientToContainerBehaviour || transfer is ItemToContainerBehaviour;
        }

        /// <summary>
        /// A throw: the chef's swing and the whoosh play at release, as DoThrow does when the
        /// host's EndThrow comes back; BeforeDoThrow then skips those two. The item stays in the
        /// hand until the host's TakeItem, since a flying copy would run a round trip ahead of the
        /// real one. Not shown when the held item is inside a wall or counter: the host refuses
        /// those throws (ServerPlayerControlsImpl_Default.ReceiveThrowEvent).
        /// </summary>
        private static void BeforeThrow(GameObject _chef, GameObject _object)
        {
            if (_chef == null || _object == null) return;
            try
            {
                if (!Active) return;
                ClientPlayerControlsImpl_Default controls = _chef.GetComponent<ClientPlayerControlsImpl_Default>();
                PlayerControls player = _chef.GetComponent<PlayerControls>();
                ClientPlayerAttachmentCarrier carrier = _chef.GetComponent<ClientPlayerAttachmentCarrier>();
                if (controls == null || player == null || carrier == null || carrier.InspectCarriedItem() != _object) return;
                if (PlayerControlsHelper.IsHeldItemInsideStaticCollision(player)) return;
                VoidGeneric<GameObject> swing = SwingField.GetValue(controls) as VoidGeneric<GameObject>;
                if (swing == null) return;
                for (int i = throws.Count - 1; i >= 0; i--)
                    if (throws[i].Controls == controls) throws.RemoveAt(i);
                throws.Add(new Throw { Controls = controls, Item = _object, Until = Time.realtimeSinceStartup + ThrowWindow });
                swing(_object);
                GameUtils.TriggerAudio(GameOneShotAudioTag.Throw, controls.gameObject.layer);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("PredictActions (ném): " + error.Message);
            }
        }

        // ---- the host's answers ----------------------------------------------------------------

        /// <summary>The host gave an item to a chef: any guess about that item or that chef is over.</summary>
        private static void BeforeCarryItem(ClientPlayerAttachmentCarrier __instance, GameObject _object)
        {
            if (guesses.Count == 0 && timedOut == null) return;
            try
            {
                Late(__instance, _object);
                for (int i = guesses.Count - 1; i >= 0; i--)
                {
                    Guess g = guesses[i];
                    if (g.Item != _object && g.Carrier != __instance) continue;
                    if (g.AnyPlate && g.Carrier != __instance)
                    {
                        // Another chef got the guessed top plate; the host hands this chef the
                        // next one (ServerCleanPlateStack.HandlePickup), so the guess stands and
                        // only lets go of that plate. Its own CarryItem or the deadline ends it.
                        ShowAgain(g);
                        g.Item = null;
                        continue;
                    }
                    bool right = g.PickUp && g.Carrier == __instance && Matches(g, _object);
                    End(i, right, right ? null : g.Carrier == __instance ? "chủ phòng đưa vật khác: " + Name(_object) : "người khác lấy mất");
                    if (right) Quiet(__instance);
                }
            }
            catch (Exception) { }
        }

        /// <summary>The host took the item out of a chef's hands: a put-down from that chef is over.</summary>
        private static void BeforeTakeItem(ClientPlayerAttachmentCarrier __instance)
        {
            if (guesses.Count == 0 && timedOut == null) return;
            try
            {
                Late(__instance, null);
                for (int i = guesses.Count - 1; i >= 0; i--)
                {
                    Guess g = guesses[i];
                    if (g.Carrier != __instance) continue;
                    End(i, !g.PickUp, g.PickUp ? "chủ phòng lấy đồ khỏi tay" : null);
                    if (!g.PickUp) Quiet(__instance);
                }
            }
            catch (Exception) { }
        }

        /// <summary>The item the host handed over is the one the pick-up guess showed.</summary>
        private static bool Matches(Guess g, GameObject item)
        {
            if (item == null) return false;
            // A crate's new item: the client spawns it from the same prefab ("Tomato" or "Tomato(Clone)").
            if (g.Prefab != null) return item.name.StartsWith(g.Prefab.name, StringComparison.Ordinal);
            if (g.AnyPlate) return item == g.Item || item.GetComponent<ClientPlate>() != null;
            // Replaced: the host swapped the item for a new one before handing it over (the last
            // chop turns Blackberry into a new ChoppedBlackberry object). A plate stack: the host's
            // top plate can be one the client has not spawned yet; it looks the same.
            return item == g.Item || Replaced(g);
        }

        /// <summary>The host's answer to a guess its deadline already undid: the host was slow, not
        /// saying no. Logged, and later guesses wait that long. <paramref name="item"/>: the item
        /// handed over, null for the host taking one.</summary>
        private static void Late(ClientPlayerAttachmentCarrier carrier, GameObject item)
        {
            Guess g = timedOut;
            if (g == null || g.Carrier != carrier) return;
            timedOut = null;
            float took = Time.realtimeSinceStartup - (g.Deadline - g.Wait);
            bool answer = g.PickUp ? Matches(g, item) : item == null;
            if (!answer || took > 3f) return;
            slowAnswer = Mathf.Max(slowAnswer, took);
            Plugin.Log.LogInfo("PredictActions: chủ phòng trả lời muộn sau " + Mathf.RoundToInt(took * 1000f) + " ms (đã chờ "
                + Mathf.RoundToInt(g.Wait * 1000f) + " ms), lần sau chờ lâu hơn.");
        }

        private static void Quiet(ClientPlayerAttachmentCarrier carrier)
        {
            quietChef = carrier.gameObject;
            quietFrame = Time.frameCount;
        }

        /// <summary>The chef's arms (and the knife etc. hiding) follow the guess, not only the host.</summary>
        private static void AfterIsHolding(ClientPlayerAttachmentCarrier ___m_carrier, ref bool __result)
        {
            if (guesses.Count == 0 || ___m_carrier == null) return;
            foreach (Guess g in guesses)
                if (g.Carrier == ___m_carrier) { __result = g.PickUp; return; }
        }

        /// <summary>The pick-up / put-down sound played with the guess: not again on the host's yes.</summary>
        private static bool BeforeCarrySound(GameObject ___m_controlObject)
        {
            return !(quietFrame == Time.frameCount && ___m_controlObject != null && ___m_controlObject == quietChef);
        }

        /// <summary>
        /// The host's EndThrow for a throw already shown at release: the swing and the whoosh are
        /// not played a second time, only the game's throw count for the achievement is kept. A
        /// throw the host never confirmed stops standing in after <see cref="ThrowWindow"/>, so a
        /// later throw the client did not show still plays in full.
        /// </summary>
        private static bool BeforeDoThrow(ClientPlayerControlsImpl_Default __instance, GameObject _throwable)
        {
            if (throws.Count == 0) return true;
            try
            {
                float now = Time.realtimeSinceStartup;
                for (int i = throws.Count - 1; i >= 0; i--)
                {
                    Throw t = throws[i];
                    if (t.Controls == null || now > t.Until) { throws.RemoveAt(i); continue; }
                    if (t.Controls != __instance || t.Item == null || t.Item != _throwable) continue;
                    throws.RemoveAt(i);
                    OvercookedAchievementManager achievements = GameUtils.RequestManager<OvercookedAchievementManager>();
                    PlayerIDProvider player = __instance.GetComponent<PlayerIDProvider>();
                    if (achievements != null && player != null)
                        achievements.IncStat(3, 1f, PlayerInputLookup.GetPadForPlayer(player.GetID()));
                    return false;
                }
            }
            catch (Exception) { }
            return true;
        }

        /// <summary>Each frame: guesses the host never answered, or whose objects are gone.</summary>
        internal static void Tick()
        {
            if (guesses.Count == 0) return;
            bool active = Active;
            float now = Time.realtimeSinceStartup;
            for (int i = guesses.Count - 1; i >= 0; i--)
            {
                Guess g = guesses[i];
                // Session over, chef or copy gone with the scene: nothing was refused, not counted.
                if (!active || g.Carrier == null || g.Copy == null || g.Spot == null)
                    End(i, false, null);
                else if (g.Prefab != null)
                {
                    // A crate: there is no item yet, only the host's answer or the deadline.
                    if (now >= g.Deadline)
                    {
                        timedOut = g;
                        End(i, false, "chủ phòng không trả lời sau " + Mathf.RoundToInt(g.Wait * 1000f) + " ms");
                    }
                }
                else if (g.Item == null && !g.PickUp)
                {
                    // Into a plate or pan: the host destroys the item a moment before it empties
                    // the hands, and the two can land in different frames. The copy stays until
                    // the TakeItem; by the deadline the destroyed item is the host's yes anyway.
                    if (!g.Into) End(i, false, "vật trong tay biến mất");
                    else if (now >= g.Deadline) End(i, true, null);
                }
                else if (g.Item == null && !g.AnyPlate && !Follow(g))
                {
                    // The item was destroyed and nothing replaced it yet: wait for the host's
                    // answer or the deadline, the copy stays in the hand meanwhile.
                    if (now >= g.Deadline)
                    {
                        timedOut = g;
                        End(i, false, "vật bị xoá, chủ phòng không trả lời sau " + Mathf.RoundToInt(g.Wait * 1000f) + " ms");
                    }
                }
                else if (now >= g.Deadline)
                {
                    timedOut = g;
                    End(i, false, "chủ phòng không trả lời sau " + Mathf.RoundToInt(g.Wait * 1000f) + " ms");
                }
            }
        }

        internal static void Clear()
        {
            for (int i = guesses.Count - 1; i >= 0; i--) End(i, false, null);
            throws.Clear();
        }

        // ---- the stand-in ----------------------------------------------------------------------

        private static bool Pending(GameObject item)
        {
            foreach (Guess g in guesses) if (g.Item == item) return true;
            return false;
        }

        /// <summary>Starts a guess whose copy is drawn from <paramref name="shape"/>: the item, or a crate's prefab.</summary>
        private static void Begin(Guess g, GameObject shape)
        {
            // One guess per chef: a new request replaces an unanswered one.
            for (int i = guesses.Count - 1; i >= 0; i--)
                if (guesses[i].Carrier == g.Carrier) End(i, false, "bấm thao tác mới trước khi chủ phòng trả lời");

            if (!Show(g, shape, g.Prefab == null)) return;
            g.Wait = Wait();
            g.Deadline = Time.realtimeSinceStartup + g.Wait;
            guesses.Add(g);
            Predicted++;
            GameUtils.TriggerAudio(g.PickUp ? GameOneShotAudioTag.Pickup : GameOneShotAudioTag.PutDown, g.Carrier.gameObject.layer);
        }

        /// <summary>
        /// A pick-up whose item the host destroyed and put a new one in its place (the last chop
        /// on a chopping board: Blackberry becomes a new ChoppedBlackberry object). The host hands
        /// over the new one, so the guess moves to it: its meshes hide on the station and the copy
        /// in the hand is redrawn from it. False when there is nothing to follow (yet).
        /// </summary>
        private static bool Follow(Guess g)
        {
            if (!g.PickUp || g.Source == null) return false;
            GameObject next = g.Source.InspectItem();
            if (next == null || Pending(next) || !HandsOverItself(next)) return false;
            if (g.Copy != null) UnityEngine.Object.Destroy(g.Copy);
            g.Copy = null;
            g.Hidden.Clear();   // the old item's meshes went with it
            g.Item = next;
            return Show(g, next, true);   // on false the copy is gone and Tick ends the guess next frame
        }

        /// <summary>The guessed item is no longer the one on the station it was picked from.</summary>
        private static bool Replaced(Guess g)
        {
            return g.Item == null || (g.Source != null && g.Source.InspectItem() != g.Item);
        }

        /// <summary>The station an item sits on, when it lies on one.</summary>
        private static ClientAttachStation StationHolding(GameObject item)
        {
            Transform parent = item.transform.parent;
            ClientAttachStation station = parent != null ? parent.GetComponentInParent<ClientAttachStation>() : null;
            return station != null && station.InspectItem() == item ? station : null;
        }

        /// <summary>
        /// Draws a copy of <paramref name="item"/>'s meshes at the guess's spot, in the look the
        /// item will have there, and with <paramref name="hide"/> hides the meshes showing now.
        /// Without it (a crate's prefab, which is an asset) nothing on the item is touched: a
        /// disabled renderer there would stay disabled in every later spawn.
        /// </summary>
        private static bool Show(Guess g, GameObject item, bool hide)
        {
            Transform spot = g.Spot;
            Transform source = item.transform;
            renderers.Clear();
            item.GetComponentsInChildren(true, renderers);
            foreach (Renderer r in renderers)
                if (r is SkinnedMeshRenderer && r.enabled && Showing(r.transform, source)) { renderers.Clear(); return false; }   // animated meshes: no faithful copy
            shown.Clear();
            Destination(item, g.PickUp || g.Into, !hide, renderers, shown);

            GameObject copy = new GameObject("RelayNet prediction");
            Transform root = copy.transform;
            root.SetParent(spot, false);
            root.localPosition = Vector3.zero;
            if (g.Turned) root.rotation = g.Turn;
            else root.localRotation = Quaternion.identity;
            root.localScale = Divide(source.lossyScale, spot.lossyScale);

            g.Copy = copy;
            foreach (Renderer r in renderers)
            {
                MeshRenderer mesh = r as MeshRenderer;
                if (mesh == null || !Showing(mesh.transform, source)) continue;
                MeshFilter filter = mesh.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;

                bool show;
                if (!shown.TryGetValue(mesh, out show)) show = mesh.enabled;
                if (show)
                {
                    GameObject part = new GameObject(mesh.name);
                    part.layer = mesh.gameObject.layer;
                    Transform t = part.transform;
                    t.SetParent(root, false);
                    // The part's place relative to the item, rebuilt under the copy's root.
                    t.localPosition = source.InverseTransformPoint(mesh.transform.position);
                    t.localRotation = Quaternion.Inverse(source.rotation) * mesh.transform.rotation;
                    t.localScale = Divide(mesh.transform.lossyScale, source.lossyScale);
                    part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    MeshRenderer drawn = part.AddComponent<MeshRenderer>();
                    drawn.sharedMaterials = mesh.sharedMaterials;
                    drawn.shadowCastingMode = mesh.shadowCastingMode;
                    drawn.receiveShadows = mesh.receiveShadows;
                    drawn.lightProbeUsage = mesh.lightProbeUsage;
                    drawn.reflectionProbeUsage = mesh.reflectionProbeUsage;
                    drawn.sortingLayerID = mesh.sortingLayerID;
                    drawn.sortingOrder = mesh.sortingOrder;
                    mesh.GetPropertyBlock(block);
                    drawn.SetPropertyBlock(block);
                }
                if (hide && mesh.enabled)
                {
                    mesh.enabled = false;
                    g.Hidden.Add(mesh);
                }
            }
            renderers.Clear();
            shown.Clear();

            if (root.childCount == 0)
            {
                foreach (Renderer r in g.Hidden) r.enabled = true;
                g.Hidden.Clear();
                UnityEngine.Object.Destroy(copy);
                g.Copy = null;
                return false;
            }
            return true;
        }

        /// <summary>The object and its parents up to the item are switched on (a prefab asset
        /// has no scene, so activeInHierarchy can't tell).</summary>
        private static bool Showing(Transform t, Transform item)
        {
            for (; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == item) return true;
            }
            return true;
        }

        /// <summary>
        /// The game switches some of an item's meshes by state (MeshVisibilityBase): an item with
        /// HeldItemMeshVisibility shows its Carrying meshes in the hand (OnCarryBegun), and a
        /// choppable item shows its Working mesh on any counter and, off one, Whole until it is
        /// half chopped (ClientWorkableItem.UpdateSynchronising). This fills <paramref name="shown"/>
        /// with those meshes as they will be once the item is where the guess puts it, so a
        /// right guess does not pop at the host's yes. Other meshes copy as they are.
        /// <paramref name="prefab"/>: a crate's prefab, which no Setup ever ran on; its new item
        /// starts Whole.
        /// </summary>
        private static void Destination(GameObject item, bool carried, bool prefab, List<Renderer> all, Dictionary<Renderer, bool> shown)
        {
            HeldItemMeshVisibility held = item.GetComponent<HeldItemMeshVisibility>();
            if (held != null && (prefab || HeldStates.GetValue(held) != null))
                Mark(held.m_meshes, Flags(held.m_stateFlags, carried ? HeldItemMeshVisibility.VisState.Carrying : HeldItemMeshVisibility.VisState.NotCarrying), all, shown);

            IngredientMeshVisibility ingredient = item.GetComponent<IngredientMeshVisibility>();
            if (ingredient == null) return;
            bool working = false;   // ClientIngredientMeshVisibility starts Whole, and only ClientWorkableItem changes it
            if (!prefab)
            {
                ClientWorkableItem workable = item.GetComponent<ClientWorkableItem>();
                if (IngredientStates.GetValue(ingredient) == null || workable == null) return;
                WorkableItem stages = item.GetComponent<WorkableItem>();
                working = !carried || (stages != null && (int)ProgressField.GetValue(workable) > 0.5f * (stages.m_stages - 1));
            }
            Mark(ingredient.m_meshes, Flags(ingredient.m_stateFlags, working ? IngredientMeshVisibility.VisState.Working : IngredientMeshVisibility.VisState.Whole), all, shown);
        }

        /// <summary>The bit mask of meshes a state shows, as MeshVisibilityBase.SetState reads it.</summary>
        private static int Flags<T>(int[] flags, T state)
        {
            int index = Array.IndexOf(Enum.GetValues(typeof(T)), state);
            return index >= 0 && flags != null && flags.Length > index ? flags[index] : 0;
        }

        /// <summary>Each named mesh shown or not by the mask; the first renderer with that name, as MeshVisibilityBase.FindMesh picks it.</summary>
        private static void Mark(string[] meshes, int mask, List<Renderer> all, Dictionary<Renderer, bool> shown)
        {
            if (meshes == null) return;
            for (int j = 0; j < meshes.Length; j++)
                foreach (Renderer r in all)
                    if (r.name.Equals(meshes[j])) { shown[r] = (mask & (1 << j)) != 0; break; }
        }

        /// <summary>
        /// After the hidden meshes show again: the meshes the game switches by state go back to
        /// what the item's own state says. It may have switched them while the guess was up (a
        /// chopping board's Working and Whole meshes), and turning every hidden mesh back on would
        /// leave both showing until the state changes again.
        /// </summary>
        private static void Restate(GameObject item)
        {
            HeldItemMeshVisibility held = item.GetComponent<HeldItemMeshVisibility>();
            if (held != null && HeldStates.GetValue(held) != null)
                held.SetState((HeldItemMeshVisibility.VisState)HeldState.GetValue(held));
            IngredientMeshVisibility ingredient = item.GetComponent<IngredientMeshVisibility>();
            if (ingredient != null && IngredientStates.GetValue(ingredient) != null)
                ingredient.SetState((IngredientMeshVisibility.VisState)IngredientState.GetValue(ingredient));
        }

        /// <summary>
        /// The item ends in the hand itself. Not so for a teleporter, something that blocks
        /// pick-ups, or a plate stack or dispenser met here (those have their own guesses above):
        /// the host would hand over something else or nothing, and the guess would always be undone.
        /// </summary>
        private static bool HandsOverItself(GameObject item)
        {
            foreach (Component c in item.GetComponents(typeof(IClientHandlePickup)))
            {
                Behaviour b = c as Behaviour;
                if (b != null && !b.enabled) continue;
                if (!(c is ClientCarryableItem) && !(c is ClientThrowableItem)) return false;
            }
            return true;
        }

        private static string Name(GameObject item)
        {
            return item != null ? item.name : "?";
        }

        /// <summary>Removes the stand-in and shows the real item again, wherever it now is.
        /// <paramref name="why"/>: why a guess was undone, for the log and the overlay's count
        /// (null: not a refusal, such as the session or scene ending; neither logged nor counted).</summary>
        private static void End(int index, bool confirmed, string why)
        {
            Guess g = guesses[index];
            if (!confirmed && why != null)
                Plugin.Log.LogInfo("PredictActions: trả lại " + (g.PickUp ? "nhặt " : "đặt ") + Name(g.Prefab != null ? g.Prefab : g.Item) + " (" + why + ").");
            guesses.RemoveAt(index);
            ShowAgain(g);
            if (g.Copy != null) UnityEngine.Object.Destroy(g.Copy);
            if (confirmed) { Confirmed++; slowAnswer *= 0.9f; }   // one stall shouldn't slow every later undo
            else if (why != null)
            {
                Undone++;
                if (g.PickUp) Unthrottle(g.Carrier);
            }
        }

        /// <summary>Switches the guessed item's hidden meshes back on, as its own state has them.</summary>
        private static void ShowAgain(Guess g)
        {
            foreach (Renderer r in g.Hidden)
                if (r != null) r.enabled = true;
            if (g.Hidden.Count > 0 && g.Item != null)
            {
                try { Restate(g.Item); }
                catch (Exception) { }
            }
            g.Hidden.Clear();
        }

        /// <summary>
        /// The game lets a chef send a pick-up only every 0.5 s (m_pickupDelay), counted from the
        /// press. After a refused pick-up the item is back where it was, so a quick second press
        /// should go out instead of being swallowed. Client input pacing only: the host never sees it.
        /// </summary>
        private static void Unthrottle(ClientPlayerAttachmentCarrier carrier)
        {
            ClientPlayerControlsImpl_Default controls = carrier != null ? carrier.GetComponent<ClientPlayerControlsImpl_Default>() : null;
            if (controls != null) PickupStampField.SetValue(controls, 0f);
        }

        /// <summary>About two round trips to the host, from the game's own measurement.</summary>
        private static float Wait()
        {
            float rtt = -1f;
            foreach (Peer p in Relay.Peers)
            {
                float r = p.GameRttReliable >= 0f ? p.GameRttReliable : p.GameRttUnreliable;
                if (r > rtt) rtt = r;
            }
            float wait = rtt < 0f ? DefaultWait : Mathf.Clamp(rtt * 2f / 1000f + Margin, MinWait, MaxWait);
            return Mathf.Min(Mathf.Max(wait, slowAnswer + Margin), MaxWait);
        }

        private static Vector3 Divide(Vector3 a, Vector3 b)
        {
            return new Vector3(
                Mathf.Approximately(b.x, 0f) ? a.x : a.x / b.x,
                Mathf.Approximately(b.y, 0f) ? a.y : a.y / b.y,
                Mathf.Approximately(b.z, 0f) ? a.z : a.z / b.z);
        }
    }
}
