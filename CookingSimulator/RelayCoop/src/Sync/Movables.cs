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
        public const Msg Temps = (Msg)50;     // owner -> all, unreliable 10/s: temperatures that moved
        public const Msg Mop = (Msg)51;       // the mop handle's owner -> all: where its head is, hung up or not (MovablesMop)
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
            public int BusyBy = -1;   // slot in a mode (cutting, ladling...) on it, by the host's word (MovablesItems)
            public float ClaimTime = -10f;
            // owner side
            public Vector3 SentPos;
            public Quaternion SentRot = Quaternion.identity;
            public bool Streaming;
            public int StillTicks;
            public int StateSig;
            public float SentTemp, SentFluid;
            public Spot LastSpot = new Spot { Kind = 255 };
            public Vector3 LastPlacePos;
            // non-owner side
            public bool Driven, Forced, SavedKinematic, SetMoving, Ghost, SavedDetect, WasOn;
            public CollisionDetectionMode SavedMode;
            public readonly List<Sample> Buf = new List<Sample>(12);
            public float LastRecv, FastUntil;
            public Vector3 AuthPos;
            public Quaternion AuthRot = Quaternion.identity;
            public float LastAutoClaim = -10f, LocalTouch = -10f;
            public float DeadSince = -1f;
            public bool LocalOnly;   // runtime object the others can't have (no save pack): never streamed or claimed
            public List<Bone> Bones;   // a fish's bones we hold in place around it while someone else moves it
        }

        internal struct Sample { public float T; public Vector3 P; public Quaternion R; }

        internal struct Spot { public byte Kind; public int A; public short B; }
        private const byte SpotFree = 0, SpotScene = 1, SpotMovable = 2, SpotHand = 3;

        private const float InterpDelay = 0.1f, ClaimWindow = 1f, DriveTimeout = 1.5f, MoveEps2 = 0.002f * 0.002f, TouchWindow = 2f;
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
        private static readonly List<IMovable> contextHeld = new List<IMovable>();
        private static readonly Dictionary<MonoBehaviour, int> sceneIds = new Dictionary<MonoBehaviour, int>();
        private static int applying;
        // New objects for their first 20 s: their spawn, places and stream go to the log, to see where a purchase goes wrong.
        private static readonly Dictionary<int, float> fresh = new Dictionary<int, float>();
        // Where a just-made object is flying (a purchase flies into the buyer's hand): its Spawn says so, or the others drop it.
        private static readonly Dictionary<IMovable, SpawnPoint> flyingTo = new Dictionary<IMovable, SpawnPoint>();
        private static bool Fresh(int id) => fresh.TryGetValue(id, out var at) && Now - at < 20f;
        private static string SpotText(Spot s) => s.Kind == SpotFree ? "free" : s.Kind == SpotHand ? "hand P" + (s.A + 1) : s.Kind == SpotScene ? "spot " + s.A : $"in {s.A} #{s.B}";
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
                ? $"owner P{t.Owner + 1}, holder {(t.Holder < 0 ? "-" : "P" + (t.Holder + 1))}, local-only {t.LocalOnly}, driven {t.Driven}, streaming {t.Streaming}, last pose {Now - t.LastRecv:0.0} s ago, state sig {t.StateSig}"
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

        // Where an object sits, in words every machine agrees on (self-test world comparison).
        internal static string WhereKey(IMovable m)
        {
            var t = TrackOf(m);
            if (t != null && t.Holder >= 0) return "hand P" + (t.Holder + 1);
            var s = SpotOf(m.OwnerSpawnPoint);
            return s.Kind == SpotFree ? "free" : s.Kind == SpotHand ? "hand P" + (s.A + 1) : s.Kind == SpotScene ? "spot " + s.A : $"in {s.A} #{s.B}";
        }

        internal static bool IsLocalOnly(IMovable m) => TrackOf(m)?.LocalOnly ?? false;

        // Slot of the player holding it in hand, or -1.
        public static int HolderOf(IMovable m) => m != null && byObj.TryGetValue(m, out var t) ? t.Holder : -1;
        internal static int AutoClaimCount;   // claims our physics made (self-test)

        public static bool IsRemoteHeld(IMovable m) { int h = HolderOf(m); return h >= 0 && h != Local; }

        // Another player's stream is moving it fast right now (a put-down or throw still in flight). A copy that only
        // creeps or bobs in its owner's game streams for as long as it does, and stays pickable.
        internal static bool IsRemoteDriven(IMovable m) => Live && m != null && byObj.TryGetValue(m, out var t) && t.Driven && Now < t.FastUntil;

        // Tilting pours on every machine whose copy tilts. A copy another player holds or moves tilts with their stream,
        // so only their pour is real (its new parts and fills are sent). Liquids at rest (a keg's tap, a tipped bottle)
        // still pour everywhere, as each game fills its own copy of the glass; things that spawn pieces never do.
        internal static bool MayPour(IMovable m)
        {
            if (!Live) return true;
            var t = TrackOf(m);
            return t == null || t.Owner == Local
                || (t.Holder < 0 && !t.Driven && m is InfiniteFluidProduct && !(m is Pizza.InfiniteLooseProductDispenser));
        }

        // A container another player holds is IsMoving here, and so is everything in it, nested containers' contents too
        // (Container.IsMoving). What falls out keeps that and can't be picked, cut or put in anything; this clears it
        // the way ContainsTrigger.Detach does.
        internal static void OnDetached(IMovable m)
        {
            var am = AM;
            if (Live && m.IsMoving && !IsRemoteHeld(m) && (am == null || !am.IsCurrentMovable(m))) m.IsMoving = false;
        }

        // The local player is in an item's own mode (seasoning, cutting, pouring...); set from its enter to its exit.
        private static bool InOwnContext()
        {
            var c = WIUtils.Singleton<ContextStrategyController>.Me;
            return c != null && c.CurrentContextRelation != null;
        }

        // A kitchen load ends any mode, but the controller outlives scenes and keeps the relation of a mode a load
        // cut short (the host's world loading, a return to the menu): InOwnContext would stay true for good.
        internal static void ClearStaleMode()
        {
            var c = WIUtils.Singleton<ContextStrategyController>.Me;
            if (c != null && c.CurrentContextRelation != null) Traverse.Create(c).Property("CurrentContextRelation").SetValue(null);
        }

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
            Session.On(MovMsg.Temps, OnTemps);
            Session.On(MovMsg.Mop, OnMop);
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
                if (born.Count > 0 || gone.Count > 0 || placedOrder.Count > 0) { born.Clear(); gone.Clear(); placedOrder.Clear(); placedAt.Clear(); flyingTo.Clear(); }
                return;
            }
            FlushBorn();
            FlushGone();
            // The mode is over: send where its tool really ended up (back in the hand, or left somewhere).
            if (contextHeld.Count > 0 && !InOwnContext())
            {
                foreach (var m in contextHeld) MarkPlaced(m, null);
                contextHeld.Clear();
            }
            Drive();
            MoveMops();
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

        internal static bool OwnedElsewhere(IMovable m) { var t = Live ? TrackOf(m) : null; return t != null && !t.LocalOnly && t.Owner != Local; }

        private static Track TrackOf(IMovable m) => m != null && byObj.TryGetValue(m, out var t) ? t : null;

        private static Track GetTrack(int id)
        {
            if (!byId.TryGetValue(id, out var t)) byId[id] = t = new Track { Id = id };
            return t;
        }

        // Every game makes its own Fairy Touch wand (the perk), and it is not in the save: keep it local.
        private static bool Eligible(IMovable m) => !(m is Container c && c.IgnoreContainerAwakeWhenCopied) && !(m is MagicWand);

        private static Track Know(IMovable m)
        {
            if (byObj.TryGetValue(m, out var t)) return t;
            t = GetTrack(m.GlobalId);
            if (Alive(t.M) && !ReferenceEquals(t.M, m))
            {
                Log.Warn($"Two objects share id {t.Id}: {t.M.gameObject.name} and {m.gameObject.name}");
                Unforce(t);
            }
            if (t.M != null) byObj.Remove(t.M);
            t.M = m;
            t.Forced = t.Ghost = t.SetMoving = false; t.Bones = null;   // physics overrides belonged to the previous object
            byObj[m] = t;
            var tr = Body(m);
            t.SentPos = t.AuthPos = t.LastPlacePos = tr.position;
            t.SentRot = t.AuthRot = tr.rotation;
            t.StateSig = StateSig(m);
            t.SentTemp = TempOf(m); t.SentFluid = FluidTempOf(m);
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
        // The place is the one the scene loaded with (RecordSceneIds): a kitchen someone already played in has
        // items moved to other parents, and a player joining it hashes the scene as it loads.
        private static void AssignSceneIds()
        {
            int n = 0;
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!IsSceneMovable(mb)) continue;
                int id = sceneIds.TryGetValue(mb, out var loaded) ? loaded : SceneId(mb);
                var m = (IMovable)mb;
                if (m.GlobalId != id) m.GlobalId = id;
                n++;
            }
            if (n > 0) Log.Info($"{n} movables placed in the scene got scene-based ids");
        }

        // Right after a kitchen scene loads, before a save moves anything (KitchenServices.HandleKitchenSceneLoaded).
        internal static void RecordSceneIds()
        {
            sceneIds.Clear();
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (IsSceneMovable(mb)) sceneIds[mb] = SceneId(mb);
        }

        private static bool IsSceneMovable(MonoBehaviour mb) =>
            mb is IMovable && !mb.gameObject.name.EndsWith("(Clone)") && mb.gameObject.scene.IsValid();

        internal static int SceneId(MonoBehaviour mb) => (SceneKeys.PathHash(mb) & 0x3FFFFFFF) | 0x40000000;   // bit 30: outside every slot's NetIds range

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
                try { Unforce(t); }
                catch (Exception e) { Guard.Report("Movables.ResetAll", e); }
            }
            fresh.Clear(); flyingTo.Clear(); ResetMops();
            byId.Clear(); byObj.Clear(); active.Clear(); born.Clear(); applyBorn.Clear(); gone.Clear(); remoteGone.Clear(); missed.Clear();
            placedAt.Clear(); placedOrder.Clear(); attachLater.Clear(); contextHeld.Clear();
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
            if (TrackOf(what) == null && IsBornPending(what)) flyingTo[what] = where;
            LocalClaim(what, where is PlayerHandSpawnPoint);
        }

        internal static void OnLocalThrow(IMovable m)
        {
            if (!Live || Applying || m == null || !m.IsThrow) return;
            LocalClaim(m, false);
            MarkPushed(TrackOf(m));   // what it hits before our next pose tick is ours to push too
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
            var src = tr != null ? tr.GetComponentInParent<IMovable>() : null;
            // A tipped pot spills only in its owner's game (MayLeak), so what it spills on is that game's to send.
            var st = src is Container ? TrackOf(src) : null;
            if (IsLocallyHeld(src) || (st != null && st.Owner == Local && !st.Driven)) TakeContent(target);
        }

        // Direct adds (pipette, ladle, filling from a bottle) run inside the local player's context action on that object.
        internal static void OnContentAdded(IMovable target)
        {
            var csc = WIUtils.Singleton<ContextStrategyController>.Me;
            // A strategy's first add can run inside its ExecuteContext, before the controller stores it as CurrentContext.
            var cur = csc == null ? null : csc.CurrentContext != null ? csc.CurrentContext : InOwnContext() ? csc.CurrentStrategy?.Context : null;
            if (target == null || cur == null) return;
            if (Related(cur.SrcData, target) || Related(cur.DestData, target)) TakeContent(target);
            // Filling the held tool (pipette, ladle, held pot) drains the bottle or pot it is filled from, in our game
            // only: take that too, so its new amount is sent.
            if (Related(cur.SrcData, target) && cur.DestData != null) TakeContent(cur.DestData.GetComponentInParent<IMovable>());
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
            return ReferenceEquals(Player.Me.ActiveMovable, m) || (hand != null && ReferenceEquals(hand.spawn, m)) || contextHeld.Contains(m);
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
                if ((t.Holder >= 0 && t.Holder != Local) || (t.BusyBy >= 0 && t.BusyBy != Local)) continue;
                bool isRoot = ReferenceEquals(m, root);
                bool h = hold && isRoot;
                int holder = h ? Local : (isRoot && t.Holder == Local ? -1 : t.Holder);
                if (t.Owner == Local && t.Holder == holder) continue;
                // Only a change of owner opens the contest window: putting down what we hold doesn't block the next grab.
                if (t.Owner != Local) { t.ClaimBy = Local; t.ClaimTime = Now; }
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
                // StateSig stays the last state everyone got: if ours drifted since, SendStates makes it everyone's.
                if (alive) { var tr = Body(t.M); t.SentPos = tr.position; t.SentRot = tr.rotation; }
            }
            else if (owner != Local && old == Local)
            {
                t.Streaming = false;
                if (alive) { var tr = Body(t.M); t.AuthPos = tr.position; t.AuthRot = tr.rotation; }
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
                    else if (!rb.isKinematic) t.SavedKinematic = false;   // the game let it go meanwhile (a mode's exit, off a spot): keep that
                    if (!rb.isKinematic) { rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.isKinematic = true; }
                }
                else if (t.Forced)
                {
                    t.Forced = false;
                    rb.isKinematic = t.SavedKinematic;
                    rb.collisionDetectionMode = t.SavedMode;
                    if (!rb.isKinematic) rb.WakeUp();
                }
                // Only the holder's game may push things with what it holds: there the game also lets a knife pass
                // through the food it cuts (another layer), which our copy, teleported along the stream, would shove.
                // Containers and tools carrying items keep colliding (things rest on them), and so does the extinguisher,
                // whose spray trigger on the host's copy puts out the host's fires (Appliances), and a blowtorch, whose heat trigger heats
                // the food each game owns (PhysicsFx).
                bool ghost = remoteHeld && !(m is Extinguisher || m is Blowtorch) && !Carries(m);
                if (ghost != t.Ghost)
                {
                    t.Ghost = ghost;
                    if (ghost) { t.SavedDetect = rb.detectCollisions; rb.detectCollisions = false; }
                    else rb.detectCollisions = t.SavedDetect;
                }
            }
            // A fish someone else owns also stays where its owner's stream left it: loose, its bones would settle elsewhere here.
            bool freeze = wantKin || (t.Owner != Local && m.gameObject.GetComponent<JointCorrections>() != null);
            if (freeze != (t.Bones != null)) SetBones(t, freeze);
            if (remoteHeld != t.SetMoving) { t.SetMoving = remoteHeld; m.IsMoving = remoteHeld; }
            else if (remoteHeld && !m.IsMoving) m.IsMoving = true;   // ContainsTrigger.Detach clears it
        }

        // A fish is a chain of loose physics bones its mesh follows, and the item itself follows one of them
        // (UpdateTransform). Moved from the stream, only the item would go and the bones would fall behind. While
        // someone else moves or owns it, the bones are frozen and kept where they sat around the item when that began
        // (the game re-parents them on its own, so they are placed every frame, not parented).
        internal struct Bone { public Rigidbody Rb; public Vector3 Pos; public Quaternion Rot; }

        private static void SetBones(Track t, bool freeze)
        {
            var go = t.M.gameObject;
            var follow = go.GetComponent<UpdateTransform>();
            if (freeze)
            {
                t.Bones = new List<Bone>();
                var jc = go.GetComponent<JointCorrections>();
                if (jc == null || jc.BonesRigidbodies == null) return;
                var tr = go.transform;
                var at = Body(t.M);   // the bones as they sit around the one the item follows, which is where the item is
                var inv = Quaternion.Inverse(at.rotation);
                foreach (var b in jc.BonesRigidbodies)
                {
                    if (b == null || b.transform == tr) continue;
                    t.Bones.Add(new Bone { Rb = b, Pos = inv * (b.transform.position - at.position), Rot = inv * b.transform.rotation });
                    b.isKinematic = true;
                }
                if (follow != null && t.Bones.Count > 0) follow.enabled = false;
                return;
            }
            foreach (var b in t.Bones) if (b.Rb != null) { b.Rb.isKinematic = false; b.Rb.WakeUp(); }
            if (follow != null && t.Bones.Count > 0) follow.enabled = true;
            t.Bones = null;
        }

        // Where an object shows. A fish's mesh follows its bones and the item follows one of them (UpdateTransform),
        // but not while the game flies it into a hand or onto a counter (IsMoving): then only the bones move.
        private static Transform Body(IMovable m)
        {
            var follow = m.gameObject.GetComponent<UpdateTransform>();
            return follow != null && follow.Source != null ? follow.Source : m.gameObject.transform;
        }

        // Puts an object somewhere, a fish with its loose bones (its mesh follows them, and the item follows one of them).
        private static void Teleport(IMovable m, Vector3 pos, Quaternion rot)
        {
            var tr = m.gameObject.transform;
            var jc = m.gameObject.GetComponent<JointCorrections>();
            if (jc != null && jc.BonesRigidbodies != null)
            {
                var at = Body(m);
                Vector3 from = at.position;
                var turn = rot * Quaternion.Inverse(at.rotation);
                foreach (var b in jc.BonesRigidbodies)
                {
                    if (b == null || b.transform == tr) continue;
                    b.transform.SetPositionAndRotation(pos + turn * (b.transform.position - from), turn * b.transform.rotation);
                    if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                }
            }
            tr.SetPositionAndRotation(pos, rot);
        }

        private static void PoseBones(Track t)
        {
            if (t.Bones == null || t.Bones.Count == 0) return;
            var tr = t.M.gameObject.transform;
            foreach (var b in t.Bones)
            {
                if (b.Rb == null) continue;
                if (!b.Rb.isKinematic) b.Rb.isKinematic = true;
                b.Rb.transform.SetPositionAndRotation(tr.position + tr.rotation * b.Pos, tr.rotation * b.Rot);
            }
        }

        private static bool Carries(IMovable m) => m is Container || (OwnList(m)?.Exists(sp => sp != null && sp.spawn != null) ?? false);

        // Gives a live object back the physics state the game had for it.
        private static void Unforce(Track t)
        {
            var rb = Rb(t.M);
            if (t.Forced && rb != null) { rb.isKinematic = t.SavedKinematic; rb.collisionDetectionMode = t.SavedMode; }
            if (t.Ghost && rb != null) rb.detectCollisions = t.SavedDetect;
            if (t.SetMoving) t.M.IsMoving = false;
            if (t.Bones != null) SetBones(t, false);
            t.Forced = t.Ghost = t.SetMoving = false;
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
                bool busy = (t.Holder >= 0 && t.Holder != s) || (t.BusyBy >= 0 && t.BusyBy != s);
                bool contested = t.Owner != s && t.ClaimBy >= 0 && t.ClaimBy != s && Now - t.ClaimTime < ClaimWindow;
                if (busy || contested) { deny.Add(t); continue; }
                if (t.Owner != s) { t.ClaimBy = s; t.ClaimTime = Now; }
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
            var tr = Body(t.M);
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
                    // Its Skewer message places it; it left our hand all the same.
                    if (m is ProductPart onStick && onStick.OwnerSkewer != null) { if (t.Holder == Local) t.Holder = -1; continue; }
                    var sp = m.OwnerSpawnPoint != null ? m.OwnerSpawnPoint : where;
                    if (!Alive(sp)) sp = null;
                    if (sp is TrashSpawnPoint) continue;
                    var spot = SpotOf(sp);
                    // A mode (seasoning, cutting, pouring...) takes the tool out of our hand and flies it itself, kinematic.
                    // For the others it stays in our hand until the mode ends (then Update sends where it really is):
                    // sent as free, it would fall on their screens, and they could pick it up or take it over meanwhile.
                    if (spot.Kind == SpotFree && t.Holder == Local && InOwnContext())
                    {
                        if (!contextHeld.Contains(m)) contextHeld.Add(m);
                        continue;
                    }
                    var tr = Body(m);
                    if (spot.Kind == SpotHand) t.Holder = Local;
                    else if (t.Holder == Local) t.Holder = -1;
                    if (SameSpot(spot, t.LastSpot) && (tr.position - t.LastPlacePos).sqrMagnitude < 1e-4f) continue;
                    t.LastSpot = spot; t.LastPlacePos = tr.position;
                    t.SentPos = tr.position; t.SentRot = tr.rotation;
                    if (Fresh(t.Id)) Log.Info($"New {m.gameObject.name} {t.Id} placed: {SpotText(spot)}");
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
            if (Fresh(id)) Log.Info($"New {t.M.gameObject.name} {id}: {Session.NameOf(r.Origin)} placed it {SpotText(s)}{(t.Owner == Local || (r.Origin != t.Owner && !denied) ? $" (ignored: owner P{t.Owner + 1})" : "")}");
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
                    t.AuthPos = pos; t.AuthRot = rot;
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
                Teleport(m, pos, rot);
                if (sp != null && !(sp is TrashSpawnPoint))
                {
                    // Containers take contents by trigger overlap, not RegisterMovable (same as ActionsManager.OnMoveEnd).
                    // A skewer's drop spot would run the animated, input-locking attach here; the Skewer message attaches instead.
                    if (handler == null) { if (m.OwnerSpawnPoint != sp && !(sp is SkewerAttachSpawnPoint)) sp.RegisterMovable(m, copy: false, pay: false, playSound: true, fromSave: false); }
                    else if (handler is Container c)
                    {
                        // A held container is IsMoving and takes nothing by overlap (bought ingredients land in one in the
                        // buyer's hand): tie it in directly, as SpawningContainer does, and let it move with the container.
                        var ct = c.ContainsTrigger;
                        if (c.IsMoving && ct != null && m.PhysicsController != null && m.PhysicsController.MovableBackup != null)
                        {
                            bool below = ct.IgnoreIsBelow;
                            ct.IgnoreIsBelow = true;
                            try { ct.Attach(m.PhysicsController, m.PhysicsController.MovableBackup); }
                            finally { ct.IgnoreIsBelow = below; }
                            c.IsMoving = true;
                        }
                        else attachLater.Add(new KeyValuePair<Container, float>(c, Now + 0.15f));
                    }
                }
                if (m is Container self) attachLater.Add(new KeyValuePair<Container, float>(self, Now + 0.15f));
                if (s.Kind != SpotFree && (sp == null || (handler == null && !(sp is TrashSpawnPoint) && !(sp is SkewerAttachSpawnPoint) && m.OwnerSpawnPoint != sp)))
                    Log.Warn($"{m.gameObject.name} {t.Id}: {Session.NameOf(origin)} put it {SpotText(s)}, {(sp == null ? "a place missing here" : "which didn't keep it here: " + SceneKeys.Path(sp))}; left loose");
                t.AuthPos = pos; t.AuthRot = rot;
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
            autoClaims.Clear();
            foreach (var t in byId.Values)
            {
                var m = t.M;
                if (!Alive(m) || t.LocalOnly) continue;
                var tr = Body(m);
                var p = tr.position;
                var q = tr.rotation;
                // A disabled movable is a breakable door's (TV's, shelf's) piece waiting to break: the door is synced
                // as an appliance, and its pose from here would fight the other machines' own door animation. One we
                // just disabled (a repaired TV, back on its wall) still tells the others where it ended up.
                if (m is Behaviour b && !b.enabled)
                {
                    if (t.WasOn && t.Owner == Local)
                    {
                        t.Streaming = false; t.SentPos = p; t.SentRot = q;
                        Session.SendAll(Wire.Begin(MovMsg.Rest).Int(t.Id).Vec3(p).Quat(q));
                    }
                    t.WasOn = false;
                    continue;
                }
                t.WasOn = true;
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
                else MaybeAutoClaim(t, m, p);
            }
            if (w != null && n > 0) SendPoses(w, n);
            foreach (var m in autoClaims) LocalClaim(m, false);
            if (tempTick = !tempTick) SendTemps();
            SendMops();
        }

        // Our physics moved an object someone else owns. If we pushed it (walked into it, or hit it with what we hold,
        // throw or just pushed) our simulation takes over. Otherwise our copy only rests differently here: it goes back
        // where its owner has it, as claiming it would make the owner's copy, resting differently there, claim it back.
        private static void MaybeAutoClaim(Track t, IMovable m, Vector3 p)
        {
            if (t.Driven || t.Holder >= 0 || (p - t.AuthPos).sqrMagnitude < 0.05f * 0.05f) return;
            var rb = Rb(m);
            if (rb == null || rb.isKinematic || rb.IsSleeping()) return;
            bool touched = Now - t.LocalTouch <= TouchWindow;
            // What rides in a pan we push moves with it, without a contact of its own.
            var a = m.AttachedMovable;
            for (int i = 0; !touched && Alive(a) && i < 8; i++, a = a.AttachedMovable) touched = Pushed(TrackOf(a));
            // Within 2 s of our last claim (or a refused one) it follows its owner too, or it could slide off and sleep there.
            if (!touched || Now - t.LastAutoClaim < 2f)
            {
                Teleport(m, t.AuthPos, t.AuthRot);
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                rb.Sleep();
                return;
            }
            t.LastAutoClaim = Now;
            AutoClaimCount++;
            autoClaims.Add(m);
        }

        // Something our game moves: held, streamed by us, or touched by us just now. A copy another player's stream
        // drives or holds hits things here on its own, so it never counts.
        private static bool Pushed(Track o) => o != null && !o.Driven
            && (o.Holder == Local || (o.Holder < 0 && ((o.Owner == Local && o.Streaming) || Now - o.LocalTouch < TouchWindow)));

        // Hooks for MaybeAutoClaim: our player walked into it, threw it or blasted it, or it hit something we push.
        internal static void OnLocalPush(GameObject go) => MarkPushed(Live && go != null ? TrackOf(MovableBackup.TryGetComponent<IMovable>(go)) : null);

        private static void MarkPushed(Track t) { if (t != null && !t.Driven && t.Holder < 0) t.LocalTouch = Now; }

        internal static void OnContact(IMovable self, GameObject other)
        {
            var t = Live && other != null ? TrackOf(self) : null;
            if (t != null && Pushed(TrackOf(MovableBackup.TryGetComponent<IMovable>(other)))) MarkPushed(t);
        }

        // Sends a batch whose count byte follows the header (poses, temperatures).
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
                // Fast: a new stream (a move just began), or faster than 30 cm/s since the last pose.
                var last = t.Buf.Count > 0 ? t.Buf[t.Buf.Count - 1] : new Sample { T = -10f, P = p };
                if (!t.Driven || (p - last.P).magnitude > 0.3f * Mathf.Max(0.05f, now - last.T)) t.FastUntil = now + 0.3f;
                t.Buf.Add(new Sample { T = now, P = p, R = q });
                if (t.Buf.Count > 12) t.Buf.RemoveAt(0);
                t.LastRecv = now;
                if (!t.Driven)
                {
                    t.Driven = true; Touch(t);
                    if (Fresh(id)) Log.Info($"New {t.M.gameObject.name} {id}: following {Session.NameOf(r.Origin)}'s moves");
                }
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
            Teleport(t.M, p, q);
            var rb = Rb(t.M);
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.Sleep(); }
            t.AuthPos = p; t.AuthRot = q;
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
                            var tr = Body(t.M); t.AuthPos = tr.position; t.AuthRot = tr.rotation;
                        }
                    }
                    UpdatePhysics(t);
                    PoseBones(t);
                    if (!t.Driven && !t.Forced && !t.SetMoving && t.Bones == null) active.Remove(t);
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
                    Spot? to = null;
                    if (flyingTo.TryGetValue(m, out var dest) && Alive(dest) && m.IsMoving)
                    {
                        to = SpotOf(dest);
                        if (dest is PlayerHandSpawnPoint) t.Holder = Local;
                    }
                    flyingTo.Remove(m);
                    if (grace) continue;
                    var w = BuildSpawn(m, t, to);
                    if (w != null)
                    {
                        Session.SendAll(w);
                        fresh[t.Id] = Now;
                        Log.Info($"New {m.gameObject.name} {t.Id} shared: {(to.HasValue ? "flying to " + SpotText(to.Value) : SpotText(SpotOf(m.OwnerSpawnPoint)))}, holder {t.Holder + 1}, moving {m.IsMoving}");
                    }
                    else { t.LocalOnly = true; Log.Warn($"Can't share new {m.gameObject.name}: it has no save pack"); }
                }
                catch (Exception e) { Guard.Report("Movables.FlushBorn", e); }
            }
        }

        private static Writer BuildSpawn(IMovable m, Track t, Spot? to = null)
        {
            if (!(m is ISaveable sv)) return null;
            var pack = sv.SaveYourself();
            if (!(pack is MovableSave)) return null;
            string json = JsonConvert.SerializeObject(pack, typeof(ISavePack), SaveUtility.JsonSerializerSettings);
            byte[] bin = pack.BinaryData(out _, out var data) && data != null ? data : new byte[0];
            var w = Wire.Begin(MovMsg.Spawn).Int(t.Id).Byte((byte)t.Owner);
            WriteSpot(w, to ?? (t.Holder == Local ? new Spot { Kind = SpotHand, A = Local } : SpotOf(m.OwnerSpawnPoint)));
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
            // Forks, tongs and a few other tools register for the save in Start, after this: find the one the pack made.
            if (m == null)
                foreach (var tool in UnityEngine.Object.FindObjectsByType<MovableTool>(FindObjectsSortMode.None))
                    if (tool.GlobalId == id && !byObj.ContainsKey(tool)) { m = tool; break; }
            if (m == null) { Log.Warn($"Spawn {id} (asset {ms.assetId}) did not create an object"); return; }
            var t = Know(m);
            t.ClaimBy = owner; t.ClaimTime = Now;
            ApplyOwner(t, owner, -1);
            ApplyPlace(t, s, ms.position, ms.rotation, owner);
            fresh[id] = Now;
            Log.Info($"New {m.gameObject.name} {id} from {Session.NameOf(r.Origin)}: {SpotText(s)}, owner P{owner + 1}, kinematic {Rb(m)?.isKinematic}, bones frozen {t.Bones?.Count ?? 0}");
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
                var tr = Body(t.M);
                w.Int(t.Id).Byte((byte)t.Owner).Byte((byte)(t.Holder + 1));
                WriteSpot(w, SpotOf(t.M.OwnerSpawnPoint));
                w.Vec3(tr.position).Quat(tr.rotation);
            }
            Session.SendTo(p.Slot, w);
            SendMopsTo(p.Slot);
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
                    else if ((Body(m).position - pos).sqrMagnitude > 0.02f * 0.02f) Teleport(m, pos, rot);
                    t.AuthPos = pos; t.AuthRot = rot;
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
