using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using B = LastFrontier.Art.MeshKit.Builder;

namespace LastFrontier.Art
{
    /// <summary>
    /// Procedural "frontier storybook" props at Overcooked scale (a counter is 1.2 m, a chef about 1.3 m).
    /// Props write into one builder per material slot, so a whole marker batch merges into a few renderers.
    /// </summary>
    public static class Props
    {
        /// <summary>Builder slots: the MatKind values, then Glow (Mats.Glow).</summary>
        public const int Glow = 5;
        public const int Slots = 6;

        private static readonly Dictionary<string, Mesh[]> s_made = new Dictionary<string, Mesh[]>();

        /// <summary>A standalone prop (meshes cached per kind and seed); no colliders. Unknown kind → small magenta cube.</summary>
        public static GameObject Make(string kind, int seed)
        {
            string key = kind + "|" + seed;
            Mesh[] meshes;
            if (!s_made.TryGetValue(key, out meshes) || !Alive(meshes))
            {
                B[] b = NewBuilders();
                Append(kind, seed, b, Matrix4x4.identity);
                meshes = new Mesh[Slots];
                for (int i = 0; i < Slots; i++)
                {
                    if (b[i].Count == 0) continue;
                    meshes[i] = b[i].Build("prop_" + kind + "_" + i);
                    meshes[i].hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                s_made[key] = meshes;
            }
            var go = new GameObject("LF_prop_" + kind);
            for (int i = 0; i < Slots; i++)
                if (meshes[i] != null) Renderer(go.transform, "LF_" + SlotName(i), meshes[i], i);
            return go;
        }

        /// <summary>Appends a prop placed by `at` into the slot builders; false (and a magenta cube) for an unknown kind.</summary>
        public static bool Append(string kind, int seed, B[] into, Matrix4x4 at)
        {
            return Append(kind, seed, into, at, new Vector3(1.2f, 0.9f, 1.2f));
        }

        /// <summary>foot = (width, counter top height, depth) for the station dressings (stall_frame, wagon_frame).</summary>
        internal static bool Append(string kind, int seed, B[] into, Matrix4x4 at, Vector3 foot)
        {
            var k = new Kit(into, at, seed);
            switch (kind)
            {
                case "tree": k.Organic(); Tree(k); return true;
                case "pine": k.Organic(); Pine(k); return true;
                case "far_pine": k.Organic(); FarPine(k); return true;   // scenery past the map edge: low detail
                case "far_tree": k.Organic(); FarTree(k); return true;
                case "tent": Tent(k); return true;
                case "flag": Flag(k); return true;
                case "bush": k.Organic(); Bush(k, Vector3.zero, 1f, false, false); return true;
                case "berrybush": k.Organic(); Bush(k, Vector3.zero, 1f, true, true); return true;
                case "rock": k.Organic(); Rock(k); return true;
                case "fence": Fence(k); return true;
                case "hedge": Hedge(k); return true;
                case "log": Log(k, Vector3.zero, 1.1f, 0.2f); return true;   // no random turn: bridge logs run along the walk (yaw_of)
                case "reeds": k.Organic(); Reeds(k, false); return true;
                case "cattails": k.Organic(); Reeds(k, true); return true;
                case "flowers": k.Organic(); Flowers(k); return true;
                case "stall": Stall(k); return true;
                case "wagon": Wagon(k); return true;
                case "well": Well(k); return true;
                case "signpost": Signpost(k); return true;
                case "sign_board": SignBoard(k); return true;
                case "lamp": Lamp(k); return true;
                case "barrel": k.Organic(); Barrel(k, Vector3.zero, 1f); return true;
                case "crate_stack": Crates(k); return true;
                case "table": Table(k); return true;
                case "chair": Chair(k); return true;
                case "wall": Wall(k, false); return true;
                case "wall_window": Wall(k, true); return true;
                case "door_frame": Door(k); return true;
                case "roof_edge": Roof(k); return true;
                case "mushrooms": k.Organic(); Mushrooms(k, Vector3.zero, 0.3f, 1f, true); return true;
                case "dock": Dock(k); return true;
                case "stall_frame": StallFrame(k, foot); return true;
                case "wagon_frame": WagonFrame(k, foot); return true;
                case "chicken": Chicken(k); return true;
                case "cow": Cow(k); return true;
                case "mill_frame": MillFrame(k, foot); return true;
                case "churn": Churn(k); return true;
                case "henhouse": Henhouse(k); return true;
                case "compost_frame": CompostFrame(k, foot); return true;
                case "oven": Oven(k); return true;
                case "sprinkler": Sprinkler(k); return true;
                case "icebox": IceBox(k); return true;
                case "rod": FishingRod(k); return true;
                case "seedbed": SeedBed(k); return true;
                case "planter": Planter(k); return true;
                case "pig": Pig(k); return true;
                case "jampot": JamPot(k); return true;
                case "crock": Crock(k); return true;
                case "rack": DryingRack(k); return true;
                case "wreck": k.at *= Matrix4x4.Scale(new Vector3(1f, 1f, 0.55f)); Wreck(k); return true;   // the 2.2 m keel fits its one walled tile
                case "map_board": MapBoard(k); return true;
            }
            k.Use(0).Box(new Vector3(0f, 0.2f, 0f), new Vector3(0.4f, 0.4f, 0.4f), Palette.Magenta);
            return false;
        }

        internal static B[] NewBuilders()
        {
            var b = new B[Slots];
            for (int i = 0; i < Slots; i++) b[i] = new B();
            return b;
        }

        internal static Material MaterialOf(int slot)
        {
            return slot == Glow ? Mats.Glow() : Mats.Get((MatKind)slot);
        }

        internal static string SlotName(int slot)
        {
            return slot == Glow ? "Glow" : ((MatKind)slot).ToString();
        }

        internal static MeshRenderer Renderer(Transform parent, string name, Mesh mesh, int slot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = MaterialOf(slot);
            if (slot == Glow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private static bool Alive(Mesh[] meshes)
        {
            bool any = false;
            foreach (Mesh m in meshes)
            {
                if ((object)m == null) continue;
                if (m == null) return false;
                any = true;
            }
            return any;
        }

        /// <summary>Per-prop state: slot builders, placement and the seeded random.</summary>
        internal sealed class Kit
        {
            public readonly B[] b;
            public Matrix4x4 at;
            public readonly System.Random r;
            public readonly int seed;

            public Kit(B[] builders, Matrix4x4 placement, int seed)
            {
                b = builders;
                at = placement;
                this.seed = seed;
                r = new System.Random(seed);
            }

            /// <summary>Organic things get a seeded yaw and ±8% size (built things keep the marker exactly).</summary>
            public void Organic()
            {
                at = at * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, F(0f, 360f), 0f), Vector3.one * F(0.92f, 1.08f));
            }

            public B Use(int slot)
            {
                B x = b[slot];
                x.Reset();
                x.Base = at;
                return x;
            }

            public B Use(MatKind k)
            {
                return Use((int)k);
            }

            public float F(float lo, float hi)
            {
                return lo + (hi - lo) * (float)r.NextDouble();
            }

            public Color32 V(Color32 c, float amount)
            {
                return Palette.Vary(c, r, amount);
            }
        }

        private static Vector3 P(float x, float y, float z)
        {
            return new Vector3(x, y, z);
        }

        // ---- nature ----

        private static void Tree(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 bark = k.V(Palette.Bark, 0.06f);
            s.Prism(Vector3.zero, 6, 0.26f, 0.16f, 0.3f, Palette.Shade(bark, 0.9f), bark, false);
            s.Prism(P(0f, 0.25f, 0f), 6, 0.16f, 0.1f, 1.45f, bark, Palette.Shade(bark, 1.12f), false);
            s.Part(P(0.05f, 1.15f, 0f), new Vector3(0f, k.F(0f, 360f), -50f), Vector3.one);
            s.Prism(Vector3.zero, 5, 0.06f, 0.035f, 0.45f, bark, bark, false);

            B f = k.Use(MatKind.Foliage);
            f.Flat = false;
            f.AoMin = 1f;
            f.Sway = 0.45f; f.SwayFrom = 1.3f; f.SwayTo = 3.1f;
            Color32 leaf = k.V(k.r.Next(4) == 0 ? Palette.LeafLight : Palette.Leaf, 0.05f);
            Color32 dark = Palette.Mix(Palette.LeafDark, leaf, 0.2f);
            int n = 3 + k.r.Next(2);
            float turn = k.F(0f, 6.28f);
            for (int i = 0; i < n; i++)
            {
                float a = turn + i * Mathf.PI * 2f / n;
                float off = k.F(0.32f, 0.48f), rr = k.F(0.55f, 0.72f);
                f.Blob(P(Mathf.Cos(a) * off, k.F(1.7f, 2.1f), Mathf.Sin(a) * off), P(rr, rr * 0.82f, rr), 1, 0.12f, k.seed + i, dark, leaf);
            }
            f.Blob(P(k.F(-0.1f, 0.1f), 2.45f, k.F(-0.1f, 0.1f)), P(0.6f, 0.52f, 0.6f), 1, 0.12f, k.seed + 17, dark, Palette.Shade(leaf, 1.08f));
        }

        private static void Pine(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.Prism(Vector3.zero, 6, 0.14f, 0.09f, 0.75f, Palette.Bark, Palette.Bark, false);
            B f = k.Use(MatKind.Foliage);
            f.AoMin = 1f;
            f.Sway = 0.35f; f.SwayFrom = 0.6f; f.SwayTo = 3.3f;
            Color32 pine = k.V(Palette.Pine, 0.05f);
            float tall = k.F(0.95f, 1.12f);
            for (int t = 0; t < 3; t++)
            {
                f.Part(Vector3.zero, k.F(0f, 360f));
                float y = (0.45f + t * 0.62f) * tall;
                f.Prism(P(0f, y, 0f), 7, 0.98f - t * 0.26f, 0f, (1.15f - t * 0.1f) * tall, Palette.Shade(pine, 0.82f), Palette.Mix(pine, Palette.PineLight, 0.8f), true);
            }
        }

        /// <summary>A distant pine, about 5 m: two five-sided cones on a stub (about 50 vertices).</summary>
        private static void FarPine(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.Prism(Vector3.zero, 4, 0.22f, 0.16f, 0.9f, Palette.Bark, Palette.Bark, false);
            B f = k.Use(MatKind.Foliage);
            f.AoMin = 1f;
            f.Sway = 0.15f; f.SwayFrom = 1f; f.SwayTo = 5f;
            Color32 pine = k.V(Palette.Pine, 0.07f);
            f.Prism(P(0f, 0.7f, 0f), 5, 1.5f, 0f, 2.6f, Palette.Shade(pine, 0.78f), Palette.Mix(pine, Palette.PineLight, 0.6f), false);
            f.Prism(P(0f, 2.3f, 0f), 5, 1.05f, 0f, 2.7f, Palette.Shade(pine, 0.85f), Palette.Mix(pine, Palette.PineLight, 0.85f), false);
        }

        /// <summary>A distant broadleaf, about 4.5 m: one soft crown on a trunk (about 40 vertices).</summary>
        private static void FarTree(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            Color32 bark = k.V(Palette.Bark, 0.06f);
            s.Prism(Vector3.zero, 4, 0.24f, 0.14f, 2f, Palette.Shade(bark, 0.85f), bark, false);
            B f = k.Use(MatKind.Foliage);
            f.Flat = false;
            f.AoMin = 1f;
            f.Sway = 0.15f; f.SwayFrom = 1.5f; f.SwayTo = 4.5f;
            Color32 leaf = k.V(k.r.Next(3) == 0 ? Palette.LeafLight : Palette.Leaf, 0.06f);
            float rr = k.F(1.3f, 1.6f);
            f.Blob(P(0f, 3.1f, 0f), P(rr, rr * 0.85f, rr), 0, 0.15f, k.seed, Palette.Mix(Palette.LeafDark, leaf, 0.3f), leaf);
        }

        /// <summary>A pitched tent, 2.4 m wide and 2 m tall, its roof in a colour picked by the seed, a door flap on its +Z end.</summary>
        private static void Tent(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            // A coloured roof over canvas ends, so a crowd of tents reads as a fair, not as rocks.
            Color32[] roofs = { Palette.Awning, Palette.FlowerYellow, Palette.FlowerBlue, Palette.Canvas };
            Color32 roof = k.V(roofs[k.r.Next(roofs.Length)], 0.04f), canvas = Palette.Canvas;
            s.Extrude(new[] { new Vector2(-1.2f, 0f), new Vector2(0f, 2f), new Vector2(1.2f, 0f) }, -1.3f, 1.3f, canvas, roof);
            s.Quad(P(-0.45f, 0f, 1.31f), P(-0.08f, 1.38f, 1.31f), P(0.08f, 1.38f, 1.31f), P(0.45f, 0f, 1.31f), Palette.Shade(roof, 0.7f), false);
            s.Rod(P(0f, 2f, -1.45f), P(0f, 2f, 1.45f), 0.04f, 0.04f, 4, Palette.WoodDark, Palette.WoodDark);
        }

        /// <summary>A 3 m pole with a pennant in a colour picked by the seed.</summary>
        private static void Flag(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.Rod(Vector3.zero, P(0f, 3f, 0f), 0.05f, 0.035f, 4, Palette.WoodDark, Palette.Wood);
            Color32[] colours = { Palette.FlowerRed, Palette.FlowerYellow, Palette.FlowerBlue, Palette.FlowerPink, Palette.FlowerWhite };
            Color32 c = colours[k.r.Next(colours.Length)];
            s.Add(new[] { P(0f, 2.95f, 0f), P(0.9f, 2.7f, 0f), P(0f, 2.4f, 0f) }, new[] { c, c, c }, new[] { 0, 1, 2 }, true);
        }

        internal static void Bush(Kit k, Vector3 at, float size, bool berries, bool ripe)
        {
            B f = k.Use(MatKind.Foliage);
            f.Flat = false;
            f.AoFrom = at.y; f.AoTo = at.y + 0.5f * size; f.AoMin = 0.75f;
            f.Sway = 0.25f; f.SwayFrom = at.y + 0.1f; f.SwayTo = at.y + 0.9f * size;
            Color32 leaf = k.V(Palette.Leaf, 0.05f), dark = Palette.Shade(Palette.LeafDark, 0.95f);
            int n = 2 + k.r.Next(2);
            var centers = new Vector3[n];
            var radii = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float rr = k.F(0.32f, 0.45f) * size;
                centers[i] = at + P(k.F(-0.22f, 0.22f) * size, rr * 0.7f, k.F(-0.16f, 0.16f) * size);
                radii[i] = P(rr, rr * 0.78f, rr);
                f.Blob(centers[i], radii[i], 1, 0.1f, k.seed + i * 7, dark, leaf);
            }
            if (!berries) return;
            int count = ripe ? 10 + k.r.Next(4) : 4;
            Color32 berry = ripe ? Palette.Berry : Palette.BerryUnripe;
            for (int i = 0; i < count; i++)
            {
                int j = k.r.Next(n);
                Vector3 dir = P(k.F(-1f, 1f), k.F(0.05f, 1f), k.F(-1f, 1f)).normalized;
                float rb = (ripe ? 0.055f : 0.035f) * size;
                f.Blob(centers[j] + Vector3.Scale(dir, radii[j]) * 0.96f, P(rb, rb, rb), 0, 0.05f, k.seed + 100 + i, Palette.Shade(berry, 0.75f), berry);
            }
        }

        private static void Rock(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.TopOn = k.r.Next(2) == 0;
            s.Top = k.V(Palette.Moss, 0.05f);
            Color32 stone = k.V(Palette.Stone, 0.06f);
            float rx = k.F(0.45f, 0.7f), ry = k.F(0.3f, 0.45f), rz = k.F(0.4f, 0.6f);
            s.Blob(P(0f, ry * 0.45f, 0f), P(rx, ry, rz), 1, 0.18f, k.seed, Palette.StoneDark, stone);
            if (k.r.Next(2) == 0)
            {
                float r2 = k.F(0.18f, 0.28f);
                s.Blob(P(rx + r2 * 0.6f, r2 * 0.35f, k.F(-0.2f, 0.2f)), P(r2, r2 * 0.75f, r2), 0, 0.15f, k.seed + 1, Palette.StoneDark, stone);
            }
        }

        private static void Hedge(Kit k)
        {
            B f = k.Use(MatKind.Foliage);
            f.AoTo = 0.5f; f.AoMin = 0.75f;
            f.Sway = 0.15f; f.SwayFrom = 0.3f; f.SwayTo = 1f;
            Color32 leaf = k.V(Palette.LeafDark, 0.04f);
            f.Box(P(0f, 0.36f, 0f), P(1.18f, 0.72f, 0.56f), Palette.Shade(leaf, 0.9f), leaf, false);
            f.Flat = false;
            for (int i = 0; i < 3; i++)
                f.Blob(P(-0.4f + i * 0.4f + k.F(-0.04f, 0.04f), 0.66f, k.F(-0.03f, 0.03f)), P(0.34f, 0.28f, 0.32f), 1, 0.12f, k.seed + i, leaf, Palette.Mix(leaf, Palette.Leaf, 0.6f));
        }

        internal static void Log(Kit k, Vector3 at, float length, float radius)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0f;
            Color32 bark = k.V(Palette.Bark, 0.06f), end = k.V(Palette.WoodLight, 0.04f);
            s.Part(at + P(0f, radius, 0f), new Vector3(0f, 0f, 90f), Vector3.one);
            s.Prism(P(0f, -length * 0.5f, 0f), 8, radius, radius * 0.95f, length, bark, Palette.Shade(bark, 1.08f), false);
            s.Prism(P(0f, -length * 0.5f - 0.01f, 0f), 8, radius * 0.92f, radius * 0.92f, 0.012f, end, end, true, end);
            s.Prism(P(0f, length * 0.5f - 0.002f, 0f), 8, radius * 0.87f, radius * 0.87f, 0.012f, end, end, true, end);
            s.Part(at + P(k.F(-0.2f, 0.2f) * length, radius * 1.6f, 0f), new Vector3(k.F(-30f, 30f), 0f, k.F(-20f, 20f)), Vector3.one);
            s.Prism(Vector3.zero, 5, 0.045f, 0.03f, 0.2f, bark, bark, false);
        }

        private static void Reeds(Kit k, bool cattails)
        {
            B f = k.Use(MatKind.Foliage);
            f.AoTo = 0.3f; f.AoMin = 0.7f;
            f.Sway = 1f; f.SwayFrom = 0f; f.SwayTo = 1.15f;
            int n = 7 + k.r.Next(5);
            for (int i = 0; i < n; i++)
            {
                Vector3 root = P(k.F(-0.3f, 0.3f), 0f, k.F(-0.3f, 0.3f));
                float h = k.F(0.6f, 1.05f);
                Vector3 tip = root + P(k.F(-0.14f, 0.14f), h, k.F(-0.14f, 0.14f));
                Vector3 side = Vector3.Cross(tip - root, Vector3.up).normalized * 0.035f;
                if (side.sqrMagnitude < 1e-6f) side = P(0.035f, 0f, 0f);
                f.Blade(root, tip, side, Palette.Shade(Palette.LeafDark, 0.9f), Palette.Mix(Palette.Leaf, Palette.Hay, 0.45f));
            }
            if (!cattails) return;
            int heads = 4 + k.r.Next(3);
            for (int i = 0; i < heads; i++)
            {
                Vector3 root = P(k.F(-0.22f, 0.22f), 0f, k.F(-0.22f, 0.22f));
                float h = k.F(0.85f, 1.15f);
                f.Blade(root, root + P(0f, h, 0f), P(0.012f, 0f, 0f), Palette.LeafDark, Palette.Leaf);
                f.Prism(root + P(0f, h - 0.3f, 0f), 6, 0.04f, 0.036f, 0.2f, Palette.Bark, Palette.Shade(Palette.Bark, 1.1f), true);
            }
        }

        private static void Flowers(Kit k)
        {
            B f = k.Use(MatKind.Foliage);
            f.AoTo = 0.15f; f.AoMin = 0.8f;
            f.Sway = 0.6f; f.SwayFrom = 0f; f.SwayTo = 0.4f;
            Color32 main = Palette.Flowers[k.r.Next(Palette.Flowers.Length)];
            Color32 other = k.r.Next(2) == 0 ? Palette.FlowerWhite : Palette.Flowers[k.r.Next(Palette.Flowers.Length)];
            int n = 6 + k.r.Next(4);
            for (int i = 0; i < n; i++)
            {
                Vector3 root = P(k.F(-0.35f, 0.35f), 0f, k.F(-0.35f, 0.35f));
                float h = k.F(0.18f, 0.32f);
                f.Blade(root, root + P(0f, h, 0f), P(0.014f, 0f, 0f), Palette.LeafDark, Palette.Leaf);
                Color32 c = i % 3 == 2 ? other : main;
                f.Blob(root + P(0f, h, 0f), P(0.055f, 0.035f, 0.055f), 0, 0.1f, k.seed + i, Palette.Shade(c, 0.85f), c);
                float a = k.F(0f, 6.28f);
                f.Leaf(root, root + P(Mathf.Cos(a) * 0.14f, 0.07f, Mathf.Sin(a) * 0.14f), P(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.035f, Palette.LeafDark, Palette.Leaf);
            }
        }

        internal static void Mushrooms(Kit k, Vector3 at, float spread, float size, bool mixed)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoFrom = at.y; s.AoTo = at.y + 0.12f; s.AoMin = 0.8f;
            int n = 3 + k.r.Next(3);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = at + P(k.F(-spread, spread), 0f, k.F(-spread, spread));
                float h = k.F(0.07f, 0.15f) * size, rad = k.F(0.07f, 0.12f) * size;
                bool toad = mixed && k.r.Next(3) == 0;
                Color32 cap = toad ? Palette.Toadstool : k.V(Palette.MushroomCap, 0.07f);
                s.Prism(p, 6, rad * 0.4f, rad * 0.3f, h, Palette.Shade(Palette.Stem, 0.9f), Palette.Stem, false);
                s.Prism(p + P(0f, h * 0.85f, 0f), 7, rad, rad * 0.35f, rad * 0.6f, Palette.Shade(cap, 0.8f), cap, true, Palette.Shade(cap, 1.08f));
                if (!toad) continue;
                for (int d = 0; d < 3; d++)
                {
                    float a = k.F(0f, 6.28f);
                    s.Box(p + P(Mathf.Cos(a) * rad * 0.45f, h * 0.85f + rad * 0.5f, Mathf.Sin(a) * rad * 0.45f), P(0.02f, 0.012f, 0.02f) * size, Palette.FlowerWhite);
                }
            }
        }

        // ---- built things ----

        private static void Fence(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            // Posts are not jittered: neighbouring segments draw the same post at the same spot.
            for (int i = -1; i <= 1; i += 2)
            {
                s.Box(P(0.6f * i, 0.43f, 0f), P(0.12f, 0.86f, 0.12f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.12f), false);
            }
            for (int i = 0; i < 2; i++)
            {
                s.Part(P(0f, 0.38f + i * 0.3f, 0f), new Vector3(0f, 0f, k.F(-1.5f, 1.5f)), Vector3.one);
                s.Box(Vector3.zero, P(1.16f, 0.09f, 0.05f), k.V(Palette.Wood, 0.06f), k.V(Palette.WoodLight, 0.05f), true);
            }
        }

        private static void Stall(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.5f;
            s.Box(P(0f, 0.45f, 0f), P(1.2f, 0.9f, 0.62f), k.V(Palette.Wood, 0.04f), k.V(Palette.WoodLight, 0.04f), false);
            for (int i = 0; i < 6; i++)
                s.Box(P(-0.5f + i * 0.2f, 0.47f, -0.316f), P(0.2f, 0.7f, 0.012f), i % 2 == 0 ? Palette.Awning : Palette.Canvas);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P(0.56f * x, 1.02f, 0.27f * z), P(0.08f, 2.05f, 0.08f), Palette.WoodDark);
            Awning(s, -0.62f, 0.62f, 0.4f, 2.12f, -0.56f, 1.86f, 6);
            for (int c = 0; c < 2; c++)
            {
                Vector3 at = P(-0.28f + c * 0.56f, 0.9f, 0.02f);
                s.Box(at + P(0f, 0.06f, 0f), P(0.42f, 0.12f, 0.32f), Palette.WoodDark, Palette.Shade(Palette.Soil, 0.9f), false);
                Color32 food = c == 0 ? Palette.Tomato : Palette.Carrot;
                for (int i = 0; i < 5; i++)
                    s.Blob(at + P(k.F(-0.14f, 0.14f), 0.14f, k.F(-0.09f, 0.09f)), P(0.06f, 0.055f, 0.06f), 0, 0.08f, k.seed + c * 10 + i, Palette.Shade(food, 0.8f), food);
            }
        }

        /// <summary>Striped two-sided awning from the back edge (zBack, yBack) down to the front (zFront, yFront), with a scalloped valance.</summary>
        private static void Awning(B s, float x0, float x1, float zBack, float yBack, float zFront, float yFront, int stripes)
        {
            float w = (x1 - x0) / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float a = x0 + i * w, b = a + w;
                Color32 c = i % 2 == 0 ? Palette.Awning : Palette.Canvas;
                s.Quad(P(a, yFront, zFront), P(a, yBack, zBack), P(b, yBack, zBack), P(b, yFront, zFront), c, true);
                s.Blade(P(a + w * 0.5f, yFront, zFront), P(a + w * 0.5f, yFront - 0.13f, zFront), P(w * 0.5f, 0f, 0f), c, c);
            }
        }

        private static void StallFrame(Kit k, Vector3 foot)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            float hx = foot.x * 0.5f, hz = foot.z * 0.5f, top = foot.y;
            float postH = top + 1.3f;
            for (int x = -1; x <= 1; x += 2)
                s.Box(P((hx - 0.05f) * x, postH * 0.5f, hz + 0.04f), P(0.08f, postH, 0.08f), Palette.WoodDark);
            Awning(s, -hx - 0.06f, hx + 0.06f, hz + 0.12f, top + 1.32f, 0.05f, top + 1.05f, 6);
            s.Box(P(0f, top + 1.5f, hz + 0.06f), P(0.7f, 0.24f, 0.04f), Palette.Cream, Palette.WoodDark, true);
            s.Part(P(0f, top + 1.5f, hz + 0.03f), new Vector3(-90f, 0f, 0f), Vector3.one);
            s.Prism(Vector3.zero, 10, 0.08f, 0.08f, 0.02f, Palette.Gold, Palette.Gold, true, Palette.Gold);
        }

        // ---- farmyard (M3): hens, the cow, and the looks of the works' counters ----

        private static void Chicken(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.5f;
            bool brown = k.r.Next(3) == 0;
            Color32 body = brown ? k.V(Palette.MushroomCap, 0.06f) : k.V(Palette.FlowerWhite, 0.03f);
            Color32 under = Palette.Shade(body, 0.85f);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.05f * x, 0.05f, 0.01f), P(0.025f, 0.1f, 0.025f), Palette.Carrot);
            s.Box(P(0f, 0.2f, 0f), P(0.22f, 0.2f, 0.3f), under, body, true);
            s.Box(P(0f, 0.31f, -0.15f), P(0.14f, 0.16f, 0.07f), under, body, false);
            s.Box(P(0f, 0.37f, 0.13f), P(0.12f, 0.14f, 0.12f), under, body, false);
            s.Box(P(0f, 0.47f, 0.13f), P(0.03f, 0.06f, 0.09f), Palette.FlowerRed);
            s.Box(P(0f, 0.35f, 0.21f), P(0.05f, 0.04f, 0.05f), Palette.Gold);
            s.Box(P(0f, 0.3f, 0.2f), P(0.03f, 0.05f, 0.02f), Palette.FlowerRed);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.065f * x, 0.39f, 0.15f), P(0.012f, 0.025f, 0.025f), Palette.Iron);
        }

        private static void Cow(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 white = k.V(Palette.FlowerWhite, 0.03f), patch = Palette.Bark, pink = Palette.FlowerPink;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    s.Box(P(0.2f * x, 0.24f, 0.42f * z), P(0.13f, 0.48f, 0.13f), white);
                    s.Box(P(0.2f * x, 0.03f, 0.42f * z), P(0.14f, 0.06f, 0.14f), Palette.Iron);
                }
            s.Box(P(0f, 0.72f, 0f), P(0.6f, 0.5f, 1.15f), Palette.Shade(white, 0.88f), white, true);
            s.Box(P(0.305f, 0.78f, 0.12f), P(0.02f, 0.3f, 0.36f), patch);
            s.Box(P(-0.305f, 0.7f, -0.22f), P(0.02f, 0.26f, 0.3f), patch);
            s.Box(P(0.05f, 0.975f, -0.2f), P(0.3f, 0.02f, 0.34f), patch);
            s.Box(P(0f, 0.43f, -0.28f), P(0.22f, 0.1f, 0.22f), pink);
            s.Box(P(0f, 0.92f, 0.68f), P(0.36f, 0.36f, 0.34f), Palette.Shade(white, 0.9f), white, true);
            s.Box(P(0f, 0.84f, 0.87f), P(0.3f, 0.18f, 0.1f), pink);
            for (int x = -1; x <= 1; x += 2)
            {
                s.Box(P(0.24f * x, 1.08f, 0.62f), P(0.14f, 0.06f, 0.08f), patch);
                s.Box(P(0.12f * x, 1.13f, 0.66f), P(0.04f, 0.1f, 0.04f), Palette.Cream);
                s.Box(P(0.11f * x, 0.99f, 0.85f), P(0.04f, 0.05f, 0.02f), Palette.Iron);
            }
            s.Box(P(0f, 0.62f, -0.6f), P(0.04f, 0.4f, 0.04f), white);
            s.Box(P(0f, 0.4f, -0.6f), P(0.07f, 0.1f, 0.07f), patch);
        }

        private static void Pig(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 pink = k.V(Palette.Pig, 0.03f), dark = Palette.Shade(Palette.Pig, 0.8f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P(0.14f * x, 0.09f, 0.22f * z), P(0.09f, 0.18f, 0.09f), dark);
            s.Blob(P(0f, 0.32f, 0f), P(0.26f, 0.2f, 0.4f), 1, 0.03f, k.seed, dark, pink);
            s.Prism(P(0f, 0.3f, 0.38f), 8, 0.08f, 0.08f, 0.08f, pink, pink, false, dark);
            s.Rod(P(0f, 0.3f, 0.4f), P(0f, 0.3f, 0.5f), 0.07f, 0.07f, 8, pink, Palette.FlowerPink);
            for (int x = -1; x <= 1; x += 2)
            {
                s.Box(P(0.1f * x, 0.47f, 0.3f), P(0.08f, 0.08f, 0.03f), dark);
                s.Box(P(0.07f * x, 0.38f, 0.43f), P(0.03f, 0.03f, 0.02f), Palette.Iron);
            }
            s.Rod(P(0f, 0.35f, -0.4f), P(0.04f, 0.42f, -0.46f), 0.015f, 0.01f, 4, pink, pink);
        }

        // Beside the jam counter: a copper pot on a little fire.
        private static void JamPot(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.09f;
                s.Rod(P(Mathf.Cos(a) * 0.12f, 0.02f, Mathf.Sin(a) * 0.12f), P(-Mathf.Cos(a) * 0.08f, 0.06f, -Mathf.Sin(a) * 0.08f), 0.03f, 0.03f, 5, Palette.Bark, Palette.WoodDark);
            }
            Color32 copper = new Color32(196, 112, 66, 255);
            s.Prism(P(0f, 0.12f, 0f), 10, 0.18f, 0.24f, 0.26f, Palette.Shade(copper, 0.8f), copper, true);
            s.Prism(P(0f, 0.37f, 0f), 10, 0.22f, 0.22f, 0.01f, Palette.Berry, Palette.Berry, false);
            s.Box(P(0.12f, 0.45f, 0f), P(0.03f, 0.3f, 0.03f), Palette.WoodLight);
        }

        // Beside the pickle counter: a glazed stoneware crock with a weighted lid.
        private static void Crock(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 glaze = k.V(new Color32(150, 120, 84, 255), 0.04f);
            s.Prism(Vector3.zero, 12, 0.2f, 0.24f, 0.36f, Palette.Shade(glaze, 0.8f), glaze, false);
            s.Prism(P(0f, 0.36f, 0f), 12, 0.24f, 0.2f, 0.08f, glaze, Palette.Cream, false, Palette.Cream);
            s.Prism(P(0f, 0.44f, 0f), 12, 0.18f, 0.18f, 0.04f, Palette.WoodDark, Palette.Wood, false);
            s.Blob(P(0f, 0.52f, 0f), P(0.08f, 0.05f, 0.08f), 0, 0.1f, k.seed, Palette.StoneDark, Palette.Stone);
        }

        // Beside the dryer counter: a slatted rack with mushrooms laid out.
        private static void DryingRack(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P(0.22f * x, 0.4f, 0.2f * z), P(0.04f, 0.8f, 0.04f), Palette.WoodDark);
            for (int t = 0; t < 3; t++)
            {
                float y = 0.2f + t * 0.25f;
                s.Box(P(0f, y, 0f), P(0.46f, 0.02f, 0.42f), Palette.WoodLight);
                for (int i = 0; i < 4; i++)
                    s.Prism(P(-0.15f + i * 0.1f, y + 0.01f, -0.1f + (i % 2) * 0.2f), 6, 0.04f, 0.02f, 0.025f, Palette.Shade(Palette.MushroomCap, 0.75f), Palette.MushroomCap, false);
            }
        }

        // A beached hull on its side: keel, ribs, a few planks, a broken mast.
        private static void Wreck(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wood = k.V(Palette.WoodDark, 0.05f);
            s.Part(P(0f, 0f, 0f), new Vector3(0f, 0f, 18f), Vector3.one);
            s.Box(P(0f, 0.08f, 0f), P(0.16f, 0.16f, 2.2f), Palette.Bark);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.9f + i * 0.36f, w = 0.55f - Mathf.Abs(z) * 0.2f;
                s.Box(P(-w, 0.45f, z), P(0.08f, 0.8f, 0.08f), wood);
                s.Box(P(w, 0.45f, z), P(0.08f, 0.8f, 0.08f), wood);
            }
            for (int i = 0; i < 3; i++) s.Box(P(-0.48f, 0.2f + i * 0.22f, 0f), P(0.04f, 0.18f, 1.9f - i * 0.3f), Palette.Shade(wood, 1.1f));
            s.NoPart();
            s.Rod(P(0.1f, 0.1f, 0.2f), P(0.9f, 1.3f, 0.5f), 0.07f, 0.05f, 6, Palette.Bark, wood);
        }

        // The map board: a framed parchment on two legs, three pins.
        private static void MapBoard(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.4f * x, 0.6f, 0f), P(0.07f, 1.2f, 0.07f), Palette.WoodDark);
            s.Box(P(0f, 0.95f, 0.02f), P(0.9f, 0.6f, 0.05f), Palette.Wood);
            s.Box(P(0f, 0.95f, -0.01f), P(0.8f, 0.5f, 0.02f), Palette.Cream);
            s.Box(P(-0.15f, 0.9f, -0.025f), P(0.3f, 0.12f, 0.01f), Palette.Grass);
            s.Box(P(0.2f, 1.05f, -0.025f), P(0.2f, 0.1f, 0.01f), Palette.Water);
            for (int i = 0; i < 3; i++) s.Box(P(-0.25f + i * 0.22f, 0.85f + (i % 2) * 0.15f, -0.035f), P(0.04f, 0.04f, 0.02f), Palette.FlowerRed);
        }

        // Behind the mill counter: a post with four sails, the miller's sign.
        private static void MillFrame(Kit k, Vector3 foot)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            float hz = foot.z * 0.5f, top = foot.y;
            s.Box(P(0f, (top + 1.6f) * 0.5f, hz + 0.12f), P(0.16f, top + 1.6f, 0.16f), Palette.WoodDark);
            s.Box(P(0f, top + 1.6f, hz + 0.04f), P(0.2f, 0.2f, 0.12f), Palette.Wood);
            for (int i = 0; i < 4; i++)
            {
                s.Part(P(0f, top + 1.6f, hz - 0.04f), new Vector3(0f, 0f, 45f + 90f * i), Vector3.one);
                s.Box(P(0f, 0.42f, 0f), P(0.05f, 0.84f, 0.03f), Palette.WoodLight);
                s.Box(P(0.08f, 0.5f, 0f), P(0.14f, 0.6f, 0.015f), Palette.Canvas);
            }
            s.NoPart();
        }

        private static void Churn(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wood = k.V(Palette.Wood, 0.04f);
            s.Prism(Vector3.zero, 10, 0.2f, 0.16f, 0.62f, Palette.WoodDark, wood, false, Palette.Shade(wood, 1.05f));
            for (int i = 0; i < 2; i++) s.Prism(P(0f, 0.12f + 0.36f * i, 0f), 10, 0.205f - 0.03f * i, 0.2f - 0.03f * i, 0.04f, Palette.Iron, Palette.Iron, false);
            s.Box(P(0f, 0.82f, 0f), P(0.035f, 0.42f, 0.035f), Palette.WoodLight);
            s.Box(P(0f, 1.02f, 0f), P(0.16f, 0.035f, 0.035f), Palette.WoodLight);
            for (int i = 0; i < 2; i++)
            {
                Vector3 c = P(0.34f, 0f, -0.12f + 0.26f * i);
                s.Prism(c, 8, 0.1f, 0.1f, 0.34f, Palette.Stone, Palette.Shade(Palette.Stone, 1.1f), false, Palette.Cream);
                s.Prism(c + P(0f, 0.34f, 0f), 8, 0.06f, 0.06f, 0.06f, Palette.Stone, Palette.Stone, false, Palette.Cream);
            }
        }

        private static void Henhouse(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wall = k.V(Palette.Barn, 0.04f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2) s.Box(P(0.42f * x, 0.15f, 0.32f * z), P(0.07f, 0.3f, 0.07f), Palette.WoodDark);
            s.Box(P(0f, 0.6f, 0f), P(0.95f, 0.6f, 0.75f), Palette.Shade(wall, 0.85f), wall, true);
            for (int z = -1; z <= 1; z += 2)
            {
                s.Part(P(0f, 1.02f, 0.22f * z), new Vector3(32f * z, 0f, 0f), Vector3.one);
                s.Box(Vector3.zero, P(1.1f, 0.05f, 0.56f), Palette.ShingleDark, Palette.Shingle, true);
            }
            s.NoPart();
            s.Box(P(0f, 0.52f, 0.38f), P(0.24f, 0.3f, 0.02f), Palette.Iron);
            s.Box(P(0f, 0.3f, 0.6f), P(0.2f, 0.04f, 0.5f), Palette.WoodLight);
            s.Box(P(0f, 0.75f, 0.385f), P(0.5f, 0.04f, 0.02f), Palette.Cream);
        }

        // Around the compost counter: low slatted walls on three sides.
        private static void CompostFrame(Kit k, Vector3 foot)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            float hx = foot.x * 0.5f + 0.06f, hz = foot.z * 0.5f + 0.06f, h = foot.y + 0.16f;
            for (int i = 0; i < 3; i++)
            {
                float y = h * (0.25f + 0.3f * i);
                s.Box(P(0f, y, hz), P(hx * 2f, 0.1f, 0.05f), Palette.WoodLight);
                for (int x = -1; x <= 1; x += 2) s.Box(P(hx * x, y, 0f), P(0.05f, 0.1f, hz * 2f), Palette.Wood);
            }
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2) s.Box(P(hx * x, h * 0.5f, hz * z), P(0.08f, h, 0.08f), Palette.WoodDark);
        }

        private static void Wheel(B s, Vector3 hub, float radius)
        {
            s.Part(hub, new Vector3(0f, 0f, 90f), Vector3.one);
            s.Prism(P(0f, -0.05f, 0f), 10, radius, radius, 0.1f, Palette.WoodDark, Palette.WoodDark, true, Palette.Wood);
            s.Prism(P(0f, -0.08f, 0f), 6, 0.08f, 0.08f, 0.16f, Palette.Iron, Palette.Iron, true);
            s.NoPart();
        }

        private static void Wagon(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wood = k.V(Palette.Wood, 0.04f);
            s.Box(P(0f, 0.62f, 0f), P(1.0f, 0.12f, 1.7f), Palette.WoodDark, wood, true);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.47f * x, 0.84f, 0f), P(0.06f, 0.34f, 1.7f), wood, Palette.WoodLight, false);
            for (int z = -1; z <= 1; z += 2) s.Box(P(0f, 0.84f, 0.82f * z), P(0.88f, 0.34f, 0.06f), wood, Palette.WoodLight, false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Wheel(s, P(0.6f * x, 0.36f, 0.55f * z), 0.36f);
            s.Arch(P(0f, 0.98f, 0f), 0.5f, -0.5f, 0.72f, 8, Palette.Canvas, Palette.Shade(Palette.Canvas, 0.75f));
            for (int x = -1; x <= 1; x += 2)
            {
                s.Part(P(0.28f * x, 0.42f, -1.25f), new Vector3(-12f, 0f, 0f), Vector3.one);
                s.Box(Vector3.zero, P(0.06f, 0.06f, 1.0f), Palette.WoodDark, wood, true);
            }
            s.NoPart();
            s.Blob(P(0.15f, 0.84f, 0.45f), P(0.22f, 0.18f, 0.2f), 0, 0.1f, k.seed, Palette.Shade(Palette.Hay, 0.85f), Palette.Hay);
        }

        private static void WagonFrame(Kit k, Vector3 foot)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            float hx = foot.x * 0.5f, hz = foot.z * 0.5f, top = foot.y;
            float radius = Mathf.Clamp(top * 0.48f, 0.3f, 0.45f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Wheel(s, P((hx + 0.07f) * x, radius, (hz - 0.32f) * z), radius);
            s.Arch(P(0f, top + 0.03f, 0f), hx + 0.03f, 0.08f, hz + 0.05f, 8, Palette.Canvas, Palette.Shade(Palette.Canvas, 0.75f));
            for (int z = 0; z < 2; z++)
                s.Arch(P(0f, top + 0.03f, 0f), hx + 0.05f, 0.1f + z * (hz - 0.12f), 0.14f + z * (hz - 0.12f), 8, Palette.WoodDark, Palette.WoodDark);
        }

        private static void Well(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 stone = k.V(Palette.Stone, 0.05f);
            s.Prism(Vector3.zero, 10, 0.6f, 0.56f, 0.72f, Palette.StoneDark, stone, false, Palette.Shade(stone, 1.05f));
            s.Prism(P(0f, 0.7f, 0f), 10, 0.44f, 0.44f, 0.035f, Palette.WaterDeep, Palette.WaterDeep, false, Palette.Shade(Palette.WaterDeep, 0.8f));
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.5f * x, 1.12f, 0f), P(0.1f, 1.55f, 0.1f), Palette.WoodDark);
            for (int z = -1; z <= 1; z += 2)
            {
                s.Part(P(0f, 1.98f, 0.3f * z), new Vector3(30f * z, 0f, 0f), Vector3.one);
                s.Box(Vector3.zero, P(1.3f, 0.06f, 0.72f), Palette.ShingleDark, Palette.Shingle, true);
            }
            s.Part(P(0f, 1.62f, 0f), new Vector3(0f, 0f, 90f), Vector3.one);
            s.Prism(P(0f, -0.5f, 0f), 6, 0.045f, 0.045f, 1.0f, Palette.Wood, Palette.Wood, true);
            s.NoPart();
            s.Box(P(0f, 1.32f, 0f), P(0.02f, 0.56f, 0.02f), Palette.Rope);
            s.Prism(P(0f, 0.9f, 0f), 8, 0.1f, 0.12f, 0.16f, Palette.WoodDark, Palette.Wood, true, Palette.Shade(Palette.WoodDark, 0.7f));
        }

        private static void Signpost(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            s.Box(P(0f, 0.85f, 0f), P(0.1f, 1.7f, 0.1f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
            s.Part(P(0f, 1.7f, 0f), 45f);
            s.Prism(Vector3.zero, 4, 0.08f, 0f, 0.08f, Palette.WoodDark, Palette.WoodDark, false);
            var arrow = new[] { new Vector2(0.05f, -0.09f), new Vector2(0.62f, -0.09f), new Vector2(0.75f, 0f), new Vector2(0.62f, 0.09f), new Vector2(0.05f, 0.09f) };
            s.Part(P(0f, 1.45f, 0f), k.F(-15f, 15f));
            s.Extrude(arrow, -0.025f, 0.025f, k.V(Palette.Wood, 0.05f), Palette.WoodDark);
            s.Part(P(0f, 1.15f, 0f), 180f + k.F(-15f, 15f));
            s.Extrude(arrow, -0.025f, 0.025f, k.V(Palette.WoodLight, 0.05f), Palette.WoodDark);
        }

        private static void SignBoard(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            s.Box(P(0f, 1.0f, 0f), P(0.1f, 2.0f, 0.1f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
            s.Box(P(0.32f, 1.92f, 0f), P(0.66f, 0.07f, 0.07f), Palette.WoodDark);
            for (int x = 0; x < 2; x++) s.Box(P(0.12f + x * 0.4f, 1.8f, 0f), P(0.015f, 0.18f, 0.015f), Palette.Rope);
            s.Box(P(0.32f, 1.5f, 0f), P(0.6f, 0.44f, 0.05f), Palette.Barn, Palette.WoodDark, true);
            s.Box(P(0.32f, 1.5f, 0f), P(0.46f, 0.3f, 0.07f), Palette.Cream);
            s.Part(P(0.32f, 1.52f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one);
            s.Prism(P(0f, -0.045f, 0f), 8, 0.08f, 0.08f, 0.09f, Palette.Barn, Palette.Barn, true, Palette.Barn);
        }

        private static void Lamp(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.Box(P(0f, 0.1f, 0f), P(0.24f, 0.2f, 0.24f), Palette.StoneDark, Palette.Stone, false);
            s.Prism(P(0f, 0.2f, 0f), 6, 0.06f, 0.045f, 1.95f, Palette.Iron, Palette.Iron, false);
            s.Box(P(0.18f, 2.1f, 0f), P(0.42f, 0.05f, 0.05f), Palette.Iron);
            s.Box(P(0.36f, 2.04f, 0f), P(0.02f, 0.08f, 0.02f), Palette.Iron);
            s.Box(P(0.36f, 1.74f, 0f), P(0.2f, 0.04f, 0.2f), Palette.Iron);
            s.Part(P(0.36f, 1.9f, 0f), 45f);
            s.Prism(Vector3.zero, 4, 0.15f, 0.02f, 0.11f, Palette.Iron, Palette.Iron, true);
            B g = k.Use(Glow);
            g.AoMin = 1f;
            g.Box(P(0.36f, 1.83f, 0f), P(0.14f, 0.14f, 0.14f), Palette.Glow, Palette.Glow, true);
        }

        internal static void Barrel(Kit k, Vector3 at, float size)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoFrom = at.y; s.AoTo = at.y + 0.3f;
            Color32 wood = k.V(Palette.Wood, 0.05f), dark = Palette.Shade(wood, 0.72f);
            s.Prism(at, 10, 0.26f * size, 0.31f * size, 0.4f * size, dark, wood, false);
            s.Prism(at + P(0f, 0.4f * size, 0f), 10, 0.31f * size, 0.26f * size, 0.4f * size, wood, dark, false, Palette.Shade(Palette.WoodDark, 0.9f));
            float[] ys = { 0.08f, 0.375f, 0.66f };
            float[] rs = { 0.282f, 0.318f, 0.29f };
            for (int i = 0; i < 3; i++)
                s.Prism(at + P(0f, ys[i] * size, 0f), 10, rs[i] * size, rs[i] * size, 0.05f * size, Palette.Iron, Palette.Iron, false);
        }

        private static void Crates(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Crate(k, s, P(-0.29f, 0f, 0f), 0.5f, k.F(-6f, 6f));
            Crate(k, s, P(0.29f, 0f, k.F(-0.05f, 0.08f)), 0.46f, k.F(-12f, 12f));
            if (k.r.Next(3) > 0) Crate(k, s, P(k.F(-0.12f, 0.12f), 0.5f, 0f), 0.42f, k.F(-25f, 25f));
        }

        private static void Crate(Kit k, B s, Vector3 at, float size, float yaw)
        {
            s.Part(at, yaw);
            float h = size * 0.5f;
            s.Box(P(0f, h, 0f), P(size, size, size), k.V(Palette.Wood, 0.06f), k.V(Palette.WoodLight, 0.05f), false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P((h - 0.025f) * x, h, (h - 0.025f) * z), P(0.07f, size + 0.01f, 0.07f), Palette.WoodDark);
            s.Box(P(0f, h, -h - 0.004f), P(size - 0.1f, 0.07f, 0.012f), Palette.WoodDark);
            s.NoPart();
        }

        private static void Table(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.5f;
            Color32 wood = k.V(Palette.Wood, 0.04f);
            s.Box(P(0f, 0.72f, 0f), P(1.05f, 0.08f, 0.78f), Palette.WoodDark, wood, false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P(0.44f * x, 0.34f, 0.3f * z), P(0.08f, 0.68f, 0.08f), Palette.WoodDark);
            s.Box(P(0f, 0.765f, 0f), P(0.36f, 0.012f, 0.8f), Palette.Canvas, k.r.Next(2) == 0 ? Palette.Awning : Palette.Canvas, false);
            if (k.r.Next(2) == 0)
            {
                s.Prism(P(0.02f, 0.77f, 0f), 7, 0.06f, 0.05f, 0.14f, Palette.Slate, Palette.Slate, false);
                B f = k.Use(MatKind.Foliage);
                f.Blob(P(0.02f, 0.95f, 0f), P(0.07f, 0.06f, 0.07f), 0, 0.15f, k.seed, Palette.FlowerYellow, Palette.FlowerWhite);
            }
        }

        private static void Chair(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wood = k.V(Palette.Wood, 0.05f);
            s.Box(P(0f, 0.45f, 0f), P(0.44f, 0.06f, 0.44f), Palette.WoodDark, wood, false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Box(P(0.18f * x, 0.21f, 0.18f * z), P(0.05f, 0.42f, 0.05f), Palette.WoodDark);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.18f * x, 0.72f, 0.19f), P(0.05f, 0.5f, 0.05f), Palette.WoodDark);
            s.Box(P(0f, 0.88f, 0.19f), P(0.42f, 0.12f, 0.04f), wood, Palette.WoodLight, true);
            s.Box(P(0f, 0.68f, 0.19f), P(0.38f, 0.06f, 0.03f), wood);
        }

        private static void Wall(Kit k, bool window)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.35f; s.AoMin = 0.8f;
            const float H = 1.8f, T = 0.24f;
            s.Box(P(0f, 0.45f, 0f), P(1.2f, 0.9f, T), Palette.WoodDark, Palette.Wood, false);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                    s.Box(P(-0.45f + i * 0.3f, 0.44f, side * (T * 0.5f + 0.004f)), P(0.28f, 0.84f, 0.01f), k.V(Palette.WoodDark, 0.07f));
            Color32 plaster = Palette.Cream;
            float t = T - 0.02f;
            if (!window)
                s.Box(P(0f, 1.3f, 0f), P(1.2f, 0.8f, t), plaster);
            else
            {
                for (int x = -1; x <= 1; x += 2) s.Box(P(0.46f * x, 1.3f, 0f), P(0.28f, 0.8f, t), plaster);
                s.Box(P(0f, 1.62f, 0f), P(0.64f, 0.16f, t), plaster);
                s.Box(P(0f, 0.94f, 0f), P(0.64f, 0.08f, t), plaster);
                s.Box(P(0f, 1.26f, 0f), P(0.64f, 0.56f, 0.03f), Palette.Glass, Palette.Glass, true);
                s.Box(P(0f, 1.26f, 0f), P(0.05f, 0.56f, 0.07f), Palette.WoodDark);
                s.Box(P(0f, 1.26f, 0f), P(0.64f, 0.05f, 0.07f), Palette.WoodDark);
                for (int x = -1; x <= 1; x += 2) s.Box(P(0.33f * x, 1.26f, 0f), P(0.06f, 0.62f, T + 0.04f), Palette.WoodDark);
                s.Box(P(0f, 1.56f, 0f), P(0.72f, 0.06f, T + 0.04f), Palette.WoodDark);
                s.Box(P(0f, 0.98f, -T * 0.5f - 0.05f), P(0.76f, 0.05f, 0.14f), Palette.Wood);
                s.Box(P(0f, 0.95f, -T * 0.5f - 0.1f), P(0.6f, 0.12f, 0.14f), Palette.Barn, Palette.Soil, false);
                Color32 bloom = Palette.Flowers[k.r.Next(Palette.Flowers.Length)];
                for (int i = 0; i < 5; i++)
                    s.Blob(P(-0.24f + i * 0.12f, 1.04f, -T * 0.5f - 0.1f), P(0.05f, 0.045f, 0.05f), 0, 0.15f, k.seed + i, i % 2 == 0 ? Palette.LeafDark : Palette.Shade(bloom, 0.85f), i % 2 == 0 ? Palette.Leaf : bloom);
            }
            s.Box(P(0f, H - 0.05f, 0f), P(1.22f, 0.1f, T + 0.05f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
            // End posts are not jittered: neighbouring segments share them.
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.6f * x, H * 0.5f, 0f), P(0.12f, H, T + 0.03f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
        }

        private static void Door(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.62f * x, 1.1f, 0f), P(0.14f, 2.2f, 0.3f), Palette.WoodDark, Palette.Wood, false);
            s.Box(P(0f, 2.28f, 0f), P(1.42f, 0.18f, 0.34f), Palette.WoodDark, Palette.Wood, false);
            s.Box(P(0f, 0.015f, 0f), P(1.1f, 0.03f, 0.32f), Palette.StoneDark, Palette.Stone, false);
            s.Box(P(0f, 2.52f, -0.1f), P(0.5f, 0.2f, 0.04f), Palette.Cream, Palette.WoodDark, true);
        }

        private static void Roof(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoMin = 1f;
            Matrix4x4 slab = Matrix4x4.TRS(P(0f, 2.1f, 0f), Quaternion.Euler(-30f, 0f, 0f), Vector3.one);
            s.M = slab;
            s.Box(Vector3.zero, P(1.22f, 0.07f, 1.1f), Palette.ShingleDark, Palette.Shingle, true);
            for (int i = 0; i < 4; i++)
            {
                s.M = slab * Matrix4x4.TRS(P(0f, 0.05f, -0.4f + i * 0.27f), Quaternion.Euler(-4f, 0f, 0f), Vector3.one);
                Color32 c = k.V(i % 2 == 0 ? Palette.Shingle : Palette.Barn, 0.05f);
                s.Box(Vector3.zero, P(1.22f, 0.04f, 0.3f), Palette.ShingleDark, c, true);
            }
            s.NoPart();
            s.Box(P(0f, 1.8f, -0.48f), P(1.22f, 0.1f, 0.04f), Palette.Cream);
        }

        private static void Dock(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoMin = 1f;
            for (int i = 0; i < 5; i++)
            {
                s.Part(P(k.F(-0.01f, 0.01f), -0.03f + k.F(-0.006f, 0.006f), -0.48f + i * 0.24f), k.F(-1.5f, 1.5f));
                s.Box(Vector3.zero, P(1.2f - k.F(0f, 0.04f), 0.06f, 0.22f), k.V(Palette.WoodDark, 0.06f), k.V(Palette.Wood, 0.07f), true);
            }
            s.NoPart();
            for (int z = -1; z <= 1; z += 2) s.Box(P(0f, -0.1f, 0.45f * z), P(1.2f, 0.08f, 0.1f), Palette.WoodDark);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    s.Prism(P(0.56f * x, -0.9f, 0.56f * z), 6, 0.07f, 0.07f, 1.0f, Palette.Bark, Palette.WoodDark, false, Palette.Wood);
        }

        // ---- upgrade previews: what each post sells, sat on its counter (Dress scales them down) ----

        private static void Oven(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 brick = Palette.Shade(Palette.Barn, 0.92f), light = Palette.Mix(Palette.Barn, Palette.Cream, 0.25f);
            s.Box(P(0f, 0.22f, 0f), P(1.0f, 0.44f, 1.0f), Palette.StoneDark, Palette.Stone, false);
            s.Prism(P(0f, 0.44f, 0f), 12, 0.46f, 0.12f, 0.62f, brick, light, false, light);
            s.Box(P(0.22f, 1.0f, 0.18f), P(0.16f, 0.4f, 0.16f), brick, Palette.StoneDark, false);
            s.Arch(P(0f, 0.5f, -0.38f), 0.2f, -0.06f, 0.06f, 8, Palette.Iron, Palette.Iron);
            s.Box(P(0f, 0.6f, -0.37f), P(0.34f, 0.2f, 0.06f), Palette.Iron);
            B g = k.Use(Glow);
            g.AoMin = 1f;
            g.Box(P(0f, 0.56f, -0.4f), P(0.26f, 0.12f, 0.02f), Palette.Glow, Palette.Glow, false);
        }

        private static void Sprinkler(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.Box(P(0f, 0.06f, 0f), P(0.9f, 0.12f, 0.9f), Palette.Soil, Palette.SoilWet, false);
            s.Prism(P(0f, 0.12f, 0f), 8, 0.05f, 0.04f, 0.6f, Palette.Iron, Palette.Iron, false);
            s.Prism(P(0f, 0.72f, 0f), 8, 0.1f, 0.06f, 0.1f, Palette.Gold, Palette.Gold, true);
            s.Rod(P(-0.45f, 0.14f, 0f), P(0f, 0.14f, 0f), 0.04f, 0.04f, 6, Palette.Iron, Palette.Iron);
            B w = k.Use(MatKind.Foliage);
            w.AoMin = 1f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                for (int j = 1; j <= 2; j++)
                {
                    float r = 0.16f * j + 0.06f, y = 0.86f - 0.12f * j * j;
                    w.Blob(P(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), P(0.04f, 0.05f, 0.04f), 0, 0f, k.seed + i * 3 + j, Palette.Water, Palette.Foam);
                }
            }
        }

        private static void IceBox(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.Box(P(0f, 0.25f, 0f), P(0.9f, 0.5f, 0.6f), Palette.Water, Palette.Glass, false);
            s.Box(P(0f, 0.54f, 0f), P(0.96f, 0.08f, 0.66f), Palette.Canvas, Palette.FlowerWhite, false);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.48f * x, 0.32f, 0f), P(0.04f, 0.08f, 0.24f), Palette.Iron);
            for (int i = 0; i < 3; i++)
                s.Box(P(-0.22f + i * 0.2f, 0.66f, k.F(-0.1f, 0.1f)), P(0.14f, 0.14f, 0.14f), Palette.Glass, Palette.Foam, false);
        }

        private static void FishingRod(Kit k)
        {
            Barrel(k, P(-0.22f, 0f, 0.05f), 0.55f);
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Vector3 tip = P(0.42f, 1.15f, 0f);
            s.Rod(P(-0.28f, 0.3f, 0.05f), tip, 0.035f, 0.015f, 6, Palette.WoodDark, Palette.WoodLight);
            s.Prism(P(-0.16f, 0.46f, 0.05f), 8, 0.06f, 0.06f, 0.06f, Palette.Iron, Palette.Iron, true);
            s.Rod(tip, P(0.46f, 0.28f, 0f), 0.006f, 0.006f, 4, Palette.Rope, Palette.Rope);
            s.Blob(P(0.46f, 0.25f, 0f), P(0.05f, 0.06f, 0.05f), 0, 0f, k.seed, Palette.FlowerWhite, Palette.Toadstool);
        }

        private static void SeedBed(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            for (int z = -1; z <= 1; z += 2) s.Box(P(0f, 0.1f, 0.33f * z), P(1.0f, 0.2f, 0.06f), Palette.WoodDark, Palette.Wood, false);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.47f * x, 0.1f, 0f), P(0.06f, 0.2f, 0.6f), Palette.WoodDark, Palette.Wood, false);
            s.Box(P(0f, 0.08f, 0f), P(0.88f, 0.16f, 0.6f), Palette.Soil, Palette.SoilWet, false);
            B f = k.Use(MatKind.Foliage);
            for (int x = 0; x < 3; x++)
                for (int z = 0; z < 2; z++)
                    f.Blob(P(-0.3f + x * 0.3f, 0.22f, -0.13f + z * 0.26f), P(0.07f, 0.06f, 0.07f), 0, 0.15f, k.seed + x * 2 + z, Palette.LeafDark, Palette.LeafLight);
        }

        private static void Planter(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Color32 pot = Palette.Mix(Palette.Barn, Palette.Carrot, 0.4f);
            s.Prism(Vector3.zero, 10, 0.24f, 0.32f, 0.4f, Palette.Shade(pot, 0.8f), pot, false, Palette.Soil);
            B f = k.Use(MatKind.Foliage);
            f.Blob(P(0f, 0.55f, 0f), P(0.3f, 0.2f, 0.3f), 1, 0.12f, k.seed, Palette.LeafDark, Palette.Leaf);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f + k.F(0f, 0.4f);
                Color32 bloom = Palette.Flowers[(k.seed + i) % Palette.Flowers.Length];
                f.Blob(P(Mathf.Cos(a) * 0.2f, 0.66f + k.F(0f, 0.08f), Mathf.Sin(a) * 0.2f), P(0.07f, 0.06f, 0.07f), 0, 0.1f, k.seed + i, Palette.Shade(bloom, 0.85f), bloom);
            }
        }
    }
}
