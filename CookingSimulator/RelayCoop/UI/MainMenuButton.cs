using System;
using System.Linq;
using CS.GUI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RelayCoop
{
    // Adds a "Co-op" button to the main menu's button list that opens the co-op panel.
    [HarmonyPatch(typeof(GUIMainMenu), "OnEnable")]
    internal static class MainMenuButton
    {
        private const string Name = "RelayCoopButton";
        private static readonly AccessTools.FieldRef<GUIMainMenu, GameObject> mainButtons = AccessTools.FieldRefAccess<GUIMainMenu, GameObject>("mainButtons");
        private static readonly string[] hiddenSometimes = { "continueButton", "loadButton", "challengesButton", "cookingChallengeButton", "pretzelChallengeFallbackButton" };

        // Runs before the menu's next-frame callback that builds gamepad navigation, so the clone gets it too.
        static void Postfix(GUIMainMenu __instance)
        {
            try
            {
                var root = mainButtons(__instance);
                if (root == null || root.GetComponentsInChildren<Button>(true).Any(b => b.name == Name)) return;
                var skip = hiddenSometimes.Select(f => AccessTools.Field(typeof(GUIMainMenu), f)?.GetValue(__instance) as Button).Where(b => b != null).ToList();
                var src = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.gameObject.activeSelf && !skip.Contains(b));
                if (src == null) { Log.Warn("MainMenuButton: no button to copy"); return; }

                var go = UnityEngine.Object.Instantiate(src.gameObject, src.transform.parent);
                go.name = Name;
                go.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
                var btn = go.GetComponent<Button>();
                // Inspector listeners are persistent; only a new event drops them.
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener(CoopPanel.Open);

                foreach (var lbl in go.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (lbl is AutoLocalizedTextMeshProUGUI auto)
                    {
                        AccessTools.Field(typeof(AutoLocalizedTextMeshProUGUI), "localizeText").SetValue(auto, false);
                        auto.text = "Co-op";
                    }
                    else lbl.text = "Co-op";
                }
                Log.Info($"MainMenuButton: added after '{src.name}'");
            }
            catch (Exception e) { Guard.Report("MainMenuButton", e); }
        }
    }
}
