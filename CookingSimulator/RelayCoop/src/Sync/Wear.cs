using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.ChaosTool;
using HarmonyLib;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    internal static class WearMsg
    {
        public const Msg State = (Msg)81;      // host -> all, reliable: [key][hp][flags]... condition of stands and other breakables
        public const Msg Hit = (Msg)82;        // client -> host, reliable: [key][hp lost]... collision/shockwave damage this client's physics measured
        public const Msg Repair = (Msg)83;     // client -> host, host -> all, reliable: origin slot, key, company id, instant
        public const Msg RepairEnd = (Msg)84;  // client -> host (early stop), host -> all, reliable: key, hp
        public const Msg Fixture = (Msg)85;    // any -> all, reliable: [kind][key][payload]... a fixture broke where it was hit
    }

    internal enum FK : byte { Tv = 1, Light, Fan, Sign, Power, Glass, Crack, Balloon, Lamp }

    // Stand condition and breakable fixtures.
    // Condition (wear, breakdowns, hinge wear) is the host's: clients roll no wear or breakdowns, forward the hits
    // their physics measured, and show the host's HP. A repair starts where it was ordered and the host ends it.
    // A fixture (TV, ceiling light, fan, exit sign, fuse box, window, balloon, paper lamp) breaks where it was hit;
    // only that game sees the hit, because the others drive the thrown item from poses.
    public class Wear : Module
    {
        private const byte FDestroyed = 1, FLocked = 2, FNever = 4;
        private const float SendStep = 0.0025f;   // of MaxHP

        internal static bool HostHingeRoll;   // the host is rolling hinge wear (possibly inside another player's door record)
        private static readonly Dictionary<DestructibleBase, (float hp, byte flags)> sent = new();
        private static readonly HashSet<DestructibleBase> dirty = new();
        private static readonly Dictionary<DestructibleBase, float> hits = new();
        private static readonly Dictionary<DestructibleBase, Repairable> repOf = new();
        private static readonly Dictionary<LightDestruction, (bool remote, float at)> falling = new();   // remote: started by another player's record
        private float timer;

        private static readonly AccessTools.FieldRef<Repairable, Action> EndRepairEvent = AccessTools.FieldRefAccess<Repairable, Action>("OnEndRepair");
        private static readonly MethodInfo FillDisable = AccessTools.PropertyGetter(typeof(ActionDestructable), "DisableOnDestruction");
        private static readonly FieldInfo OnRepairEvent = AccessTools.Field(typeof(RepairMode), "OnRepair");
        private static readonly AccessTools.FieldRef<WindowController, List<Projector>> Projectors = AccessTools.FieldRefAccess<WindowController, List<Projector>>("spawnedProjectors");
        private static readonly Func<WindowController, Vector3, float, Quaternion, Projector> SpawnProjector =
            AccessTools.MethodDelegate<Func<WindowController, Vector3, float, Quaternion, Projector>>(AccessTools.Method(typeof(WindowController), "SpawnProjector", new[] { typeof(Vector3), typeof(float), typeof(Quaternion) }));
        private static readonly AccessTools.FieldRef<ExplodableBalloon, GameObject> BalloonTarget = AccessTools.FieldRefAccess<ExplodableBalloon, GameObject>("GameObjectToTurnOff");
        private static readonly Action<ExplodableBalloon> PopBalloon = AccessTools.MethodDelegate<Action<ExplodableBalloon>>(AccessTools.Method(typeof(ExplodableBalloon), "DestroyBalloon"));
        private static readonly AccessTools.FieldRef<LampDestruction, float> LampBlock = AccessTools.FieldRefAccess<LampDestruction, float>("blockDestroyTimer");
        private static readonly Action<LampDestruction> PopLamp = AccessTools.MethodDelegate<Action<LampDestruction>>(AccessTools.Method(typeof(LampDestruction), "DestroyLamp"));

        private static bool Live => Appliances.Live;
        // A client measuring damage itself (not while applying a record).
        private static bool Measuring => Session.IsClient && Session.WorldReady && !Session.ApplyingRemote;
        private static long KeyOf(Component c) => Appliances.KeyOf(c);
        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        public override void Init()
        {
            Session.On(WearMsg.State, OnState);
            Session.On(WearMsg.Hit, OnHit);
            Session.On(WearMsg.Repair, OnRepair);
            Session.On(WearMsg.RepairEnd, OnRepairEnd);
            Session.On(WearMsg.Fixture, OnFixture);
            Session.WorldEntered += Clear;
            Session.WorldExited += Clear;
            Session.PlayerReady += p => Guard.Run("Wear.SendFull", () => SendFull(p));
        }

        private static void Clear() { sent.Clear(); dirty.Clear(); hits.Clear(); repOf.Clear(); falling.Clear(); HostHingeRoll = false; }

        public override void Update()
        {
            if (!Session.IsHost || !Session.WorldReady || Session.Players.Count < 2) return;
            if ((timer += Time.unscaledDeltaTime) < 1f) return;
            timer = 0f;
            Writer w = null;
            foreach (var db in DestructibleBase.DestructibleBases)
            {
                if (db == null) continue;
                if (sent.TryGetValue(db, out var s) && s.flags == Flags(db) && Mathf.Abs(s.hp - db.CurrentHP) < db.MaxHP * SendStep) continue;
                WState(w ??= Wire.Begin(WearMsg.State), db);
            }
            if (w != null) Session.SendAll(w);
        }

        public override void LateUpdate()
        {
            if (dirty.Count > 0)
            {
                if (Session.IsHost && Session.WorldReady)
                {
                    var w = Wire.Begin(WearMsg.State);
                    foreach (var db in dirty) if (db != null) WState(w, db);
                    if (w.Length > Wire.HeaderSize) Session.SendAll(w);
                }
                dirty.Clear();
            }
            if (hits.Count > 0)
            {
                if (Session.IsClient && Session.WorldReady)
                {
                    var w = Wire.Begin(WearMsg.Hit);
                    foreach (var kv in hits) if (kv.Key != null) w.Long(KeyOf(kv.Key)).Float(kv.Value);
                    if (w.Length > Wire.HeaderSize) Session.SendToHost(w);
                }
                hits.Clear();
            }
        }

        // ------------------------------------------------------------------ condition

        internal static Repairable Rep(DestructibleBase db)
        {
            if (repOf.Count == 0)
                foreach (var x in UnityEngine.Object.FindObjectsByType<Repairable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (x.destructibleBase != null) repOf[x.destructibleBase] = x;
            if (!repOf.TryGetValue(db, out var r)) repOf[db] = r = db.GetComponent<Repairable>();
            return r;
        }

        // A switch of a stand that is broken or under repair (both lock it). Machines that lock their own switch while
        // they work (kneading machine, fryer basket) don't count: their remote switch records must still go through.
        internal static bool StandDown(Switch s)
        {
            var ad = ActionDestructable.ActionDestructables.FirstOrDefault(a => a != null && a.Actions.Contains(s));
            var db = ad != null ? ad.destructibleBase : null;
            if (db == null) return false;
            var r = Rep(db);
            return db.IsDestroyed || (r != null && r.DuringRepair);
        }

        private static byte Flags(DestructibleBase db)
        {
            var r = Rep(db);
            int f = db.IsDestroyed ? FDestroyed : 0;
            if (r != null && r.LockedByStandStartState) f |= FLocked;
            if (r != null && r.NeverRepaired) f |= FNever;
            return (byte)f;
        }

        private static void WState(Writer w, DestructibleBase db)
        {
            byte f = Flags(db);
            w.Long(KeyOf(db)).Float(db.CurrentHP).Byte(f);
            sent[db] = (db.CurrentHP, f);
        }

        // A joiner's save restores condition by game ids that were never checked for clashes, and not the career
        // start locks (they are set at a new game only): send it all.
        private static void SendFull(Peer p)
        {
            var w = Wire.Begin(WearMsg.State);
            foreach (var db in DestructibleBase.DestructibleBases) if (db != null) WState(w, db);
            Session.SendTo(p.Slot, w);

            // Fans share one save id and the exit sign and fuse box aren't saved; balloons and paper lamps neither.
            // Lights are left out: their save puts them where they fell, and another fall would move them again.
            var f = Wire.Begin(WearMsg.Fixture);
            foreach (var tv in All<TVDestruction>()) if ((tv.Broken || tv.IsBruised) && !tv.IsBeingRepaired) WFix(f, FK.Tv, KeyOf(tv)).Bool(tv.Broken);
            foreach (var fan in All<FanDestruction>()) if (fan.Broken) WFix(f, FK.Fan, KeyOf(fan));
            foreach (var s in All<SimpleDestruction>()) if (s.Broken) WFix(f, FK.Sign, KeyOf(s));
            for (int g = 0; g < PowerDestruction.groupIsDestroyed.Length; g++) if (PowerDestruction.groupIsDestroyed[g]) WFix(f, FK.Power, 0).Int(g);
            foreach (var b in All<ExplodableBalloon>()) if (!BalloonOf(b).activeSelf) WFix(f, FK.Balloon, KeyOf(b));
            foreach (var l in All<LampDestruction>()) if (!LampOf(l).activeSelf) WFix(f, FK.Lamp, KeyOf(l));
            if (f.Length > Wire.HeaderSize) Session.SendTo(p.Slot, f);
            Log.Info($"Wear: sent {p} the condition of {DestructibleBase.DestructibleBases.Count} breakables");
        }

        private static void OnState(Reader r)
        {
            if (!Session.IsClient || r.Origin != 0) return;   // the host's alone; the host forwards a client's Route.All copy
            while (!r.AtEnd)
            {
                long key = r.Long(); float hp = r.Float(); byte f = r.Byte();
                var db = Finite(hp) ? Appliances.Resolve<DestructibleBase>(key) : null;
                if (db != null) Guard.Run("Wear.State", () => ApplyState(db, hp, f));
            }
        }

        private static void ApplyState(DestructibleBase db, float hp, byte f)
        {
            var rep = Rep(db);
            if (rep != null) { rep.LockedByStandStartState = (f & FLocked) != 0; rep.NeverRepaired = (f & FNever) != 0; }
            // A repair runs its own HP climb on every copy; the host's end (RepairEnd) settles it.
            bool repairing = rep != null && rep.DuringRepair;
            if (!repairing && db.CurrentHP != hp)
            {
                bool lower = hp < db.CurrentHP;
                db.CurrentHP = hp;
                db.UpdateState();
                if (lower) Compound(db);
            }
            bool destroyed = (f & FDestroyed) != 0;
            if (destroyed && !db.IsDestroyed) Break(db);
            else if (!destroyed && db.IsDestroyed && !repairing) Unbreak(db, rep);
        }

        private static void Break(DestructibleBase db)
        {
            var ad = db.GetComponent<ActionDestructable>();
            if (ad == null) { db.Destroy(); return; }
            FillDisable.Invoke(ad, null);   // SetBreak reads the list Start fills, and a joiner can get here first
            ad.SetBreak();
        }

        // What the end of a repair does, for a stand the host fixed without a repair this copy saw.
        private static void Unbreak(DestructibleBase db, Repairable rep)
        {
            if (rep != null) EndRepairEvent(rep)?.Invoke();
            else { var ad = db.GetComponent<ActionDestructable>(); if (ad != null) ad.OnRepairEnd(); }
            db.IsDestroyed = false;
            Game.KitchenServices.Stands.UpdateStandState(rep != null ? rep.gameObject : db.gameObject, StandState.Fixed);
            db.UpdateState();
        }

        // A stool's parts follow its HP. The loose part itself comes as a spawn from the game whose hit broke it off.
        private static void Compound(DestructibleBase db)
        {
            foreach (var c in db.GetComponentsInChildren<CompoundDestructible>(true))
            {
                if (c.destructibleBase != db) continue;
                int before = Detached(c);
                c.InitializeFromSave();
                if (Detached(c) <= before) continue;
                // As the game does when a part breaks off.
                Game.SaveLoadManager.UnregisterFromSave(c);
                var dm = c.GetComponent<DummyMovable>();
                if (dm != null) Game.SaveLoadManager.UnregisterFromSave(dm);
            }
        }

        internal static int Detached(CompoundDestructible c) =>
            (Traverse.Create(c).Field("destructibleCompoundParts").GetValue() as IList)?.Cast<object>()
                .Count(p => p != null && Traverse.Create(p).Property("DetachPerformed").GetValue<bool>()) ?? 0;

        private static void AddHit(DestructibleBase db, float before)
        {
            float lost = before - db.CurrentHP;
            if (lost > 0f) hits[db] = hits.TryGetValue(db, out var h) ? h + lost : lost;
        }

        private static void OnHit(Reader r)
        {
            if (!Session.IsHost) return;
            while (!r.AtEnd)
            {
                long key = r.Long(); float lost = r.Float();
                var db = Finite(lost) && lost > 0f ? Appliances.Resolve<DestructibleBase>(key) : null;
                if (db == null) continue;
                Guard.Run("Wear.Hit", () =>
                {
                    db.CurrentHP -= Mathf.Min(lost, db.MaxHP);
                    db.UpdateState();
                    Compound(db);
                    dirty.Add(db);
                });
            }
        }

        // ------------------------------------------------------------------ repairs

        private static void OnRepair(Reader rd)
        {
            int origin = rd.Byte(); long key = rd.Long(); int company = rd.Int(); bool instant = rd.Bool();
            if (Session.IsClient && rd.Origin != 0) return;
            // A client can't speak for another, nor pick an instant repair: only Sandbox has one (FasterRepairs is StartRepair's own).
            if (Session.IsHost) { origin = rd.Origin; instant = Singleton<GameManager>.Me.GameState.HasFlag(GameState.Sandbox); }
            if (origin == Session.LocalSlot) return;
            var db = Appliances.Resolve<DestructibleBase>(key);
            var r = db != null ? Rep(db) : null;
            var list = Singleton<RepairCompanyList>.Me;
            var mode = Singleton<RepairMode>.Me;
            var co = list != null ? list.AvibleCompany.FirstOrDefault(c => c != null && c.ID == company) : null;
            int idx = co != null ? list.AvibleCompany.IndexOf(co) : -1;
            if (r == null || mode == null || idx < 0 || idx >= mode.CountOfRepair.Length) { Log.Warn($"Wear: repair of {key:X} by P{origin + 1} not applied (stand {r != null}, company {company})"); return; }
            if (Session.IsHost && r.LockedByStandStartState)
            {
                // Not unlocked in this career yet: the client's copy still had it open. Put its copy back.
                Log.Warn($"Wear: P{origin + 1} repaired a stand that is still locked; undoing it there");
                Session.SendTo(origin, Wire.Begin(WearMsg.RepairEnd).Long(key).Float(db.CurrentHP));
                var w = Wire.Begin(WearMsg.State);
                WState(w, db);
                Session.SendTo(origin, w);
                return;
            }
            // Before applying: an instant repair here sends its end (RepairEndPatch), which must come after the start.
            if (Session.IsHost) Session.SendAll(Wire.Begin(WearMsg.Repair).Byte((byte)origin).Long(key).Int(company).Bool(instant));
            Guard.Run("Wear.Repair", () =>
            {
                // The counts balance: StopRepair and InstantRepair take one off again.
                if (instant)
                {
                    if (!db.IsDestroyed && db.CurrentHP >= db.MaxHP) return;
                    mode.CountOfRepair[idx]++;
                    r.SelectedCompany = co;
                    r.InstantRepair();
                }
                else if (!r.DuringRepair)
                {
                    mode.CountOfRepair[idx]++;
                    r.StartRepair(co);
                    r.SelectedCompany = co;
                }
                else return;
                // The quests count repairs through this event, which only the clicking game raised.
                var ws = Session.IsHost ? r.GetComponent<WorkStand>() : null;
                if (ws != null) (OnRepairEvent?.GetValue(null) as Action<int>)?.Invoke(ws.id);
            });
        }

        private static void OnRepairEnd(Reader rd)
        {
            long key = rd.Long(); float hp = rd.Float();
            if (Session.IsClient && rd.Origin != 0) return;
            var db = Appliances.Resolve<DestructibleBase>(key);
            var r = db != null ? Rep(db) : null;
            if (r == null || !Finite(hp)) return;
            Guard.Run("Wear.RepairEnd", () =>
            {
                if (r.DuringRepair) r.StopRepair();   // on the host this sends the end to everyone (RepairEndPatch)
                else if (db.IsDestroyed && Session.IsClient) Unbreak(db, r);
                if (Session.IsClient) { db.CurrentHP = hp; db.UpdateState(); }
            });
        }

        // ------------------------------------------------------------------ fixtures

        private static Writer WFix(Writer w, FK k, long key) => w.Byte((byte)k).Long(key);

        private static void SendFix(FK k, long key, Action<Writer> extra = null)
        {
            var w = WFix(Wire.Begin(WearMsg.Fixture), k, key);
            extra?.Invoke(w);
            Session.SendAll(w);
        }

        internal static GameObject BalloonOf(ExplodableBalloon b) => BalloonTarget(b) != null ? BalloonTarget(b) : b.gameObject;
        internal static GameObject LampOf(LampDestruction l) => l.GameObjectToTurnOff != null ? l.GameObjectToTurnOff : l.gameObject;

        private static T[] All<T>() where T : Component =>
            UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        internal static WindowGlass Glass(int id)
        {
            var wc = WindowController.Me;
            return wc != null && wc.glasses != null ? wc.glasses.FirstOrDefault(g => g != null && g.id == id) : null;
        }

        // A TV under a ceiling light that another player's record dropped breaks here too, at the end of the fall.
        private static bool Falling(LightDestruction l) => falling.TryGetValue(l, out var f) && Time.unscaledTime - f.at < 10f;

        private static bool UnderRemoteFall(TVDestruction tv) =>
            falling.Any(kv => kv.Value.remote && Falling(kv.Key) && kv.Key != null && kv.Key.TelevisonToDestroy != null && Array.IndexOf(kv.Key.TelevisonToDestroy, tv) >= 0);

        private static void OnFixture(Reader r)
        {
            while (!r.AtEnd)
            {
                var k = (FK)r.Byte();
                long key = r.Long();
                switch (k)
                {
                    case FK.Tv:
                    {
                        bool destroy = r.Bool();
                        // A second bruise would break it: only move it forward.
                        Do<TVDestruction>(key, t => { if (!t.Broken && (destroy || !t.IsBruised)) t.Set(destroy); });
                        break;
                    }
                    case FK.Light:
                        Do<LightDestruction>(key, l => { if (!l.Broken) l.Destruct(); });
                        break;
                    case FK.Fan:
                        Do<FanDestruction>(key, f => { if (!f.Broken) f.Destruct(); });
                        break;
                    case FK.Sign:
                        Do<SimpleDestruction>(key, s => { if (!s.Broken) s.Set(true); });
                        break;
                    case FK.Power:
                    {
                        int g = r.Int();
                        Guard.Run("Wear.Power", () =>
                        {
                            var pd = UnityEngine.Object.FindAnyObjectByType<PowerDestruction>();
                            if (pd == null || g < 0 || g >= PowerDestruction.groupIsDestroyed.Length || pd.Smoking == null || g >= pd.Smoking.Length || PowerDestruction.groupIsDestroyed[g]) return;
                            pd.Set(true, g);
                            var pm = TemporalSingleton<PowerManager>.Me;
                            if (pm != null) pm.SwitchOffAndLock();   // as the fuse box does
                        });
                        break;
                    }
                    case FK.Glass:
                    {
                        var dir = r.Vec3();
                        Guard.Run("Wear.Glass", () => { var g = Glass((int)key); if (g != null && !g.Broken && Finite(dir)) g.Break(dir); });
                        break;
                    }
                    case FK.Crack:
                    {
                        int times = r.Int(); var pos = r.Vec3(); float fov = r.Float(); var rot = r.Quat();
                        Guard.Run("Wear.Crack", () =>
                        {
                            var wc = WindowController.Me;
                            var g = Glass((int)key);
                            // The game draws at most three cracks per pane; that also caps what a client can add to the save.
                            if (wc == null || g == null || times <= g.TimesHit || times > 3 || !Finite(pos) || !(fov > 0f && fov < 180f)
                                || !Finite(rot.x) || !Finite(rot.y) || !Finite(rot.z) || !Finite(rot.w)) return;
                            g.TimesHit = times;
                            Projectors(wc).Add(SpawnProjector(wc, pos, fov, rot.normalized));
                        });
                        break;
                    }
                    case FK.Balloon:
                        Do<ExplodableBalloon>(key, b => { if (BalloonOf(b).activeSelf) PopBalloon(b); });
                        break;
                    case FK.Lamp:
                        Do<LampDestruction>(key, l => { if (LampOf(l).activeSelf) { LampBlock(l) = -1f; PopLamp(l); } });
                        break;
                    default:
                        Log.Warn($"Wear: unknown fixture record {(byte)k}; rest of the message dropped");
                        return;
                }
            }
        }

        private static void Do<T>(long key, Action<T> a) where T : Component
        {
            try
            {
                var t = Appliances.Resolve<T>(key);
                if (t == null) { Log.Debug($"Wear: no {typeof(T).Name} with key {key:X}"); return; }
                a(t);
            }
            catch (Exception e) { Guard.Report($"Wear.{typeof(T).Name}", e); }
        }

        // ------------------------------------------------------------------ patches: condition

        // Wear and the breakdown roll: the host's (its HP comes as State records).
        [HarmonyPatch(typeof(ActionDestructable), "Update")]
        private static class WearTickPatch
        {
            static bool Prefix() => !GameFlow.ClientWorld;
        }

        // A breakdown goes out at once, not with the next once-a-second update.
        [HarmonyPatch(typeof(ActionDestructable), nameof(ActionDestructable.SetBreak))]
        private static class BreakPatch
        {
            static void Postfix(ActionDestructable __instance)
            {
                try { if (Session.IsHost && Session.WorldReady && __instance.destructibleBase != null) dirty.Add(__instance.destructibleBase); }
                catch (Exception e) { Guard.Report("Wear.Break", e); }
            }
        }

        // Every door record replays the door on every copy; only the host wears the hinge and rolls the break.
        [HarmonyPatch(typeof(HingeDestructable), nameof(HingeDestructable.OnActionDoor))]
        private static class HingePatch
        {
            static bool Prefix()
            {
                if (GameFlow.ClientWorld) return false;
                HostHingeRoll = Session.IsHost && Session.WorldReady;
                return true;
            }
            static void Finalizer() => HostHingeRoll = false;
        }

        // Thrown items and pushes hit a stand only in the game that moves them; the client tells the host.
        [HarmonyPatch]
        private static class HitPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(DestructibleBase), nameof(DestructibleBase.CollisionEnter), new[] { typeof(Collision) });
                yield return AccessTools.Method(typeof(DestructibleBase), nameof(DestructibleBase.CollisionEnter), new[] { typeof(Rigidbody), typeof(Vector3) });
            }
            static bool Prefix(DestructibleBase __instance, object[] __args, out float __state)
            {
                __state = __instance.CurrentHP;
                try
                {
                    // A body another player owns hits here as a driven copy (a dynamic stool still feels it): its owner's game measures that hit.
                    var rb = __args[0] is Collision c ? c.rigidbody : __args[0] as Rigidbody;
                    if (Session.Active && rb != null && !Movables.AllowBreak(MovableBackup.TryGetComponent<IMovable>(rb.gameObject))) return false;
                }
                catch (Exception e) { Guard.Report("Wear.Hit", e); }
                return true;
            }
            static void Postfix(DestructibleBase __instance, float __state)
            {
                try { if (Measuring) AddHit(__instance, __state); }
                catch (Exception e) { Guard.Report("Wear.Hit", e); }
            }
        }

        [HarmonyPatch(typeof(ShockwaveChaosToolMode), "ProcessColliders")]
        private static class ShockwavePatch
        {
            static void Prefix(out Dictionary<DestructibleBase, float> __state)
            {
                __state = null;
                try
                {
                    if (!Measuring) return;
                    __state = new Dictionary<DestructibleBase, float>();
                    foreach (var db in DestructibleBase.DestructibleBases) if (db != null) __state[db] = db.CurrentHP;
                }
                catch (Exception e) { Guard.Report("Wear.Shockwave", e); }
            }
            static void Postfix(Dictionary<DestructibleBase, float> __state)
            {
                try { if (__state != null) foreach (var kv in __state) if (kv.Key != null) AddHit(kv.Key, kv.Value); }
                catch (Exception e) { Guard.Report("Wear.Shockwave", e); }
            }
        }

        // ------------------------------------------------------------------ patches: repairs

        // Both repair buttons (and the career unlock) end here; the cash was already forwarded by GameFlow.
        [HarmonyPatch(typeof(RepairMode), "StartRepair", new[] { typeof(Repairable) })]
        private static class RepairStartPatch
        {
            static void Postfix(Repairable r)
            {
                try
                {
                    if (!Live || r == null || r.destructibleBase == null || r.SelectedCompany == null) return;
                    var w = Wire.Begin(WearMsg.Repair).Byte((byte)Session.LocalSlot).Long(KeyOf(r.destructibleBase)).Int(r.SelectedCompany.ID).Bool(!r.DuringRepair);
                    if (Session.IsHost) Session.SendAll(w); else Session.SendToHost(w);
                }
                catch (Exception e) { Guard.Report("Wear.RepairStart", e); }
            }
        }

        // The host ends every repair, its own applies included; a client sends only its early stop (TryStopRepair).
        [HarmonyPatch]
        private static class RepairEndPatch
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Repairable), nameof(Repairable.StopRepair));
                yield return AccessTools.Method(typeof(Repairable), nameof(Repairable.InstantRepair));
            }
            static void Postfix(Repairable __instance, MethodBase __originalMethod)
            {
                try
                {
                    var db = __instance.destructibleBase;
                    if (!Session.Active || !Session.WorldReady || db == null) return;
                    var w = Wire.Begin(WearMsg.RepairEnd).Long(KeyOf(db)).Float(db.CurrentHP);
                    if (Session.IsHost) Session.SendAll(w);
                    else if (Live && __originalMethod.Name == nameof(Repairable.StopRepair)) Session.SendToHost(w);
                }
                catch (Exception e) { Guard.Report("Wear.RepairEnd", e); }
            }
        }

        // A client's repair climbs to full and waits there for the host's end.
        [HarmonyPatch(typeof(Repairable), "CheckFinishConditions")]
        private static class FinishPatch
        {
            static bool Prefix() => !GameFlow.ClientWorld;
        }

        // ------------------------------------------------------------------ patches: fixtures

        [HarmonyPatch(typeof(TVDestruction), nameof(TVDestruction.Set))]
        private static class TvPatch
        {
            static void Prefix(TVDestruction __instance, bool IsDestroyed, bool ___broken)
            {
                try
                {
                    if (!Live || !__instance.enabled || ___broken || UnderRemoteFall(__instance)) return;
                    bool destroy = IsDestroyed || __instance.IsBruised;
                    if (destroy) Movables.OnLocalPush(__instance.gameObject);   // the breaker owns the falling TV
                    SendFix(FK.Tv, KeyOf(__instance), w => w.Bool(destroy));
                }
                catch (Exception e) { Guard.Report("Wear.Tv", e); }
            }
        }

        [HarmonyPatch(typeof(LightDestruction), nameof(LightDestruction.Destruct))]
        private static class LightPatch
        {
            // broken is only set when the fall ends: a second Destruct meanwhile (a record, the Chaos Tool) would start a second fall.
            static bool Prefix(LightDestruction __instance, bool ___broken)
            {
                if (!Session.Active) return true;
                try
                {
                    if (___broken || Falling(__instance)) return false;
                    falling[__instance] = (Appliances.Quiet, Time.unscaledTime);
                    if (Live) SendFix(FK.Light, KeyOf(__instance));
                }
                catch (Exception e) { Guard.Report("Wear.Light", e); }
                return true;
            }
        }

        [HarmonyPatch(typeof(FanDestruction), nameof(FanDestruction.Destruct))]
        private static class FanPatch
        {
            static bool Prefix(FanDestruction __instance)
            {
                if (!Session.Active) return true;
                try
                {
                    if (__instance.Broken) return false;   // it has no guard: a second Destruct would throw the fallen fan up again
                    if (Live) { Movables.OnLocalPush(__instance.gameObject); SendFix(FK.Fan, KeyOf(__instance)); }
                }
                catch (Exception e) { Guard.Report("Wear.Fan", e); }
                return true;
            }
        }

        [HarmonyPatch(typeof(SimpleDestruction), nameof(SimpleDestruction.Set))]
        private static class SignPatch
        {
            static void Prefix(SimpleDestruction __instance, bool IsDestroyed, bool ___broken)
            {
                try
                {
                    if (!Live || !IsDestroyed || ___broken || !__instance.enabled) return;
                    Movables.OnLocalPush(__instance.gameObject);
                    SendFix(FK.Sign, KeyOf(__instance));
                }
                catch (Exception e) { Guard.Report("Wear.Sign", e); }
            }
        }

        [HarmonyPatch(typeof(PowerDestruction), nameof(PowerDestruction.Set))]
        private static class PowerPatch
        {
            static void Prefix(int idGroup)
            {
                try
                {
                    var g = PowerDestruction.groupIsDestroyed;
                    if (Live && idGroup >= 0 && idGroup < g.Length && !g[idGroup]) SendFix(FK.Power, 0, w => w.Int(idGroup));
                }
                catch (Exception e) { Guard.Report("Wear.Power", e); }
            }
        }

        [HarmonyPatch(typeof(WindowGlass), nameof(WindowGlass.Break))]
        private static class GlassPatch
        {
            static void Prefix(WindowGlass __instance, Vector3 direction)
            {
                try { if (Live && !__instance.Broken) SendFix(FK.Glass, __instance.id, w => w.Vec3(direction)); }
                catch (Exception e) { Guard.Report("Wear.Glass", e); }
            }
        }

        [HarmonyPatch(typeof(WindowController), "SpawnProjector", new[] { typeof(WindowGlass), typeof(Vector3), typeof(float) })]
        private static class CrackPatch
        {
            static void Postfix(WindowGlass glass, List<Projector> ___spawnedProjectors)
            {
                try
                {
                    if (!Live || glass == null || ___spawnedProjectors == null || ___spawnedProjectors.Count == 0) return;
                    var p = ___spawnedProjectors[___spawnedProjectors.Count - 1];
                    if (p != null) SendFix(FK.Crack, glass.id, w => w.Int(glass.TimesHit).Vec3(p.transform.position).Float(p.fieldOfView).Quat(p.transform.localRotation));
                }
                catch (Exception e) { Guard.Report("Wear.Crack", e); }
            }
        }

        [HarmonyPatch(typeof(ExplodableBalloon), "DestroyBalloon")]
        private static class BalloonPatch
        {
            static void Prefix(ExplodableBalloon __instance)
            {
                try { if (Live && BalloonOf(__instance).activeSelf) SendFix(FK.Balloon, KeyOf(__instance)); }
                catch (Exception e) { Guard.Report("Wear.Balloon", e); }
            }
        }

        [HarmonyPatch(typeof(LampDestruction), "DestroyLamp")]
        private static class LampPatch
        {
            static void Prefix(LampDestruction __instance, float ___blockDestroyTimer)
            {
                try { if (Live && ___blockDestroyTimer < 0f && LampOf(__instance).activeSelf) SendFix(FK.Lamp, KeyOf(__instance)); }
                catch (Exception e) { Guard.Report("Wear.Lamp", e); }
            }
        }
    }
}
