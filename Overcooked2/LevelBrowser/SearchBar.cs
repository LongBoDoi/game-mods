using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LevelBrowser
{
    // OC2DIYLevelSearchTool's search bar over the set list: it is drawn at the size of the menu's
    // version label, so it covers the top of the grid, and it types every key pressed in the menu
    // into the query even when the field is not selected. Here it is shrunk to its top-right
    // corner of the panel, above the grid, and only takes keys (and the IME) while the field is selected.
    internal static class SearchBar
    {
        private const float Scale = 0.75f;
        private static FieldInfo rowField;
        private static FieldInfo inputField;
        private static FieldInfo modeListField;
        private static FieldInfo menuField;
        private static MethodInfo restoreIme;

        internal static void Apply(Harmony harmony)
        {
            Type panel = AccessTools.TypeByName("OC2DIYLevelSearchTool.SearchPanel");
            if (panel == null) return;
            rowField = AccessTools.Field(panel, "row");
            inputField = AccessTools.Field(panel, "input");
            modeListField = AccessTools.Field(panel, "modeList");
            menuField = AccessTools.Field(panel, "menu");
            restoreIme = AccessTools.Method(panel, "RestoreIme");
            MethodInfo build = AccessTools.Method(panel, "Build");
            MethodInfo capture = AccessTools.Method(panel, "CaptureKeyboard");
            MethodInfo enableIme = AccessTools.Method(panel, "EnableIme");
            if (rowField == null || inputField == null || restoreIme == null || build == null || capture == null || enableIme == null)
            {
                Plugin.Log.LogWarning("OC2DIYLevelSearchTool đã đổi; giữ nguyên thanh tìm kiếm của nó.");
                return;
            }
            harmony.Patch(build, postfix: new HarmonyMethod(typeof(SearchBar), "Shrink"));
            harmony.Patch(capture, prefix: new HarmonyMethod(typeof(SearchBar), "SkipCapture"));
            harmony.Patch(enableIme, prefix: new HarmonyMethod(typeof(SearchBar), "ImeOnlyWhenFocused"));
        }

        private static void Shrink(object __instance)
        {
            RectTransform row = rowField.GetValue(__instance) as RectTransform;
            if (row == null) return;
            Vector3[] corners = new Vector3[4];
            row.GetWorldCorners(corners);
            Vector3 topRight = corners[2];
            // The row takes the version label's height, a few times its text: cut it to one line of text.
            InputField input = inputField.GetValue(__instance) as InputField;
            Text text = input != null ? input.textComponent : null;
            if (text != null && row.rect.height > text.fontSize * 2f + 6f)
            {
                float height = text.fontSize * 2f + 6f;
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                // The mode drop-down under the bar was sized to four of the old rows.
                GameObject list = modeListField != null ? modeListField.GetValue(__instance) as GameObject : null;
                if (list != null)
                {
                    var listRect = (RectTransform)list.transform;
                    listRect.sizeDelta = new Vector2(listRect.sizeDelta.x, height * 4f);
                }
            }
            row.localScale = new Vector3(row.localScale.x * Scale, row.localScale.y * Scale, row.localScale.z);
            row.GetWorldCorners(corners);
            Vector3 shift = topRight - corners[2];
            // Down into the panel, just above the grid: the corner it came from is on the panel's top
            // border, where an online session's voice chat list is drawn too.
            FrontendOptionsMenu menu = menuField != null ? menuField.GetValue(__instance) as FrontendOptionsMenu : null;
            RectTransform grid = menu != null ? menu.transform.Find("SettingsBody/ContentPC") as RectTransform : null;
            if (grid != null)
            {
                Vector3[] gridCorners = new Vector3[4];
                grid.GetWorldCorners(gridCorners);
                shift.y = gridCorners[1].y + 0.3f * (corners[1].y - corners[0].y) - corners[0].y;
            }
            row.position += shift;
        }

        private static bool Focused(object panel)
        {
            InputField input = inputField.GetValue(panel) as InputField;
            EventSystem events = EventSystem.current;
            return input != null && events != null && events.currentSelectedGameObject == input.gameObject;
        }

        // The tool calls CaptureKeyboard only while the field is not selected: that is the typing to skip.
        private static bool SkipCapture()
        {
            return false;
        }

        private static bool ImeOnlyWhenFocused(object __instance)
        {
            if (Focused(__instance)) return true;
            restoreIme.Invoke(__instance, null);
            return false;
        }
    }
}
