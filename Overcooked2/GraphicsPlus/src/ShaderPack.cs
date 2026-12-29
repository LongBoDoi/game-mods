using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.PostProcessing;

namespace GraphicsPlus
{
    /// <summary>
    /// Graphics Plus's own shaders: built with the game's Unity version (Shaders/, see its
    /// README) into one asset bundle per platform, carried inside GraphicsPlus.dll. Loaded once;
    /// a shader the graphics card cannot run is left out, and its effect simply does nothing.
    ///
    /// - Miniature: the game's depth of field shader with the kitchen's whole depth in focus.
    ///   Swapped in on the material the game's depth of field makes (MaterialFactory.Get), only
    ///   while Miniature is on and a kitchen is in view.
    /// - Heat haze and ink outlines: drawn by <see cref="ScreenFx"/>.
    /// </summary>
    internal static class ShaderPack
    {
        internal static Shader Miniature;
        internal static Shader HeatHaze;
        internal static Shader Outlines;
        internal static Shader RichOverlay;
        internal static Shader AmbientOcclusion;
        internal static Shader FloorReflections;
        internal static Shader LightShafts;
        internal static Shader SunDepth;

        private const string GameDepthOfField = "Hidden/Post FX/Depth Of Field";
        private static Shader gameDepthOfField;

        /// <summary>The frame Miniature last asked for its shader (set by <see cref="CameraFx"/>).</summary>
        internal static int MiniatureFrame = -10;

        internal static void Load()
        {
            string platform = Application.platform == RuntimePlatform.OSXPlayer ? "mac"
                : Application.platform == RuntimePlatform.WindowsPlayer ? "windows" : null;
            if (platform == null)
            {
                Plugin.Log.LogWarning("Graphics Plus has no shaders for " + Application.platform + "; Miniature uses the game's lens, no heat haze or outlines.");
                return;
            }
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GraphicsPlus.shaders." + platform);
            if (stream == null)
            {
                Plugin.Log.LogWarning("Graphics Plus was built without its shaders; Miniature uses the game's lens, no heat haze or outlines.");
                return;
            }
            byte[] bytes;
            using (stream)
            {
                bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            AssetBundle bundle = AssetBundle.LoadFromMemory(bytes);
            if (bundle == null)
            {
                Plugin.Log.LogWarning("Graphics Plus could not open its shaders.");
                return;
            }
            foreach (Shader shader in bundle.LoadAllAssets<Shader>())
            {
                if (shader == null) continue;
                if (!shader.isSupported)
                {
                    Plugin.Log.LogWarning("This graphics card cannot run " + shader.name + "; that effect is off.");
                    continue;
                }
                if (shader.name == "Hidden/GraphicsPlus/Miniature") Miniature = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Heat Haze") HeatHaze = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Outlines") Outlines = shader;
                else if (shader.name == "GraphicsPlus/Rich Overlay") RichOverlay = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Ambient Occlusion") AmbientOcclusion = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Floor Reflections") FloorReflections = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Light Shafts") LightShafts = shader;
                else if (shader.name == "Hidden/GraphicsPlus/Sun Depth") SunDepth = shader;
            }
            bundle.Unload(false);   // the shaders stay loaded
            Plugin.Log.LogInfo("Graphics Plus shaders: Miniature " + (Miniature != null) + ", heat haze " + (HeatHaze != null)
                + ", outlines " + (Outlines != null) + ", rich materials " + (RichOverlay != null) + ", AO " + (AmbientOcclusion != null)
                + ", floor reflections " + (FloorReflections != null) + ", light shafts " + (LightShafts != null) + ".");
        }

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MaterialFactory), "Get"),
                postfix: new HarmonyMethod(typeof(ShaderPack), "AfterGet"));
        }

        /// <summary>The game's depth of field asks for its material every frame it runs: give it
        /// the Miniature shader while Miniature wants it, its own otherwise.</summary>
        private static void AfterGet(string shaderName, Material __result)
        {
            if (__result == null || shaderName != GameDepthOfField || Miniature == null) return;
            try
            {
                if (gameDepthOfField == null && __result.shader != null && __result.shader.name == GameDepthOfField)
                    gameDepthOfField = __result.shader;
                bool want = Plugin.Running && Time.frameCount - MiniatureFrame <= 1;
                Shader shader = want ? Miniature : gameDepthOfField;
                if (shader != null && __result.shader != shader) __result.shader = shader;
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (Miniature shader): " + error); }
        }
    }
}
