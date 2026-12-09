using System;
using System.Collections.Generic;
using LastFrontier.Game;
using UnityEngine;
using Object = UnityEngine.Object;
using B = LastFrontier.Art.MeshKit.Builder;

namespace LastFrontier.Art
{
    /// <summary>
    /// Ground and water from the level's rectangle markers: LF|ground|type|WxH and LF|water|WxH at each rectangle's
    /// centre, sizes in 1.2 m tiles. The walkable top stays at y 0 (collision is the level's own floor boxes).
    /// </summary>
    public static class Ground
    {
        private const float Tile = 1.2f, Cell = 0.6f, Top = 0.004f, WaterTop = -0.14f;

        private sealed class Area
        {
            public string type;
            public float x0, z0, x1, z1;

            public bool Has(float x, float z)
            {
                return x >= x0 - 0.001f && x <= x1 + 0.001f && z >= z0 - 0.001f && z <= z1 + 0.001f;
            }
        }

        public static void Build(List<Marker> markers)
        {
            try
            {
                if (markers == null) return;
                var land = new List<Area>();
                var water = new List<Area>();
                foreach (Marker m in markers)
                {
                    if (m == null || m.t == null || (m.kind != "ground" && m.kind != "water")) continue;
                    string[] parts = (m.id ?? "").Split('|');
                    string type = m.kind == "water" ? "water" : parts[0];
                    string dims = m.kind == "water" ? parts[0] : (parts.Length > 1 ? parts[1] : "");
                    float w, h;
                    if (!Dress.ParseSize(dims, out w, out h))
                    {
                        Plugin.Log.LogWarning("Last Frontier: kích thước nền sai: " + m.t.name);
                        continue;
                    }
                    // Rectangles are axis-aligned; a marker turned by 90° swaps its sides.
                    float yaw = m.t.eulerAngles.y;
                    if (Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.7f) { float s = w; w = h; h = s; }
                    Vector3 c = m.t.position;
                    var a = new Area { type = type, x0 = c.x - w * Tile * 0.5f, x1 = c.x + w * Tile * 0.5f, z0 = c.z - h * Tile * 0.5f, z1 = c.z + h * Tile * 0.5f };
                    (type == "water" ? water : land).Add(a);
                }
                Transform root = Dress.Root();
                Transform old = root.Find("LF_Ground");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                if (land.Count == 0 && water.Count == 0) return;

                var holder = new GameObject("LF_Ground");
                holder.transform.SetParent(root, false);
                var owned = holder.AddComponent<OwnedAssets>();
                var all = new List<Area>(land);
                all.AddRange(water);

                var b = new B();
                b.AoMin = 1f;
                foreach (Area a in land)
                {
                    if (a.type == "wood") Planks(b, a);
                    else if (a.type == "stone") Flagstones(b, a);
                    else Soft(b, a, all);
                    if (b.Count > MeshKit.MaxVertices) Flush(b, holder.transform, owned, (int)MatKind.Scenery, false);
                }
                foreach (Area a in water)
                {
                    Banks(b, a, water);
                    if (b.Count > MeshKit.MaxVertices) Flush(b, holder.transform, owned, (int)MatKind.Scenery, false);
                }
                Flush(b, holder.transform, owned, (int)MatKind.Scenery, false);

                if (water.Count > 0)
                {
                    var surface = new GameObject("LF_WaterSurface");
                    surface.transform.SetParent(holder.transform, false);
                    var wb = new B();
                    wb.AoMin = 1f;
                    foreach (Area a in water)
                    {
                        Surface(wb, a, water);
                        if (wb.Count > MeshKit.MaxVertices) Flush(wb, surface.transform, owned, (int)MatKind.Water, true);
                    }
                    Flush(wb, surface.transform, owned, (int)MatKind.Water, true);
                    Dress.Ticker().Water.Add(surface.transform);
                }
                Plugin.Log.LogInfo("Last Frontier: nền " + land.Count + " ô, nước " + water.Count + " ô.");
            }
            catch (Exception e)
            {
                Plugin.Fail("Ground.Build", e);
            }
        }

        private static void Flush(B b, Transform parent, OwnedAssets owned, int slot, bool water)
        {
            if (b.Count == 0) return;
            Mesh mesh = b.Build(water ? "water" : "ground");
            owned.Items.Add(mesh);
            MeshRenderer r = Props.Renderer(parent, water ? "LF_Water" : "LF_Ground_" + ((MatKind)slot), mesh, slot);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.Clear();
            b.AoMin = 1f;
        }

        // ---- land ----

        /// <summary>Grass or dirt: a soft-shaded grid with value-noise colour, blended toward the neighbour at its edges.</summary>
        private static void Soft(B b, Area a, List<Area> all)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt((a.x1 - a.x0) / Cell)), nz = Mathf.Max(1, Mathf.RoundToInt((a.z1 - a.z0) / Cell));
            var p = new List<Vector3>((nx + 1) * (nz + 1));
            var c = new List<Color32>((nx + 1) * (nz + 1));
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(a.x0, a.x1, (float)i / nx), z = Mathf.Lerp(a.z0, a.z1, (float)j / nz);
                    Color32 col = Paint(a.type, x, z);
                    if (i == 0 || j == 0 || i == nx || j == nz)
                    {
                        Area other = Neighbour(all, a, x, z, i == 0 ? -1 : i == nx ? 1 : 0, j == 0 ? -1 : j == nz ? 1 : 0);
                        if (other != null) col = Palette.Mix(col, Edge(other.type), 0.45f);
                    }
                    p.Add(new Vector3(x, Top, z));
                    c.Add(col);
                }
            var t = new List<int>(nx * nz * 6);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int v = j * (nx + 1) + i, up = v + nx + 1;
                    t.Add(v); t.Add(up); t.Add(up + 1);
                    t.Add(v); t.Add(up + 1); t.Add(v + 1);
                }
            b.Flat = false;
            b.Add(p, c, t, false);
            b.Flat = true;
        }

        /// <summary>A different area just outside this border point (dx, dz = outward sides), or null.</summary>
        private static Area Neighbour(List<Area> all, Area self, float x, float z, int dx, int dz)
        {
            const float probe = 0.35f;
            foreach (Area o in all)
            {
                if (o == self || o.type == self.type) continue;
                if (dx != 0 && o.Has(x + dx * probe, z)) return o;
                if (dz != 0 && o.Has(x, z + dz * probe)) return o;
            }
            return null;
        }

        private static Color32 Paint(string type, float x, float z)
        {
            float big = Noise(x * 0.35f, z * 0.35f), small = Noise(x * 1.3f + 17.3f, z * 1.3f - 5.1f);
            Color32 c = type == "dirt"
                ? Palette.Mix(Palette.DirtDark, Palette.Dirt, 0.35f + 0.55f * big)
                : type == "sand"
                ? Palette.Mix(Palette.Shade(Palette.Sand, 0.9f), Palette.Sand, 0.3f + 0.6f * big)
                : Palette.Mix(Palette.GrassDark, Palette.GrassLight, 0.2f + 0.6f * big);
            return Palette.Shade(c, 0.95f + 0.1f * small);
        }

        private static Color32 Edge(string type)
        {
            switch (type)
            {
                case "grass": return Palette.Grass;
                case "dirt": return Palette.Dirt;
                case "sand": return Palette.Shade(Palette.Sand, 0.9f);
                case "wood": return Palette.WoodDark;
                case "stone": return Palette.StoneDark;
                default: return Palette.DirtDark;
            }
        }

        /// <summary>Wood floor: planks along X with staggered joints over a dark underlay that shows in the gaps.</summary>
        private static void Planks(B b, Area a)
        {
            const float W = 0.3f, gap = 0.008f;
            Flat(b, a, Top - 0.002f, Palette.Shade(Palette.WoodDark, 0.6f));
            var r = new System.Random(Dress.Seed(a.x0.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + a.z0.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            int rows = Mathf.Max(1, Mathf.RoundToInt((a.z1 - a.z0) / W));
            float rowW = (a.z1 - a.z0) / rows;
            for (int j = 0; j < rows; j++)
            {
                float z0 = a.z0 + j * rowW + gap, z1 = a.z0 + (j + 1) * rowW - gap;
                float x = a.x0 - (float)r.NextDouble() * 1.2f;
                while (x < a.x1)
                {
                    float x1 = x + 1.2f + (float)r.NextDouble() * 1.2f;
                    float lo = Mathf.Max(x, a.x0) + gap, hi = Mathf.Min(x1, a.x1) - gap;
                    if (hi - lo > 0.05f)
                    {
                        Color32 c = Palette.Vary(Palette.Mix(Palette.Wood, Palette.WoodLight, (float)r.NextDouble() * 0.5f), r, 0.06f);
                        b.Quad(new Vector3(lo, Top, z0), new Vector3(lo, Top, z1), new Vector3(hi, Top, z1), new Vector3(hi, Top, z0), c, c, Palette.Shade(c, 1.04f), c, false);
                    }
                    x = x1;
                }
            }
        }

        /// <summary>Stone floor: slightly irregular flagstones on 0.6 m cells over mortar.</summary>
        private static void Flagstones(B b, Area a)
        {
            Flat(b, a, Top - 0.002f, Palette.Shade(Palette.StoneDark, 0.8f));
            int nx = Mathf.Max(1, Mathf.RoundToInt((a.x1 - a.x0) / Cell)), nz = Mathf.Max(1, Mathf.RoundToInt((a.z1 - a.z0) / Cell));
            float cx = (a.x1 - a.x0) / nx, cz = (a.z1 - a.z0) / nz;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x0 = a.x0 + i * cx, z0 = a.z0 + j * cz;
                    var r = new System.Random(Hash(Mathf.RoundToInt(x0 * 10f), Mathf.RoundToInt(z0 * 10f)));
                    float g = 0.025f;
                    Color32 c = Palette.Vary(Palette.Mix(Palette.Stone, Palette.StoneDark, (float)r.NextDouble() * 0.35f), r, 0.05f);
                    b.Quad(new Vector3(x0 + g + J(r), Top, z0 + g + J(r)), new Vector3(x0 + g + J(r), Top, z0 + cz - g - J(r)),
                        new Vector3(x0 + cx - g - J(r), Top, z0 + cz - g - J(r)), new Vector3(x0 + cx - g - J(r), Top, z0 + g + J(r)),
                        c, Palette.Shade(c, 1.05f), c, Palette.Shade(c, 0.95f), false);
                }
        }

        private static float J(System.Random r)
        {
            return (float)r.NextDouble() * 0.03f;
        }

        private static void Flat(B b, Area a, float y, Color32 c)
        {
            b.Quad(new Vector3(a.x0, y, a.z0), new Vector3(a.x0, y, a.z1), new Vector3(a.x1, y, a.z1), new Vector3(a.x1, y, a.z0), c, false);
        }

        // ---- water ----

        /// <summary>Water surface: shallow toward the shore (with a light foam line on it), deep in the middle.</summary>
        private static void Surface(B b, Area a, List<Area> water)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt((a.x1 - a.x0) / Cell)), nz = Mathf.Max(1, Mathf.RoundToInt((a.z1 - a.z0) / Cell));
            var p = new List<Vector3>((nx + 1) * (nz + 1));
            var c = new List<Color32>((nx + 1) * (nz + 1));
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(a.x0, a.x1, (float)i / nx), z = Mathf.Lerp(a.z0, a.z1, (float)j / nz);
                    float shore = Shore(water, x, z);
                    Color32 col = shore <= 0.01f
                        ? Palette.Mix(Palette.Water, Palette.Foam, 0.55f)
                        : Palette.Mix(Palette.Water, Palette.WaterDeep, Mathf.Clamp01((shore - 0.6f) / 1.8f));
                    col = Palette.Shade(col, 0.97f + 0.06f * Noise(x * 0.9f, z * 0.9f));
                    p.Add(new Vector3(x, WaterTop, z));
                    c.Add(col);
                }
            var t = new List<int>(nx * nz * 6);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int v = j * (nx + 1) + i, up = v + nx + 1;
                    t.Add(v); t.Add(up); t.Add(up + 1);
                    t.Add(v); t.Add(up + 1); t.Add(v + 1);
                }
            b.Flat = false;
            b.Add(p, c, t, false);
            b.Flat = true;
        }

        /// <summary>Rough distance to land in 0.6 m steps (0 = on the shore line, 2.4 = open water).</summary>
        private static float Shore(List<Area> water, float x, float z)
        {
            for (int s = 0; s <= 4; s++)
            {
                float d = s == 0 ? 0.3f : s * Cell;
                if (!InAny(water, x + d, z) || !InAny(water, x - d, z) || !InAny(water, x, z + d) || !InAny(water, x, z - d))
                    return s * Cell;
            }
            return 5 * Cell;
        }

        private static bool InAny(List<Area> areas, float x, float z)
        {
            foreach (Area a in areas)
                if (a.Has(x, z)) return true;
            return false;
        }

        /// <summary>Earth banks from the ground down below the water line, only where the outside is not water.</summary>
        private static void Banks(B b, Area a, List<Area> water)
        {
            Edge(b, water, new Vector3(a.x0, 0f, a.z0), new Vector3(a.x1, 0f, a.z0), new Vector3(0f, 0f, -1f));
            Edge(b, water, new Vector3(a.x0, 0f, a.z1), new Vector3(a.x1, 0f, a.z1), new Vector3(0f, 0f, 1f));
            Edge(b, water, new Vector3(a.x0, 0f, a.z0), new Vector3(a.x0, 0f, a.z1), new Vector3(-1f, 0f, 0f));
            Edge(b, water, new Vector3(a.x1, 0f, a.z0), new Vector3(a.x1, 0f, a.z1), new Vector3(1f, 0f, 0f));
        }

        private static void Edge(B b, List<Area> water, Vector3 from, Vector3 to, Vector3 outward)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(from, to) / Cell));
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = Vector3.Lerp(from, to, (float)i / n), p1 = Vector3.Lerp(from, to, (float)(i + 1) / n);
                Vector3 mid = (p0 + p1) * 0.5f + outward * 0.3f;
                if (InAny(water, mid.x, mid.z)) continue;
                float yTop = Top, yBot = WaterTop - 0.08f;
                Color32 top = Palette.DirtDark, bottom = Palette.SoilWet;
                var pts = new[] { new Vector3(p0.x, yTop, p0.z), new Vector3(p1.x, yTop, p1.z), new Vector3(p1.x, yBot, p1.z), new Vector3(p0.x, yBot, p0.z) };
                var cols = new[] { top, top, bottom, bottom };
                // Faces the water: away from a point on the land side.
                b.Add(pts, cols, new[] { 0, 1, 2, 0, 2, 3 }, false, (p0 + p1) * 0.5f + outward + new Vector3(0f, (yTop + yBot) * 0.5f, 0f));
            }
        }

        // ---- noise ----

        private static int Hash(int x, int z)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return (h ^ (h >> 16)) & 0x7fffffff;
            }
        }

        /// <summary>Smooth value noise in 0..1.</summary>
        private static float Noise(float x, float z)
        {
            int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            float a = (Hash(ix, iz) & 1023) / 1023f, b = (Hash(ix + 1, iz) & 1023) / 1023f;
            float c = (Hash(ix, iz + 1) & 1023) / 1023f, d = (Hash(ix + 1, iz + 1) & 1023) / 1023f;
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }
    }
}
