using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The main menu's Story tab gets a MODE row under Continue / New Game / Load Game: each press
    /// moves it on Normal → Heat → Chef's Road. The row is a copy of the tab's last button, so it
    /// looks, sounds and navigates like the game's. Online, the host's mode is the one in play.
    /// </summary>
    [HarmonyPatch(typeof(FrontendCampaignTabOptions), "Awake")]
    internal static class StoryMenu
    {
        private const string RowName = "ChefsRoad.Mode";

        // The game always shows the DLC layout of the tab (Awake hides the other one).
        private static readonly FieldInfo OptionsField = AccessTools.Field(typeof(FrontendCampaignTabOptions), "m_campaignOptionsDLC");

        private static void Postfix(FrontendCampaignTabOptions __instance)
        {
            try
            {
                Add(OptionsField == null ? null : OptionsField.GetValue(__instance) as GameObject);
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Could not add the MODE row to the Story tab: " + error);
            }
        }

        internal static string Label()
        {
            string name;
            switch (RoadMode.Configured)
            {
                case RoadModeKind.Heat: name = Lang.F("Heat {0}", "Độ nóng {0}", RoadMode.ConfigHeat); break;
                case RoadModeKind.Road: name = Lang.T("Chef's Road", "Con đường"); break;   // short: one line on the ticket
                default: name = Lang.T("Normal", "Bình thường"); break;
            }
            // Capitals, like the game's own rows on this tab.
            return Lang.F("Mode: {0}", "Chế độ: {0}", name).ToUpper(CultureInfo.InvariantCulture);
        }

        private static void Add(GameObject options)
        {
            if (options == null || options.transform.Find(RowName) != null) return;
            T17Button[] buttons = options.GetComponentsInChildren<T17Button>(true);
            if (buttons.Length == 0)
            {
                Plugin.Log.LogWarning("The Story tab has no button to copy; no MODE row.");
                return;
            }
            T17Button last = buttons[buttons.Length - 1];
            Transform parent = last.transform.parent;
            GameObject row = UnityEngine.Object.Instantiate(last.gameObject, parent, false);
            row.name = RowName;
            row.SetActive(true);
            row.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);

            // The column (a VerticalLayoutGroup) places the row; what sits outside the layout below the
            // buttons (the ticket's number) moves one row down, as the DIY level pack's row does too.
            var group = parent.GetComponent<VerticalLayoutGroup>();
            float step = ((RectTransform)last.transform).rect.height + (group != null ? group.spacing : 0f);
            float bottom = ((RectTransform)last.transform).anchoredPosition.y;
            foreach (Transform child in parent)
            {
                var element = child.GetComponent<LayoutElement>();
                if (child == row.transform || child.GetComponent<Selectable>() != null) continue;
                if (group != null && (element == null || !element.ignoreLayout)) continue;
                var rect = (RectTransform)child;
                if (rect.anchoredPosition.y < bottom) rect.anchoredPosition -= new Vector2(0f, step);
            }
            // The column's own image is the paper ticket: one row taller, its top edge kept.
            if (parent.GetComponent<Image>() != null)
            {
                var box = (RectTransform)parent;
                box.sizeDelta += new Vector2(0f, step);
                box.anchoredPosition -= new Vector2(0f, step * (1f - box.pivot.y));
            }

            T17Button button = row.GetComponent<T17Button>();
            button.onClick = new Button.ButtonClickedEvent();   // drop the copied "load a game"
            button.m_bShowTooltip = false;
            var label = row.AddComponent<ModeLabel>();
            label.Text = row.GetComponentInChildren<T17Text>(true);
            if (label.Text != null)
            {
                // One line whatever the language: shrink rather than wrap.
                label.Text.resizeTextMaxSize = label.Text.fontSize;
                label.Text.resizeTextMinSize = Math.Max(1, label.Text.fontSize / 2);
                label.Text.resizeTextForBestFit = true;
                label.Text.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.Text.verticalOverflow = VerticalWrapMode.Truncate;
            }
            button.onClick.AddListener(delegate
            {
                RoadMode.Cycle();
                label.Retitle();
            });
            label.Retitle();

            // Explicit navigation is copied as is: link the new row below the old last button.
            Navigation lastNav = last.navigation;
            if (lastNav.mode == Navigation.Mode.Explicit)
            {
                Navigation nav = lastNav;
                nav.selectOnUp = last;
                nav.selectOnDown = lastNav.selectOnDown;
                button.navigation = nav;
                lastNav.selectOnDown = button;
                last.navigation = lastNav;
            }
            Plugin.Log.LogInfo("Chef's Road added to the Story tab (" + Label() + ").");
        }

        private sealed class ModeLabel : MonoBehaviour
        {
            internal T17Text Text;

            internal void Retitle()
            {
                if (Text == null) return;
                Text.m_bNeedsLocalization = false;
                Text.m_LocalizationTag = "";
                Text.SetNonLocalizedText(Label());
            }

            private void OnEnable() { Retitle(); }
        }
    }
}
