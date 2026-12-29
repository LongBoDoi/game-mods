using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Light Shafts: the sun's light scattered by the air. Each frame a hidden camera looks at the
    /// kitchen from the sun's direction and keeps how far the nearest surface is (Sun Depth);
    /// <see cref="OpaqueFx"/> then marches the air in front of every pixel through that view,
    /// at half size, blurs it and adds it to the picture. Its own view rather than the game's
    /// shadow map, so it works whatever the shadow settings. Only in kitchens, with a sun.
    /// </summary>
    internal static class LightShafts
    {
        private static Light sun;
        private static Camera view;
        private static RenderTexture depth;
        private static float nextSunSearch;
        private static int renderedFrame = -10;

        private const int Size = 1024;
        private const float Near = 1f, Far = 160f;

        private static readonly int SunDepth = Shader.PropertyToID("_GPSunDepth");
        private static readonly int SunWorldToLocal = Shader.PropertyToID("_GPSunWorldToLocal");
        private static readonly int SunRange = Shader.PropertyToID("_GPSunRange");
        private static readonly int ShaftParams = Shader.PropertyToID("_ShaftParams");
        private static readonly int ShaftLightDir = Shader.PropertyToID("_ShaftLightDir");
        private static readonly int ShaftColour = Shader.PropertyToID("_ShaftColour");

        /// <summary>The sun's view was drawn this frame, so the shafts can be.</summary>
        internal static bool Ready { get { return renderedFrame == Time.frameCount && depth != null; } }

        internal static bool Wanted
        {
            get { return ShaderPack.LightShafts != null && ShaderPack.SunDepth != null && Settings.LightShafts.Value > 0f; }
        }

        internal static void ForceSearch() { nextSunSearch = 0f; }

        /// <summary>Run every frame from <see cref="Plugin"/> (LateUpdate, before anything renders).</summary>
        internal static void Tick(bool on)
        {
            if (!on || !Wanted)
            {
                if (view != null || depth != null) ReleaseAll();
                return;
            }
            if (sun == null || !sun.isActiveAndEnabled || Time.unscaledTime >= nextSunSearch)
            {
                nextSunSearch = Time.unscaledTime + 2f;
                sun = FindSun();
            }
            Bounds kitchen;
            if (sun == null || !Kitchen.TryGet(out kitchen)) return;

            if (depth == null)
            {
                depth = new RenderTexture(Size, Size, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                {
                    name = "GraphicsPlus sun depth",
                    filterMode = FilterMode.Point,
                };
                depth.Create();
            }
            if (view == null)
            {
                var holder = new GameObject("GraphicsPlus sun view") { hideFlags = HideFlags.HideAndDontSave };
                view = holder.AddComponent<Camera>();
                view.enabled = false;
                view.orthographic = true;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.white;   // nothing in the way: as far as can be
                view.allowHDR = false;
                view.allowMSAA = false;
                view.renderingPath = RenderingPath.Forward;
                view.useOcclusionCulling = false;
                view.SetReplacementShader(ShaderPack.SunDepth, "");
            }

            // Everything solid, not the UI, water or the effects layer.
            int mask = ~0;
            foreach (string name in new[] { "UI", "Water", "TransparentFX", "Ignore Raycast" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0) mask &= ~(1 << layer);
            }
            view.cullingMask = mask;

            // Around the kitchen and a margin (walls and trees that shade it), looking down the sun.
            Vector3 towardsSun = -sun.transform.forward;
            float radius = kitchen.extents.magnitude + 8f;
            Transform t = view.transform;
            t.rotation = Quaternion.LookRotation(-towardsSun, Mathf.Abs(towardsSun.y) > 0.95f ? Vector3.forward : Vector3.up);
            t.position = kitchen.center + towardsSun * (Far * 0.5f);
            view.orthographicSize = radius;
            view.aspect = 1f;
            view.nearClipPlane = Near;
            view.farClipPlane = Far;
            view.targetTexture = depth;

            Shader.SetGlobalMatrix(SunWorldToLocal, t.worldToLocalMatrix);
            Shader.SetGlobalVector(SunRange, new Vector4(Near, Far, radius, 0f));
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            view.Render();
            RenderSettings.fog = fog;
            Shader.SetGlobalTexture(SunDepth, depth);

            float strength = Mathf.Clamp(Settings.LightShafts.Value, 0f, 2f);
            // Haze gathered over at most 30 m: over 60 m the far side of the kitchen turned white.
            Shader.SetGlobalVector(ShaftParams, new Vector4(0.02f * strength, 30f, 0f, 0f));
            Shader.SetGlobalVector(ShaftLightDir, towardsSun);
            Color colour = sun.color * sun.intensity;
            Shader.SetGlobalVector(ShaftColour, new Vector4(colour.r, colour.g, colour.b, 1f));
            renderedFrame = Time.frameCount;
        }

        private static Light FindSun()
        {
            Light best = RenderSettings.sun;
            if (best != null && best.type == LightType.Directional && best.isActiveAndEnabled) return best;
            best = null;
            foreach (Light light in Object.FindObjectsOfType<Light>())
                if (light.type == LightType.Directional && light.isActiveAndEnabled && !light.name.StartsWith("GraphicsPlus")
                    && (best == null || light.intensity > best.intensity))
                    best = light;
            return best;
        }

        internal static void ReleaseAll()
        {
            if (view != null) { Object.Destroy(view.gameObject); view = null; }
            if (depth != null) { depth.Release(); Object.Destroy(depth); depth = null; }
            sun = null;
        }
    }
}
