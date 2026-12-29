using System.Collections;
using System.Linq;
using CS.ChaosTool;
using HarmonyLib;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Check of PhysicsFx for two copies (start both with -relaycoop-check-physics). The host goes once a client is
    // ready: gravity, Chaos Tool scale, a firecracker, a plate, a blowtorch, Chaos Tool shot and mode; the client then
    // breaks a plate (the host counts it) and accepts combat mode (the host stops saving). Each side does the real
    // thing through the game's own code and tells the other copy what it should now see; that copy logs
    // "SelfTest PASS/FAIL/SKIP: ..." and both end with "SelfTest DONE physics".
    public class CheckPhysics : Module
    {
        private const Msg Expect = (Msg)194;
        private enum Kind : byte { Gravity = 1, Scale, Exists, Lit, Exploded, Broken, Baseline, Locked, Torch, Mode, Shot, HostDone, ClientDone }

        private static bool enabled, started, done;
        private static float readyAt = -1f, baseline = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-physics") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            // The client goes once the host says it is done; this is only in case that never comes.
            Session.WorldEntered += () => { if (Session.IsClient) readyAt = Time.unscaledTime + 600f; };
            Session.PlayerReady += _ => { if (Session.IsHost && readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = done = false; };
            Log.Info("CheckPhysics: armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Session.IsHost ? Host() : Client());
        }

        private static void Send(Kind k, int id, string what, System.Action<Writer> extra = null)
        {
            var w = Wire.Begin(Expect).Byte((byte)k).Int(id);
            extra?.Invoke(w);
            Session.SendAll(w.Str(what));
        }

        private static void Result(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");
        private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);

        private static Vector3 Me => Player.Me != null ? Player.Me.transform.position : Vector3.zero;

        private static T Nearest<T>(System.Func<T, bool> ok) where T : MonoBehaviour =>
            Object.FindObjectsByType<T>(FindObjectsSortMode.None).Where(x => x.gameObject.activeInHierarchy && ok(x))
                .OrderBy(x => Vector3.Distance(x.transform.position, Me)).FirstOrDefault();

        // Loose on a counter, shared, nobody holding or moving it.
        private static bool Loose(IMovable m) => m.OwnerSpawnPoint != null && !(m.OwnerSpawnPoint is PlayerHandSpawnPoint)
            && Movables.HolderOf(m) < 0 && !m.IsMoving && Movables.SharedOwner(m) >= 0;

        private static SpawnPoint EmptySpot() => Nearest<SpawnPoint>(s => s.spawn == null && s.GetType() == typeof(SpawnPoint) && s.GetComponentInParent<IMovable>() == null);

        // ------------------------------------------------------------------ host

        private static IEnumerator Host()
        {
            Log.Info("CheckPhysics: host starts");
            yield return Gravity();
            yield return Scale();
            yield return Firecracker();
            yield return Break();
            yield return Torch();
            yield return Chaos();
            Skip("a Chaos Tool removed in a game without the DLC stays in the others' kitchens", "needs a copy without the Chaos Tool DLC");
            Skip("a lit firecracker handed to another player explodes in their game", "needs a second player's hands");
            Skip("a joiner sees no-gravity and lit blowtorches", "needs a third copy joining late");
            Send(Kind.HostDone, 0, "");
            // DONE comes when the client's part has been checked here (ClientDone), or after this long anyway.
            yield return Wait(120f);
            if (!done) { done = true; Log.Info("SelfTest DONE physics"); }
        }

        private static IEnumerator Gravity()
        {
            var pm = Singleton<PhysicManager>.Me;
            var gm = Singleton<GameManager>.Me;
            if (pm == null || gm == null || (gm.GameState & GameState.Sandbox) == 0 || (gm.GameState & GameState.Shelter) != 0)
            { Skip("no-gravity toggle", "not a Sandbox kitchen"); yield break; }
            var change = AccessTools.Method(typeof(PhysicManager), "ChangeGravity");
            if (pm.GravityState == GravityState.NoGravity) { change.Invoke(pm, new object[] { false }); yield return Wait(3f); }
            change.Invoke(pm, new object[] { false });   // what the gravity key does
            yield return Wait(1f);
            Send(Kind.Gravity, 0, "gravity off", w => w.Bool(true));
            yield return Wait(3f);
            change.Invoke(pm, new object[] { false });
            yield return Wait(0.5f);
            Send(Kind.Gravity, 0, "gravity back on", w => w.Bool(false));
            yield return Wait(5f);
        }

        private static IEnumerator Scale()
        {
            var sm = Object.FindObjectsByType<ScaleChaosToolMode>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => Traverse.Create(x).Field("objectsDataCollection").GetValue() != null);
            if (sm == null) { Skip("Chaos Tool scale", "no Chaos Tool here"); yield break; }
            var item = Nearest<ProductPart>(p => Loose(p) && p.PhysicsController != null);
            if (item == null) { Skip("Chaos Tool scale", "no loose ingredient on a counter"); yield break; }
            var tr = item.PhysicsController.transform;
            var before = tr.localScale;
            AccessTools.Method(typeof(ScaleChaosToolMode), "TryCollectData").Invoke(sm, new object[] { item });
            var grow = AccessTools.Method(typeof(ScaleChaosToolMode), "TryScaleObject");
            for (int i = 0; i < 10; i++) { grow.Invoke(sm, new object[] { item, ScaleChaosToolMode.ScaleMode.ScaleUp }); yield return null; }
            if ((tr.localScale - before).sqrMagnitude < 1e-8f) { Skip("Chaos Tool scale", $"{item.name} didn't grow (size limit)"); yield break; }
            yield return Wait(0.5f);
            Send(Kind.Scale, item.GlobalId, $"{item.name} grown by the Chaos Tool", w => w.Vec3(tr.localScale));
            yield return Wait(2.5f);
            sm.TryResetObjectScale(item);
            yield return Wait(0.5f);
            Send(Kind.Scale, item.GlobalId, $"{item.name} reset by the Chaos Tool", w => w.Vec3(tr.localScale));
            yield return Wait(2.5f);
        }

        private static IEnumerator Firecracker()
        {
            var spot = EmptySpot();
            if (spot == null) { Skip("firecracker", "no empty counter spot"); yield break; }
            Tool tool = null;
            try { tool = Game.KitchenServices.ObjectsFactory.CreateTool(18, spot, copy: false, pay: false); }   // what the Chaos Tool's firecracker mode makes
            catch (System.Exception e) { Log.Warn($"CheckPhysics: making a firecracker threw {e.Message}"); }
            var f = tool as global::Firecracker;
            if (f == null)
            {
                if (tool is IMovable other) Singleton<ActionsManager>.Me.Remove(other);
                Skip("firecracker", "no firecracker (tool 18) in this game");
                yield break;
            }
            yield return Wait(2.5f);
            int id = f.GlobalId;
            Send(Kind.Exists, id, "firecracker made on a counter");
            yield return Wait(2.5f);
            f.InitExplosion();   // what its special action does
            yield return Wait(0.5f);
            Send(Kind.Lit, id, "firecracker fuse lit");
            float fuse = Traverse.Create(f).Field("timeToExplosive").GetValue<float>();
            yield return Wait(fuse + 1.5f);
            Result(f == null, "firecracker exploded at its owner");
            Send(Kind.Exploded, id, "firecracker exploded");
            yield return Wait(3f);
        }

        // A plate on a counter shatters: the others see it go, with the same shards, thrown by the breaker.
        private static IEnumerator Break()
        {
            var plate = Nearest<Container>(c => Loose(c) && c.PhysicsController != null && c.PhysicsController.FracturedObject != null
                                               && !c.PhysicsController.FracturedObject.activeSelf && c.MovablesRecursive.Count == 0);
            if (plate == null) { Skip("plate shatters for everyone", "no empty breakable plate on a counter"); yield break; }
            Movables.LocalClaim(plate, false);
            yield return Wait(1.5f);
            if (Movables.OwnerOf(plate.GlobalId) != Session.LocalSlot) { Skip("plate shatters for everyone", "couldn't take the plate"); yield break; }
            int id = plate.GlobalId;
            string name = plate.name;
            PhysicsFx.LastShards.Clear();
            plate.PhysicsController.Break(null, 3f);   // what a hard hit does (Container.OnCollisionEnter)
            yield return Wait(1.5f);
            if (plate != null) { Skip("plate shatters for everyone", "the game didn't break it (unbreakable plates perk?)"); yield break; }
            var shards = PhysicsFx.LastShards.ToList();
            Send(Kind.Broken, id, name, w => { w.Int(shards.Count); foreach (var s in shards) w.Int(s); });
            yield return Wait(3f);
        }

        private static IEnumerator Torch()
        {
            var b = Nearest<Blowtorch>(x => Movables.SharedOwner(x) >= 0 && Movables.HolderOf(x) < 0);
            if (b == null)
            {
                var prefab = Resources.FindObjectsOfTypeAll<Blowtorch>().FirstOrDefault(x => !x.gameObject.scene.IsValid());
                var spot = EmptySpot();
                if (prefab != null && spot != null)
                {
                    try { b = Game.KitchenServices.ObjectsFactory.CreateTool(prefab.id, spot, copy: false, pay: false) as Blowtorch; }
                    catch (System.Exception e) { Log.Warn($"CheckPhysics: making a blowtorch threw {e.Message}"); }
                    yield return Wait(2.5f);
                }
            }
            if (b == null) { Skip("blowtorch flame", "no blowtorch here"); yield break; }
            AccessTools.Method(typeof(Blowtorch), "TurnOn").Invoke(b, null);   // what its special action does
            yield return Wait(0.5f);
            Send(Kind.Torch, b.GlobalId, "blowtorch lit", w => w.Bool(true));
            yield return Wait(2.5f);
            AccessTools.Method(typeof(Blowtorch), "TurnOff").Invoke(b, null);
            yield return Wait(0.5f);
            Send(Kind.Torch, b.GlobalId, "blowtorch off", w => w.Bool(false));
            yield return Wait(2.5f);
        }

        private static IEnumerator Chaos()
        {
            var tool = Nearest<ChaosTool>(x => Movables.SharedOwner(x) >= 0);
            if (tool == null) { Skip("Chaos Tool mode and shot shown to others", "no Chaos Tool here"); yield break; }
            // Re-entering its own (Off) mode only; a combat mode would take over our clicks.
            if (tool.CurrentMode != null && !tool.CurrentMode.CombatModeEnabled)
            {
                AccessTools.Method(typeof(ChaosTool), "ApplyCurrentMode").Invoke(tool, null);
                yield return Wait(0.5f);
                Send(Kind.Mode, tool.GlobalId, "Chaos Tool mode shown");
                yield return Wait(2f);
            }
            else Skip("Chaos Tool mode shown", "the tool is in a combat mode");
            var gun = tool.GetComponentsInChildren<BulletChaosToolMode>(true).FirstOrDefault();
            if (gun == null) { Skip("Chaos Tool shot shown", "no bullet mode on the tool"); yield break; }
            gun.HandleLeftClick(tool.transform.position + Vector3.up);   // a shot into the air: bullet, sound, hit flash, no effect
            yield return Wait(0.5f);
            Send(Kind.Shot, tool.GlobalId, "Chaos Tool shot shown");
            yield return Wait(2f);
        }

        // ------------------------------------------------------------------ client

        private static IEnumerator Client()
        {
            Log.Info("CheckPhysics: client starts");
            Send(Kind.Baseline, 0, "");
            yield return Wait(1f);
            yield return Break();
            ChaosTool.Active = true;   // what the combat-mode popup's Yes does
            yield return Wait(2f);
            Send(Kind.Locked, 0, "host stops saving after a client's Chaos Tool combat mode");
            yield return Wait(3f);
            ChaosTool.Active = false;
            Send(Kind.ClientDone, 0, "");
            Log.Info("SelfTest DONE physics");
        }

        // ------------------------------------------------------------------ checks

        private static void OnExpect(Reader r)
        {
            var kind = (Kind)r.Byte();
            int id = r.Int();
            int origin = r.Origin;
            switch (kind)
            {
                case Kind.Gravity:
                {
                    bool off = r.Bool(); string what = r.Str();
                    Check(() =>
                    {
                        var pm = Singleton<PhysicManager>.Me;
                        bool ok = pm != null && (pm.GravityState == GravityState.NoGravity) == off && (off ? Physics.gravity.sqrMagnitude < 1e-4f : Physics.gravity.y < -9f);
                        return (ok, $"{what}: here {pm?.GravityState}, gravity {Physics.gravity}");
                    }, off ? 1.5f : 4f);
                    break;
                }
                case Kind.Scale:
                {
                    var s = r.Vec3(); string what = r.Str();
                    Check(() =>
                    {
                        var m = Movables.Find(id);
                        var here = m?.PhysicsController != null ? m.PhysicsController.transform.localScale : Vector3.zero;
                        return (m != null && (here - s).magnitude < 1e-3f, $"{what}: scale {s} | here {(m == null ? "missing" : here.ToString())}");
                    });
                    break;
                }
                case Kind.Exists: { string what = r.Str(); Check(() => (Movables.Find(id) != null, $"{what}: here {(Movables.Find(id) == null ? "missing" : "too")}"), 2f); break; }
                case Kind.Lit:
                {
                    string what = r.Str();
                    Check(() =>
                    {
                        var f = Movables.Find(id) as global::Firecracker;
                        return (f != null && !PhysicsFx.CanExplode(f), $"{what}: here {(f == null ? "missing" : PhysicsFx.CanExplode(f) ? "not lit" : "lit")}");
                    }, 1f);
                    break;
                }
                case Kind.Exploded:
                {
                    string what = r.Str();
                    Check(() => (PhysicsFx.RemoteExplosions.Contains(id) && Movables.Find(id) == null,
                        $"{what} here too: blast {(PhysicsFx.RemoteExplosions.Contains(id) ? "seen" : "not seen")}, {(Movables.Find(id) == null ? "gone" : "still here")}"), 1f);
                    break;
                }
                case Kind.Broken:
                {
                    int n = r.Int();
                    var shards = new int[n];
                    for (int i = 0; i < n; i++) shards[i] = r.Int();
                    string name = r.Str();
                    Check(() =>
                    {
                        int have = shards.Count(s => Movables.Find(s) != null && Movables.OwnerOf(s) == origin);
                        bool gone = Movables.Find(id) == null;
                        return (gone && n > 0 && have == n, $"{name} shattered here too: {(gone ? "gone" : "still here")}, {have} of {n} shards here owned by P{origin + 1}");
                    }, 2f);
                    if (Session.IsHost && origin != 0 && baseline >= 0f)
                    {
                        float from = baseline;
                        baseline = -1f;
                        Check(() =>
                        {
                            float now = PlayerStats.Me != null ? PlayerStats.Me.dailyBrokenPlates : -1f;
                            return (Mathf.Approximately(now, from + 1f), $"P{origin + 1}'s broken plate counted in the host's day: {from} -> {now}");
                        }, 2.5f);   // DayEnd sends counters once a second
                    }
                    break;
                }
                case Kind.Baseline: r.Str(); if (Session.IsHost && PlayerStats.Me != null) baseline = PlayerStats.Me.dailyBrokenPlates; break;
                case Kind.Locked:
                {
                    string what = r.Str();
                    Check(() =>
                    {
                        bool on = ChaosTool.Active;
                        ChaosTool.Active = false;   // the check is over: let the host save again
                        return (on, $"{what}: saving {(on ? "off" : "still on")} here");
                    }, 1f);
                    break;
                }
                case Kind.Torch:
                {
                    bool on = r.Bool(); string what = r.Str();
                    Check(() =>
                    {
                        var b = Movables.Find(id) as Blowtorch;
                        return (b != null && b.IsActive == on, $"{what}: here {(b == null ? "missing" : b.IsActive ? "lit" : "off")}");
                    });
                    break;
                }
                case Kind.Mode: { string what = r.Str(); Check(() => (PhysicsFx.RemoteModes.Contains(id), $"{what}: {(PhysicsFx.RemoteModes.Contains(id) ? "shown" : "nothing")} here")); break; }
                case Kind.Shot: { string what = r.Str(); Check(() => (PhysicsFx.RemoteShots.Contains(id), $"{what}: {(PhysicsFx.RemoteShots.Contains(id) ? "shown" : "nothing")} here")); break; }
                case Kind.HostDone: r.Str(); if (Session.IsClient && !started) readyAt = Time.unscaledTime + 3f; break;
                case Kind.ClientDone:
                    r.Str();
                    if (Session.IsHost) Plugin.Instance.StartCoroutine(Done());
                    break;
            }
        }

        private static IEnumerator Done()
        {
            yield return Wait(3f);   // the client's last checks here finish first
            if (!done) { done = true; Log.Info("SelfTest DONE physics"); }
        }

        private static void Check(System.Func<(bool ok, string what)> check, float wait = 1.5f) => Plugin.Instance.StartCoroutine(CheckLater(check, wait));

        private static IEnumerator CheckLater(System.Func<(bool ok, string what)> check, float wait)
        {
            yield return Wait(wait);
            (bool ok, string what) res;
            try { res = check(); } catch (System.Exception e) { res = (false, $"check threw {e.Message}"); }
            Result(res.ok, res.what);
        }
    }
}
