using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace RelayCoop
{
    internal static class MovMsg
    {
        public const Msg Spawn = (Msg)40;     // creator -> all: new object as the game's own save pack
        public const Msg Destroy = (Msg)41;   // any -> all: object gone
        public const Msg Place = (Msg)42;     // owner -> all: object now on spot / free / in my hand, with pose
        public const Msg Poses = (Msg)43;     // owner -> all, unreliable: poses of moving objects
        public const Msg Rest = (Msg)44;      // owner -> all: object stopped moving here
        public const Msg Claim = (Msg)45;     // client -> host: I take these objects
        public const Msg Owner = (Msg)46;     // host -> all (grant) or one (deny): owner/holder truth
        public const Msg State = (Msg)47;     // owner -> all: cooking state correction
        public const Msg Sync = (Msg)48;      // host -> joining client: full owner/holder/placement table
        public const Msg Missing = (Msg)49;   // client -> host: send me Spawns for these ids
    }

    // Movable objects (ingredients, pans, plates, tools). Each object has an owner slot that simulates it and
    // streams its pose; everyone else drives it kinematically from that stream. A holder slot marks an object
    // in some player's hand: on the other machines it is kinematic and IsMoving, so it can't be grabbed.
    public sealed partial class Movables : Module
    {
        internal sealed class Track
        {
            public int Id;
            public IMovable M;
            public int Owner;
            public int Holder = -1;
            public int ClaimBy = -1;
            public float ClaimTime = -10f;
            // owner side
            public Vector3 SentPos;
            public Quaternion SentRot = Quaternion.identity;
            public bool Streaming;
            public int StillTicks;
            public int StateSig;
            public Spot LastSpot = new Spot { Kind = 255 };
            public Vector3 LastPlacePos;
            // non-owner side
            public bool Driven, Forced, SavedKinematic, SetMoving;
            public CollisionDetectionMode SavedMode;
            public readonly List<Sample> Buf = new List<Sample>(12);
            public float LastRecv;
            public Vector3 AuthPos;
            public float LastAutoClaim = -10f;
            public float DeadSince = -1f;
            public bool LocalOnly;   // runtime object the others can't have (no save pack): never streamed or claimed
        }

        internal struct Sample { public float T; public Vector3 P; public Quaternion R; }

        internal struct Spot { public byte Kind; public int A; public short B; }
        private const byte SpotFree = 0, SpotScene = 1, SpotMovable = 2, SpotHand = 3;

        private const float InterpDelay = 0.1f, ClaimWindow = 1f, DriveTimeout = 1.5f, MoveEps2 = 0.002f * 0.002f;
        private const int MaxPerPacket = 40;

        private static readonly Dictionary<int, Track> byId = new Dictionary<int, Track>();
        private static readonly Dictionary<IMovable, Track> byObj = new Dictionary<IMovable, Track>();
        private static readonly HashSet<Track> active = new HashSet<Track>();
        private static readonly List<KeyValuePair<IMovable, int>> born = new List<KeyValuePair<IMovable, int>>();
        private static readonly List<IMovable> applyBorn = new List<IMovable>();
        private static readonly List<Track> gone = new List<Track>();
        private static readonly HashSet<int> remoteGone = new HashSet<int>();
        private static readonly Dictionary<IMovable, SpawnPoint> placedAt = new Dictionary<IMovable, SpawnPoint>();
        private static readonly List<IMovable> placedOrder = new List<IMovable>();
        private static readonly List<KeyValuePair<Container, float>> attachLater = new List<KeyValuePair<Container, float>>();
        private static readonly List<IMovable> autoClaims = new List<IMovable>();
        private static readonly List<Track> scratch = new List<Track>();
        private static readonly List<Track> dead = new List<Track>();
        private static readonly HashSet<int> missed = new HashSet<int>();
        private static int applying;
        private static float graceUntil, rescanAt, stateTimer;

        // True while this module applies a remote change (its own hooks stay quiet).
        public static bool Applying => applying > 0;
        private static bool Live => Session.Active && Session.WorldReady;
        private static int Local => Session.LocalSlot;
        private static float Now => Time.realtimeSinceStartup;
        private static ActionsManager AM => WIUtils.Singleton<ActionsManager>.Me;

        // ------------------------------------------------------------------ public API

        /// <summary>One line on how this machine tracks an object, for test failures.</summary>
        internal static string Describe(int id) =>
            byId.TryGetValue(id, out var t)
                ? $"owner P{t.Owner + 1}, holder {(t.Holder < 0 ? "-" : "P" + (t.Holder + 1))}, local-only {t.LocalOnly}, driven {t.Driven}, state sig {t.StateSig}"
                : "not tracked";

        public static IMovable Find(int id)
        {
            if (byId.TryGetValue(id, out var t) && Alive(t.M)) return t.M;
            // An id a full scan already missed (another machine's local-only object) never triggers another one.
            if (!Live || Now < rescanAt || missed.Contains(id)) return null;
            rescanAt = Now + 1f;
            Rescan();
            if (byId.TryGetValue(id, out t) && Alive(t.M)) return t.M;
            if (missed.Count > 4096) missed.Clear();
            missed.Add(id);
            return null;
        }

        public static int OwnerOf(int id) => byId.TryGetValue(id, out var t) ? t.Owner : 0;

        // Slot of the player holding it in hand, or -1.
        public static int HolderOf(IMovable m) => m != null && byObj.TryGetValue(m, out var t) ? t.Holder : -1;

        public static bool IsRemoteHeld(IMovable m) { int h = HolderOf(m); return h >= 0 && h != Local; }

        // ------------------------------------------------------------------ module

        public override void Init()
        {
            Session.On(MovMsg.Spawn, OnSpawn);
            Session.On(MovMsg.Destroy, OnDestroyMsg);
            Session.On(MovMsg.Place, OnPlace);
            Session.On(MovMsg.Poses, OnPoses);
            Session.On(MovMsg.Rest, OnRest);
            Session.On(MovMsg.Claim, OnClaim);
            Session.On(MovMsg.Owner, OnOwner);
            Session.On(MovMsg.State, OnState);
            Session.On(MovMsg.Sync, OnSync);
            Session.On(MovMsg.Missing, OnMissing);
            Session.WorldEntered += OnWorldEntered;
            Session.WorldExited += ResetAll;
            Session.Ended += _ => ResetAll();
            Session.PlayerLeft += OnPlayerLeft;
            Session.PlayerReady += OnPlayerReady;
            Session.NetTick += OnNetTick;
        }

        public override void Update()
        {
            if (!Live)
            {
                if (born.Count > 0 || gone.Count > 0 || placedOrder.Count > 0) { born.Clear(); gone.Clear(); placedOrder.Clear(); placedAt.Clear(); }
                return;
            }
            FlushBorn();
            FlushGone();
            Drive();
            ReconcileHand();
            FlushAttachLater();
            stateTimer += Time.unscaledDeltaTime;
            if (stateTimer >= 1f) { stateTimer = 0f; SendStates(); }
        }

        public override void LateUpdate()
        {
            if (Live) FlushPlaced();
        }

        // ------------------------------------------------------------------ registry

        private static bool Alive(object m) => m is UnityEngine.Object o && o != null;

        private static Track TrackOf(IMovable m) => m != null && byObj.TryGetValue(m, out var t) ? t : null;

        private static Track GetTrack(int id)
        {
            if (!byId.TryGetValue(id, out var t)) byId[id] = t = new Track { Id = id };
            return t;
        }

        private static bool Eligible(IMovable m) => !(m is Container c && c.IgnoreContainerAwakeWhenCopied);

        private static Track Know(IMovable m)
        {
            if (byObj.TryGetValue(m, out var t)) return t;
            t = GetTrack(m.GlobalId);
            if (Alive(t.M) && !ReferenceEquals(t.M, m)) Log.Warn($"Two objects share id {t.Id}: {t.M.gameObject.name} and {m.gameObject.name}");
            if (t.M != null) byObj.Remove(t.M);
            t.M = m;
            byObj[m] = t;
            var tr = m.gameObject.transform;
            t.SentPos = t.AuthPos = t.LastPlacePos = tr.position;
            t.SentRot = tr.rotation;
            t.StateSig = StateSig(m);
            t.DeadSince = -1f;
            t.LocalOnly = !(m is ISaveable) && m.gameObject.name.EndsWith("(Clone)");
            if (t.Holder >= 0 && t.Holder != Local) RemoteHold(t);
            if (t.Holder >= 0 || t.Driven) Touch(t);
            return t;
        }

        private static void Rescan()
        {
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (mb is IMovable m && !byObj.ContainsKey(m) && Eligible(m) && !IsBornPending(m)) Know(m);
        }

        // Movables placed in the kitchen scene itself are not in the save, so each machine would hand them a
        // lazy id from its own range. Give them an id from their place in the scene instead, the same everywhere.
        // Saved and spawned objects are always instantiated, so their names end in (Clone) and keep their ids.
        private static void AssignSceneIds()
        {
            int n = 0;
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(mb is IMovable m) || mb.gameObject.name.EndsWith("(Clone)") || !mb.gameObject.scene.IsValid()) continue;
                int id = (SceneKeys.Id(mb) & 0x3FFFFFFF) | 0x40000000;   // bit 30: outside every slot's NetIds range
                if (m.GlobalId != id) m.GlobalId = id;
                n++;
            }
            if (n > 0) Log.Info($"{n} movables placed in the scene got scene-based ids");
        }

        private static bool IsBornPending(IMovable m)
        {
            foreach (var b in born) if (ReferenceEquals(b.Key, m)) return true;
            return false;
        }

        private static void ResetAll()
        {
            foreach (var t in byId.Values)
            {
                if (!Alive(t.M)) continue;
                try
                {
                    var rb = Rb(t.M);
                    if (t.Forced && rb != null) { rb.isKinematic = t.SavedKinematic; rb.collisionDetectionMode = t.SavedMode; }
                    if (t.SetMoving) t.M.IsMoving = false;
                }
                catch (Exception e) { Guard.Report("Movables.ResetAll", e); }
            }
            byId.Clear(); byObj.Clear(); active.Clear(); born.Clear(); applyBorn.Clear(); gone.Clear(); remoteGone.Clear(); missed.Clear();
            placedAt.Clear(); placedOrder.Clear(); attachLater.Clear();
        }

        private static void OnWorldEntered()
        {
            ResetAll();
            // Objects the snapshot load creates a little late must not come back to the host as new spawns.
            graceUntil = Now + 1.5f;
            AssignSceneIds();
            Rescan();
            var hand = LocalHand();
            var held = hand != null ? hand.spawn : null;
            if (held == null) return;
            var t = Know(held);
            if (Session.IsHost) t.Holder = Local;
            else
            {
                // The snapshot puts the host's held item into our hand; the host is the one holding it.
                ReleaseIfLocalHand(held);
                SetHolder(t, 0);
            }
        }

        // ------------------------------------------------------------------ hook entry points (from MovablesPatches)

        internal static void OnBorn(IMovable m)
        {
            if (!Session.Active) return;
            if (Applying) { applyBorn.Add(m); return; }
            if (!Session.WorldReady) return;
            born.Add(new KeyValuePair<IMovable, int>(m, Time.frameCount));
        }

        internal static void OnGone(IMovable m)
        {
            if (Live && byObj.TryGetValue(m, out var t)) gone.Add(t);
        }

        internal static void MarkPlaced(IMovable m, SpawnPoint where)
        {
            if (!Live || Applying || m == null) return;
            if (!placedAt.ContainsKey(m)) placedOrder.Add(m);
            placedAt[m] = where;
        }

        internal static void OnLocalMove(IMovable what, SpawnPoint where)
        {
            if (!Live || Applying || what == null) return;
            LocalClaim(what, where is PlayerHandSpawnPoint);
        }

        internal static void OnLocalThrow(IMovable m)
        {
            if (!Live || Applying || m == null || !m.IsThrow) return;
            LocalClaim(m, false);
            MarkPlaced(m, null);
        }

        internal static bool AllowBreak(IMovable m)
        {
            if (!Live || Applying) return true;
            var t = TrackOf(m);
            return t == null || t.Owner == Local;
        }

        // Pouring, seasoning and blending happen only on the machine of the player doing them, so that
        // machine must own the target or the owner's next state correction would wipe the result.
        // Melting, taps and machines add on every machine, so only our own held pourer or context action claims.
        internal static void OnLocalPour(IMovable target, VirtualProductSphereTrigger sphere)
        {
            var tr = sphere != null && sphere.Owner != null ? sphere.Owner.ownerTransporter : null;
            if (tr != null && IsLocallyHeld(tr.GetComponentInParent<IMovable>())) ContentClaim(target);
        }

        // Direct adds (pipette, ladle, filling from a bottle) run inside the local player's context action on that object.
        internal static void OnContentAdded(IMovable target)
        {
            var csc = WIUtils.Singleton<ContextStrategyController>.Me;
            var cur = csc != null ? csc.CurrentContext : null;
            if (target == null || cur == null) return;
            if (Related(cur.SrcData, target) || Related(cur.DestData, target)) ContentClaim(target);
        }

        private static bool Related(Component d, IMovable m)
        {
            if (d == null || !Alive(m)) return false;
            Transform a = d.transform, b = m.gameObject.transform;
            return a.IsChildOf(b) || b.IsChildOf(a);
        }

        private static bool IsLocallyHeld(IMovable m)
        {
            if (!Alive(m) || Player.Me == null) return false;
            var hand = LocalHand();
            return ReferenceEquals(Player.Me.ActiveMovable, m) || (hand != null && ReferenceEquals(hand.spawn, m));
        }

        private static void ContentClaim(IMovable m)
        {
            if (!Live || Applying || m == null) return;
            var t = TrackOf(m);
            if (t == null || t.Owner == Local || t.Holder >= 0 || Now - t.LastAutoClaim < 2f) return;
            t.LastAutoClaim = Now;
            LocalClaim(m, false);
        }

        // ------------------------------------------------------------------ ownership

        internal static void LocalClaim(IMovable root, bool hold)
        {
            if (!Live || Applying || root == null || Local < 0) return;
            var entries = new List<KeyValuePair<Track, bool>>();
            foreach (var m in ClaimSet(root))
            {
                var t = TrackOf(m);
                if (t == null || t.LocalOnly) continue;   // not announced yet: its Spawn carries the ownership
                if (t.Holder >= 0 && t.Holder != Local) continue;
                bool isRoot = ReferenceEquals(m, root);
                bool h = hold && isRoot;
                int holder = h ? Local : (isRoot && t.Holder == Local ? -1 : t.Holder);
                if (t.Owner == Local && t.Holder == holder) continue;
                t.ClaimBy = Local; t.ClaimTime = Now;
                ApplyOwner(t, Local, holder);
                entries.Add(new KeyValuePair<Track, bool>(t, h));
            }
            if (entries.Count == 0) return;
            if (Session.IsHost)
            {
                var list = new List<Track>();
                foreach (var e in entries) list.Add(e.Key);
                Session.SendAll(OwnerMsg(list));
                return;
            }
            var w = Wire.Begin(MovMsg.Claim).Short((short)entries.Count);
            foreach (var e in entries) w.Int(e.Key.Id).Bool(e.Value);
            Session.SendToHost(w);
        }

        private static List<IMovable> ClaimSet(IMovable root)
        {
            var list = new List<IMovable> { root };
            void Add(IMovable x) { if (Alive(x) && !list.Contains(x)) list.Add(x); }
            if (root is Container c) foreach (var x in c.MovablesRecursive) Add(x);
            if (root is Tool tool && tool.spawnPoints != null) foreach (var sp in tool.spawnPoints) if (sp != null) Add(sp.spawn);
            foreach (var x in root.gameObject.GetComponentsInChildren<IMovable>(true)) Add(x);
            return list;
        }

        private static void ApplyOwner(Track t, int owner, int holder)
        {
            int old = t.Owner;
            t.Owner = owner;
            bool alive = Alive(t.M);
            if (owner == Local && old != Local)
            {
                t.Driven = false; t.Buf.Clear(); t.Streaming = false;
                if (alive) { var tr = t.M.gameObject.transform; t.SentPos = tr.position; t.SentRot = tr.rotation; t.StateSig = StateSig(t.M); }
            }
            else if (owner != Local && old == Local)
            {
                t.Streaming = false;
                if (alive) t.AuthPos = t.M.gameObject.transform.position;
            }
            SetHolder(t, holder);
            Touch(t);
        }

        private static void SetHolder(Track t, int holder)
        {
            if (t.Holder == holder) return;
            bool wasRemote = t.Holder >= 0 && t.Holder != Local;
            t.Holder = holder;
            if (holder >= 0 && holder != Local && !wasRemote && Alive(t.M)) RemoteHold(t);
            Touch(t);
        }

        // Another player took it into the hand: leave containers and spots the way a local pick does.
        private static void RemoteHold(Track t)
        {
            var m = t.M;
            applying++;
            try
            {
                ReleaseIfLocalHand(m);
                if (m.PhysicsController != null && m.AttachedMovable != null) m.PhysicsController.Detach();
                if (m.OwnerSpawnPoint != null) m.OwnerSpawnPoint.UnregisterMovable(m);
                var tr = m.gameObject.transform;
                if (tr.parent != null && tr.parent.GetComponent<SpawnPoint>() != null) tr.SetParent(null, true);
            }
            catch (Exception e) { Guard.Report("Movables.RemoteHold", e); }
            finally { applying--; }
        }

        private static void Touch(Track t)
        {
            active.Add(t);
            UpdatePhysics(t);
        }

        // Kinematic while someone else drives or holds it; the game's own physics state comes back afterwards.
        private static void UpdatePhysics(Track t)
        {
            var m = t.M;
            if (!Alive(m)) return;
            bool remoteHeld = t.Holder >= 0 && t.Holder != Local;
            bool wantKin = remoteHeld || t.Driven;
            var rb = Rb(m);
            if (rb != null)
            {
                if (wantKin)
                {
                    if (!t.Forced) { t.Forced = true; t.SavedKinematic = rb.isKinematic; t.SavedMode = rb.collisionDetectionMode; }
                    if (!rb.isKinematic) { rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.isKinematic = true; }
                }
                else if (t.Forced)
                {
                    t.Forced = false;
                    rb.isKinematic = t.SavedKinematic;
                    rb.collisionDetectionMode = t.SavedMode;
                    if (!rb.isKinematic) rb.WakeUp();
                }
            }
            if (remoteHeld != t.SetMoving) { t.SetMoving = remoteHeld; m.IsMoving = remoteHeld; }
            else if (remoteHeld && !m.IsMoving) m.IsMoving = true;   // ContainsTrigger.Detach clears it
        }

        private static Rigidbody Rb(IMovable m)
        {
            var pc = m.PhysicsController;
            // MoveRigidbody adds a Rigidbody when there is none (skewered parts have none on purpose).
            return pc != null && pc.GetComponent<Rigidbody>() != null ? pc.MoveRigidbody : null;
        }

        private static PlayerHandSpawnPoint LocalHand() => Player.Me != null ? Player.Me.MainSpawnPoint as PlayerHandSpawnPoint : null;

        private static void ReleaseIfLocalHand(IMovable m)
        {
            var hand = LocalHand();
            if (hand == null || !ReferenceEquals(hand.spawn, m)) return;
            applying++;
            try { hand.UnregisterMovable(m); }
            catch (Exception e) { Guard.Report("Movables.ReleaseHand", e); }
            finally { applying--; }
        }

        // The host refused our grab, or someone else took it: our hand lets go.
        private static void ReconcileHand()
        {
            var hand = LocalHand();
            var held = hand != null ? hand.spawn : null;
            var t = TrackOf(held);
            if (t == null || t.Owner == Local) return;
            var am = AM;
            if (am != null && am.IsCurrentMovable(held)) return;
            Log.Info($"Lost {held.gameObject.name} to {Session.NameOf(t.Owner)}");
            ReleaseIfLocalHand(held);
            if (t.Holder >= 0 && t.Holder != Local) RemoteHold(t);
            Touch(t);
        }

        private static Writer OwnerMsg(List<Track> list)
        {
            var w = Wire.Begin(MovMsg.Owner).Short((short)list.Count);
            foreach (var t in list) w.Int(t.Id).Byte((byte)t.Owner).Byte((byte)(t.Holder + 1));
            return w;
        }

        private static void OnClaim(Reader r)
        {
            if (!Session.IsHost) return;
            int s = r.Origin, n = r.Short();
            var grant = new List<Track>();
            var deny = new List<Track>();
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                bool hold = r.Bool();
                if (Find(id) == null) continue;   // nothing here to own
                var t = byId[id];
                bool busy = t.Holder >= 0 && t.Holder != s;
                bool contested = t.Owner != s && t.ClaimBy >= 0 && t.ClaimBy != s && Now - t.ClaimTime < ClaimWindow;
                if (busy || contested) { deny.Add(t); continue; }
                t.ClaimBy = s; t.ClaimTime = Now;
                ApplyOwner(t, s, hold ? s : (t.Holder == s ? -1 : t.Holder));
                grant.Add(t);
            }
            if (grant.Count > 0) Session.SendAll(OwnerMsg(grant));
            if (deny.Count == 0) return;
            Session.SendTo(s, OwnerMsg(deny));
            // The loser already moved its copy and dropped the owner's updates meanwhile: put it back.
            foreach (var t in deny) Session.SendTo(s, PlaceMsg(t));
            Log.Info($"Refused {deny.Count} grab(s) by {Session.NameOf(s)}: taken first");
        }

        private static Writer PlaceMsg(Track t)
        {
            var tr = t.M.gameObject.transform;
            var w = Wire.Begin(MovMsg.Place).Int(t.Id);
            WriteSpot(w, t.Holder >= 0 ? new Spot { Kind = SpotHand, A = t.Holder } : SpotOf(t.M.OwnerSpawnPoint));
            return w.Vec3(tr.position).Quat(tr.rotation);
        }

        private static void OnOwner(Reader r)
        {
            if (Session.IsHost || r.Origin != 0) return;
            int n = r.Short();
            for (int i = 0; i < n; i++)
            {
                var t = GetTrack(r.Int());
                int owner = r.Byte(), holder = r.Byte() - 1;
                if (!Alive(t.M)) Find(t.Id);
                ApplyOwner(t, owner, holder);
            }
        }

        private static void OnPlayerLeft(Peer p)
        {
            if (!Session.Active || p.IsLocal) return;
            foreach (var t in byId.Values)
            {
                if (t.Holder == p.Slot) SetHolder(t, -1);
                if (t.Owner == p.Slot) ApplyOwner(t, 0, t.Holder);
            }
        }

        // ------------------------------------------------------------------ spots

        private static Spot SpotOf(SpawnPoint sp)
        {
            if (sp == null) return new Spot();
            if (sp is PlayerHandSpawnPoint) return new Spot { Kind = SpotHand, A = Local };
            if (sp is Spawnpoints.TemporarySpawnpoint tmp)
            {
                var parent = Traverse.Create(tmp).Field("parentSpawnPoint").GetValue<SpawnPoint>();
                return parent != null && parent != sp ? SpotOf(parent) : new Spot();
            }
            if (sp.GetType().Name.StartsWith("Temporary")) return new Spot();
            var owner = sp.GetComponentInParent<IMovable>();
            if (owner != null)
            {
                short idx = SpotIndex(owner, sp);
                return idx == short.MinValue ? new Spot() : new Spot { Kind = SpotMovable, A = owner.GlobalId, B = idx };
            }
            return new Spot { Kind = SpotScene, A = SceneKeys.Id(sp) };
        }

        private static List<SpawnPoint> OwnList(IMovable o) => o is WorkStand ws ? ws.spawnPoints : o is Tool tl ? tl.spawnPoints : null;

        // Index in the owner's spawnPoints list, or -(child index + 1) when it is not listed.
        private static short SpotIndex(IMovable owner, SpawnPoint sp)
        {
            var list = OwnList(owner);
            int i = list != null ? list.IndexOf(sp) : -1;
            if (i >= 0) return (short)i;
            i = Array.IndexOf(owner.gameObject.GetComponentsInChildren<SpawnPoint>(true), sp);
            return i >= 0 ? (short)-(i + 1) : short.MinValue;
        }

        private static SpawnPoint ResolveSpot(Spot s)
        {
            if (s.Kind == SpotScene) return SceneKeys.Find<SpawnPoint>(s.A);
            if (s.Kind != SpotMovable) return null;
            var owner = Find(s.A);
            if (owner == null) return null;
            if (s.B >= 0)
            {
                var list = OwnList(owner);
                return list != null && s.B < list.Count ? list[s.B] : null;
            }
            var all = owner.gameObject.GetComponentsInChildren<SpawnPoint>(true);
            int i = -s.B - 1;
            return i < all.Length ? all[i] : null;
        }

        private static bool SameSpot(Spot a, Spot b) => a.Kind == b.Kind && a.A == b.A && a.B == b.B;

        private static void WriteSpot(Writer w, Spot s)
        {
            w.Byte(s.Kind);
            if (s.Kind == SpotScene) w.Int(s.A);
            else if (s.Kind == SpotMovable) w.Int(s.A).Short(s.B);
            else if (s.Kind == SpotHand) w.Byte((byte)s.A);
        }

        private static Spot ReadSpot(Reader r)
        {
            var s = new Spot { Kind = r.Byte() };
            if (s.Kind == SpotScene) s.A = r.Int();
            else if (s.Kind == SpotMovable) { s.A = r.Int(); s.B = r.Short(); }
            else if (s.Kind == SpotHand) s.A = r.Byte();
            return s;
        }

        // ------------------------------------------------------------------ placement

        private static void FlushPlaced()
        {
            if (placedOrder.Count == 0) return;
            var am = AM;
            foreach (var m in placedOrder)
            {
                try
                {
                    var where = placedAt[m];
                    var t = TrackOf(m);
                    if (t == null || !Alive(m) || t.Owner != Local) continue;
                    if (am != null && am.IsCurrentMovable(m)) continue;   // mid-move: OnMoveEnd reports the end
                    var sp = m.OwnerSpawnPoint != null ? m.OwnerSpawnPoint : where;
                    if (!Alive(sp)) sp = null;
                    if (sp is TrashSpawnPoint) continue;
                    var spot = SpotOf(sp);
                    var tr = m.gameObject.transform;
                    if (spot.Kind == SpotHand) t.Holder = Local;
                    else if (t.Holder == Local) t.Holder = -1;
                    if (SameSpot(spot, t.LastSpot) && (tr.position - t.LastPlacePos).sqrMagnitude < 1e-4f) continue;
                    t.LastSpot = spot; t.LastPlacePos = tr.position;
                    t.SentPos = tr.position; t.SentRot = tr.rotation;
                    var w = Wire.Begin(MovMsg.Place).Int(t.Id);
                    WriteSpot(w, spot);
                    Session.SendAll(w.Vec3(tr.position).Quat(tr.rotation));
                }
                catch (Exception e) { Guard.Report("Movables.FlushPlaced", e); }
            }
            placedOrder.Clear();
            placedAt.Clear();
        }

        private static void OnPlace(Reader r)
        {
            int id = r.Int();
            var s = ReadSpot(r);
            var pos = r.Vec3();
            var rot = r.Quat();
            if (Find(id) == null) return;
            var t = byId[id];
            bool denied = r.Origin == 0 && t.ClaimBy == Local && Now - t.ClaimTime < 5f;   // the host's fix after refusing our claim
            if (t.Owner == Local || (r.Origin != t.Owner && !denied)) return;
            ApplyPlace(t, s, pos, rot, r.Origin);
        }

        // Puts it where the owner put it without ActionsManager (that would use our own player and hand).
        private static void ApplyPlace(Track t, Spot s, Vector3 pos, Quaternion rot, int origin)
        {
            var m = t.M;
            applying++;
            try
            {
                var tr = m.gameObject.transform;
                if (s.Kind == SpotHand)
                {
                    if (s.A != Local) SetHolder(t, s.A);
                    tr.SetPositionAndRotation(pos, rot);
                    t.AuthPos = pos;
                    return;
                }
                if (t.Holder >= 0 && t.Holder != Local) SetHolder(t, -1);
                ReleaseIfLocalHand(m);
                t.Driven = false; t.Buf.Clear();
                UpdatePhysics(t);
                var sp = ResolveSpot(s);
                var handler = sp != null ? sp.GetComponentInParent<IMovableSpawnPointRegisterHandler>() : null;
                bool sameContainer = handler != null && ReferenceEquals(m.AttachedMovable, handler);
                if (!sameContainer)
                {
                    if (m.AttachedMovable != null && m.PhysicsController != null) m.PhysicsController.Detach();
                    if (m.OwnerSpawnPoint != null && m.OwnerSpawnPoint != sp) m.OwnerSpawnPoint.UnregisterMovable(m);
                }
                if (tr.parent != null && tr.parent.GetComponent<PlayerHandSpawnPoint>() != null) tr.SetParent(null, true);
                tr.SetPositionAndRotation(pos, rot);
                if (sp != null && !(sp is TrashSpawnPoint))
                {
                    // Containers take contents by trigger overlap, not RegisterMovable (same as ActionsManager.OnMoveEnd).
                    if (handler == null) { if (m.OwnerSpawnPoint != sp) sp.RegisterMovable(m, copy: false, pay: false, playSound: true, fromSave: false); }
                    else if (handler is Container c) attachLater.Add(new KeyValuePair<Container, float>(c, Now + 0.15f));
                }
                if (m is Container self) attachLater.Add(new KeyValuePair<Container, float>(self, Now + 0.15f));
                t.AuthPos = pos;
            }
            catch (Exception e) { Guard.Report("Movables.ApplyPlace", e); }
            finally { applying--; }
        }

        private static void FlushAttachLater()
        {
            for (int i = attachLater.Count - 1; i >= 0; i--)
            {
                if (attachLater[i].Value > Now) continue;
                var c = attachLater[i].Key;
                attachLater.RemoveAt(i);
                if (c != null && c.ContainsTrigger != null && !c.IsMoving) Guard.Run("Movables.Attach", c.ContainsTrigger.AttachByOverlap);
            }
        }

        // ------------------------------------------------------------------ poses

        private static void OnNetTick()
        {
            if (!Live || Local < 0) return;
            Writer w = null;
            int n = 0;
            bool havePlayer = Player.Me != null;
            var player = havePlayer ? Player.Me.transform.position : Vector3.zero;
            autoClaims.Clear();
            foreach (var t in byId.Values)
            {
                var m = t.M;
                if (!Alive(m) || t.LocalOnly) continue;
                var tr = m.gameObject.transform;
                var p = tr.position;
                var q = tr.rotation;
                if (t.Owner == Local)
                {
                    if ((p - t.SentPos).sqrMagnitude > MoveEps2 || Quaternion.Angle(q, t.SentRot) > 1f)
                    {
                        if (w == null) { w = Wire.Begin(MovMsg.Poses).Byte(0); n = 0; }
                        w.Int(t.Id).Vec3(p);
                        WriteRot(w, q);
                        t.SentPos = p; t.SentRot = q; t.Streaming = true; t.StillTicks = 0;
                        if (++n == MaxPerPacket) { SendPoses(w, n); w = null; }
                    }
                    else if (t.Streaming && ++t.StillTicks >= 5)
                    {
                        t.Streaming = false;
                        Session.SendAll(Wire.Begin(MovMsg.Rest).Int(t.Id).Vec3(p).Quat(q));
                    }
                }
                else if (havePlayer) MaybeAutoClaim(t, m, p, player);
            }
            if (w != null && n > 0) SendPoses(w, n);
            foreach (var m in autoClaims) LocalClaim(m, false);
        }

        // Our own physics pushed an object someone else owns (we bumped or knocked it): our simulation takes over.
        private static void MaybeAutoClaim(Track t, IMovable m, Vector3 p, Vector3 player)
        {
            if (t.Driven || t.Holder >= 0 || Now - t.LastAutoClaim < 2f) return;
            if ((p - t.AuthPos).sqrMagnitude < 0.05f * 0.05f || (p - player).sqrMagnitude > 9f) return;
            var rb = Rb(m);
            if (rb == null || rb.isKinematic || rb.IsSleeping()) return;
            t.LastAutoClaim = Now;
            autoClaims.Add(m);
        }

        private static void SendPoses(Writer w, int n)
        {
            w.Buffer[Wire.HeaderSize] = (byte)n;
            Session.SendAll(w, reliable: false);
        }

        private static void WriteRot(Writer w, Quaternion q)
        {
            q.Normalize();
            w.Short((short)(q.x * 32767f)).Short((short)(q.y * 32767f)).Short((short)(q.z * 32767f)).Short((short)(q.w * 32767f));
        }

        private static Quaternion ReadRot(Reader r)
        {
            var q = new Quaternion(r.Short() / 32767f, r.Short() / 32767f, r.Short() / 32767f, r.Short() / 32767f);
            q.Normalize();
            return q;
        }

        private static void OnPoses(Reader r)
        {
            int n = r.Byte();
            float now = Now;
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                var p = r.Vec3();
                var q = ReadRot(r);
                if (Find(id) == null) continue;
                var t = byId[id];
                if (t.Owner != r.Origin || t.Owner == Local) continue;
                t.Buf.Add(new Sample { T = now, P = p, R = q });
                if (t.Buf.Count > 12) t.Buf.RemoveAt(0);
                t.LastRecv = now;
                if (!t.Driven) { t.Driven = true; Touch(t); }
            }
        }

        private static void OnRest(Reader r)
        {
            int id = r.Int();
            var p = r.Vec3();
            var q = r.Quat();
            if (!byId.TryGetValue(id, out var t) || t.Owner != r.Origin || t.Owner == Local || !Alive(t.M)) return;
            t.Driven = false;
            t.Buf.Clear();
            UpdatePhysics(t);
            t.M.gameObject.transform.SetPositionAndRotation(p, q);
            var rb = Rb(t.M);
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            t.AuthPos = p;
        }

        // Moves remote-driven objects ~100 ms behind the stream and keeps them kinematic / IsMoving.
        private static void Drive()
        {
            if (active.Count == 0) return;
            float now = Now, rt = now - InterpDelay;
            scratch.Clear();
            scratch.AddRange(active);
            foreach (var t in scratch)
            {
                try
                {
                    if (!Alive(t.M)) { active.Remove(t); continue; }
                    if (t.Driven)
                    {
                        var b = t.Buf;
                        if (b.Count > 0)
                        {
                            while (b.Count >= 2 && b[1].T <= rt) b.RemoveAt(0);
                            Vector3 p; Quaternion q;
                            if (b.Count >= 2 && rt > b[0].T)
                            {
                                float k = Mathf.Clamp01((rt - b[0].T) / Mathf.Max(1e-4f, b[1].T - b[0].T));
                                p = Vector3.Lerp(b[0].P, b[1].P, k);
                                q = Quaternion.Slerp(b[0].R, b[1].R, k);
                            }
                            else { p = b[0].P; q = b[0].R; }
                            t.M.gameObject.transform.SetPositionAndRotation(p, q);
                        }
                        if (now - t.LastRecv > DriveTimeout)
                        {
                            t.Driven = false;
                            b.Clear();
                            t.AuthPos = t.M.gameObject.transform.position;
                        }
                    }
                    UpdatePhysics(t);
                    if (!t.Driven && !t.Forced && !t.SetMoving) active.Remove(t);
                }
                catch (Exception e) { Guard.Report("Movables.Drive", e); }
            }
        }

        // ------------------------------------------------------------------ spawn / destroy

        private static void FlushBorn()
        {
            for (int i = 0; i < born.Count;)
            {
                var m = born[i].Key;
                // A frame later, so stats and meshes set right after Instantiate are in the pack.
                if (born[i].Value >= Time.frameCount) { i++; continue; }
                born.RemoveAt(i);
                try
                {
                    if (!Alive(m) || byObj.ContainsKey(m) || !Eligible(m)) continue;
                    bool grace = Now < graceUntil;
                    var t = Know(m);
                    t.Owner = grace ? 0 : Local;
                    t.ClaimBy = t.Owner; t.ClaimTime = Now;
                    var hand = LocalHand();
                    t.Holder = hand != null && ReferenceEquals(hand.spawn, m) ? Local : -1;
                    if (grace) continue;
                    var w = BuildSpawn(m, t);
                    if (w != null) Session.SendAll(w);
                    else { t.LocalOnly = true; Log.Warn($"Can't share new {m.gameObject.name}: it has no save pack"); }
                }
                catch (Exception e) { Guard.Report("Movables.FlushBorn", e); }
            }
        }

        private static Writer BuildSpawn(IMovable m, Track t)
        {
            if (!(m is ISaveable sv)) return null;
            var pack = sv.SaveYourself();
            if (!(pack is MovableSave)) return null;
            string json = JsonConvert.SerializeObject(pack, typeof(ISavePack), SaveUtility.JsonSerializerSettings);
            byte[] bin = pack.BinaryData(out _, out var data) && data != null ? data : new byte[0];
            var w = Wire.Begin(MovMsg.Spawn).Int(t.Id).Byte((byte)t.Owner);
            WriteSpot(w, SpotOf(m.OwnerSpawnPoint));
            return w.Str(json).Bytes(bin);
        }

        private static void OnSpawn(Reader r)
        {
            int id = r.Int();
            int owner = r.Byte();
            var s = ReadSpot(r);
            string json = r.Str();
            var bin = r.Bytes();
            // A client creates only its own objects; the host also resends other players' (Missing).
            if (r.Origin != 0 || Session.Get(owner) == null) owner = r.Origin;
            if (Find(id) != null) return;
            MovableSave ms;
            try
            {
                ms = JsonConvert.DeserializeObject<ISavePack>(json, NetSaveBinder.JsonSettings) as MovableSave;
                if (ms != null && bin.Length > 0) NetSaveBinder.CheckBinary(bin);
            }
            catch (Exception e) { Log.Warn($"Spawn {id} from {Session.NameOf(r.Origin)} rejected: {e.Message}"); return; }
            if (ms == null) { Log.Warn($"Spawn {id}: not a movable pack"); return; }
            // Saved spawn point ids are ambiguous (first free one wins); the Spot below places it exactly.
            ms.spawnPointId = -1;
            ms.movableId = id;
            applyBorn.Clear();
            applying++;
            try
            {
                if (bin.Length > 0) ms.DeserializeBinary(new Dictionary<int, byte[]> { { id, bin } });
                ms.AfterLoad();
                (ms as ILoadActionsHandler)?.HandleAfterLoadAll();
            }
            finally { applying--; }
            IMovable m = null;
            foreach (var b in applyBorn) if (Alive(b) && b.GlobalId == id) m = b;
            applyBorn.Clear();
            if (m == null) { Log.Warn($"Spawn {id} (asset {ms.assetId}) did not create an object"); return; }
            var t = Know(m);
            t.ClaimBy = owner; t.ClaimTime = Now;
            ApplyOwner(t, owner, -1);
            ApplyPlace(t, s, ms.position, ms.rotation, owner);
        }

        private static void FlushGone()
        {
            if (gone.Count == 0) return;
            // Scene unload (load, menu): every machine unloads its own copy.
            bool teardown = !GameManager.DuringGame;
            foreach (var t in gone)
            {
                if (Alive(t.M)) continue;   // only left the save list
                if (byId.TryGetValue(t.Id, out var cur) && cur == t) byId.Remove(t.Id);
                if (t.M != null) byObj.Remove(t.M);
                active.Remove(t);
                if (remoteGone.Remove(t.Id) || teardown) continue;
                Session.SendAll(Wire.Begin(MovMsg.Destroy).Int(t.Id));
            }
            gone.Clear();
        }

        private static void OnDestroyMsg(Reader r)
        {
            int id = r.Int();
            var m = Find(id);
            if (m == null) return;
            remoteGone.Add(id);
            applying++;
            try
            {
                ReleaseIfLocalHand(m);
                var am = AM;
                if (am != null) am.Remove(m);
                else UnityEngine.Object.Destroy(m.gameObject);
            }
            catch (Exception e) { Guard.Report("Movables.Destroy", e); }
            finally { applying--; }
        }

        // ------------------------------------------------------------------ join

        private static void OnPlayerReady(Peer p)
        {
            var list = new List<Track>();
            // Runtime objects the game never saves (the box of stuff's BurnParts) can't be sent to anyone; skip them.
            foreach (var t in byId.Values)
                if (Alive(t.M) && !t.LocalOnly) list.Add(t);
            var w = Wire.Begin(MovMsg.Sync).Int(list.Count);
            foreach (var t in list)
            {
                var tr = t.M.gameObject.transform;
                w.Int(t.Id).Byte((byte)t.Owner).Byte((byte)(t.Holder + 1));
                WriteSpot(w, SpotOf(t.M.OwnerSpawnPoint));
                w.Vec3(tr.position).Quat(tr.rotation);
            }
            Session.SendTo(p.Slot, w);
            Log.Info($"Sent {list.Count} objects' owners and places to {p}");
        }

        private static void OnSync(Reader r)
        {
            if (Session.IsHost || r.Origin != 0) return;
            int n = r.Int();
            var missing = new List<int>();
            rescanAt = 0f;
            missed.Clear();
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                int owner = r.Byte(), holder = r.Byte() - 1;
                var s = ReadSpot(r);
                var pos = r.Vec3();
                var rot = r.Quat();
                try
                {
                    var m = Find(id);
                    if (m == null) { missing.Add(id); continue; }
                    var t = Know(m);
                    if (s.Kind == SpotHand && s.A != Local) holder = s.A;
                    ApplyOwner(t, owner, holder);
                    if (holder >= 0) { m.gameObject.transform.SetPositionAndRotation(pos, rot); continue; }
                    if (!SameSpot(SpotOf(m.OwnerSpawnPoint), s)) ApplyPlace(t, s, pos, rot, owner);
                    else if ((m.gameObject.transform.position - pos).sqrMagnitude > 0.02f * 0.02f) m.gameObject.transform.SetPositionAndRotation(pos, rot);
                    t.AuthPos = pos;
                }
                catch (Exception e) { Guard.Report("Movables.Sync", e); }
            }
            if (missing.Count == 0) return;
            Log.Info($"{missing.Count} of the host's objects are missing here; asking for them");
            var w = Wire.Begin(MovMsg.Missing).Int(missing.Count);
            foreach (var id in missing) w.Int(id);
            Session.SendToHost(w);
        }

        private static void OnMissing(Reader r)
        {
            if (!Session.IsHost) return;
            int n = r.Int();
            for (int i = 0; i < n; i++)
            {
                int id = r.Int();
                var m = Find(id);
                var t = TrackOf(m);
                if (t == null) { Log.Info($"P{r.Origin + 1} is missing {id}, which isn't here either"); continue; }
                var w = BuildSpawn(m, t);
                if (w == null) Log.Info($"Can't resend {m.gameObject.name} ({id}, {m.GetType().Name}, saveable {m is ISaveable}) to P{r.Origin + 1}");
                if (w != null) { Session.SendTo(r.Origin, w); Log.Info($"Resent {m.gameObject.name} ({id}) to P{r.Origin + 1}"); }
            }
        }
    }
}
