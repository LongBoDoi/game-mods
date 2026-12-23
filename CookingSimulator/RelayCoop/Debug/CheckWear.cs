using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using WIUtils;
using Object = UnityEngine.Object;

namespace RelayCoop
{
    // Two-copy check for Sync/Wear.cs (start both with -relaycoop-check-wear). The host wears, breaks and repairs
    // stands and breaks each kind of fixture through the game's own calls, then tells the client what it should now
    // see. Then the client turns on a locked switch, opens a worn door, hits a stand and orders a repair, and the
    // host checks those. Each copy logs "SelfTest PASS/FAIL/SKIP: ..." and finally "SelfTest DONE wear".
    public class CheckWear : Module
    {
        private const Msg Expect = (Msg)192;
        private enum K : byte { All = 1, Db, Lock, Tv, Broken, Power, Glass, Gone, HostDone, ClientDone }

        private bool enabled;
        private static float startAt = -1f;
        private static bool started;

        public override void Init()
        {
            enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-relaycoop-check-wear") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (startAt < 0f) startAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { startAt = -1f; started = false; };
            Log.Info("CheckWear: armed");
        }

        public override void Update()
        {
            if (!enabled || started || startAt < 0f || !Session.IsHost || !Session.WorldReady || Time.unscaledTime < startAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(HostRun());
        }

        // ------------------------------------------------------------------ helpers

        private static void Pass(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");
        private static Writer W(K k) => Wire.Begin(Expect).Byte((byte)k);
        private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        private static long Key(Component c) => Appliances.KeyOf(c);
        private static T[] All<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        private static void Later(float wait, Func<(bool ok, string what)> check) => Plugin.Instance.StartCoroutine(LaterRun(wait, check));
        private static IEnumerator LaterRun(float wait, Func<(bool ok, string what)> check)
        {
            yield return Wait(wait);
            (bool ok, string what) res;
            try { res = check(); } catch (Exception e) { res = (false, $"check threw {e.Message}"); }
            Pass(res.ok, res.what);
        }

        private static Switch SwitchOf(ActionDestructable a) =>
            a.Actions.OfType<Switch>().FirstOrDefault(s => s != null && s.modeCount >= 1 && !(s is Door) && !(s is Drawer));

        // Working stands with a repair spot and a switch, in the same order on both copies.
        private static List<ActionDestructable> Stands() =>
            Object.FindObjectsByType<ActionDestructable>(FindObjectsSortMode.None)
                .Where(a => a.enabled && a.destructibleBase != null && !a.destructibleBase.IsDestroyed && SwitchOf(a) != null
                            && Wear.Rep(a.destructibleBase) is Repairable r && !r.DuringRepair && !r.LockedByStandStartState)
                .OrderBy(a => Key(a.destructibleBase)).ToList();

        private static CompoundDestructible CompoundOf(DestructibleBase db) =>
            db.GetComponentsInChildren<CompoundDestructible>(true).FirstOrDefault(c => c.destructibleBase == db);

        private static Rigidbody Heavy() =>
            Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
                .Where(x => x.mass > Constants.Me.MassNeededToMakeDamage && Movables.AllowBreak(MovableBackup.TryGetComponent<IMovable>(x.gameObject)))   // only the owner's hits count (Wear.HitPatch)
                .OrderBy(x => x.mass).FirstOrDefault();

        // What a thrown item does on impact (DestructibleBase.CollisionEnter), sized to take about this share of the HP.
        private static void Hit(DestructibleBase db, Rigidbody rb, float share)
        {
            float v = Mathf.Max(Constants.Me.PowerNeededToMakeDamage + 0.5f, db.CurrentHP * share / (rb.mass * Mathf.Max(db.damagePerHitMultipler, 0.0001f)));
            db.CollisionEnter(rb, Vector3.up * v);
        }

        private static void SendDb(DestructibleBase db, string name)
        {
            var r = Wear.Rep(db);
            var comp = CompoundOf(db);
            Session.SendAll(W(K.Db).Long(Key(db)).Float(db.CurrentHP).Bool(db.IsDestroyed).Bool(r != null && r.DuringRepair).Int(comp != null ? Wear.Detached(comp) : -1).Str(name));
        }

        private static void SendLock(Switch s, int mode, string name) => Session.SendAll(W(K.Lock).Long(Key(s)).Bool(s.LockState).Int(mode).Str(name));

        private static int ProjectorCount(WindowController wc) => (Traverse.Create(wc).Field("spawnedProjectors").GetValue() as IList)?.Count ?? -1;

        // ------------------------------------------------------------------ host

        private static IEnumerator HostRun()
        {
            Log.Info("CheckWear: host starts");

            // 0) what the joiner loaded: every condition, broken flag and career lock
            var dbs = DestructibleBase.DestructibleBases.Where(d => d != null).ToList();
            var all = W(K.All).Int(dbs.Count);
            foreach (var d in dbs) { var rep = Wear.Rep(d); all.Long(Key(d)).Float(d.CurrentHP).Bool(d.IsDestroyed).Bool(rep != null && rep.LockedByStandStartState); }
            Session.SendAll(all);
            yield return Wait(4f);

            var stands = Stands();
            var a = stands.ElementAtOrDefault(0);
            var b = stands.ElementAtOrDefault(1);
            var mode = Singleton<RepairMode>.Me;
            if (a == null) Skip("stand wear, breakdown and repair", "no working stand with a switch here");
            else
            {
                var db = a.destructibleBase;
                var r = Wear.Rep(db);
                var sw = SwitchOf(a);
                string n = a.name;
                // 1) wear, as ActionDestructable.Update takes it off
                db.CurrentHP = db.MaxHP * 0.6f;
                yield return Wait(2.5f);
                SendDb(db, $"{n} worn to 60 %");
                yield return Wait(3f);
                // 2) a breakdown
                a.SetBreak();
                yield return Wait(1f);
                SendDb(db, $"{n} broke down");
                SendLock(sw, -1, $"{n} switch locked after the breakdown");
                yield return Wait(3f);
                // 3) a repair ordered on the phone (what the click does, without the charge)
                if (mode == null) Skip("repair", "no RepairMode here");
                else
                {
                    mode.StartRepair(r, withoutChangeCash: true);
                    yield return Wait(2f);
                    SendDb(db, $"{n} repair ordered by the host");
                    yield return Wait(3f);
                    if (r.DuringRepair)
                    {
                        r.StopRepair();
                        yield return Wait(1.5f);
                        SendDb(db, $"{n} repair ended by the host");
                        SendLock(sw, -1, $"{n} switch unlocked after the repair");
                        yield return Wait(3f);
                    }
                }
            }
            // The client turns on its switch and repairs it.
            if (b == null) Skip("stand broken for the client's checks", "no second working stand with a switch here");
            else
            {
                b.SetBreak();
                yield return Wait(1f);
                SendDb(b.destructibleBase, $"{b.name} broke down");
                yield return Wait(3f);
            }

            // 4) a stool hit hard loses a part
            var stool = DestructibleBase.DestructibleBases.FirstOrDefault(d => d != null && d.enabled && d.CurrentHP > 0f && CompoundOf(d) != null);
            var heavy = Heavy();
            if (stool == null || heavy == null) Skip("stool part breaking off", stool == null ? "no stool here" : "no body heavy enough to hit it");
            else
            {
                float before = stool.CurrentHP;
                Hit(stool, heavy, 0.9f);
                Pass(stool.CurrentHP < before, $"{stool.name}: the host's hit takes HP: {before:0} -> {stool.CurrentHP:0}");
                yield return Wait(2.5f);
                SendDb(stool, $"{stool.name} hit hard by the host");
                yield return Wait(3f);
            }

            // 5) the TV: bruised, then knocked off the wall
            var tv = All<TVDestruction>().FirstOrDefault(t => t.enabled && t.gameObject.activeInHierarchy && !t.Broken && !t.IsBruised);
            if (tv == null) Skip("TV bruise and break", "no whole TV here");
            else
            {
                tv.Set(IsDestroyed: false);
                yield return Wait(1f);
                Session.SendAll(W(K.Tv).Long(Key(tv)).Bool(tv.IsBruised).Bool(tv.Broken).Str("TV bruised"));
                yield return Wait(2.5f);
                tv.Set(IsDestroyed: true);
                yield return Wait(1f);
                Session.SendAll(W(K.Tv).Long(Key(tv)).Bool(tv.IsBruised).Bool(tv.Broken).Str("TV knocked off the wall"));
                yield return Wait(2.5f);
            }

            // 6) ceiling light, fan, exit sign (what their hit counters do on the last hit)
            var light = All<LightDestruction>().FirstOrDefault(l => l.enabled && l.gameObject.activeInHierarchy && !l.Broken);
            if (light == null) Skip("ceiling light falls", "no ceiling light here");
            else { light.Destruct(); Session.SendAll(W(K.Broken).Byte((byte)FK.Light).Long(Key(light)).Float(8f).Str("ceiling light fell")); yield return Wait(9f); }

            var fan = All<FanDestruction>().FirstOrDefault(f => f.enabled && f.gameObject.activeInHierarchy && !f.Broken && f.GetComponent<DummyMovable>() != null);
            if (fan == null) Skip("ceiling fan falls", "no fan here");
            else { fan.Destruct(); Session.SendAll(W(K.Broken).Byte((byte)FK.Fan).Long(Key(fan)).Float(2f).Str("ceiling fan fell")); yield return Wait(3f); }

            var sign = All<SimpleDestruction>().FirstOrDefault(s => s.enabled && s.gameObject.activeInHierarchy && !s.Broken);
            if (sign == null) Skip("exit sign falls", "no sign here");
            else { sign.Set(IsDestroyed: true); Session.SendAll(W(K.Broken).Byte((byte)FK.Sign).Long(Key(sign)).Float(2f).Str("exit sign fell")); yield return Wait(3f); }

            // 7) the fuse box (what PowerDestructionBox does when hit)
            var pd = Object.FindAnyObjectByType<PowerDestruction>();
            int g = -1;
            if (pd != null && pd.Smoking != null)
                for (int i = 0; i < PowerDestruction.groupIsDestroyed.Length && i < pd.Smoking.Length; i++) if (!PowerDestruction.groupIsDestroyed[i] && pd.Smoking[i] != null) { g = i; break; }
            if (g < 0) Skip("fuse box cuts a light group", pd == null ? "no fuse box here" : "every group already out");
            else
            {
                pd.Set(true, g);
                var pm = TemporalSingleton<PowerManager>.Me;
                if (pm != null) pm.SwitchOffAndLock();
                Session.SendAll(W(K.Power).Int(g).Str($"fuse box cut light group {g}"));
                yield return Wait(3f);
            }

            // 8) a window: a crack (what ReportHit does for a light hit), then the pane breaks
            var wc = WindowController.Me;
            var glass = wc != null && wc.glasses != null ? wc.glasses.FirstOrDefault(x => x != null && !x.Broken && x.TimesHit < 3) : null;
            if (glass == null) Skip("window crack and break", "no whole window here");
            else
            {
                glass.TimesHit++;
                AccessTools.Method(typeof(WindowController), "SpawnProjector", new[] { typeof(WindowGlass), typeof(Vector3), typeof(float) }).Invoke(wc, new object[] { glass, glass.transform.position, 1f });
                yield return Wait(1f);
                Session.SendAll(W(K.Glass).Int(glass.id).Bool(false).Int(glass.TimesHit).Int(ProjectorCount(wc)).Str("window cracked"));
                yield return Wait(2.5f);
                glass.Break(glass.transform.forward);
                yield return Wait(1f);
                Session.SendAll(W(K.Glass).Int(glass.id).Bool(true).Int(glass.TimesHit).Int(ProjectorCount(wc)).Str("window broke"));
                yield return Wait(2.5f);
            }

            // 9) a balloon and a paper lamp pop
            var balloon = All<ExplodableBalloon>().FirstOrDefault(x => Wear.BalloonOf(x).activeInHierarchy);
            if (balloon == null) Skip("balloon pops", "no balloon here (event decorations only)");
            else
            {
                AccessTools.Method(typeof(ExplodableBalloon), "DestroyBalloon").Invoke(balloon, null);
                Session.SendAll(W(K.Gone).Byte((byte)FK.Balloon).Long(Key(balloon)).Str("balloon popped"));
                yield return Wait(3f);
            }
            var lamp = All<LampDestruction>().FirstOrDefault(x => Wear.LampOf(x).activeInHierarchy);
            if (lamp == null) Skip("paper lamp pops", "no paper lamp here");
            else
            {
                Traverse.Create(lamp).Field("blockDestroyTimer").SetValue(-1f);
                AccessTools.Method(typeof(LampDestruction), "DestroyLamp").Invoke(lamp, null);
                Session.SendAll(W(K.Gone).Byte((byte)FK.Lamp).Long(Key(lamp)).Str("paper lamp popped"));
                yield return Wait(3f);
            }

            Skip("hinge break rolled by the host inside another player's door record", "the roll is random; the client checks it rolls nothing itself");
            Session.SendAll(W(K.HostDone).Long(b != null ? Key(b.destructibleBase) : 0L));
            Log.Info("CheckWear: host done, client's turn");
        }

        // ------------------------------------------------------------------ client

        private static IEnumerator ClientRun(long bKey)
        {
            yield return null;   // out of the message handler, so what we do here is sent
            Log.Info("CheckWear: client starts");
            var bdb = bKey != 0 ? Appliances.Resolve<DestructibleBase>(bKey) : null;
            var b = bdb != null ? bdb.GetComponent<ActionDestructable>() : null;

            // a) a switch-on of a broken stand (a record racing the breakdown) is turned back off by the host
            var sw = b != null ? SwitchOf(b) : null;
            if (sw == null || !sw.LockState) Skip("locked switch refused", sw == null ? "no broken stand from the host" : "its switch isn't locked here");
            else
            {
                sw.SetMode(1, force: true);
                yield return Wait(3f);
                Pass(sw.Mode == 0, $"{b.name}: the client's switch-on of the broken stand is turned back off: mode here {sw.Mode}");
                SendLock(sw, 0, $"{b.name}: the client's switch-on of the broken stand is refused");
                yield return Wait(3f);
            }

            // b) door hinges: only the host wears them and rolls the break
            var hinge = All<HingeDestructable>().FirstOrDefault(h => h.enabled && !h.IsBeingRepaired && h.destructibleBase != null);
            if (hinge == null) Skip("client rolls no hinge wear", "no breakable door here");
            else
            {
                float before = hinge.destructibleBase.CurrentHP;
                hinge.OnActionDoor();
                Pass(hinge.destructibleBase.CurrentHP == before, $"client rolls no hinge wear on {hinge.name}: hp {before:0} -> {hinge.destructibleBase.CurrentHP:0}");
            }

            // c) a hit measured here reaches the host
            var c = Stands().FirstOrDefault(x => x.destructibleBase != bdb);
            var heavy = Heavy();
            if (c == null || heavy == null) Skip("client's hit reaches the host", c == null ? "no working stand" : "no body heavy enough");
            else
            {
                float before = c.destructibleBase.CurrentHP;
                Hit(c.destructibleBase, heavy, 0.2f);
                // An untaken hit would leave both copies equal and pass the comparison below without any sync.
                Pass(c.destructibleBase.CurrentHP < before, $"{c.name}: the client's hit takes HP here: {before:0} -> {c.destructibleBase.CurrentHP:0}");
                yield return Wait(3f);
                SendDb(c.destructibleBase, $"{c.name} hit by the client");
                yield return Wait(3f);
            }

            // d) the client orders the repair of the host's broken stand
            var r = bdb != null ? Wear.Rep(bdb) : null;
            var mode = Singleton<RepairMode>.Me;
            if (r == null || mode == null || !bdb.IsDestroyed) Skip("client's repair reaches the host", r == null ? "no broken stand from the host" : "the stand isn't broken here");
            else
            {
                mode.StartRepair(r, withoutChangeCash: true);
                yield return Wait(3f);
                SendDb(bdb, $"{b.name} repair ordered by the client");
                yield return Wait(3f);
            }

            Session.SendAll(W(K.ClientDone));
            Log.Info("SelfTest DONE wear");
        }

        // ------------------------------------------------------------------ checks

        private static void OnExpect(Reader r)
        {
            var k = (K)r.Byte();
            switch (k)
            {
                case K.All:
                {
                    int n = r.Int();
                    var recs = new List<(long key, float hp, bool dest, bool locked)>();
                    for (int i = 0; i < n; i++) recs.Add((r.Long(), r.Float(), r.Bool(), r.Bool()));
                    Later(1.5f, () =>
                    {
                        int missing = 0;
                        var diffs = new List<string>();
                        foreach (var x in recs)
                        {
                            var db = Appliances.Resolve<DestructibleBase>(x.key);
                            if (db == null) { missing++; continue; }
                            var rep = Wear.Rep(db);
                            bool during = rep != null && rep.DuringRepair;
                            bool locked = rep != null && rep.LockedByStandStartState;
                            if ((!during && Mathf.Abs(db.CurrentHP - x.hp) > Mathf.Max(db.MaxHP * 0.01f, 1f)) || db.IsDestroyed != x.dest || (rep != null && locked != x.locked))
                                diffs.Add($"{SceneKeys.Path(db)}: hp {x.hp:0} there, {db.CurrentHP:0} here; destroyed {x.dest}/{db.IsDestroyed}; locked {x.locked}/{locked}");
                        }
                        foreach (var d in diffs.Take(20)) Log.Warn("CheckWear: " + d);
                        return (missing == 0 && diffs.Count == 0, $"joiner's condition matches the host's: {recs.Count} breakables there, {missing} missing here, {diffs.Count} different");
                    });
                    break;
                }
                case K.Db:
                {
                    long key = r.Long(); float hp = r.Float(); bool dest = r.Bool(), dur = r.Bool(); int parts = r.Int(); string name = r.Str();
                    Later(1.5f, () =>
                    {
                        var db = Appliances.Resolve<DestructibleBase>(key);
                        if (db == null) return (false, $"{name}: missing here");
                        var rep = Wear.Rep(db);
                        bool during = rep != null && rep.DuringRepair;
                        var comp = CompoundOf(db);
                        int det = comp != null ? Wear.Detached(comp) : -1;
                        bool hpOk = during || dur || Mathf.Abs(db.CurrentHP - hp) <= Mathf.Max(db.MaxHP * 0.01f, 1f);
                        return (hpOk && db.IsDestroyed == dest && during == dur && det == parts,
                            $"{name}: there hp {hp:0} destroyed {dest} repairing {dur} parts off {parts}; here hp {db.CurrentHP:0} destroyed {db.IsDestroyed} repairing {during} parts off {det}");
                    });
                    break;
                }
                case K.Lock:
                {
                    long key = r.Long(); bool locked = r.Bool(); int mode = r.Int(); string name = r.Str();
                    Later(1.5f, () =>
                    {
                        var s = Appliances.Resolve<Switch>(key);
                        if (s == null) return (false, $"{name}: missing here");
                        return (s.LockState == locked && (mode < 0 || s.Mode == mode), $"{name}: there locked {locked}{(mode < 0 ? "" : " mode " + mode)}, here locked {s.LockState} mode {s.Mode}");
                    });
                    break;
                }
                case K.Tv:
                {
                    long key = r.Long(); bool bruised = r.Bool(), broken = r.Bool(); string name = r.Str();
                    Later(1.5f, () =>
                    {
                        var t = Appliances.Resolve<TVDestruction>(key);
                        if (t == null) return (false, $"{name}: missing here");
                        return (t.IsBruised == bruised && t.Broken == broken, $"{name}: there bruised {bruised} broken {broken}, here bruised {t.IsBruised} broken {t.Broken}");
                    });
                    break;
                }
                case K.Broken:
                {
                    var kind = (FK)r.Byte(); long key = r.Long(); float wait = r.Float(); string name = r.Str();
                    Later(wait, () =>
                    {
                        bool? broken = kind == FK.Light ? Appliances.Resolve<LightDestruction>(key)?.Broken
                            : kind == FK.Fan ? Appliances.Resolve<FanDestruction>(key)?.Broken
                            : Appliances.Resolve<SimpleDestruction>(key)?.Broken;
                        return (broken == true, $"{name} here too: {(broken == null ? "missing" : broken.Value ? "broken" : "whole")}");
                    });
                    break;
                }
                case K.Power:
                {
                    int g = r.Int(); string name = r.Str();
                    Later(1.5f, () => (g < PowerDestruction.groupIsDestroyed.Length && PowerDestruction.groupIsDestroyed[g], $"{name} here too"));
                    break;
                }
                case K.Glass:
                {
                    int id = r.Int(); bool broken = r.Bool(); int hits = r.Int(), count = r.Int(); string name = r.Str();
                    Later(1.5f, () =>
                    {
                        var gl = Wear.Glass(id);
                        if (gl == null) return (false, $"{name}: pane {id} missing here");
                        int here = ProjectorCount(WindowController.Me);
                        return (gl.Broken == broken && gl.TimesHit == hits && here == count,
                            $"{name}: there broken {broken} hits {hits} cracks {count}, here broken {gl.Broken} hits {gl.TimesHit} cracks {here}");
                    });
                    break;
                }
                case K.Gone:
                {
                    var kind = (FK)r.Byte(); long key = r.Long(); string name = r.Str();
                    Later(1.5f, () =>
                    {
                        GameObject target = null;
                        if (kind == FK.Balloon) { var x = Appliances.Resolve<ExplodableBalloon>(key); if (x != null) target = Wear.BalloonOf(x); }
                        else { var x = Appliances.Resolve<LampDestruction>(key); if (x != null) target = Wear.LampOf(x); }
                        return (target != null && !target.activeSelf, $"{name} here too: {(target == null ? "missing" : target.activeSelf ? "still whole" : "gone")}");
                    });
                    break;
                }
                case K.HostDone:
                {
                    long b = r.Long();
                    if (Session.IsClient) Plugin.Instance.StartCoroutine(ClientRun(b));
                    break;
                }
                case K.ClientDone:
                    if (Session.IsHost) Plugin.Instance.StartCoroutine(HostDone());
                    break;
            }
        }

        private static IEnumerator HostDone()
        {
            yield return Wait(4f);   // the client's last checks read at 1.5 s
            Log.Info("SelfTest DONE wear");
        }
    }
}
