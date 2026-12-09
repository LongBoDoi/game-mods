using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace RelayNet
{
    /// <summary>
    /// The PredictActions setting: on an online client, your own pick-ups and put-downs show at
    /// once instead of one round trip later.
    ///
    /// The host runs the kitchen. A client's pick-up is a ChefEventMessage (PickUp) to the host,
    /// and the item only moves when the host's answer comes back and calls
    /// ClientPlayerAttachmentCarrier.CarryItem; a put-down (Place) waits the same way for
    /// TakeItem. This class never changes that: no game state is touched, and the host still
    /// decides everything. When the request goes out, it hides the item's meshes where they are
    /// and draws a copy of them (meshes and materials only, no colliders or scripts) where the
    /// item is about to be: in the chef's hand, or on the empty counter in front of them. As
    /// soon as the host's answer moves the real item, the copy goes and the real meshes show
    /// again, in the same frame and before the game's own code runs. If the host says no (the
    /// other player took it first, the counter refused it), no answer comes, and after about
    /// two round trips (plus a margin) the copy goes and the item shows where it really is.
    /// When the host swaps the item for a new object before handing it over (the last chop on a
    /// chopping board), the guess follows the new object on that station and still counts as
    /// right. Only real refusals count as "undone" and get a log line with the reason.
    ///
    /// Only what can be known in advance is predicted: an item lying loose or on a counter,
    /// carried to the hand; an item put on an empty counter that accepts it. Crates, plate
    /// stacks, bins, combining onto a plate, throws and catches keep the normal path. Only the
    /// client needs it; on the host (no delay) and offline it does nothing.
    /// </summary>
    internal static class Prediction
    {
        private const float MinWait = 0.3f, MaxWait = 1.2f, DefaultWait = 0.6f, Margin = 0.25f;   // margin: the host's frame and send timing on top of the measured round trip

        private sealed class Guess
        {
            internal ClientPlayerAttachmentCarrier Carrier;
            internal GameObject Item;
            internal bool PickUp;           // else a put-down
            internal ClientAttachStation Source;   // pick-up: the station the item lay on, if any
            internal Transform Spot;        // where the copy is drawn
            internal GameObject Copy;
            internal readonly List<Renderer> Hidden = new List<Renderer>();
            internal float Deadline, Wait;
        }

        private static readonly List<Guess> guesses = new List<Guess>();
        private static Func<bool> isInSession, isHost;
        private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private static readonly List<Renderer> renderers = new List<Renderer>();
        private static readonly FieldInfo HandsField = AccessTools.Field(typeof(ClientPlayerAttachmentCarrier), "m_attachmentCarrier");

        internal static int Predicted, Confirmed, Undone;

        internal static void Patch(Harmony harmony)
        {
            Type status = AccessTools.TypeByName("ConnectionStatus");
            isInSession = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.Method(status, "IsInSession"));
            isHost = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), AccessTools.Method(status, "IsHost"));

            Type messenger = AccessTools.TypeByName("ClientMessenger");
            Type eventType = typeof(ChefEventMessage.ChefEventType);
            harmony.Patch(AccessTools.Method(messenger, "ChefEventMessage", new[] { eventType, typeof(GameObject), typeof(GameObject) }),
                prefix: new HarmonyMethod(typeof(Prediction), "BeforePickUp"));
            harmony.Patch(AccessTools.Method(messenger, "ChefEventMessage", new[] { eventType, typeof(GameObject), typeof(MonoBehaviour) }),
                prefix: new HarmonyMethod(typeof(Prediction), "BeforePlace"));
            Type carrier = typeof(ClientPlayerAttachmentCarrier);
            harmony.Patch(AccessTools.Method(carrier, "CarryItem", new[] { typeof(GameObject) }),
                prefix: new HarmonyMethod(typeof(Prediction), "BeforeCarryItem"));
            harmony.Patch(AccessTools.Method(carrier, "TakeItem", new[] { typeof(PlayerAttachTarget) }),
                prefix: new HarmonyMethod(typeof(Prediction), "BeforeTakeItem"));
            ready = HandsField != null;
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
            if (_type != ChefEventMessage.ChefEventType.PickUp || _chef == null || _object == null) return;
            try
            {
                if (!Active) return;
                ClientPlayerAttachmentCarrier carrier = _chef.GetComponent<ClientPlayerAttachmentCarrier>();
                PlayerAttachmentCarrier hands = carrier != null ? HandsField.GetValue(carrier) as PlayerAttachmentCarrier : null;
                if (carrier == null || hands == null || carrier.InspectCarriedItem() != null) return;

                // The item the host will hand over, when it can be known now.
                IClientHandlePickup handler = PlayerControlsHelper.GetControllingPickupHandler_Client(_object);
                GameObject item = null;
                ClientAttachStation source = null;
                if (handler is ClientCarryableItem)
                {
                    item = ((ClientCarryableItem)handler).gameObject;
                    source = StationHolding(item);
                }
                else if (handler is ClientAttachStation)
                {
                    source = (ClientAttachStation)handler;
                    item = source.InspectItem();
                }
                if (item == null || Pending(item) || !HandsOverItself(item)) return;

                IHandleAttachTarget target = item.GetComponent(typeof(IHandleAttachTarget)) as IHandleAttachTarget;
                Transform hand = hands.GetAttachPoint(target != null ? target.PlayerAttachTarget : PlayerAttachTarget.Default);
                if (hand == null) return;
                Begin(carrier, item, true, hand, source);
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
                ClientAttachStation station = _object as ClientAttachStation;
                if (station == null || station.HasItem()) return;   // onto a plate etc.: not predicted
                ClientPlayerAttachmentCarrier carrier = _chef.GetComponent<ClientPlayerAttachmentCarrier>();
                if (carrier == null) return;
                GameObject item = carrier.InspectCarriedItem();
                if (item == null || Pending(item)) return;

                Vector3 forward = _chef.transform.forward;
                Vector2 direction = new Vector2(forward.x, forward.z).normalized;
                if (!station.CanHandlePlacement(carrier, direction, new PlacementContext(PlacementContext.Source.Player))) return;
                Transform spot = station.GetAttachPoint(item);
                if (spot == null) return;
                Begin(carrier, item, false, spot, null);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("PredictActions (đặt): " + error.Message);
            }
        }

        // ---- the host's answers ----------------------------------------------------------------

        /// <summary>The host gave an item to a chef: any guess about that item or that chef is over.</summary>
        private static void BeforeCarryItem(ClientPlayerAttachmentCarrier __instance, GameObject _object)
        {
            if (guesses.Count == 0) return;
            try
            {
                for (int i = guesses.Count - 1; i >= 0; i--)
                {
                    Guess g = guesses[i];
                    if (g.Item != _object && g.Carrier != __instance) continue;
                    // Replaced: the host swapped the item for a new one before handing it over
                    // (the last chop turns Blackberry into a new ChoppedBlackberry object). The
                    // pick-up went through; only the picture showed the old object.
                    bool right = g.PickUp && g.Carrier == __instance && (g.Item == _object || Replaced(g));
                    End(i, right, right ? null : g.Carrier == __instance ? "chủ phòng đưa vật khác: " + Name(_object) : "người khác lấy mất");
                }
            }
            catch (Exception) { }
        }

        /// <summary>The host took the item out of a chef's hands: a put-down from that chef is over.</summary>
        private static void BeforeTakeItem(ClientPlayerAttachmentCarrier __instance)
        {
            if (guesses.Count == 0) return;
            try
            {
                for (int i = guesses.Count - 1; i >= 0; i--)
                {
                    Guess g = guesses[i];
                    if (g.Carrier != __instance) continue;
                    End(i, !g.PickUp, g.PickUp ? "chủ phòng lấy đồ khỏi tay" : null);
                }
            }
            catch (Exception) { }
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
                else if (g.Item == null && !g.PickUp)
                    End(i, false, "vật trong tay biến mất");
                else if (g.Item == null && !Follow(g))
                {
                    // The item was destroyed and nothing replaced it yet: wait for the host's
                    // answer or the deadline, the copy stays in the hand meanwhile.
                    if (now >= g.Deadline) End(i, false, "vật bị xoá, chủ phòng không trả lời sau " + Mathf.RoundToInt(g.Wait * 1000f) + " ms");
                }
                else if (now >= g.Deadline)
                    End(i, false, "chủ phòng không trả lời sau " + Mathf.RoundToInt(g.Wait * 1000f) + " ms");
            }
        }

        internal static void Clear()
        {
            for (int i = guesses.Count - 1; i >= 0; i--) End(i, false, null);
        }

        // ---- the stand-in ----------------------------------------------------------------------

        private static bool Pending(GameObject item)
        {
            foreach (Guess g in guesses) if (g.Item == item) return true;
            return false;
        }

        private static void Begin(ClientPlayerAttachmentCarrier carrier, GameObject item, bool pickUp, Transform spot, ClientAttachStation source)
        {
            // One guess per chef: a new request replaces an unanswered one.
            for (int i = guesses.Count - 1; i >= 0; i--)
                if (guesses[i].Carrier == carrier) End(i, false, "bấm thao tác mới trước khi chủ phòng trả lời");

            Guess g = new Guess { Carrier = carrier, Item = item, PickUp = pickUp, Source = source, Spot = spot };
            if (!Show(g, item)) return;
            g.Wait = Wait();
            g.Deadline = Time.realtimeSinceStartup + g.Wait;
            guesses.Add(g);
            Predicted++;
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
            return Show(g, next);   // on false the copy is gone and Tick ends the guess next frame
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

        /// <summary>Hides the item's meshes and draws a copy of them at the guess's spot.</summary>
        private static bool Show(Guess g, GameObject item)
        {
            Transform spot = g.Spot;
            renderers.Clear();
            item.GetComponentsInChildren(false, renderers);
            foreach (Renderer r in renderers)
                if (r is SkinnedMeshRenderer && r.enabled) { renderers.Clear(); return false; }   // animated meshes: no faithful copy

            Transform source = item.transform;
            GameObject copy = new GameObject("RelayNet prediction");
            Transform root = copy.transform;
            root.SetParent(spot, false);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Divide(source.lossyScale, spot.lossyScale);

            g.Copy = copy;
            foreach (Renderer r in renderers)
            {
                MeshRenderer mesh = r as MeshRenderer;
                if (mesh == null || !mesh.enabled) continue;
                MeshFilter filter = mesh.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;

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

                mesh.enabled = false;
                g.Hidden.Add(mesh);
            }
            renderers.Clear();

            if (g.Hidden.Count == 0)
            {
                UnityEngine.Object.Destroy(copy);
                g.Copy = null;
                return false;
            }
            return true;
        }

        /// <summary>
        /// The item ends in the hand itself. Not so for a clean plate stack (one plate comes off),
        /// a dispenser, a teleporter or something that blocks pick-ups: the host would hand over
        /// something else or nothing, and the guess would always be undone.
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
                Plugin.Log.LogInfo("PredictActions: trả lại " + (g.PickUp ? "nhặt " : "đặt ") + Name(g.Item) + " (" + why + ").");
            guesses.RemoveAt(index);
            foreach (Renderer r in g.Hidden)
                if (r != null) r.enabled = true;
            if (g.Copy != null) UnityEngine.Object.Destroy(g.Copy);
            if (confirmed) Confirmed++;
            else if (why != null) Undone++;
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
            if (rtt < 0f) return DefaultWait;
            return Mathf.Clamp(rtt * 2f / 1000f + Margin, MinWait, MaxWait);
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
