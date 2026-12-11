using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastFrontier.Game
{
    /// <summary>
    /// The world clock owns time in Frontier scenes: the round never runs out, the game's round
    /// timer is hidden, and the scene's sun and ambient light follow the hour.
    /// </summary>
    internal static class Clock
    {
        internal const float EndlessSeconds = 99999f;

        private static readonly List<GameObject> s_hiddenTimers = new List<GameObject>();
        private static readonly List<Light> s_suns = new List<Light>();
        private static readonly List<Color> s_sunColour = new List<Color>();
        private static readonly List<float> s_sunIntensity = new List<float>();
        private static Color s_ambient;
        private static bool s_lit;
        private static Scene s_litScene;

        // World cameras' own background and far clip, put back on End (a camera may outlive the scene).
        private static readonly Dictionary<Camera, Color> s_background = new Dictionary<Camera, Color>();
        private static readonly Dictionary<Camera, float> s_farClip = new Dictionary<Camera, float>();
        private const float FarClip = 110f;   // the scenery ring's far corners are about 90 m from the camera

        private static readonly Color Night = new Color(0.45f, 0.55f, 1f);
        private static readonly Color Warm = new Color(1f, 0.68f, 0.42f);

        /// <summary>Round started: remember the scene's lights.</summary>
        internal static void Begin()
        {
            RestoreLights();
            foreach (Light light in SceneLights())
            {
                s_suns.Add(light);
                s_sunColour.Add(light.color);
                s_sunIntensity.Add(light.intensity);
            }
            s_ambient = RenderSettings.ambientLight;
            s_litScene = SceneManager.GetActiveScene();
            s_lit = true;
            foreach (Camera cam in WorldCameras())
            {
                Plugin.Log.LogInfo("Last Frontier: camera " + cam.name + " far=" + cam.farClipPlane);
                if (cam.farClipPlane < FarClip && !s_farClip.ContainsKey(cam)) { s_farClip[cam] = cam.farClipPlane; cam.farClipPlane = FarClip; }
            }
            if (s_suns.Count == 0) Plugin.Log.LogWarning("Last Frontier: cảnh không có đèn mặt trời (Art/Lights); chỉ đổi ánh sáng môi trường.");
        }

        /// <summary>Every 0.25 s: light the scene for the hour.</summary>
        internal static void Refresh(World w)
        {
            if (!s_lit || w == null) return;
            double light = Sim.Light(w);
            if (double.IsNaN(light)) light = 1;
            float day = Mathf.Clamp01((float)light);
            float hour = (float)(((w.minutes % 1440) + 1440) % 1440 / 60.0);
            // Warmest at 06:30 and 18:30, fading over two hours either side.
            float warmth = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(hour - 6.5f) / 2f), Mathf.Clamp01(1f - Mathf.Abs(hour - 18.5f) / 2f));
            float level = Mathf.Lerp(0.3f, 1f, day);
            for (int i = 0; i < s_suns.Count; i++)
            {
                Light sun = s_suns[i];
                if (sun == null) continue;
                Color colour = Color.Lerp(Night, s_sunColour[i], day);
                sun.color = Color.Lerp(colour, Warm, warmth * 0.55f);
                sun.intensity = Mathf.Max(0.25f, s_sunIntensity[i] * level);
            }
            Color ambient = Color.Lerp(s_ambient * 0.5f * Night, s_ambient, day);
            ambient = Color.Lerp(ambient, s_ambient * Warm, warmth * 0.35f);
            ambient.a = s_ambient.a;
            RenderSettings.ambientLight = ambient;

            // Past the scenery ring (ultrawide screens, ChefCam at a corner) the camera shows its background: the land's far haze.
            foreach (Camera cam in WorldCameras())
            {
                if (!s_background.ContainsKey(cam)) s_background[cam] = cam.backgroundColor;
                // The place under the middle of the view (each ChefCam view can look at a different place).
                Transform t = cam.transform;
                Vector3 ground = t.forward.y < -0.01f ? t.position - t.forward * (t.position.y / t.forward.y) : t.position;
                Color far = LastFrontier.Art.Scenery.FarAt(ground) * Mathf.Lerp(0.25f, 1f, day);
                far.a = 1f;
                cam.backgroundColor = far;
            }
        }

        /// <summary>Enabled cameras that draw the world with a solid background (UI cameras clear depth only).</summary>
        private static List<Camera> WorldCameras()
        {
            var list = new List<Camera>();
            foreach (Camera cam in Camera.allCameras)
                if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor && (cam.cullingMask & 1) != 0) list.Add(cam);
            return list;
        }

        /// <summary>Scene left: put back what was changed (if it still exists).</summary>
        internal static void End()
        {
            foreach (GameObject timer in s_hiddenTimers)
                if (timer != null) timer.SetActive(true);
            s_hiddenTimers.Clear();
            RestoreLights();
        }

        private static void RestoreLights()
        {
            if (s_lit)
            {
                for (int i = 0; i < s_suns.Count; i++)
                {
                    if (s_suns[i] == null) continue;
                    s_suns[i].color = s_sunColour[i];
                    s_suns[i].intensity = s_sunIntensity[i];
                }
                // RenderSettings belong to the active scene: never write one scene's ambient into the next.
                if (SceneManager.GetActiveScene() == s_litScene) RenderSettings.ambientLight = s_ambient;
            }
            foreach (KeyValuePair<Camera, Color> kv in s_background)
                if (kv.Key != null) kv.Key.backgroundColor = kv.Value;
            foreach (KeyValuePair<Camera, float> kv in s_farClip)
                if (kv.Key != null) kv.Key.farClipPlane = kv.Value;
            s_background.Clear();
            s_farClip.Clear();
            s_suns.Clear();
            s_sunColour.Clear();
            s_sunIntensity.Clear();
            s_lit = false;
        }

        /// <summary>Every 0.25 s in a Frontier scene, from the intro on: the HUD may switch the
        /// round-timer widget on at any point, so it is hidden repeatedly.</summary>
        internal static void HideTimers()
        {
            foreach (LevelTimerUIController timer in UnityEngine.Object.FindObjectsOfType<LevelTimerUIController>())
                if (timer != null) Hide(timer.gameObject);
            // The vanilla coin/star bar counts the round score, not campaign coins (the HUD shows those).
            int before = s_hiddenTimers.Count;
            foreach (ScoreUIController score in UnityEngine.Object.FindObjectsOfType<ScoreUIController>())
                if (score != null) Hide(score.gameObject);
            foreach (CoopStarRatingUIController stars in UnityEngine.Object.FindObjectsOfType<CoopStarRatingUIController>())
                if (stars != null) Hide(stars.gameObject);
            if (s_hiddenTimers.Count != before) Plugin.Log.LogInfo("Last Frontier: ẩn " + s_hiddenTimers.Count + " khung giờ/điểm của màn chơi.");
        }

        private static void Hide(GameObject go)
        {
            if (!go.activeSelf) return;
            go.SetActive(false);
            if (!s_hiddenTimers.Contains(go)) s_hiddenTimers.Add(go);
        }

        // Directional lights under Art/Lights; any directional light of the scene if that group is missing.
        private static List<Light> SceneLights()
        {
            var result = new List<Light>();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return result;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null || root.name != "Art") continue;
                Transform group = root.transform.Find("Lights");
                if (group == null) continue;
                foreach (Light light in group.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional) result.Add(light);
            }
            if (result.Count > 0) return result;
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light.type == LightType.Directional && light.gameObject.scene == scene) result.Add(light);
            return result;
        }
    }

    /// <summary>
    /// Every machine: a Frontier round never runs out. Both round timers read the limit once when
    /// they start; the world clock is the mod's own. Only concrete overrides can be patched
    /// (KitchenLevelConfigBase.GetTimeLimit is abstract).
    /// </summary>
    [HarmonyPatch]
    internal static class EndlessRoundPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var result = new List<MethodBase>();
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(KitchenLevelConfigBase).Assembly))
            {
                if (type == null || !typeof(KitchenLevelConfigBase).IsAssignableFrom(type)) continue;
                MethodInfo method = AccessTools.DeclaredMethod(type, "GetTimeLimit", Type.EmptyTypes);
                if (method != null && !method.IsAbstract) result.Add(method);
            }
            return result;
        }

        private static void Postfix(ref float __result)
        {
            try
            {
                if (Frontier.Active) __result = Clock.EndlessSeconds;
            }
            catch (Exception e)
            {
                Plugin.Fail("Clock.GetTimeLimit", e);
            }
        }
    }
}
