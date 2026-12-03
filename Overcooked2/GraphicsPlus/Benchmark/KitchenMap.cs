using System.Collections.Generic;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Where a chef can walk in the loaded kitchen: a grid over the kitchen's floor, a cell open
    /// when a chef-sized capsule standing there touches nothing solid but the floor. Built once per
    /// kitchen, from the scene's own colliders, so no kitchen needs hand-made routes.
    ///
    /// Routes are distance fields: for a destination, every open cell's walking distance to it
    /// (8 neighbours, no corner cutting). They are worked out while the kitchen loads
    /// (<see cref="Prepare"/>), so while frames are measured a chef's next step is a look at its
    /// neighbours' numbers: no search and nothing allocated.
    /// </summary>
    internal sealed class KitchenMap
    {
        internal const float Cell = 0.4f;
        private const float Radius = 0.3f;
        private const float Far = float.MaxValue;

        private readonly Vector3 origin;
        private readonly int width, depth;
        private readonly bool[] open;
        private readonly float floorY;
        private readonly Dictionary<int, float[]> fields = new Dictionary<int, float[]>();
        private bool preparing;

        /// <summary>Routes worked out during play because <see cref="Prepare"/> didn't cover
        /// them; each is a little extra work in a measured frame (logged, expected 0).</summary>
        internal int LateRoutes { get; private set; }

        internal KitchenMap(Bounds area, float floorHeight, IList<Collider> ignore)
        {
            floorY = floorHeight;
            origin = new Vector3(area.min.x, floorY, area.min.z);
            width = Mathf.Max(1, Mathf.CeilToInt(area.size.x / Cell));
            depth = Mathf.Max(1, Mathf.CeilToInt(area.size.z / Cell));
            open = new bool[width * depth];
            var skip = new HashSet<Collider>(ignore);
            var hits = new Collider[32];
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    Vector3 at = Centre(x, z);
                    bool ground = Physics.Raycast(at + Vector3.up * 1f, Vector3.down, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                    if (!ground) continue;
                    int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * (Radius + 0.15f), at + Vector3.up * 1.2f, Radius, hits, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int i = 0; i < n && !blocked; i++)
                        if (!skip.Contains(hits[i]) && hits[i].attachedRigidbody == null) blocked = true;
                    open[z * width + x] = !blocked;
                }
            heap = new int[width * depth * 8 + 8];
            heapKey = new float[heap.Length];
        }

        internal int OpenCells
        {
            get { int n = 0; foreach (bool b in open) if (b) n++; return n; }
        }

        internal int Routes { get { return fields.Count; } }

        private Vector3 Centre(int x, int z) { return origin + new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell); }

        private bool Open(int x, int z) { return x >= 0 && z >= 0 && x < width && z < depth && open[z * width + x]; }

        private void CellOf(Vector3 p, out int x, out int z)
        {
            x = Mathf.FloorToInt((p.x - origin.x) / Cell);
            z = Mathf.FloorToInt((p.z - origin.z) / Cell);
        }

        /// <summary>A step from (x0, z0) by (dx, dz) to an open cell, never squeezing past a corner.</summary>
        private bool CanStep(int x0, int z0, int dx, int dz)
        {
            if (!Open(x0 + dx, z0 + dz)) return false;
            return dx == 0 || dz == 0 || (Open(x0 + dx, z0) && Open(x0, z0 + dz));
        }

        /// <summary>The open cell nearest <paramref name="p"/> within <paramref name="reach"/> metres, or false.</summary>
        internal bool NearestOpen(Vector3 p, float reach, out Vector3 cell)
        {
            int cx, cz;
            CellOf(p, out cx, out cz);
            int r = Mathf.CeilToInt(reach / Cell);
            float best = Far;
            cell = p;
            for (int z = cz - r; z <= cz + r; z++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (!Open(x, z)) continue;
                    Vector3 c = Centre(x, z);
                    float d = (new Vector2(c.x - p.x, c.z - p.z)).sqrMagnitude;
                    if (d < best && d <= reach * reach) { best = d; cell = c; }
                }
            return best < Far;
        }

        /// <summary>Works out the route to <paramref name="to"/> now (while the kitchen loads,
        /// before anything is measured).</summary>
        internal void Prepare(Vector3 to)
        {
            preparing = true;
            RouteTo(to);
            preparing = false;
        }

        /// <summary>The distance field to the open cell nearest <paramref name="to"/>, or null when
        /// no open cell is near it.</summary>
        internal float[] RouteTo(Vector3 to)
        {
            Vector3 goal;
            if (!NearestOpen(to, 1.2f, out goal)) return null;
            int gx, gz;
            CellOf(goal, out gx, out gz);
            int g = gz * width + gx;
            float[] field;
            if (fields.TryGetValue(g, out field)) return field;
            if (!preparing) LateRoutes++;
            field = Fill(gx, gz);
            fields[g] = field;
            return field;
        }

        // Dijkstra from the goal, with a binary heap reused between routes.
        private readonly int[] heap;
        private readonly float[] heapKey;
        private int heapCount;

        private float[] Fill(int gx, int gz)
        {
            var field = new float[width * depth];
            for (int i = 0; i < field.Length; i++) field[i] = Far;
            int g = gz * width + gx;
            field[g] = 0f;
            heapCount = 0;
            Push(g, 0f);
            while (heapCount > 0)
            {
                float key;
                int cur = Pop(out key);
                if (key > field[cur]) continue;   // a stale entry
                int x0 = cur % width, z0 = cur / width;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 && dz == 0) || !CanStep(x0, z0, dx, dz)) continue;
                        int n = (z0 + dz) * width + x0 + dx;
                        float d = key + (dx != 0 && dz != 0 ? 1.414f : 1f);
                        if (d < field[n] && heapCount < heap.Length) { field[n] = d; Push(n, d); }
                    }
            }
            return field;
        }

        private void Push(int cell, float key)
        {
            int i = heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (heapKey[parent] <= key) break;
                heap[i] = heap[parent];
                heapKey[i] = heapKey[parent];
                i = parent;
            }
            heap[i] = cell;
            heapKey[i] = key;
        }

        private int Pop(out float key)
        {
            int top = heap[0];
            key = heapKey[0];
            int lastCell = heap[--heapCount];
            float lastKey = heapKey[heapCount];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= heapCount) break;
                if (child + 1 < heapCount && heapKey[child + 1] < heapKey[child]) child++;
                if (heapKey[child] >= lastKey) break;
                heap[i] = heap[child];
                heapKey[i] = heapKey[child];
                i = child;
            }
            heap[i] = lastCell;
            heapKey[i] = lastKey;
            return top;
        }

        /// <summary>
        /// The next point to walk to from <paramref name="p"/> along <paramref name="field"/>: the
        /// centre of the neighbouring cell nearest the goal. <paramref name="left"/> is the walking
        /// distance still to go, in cells (0 in the goal's cell, where <paramref name="next"/> is
        /// its centre). False when no route reaches <paramref name="p"/>.
        /// </summary>
        internal bool Step(float[] field, Vector3 p, out Vector3 next, out float left)
        {
            int x, z;
            CellOf(p, out x, out z);
            next = p;
            left = Far;
            if (!Open(x, z) || field[z * width + x] >= Far)
            {
                // Off the grid's open cells (brushing a counter): back to the nearest cell on the route.
                float best = Far;
                for (int r = 1; r <= 3 && best >= Far; r++)
                    for (int zz = z - r; zz <= z + r; zz++)
                        for (int xx = x - r; xx <= x + r; xx++)
                        {
                            if (!Open(xx, zz) || field[zz * width + xx] >= Far) continue;
                            Vector3 c = Centre(xx, zz);
                            float d = (new Vector2(c.x - p.x, c.z - p.z)).sqrMagnitude;
                            if (d < best) { best = d; next = c; left = field[zz * width + xx] + 1f; }
                        }
                return best < Far;
            }
            float here = field[z * width + x];
            left = here;
            if (here <= 0f) { next = Centre(x, z); return true; }
            float lowest = here;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !CanStep(x, z, dx, dz)) continue;
                    float d = field[(z + dz) * width + x + dx];
                    if (d < lowest) { lowest = d; next = Centre(x + dx, z + dz); }
                }
            return lowest < here;
        }
    }
}
