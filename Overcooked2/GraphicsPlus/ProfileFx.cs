using System.Collections.Generic;
using UnityEngine;
using UnityEngine.PostProcessing;

namespace GraphicsPlus
{
    /// <summary>
    /// Changes to the game's own post-processing profiles (Unity Post Processing Stack v1, built
    /// into the game). Every kitchen camera has one, set up by the level designers with FXAA, a
    /// vignette and a colour look-up table; ambient occlusion, bloom and colour grading are in the
    /// stack and their shaders ship with the game, but no level turns them on.
    ///
    /// A feature is only touched while its setting asks for something other than the game's own;
    /// the profile's values are kept the first time, and given back once the setting returns to
    /// Game or the mod is switched off. Values are only written when they differ: writing colour
    /// grading settings makes the stack rebuild its look-up table.
    /// </summary>
    internal static class ProfileFx
    {
        private sealed class Saved
        {
            internal bool AaTaken, AoTaken, BloomTaken, VignetteTaken, GradingTaken;
            internal bool AaEnabled, AoEnabled, BloomEnabled, VignetteEnabled, GradingEnabled;
            internal AntialiasingModel.Settings Aa;
            internal AmbientOcclusionModel.Settings Ao;
            internal BloomModel.Settings Bloom;
            internal ColorGradingModel.Settings Grading;
        }

        private static readonly Dictionary<PostProcessingProfile, Saved> saved = new Dictionary<PostProcessingProfile, Saved>();

        internal static void Apply(PostProcessingProfile profile, bool on)
        {
            if (profile == null) return;
            Saved s;
            if (!saved.TryGetValue(profile, out s))
            {
                if (!on) return;
                s = new Saved();
                saved[profile] = s;
            }

            AntiAliasing(profile, s, on ? Settings.AntiAliasing.Value : AntiAliasingMode.Game);
            AmbientOcclusion(profile, s, on && Settings.AmbientOcclusion.Value);
            Bloom(profile, s, on && Settings.Bloom.Value);
            Vignette(profile, s, on && !Settings.Vignette.Value);
            Grading(profile, s, on && !Neutral());

            if (!s.AaTaken && !s.AoTaken && !s.BloomTaken && !s.VignetteTaken && !s.GradingTaken) saved.Remove(profile);
        }

        /// <summary>Gives every profile back as it was (the mod is being unloaded).</summary>
        internal static void ReleaseAll()
        {
            foreach (PostProcessingProfile profile in new List<PostProcessingProfile>(saved.Keys))
                if (profile != null) Apply(profile, false);
            saved.Clear();
        }

        private static Texture2D noise;

        /// <summary>
        /// The 4x4 noise the game's own AO profiles use ("Noise 1", loaded with the main menu's
        /// profiles), copied so it outlives the asset bundle it came from. Read back through a
        /// render texture, since the game's copy is not readable. Random values if it is not found.
        /// </summary>
        private static Texture2D Noise()
        {
            if (noise != null) return noise;
            noise = new Texture2D(4, 4, TextureFormat.RGB24, false, true);
            noise.name = "GraphicsPlus AO noise";
            noise.filterMode = FilterMode.Point;
            noise.wrapMode = TextureWrapMode.Repeat;
            Texture2D game = null;
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (texture != null && texture.name == "Noise 1" && texture.width == 4 && texture.height == 4) { game = texture; break; }
            if (game != null)
            {
                RenderTexture temporary = RenderTexture.GetTemporary(4, 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                RenderTexture previous = RenderTexture.active;
                Graphics.Blit(game, temporary);
                RenderTexture.active = temporary;
                noise.ReadPixels(new Rect(0f, 0f, 4f, 4f), 0, 0, false);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
            }
            else
            {
                var random = new System.Random(20181);
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32((byte)random.Next(256), (byte)random.Next(256), 0, 255);
                noise.SetPixels32(pixels);
            }
            noise.Apply(false, false);
            UnityEngine.Object.DontDestroyOnLoad(noise);
            return noise;
        }

        private static bool Neutral()
        {
            return Settings.Saturation.Value == 1f && Settings.Contrast.Value == 1f && Settings.Brightness.Value == 0f;
        }

        private static void AntiAliasing(PostProcessingProfile profile, Saved s, AntiAliasingMode mode)
        {
            AntialiasingModel model = profile.antialiasing;
            if (mode == AntiAliasingMode.Game)
            {
                if (!s.AaTaken) return;
                model.settings = s.Aa;
                model.enabled = s.AaEnabled;
                s.AaTaken = false;
                return;
            }
            if (!s.AaTaken) { s.Aa = model.settings; s.AaEnabled = model.enabled; s.AaTaken = true; }

            bool enabled = mode == AntiAliasingMode.Fxaa || mode == AntiAliasingMode.Taa;
            if (model.enabled != enabled) model.enabled = enabled;
            if (!enabled) return;

            AntialiasingModel.Settings settings = model.settings;
            if (mode == AntiAliasingMode.Fxaa)
            {
                if (settings.method == AntialiasingModel.Method.Fxaa && settings.fxaaSettings.preset == AntialiasingModel.FxaaPreset.ExtremeQuality) return;
                settings.method = AntialiasingModel.Method.Fxaa;
                settings.fxaaSettings.preset = AntialiasingModel.FxaaPreset.ExtremeQuality;
            }
            else
            {
                if (settings.method == AntialiasingModel.Method.Taa && settings.taaSettings.sharpen == 0.35f) return;
                settings.method = AntialiasingModel.Method.Taa;
                settings.taaSettings.jitterSpread = 0.75f;
                settings.taaSettings.sharpen = 0.35f;
                settings.taaSettings.stationaryBlending = 0.95f;
                settings.taaSettings.motionBlending = 0.8f;
            }
            model.settings = settings;
        }

        private static void AmbientOcclusion(PostProcessingProfile profile, Saved s, bool want)
        {
            AmbientOcclusionModel model = profile.ambientOcclusion;
            if (!want)
            {
                if (!s.AoTaken) return;
                model.settings = s.Ao;
                model.enabled = s.AoEnabled;
                s.AoTaken = false;
                return;
            }
            if (!s.AoTaken) { s.Ao = model.settings; s.AoEnabled = model.enabled; s.AoTaken = true; }

            AmbientOcclusionModel.SampleCount samples = Settings.AoSamples.Value == AoQuality.High ? AmbientOcclusionModel.SampleCount.High
                : Settings.AoSamples.Value == AoQuality.Low ? AmbientOcclusionModel.SampleCount.Low
                : AmbientOcclusionModel.SampleCount.Medium;
            AmbientOcclusionModel.Settings settings = model.settings;
            if (!model.enabled || settings.intensity != Settings.AoIntensity.Value || settings.radius != Settings.AoRadius.Value
                || settings.sampleCount != samples || settings.downsampling || settings.RotationTexture == null || settings.blurSize < 2f)
            {
                settings.intensity = Settings.AoIntensity.Value;
                settings.radius = Settings.AoRadius.Value;
                settings.sampleCount = samples;
                settings.downsampling = false;
                // The game's AO (Team17's version of the stack's) turns its samples by a small
                // noise texture and then blurs them. Some kitchens' profiles never had AO set up,
                // so they have neither: without them it is blotchy.
                if (settings.RotationTexture == null) settings.RotationTexture = Noise();
                if (settings.blurSize < 2f) settings.blurSize = 2f;
                if (settings.distanceFalloff <= 0f) settings.distanceFalloff = 4f;
                model.settings = settings;
                model.enabled = true;
            }
        }

        private static void Bloom(PostProcessingProfile profile, Saved s, bool want)
        {
            BloomModel model = profile.bloom;
            if (!want)
            {
                if (!s.BloomTaken) return;
                model.settings = s.Bloom;
                model.enabled = s.BloomEnabled;
                s.BloomTaken = false;
                return;
            }
            if (!s.BloomTaken) { s.Bloom = model.settings; s.BloomEnabled = model.enabled; s.BloomTaken = true; }

            BloomModel.Settings settings = model.settings;
            if (!model.enabled || settings.bloom.intensity != Settings.BloomIntensity.Value || settings.bloom.threshold != Settings.BloomThreshold.Value)
            {
                settings.bloom.intensity = Settings.BloomIntensity.Value;
                settings.bloom.threshold = Settings.BloomThreshold.Value;
                settings.bloom.softKnee = 0.5f;
                settings.bloom.radius = 4f;
                settings.bloom.antiFlicker = true;
                settings.lensDirt.intensity = 0f;
                model.settings = settings;
                model.enabled = true;
            }
        }

        private static void Vignette(PostProcessingProfile profile, Saved s, bool removeIt)
        {
            VignetteModel model = profile.vignette;
            if (!removeIt)
            {
                if (!s.VignetteTaken) return;
                model.enabled = s.VignetteEnabled;
                s.VignetteTaken = false;
                return;
            }
            if (!s.VignetteTaken) { s.VignetteEnabled = model.enabled; s.VignetteTaken = true; }
            if (model.enabled) model.enabled = false;
        }

        private static void Grading(PostProcessingProfile profile, Saved s, bool want)
        {
            ColorGradingModel model = profile.colorGrading;
            if (!want)
            {
                if (!s.GradingTaken) return;
                model.settings = s.Grading;
                model.enabled = s.GradingEnabled;
                s.GradingTaken = false;
                return;
            }
            if (!s.GradingTaken) { s.Grading = model.settings; s.GradingEnabled = model.enabled; s.GradingTaken = true; }

            // Built on the profile's own grading (neutral defaults where it had none), so a level
            // that already grades keeps its look with these on top.
            ColorGradingModel.Settings settings = model.settings;
            float saturation = (s.GradingEnabled ? s.Grading.basic.saturation : 1f) * Settings.Saturation.Value;
            float contrast = (s.GradingEnabled ? s.Grading.basic.contrast : 1f) * Settings.Contrast.Value;
            float exposure = (s.GradingEnabled ? s.Grading.basic.postExposure : 0f) + Settings.Brightness.Value;
            if (model.enabled && settings.basic.saturation == saturation && settings.basic.contrast == contrast
                && settings.basic.postExposure == exposure)
                return;
            if (!s.GradingEnabled)
            {
                settings = ColorGradingModel.Settings.defaultSettings;
                settings.tonemapping.tonemapper = ColorGradingModel.Tonemapper.None;
            }
            settings.basic.saturation = saturation;
            settings.basic.contrast = contrast;
            settings.basic.postExposure = exposure;
            model.settings = settings;
            model.enabled = true;
        }
    }
}
