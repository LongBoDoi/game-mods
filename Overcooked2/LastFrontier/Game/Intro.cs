using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// In Frontier scenes the level starts with the game's own intro only: ChefSkills' skill screen
    /// and SlotPicker's spot screen are skipped. Both wrap LevelIntroFlowroutine.Run's enumerator with
    /// an internal static <c>Wrap(IEnumerator)</c>; a prefix hands back the unwrapped enumerator.
    /// Reflection only (no reference to either mod), patched once every plugin has loaded.
    /// </summary>
    internal static class Intro
    {
        private static readonly string[] Screens = { "ChefSkills.SkillSelectScreen", "SlotPicker.SlotScreen" };
        private static bool s_done;

        /// <summary>First frame after the plugins loaded (their assemblies are in by then).</summary>
        internal static void Apply()
        {
            if (s_done || Plugin.Harmony == null) return;
            s_done = true;
            foreach (string name in Screens)
            {
                try
                {
                    Type type = AccessTools.TypeByName(name);
                    if (type == null) continue;
                    MethodInfo wrap = AccessTools.Method(type, "Wrap", new[] { typeof(IEnumerator) });
                    if (wrap == null || wrap.ReturnType != typeof(IEnumerator))
                    {
                        Plugin.Log.LogWarning("Last Frontier: không tìm thấy " + name + ".Wrap(IEnumerator); màn đó vẫn sẽ hiện.");
                        continue;
                    }
                    Plugin.Harmony.Patch(wrap, prefix: new HarmonyMethod(typeof(Intro), "SkipScreen"));
                    Plugin.Log.LogInfo("Last Frontier: bỏ qua " + name + " trong các màn Last Frontier.");
                }
                catch (Exception e)
                {
                    Plugin.Fail("Intro." + name, e);
                }
            }
        }

        private static readonly FieldInfo StartRound = AccessTools.Field(typeof(LevelIntroFlowroutine), "m_startRoundCallback");
        private const float MaxWaitSeconds = 15f;

        /// <summary>
        /// The game's intro, minus "Ready" and "Go!": time stays paused (as the game's own intro pauses it)
        /// until Frontier has built the map, then the round starts. Same order as LevelIntroFlowroutine.Run:
        /// pause Main, wait, unpause, start-round callback.
        /// </summary>
        private static IEnumerator Quick(LevelIntroFlowroutine intro)
        {
            TimeManager time = GameUtils.RequireManager<TimeManager>();
            if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, true, intro);
            float until = Time.realtimeSinceStartup + MaxWaitSeconds;
            while (!Frontier.Prepared && Time.realtimeSinceStartup < until) yield return null;
            if (!Frontier.Prepared) Plugin.Log.LogWarning("Last Frontier: bản đồ chưa dựng xong sau " + MaxWaitSeconds + " s; vẫn bắt đầu.");
            yield return null;   // one frame for the new art to draw before play
            if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, false, intro);
            CallbackVoid start = StartRound != null ? StartRound.GetValue(intro) as CallbackVoid : null;
            if (start != null) start();
            else Plugin.Log.LogError("Last Frontier: không tìm thấy m_startRoundCallback; màn chơi không bắt đầu được.");
        }

        [HarmonyPatch(typeof(LevelIntroFlowroutine), "Run")]
        internal static class QuickPatch
        {
            private static bool Prefix(LevelIntroFlowroutine __instance, ref IEnumerator __result)
            {
                try
                {
                    if (!Frontier.Active || StartRound == null) return true;
                    __result = Quick(__instance);
                    return false;
                }
                catch (Exception e)
                {
                    Plugin.Fail("Intro.Quick", e);
                    return true;
                }
            }
        }

        private static bool SkipScreen(IEnumerator __0, ref IEnumerator __result)
        {
            try
            {
                if (!Frontier.Active) return true;
                __result = __0;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Fail("Intro.Skip", e);
                return true;
            }
        }
    }
    // Our levels have no score: the loading card shows only the level's name and picture. The card is
    // reused for every level, so the stars come back for any other level (the game re-shows the score itself).
    [HarmonyPatch(typeof(LoadingScreenUIController), "SetupKitchenLoad")]
    internal static class LoadingCardPatch
    {
        private static readonly FieldInfo HighScore = AccessTools.Field(typeof(LoadingScreenUIController), "m_highScore");
        private static readonly FieldInfo Stars = AccessTools.Field(typeof(LoadingScreenUIController), "m_starContainer");

        private static void Postfix(LoadingScreenUIController __instance, SceneDirectoryData.PerPlayerCountDirectoryEntry entry)
        {
            try
            {
                bool ours = entry != null && entry.SceneName != null &&
                    entry.SceneName.StartsWith(Frontier.ScenePrefix, StringComparison.Ordinal);
                var score = HighScore != null ? HighScore.GetValue(__instance) as Component : null;
                if (ours && score != null) score.gameObject.SetActive(false);
                var stars = Stars != null ? Stars.GetValue(__instance) as Transform : null;
                if (stars != null) stars.gameObject.SetActive(!ours);
            }
            catch (Exception e)
            {
                Plugin.Fail("Intro.LoadingCard", e);
            }
        }
    }
}
