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
        private readonly Vector2[] slope;   // how much a ramp rises there per metre along world x and z
        private bool ramps;
        private readonly Vector3 origin, ax, az;
        private readonly int minTX, minTZ;
        private readonly float[] levels;   // floor heights the chefs start on, lowest first
        private int cursor;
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
            WH = W * Hw;
            Masks(chef);
            H = Hw + FindDecks(chef);   // the floors that carry chefs get their own rows below the kitchen's
            Flags = new byte[W * H];
            Cost = new float[W * H];
            floorY = new float[W * H];
            slope = new Vector2[W * H];
            Drift = new Vector2[W * H];
            for (int d = 0; d < 8; d++)
            {
                Vector3 w = ax * DX[d] + az * DZ[d];
                stepDir[d] = new Vector2(w.x, w.z).normalized;
            }
            Clocks();   // before the probes: they mark the floors the game's timed animations move
            for (int i = 0; i < Flags.Length; i++) Probe(i);
            Rims();     // after them: where each carrying floor ends
            Winds();    // after them: a wind reaches a chef by the floor's height
            for (int i = 0; i < Flags.Length; i++) Price(i);
        }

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
            var starts = new List<Vector3>();
            foreach (PlayerControls c in Object.FindObjectsOfType<PlayerControls>()) if (!c.m_bRespawning) starts.Add(c.transform.position);
            if (starts.Count == 0) starts.Add(anyChef.transform.position);
            Vector3 mid = Vector3.zero;
            foreach (Vector3 p in starts) mid += p / starts.Count;
            GridIndex at = best.GetUnclampedGridLocationFromPos(mid);
            const int Margin = 3, Limit = 40;   // tiles, from the chefs: a kitchen may lie far from its grid's middle, and a stray station farther yet
            minX = Mathf.Max(minX - Margin, at.X - Limit); maxX = Mathf.Min(maxX + Margin, at.X + Limit);
            minZ = Mathf.Max(minZ - Margin, at.Z - Limit); maxZ = Mathf.Min(maxZ + Margin, at.Z + Limit);
            // shortcut: a floor no chef starts on and no portal leads to is missed (its cells read as drops or walls); from station grids' heights if such a kitchen shows up
            List<float> ys = starts.ConvertAll(p => p.y);
            Landings(ys);
            ys.Sort();
            var floors = new List<float>();
            foreach (float y in ys) if (floors.Count == 0 || y - floors[floors.Count - 1] > 1.2f) floors.Add(y);   // closer is one floor (a step, a platform)
            return new Nav(best, minX, minZ, maxX, maxZ, floors.ToArray(), anyChef);
        }

        private void Masks(PlayerControls chef)
        {
            chefLayer = chef.gameObject.layer;
            int solid = 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(chefLayer, l)) solid |= 1 << l;
            solid &= ~(Bit("Players") | Bit("PlayersRespawn") | Bit("Ignore Raycast") | Bit("PlayerTriggerZone") | Bit("UI")
                     | Bit("Attachments") | Bit("HeldAttachments") | Bit("AttachedBackpack") | Bit("PushedObjectBounds"));
            floorMask = solid;
            blockMask = solid & ~(Bit("Ground") | Bit("SlopedGround") | Bit("KillPlane"));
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
            Vector3 p = origin + u * ax + v * az;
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
        internal void Near(Vector3 p, float minReach, float reach, List<int> into, int layer = Anywhere)
        {
            int c = layer == Anywhere ? Index(p) : IndexIn(p, layer);   // a station's spots on its own floor: a raft's move with it
            if (c < 0) return;
            int cx = c % W, cz = c / W, r = Mathf.CeilToInt(reach / Cell) + 1, lv = LevelOf(p.y);
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(H - 1, cz + r); z++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(W - 1, cx + r); x++)
                {
                    int i = z * W + x;
                    if (!Open(i) || (layer != Anywhere && LayerOf(i) != layer)) continue;
                    Vector3 q = Pos(i);
                    float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                    if (d <= reach && d >= minReach && LevelOf(q.y) == lv) into.Add(i);   // a station 1.8 m up or down is out of reach
                }
        }

        /// <summary>Open cells on its floor beside a box, at most <paramref name="reach"/> from its side; none past its
        /// corners, where a chef would face the next station.</summary>
        internal void Beside(Bounds b, float reach, List<int> into, int layer = Anywhere)
        {
            int lv = LevelOf(b.min.y);
            for (int i = 0; i < Cost.Length; i++)
            {
                if (!Open(i) || (layer != Anywhere && LayerOf(i) != layer)) continue;
                Vector3 q = Pos(i);
                if (LevelOf(q.y) != lv) continue;
                float dx = Mathf.Max(b.min.x - q.x, q.x - b.max.x), dz = Mathf.Max(b.min.z - q.z, q.z - b.max.z);
                if (dx > 0f && dz > 0f) continue;
                float d = Mathf.Max(dx, dz);
                if (d > 0.1f && d <= reach) into.Add(i);
            }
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

        /// <summary>Probes the next <paramref name="n"/> cells again (moving floors, doors, tides).</summary>
        internal void Roll(int n)
        {
            for (int k = 0; k < n; k++)
            {
                int i = cursor;
                cursor = (cursor + 1) % Flags.Length;
                if (Open(i) && Lilies.Down(i, 0f)) continue;   // a lily pad under water comes back: a wait (Fill), no hole
                byte before = Flags[i];
                float was = floorY[i];   // Price reads heights too (ledges): stairs that rise or sink change them, not the flags
                Probe(i);
                if (Flags[i] != before || floorY[i] != was)
                {
                    int x = i % W, z = i / W;
                    for (int dz = -2; dz <= 2; dz++)   // as far as Price looks (a fast walkway's edge)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int nx = x + dx, nz = z + dz;
                            if (nx >= 0 && nz >= 0 && nx < W && nz < H) Price(nz * W + nx);
                        }
                }
            }
        }

        private void Probe(int idx)
        {
            probing = LayerOf(idx);
            if (probing < -1) { Flags[idx] = 0; return; }   // between the carrying floors' rows
            Vector3 at = PosAt(idx);
            byte f = 0;
            RaycastHit hit = default(RaycastHit);
            Drift[idx] = WindAt(idx);
            belts.Remove(idx);
            // from the top floor down: a surface well below a floor is the next floor's (or a drop, under the lowest)
            int k = levels.Length - 1;
            bool any = false;
            for (; k >= 0; k--)
            {
                // each floor's look starts where the one above stops looking: no height between them goes unseen (stairs)
                float top = k + 1 < levels.Length ? Mathf.Max(levels[k] + 1f, levels[k + 1] - 0.6f) : levels[k] + 1f;
                any = Floor(new Vector3(at.x, top, at.z), top - levels[k] + 1.5f, floorMask, out hit);
                // the top of something tall standing on the floor below (a counter's chef-blocking box, a wall) is not this floor
                RaycastHit under;
                if (any && k > 0 && (blockMask & (1 << hit.collider.gameObject.layer)) != 0 && hit.collider.bounds.min.y < levels[k] - 0.65f
                    && !Floor(hit.point, hit.point.y - levels[k] + 0.65f, floorMask & ~blockMask, out under)) continue;
                if (any && (hit.point.y >= levels[k] - 0.65f || k == 0)) break;
            }
            if (k < 0) k = 0;
            if (any && Piece != null) MarkPiece(idx, hit.collider);
            float level = levels[k];
            floorY[idx] = level;
            // ground up to 1.3 m above the top floor (a deck, an oven's platform up steps) is that floor, as Build merges chefs that close
            RaycastHit up = default(RaycastHit);
            bool raised = k == levels.Length - 1 && (!any || hit.point.y > level + 0.65f)
                && Physics.Raycast(new Vector3(at.x, level + 1.8f, at.z), Vector3.down, out up, 1.15f, floorMask, QueryTriggerInteraction.Ignore)
                && (blockMask & (1 << up.collider.gameObject.layer)) == 0 && up.point.y < level + 1.3f;
            if (raised) { hit = up; any = true; }
            if (!any || hit.collider.GetComponent<RespawnCollider>() != null || hit.point.y < level - 0.65f)
            {
                Flags[idx] = Deadly;
                return;
            }
            // above the floor: a counter, or ground climbing to the next floor up (stairs, a ramp)
            bool climb = raised || (k + 1 < levels.Length && hit.point.y < levels[k + 1] + 0.65f && (blockMask & (1 << hit.collider.gameObject.layer)) == 0);
            if (hit.normal.y < 0.53f || (hit.point.y > level + 0.65f && !climb)) { Flags[idx] = 0; return; }
            floorY[idx] = hit.point.y;
            Vector3 foot = hit.point;
            int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * (radius + 0.1f), foot + Vector3.up * Mathf.Max(height - radius, radius + 0.1f),
                radius * 0.9f, Hits, blockMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Layer(Hits[i]) != probing) continue;                           // another floor's (a raft passing the kitchen's edge)
                Rigidbody rb = Hits[i].attachedRigidbody;
                if (rb != null && !rb.isKinematic && rb.GetComponent<PushableObject>() == null) continue;   // loose items; the big pot stands in the way
                if (Hits[i].GetComponentInParent<PlayerControls>() != null) continue; // chefs and what they hold
                Flags[idx] = 0;
                return;
            }
            f = Walk;
            if (hit.collider.gameObject.layer == LayerMask.NameToLayer("SlopedGround"))
            {
                f |= Ramp;
                slope[idx] = new Vector2(-hit.normal.x, -hit.normal.z) / hit.normal.y;
                ramps = true;
            }
            PlayerPhysicsSurface sheet = hit.collider.GetComponent<PlayerPhysicsSurface>();
            if (sheet != null && sheet.Properties != null && sheet.Properties.Slippiness >= 0.5f) f |= Ice;   // as Bot.Icy
            n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * 0.3f, foot + Vector3.up * 1.2f, 0.25f, Hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                GameObject go = Hits[i].gameObject;
                RespawnCollider rc = go.GetComponent<RespawnCollider>();
                if (rc != null && rc.enabled && (rc.m_respawnFilter.value & (1 << chefLayer)) != 0) f |= Deadly;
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
            if ((f & Walk) == 0 || (f & (Deadly | Portal)) != 0) { Cost[idx] = -1f; return; }
            float c = 1f;
            if ((f & Slip) != 0) c += 6f;
            if ((f & Fire) != 0) c += 20f;
            if ((f & Belt) != 0 || Drift[idx] != Vector2.zero) c += 0.3f;   // the push sideways; along or against it is priced per step
            int x = idx % W, z = idx / W;
            bool fast = Drift[idx].sqrMagnitude > 9f;
            int r = fast ? 2 : 1;   // a fast walkway or wind pushes a chef that close to an edge over it
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                    int nb = nz * W + nx;
                    if ((Flags[nb] & Deadly) != 0 || ((Flags[nb] & Walk) != 0 && Drop(idx, nb))) { c += fast ? 8f : 3f; dz = r + 1; break; }
                }
            Cost[idx] = c;
        }

        // a chef walks from one cell to the next: no ledge between them (steep stairs rise ~0.5 a cell)
        private bool Step(int a, int b)
        {
            return Mathf.Abs(floorY[a] - floorY[b]) <= (((Flags[a] | Flags[b]) & Ramp) != 0 ? 0.6f : 0.45f);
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
                Parent = new int[n];
                Extra = new float[n];
                heap = new int[n * 8 + 8];
                key = new float[heap.Length];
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

        /// <summary>Something the grid doesn't know about blocked a bot here: every bot's route avoids it a while, less and less.</summary>
        internal void Stuck(int cell) { stuck[cell] = UnityEngine.Time.time; }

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
            if (stand == null && (!Open(start) || Mathf.Abs(floorY[start] - from.y) > 0.65f)) start = NearestOpen(from);
            for (int i = 0; i < f.Dist.Length; i++) { f.Dist[i] = float.MaxValue; f.Time[i] = float.MaxValue; f.Parent[i] = -1; }
            f.Start = start;
            if (start < 0) return;
            f.Clear();
            bool pads = stand == null && Lilies.Any;   // the ways between stations (Measure) are kept: without the wait of a moment
            f.Dist[start] = 0f;
            f.Time[start] = 0f;
            f.Push(start, 0f);
            for (int i = 1; stand != null && i < stand.Count; i++) { f.Dist[stand[i]] = f.Time[stand[i]] = 0f; f.Push(stand[i], 0f); }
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
                    if (Cost[n] < 0f) continue;
                    if (Piece != null && Late(n, f, f.Time[cur] + 1.5f)) continue;   // a floor that moves before the chef is across
                    if (d >= 4 && (Cost[z0 * W + nx] < 0f || Cost[nz * W + x0] < 0f || Drop(cur, z0 * W + nx) || Drop(cur, nz * W + x0))) continue;
                    if (!Step(cur, n)) continue;
                    float step = d < 4 ? 1f : 1.4142f;
                    float nd = k + step * (Cost[n] * Along(n, d) + f.Extra[n]);
                    if (nd >= f.Dist[n] || (OverSide(cur, n) && (nd += 30f) >= f.Dist[n])) continue;
                    float t = f.Time[cur] + step * Pace(n, d);
                    if (pads)
                    {
                        float wait = Lilies.Wait(n, t * Cell / 6f) * 6f / Cell;
                        t += wait;
                        nd += wait;
                        if (nd >= f.Dist[n]) continue;
                    }
                    f.Dist[n] = nd; f.Time[n] = t; f.Parent[n] = cur; f.Push(n, nd);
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
            if (there && belts.Count > 0 && !ways.ContainsKey(a)) { wayTurn.Enqueue(a); Measure(a); }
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
            int c = Index(p);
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
                            if (!Open(i) || (pass == 0 && Mathf.Abs(floorY[i] - p.y) > 0.65f) || (of != null && !of(i))) continue;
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
