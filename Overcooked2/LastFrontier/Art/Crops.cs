using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using B = LastFrontier.Art.MeshKit.Builder;

namespace LastFrontier.Art
{
    /// <summary>Farm plots, forage nodes and the wheat sheaf. Meshes are built once per look and shared.</summary>
    public static class Crops
    {
        private const string PlotName = "LF_Plot";
        private const string ForageName = "LF_Forage";

        private static readonly Dictionary<string, Mesh> s_meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<int, Mesh> s_wheat = new Dictionary<int, Mesh>();

        /// <summary>Raised soil bed over the plot counter (built once) and the crop at stage 0..4 (0 = bare tilled soil).</summary>
        public static void SetPlot(GameObject plotStation, string crop, int stage, double water)
        {
            if (plotStation == null) return;
            try
            {
                PlotLook look = PlotLook.Of(plotStation);
                crop = crop ?? "";
                if (crop.Length == 0) stage = 0;
                stage = Mathf.Clamp(stage, 0, 4);
                bool wet = water >= LastFrontier.Core.Defs.DryBelow;
                if (look.Ready && look.Crop == crop && look.Stage == stage && look.Wet == wet) return;
                look.Soil.sharedMesh = Cached("soil|" + wet, delegate { return SoilMesh(wet); });
                string c = crop;
                int st = stage;
                Mesh plants = stage == 0 ? null : Cached("crop|" + crop + "|" + stage, delegate { return CropMesh(c, st); });
                look.Plants.sharedMesh = plants;
                look.PlantsRenderer.enabled = plants != null;
                look.Crop = crop;
                look.Stage = stage;
                look.Wet = wet;
                look.Ready = true;
            }
            catch (Exception e)
            {
                Plugin.Fail("Crops.SetPlot", e);
            }
        }

        /// <summary>The look a live stand-in item gets in a Frontier scene: a wheat sheaf, a jar, a sack or a seed pouch. "" = none.</summary>
        public static string LookOf(string good, bool fromSeedCrate)
        {
            if (fromSeedCrate) return "pouch|" + good;
            switch (good)
            {
                case "wheat": return "wheat";
                case "jam": case "pickles": case "dried_mushroom": return "jar|" + good;
                case "salt": case "compost": case "feed": return "sack|" + good;
                default: return "";
            }
        }

        /// <summary>Redraws a live item with a look from LookOf; components and colliders stay as they are.</summary>
        public static void Restyle(GameObject item, string look)
        {
            if (item == null || string.IsNullOrEmpty(look)) return;
            try
            {
                Material food = Mats.Get(MatKind.Food);
                bool drawn = false;
                foreach (MeshFilter f in item.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f == null || f.sharedMesh == null) continue;
                    if (f.sharedMesh.name.StartsWith("LF_", StringComparison.Ordinal)) { drawn = true; continue; }
                    MeshRenderer r = f.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    drawn = true;
                    f.sharedMesh = LookFor(f.sharedMesh.bounds, f.sharedMesh.GetInstanceID(), look);
                    Material[] mats = r.sharedMaterials;
                    if (mats == null || mats.Length <= 1) r.sharedMaterial = food;
                    else
                    {
                        for (int i = 0; i < mats.Length; i++) mats[i] = food;
                        r.sharedMaterials = mats;
                    }
                }
                // Skinned meshes (the whole tomato, a sliced lettuce: slicing is a blend shape) are drawn where their bones
                // are, not at their own transform, and the game's IngredientMeshVisibility turns them back on whenever it
                // sets the item up. So they lose their materials (nothing left to draw, whoever enables them), and an item
                // with no plain mesh above gets one look of its own, fitted to where the skinned item is drawn.
                SkinnedMeshRenderer[] skins = item.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                bool any = false;
                Bounds world = new Bounds();
                int id = 0;
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    if (skin == null) continue;
                    if (skin.sharedMesh != null && skin.sharedMaterials.Length > 0)
                    {
                        if (!any) { world = skin.bounds; id = skin.sharedMesh.GetInstanceID(); }
                        else world.Encapsulate(skin.bounds);
                        any = true;
                    }
                    skin.sharedMaterials = new Material[0];
                    skin.enabled = false;
                }
                if (any && !drawn && item.transform.Find("LF_look") == null)
                {
                    var look3d = new GameObject("LF_look");
                    look3d.transform.SetParent(item.transform, false);
                    look3d.AddComponent<MeshFilter>().sharedMesh = LookFor(LocalBounds(item.transform, world), id, look);
                    look3d.AddComponent<MeshRenderer>().sharedMaterial = food;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Crops.Restyle", e);
            }
        }

        /// <summary>Mushroom patch, berry bush or wood pile on a forage counter; regrowing nodes look picked; rare nodes sparkle while available.</summary>
        public static void SetForage(GameObject nodeStation, string good, bool available, bool rareNode)
        {
            if (nodeStation == null) return;
            try
            {
                good = good ?? "";
                ForageLook look = ForageLook.Of(nodeStation, good);
                if (look.Ready && look.Good == good && look.Available == available && look.Rare == rareNode) return;
                string g = good;
                bool av = available;
                look.Top.sharedMesh = Cached("forage|" + good + "|" + available, delegate { return ForageMesh(g, av); });
                look.TopRenderer.sharedMaterial = Mats.Get(good == "berries" ? MatKind.Foliage : MatKind.Scenery);
                look.Sparkle.SetActive(rareNode && available);
                look.Good = good;
                look.Available = available;
                look.Rare = rareNode;
                look.Ready = true;
            }
            catch (Exception e)
            {
                Plugin.Fail("Crops.SetForage", e);
            }
        }

        /// <summary>A buzzing cloud over a hive while its swarm is out.</summary>
        public static void SetSwarm(GameObject hive, bool on)
        {
            if (hive == null) return;
            try
            {
                Transform cloud = hive.transform.Find("LF_Swarm");
                if (cloud == null)
                {
                    if (!on) return;
                    Vector3 center, size;
                    float top;
                    Dress.Footprint(hive, out center, out size, out top);
                    Transform holder = Dress.Child(hive, "LF_Swarm", new Vector3(center.x, top + 0.9f, center.z));
                    var b = new MeshKit.Builder();
                    var r = new System.Random(7);
                    for (int i = 0; i < 14; i++)
                    {
                        float a = (float)(r.NextDouble() * Math.PI * 2), d = 0.25f + (float)r.NextDouble() * 0.75f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * d, (float)r.NextDouble() * 0.6f - 0.3f, Mathf.Sin(a) * d);
                        b.Box(p, new Vector3(0.09f, 0.07f, 0.07f), i % 2 == 0 ? Palette.Wheat : Palette.Iron);
                    }
                    Transform spin = new GameObject("LF_SwarmSpin").transform;
                    spin.SetParent(holder, false);
                    Props.Renderer(spin, "LF_Bees", b.Build("swarm"), (int)MatKind.Scenery);
                    Dress.Ticker().Spin.Add(spin);
                    cloud = holder;
                }
                if (cloud.gameObject.activeSelf != on) cloud.gameObject.SetActive(on);
            }
            catch (Exception e)
            {
                Plugin.Fail("Crops.SetSwarm", e);
            }
        }

        private delegate Mesh MeshMaker();

        private static Mesh Cached(string key, MeshMaker make)
        {
            Mesh m;
            if (s_meshes.TryGetValue(key, out m) && m != null) return m;
            m = make();
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s_meshes[key] = m;
            return m;
        }

        // ---- plot ----

        internal sealed class PlotLook : MonoBehaviour
        {
            public MeshFilter Soil, Plants;
            public MeshRenderer PlantsRenderer;
            public string Crop = "";
            public int Stage;
            public bool Wet, Ready;

            public static PlotLook Of(GameObject station)
            {
                Transform t = station.transform.Find(PlotName);
                PlotLook look = t != null ? t.GetComponent<PlotLook>() : null;
                if (look != null) return look;
                if (t != null) Object.DestroyImmediate(t.gameObject);

                Vector3 center, size;
                float top;
                Dress.Footprint(station, out center, out size, out top);
                float h = top - center.y;
                Transform root = Dress.Child(station, PlotName, center);
                look = root.gameObject.AddComponent<PlotLook>();
                var owned = root.gameObject.AddComponent<OwnedAssets>();

                var b = new B();
                Dress.Block(b, size.x * 0.5f, size.z * 0.5f, h, Dress.CoverStyle.Planks, new System.Random(Dress.Seed(station.name)));
                Mesh frame = b.Build("plot_frame");
                owned.Items.Add(frame);
                Props.Renderer(root, "LF_Frame", frame, (int)MatKind.Usable);

                MeshRenderer soil = Props.Renderer(root, "LF_Soil", null, (int)MatKind.Usable);
                soil.transform.localPosition = new Vector3(0f, h + 0.012f, 0f);
                soil.transform.localScale = new Vector3(size.x - 0.04f, 1f, size.z - 0.04f);
                look.Soil = soil.GetComponent<MeshFilter>();

                MeshRenderer plants = Props.Renderer(root, "LF_Plants", null, (int)MatKind.Foliage);
                plants.transform.localPosition = new Vector3(0f, h + 0.03f, 0f);
                plants.transform.localRotation = Quaternion.Euler(0f, 90f * (Dress.Seed(station.name) % 4), 0f);
                plants.transform.localScale = new Vector3(size.x / 1.2f, 1f, size.z / 1.2f);
                plants.enabled = false;
                look.Plants = plants.GetComponent<MeshFilter>();
                look.PlantsRenderer = plants;

                Dress.RefreshHighlight(station);
                return look;
            }
        }

        /// <summary>Tilled soil, 1 x 1 around the origin (scaled to the bed): three ridges along X.</summary>
        private static Mesh SoilMesh(bool wet)
        {
            var b = new B();
            b.AoMin = 1f;
            Color32 low = wet ? Palette.Shade(Palette.SoilWet, 0.85f) : Palette.Shade(Palette.Soil, 0.85f);
            Color32 high = wet ? Palette.SoilWet : Palette.Mix(Palette.Soil, Palette.Dirt, 0.25f);
            b.Quad(new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f), low, false);
            for (int i = 0; i < 3; i++)
            {
                float z = -0.33f + i * 0.33f, w = 0.14f, y = 0.045f;
                b.Quad(new Vector3(-0.5f, 0.001f, z - w), new Vector3(-0.5f, y, z), new Vector3(0.5f, y, z), new Vector3(0.5f, 0.001f, z - w), low, high, high, low, false);
                b.Quad(new Vector3(-0.5f, y, z), new Vector3(-0.5f, 0.001f, z + w), new Vector3(0.5f, 0.001f, z + w), new Vector3(0.5f, y, z), high, low, low, high, false);
            }
            var r = new System.Random(wet ? 7 : 3);
            for (int i = 0; i < 6; i++)
            {
                float s = 0.02f + (float)r.NextDouble() * 0.015f;
                b.Box(new Vector3((float)r.NextDouble() - 0.5f, 0.01f, (float)r.NextDouble() - 0.5f) * 0.9f, new Vector3(s, s, s), Palette.Stone, Palette.Shade(Palette.Stone, 1.08f), false);
            }
            return b.Build(wet ? "soil_wet" : "soil_dry");
        }

        private static Vector3[] Grid(int nx, int nz, float span, System.Random r, float jitter)
        {
            var p = new Vector3[nx * nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = nx == 1 ? 0f : -span + 2f * span * i / (nx - 1);
                    float z = nz == 1 ? 0f : -span + 2f * span * j / (nz - 1);
                    p[i * nz + j] = new Vector3(x + J(r, jitter), 0f, z + J(r, jitter));
                }
            return p;
        }

        private static float J(System.Random r, float a)
        {
            return ((float)r.NextDouble() * 2f - 1f) * a;
        }

        private static Vector3 Dir(float angle, float len, float up)
        {
            return new Vector3(Mathf.Cos(angle) * len, up, Mathf.Sin(angle) * len);
        }

        /// <summary>Plants on a 1.2 m bed (origin at the soil surface) for one crop and stage 1..4.</summary>
        private static Mesh CropMesh(string crop, int stage)
        {
            var b = new B();
            b.Flat = false;
            b.AoTo = 0.15f; b.AoMin = 0.7f;
            b.Sway = 0.35f; b.SwayTo = 0.55f;
            // Same seed for every stage: a plant keeps its spot as it grows.
            var r = new System.Random(Dress.Seed(crop));
            switch (crop)
            {
                case "tomato": Tomato(b, r, stage); break;
                case "carrot": Carrot(b, r, stage); break;
                case "potato": Potato(b, r, stage); break;
                case "onion": Onion(b, r, stage); break;
                case "wheat": Wheat(b, r, stage); break;
                case "lettuce": Lettuce(b, r, stage, Palette.Lettuce); break;
                case "cucumber": Cucumber(b, r, stage); break;
                default: Lettuce(b, r, stage, Palette.Gold); break;
            }
            return b.Build("crop_" + crop + "_" + stage);
        }

        private static void Sprout(B b, System.Random r, Vector3 p, float size)
        {
            float a = (float)r.NextDouble() * 6.28f;
            for (int i = 0; i < 2; i++)
            {
                float ai = a + i * Mathf.PI;
                b.Leaf(p, p + Dir(ai, 0.06f * size, 0.06f * size), Dir(ai + 1.57f, 0.025f * size, 0f), Palette.LeafDark, Palette.LeafLight);
            }
            b.Blade(p, p + new Vector3(0f, 0.05f * size, 0f), new Vector3(0.006f, 0f, 0f), Palette.LeafDark, Palette.Leaf);
        }

        private static void Rosette(B b, System.Random r, Vector3 p, int n, float len, float up, Color32 inner, Color32 outer)
        {
            float a = (float)r.NextDouble() * 6.28f;
            for (int i = 0; i < n; i++)
            {
                float ai = a + i * 6.28f / n + J(r, 0.3f);
                b.Leaf(p, p + Dir(ai, len, up), Dir(ai + 1.57f, len * 0.35f, 0f), inner, outer);
            }
        }

        private static void Tomato(B b, System.Random r, int stage)
        {
            foreach (Vector3 p in Grid(2, 2, 0.26f, r, 0.03f))
            {
                if (stage == 1) { Sprout(b, r, p, 1f); continue; }
                float h = stage == 2 ? 0.22f : 0.46f;
                b.Rod(p, p + new Vector3(0.01f, h, 0.01f), 0.016f, 0.01f, 5, Palette.LeafDark, Palette.Leaf);
                if (stage == 2) { Rosette(b, r, p + new Vector3(0f, 0.12f, 0f), 4, 0.12f, 0.05f, Palette.LeafDark, Palette.Leaf); continue; }
                b.Rod(p + new Vector3(0.05f, 0f, 0.05f), p + new Vector3(0.05f, 0.58f, 0.05f), 0.012f, 0.012f, 4, Palette.WoodDark, Palette.Wood);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 2.1f + J(r, 0.3f), y = 0.14f + i * 0.055f;
                    b.Blob(p + Dir(a, 0.07f, y), new Vector3(0.075f, 0.055f, 0.075f), 0, 0.15f, r.Next(), Palette.LeafDark, Palette.Leaf);
                }
                if (stage < 4) continue;
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.6f + 0.5f + J(r, 0.3f), y = 0.13f + i * 0.07f;
                    b.Blob(p + Dir(a, 0.11f, y), new Vector3(0.05f, 0.046f, 0.05f), 1, 0.04f, r.Next(), Palette.Shade(Palette.Tomato, 0.8f), Palette.Shade(Palette.Tomato, 1.1f));
                }
            }
        }

        // Vines on a little A-frame trellis, broad leaves, long green fruit hanging when ripe.
        private static void Cucumber(B b, System.Random r, int stage)
        {
            Color32 skin = new Color32(74, 140, 62, 255), light = new Color32(128, 186, 92, 255);
            foreach (Vector3 p in Grid(2, 2, 0.26f, r, 0.03f))
            {
                if (stage == 1) { Sprout(b, r, p, 1f); continue; }
                if (stage == 2) { Rosette(b, r, p + new Vector3(0f, 0.03f, 0f), 4, 0.11f, 0.04f, Palette.LeafDark, Palette.Leaf); continue; }
                for (int x = -1; x <= 1; x += 2)
                    b.Rod(p + new Vector3(0.09f * x, 0f, 0f), p + new Vector3(0.02f * x, 0.5f, 0f), 0.01f, 0.01f, 4, Palette.WoodDark, Palette.Wood);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 2.4f + J(r, 0.3f), y = 0.1f + i * 0.08f;
                    b.Blob(p + Dir(a, 0.08f, y), new Vector3(0.08f, 0.03f, 0.08f), 0, 0.2f, r.Next(), Palette.LeafDark, Palette.Leaf);
                }
                if (stage < 4) continue;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 top = p + Dir(i * 2.1f + J(r, 0.3f), 0.1f, 0.34f - i * 0.07f);
                    b.Rod(top, top + new Vector3(0.01f, -0.16f, 0.01f), 0.028f, 0.022f, 6, light, skin);
                }
            }
        }

        private static void Lettuce(B b, System.Random r, int stage, Color32 head)
        {
            foreach (Vector3 p in Grid(3, 3, 0.34f, r, 0.03f))
            {
                if (stage == 1) { Sprout(b, r, p, 0.8f); continue; }
                if (stage == 2) { Rosette(b, r, p, 5, 0.09f, 0.04f, Palette.LeafDark, Palette.Leaf); continue; }
                float s = stage == 3 ? 0.08f : 0.115f;
                Rosette(b, r, p, stage == 3 ? 6 : 7, s + 0.06f, 0.06f, Palette.LeafDark, Palette.Leaf);
                b.Blob(p + new Vector3(0f, s * 0.7f, 0f), new Vector3(s, s * 0.8f, s), 1, 0.1f, r.Next(), Palette.Shade(head, 0.85f), stage == 4 ? Palette.Shade(head, 1.12f) : head);
            }
        }

        private static void Carrot(B b, System.Random r, int stage)
        {
            foreach (Vector3 p in Grid(4, 3, 0.36f, r, 0.02f))
            {
                if (stage == 1) { Sprout(b, r, p, 0.7f); continue; }
                int n = stage == 2 ? 3 : 6;
                float h = stage == 2 ? 0.1f : 0.2f;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 6.28f / n + J(r, 0.4f);
                    Vector3 tip = p + Dir(a, h * 0.35f, h * (0.8f + (float)r.NextDouble() * 0.3f));
                    b.Leaf(p, tip, Dir(a + 1.57f, 0.022f, 0f), Palette.LeafDark, Palette.LeafLight);
                }
                if (stage == 4)
                    b.Prism(p + new Vector3(0f, -0.01f, 0f), 6, 0.036f, 0.03f, 0.035f, Palette.Shade(Palette.Carrot, 0.85f), Palette.Carrot, false);
            }
        }

        private static void Potato(B b, System.Random r, int stage)
        {
            foreach (Vector3 p in Grid(2, 2, 0.26f, r, 0.03f))
            {
                if (stage == 1) { Sprout(b, r, p, 1.1f); continue; }
                if (stage == 2) { Rosette(b, r, p, 5, 0.12f, 0.08f, Palette.LeafDark, Palette.Leaf); continue; }
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.1f + J(r, 0.4f);
                    b.Blob(p + Dir(a, 0.07f, 0.1f), new Vector3(0.11f, 0.08f, 0.11f), 1, 0.15f, r.Next(), Palette.LeafDark, Palette.Leaf);
                }
                if (stage < 4) continue;
                for (int i = 0; i < 3; i++)
                    b.Blob(p + Dir(i * 2.1f, 0.06f, 0.2f), new Vector3(0.025f, 0.018f, 0.025f), 0, 0.1f, r.Next(), Palette.FlowerYellow, Palette.FlowerWhite);
                for (int i = 0; i < 2; i++)
                    b.Blob(p + Dir(i * 3.1f + 0.8f, 0.15f, 0.005f), new Vector3(0.045f, 0.03f, 0.035f), 0, 0.12f, r.Next(), Palette.Shade(Palette.Potato, 0.8f), Palette.Potato);
            }
        }

        private static void Onion(B b, System.Random r, int stage)
        {
            foreach (Vector3 p in Grid(3, 3, 0.34f, r, 0.03f))
            {
                int n = stage == 1 ? 1 : stage == 2 ? 3 : 4;
                float h = stage == 1 ? 0.05f : stage == 2 ? 0.12f : 0.22f;
                Color32 tip = stage == 4 ? Palette.Hay : Palette.Leaf;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 6.28f / n + J(r, 0.3f);
                    float lean = stage == 4 ? 0.09f : 0.03f;
                    b.Rod(p, p + Dir(a, lean, h * (0.85f + (float)r.NextDouble() * 0.3f)), 0.009f, 0.004f, 4, Palette.LeafDark, tip);
                }
                if (stage < 3) continue;
                float s = stage == 3 ? 0.03f : 0.055f;
                b.Blob(p + new Vector3(0f, s * 0.4f, 0f), new Vector3(s, s * 0.9f, s), 1, 0.05f, r.Next(), Palette.Shade(Palette.Onion, 0.85f), Palette.Onion);
            }
        }

        private static void Wheat(B b, System.Random r, int stage)
        {
            Color32 stalk = stage == 4 ? Palette.Hay : stage == 3 ? Palette.Mix(Palette.Leaf, Palette.Hay, 0.4f) : Palette.Leaf;
            Color32 ear = stage == 4 ? Palette.Wheat : Palette.Mix(Palette.LeafLight, Palette.Wheat, 0.3f);
            float h = stage == 1 ? 0.06f : stage == 2 ? 0.2f : stage == 3 ? 0.42f : 0.5f;
            foreach (Vector3 p in Grid(5, 5, 0.42f, r, 0.04f))
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.1f + J(r, 0.5f);
                    Vector3 tip = p + Dir(a, h * 0.12f + (stage == 4 ? 0.04f : 0f), h * (0.85f + (float)r.NextDouble() * 0.25f));
                    if (stage <= 2)
                    {
                        b.Blade(p, tip, Dir(a + 1.57f, 0.012f, 0f), Palette.LeafDark, stalk);
                        continue;
                    }
                    b.Rod(p, tip, 0.007f, 0.005f, 3, Palette.Shade(stalk, 0.85f), stalk);
                    Vector3 d = (tip - p).normalized;
                    b.Rod(tip - d * 0.02f, tip + d * 0.08f, 0.018f, 0.008f, 4, Palette.Shade(ear, 0.85f), ear);
                }
            }
        }

        // ---- wheat sheaf ----

        /// <summary>A world-space box in the space of t (the box around its eight corners).</summary>
        private static Bounds LocalBounds(Transform t, Bounds world)
        {
            Vector3 c = world.center, e = world.extents;
            var local = new Bounds(t.InverseTransformPoint(c), Vector3.zero);
            for (int i = 0; i < 8; i++)
                local.Encapsulate(t.InverseTransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
            return local;
        }

        /// <summary>The look's mesh fitted to bounds (the space it is drawn in); id names the source for the cache.</summary>
        private static Mesh LookFor(Bounds bounds, int id, string look)
        {
            if (look == "wheat") return WheatFor(bounds, id);
            string key = id + "|" + look;
            Mesh m;
            if (s_meshes.TryGetValue(key, out m) && m != null) return m;
            // Upright, in a cube on the source's floor: flat stand-ins (pasta, noodles) would squash a jar.
            float side = Mathf.Max(Mathf.Max(bounds.size.x, bounds.size.z), Mathf.Max(bounds.size.y, 0.05f));
            var b = new B();
            b.AoMin = 1f;
            b.Base = Matrix4x4.TRS(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), Quaternion.identity, Vector3.one * side);
            int bar = look.IndexOf('|');
            string kind = bar >= 0 ? look.Substring(0, bar) : look, good = bar >= 0 ? look.Substring(bar + 1) : "";
            Color32 tint = Tint(good);
            if (kind == "jar") Jar(b, tint);
            else if (kind == "sack") Sack(b, tint, Palette.Rope, 1f);
            else Pouch(b, tint);
            m = b.Build("item_" + kind);
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s_meshes[key] = m;
            return m;
        }

        private static Color32 Tint(string good)
        {
            switch (good)
            {
                case "jam": case "berries": return Palette.Berry;
                case "pickles": case "cucumber": return Palette.LeafDark;
                case "dried_mushroom": case "mushroom": return Palette.MushroomCap;
                case "salt": return Palette.FlowerWhite;
                case "compost": return Palette.Soil;
                case "feed": case "wheat": return Palette.Hay;
                case "tomato": return Palette.Tomato;
                case "lettuce": return Palette.Lettuce;
                case "carrot": return Palette.Carrot;
                case "potato": return Palette.Potato;
                case "onion": return Palette.Onion;
                default: return Palette.Rope;
            }
        }

        /// <summary>Glass jar of preserves in the unit cube (floor at y 0): tinted body, paper label, wooden lid.</summary>
        private static void Jar(B b, Color32 tint)
        {
            Color32 glass = Palette.Mix(tint, Palette.Glass, 0.25f);
            b.Prism(Vector3.zero, 10, 0.34f, 0.36f, 0.62f, Palette.Shade(glass, 0.85f), glass, true);
            b.Prism(new Vector3(0f, 0.2f, 0f), 10, 0.365f, 0.365f, 0.24f, Palette.Canvas, Palette.Canvas, false);
            b.Prism(new Vector3(0f, 0.62f, 0f), 10, 0.36f, 0.26f, 0.1f, glass, glass, false);
            b.Prism(new Vector3(0f, 0.72f, 0f), 10, 0.3f, 0.3f, 0.14f, Palette.WoodDark, Palette.Wood, true);
        }

        /// <summary>Tied sack in the unit cube (floor at y 0); scale shrinks it toward the floor (seed pouch).</summary>
        private static void Sack(B b, Color32 cloth, Color32 tie, float scale)
        {
            float k = scale;
            b.Blob(new Vector3(0f, 0.36f * k, 0f), new Vector3(0.42f, 0.36f, 0.42f) * k, 1, 0.05f, 77, Palette.Shade(cloth, 0.85f), cloth);
            b.Prism(new Vector3(0f, 0.64f * k, 0f), 8, 0.16f * k, 0.11f * k, 0.1f * k, cloth, cloth, false);
            b.Prism(new Vector3(0f, 0.7f * k, 0f), 8, 0.13f * k, 0.13f * k, 0.05f * k, tie, tie, false);
            b.Prism(new Vector3(0f, 0.74f * k, 0f), 8, 0.12f * k, 0.22f * k, 0.12f * k, cloth, Palette.Shade(cloth, 1.08f), false);
        }

        /// <summary>Seed pouch in the unit cube (floor at y 0): a burlap bag with a band and tie in the crop's colour and a
        /// sprout out of its neck, so it reads as seeds of that crop and not as a pale stand-in of the crop itself.</summary>
        private static void Pouch(B b, Color32 crop)
        {
            const float k = 0.8f;
            Color32 cloth = Palette.Shade(Palette.Rope, 0.95f);
            Sack(b, cloth, crop, k);
            b.Prism(new Vector3(0f, 0.27f * k, 0f), 12, 0.44f * k, 0.44f * k, 0.13f * k, Palette.Shade(crop, 0.85f), crop, false);
            Vector3 root = new Vector3(0f, 0.84f * k, 0f);
            for (int i = 0; i < 2; i++)
            {
                float a = 0.6f + i * Mathf.PI;
                b.Leaf(root, root + Dir(a, 0.24f, 0.14f), Dir(a + 1.57f, 0.1f, 0f), Palette.LeafDark, Palette.LeafLight);
            }
            b.Blade(root, root + new Vector3(0f, 0.16f, 0f), new Vector3(0.03f, 0f, 0f), Palette.LeafDark, Palette.Leaf);
        }

        private static Mesh WheatFor(Bounds bounds, int id)
        {
            Mesh m;
            if (s_wheat.TryGetValue(id, out m) && m != null) return m;
            Vector3 s = bounds.size;
            bool alongZ = s.z > s.x;
            float len = Mathf.Max(Mathf.Max(s.x, s.z), 0.05f), wid = Mathf.Max(Mathf.Min(s.x, s.z), 0.05f);
            var b = new B();
            b.AoMin = 1f;
            b.Base = Matrix4x4.TRS(bounds.center, Quaternion.Euler(0f, alongZ ? 90f : 0f, 0f), new Vector3(len, Mathf.Max(s.y, 0.05f), wid));
            Sheaf(b);
            m = b.Build("wheat_sheaf");
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s_wheat[id] = m;
            return m;
        }

        /// <summary>A sheaf lying along X inside the unit cube: cut stalk ends at -X, a twine band, golden ears fanning out at +X.</summary>
        private static void Sheaf(B b)
        {
            var r = new System.Random(4242);
            const float band = -0.12f;
            for (int i = 0; i < 13; i++)
            {
                float a = i * 2.4f, rad = 0.08f + 0.24f * Mathf.Sqrt((i + 0.5f) / 13f);
                var yz = new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad * 0.85f);
                Vector3 tail = new Vector3(-0.5f, yz.x * 1.2f, yz.y * 1.2f);
                Vector3 waist = new Vector3(band, yz.x * 0.8f, yz.y * 0.8f);
                Vector3 neck = new Vector3(0.18f, yz.x * 1.15f, yz.y * 1.15f);
                Color32 stalk = Palette.Vary(Palette.Hay, r, 0.06f);
                // Drawn from the waist out so the rod's cap closes the cut end.
                b.Rod(waist, tail, 0.035f, 0.035f, 4, stalk, Palette.Shade(stalk, 1.12f));
                b.Rod(waist, neck, 0.035f, 0.03f, 4, stalk, stalk);
                Vector3 tip = new Vector3(0.5f, yz.x * 1.35f, yz.y * 1.35f);
                Color32 ear = Palette.Vary(Palette.Wheat, r, 0.05f);
                b.Rod(neck, tip, 0.07f, 0.03f, 5, Palette.Shade(ear, 0.85f), ear);
            }
            b.Rod(new Vector3(band - 0.05f, 0f, 0f), new Vector3(band + 0.05f, 0f, 0f), 0.31f, 0.31f, 8, Palette.Rope, Palette.Rope);
        }

        // ---- forage ----

        internal sealed class ForageLook : MonoBehaviour
        {
            public MeshFilter Top;
            public MeshRenderer TopRenderer;
            public GameObject Sparkle;
            public string Good = "", BuiltFor = "";
            public bool Available, Rare, Ready;

            public static ForageLook Of(GameObject station, string good)
            {
                Transform t = station.transform.Find(ForageName);
                ForageLook look = t != null ? t.GetComponent<ForageLook>() : null;
                // The base block depends on the good; a different good on the same node rebuilds it.
                if (look != null && look.BuiltFor == good) return look;
                // Immediately, so the highlight rebuild below does not keep the old renderers.
                if (t != null) Object.DestroyImmediate(t.gameObject);

                Vector3 center, size;
                float top;
                Dress.Footprint(station, out center, out size, out top);
                float h = top - center.y;
                Transform root = Dress.Child(station, ForageName, center);
                look = root.gameObject.AddComponent<ForageLook>();
                look.BuiltFor = good;
                var owned = root.gameObject.AddComponent<OwnedAssets>();

                var b = new B();
                Dress.Block(b, size.x * 0.5f, size.z * 0.5f, h, good == "wood" ? Dress.CoverStyle.Bark : Dress.CoverStyle.Earth, new System.Random(Dress.Seed(station.name)));
                Mesh block = b.Build("forage_block");
                owned.Items.Add(block);
                Props.Renderer(root, "LF_Block", block, (int)MatKind.Usable);

                MeshRenderer top3 = Props.Renderer(root, "LF_Top", null, (int)MatKind.Scenery);
                top3.transform.localPosition = new Vector3(0f, h + 0.02f, 0f);
                top3.transform.localScale = new Vector3(size.x / 1.2f, 1f, size.z / 1.2f);
                look.Top = top3.GetComponent<MeshFilter>();
                look.TopRenderer = top3;

                MeshRenderer sparkle = Props.Renderer(root, "LF_Sparkle", Cached("sparkle", SparkleMesh), Props.Glow);
                sparkle.transform.localPosition = new Vector3(0f, h + 0.45f, 0f);
                look.Sparkle = sparkle.gameObject;
                look.Sparkle.SetActive(false);

                Dress.RefreshHighlight(station);
                return look;
            }

            private void Update()
            {
                try
                {
                    if (Sparkle == null || !Sparkle.activeSelf) return;
                    float t = Time.time;
                    Transform s = Sparkle.transform;
                    s.localRotation = Quaternion.Euler(0f, t * 50f, 0f);
                    s.localScale = Vector3.one * (0.85f + 0.2f * Mathf.Sin(t * 3.1f));
                    Vector3 p = s.localPosition;
                    p.y = (Top != null ? Top.transform.localPosition.y : 0.9f) + 0.43f + 0.05f * Mathf.Sin(t * 1.7f);
                    s.localPosition = p;
                }
                catch (Exception e)
                {
                    Plugin.Fail("Crops.Sparkle", e);
                }
            }
        }

        /// <summary>Dressing on a forage counter's top (origin at the top, 1.2 m footprint). The middle stays clear for the item.</summary>
        private static Mesh ForageMesh(string good, bool available)
        {
            var into = Props.NewBuilders();
            var k = new Props.Kit(into, Matrix4x4.identity, Dress.Seed(good));
            int slot;
            switch (good)
            {
                case "berries":
                {
                    slot = (int)MatKind.Foliage;
                    B f = k.Use(MatKind.Foliage);
                    f.Box(new Vector3(0f, 0.01f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.Soil, Palette.Moss, false);
                    Props.Bush(k, new Vector3(-0.05f, 0.02f, 0.3f), 0.95f, true, available);
                    Props.Bush(k, new Vector3(-0.38f, 0.02f, -0.34f), 0.5f, true, available);
                    break;
                }
                case "honey":
                {
                    // A straw skep on a stump; honeycomb on the board and bees around it while there is honey to take.
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Box(new Vector3(0f, 0.01f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.Soil, Palette.Grass, false);
                    s.Prism(new Vector3(0f, 0.02f, 0.15f), 10, 0.32f, 0.3f, 0.22f, Palette.Bark, Palette.WoodLight, false, Palette.WoodLight);
                    for (int i = 0; i < 5; i++)
                    {
                        float r0 = 0.3f - i * 0.055f, r1 = 0.3f - (i + 1) * 0.055f;
                        s.Prism(new Vector3(0f, 0.24f + i * 0.09f, 0.15f), 12, r0, Math.Max(0.04f, r1), 0.09f,
                            i % 2 == 0 ? Palette.Hay : Palette.Wheat, i % 2 == 0 ? Palette.Wheat : Palette.Hay, false);
                    }
                    s.Box(new Vector3(0f, 0.27f, -0.13f), new Vector3(0.1f, 0.05f, 0.02f), Palette.Iron);
                    if (available)
                    {
                        for (int i = 0; i < 3; i++)
                            s.Box(new Vector3(-0.32f + i * 0.2f, 0.04f, -0.36f), new Vector3(0.16f, 0.03f, 0.1f), Palette.Gold, Palette.Glow, false);
                        var r = new System.Random(3);
                        for (int i = 0; i < 6; i++)
                            s.Box(new Vector3(J(r, 0.45f), 0.55f + (float)r.NextDouble() * 0.35f, 0.15f + J(r, 0.4f)), new Vector3(0.05f, 0.04f, 0.05f), Palette.FlowerYellow, Palette.Iron, false);
                    }
                    break;
                }
                case "wood":
                {
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Prism(Vector3.zero, 12, 0.56f, 0.56f, 0.02f, Palette.Wood, Palette.WoodLight, false, Palette.WoodLight);
                    for (int i = 1; i <= 3; i++)
                        s.Prism(Vector3.zero, 12, 0.56f - i * 0.13f, 0.56f - i * 0.13f, 0.022f + i * 0.0015f, Palette.Wood, Palette.Wood, false, i % 2 == 1 ? Palette.Wood : Palette.WoodLight);
                    if (available)
                    {
                        Props.Log(k, new Vector3(0f, 0.02f, 0.33f), 0.95f, 0.12f);
                        Props.Log(k, new Vector3(0.12f, 0.24f, 0.36f), 0.8f, 0.11f);
                    }
                    else
                    {
                        var r = new System.Random(11);
                        B c = k.Use(MatKind.Scenery);
                        for (int i = 0; i < 8; i++)
                            c.Box(new Vector3(J(r, 0.4f), 0.03f, 0.25f + J(r, 0.2f)), new Vector3(0.06f, 0.015f, 0.03f), Palette.WoodLight);
                    }
                    B axe = k.Use(MatKind.Scenery);
                    axe.Part(new Vector3(0.38f, 0.02f, -0.3f), new Vector3(0f, 30f, -15f), Vector3.one);
                    axe.Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.04f, 0.5f, 0.04f), Palette.Wood);
                    axe.Box(new Vector3(0.05f, 0.05f, 0f), new Vector3(0.12f, 0.1f, 0.02f), Palette.Iron, Palette.Stone, false);
                    break;
                }
                case "prawn":
                {
                    // Wet sand with a wicker trap; pink prawns beside it while the bed has some.
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Box(new Vector3(0f, 0.01f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.Shade(Palette.Sand, 0.8f), Palette.Shade(Palette.Sand, 0.9f), false);
                    s.Prism(new Vector3(-0.3f, 0.02f, 0.3f), 8, 0.2f, 0.12f, 0.3f, Palette.WoodDark, Palette.Hay, false, Palette.Hay);
                    if (available)
                    {
                        var r = new System.Random(8);
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 p = new Vector3(0.3f + J(r, 0.12f), 0.04f, -0.3f + J(r, 0.15f) + i * 0.1f);
                            s.Rod(p, p + new Vector3(0.12f, 0.02f, 0.03f), 0.035f, 0.015f, 5, Palette.FlowerPink, Palette.Tomato);
                        }
                    }
                    break;
                }
                case "seaweed":
                {
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Box(new Vector3(0f, 0.01f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.StoneDark, Palette.Stone, false);
                    var r = new System.Random(9);
                    int n = available ? 9 : 3;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 2.4f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * 0.42f, 0.02f, Mathf.Sin(a) * 0.42f);
                        s.Blade(p, p + new Vector3(J(r, 0.1f), 0.25f + (float)r.NextDouble() * 0.2f, J(r, 0.1f)), new Vector3(0.05f, 0f, 0.03f), Palette.Moss, Palette.LeafDark);
                    }
                    break;
                }
                case "salt":
                {
                    // A shallow evaporation pan; a white heap when it is ready to rake.
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Box(new Vector3(0f, 0.03f, 0f), new Vector3(1.1f, 0.06f, 1.1f), Palette.Stone, Palette.Stone, false);
                    s.Box(new Vector3(0f, 0.065f, 0f), new Vector3(0.95f, 0.01f, 0.95f), Palette.Water, Palette.Foam, false);
                    if (available) s.Prism(new Vector3(-0.28f, 0.07f, 0.28f), 8, 0.22f, 0.02f, 0.2f, Palette.FlowerWhite, Palette.FlowerWhite, false);
                    break;
                }
                default:
                {
                    slot = (int)MatKind.Scenery;
                    B s = k.Use(MatKind.Scenery);
                    s.AoMin = 1f;
                    s.Box(new Vector3(0f, 0.01f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.Soil, Palette.Moss, false);
                    float size = available ? 1.25f : 0.45f;
                    Props.Mushrooms(k, new Vector3(-0.33f, 0.02f, 0.3f), 0.13f, size, false);
                    Props.Mushrooms(k, new Vector3(0.34f, 0.02f, 0.32f), 0.12f, size, false);
                    Props.Mushrooms(k, new Vector3(-0.36f, 0.02f, -0.36f), 0.08f, size * 0.8f, false);
                    B leaves = k.Use(MatKind.Scenery);
                    var r = new System.Random(5);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (float)r.NextDouble() * 6.28f;
                        Vector3 p = new Vector3(J(r, 0.45f), 0.022f, J(r, 0.45f));
                        leaves.Leaf(p, p + Dir(a, 0.09f, 0f), Dir(a + 1.57f, 0.03f, 0f), Palette.Shade(Palette.Carrot, 0.8f), Palette.FlowerYellow);
                    }
                    break;
                }
            }
            // One renderer per node top: every piece above writes into this one slot.
            return into[slot].Build("forage_" + good + "_" + available);
        }

        private static Mesh SparkleMesh()
        {
            var b = new B();
            b.AoMin = 1f;
            var r = new System.Random(9);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + J(r, 0.3f);
                Vector3 c = Dir(a, 0.2f + J(r, 0.05f), J(r, 0.1f));
                float s = 0.05f + (float)r.NextDouble() * 0.03f;
                b.Leaf(c - new Vector3(0f, s, 0f), c + new Vector3(0f, s, 0f), Dir(a + 1.57f, s * 0.35f, 0f), Palette.Glow, Palette.FlowerWhite);
                b.Leaf(c - Dir(a + 1.57f, s, 0f), c + Dir(a + 1.57f, s, 0f), new Vector3(0f, s * 0.35f, 0f), Palette.Glow, Palette.FlowerWhite);
            }
            return b.Build("sparkle");
        }
    }
}
