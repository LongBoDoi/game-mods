using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastFrontier.Art
{
    public enum MatKind { Scenery, Foliage, Usable, Food, Water }

    /// <summary>
    /// Materials on the game's own shaders (map-art §1.5): a white diffuse map, so albedo = vertex colour.
    /// Lookup per family: the shader by name (Shader.Find, loaded shaders, the loaded game bundle), then a clone
    /// of a loaded game material on that shader, then OC2_gloss_d (always included), then a Unity built-in.
    /// </summary>
    public static class Mats
    {
        private const string Gloss = "Overcooked_2/OC2_gloss_d";
        private static readonly string[] Names =
        {
            Gloss, "Overcooked_2/OC2_gloss_d_plant", "Overcooked_2/OC2_gloss_d_hl", "Overcooked_2/OC2_gloss_d_e_hl", Gloss,
        };
        private static readonly string[] BundlePaths =
        {
            null, "assets/shaders/sh_gloss_d_plant.shader", "assets/shaders/sh_gloss_d_hl.shader", "assets/shaders/sh_gloss_d_e_hl.shader", null,
        };
        private static readonly float[] Roughness = { 0.85f, 0.9f, 0.7f, 0.6f, 0.15f };

        private static readonly Material[] s_cache = new Material[5];
        private static readonly bool[] s_exact = new bool[5];
        private static Material s_glow;

        public static Material Get(MatKind k)
        {
            int i = (int)k;
            if (i < 0 || i >= s_cache.Length) i = 0;
            Material m = s_cache[i];
            if (m != null && m.shader != null && m.shader.name != "Hidden/InternalErrorShader") return m;
            m = Make(i);
            s_cache[i] = m;
            return m;
        }

        /// <summary>Usable-family material lit up through its own _Brightness: lanterns and rare sparkles.</summary>
        public static Material Glow()
        {
            if (s_glow != null && s_glow.shader != null && s_glow.shader.name != "Hidden/InternalErrorShader") return s_glow;
            s_glow = new Material(Get(MatKind.Usable));
            s_glow.name = "LF_Glow";
            s_glow.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (s_glow.HasProperty("_Brightness")) s_glow.SetFloat("_Brightness", 0.75f);
            return s_glow;
        }

        /// <summary>Lets families that fell back try their real shader again (a new scene may have loaded its bundle).</summary>
        public static void RetryFallbacks()
        {
            for (int i = 0; i < s_cache.Length; i++)
                if (!s_exact[i]) s_cache[i] = null;
            if (!s_exact[(int)MatKind.Usable]) s_glow = null;
        }

        private static Material Make(int i)
        {
            string how;
            Material m = null;
            Shader shader = FindShader(Names[i], BundlePaths[i]);
            if (shader != null && shader.isSupported)
            {
                m = new Material(shader);
                how = "shader";
            }
            else
            {
                Material game = FindMaterial(Names[i]);
                if (game != null)
                {
                    m = new Material(game);
                    how = "clone";
                }
                else
                {
                    shader = FindShader(Gloss, null);
                    if (shader == null || !shader.isSupported) shader = Shader.Find("Legacy Shaders/Diffuse");
                    if (shader == null) shader = Shader.Find("Diffuse");
                    if (shader != null) m = new Material(shader);
                    else
                    {
                        Material any = FindMaterial(Gloss);
                        m = any != null ? new Material(any) : new Material(Shader.Find("Hidden/InternalErrorShader"));
                    }
                    how = "fallback";
                }
            }
            s_exact[i] = how != "fallback";
            m.name = "LF_" + (MatKind)i;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Setup(m, i);
            string line = "Last Frontier: vật liệu " + (MatKind)i + " = " + (m.shader != null ? m.shader.name : "?") + " (" + how + ")";
            if (s_exact[i]) Plugin.Log.LogInfo(line);
            else Plugin.Log.LogWarning(line + ", không tìm thấy " + Names[i]);
            return m;
        }

        private static void Setup(Material m, int i)
        {
            // A white opaque map: OC2 albedo = lerp(overlay(map, mask), map, map.a) * vertex colour = vertex colour.
            if (m.HasProperty("_DiffuseMap")) m.SetTexture("_DiffuseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            // Metallic ~0 keeps GraphicsPlus' overlay (it ignores vertex colour) neutral on our props.
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Roughness")) m.SetFloat("_Roughness", Roughness[i]);
            if (m.HasProperty("_Brightness")) m.SetFloat("_Brightness", 0f);
            if (i == (int)MatKind.Foliage)
            {
                // Turns off the plant shader's flat ground-colour band at the roots.
                if (m.HasProperty("_BlendHeight")) m.SetFloat("_BlendHeight", 10f);
                if (m.HasProperty("_BlendWidth")) m.SetFloat("_BlendWidth", 1f);
            }
        }

        private static Shader FindShader(string name, string bundlePath)
        {
            Shader shader = Shader.Find(name);
            if (shader != null) return shader;
            foreach (Shader loaded in Resources.FindObjectsOfTypeAll<Shader>())
                if (loaded != null && loaded.name == name) return loaded;
            if (bundlePath == null) return null;
            foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
            {
                try
                {
                    if (bundle == null || !bundle.Contains(bundlePath)) continue;
                    shader = bundle.LoadAsset<Shader>(bundlePath);
                    if (shader != null) return shader;
                }
                catch (Exception)
                {
                    // Streamed scene bundles refuse asset loads; any other bundle may still have it.
                }
            }
            return null;
        }

        private static Material FindMaterial(string shaderName)
        {
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                if (m != null && m.shader != null && m.shader.name == shaderName && !m.name.StartsWith("LF_", StringComparison.Ordinal)) return m;
            return null;
        }
    }
}
