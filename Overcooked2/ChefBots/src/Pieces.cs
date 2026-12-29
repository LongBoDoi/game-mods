using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Floors that carry chefs while the game's clock moves them (rafts, balloon baskets, lorries): each gets its own
    /// cells, in rows below the kitchen's, laid on the piece as it stood at the start and placed by its transform as it
    /// is now, so its cells, stand spots and stations move with it. A chef steps between it and the kitchen (or another
    /// piece) only where their floors meet and keep meeting long enough: links, rebuilt ten times a second.
    /// </summary>
    internal sealed partial class Nav
    {
        internal const int Anywhere = -9;     // a layer argument: whichever floor a point is on
        private const int Gap = 4;            // blocked rows between floors: no neighbour, edge price or stamp reaches across
        private const int MaxDeckCells = 24000;

        private sealed class Deck
        {
            internal Transform Ride;          // what a chef standing on it is parented to
            internal Transform Unit;          // the part of the clock's animation it belongs to: its stations move with it
            internal string Name;
            internal int Clock = -1, Stations;
            internal Reel Reel;               // the animation that moves it, read ahead, or null
            internal bool Joined;             // linked at the last trace line about it
            internal float JoinedAt = -9f;
            internal int Row0, Wd, Hd, U0, V0;
            internal Vector3 O, CU, CV;       // its lattice (a cell's steps) in the world as the piece stood at the start
            internal Matrix4x4 BuildW2L, BuildL2W;
            internal float Lift;              // how far it has risen or sunk since the start
            internal float Up;                // how far from the kitchen's height it was then (a room that comes down later)
            internal readonly List<Transform> Tiles = new List<Transform>();   // the containers it is made of, when it is more than one
            internal float[] Levels;          // the kitchen's floor heights, risen with it
            internal bool Told;               // the game's clock moves it, or a chef: else it was seen to go (Watch)
            internal bool Climbs;             // a lift between two of the kitchen's floors
            internal bool Clears;             // at the end of its way it goes under, and what lies on it is lost
            internal bool Shuttles;           // a lift: goes up and down for good, a floe that comes back
            internal readonly List<Vector3> Dives = new List<Vector3>();   // a lift's turns under (Time.time): x its last stop before one beside a floor that stays, y when it goes under, z when it is up again
            internal float Out = float.MaxValue;   // the last moment (Time.time) it lies beside another floor before that
            internal float Gone = float.MaxValue;   // when it takes who stands on it under, as far as is read ahead
            internal float Pit = float.MaxValue;   // when it goes off into a kill volume, as last read
            internal bool Sunk;               // it did, and isn't read to come back
            internal Matrix4x4 ToWorld = Matrix4x4.identity, ToBuild = Matrix4x4.identity, PrevToBuild = Matrix4x4.identity;
            internal float PrevAt = -1f, WasAt = -1f;
            internal Matrix4x4 WasToBuild = Matrix4x4.identity;   // at the links before those
            internal readonly List<Collider> Floors = new List<Collider>();
            internal readonly List<int> Under = new List<int>();   // the kitchen's cells where it lies
            internal readonly List<int> Rim = new List<int>();   // cell * 4 + the way off it
            internal ServerPilotMovement Pilot;   // a chef at a terminal drives it, not a clock (Helm.cs)
            internal Vector3 BuildPos;            // Ride's position at the start: a pose is the offset from it
            internal List<Vector3> Poses;         // where it can be left against another floor
            internal int Beside = -1;             // the pose that stands for it and another steered floor side by side (Abreast.cs)
            internal List<int[]> Meets;           // per pose: its edge cell and the other floor's cell, in pairs; none: beside a quay no chef can step on
            internal readonly List<Vector3> Afloats = new List<Vector3>();   // where it can lie besides
            internal readonly HashSet<int> Lanes = new HashSet<int>();       // all of those, in tiles from where it started (Pack)
            internal float SteeredAt = -9f;       // last seen with a chef at its controls
            internal Slide Slide;                   // what is open of it where, when it slides under the kitchen's own stations (Slides.cs)
        }

        private List<Deck> decks;                  // null: no floor carries chefs, and every hook here is off

        /// <summary>These parts of the kitchen take floor k along.</summary>
        internal bool GoesWith(int k, HashSet<Transform> parts) { return k >= 0 && decks[k].Floors.Exists(c => c != null && parts.Contains(c.transform)); }
        private readonly int Hw, WH;               // the kitchen's own rows and cells; the pieces' rows follow
        private int[] rowDeck;                     // per row below the kitchen's: its piece, or -1 between pieces
        private Dictionary<Collider, int> deckOf;  // every collider of a piece (floors, counters, rails): which piece
        private int probing = -1;                  // the floor Probe looks at: -1 the kitchen's, else a piece's
        private bool carried;                      // the level parents a chef to the floor it stands on

        private int[] linkHead, linkNext = new int[256], linkTo = new int[256];
        private float[] linkUntil = new float[256], linkFrom = new float[256];
        private int links;
        private float linksAt;
        private readonly List<int> linked = new List<int>();
        private readonly Dictionary<int, float> past = new Dictionary<int, float>();   // by edge cell * 4 + the way off it (as Rim): how far the floor goes on past the cell's middle
        private const float Stride = 0.68f;   // the widest open water between two floors' edges a chef runs over: with 0.65 m all of 15 got over, with 0.74 m two of three fell
        private static readonly RaycastHit[] Rays = new RaycastHit[16];

        // floors no clock tells of (an animation that runs by itself, one that a switch or a script starts): how they and what they hang on stood when
        // first seen, and the part that has gone from there since. From then on it carries chefs like the others: the kitchen is laid out again
        private static readonly Dictionary<Transform, Matrix4x4> s_stood = new Dictionary<Transform, Matrix4x4>();
        private static readonly Dictionary<Transform, Transform> s_went = new Dictionary<Transform, Transform>();
        private static readonly HashSet<Transform> s_apart = new HashSet<Transform>();   // parts whose containers do not move as one
        private readonly List<Transform> watched = new List<Transform>();
        private float watchAt;

        /// <summary>A floor nobody told of has set off with what stands on it, or the kitchen has outgrown its cells: they are laid out again.</summary>
        internal bool Stale { get; private set; }

        private int without = -1;

        /// <summary>Stations that came to stand where there are no cells: a level's next kitchen is larger, or lies elsewhere.</summary>
        internal void Fit(List<Station> stations)
        {
            Vector3 mid = Vector3.zero;
            int chefs = Team.Bots.Count + Kitchen.Humans.Count;   // all of them, as in Build: what lies far from the players is left out again each time
            foreach (Bot b in Team.Bots) mid += b.Chef.transform.position / chefs;
            foreach (PlayerControls h in Kitchen.Humans) mid += h.transform.position / chefs;
            // well within what Build lays out round the chefs: a cart that waits at the end of that came in and out as they walked, and all was laid out again for nothing
            int n = stations.FindAll(s => s.Deck < 0 && !s.Going && WorldIndex(s.Pos) < 0 && Brain.Flat(s.Pos, mid) < (Limit - 4) * 3f * Cell && Mathf.Abs(s.Pos.y - mid.y) < 2f).Count;
            if (without >= 0 && n > without) Stale = true;   // those there from the start are too far off, or strays
            without = n;
            if (Stale && Brain.Trace) Plugin.Log.LogInfo("bếp mới lúc " + Time.time.ToString("F0") + ": " + n + " trạm ngoài lưới ô, xếp lại ô");
        }

        private void Watch()
        {
            if (Time.time < watchAt) return;
            watchAt = Time.time + 0.2f;
            Deck apart = decks != null ? decks.Find(d => d.Tiles.Exists(t => !Along(d.Ride, t, 0.2f))) : null;
            if (apart != null)
            {
                s_apart.Add(s_went[apart.Ride]);
                Stale = true;
                if (Brain.Trace) Plugin.Log.LogInfo("sàn " + apart.Name + " rời thành nhiều mảnh lúc " + Time.time.ToString("F0") + ": xếp lại ô");
            }
            foreach (Transform t in s_stood.Keys)
            {
                if (s_lifts.Contains(t) || !Reel.Shuttles(t)) continue;
                s_lifts.Add(t);
                s_went[t] = t;
                Stale = true;
                if (Brain.Trace) Plugin.Log.LogInfo("sàn " + t.name + " lên xuống mãi lúc " + Time.time.ToString("F0") + ": xếp lại ô");
            }
            foreach (Transform t in watched)
            {
                Transform part = Went(t) ? t : Reel.Sails(t);   // gone, or read to go: its cells are there before it sets off
                if (part == null) continue;
                while (Went(part.parent)) part = part.parent;
                if (Dips(t, part)) continue;
                s_went[t] = part;
                Stale = true;
                if (Brain.Trace) Plugin.Log.LogInfo("sàn " + part.name + " tự di chuyển lúc " + Time.time.ToString("F0") + ": xếp lại ô");
            }
        }

        // straight down or up, with nothing on it to work at: no piece to ride, and its clock keeps its cells. Laid out again while it was down it lost them, and all that was read ahead
        private bool Dips(Transform t, Transform part)
        {
            Reel r = Reel.Of(t);
            Vector3 was = s_stood[t].GetColumn(3), p;
            Quaternion q;
            return r != null && (!r.Reads(t) || (r.At(t, r.Till, out p, out q) && Brain.Flat(p, was) < 0.2f)) && Brain.Flat(t.position, was) < 0.2f   // being read again: later
                && part.GetComponentInChildren<ServerAttachStation>() == null && System.Array.TrueForAll(t.GetComponentsInChildren<Collider>(), c => WorldIndex(c.bounds.center) >= 0);
        }

        // half a cell off, or turned: what sways or bobs stays the kitchen's
        private static bool Went(Transform t)
        {
            Matrix4x4 was;
            if (t == null || !s_stood.TryGetValue(t, out was)) return false;
            return (t.position - (Vector3)was.GetColumn(3)).sqrMagnitude > 0.04f || Quaternion.Angle(t.rotation, was.rotation) > 5f;
        }

        // b has moved as one with a since they were first seen
        private static bool Along(Transform a, Transform b, float off)
        {
            return a == null || b == null || ((a.localToWorldMatrix * s_stood[a].inverse).MultiplyPoint3x4(s_stood[b].GetColumn(3)) - b.position).sqrMagnitude < off * off;
        }

        private static readonly HashSet<Transform> s_drifts = new HashSet<Transform>();   // floors that never rest: with nothing on them, floes chefs cross on
        private static readonly HashSet<Transform> s_lifts = new HashSet<Transform>();    // those that go up and down for good

        // the floors chefs ride that no clock and no chef moves
        private void Untold(List<Deck> found, Dictionary<Transform, Deck> told, int floors)
        {
            foreach (Transform t in new List<Transform>(s_stood.Keys)) if (t == null) { s_stood.Remove(t); s_went.Remove(t); s_apart.Remove(t); }   // another level's
            s_drifts.RemoveWhere(t => t == null);
            s_lifts.RemoveWhere(t => t == null);
            foreach (ObjectContainer box in Object.FindObjectsOfType<ObjectContainer>())
            {
                Transform t = box.transform, part;
                var d = new Deck { Ride = t };
                foreach (Collider c in box.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && (floors & (1 << c.gameObject.layer)) != 0 && c.GetComponentInParent<Travelator>() == null && c.GetComponentInParent<ObjectContainer>() == box) d.Floors.Add(c);
                if (d.Floors.Count == 0) continue;
                for (Transform u = t; u != null; u = u.parent) if (!s_stood.ContainsKey(u)) s_stood[u] = u.localToWorldMatrix;
                if (told.ContainsKey(t) || box.GetComponent<FollowPilotMoved>() != null) continue;
                if (!s_went.TryGetValue(t, out part)) { watched.Add(t); continue; }
                Deck same = found.Find(e => !e.Told && e.Unit == part && !s_apart.Contains(part) && Along(e.Ride, t, 0.05f));
                if (same != null) { same.Floors.AddRange(d.Floors); same.Tiles.Add(t); continue; }   // a floor of many containers
                d.Unit = part;
                found.Add(d);
            }
        }

        // before the cells are laid out: the pieces chefs ride, and how many rows they take below the kitchen's
        private int FindDecks(PlayerControls chef)
        {
            LevelConfigBase cfg = null;
            try { cfg = GameUtils.GetLevelConfig(); }
            catch (System.Exception) { }   // no game session (it reads one when the flow has no config)
            carried = cfg != null ? !cfg.m_disableDynamicParenting : chef.GetComponent<DynamicLandscapeParenting>() != null;
            if (!carried) return 0;   // a moving floor slides out from under chefs: the clock rules keep them off
            int floors = floorMask & ~blockMask;
            var byRide = new Dictionary<Transform, Deck>();
            var found = new List<Deck>();
            if (QueueF != null)   // the clocked floors; a steered one needs no queue (PilotDecks)
            foreach (ServerTimedQueue sq in Object.FindObjectsOfType<ServerTimedQueue>())
            {
                TimedQueue q = QueueF.GetValue(sq) as TimedQueue;
                Transform root = q != null ? Root(q) : null;
                if (root == null) continue;
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                {
                    if (c.isTrigger || (floors & (1 << c.gameObject.layer)) == 0 || c.GetComponentInParent<Travelator>() != null) continue;
                    ObjectContainer box = c.GetComponentInParent<ObjectContainer>();
                    if (box == null || !box.transform.IsChildOf(root)) continue;   // chefs on it would be parented to something still
                    Deck d;
                    if (!byRide.TryGetValue(box.transform, out d))
                    {
                        d = new Deck { Ride = box.transform, Told = true };
                        byRide[box.transform] = d;
                        found.Add(d);
                    }
                    Transform unit = box.transform;
                    while (unit != root && unit.parent != root) unit = unit.parent;
                    if (d.Unit == null || unit.IsChildOf(d.Unit)) d.Unit = unit;   // of nested animations, the nearest one's part
                    d.Floors.Add(c);
                }
            }
            Untold(found, byRide, floors);
            found.RemoveAll(d => d.Told && d.Floors.TrueForAll(Wall));   // a room's walls on the ground's layer, each in a container of its own: as floors they kept the room's own from taking its stations along
            foreach (Deck d in found)   // floors side by side in one part (rafts in one group): each takes the largest part holding no other's
            {
                Transform u = d.Ride;
                while (u != d.Unit && !found.Exists(e => e != d && e.Ride.IsChildOf(u.parent))) u = u.parent;
                d.Unit = u;
                d.Name = u.name;
            }
            PilotDecks(found, floors);
            foreach (Deck d in found) d.Climbs = d.Told && Storeys(d, found);   // before any lattice: each may add a floor to the kitchen
            int rows = 0;
            decks = new List<Deck>();
            foreach (Deck d in found)
            {
                d.Stations = d.Unit.GetComponentsInChildren<ServerAttachStation>().Length;
                d.Shuttles = s_lifts.Contains(d.Ride);
                bool drifts = d.Shuttles || s_drifts.Contains(d.Ride);
                d.Clears = drifts || d.Unit.GetComponentInParent<TriggerKillAttachments>() != null || d.Unit.GetComponentInChildren<TriggerKillAttachments>(true) != null;
                // few stations and no lift, or it clears what is on it where it lies (it sinks): a piece that drops chefs, left to the clock rules. One that sails off is ridden till then (Ends)
                if ((d.Stations < (d.Shuttles ? 0 : d.Told ? 3 : drifts ? 0 : 1) && d.Pilot == null && !d.Climbs) || (d.Clears && !drifts && (d.Told || d.Pilot != null || Brain.Flat(d.Ride.position, s_stood[d.Ride].GetColumn(3)) < 0.15f))) continue;
                Lattice(d);
                if (d.Wd > (d.Pilot != null ? 2 * W : W) || (rows + Gap + d.Hd) * W > MaxDeckCells)
                {
                    if (Brain.Trace) Plugin.Log.LogInfo("sàn " + d.Name + ": không đủ ô, bỏ");
                    continue;
                }
                d.Row0 = Hw + rows + Gap;
                rows += Gap + d.Hd;
                decks.Add(d);
            }
            if (decks.Count == 0) { decks = null; return 0; }
            rowDeck = new int[rows];
            for (int r = 0; r < rows; r++) rowDeck[r] = -1;
            deckOf = new Dictionary<Collider, int>();
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                for (int j = 0; j < d.Hd; j++) rowDeck[d.Row0 - Hw + j] = k;
                foreach (Collider c in d.Unit.GetComponentsInChildren<Collider>(true))
                {
                    int was;
                    if (!deckOf.TryGetValue(c, out was) || d.Unit.IsChildOf(decks[was].Unit)) deckOf[c] = k;   // a piece on another piece is its own
                }
            }
            return rows;
        }

        // thinner than a chef and higher than one: nobody stands on it
        private static bool Wall(Collider c) { Vector3 s = c.bounds.size; return Mathf.Min(s.x, s.z) < 0.5f && s.y > 1.5f; }

        // a lift: beside a told floor lie two of the kitchen's, a storey apart. No chef may start on the one it leads to: that is one of the kitchen's floors from now on
        // shortcut: one look off the middle of each side; all along them when a lift stands at a floor's corner
        private bool Storeys(Deck d, List<Deck> found)
        {
            Bounds b = d.Floors[0].bounds;
            foreach (Collider c in d.Floors) b.Encapsulate(c.bounds);
            var ys = new List<float>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = (i < 2 ? Vector3.right * (b.extents.x + 0.5f) : Vector3.forward * (b.extents.z + 0.5f)) * (i % 2 == 0 ? 1f : -1f);
                RaycastHit hit;
                if (Physics.Raycast(new Vector3(b.center.x, b.max.y + 3f, b.center.z) + off, Vector3.down, out hit, 6f, Bit("Ground") | Bit("SlopedGround"), QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponent<RespawnCollider>() == null && !found.Exists(e => e.Floors.Contains(hit.collider))) ys.Add(hit.point.y);
            }
            ys.Sort();
            if (ys.Count == 0 || ys[ys.Count - 1] - ys[0] < 1.2f) return false;
            foreach (float y in ys)
            {
                if (System.Array.Exists(levels, l => Mathf.Abs(l - y) < 1.2f)) continue;
                System.Array.Resize(ref levels, levels.Length + 1);
                levels[levels.Length - 1] = y;
            }
            System.Array.Sort(levels);
            return true;
        }

        // a piece's cells: on its own station grid's lattice when it has one (stand spots line up with its tiles), else the
        // kitchen's; over its floors and a cell round them, as it stands now (the start)
        private void Lattice(Deck d)
        {
            Matrix4x4 was;
            d.BuildL2W = s_stood.TryGetValue(d.Ride, out was) ? was : d.Ride.localToWorldMatrix;   // one that has gone since: as it stood then, in line with the kitchen's tiles
            d.BuildW2L = d.BuildL2W.inverse;
            d.BuildPos = d.BuildL2W.GetColumn(3);
            Vector3 o = origin, cu = ax / 3f, cv = az / 3f;
            d.O = o;
            Placed(d);
            GridManager g = d.Unit.GetComponentInChildren<GridManager>();
            if (g != null)
            {
                Vector3 go = d.ToBuild.MultiplyPoint3x4(g.GetPosFromGridLocation(new GridIndex(0, 0, 0)));
                Vector3 gu = (d.ToBuild.MultiplyPoint3x4(g.GetPosFromGridLocation(new GridIndex(1, 0, 0))) - go) / 3f, gv = (d.ToBuild.MultiplyPoint3x4(g.GetPosFromGridLocation(new GridIndex(0, 0, 1))) - go) / 3f;
                if (Mathf.Abs(gu.magnitude - Cell) < 0.05f && Mathf.Abs(gv.magnitude - Cell) < 0.05f) { o = go; cu = gu; cv = gv; }
            }
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            for (int n = 0; n < 4 * d.Floors.Count; n++)
            {
                Bounds all = d.Floors[n / 4].bounds;
                Vector3 p = d.ToBuild.MultiplyPoint3x4(new Vector3((n & 1) == 0 ? all.min.x : all.max.x, all.center.y, (n & 2) == 0 ? all.min.z : all.max.z)) - o;
                float u = Vector3.Dot(p, cu) / cu.sqrMagnitude, v = Vector3.Dot(p, cv) / cv.sqrMagnitude;
                u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u);
                v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
            }
            List<float> tops = d.Floors.ConvertAll(c => d.ToBuild.MultiplyPoint3x4(new Vector3(c.bounds.center.x, c.bounds.max.y, c.bounds.center.z)).y);
            tops.Sort();
            float top = tops[tops.Count / 2];
            int own = tops.FindIndex(y => Mathf.Abs(y - levels[LevelOf(y)]) < 1.3f);
            d.Up = own < 0 ? top - levels[LevelOf(top)] : Mathf.Max(0f, tops[own] - levels[LevelOf(tops[own])]);   // heights count from its own lowest floor
            d.U0 = Mathf.FloorToInt(u0) - 1;
            d.V0 = Mathf.FloorToInt(v0) - 1;
            d.Wd = Mathf.CeilToInt(u1) + 2 - d.U0;
            d.Hd = Mathf.CeilToInt(v1) + 2 - d.V0;
            d.O = o; d.CU = cu; d.CV = cv;
            Placed(d);
        }

        // where it is now, against how it stood at the start
        private void Placed(Deck d) { if (d.Ride != null) Placed(d, d.Ride.localToWorldMatrix); }   // destroyed: as it last stood

        private void Placed(Deck d, Matrix4x4 ride)
        {
            d.ToWorld = ride * d.BuildW2L;
            d.ToBuild = d.BuildL2W * ride.inverse;
            d.Lift = d.ToWorld.MultiplyPoint3x4(d.O).y - d.O.y;
            if (d.Levels == null) d.Levels = new float[levels.Length];
            for (int i = 0; i < levels.Length; i++) d.Levels[i] = levels[i] + d.Up + d.Lift;
        }

        // a cell's floor height now: a piece's cells keep theirs as it stood at the start
        private float High(int i) { return i < WH || LayerOf(i) < 0 ? floorY[i] : floorY[i] + decks[LayerOf(i)].Lift; }

        // after the first probes: a piece with nowhere to stand (a turntable of counters), or that nobody told of and whose stations are mostly used from
        // beside it (a trolley with a step on it), is none: what is on it is the kitchen's again
        private bool Bare()
        {
            bool any = false;
            for (int k = 0; decks != null && k < decks.Count; k++)
            {
                Deck d = decks[k];
                if (System.Array.FindIndex(Flags, d.Row0 * W, d.Hd * W, f => (f & Walk) != 0) >= 0 && (d.Told || d.Pilot != null || d.Stations == 0 || 2 * Own(d) > d.Stations)) continue;
                foreach (Collider c in new List<Collider>(deckOf.Keys)) if (deckOf[c] == k) deckOf.Remove(c);
                d.Unit = null;
                any = true;
            }
            return any;
        }

        // how many of a piece's stations a chef on it can use
        private int Own(Deck d)
        {
            int n = 0;
            foreach (ServerAttachStation s in d.Unit.GetComponentsInChildren<ServerAttachStation>())
            {
                Bounds b = Brain.Footprint(s.gameObject);
                for (int c = d.Row0 * W; c < (d.Row0 + d.Hd) * W; c++)
                {
                    if ((Flags[c] & Walk) == 0) continue;
                    Vector3 q = Pos(c);
                    float dx = Mathf.Max(b.min.x - q.x, q.x - b.max.x), dz = Mathf.Max(b.min.z - q.z, q.z - b.max.z);
                    if ((dx <= 0f || dz <= 0f) && Mathf.Max(dx, dz) <= 0.9f) { n++; break; }   // as Beside
                }
            }
            return n;
        }

        // after the first probes: each piece's clock, its floor cells at an edge (and the way off), and a check that
        // every cell it can be walked on finds itself
        private void Rims()
        {
            if (decks == null)
            {
                if (Brain.Trace && pieceFloor.Count > 0 && !carried) Plugin.Log.LogInfo("sàn theo lịch: màn này không cho đầu bếp đứng theo sàn");
                return;
            }
            linkHead = new int[Flags.Length];
            for (int i = 0; i < linkHead.Length; i++) linkHead[i] = -1;
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                if (d.Unit == null) continue;
                d.Clock = ClockOf(d.Unit);
                int open = 0, lost = 0;
                for (int j = 0; j < d.Hd; j++)
                    for (int i = 0; i < d.Wd; i++)
                    {
                        int c = (d.Row0 + j) * W + i;
                        if ((Flags[c] & (Walk | Deadly)) == Deadly) continue;   // none of its floor there; floor that is under water just now is floor all the same
                        if ((Flags[c] & (Walk | Deadly)) == Walk) { open++; if (Index(Pos(c)) != c) lost++; }
                        for (int dir = 0; dir < 4; dir++)
                        {
                            int ni = i + DX[dir], nj = j + DZ[dir];
                            if (ni < 0 || nj < 0 || ni >= d.Wd || nj >= d.Hd || (Flags[(d.Row0 + nj) * W + ni] & (Walk | Deadly)) == Deadly) { d.Rim.Add(c * 4 + dir); past[c * 4 + dir] = Overhang(c, dir); }
                        }
                    }
                if (Brain.Trace) Plugin.Log.LogInfo("sàn chở người " + d.Name + ": " + d.Wd + "×" + d.Hd + " ô, " + open + " đi được, " + d.Rim.Count
                    + " cạnh mép, " + d.Stations + " trạm, đồng hồ " + d.Clock + (lost > 0 ? ", " + lost + " ô không tìm lại được" : ""));
                if (d.Pilot != null) Poses(d);
            }
            Sides();
        }

        // --- cells of the pieces ----------------------------------------------------------------------------

        /// <summary>The floor a cell is on: -1 the kitchen's, a piece's number, or -2 between pieces' rows (never open).</summary>
        internal int LayerOf(int idx)
        {
            if (idx < WH) return -1;
            int k = rowDeck[idx / W - Hw];
            return k >= 0 && idx % W < decks[k].Wd ? k : -2;
        }

        private int Layer(Collider c)
        {
            int k;
            return deckOf != null && deckOf.TryGetValue(c, out k) ? k : -1;
        }

        // where a piece's cell is now: its lattice point, at the floor's height as last probed
        private Vector3 DeckPos(int idx, bool floor)
        {
            int k = LayerOf(idx);
            if (k < 0) return Vector3.zero;
            Deck d = decks[k];
            Vector3 p = d.ToWorld.MultiplyPoint3x4(d.O + (d.U0 + idx % W) * d.CU + (d.V0 + idx / W - d.Row0) * d.CV);
            if (floor) p.y = floorY[idx] + d.Lift;
            return p;
        }

        // piece k's cell at a point, or -1 off its cells
        private int CellOn(int k, Vector3 p)
        {
            Deck d = decks[k];
            Vector3 b = d.ToBuild.MultiplyPoint3x4(p) - d.O;
            int i = Mathf.RoundToInt(Vector3.Dot(b, d.CU) / d.CU.sqrMagnitude) - d.U0, j = Mathf.RoundToInt(Vector3.Dot(b, d.CV) / d.CV.sqrMagnitude) - d.V0;
            return i < 0 || j < 0 || i >= d.Wd || j >= d.Hd ? -1 : (d.Row0 + j) * W + i;
        }

        /// <summary>A piece's open cells off its edges.</summary>
        internal void Inner(int k, List<int> into)
        {
            Deck d = decks[k];
            for (int c = d.Row0 * W; c < (d.Row0 + d.Hd) * W; c++)
                if (Within(c)) into.Add(c);
        }

        private bool Within(int c) { return Open(c) && Open(c - 1) && Open(c + 1) && Open(c - W) && Open(c + W); }

        // the first piece with floor at a point; else a piece whose cells (not floor) it is on, or -1
        private int OnDeck(Vector3 p)
        {
            int edge = -1;
            for (int k = 0; k < decks.Count; k++)
            {
                int c = CellOn(k, p);
                if (c < 0) continue;
                if ((Flags[c] & Deadly) == 0) return c;
                if (edge < 0) edge = c;
            }
            return edge;
        }

        /// <summary>The cell at a point on one floor (-1 the kitchen's, else a piece's), or -1.</summary>
        internal int IndexIn(Vector3 p, int layer)
        {
            if (layer >= 0) return decks != null && layer < decks.Count ? CellOn(layer, p) : -1;
            return WorldIndex(p);
        }

        /// <summary>The piece that carries this object (a station on a raft), or -1.</summary>
        internal int DeckOf(Transform t)
        {
            int best = -1;
            if (decks != null)
                for (int k = 0; k < decks.Count; k++)
                    if (decks[k].Unit != null && t.IsChildOf(decks[k].Unit) && (best < 0 || decks[k].Unit.IsChildOf(decks[best].Unit))) best = k;   // the nearest piece
            return best;
        }

        // Probe's floor ray: with pieces, only the probed floor's own colliders (the kitchen's cells see through a raft
        // to the water under it; a raft's cells see only the raft)
        private bool Floor(Vector3 from, float dist, int mask, out RaycastHit hit)
        {
            if (deckOf == null) return Physics.Raycast(from, Vector3.down, out hit, dist, mask, QueryTriggerInteraction.Ignore);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Rays, dist, mask, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < n; i++)
                if (Layer(Rays[i].collider) == probing && (best < 0 || Rays[i].distance < Rays[best].distance)) best = i;
            hit = best >= 0 ? Rays[best] : default(RaycastHit);
            return best >= 0;
        }

        // --- where the floors meet ----------------------------------------------------------------------------

        // every frame (from Moves): where the pieces are now; ten times a second, where their floors meet
        private void Decks()
        {
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                if (d.Ride != null) Placed(d);
            }
            if (Time.time < linksAt) return;
            linksAt = Time.time + 0.1f;
            foreach (Deck d in decks)
            {
                Reel r = d.Pilot == null && d.Ride != null ? Reel.Of(d.Ride, d.Reel == null && d.ToBuild != d.PrevToBuild) : null;   // each time: of two animations round it the inner one may set off later
                if (r == null || r == d.Reel) continue;
                d.Reel = r;
                readGen = 0;   // what was read by the other is void
            }
            foreach (Deck d in decks)
            {
                if (d.Unit == null || (d.Under.Count > 0 && d.ToBuild == d.PrevToBuild)) continue;
                s_round.Clear();
                s_round.AddRange(d.Under);   // what it has left, and what it lies on now
                d.Under.Clear();
                Round(-1, d.ToWorld.MultiplyPoint3x4(d.O + (d.U0 + d.Wd / 2) * d.CU + (d.V0 + d.Hd / 2) * d.CV), Mathf.Max(d.Wd, d.Hd) * Cell * 0.71f, d.Under);
                s_round.AddRange(d.Under);
                foreach (int c in s_round) Price(c);
                for (int c = d.Row0 * W; d.Slide != null && c < (d.Row0 + d.Hd) * W; c++) Price(c);
            }
            Coming();
            Ends();
            Links();
            foreach (Deck d in decks) { d.WasToBuild = d.PrevToBuild; d.WasAt = d.PrevAt; d.PrevToBuild = d.ToBuild; d.PrevAt = Time.time; }
        }

        // an open edge cell with an open cell of another floor a step off it, at about its height: a link each way, while
        // the two stay together, or while sliding along each other the cells that pass the spot stay open
        private void Links()
        {
            for (int i = 0; i < linked.Count; i++) linkHead[linked[i]] = -1;
            linked.Clear();
            links = 0;
            float now = Time.time;
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                int before = links;
                for (int r = 0; r < d.Rim.Count && !Steering(k); r++)   // a floor at the controls goes any moment: no link
                {
                    int b = d.Rim[r] >> 2, dir = d.Rim[r] & 3;
                    if (Cost[b] < 0f) continue;
                    Vector3 off = d.ToWorld.MultiplyVector(dir == 0 ? d.CU : dir == 1 ? -d.CU : dir == 2 ? d.CV : -d.CV);
                    off.y = 0f;
                    off.Normalize();
                    Vector3 pb = Pos(b);
                    int c = Beyond(b, off * Cell, k);
                    if (c < 0) continue;
                    bool go = Onto(pb, Pos(c)), come = Onto(Pos(c), pb);
                    if (!go && !come) continue;
                    int o = LayerOf(c);
                    if (o >= 0 && Steering(o)) continue;
                    Vector3 u = Vel(k, pb);   // this piece against the other floor, there
                    if (o >= 0) u -= Vel(o, pb);
                    if (Mathf.Abs(u.y) > 0.3f) continue;   // rising or sinking past it
                    u.y = 0f;
                    float speed = u.magnitude, there, back;   // until: off on to the other floor, and back on to this one
                    if (speed > Sweep(k, o)) continue;
                    if (speed <= 0.05f) there = back = Mathf.Min(Still(k), o >= 0 ? Still(o) : float.MaxValue);
                    else
                    {
                        float closing = Vector3.Dot(u, off);
                        float cap = Mathf.Min(now + 5f, Mathf.Min(Next(k), o >= 0 ? Next(o) : float.MaxValue));
                        if (closing < -0.02f) cap = Mathf.Min(cap, now + 0.3f / -closing);   // drawing apart
                        Vector3 slide = u - off * closing;
                        float side = slide.magnitude;
                        there = back = cap;
                        if (side > 0.05f)
                        {
                            slide /= side;
                            there = Mathf.Min(cap, now + Run(c, o, slide) * Cell / side);   // the other floor's cells it slides past
                            back = Mathf.Min(cap, now + Run(b, k, -slide) * Cell / side);   // this piece's cells that pass the spot
                        }
                    }
                    if (go) Link(b, c, Until(b, o, there));
                    if (come) Link(c, b, Until(c, k, back));
                }
                if (Brain.Trace && (links > before) != d.Joined && now - d.JoinedAt > 1f)   // a link that flickers is told once a second at most
                {
                    d.Joined = links > before;
                    d.JoinedAt = now;
                    Plugin.Log.LogInfo("sàn chở người " + d.Name + (d.Joined ? ": nối " + (links - before) / 2 + " chỗ" : ": tách") + " lúc " + now.ToString("F0"));
                }
            }
            LinkAhead();
        }

        // floors that go under at the end of their way, or off into a kill volume: until when a chef gets off, as far as is read ahead; now when it isn't read
        private void Ends()
        {
            for (int k = 0; k < decks.Count; k++)
            {
                Deck d = decks[k];
                bool read = d.Reel != null && d.Ride != null;
                Dive(k);
                float gone = d.Clears ? read ? d.Reel.Gone(d.Ride) : d.Shuttles ? float.MaxValue : 0f : read ? d.Reel.Leaps(d.Ride) : float.MaxValue;   // a lift that hasn't set off stays
                float pit = read ? Drowns(d) : float.MaxValue;
                if (pit < float.MaxValue) d.Pit = pit;
                d.Gone = gone = Mathf.Min(gone, pit);
                d.Sunk = read && d.Pit < Time.time && !meets.Exists(m => LayerOf(m.A) == k || LayerOf(m.B) == k);
                d.Out = gone < float.MaxValue ? 0f : float.MaxValue;
                if (gone < float.MaxValue) foreach (Meet m in meets) if (LayerOf(m.A) == k && m.From < gone && !Clears(LayerOf(m.B))) d.Out = Mathf.Max(d.Out, Mathf.Min(m.Until, gone));
            }
        }

        // when a floor takes whoever stands on it into a kill volume, as far as is read ahead: anywhere on a floe, in the middle of a larger one
        private readonly List<Bounds> boxes = new List<Bounds>();

        private float Drowns(Deck d)
        {
            Vector3 p;
            Quaternion q;
            boxes.Clear();
            if (pits.Count == 0) return float.MaxValue;
            if (d.Stations > 0) boxes.Add(new Bounds(d.ToWorld.MultiplyPoint3x4(d.O + (d.U0 + d.Wd / 2) * d.CU + (d.V0 + d.Hd / 2) * d.CV) + Vector3.up * 0.55f, new Vector3(1f, 0.9f, 1f)));
            else foreach (Collider c in d.Floors) if (c != null) boxes.Add(new Bounds(new Vector3(c.bounds.center.x, c.bounds.max.y + 0.55f, c.bounds.center.z), new Vector3(c.bounds.size.x, 0.9f, c.bounds.size.z)));
            for (int n = Reel.Now; n < d.Reel.Till && d.Reel.At(d.Ride, n, out p, out q); n++)
                foreach (Bounds b in boxes)
                {
                    var then = new Bounds(p + q * (Quaternion.Inverse(d.Ride.rotation) * (b.center - d.Ride.position)), b.size);
                    if (pits.Exists(k => k.Intersects(then))) return n * Reel.Step;
                }
            return float.MaxValue;
        }

        // a lift's turns into a kill volume with whoever is on it, as far as is read ahead
        private void Dive(int k)
        {
            Deck d = decks[k];
            d.Dives.Clear();
            Collider floor = d.Shuttles && d.Ride != null ? d.Floors.Find(c => c != null) : null;
            if (floor == null) return;
            if (Reel.Unread(d.Ride) || (d.Reel != null && !d.Reel.Reads(d.Ride))) { d.Dives.Add(new Vector3(0f, float.MaxValue, float.MaxValue)); return; }   // not known just now: nobody gets on
            Vector3 p, v = Vector3.zero, top = new Vector3(floor.bounds.center.x, floor.bounds.max.y, floor.bounds.center.z) - d.Ride.position;
            Quaternion q;
            bool under = false;
            for (int n = Reel.Now; d.Reel != null && n <= d.Reel.Till && d.Reel.At(d.Ride, n, out p, out q); n++)
            {
                bool deep = false;
                p += top;
                foreach (Bounds b in pits) deep |= p.y < Mathf.Max(b.max.y, b.center.y + 0.5f) + 0.1f && b.Contains(new Vector3(p.x, b.center.y, p.z));   // a flat kill plane kills half a metre above it
                if (deep == under) continue;
                under = deep;
                if (!deep) { v.z = (n + 1) * Reel.Step - 0.05f; d.Dives[d.Dives.Count - 1] = v; continue; }   // it may run a moment behind what is read
                v = new Vector3(0f, n * Reel.Step, float.MaxValue);
                foreach (Meet m in meets) if (LayerOf(m.A) == k && m.From < v.y && !Clears(LayerOf(m.B))) v.x = Mathf.Max(v.x, m.From - 0.5f);
                d.Dives.Add(v);
            }
        }

        // a lift goes under with who is on it between these moments; boards: who gets on as late as at its last stop beside a floor that stays may miss that
        private bool Dives(int k, float from, float till, bool boards)
        {
            if (k >= 0) foreach (Vector3 v in decks[k].Dives) if (from < v.z && till >= (boards ? v.x : v.y)) return true;
            return false;
        }

        /// <summary>A lift lies here, or right beside, that goes under before a chef who comes by in so many seconds is well past it.</summary>
        internal bool Dives(Vector3 p, float secs)
        {
            for (int k = 0; decks != null && k < decks.Count; k++)
                if (Dives(k, Time.time, Time.time + secs + 0.5f, false) && CellOn(k, p) >= 0) return true;
            return false;
        }

        /// <summary>A cell of a floe: nothing to do there but cross.</summary>
        internal bool Floe(int c) { int k = LayerOf(c); return k >= 0 && decks[k].Clears && decks[k].Stations == 0; }

        /// <summary>A floor that goes under with what lies on it.</summary>
        internal bool Clears(int k) { return k >= 0 && decks != null && decks[k].Clears; }

        /// <summary>A floor that went off into a kill volume and isn't read to come back.</summary>
        internal bool Sunk(int k) { return k >= 0 && decks != null && decks[k].Sunk; }

        /// <summary>On such a floor: the nearest cell of another one, once it is time to go there, or -1.</summary>
        internal int Ashore(Field f, float speed, int goal = -1)
        {
            int k = decks == null || f.Start < 0 ? -1 : LayerOf(f.Start), best = -1;
            if (k < 0 || decks[k].Out - Time.time > 10f || (goal >= 0 && LayerOf(goal) != k && Floe(f.Start))) return -1;   // who crosses a floe goes on
            for (int c = 0; c < f.Time.Length; c++)
                if (f.Dist[c] < (best < 0 ? float.MaxValue : f.Dist[best]) && LayerOf(c) != k && !Clears(LayerOf(c)) && (LayerOf(c) < 0 || decks[LayerOf(c)].Out == float.MaxValue)) best = c;
            return best >= 0 && Time.time + f.Time[best] * Cell / speed + Spare + 1f > decks[k].Out ? best : -1;
        }

        // how fast one floor may slide past another for a chef to step across (m/s): slower where one turns, and well under his own 6, or he misses it
        private float Sweep(int k, int o) { return Turns(k) || (o >= 0 && Turns(o)) ? 2f : 4f; }

        private bool Turns(int k) { return Quaternion.Angle((decks[k].ToWorld * decks[k].PrevToBuild).rotation, Quaternion.identity) > 0.5f; }

        // the kitchen's own ground with a carrying floor on it, or less than a chef's height over it: nobody walks there. Nor ever where a lift comes down: it may
        // be a column to the ground, and while it lies there its own cells are the floor
        private bool Covered(int c)
        {
            if (decks == null || c >= WH) return false;
            Vector3 p = Pos(c);
            for (int k = 0; k < decks.Count; k++)
            {
                int o = decks[k].Unit == null ? -1 : CellOn(k, p);
                if (o < 0 || (Flags[o] & Deadly) != 0) continue;
                float over = High(o) - p.y;
                // flush, or a small step up: one floor, but for what stands on it: the kitchen's own cells don't see that, and led through under its counters (a crack at its edge stays)
                if (decks[k].Climbs || (over < height + 0.3f && (over > 0.25f || (over > -0.65f && (Flags[o] & Walk) == 0 && !Cracks.Contains(c))))) return true;
            }
            return false;
        }

        // the first open cell of another floor that way off edge cell b of piece k, or -1: with a stride of water at most between the two edges. How far apart the cells' middles
        // are says little: a floor ends anywhere up to a cell past its last one, so a raft that only sways at its berth met the quay and parted from it every few seconds
        // shortcut: what stands in the water between isn't looked for, until a level has a post there
        private int Beyond(int b, Vector3 step, int k)
        {
            for (int n = 1; n <= 3; n++)
            {
                int c = Other(Pos(b) + step * n, k);
                if (c < 0 || (Flags[c] & Deadly) != 0 || Covered(c)) continue;   // water, or ground this floor lies over
                if (Cost[c] < 0f && Pos(c).y < Pos(b).y - 0.65f) continue;   // what stands a storey lower isn't in the way: a lift's edge juts out over it, up at the balcony
                return Cost[c] >= 0f && Water(b, c) <= Stride ? c : -1;   // open, or something stands there
            }
            return -1;
        }

        // the open water between the edges of two floors, at a cell of each
        internal float Water(int a, int b)
        {
            Vector3 way = Pos(b) - Pos(a);
            way.y = 0f;
            return way.magnitude - Past(a, way) - Past(b, -way);
        }

        // how far a cell's floor goes on past its middle that way; 0 where that is no edge. A piece's edges are measured at the start (Rims), as Scan places it where it isn't yet; the kitchen's when first asked for
        private float Past(int c, Vector3 way)
        {
            int k = LayerOf(c);
            if (k >= 0) way = decks[k].ToBuild.MultiplyVector(way);
            float u = Vector3.Dot(way, k < 0 ? ax : decks[k].CU), v = Vector3.Dot(way, k < 0 ? az : decks[k].CV), far;
            int key = c * 4 + (Mathf.Abs(u) > Mathf.Abs(v) ? (u > 0f ? 0 : 1) : v > 0f ? 2 : 3);
            if (!past.TryGetValue(key, out far) && k < 0) past[key] = far = Overhang(c, key & 3);
            return far;
        }

        // from a cell's middle to where its floor ends that way (0 to 3, as DX and DZ), to a centimetre or so: less than a cell
        private float Overhang(int c, int dir)
        {
            int k = LayerOf(c), was = probing;
            Vector3 way = (k < 0 ? (dir < 2 ? ax : az) : decks[k].ToWorld.MultiplyVector(dir < 2 ? decks[k].CU : decks[k].CV)).normalized * (dir % 2 == 0 ? 1f : -1f), top = Pos(c) + Vector3.up * 0.6f;
            RaycastHit hit;
            float far = 0f;
            probing = k;
            for (float s = Cell / 2f; s > 0.01f; s /= 2f)
                if (Floor(top + way * (far + s), 0.9f, floorMask & ~blockMask & ~Bit("KillPlane"), out hit) && hit.collider.GetComponent<RespawnCollider>() == null) far += s;
            probing = was;
            return far;
        }

        // the cell at p on another floor than piece k's: a later piece's (an earlier one links to k itself), else the kitchen's
        private int Other(Vector3 p, int k)
        {
            for (int m = 0; m < decks.Count; m++)
            {
                if (m == k) continue;
                int c = CellOn(m, p);
                if (c < 0 || (Flags[c] & Deadly) != 0) continue;
                return m > k ? c : -1;
            }
            return WorldIndex(p);
        }

        // how fast piece k's floor at p moves (world, m/s), since the last link rebuild; just after one, since the one before
        internal Vector3 Vel(int k, Vector3 p)
        {
            Deck d = decks[k];
            bool fresh = Time.time - d.PrevAt < 0.05f;
            float since = fresh ? d.WasAt : d.PrevAt, dt = Time.time - since;
            if (since < 0f || dt < 1e-3f) return Vector3.zero;
            return (d.ToWorld.MultiplyPoint3x4((fresh ? d.WasToBuild : d.PrevToBuild).MultiplyPoint3x4(p)) - p) / dt;
        }

        /// <summary>Some floors carry chefs.</summary>
        internal bool Carries { get { return decks != null; } }

        /// <summary>A chef in this cell is found in it (Index): not in the ground's under a carrying floor laid in it, where he is in that floor's cell, nor in such a floor's where the kitchen's own counters and walls stand.</summary>
        internal bool Finds(int c)
        {
            if (decks == null) return true;
            Vector3 p = Pos(c);
            if (c < WH) return Index(p) == c;
            int g = WorldIndex(p);
            return g < 0 || Flags[g] != 0 || Mathf.Abs(floorY[g] - p.y) > 0.65f;
        }

        // the kitchen's own open cell right under one of a floor laid in it (a turntable) that rests a moment more: a chef on the one stands on the other. Else -1
        private int Flush(int c)
        {
            int k = decks == null ? -1 : LayerOf(c);
            if (k < 0) return -1;
            Vector3 p = Pos(c), by;
            int g = WorldIndex(p);
            return Open(g) && Mathf.Abs(floorY[g] - p.y) <= 0.25f && Vel(k, p).sqrMagnitude < 0.04f && Sails(k, p, out by) && by.sqrMagnitude < 0.09f ? g : -1;
        }

        // the ground under a floor laid in it, right by what stands on that floor: a chef's body doesn't fit there, though round a corner the way may lead through it
        // shortcut: dearer, not closed, so the ground under a wall without a worktop would stay open: close it when a turntable carries one
        private bool Tight(int c)
        {
            int o = decks == null || c >= WH ? -1 : OnDeck(Pos(c));
            return o >= 0 && Flags[o] == 0 && Mathf.Abs(High(o) - floorY[c]) < 0.65f;
        }

        /// <summary>Spots beside a station on floor <paramref name="layer"/> where a chef can't stand on its own floor at p (a rail, a drop): on another one that lies there, at rest for a moment more.</summary>
        internal void Over(Vector3 p, int layer, List<int> into)
        {
            int own = IndexIn(p, layer);
            if ((Open(own) && Finds(own) && Mathf.Abs(Pos(own).y - p.y) < 0.65f) || (layer >= 0 && Steering(layer))) return;
            for (int k = -1; k < decks.Count; k++)
            {
                if (k == layer || (k >= 0 && Steering(k))) continue;
                int had = into.Count;
                Near(p, 0f, 0.6f, into, k);   // its cells lie on a lattice of their own
                if (into.Count == had) continue;
                Vector3 u = (k >= 0 ? Vel(k, p) : Vector3.zero) - (layer >= 0 ? Vel(layer, p) : Vector3.zero), a, b;
                bool rests = u.sqrMagnitude < 0.04f && Sails(k, p, out a) && Sails(layer, p, out b) && (a - b).sqrMagnitude < 0.09f;   // rafts never quite lie still
                for (int i = into.Count - 1; i >= had; i--) if (!rests || !Finds(into[i]) || Mathf.Abs(Pos(into[i]).y - p.y) > 0.65f) into.RemoveAt(i);
            }
        }

        // how far what is at p on a floor will have gone a moment from now: as read ahead, else only that it stays till then
        internal bool Sails(int k, Vector3 p, out Vector3 by, float moment = 1.5f)
        {
            by = Vector3.zero;
            if (k < 0) return true;
            Deck d = decks[k];
            Vector3 at;
            Quaternion turn;
            if (d.Reel == null || !d.Reel.At(d.Ride, Mathf.CeilToInt((Time.time + moment) / Reel.Step), out at, out turn)) return Still(k) >= Time.time + moment;
            by = at + turn * (Quaternion.Inverse(d.Ride.rotation) * (p - d.Ride.position)) - p;
            return true;
        }

        // until when a piece standing still stays so: its clock's next move; only a moment while that clock plays a clip
        // (another piece's, or the start of its own)
        private float Still(int k)
        {
            if (decks[k].Reel != null && decks[k].Reel.Reads(decks[k].Ride)) return decks[k].Reel.SetsOff(decks[k].Ride);
            float m = MovesIn(decks[k].Clock);
            return m == float.MaxValue ? float.MaxValue : Time.time + (m > 0f ? m : 1.5f);
        }

        // a piece moving now goes on as it does; one waiting moves when its clock says
        private float Next(int k)
        {
            if (decks[k].Reel != null && decks[k].Reel.Reads(decks[k].Ride)) return Vel(k, decks[k].Ride.position).sqrMagnitude > 0.0025f ? float.MaxValue : decks[k].Reel.SetsOff(decks[k].Ride);
            float m = MovesIn(decks[k].Clock);
            return m > 0f && m < float.MaxValue ? Time.time + m : float.MaxValue;
        }

        // open cells in a row from start along s on that floor: how far the spot beside it slides before it runs out
        private float Run(int start, int layer, Vector3 s)
        {
            Vector3 p = Pos(start);
            int m = 1;
            while (m <= 25 && Open(IndexIn(p + s * (m * Cell), layer))) m++;
            return m - 0.5f;
        }

        private void Link(int a, int b, float until, float from = 0f)
        {
            if (until < Time.time + 1f) return;   // gone before any route could use it (Hop keeps a second spare)
            if (links == linkTo.Length)
            {
                System.Array.Resize(ref linkTo, links * 2);
                System.Array.Resize(ref linkNext, links * 2);
                System.Array.Resize(ref linkUntil, links * 2);
                System.Array.Resize(ref linkFrom, links * 2);
            }
            if (linkHead[a] < 0) linked.Add(a);
            linkTo[links] = b;
            linkUntil[links] = until;
            linkFrom[links] = from;
            linkNext[links] = linkHead[a];
            linkHead[a] = links++;
        }

        // Fill's step across a link: only on to a floor still there when the chef gets to it, a second spare (and A1's clock pieces' rule)
        private void Hop(Field f, int cur, float k)
        {
            float steps = f.Time[cur] + 1f, at = Time.time + steps * Cell / 6f + 1f;
            for (int l = linkHead[cur]; l >= 0; l = linkNext[l])
            {
                int n = linkTo[l];
                float wait = Mathf.Max(0f, linkFrom[l] - at + 1f);   // the floors meet there in a while
                if (Cost[n] < 0f || at + wait > linkUntil[l] || (Piece != null && Late(n, f, steps + 0.5f))) continue;
                int o = LayerOf(n);
                float across = at + wait - 1f;
                if (Dives(LayerOf(cur), at - 1f, across, false) || Dives(o, across, across, true)) continue;
                int on = LayerOf(cur);
                if (on >= 0 && !decks[on].Shuttles && at - 1f < decks[on].Gone && across >= decks[on].Gone) continue;   // that is its next round, and who waits aboard goes under with it
                if (o >= 0 && o != LayerOf(cur) && !decks[o].Shuttles && at + wait + (Floe(n) ? 0f : 3f) > decks[o].Out) continue;   // no way back off it in time
                wait *= 6f / Cell;
                float nd = k + Cost[n] + f.Extra[n] + wait;
                if (nd < f.Dist[n]) { f.Dist[n] = nd; f.Time[n] = steps + wait; f.Wait[n] = f.Wait[cur] + wait; f.Parent[n] = cur; f.Push(n, nd); }
            }
        }

        /// <summary>A step between two floors that have moved apart since the route was made, one of them up or down too.</summary>
        internal bool Parted(int a, int b)
        {
            if (decks == null || a < 0 || b < 0 || LayerOf(a) == LayerOf(b)) return false;
            return Water(a, b) > Stride || !Onto(Pos(a), Pos(b)) || Dives(LayerOf(b), Time.time, Time.time, true);   // as Beyond
        }

        // from a spot on one floor to one on another beside it: up no more than a step, down further, a chef lands on his feet and runs on
        private static bool Onto(Vector3 a, Vector3 b) { return b.y - a.y <= 0.45f && a.y - b.y <= 2.5f; }

        /// <summary>How much later a chef could set out on a route and be there no later: it stands at an edge until a floor comes, but one it rides on doesn't wait
        /// for it. <paramref name="spare"/>: what it has to spare at the end of it.</summary>
        internal float Leeway(Field f, int cell, float spare)
        {
            for (int c = cell; (decks != null || opening.Count > 0 || rising.Count > 0) && c >= 0 && f.Parent[c] >= 0; c = f.Parent[c])
            {
                int p = f.Parent[c];
                bool hop = LayerOf(c) != LayerOf(p);
                if (!hop && Cost[c] >= 0f && !Rises(c)) continue;
                float till = hop ? 0f : float.MaxValue;
                for (int l = hop && linkHead != null ? linkHead[p] : -1; l >= 0; l = linkNext[l]) if (linkTo[l] == c) till = Mathf.Max(till, linkUntil[l]);
                if (till == 0f) continue;   // a cannon's or a portal's ride
                spare = Mathf.Min(spare, Mathf.Max(0f, till - Time.time - f.Time[c] * Cell / 6f - 1f)) + Mathf.Max(0f, f.Time[c] - f.Time[p] - 1f) * Cell / 6f;
            }
            return spare;
        }

        /// <summary>How much later a chef could set out on a route before two of its floors part for more than 5 s; MaxValue: they don't, as far as is known. Floes come one after another, and nobody goes on to what leaves for good.</summary>
        internal float Closes(Field f, int cell)
        {
            float spare = float.MaxValue, again;
            for (int c = cell; decks != null && c >= 0 && f.Parent[c] >= 0; c = f.Parent[c])
            {
                int a = LayerOf(f.Parent[c]), b = LayerOf(c);
                if (a == b || Clears(a) || (b >= 0 && decks[b].Out < float.MaxValue)) continue;
                float till = Parts(a, b, out again, true);
                if (till < float.MaxValue && again > till + 5f) spare = Mathf.Min(spare, till - Time.time - f.Time[c] * Cell / 6f);
            }
            return spare;
        }

        /// <summary>The route changes floor within its next n cells: a dash there overshoots the edge.</summary>
        internal bool Seam(List<int> path, int from, int n)
        {
            if (decks == null) return false;
            for (int i = Mathf.Max(1, from); i < Mathf.Min(path.Count, from + n); i++)
                if (LayerOf(path[i]) != LayerOf(path[i - 1])) return true;
            return false;
        }
    }
}
