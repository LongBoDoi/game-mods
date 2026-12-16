#pragma warning disable CS0618 // CreateProduct still takes the int ProductGroup.id
using System.Collections;
using System.Linq;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // End-to-end check for two copies on one PC (start both with -relaycoop-selftest). Once the kitchen is
    // shared, each copy does real things through the game's own code (pick up, put down, click a stove
    // knob) and then tells the other copy what it should now see. The other copy checks its own world and
    // logs "SelfTest PASS" or "SelfTest FAIL" per check. The host goes first, the client 25 s later.
    public class SelfTest : Module
    {
        private const Msg Expect = (Msg)150;
        private enum Kind : byte { Held = 1, At = 2, SwitchMode = 3, Exists = 4, Gone = 5, Near = 6, Temp = 7 }

        private bool enabled, started;
        private float readyAt = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-selftest") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.WorldEntered += () => { if (Session.IsClient) readyAt = Time.unscaledTime + 75f; };
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; };
            Log.Info("SelfTest: armed");
            CheckChunks();
        }

        // Chunk reassembly: a split message comes back whole; a chunk nested in a chunk is dropped.
        private static void CheckChunks()
        {
            var payload = new byte[300];
            for (int i = 0; i < payload.Length; i++) payload[i] = (byte)i;
            var msg = Wire.Begin(Msg.WorldData).Bytes(payload).ToArray();
            var peer = new Peer();
            byte[] Piece(byte[] whole, int off, int n) => Wire.Begin(Msg.Chunk).Int(whole.Length).Int(off).Bytes(whole, off, n).ToArray();
            Reader R(byte[] b) => new Reader(b, b.Length);

            int half = msg.Length / 2;
            byte[] first = Session.Reassemble(peer, R(Piece(msg, 0, half)));
            byte[] whole = Session.Reassemble(peer, R(Piece(msg, half, msg.Length - half)));
            bool split = first == null && whole != null && whole.SequenceEqual(msg);
            if (split) Log.Info("SelfTest PASS: chunked message reassembled"); else Log.Warn("SelfTest FAIL: chunked message reassembled");

            byte[] inner = Piece(msg, 0, msg.Length);
            bool nested = Session.Reassemble(new Peer(), R(Piece(inner, 0, inner.Length))) == null;
            if (nested) Log.Info("SelfTest PASS: nested chunk dropped"); else Log.Warn("SelfTest FAIL: nested chunk dropped");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Run());
        }

        private static void Send(Kind k, int id, string name, System.Action<Writer> extra = null)
        {
            var w = Wire.Begin(Expect).Byte((byte)k).Int(id);
            extra?.Invoke(w);
            Session.SendAll(w.Str(name));
        }

        // Host only: spawning, cutting, cooking, throwing and the bin.
        private static IEnumerator RunMore()
        {
            var me = Player.Me;
            var actions = Singleton<ActionsManager>.Me;
            var products = TemporalSingleton<ProductsManager>.Me;
            int pid = products?.Products?.Select(g => g.id).FirstOrDefault(id => products.GetProductTemplate(id) != null) ?? 0;
            bool sample = pid != 0;
            var spot = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
                .Where(x => x.spawn == null && x.GetType() == typeof(SpawnPoint) && x.gameObject.activeInHierarchy && x.GetComponentInParent<IMovable>() == null)
                .OrderBy(x => Vector3.Distance(x.transform.position, me.transform.position)).FirstOrDefault();
            if (products == null || !sample || spot == null) { Log.Warn($"SelfTest: can't run the extended checks here (products {products != null}, product id {pid}, spot {spot != null})"); yield break; }

            // 5) spawn a product on a counter (what buying does, without paying)
            // 5) take an ingredient from the nearest crate/shelf, the way a click does, and put it on a counter
            var fresh = new System.Collections.Generic.List<ProductPart>();
            foreach (var src in Object.FindObjectsByType<Product>(FindObjectsSortMode.None)
                         .Where(x => x.gameObject.activeInHierarchy && !(x is IMovable))
                         .OrderBy(x => Vector3.Distance(x.transform.position, me.transform.position)).Take(6))
            {
                try { src.OnLeftClick(); } catch (System.Exception e) { Log.Warn($"SelfTest: clicking {src.name} threw {e.Message}"); }
                yield return new WaitForSecondsRealtime(3f);
                if (me.HandSpawnPoint.spawn is ProductPart got) { fresh.Add(got); Log.Info($"SelfTest: took {got.name} from {src.name}"); break; }
                Log.Info($"SelfTest: {src.name} gave {(me.HandSpawnPoint.spawn == null ? "nothing" : me.HandSpawnPoint.spawn.gameObject.name)}");
                if (me.HandSpawnPoint.spawn != null) { actions.Drop(spot); yield return new WaitForSecondsRealtime(2f); }
            }
            if (fresh.Count > 0)
            {
                Send(Kind.Exists, fresh[0].GlobalId, fresh[0].name);
                actions.Drop(spot);
                yield return new WaitForSecondsRealtime(2.5f);
                Send(Kind.Near, fresh[0].GlobalId, fresh[0].name, w => w.Vec3(fresh[0].transform.position));
            }
            var part = fresh.FirstOrDefault();
            if (part == null) yield break;
            yield return new WaitForSecondsRealtime(2f);

            // 6) cut it in half
            int whole = part.GlobalId; string wholeName = part.name;
            System.Collections.Generic.List<ProductPart> halves = null;
            try { halves = part.KnifeCut(new Vector4(1f, 0f, 0f, 0f)); } catch (System.Exception e) { Log.Warn($"SelfTest: cut threw {e.Message}"); }
            yield return new WaitForSecondsRealtime(3f);
            Log.Info($"SelfTest: cut {wholeName} into {halves?.Count ?? 0}");
            if (halves != null && halves.Count > 0)
            {
                Send(Kind.Gone, whole, wholeName);
                foreach (var h in halves.Where(h => h != null)) Send(Kind.Exists, h.GlobalId, h.name);
                part = halves.First(h => h != null);
            }
            yield return new WaitForSecondsRealtime(2f);

            // 7) heat it (as a stove would) and check the temperature reaches the other copy
            part.PhysicsController.Temperature = 90f;
            yield return new WaitForSecondsRealtime(4f);
            Send(Kind.Temp, part.GlobalId, part.name, w => w.Float(part.Temperature));
            Log.Info($"SelfTest: heated {part.name}, now {part.Temperature:0.0} C");
            yield return new WaitForSecondsRealtime(2f);

            // 8) throw the other half and report where it lands
            var other = halves?.Skip(1).FirstOrDefault(h => h != null);
            if (other != null && actions.Pick(other))
            {
                yield return new WaitForSecondsRealtime(2f);
                actions.Throw(other, true);
                yield return new WaitForSecondsRealtime(5f);
                Send(Kind.Near, other.GlobalId, other.name, w => w.Vec3(other.transform.position));
                Log.Info($"SelfTest: threw {other.name}, landed at {other.transform.position}");
                yield return new WaitForSecondsRealtime(2f);

                // 9) into the bin
                int id = other.GlobalId; string n = other.name;
                actions.Remove(other);
                yield return new WaitForSecondsRealtime(3f);
                Send(Kind.Gone, id, n);
                Log.Info($"SelfTest: binned {n} (gone here: {other == null})");
            }
        }

        private static IEnumerator Run()
        {
            var me = Player.Me;
            var actions = Singleton<ActionsManager>.Me;
            if (me == null || actions == null) { Log.Warn("SelfTest: no player"); yield break; }
            Log.Info($"SelfTest: P{Session.LocalSlot + 1} starts");

            // 1) pick up the nearest loose item on a counter
            var item = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<IMovable>()
                .Where(m => (m is ProductPart || m is Container) && m.OwnerSpawnPoint != null && !(m.OwnerSpawnPoint is PlayerHandSpawnPoint)
                            && Movables.HolderOf(m) < 0 && !m.IsMoving && m.gameObject.activeInHierarchy)
                .OrderBy(m => Vector3.Distance(m.gameObject.transform.position, me.transform.position))
                .FirstOrDefault();
            if (item == null) { Log.Warn("SelfTest: nothing to pick up"); yield break; }
            var from = item.OwnerSpawnPoint;
            bool picked = actions.Pick(item);
            yield return new WaitForSecondsRealtime(2.5f);
            bool inHand = me.HandSpawnPoint.spawn == item;
            Log.Info($"SelfTest: picked {item.gameObject.name} ({item.GlobalId}) -> call {picked}, in hand {inHand}");
            if (inHand) Session.SendAll(Wire.Begin(Expect).Byte((byte)Kind.Held).Int(item.GlobalId).Int(Session.LocalSlot).Str(item.gameObject.name));
            yield return new WaitForSecondsRealtime(2f);

            // 2) put it down on an empty counter spot nearby (not where it came from)
            if (inHand)
            {
                var spots = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
                    .Where(s => s.spawn == null && !(s is PlayerHandSpawnPoint) && s != from && s.gameObject.activeInHierarchy
                                && s.GetComponentInParent<IMovable>() == null && s.GetType() == typeof(SpawnPoint))
                    .OrderBy(s => Vector3.Distance(s.transform.position, me.transform.position)).Take(8).ToList();
                SpawnPoint placed = null;
                foreach (var s in spots)
                {
                    actions.Drop(s);
                    yield return new WaitForSecondsRealtime(2f);
                    if (item.OwnerSpawnPoint == s) { placed = s; break; }
                }
                Log.Info($"SelfTest: put down {(placed != null ? SceneKeys.Path(placed) : "nowhere (no spot accepted it)")}");
                if (placed != null)
                    Session.SendAll(Wire.Begin(Expect).Byte((byte)Kind.At).Int(item.GlobalId).Int(SceneKeys.Id(placed)).Vec3(item.gameObject.transform.position).Str(item.gameObject.name));
            }
            yield return new WaitForSecondsRealtime(2f);

            // 3) turn the nearest stove knob one step
            var sw = Object.FindObjectsByType<HeaterSpawnPoint>(FindObjectsSortMode.None).Where(h => h.sw != null).Select(h => h.sw)
                .OrderBy(s => Vector3.Distance(s.transform.position, me.transform.position)).FirstOrDefault();
            if (sw != null)
            {
                sw.ProcessClick();
                yield return new WaitForSecondsRealtime(0.5f);
                Log.Info($"SelfTest: clicked {SceneKeys.Path(sw)} -> mode {sw.Mode}");
                Session.SendAll(Wire.Begin(Expect).Byte((byte)Kind.SwitchMode).Int(SceneKeys.Id(sw)).Int(sw.Mode).Str(sw.name));
            }

            // 4) look at the other player's avatar (for a screenshot) and report where it is
            foreach (var p in Session.Players.Values.Where(p => !p.IsLocal))
            {
                var hand = Players.HandAnchor(p.Slot);
                if (hand == null) { Log.Warn($"SelfTest FAIL: no avatar shown for {p}"); continue; }
                var root = hand.parent;
                var d = root.position - me.transform.position; d.y = 0f;
                me.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                me.m_MouseLook.Init(me.transform, Camera.main.transform);
                int shown = root.GetComponentsInChildren<Renderer>().Count(x => x.enabled && x.gameObject.activeInHierarchy);
                Log.Info($"SelfTest: {p}'s avatar is {d.magnitude:0.00} m away with {shown} visible parts");
            }
            if (Session.IsHost) yield return RunMore();
            Log.Info($"SelfTest: P{Session.LocalSlot + 1} done");
        }

        private static void OnExpect(Reader r)
        {
            var kind = (Kind)r.Byte();
            int a = r.Int();
            int origin = r.Origin;
            switch (kind)
            {
                case Kind.Held: { int slot = r.Int(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var m = Movables.Find(a);
                    return (m != null && Movables.HolderOf(m) == slot, $"P{origin + 1} holds {name}: here {(m == null ? "missing" : "holder P" + (Movables.HolderOf(m) + 1))}");
                })); break; }
                case Kind.At: { int key = r.Int(); var pos = r.Vec3(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var m = Movables.Find(a);
                    if (m == null) return (false, $"{name} on a counter: missing here");
                    int here = m.OwnerSpawnPoint != null ? SceneKeys.Id(m.OwnerSpawnPoint) : 0;
                    float d = Vector3.Distance(m.gameObject.transform.position, pos);
                    return (here == key && d < 0.05f, $"{name} on spot {key}: here spot {here}, {d * 100f:0.0} cm off");
                })); break; }
                case Kind.SwitchMode: { int mode = r.Int(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var s = SceneKeys.Find<Switch>(a);
                    return (s != null && s.Mode == mode, $"{name} mode {mode}: here {(s == null ? "missing" : s.Mode.ToString())}");
                })); break; }
                case Kind.Exists: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (Movables.Find(a) != null, $"{name} ({a}) exists here"), 2.5f)); break; }
                case Kind.Gone: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (Movables.Find(a) == null, $"{name} ({a}) is gone here"), 2.5f)); break; }
                case Kind.Near: { var pos = r.Vec3(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var m = Movables.Find(a);
                    float d = m == null ? -1f : Vector3.Distance(m.gameObject.transform.position, pos);
                    return (m != null && d < 0.05f, $"{name} is in the same place: {(m == null ? "missing" : $"{d * 100f:0.0} cm off")}");
                })); break; }
                case Kind.Temp: { float temp = r.Float(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var p = Movables.Find(a) as ProductPart;
                    bool ok = p != null && Mathf.Abs(p.Temperature - temp) < 3f;
                    return (ok, $"{name} at {temp:0.0} C: here {(p == null ? "missing" : p.Temperature.ToString("0.0"))} C{(ok ? "" : $" ({Movables.Describe(a)})")}");
                })); break; }
            }
        }

        private static IEnumerator Check(System.Func<(bool ok, string what)> check, float wait = 1.5f)
        {
            yield return new WaitForSecondsRealtime(wait);   // let poses/placements arrive
            (bool ok, string what) res = (false, "check threw");
            try { res = check(); } catch (System.Exception e) { res = (false, $"check threw {e.Message}"); }
            if (res.ok) Log.Info($"SelfTest PASS: {res.what}"); else Log.Warn($"SelfTest FAIL: {res.what}");
        }
    }
}
