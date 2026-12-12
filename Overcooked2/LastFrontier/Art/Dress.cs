using System;
using System.Collections.Generic;
using System.Globalization;
using LastFrontier.Game;
using UnityEngine;
using Object = UnityEngine.Object;
using B = LastFrontier.Art.MeshKit.Builder;

namespace LastFrontier.Art
{
    /// <summary>Dresses a Frontier scene once it is bound: ground and water, props at prop markers, station dressings.</summary>
    public static class Dress
    {
        private const string RootName = "LF_Art";
        private const float Chunk = 12f;
        private static readonly List<KeyValuePair<GameObject, string>> s_gated = new List<KeyValuePair<GameObject, string>>();

        /// <summary>Every machine: the upgrade models (more tables, decor, the pizza oven) stand in the room once bought.</summary>
        public static void Gates(Core.World w)
        {
            for (int i = 0; i < s_gated.Count; i++)
            {
                GameObject go = s_gated[i].Key;
                if (go == null) continue;
                string gate = s_gated[i].Value;
                int tier = 1, cut = gate.Length;
                while (cut > 0 && char.IsDigit(gate[cut - 1])) cut--;
                if (cut < gate.Length) int.TryParse(gate.Substring(cut), out tier);
                bool on = Core.Upgrades.Level(w, gate.Substring(0, cut)) >= tier;
                if (go.activeSelf != on) go.SetActive(on);
            }
        }

        public static void Scene(List<Marker> all)
        {
            try
            {
                if (all == null) return;
                Mats.RetryFallbacks();
                GameObject old = GameObject.Find(RootName);
                if (old != null) Object.DestroyImmediate(old);
                Transform root = Root();
                root.GetComponent<ArtTicker>().DriveWind = Object.FindObjectOfType<MaterialTimeController>() == null;

                Ground.Build(all);
                Scenery.Build(all);
                s_gated.Clear();

                var chunks = new Dictionary<long, B[]>();
                var holder = new GameObject("LF_Props");
                holder.transform.SetParent(root, false);
                var owned = holder.AddComponent<OwnedAssets>();
                int props = 0, unknown = 0, dressed = 0;
                foreach (Marker m in all)
                {
                    if (m == null || m.t == null) continue;
                    try
                    {
                        if (m.kind == "prop" && (m.id ?? "").Split('|')[0].IndexOf('@') > 0)
                        {
                            // kind@upgradeN: shown once that upgrade has N tiers (more tables, decor, the pizza oven).
                            string[] gate = m.id.Split('|')[0].Split('@');
                            GameObject go = Props.Make(gate[0], Seed(m.t.name));
                            go.transform.SetParent(holder.transform, false);
                            go.transform.position = m.t.position;
                            go.transform.rotation = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                            go.SetActive(false);
                            s_gated.Add(new KeyValuePair<GameObject, string>(go, gate[1]));
                            props++;
                        }
                        else if (m.kind == "prop")
                        {
                            string[] parts = (m.id ?? "").Split('|');
                            Vector3 pos = m.t.position;
                            Matrix4x4 at = Matrix4x4.TRS(pos, Quaternion.Euler(0f, m.t.eulerAngles.y, 0f), Vector3.one);
                            if (Props.Append(parts[0], Seed(m.t.name), Bucket(chunks, pos, holder.transform, owned), at)) props++;
                            else
                            {
                                unknown++;
                                Plugin.Log.LogWarning("Last Frontier: không biết đạo cụ \"" + parts[0] + "\" (" + m.t.name + ").");
                            }
                        }
                        else if (m.station != null && Station(m, chunks, holder.transform, owned)) dressed++;
                    }
                    catch (Exception e)
                    {
                        Plugin.Fail("Dress.Marker", e);
                    }
                }
                foreach (B[] b in chunks.Values) Emit(b, holder.transform, owned);
                Plugin.Log.LogInfo("Last Frontier: trang trí " + props + " đạo cụ, " + dressed + " trạm" + (unknown > 0 ? ", " + unknown + " đạo cụ lạ" : "") + ".");
            }
            catch (Exception e)
            {
                Plugin.Fail("Dress.Scene", e);
            }
        }

        /// <summary>The scene's art root (created on demand; it dies with the scene).</summary>
        internal static Transform Root()
        {
            GameObject go = GameObject.Find(RootName);
            if (go == null)
            {
                go = new GameObject(RootName);
                go.AddComponent<ArtTicker>();
                go.AddComponent<OwnedAssets>();
            }
            return go.transform;
        }

        internal static ArtTicker Ticker()
        {
            return Root().GetComponent<ArtTicker>();
        }

        private static bool Station(Marker m, Dictionary<long, B[]> chunks, Transform holder, OwnedAssets owned)
        {
            Vector3 center, size;
            float top;
            int seed = Seed(m.t.name);
            switch (m.kind)
            {
                case "plot":
                    // Bare soil until Stations.Refresh shows the real crop; never overwrite a look it already set.
                    if (!Crops.PlotLook.Of(m.station).Ready) Crops.SetPlot(m.station, "", 0, 1.0);
                    return true;
                case "crate":
                {
                    if (m.id == null || !m.id.StartsWith("shop.", StringComparison.Ordinal)) return false;
                    // The shop row: each crate under the market's awning, so the row reads as one stall.
                    Footprint(m.station, out center, out size, out top);
                    Props.Append("stall_frame", seed, Bucket(chunks, center, holder, owned), Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), new Vector3(size.x, top - center.y, size.z));
                    return true;
                }
                case "menu":
                {
                    // The menu board: a wooden host stand with a chalkboard of today's dishes rising from its back edge.
                    Footprint(m.station, out center, out size, out top);
                    Quaternion q = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                    Vector3 at = new Vector3(center.x, top, center.z);
                    Props.Append("menu_board", seed, Bucket(chunks, at, holder, owned), Matrix4x4.TRS(at, q, Vector3.one));
                    Cover(m.station, "LF_Menu", seed, CoverStyle.Planks);
                    return true;
                }
                case "sign":
                case "travel":
                case "contract":
                case "landmark":
                case "goals":
                case "catering":
                case "stage":
                case "map":
                {
                    Footprint(m.station, out center, out size, out top);
                    bool sign = m.kind != "travel";
                    // On the counter's own back edge: the generator turns each stub's +Z away from its walkable side.
                    Quaternion q = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                    Vector3 at = center + q * new Vector3(sign ? -size.x * 0.5f + 0.06f : size.x * 0.5f - 0.1f, 0f, size.z * 0.5f - 0.06f);
                    Props.Append(m.kind == "map" ? "map_board" : sign ? "sign_board" : "signpost", seed, Bucket(chunks, at, holder, owned), Matrix4x4.TRS(at, q, Vector3.one));
                    return true;
                }
                case "store":
                {
                    // A stall with its awning at the back; crates on the general store, logs on the builder's.
                    Footprint(m.station, out center, out size, out top);
                    Quaternion q = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                    B[] into = Bucket(chunks, center, holder, owned);
                    bool goods = m.id == "goods";
                    Props.Append("stall_frame", seed, into, Matrix4x4.TRS(center, q, Vector3.one), new Vector3(size.x, top - center.y, size.z));
                    Vector3 side = new Vector3(center.x, top, center.z) + q * new Vector3(size.x * 0.5f - 0.3f, 0f, size.z * 0.5f - 0.3f);
                    Props.Append(goods ? "crate_stack" : "log", seed, into, Matrix4x4.TRS(side, q, Vector3.one * 0.5f));
                    Cover(m.station, "LF_Store", seed, goods ? CoverStyle.Cloth : CoverStyle.Planks);
                    return true;
                }
                case "sell":
                {
                    Footprint(m.station, out center, out size, out top);
                    Props.Append("stall_frame", seed, Bucket(chunks, center, holder, owned), Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), new Vector3(size.x, top - center.y, size.z));
                    Cover(m.station, "LF_Stall", seed, CoverStyle.Cloth);
                    return true;
                }
                case "work":
                {
                    Footprint(m.station, out center, out size, out top);
                    Vector3 foot = new Vector3(size.x, top - center.y, size.z);
                    B[] into = Bucket(chunks, center, holder, owned);
                    // Side props stand at half size on the counter's own back corner (beside it they landed on the next tile).
                    Quaternion q = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                    Vector3 side = new Vector3(center.x, top, center.z) + q * new Vector3(size.x * 0.5f - 0.25f, 0f, size.z * 0.5f - 0.25f);
                    Matrix4x4 sideAt = Matrix4x4.TRS(side, q, Vector3.one * 0.5f);
                    switch (m.id)
                    {
                        case "mill":
                            Props.Append("mill_frame", seed, into, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), foot);
                            Cover(m.station, "LF_Mill", seed, CoverStyle.Planks);
                            return true;
                        case "dairy":
                            Props.Append("churn", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Dairy", seed, CoverStyle.Planks);
                            return true;
                        case "coop":   // the hen house and the hens are map props around it; the nest is the counter's own
                            Props.Append("nest", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Coop", seed, CoverStyle.Planks);
                            return true;
                        case "barn":
                            Props.Append("hay_bale", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Barn", seed, CoverStyle.Planks);
                            return true;
                        case "compost":
                            Props.Append("compost_frame", seed, into, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), foot);
                            Cover(m.station, "LF_Compost", seed, CoverStyle.Earth);
                            return true;
                        case "bakery":   // the dough oven: brick, with a small oven on the back corner
                            Props.Append("oven", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Bakery", seed, CoverStyle.Brick);
                            return true;
                        case "buns":
                            Props.Append("bun_basket", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Buns", seed, CoverStyle.Planks);
                            return true;
                        case "jam":
                        case "pickle":
                        case "dryer":
                            Props.Append(m.id == "jam" ? "jampot" : m.id == "pickle" ? "crock" : "rack", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_" + m.id, seed, CoverStyle.Planks);
                            return true;
                        case "sty":   // the pigs are map props, shown once the pen is built
                            Props.Append("trough", seed, Bucket(chunks, side, holder, owned), sideAt);
                            Cover(m.station, "LF_Sty", seed, CoverStyle.Earth);
                            return true;
                    }
                    return false;
                }
                case "intake":
                case "unload":
                {
                    if (m.id == "yard")
                    {
                        Cover(m.station, "LF_Woodpile", seed, CoverStyle.Bark);
                        return true;
                    }
                    if (m.id == "pantry" || m.id == "cold")
                    {
                        // The pantry's shelf of jars, the cold room's ice and fish, on the counter's back corner.
                        Footprint(m.station, out center, out size, out top);
                        Quaternion q = Quaternion.Euler(0f, m.t.eulerAngles.y, 0f);
                        Vector3 side = new Vector3(center.x, top, center.z) + q * new Vector3(size.x * 0.5f - 0.25f, 0f, size.z * 0.5f - 0.25f);
                        bool cold = m.id == "cold";
                        Props.Append(cold ? "ice_chest" : "pantry_shelf", seed, Bucket(chunks, side, holder, owned), Matrix4x4.TRS(side, q, Vector3.one * 0.5f));
                        Cover(m.station, cold ? "LF_Cold" : "LF_Pantry", seed, cold ? CoverStyle.Frost : CoverStyle.Planks);
                        return true;
                    }
                    if (m.id != "cargo") return false;
                    Footprint(m.station, out center, out size, out top);
                    Props.Append("wagon_frame", seed, Bucket(chunks, center, holder, owned), Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), new Vector3(size.x, top - center.y, size.z));
                    Cover(m.station, "LF_Wagon", seed, CoverStyle.Planks);
                    return true;
                }
            }
            return false;
        }

        // ---- shared helpers (Crops and Ground use them too) ----

        internal enum CoverStyle { Planks, Earth, Bark, Cloth, Frost, Brick }

        /// <summary>
        /// World footprint of a station: center at its ground, size (x, height to the top, z), top = counter top
        /// (the attach point when there is one). Items on it and our own LF_ children are ignored.
        /// </summary>
        internal static void Footprint(GameObject st, out Vector3 center, out Vector3 size, out float top)
        {
            Transform attach = null;
            AttachStation a = st.GetComponentInChildren<AttachStation>(true);
            if (a != null) attach = a.m_attachPoint;
            var bounds = new Bounds();
            bool any = false;
            foreach (Renderer r in st.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.gameObject.activeInHierarchy) continue;
                if (Skipped(r.transform, st.transform, attach)) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            Vector3 p = st.transform.position;
            float ground = any ? bounds.min.y : p.y;
            center = any ? new Vector3(bounds.center.x, ground, bounds.center.z) : p;
            size = any ? bounds.size : new Vector3(1.2f, 0.9f, 1.2f);
            if (size.x < 0.6f || size.x > 1.6f) size.x = 1.2f;
            if (size.z < 0.6f || size.z > 1.6f) size.z = 1.2f;
            top = attach != null ? attach.position.y : (any ? bounds.max.y : ground + 0.9f);
            if (top - ground < 0.3f || top - ground > 2f) top = ground + 0.9f;
            size.y = top - ground;
        }

        private static bool Skipped(Transform t, Transform stop, Transform attach)
        {
            for (Transform p = t; p != null && p != stop; p = p.parent)
            {
                if (p == attach) return true;
                if (p.name.StartsWith("LF_", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>A child of the station at a world point with world-aligned axes (our meshes are built world-aligned).</summary>
        internal static Transform Child(GameObject st, string name, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(st.transform, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            return go.transform;
        }

        /// <summary>Hides the vanilla counter's sides under a dressed block (Usable material, so it glows with the station).</summary>
        internal static Transform Cover(GameObject st, string name, int seed, CoverStyle style)
        {
            Transform old = st.transform.Find(name);
            if (old != null) return old;
            Vector3 center, size;
            float top;
            Footprint(st, out center, out size, out top);
            Transform t = Child(st, name, center);
            var b = new B();
            Block(b, size.x * 0.5f, size.z * 0.5f, top - center.y, style, new System.Random(seed), true);
            Mesh mesh = b.Build(name);
            t.gameObject.AddComponent<OwnedAssets>().Items.Add(mesh);
            Props.Renderer(t, name + "_Usable", mesh, (int)MatKind.Usable);
            RefreshHighlight(st);
            return t;
        }

        /// <summary>Block around a counter: four dressed sides from the ground to just over its top, and a rim; withTop also
        /// lays the style's own top inside the rim (station covers; plots and forage nodes draw their own).</summary>
        internal static void Block(B b, float hx, float hz, float top, CoverStyle style, System.Random r, bool withTop = false)
        {
            b.AoTo = 0.35f;
            const float T = 0.035f;
            float h = top + 0.02f;
            float ex = hx + T * 0.5f + 0.008f, ez = hz + T * 0.5f + 0.008f;
            if (style != CoverStyle.Bark && style != CoverStyle.Cloth)
            {
                int rows = style == CoverStyle.Earth ? 3 : style == CoverStyle.Brick ? 5 : 4;
                for (int i = 0; i < rows; i++)
                {
                    float y0 = h * i / rows, y1 = h * (i + 1) / rows, ym = (y0 + y1) * 0.5f, hh = y1 - y0 - 0.008f;
                    Color32 c = style == CoverStyle.Planks ? Palette.Vary(i % 2 == 0 ? Palette.Wood : Palette.WoodLight, r, 0.06f)
                        : style == CoverStyle.Frost ? Palette.Vary(Palette.Mix(i % 2 == 0 ? Palette.Water : Palette.Glass, Palette.FlowerWhite, 0.45f), r, 0.04f)
                        : style == CoverStyle.Brick ? Palette.Vary(Palette.Shade(Palette.Barn, i % 2 == 0 ? 0.88f : 1f), r, 0.06f)
                        : Palette.Vary(Palette.Mix(Palette.SoilWet, Palette.Soil, (float)i / rows), r, 0.05f);
                    b.Box(new Vector3(0f, ym, -ez), new Vector3(2f * ex, hh, T), c);
                    b.Box(new Vector3(0f, ym, ez), new Vector3(2f * ex, hh, T), c);
                    b.Box(new Vector3(-ex, ym, 0f), new Vector3(T, hh, 2f * ez), c);
                    b.Box(new Vector3(ex, ym, 0f), new Vector3(T, hh, 2f * ez), c);
                }
            }
            else
            {
                // Vertical strips: bark of a big stump, or the striped cloth skirt of a market stall.
                float w = 0.2f;
                int nx = Mathf.Max(1, Mathf.RoundToInt(2f * ex / w)), nz = Mathf.Max(1, Mathf.RoundToInt(2f * ez / w));
                for (int i = 0; i < nx; i++)
                {
                    float x = -ex + (i + 0.5f) * 2f * ex / nx, sw = 2f * ex / nx;
                    b.Box(new Vector3(x, h * 0.5f, -ez), new Vector3(sw, h, T), Strip(style, i, r));
                    b.Box(new Vector3(x, h * 0.5f, ez), new Vector3(sw, h, T), Strip(style, i + 1, r));
                }
                for (int i = 0; i < nz; i++)
                {
                    float z = -ez + (i + 0.5f) * 2f * ez / nz, sw = 2f * ez / nz;
                    b.Box(new Vector3(-ex, h * 0.5f, z), new Vector3(T, h, sw), Strip(style, i, r));
                    b.Box(new Vector3(ex, h * 0.5f, z), new Vector3(T, h, sw), Strip(style, i + 1, r));
                }
            }
            Color32 rim = style == CoverStyle.Earth ? Palette.Grass
                : style == CoverStyle.Bark ? Palette.Bark
                : style == CoverStyle.Frost ? Palette.FlowerWhite
                : style == CoverStyle.Brick ? Palette.StoneDark : Palette.WoodDark;
            const float W = 0.07f;
            float y = h + 0.012f;
            b.Box(new Vector3(0f, y, -ez + W * 0.5f - T * 0.5f), new Vector3(2f * ex + T, 0.045f, W), Palette.Shade(rim, 0.9f), rim, false);
            b.Box(new Vector3(0f, y, ez - W * 0.5f + T * 0.5f), new Vector3(2f * ex + T, 0.045f, W), Palette.Shade(rim, 0.9f), rim, false);
            b.Box(new Vector3(-ex + W * 0.5f - T * 0.5f, y, 0f), new Vector3(W, 0.045f, 2f * ez - 2f * W), Palette.Shade(rim, 0.9f), rim, false);
            b.Box(new Vector3(ex - W * 0.5f + T * 0.5f, y, 0f), new Vector3(W, 0.045f, 2f * ez - 2f * W), Palette.Shade(rim, 0.9f), rim, false);
            // The top inside the rim, a hair over the counter's own: seen from the game's camera it is what tells a pantry,
            // an oven or a nest box apart from a plain kitchen counter. Items still sit on the counter's attach point.
            float ix = ex - W + T * 0.5f, iz = ez - W + T * 0.5f, ty = top + 0.004f;
            if (!withTop) { }
            else if (style == CoverStyle.Planks)
                for (int i = 0; i < 3; i++)
                {
                    float z0 = -iz + 2f * iz * i / 3f, z1 = -iz + 2f * iz * (i + 1) / 3f;
                    b.Box(new Vector3(0f, ty, (z0 + z1) * 0.5f), new Vector3(2f * ix, 0.012f, z1 - z0 - 0.012f), Palette.Vary(i % 2 == 0 ? Palette.WoodLight : Palette.Wood, r, 0.05f));
                }
            else
            {
                Color32 face = style == CoverStyle.Earth ? Palette.Soil
                    : style == CoverStyle.Bark ? Palette.Mix(Palette.WoodLight, Palette.Hay, 0.3f)
                    : style == CoverStyle.Cloth ? Palette.Canvas
                    : style == CoverStyle.Frost ? Palette.Mix(Palette.Glass, Palette.FlowerWhite, 0.55f)
                    : Palette.Mix(Palette.Barn, Palette.Carrot, 0.35f);   // terracotta hearth
                b.Box(new Vector3(0f, ty, 0f), new Vector3(2f * ix, 0.012f, 2f * iz), Palette.Vary(face, r, 0.03f));
            }
            if (style != CoverStyle.Planks) return;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(new Vector3(ex * x, (h + 0.1f) * 0.5f, ez * z), new Vector3(0.09f, h + 0.1f, 0.09f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
        }

        private static Color32 Strip(CoverStyle style, int i, System.Random r)
        {
            if (style == CoverStyle.Cloth) return i % 2 == 0 ? Palette.Awning : Palette.Canvas;
            return Palette.Vary(i % 3 == 0 ? Palette.Shade(Palette.Bark, 0.85f) : Palette.Bark, r, 0.07f);
        }

        /// <summary>Lets the station's interaction highlight pick up renderers we added under it.</summary>
        internal static void RefreshHighlight(GameObject st)
        {
            ClientAnticipateInteractionHighlight h = st.GetComponent<ClientAnticipateInteractionHighlight>();
            if (h == null) h = st.GetComponentInParent<ClientAnticipateInteractionHighlight>();
            if (h == null) return;
            try
            {
                h.RebuildHighlightMaterials();
            }
            catch (Exception e)
            {
                Plugin.Fail("Dress.Highlight", e);
            }
        }

        /// <summary>Stable per-name seed (string.GetHashCode differs between runtimes).</summary>
        internal static int Seed(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                if (s != null)
                    foreach (char c in s) h = (h ^ c) * 16777619;
                return h & 0x7fffffff;
            }
        }

        internal static bool ParseSize(string s, out float w, out float h)
        {
            w = h = 0f;
            if (string.IsNullOrEmpty(s)) return false;
            string[] p = s.ToLowerInvariant().Split('x');
            if (p.Length != 2) return false;
            return float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w)
                && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h)
                && w > 0f && h > 0f;
        }

        private static B[] Bucket(Dictionary<long, B[]> chunks, Vector3 pos, Transform holder, OwnedAssets owned)
        {
            long key = ((long)Mathf.FloorToInt(pos.x / Chunk) << 32) ^ (uint)Mathf.FloorToInt(pos.z / Chunk);
            B[] b;
            if (!chunks.TryGetValue(key, out b))
            {
                b = Props.NewBuilders();
                chunks[key] = b;
            }
            for (int i = 0; i < b.Length; i++)
                if (b[i].Count > MeshKit.MaxVertices)
                {
                    Emit(b, holder, owned);
                    break;
                }
            return b;
        }

        /// <summary>One renderer per non-empty slot builder; the builders are cleared for reuse.</summary>
        internal static void Emit(B[] b, Transform holder, OwnedAssets owned)
        {
            for (int i = 0; i < b.Length; i++)
            {
                if (b[i].Count == 0) continue;
                Mesh mesh = b[i].Build("chunk_" + Props.SlotName(i));
                owned.Items.Add(mesh);
                Props.Renderer(holder, "LF_" + Props.SlotName(i), mesh, i);
                b[i].Clear();
            }
        }
    }

    /// <summary>Destroys runtime meshes with the object that shows them (scene unload does not free them).</summary>
    internal sealed class OwnedAssets : MonoBehaviour
    {
        public readonly List<Object> Items = new List<Object>();

        private void OnDestroy()
        {
            foreach (Object o in Items)
                if (o != null) Destroy(o);
            Items.Clear();
        }
    }

    /// <summary>Per-frame cosmetic motion for the scene's art: plant wind when the scene has no time driver, water bob.</summary>
    internal sealed class ArtTicker : MonoBehaviour
    {
        public bool DriveWind;
        public readonly List<Transform> Water = new List<Transform>();
        public readonly List<Transform> Spin = new List<Transform>();   // bee swarms: turn and bob
        private float _time;

        private void Update()
        {
            try
            {
                float dt = Time.deltaTime;
                if (dt <= 0f) return;
                _time += dt;
                // The plant shader sways by the global _ControlledTime, which only the game's MaterialTimeController advances.
                if (DriveWind) Shader.SetGlobalFloat("_ControlledTime", _time);
                // Level time, not _time: the scenery's own ticker must bob its sea in phase with the map's.
                float bob = Mathf.Sin(Time.timeSinceLevelLoad * 0.8f) * 0.012f;
                for (int i = 0; i < Water.Count; i++)
                    if (Water[i] != null) Water[i].localPosition = new Vector3(0f, bob, 0f);
                for (int i = 0; i < Spin.Count; i++)
                {
                    Transform t = Spin[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    t.Rotate(0f, dt * 240f, 0f, Space.World);
                    Vector3 p = t.localPosition;
                    t.localPosition = new Vector3(p.x, 0.15f * Mathf.Sin(_time * 7f + i), p.z);
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Art.Tick", e);
            }
        }
    }
}
