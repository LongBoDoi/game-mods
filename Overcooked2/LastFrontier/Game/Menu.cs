using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.Game
{
    /// <summary>Last Frontier is its own mode, so its level set stays out of the DIY loader's More Levels
    /// list: its button is never built. Hiding a built one did not hold, as list mods (the sorting /
    /// search ones) turn every row back on. The loader and those mods all accept a null button.</summary>
    [HarmonyPatch]
    internal static class HideFromMoreLevels
    {
        private static MethodBase Target()
        {
            Type ui = AccessTools.TypeByName("OC2DIYLevel.DIYLevelEntryUI");
            return ui != null ? AccessTools.Method(ui, "AddLevelSetButton") : null;
        }

        private static bool Prepare() { return Target() != null; }

        private static MethodBase TargetMethod() { return Target(); }

        private static bool Prefix(object __0)
        {
            try
            {
                return !Ours(__0);
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.HideFromMoreLevels", e);
                return true;
            }
        }

        /// <summary>A LevelSetInfoSO whose levels are Frontier scenes.</summary>
        internal static bool Ours(object set)
        {
            var levels = set != null ? Traverse.Create(set).Field("levelInfos").GetValue() as IEnumerable : null;
            if (levels == null) return false;
            foreach (object level in levels)
            {
                string scene = level != null ? Traverse.Create(level).Field("sceneName").GetValue() as string : null;
                if (scene != null && scene.StartsWith(Frontier.ScenePrefix, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// The mode's entry on the main menu: LAST FRONTIER in the Story tab's list, under the game's own
    /// items (a copy of its Load Game item). With a campaign on disk it asks Continue or New campaign;
    /// then the game's save-slot dialog opens exactly as for a DIY level (the DIY loader starts the
    /// Homestead once a slot is picked, locally or as the online host).
    /// </summary>
    [HarmonyPatch(typeof(FrontendCampaignTabOptions), "Show")]
    internal static class MainMenuEntry
    {
        private const string Name = "LastFrontier_Mode";
        private const string FirstScene = "s_lf_homestead";

        private static FrontendCampaignTabOptions s_tab;

        private static void Postfix(FrontendCampaignTabOptions __instance)
        {
            try
            {
                s_tab = __instance;
                foreach (Transform list in __instance.transform)
                {
                    Button load = LoadGame(list);
                    if (load == null) continue;
                    Transform mine = list.Find(Name);
                    if (mine == null) mine = Add(load);
                    var text = mine.GetComponentInChildren<T17Text>(true);
                    if (text != null) text.SetNonLocalizedText(Label());
                    Relink(list);
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.MainMenuEntry", e);
            }
        }

        internal static string Label() { return Lang.T("LAST FRONTIER", "LAST FRONTIER"); }

        private static Button LoadGame(Transform list)
        {
            foreach (Transform child in list)
            {
                var b = child.GetComponent<Button>();
                if (b == null) continue;
                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                    if (b.onClick.GetPersistentMethodName(i) == "OnLoadGameClicked") return b;
            }
            return null;
        }

        private static Transform Add(Button load)
        {
            Transform list = load.transform.parent;
            GameObject copy = UnityEngine.Object.Instantiate(load.gameObject, list, false);
            copy.name = Name;
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();   // drops the copied Load Game call
            button.onClick.AddListener(Clicked);
            // Last of the items, before the ticket number at the bottom of the paper.
            int last = 0;
            for (int i = 0; i < list.childCount; i++)
                if (list.GetChild(i) != copy.transform && list.GetChild(i).GetComponent<Button>() != null) last = i;
            copy.transform.SetSiblingIndex(last + 1);
            // The paper has a fixed height: grow it by one item, keeping its top edge where it hangs.
            var paper = list as RectTransform;
            var layout = list.GetComponent<VerticalLayoutGroup>();
            if (paper != null)
            {
                float grow = ((RectTransform)load.transform).rect.height + (layout != null ? layout.spacing : 0f);
                paper.sizeDelta = new Vector2(paper.sizeDelta.x, paper.sizeDelta.y + grow);
                paper.anchoredPosition = new Vector2(paper.anchoredPosition.x, paper.anchoredPosition.y - grow * (1f - paper.pivot.y));
                // The ticket number at the bottom is placed by hand (it ignores the layout): down by the same.
                foreach (Transform child in list)
                {
                    var free = child.GetComponent<LayoutElement>();
                    var rt = child as RectTransform;
                    if (free != null && free.ignoreLayout && rt != null)
                        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y - grow);
                }
            }
            return copy.transform;
        }

        /// <summary>Up/down through the list's items in order; links that left the list (to the tabs) stay.</summary>
        private static void Relink(Transform list)
        {
            var items = new List<Selectable>();
            foreach (Transform child in list)
            {
                var s = child.GetComponent<Selectable>();
                if (s != null && child.gameObject.activeSelf) items.Add(s);
            }
            if (items.Count == 0) return;
            Selectable outUp = null, outDown = null;
            foreach (Selectable s in items)
            {
                Navigation n = s.navigation;
                if (n.selectOnUp != null && !items.Contains(n.selectOnUp)) outUp = n.selectOnUp;
                if (n.selectOnDown != null && !items.Contains(n.selectOnDown)) outDown = n.selectOnDown;
            }
            for (int i = 0; i < items.Count; i++)
            {
                Navigation n = items[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = i > 0 ? items[i - 1] : outUp;
                n.selectOnDown = i < items.Count - 1 ? items[i + 1] : outDown;
                items[i].navigation = n;
            }
        }

        private static void Clicked()
        {
            try
            {
                if (!ScenesInstalled()) { MissingScenes(); return; }
                if (!FrontierStore.Exists()) { PickSlot(); return; }
                T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
                if (dialog == null) { PickSlot(); return; }
                dialog.Initialize(Caps(Lang.T("Last Frontier", "Last Frontier")),
                    Lang.T("Continue your campaign, or start a new one? The old one is kept in a backup folder.",
                        "Chơi tiếp chiến dịch, hay bắt đầu chiến dịch mới? Chiến dịch cũ được giữ trong thư mục sao lưu."),
                    Quote(Lang.T("Continue", "Chơi tiếp")), Quote(Lang.T("New campaign", "Chiến dịch mới")), Quote(Lang.T("Back", "Quay lại")),
                    T17DialogBox.Symbols.Unassigned, false, false);
                dialog.OnConfirm = delegate { PickSlot(); };
                dialog.OnDecline = delegate { Frontier.DropCarry(); if (FrontierStore.Archive() != null) PickSlot(); };
                dialog.Show();
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.Clicked", e);
            }
        }

        /// <summary>What the DIY loader's own level list does (DIYLevelEntryUI.OnLevelSelected), with the
        /// Story tab as the dialog's parent so Back returns there.</summary>
        internal static void PickSlot()
        {
            Type mgr = AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager");
            Type ui = AccessTools.TypeByName("OC2DIYLevel.DIYLevelEntryUI");
            var dlc = mgr != null ? AccessTools.Field(mgr, "diyDLCFrontendData").GetValue(null) as DLCFrontendData : null;
            FieldInfo selected = ui != null ? AccessTools.Field(ui, "selectedLevel") : null;
            if (dlc == null || selected == null || s_tab == null) throw new MissingMemberException("OC2DIYLevel level start");
            var dialog = GameObjectUtils.RequireComponentRecursive<SelectSaveDialog>(T17FrontendFlow.Instance.gameObject);
            dialog.Mode = SaveDialogMode.LoadGame;
            dialog.DLC = dlc.m_DLCID;
            selected.SetValue(null, FirstScene);
            dialog.Show(s_tab.CurrentGamepadUser, s_tab, null, false);
        }

        /// <summary>Whether the DIY pack has our level set (its <c>levels\&lt;set&gt;\s_lf_homestead</c>). Without
        /// it the slot dialog still opens, but the load after the slot fails inside the loader and nothing
        /// happens. True when the pack's folder cannot be found, so an unusual layout is never blocked.</summary>
        internal static bool ScenesInstalled()
        {
            try
            {
                Type mgr = AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager");
                string dll = mgr != null ? mgr.Assembly.Location : null;
                if (string.IsNullOrEmpty(dll)) return true;
                string levels = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dll), "levels");
                if (!System.IO.Directory.Exists(levels)) return true;
                foreach (string set in System.IO.Directory.GetDirectories(levels))
                    if (System.IO.File.Exists(System.IO.Path.Combine(set, FirstScene))) return true;
                Plugin.Log.LogWarning("Last Frontier: " + FirstScene + " is not in any level set under " + levels
                    + "; reinstall LastFrontier (installer or Mod Updater) to add its scenes.");
                return false;
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.ScenesInstalled", e);
                return true;
            }
        }

        private static void MissingScenes()
        {
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog == null) return;
            dialog.Initialize(Caps(Lang.T("Last Frontier", "Last Frontier")),
                Lang.T("Last Frontier's scenes are not installed. Install LastFrontier again with the installer or Mod Updater, then restart the game.",
                    "Chưa cài các màn chơi của Last Frontier. Hãy cài lại LastFrontier bằng trình cài đặt hoặc Mod Updater, rồi khởi động lại trò chơi."),
                Quote(Lang.T("Back", "Quay lại")), null, null,
                T17DialogBox.Symbols.Unassigned, false, false);
            dialog.Show();
        }

        private static string Caps(string text) { return text.ToUpper(CultureInfo.InvariantCulture); }

        private static string Quote(string text) { return "\"" + Caps(text) + "\""; }
    }
}
