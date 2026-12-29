using System;
using System.Collections.Generic;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// One global value the mod may take over, such as QualitySettings.shadowDistance.
    ///
    /// The game sets these too: its Quality option calls SetQualityLevel, which resets all of them,
    /// and some levels carry a QualitySettingsOverride that changes the shadow ones on load and puts
    /// them back on unload. So the slot checks every frame: when the value is no longer the one it
    /// set, the game has changed it, and that becomes the value to give back once the setting is
    /// switched to Game or the mod is turned off; then the mod's value goes back in.
    /// </summary>
    internal sealed class Slot<T>
    {
        private readonly Func<T> get;
        private readonly Action<T> set;
        private bool active;
        private T game;
        private T mine;

        internal Slot(Func<T> get, Action<T> set)
        {
            this.get = get;
            this.set = set;
        }

        internal void Want(bool want, T value)
        {
            if (want)
            {
                T current = get();
                if (!active) { game = current; active = true; }
                else if (!Equals(current, mine)) game = current;   // the game changed it since
                if (!Equals(current, value)) set(value);
                mine = get();   // what actually took (the driver may clamp it)
            }
            else if (active)
            {
                active = false;
                if (!Equals(get(), game)) set(game);
            }
        }

        internal void Release() { Want(false, default(T)); }
    }

    /// <summary>
    /// The renderer-wide settings: shadows, anti-aliasing samples, texture filtering, detail
    /// distance and per-pixel lights, plus per-light changes (soft shadows, an 8192 shadow map for
    /// Ultra). Run every frame from <see cref="Plugin"/>; with the mod off it gives back every
    /// value it took.
    /// </summary>
    internal static class QualityFx
    {
        private static readonly Slot<ShadowQuality> shadows =
            new Slot<ShadowQuality>(() => QualitySettings.shadows, v => QualitySettings.shadows = v);
        private static readonly Slot<UnityEngine.ShadowResolution> shadowResolution =
            new Slot<UnityEngine.ShadowResolution>(() => QualitySettings.shadowResolution, v => QualitySettings.shadowResolution = v);
        private static readonly Slot<int> cascades =
            new Slot<int>(() => QualitySettings.shadowCascades, v => QualitySettings.shadowCascades = v);
        private static readonly Slot<float> distance =
            new Slot<float>(() => QualitySettings.shadowDistance, v => QualitySettings.shadowDistance = v);
        private static readonly Slot<int> msaa =
            new Slot<int>(() => QualitySettings.antiAliasing, v => QualitySettings.antiAliasing = v);
        private static readonly Slot<AnisotropicFiltering> aniso =
            new Slot<AnisotropicFiltering>(() => QualitySettings.anisotropicFiltering, v => QualitySettings.anisotropicFiltering = v);
        private static readonly Slot<float> lodBias =
            new Slot<float>(() => QualitySettings.lodBias, v => QualitySettings.lodBias = v);
        private static readonly Slot<int> pixelLights =
            new Slot<int>(() => QualitySettings.pixelLightCount, v => QualitySettings.pixelLightCount = v);
        private static readonly Slot<int> textureLimit =
            new Slot<int>(() => QualitySettings.masterTextureLimit, v => QualitySettings.masterTextureLimit = v);

        private static int anisoLevel = -1;

        private sealed class LightState
        {
            internal LightShadows Shadows;
            internal int CustomResolution;
            internal bool ShadowsChanged;
            internal bool ResolutionChanged;
        }

        private static readonly Dictionary<Light, LightState> lights = new Dictionary<Light, LightState>();
        private static float nextLightScan;
        private const int UltraShadowMap = 8192;

        internal static void Tick(bool on)
        {
            ShadowMode shadowMode = on ? Settings.Shadows.Value : ShadowMode.Game;
            shadows.Want(shadowMode != ShadowMode.Game,
                shadowMode == ShadowMode.Off ? ShadowQuality.Disable
                : shadowMode == ShadowMode.Hard ? ShadowQuality.HardOnly : ShadowQuality.All);

            ShadowRes res = on ? Settings.ShadowResolution.Value : ShadowRes.Game;
            shadowResolution.Want(res != ShadowRes.Game, ToUnity(res));

            ShadowCascadeMode cascadeMode = on ? Settings.ShadowCascades.Value : ShadowCascadeMode.Game;
            cascades.Want(cascadeMode != ShadowCascadeMode.Game,
                cascadeMode == ShadowCascadeMode.Four ? 4 : cascadeMode == ShadowCascadeMode.Two ? 2 : 1);

            float shadowDistance = on ? Settings.ShadowDistance.Value : 0f;
            distance.Want(shadowDistance > 0f, shadowDistance);

            AntiAliasingMode aa = on ? Settings.AntiAliasing.Value : AntiAliasingMode.Game;
            msaa.Want(aa != AntiAliasingMode.Game, Settings.MsaaSamples > 1 ? Settings.MsaaSamples : 0);

            AnisoMode anisoMode = on ? Settings.Anisotropic.Value : AnisoMode.Game;
            aniso.Want(anisoMode != AnisoMode.Game,
                anisoMode == AnisoMode.Off ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable);
            int level = anisoMode == AnisoMode.X2 ? 2 : anisoMode == AnisoMode.X4 ? 4
                : anisoMode == AnisoMode.X8 ? 8 : anisoMode == AnisoMode.X16 ? 16 : -1;
            if (level != anisoLevel)
            {
                // With ForceEnable, Unity raises every texture to at least the first number.
                // Its own defaults are 9 and 16.
                if (level > 0) Texture.SetGlobalAnisotropicFilteringLimits(level, 16);
                else Texture.SetGlobalAnisotropicFilteringLimits(9, 16);
                anisoLevel = level;
            }

            float bias = on ? Settings.LodBias.Value : 0f;
            lodBias.Want(bias > 0f, bias);

            int perPixel = on ? Settings.PixelLights.Value : 0;
            pixelLights.Want(perPixel > 0, perPixel);

            textureLimit.Want(on && Settings.FullResTextures.Value, 0);

            if (Time.unscaledTime >= nextLightScan)
            {
                nextLightScan = Time.unscaledTime + 1f;
                ScanLights(on && shadowMode == ShadowMode.Soft, on && res == ShadowRes.Ultra);
            }
        }

        internal static void ForceLightScan() { nextLightScan = 0f; }

        private static UnityEngine.ShadowResolution ToUnity(ShadowRes res)
        {
            switch (res)
            {
                case ShadowRes.Low: return UnityEngine.ShadowResolution.Low;
                case ShadowRes.Medium: return UnityEngine.ShadowResolution.Medium;
                case ShadowRes.High: return UnityEngine.ShadowResolution.High;
                default: return UnityEngine.ShadowResolution.VeryHigh;
            }
        }

        /// <summary>Soft shadows for lights the level gave hard ones, and the Ultra shadow map for
        /// directional lights that cast shadows. Lights the level made shadowless stay that way.</summary>
        private static void ScanLights(bool soft, bool ultra)
        {
            var gone = new List<Light>();
            foreach (KeyValuePair<Light, LightState> pair in lights)
                if (pair.Key == null) gone.Add(pair.Key);
            foreach (Light light in gone) lights.Remove(light);

            Light[] all = UnityEngine.Object.FindObjectsOfType<Light>();
            int maxMap = Mathf.Min(UltraShadowMap, SystemInfo.maxTextureSize);
            foreach (Light light in all)
            {
                LightState state;
                lights.TryGetValue(light, out state);

                bool wantSoft = soft && (state != null && state.ShadowsChanged || light.shadows == LightShadows.Hard);
                bool castsShadows = state != null && state.ShadowsChanged ? state.Shadows != LightShadows.None : light.shadows != LightShadows.None;
                bool wantUltra = ultra && light.type == LightType.Directional && castsShadows;

                if ((wantSoft || wantUltra) && state == null)
                {
                    state = new LightState { Shadows = light.shadows, CustomResolution = light.shadowCustomResolution };
                    lights[light] = state;
                }
                if (state == null) continue;

                if (wantSoft)
                {
                    if (!state.ShadowsChanged) { state.Shadows = light.shadows; state.ShadowsChanged = true; }
                    if (light.shadows != LightShadows.Soft) light.shadows = LightShadows.Soft;
                }
                else if (state.ShadowsChanged)
                {
                    light.shadows = state.Shadows;
                    state.ShadowsChanged = false;
                }

                if (wantUltra)
                {
                    if (!state.ResolutionChanged) { state.CustomResolution = light.shadowCustomResolution; state.ResolutionChanged = true; }
                    if (light.shadowCustomResolution != maxMap) light.shadowCustomResolution = maxMap;
                }
                else if (state.ResolutionChanged)
                {
                    light.shadowCustomResolution = state.CustomResolution;
                    state.ResolutionChanged = false;
                }

                if (!state.ShadowsChanged && !state.ResolutionChanged) lights.Remove(light);
            }
        }

        /// <summary>Gives every value back to the game (the mod is being unloaded).</summary>
        internal static void ReleaseAll()
        {
            shadows.Release();
            shadowResolution.Release();
            cascades.Release();
            distance.Release();
            msaa.Release();
            aniso.Release();
            lodBias.Release();
            pixelLights.Release();
            textureLimit.Release();
            if (anisoLevel != -1) { Texture.SetGlobalAnisotropicFilteringLimits(9, 16); anisoLevel = -1; }
            foreach (KeyValuePair<Light, LightState> pair in lights)
            {
                if (pair.Key == null) continue;
                if (pair.Value.ShadowsChanged) pair.Key.shadows = pair.Value.Shadows;
                if (pair.Value.ResolutionChanged) pair.Key.shadowCustomResolution = pair.Value.CustomResolution;
            }
            lights.Clear();
        }
    }
}
