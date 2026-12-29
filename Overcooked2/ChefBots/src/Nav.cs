using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Where a chef can walk: a grid of 0.4 m cells (a third of a station tile, so a tile's centre is a cell's centre)
    /// over the kitchen, each cell probed with the chef's own size against the scene's colliders: floor under it, nothing
    /// solid in it, no kill volume (water, void, cars). Cells are probed again a slice at a time while the level runs,
    /// so doors, tides and moving counters show up without per-level code. Routes are Dijkstra fields from a bot.
    /// </summary>
    internal sealed partial class Nav
    {
        internal const byte Walk = 1, Deadly = 2, Slip = 4, Fire = 8, Portal = 16, Belt = 32, Ramp = 64, Ice = 128;

        internal readonly GridManager Grid;
        internal readonly int W, H;
        internal readonly float Cell;
        internal readonly byte[] Flags;
        internal readonly float[] Cost;     // < 0: can't enter; else the price of entering, >= 1
        internal readonly Vector2[] Drift;  // a walkway's push there (world x, z, m/s)
        private readonly Vector2[] stepDir = new Vector2[8];
        private readonly float[] floorY;
        private readonly Vector3[] lane;    // how far off its middle a chef walks in a cell (Squeeze), most often zero
        private readonly Vector2[] slope;   // how much a ramp rises there per metre along world x and z
        private bool ramps;
        private readonly Vector3 origin, ax, az;
        private readonly int minTX, minTZ;
        private float[] levels;            // heights of the floors the chefs start on or a portal, a cannon or a lift leads to, lowest first
        private int cursor;
        private const int Limit = 40;      // tiles, from the chefs: a kitchen may lie far from its grid's middle, and a stray station farther yet
        private readonly Dictionary<int, KeyValuePair<Travelator, Vector3>> belts = new Dictionary<int, KeyValuePair<Travelator, Vector3>>();

        private int floorMask, blockMask, chefLayer;
        private float radius = 0.35f, height = 1.4f;
        private static readonly Collider[] Hits = new Collider[48];

        private Nav(GridManager grid, int minX, int minZ, int maxX, int maxZ, float[] floors, PlayerControls chef)
        {
            Grid = grid;
            origin = grid.GetPosFromGridLocation(new GridIndex(0, 0, 0));
            ax = grid.GetPosFromGridLocation(new GridIndex(1, 0, 0)) - origin;
            az = grid.GetPosFromGridLocation(new GridIndex(0, 0, 1)) - origin;
            Cell = ax.magnitude / 3f;
            levels = floors;
            minTX = minX;
            minTZ = minZ;
            W = 3 * (maxX - minX + 1);
            Hw = 3 * (maxZ - minZ + 1);
            Masks(chef);
            H = Hw + FindDecks(chef);   // the floors that carry chefs get their own rows below the kitchen's
            foreach (Deck d in decks ?? new List<Deck>()) W = Mathf.Max(W, d.Wd);   // a steered one round the whole kitchen is wider
            WH = W * Hw;
            Flags = new byte[W * H];
            Cost = new float[W * H];
            floorY = new float[W * H];
            lane = new Vector3[W * H];
            slope = new Vector2[W * H];
            Drift = new Vector2[W * H];
            for (int d = 0; d < 8; d++)
            {
                Vector3 w = ax * DX[d] + az * DZ[d];
                stepDir[d] = new Vector2(w.x, w.z).normalized;
            }
            Clocks();   // before the probes: they mark the floors the game's timed animations move
            Rollers();
            for (int i = 0; i < Flags.Length; i++) Probe(i);
            if (Bare()) for (int i = 0; i < Flags.Length; i++) Probe(i);
            Rims();     // after them: where each carrying floor ends
            Winds();    // after them: a wind reaches a chef by the floor's height
            for (int i = 0; i < Flags.Length; i++) Price(i);
        }

        private static GridManager s_laidOn;   // the grid the cells were last laid out on, and how far they went
        private static int s_minX, s_minZ, s_maxX, s_maxZ;

        /// <summary>The grid of the kitchen's main station grid (the one most stations are on), or null.</summary>
        internal static Nav Build(PlayerControls anyChef)
        {
            var count = new Dictionary<GridManager, int>();
            StaticGridLocation[] all = Object.FindObjectsOfType<StaticGridLocation>();
            GridManager best = null;
            int bestCount = 0;
            foreach (StaticGridLocation s in all)
            {
                GridManager g = s.AccessGridManager;
                if (g == null) continue;
                int n;
                count.TryGetValue(g, out n);
                count[g] = ++n;
                if (n > bestCount) { bestCount = n; best = g; }
            }
            if (best == null) return null;
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            foreach (StaticGridLocation s in all)   // stations on the other grids too (a kitchen on two floors has one each)
            {
                if (s.AccessGridManager == null) continue;
                GridIndex g = s.AccessGridManager == best ? s.GridIndex : best.GetUnclampedGridLocationFromPos(s.transform.position);
                minX = Mathf.Min(minX, g.X); maxX = Mathf.Max(maxX, g.X);
                minZ = Mathf.Min(minZ, g.Z); maxZ = Mathf.Max(maxZ, g.Z);
            }
            // laid out again: with the cells it had. A row of counters that slides out one way and back in another would have it done at every press
            if (s_laidOn == best) { minX = Mathf.Min(minX, s_minX); maxX = Mathf.Max(maxX, s_maxX); minZ = Mathf.Min(minZ, s_minZ); maxZ = Mathf.Max(maxZ, s_maxZ); }
            s_laidOn = best; s_minX = minX; s_maxX = maxX; s_minZ = minZ; s_maxZ = maxZ;
            var starts = new List<Vector3>();
            foreach (PlayerControls c in Object.FindObjectsOfType<PlayerControls>())
            {
                RaycastHit hit;   // the floor under a chef, also one a level drops in from above
                Vector3 p = c.transform.position;
                if (!c.m_bRespawning && Physics.Raycast(p + Vector3.up * 0.2f, Vector3.down, out hit, 3f, Solid(c.gameObject.layer), QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponent<RespawnCollider>() == null) starts.Add(hit.distance > 0.6f ? hit.point : p);
            }
            if (starts.Count == 0) return null;   // all in the air (their kitchen fell away with them): once they are back
            Vector3 mid = Vector3.zero;
            foreach (Vector3 p in starts) mid += p / starts.Count;
            GridIndex at = best.GetUnclampedGridLocationFromPos(mid);
            const int Margin = 3;
            minX = Mathf.Max(minX - Margin, at.X - Limit); maxX = Mathf.Min(maxX + Margin, at.X + Limit);
            minZ = Mathf.Max(minZ - Margin, at.Z - Limit); maxZ = Mathf.Min(maxZ + Margin, at.Z + Limit);
            // shortcut: a floor no chef starts on and no portal, cannon or lift (Storeys) leads to is missed (its cells read as drops or walls); from station grids' heights if such
            // a kitchen shows up, but never one that hangs over another: of two floors at a cell only the upper one is seen
            List<float> ys = starts.ConvertAll(p => p.y);
            Landings(ys);
            foreach (Transform t in s_lifts) if (t != null) ys.Add(s_stood[t].GetColumn(3).y);   // laid out again while every chef is up there: the lower floor stays one
            ys.Sort();
            var floors = new List<float>();
            foreach (float y in ys) if (floors.Count == 0 || y - floors[floors.Count - 1] > 1.2f) floors.Add(y);   // closer is one floor (a step, a platform)
            Below(all, floors);
            return new Nav(best, minX, minZ, maxX, maxZ, floors.ToArray(), anyChef);
        }

        // ground that stations stand on out of sight below the lowest of those floors (a beach under the terrace the chefs start on): floors too, however near.
        // shortcut: none above them (it may hang over a floor chefs walk on, and a cell holds one floor), and one an animation moves only when it lies a few steps down (a yard behind a gate):
        // deeper down parts of a kitchen wait for their turn
        private static void Below(StaticGridLocation[] all, List<float> floors)
        {
            int ground = Bit("Ground") | Bit("SlopedGround");
            RaycastHit hit;
            var ys = new List<float>();
            foreach (StaticGridLocation s in all)
                if (s.GetComponent<AttachStation>() != null && Physics.Raycast(s.transform.position + Vector3.up * 0.3f, Vector3.down, out hit, 1f, ground, QueryTriggerInteraction.Ignore)
                    && (hit.point.y > floors[0] - 1.3f || hit.collider.GetComponentInParent<Animator>() == null)) ys.Add(hit.point.y);
            ys.Sort();
            for (int i = ys.Count - 1; i >= 0; i--) if (ys[i] < floors[0] - 0.65f) floors.Insert(0, ys[i]);
        }

        // the layers a chef stands on or bumps into
        private static int Solid(int chefLayer)
        {
            int solid = 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(chefLayer, l)) solid |= 1 << l;
            return solid & ~(Bit("Players") | Bit("PlayersRespawn") | Bit("Ignore Raycast") | Bit("PlayerTriggerZone") | Bit("UI")
                     | Bit("Attachments") | Bit("HeldAttachments") | Bit("AttachedBackpack") | Bit("PushedObjectBounds"));
        }

        private void Masks(PlayerControls chef)
        {
            chefLayer = chef.gameObject.layer;
            floorMask = Solid(chefLayer);
            blockMask = floorMask & ~(Bit("Ground") | Bit("SlopedGround") | Bit("KillPlane"));
            CapsuleCollider cap = chef.GetComponent<CapsuleCollider>();
            if (cap == null) return;
            Vector3 s = chef.transform.lossyScale;
            radius = cap.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            height = Mathf.Max(cap.height * Mathf.Abs(s.y), 2f * radius);
        }

        private static int Bit(string layer)
        {
            int l = LayerMask.NameToLayer(layer);
            return l < 0 ? 0 : 1 << l;
        }

        // --- cells --------------------------------------------------------------------------------------------

        internal Vector3 Pos(int idx)
        {
            if (idx >= WH) return DeckPos(idx, true);
            float u = minTX + (idx % W - 1) / 3f, v = minTZ + (idx / W - 1) / 3f;
            Vector3 p = origin + u * ax + v * az + lane[idx];
            p.y = floorY[idx];
            return p;
        }

        /// <summary>The cell a point is in, or -1 off the grid.</summary>
        internal int Index(Vector3 p)
        {
            int on = decks != null ? OnDeck(p) : -1;   // a carrying floor first: the kitchen's cells under it are void or water
            if (on >= 0 && (Flags[on] & Deadly) == 0) return on;
            int w = WorldIndex(p);
            return w < 0 ? on : w;
        }

        private int WorldIndex(Vector3 p)
        {
            Vector3 d = p - origin;
            float u = Vector3.Dot(d, ax) / ax.sqrMagnitude, v = Vector3.Dot(d, az) / az.sqrMagnitude;
            int i = Mathf.RoundToInt((u - minTX) * 3f) + 1, j = Mathf.RoundToInt((v - minTZ) * 3f) + 1;
            return i < 0 || j < 0 || i >= W || j >= Hw ? -1 : j * W + i;
        }

        internal bool Open(int idx) { return idx >= 0 && idx < Cost.Length && Cost[idx] >= 0f; }

        // the floor a height is on: what sits on a counter, and the lower half of stairs, count to the floor below
        internal int LevelOf(float y)
        {
            int k = levels.Length - 1;
            while (k > 0 && y < levels[k] - 0.65f) k--;
            return k;
        }

        // a drop from one cell to the next: a floor's edge over the floor below
        private bool Drop(int from, int to) { return floorY[from] - floorY[to] > 0.65f; }

        /// <summary>Open cells on <paramref name="p"/>'s floor whose centre is within <paramref name="reach"/> of it (XZ).</summary>
        internal void Near(Vector3 p, float minReach, float reach, List<int> into, int layer = Anywhere, float then = 0f)
        {
            int c = layer == Anywhere ? Index(p) : IndexIn(p, layer);   // a station's spots on its own floor: a raft's move with it
            if (c < 0) return;
            int cx = c % W, cz = c / W, r = Mathf.CeilToInt(reach / Cell) + 1, lv = LevelOf(p.y);
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(H - 1, cz + r); z++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                {
                    int i = z * W + x;
                    if (!OpenAt(i, then) || (layer == Anywhere ? !Finds(i) : LayerOf(i) != layer)) continue;
                    Vector3 q = Pos(i);
                    float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                    if (d <= reach && d >= minReach && LevelOf(q.y) == lv) into.Add(i);   // a station 1.8 m up or down is out of reach
                }
        }

        /// <summary>As Near, from every floor that lies at <paramref name="p"/>'s height just now, past its edge too: from a raft nobody could put out a fire ashore.</summary>
        internal void Around(Vector3 p, float minReach, float reach, List<int> into)
        {
            s_round.Clear();
            for (int k = -1; decks != null && k < decks.Count; k++) Round(k, p, reach, s_round);
            foreach (int i in s_round)
            {
                Vector3 q = Pos(i);
                float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                if (OpenAt(i, 0f) && d >= minReach && d <= reach && Mathf.Abs(q.y - p.y) <= 0.6f) into.Add(i);
            }
        }

        /// <summary>Open cells on its floor beside a box, at most <paramref name="reach"/> from its side; none past its
        /// corners, where a chef would face the next station.</summary>
        internal void Beside(Bounds b, float reach, List<int> into, int layer = Anywhere, float then = 0f, int pose = -1)
        {
            int lv = LevelOf(b.min.y);
            s_round.Clear();
            for (int k = -1; k < (decks != null ? decks.Count : 0); k++)
                if (layer == Anywhere || layer == k) Round(k, b.center, new Vector2(b.extents.x, b.extents.z).magnitude + reach, s_round);
            foreach (int i in s_round)
            {
                if (pose >= 0 && decks[layer].Slide != null ? decks[layer].Slide.Parts[pose][i - decks[layer].Row0 * W] < 0 : !OpenAt(i, then)) continue;   // open once that floor lies there
                Vector3 q = Pos(i);
                if (LevelOf(q.y) != lv) continue;
                float dx = Mathf.Max(b.min.x - q.x, q.x - b.max.x), dz = Mathf.Max(b.min.z - q.z, q.z - b.max.z);
                if (dx > 0f && dz > 0f) continue;
                float d = Mathf.Max(dx, dz);
                if (d > 0.1f && d <= reach) into.Add(i);
            }
        }

        private static readonly List<int> s_round = new List<int>();

        // the cells of one floor (-1: the kitchen's own, else a piece's) up to so far from a point each way along its rows
        private void Round(int k, Vector3 p, float reach, List<int> into)
        {
            Deck d = k < 0 ? null : decks[k];
            Vector3 at = d == null ? p - origin : d.ToBuild.MultiplyPoint3x4(p) - d.O, u = d == null ? ax / 3f : d.CU, v = d == null ? az / 3f : d.CV;
            int i = Mathf.RoundToInt(Vector3.Dot(at, u) / u.sqrMagnitude - (d == null ? 3f * minTX - 1f : d.U0)), j = Mathf.RoundToInt(Vector3.Dot(at, v) / v.sqrMagnitude - (d == null ? 3f * minTZ - 1f : d.V0));
            int r = Mathf.CeilToInt(reach / Cell) + 1, row = d == null ? 0 : d.Row0;
            for (int z = Mathf.Max(0, j - r); z <= Mathf.Min((d == null ? Hw : d.Hd) - 1, j + r); z++)
                for (int x = Mathf.Max(0, i - r); x <= Mathf.Min((d == null ? W : d.Wd) - 1, i + r); x++) into.Add((row + z) * W + x);
        }

        // --- probing --------------------------------------------------------------------------------------------

        /// <summary>Reads every walkway's push again: some turn round or stop while a level plays.</summary>
        internal void Belts()
        {
            foreach (KeyValuePair<int, KeyValuePair<Travelator, Vector3>> b in belts)
            {
                Travelator t = b.Value.Key;
                Vector3 v = t != null ? t.CalculateVelocityAtPoint(b.Value.Value, null) : Vector3.zero;
                Drift[b.Key] = new Vector2(v.x, v.z) + WindAt(b.Key);
            }
            Moves();
        }

        /// <summary>Counts the cells probed again.</summary>
        internal int Looked { get; private set; }

        /// <summary>A floor's collider: ground that is no walkway, and no chef's or item's own.</summary>
        internal static bool Ground(Collider c)
        {
            if (s_ground == 0) s_ground = Bit("Ground") | Bit("SlopedGround");
            return !c.isTrigger && (s_ground & (1 << c.gameObject.layer)) != 0 && c.GetComponentInParent<Travelator>() == null;
        }

        private static int s_ground;

        /// <summary>A chef stands on it or bumps into it.</summary>
        internal bool Firm(Collider c) { return !c.isTrigger && (floorMask & (1 << c.gameObject.layer)) != 0; }

        /// <summary>Probes the next <paramref name="n"/> cells again (moving floors, doors, tides).</summary>
        internal void Roll(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int i = cursor;
                cursor = (cursor + 1) % Flags.Length;
                Looked++;
                if (Open(i) && Lilies.Down(i, 0f)) continue;   // a lily pad under water comes back: a wait (Fill), no hole
                Look(i);
            }
        }

        private readonly HashSet<int> lost = new HashSet<int>();
        private float lostTill;

        /// <summary>The floor here is about to go. It isn't looked at again till it has gone: it still lies there for a moment.</summary>
        internal void Lose(int c) { if (Time.time > lostTill) lost.Clear(); lostTill = Time.time + 2.5f; lost.Add(c); Flags[c] = Deadly; Price(c); }

        private void Look(int i)
        {
            if (Time.time < lostTill && lost.Contains(i)) return;
            byte before = Flags[i];
            float was = floorY[i];   // Price reads heights too (ledges): stairs that rise or sink change them, not the flags
            Probe(i);
            if (Flags[i] == before && floorY[i] == was) return;
            int x = i % W, z = i / W;
            for (int dz = -2; dz <= 2; dz++)   // as far as Price looks (a fast walkway's edge)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx >= 0 && nz >= 0 && nx < W && nz < H) Price(nz * W + nx);
                }
        }

        private void Probe(int idx)
        {
            probing = LayerOf(idx);
            lane[idx] = Vector3.zero;
            if (probing < -1) { Flags[idx] = 0; return; }   // between the carrying floors' rows
            Vector3 at = PosAt(idx);
            byte f = 0;
            RaycastHit hit = default(RaycastHit);
            Drift[idx] = WindAt(idx);
            belts.Remove(idx);
            Cracks.Remove(idx);
            float[] levels = probing < 0 ? this.levels : decks[probing].Levels;
            float lift = probing < 0 ? 0f : decks[probing].Lift;
            // from the top floor down: a surface well below a floor is the next floor's (or a drop, under the lowest)
            int k = levels.Length - 1;
            bool any = false;
            for (; k >= 0; k--)
            {
                // each floor's look starts where the one above stops looking: no height between them goes unseen (stairs)
                float top = k + 1 < levels.Length ? Mathf.Max(levels[k] + 1f, levels[k + 1] - 0.6f) : levels[k] + (probing < 0 ? 1f : 1.35f);   // a stage on a carrying floor is solid down to it: from inside it the ray sees the floor below
                any = Floor(new Vector3(at.x, top, at.z), top - levels[k] + 1.5f, floorMask, out hit);
                // the top of something tall standing on the floor below (a counter's chef-blocking box, a wall) is not this floor
                RaycastHit under;
                if (any && k > 0 && (blockMask & (1 << hit.collider.gameObject.layer)) != 0 && hit.collider.bounds.min.y < levels[k] - 0.65f
                    && !Floor(hit.point, hit.point.y - levels[k] + 0.65f, floorMask & ~blockMask, out under)) continue;
                if (any && (hit.point.y >= levels[k] - 0.65f || k == 0)) break;
            }
            if (k < 0) k = 0;
            for (int o = levels.Length - 1; o > k; o--) if (Crack(idx, at, levels[o], ref hit)) { k = o; any = true; }   // over a lower floor, or over the wall that holds the upper one: the top of stairs and the floor they lead to
            if (any && Piece != null) MarkPiece(idx, hit.collider);
            float level = levels[k];
            floorY[idx] = level - lift;
            // ground up to 1.3 m above the top floor (a deck, an oven's platform up steps) is that floor, as Build merges chefs that close
            RaycastHit up = default(RaycastHit);
            bool raised = k == levels.Length - 1 && (!any || hit.point.y > level + 0.65f)
                && Physics.Raycast(new Vector3(at.x, level + 1.8f, at.z), Vector3.down, out up, 1.15f, floorMask, QueryTriggerInteraction.Ignore)
                && (blockMask & (1 << up.collider.gameObject.layer)) == 0 && up.point.y < level + 1.3f && Layer(up.collider) == probing;
            if (raised) { hit = up; any = true; }
            if (!any || hit.collider.GetComponent<RespawnCollider>() != null || hit.point.y < level - 0.65f)
            {
                for (; k >= 0 && !Crack(idx, at, levels[k], ref hit); k--) { }   // of any floor: nothing under it tells which
                if (k < 0) { Flags[idx] = Deadly; return; }
                level = levels[k];
            }
            // above the floor: a counter, or ground climbing to the next floor up (stairs, a ramp)
            bool climb = raised || (k + 1 < levels.Length && hit.point.y < levels[k + 1] + 0.65f && (blockMask & (1 << hit.collider.gameObject.layer)) == 0);
            if (hit.normal.y < 0.53f || (hit.point.y > level + 0.65f && !climb)) { Flags[idx] = 0; return; }
            floorY[idx] = hit.point.y - lift;
            Vector3 foot = hit.point;
            if (Blocked(foot, radius * 0.9f) && !Squeeze(idx, ref foot)) { Flags[idx] = 0; return; }
            f = Walk;
            if (hit.collider.gameObject.layer == LayerMask.NameToLayer("SlopedGround"))
            {
                f |= Ramp;
                slope[idx] = new Vector2(-hit.normal.x, -hit.normal.z) / hit.normal.y;
                ramps = true;
            }
            PlayerPhysicsSurface sheet = hit.collider.GetComponent<PlayerPhysicsSurface>();
            if (sheet != null && sheet.Properties != null && sheet.Properties.Slippiness >= 0.5f) f |= Ice;   // as Bot.Icy
            int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * 0.3f, foot + Vector3.up * 1.2f, 0.25f, Hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                GameObject go = Hits[i].gameObject;
                RespawnCollider rc = go.GetComponent<RespawnCollider>();
                if (rc != null && rc.enabled && (rc.m_respawnFilter.value & (1 << chefLayer)) != 0 && !Going(rc) && (probing < 0 || !decks[probing].Shuttles)) f |= Deadly;   // a lift comes up again (Dives)
                if (go.GetComponent<SlipCollider>() != null) f |= Slip;
                if (go.GetComponent<FireHazard>() != null) f |= Fire;
                if (go.GetComponent<Teleportal>() != null) f |= Portal;
            }
            if (InMouth(foot)) f |= Portal;
            Travelator belt = hit.collider.GetComponentInParent<Travelator>();
            if (belt != null && belt.enabled)
            {
                f |= Belt;
                Vector3 v = belt.CalculateVelocityAtPoint(hit.point, null);
                Drift[idx] = new Vector2(v.x, v.z) + WindAt(idx);
                belts[idx] = new KeyValuePair<Travelator, Vector3>(belt, hit.point);
            }
            Flags[idx] = f;
            if (Piece != null && Piece[idx] >= 0 && (f & (Deadly | Portal)) == 0) Raised(idx);
        }

        // something solid where a chef of that girth would stand
        private bool Blocked(Vector3 foot, float girth)
        {
            for (int pass = 0; pass < 2; pass++)
            {   // then walls on the ground's own layers, which the ray down starts inside of and misses; from the chest up: lower is a step or a slope
                float low = radius + (pass == 0 ? 0.1f : 0.65f);
                int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * low, foot + Vector3.up * Mathf.Max(height - radius, low),
                    girth, Hits, pass == 0 ? blockMask : floorMask & ~blockMask & ~Bit("KillPlane"), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (Layer(Hits[i]) != probing) continue;                           // another floor's (a raft passing the kitchen's edge)
                    Rigidbody rb = Hits[i].attachedRigidbody;
                    if (rb != null && !rb.isKinematic && rb.GetComponent<PushableObject>() == null) continue;   // loose items; the big pot stands in the way
                    if (Hits[i].GetComponentInParent<PlayerControls>() != null) continue; // chefs and what they hold
                    return true;
                }
            }
            return false;
        }

        // too near a wall at its middle, and the next cell too near the wall across: a lane the grid's rows straddle, yet a chef fits between (mine carts that
        // stand by a wall). There he walks 0.15 m off the middle. shortcut: that one distance, so a lane under 0.95 m wide may be missed; try more when a kitchen has one
        private bool Squeeze(int idx, ref Vector3 foot)
        {
            if (idx >= WH || Blocked(foot, radius - 0.15f)) return false;   // so near that 0.15 m don't clear it
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = (i < 2 ? ax : az).normalized * (i % 2 == 0 ? 1f : -1f), to = foot + way * 0.15f;
                RaycastHit under;
                if (!Blocked(foot + way * Cell, radius * 0.9f) || Blocked(to, radius)   // in the open the next cell does
                    || !Lip(to + Vector3.up * 0.6f, floorMask & ~blockMask & ~Bit("KillPlane"), out under) || Mathf.Abs(under.point.y - foot.y) > 0.1f) continue;
                lane[idx] = to - foot;
                foot = to;
                return true;
            }
            return false;
        }

        /// <summary>Cells over a crack between two slabs: a chef's feet span it, food falls in.</summary>
        internal readonly HashSet<int> Cracks = new HashSet<int>();

        // no floor under a cell's middle, but to both sides of it: at one height 0.6 m apart, or 0.4 m apart up a small step (on to a lily pad). The rays
        // keep off the 0.1 m steps floors are built in: one that lands on a slab's very edge hits it or not by rounding. Between the kitchen's edge
        // and a raft that lies there, or between two rafts, it is the kitchen's cell
        private bool Crack(int idx, Vector3 at, float level, ref RaycastHit hit)
        {
            int ground = floorMask & ~blockMask & ~Bit("KillPlane");
            at.y = level;
            if (!Physics.CheckSphere(at, 0.6f, ground, QueryTriggerInteraction.Ignore)) return false;   // open void
            Vector3 top = at + Vector3.up * 0.6f;
            RaycastHit one, two;
            if (Lip(top, ground, out one) && Layer(one.collider) != probing) return false;   // a raft over it
            for (int i = 0; i < 4; i++)
                for (float a = 0.05f, wide = i < 2 ? 0.6f : 0.4f; a < wide; a += 0.1f)
                {
                    Vector3 way = (i % 2 == 0 ? ax : az).normalized;
                    if (!Lip(top + way * a, ground, out one) || !Lip(top - way * (wide - a), ground, out two) || Mathf.Abs(one.point.y - two.point.y) > (i < 2 ? 0.1f : 0.25f)
                        || (Layer(one.collider) != probing && Layer(two.collider) == Layer(one.collider))
                        || one.collider.GetComponent<RespawnCollider>() != null || two.collider.GetComponent<RespawnCollider>() != null) continue;
                    if (Piece != null) { MarkPiece(idx, one.collider); MarkPiece(idx, two.collider); }   // it goes when either side goes
                    hit = one;
                    hit.point = new Vector3(at.x, one.point.y, at.z);   // walls are looked for at the cell's own middle
                    Cracks.Add(idx);
                    return true;
                }
            return false;
        }

        // the ground beside a crack: a raft's own cells see only the raft, the kitchen's also a raft that lies beside it
        private bool Lip(Vector3 from, int ground, out RaycastHit hit)
        {
            return probing < 0 ? Physics.Raycast(from, Vector3.down, out hit, 1.2f, ground, QueryTriggerInteraction.Ignore) : Floor(from, 1.2f, ground, out hit);
        }

        private Vector3 PosAt(int idx)
        {
            if (idx >= WH) return DeckPos(idx, false);
            float u = minTX + (idx % W - 1) / 3f, v = minTZ + (idx / W - 1) / 3f;
            return origin + u * ax + v * az;
        }

        // Price of entering a cell: blocked, deadly and portal cells can't be entered; edges of drops cost more.
        private void Price(int idx)
        {
            byte f = Flags[idx];
            if ((f & Walk) == 0 || (f & (Deadly | Portal)) != 0 || Covered(idx) || Shaded(idx)) { Cost[idx] = -1f; return; }
            float c = 1f;
            if ((f & Slip) != 0) c += 6f;
            if ((f & Fire) != 0) c += 20f;
            if ((f & Belt) != 0 || Drift[idx] != Vector2.zero) c += 0.3f;   // the push sideways; along or against it is priced per step
            if (Tight(idx)) c += 3f;
            int x = idx % W, z = idx / W;
            bool fast = Drift[idx].sqrMagnitude > 9f;
            int r = fast ? 2 : 1;   // a fast walkway or wind pushes a chef that close to an edge over it
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                    int nb = nz * W + nx;
                    if ((Flags[nb] & Deadly) != 0 || ((Flags[nb] & Walk) != 0 && Drop(idx, nb))) { c += fast ? 8f : Brink(idx) ? 11f : 3f; dz = r + 1; break; }
                }
            Cost[idx] = c;
        }

        // both cells beside a slanting step are taken, yet a chef fits between (a round podium by a stove)
        private bool Fits(int a, int b, int c, int d)
        {
            if ((Flags[c] != 0 && lane[c] == Vector3.zero) || (Flags[d] != 0 && lane[d] == Vector3.zero) || LayerOf(a) != LayerOf(b)) return false;   // 0: something solid (in a lane's cells too); a void is Deadly
            Vector3 m = 0.5f * (Pos(a) + Pos(b));
            return !Physics.CheckCapsule(m + Vector3.up * (radius + 0.1f), m + Vector3.up * Mathf.Max(height - radius, radius + 0.1f), radius, blockMask, QueryTriggerInteraction.Ignore);
        }

        // its own floor ends within 0.15 m of its middle: a place to stand, no way to walk along
        private bool Brink(int idx)
        {
            int was = probing;
            probing = LayerOf(idx);
            Vector3 top = PosAt(idx);
            top.y = floorY[idx] + 0.6f;
            RaycastHit hit;
            bool ends = false;
            for (int i = 0; i < 4 && !ends; i++) ends = !Lip(top + (i < 2 ? ax : az).normalized * (i % 2 == 0 ? 0.15f : -0.15f), floorMask & ~blockMask & ~Bit("KillPlane"), out hit);
            probing = was;
            return ends;
        }

        // a chef walks from one cell to the next: no ledge between them (steep stairs rise ~0.5 a cell), nor out of a lane up on what narrows it (a cart's bed, 0.4 m)
        private bool Step(int a, int b)
        {
            return Mathf.Abs(floorY[a] - floorY[b]) <= (((Flags[a] | Flags[b]) & Ramp) != 0 ? 0.6f : lane[a] != Vector3.zero || lane[b] != Vector3.zero ? 0.2f : 0.45f) && !(sheer.Count > 0 && floorY[b] - floorY[a] > Foot && sheer.Contains((long)a * Cost.Length + b));
        }

        // up from a cell to the next where a bot got stuck and the floor rises by more than a chef gets over, all at once: a mine cart's bed, the side of stairs. The heights alone don't tell that
        // from stairs, two steps a cell
        private readonly HashSet<long> sheer = new HashSet<long>();
        private const float Foot = 0.25f;   // over steps of 0.2 m chefs run, at 0.28 m they stay where they are

        // the floor between two cells goes up by that much at once
        private bool Sheer(Vector3 a, Vector3 b)
        {
            RaycastHit hit;
            float y = a.y;
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y = b.y + 0.3f;
                if (!Floor(p, p.y - a.y + 0.3f, floorMask, out hit)) continue;
                if (hit.point.y - y > Foot) return true;
                y = hit.point.y;
            }
            return false;
        }

        /// <summary>From a cell to the next over the side of a ramp, by a chef's width: the floor rises or falls more there than the ramp climbs
        /// that way, and a chef can't get up. A price, no wall: a route goes round by the ramp's foot where there is one.</summary>
        private bool OverSide(int a, int b)
        {
            if (!ramps || a == b) return false;
            int dx = b % W - a % W, dz = b / W - a / W;
            if (dx != 0 && dz != 0) return Ledge(a, a + dx) || Ledge(a + dx, b) || Ledge(a, a + dz * W) || Ledge(a + dz * W, b);   // round either corner
            int beside = dx != 0 ? W : 1;
            return Ledge(a, b) || Ledge(a + beside, b + beside) || Ledge(a - beside, b - beside);
        }

        // straight on over level floor past a ramp's corner: he brushes it and gets by. Where counters leave one lane along the foot there is no other way up, and at
        // the price of a climb over the side every route led over the side, the shorter way
        private bool AtFoot(int a, int b) { return ((Flags[a] | Flags[b]) & Ramp) == 0 && (a % W == b % W || a / W == b / W); }

        private bool Ledge(int a, int b)
        {
            if (!Open(a) || !Open(b) || ((Flags[a] | Flags[b]) & Ramp) == 0) return false;
            float rise = Mathf.Abs(floorY[a] - floorY[b]);
            Vector3 way = Pos(b) - Pos(a);
            return rise > 0.2f && Mathf.Max(Climb(a, way), Climb(b, way)) < 0.5f * rise;
        }

        private float Climb(int i, Vector3 way)
        {
            if ((Flags[i] & Ramp) == 0) return 0f;
            return slope[i] == Vector2.zero ? float.MaxValue : Mathf.Abs(slope[i].x * way.x + slope[i].y * way.z);   // level steps: nothing to tell a side by
        }

        /// <summary>A straight walk from a to b crosses only open cells where no bot just got stuck, and no ledge. <paramref name="wide"/>: a
        /// chef's width of open cells on both sides too (a dash can't stop or turn).</summary>
        internal bool Clear(Vector3 a, Vector3 b, bool wide = false)
        {
            Vector3 d = b - a;
            d.y = 0f;
            float len = d.magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / (Cell * 0.5f)));
            int was = -1;
            for (int s = 0; s <= steps; s++)
            {
                Vector3 p = a + d * (s / (float)steps);
                int i = Index(p);
                if (!Open(i) || (was >= 0 && (!Step(was, i) || OverSide(was, i) || (i != was && WasStuck(i))))) return false;
                was = i;
                // keep the line inside open cells, off their edges: an open cell already holds the chef's whole width
                // (its probe is the chef's capsule), so sides at that width again fail down every one-tile aisle
                Vector3 side = new Vector3(-d.z, 0f, d.x);
                if (len > 1e-3f) side *= (wide ? radius * 0.8f : Cell * 0.45f) / len;
                int l = Index(p + side), r = Index(p - side);
                if (!Open(l) || !Open(r) || Drop(i, l) || Drop(i, r)) return false;
            }
            return true;
        }

        // --- routes ---------------------------------------------------------------------------------------------

        internal sealed class Field
        {
            internal readonly float[] Dist;
            internal readonly float[] Time;   // walking time along Dist's route, in plain steps (a cell at 6 m/s): its detour prices left out
            internal readonly float[] Wait;   // what of Time a chef only stands: at a door, an edge, a lily pad. No dash shortens that
            internal readonly int[] Parent;
            internal readonly float[] Extra;
            internal readonly List<int> Stamped = new List<int>();
            internal int Start = -1;
            internal int Ride = -1;   // the timed piece a chef is stranded on (no floor off it): its own moves don't bar it
            private readonly int[] heap;
            private readonly float[] key;
            private int count;

            internal Field(int n)
            {
                Dist = new float[n];
                Time = new float[n];
                Wait = new float[n];
                Parent = new int[n];
                Extra = new float[n];
                heap = new int[n * 8 + 8];
                key = new float[heap.Length];
                for (int i = 0; i < n; i++) { Dist[i] = Time[i] = float.MaxValue; Parent[i] = -1; }   // till the first search no way leads anywhere: parents that are all 0 are a loop
            }

            internal void Push(int cell, float k)
            {
                if (count >= heap.Length) return;
                int i = count++;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (key[p] <= k) break;
                    heap[i] = heap[p]; key[i] = key[p]; i = p;
                }
                heap[i] = cell; key[i] = k;
            }

            internal int Pop(out float k)
            {
                int top = heap[0];
                k = key[0];
                int lastCell = heap[--count];
                float lastKey = key[count];
                int i = 0;
                while (true)
                {
                    int c = 2 * i + 1;
                    if (c >= count) break;
                    if (c + 1 < count && key[c + 1] < key[c]) c++;
                    if (key[c] >= lastKey) break;
                    heap[i] = heap[c]; key[i] = key[c]; i = c;
                }
                heap[i] = lastCell; key[i] = lastKey;
                return top;
            }

            internal bool Empty { get { return count == 0; } }
            internal void Clear() { count = 0; }
        }

        internal Field NewField() { return new Field(W * H); }

        /// <summary>Adds a soft price around a point (other chefs): never walls anyone in.</summary>
        internal void Stamp(Field f, Vector3 at, float reach, float price)
        {
            int c = Index(at);
            if (c < 0) return;
            int cx = c % W, cz = c / W, r = Mathf.CeilToInt(reach / Cell);
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(H - 1, cz + r); z++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) * Cell;
                    if (d >= reach) continue;
                    int i = z * W + x;
                    if (f.Extra[i] == 0f) f.Stamped.Add(i);
                    f.Extra[i] += price * (1f - d / reach);
                }
        }

        internal void ClearStamps(Field f)
        {
            for (int i = 0; i < f.Stamped.Count; i++) f.Extra[f.Stamped[i]] = 0f;
            f.Stamped.Clear();
        }

        // cell -> when a bot got stuck there; shortcut: entries are never dropped (at most one a cell), prune if a level ever marks thousands
        private readonly Dictionary<int, float> stuck = new Dictionary<int, float>();
        private const float StuckFade = 8f;

        /// <summary>Something the grid doesn't know about blocked a bot here: every bot's route avoids it a while, less and less. What is no step up for a chef, round here, no route takes again.</summary>
        internal void Stuck(int cell)
        {
            stuck[cell] = UnityEngine.Time.time;
            int was = probing;
            probing = LayerOf(cell);
            s_round.Clear();
            Near(Pos(cell), 0f, 2f, s_round, probing);
            foreach (int a in s_round)
                for (int d = 0; d < 8; d++)
                {
                    int b = a + DX[d] + DZ[d] * W;
                    if (Open(b) && floorY[b] - floorY[a] > Foot && Step(a, b) && Sheer(Pos(a), Pos(b))) sheer.Add((long)a * Cost.Length + b);
                }
            probing = was;
        }

        private bool WasStuck(int cell)
        {
            float at;
            return stuck.TryGetValue(cell, out at) && UnityEngine.Time.time - at < StuckFade;
        }

        internal void StampStuck(Field f)
        {
            float now = UnityEngine.Time.time;
            foreach (KeyValuePair<int, float> c in stuck)
            {
                float left = 1f - (now - c.Value) / StuckFade;
                if (left <= 0f) continue;
                if (f.Extra[c.Key] == 0f) f.Stamped.Add(c.Key);
                f.Extra[c.Key] += 60f * left;
            }
        }

        private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        /// <summary>Walking cost from <paramref name="from"/> to every cell (no corner cutting, max step height).
        /// A start inside a blocked cell (brushing a counter) still spreads out. Or from a station's <paramref name="stand"/> cells.</summary>
        internal void Fill(Field f, Vector3 from, List<int> stand = null)
        {
            int start = stand == null ? Index(from) : stand.Count > 0 ? stand[0] : -1;
            // a chef pressed into a counter's edge, or at a floor's edge (by height, not level: on stairs the two straddle a level's line)
            if (stand == null && (!Open(start) || Mathf.Abs(High(start) - from.y) > 0.65f)) start = NearestOpen(from);
            for (int i = 0; i < f.Dist.Length; i++) { f.Dist[i] = float.MaxValue; f.Time[i] = float.MaxValue; f.Parent[i] = -1; }
            f.Start = start;
            if (start < 0) return;
            f.Clear();
            bool pads = stand == null && Lilies.Any;   // the ways between stations (Measure) are kept: without the wait of a moment
            float stay = Comes(start, 0f, 0.6f) ? 0f : 0.6f;
            f.Dist[start] = 0f;
            f.Time[start] = f.Wait[start] = 0f;
            f.Push(start, 0f);
            int below = stand == null ? Flush(start) : -1;   // else every route off a turntable laid in the floor goes round by its rim first
            if (below >= 0) { f.Dist[below] = f.Time[below] = f.Wait[below] = 0f; f.Push(below, 0f); }
            for (int i = 1; stand != null && i < stand.Count; i++) { f.Dist[stand[i]] = f.Time[stand[i]] = f.Wait[stand[i]] = 0f; f.Push(stand[i], 0f); }
            while (!f.Empty)
            {
                float k;
                int cur = f.Pop(out k);
                if (k > f.Dist[cur]) continue;
                int x0 = cur % W, z0 = cur / W;
                for (int d = 0; d < 8; d++)
                {
                    int nx = x0 + DX[d], nz = z0 + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                    int n = nz * W + nx;
                    float step = d < 4 ? 1f : 1.4142f, nd = k + step * (Mathf.Abs(Cost[n]) * Along(n, d) + f.Extra[n]);
                    if (nd >= f.Dist[n]) continue;   // first, for speed: nine of ten neighbours already have a way as good
                    float gate = 0f;   // seconds until a counter leaves this cell, or a floor rises there
                    int up = stand == null ? Rising(n) : -1;
                    if (up >= 0) gate = clocks[up].From - Time.time;
                    else if (Cost[n] < 0f) { if (stand != null || !Opens(n)) continue; gate = opens[n] - Time.time; }
                    if (Piece != null && Late(n, f, f.Time[cur] + 1.5f)) continue;   // a floor that moves before the chef is across
                    float at = (f.Time[cur] + 1.5f) * Cell / 6f;
                    if (stand == null && taken.Count > 0 && (Comes(n, Mathf.Max(at, gate), stay) || (Closet(n) && !Closet(cur) && Comes(cur, at, 4f)))) continue;
                    if (d >= 4 && (Cost[z0 * W + nx] < 0f || Cost[nz * W + x0] < 0f || Drop(cur, z0 * W + nx) || Drop(cur, nz * W + x0)) && !Fits(cur, n, z0 * W + nx, nz * W + x0)) continue;
                    if (!Step(cur, n) && (stand != null || (gate == 0f && !Rises(cur)) || Mathf.Abs(Level(cur) - Level(n)) > 0.45f)) continue;
                    if (OverSide(cur, n) && (nd += AtFoot(cur, n) ? 3f : 30f) >= f.Dist[n]) continue;
                    float t = f.Time[cur] + step * Pace(n, d), idle = f.Wait[cur];
                    if (gate * 6f / Cell > t)
                    {
                        idle += gate * 6f / Cell - t;
                        nd += gate * 6f / Cell - t;
                        t = gate * 6f / Cell;
                        if (nd >= f.Dist[n]) continue;
                    }
                    if (pads)
                    {
                        float wait = Lilies.Wait(n, t * Cell / 6f) * 6f / Cell;
                        t += wait;
                        idle += wait;
                        nd += wait;
                        if (nd >= f.Dist[n]) continue;
                    }
                    f.Dist[n] = nd; f.Time[n] = t; f.Wait[n] = idle; f.Parent[n] = cur; f.Push(n, nd);
                }
                if (jumpAt != null && jumpAt[cur] != null) Ride(f, cur, k);
                if (linkHead != null && linkHead[cur] >= 0) Hop(f, cur, k);   // on to or off a carrying floor where the two meet
            }
        }

        // --- from station to station ---------------------------------------------------------------------------

        private readonly Dictionary<Station, float[]> ways = new Dictionary<Station, float[]>();   // from a station asked about to every cell, as Field.Time
        private readonly Queue<Station> wayTurn = new Queue<Station>();
        private Field wayField;

        /// <summary>Metres to walk from one station to another, or float.MaxValue: no way there. The way back is taken to be as long as
        /// the way there; with walkways it isn't, and <paramref name="there"/> measures from a.</summary>
        internal float Between(Station a, Station b, bool there = false)
        {
            float[] way;
            if (there && (belts.Count > 0 || decks != null) && !ways.ContainsKey(a)) { wayTurn.Enqueue(a); Measure(a); }   // down from a higher floor there may be no way back
            if (ways.TryGetValue(a, out way)) a = b;
            else if (!ways.TryGetValue(b, out way)) { wayTurn.Enqueue(b); way = Measure(b); }
            float best = float.MaxValue;
            for (int i = 0; i < a.Stand.Count; i++) best = Mathf.Min(best, way[a.Stand[i]]);
            return best < float.MaxValue ? best * Cell : best;
        }

        private float[] Measure(Station s)
        {
            if (wayField == null) wayField = NewField();
            Fill(wayField, s.Pos, s.Stand);
            float[] way;
            if (!ways.TryGetValue(s, out way)) ways[s] = way = new float[Cost.Length];
            wayField.Time.CopyTo(way, 0);
            for (int i = 0; decks != null && i < way.Length; i++) if (way[i] < float.MaxValue) way[i] -= wayField.Wait[i];   // the waits for floors to meet are those of this moment: Onward tells them anew
            return way;
        }

        /// <summary>One station's ways measured again, each think the next one's: doors, tides and moving counters change them.</summary>
        internal void Remeasure()
        {
            if (wayTurn.Count == 0) return;
            Station s = wayTurn.Dequeue();
            if (s.Go == null) { ways.Remove(s); return; }
            Measure(s);
            wayTurn.Enqueue(s);
        }

        /// <summary>Plain floor on the route's next <paramref name="n"/> cells and 1.2 m around them: no drop, slope, ice, push or lily pad under water there.</summary>
        internal bool Calm(List<int> path, int from, int n)
        {
            for (int i = from; i < Mathf.Min(path.Count, from + n); i++)
            {
                int c = path[i], x = c % W, z = c / W;
                if (Cost[c] != 1f || (Flags[c] & Ramp) != 0 || c >= WH || OnPiece(c)) return false;
                for (int nz = z - 3; nz <= z + 3; nz++)
                    for (int nx = x - 3; nx <= x + 3; nx++)
                        if (nx < 0 || nz < 0 || nx >= W || nz >= Hw || (Flags[nz * W + nx] & ~Walk) != 0
                            || ((Flags[nz * W + nx] & Walk) != 0 && Drop(c, nz * W + nx)) || Lilies.Down(nz * W + nx, 0f)) return false;
            }
            return true;
        }

        // a step's real walking time in plain steps: Along without its prices (Walk runs with a fast walkway where the route
        // goes straight on along it; the ride on a stretch's last 2 m is left out)
        private float Pace(int n, int d)
        {
            Vector2 v = Drift[n];
            if (v.x == 0f && v.y == 0f) return 1f;
            float b = Vector2.Dot(v, stepDir[d]);
            return 6f / Mathf.Max(1f, b + Mathf.Sqrt(Mathf.Max(0f, b * b - v.sqrMagnitude + 36f)));
        }

        // a walkway carries a chef along (chefs run at about 6 m/s): quicker with it, slower against it
        private float Along(int n, int d)
        {
            Vector2 v = Drift[n];
            if (v.x == 0f && v.y == 0f) return 1f;
            float b = Vector2.Dot(v, stepDir[d]);
            float speed = b + Mathf.Sqrt(Mathf.Max(0f, b * b - v.sqrMagnitude + 36f));   // what 6 m/s makes that way on it
            if (speed < 1f) return 30f;
            // a fast one at the time it really takes (its edges are priced in Price): a kitchen joined only by
            // walkways that turn round (mine 4-3) needs the right choice between against one and round the loop with them
            return 6f / (v.sqrMagnitude > 9f ? speed : Mathf.Max(1.5f, speed));
        }

        /// <summary>The walkway push where a chef stands (zero off walkways).</summary>
        internal Vector3 DriftAt(Vector3 p)
        {
            int i = Index(p);
            return i < 0 ? Vector3.zero : new Vector3(Drift[i].x, 0f, Drift[i].y);
        }

        internal int NearestOpen(Vector3 p, System.Predicate<int> of = null)
        {
            int best = Around(Index(p), p, of);
            for (int k = 0; decks != null && k < decks.Count; k++)   // off a carrying floor's edge lies the kitchen's void: that floor's cells are in rows of their own
            {
                int c = CellOn(k, p), i = c < 0 ? -1 : Around(c, p, of);
                if (i >= 0 && (best < 0 || (PosAt(i) - p).sqrMagnitude < (PosAt(best) - p).sqrMagnitude)) best = i;
            }
            return best;
        }

        private int Around(int c, Vector3 p, System.Predicate<int> of)
        {
            int cx, cz;
            if (c < 0)
            {
                Vector3 d = p - origin;
                cx = Mathf.Clamp(Mathf.RoundToInt((Vector3.Dot(d, ax) / ax.sqrMagnitude - minTX) * 3f) + 1, 0, W - 1);
                cz = Mathf.Clamp(Mathf.RoundToInt((Vector3.Dot(d, az) / az.sqrMagnitude - minTZ) * 3f) + 1, 0, Hw - 1);
            }
            else { cx = c % W; cz = c / W; }
            for (int pass = 0; pass < 2; pass++)   // a cell at the chef's own height (not the floor under a ledge), else any
                for (int r = 0; r <= 4; r++)
                {
                    int best = -1;
                    float bestD = float.MaxValue;
                    for (int z = cz - r; z <= cz + r; z++)
                        for (int x = cx - r; x <= cx + r; x++)
                        {
                            if (x < 0 || z < 0 || x >= W || z >= H) continue;
                            int i = z * W + x;
                            if (!Open(i) || (pass == 0 && Mathf.Abs(High(i) - p.y) > ((Flags[i] & Ramp) != 0 ? 0.65f : 0.45f)) || (of != null && !of(i))) continue;
                            float d = (PosAt(i) - p).sqrMagnitude;
                            if (d < bestD) { bestD = d; best = i; }
                        }
                    if (best >= 0) return best;
                }
            return -1;
        }

        /// <summary>The cells from the field's start to <paramref name="goal"/>, start excluded.</summary>
        internal void Path(Field f, int goal, List<int> into)
        {
            into.Clear();
            if (goal < 0 || f.Start < 0 || f.Dist[goal] == float.MaxValue) return;   // a field never filled: its Parent is all 0, a loop
            for (int c = goal; c != -1 && c != f.Start; c = f.Parent[c]) into.Add(c);
            into.Reverse();
        }
    }
}
