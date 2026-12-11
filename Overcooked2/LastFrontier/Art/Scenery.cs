using System;
using System.Collections.Generic;
using System.Diagnostics;
using LastFrontier.Core;
using LastFrontier.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using B = LastFrontier.Art.MeshKit.Builder;

namespace LastFrontier.Art
{
    /// <summary>
    /// The land past the map's edge: a terrain ring (40 m south, 55 m elsewhere) with hills, the water and roads that
    /// leave the map, and low-detail trees and theme props, so a scene reads as a corner of a wider frontier.
    /// Built once per scene under its own root, one ring per place (a rearrange rebuilds LF_Art, not this); seeded by
    /// the place only, so every PC builds the same.
    /// </summary>
    internal static class Scenery
    {
        private const string RootName = "LF_Scenery";
        private const float Cell = SceneryPlan.Tile, Seam = 2f, Rise = 15f, SouthLow = 10f, Near = 35f;
        private const float Bed = Ground.WaterTop - 0.6f;

        // Per place: the theme's far haze colour before daylight (the camera background), and the build's numbers.
        private static readonly Dictionary<string, Color> s_far = new Dictionary<string, Color>();
        private static readonly Dictionary<string, string> s_stats = new Dictionary<string, string>();
        private static int s_scene = int.MinValue, s_builds;

        // One place's build state (builds run on the main thread, one at a time).
        private static float x0, z0, x1, z1;
        private static string theme;
        private static int seed;
        private static List<Patch> areas;
        private static readonly List<Patch> s_wet = new List<Patch>(), s_road = new List<Patch>();

        /// <summary>The far haze of the place holding a point (black outside every place or before any build).</summary>
        internal static Color FarAt(Vector3 p)
        {
            Color c;
            return s_far.TryGetValue(Where.Of(p), out c) ? c : Color.black;
        }

        /// <summary>A ring around every place of the scene, each with its place's theme and seed.</summary>
        internal static void Build(List<Marker> all)
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                if (scene.GetHashCode() != s_scene) { s_scene = scene.GetHashCode(); s_builds = 0; s_far.Clear(); s_stats.Clear(); }
                if (GameObject.Find(RootName) != null) return;
                var root = new GameObject(RootName);
                var owned = root.AddComponent<OwnedAssets>();
                root.AddComponent<ArtTicker>().DriveWind = false;
                List<Patch> ground = Ground.Areas(all);
                foreach (Area place in Where.Areas)
                {
                    areas = ground.FindAll(a => Inside(place, (a.x0 + a.x1) / 2f, (a.z0 + a.z1) / 2f));
                    var signs = new List<Spot>();
                    foreach (Marker m in all)
                        if (m != null && m.t != null && m.kind == "travel" && Inside(place, m.t.position.x, m.t.position.z))
                            signs.Add(new Spot { x = m.t.position.x, z = m.t.position.z });
                    var part = new GameObject(RootName + "|" + place.key).transform;
                    part.SetParent(root.transform, false);
                    BuildPlace(place.key, signs, part, owned);
                }
                s_builds++;
            }
            catch (Exception e)
            {
                Plugin.Fail("Scenery.Build", e);
            }
        }

        private static bool Inside(Area a, float x, float z)
        {
            return x >= a.x0 && x <= a.x1 && z >= a.z0 && z <= a.z1;
        }

        private static void BuildPlace(string key, List<Spot> signs, Transform root, OwnedAssets owned)
        {
            if (!SceneryPlan.Bounds(areas, out x0, out z0, out x1, out z1)) return;
            Stopwatch clock = Stopwatch.StartNew();
            theme = SceneryPlan.Theme(key);
            seed = Dress.Seed("s_lf_" + key);   // the seed each place had as a scene of its own
            List<Strip> strips = SceneryPlan.Edges(areas, signs);
            Regions(strips);
            long t0 = clock.ElapsedMilliseconds;
            Terrain(root, owned);
            long t1 = clock.ElapsedMilliseconds;
            Water(root, owned);
            Scatter(root, owned);
            long t2 = clock.ElapsedMilliseconds;

            int verts = 0;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer r in renderers)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f != null && f.sharedMesh != null) verts += f.sharedMesh.vertexCount;
            }
            s_far[key] = Palette.Shade(Land(x1 + 55f, z1 + 55f, 55f, 1f), 0.55f);
            long ms = clock.ElapsedMilliseconds;
            var names = new List<string>();
            foreach (Strip s in strips) names.Add("NESW"[s.side] + ":" + s.type);
            string strip = names.Count == 0 ? "-" : string.Join(",", names.ToArray());
            bool ok = verts <= 150000 && renderers.Length <= 8 && ms <= 100;
            s_stats[key] = "theme=" + theme + " verts=" + verts + " renderers=" + renderers.Length + " ms=" + ms
                + " strips=" + strip + " budget=" + (ok ? "ok" : "over");
            Plugin.Log.LogInfo("Last Frontier: cảnh xa " + key + " " + verts + " đỉnh, " + renderers.Length + " lưới, " + ms + " ms (" + t0 + "/" + (t1 - t0) + "/" + (t2 - t1) + "), " + strip);
        }

        /// <summary>The scene's build count and one place's numbers.</summary>
        internal static string Stats(string place)
        {
            string line;
            return "builds=" + s_builds + " " + (s_stats.TryGetValue(place ?? "", out line) ? line : "place=" + place + " not built");
        }

        // ---- where water and roads run ----

        private static float Reach(int side)
        {
            return SceneryPlan.Reach(side);
        }

        /// <summary>Each strip becomes a rectangle from the map's side out to the ring's edge; the coast's sea also
        /// fills a corner wherever water strips on both of its sides reach it.</summary>
        private static void Regions(List<Strip> strips)
        {
            s_wet.Clear();
            s_road.Clear();
            float X0 = x0 - Reach(SceneryPlan.West), X1 = x1 + Reach(SceneryPlan.East);
            float Z0 = z0 - Reach(SceneryPlan.South), Z1 = z1 + Reach(SceneryPlan.North);
            bool nw = false, ne = false, sw = false, se = false, wn = false, ws = false, en = false, es = false;
            foreach (Strip s in strips)
            {
                Patch r;
                switch (s.side)
                {
                    case SceneryPlan.North: r = new Patch { x0 = s.from, x1 = s.to, z0 = z1, z1 = Z1 }; break;
                    case SceneryPlan.South: r = new Patch { x0 = s.from, x1 = s.to, z0 = Z0, z1 = z0 }; break;
                    case SceneryPlan.East: r = new Patch { x0 = x1, x1 = X1, z0 = s.from, z1 = s.to }; break;
                    default: r = new Patch { x0 = X0, x1 = x0, z0 = s.from, z1 = s.to }; break;
                }
                r.type = s.type;
                (s.type == "water" ? s_wet : s_road).Add(r);
                if (s.type != "water") continue;
                bool lo = s.from <= (s.side == SceneryPlan.North || s.side == SceneryPlan.South ? x0 : z0) + 0.01f;
                bool hi = s.to >= (s.side == SceneryPlan.North || s.side == SceneryPlan.South ? x1 : z1) - 0.01f;
                switch (s.side)
                {
                    case SceneryPlan.North: nw |= lo; ne |= hi; break;
                    case SceneryPlan.South: sw |= lo; se |= hi; break;
                    case SceneryPlan.East: es |= lo; en |= hi; break;
                    default: ws |= lo; wn |= hi; break;
                }
            }
            if (nw && wn) s_wet.Add(new Patch { type = "water", x0 = X0, x1 = x0, z0 = z1, z1 = Z1 });
            if (ne && en) s_wet.Add(new Patch { type = "water", x0 = x1, x1 = X1, z0 = z1, z1 = Z1 });
            if (sw && ws) s_wet.Add(new Patch { type = "water", x0 = X0, x1 = x0, z0 = Z0, z1 = z0 });
            if (se && es) s_wet.Add(new Patch { type = "water", x0 = x1, x1 = X1, z0 = Z0, z1 = z0 });
        }

        /// <summary>In a region, with its outline wobbling more the farther it is from the map (none at the edge,
        /// so water and roads meet the map's own exactly).</summary>
        private static bool In(List<Patch> regions, float x, float z, float d, float wobble, float salt)
        {
            if (regions.Count == 0) return false;
            float k = Mathf.Clamp(d, 0f, 12f) * wobble;   // on the boundary itself (d 0) the regions' closed edges decide
            bool near = false;
            foreach (Patch r in regions)
                if (x >= r.x0 - k - 0.01f && x <= r.x1 + k + 0.01f && z >= r.z0 - k - 0.01f && z <= r.z1 + k + 0.01f) { near = true; break; }
            if (!near) return false;   // the wobble cannot reach any region: skip the noise
            float px = x + (Ground.Noise(x * 0.08f + salt, z * 0.08f) - 0.5f) * 2f * k;
            float pz = z + (Ground.Noise(x * 0.08f, z * 0.08f + salt + 31f) - 0.5f) * 2f * k;
            foreach (Patch r in regions)
                if (r.Has(px, pz)) return true;
            return false;
        }

        private static bool Wet(float x, float z, float d)
        {
            return In(s_wet, x, z, d, 0.35f, 7f);
        }

        private static bool Road(float x, float z, float d)
        {
            return In(s_road, x, z, d, 0.12f, 91f);
        }

        /// <summary>1 away from water, falling toward 0 within 5 m of it (beaches and banks lie low).</summary>
        private static float Shore(float x, float z, float d)
        {
            if (s_wet.Count == 0) return 1f;
            float[] steps = { 1.2f, 2.4f, 4.8f };
            float[] weight = { 0.15f, 0.4f, 0.75f };
            for (int i = 0; i < steps.Length; i++)
            {
                float s = steps[i];
                if (Wet(x + s, z, d) || Wet(x - s, z, d) || Wet(x, z + s, d) || Wet(x, z - s, d)) return weight[i];
            }
            return 1f;
        }

        private static float Dist(float x, float z)
        {
            return SceneryPlan.Outside(x0, z0, x1, z1, x, z);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Ground height: flat for the first 2 m, then hills (low on the camera's near south side).</summary>
        private static float Height(float x, float z, float d, bool wet, bool road, float shore)
        {
            if (wet) return Bed;
            float ramp = Smooth((d - Seam) / (Rise - Seam));
            float max = z < z0 ? (d < SouthLow ? 2f : Mathf.Lerp(2f, 5f, Smooth((d - SouthLow) / 10f))) : 7f;
            float n = 0.7f * Ground.Noise(x * 0.05f + 13f, z * 0.05f) + 0.3f * Ground.Noise(x * 0.17f, z * 0.17f + 57f);
            float h = ramp * max * n * shore;
            if (road) h *= 0.25f;
            return Ground.Top + h;
        }

        // ---- terrain ----

        private static void Terrain(Transform root, OwnedAssets owned)
        {
            int mx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / Cell)), mz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / Cell));
            float cx = (x1 - x0) / mx, cz = (z1 - z0) / mz;
            int west = Mathf.CeilToInt(Reach(SceneryPlan.West) / cx), east = Mathf.CeilToInt(Reach(SceneryPlan.East) / cx);
            int south = Mathf.CeilToInt(Reach(SceneryPlan.South) / cz), north = Mathf.CeilToInt(Reach(SceneryPlan.North) / cz);
            int nx = west + mx + east, nz = south + mz + north;
            var p = new List<Vector3>((nx + 1) * (nz + 1));
            var c = new List<Color32>((nx + 1) * (nz + 1));
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    // Grid lines fall exactly on the map's bounds, so the ring meets the map's ground with no crack.
                    float x = x0 + (i - west) * cx, z = z0 + (j - south) * cz, d = Dist(x, z);
                    bool wet = Wet(x, z, d), road = !wet && Road(x, z, d);
                    float shore = wet ? 0f : Shore(x, z, d);
                    p.Add(new Vector3(x, Height(x, z, d, wet, road, shore), z));
                    c.Add(Colour(x, z, d, wet, road, shore));
                }
            var t = new List<int>(nx * nz * 6);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (i >= west && i < west + mx && j >= south && j < south + mz) continue;   // the map itself
                    int v = j * (nx + 1) + i, up = v + nx + 1;
                    t.Add(v); t.Add(up); t.Add(up + 1);
                    t.Add(v); t.Add(up + 1); t.Add(v + 1);
                }
            var b = new B();
            b.AoMin = 1f;
            b.Flat = false;
            b.Add(p, c, t, false);
            MeshRenderer r = Flush(b, root, owned, "LF_SceneryGround", (int)MatKind.Scenery);
            if (r != null) r.sharedMaterial = Matte();
        }

        private static Material s_matte, s_matteFrom;

        /// <summary>The scenery material with no shine: big soft slopes catch the sun as bright streaks otherwise.
        /// Remade when Mats swaps a fallback for the game's own shader, so the ring keeps matching the map.</summary>
        private static Material Matte()
        {
            Material from = Mats.Get(MatKind.Scenery);
            if (s_matte == null || s_matteFrom != from)
            {
                if (s_matte != null) Object.Destroy(s_matte);
                s_matte = new Material(from) { name = "LF_SceneryMatte" };
                if (s_matte.HasProperty("_Roughness")) s_matte.SetFloat("_Roughness", 1f);
                s_matteFrom = from;
            }
            return s_matte;
        }

        private static MeshRenderer Flush(B b, Transform parent, OwnedAssets owned, string name, int slot)
        {
            if (b.Count == 0) return null;
            Mesh mesh = b.Build(name);
            owned.Items.Add(mesh);
            MeshRenderer r = Props.Renderer(parent, name, mesh, slot);
            b.Clear();
            return r;
        }

        private static Color32 Colour(float x, float z, float d, bool wet, bool road, float shore)
        {
            Color32 c;
            if (wet) c = theme == "coast" ? Palette.Shade(Palette.Sand, 0.75f) : Palette.SoilWet;
            else if (road) c = Palette.Mix(Palette.DirtDark, Palette.Dirt, 0.4f + 0.5f * Ground.Noise(x * 0.35f, z * 0.35f));
            else c = Land(x, z, d, shore);
            if (d < Seam && !wet)
            {
                // Blend toward the map's own edge colour, so there is no step at the boundary.
                float ex = Mathf.Clamp(x, x0 + 0.3f, x1 - 0.3f), ez = Mathf.Clamp(z, z0 + 0.3f, z1 - 0.3f);
                c = Palette.Mix(c, Ground.Paint(EdgeType(ex, ez), ex, ez), 1f - d / Seam);
            }
            float reach = z < z0 ? Reach(SceneryPlan.South) : Reach(SceneryPlan.North);
            return Palette.Shade(c, Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((d - 8f) / (reach - 8f))));
        }

        private static string EdgeType(float x, float z)
        {
            string type = "grass";
            foreach (Patch a in areas)
                if (a.Has(x, z))
                {
                    if (a.type == "dirt" || a.type == "sand") return a.type;
                    if (a.type != "water") type = a.type;
                }
            return type;
        }

        /// <summary>The theme's land colour at a point (shore below 1 means near water).</summary>
        private static Color32 Land(float x, float z, float d, float shore)
        {
            float n = Ground.Noise(x * 0.3f, z * 0.3f), m = Ground.Noise(x * 0.07f + 50f, z * 0.07f);
            switch (theme)
            {
                case "homestead":
                    return z > z1 + 25f ? Palette.Mix(Palette.GrassDark, Palette.Moss, n) : Field(x, z, n);
                case "greenvale":
                    return Palette.Mix(Palette.GrassDark, Palette.Moss, n);
                case "meadow":
                {
                    Color32 c = Palette.Mix(Palette.Grass, Palette.GrassLight, n);
                    if (m > 0.62f) c = Palette.Mix(c, Palette.FlowerYellow, 0.18f);
                    if (Ground.Noise(x * 0.4f + 9f, z * 0.4f) > 0.8f) c = Palette.Mix(c, Palette.FlowerPink, 0.2f);
                    return c;
                }
                case "coast":
                    return shore < 0.99f ? Palette.Mix(Palette.Shade(Palette.Sand, 0.92f), Palette.Sand, n)
                        : Palette.Mix(Palette.Grass, Palette.GrassLight, 0.3f * n);
                case "festival":
                    return d < 18f ? Palette.Mix(Palette.Grass, Palette.Dirt, 0.25f + 0.3f * n) : Field(x, z, n);
                default:
                    return Palette.Mix(Palette.GrassDark, Palette.GrassLight, 0.2f + 0.6f * n);
            }
        }

        private const float FieldW = 10f, FieldH = 7f;

        /// <summary>Patchwork fields of about 10 x 7 m: wheat, pasture or ploughed soil.</summary>
        private static Color32 Field(float x, float z, float n)
        {
            int k = Ground.Hash(Mathf.FloorToInt((x - x0) / FieldW) + seed % 97, Mathf.FloorToInt((z - z0) / FieldH)) & 3;
            Color32 c = k == 0 ? Palette.Wheat : k == 1 ? Palette.Grass : k == 2 ? Palette.Soil : Palette.GrassLight;
            return Palette.Shade(c, 0.94f + 0.12f * n);
        }

        // ---- water ----

        private static void Water(Transform root, OwnedAssets owned)
        {
            if (s_wet.Count == 0) return;
            var surface = new GameObject("LF_SceneryWater");
            surface.transform.SetParent(root, false);
            var b = new B();
            b.AoMin = 1f;
            const float y = Ground.WaterTop, spill = 5f;   // the wobbly shore reaches past a strip's sides; land hides the rest
            foreach (Patch r in s_wet)
            {
                bool alongX = r.z0 >= z1 - 0.01f || r.z1 <= z0 + 0.01f;   // north or south of the map
                float ax0 = r.x0, ax1 = r.x1, az0 = r.z0, az1 = r.z1;
                // Spill only past an end that stops short of a map corner: at a corner another sheet takes over, and the
                // water shader shows two overlapping sheets as a lighter band.
                if (alongX) { if (r.x0 > x0 + 0.01f) ax0 -= spill; if (r.x1 < x1 - 0.01f) ax1 += spill; }
                else if (!alongX) { if (r.z0 > z0 + 0.01f) az0 -= spill; if (r.z1 < z1 - 0.01f) az1 += spill; }
                // Keep it off the map's own water (the same height would flicker).
                if (r.z0 >= z1 - 0.01f) az0 = Mathf.Max(az0, z1);
                if (r.z1 <= z0 + 0.01f) az1 = Mathf.Min(az1, z0);
                if (r.x0 >= x1 - 0.01f) ax0 = Mathf.Max(ax0, x1);
                if (r.x1 <= x0 + 0.01f) ax1 = Mathf.Min(ax1, x0);
                b.Quad(new Vector3(ax0, y, az0), new Vector3(ax0, y, az1), new Vector3(ax1, y, az1), new Vector3(ax1, y, az0),
                    Deep(ax0, az0), Deep(ax0, az1), Deep(ax1, az1), Deep(ax1, az0), false);
            }
            Flush(b, surface.transform, owned, "LF_SceneryWater", (int)MatKind.Water);
            root.GetComponentInParent<ArtTicker>().Water.Add(surface.transform);
        }

        /// <summary>The scenery's water colour.</summary>
        private static Color32 Deep(float x, float z)
        {
            // One even colour, the map's open water: the sheets overlap where a shore wobbles, and any gradient would show
            // the overlap as a band.
            return Palette.WaterDeep;
        }

        // ---- trees and props ----

        private static void Scatter(Transform root, OwnedAssets owned)
        {
            var holder = new GameObject("LF_SceneryProps").transform;
            holder.SetParent(root, false);
            B[] b = Props.NewBuilders();
            if (theme == "homestead" || theme == "festival") Hedgerows(b);
            float X0 = x0 - Reach(SceneryPlan.West), X1 = x1 + Reach(SceneryPlan.East);
            float Z0 = z0 - Reach(SceneryPlan.South), Z1 = z1 + Reach(SceneryPlan.North);
            for (int pass = 0; pass < 2; pass++)
            {
                float step = pass == 0 ? 3f : 5f;   // denser near the map, sparser past 35 m
                int ni = Mathf.CeilToInt((X1 - X0) / step), nj = Mathf.CeilToInt((Z1 - Z0) / step);
                for (int j = 0; j < nj; j++)
                    for (int i = 0; i < ni; i++)
                    {
                        var r = new System.Random(Ground.Hash(i * 7 + pass, j * 13 + seed % 1009));
                        float x = X0 + (i + (float)r.NextDouble()) * step, z = Z0 + (j + (float)r.NextDouble()) * step;
                        float d = Dist(x, z);
                        if (d < Seam + 1f || (pass == 0) != (d < Near)) continue;
                        if (Wet(x, z, d) || Road(x, z, d) || Road(x + 1f, z, d) || Road(x - 1f, z, d) || Road(x, z + 1f, d) || Road(x, z - 1f, d)) continue;
                        float shore = Shore(x, z, d);
                        string kind = Pick(r, x, z, d, z < z0 && d < SouthLow, shore);
                        if (kind == null) continue;
                        bool tree = kind == "far_pine" || kind == "far_tree";
                        // About the height of the map's own trees near it, a little taller far out.
                        float scale = tree ? (d < Near ? 0.55f : 0.7f) + 0.3f * (float)r.NextDouble() : kind == "tent" ? 0.75f : 1f;
                        float y = Height(x, z, d, false, false, shore);
                        if (!tree && !Level(x, z, d, shore)) continue;
                        Matrix4x4 at = Matrix4x4.TRS(new Vector3(x, y - 0.05f, z), Quaternion.Euler(0f, (float)r.NextDouble() * 360f, 0f), Vector3.one * scale);
                        Props.Append(kind, r.Next(), b, at);
                        for (int s = 0; s < b.Length; s++)
                            if (b[s].Count > MeshKit.MaxVertices) { Dress.Emit(b, holder, owned); break; }
                    }
            }
            Dress.Emit(b, holder, owned);
        }

        /// <summary>Ground flat enough to stand a built thing on (a tent on a slope floats on one side).</summary>
        private static bool Level(float x, float z, float d, float shore)
        {
            float hx = Height(x + 1f, z, Dist(x + 1f, z), false, false, shore) - Height(x - 1f, z, Dist(x - 1f, z), false, false, shore);
            float hz = Height(x, z + 1f, Dist(x, z + 1f), false, false, shore) - Height(x, z - 1f, Dist(x, z - 1f), false, false, shore);
            return Mathf.Abs(hx) + Mathf.Abs(hz) < 0.6f;
        }

        /// <summary>A kind for this spot, or null. The south band near the map holds nothing taller than 2 m.</summary>
        private static string Pick(System.Random r, float x, float z, float d, bool southLow, float shore)
        {
            double roll = r.NextDouble();
            if (southLow)
            {
                if (theme == "festival") return roll < 0.10 ? "tent" : roll < 0.14 ? "barrel" : null;
                if (theme == "coast" && shore < 0.99f) return roll < 0.08 ? "reeds" : roll < 0.13 ? "rock" : null;
                if (theme == "meadow") return roll < 0.15 ? "flowers" : roll < 0.22 ? "bush" : null;
                if (theme == "homestead") return roll < 0.05 ? "bush" : null;
                return roll < 0.25 ? "bush" : roll < 0.3 ? "rock" : null;
            }
            bool far = d >= Near;
            switch (theme)
            {
                case "homestead":
                    if (z > z1 + 20f) return roll < 0.55 ? "far_pine" : roll < 0.75 ? "far_tree" : null;
                    return roll < 0.05 ? "far_tree" : roll < 0.07 ? "bush" : null;
                case "greenvale":
                    return roll < 0.5 ? "far_pine" : roll < 0.75 ? "far_tree" : roll < 0.8 ? "bush" : null;
                case "meadow":
                    if (far) return roll < 0.3 ? "far_tree" : roll < 0.5 ? "far_pine" : null;
                    return roll < 0.05 ? "far_tree" : roll < 0.18 ? "flowers" : roll < 0.23 ? "bush" : null;
                case "coast":
                    if (shore < 0.99f) return roll < 0.08 ? "reeds" : roll < 0.14 ? "rock" : null;
                    return roll < 0.35 ? "far_pine" : roll < 0.42 ? "far_tree" : null;
                case "festival":
                    if (d >= 6f && d < 18f) return roll < 0.12 ? "tent" : roll < 0.2 ? "flag" : roll < 0.22 ? "wagon" : roll < 0.26 ? "barrel" : null;
                    if (far) return roll < 0.3 ? "far_pine" : roll < 0.4 ? "far_tree" : null;
                    return roll < 0.05 ? "far_tree" : null;
                default:
                    return roll < 0.15 ? "far_pine" : roll < 0.3 ? "far_tree" : null;
            }
        }

        /// <summary>Low hedge boxes along about half of the field edges within 30 m of the map.</summary>
        private static void Hedgerows(B[] b)
        {
            B f = b[(int)MatKind.Foliage];
            f.Reset();
            f.AoMin = 1f;
            float minD = theme == "festival" ? 18f : Seam + 1f;
            int i0 = Mathf.FloorToInt(-30f / FieldW) - 1, i1 = Mathf.CeilToInt((x1 - x0 + 30f) / FieldW) + 1;
            int j0 = Mathf.FloorToInt(-30f / FieldH) - 1, j1 = Mathf.CeilToInt((z1 - z0 + 30f) / FieldH) + 1;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float fx = x0 + i * FieldW, fz = z0 + j * FieldH;
                    for (int edge = 0; edge < 2; edge++)
                    {
                        if ((Ground.Hash(i * 3 + edge + seed % 89, j * 5) & 1) == 0) continue;
                        int n = Mathf.RoundToInt((edge == 0 ? FieldW : FieldH) / Cell);
                        for (int s = 0; s < n; s++)
                        {
                            float x = edge == 0 ? fx + (s + 0.5f) * Cell : fx, z = edge == 0 ? fz : fz + (s + 0.5f) * Cell;
                            float d = Dist(x, z);
                            if (d < minD || d > 30f || (theme == "homestead" && z > z1 + 20f)) continue;
                            if (Wet(x, z, d) || Road(x, z, d)) continue;
                            float y = Height(x, z, d, false, false, Shore(x, z, d));
                            Color32 leaf = Palette.Shade(Palette.LeafDark, 0.95f + 0.1f * Ground.Noise(x, z));
                            Vector3 size = edge == 0 ? new Vector3(Cell + 0.02f, 0.75f, 0.55f) : new Vector3(0.55f, 0.75f, Cell + 0.02f);
                            f.Box(new Vector3(x, y + 0.3f, z), size, Palette.Shade(leaf, 0.85f), leaf, false);
                        }
                    }
                }
        }
    }
}
