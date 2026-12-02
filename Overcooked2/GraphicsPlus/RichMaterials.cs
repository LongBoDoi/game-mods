using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GraphicsPlus
{
    /// <summary>
    /// Rich Materials: chefs, customers, food, pans and plates (everything that moves and is
    /// drawn with one of Team17's materials) get a second material, the Rich Overlay shader,
    /// drawn on top: glossy highlights from the sun and every real-time light, reflections of the
    /// kitchen, and a soft rim. It reads the object's own roughness and metallic values, and
    /// adds to the game's shading instead of replacing it, so chef colours, the highlight on what
    /// a chef can pick up, and burnt food all look as the game draws them.
    ///
    /// The reflections come from a cubemap of the kitchen, filmed once it is ready and again
    /// every 20 seconds, a face at a time (see <see cref="Probe"/>).
    /// </summary>
    internal static class RichMaterials
    {
        private static readonly Dictionary<Material, Material> overlays = new Dictionary<Material, Material>();
        private static readonly Dictionary<Renderer, Material> dressed = new Dictionary<Renderer, Material>();
        private static readonly List<Renderer> gone = new List<Renderer>();
        private static float nextScan;
        private static Camera filmer;
        private static RenderTexture cube;
        private static int face = 6;
        private static float nextProbe;
        private const int CubeSize = 128;
        private static readonly int ReflectionsId = Shader.PropertyToID("_GraphicsPlusReflections");
        private static readonly int ReflectionMipsId = Shader.PropertyToID("_GraphicsPlusReflectionMips");
        private static bool active;
        private static int lastCount = -1;

        private static readonly int RichId = Shader.PropertyToID("_GraphicsPlusRich");
        private static readonly int Diffuse = Shader.PropertyToID("_DiffuseMap");
        private static readonly int Packed = Shader.PropertyToID("_SAORRoughnessGMetallicBAO");

        internal static void ForceScan()
        {
            nextScan = 0f;
            nextProbe = Time.unscaledTime + 2.5f;   // let the kitchen settle before filming it
            face = 6;   // film the new kitchen once it is found
            // Materials of the level just unloaded are gone; so are their overlays.
            var stale = new List<Material>();
            foreach (KeyValuePair<Material, Material> pair in overlays)
                if (pair.Key == null) { stale.Add(pair.Key); if (pair.Value != null) Object.Destroy(pair.Value); }
            foreach (Material material in stale) overlays.Remove(material);
        }

        internal static void Tick(bool on)
        {
            on = on && ShaderPack.RichOverlay != null;
            if (!on)
            {
                if (active) ReleaseAll();
                return;
            }
            active = true;
            Shader.SetGlobalVector(RichId, new Vector4(1f, 0.8f, 0.45f, 0f));
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                Scan();
            }
            Probe();
        }

        /// <summary>Dresses new renderers, and dresses again any the game has given new materials.</summary>
        private static void Scan()
        {
            gone.Clear();
            foreach (KeyValuePair<Renderer, Material> pair in dressed)
                if (pair.Key == null) gone.Add(pair.Key);
            foreach (Renderer r in gone) dressed.Remove(r);

            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                if (!renderer.enabled) continue;
                Material[] materials = renderer.sharedMaterials;
                Material overlay;
                if (dressed.TryGetValue(renderer, out overlay))
                {
                    if (materials.Length == 2 && materials[1] == overlay) continue;   // still dressed
                    dressed.Remove(renderer);
                }
                if (materials.Length != 1 || materials[0] == null) continue;
                if (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 0xFFFE) continue;   // the level itself
                if (SubMeshes(renderer) != 1) continue;
                overlay = OverlayFor(materials[0]);
                if (overlay == null) continue;
                renderer.sharedMaterials = new[] { materials[0], overlay };
                dressed[renderer] = overlay;
            }
            if (dressed.Count != lastCount)
            {
                lastCount = dressed.Count;
                Plugin.Log.LogDebug("Rich materials on " + lastCount + " objects.");
            }
        }

        private static int SubMeshes(Renderer renderer)
        {
            var skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null) return skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 0;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null ? filter.sharedMesh.subMeshCount : 0;
        }

        /// <summary>The overlay for one of Team17's opaque materials, made once; null for anything else.</summary>
        private static Material OverlayFor(Material material)
        {
            Material overlay;
            if (overlays.TryGetValue(material, out overlay)) return overlay;
            overlay = null;
            Shader shader = material.shader;
            if (shader != null && shader.name.StartsWith("Overcooked_2/") && material.renderQueue < 2450
                && material.HasProperty(Diffuse)
                && (material.HasProperty("_Roughness") || material.HasProperty(Packed)))
            {
                overlay = new Material(ShaderPack.RichOverlay) { name = "GraphicsPlus rich " + material.name, hideFlags = HideFlags.DontSave };
                overlay.SetTexture(Diffuse, material.GetTexture(Diffuse));
                overlay.SetTextureScale(Diffuse, material.GetTextureScale(Diffuse));
                overlay.SetTextureOffset(Diffuse, material.GetTextureOffset(Diffuse));
                if (material.HasProperty(Packed) && material.GetTexture(Packed) != null)
                {
                    overlay.SetTexture(Packed, material.GetTexture(Packed));
                    overlay.SetFloat("_UsePacked", 1f);
                }
                if (material.HasProperty("_Roughness")) overlay.SetFloat("_Roughness", material.GetFloat("_Roughness"));
                if (material.HasProperty("_Metallic")) overlay.SetFloat("_Metallic", material.GetFloat("_Metallic"));
                overlay.SetFloat("_RichSkin", shader.name.Contains("Character") ? 1f : 0f);
                // Right after the object itself, so it lands on the object's own depth.
                overlay.renderQueue = material.renderQueue + 1;
            }
            overlays[material] = overlay;
            return overlay;
        }

        /// <summary>
        /// The kitchen's reflections: a hidden camera films the kitchen from its middle into a
        /// cubemap that only the Rich overlay reads (a reflection probe would also change the
        /// game's own materials, which reflect their own sky). Filmed once the kitchen has
        /// settled and every 20 seconds after, one face per frame.
        /// </summary>
        private static void Probe()
        {
            Bounds kitchen;
            if (!Kitchen.TryGet(out kitchen))
            {
                ReleaseProbe();
                return;
            }
            if (cube == null)
            {
                cube = new RenderTexture(CubeSize, CubeSize, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "GraphicsPlus kitchen reflections",
                    dimension = TextureDimension.Cube,
                    useMipMap = true,
                    autoGenerateMips = true,
                    filterMode = FilterMode.Trilinear,
                };
                cube.Create();
                Shader.SetGlobalTexture(ReflectionsId, cube);
                Shader.SetGlobalFloat(ReflectionMipsId, Mathf.Log(CubeSize, 2f) - 1f);
                face = 6;
            }
            if (filmer == null)
            {
                var holder = new GameObject("GraphicsPlus kitchen reflections");
                holder.hideFlags = HideFlags.HideAndDontSave;
                filmer = holder.AddComponent<Camera>();
                filmer.enabled = false;
                filmer.nearClipPlane = 0.2f;
                filmer.farClipPlane = 120f;
                filmer.allowHDR = true;
                filmer.allowMSAA = false;
                filmer.clearFlags = CameraClearFlags.Skybox;
                filmer.backgroundColor = RenderSettings.ambientSkyColor;
            }
            if (face >= 6 && Time.unscaledTime >= nextProbe)
            {
                nextProbe = Time.unscaledTime + 20f;
                Vector3 centre = kitchen.center;
                centre.y = Kitchen.FloorY + 1.2f;   // about a chef's head
                filmer.transform.position = centre;
                face = 0;
            }
            if (face < 6)
            {
                filmer.RenderToCubemap(cube, 1 << face);
                face++;
            }
        }

        private static void ReleaseProbe()
        {
            if (filmer != null) { Object.Destroy(filmer.gameObject); filmer = null; }
            if (cube != null) { cube.Release(); Object.Destroy(cube); cube = null; }
        }

        internal static void ReleaseAll()
        {
            foreach (KeyValuePair<Renderer, Material> pair in dressed)
            {
                Renderer renderer = pair.Key;
                if (renderer == null) continue;
                Material[] materials = renderer.sharedMaterials;
                if (materials.Length == 2 && materials[1] == pair.Value) renderer.sharedMaterials = new[] { materials[0] };
            }
            dressed.Clear();
            foreach (Material overlay in overlays.Values)
                if (overlay != null) Object.Destroy(overlay);
            overlays.Clear();
            ReleaseProbe();
            active = false;
        }
    }
}
