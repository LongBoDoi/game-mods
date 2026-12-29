using System.Collections.Generic;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Heat haze and ink outlines, drawn over the finished picture of the camera that renders the
    /// kitchen (the game's camera, or its supersampled copy, see <see cref="CameraFx"/>). Added
    /// after the game's post-processing, so it runs after it, on the developed image. Needs the
    /// mod's own shaders (<see cref="ShaderPack"/>); without them it does nothing.
    /// </summary>
    internal sealed class ScreenFx : MonoBehaviour
    {
        /// <summary>The camera whose view the flames are placed in (the game's camera; the copy
        /// shares its view).</summary>
        internal Camera View;

        private Camera cam;
        private Material haze;
        private Material ink;
        private readonly Vector4[] flames = new Vector4[8];
        private static readonly List<KitchenLights.Flame> found = new List<KitchenLights.Flame>();

        /// <summary>How far the haze moves the picture at full strength, in screen heights.</summary>
        internal static float HazeStrength = 0.005f;

        private static readonly int FlamesId = Shader.PropertyToID("_Flames");
        private static readonly int HazeStrengthId = Shader.PropertyToID("_HazeStrength");
        private static readonly int InkId = Shader.PropertyToID("_Ink");
        private static readonly int InkBandId = Shader.PropertyToID("_InkBand");

        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        private void OnDestroy()
        {
            if (haze != null) Destroy(haze);
            if (ink != null) Destroy(ink);
        }

        private bool WantHaze { get { return ShaderPack.HeatHaze != null && Settings.HeatHaze.Value; } }
        private bool WantInk { get { return ShaderPack.Outlines != null && Settings.Outlines.Value != OutlineMode.Off; } }

        /// <summary>Whether there is anything to draw (checked by <see cref="CameraFx"/> each frame).</summary>
        internal bool Wanted { get { return Settings.Active && Plugin.Running && (WantHaze || WantInk); } }

        private void OnPreCull()
        {
            // Outlines read the depth of the scene; the game's post-processing sets the camera's
            // depth mode just before this, so add to it.
            if (cam != null && WantInk) cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            bool hazeOn = WantHaze && Flames();
            bool inkOn = WantInk;
            if (!hazeOn && !inkOn)
            {
                Graphics.Blit(source, destination);
                return;
            }
            RenderTexture between = null;
            RenderTexture from = source;
            if (inkOn)
            {
                if (ink == null) ink = new Material(ShaderPack.Outlines) { hideFlags = HideFlags.HideAndDontSave };
                bool bold = Settings.Outlines.Value == OutlineMode.Bold;
                float width = Mathf.Max(1f, source.height / 1080f) * (bold ? 1.6f : 1f);
                ink.SetVector(InkId, new Vector4(width, bold ? 0.75f : 0.6f, 0.012f, 90f));
                ink.SetVector(InkBandId, Time.frameCount - ShaderPack.MiniatureFrame <= 1 ? CameraFx.Band : new Vector4(0f, 1e6f, 0f, 0f));
                if (hazeOn)
                {
                    between = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                    Graphics.Blit(source, between, ink);
                    from = between;
                }
                else Graphics.Blit(source, destination, ink);
            }
            if (hazeOn)
            {
                if (haze == null) haze = new Material(ShaderPack.HeatHaze) { hideFlags = HideFlags.HideAndDontSave };
                haze.SetVectorArray(FlamesId, flames);
                haze.SetFloat(HazeStrengthId, HazeStrength);
                Graphics.Blit(from, destination, haze);
            }
            if (between != null) RenderTexture.ReleaseTemporary(between);
        }

        /// <summary>Puts the kitchen's flames (from <see cref="KitchenLights"/>) on screen; false
        /// when none are in view.</summary>
        private bool Flames()
        {
            Camera view = View != null ? View : cam;
            if (view == null) return false;
            KitchenLights.CollectFlames(found);
            int n = 0;
            foreach (KitchenLights.Flame flame in found)
            {
                if (n >= flames.Length) break;
                Vector3 at = view.WorldToViewportPoint(flame.Position);
                if (at.z <= 0f || at.x < -0.2f || at.x > 1.2f || at.y < -0.2f || at.y > 1.4f) continue;
                Vector3 top = view.WorldToViewportPoint(flame.Position + Vector3.up * flame.Size);
                float size = Mathf.Abs(top.y - at.y);
                if (size <= 0.001f) continue;
                flames[n++] = new Vector4(at.x, at.y, size, flame.Strength);
            }
            for (int i = n; i < flames.Length; i++) flames[i] = Vector4.zero;
            return n > 0;
        }
    }
}
