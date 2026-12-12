using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastFrontier.Game
{
    /// <summary>
    /// No solo chopping slowdown in a Frontier scene. The base game makes a lone co-op player chop every slice
    /// SingleplayerChopTimeMultiplier (5) times; teams already chop once per slice, so this changes only one player alone.
    /// The game asks in two places: WorkableItem.GetChopTimeMultiplier (host and client chop counters) and
    /// GameUtils.GetWorkableChopsPerSlice.
    /// </summary>
    internal static class SoloChop
    {
        internal static bool InFrontier(Component c)
        {
            string scene = c != null ? c.gameObject.scene.name : null;
            if (string.IsNullOrEmpty(scene)) scene = SceneManager.GetActiveScene().name;
            return scene != null && scene.StartsWith(Frontier.ScenePrefix, StringComparison.Ordinal);
        }

        [HarmonyPatch(typeof(WorkableItem), "GetChopTimeMultiplier")]
        private static class PerItem
        {
            private static void Postfix(WorkableItem __instance, ref int __result)
            {
                try
                {
                    if (__result > 1 && InFrontier(__instance)) __result = 1;
                }
                catch (Exception e)
                {
                    Plugin.Fail("SoloChop", e);
                }
            }
        }

        [HarmonyPatch(typeof(GameUtils), "GetWorkableChopsPerSlice")]
        private static class Shared
        {
            private static void Postfix(ref int __result)
            {
                try
                {
                    if (__result > 1 && InFrontier(null)) __result = 1;
                }
                catch (Exception e)
                {
                    Plugin.Fail("SoloChop", e);
                }
            }
        }
    }
}
