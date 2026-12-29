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
        private enum Kind : byte { Held = 1, At = 2, SwitchMode = 3, Exists = 4, Gone = 5, Near = 6, Temp = 7, Push = 8, DoorBroken = 9, HostDone = 10, World = 11, Pieces = 12, Cap = 13, Recipe = 14, Take = 15, Watch = 16, Watched = 17, MopAt = 18 }

        private bool enabled;
        private static bool started;
        private static float readyAt = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-selftest") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            // The client goes once the host is done (HostDone); this is only in case that never comes.
            Session.WorldEntered += () => { if (Session.IsClient) readyAt = Time.unscaledTime + (Has("-relaycoop-selftest-buyall") ? 2400f : 900f); };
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
            var spots = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
                .Where(x => x.spawn == null && x.GetType() == typeof(SpawnPoint) && x.gameObject.activeInHierarchy && x.GetComponentInParent<IMovable>() == null)
                .OrderBy(x => Vector3.Distance(x.transform.position, me.transform.position)).Take(8).ToList();
            var spot = spots.FirstOrDefault();
            if (products == null || !sample || spot == null) { Log.Warn($"SelfTest: can't run the extended checks here (products {products != null}, product id {pid}, spot {spot != null})"); yield break; }

            // 5) spawn a product on a counter (what buying does, without paying)
            // 5) take an ingredient from the nearest crate/shelf, the way a click does, and put it on a counter
            var fresh = new System.Collections.Generic.List<ProductPart>();
            bool down = false;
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
                // Drop does nothing when the game's CheckMove turns a spot down: try the nearest few, as step 2 does.
                foreach (var s in spots.Where(s => s.spawn == null))
                {
                    actions.Drop(s);
                    yield return new WaitForSecondsRealtime(2.5f);
                    if (fresh[0].OwnerSpawnPoint == s) { down = true; break; }
                }
                Log.Info($"SelfTest: put {fresh[0].name} down {(down ? SceneKeys.Path(fresh[0].OwnerSpawnPoint) : "nowhere (no spot accepted it), cutting it in the hand")}");
                Send(Kind.Near, fresh[0].GlobalId, fresh[0].name, w => w.Vec3(Pos(fresh[0])));
            }
            var part = fresh.FirstOrDefault();
            if (part == null) yield break;
            yield return new WaitForSecondsRealtime(2f);

            // 6) cut it in half
            int whole = part.GlobalId; string wholeName = part.name;
            int claims = Movables.AutoClaimCount;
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
            Send(Kind.Temp, part.GlobalId, part.name, w => w.Float(part.Temperature).Float(3f).Float(1.5f));
            Log.Info($"SelfTest: heated {part.name}, now {part.Temperature:0.0} C");
            yield return new WaitForSecondsRealtime(2f);   // that check reads at 1.5 s
            // 7b) in real time: a sudden change shows up there within a third of a second, not at the next once-a-second state
            part.PhysicsController.Temperature = 60f;
            yield return new WaitForSecondsRealtime(0.05f);
            Send(Kind.Temp, part.GlobalId, part.name + " (real time)", w => w.Float(part.Temperature).Float(1f).Float(0.35f));
            yield return new WaitForSecondsRealtime(1f);
            // Nobody touched the pieces since the cut: copies resting differently must not pass them back and forth.
            claims = Movables.AutoClaimCount - claims;
            bool kept = claims == 0 && halves != null && halves.All(h => h == null || Movables.OwnerOf(h.GlobalId) == Session.LocalSlot);
            string keptWhat = $"untouched cut pieces stay P{Session.LocalSlot + 1}'s: {claims} claim(s) here, {part.name} owned by P{Movables.OwnerOf(part.GlobalId) + 1}";
            if (kept) Log.Info($"SelfTest PASS: {keptWhat}"); else Log.Warn($"SelfTest FAIL: {keptWhat}");
            yield return new WaitForSecondsRealtime(2f);

            // 8) throw the other half and report where it lands
            var other = halves?.Skip(1).FirstOrDefault(h => h != null);
            if (other != null && actions.Pick(other))
            {
                yield return new WaitForSecondsRealtime(2f);
                actions.Throw(other, true);
                yield return new WaitForSecondsRealtime(5f);
                Send(Kind.Near, other.GlobalId, other.name, w => w.Vec3(Pos(other)));
                Log.Info($"SelfTest: threw {other.name}, landed at {other.transform.position}");
                yield return new WaitForSecondsRealtime(2f);

                // 9) into the bin
                int id = other.GlobalId; string n = other.name;
                actions.Remove(other);
                yield return new WaitForSecondsRealtime(3f);
                Send(Kind.Gone, id, n);
                Log.Info($"SelfTest: binned {n} (gone here: {other == null})");
            }

            // 10) the other player walks into the heated half: their game pushes it, so it becomes theirs and moves here too.
            // Only a half cut on a counter rests: one cut in the hand keeps the hand's joint and never stops moving.
            if (part != null && down)
            {
                Send(Kind.Push, part.GlobalId, part.name);
                yield return new WaitForSecondsRealtime(6f);
            }

            // 10b) the host unlocks a recipe (as buying it does, without the cooking points): the other game knows it too
            var rm = TemporalSingleton<RecipesManager>.Me;
            var locked = rm?.lockedRecipes?.FirstOrDefault(x => x != null);
            if (locked != null && rm.UnlockRecipe(locked, payCP: false, notifyProducts: true))
            {
                Log.Info($"SelfTest: unlocked recipe {locked.Id}");
                Send(Kind.Recipe, locked.Id, locked.ToString());
                yield return new WaitForSecondsRealtime(2f);
            }

            // 11) the host knocks the nearest door off its hinges: it breaks in the other game too.
            if (Session.IsHost)
            {
                var door = Object.FindObjectsByType<DoorDestruction>(FindObjectsSortMode.None)
                    .Where(d => d.enabled && d.GetComponent<Door>() != null && d.GetComponent<DummyMovable>() != null)
                    .OrderBy(d => Vector3.Distance(d.transform.position, me.transform.position)).FirstOrDefault();
                if (door == null) Log.Info("SelfTest: no breakable door here");
                else
                {
                    int id = door.GetComponent<DummyMovable>().GlobalId;
                    string name = SceneKeys.Path(door);
                    door.Set(Destroyed: true);
                    Log.Info($"SelfTest: broke {name}");
                    Send(Kind.DoorBroken, id, name);
                    yield return new WaitForSecondsRealtime(3f);
                }
            }
        }

        // What walking into an item does (MovPlayerHitPatch, then the game's own push), with a push big enough to see.
        private static IEnumerator Push(int id, string name)
        {
            var m = Movables.Find(id);
            var rb = m != null && m.PhysicsController != null ? m.PhysicsController.MoveRigidbody : null;
            if (rb == null) { Log.Warn($"SelfTest FAIL: {name} ({id}) to push is missing here"); yield break; }
            string before = $"{Movables.Describe(id)}, kinematic {rb.isKinematic}";
            Movables.OnLocalPush(m.gameObject);
            rb.WakeUp();
            rb.AddForce(new Vector3(0.6f, 2f, 0f), ForceMode.VelocityChange);   // sideways too: it must land elsewhere
            yield return Check(() => (Movables.OwnerOf(id) == Session.LocalSlot,
                $"{name} pushed here is ours now: owner P{Movables.OwnerOf(id) + 1}, {Movables.AutoClaimCount} claim(s) here (before the push: {before})"), 3f);
            if (m as Object != null) Send(Kind.Near, id, name, w => w.Vec3(Pos(m)));
        }

        // What a mode does to the held item, without its input-driven steps: UnregisterMovableStrategy makes it kinematic
        // and takes it out of the hand, MoveToStartStrategy lifts it, RegisterMovableStrategy picks it up again at the end.
        private static IEnumerator Mode(Player me, ActionsManager actions, IMovable item)
        {
            var csc = Singleton<ContextStrategyController>.Me;
            var rb = item.PhysicsController != null ? item.PhysicsController.MoveRigidbody : null;
            if (csc == null || rb == null) { Log.Warn("SelfTest: can't fake a mode here"); yield break; }
            var relation = HarmonyLib.Traverse.Create(csc).Property("CurrentContextRelation");
            var fake = ScriptableObject.CreateInstance<ContextObjects>();
            relation.SetValue(fake);
            try
            {
                rb.useGravity = false;
                rb.isKinematic = true;
                me.MainSpawnPoint.UnregisterMovable(item);
                item.gameObject.transform.position += Vector3.up * 0.3f;
                yield return new WaitForSecondsRealtime(3f);   // poses, then the Rest of a tool held still
                var air = Pos(item);
                Session.SendAll(Wire.Begin(Expect).Byte((byte)Kind.Held).Int(item.GlobalId).Int(Session.LocalSlot).Str(item.gameObject.name + " in a mode"));
                Send(Kind.Near, item.GlobalId, item.gameObject.name + " in a mode", w => w.Vec3(air));
                yield return new WaitForSecondsRealtime(2.5f);
            }
            finally
            {
                // A mode left set would hold every later put-down in the hand for the others (FlushPlaced).
                relation.SetValue(null);
                Object.Destroy(fake);
                if (rb != null) { rb.useGravity = true; rb.isKinematic = false; }
            }
            bool picked = actions.Pick(item);
            yield return new WaitForSecondsRealtime(2.5f);
            Log.Info($"SelfTest: mode over, {(item as Object != null ? item.gameObject.name : "item (gone)")} back in hand: {picked && me.HandSpawnPoint.spawn == item}");
        }

        private static IEnumerator Run()
        {
            var me = Player.Me;
            var actions = Singleton<ActionsManager>.Me;
            if (me == null || actions == null) { Log.Warn("SelfTest: no player"); yield break; }
            Log.Info($"SelfTest: P{Session.LocalSlot + 1} starts");
            if (Session.IsHost) SendWorld(false);   // right after joining: the same kitchen (loose mop and all)
            if (Has("-relaycoop-selftest-buy") || Has("-relaycoop-selftest-buyall"))
            {
                yield return Buy(me, actions);
                Log.Info($"SelfTest: P{Session.LocalSlot + 1} done");
                if (Session.IsHost) Send(Kind.HostDone, 0, "");
                yield break;
            }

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

            // 1b) use it in a mode (seasoning, cutting...): the other copy must keep it held, in the air
            if (inHand)
            {
                yield return Mode(me, actions, item);
                inHand = me.HandSpawnPoint.spawn == item;
            }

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
            yield return Buy(me, actions);
            if (Session.IsHost) { yield return MopUse(); yield return RunMore(); }
            Log.Info($"SelfTest: P{Session.LocalSlot + 1} done");
            if (Session.IsHost) Send(Kind.HostDone, 0, "");
            else { yield return new WaitForSecondsRealtime(8f); SendWorld(true); }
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
                case Kind.DoorBroken: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var dm = Object.FindObjectsByType<DummyMovable>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.GlobalId == a);
                    return (dm != null && dm.GetComponent<Door>() == null, $"door {name} broke here too: {(dm == null ? "missing" : dm.GetComponent<Door>() == null ? "broken" : "still on its hinges")}");
                }, 2f)); break; }
                case Kind.Exists: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (Movables.Find(a) != null, $"{name} ({a}) exists here"), 2.5f)); break; }
                case Kind.Gone: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (Movables.Find(a) == null, $"{name} ({a}) is gone here"), 2.5f)); break; }
                case Kind.Near: { var pos = r.Vec3(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    // Whoever sends where it is owns it: a copy that only agrees on the place but not the owner fails.
                    var m = Movables.Find(a);
                    float d = m == null ? -1f : Vector3.Distance(Pos(m), pos);
                    float limit = m != null && m.gameObject.GetComponent<JointCorrections>() != null ? 0.1f : 0.05f;   // a fish flops a little differently in each game
                    return (m != null && d < limit && Movables.OwnerOf(a) == origin,
                        $"{name} is in the same place: {(m == null ? "missing" : $"{d * 100f:0.0} cm off, owner P{Movables.OwnerOf(a) + 1}{(d < limit ? "" : Bones(m))}")}");
                })); break; }
                case Kind.Temp: { float temp = r.Float(), within = r.Float(), after = r.Float(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var p = Movables.Find(a) as ProductPart;
                    bool ok = p != null && Mathf.Abs(p.Temperature - temp) < within;
                    return (ok, $"{name} at {temp:0.0} C: here {(p == null ? "missing" : p.Temperature.ToString("0.0"))} C after {after:0.00} s{(ok ? "" : $" ({Movables.Describe(a)})")}");
                }, after)); break; }
                case Kind.Push: { string name = r.Str(); Plugin.Instance.StartCoroutine(Push(a, name)); break; }
                case Kind.Take: { string name = r.Str(); Plugin.Instance.StartCoroutine(Take(a, name, origin)); break; }
                case Kind.Watch: { int seq = r.Int(); string name = r.Str(); Plugin.Instance.StartCoroutine(Follow(a, name, origin, seq)); break; }
                case Kind.MopAt: { var head = r.Vec3(); var top = r.Vec3(); bool hung = r.Bool(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var mop = Object.FindFirstObjectByType<Mop>();
                    if (mop == null || mop.grabberHand == null) return (false, $"mop {name}: no mop here");
                    float dh = Vector3.Distance(mop.transform.position, head), dt = Vector3.Distance(mop.grabberHand.transform.position, top);
                    bool here = mop.grabberHand.OwnerSpawnPoint is MopSpawnPoint;
                    return (dh < 0.15f && dt < 0.15f && here == hung, $"mop {name}: head {dh * 100f:0} cm off, handle {dt * 100f:0} cm off, {(here ? "hung up" : "not hung up")} here");
                }, 2f)); break; }
                case Kind.Watched: { int seq = r.Int(); float path = r.Float(), big = r.Float(); r.Str(); watched[(origin, seq)] = (path, big); break; }
                case Kind.Cap: { bool off = r.Bool(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var ip = Movables.Find(a) as InfiniteProduct;
                    bool here = ip != null && ip.capGameObject != null && !ip.capGameObject.activeSelf;
                    return (ip != null && here == off, $"{name} cap {(off ? "off" : "on")}: here {(ip == null ? "missing" : here ? "off" : "on")}");
                }, 2f)); break; }
                case Kind.Pieces: { string left = r.Str(); string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    var p = Movables.Find(a) as InfiniteSpawnProduct;
                    string here = p == null ? "missing" : Pieces(p);
                    return (here == left, $"{name} has the same pieces left: {left} | here {here}");
                }, 2f)); break; }
                case Kind.Recipe: { string name = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                {
                    bool known = TemporalSingleton<RecipesManager>.Me?.knownRecipes?.Any(x => x != null && x.Id == a) ?? false;
                    return (known, $"recipe {name} ({a}) unlocked here too: {known}");
                })); break; }
                case Kind.HostDone: r.Str(); if (Session.IsClient && !started) readyAt = Time.unscaledTime + 3f; break;
                case Kind.World: { bool ask = r.Bool(); var theirs = new System.Collections.Generic.List<Thing>();
                    for (int i = 0; i < a; i++) theirs.Add(new Thing { Id = r.Int(), Name = r.Str(), Look = r.Str(), Where = r.Str(), Flags = r.Byte(), Pos = r.Vec3() });
                    r.Str();
                    CompareWorld(origin, theirs);
                    if (ask) SendWorld(false);
                    break; }
            }
        }

        // 12) buy ingredients the way the shop's Buy button does (GUIBoxOfStuff.MakePurchase: CreateProduct into the
        // hand, paying), one of each shape the game builds differently, and put each down. Host and client buy different ones.
        private static IEnumerator Buy(Player me, ActionsManager actions)
        {
            var pm = TemporalSingleton<ProductsManager>.Me;
            if (pm?.Products == null) { Log.Warn("SelfTest: no shop here"); yield break; }
            var all = pm.Products.Select(g => g.id).Where(pm.IsProductUnlocked).Select(id => (id, t: pm.GetProductTemplate(id))).Where(x => x.t != null).ToList();
            int k = Session.LocalSlot;
            var buys = new[]
            {
                ("plain", all.Where(x => x.t.containerId == -1 && x.t.partToSpawnCount == 1 && x.t.GetType() == typeof(Product)).Skip(k).Take(1)),
                ("in a container", all.Where(x => x.t.containerId != -1).GroupBy(x => x.t.containerId).Select(g => g.First()).Skip(2 * k).Take(2)),
                ("several parts", all.Where(x => x.t.partToSpawnCount > 1).Skip(k).Take(1)),
                ("special", all.Where(x => x.t.GetType() != typeof(Product)).GroupBy(x => x.t.GetType()).Select(g => g.First()).Skip(k).Take(2)),
            }.SelectMany(b => b.Item2.Select(x => (shape: b.Item1, x.id, x.t))).ToList();
            // a salmon: a ragdoll of loose bones (unlocked here for the test if it isn't yet)
            var fish = pm.GetProductTemplate(83);
            if (fish != null) { if (!pm.IsProductUnlocked(83)) pm.UnlockProduct(83); buys.Insert(0, ("fish", 83, fish)); }
            if (Has("-relaycoop-selftest-buy"))
            {
                // the salmon, or the products listed after the flag (e.g. 160,83), unlocked here for the test
                string ids = ArgAfter("-relaycoop-selftest-buy");
                buys = ids == "" ? buys.Take(1).ToList() : ids.Split(',').Select(x => int.TryParse(x, out int id) ? id : -1)
                    .Select(id => (shape: "listed", id, t: id >= 0 ? pm.GetProductTemplate(id) : null)).Where(x => x.t != null).ToList();
                foreach (var x in buys) if (!pm.IsProductUnlocked(x.id)) pm.UnlockProduct(x.id);
            }
            bool every = Has("-relaycoop-selftest-buyall");
            if (every)
            {
                // every product on sale and every one made of loose bones (unlocked here for the test); the two players split them
                var bony = pm.Products.Select(g => g.id).Where(id => !all.Any(x => x.id == id) && Boned(id))
                    .Select(id => (id, t: pm.GetProductTemplate(id))).Where(x => x.t != null).ToList();
                foreach (var x in bony) if (!pm.IsProductUnlocked(x.id)) pm.UnlockProduct(x.id);
                buys = all.Concat(bony).Where((x, i) => i % 2 == k).Select(x => (shape: Boned(x.id) ? "bones" : "any", x.id, x.t)).ToList();
            }
            Log.Info($"SelfTest: {all.Count} products on sale; buying {buys.Count}: {string.Join(", ", buys.Select(b => $"{b.t.name} ({b.shape})"))}");
            foreach (var b in buys)
            {
                var before = new System.Collections.Generic.HashSet<int>(Movables_().Select(m => m.GlobalId));
                float cash = PlayerStats.Me.Cash;
                Product made = null;
                bool ok = false;
                try { made = TemporalSingleton<ProductsManager>.Me.CreateProduct(b.id, me.MainSpawnPoint, pay: !every); ok = made != null; }
                catch (System.Exception e) { Log.Warn($"SelfTest: buying {b.id} threw {e}"); }
                for (float t = 0f; t < 12f && (me.HandSpawnPoint.spawn == null || me.HandSpawnPoint.spawn.IsMoving || made as Object != null); t += 0.5f)
                    yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(1.5f);
                var held = me.HandSpawnPoint.spawn;
                var fresh = Movables_().Where(m => !before.Contains(m.GlobalId)).ToList();
                Log.Info($"SelfTest: bought {b.t.name} ({b.shape}, {b.t.GetType().Name}, id {b.id}, parts {b.t.partToSpawnCount}, container {b.t.containerId}): " +
                         $"{(ok ? "ok" : "refused")}, cash {cash:0} -> {PlayerStats.Me.Cash:0}, in hand {(held == null ? "nothing" : held.gameObject.name + " " + held.GlobalId)}, " +
                         $"new: {string.Join(", ", fresh.Select(m => $"{m.gameObject.name} {m.GlobalId} {m.GetType().Name} under {(m.gameObject.transform.parent != null ? m.gameObject.transform.parent.name : "-")} [{Movables.WhereKey(m)}; {Movables.Describe(m.GlobalId)}]"))}");
                foreach (var m in fresh) Send(Kind.Exists, m.GlobalId, m.gameObject.name + " (bought)");
                if (held == null) continue;
                Session.SendAll(Wire.Begin(Expect).Byte((byte)Kind.Held).Int(held.GlobalId).Int(Session.LocalSlot).Str(held.gameObject.name + " (just bought)"));
                // where the others see it: in our hand, not dropped, and still there after we turn around with it
                Send(Kind.Near, held.GlobalId, held.gameObject.name + " (just bought, in hand)", w => w.Vec3(Pos(held)));
                if (Bones(held) != "") Log.Info($"SelfTest: {held.gameObject.name} in my hand{Bones(held)}");
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Turn(me, 120f);
                Send(Kind.Near, held.GlobalId, held.gameObject.name + " (carried around)", w => w.Vec3(Pos(held)));
                yield return new WaitForSecondsRealtime(2.5f);
                yield return PutDown(held, held.gameObject.name + " (bought, put down)");
                if (me.HandSpawnPoint.spawn == held) { Log.Info($"SelfTest: no spot took {held.gameObject.name}; binning it"); actions.Remove(held); yield return new WaitForSecondsRealtime(2f); }
                else
                {
                    Log.Info($"SelfTest: put {held.gameObject.name} down at {Movables.WhereKey(held)}");
                    Send(Kind.Near, held.GlobalId, held.gameObject.name + " (bought, put down)", w => w.Vec3(Pos(held)));
                    yield return new WaitForSecondsRealtime(2.5f);
                    // we pick it up again and put it back: the others see it fly both ways
                    if (!(held is InfiniteSpawnProduct))
                    {
                        Watch(held, held.gameObject.name + " (picked up again)");
                        actions.Pick(held);
                        yield return new WaitForSecondsRealtime(2.5f);
                        if (me.HandSpawnPoint.spawn == held)
                        {
                            Send(Kind.Near, held.GlobalId, held.gameObject.name + " (picked up again)", w => w.Vec3(Pos(held)));
                            yield return new WaitForSecondsRealtime(2.5f);
                            yield return PutDown(held, held.gameObject.name + " (put down again)");
                            Send(Kind.Near, held.GlobalId, held.gameObject.name + " (put down again)", w => w.Vec3(Pos(held)));
                            yield return new WaitForSecondsRealtime(2.5f);
                        }
                        else Log.Warn($"SelfTest FAIL: picked {held.gameObject.name} up again: {Movables.Describe(held.GlobalId)}");
                    }
                }
                // opened and used in this game only: the others must see the same cap off and the same pieces left
                if (held is InfiniteProduct ip && ip.capGameObject != null && ip.capGameObject.activeSelf)
                {
                    ip.ForceOpen();
                    yield return new WaitForSecondsRealtime(2.5f);
                    Send(Kind.Cap, held.GlobalId, held.gameObject.name, w => w.Bool(!ip.capGameObject.activeSelf));
                }
                if (held is InfiniteSpawnProduct pack && pack.objectsTodestroyWhenSpawned.Count > 2)
                {
                    for (int i = 0; i < 2; i++) { pack.SpawnSingleProduct(); yield return new WaitForSecondsRealtime(0.5f); }
                    yield return new WaitForSecondsRealtime(2.5f);
                    Log.Info($"SelfTest: took 2 from {held.gameObject.name}, left: {Pieces(pack)}");
                    Send(Kind.Pieces, held.GlobalId, held.gameObject.name, w => w.Str(Pieces(pack)));
                }
                // the other player picks it up, carries it and puts it somewhere else; we must see all of it
                if (held.OwnerSpawnPoint != null && !(held is InfiniteSpawnProduct)) { Send(Kind.Take, held.GlobalId, held.gameObject.name); yield return new WaitForSecondsRealtime(16f); }
            }
        }

        // 14) the mop: take it from where it lies, mop a little, hang it up. The others see its head, handle and holder.
        private static IEnumerator MopUse()
        {
            var mop = Object.FindFirstObjectByType<Mop>();
            if (mop == null || mop.grabberHand == null) { Log.Info("SelfTest: no mop here"); yield break; }
            void Tell(string what) => Send(Kind.MopAt, 0, what, w => w.Vec3(mop.transform.position).Vec3(mop.grabberHand.transform.position).Bool(mop.grabberHand.OwnerSpawnPoint is MopSpawnPoint));
            mop.OnLeftClick();
            yield return new WaitForSecondsRealtime(3f);
            Log.Info($"SelfTest: took the mop: {(ReferenceEquals(Player.Me.ActiveMovable, mop.grabberHand) ? "in hand" : "not in hand")} | {MopState()}");
            yield return Turn(Player.Me, 60f);
            yield return new WaitForSecondsRealtime(2f);
            Tell("in use");
            yield return new WaitForSecondsRealtime(2.5f);
            var holder = Object.FindFirstObjectByType<MopSpawnPoint>();
            if (holder != null) holder.OnLeftClick();
            yield return new WaitForSecondsRealtime(3f);
            if (ReferenceEquals(Player.Me.ActiveMovable, mop.grabberHand)) { Log.Info("SelfTest: the holder didn't take the mop; dropping it"); Singleton<ActionsManager>.Me.Throw(mop.grabberHand, addForce: false); yield return new WaitForSecondsRealtime(3f); }
            Log.Info($"SelfTest: put the mop away | {MopState()}");
            Tell("put away");
            yield return new WaitForSecondsRealtime(2.5f);
        }

        private static IEnumerator Turn(Player me, float degrees)
        {
            for (int i = 0; i < 10; i++)
            {
                me.transform.Rotate(0f, degrees / 10f, 0f);
                me.m_MouseLook.Init(me.transform, Camera.main.transform);
                yield return new WaitForSecondsRealtime(0.05f);
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }

        // The other player's bought item: pick it up, carry it, put it on a counter, telling them where it is at each step.
        private static IEnumerator Take(int id, string name, int origin)
        {
            var me = Player.Me;
            var actions = Singleton<ActionsManager>.Me;
            var m = Movables.Find(id);
            if (m == null) { Log.Warn($"SelfTest FAIL: {name} ({id}) to take is missing here"); yield break; }
            Watch(m, name + " (taken by the other player)");
            actions.Pick(m);
            yield return new WaitForSecondsRealtime(2.5f);
            bool got = me.HandSpawnPoint.spawn == m;
            if (got) Log.Info($"SelfTest PASS: took {name} bought by P{origin + 1}"); else Log.Warn($"SelfTest FAIL: took {name} bought by P{origin + 1}: {Movables.Describe(id)}");
            if (!got) yield break;
            Send(Kind.Near, id, name + " (taken by the other player)", w => w.Vec3(Pos(m)));
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Turn(me, -90f);
            Send(Kind.Near, id, name + " (carried by the other player)", w => w.Vec3(Pos(m)));
            yield return new WaitForSecondsRealtime(2.5f);
            yield return PutDown(m, name + " (put down by the other player)");
            Log.Info($"SelfTest: put {name} down at {Movables.WhereKey(m)}");
            Send(Kind.Near, id, name + " (put down by the other player)", w => w.Vec3(Pos(m)));
        }

        private static bool Has(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;

        private static string ArgAfter(string arg)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, arg);
            return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "";
        }

        // A fish or a bird: loose physics bones its mesh follows.
        private static bool Boned(int id)
        {
            var part = Game.AssetBundles.LoadAsset<GameObject>(AssetBundleType.PARTS, id.ToString());
            return part != null && part.GetComponentInChildren<JointCorrections>(true) != null;
        }

        // Puts what we hold on the nearest free counter spot that takes it, the others watching it fly there.
        private static IEnumerator PutDown(IMovable m, string what)
        {
            var me = Player.Me;
            foreach (var s in Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None)
                         .Where(s => s.spawn == null && s.GetType() == typeof(SpawnPoint) && s.gameObject.activeInHierarchy && s.GetComponentInParent<IMovable>() == null)
                         .OrderBy(s => Vector3.Distance(s.transform.position, me.transform.position)).Take(10).ToList())
            {
                Watch(m, what);
                Singleton<ActionsManager>.Me.Drop(s);
                yield return new WaitForSecondsRealtime(2f);
                if (m.OwnerSpawnPoint == s) yield break;
            }
        }

        // Both games follow it on screen for a moment: a pick-up or put-down flies in small steps, a teleport is one
        // big jump. The others must see it move the way it moves here (a fish's put-down pops here too).
        private static int watchSeq;
        private static readonly System.Collections.Generic.Dictionary<(int, int), (float path, float big)> watched =
            new System.Collections.Generic.Dictionary<(int, int), (float, float)>();

        private static void Watch(IMovable m, string what)
        {
            int seq = ++watchSeq;
            Send(Kind.Watch, m.GlobalId, what, w => w.Int(seq));
            Plugin.Instance.StartCoroutine(Follow(m.GlobalId, what, -1, seq));
        }

        // origin < 0: our own move, measured and sent to the others; else the origin's move, judged against theirs.
        private static IEnumerator Follow(int id, string what, int origin, int seq)
        {
            var m = Movables.Find(id);
            if (m == null) yield break;
            var last = Pos(m);
            float path = 0f, big = 0f;
            int frames = 0;
            string before = Parts(m), jump = "";
            for (float end = Time.unscaledTime + 1.8f; Time.unscaledTime < end && m as Object != null; frames++)
            {
                yield return null;
                var p = Pos(m);
                float step = Vector3.Distance(p, last);
                string now = Parts(m);
                if (step > big) { big = step; jump = $" | biggest step at frame {frames}: before {before} | after {now}"; }
                path += step; last = p; before = now;
            }
            string res = $"{what} moves on screen: {path * 100f:0} cm in {frames} frames, biggest step {big * 100f:0} cm";
            if (origin < 0)
            {
                Send(Kind.Watched, id, what, w => w.Int(seq).Float(path).Float(big));
                Log.Info($"SelfTest: (here, where it is moved) {res}{(big > 0.3f ? jump : "")}");
                yield break;
            }
            for (float t = 0f; t < 1.5f && !watched.ContainsKey((origin, seq)); t += Time.unscaledDeltaTime) yield return null;
            if (!watched.TryGetValue((origin, seq), out var there)) { Log.Warn($"SelfTest FAIL: {res}; no word from P{origin + 1} how it moved there"); yield break; }
            watched.Remove((origin, seq));
            res += $"; P{origin + 1}: {there.path * 100f:0} cm, biggest step {there.big * 100f:0} cm";
            if (there.path < 0.15f && path < 0.15f) { Log.Info($"SelfTest: {res} (too little to judge)"); yield break; }
            // as smooth as where it is moved (a big step there may land a frame apart here), and it moved here too
            bool ok = path >= 0.5f * there.path && big <= Mathf.Max(0.5f * path, there.big + 0.1f * path);
            if (ok) Log.Info($"SelfTest PASS: {res}"); else Log.Warn($"SelfTest FAIL: {res}{Bones(m)}");
        }

        // Where it shows: a fish's mesh follows its first bone, not the item's own transform.
        private static Vector3 Pos(IMovable m)
        {
            var jc = m.gameObject.GetComponent<JointCorrections>();
            var b = jc != null && jc.BonesRigidbodies != null ? jc.BonesRigidbodies.FirstOrDefault(x => x != null) : null;
            return b != null ? b.transform.position : m.gameObject.transform.position;
        }

        // A fish's parts, for a jump's before and after: the item, its bones, the body the game moves it by, its mesh.
        private static string Parts(IMovable m)
        {
            var jc = m.gameObject.GetComponent<JointCorrections>();
            if (jc == null || jc.BonesRigidbodies == null) return "";
            var mrb = HarmonyLib.Traverse.Create(m.PhysicsController).Field("moveRigidbody").GetValue<Rigidbody>();
            var smr = m.gameObject.GetComponentInChildren<SkinnedMeshRenderer>();
            return $"root {m.gameObject.transform.position} moving {m.IsMoving}; move body {(mrb != null ? mrb.name + " " + mrb.transform.position + " kin " + mrb.isKinematic : "-")}; " +
                   string.Join(", ", jc.BonesRigidbodies.Where(b => b != null).Select(b => $"{b.name} {b.transform.position} kin {b.isKinematic} under {(b.transform.parent ? b.transform.parent.name : "-")}")) +
                   $"; mesh {(smr != null ? smr.bounds.center.ToString() : "-")}";
        }

        internal static string Bones(IMovable m)
        {
            var jc = m.gameObject.GetComponent<JointCorrections>();
            if (jc == null) return "";
            var tr = m.gameObject.transform;
            return $" | root {tr.position} under {(tr.parent ? tr.parent.name : "-")}, moving {m.IsMoving}, bones: " + string.Join("; ", jc.BonesRigidbodies.Where(b => b != null).Select(b =>
                $"{b.name} {b.position} local {tr.InverseTransformPoint(b.position)} under {(b.transform.parent ? b.transform.parent.name : "-")} kin {b.isKinematic} grav {b.useGravity}"));
        }

        private static string Pieces(InfiniteSpawnProduct p) =>
            string.Join(",", p.objectsTodestroyWhenSpawned.Where(g => g != null).Select(g => g.name + "#" + g.transform.GetSiblingIndex()));

        private static System.Collections.Generic.IEnumerable<IMovable> Movables_() =>
            Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<IMovable>()
                .Where(m => m.gameObject.scene.IsValid() && !(m is Container c && c.IgnoreContainerAwakeWhenCopied) && !Movables.IsLocalOnly(m)
                            && !(m is FracturedDummyMovable));   // a breakable's spare shards: every game makes its own, used only once it breaks

        private sealed class Thing { public int Id; public string Name, Look, Where; public byte Flags; public Vector3 Pos; }

        private static string Look(IMovable m)
        {
            var r = m.gameObject.GetComponentInChildren<Renderer>(true);
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount + " vertices" : "-";   // runtime copies lose their mesh names
            string mat = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "-";
            int shown = m.gameObject.GetComponentsInChildren<Renderer>(false).Count(x => x.enabled);   // caps, pack pieces
            return $"{mesh}/{mat}/{shown} shown{(r != null && !r.enabled ? " hidden" : "")}".Replace(" (Instance)", "");
        }

        private static System.Collections.Generic.List<Thing> World() =>
            Movables_().Select(m => new Thing
            {
                Id = m.GlobalId, Name = m.gameObject.name, Look = Look(m), Where = Movables.WhereKey(m), Pos = m.gameObject.transform.position,
                Flags = (byte)((m.gameObject.activeInHierarchy ? 1 : 0) | (m.IsMoving ? 2 : 0)),
            }).Concat(Object.FindObjectsByType<Mop>(FindObjectsSortMode.None).SelectMany(mop => new[]
            {
                // the mop head and stick aren't movables: only the handle's top (MopGrabberHand) is
                new Thing { Id = -1 - 2 * mop.mopId, Name = "mop head", Look = "-", Where = "-", Pos = mop.transform.position, Flags = 1 },   // held still where its owner has it
                new Thing { Id = -2 - 2 * mop.mopId, Name = "mop stick, 1 m along", Look = "-", Where = "-", Flags = 1,
                            Pos = mop.mopStick != null ? mop.mopStick.transform.position + mop.mopStick.transform.forward : Vector3.zero },
            })).ToList();

        private static string MopState() => string.Join("; ", Object.FindObjectsByType<Mop>(FindObjectsSortMode.None).Select(mop =>
        {
            var g = mop.grabberHand;
            var st = mop.mopStick;
            return $"mop {mop.mopId}: head {mop.transform.position} kin {(mop.rb != null && mop.rb.isKinematic)}, grabber " +
                   (g != null ? $"{g.transform.position} kin {(g.rb != null && g.rb.isKinematic)} on {(g.OwnerSpawnPoint != null ? g.OwnerSpawnPoint.name : "-")} [{Movables.Describe(g.GlobalId)}]" : "-") +
                   ", stick " + (st != null ? $"{st.transform.position} fwd {st.transform.forward} following {st.FollowingGrabber} at {(st.lookAtTarget != null ? st.lookAtTarget.name : "-")}" : "-") +
                   $", active {Mop.IsActive}";
        }));

        // 13) every object in both worlds: same ids, names, looks, places. The client asks once it is done; the host answers.
        private static void SendWorld(bool ask)
        {
            Log.Info($"SelfTest: {MopState()}");
            var mine = World();
            var w = Wire.Begin(Expect).Byte((byte)Kind.World).Int(mine.Count).Bool(ask);
            foreach (var t in mine) w.Int(t.Id).Str(t.Name).Str(t.Look).Str(t.Where).Byte(t.Flags).Vec3(t.Pos);
            Session.SendAll(w.Str("world"));
        }

        private static void CompareWorld(int origin, System.Collections.Generic.List<Thing> theirs)
        {
            Log.Info($"SelfTest: {MopState()}");
            var mine = World();
            var here = new System.Collections.Generic.Dictionary<int, Thing>();
            var diffs = new System.Collections.Generic.List<string>();
            foreach (var t in mine) if (here.ContainsKey(t.Id)) diffs.Add($"two objects share id {t.Id} here: {here[t.Id].Name}, {t.Name}"); else here[t.Id] = t;
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (var t in theirs)
            {
                seen.Add(t.Id);
                if (!here.TryGetValue(t.Id, out var h)) { diffs.Add($"missing here: {t.Name} {t.Id} [{t.Where}] at {t.Pos}"); continue; }
                var d = new System.Collections.Generic.List<string>();
                if (h.Name.Replace("(Clone)", "") != t.Name.Replace("(Clone)", "")) d.Add($"name {h.Name}");
                if (h.Look != t.Look) d.Add($"look {h.Look} vs {t.Look}");
                if ((h.Flags & 1) != (t.Flags & 1)) d.Add((h.Flags & 1) != 0 ? "shown here only" : "hidden here only");
                bool still = ((h.Flags | t.Flags) & 2) == 0;
                if (still && h.Where != t.Where) d.Add($"at {h.Where} vs {t.Where}");
                float off = Vector3.Distance(h.Pos, t.Pos);
                if (still && off > 0.1f) d.Add($"{off * 100f:0} cm off");
                if (d.Count > 0) diffs.Add($"{t.Name} {t.Id}: {string.Join(", ", d)} ({Movables.Describe(t.Id)})");
            }
            foreach (var h in mine) if (!seen.Contains(h.Id)) diffs.Add($"only here: {h.Name} {h.Id} [{h.Where}] at {h.Pos}");
            foreach (var d in diffs.Take(80)) Log.Warn($"SelfTest world: {d}");
            string what = $"world matches P{origin + 1}'s: {theirs.Count} objects there, {mine.Count} here, {diffs.Count} difference(s)";
            if (diffs.Count == 0) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}");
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
