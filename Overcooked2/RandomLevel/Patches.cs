using HarmonyLib;
using OC2DIYLevel;
using UnityEngine;

namespace RandomLevel
{
    [HarmonyPatch(typeof(DIYLevelEntryUI), "AddUI")]
    internal static class AddRandomButton
    {
        private static void Postfix()
        {
            var menu = AccessTools.Field(typeof(DIYLevelEntryUI), "levelSetSelectionMenu").GetValue(null) as FrontendOptionsMenu;
            if (menu == null) return;
            const string path = "SettingsBody/ContentPC/Viewport/Content/RandomLevel_All";
            if (menu.transform.Find(path) != null) return;
            string label = Label();
            var button = OC2DIYLevel.UIUtils.AddButton(menu, "RandomLevel_All", label, label, Plugin.StartRandom);
            if (button == null) return;
            button.transform.SetAsFirstSibling();
            Transform title = button.transform.Find("Title");
            T17Text text = title != null ? title.GetComponent<T17Text>() : null;
            if (text != null) button.gameObject.AddComponent<RandomButtonLabel>().Text = text;
        }

        internal static string Label()
        {
            return Lang.T("Play random — all levels", "Chơi ngẫu nhiên — tất cả màn");
        }
    }

    /// <summary>The button stays for as long as the menu does, and the language can change while
    /// the game runs: its words are picked again whenever it is shown.</summary>
    internal sealed class RandomButtonLabel : MonoBehaviour
    {
        internal T17Text Text;
        private string shown;

        private void OnEnable() { shown = null; Retitle(); }

        private void Update() { Retitle(); }

        private void Retitle()
        {
            if (Text == null) return;
            string label = AddRandomButton.Label();
            if (label == shown) return;
            Text.SetNonLocalizedText(label);
            shown = label;
        }
    }

    [HarmonyPatch(typeof(DIYLevelEntryUI), "OnLevelSelected")]
    internal static class ManualSelection
    {
        private static void Prefix()
        {
            if (!Plugin.SelectingRandom) Plugin.Reset();
        }
    }

    [HarmonyPatch(typeof(GameUtils), "QuitLevel")]
    internal static class QuitRandom
    {
        private static void Prefix() { Plugin.Reset(); }
    }

    [HarmonyPatch(typeof(ScoreScreenOutroFlowroutine), "Run")]
    internal static class ResultsStarted
    {
        // Run creates the outro iterator after Setup has created the score controller. Track it
        // now: the key hint becomes visible with the score screen, before its animation settles.
        private static void Prefix(StarRatingUIController ___m_starRatingController)
        {
            if (!Plugin.Enabled || !Plugin.CanControl()) return;
            Plugin.Results = ___m_starRatingController;
            Plugin.ResultsInputReady = false;
        }
    }

    [HarmonyPatch(typeof(StarRatingUIController), "SetButtonActive")]
    internal static class ResultsReady
    {
        private static void Postfix(StarRatingUIController __instance)
        {
            if (Plugin.Enabled && Plugin.CanControl())
            {
                Plugin.Results = __instance;
                Plugin.ResultsInputReady = true;
            }
        }
    }

    [HarmonyPatch(typeof(InGamePauseMenu), "OnRestartConfirmed")]
    internal static class RestartDuringTransition
    {
        private static bool Prefix()
        {
            return SkipLevel.AllowRestart(Time.realtimeSinceStartup);
        }
    }

}
