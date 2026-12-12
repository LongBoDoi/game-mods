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
                case "menu_board": MenuBoard(k); return true;
                case "fireplace": Fireplace(k); return true;
                case "firewood": Firewood(k); return true;
                case "hutch": Hutch(k); return true;
                case "wall_art": WallArt(k); return true;
                case "pot_plant": PotPlant(k); return true;
                case "rug": Rug(k); return true;
                case "dining_table": AreaRug(k); Table(k); return true;
                case "floor_lamp": FloorLamp(k); return true;
                case "coat_rack": CoatRack(k); return true;
                case "pantry_shelf": PantryShelf(k); return true;
                case "ice_chest": IceChest(k); return true;
                case "hay_bale": HayBale(k); return true;
                case "nest": Nest(k); return true;
                case "trough": Trough(k); return true;
                case "bun_basket": BunBasket(k); return true;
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

        // ---- the dining room: against the kitchen wall. The generator turns +Z towards that wall; its face stands
        // 1.08 m from the tile's centre (a 0.24 m wall on the middle of the next tile), so these pieces hang mostly
        // over the wall's own tile and leave their floor tile walkable.
        private const float WallFace = 1.07f;

        /// <summary>A stone fireplace: a fire of logs in the firebox, a wooden mantel with candles, the chimney breast up the wall.</summary>
        private static void Fireplace(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.45f;
            Color32 stone = k.V(Palette.Mix(Palette.Stone, Palette.Dirt, 0.45f), 0.04f), light = Palette.Shade(stone, 1.12f);
            const float back = WallFace;
            s.Box(P(0f, 0.04f, 0.42f), P(1.3f, 0.08f, 0.5f), Palette.StoneDark, Palette.Shade(Palette.StoneDark, 1.1f), false);   // the hearth
            s.Box(P(-0.42f, 0.52f, back - 0.31f), P(0.3f, 0.96f, 0.62f), stone, light, false);
            s.Box(P(0.42f, 0.52f, back - 0.31f), P(0.3f, 0.96f, 0.62f), stone, light, false);
            s.Box(P(0f, 0.86f, back - 0.31f), P(0.56f, 0.28f, 0.62f), stone, light, false);
            s.Box(P(0f, 0.38f, back - 0.05f), P(0.56f, 0.76f, 0.1f), new Color32(52, 40, 36, 255));                 // the soot-black back
            s.Box(P(0f, 0.09f, back - 0.33f), P(0.56f, 0.02f, 0.5f), new Color32(70, 56, 48, 255));
            s.Box(P(0f, 0.72f, back - 0.63f), P(0.62f, 0.08f, 0.04f), Palette.StoneDark);                          // the lintel
            // Stones picked out on the front.
            for (int i = 0; i < 10; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * k.F(0.32f, 0.52f), y = k.F(0.12f, 0.95f);
                s.Box(P(x, y, back - 0.625f), P(k.F(0.1f, 0.18f), k.F(0.07f, 0.11f), 0.02f), k.V(i % 3 == 0 ? Palette.StoneDark : light, 0.06f));
            }
            for (int i = 0; i < 3; i++)                                                                              // logs in the firebox
                s.Rod(P(-0.2f, 0.15f + (i == 2 ? 0.08f : 0f), back - 0.36f + i * 0.08f - (i == 2 ? 0.04f : 0f)), P(0.2f, 0.15f + (i == 2 ? 0.08f : 0f), back - 0.36f + i * 0.08f - (i == 2 ? 0.04f : 0f)),
                    0.045f, 0.045f, 6, Palette.Bark, Palette.Shade(Palette.Bark, 0.8f));
            s.Box(P(0f, 1.04f, back - 0.36f), P(1.36f, 0.08f, 0.74f), Palette.WoodDark, k.V(Palette.Wood, 0.04f), true);   // the mantel
            s.Box(P(0f, 1.42f, back - 0.2f), P(0.84f, 0.68f, 0.4f), stone, light, false);                          // the chimney breast, up to the wall top
            for (int i = 0; i < 5; i++)
                s.Box(P(k.F(-0.3f, 0.3f), k.F(1.16f, 1.68f), back - 0.405f), P(k.F(0.12f, 0.2f), k.F(0.07f, 0.1f), 0.02f), k.V(i % 2 == 0 ? Palette.Shade(stone, 0.8f) : light, 0.06f));
            // On the mantel: two candlesticks, a jar and a little framed picture.
            for (int x = -1; x <= 1; x += 2)
            {
                s.Prism(P(0.5f * x, 1.08f, back - 0.52f), 8, 0.045f, 0.03f, 0.04f, Palette.Gold, Palette.Gold, false);
                s.Prism(P(0.5f * x, 1.12f, back - 0.52f), 8, 0.022f, 0.022f, 0.16f, Palette.Cream, Palette.FlowerWhite, false, Palette.FlowerWhite);
            }
            s.Prism(P(-0.22f, 1.08f, back - 0.5f), 8, 0.06f, 0.06f, 0.14f, Palette.Shade(Palette.Berry, 0.9f), Palette.Berry, false, Palette.Wood);
            s.Box(P(0.18f, 1.24f, back - 0.42f), P(0.28f, 0.3f, 0.03f), Palette.WoodDark);
            s.Box(P(0.18f, 1.24f, back - 0.44f), P(0.22f, 0.24f, 0.02f), Palette.Shade(Palette.Glass, 0.95f));
            s.Box(P(0.18f, 1.18f, back - 0.452f), P(0.22f, 0.12f, 0.01f), Palette.GrassLight);

            B g = k.Use(Glow);
            g.AoMin = 1f;
            g.Blob(P(0f, 0.3f, back - 0.42f), P(0.08f, 0.13f, 0.05f), 0, 0.15f, k.seed, Palette.FlowerYellow, Palette.Glow);   // the white-hot core
            // The flames round it, in the lit colours (the glow material would wash them pale).
            B fl = k.Use(MatKind.Scenery);
            fl.AoMin = 1f;
            fl.Blob(P(0f, 0.34f, back - 0.36f), P(0.2f, 0.27f, 0.1f), 1, 0.25f, k.seed + 4, new Color32(255, 120, 30, 255), new Color32(255, 196, 60, 255));
            fl.Blob(P(-0.14f, 0.28f, back - 0.39f), P(0.1f, 0.18f, 0.07f), 0, 0.25f, k.seed + 1, new Color32(230, 60, 30, 255), new Color32(255, 150, 40, 255));
            fl.Blob(P(0.14f, 0.27f, back - 0.39f), P(0.09f, 0.16f, 0.07f), 0, 0.25f, k.seed + 2, new Color32(230, 60, 30, 255), new Color32(255, 150, 40, 255));
            g.Box(P(0f, 0.17f, back - 0.42f), P(0.46f, 0.04f, 0.2f), Palette.Carrot);                              // embers
            g.Box(P(0f, 0.083f, 0.4f), P(0.7f, 0.004f, 0.3f), Palette.Shade(Palette.Carrot, 0.75f));               // firelight on the hearth
            for (int x = -1; x <= 1; x += 2) g.Blob(P(0.5f * x, 1.32f, back - 0.52f), P(0.022f, 0.035f, 0.022f), 0, 0f, k.seed + 3, Palette.Carrot, Palette.Glow);
        }

        /// <summary>Split logs stacked in an iron rack beside the fireplace.</summary>
        private static void Firewood(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            const float z = WallFace - 0.3f;
            for (int x = -1; x <= 1; x += 2)
            {
                s.Box(P(0.3f * x, 0.3f, z - 0.2f), P(0.03f, 0.6f, 0.03f), Palette.Iron);
                s.Box(P(0.3f * x, 0.3f, z + 0.2f), P(0.03f, 0.6f, 0.03f), Palette.Iron);
                s.Box(P(0.3f * x, 0.04f, z), P(0.03f, 0.03f, 0.43f), Palette.Iron);
            }
            s.Box(P(0f, 0.04f, z - 0.2f), P(0.63f, 0.03f, 0.03f), Palette.Iron);
            s.Box(P(0f, 0.04f, z + 0.2f), P(0.63f, 0.03f, 0.03f), Palette.Iron);
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 4 - row; i++)
                {
                    float y = 0.11f + row * 0.115f, zz = z - 0.17f + (row * 0.5f + i) * 0.115f;
                    Color32 bark = k.V(Palette.Bark, 0.08f);
                    s.Rod(P(-0.27f, y, zz), P(0.27f, y, zz), 0.058f, 0.058f, 6, bark, Palette.Shade(bark, 1.1f));
                    s.Part(P(0.272f, y, zz), new Vector3(0f, 0f, -90f), Vector3.one);
                    s.Prism(Vector3.zero, 6, 0.052f, 0.052f, 0.008f, Palette.WoodLight, Palette.WoodLight, false, Palette.WoodLight);
                    s.NoPart();
                }
        }

        /// <summary>A kitchen dresser: a cupboard below, open shelves of plates, cups and jars above, a teapot on its top.</summary>
        private static void Hutch(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.45f;
            Color32 wood = k.V(Palette.Wood, 0.04f), paint = k.r.Next(2) == 0 ? new Color32(106, 140, 120, 255) : new Color32(120, 132, 168, 255);
            const float back = WallFace, d = 0.46f;
            float zc = back - d * 0.5f, front = back - d;
            s.Box(P(0f, 0.42f, zc), P(1.06f, 0.84f, d), paint, wood, false);
            for (int x = -1; x <= 1; x += 2)
            {
                s.Box(P(0.26f * x, 0.42f, front - 0.01f), P(0.46f, 0.68f, 0.02f), Palette.Shade(paint, 1.12f));
                s.Box(P(0.26f * x, 0.42f, front - 0.022f), P(0.34f, 0.54f, 0.01f), Palette.Shade(paint, 0.92f));
                s.Box(P(0.06f * x, 0.48f, front - 0.04f), P(0.035f, 0.035f, 0.03f), Palette.Gold);
            }
            s.Box(P(0f, 0.87f, zc - 0.02f), P(1.12f, 0.05f, d + 0.06f), Palette.WoodDark, wood, false);
            const float sd = 0.26f;
            float sz = back - sd * 0.5f;
            s.Box(P(0f, 1.38f, back - 0.02f), P(1.0f, 1.0f, 0.03f), Palette.Shade(paint, 0.78f));
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.51f * x, 1.38f, sz), P(0.05f, 1.0f, sd), paint, wood, false);
            s.Box(P(0f, 1.9f, sz - 0.03f), P(1.16f, 0.08f, sd + 0.08f), Palette.Shade(paint, 0.9f), wood, true);
            float[] shelves = { 1.2f, 1.55f };
            foreach (float y in shelves) s.Box(P(0f, y, sz), P(1.0f, 0.03f, sd), wood);
            // Plates standing on the lower shelf, leaning on the back.
            for (int i = 0; i < 4; i++)
            {
                Color32 rim = i % 2 == 0 ? Palette.FlowerBlue : Palette.FlowerRed;
                s.Part(P(-0.33f + i * 0.22f, 1.33f, back - 0.09f), new Vector3(-75f, 0f, 0f), Vector3.one);
                s.Prism(Vector3.zero, 14, 0.105f, 0.105f, 0.014f, rim, rim, true, rim);
                s.Prism(P(0f, 0.014f, 0f), 14, 0.075f, 0.075f, 0.004f, Palette.FlowerWhite, Palette.FlowerWhite, false, Palette.FlowerWhite);
            }
            s.NoPart();
            // Cups and jars on the upper shelf.
            Color32[] jar = { Palette.Berry, Palette.Carrot, Palette.Tomato, Palette.Gold };
            for (int i = 0; i < 4; i++)
            {
                float x = -0.36f + i * 0.24f;
                if (i % 2 == 0)
                {
                    s.Prism(P(x, 1.565f, sz), 8, 0.055f, 0.055f, 0.15f, Palette.Shade(jar[i], 0.85f), jar[i], false);
                    s.Prism(P(x, 1.715f, sz), 8, 0.05f, 0.05f, 0.03f, Palette.WoodDark, Palette.Wood, false, Palette.Wood);
                }
                else
                    for (int c = 0; c < 2; c++)
                        s.Prism(P(x - 0.04f + c * 0.08f, 1.565f, sz - 0.02f), 8, 0.03f, 0.036f, 0.06f, Palette.FlowerWhite, Palette.FlowerWhite, false, Palette.Shade(Palette.Wood, 0.6f));
            }
            // On the dresser top: a teapot and a stack of bowls.
            Color32 pot = k.r.Next(2) == 0 ? Palette.FlowerBlue : Palette.Barn;
            s.Blob(P(-0.25f, 0.98f, zc), P(0.1f, 0.08f, 0.1f), 1, 0f, k.seed, Palette.Shade(pot, 0.85f), pot);
            s.Prism(P(-0.25f, 1.05f, zc), 8, 0.035f, 0.02f, 0.04f, pot, pot, false, pot);
            s.Rod(P(-0.17f, 0.96f, zc), P(-0.09f, 1.03f, zc), 0.015f, 0.01f, 5, pot, pot);
            for (int i = 0; i < 3; i++) s.Prism(P(0.25f, 0.895f + i * 0.04f, zc), 10, 0.07f - i * 0.004f, 0.1f - i * 0.006f, 0.04f, Palette.Cream, Palette.FlowerWhite, false, Palette.Shade(Palette.Cream, 0.8f));
        }

        /// <summary>Something hung on the wall, by the seed: a painting, a clock, a shelf of jars, hanging pans or a candle sconce.</summary>
        private static void WallArt(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.2f;
            const float w = WallFace;
            switch ((k.seed & 0x7fffffff) % 5)
            {
                case 0:   // a landscape in a gilt frame: sky, hills, a red barn, the sun
                    s.Box(P(0f, 1.3f, w - 0.02f), P(0.72f, 0.52f, 0.04f), Palette.Gold);
                    s.Box(P(0f, 1.3f, w - 0.045f), P(0.62f, 0.42f, 0.01f), Palette.Shade(Palette.Glass, 1.05f));
                    s.Box(P(-0.1f, 1.17f, w - 0.052f), P(0.42f, 0.16f, 0.01f), Palette.Grass);
                    s.Box(P(0.16f, 1.2f, w - 0.052f), P(0.3f, 0.22f, 0.01f), Palette.GrassDark);
                    s.Box(P(-0.14f, 1.24f, w - 0.06f), P(0.1f, 0.08f, 0.01f), Palette.Barn);
                    s.Box(P(0.2f, 1.43f, w - 0.056f), P(0.07f, 0.07f, 0.01f), Palette.FlowerYellow);
                    break;
                case 1:   // a round clock with a pendulum case
                    s.Box(P(0f, 1.15f, w - 0.04f), P(0.16f, 0.34f, 0.07f), Palette.WoodDark);
                    s.Box(P(0f, 1.12f, w - 0.08f), P(0.03f, 0.18f, 0.01f), Palette.Gold);
                    s.Part(P(0f, 1.45f, w), new Vector3(-90f, 0f, 0f), Vector3.one);
                    s.Prism(Vector3.zero, 16, 0.19f, 0.19f, 0.06f, Palette.WoodDark, Palette.Wood, false, Palette.Wood);
                    s.Prism(P(0f, 0.06f, 0f), 16, 0.155f, 0.155f, 0.01f, Palette.Cream, Palette.Cream, false, Palette.FlowerWhite);
                    s.NoPart();
                    s.Box(P(0f, 1.49f, w - 0.075f), P(0.02f, 0.1f, 0.008f), Palette.Iron);
                    s.Box(P(0.05f, 1.45f, w - 0.077f), P(0.1f, 0.018f, 0.008f), Palette.Iron);
                    break;
                case 2:   // a shelf on brackets with jars and a little plant
                    s.Box(P(0f, 1.3f, w - 0.12f), P(0.86f, 0.04f, 0.24f), Palette.Wood, Palette.WoodLight, true);
                    for (int x = -1; x <= 1; x += 2) s.Box(P(0.32f * x, 1.2f, w - 0.06f), P(0.03f, 0.18f, 0.12f), Palette.WoodDark);
                    Color32[] jars = { Palette.Carrot, Palette.Berry, Palette.Lettuce };
                    for (int i = 0; i < 3; i++)
                    {
                        s.Prism(P(-0.3f + i * 0.18f, 1.32f, w - 0.12f), 8, 0.055f, 0.05f, 0.14f - i * 0.02f, Palette.Shade(jars[i], 0.85f), jars[i], false);
                        s.Prism(P(-0.3f + i * 0.18f, 1.46f - i * 0.02f, w - 0.12f), 8, 0.05f, 0.05f, 0.025f, Palette.WoodDark, Palette.Wood, false, Palette.Wood);
                    }
                    s.Prism(P(0.3f, 1.32f, w - 0.12f), 8, 0.06f, 0.075f, 0.1f, Palette.Mix(Palette.Barn, Palette.Carrot, 0.4f), Palette.Mix(Palette.Barn, Palette.Carrot, 0.4f), false, Palette.Soil);
                    s.Blob(P(0.3f, 1.47f, w - 0.12f), P(0.09f, 0.07f, 0.09f), 1, 0.15f, k.seed, Palette.LeafDark, Palette.Leaf);
                    break;
                case 3:   // pans and a ladle on a rail
                    s.Box(P(0f, 1.62f, w - 0.03f), P(0.86f, 0.03f, 0.03f), Palette.Iron);
                    float[] r = { 0.13f, 0.1f };
                    for (int i = 0; i < 2; i++)
                    {
                        float x = -0.24f + i * 0.4f;
                        s.Box(P(x, 1.52f, w - 0.04f), P(0.025f, 0.2f, 0.012f), Palette.Shade(Palette.Iron, 1.3f));
                        s.Part(P(x, 1.42f - r[i], w), new Vector3(-90f, 0f, 0f), Vector3.one);
                        s.Prism(Vector3.zero, 14, r[i], r[i] * 0.9f, 0.05f, Palette.Shade(Palette.Iron, 1.2f), Palette.Shade(Palette.Iron, 1.5f), false, Palette.Shade(Palette.Iron, 0.9f));
                        s.NoPart();
                    }
                    s.Box(P(0.38f, 1.45f, w - 0.04f), P(0.02f, 0.3f, 0.012f), Palette.Wood);
                    s.Blob(P(0.38f, 1.28f, w - 0.05f), P(0.05f, 0.035f, 0.03f), 0, 0f, k.seed, Palette.Wood, Palette.WoodLight);
                    break;
                default:  // two candle sconces round a small portrait
                    s.Box(P(0f, 1.35f, w - 0.02f), P(0.3f, 0.38f, 0.03f), Palette.WoodDark);
                    s.Box(P(0f, 1.35f, w - 0.04f), P(0.22f, 0.3f, 0.01f), Palette.Cream);
                    s.Blob(P(0f, 1.4f, w - 0.05f), P(0.05f, 0.06f, 0.01f), 0, 0f, k.seed, Palette.Shade(Palette.Bark, 1.2f), Palette.Shade(Palette.Bark, 1.3f));
                    s.Box(P(0f, 1.28f, w - 0.05f), P(0.12f, 0.08f, 0.01f), Palette.FlowerBlue);
                    for (int x = -1; x <= 1; x += 2)
                    {
                        s.Box(P(0.36f * x, 1.3f, w - 0.06f), P(0.03f, 0.03f, 0.12f), Palette.Iron);
                        s.Prism(P(0.36f * x, 1.3f, w - 0.12f), 8, 0.045f, 0.045f, 0.02f, Palette.Gold, Palette.Gold, true, Palette.Gold);
                        s.Prism(P(0.36f * x, 1.32f, w - 0.12f), 8, 0.02f, 0.02f, 0.12f, Palette.Cream, Palette.FlowerWhite, false, Palette.FlowerWhite);
                    }
                    B g = k.Use(Glow);
                    g.AoMin = 1f;
                    for (int x = -1; x <= 1; x += 2) g.Blob(P(0.36f * x, 1.48f, w - 0.12f), P(0.022f, 0.035f, 0.022f), 0, 0f, k.seed + x, Palette.Carrot, Palette.Glow);
                    break;
            }
        }

        /// <summary>An oval rug under a dining table and its chairs, long across the table (towards the laid places): a border, a field, a ring.</summary>
        private static void AreaRug(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0f;
            s.AoMin = 1f;
            Color32[] fields = { new Color32(84, 128, 104, 255), new Color32(74, 102, 150, 255), new Color32(190, 140, 70, 255), new Color32(150, 70, 80, 255) };
            Color32 field = fields[(k.seed & 0x7fffffff) % fields.Length];
            s.Part(P(0f, 0.004f, 0f), Vector3.zero, new Vector3(0.95f, 1f, 1.55f));
            s.Prism(Vector3.zero, 28, 1f, 1f, 0.006f, Palette.Cream, Palette.Cream, false, Palette.Cream);
            s.Prism(P(0f, 0.006f, 0f), 28, 0.93f, 0.93f, 0.002f, field, field, false, field);
            s.Prism(P(0f, 0.008f, 0f), 28, 0.7f, 0.7f, 0.002f, Palette.Gold, Palette.Gold, false, Palette.Gold);
            s.Prism(P(0f, 0.01f, 0f), 28, 0.64f, 0.64f, 0.002f, Palette.Shade(field, 1.12f), Palette.Shade(field, 1.12f), false, Palette.Shade(field, 1.12f));
            s.NoPart();
        }

        /// <summary>A standing lamp: a weighted foot, a brass pole and a pleated shade lit from inside.</summary>
        private static void FloorLamp(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            s.Prism(Vector3.zero, 12, 0.17f, 0.14f, 0.05f, Palette.WoodDark, Palette.Wood, false, Palette.Wood);
            s.Prism(P(0f, 0.05f, 0f), 8, 0.02f, 0.02f, 1.45f, Palette.Gold, Palette.Shade(Palette.Gold, 1.1f), false);
            Color32 shade = k.r.Next(2) == 0 ? new Color32(236, 214, 170, 255) : new Color32(214, 150, 120, 255);
            s.Prism(P(0f, 1.36f, 0f), 12, 0.26f, 0.15f, 0.3f, Palette.Shade(shade, 0.85f), shade, false);
            B g = k.Use(Glow);
            g.AoMin = 1f;
            g.Prism(P(0f, 1.36f, 0f), 12, 0.24f, 0.24f, 0.004f, Palette.Glow, Palette.Glow, true, Palette.Glow);
            g.Blob(P(0f, 1.42f, 0f), P(0.06f, 0.07f, 0.06f), 0, 0f, k.seed, Palette.Glow, Palette.Glow);
        }

        /// <summary>By the front door: a coat stand with a coat, a scarf and a hat, and a basket of umbrellas at its foot.</summary>
        private static void CoatRack(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.35f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                s.Rod(P(0f, 0.25f, 0f), P(Mathf.Cos(a) * 0.24f, 0.01f, Mathf.Sin(a) * 0.24f), 0.025f, 0.02f, 5, Palette.WoodDark, Palette.WoodDark);
            }
            s.Prism(P(0f, 0.2f, 0f), 8, 0.035f, 0.03f, 1.55f, Palette.WoodDark, Palette.Wood, false);
            s.Blob(P(0f, 1.78f, 0f), P(0.05f, 0.05f, 0.05f), 0, 0f, k.seed, Palette.WoodDark, Palette.Wood);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                s.Rod(P(0f, 1.6f, 0f), P(Mathf.Cos(a) * 0.17f, 1.7f, Mathf.Sin(a) * 0.17f), 0.015f, 0.012f, 5, Palette.Wood, Palette.WoodLight);
            }
            Color32 coat = k.r.Next(2) == 0 ? new Color32(110, 70, 50, 255) : new Color32(70, 92, 120, 255);
            s.Blob(P(0.12f, 1.25f, 0f), P(0.13f, 0.36f, 0.12f), 1, 0.08f, k.seed + 1, Palette.Shade(coat, 0.8f), coat);
            s.Blob(P(-0.1f, 1.45f, 0.04f), P(0.05f, 0.2f, 0.06f), 0, 0.1f, k.seed + 2, Palette.Shade(Palette.Barn, 0.85f), Palette.Barn);
            s.Prism(P(0f, 1.72f, -0.14f), 10, 0.15f, 0.15f, 0.02f, Palette.Shade(Palette.Hay, 0.85f), Palette.Hay, true, Palette.Hay);   // the hat brim
            s.Prism(P(0f, 1.74f, -0.14f), 10, 0.09f, 0.08f, 0.1f, Palette.Hay, Palette.Shade(Palette.Hay, 1.05f), false, Palette.Hay);
            s.Prism(P(0.14f, 0f, 0.2f), 10, 0.1f, 0.11f, 0.3f, Palette.Rope, Palette.Shade(Palette.Rope, 1.1f), false, Palette.WoodDark);
            for (int i = 0; i < 2; i++)
                s.Rod(P(0.12f + i * 0.05f, 0.1f, 0.2f), P(0.08f + i * 0.12f, 0.62f, 0.18f + i * 0.04f), 0.03f, 0.012f, 5, i == 0 ? Palette.FlowerBlue : Palette.Tomato, Palette.WoodDark);
        }

        /// <summary>A potted tree for the corners: a glazed pot and a leafy fig on a thin trunk.</summary>
        private static void PotPlant(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 glaze = k.r.Next(2) == 0 ? new Color32(70, 120, 150, 255) : Palette.Mix(Palette.Barn, Palette.Carrot, 0.4f);
            s.Prism(Vector3.zero, 12, 0.22f, 0.28f, 0.42f, Palette.Shade(glaze, 0.8f), glaze, false);
            s.Prism(P(0f, 0.42f, 0f), 12, 0.3f, 0.3f, 0.06f, Palette.Shade(glaze, 0.9f), Palette.Shade(glaze, 1.1f), true, Palette.Soil);
            s.Rod(P(0f, 0.45f, 0f), P(0.04f, 1.25f, 0.02f), 0.035f, 0.022f, 6, Palette.Bark, Palette.Shade(Palette.Bark, 1.15f));
            s.Rod(P(0.02f, 0.85f, 0.01f), P(-0.18f, 1.1f, 0.05f), 0.02f, 0.012f, 5, Palette.Bark, Palette.Bark);
            B f = k.Use(MatKind.Foliage);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.4f + k.F(0f, 0.5f), h = 0.85f + i * 0.07f, rr = 0.25f - i * 0.012f;
                f.Blob(P(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr), P(0.13f, 0.08f, 0.13f), 1, 0.2f, k.seed + i, Palette.LeafDark, i % 3 == 0 ? Palette.LeafLight : Palette.Leaf);
            }
        }

        /// <summary>A piece of a red runner rug: gold borders along it and a diamond in each tile, so the pieces join into one.</summary>
        private static void Rug(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0f;
            s.AoMin = 1f;
            Color32 red = new Color32(168, 52, 46, 255), deep = new Color32(124, 36, 36, 255);
            s.Box(P(0f, 0.006f, 0f), P(1.22f, 0.012f, 0.9f), Palette.Shade(red, 0.85f), red, false);
            for (int z = -1; z <= 1; z += 2)
            {
                s.Box(P(0f, 0.0125f, 0.37f * z), P(1.22f, 0.002f, 0.06f), Palette.Gold);
                s.Box(P(0f, 0.0125f, 0.3f * z), P(1.22f, 0.002f, 0.02f), Palette.Cream);
            }
            s.Part(P(0f, 0.0125f, 0f), 45f);
            s.Box(Vector3.zero, P(0.34f, 0.002f, 0.34f), Palette.Gold);
            s.Box(P(0f, 0.001f, 0f), P(0.24f, 0.002f, 0.24f), deep);
            s.Box(P(0f, 0.002f, 0f), P(0.08f, 0.002f, 0.08f), Palette.Cream);
            s.NoPart();
        }

        /// <summary>
        /// The menu board, standing on its counter's top (+Z is the back edge): a framed chalkboard on two posts, leaning back
        /// a little so the camera reads it, under a red header with a fork and knife round a plate and a serving dome on top.
        /// Today's dishes are drawn on it in chalk (a coloured dish, its name, a gold price), and an open menu lies on the counter.
        /// </summary>
        private static void MenuBoard(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 frame = k.V(Palette.Wood, 0.04f), slate = new Color32(46, 66, 57, 255);
            Color32 chalk = Palette.FlowerWhite, faint = Palette.Shade(Palette.FlowerWhite, 0.78f);
            Vector3 foot = P(0f, 0f, 0.36f);
            Quaternion lean = Quaternion.Euler(8f, 0f, 0f);

            // Everything on the board turns with it about its foot on the counter.
            s.Part(foot, new Vector3(8f, 0f, 0f), Vector3.one);
            for (int x = -1; x <= 1; x += 2)
                s.Box(P(0.47f * x, 0.66f, 0.05f), P(0.07f, 1.32f, 0.07f), Palette.WoodDark, Palette.Shade(Palette.WoodDark, 1.1f), false);
            s.Box(P(0f, 0.62f, 0.02f), P(0.92f, 0.8f, 0.05f), frame, Palette.WoodLight, true);
            s.Box(P(0f, 0.62f, 0f), P(0.8f, 0.68f, 0.03f), slate);
            const float face = -0.017f;
            s.Box(P(0f, 0.88f, face), P(0.36f, 0.035f, 0.004f), chalk);                 // the heading, underlined
            s.Box(P(0f, 0.84f, face), P(0.24f, 0.012f, 0.004f), faint);
            Color32[] dishes = { Palette.Tomato, Palette.Lettuce, Palette.Carrot, Palette.Wheat };
            for (int i = 0; i < 4; i++)
            {
                float y = 0.74f - i * 0.135f;
                Color32 dish = dishes[(i + k.seed) & 3];
                s.Box(P(-0.29f, y, face), P(0.085f, 0.085f, 0.004f), Palette.Shade(chalk, 0.95f));   // the plate, and the food on it
                s.Box(P(-0.29f, y, face - 0.003f), P(0.06f, 0.06f, 0.004f), dish);
                s.Box(P(-0.03f, y + 0.015f, face), P(0.32f - 0.04f * (i & 1), 0.022f, 0.004f), chalk);
                s.Box(P(-0.07f, y - 0.02f, face), P(0.22f, 0.012f, 0.004f), faint);
                s.Box(P(0.28f, y, face), P(0.05f, 0.05f, 0.004f), Palette.Gold);
            }
            s.Box(P(0f, 0.22f, -0.05f), P(0.86f, 0.03f, 0.09f), frame);                  // the chalk tray, a stick of chalk on it
            s.Box(P(0.22f, 0.245f, -0.06f), P(0.11f, 0.022f, 0.022f), chalk);
            s.Box(P(-0.1f, 0.245f, -0.055f), P(0.08f, 0.03f, 0.04f), Palette.Shade(Palette.Barn, 0.8f));   // and the duster
            s.Box(P(0f, 1.11f, 0.02f), P(1.02f, 0.22f, 0.08f), Palette.Barn, Palette.Shade(Palette.Barn, 1.12f), true);
            s.Box(P(0f, 1.11f, -0.006f), P(0.84f, 0.14f, 0.05f), Palette.Cream);
            s.Box(P(-0.15f, 1.11f, -0.034f), P(0.018f, 0.11f, 0.008f), Palette.Iron);    // fork
            for (int t = -1; t <= 1; t++) s.Box(P(-0.15f + 0.012f * t, 1.15f, -0.036f), P(0.006f, 0.04f, 0.008f), Palette.Iron);
            s.Box(P(0.15f, 1.11f, -0.034f), P(0.02f, 0.11f, 0.008f), Palette.Iron);       // knife
            s.Box(P(0f, 1.22f, 0.02f), P(0.4f, 0.025f, 0.18f), Palette.Gold);             // the dome's tray on the header
            // The plate between fork and knife, and the dome: their own parts, turned with the board.
            s.Part(foot + lean * P(0f, 1.11f, -0.031f), new Vector3(8f - 90f, 0f, 0f), Vector3.one);
            s.Prism(Vector3.zero, 14, 0.065f, 0.065f, 0.012f, Palette.Shade(Palette.FlowerWhite, 0.9f), Palette.FlowerWhite, false, Palette.FlowerWhite);
            s.Part(foot + lean * P(0f, 1.2325f, 0.02f), new Vector3(8f, 0f, 0f), Vector3.one);
            s.Prism(Vector3.zero, 12, 0.14f, 0.11f, 0.07f, Palette.Shade(Palette.Stone, 1.25f), Palette.Shade(Palette.Stone, 1.35f), false);
            s.Prism(P(0f, 0.07f, 0f), 12, 0.11f, 0.03f, 0.07f, Palette.Shade(Palette.Stone, 1.35f), Palette.Shade(Palette.Stone, 1.45f), false);
            s.Prism(P(0f, 0.14f, 0f), 8, 0.025f, 0.025f, 0.035f, Palette.Gold, Palette.Gold, false, Palette.Gold);
            s.NoPart();

            // On the counter's front half: a menu lying open, its red cover under two pages.
            s.Part(P(-0.12f, 0f, -0.22f), k.F(-20f, 20f));
            s.Box(P(0f, 0.008f, 0f), P(0.46f, 0.016f, 0.32f), Palette.Barn);
            for (int x = -1; x <= 1; x += 2)
            {
                s.Box(P(0.105f * x, 0.022f, 0f), P(0.2f, 0.012f, 0.29f), Palette.Cream);
                for (int l = 0; l < 3; l++) s.Box(P(0.105f * x, 0.029f, 0.08f - l * 0.07f), P(0.14f, 0.003f, 0.018f), Palette.Shade(Palette.Cream, 0.7f));
            }
            s.NoPart();
            // And a small vase of flowers on the other side.
            s.Prism(P(0.3f, 0f, -0.2f), 8, 0.045f, 0.06f, 0.12f, Palette.Water, Palette.Shade(Palette.Water, 1.15f), false);
            for (int f = 0; f < 3; f++)
            {
                Vector3 tip = P(0.3f + 0.04f * (f - 1), 0.25f + 0.02f * (f & 1), -0.2f + 0.02f * (f - 1));
                s.Rod(P(0.3f, 0.12f, -0.2f), tip, 0.008f, 0.006f, 4, Palette.LeafDark, Palette.Leaf);
                s.Blob(tip, P(0.035f, 0.03f, 0.035f), 0, 0.05f, k.seed + f, Palette.Flowers[((k.seed & 0xffff) + f) % Palette.Flowers.Length], Palette.Flowers[((k.seed & 0xffff) + f) % Palette.Flowers.Length]);
            }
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
            // A place laid on each long side (the generator turns those sides to the chairs): plate, fork, knife, a cup.
            Color32[] food = { Palette.Tomato, Palette.Lettuce, Palette.Carrot, Palette.Wheat, Palette.MushroomCap };
            for (int side = -1; side <= 1; side += 2)
            {
                float z = 0.24f * side;
                s.Prism(P(0f, 0.771f, z), 14, 0.12f, 0.12f, 0.012f, Palette.Shade(Palette.FlowerWhite, 0.85f), Palette.FlowerWhite, false, Palette.FlowerWhite);
                s.Prism(P(0f, 0.783f, z), 14, 0.085f, 0.085f, 0.003f, Palette.Shade(Palette.FlowerBlue, 1.2f), Palette.Shade(Palette.FlowerBlue, 1.25f), false, Palette.Shade(Palette.FlowerBlue, 1.25f));
                if (k.r.Next(3) > 0)
                {
                    Color32 dish = food[k.r.Next(food.Length)];
                    s.Blob(P(0f, 0.8f, z), P(0.06f, 0.025f, 0.05f), 0, 0.2f, k.seed + side, Palette.Shade(dish, 0.85f), dish);
                }
                s.Box(P(-0.17f, 0.774f, z), P(0.022f, 0.006f, 0.17f), Palette.Stone);
                s.Box(P(0.17f, 0.774f, z), P(0.024f, 0.006f, 0.17f), Palette.Stone);
                s.Prism(P(0.3f, 0.765f, z * 0.8f), 8, 0.035f, 0.042f, 0.09f, Palette.Shade(Palette.Cream, 0.9f), Palette.Cream, false, Palette.Shade(Palette.Wood, 0.7f));
            }
            s.Prism(P(-0.3f, 0.765f, 0f), 8, 0.05f, 0.045f, 0.02f, Palette.Gold, Palette.Gold, false, Palette.Gold);
            s.Prism(P(-0.3f, 0.785f, 0f), 8, 0.022f, 0.022f, 0.12f, Palette.Cream, Palette.FlowerWhite, false, Palette.FlowerWhite);
            B g = k.Use(Glow);
            g.AoMin = 1f;
            g.Blob(P(-0.3f, 0.93f, 0f), P(0.022f, 0.035f, 0.022f), 0, 0f, k.seed, Palette.Carrot, Palette.Glow);
            if (k.r.Next(2) == 0)
            {
                B v = k.Use(MatKind.Scenery);
                v.Prism(P(0.02f, 0.77f, 0f), 7, 0.05f, 0.04f, 0.12f, Palette.Slate, Palette.Slate, false);
                B f = k.Use(MatKind.Foliage);
                f.Blob(P(0.02f, 0.93f, 0f), P(0.06f, 0.05f, 0.06f), 0, 0.15f, k.seed, Palette.FlowerYellow, Palette.FlowerWhite);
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
            // The back on -Z: the generator turns a chair's +Z towards its table.
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.18f * x, 0.72f, -0.19f), P(0.05f, 0.5f, 0.05f), Palette.WoodDark);
            s.Box(P(0f, 0.88f, -0.19f), P(0.42f, 0.12f, 0.04f), wood, Palette.WoodLight, true);
            s.Box(P(0f, 0.68f, -0.19f), P(0.38f, 0.06f, 0.03f), wood);
            s.Box(P(0f, 0.49f, 0.02f), P(0.36f, 0.025f, 0.34f), Palette.Shade(Palette.Barn, 0.95f));   // a seat cushion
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

        // ---- station side props: what each special counter is for, on its back corner (Dress.Station, half size) ----

        /// <summary>Pantry: a shelf of preserve jars over sacks and fresh vegetables.</summary>
        private static void PantryShelf(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.4f;
            Color32 wood = k.V(Palette.Wood, 0.05f);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.43f * x, 0.5f, 0.1f), P(0.06f, 1.0f, 0.34f), Palette.WoodDark);
            s.Box(P(0f, 0.5f, 0.26f), P(0.86f, 1.0f, 0.03f), Palette.Shade(wood, 0.8f));
            for (int i = 0; i < 3; i++) s.Box(P(0f, 0.03f + i * 0.45f, 0.1f), P(0.86f, 0.05f, 0.34f), wood, Palette.WoodLight, false);
            Color32[] fill = { Palette.Berry, Palette.Carrot, Palette.LeafDark, Palette.Gold, Palette.Tomato, Palette.Onion };
            for (int row = 1; row <= 2; row++)
                for (int j = 0; j < 3; j++)
                {
                    Color32 c = fill[k.r.Next(fill.Length)];
                    Vector3 at = P(-0.25f + 0.25f * j, 0.055f + 0.45f * row, 0.08f);
                    s.Prism(at, 8, 0.075f, 0.075f, 0.2f, Palette.Shade(c, 0.85f), c, false);
                    s.Prism(at + P(0f, 0.2f, 0f), 8, 0.06f, 0.06f, 0.04f, Palette.WoodDark, Palette.Wood, false, Palette.Wood);
                }
            s.Blob(P(-0.2f, 0.2f, 0.08f), P(0.17f, 0.15f, 0.13f), 1, 0.05f, k.seed, Palette.Shade(Palette.Rope, 0.85f), Palette.Rope);
            s.Blob(P(0.12f, 0.13f, 0.04f), P(0.09f, 0.08f, 0.09f), 1, 0.05f, k.seed + 1, Palette.Shade(Palette.Tomato, 0.8f), Palette.Tomato);
            s.Blob(P(0.3f, 0.14f, 0.08f), P(0.1f, 0.09f, 0.1f), 1, 0.1f, k.seed + 2, Palette.Shade(Palette.Lettuce, 0.8f), Palette.Lettuce);
        }

        /// <summary>Cold room: a stack of ice blocks with a fish on top.</summary>
        private static void IceChest(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Color32 ice = Palette.Mix(Palette.Glass, Palette.FlowerWhite, 0.35f), deep = Palette.Mix(Palette.Water, Palette.Glass, 0.5f);
            s.Box(P(-0.2f, 0.17f, 0.05f), P(0.36f, 0.34f, 0.36f), deep, ice, false);
            s.Box(P(0.2f, 0.15f, 0.1f), P(0.32f, 0.3f, 0.32f), deep, ice, false);
            s.Part(P(0f, 0.32f, 0.08f), 18f);
            s.Box(P(0f, 0.15f, 0f), P(0.32f, 0.3f, 0.32f), deep, Palette.Foam, false);
            s.NoPart();
            Color32 skin = Palette.Mix(Palette.Stone, Palette.Water, 0.4f);
            s.Blob(P(-0.02f, 0.68f, 0.08f), P(0.2f, 0.065f, 0.075f), 1, 0.02f, k.seed, Palette.Shade(skin, 0.8f), Palette.Mix(skin, Palette.FlowerWhite, 0.3f));
            s.Leaf(P(0.17f, 0.68f, 0.08f), P(0.32f, 0.74f, 0.08f), P(0f, 0f, 0.07f), skin, Palette.Shade(skin, 0.8f));
            s.Leaf(P(0.17f, 0.68f, 0.08f), P(0.32f, 0.62f, 0.08f), P(0f, 0f, 0.07f), skin, Palette.Shade(skin, 0.8f));
        }

        /// <summary>Barn: a tied hay bale and a pail of milk.</summary>
        private static void HayBale(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.35f;
            Color32 hay = k.V(Palette.Hay, 0.04f);
            s.Box(P(-0.12f, 0.21f, 0.1f), P(0.7f, 0.42f, 0.46f), Palette.Shade(hay, 0.82f), hay, false);
            for (int i = -1; i <= 1; i += 2) s.Box(P(-0.12f + 0.2f * i, 0.21f, 0.1f), P(0.04f, 0.43f, 0.47f), Palette.Rope);
            for (int i = 0; i < 5; i++)
            {
                Vector3 root = P(-0.4f + 0.14f * i, 0.42f, 0.1f + k.F(-0.15f, 0.15f));
                s.Blade(root, root + P(k.F(-0.06f, 0.06f), 0.08f, 0f), P(0.012f, 0f, 0f), hay, Palette.Wheat);
            }
            Vector3 pail = P(0.34f, 0f, -0.16f);
            s.Prism(pail, 10, 0.12f, 0.15f, 0.3f, Palette.Shade(Palette.Iron, 1.2f), Palette.Shade(Palette.Iron, 1.5f), false, Palette.Cream);
            s.Prism(pail + P(0f, 0.27f, 0f), 10, 0.155f, 0.155f, 0.03f, Palette.Iron, Palette.Iron, false);
            s.Rod(pail + P(-0.15f, 0.3f, 0f), pail + P(0f, 0.44f, 0f), 0.012f, 0.012f, 4, Palette.Iron, Palette.Iron);
            s.Rod(pail + P(0f, 0.44f, 0f), pail + P(0.15f, 0.3f, 0f), 0.012f, 0.012f, 4, Palette.Iron, Palette.Iron);
        }

        /// <summary>Hen house: a straw nest with eggs.</summary>
        private static void Nest(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Color32 straw = k.V(Palette.Hay, 0.05f);
            s.Box(P(0f, 0.08f, 0.05f), P(0.8f, 0.16f, 0.6f), Palette.WoodDark, Palette.Wood, false);
            s.Prism(P(0f, 0.16f, 0.05f), 12, 0.3f, 0.34f, 0.12f, Palette.Shade(straw, 0.8f), straw, false, Palette.Shade(straw, 0.7f));
            for (int i = 0; i < 10; i++)
            {
                float a = i * 0.628f + k.F(-0.2f, 0.2f);
                Vector3 root = P(Mathf.Cos(a) * 0.3f, 0.27f, 0.05f + Mathf.Sin(a) * 0.3f);
                s.Blade(root, root + P(Mathf.Cos(a) * 0.08f, 0.06f, Mathf.Sin(a) * 0.08f), P(-Mathf.Sin(a) * 0.012f, 0f, Mathf.Cos(a) * 0.012f), straw, Palette.Wheat);
            }
            for (int i = 0; i < 3; i++)
                s.Blob(P(-0.12f + 0.12f * i, 0.32f, 0.05f + (i == 1 ? -0.08f : 0.04f)), P(0.075f, 0.095f, 0.075f), 1, 0f, k.seed + i, Palette.Cream, Palette.FlowerWhite);
        }

        /// <summary>Pig sty: a wooden trough of mash with a few vegetables.</summary>
        private static void Trough(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Color32 wood = k.V(Palette.Wood, 0.05f);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.36f * x, 0.07f, 0.05f), P(0.08f, 0.14f, 0.44f), Palette.WoodDark);
            s.Box(P(0f, 0.17f, -0.12f), P(0.92f, 0.22f, 0.05f), Palette.Shade(wood, 0.85f), wood, false);
            s.Box(P(0f, 0.17f, 0.22f), P(0.92f, 0.22f, 0.05f), Palette.Shade(wood, 0.85f), wood, false);
            for (int x = -1; x <= 1; x += 2) s.Box(P(0.44f * x, 0.17f, 0.05f), P(0.05f, 0.22f, 0.34f), wood);
            s.Box(P(0f, 0.1f, 0.05f), P(0.84f, 0.06f, 0.3f), Palette.WoodDark);
            s.Box(P(0f, 0.22f, 0.05f), P(0.84f, 0.04f, 0.3f), Palette.Mix(Palette.Soil, Palette.Hay, 0.5f));
            s.Blob(P(-0.2f, 0.27f, 0.02f), P(0.07f, 0.05f, 0.06f), 0, 0.1f, k.seed, Palette.Shade(Palette.Potato, 0.8f), Palette.Potato);
            s.Rod(P(0.05f, 0.26f, 0.1f), P(0.24f, 0.26f, 0f), 0.04f, 0.01f, 6, Palette.Carrot, Palette.Shade(Palette.Carrot, 0.85f));
            s.Blob(P(0.3f, 0.27f, 0.12f), P(0.07f, 0.06f, 0.07f), 0, 0.05f, k.seed + 1, Palette.Shade(Palette.Lettuce, 0.8f), Palette.Lettuce);
        }

        /// <summary>Bun bakery: a wicker basket of round buns.</summary>
        private static void BunBasket(Kit k)
        {
            B s = k.Use(MatKind.Scenery);
            s.AoTo = 0.3f;
            Color32 wicker = Palette.Shade(Palette.Hay, 0.75f), crust = Palette.Mix(Palette.Wheat, Palette.Carrot, 0.35f);
            s.Prism(P(0f, 0f, 0.05f), 12, 0.3f, 0.38f, 0.22f, Palette.Shade(wicker, 0.85f), wicker, true, Palette.Shade(wicker, 0.6f));
            s.Prism(P(0f, 0.2f, 0.05f), 12, 0.385f, 0.385f, 0.04f, Palette.Shade(wicker, 0.9f), Palette.Hay, false);
            float[] xs = { -0.16f, 0.14f, 0f, -0.05f, 0.18f };
            float[] zs = { -0.08f, -0.1f, 0.14f, 0f, 0.12f };
            for (int i = 0; i < 5; i++)
                s.Blob(P(xs[i], i == 3 ? 0.33f : 0.25f, 0.05f + zs[i]), P(0.13f, 0.09f, 0.13f), 1, 0.04f, k.seed + i, Palette.Shade(crust, 0.85f), crust);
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
