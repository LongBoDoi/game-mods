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
        private const int MaxDeckCells = 20000;

        private sealed class Deck
        {
            internal Transform Ride;          // what a chef standing on it is parented to
            internal Transform Unit;          // the part of the clock's animation it belongs to: its stations move with it
            internal string Name;
            internal int Clock = -1, Stations;
            internal bool Joined;             // linked at the last trace line about it
            internal float JoinedAt = -9f;
            internal int Row0, Wd, Hd, U0, V0;
            internal Vector3 O, CU, CV;       // its lattice (a cell's steps) in the world as the piece stood at the start
            internal Matrix4x4 BuildW2L, BuildL2W;
            internal Matrix4x4 ToWorld = Matrix4x4.identity, ToBuild = Matrix4x4.identity, PrevToBuild = Matrix4x4.identity;
            internal float PrevAt = -1f;
            internal readonly List<Collider> Floors = new List<Collider>();
            internal readonly List<int> Rim = new List<int>();   // cell * 4 + the way off it
            internal ServerPilotMovement Pilot;   // a chef at a terminal drives it, not a clock (Helm.cs)
            internal Vector3 BuildPos;            // Ride's position at the start: a pose is the offset from it
            internal List<Vector3> Poses;         // where it can be left against another floor
            internal List<int[]> Meets;           // per pose: its edge cell and the other floor's cell, in pairs
            internal float SteeredAt = -9f;       // last seen with a chef at its controls
        }

        private List<Deck> decks;                  // null: no floor carries chefs, and every hook here is off
        private readonly int Hw, WH;               // the kitchen's own rows and cells; the pieces' rows follow
        private int[] rowDeck;                     // per row below the kitchen's: its piece, or -1 between pieces
        private Dictionary<Collider, int> deckOf;  // every collider of a piece (floors, counters, rails): which piece
        private int probing = -1;                  // the floor Probe looks at: -1 the kitchen's, else a piece's
        private bool carried;                      // the level parents a chef to the floor it stands on

        private int[] linkHead, linkNext = new int[256], linkTo = new int[256];
        private float[] linkUntil = new float[256];
        private int links;
        private float linksAt;
        private readonly List<int> linked = new List<int>();
        private static readonly RaycastHit[] Rays = new RaycastHit[16];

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
                        d = new Deck { Ride = box.transform };
                        byRide[box.transform] = d;
                        found.Add(d);
                    }
                    Transform unit = box.transform;
                    while (unit != root && unit.parent != root) unit = unit.parent;
                    if (d.Unit == null || unit.IsChildOf(d.Unit)) d.Unit = unit;   // of nested animations, the nearest one's part
                    d.Floors.Add(c);
                }
            }
            foreach (Deck d in found)   // floors side by side in one part (rafts in one group): each takes the largest part holding no other's
            {
                Transform u = d.Ride;
                while (u != d.Unit && !found.Exists(e => e != d && e.Ride.IsChildOf(u.parent))) u = u.parent;
                d.Unit = u;
                d.Name = u.name;
            }
            PilotDecks(found, floors);
            int rows = 0;
            decks = new List<Deck>();
            foreach (Deck d in found)
            {
                d.Stations = d.Unit.GetComponentsInChildren<ServerAttachStation>().Length;
                // few stations, or it clears what is on it (it sinks or sails off): a piece that drops chefs, left to the clock rules
                if ((d.Stations < 3 && d.Pilot == null) || d.Unit.GetComponentInParent<TriggerKillAttachments>() != null || d.Unit.GetComponentInChildren<TriggerKillAttachments>(true) != null) continue;
                Lattice(d);
                if (d.Wd > W || (rows + Gap + d.Hd) * W > MaxDeckCells) continue;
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

        // a piece's cells: on its own station grid's lattice when it has one (stand spots line up with its tiles), else the
        // kitchen's; over its floors and a cell round them, as it stands now (the start)
        private void Lattice(Deck d)
        {
            Vector3 o = origin, cu = ax / 3f, cv = az / 3f;
            GridManager g = d.Unit.GetComponentInChildren<GridManager>();
            if (g != null)
            {
                Vector3 go = g.GetPosFromGridLocation(new GridIndex(0, 0, 0));
                Vector3 gu = (g.GetPosFromGridLocation(new GridIndex(1, 0, 0)) - go) / 3f, gv = (g.GetPosFromGridLocation(new GridIndex(0, 0, 1)) - go) / 3f;
                if (Mathf.Abs(gu.magnitude - Cell) < 0.05f && Mathf.Abs(gv.magnitude - Cell) < 0.05f) { o = go; cu = gu; cv = gv; }
            }
            Bounds all = d.Floors[0].bounds;
            for (int i = 1; i < d.Floors.Count; i++) all.Encapsulate(d.Floors[i].bounds);
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            for (int n = 0; n < 4; n++)
            {
                Vector3 p = new Vector3((n & 1) == 0 ? all.min.x : all.max.x, o.y, (n & 2) == 0 ? all.min.z : all.max.z) - o;
                float u = Vector3.Dot(p, cu) / cu.sqrMagnitude, v = Vector3.Dot(p, cv) / cv.sqrMagnitude;
                u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u);
                v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
            }
            d.U0 = Mathf.FloorToInt(u0) - 1;
            d.V0 = Mathf.FloorToInt(v0) - 1;
            d.Wd = Mathf.CeilToInt(u1) + 2 - d.U0;
            d.Hd = Mathf.CeilToInt(v1) + 2 - d.V0;
            d.O = o; d.CU = cu; d.CV = cv;
            d.BuildW2L = d.Ride.worldToLocalMatrix;
            d.BuildL2W = d.Ride.localToWorldMatrix;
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
                d.Clock = ClockOf(d.Unit);
                int open = 0, lost = 0;
                for (int j = 0; j < d.Hd; j++)
                    for (int i = 0; i < d.Wd; i++)
                    {
                        int c = (d.Row0 + j) * W + i;
                        if ((Flags[c] & Deadly) != 0) continue;   // none of its floor there
                        if ((Flags[c] & Walk) != 0) { open++; if (Index(Pos(c)) != c) lost++; }
                        for (int dir = 0; dir < 4; dir++)
                        {
                            int ni = i + DX[dir], nj = j + DZ[dir];
                            if (ni < 0 || nj < 0 || ni >= d.Wd || nj >= d.Hd || (Flags[(d.Row0 + nj) * W + ni] & Deadly) != 0) d.Rim.Add(c * 4 + dir);
                        }
                    }
                if (Brain.Trace) Plugin.Log.LogInfo("sàn chở người " + d.Name + ": " + d.Wd + "×" + d.Hd + " ô, " + open + " đi được, " + d.Rim.Count
                    + " cạnh mép, " + d.Stations + " trạm, đồng hồ " + d.Clock + (lost > 0 ? ", " + lost + " ô không tìm lại được" : ""));
                if (d.Pilot != null) Poses(d);
            }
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
            if (floor) p.y = floorY[idx];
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
                if (d.Ride == null) continue;
                d.ToWorld = d.Ride.localToWorldMatrix * d.BuildW2L;
                d.ToBuild = d.BuildL2W * d.Ride.worldToLocalMatrix;
            }
            if (Time.time < linksAt) return;
            linksAt = Time.time + 0.1f;
            Links();
            for (int k = 0; k < decks.Count; k++) { decks[k].PrevToBuild = decks[k].ToBuild; decks[k].PrevAt = Time.time; }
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
                    int c = Other(pb + off * Cell, k);
                    if (c < 0 || Cost[c] < 0f || Mathf.Abs(Pos(c).y - pb.y) > 0.45f) continue;
                    int o = LayerOf(c);
                    if (o >= 0 && Steering(o)) continue;
                    Vector3 u = Vel(k, pb);   // this piece against the other floor, there
                    if (o >= 0) u -= Vel(o, pb);
                    u.y = 0f;
                    float speed = u.magnitude, there, back;   // until: off on to the other floor, and back on to this one
                    if (speed > 2f) continue;   // sweeping past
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
                    Link(b, c, there);
                    Link(c, b, back);
                }
                if (Brain.Trace && (links > before) != d.Joined && now - d.JoinedAt > 1f)   // a link that flickers is told once a second at most
                {
                    d.Joined = links > before;
                    d.JoinedAt = now;
                    Plugin.Log.LogInfo("sàn chở người " + d.Name + (d.Joined ? ": nối " + (links - before) / 2 + " chỗ" : ": tách") + " lúc " + now.ToString("F0"));
                }
            }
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

        // how fast piece k's floor at p moves (world, m/s), since the last link rebuild
        private Vector3 Vel(int k, Vector3 p)
        {
            Deck d = decks[k];
            float dt = Time.time - d.PrevAt;
            if (d.PrevAt < 0f || dt < 1e-3f) return Vector3.zero;
            return (d.ToWorld.MultiplyPoint3x4(d.PrevToBuild.MultiplyPoint3x4(p)) - p) / dt;
        }

        // until when a piece standing still stays so: its clock's next move; only a moment while that clock plays a clip
        // (another piece's, or the start of its own)
        private float Still(int k)
        {
            float m = MovesIn(decks[k].Clock);
            return m == float.MaxValue ? float.MaxValue : Time.time + (m > 0f ? m : 1.5f);
        }

        // a piece moving now goes on as it does; one waiting moves when its clock says
        private float Next(int k)
        {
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

        private void Link(int a, int b, float until)
        {
            if (until < Time.time + 1f) return;   // gone before any route could use it (Hop keeps a second spare)
            if (links == linkTo.Length)
            {
                System.Array.Resize(ref linkTo, links * 2);
                System.Array.Resize(ref linkNext, links * 2);
                System.Array.Resize(ref linkUntil, links * 2);
            }
            if (linkHead[a] < 0) linked.Add(a);
            linkTo[links] = b;
            linkUntil[links] = until;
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
                if (Cost[n] < 0f || at > linkUntil[l] || (Piece != null && Late(n, f, steps + 0.5f))) continue;
                float nd = k + Cost[n] + f.Extra[n];
                if (nd < f.Dist[n]) { f.Dist[n] = nd; f.Time[n] = steps; f.Parent[n] = cur; f.Push(n, nd); }
            }
        }

        /// <summary>A step between two floors that have moved apart since the route was made.</summary>
        internal bool Parted(int a, int b)
        {
            if (decks == null || a < 0 || b < 0 || LayerOf(a) == LayerOf(b)) return false;
            Vector3 p = Pos(a), q = Pos(b);
            return new Vector2(p.x - q.x, p.z - q.z).magnitude > 0.65f;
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
