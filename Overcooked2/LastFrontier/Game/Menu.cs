using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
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
    /// items (a copy of its Load Game item). It has its own three campaign slots (FrontierStore.Slot),
    /// never the game's save slots that Story and DIY levels share: pick a slot, then Continue or New
    /// campaign (or Start on an empty one), and the one-world level starts the way the DIY loader starts
    /// a level once its slot dialog is done, locally or as the online host, on an empty game session.
    /// </summary>
    [HarmonyPatch(typeof(FrontendCampaignTabOptions), "Show")]
    internal static class MainMenuEntry
    {
        private const string Name = "LastFrontier_Mode";
        private const string FirstScene = Frontier.WorldScene;

        private static void Postfix(FrontendCampaignTabOptions __instance)
        {
            try
            {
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
                T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
                if (dialog == null) return;
                var lines = new System.Text.StringBuilder();
                for (int slot = 1; slot <= FrontierStore.Slots; slot++)
                    lines.Append(slot > 1 ? "\n" : "").Append(Lang.F("Slot {0}: {1}", "Ô {0}: {1}", slot, Describe(slot)));
                dialog.Initialize(Caps(Lang.T("Last Frontier", "Last Frontier")), lines.ToString(),
                    Quote(SlotName(1)), Quote(SlotName(2)), Quote(SlotName(3)),
                    T17DialogBox.Symbols.Unassigned, false, false);
                // The dialog has three buttons and no Back of its own: the next one (Continue / Start) has Back.
                dialog.OnConfirm = delegate { Slot(1); };
                dialog.OnDecline = delegate { Slot(2); };
                dialog.OnCancel = delegate { Slot(3); };
                dialog.Show();
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.Clicked", e);
            }
        }

        private static string SlotName(int slot) { return Lang.F("Slot {0}", "Ô {0}", slot); }

        private static string Describe(int slot)
        {
            if (!FrontierStore.Exists(slot)) return Lang.T("empty", "trống");
            World w = FrontierStore.Peek(slot);
            if (w == null) return Lang.T("cannot be read", "không đọc được");
            return Lang.F("day {0}, chapter {1}, {2} coins", "ngày {0}, chương {1}, {2} xu", Sim.Day(w), w.chapter, w.coins);
        }

        /// <summary>A slot picked: Continue or New campaign on a campaign, Start on an empty slot; Back closes.</summary>
        internal static void Slot(int slot)
        {
            try
            {
                if (slot != FrontierStore.Slot) Frontier.DropCarry();   // the world kept in memory belongs to the other slot
                FrontierStore.Slot = slot;
                T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
                if (dialog == null) return;
                string title = Caps(Lang.T("Last Frontier", "Last Frontier") + " - " + SlotName(slot));
                if (!FrontierStore.Exists())
                {
                    dialog.Initialize(title, Lang.T("Start a new campaign in this slot?", "Bắt đầu chiến dịch mới ở ô này?"),
                        Quote(Lang.T("Start", "Bắt đầu")), null, Quote(Lang.T("Back", "Quay lại")),
                        T17DialogBox.Symbols.Unassigned, false, false);
                    dialog.OnConfirm = delegate { Start(); };
                }
                else
                {
                    dialog.Initialize(title,
                        Lang.T("Continue your campaign, or start a new one? The old one is kept in a backup folder.",
                            "Chơi tiếp chiến dịch, hay bắt đầu chiến dịch mới? Chiến dịch cũ được giữ trong thư mục sao lưu."),
                        Quote(Lang.T("Continue", "Chơi tiếp")), Quote(Lang.T("New campaign", "Chiến dịch mới")), Quote(Lang.T("Back", "Quay lại")),
                        T17DialogBox.Symbols.Unassigned, false, false);
                    dialog.OnConfirm = delegate { Start(); };
                    dialog.OnDecline = delegate { Frontier.DropCarry(); if (FrontierStore.Archive() != null) Start(); };
                }
                dialog.Show();
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.Slot", e);
            }
        }

        /// <summary>What the DIY loader does once its slot dialog has loaded a slot
        /// (Patch.SaveSlotElement_ServerLoadCampaign_Patch), but on an empty game session (slot -1, as the
        /// probe's LOAD), so no Story or DIY save slot is read or written.</summary>
        internal static void Start()
        {
            try
            {
                Type mgr = AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager");
                MethodInfo empty = mgr != null ? AccessTools.Method(mgr, "StartEmptySession") : null;
                MethodInfo load = mgr != null ? AccessTools.Method(mgr, "LoadLevelServer") : null;
                PropertyInfo ready = mgr != null ? AccessTools.Property(mgr, "IsInitialized") : null;
                if (empty == null || load == null || ready == null) throw new MissingMemberException("OC2DIYLevel level start");
                if (!(bool)ready.GetValue(null, null))
                {
                    Plugin.Log.LogWarning("Last Frontier: the DIY level loader is not ready yet; try again in a moment.");
                    return;
                }
                empty.Invoke(null, new object[] { -1 });
                load.Invoke(null, new object[] { FirstScene });
                if (T17FrontendFlow.Instance != null) T17FrontendFlow.Instance.HideWaitingForPlayers();
            }
            catch (Exception e)
            {
                Plugin.Fail("Menu.Start", e);
            }
        }

        /// <summary>Whether the DIY pack has our level set (its <c>levels\&lt;set&gt;\s_lf_world</c>). Without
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
