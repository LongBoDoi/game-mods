using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBQ;
using CS.SwitchSpace;
using CS.Timer;
using DG.Tweening;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    internal static class ApplianceMsg
    {
        // Any peer -> all (reliable): a list of appliance records [kind][key][payload]... to the end of the message.
        // The same record format carries live events, the host's periodic clock sync and the full state for a joiner.
        public const Msg State = (Msg)80;
    }

    internal enum AK : byte
    {
        Switch = 1, Door, Drawer, Rotable, Timer, Frier, Microwave, Sprinkler, Fire, Lid, PizzaOven, Charcoal,
        Extinguisher, KitchenTimer, DoorBreak,
    }

    // Private game members the module reads or calls. Kept apart so a renamed member only breaks the
    // records that use it, not the whole module.
    internal static class Acc
    {
        public static readonly AccessTools.FieldRef<Switch, Action> SwitchOnClick = AccessTools.FieldRefAccess<Switch, Action>("OnClick");
        public static readonly Action<Door, bool> DoorDo = AccessTools.MethodDelegate<Action<Door, bool>>(AccessTools.Method(typeof(Door), "Do", new[] { typeof(bool) }));
        public static readonly AccessTools.FieldRef<Drawer, Tweener> DrawerTween = AccessTools.FieldRefAccess<Drawer, Tweener>("_currentTweener");
        public static readonly AccessTools.FieldRef<Drawer, List<MovablePhysics>> DrawerInvalid = AccessTools.FieldRefAccess<Drawer, List<MovablePhysics>>("invalidItems");
        public static readonly MethodInfo TimerSetCounting = AccessTools.PropertySetter(typeof(TimerComponent), nameof(TimerComponent.IsCountingDown));
        public static readonly AccessTools.FieldRef<MicrowaveStand, float> MicroTime = AccessTools.FieldRefAccess<MicrowaveStand, float>("time");
        public static readonly AccessTools.FieldRef<FrierHeater, bool> FrierBusy = AccessTools.FieldRefAccess<FrierHeater, bool>("OilDispenserWorkingNow");
        public static readonly AccessTools.FieldRef<GrillLid, Action<bool>> LidChanged = AccessTools.FieldRefAccess<GrillLid, Action<bool>>("LidStateChanged");
        public static readonly Action<BBQGrillCharcoal> CharcoalOut = AccessTools.MethodDelegate<Action<BBQGrillCharcoal>>(AccessTools.Method(typeof(BBQGrillCharcoal), "ExtinguishGrill"));
        public static readonly AccessTools.FieldRef<BBQGrillCharcoal, float> CharcoalTimer = AccessTools.FieldRefAccess<BBQGrillCharcoal, float>("currentTimer");
        public static readonly Action<Extinguisher, bool> ExtSet = AccessTools.MethodDelegate<Action<Extinguisher, bool>>(AccessTools.Method(typeof(Extinguisher), "Set", new[] { typeof(bool) }));
        public static readonly Action<KitchenTimer> KtStart = AccessTools.MethodDelegate<Action<KitchenTimer>>(AccessTools.Method(typeof(KitchenTimer), "StartCountingDown"));
        public static readonly AccessTools.FieldRef<FireManager, List<Fire>> Fires = AccessTools.FieldRefAccess<FireManager, List<Fire>>("_fires");
    }

    // Fixed kitchen appliances: switches, doors, drawers, knobs, timers, fryers, microwave, grill lids,
    // pizza oven, charcoal grill, sprinklers, fire, extinguisher spray, kitchen timers.
    // Each peer runs the appliance logic itself; the mod sends the resulting state and every peer applies
    // it with the call that reproduces the effect. Fire is host-only: clients just show the host's fires.
    public class Appliances : Module
    {
        private static bool applying;           // our own deferred applies (drawers), outside Session handlers
        internal static Switch Clicking;        // the switch whose ProcessClick is running
        internal static bool ClientFireManager; // a client's FireManager.Update is running: its decisions are the host's
        internal static readonly Dictionary<Switch, int> Starting = new Dictionary<Switch, int>();
        internal static readonly HashSet<Door> DirtyDoors = new HashSet<Door>();
        internal static readonly HashSet<TimerComponent> DirtyTimers = new HashSet<TimerComponent>();
        private static readonly Dictionary<Drawer, bool> wantDrawer = new Dictionary<Drawer, bool>();
        private static readonly Dictionary<Fire, bool> fireState = new Dictionary<Fire, bool>();
        private static readonly Dictionary<Drawer, bool> lastDrawer = new Dictionary<Drawer, bool>(); // a closing drawer still reads IsDrawerOpen
        private static readonly Dictionary<(Type, long), Component> keyCache = new Dictionary<(Type, long), Component>();
        private static readonly Dictionary<Type, int> scanFrame = new Dictionary<Type, int>();
        private static HashSet<Switch> microStops;
        private float fireTimer, syncTimer;

        internal static bool Quiet => Session.ApplyingRemote || applying;
        internal static bool Live => Session.Active && Session.WorldReady && !Quiet;

        public override void Init()
        {
            Session.On(ApplianceMsg.State, OnState);
            Session.WorldEntered += () => { ClearWorld(); Guard.Run("Appliances.LogKeys", LogKeys); };
            Session.WorldExited += ClearWorld;
            Session.PlayerReady += p => Guard.Run("Appliances.SendFull", () => SendFull(p));
        }

        private static void ClearWorld()
        {
            DirtyDoors.Clear(); DirtyTimers.Clear(); wantDrawer.Clear(); lastDrawer.Clear(); fireState.Clear(); keyCache.Clear();
            microStops = null; Clicking = null;
        }

        public override void Update()
        {
            if (!Session.Active || !Session.WorldReady) return;
            ReconcileDrawers();
            if (!Session.IsHost) return;
            float dt = Time.unscaledDeltaTime;
            if ((fireTimer += dt) >= 0.25f) { fireTimer = 0f; PollFires(); }
            if ((syncTimer += dt) >= 2f) { syncTimer = 0f; HostPeriodic(); }
        }

        public override void LateUpdate()
        {
            if (Starting.Count > 0)
                foreach (var s in Starting.Where(kv => kv.Key == null || Time.frameCount - kv.Value > 2).Select(kv => kv.Key).ToList()) Starting.Remove(s);
            if (DirtyDoors.Count == 0 && DirtyTimers.Count == 0) return;
            var w = Wire.Begin(ApplianceMsg.State);
            foreach (var d in DirtyDoors) if (d != null) WDoor(w, d);
            foreach (var t in DirtyTimers) if (t != null) WTimer(w, t);
            DirtyDoors.Clear(); DirtyTimers.Clear();
            if (Session.Active && Session.WorldReady && w.Length > Wire.HeaderSize) Session.SendAll(w);
        }

        // ------------------------------------------------------------------ keys

        // Fixed objects: SceneKeys id in the low 32 bits. Parts of a movable (extinguisher, kitchen timer,
        // a burning product's Fire): the movable's GlobalId in the high bits, the part's index below.
        internal static long KeyOf(Component c)
        {
            var mov = c.GetComponentInParent<IMovable>(true) as Component;
            if (mov == null) return (uint)SceneKeys.Id(c);
            int idx = Array.IndexOf(mov.GetComponentsInChildren(c.GetType(), true), c);
            return ((long)((IMovable)mov).GlobalId << 32) | (uint)(idx + 1);
        }

        internal static T Resolve<T>(long key) where T : Component
        {
            if (keyCache.TryGetValue((typeof(T), key), out var c) && c != null && c is T t) return t;
            // Misses scan every T at most once per frame, so a flood of unknown keys can't freeze the game.
            if (scanFrame.TryGetValue(typeof(T), out int f) && f == Time.frameCount) return null;
            scanFrame[typeof(T)] = Time.frameCount;
            foreach (var o in All<T>())
            {
                long k = KeyOf(o);
                // Fixed keys: on a clash SceneKeys keeps the first, like the sender.
                if ((k >> 32) != 0 || SceneKeys.Find<T>((int)k) == o) keyCache[(typeof(T), k)] = o;
            }
            return keyCache.TryGetValue((typeof(T), key), out c) && c is T t2 ? t2 : null;
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        private static T[] All<T>() where T : Component =>
            UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        private static void LogKeys()
        {
            var seen = new HashSet<long>();
            int n = 0, clashes = 0;
            void Count<T>() where T : Component
            {
                foreach (var c in All<T>()) { n++; if (!seen.Add(KeyOf(c))) clashes++; }
            }
            Count<Switch>(); Count<SwitchCustomRotable>(); Count<TimerComponent>(); Count<FrierHeater>(); Count<MicrowaveStand>();
            Count<GrillLid>(); Count<PizzaOven>(); Count<BBQGrillCharcoal>(); Count<FireSprinkler>(); Count<Fire>();
            if (clashes > 0) Log.Warn($"Appliances: {n} keyed objects, {clashes} share a key with another (see the clash warnings); those follow the first one");
            else Log.Info($"Appliances: {n} keyed objects, no key clashes");
        }

        // ------------------------------------------------------------------ records

        private static Writer Rec(Writer w, AK k, Component c) => w.Byte((byte)k).Long(KeyOf(c));
        internal static void WSwitch(Writer w, Switch s, bool clicked) => Rec(w, AK.Switch, s).Int(s.Mode).Bool(clicked);
        internal static void WDoor(Writer w, Door d) => Rec(w, AK.Door, d).Bool(d.IsOpen).Int(d.Mode);
        internal static void WDrawer(Writer w, Drawer d, bool open) => Rec(w, AK.Drawer, d).Bool(open);
        internal static void WRotable(Writer w, SwitchCustomRotable r) => Rec(w, AK.Rotable, r).Int(r.CurrentRotationIndex);
        internal static void WTimer(Writer w, TimerComponent t) => Rec(w, AK.Timer, t).Float(t.RemainingTime).Bool(t.IsCountingDown);
        // While oil is pumping, the state it is heading to.
        internal static void WFrier(Writer w, FrierHeater f) => Rec(w, AK.Frier, f).Bool(Acc.FrierBusy(f) ? !f.IsFilled : f.IsFilled).Float(f.OilWear);
        internal static void WMicrowave(Writer w, MicrowaveStand m) => Rec(w, AK.Microwave, m).Float(Acc.MicroTime(m));
        internal static void WSprinkler(Writer w, FireSprinkler s) => Rec(w, AK.Sprinkler, s).Bool(s.SprinklerActive);
        internal static void WFire(Writer w, Fire f) => Rec(w, AK.Fire, f).Bool(f.IsBurning);
        internal static void WLid(Writer w, GrillLid l) => Rec(w, AK.Lid, l).Bool(l.IsOpen);
        internal static void WPizza(Writer w, PizzaOven p) => Rec(w, AK.PizzaOven, p).Float(p.CurrentFuel);
        internal static void WCharcoal(Writer w, BBQGrillCharcoal c) => Rec(w, AK.Charcoal, c).Bool(c.IsGrillLit).Bool(c.IsSmoldering).Float(c.TimeLeft);
        internal static void WExt(Writer w, Extinguisher e) => Rec(w, AK.Extinguisher, e).Bool(e.StopFireActive);
        internal static void WKTimer(Writer w, KitchenTimer k) => Rec(w, AK.KitchenTimer, k).Bool(k.IsCountingDown).Float(k.RemainingTime);

        internal static void Send(Action<Writer> write)
        {
            var w = Wire.Begin(ApplianceMsg.State);
            write(w);
            Session.SendAll(w);
        }

        internal static bool IsExtinguisherPart(Component c) => c.GetComponentInParent<Extinguisher>(true) != null;

        // ------------------------------------------------------------------ host: clocks, fire, joiners

        private static void PollFires()
        {
            var fm = WIUtils.TemporalSingleton<FireManager>.Me;
            var fires = fm != null ? Acc.Fires(fm) : null;
            if (fires == null) return;
            Writer w = null;
            foreach (var f in fires)
            {
                if (f == null) continue;
                bool b = f.IsBurning;
                fireState.TryGetValue(f, out bool was);
                if (was == b) continue;
                fireState[f] = b;
                WFire(w ??= Wire.Begin(ApplianceMsg.State), f);
            }
            if (w != null) Session.SendAll(w);
        }

        // Things that run on their own clock drift apart; the host's values win.
        private static void HostPeriodic()
        {
            if (Session.Players.Count < 2) return;
            var w = Wire.Begin(ApplianceMsg.State);
            foreach (var t in All<TimerComponent>()) if (t.IsCountingDown) WTimer(w, t);
            foreach (var f in All<FrierHeater>()) WFrier(w, f);
            foreach (var p in All<PizzaOven>()) WPizza(w, p);
            foreach (var c in All<BBQGrillCharcoal>()) if (c.IsGrillLit) WCharcoal(w, c);
            foreach (var k in All<KitchenTimer>()) if (k.IsCountingDown) WKTimer(w, k);
            foreach (var m in All<MicrowaveStand>()) WMicrowave(w, m);
            if (w.Length > Wire.HeaderSize) Session.SendAll(w);
        }

        // The save restores switches, doors and drawers by game ids that collide (and skips id 0), a set but
        // stopped timer not at all, sprinklers never, and fires by colliding ids: send the joiner all of it.
        private static void SendFull(Peer p)
        {
            var w = Wire.Begin(ApplianceMsg.State);
            foreach (var s in All<Switch>())
            {
                if (s is Door d) WDoor(w, d);
                else if (s is Drawer dr) WDrawer(w, dr, wantDrawer.TryGetValue(dr, out bool o) || lastDrawer.TryGetValue(dr, out o) ? o : dr.IsDrawerOpen);
                else WSwitch(w, s, false);
            }
            foreach (var r in All<SwitchCustomRotable>()) WRotable(w, r);
            foreach (var t in All<TimerComponent>()) WTimer(w, t);
            foreach (var f in All<FrierHeater>()) WFrier(w, f);
            foreach (var l in All<GrillLid>()) WLid(w, l);
            foreach (var o in All<PizzaOven>()) WPizza(w, o);
            foreach (var c in All<BBQGrillCharcoal>()) WCharcoal(w, c);
            foreach (var s in All<FireSprinkler>()) if (!IsExtinguisherPart(s)) WSprinkler(w, s);
            var fm = WIUtils.TemporalSingleton<FireManager>.Me;
            var fires = fm != null ? Acc.Fires(fm) : null;
            if (fires != null) foreach (var f in fires) if (f != null) WFire(w, f);
            foreach (var k in All<KitchenTimer>()) WKTimer(w, k);
            // Last: switch replays above may have added microwave time.
            foreach (var m in All<MicrowaveStand>()) WMicrowave(w, m);
            Session.SendTo(p.Slot, w);
            Log.Info($"Appliances: sent {p} the kitchen state ({w.Length / 1024} KB)");
        }

        // ------------------------------------------------------------------ apply

        private static void OnState(Reader r)
        {
            bool host = Session.IsHost;
            while (!r.AtEnd)
            {
                var kind = (AK)r.Byte();
                long key = r.Long();
                switch (kind)
                {
                    case AK.Switch:
                    {
                        int mode = r.Int(); bool clicked = r.Bool();
                        Apply<Switch>(key, s =>
                        {
                            // Only the microwave's stop button acts in OnClick alone; other OnClick listeners
                            // (dough/kneading machines, tutorials) would duplicate work on every peer.
                            if (mode < 0 || mode > s.modeCount) return;
                            if (clicked && MicroStops().Contains(s)) Acc.SwitchOnClick(s)?.Invoke();
                            // A broken or repairing stand is locked here: refuse the switch-on, and the host puts the sender's copy back.
                            if (s.LockState && mode != 0 && Wear.StandDown(s)) { if (host) Send(w => WSwitch(w, s, false)); return; }
                            if (s.Mode != mode) s.SetMode(mode, force: true);
                        });
                        break;
                    }
                    case AK.Door:
                    {
                        bool open = r.Bool(); int mode = r.Int();
                        Apply<Door>(key, d =>
                        {
                            if (mode < 0 || mode > d.modeCount) return;
                            if (d.IsOpen != open) Acc.DoorDo(d, open);
                            if (d.Mode != mode) d.SetMode(mode, force: true);
                        });
                        break;
                    }
                    case AK.Drawer:
                    {
                        bool open = r.Bool();
                        Apply<Drawer>(key, d => wantDrawer[d] = open);
                        break;
                    }
                    case AK.Rotable:
                    {
                        int idx = r.Int();
                        Apply<SwitchCustomRotable>(key, x => { if (x.CurrentRotationIndex != idx && x.Angles != null && idx >= 0 && idx < x.Angles.Count) x.ChangeMode(true, idx); });
                        break;
                    }
                    case AK.Timer:
                    {
                        float time = r.Float(); bool counting = r.Bool();
                        if (!Finite(time)) break;
                        Apply<TimerComponent>(key, t =>
                        {
                            if (t.IsCountingDown == counting && Mathf.Abs(t.RemainingTime - time) < 0.25f) return;
                            t.ResetCounting(time);
                            if (!counting && t.IsCountingDown) Acc.TimerSetCounting.Invoke(t, new object[] { false });
                        });
                        break;
                    }
                    case AK.Frier:
                    {
                        bool filled = r.Bool(); float wear = r.Float();
                        if (!Finite(wear)) break;
                        Apply<FrierHeater>(key, f =>
                        {
                            f.OilWear = wear;
                            if (Acc.FrierBusy(f) || f.IsFilled == filled) return;
                            if (filled) f.StartFillingByOil(); else f.StartDumping();
                        });
                        break;
                    }
                    case AK.Microwave:
                    {
                        float time = r.Float();
                        if (!host && Finite(time)) Apply<MicrowaveStand>(key, m => { if (Mathf.Abs(Acc.MicroTime(m) - time) > 0.25f) Acc.MicroTime(m) = time; });
                        break;
                    }
                    case AK.Sprinkler:
                    {
                        bool active = r.Bool();
                        if (!host) Apply<FireSprinkler>(key, s =>
                        {
                            if (s.SprinklerActive == active) return;
                            if (active) s.ActivateSprinkler(); else s.DeactivateSprinkler();
                        });
                        break;
                    }
                    case AK.Fire:
                    {
                        bool burning = r.Bool();
                        if (!host) Apply<Fire>(key, f =>
                        {
                            if (f.IsBurning == burning) return;
                            f.IsBurning = burning;
                            if (burning) { f.Play(); if (f.Particle != null) f.Particle.Play(); }
                            else f.Stop();
                        });
                        break;
                    }
                    case AK.Lid:
                    {
                        bool open = r.Bool();
                        Apply<GrillLid>(key, l =>
                        {
                            if (l.IsOpen == open) return;
                            l.LoadLidRotation(open);
                            Acc.LidChanged(l)?.Invoke(open);
                        });
                        break;
                    }
                    case AK.PizzaOven:
                    {
                        float fuel = r.Float();
                        if (!Finite(fuel)) break;
                        Apply<PizzaOven>(key, p => { if (Mathf.Abs(p.CurrentFuel - fuel) > 0.01f) p.SetFuel(fuel); });
                        break;
                    }
                    case AK.Charcoal:
                    {
                        bool lit = r.Bool(); bool smolder = r.Bool(); float timer = r.Float();
                        if (!Finite(timer)) break;
                        Apply<BBQGrillCharcoal>(key, c =>
                        {
                            if (c.IsGrillLit != lit) { if (lit) c.IgniteGrill(); else Acc.CharcoalOut(c); }
                            if (!lit) return;
                            if (!smolder && c.IsSmoldering) c.RefuelGrill();
                            Acc.CharcoalTimer(c) = timer;
                        });
                        break;
                    }
                    case AK.Extinguisher:
                    {
                        bool on = r.Bool();
                        Apply<Extinguisher>(key, e => { if (e.StopFireActive != on) Acc.ExtSet(e, on); });
                        break;
                    }
                    case AK.KitchenTimer:
                    {
                        bool counting = r.Bool(); float time = r.Float();
                        if (!Finite(time)) break;
                        Apply<KitchenTimer>(key, k =>
                        {
                            if (counting) { k.RemainingTime = time; if (!k.IsCountingDown) Acc.KtStart(k); }
                            else if (k.IsCountingDown || k.IsRinging) k.EndRinging();
                        });
                        break;
                    }
                    case AK.DoorBreak:
                        Apply<DoorDestruction>(key, d => d.Set(Destroyed: true));
                        break;
                    default:
                        Log.Warn($"Appliances: unknown record {(byte)kind}; rest of the message dropped");
                        return;
                }
            }
        }

        private static void Apply<T>(long key, Action<T> a) where T : Component
        {
            try
            {
                var t = Resolve<T>(key);
                if (t == null) { Log.Debug($"Appliances: no {typeof(T).Name} with key {key:X}"); return; }
                a(t);
            }
            catch (Exception e) { Guard.Report($"Appliances.Apply {typeof(T).Name}", e); }
        }

        private static HashSet<Switch> MicroStops() =>
            microStops ??= new HashSet<Switch>(All<MicrowaveStand>().Select(m => m.stopSwitch).Where(s => s != null));

        // A drawer mid-tween can't take another Open/Close (it would move twice), so the wanted state waits.
        private static void ReconcileDrawers()
        {
            if (wantDrawer.Count == 0) return;
            foreach (var kv in wantDrawer.ToList())
            {
                var d = kv.Key;
                if (d != null && Acc.DrawerTween(d) != null) continue;
                wantDrawer.Remove(d);
                if (d == null) continue;
                applying = true;
                try
                {
                    if (kv.Value && !d.IsDrawerOpen) d.Open(false);
                    else if (!kv.Value && d.IsDrawerOpen)
                    {
                        // The closer's game found nothing in the way; what is in the way here (another player's held pot) mustn't refuse it.
                        Acc.DrawerInvalid(d)?.Clear();
                        d.Close();
                    }
                }
                catch (Exception e) { Guard.Report("Appliances.Drawer", e); }
                finally { applying = false; }
            }
        }

        // ------------------------------------------------------------------ patches: local changes out

        [HarmonyPatch(typeof(Switch), nameof(Switch.Start))]
        private static class SwitchStartPatch
        {
            // Start's coroutine sets Mode = startMode at the end of the first frame: scene setup, not a player.
            static void Postfix(Switch __instance) { if (Session.Active) Starting[__instance] = Time.frameCount; }
        }

        [HarmonyPatch(typeof(Switch), nameof(Switch.ProcessClick))]
        private static class SwitchClickPatch
        {
            static void Prefix(Switch __instance) => Clicking = __instance;
            static void Finalizer() => Clicking = null; // runs even if an OnClick listener throws
        }

        [HarmonyPatch(typeof(Switch), nameof(Switch.SetMode))]
        private static class SwitchSetModePatch
        {
            static void Prefix(Switch __instance, out int __state) => __state = __instance.Mode;
            static void Postfix(Switch __instance, int __state)
            {
                try
                {
                    if (!Live || ClientFireManager || __instance is Drawer) return;
                    if (Starting.TryGetValue(__instance, out int f) && Time.frameCount - f <= 1) return;
                    // Doors change Mode several times per click (and Auto bumps it after Do): send once, at the end of the frame.
                    if (__instance is Door d) { DirtyDoors.Add(d); return; }
                    bool clicked = Clicking == __instance;
                    if (__instance.Mode == __state && !clicked) return;
                    Send(w => WSwitch(w, __instance, clicked));
                }
                catch (Exception e) { Guard.Report("Appliances.SetMode", e); }
            }
        }

        [HarmonyPatch(typeof(Door), "Do")]
        private static class DoorDoPatch
        {
            static void Postfix(Door __instance) { if (Live) DirtyDoors.Add(__instance); }
        }

        // A door knocked off its hinges (a thrown item, the Chaos Tool, leaning on it) breaks on every peer;
        // whoever broke it owns the falling door. Without this the other copies keep a working door that the
        // breaker no longer has, and that door's open/close records find nothing there.
        [HarmonyPatch(typeof(DoorDestruction), nameof(DoorDestruction.Set))]
        private static class DoorBreakPatch
        {
            static void Prefix(DoorDestruction __instance, bool Destroyed, bool ___broken)
            {
                // The host also rolls hinge wear while applying another player's door (Wear.HingePatch).
                if (!(Live || Wear.HostHingeRoll) || !Destroyed || ___broken) return;
                try { Movables.OnLocalPush(__instance.gameObject); Send(w => Rec(w, AK.DoorBreak, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.DoorBreak", e); }
            }
        }

        // Each breakable door clones itself as an inactive spare for repairs. The spare would take a lazy id
        // from this machine's own range, so its records (once repaired) would never match: id it by its place.
        [HarmonyPatch(typeof(DoorDestruction), "CreateWorkingDoor")]
        private static class DoorSparePatch
        {
            static void Postfix(DoorDestruction __instance)
            {
                var dm = Session.Active && __instance.workingCopy != null ? __instance.workingCopy.GetComponent<DummyMovable>() : null;
                if (dm != null) dm.GlobalId = Movables.SceneId(dm);
            }
        }

        [HarmonyPatch(typeof(Drawer), nameof(Drawer.Open))]
        private static class DrawerOpenPatch
        {
            static void Postfix(Drawer __instance, bool whenLoaded)
            {
                try
                {
                    if (Session.Active) lastDrawer[__instance] = true;
                    if (!whenLoaded && Live) Send(w => WDrawer(w, __instance, true));
                }
                catch (Exception e) { Guard.Report("Appliances.DrawerOpen", e); }
            }
        }

        [HarmonyPatch(typeof(Drawer), nameof(Drawer.Close))]
        private static class DrawerClosePatch
        {
            // Close does nothing when an item doesn't fit; only a close that happens is sent.
            static void Prefix(Drawer __instance, out bool __state) => __state = Session.Active && __instance.ValidateItems();
            static void Postfix(Drawer __instance, bool __state)
            {
                try
                {
                    if (!__state) return;
                    lastDrawer[__instance] = false;
                    if (Live) Send(w => WDrawer(w, __instance, false));
                }
                catch (Exception e) { Guard.Report("Appliances.DrawerClose", e); }
            }
        }

        [HarmonyPatch]
        private static class RotablePatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SwitchCustomRotable), nameof(SwitchCustomRotable.ChangeMode));
                yield return AccessTools.Method(typeof(SwitchCustomRotable), nameof(SwitchCustomRotable.TurnOff));
                yield return AccessTools.Method(typeof(SwitchCustomRotable), nameof(SwitchCustomRotable.TurnOn));
            }
            static void Prefix(SwitchCustomRotable __instance, out int __state) => __state = __instance.CurrentRotationIndex;
            static void Postfix(SwitchCustomRotable __instance, int __state)
            {
                try { if (Live && __instance.CurrentRotationIndex != __state) Send(w => WRotable(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.Rotable", e); }
            }
        }

        [HarmonyPatch]
        private static class TimerPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(TimerComponent), "Set", new[] { typeof(bool) });
                yield return AccessTools.Method(typeof(TimerComponent), nameof(TimerComponent.ResetCounting));
                yield return AccessTools.Method(typeof(TimerComponent), nameof(TimerComponent.StartCounting));
            }
            static void Postfix(TimerComponent __instance) { if (Live) DirtyTimers.Add(__instance); }
        }

        [HarmonyPatch]
        private static class FrierPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(FrierHeater), nameof(FrierHeater.StartFillingByOil));
                yield return AccessTools.Method(typeof(FrierHeater), nameof(FrierHeater.StartDumping));
            }
            static void Postfix(FrierHeater __instance)
            {
                try { if (Live) Send(w => WFrier(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.Frier", e); }
            }
        }

        [HarmonyPatch(typeof(GrillLid), nameof(GrillLid.OnLeftClick))]
        private static class LidPatch
        {
            static void Postfix(GrillLid __instance)
            {
                try { if (Live) Send(w => WLid(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.Lid", e); }
            }
        }

        [HarmonyPatch]
        private static class PizzaFuelPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(PizzaOven), nameof(PizzaOven.AddFuel));
                yield return AccessTools.Method(typeof(PizzaOven), nameof(PizzaOven.SetFuel));
            }
            // AddFuel also burns fuel every frame (negative): only wood added by a player is news.
            static void Postfix(PizzaOven __instance, float count, MethodBase __originalMethod)
            {
                try { if (Live && (count > 0f || __originalMethod.Name == nameof(PizzaOven.SetFuel))) Send(w => WPizza(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.PizzaOven", e); }
            }
        }

        [HarmonyPatch]
        private static class CharcoalPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BBQGrillCharcoal), nameof(BBQGrillCharcoal.IgniteGrill));
                yield return AccessTools.Method(typeof(BBQGrillCharcoal), nameof(BBQGrillCharcoal.RefuelGrill));
                yield return AccessTools.Method(typeof(BBQGrillCharcoal), "ExtinguishGrill");
            }
            static void Postfix(BBQGrillCharcoal __instance)
            {
                try { if (Live) Send(w => WCharcoal(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.Charcoal", e); }
            }
        }

        [HarmonyPatch(typeof(Extinguisher), "Set", new[] { typeof(bool) })]
        private static class ExtinguisherPatch
        {
            // Every peer sprays from its copy (posed by Movables), so the host's copy puts out the host's fires.
            // Only the holder sends: a paused peer's Update also calls Set(false) on its copy.
            static void Prefix(Extinguisher __instance, out bool __state) => __state = __instance.StopFireActive;
            static void Postfix(Extinguisher __instance, bool __state)
            {
                try { if (Live && __instance.StopFireActive != __state && Game.KitchenServices.KitchenInput.IsInPlayerHand(__instance)) Send(w => WExt(w, __instance)); }
                catch (Exception e) { Guard.Report("Appliances.Extinguisher", e); }
            }
        }

        [HarmonyPatch]
        private static class KitchenTimerPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(KitchenTimer), "StartCountingDown");
                yield return AccessTools.Method(typeof(KitchenTimer), "EndCountingDown", new[] { typeof(bool) });
                yield return AccessTools.Method(typeof(KitchenTimer), nameof(KitchenTimer.EndRinging));
            }
            static void Postfix(KitchenTimer __instance, MethodBase __originalMethod, object[] __args)
            {
                try
                {
                    // Running out rings on every peer by itself; sending it would silence the others.
                    if (__originalMethod.Name == "EndCountingDown" && (bool)__args[0]) return;
                    if (Live) Send(w => WKTimer(w, __instance));
                }
                catch (Exception e) { Guard.Report("Appliances.KitchenTimer", e); }
            }
        }

        [HarmonyPatch]
        private static class SprinklerPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(FireSprinkler), nameof(FireSprinkler.ActivateSprinkler));
                yield return AccessTools.Method(typeof(FireSprinkler), nameof(FireSprinkler.DeactivateSprinkler));
            }
            static bool Prefix(FireSprinkler __instance, MethodBase __originalMethod, out bool __state)
            {
                __state = __instance.SprinklerActive;
                return !(ClientFireManager && __originalMethod.Name == nameof(FireSprinkler.ActivateSprinkler));
            }
            static void Postfix(FireSprinkler __instance, bool __state)
            {
                try
                {
                    if (Session.IsHost && Live && __instance.SprinklerActive != __state && !IsExtinguisherPart(__instance))
                        Send(w => WSprinkler(w, __instance));
                }
                catch (Exception e) { Guard.Report("Appliances.Sprinkler", e); }
            }
        }

        // ------------------------------------------------------------------ patches: fire is the host's

        internal static bool ClientWorld => Session.IsClient && Session.WorldReady;

        [HarmonyPatch(typeof(Fire), nameof(Fire.Update))]
        private static class FireUpdatePatch
        {
            static bool Prefix() => !ClientWorld;
        }

        [HarmonyPatch(typeof(Fire), "OnTriggerEnter")]
        private static class FireIgnitePatch
        {
            static bool Prefix() => !ClientWorld;
        }

        // A client's FireManager still runs for the fire sound, but its sprinkler, light and put-out decisions
        // are the host's, which arrive as records.
        [HarmonyPatch(typeof(FireManager), "Update")]
        private static class FireManagerPatch
        {
            static void Prefix() => ClientFireManager = ClientWorld;
            static void Finalizer() => ClientFireManager = false; // runs even if Update throws
        }

        [HarmonyPatch(typeof(ThermalAreaChecker), nameof(ThermalAreaChecker.StopFire))]
        private static class StopFirePatch
        {
            static bool Prefix() => !ClientFireManager;
        }
    }
}
