using System;
using HarmonyLib;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Every machine: a short camera pan to what a new chapter opens (the coast road sign, the catering board...),
    /// shown with the chapter card. The game's follow camera keeps control; its target is pulled toward the place.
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

        internal static void Reset()
        {
            s_start = -100f;
        }

        private static void Postfix(ref Vector3 __result)
        {
            try
            {
                float t = Time.time - s_start;
                if (t < 0f || t > In + Hold + Out || !Frontier.Active) return;
                float k = Mathf.SmoothStep(0f, 1f, t < In ? t / In : t < In + Hold ? 1f : 1f - (t - In - Hold) / Out);
                Vector3 c = Vector3.zero;
                int n = 0;
                foreach (PlayerControls p in UnityEngine.Object.FindObjectsOfType<PlayerControls>())
                {
                    c += p.transform.position;
                    n++;
                }
                if (n == 0) return;
                Vector3 d = s_target - c / n;
                d.y = 0f;
                __result += d * k;
            }
            catch (Exception e)
            {
                s_start = -100f;
                Plugin.Fail("Cutscene", e);
            }
        }
    }
}
