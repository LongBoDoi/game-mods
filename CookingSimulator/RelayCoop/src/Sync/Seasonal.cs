using System;
using System.Collections.Generic;
using System.Linq;
using Events.Anniversary2026;
using Events.Easter;
using HarmonyLib;
using OccasionalEvents;
using ProductsTransformation;
using UnityEngine;

namespace RelayCoop
{
    internal static class SeasonalMsg
    {
        // Any peer -> all (reliable): records [SK kind][int id][payload]... to the end of the message.
        public const Msg State = (Msg)180;
    }

    internal enum SK : byte { Candle = 1, Cover, Cat, Egg, Basket, Fireworks }

    // Private game members the module reads or calls.
    internal static class SeasonAcc
    {
        public static readonly AccessTools.FieldRef<WavingCat, bool> CatWaving = AccessTools.FieldRefAccess<WavingCat, bool>("isWaving");
        public static readonly Action<WavingCat, bool> CatSet = AccessTools.MethodDelegate<Action<WavingCat, bool>>(AccessTools.Method(typeof(WavingCat), "SetWavingActive"));
        public static readonly Action<FireworksLauncher> Press = AccessTools.MethodDelegate<Action<FireworksLauncher>>(AccessTools.Method(typeof(FireworksLauncher), "TryPressButton"));
        public static readonly AccessTools.FieldRef<EasterBasketContainer, List<int>> Eggs = AccessTools.FieldRefAccess<EasterBasketContainer, List<int>>("collectedEggsId");
        public static readonly AccessTools.FieldRef<EasterBasketContainer, GameObject[]> DummyEggs = AccessTools.FieldRefAccess<EasterBasketContainer, GameObject[]>("dummyEggs");
        public static readonly AccessTools.FieldRef<EasterBasketContainer, ParticleSystem> Emitter = AccessTools.FieldRefAccess<EasterBasketContainer, ParticleSystem>("emitter");
        public static readonly AccessTools.FieldRef<EasterBasketContainer, bool> BasketTouched = AccessTools.FieldRefAccess<EasterBasketContainer, bool>("wasInteracted");
        public static readonly Action<EasterBasketContainer> SetEggs = AccessTools.MethodDelegate<Action<EasterBasketContainer>>(AccessTools.Method(typeof(EasterBasketContainer), "SetEggs"));
        public static readonly AccessTools.FieldRef<EasterEggMovable, bool> EggPicked = AccessTools.FieldRefAccess<EasterEggMovable, bool>("wasPicked");
        public static readonly Action<EasterEggMovable> EggSetPicked = AccessTools.MethodDelegate<Action<EasterEggMovable>>(AccessTools.Method(typeof(EasterEggMovable), "SetWasPicked"));
        public static readonly Action<PumpkinLantern> PumpkinGlow = AccessTools.MethodDelegate<Action<PumpkinLantern>>(AccessTools.Method(typeof(PumpkinLantern), "UpdateEmissiveMaterials"));
        public static readonly Action<OccasionalEventManager> EventListFix = AccessTools.MethodDelegate<Action<OccasionalEventManager>>(AccessTools.Method(typeof(OccasionalEventManager), "SafeWhenOccasionalEventManagerNotExistsInSaveFile"));
    }

    // Seasonal and event objects: candle light, jack-o'-lantern lid, waving cat, Easter eggs and basket, the
    // anniversary fireworks button. Each is changed in the game of whoever uses it; that game sends the result and
    // the others apply it with the game's own call. The witch's cauldron and the event injection are the host's.
    public class Seasonal : Module
    {
        private static bool applying;   // our own deferred applies (a pumpkin lid that was still moving)
        private static readonly Dictionary<PumpkinLantern, bool> wantCover = new Dictionary<PumpkinLantern, bool>();
        private static float decoratingSince = -1f;

        internal static bool Live => Session.Active && Session.WorldReady && !Session.ApplyingRemote && !applying && !Movables.Applying;
        // An event decoration is fading in on the host; a snapshot taken now would miss it. Capped in case the callback never comes.
        internal static bool Decorating => decoratingSince >= 0f && Time.realtimeSinceStartup - decoratingSince < 15f;

        public override void Init()
        {
            Session.On(SeasonalMsg.State, OnState);
            Session.WorldExited += () => wantCover.Clear();
            Session.PlayerReady += p => Guard.Run("Seasonal.SendFull", () => SendFull(p));
        }

        public override void Update()
        {
            if (wantCover.Count == 0) return;
            applying = true;
            try
            {
                foreach (var p in wantCover.Keys.ToList())
                    if (p == null || ApplyCover(p, wantCover[p])) wantCover.Remove(p);
            }
            finally { applying = false; }
        }

        internal static void Send(SK kind, int id, Action<Writer> payload = null)
        {
            var w = Wire.Begin(SeasonalMsg.State).Byte((byte)kind).Int(id);
            payload?.Invoke(w);
            Session.SendAll(w);
        }

        internal static void DecorationStarted() => decoratingSince = Time.realtimeSinceStartup;
        internal static void DecorationDone() => decoratingSince = -1f;

        // Not saved: a joiner's cats would all sit still.
        private static void SendFull(Peer p)
        {
            var w = Wire.Begin(SeasonalMsg.State);
            foreach (var c in UnityEngine.Object.FindObjectsByType<WavingCat>(FindObjectsSortMode.None))
                if (SeasonAcc.CatWaving(c)) w.Byte((byte)SK.Cat).Int(c.GlobalId).Bool(true);
            if (w.Length > Wire.HeaderSize) Session.SendTo(p.Slot, w);
        }

        // True once the lid is where it should be or heading there.
        private static bool ApplyCover(PumpkinLantern p, bool open)
        {
            var s = p.CurrentCoverState;
            if (s == (open ? PumpkinLantern.CoverState.Opened : PumpkinLantern.CoverState.Closed)) return true;
            if (s == (open ? PumpkinLantern.CoverState.Opening : PumpkinLantern.CoverState.Closing)) return true;
            if (p.IsCoverAnimating) return false;   // the other way: the game ignores both calls until it stops
            if (open) p.OpenCover(); else p.CloseCover();
            return true;
        }

        private static void OnState(Reader r)
        {
            while (!r.AtEnd)
            {
                var kind = (SK)r.Byte();
                int id = r.Int();
                switch (kind)
                {
                    case SK.Candle:
                    {
                        bool on = r.Bool();
                        if (!(Movables.Find(id) is Candle c) || c.IsLightOn == on) break;
                        Guard.Run("Seasonal.Candle", () =>
                        {
                            if (on) c.LightOn(); else c.LightOff();
                            // A candle already in a jack-o'-lantern: the pumpkin's glow follows the light only on (un)register.
                            var p = c.OwnerSpawnPoint != null ? c.OwnerSpawnPoint.GetComponentInParent<PumpkinLantern>() : null;
                            if (p != null) SeasonAcc.PumpkinGlow(p);
                        });
                        break;
                    }
                    case SK.Cover:
                    {
                        bool open = r.Bool();
                        if (!(Movables.Find(id) is PumpkinLantern p)) break;
                        wantCover.Remove(p);
                        Guard.Run("Seasonal.Cover", () => { if (!ApplyCover(p, open)) wantCover[p] = open; });
                        break;
                    }
                    case SK.Cat:
                    {
                        bool on = r.Bool();
                        if (!(Movables.Find(id) is WavingCat c) || SeasonAcc.CatWaving(c) == on) break;
                        Guard.Run("Seasonal.Cat", () => { SeasonAcc.CatWaving(c) = on; SeasonAcc.CatSet(c, on); });
                        break;
                    }
                    case SK.Egg:
                    {
                        // Picked up: from now on a normal physics item, as the save restores it.
                        if (!(Movables.Find(id) is EasterEggMovable e) || SeasonAcc.EggPicked(e)) break;
                        Guard.Run("Seasonal.Egg", () => { e.PhysicsController.MovableBackup.RevertLayer(); SeasonAcc.EggSetPicked(e); });
                        break;
                    }
                    case SK.Basket:
                    {
                        int d = r.Byte();
                        if (!(Movables.Find(id) is EasterBasketContainer b)) break;
                        Guard.Run("Seasonal.Basket", () => ApplyEgg(b, d));
                        break;
                    }
                    case SK.Fireworks:
                    {
                        var f = SceneKeys.Find<FireworksLauncher>(id);
                        // Its own cooldown stops a second launch.
                        if (f != null) Guard.Run("Seasonal.Fireworks", () => SeasonAcc.Press(f));
                        break;
                    }
                    default:
                        Log.Warn($"Seasonal: unknown record {kind} from P{r.Origin + 1}; rest of message dropped");
                        return;
                }
            }
        }

        // The egg itself goes with its own Destroy; the reward is the collector's (shared as a new item).
        private static void ApplyEgg(EasterBasketContainer b, int d)
        {
            var list = SeasonAcc.Eggs(b);
            var dummies = SeasonAcc.DummyEggs(b);
            if (list == null || dummies == null || d >= dummies.Length || list.Contains(d) || list.Count >= b.MaxEggsCount) return;
            list.Add(d);
            SeasonAcc.SetEggs(b);
            SeasonAcc.BasketTouched(b) = true;
            if (list.Count >= b.MaxEggsCount)
            {
                var em = SeasonAcc.Emitter(b);
                if (em != null) { em.gameObject.SetActive(true); em.Play(true); }
            }
        }
    }

    // ------------------------------------------------------------------ patches

    [HarmonyPatch(typeof(Candle), nameof(Candle.LightOn))]
    internal static class CandleOnPatch
    {
        static void Prefix(Candle __instance, out bool __state) { try { __state = __instance.IsLightOn; } catch { __state = false; } }
        static void Postfix(Candle __instance, bool __state)
        {
            try { if (Seasonal.Live && __state != __instance.IsLightOn) Seasonal.Send(SK.Candle, __instance.GlobalId, w => w.Bool(__instance.IsLightOn)); }
            catch (Exception e) { Guard.Report("Seasonal.CandleOn", e); }
        }
    }

    [HarmonyPatch(typeof(Candle), nameof(Candle.LightOff))]
    internal static class CandleOffPatch
    {
        static void Prefix(Candle __instance, out bool __state) { try { __state = __instance.IsLightOn; } catch { __state = false; } }
        static void Postfix(Candle __instance, bool __state)
        {
            try { if (Seasonal.Live && __state != __instance.IsLightOn) Seasonal.Send(SK.Candle, __instance.GlobalId, w => w.Bool(__instance.IsLightOn)); }
            catch (Exception e) { Guard.Report("Seasonal.CandleOff", e); }
        }
    }

    // Open and close, also the automatic ones around inserting or ejecting a candle. Sends where the lid is heading.
    [HarmonyPatch]
    internal static class PumpkinCoverPatch
    {
        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PumpkinLantern), nameof(PumpkinLantern.OpenCover));
            yield return AccessTools.Method(typeof(PumpkinLantern), nameof(PumpkinLantern.CloseCover));
        }

        static void Prefix(PumpkinLantern __instance, out PumpkinLantern.CoverState __state) { try { __state = __instance.CurrentCoverState; } catch { __state = default; } }
        static void Postfix(PumpkinLantern __instance, PumpkinLantern.CoverState __state)
        {
            try
            {
                var s = __instance.CurrentCoverState;
                if (Seasonal.Live && s != __state)
                    Seasonal.Send(SK.Cover, __instance.GlobalId, w => w.Bool(s == PumpkinLantern.CoverState.Opening || s == PumpkinLantern.CoverState.Opened));
            }
            catch (Exception e) { Guard.Report("Seasonal.Cover", e); }
        }
    }

    // The game gives an ejected candle its physics back only in the ejecting player's Move callback (its own unregister
    // handler runs after the spot is already empty); where the candle leaves by our apply, give it back here.
    [HarmonyPatch(typeof(PumpkinLantern), "DummySpawnPointOnMovableUnregistered")]
    internal static class PumpkinEjectPatch
    {
        static void Postfix(IMovable movable)
        {
            try { if (Session.Active && Movables.Applying && movable is Candle c) c.EnablePhysicsComponents(); }
            catch (Exception e) { Guard.Report("Seasonal.Eject", e); }
        }
    }

    [HarmonyPatch(typeof(WavingCat), "ToggleWaving")]
    internal static class WavingCatPatch
    {
        static void Postfix(WavingCat __instance)
        {
            try { if (Seasonal.Live) Seasonal.Send(SK.Cat, __instance.GlobalId, w => w.Bool(SeasonAcc.CatWaving(__instance))); }
            catch (Exception e) { Guard.Report("Seasonal.Cat", e); }
        }
    }

    [HarmonyPatch(typeof(FireworksLauncher), "TryPressButton")]
    internal static class FireworksPatch
    {
        static void Postfix(FireworksLauncher __instance)
        {
            try { if (Seasonal.Live) Seasonal.Send(SK.Fireworks, SceneKeys.Id(__instance)); }
            catch (Exception e) { Guard.Report("Seasonal.Fireworks", e); }
        }
    }

    // Something we don't own hitting the button is the owner's hit, and comes from its game.
    [HarmonyPatch(typeof(FireworksLauncher), "OnCollisionEnter")]
    internal static class FireworksHitPatch
    {
        static bool Prefix(Collision collision)
        {
            try
            {
                if (!Session.Active || !Session.WorldReady || collision?.rigidbody == null) return true;
                var m = collision.rigidbody.GetComponentInParent<IMovable>();
                return m == null || Movables.OwnerOf(m.GlobalId) == Session.LocalSlot;
            }
            catch (Exception e) { Guard.Report("Seasonal.FireworksHit", e); return true; }
        }
    }

    [HarmonyPatch(typeof(EasterEggMovable), "SetWasPicked")]
    internal static class EggPickedPatch
    {
        static void Prefix(EasterEggMovable __instance, out bool __state) { try { __state = SeasonAcc.EggPicked(__instance); } catch { __state = true; } }
        static void Postfix(EasterEggMovable __instance, bool __state)
        {
            try { if (Seasonal.Live && !__state && SeasonAcc.EggPicked(__instance)) Seasonal.Send(SK.Egg, __instance.GlobalId); }
            catch (Exception e) { Guard.Report("Seasonal.EggPicked", e); }
        }
    }

    // Every game's basket trigger catches its own copy of a flying egg: only the egg owner's game collects it,
    // so the reward and the stat come once.
    [HarmonyPatch(typeof(EasterBasketContainer), nameof(EasterBasketContainer.PickEasterEgg))]
    internal static class EggTriggerPatch
    {
        static bool Prefix(EasterEggMovable egg, bool moveEgg)
        {
            try { return moveEgg || !Session.Active || !Session.WorldReady || egg == null || Movables.OwnerOf(egg.GlobalId) == Session.LocalSlot; }
            catch (Exception e) { Guard.Report("Seasonal.EggTrigger", e); return true; }
        }
    }

    [HarmonyPatch(typeof(EasterBasketContainer), "SwapEggs")]
    internal static class EggCollectedPatch
    {
        static void Prefix(List<int> ___collectedEggsId, out int __state) { try { __state = ___collectedEggsId?.Count ?? 0; } catch { __state = int.MaxValue; } }
        static void Postfix(EasterBasketContainer __instance, EasterEggMovable egg, List<int> ___collectedEggsId, int __state)
        {
            try
            {
                if (Seasonal.Live && ___collectedEggsId != null && ___collectedEggsId.Count > __state)
                    Seasonal.Send(SK.Basket, __instance.GlobalId, w => w.Byte((byte)egg.DummyId));
            }
            catch (Exception e) { Guard.Report("Seasonal.EggCollected", e); }
        }
    }

    // Event windows are checked against this PC's own clock. A client plays the host's kitchen, which already
    // has the host's event content (and the list of injected events) from the snapshot.
    [HarmonyPatch(typeof(OccasionalEventManager), "InjectCurrentEvent")]
    internal static class EventInjectPatch
    {
        static bool Prefix(OccasionalEventManager __instance)
        {
            try
            {
                if (!GameFlow.ClientWorld) return true;
                SeasonAcc.EventListFix(__instance);   // the bookkeeping the skipped method does first
                Log.Info("Seasonal: skipped this PC's own event injection; the host's kitchen has the host's events");
                return false;
            }
            catch (Exception e) { Guard.Report("Seasonal.EventInject", e); return true; }
        }
    }

    // An event decoration installs with a fade and an asset load right after the host's kitchen loads: the snapshot waits for it.
    [HarmonyPatch(typeof(KitchenSpecialDecorationManager), nameof(KitchenSpecialDecorationManager.Install))]
    internal static class DecorationInstallPatch
    {
        static void Prefix(KitchenSpecialDecorationManager __instance, int id, ref Action onInstallComplete)
        {
            try
            {
                // Install returns without calling back for an id it doesn't have.
                if (!Session.IsHost || __instance.SpecialDecorations == null || !__instance.SpecialDecorations.Any(d => d != null && d.ID == id)) return;
                Seasonal.DecorationStarted();
                var done = onInstallComplete;
                onInstallComplete = () => { Seasonal.DecorationDone(); done?.Invoke(); };
            }
            catch (Exception e) { Guard.Report("Seasonal.Decoration", e); }
        }
    }

    // The witch's cauldron is the host's: every game would otherwise swallow its own copies of what lands in it and
    // throw out its own random results, one batch per player. Clients see the host's Destroys and Spawns.
    [HarmonyPatch(typeof(ObjectsContainer), "UpdateSelfState")]
    internal static class CauldronAbsorbPatch
    {
        static bool Prefix()
        {
            try { return !GameFlow.ClientWorld; }
            catch (Exception e) { Guard.Report("Seasonal.Cauldron", e); return true; }
        }
    }

    // Also the results a loaded save still had pending.
    [HarmonyPatch(typeof(MagicalObjectsSpawner), nameof(MagicalObjectsSpawner.SpawnElements))]
    internal static class CauldronSpawnPatch
    {
        static bool Prefix()
        {
            try { return !GameFlow.ClientWorld; }
            catch (Exception e) { Guard.Report("Seasonal.CauldronSpawn", e); return true; }
        }
    }

    // The game only spares what its own player holds: not what another player holds or is still throwing.
    [HarmonyPatch(typeof(ObjectsContainer), "TryGetValidObjectToInsert")]
    internal static class CauldronHeldPatch
    {
        static void Postfix(ref MonoBehaviour __result)
        {
            try
            {
                if (Session.Active && Session.WorldReady && __result is IMovable m && (Movables.IsRemoteHeld(m) || Movables.IsRemoteDriven(m)))
                    __result = null;
            }
            catch (Exception e) { Guard.Report("Seasonal.CauldronHeld", e); }
        }
    }
}
