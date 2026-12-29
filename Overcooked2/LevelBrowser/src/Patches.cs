using HarmonyLib;
using OC2DIYLevel;
using UnityEngine;

namespace LevelBrowser
{
    [HarmonyPatch(typeof(DIYLevelEntryUI), "AddUI")]
    internal static class AddRandomButton
    {
        private static void Postfix()
        {
            var menu = AccessTools.Field(typeof(DIYLevelEntryUI), "levelSetSelectionMenu").GetValue(null) as FrontendOptionsMenu;
            if (menu == null) return;
            GridView.Attach(menu);
            const string path = "SettingsBody/ContentPC/Viewport/Content/RandomLevel_All";
            if (menu.transform.Find(path) != null) return;
            string label = Label();
            var button = OC2DIYLevel.UIUtils.AddButton(menu, "RandomLevel_All", label, label, () => Plugin.StartRandom(null));
            if (button == null) return;
            button.transform.SetAsFirstSibling();
            Transform title = button.transform.Find("Title");
            T17Text text = title != null ? title.GetComponent<T17Text>() : null;
            if (text == null) return;
            var words = button.gameObject.AddComponent<RandomButtonLabel>();
            words.Text = text;
            words.Words = Label;
        }

        internal static string Label()
        {
            return Lang.T("Play random — all levels", "Chơi ngẫu nhiên — tất cả màn");
        }
    }

    /// <summary>A random button stays for as long as its menu does, and the language can change
    /// while the game runs: its words are picked again whenever it is shown.</summary>
    internal sealed class RandomButtonLabel : MonoBehaviour
    {
        internal T17Text Text;
        internal System.Func<string> Words;
        private string shown;

        private void OnEnable() { shown = null; Retitle(); }

        private void Update() { Retitle(); }

        private void Retitle()
        {
            if (Text == null || Words == null) return;
            string label = Words();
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
            // FastInit loads the set's bundle next: the grid's picture loader must not hold it.
            Thumbnails.Abort();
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

    // OC2DIYLevel leaves a recipe out of the level's recipe list when its contents match an earlier one (pear's
    // Evening Glow Party: 红酒 = 热葡萄, 2 grapes cooked). The host still orders it, but a client can't turn its uID
    // back into a recipe: the order never shows, expires unseen and keeps breaking the combo. Look in the round's recipes.
    [HarmonyPatch(typeof(GameUtils), "GetOrderDefinitionNode")]
    internal static class UnlistedRecipe
    {
        private static void Postfix(int ID, ref OrderDefinitionNode __result)
        {
            if (__result != null) return;
            var config = GameUtils.GetLevelConfig() as KitchenLevelConfigBase;
            RoundData round = config != null ? config.GetRoundData() : null;
            if (round == null || round.m_recipes == null || round.m_recipes.m_recipes == null) return;
            foreach (RecipeList.Entry entry in round.m_recipes.m_recipes)
                if (entry.m_order != null && entry.m_order.m_uID == ID) { __result = entry.m_order; return; }
        }
    }

}
