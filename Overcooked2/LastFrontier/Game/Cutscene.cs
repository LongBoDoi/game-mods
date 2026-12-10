using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Every machine: a short camera pan to what a new chapter opens (the coast road sign, the catering board...),
    /// shown with the chapter card. The game's follow camera (or ChefCam's views) keeps control; its target is pulled toward the place.
    /// </summary>
    [HarmonyPatch(typeof(MultiplayerCamera), "GetIdealLocation")]
    internal static class Cutscene
    {
        private const float In = 1.2f, Hold = 2.6f, Out = 1.2f;
        private static Vector3 s_target;
        private static float s_start = -100f;

        /// <summary>Pans to the station of the place chapter n opens, if this scene has it.</summary>
        internal static void Chapter(int n)
        {
            Marker m = null;
            switch (n)
            {
                case 2: m = Bind.Find("menu", "cucumber_salad"); break;
                case 3: m = Bind.Find("travel", "coast"); break;
                case 4: m = Bind.Find("catering", "board"); break;
                case 5: m = Bind.Find("travel", "festival"); break;
            }
            if (m == null) m = Bind.Find("goals", "board");
            Transform t = m == null ? null : m.station != null ? m.station.transform : m.t;
            if (t == null) return;
            s_target = t.position;
            s_start = Time.time;
        }

        /// <summary>The same pan to any place (the tutorial's "show me").</summary>
        internal static void Look(Transform t)
        {
            if (t == null) return;
            s_target = t.position;
            s_start = Time.time;
        }

        internal static void Reset()
        {
            s_start = -100f;
        }

        /// <summary>How far toward the place a camera is pulled now: 0 outside a pan, 1 while it holds.</summary>
        internal static float Weight()
        {
            float t = Time.time - s_start;
            if (t < 0f || t > In + Hold + Out || !Frontier.Active) return 0f;
            return Mathf.SmoothStep(0f, 1f, t < In ? t / In : t < In + Hold ? 1f : 1f - (t - In - Hold) / Out);
        }

        /// <summary>The flat shift that pulls a camera centred on <paramref name="from"/> toward the place by k.</summary>
        internal static Vector3 Pull(Vector3 from, float k)
        {
            Vector3 d = s_target - from;
            d.y = 0f;
            return d * k;
        }

        private static void Postfix(ref Vector3 __result)
        {
            try
            {
                float k = Weight();
                if (k <= 0f) return;
                Vector3 c = Vector3.zero;
                int n = 0;
                foreach (PlayerControls p in UnityEngine.Object.FindObjectsOfType<PlayerControls>())
                {
                    c += p.transform.position;
                    n++;
                }
                if (n == 0) return;
                __result += Pull(c / n, k);
            }
            catch (Exception e)
            {
                s_start = -100f;
                Plugin.Fail("Cutscene", e);
            }
        }
    }

    /// <summary>
    /// With ChefCam, each player's view follows their own chef and the game's MultiplayerCamera is paused,
    /// so the same pan pulls each view from its chef instead. Skipped when ChefCam is not installed.
    /// </summary>
    [HarmonyPatch]
    internal static class CutsceneChefCam
    {
        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static MethodBase TargetMethod()
        {
            Type views = AccessTools.TypeByName("ChefCam.Views");
            return views == null ? null : AccessTools.Method(views, "Aim", new Type[] { typeof(Vector3) });
        }

        private static void Postfix(Vector3 chef, ref Vector3 __result)
        {
            try
            {
                float k = Cutscene.Weight();
                if (k > 0f) __result += Cutscene.Pull(chef, k);
            }
            catch (Exception e)
            {
                Cutscene.Reset();
                Plugin.Fail("Cutscene.ChefCam", e);
            }
        }
    }
}
