using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.GUI;
using CS.GUI.Settings;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using GUISettings = CS.GUI.Settings.GUISettings;

namespace RelayCoop
{
    // Settings > Co-op: how the windows of the players on this PC share the monitors, and who sits where.
    // A fifth tab of the game's Settings window, made of copies of its own tab button and arrow rows.
    // Changes apply at once: the open windows move.
    [HarmonyPatch(typeof(GUISettings), "InitView")]
    internal static class CoopSettingsPatch
    {
        private static readonly AccessTools.FieldRef<GUISettings, GUIButtonGroup> tabsOf = AccessTools.FieldRefAccess<GUISettings, GUIButtonGroup>("tabs");
        private static readonly AccessTools.FieldRef<GUISettings, GUISettingsContent[]> pagesOf = AccessTools.FieldRefAccess<GUISettings, GUISettingsContent[]>("tabsContent");
        private static readonly AccessTools.FieldRef<GUIButtonGroup, List<GUISelectionAnimatorLocker>> buttonsOf = AccessTools.FieldRefAccess<GUIButtonGroup, List<GUISelectionAnimatorLocker>>("buttons");
        private static readonly AccessTools.FieldRef<GUIButtonGroup, bool> initializedOf = AccessTools.FieldRefAccess<GUIButtonGroup, bool>("initialized");
        private static readonly AccessTools.FieldRef<GUISettingsVideo, GUISettingsArrows> fullscreenOf = AccessTools.FieldRefAccess<GUISettingsVideo, GUISettingsArrows>("fullscreenSwitcher");

        // Before GUISettings hooks its tab buttons up, so the new one gets the same listener.
        static void Prefix(GUISettings __instance)
        {
            if (LocalCoop.IsGuest) return;   // the other windows on this PC follow Player 1's layout
            try
            {
                GUIButtonGroup tabs = tabsOf(__instance);
                List<GUISelectionAnimatorLocker> buttons = buttonsOf(tabs);
                GUISettingsVideo video = __instance.VideoSettings;
                GUISettingsArrows row = video != null ? fullscreenOf(video) : null;
                if (buttons == null || buttons.Count == 0 || row == null) { Log.Warn("Settings: no tab or row to copy for the Co-op tab"); return; }

                GUISelectionAnimatorLocker last = buttons[buttons.Count - 1];
                var tab = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent);
                tab.name = "Co-op";
                tab.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
                foreach (var t in tab.GetComponentsInChildren<AutoLocalizedText>(true)) t.text = CoopSettingsTab.Key("Co-op");
                buttons.Add(tab.GetComponent<GUISelectionAnimatorLocker>());
                initializedOf(tabs) = false;   // its Init wires every button again, the new one included
                AccessTools.Method(typeof(GUIButtonGroup), "CheckInit").Invoke(tabs, null);

                var page = new GameObject("Co-op", typeof(RectTransform));
                page.SetActive(false);
                page.transform.SetParent(video.transform.parent, false);
                page.transform.SetSiblingIndex(video.transform.GetSiblingIndex() + 1);
                var rt = (RectTransform)page.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var content = page.AddComponent<CoopSettingsTab>();
                content.Template = row;
                content.LeftX = (video.transform.Find("Left Column") as RectTransform)?.anchoredPosition.x ?? 374f;
                pagesOf(__instance) = pagesOf(__instance).Concat(new GUISettingsContent[] { content }).ToArray();
            }
            catch (Exception e) { Guard.Report("CoopSettings", e); }
        }
    }

    internal sealed class CoopSettingsTab : GUISettingsContent
    {
        private static readonly MethodInfo clearBars = AccessTools.Method(typeof(GUISettingsArrows), "ClearBars");
        private static readonly MethodInfo initBars = AccessTools.Method(typeof(GUISettingsArrows), "InitBars");
        private static readonly AccessTools.FieldRef<GUISettingsArrows, bool> setDefaultOf = AccessTools.FieldRefAccess<GUISettingsArrows, bool>("setDefaultValue");

        internal GUISettingsArrows Template;   // the Video tab's Fullscreen row
        internal float LeftX;
        private GUISettingsArrows mode, split;
        private readonly List<GUISettingsArrows> playerRows = new();
        private bool refreshing;
        private string shown;

        /// <summary>A localization key that reads as <paramref name="text"/> (the game shows "---" for unknown keys).</summary>
        internal static string Key(string text)
        {
            string key = "relaycoop_" + text;
            Localization.ReplaceKey(key, text);
            return key;
        }

        protected override void InitView()
        {
            base.InitView();
            var right = Column(((RectTransform)Template.transform.parent).anchoredPosition.x);
            var left = Column(LeftX);
            mode = Row(left, "Co-op screens", v => Apply(() =>
            {
                var want = v == 1 ? WindowLayout.Mode.SplitScreen : WindowLayout.Mode.Auto;
                if (LocalCoop.Layout.Value != want) LocalCoop.Layout.Value = want;
            }));
            split = Row(left, "Two on a screen", v => Apply(() =>
            {
                var want = v == 1 ? WindowLayout.Split.Stacked : WindowLayout.Split.SideBySide;
                if (LocalCoop.SplitDirection.Value != want) LocalCoop.SplitDirection.Value = want;
            }));
            for (int p = 1; p <= 4; p++)
            {
                int player = p;
                playerRows.Add(Row(right, "Player " + p, v => Apply(() => Place(player, v))));
            }
            Refresh();
        }

        protected override void Update()
        {
            base.Update();
            // Players come and go, monitors get plugged in.
            if (Time.frameCount % 30 == 0 && Signature() != shown) Refresh();
        }

        public override void ResetToDefault() => Apply(() =>
        {
            LocalCoop.Layout.Value = WindowLayout.Mode.Auto;
            LocalCoop.SplitDirection.Value = WindowLayout.Split.SideBySide;
            LocalCoop.PlayerMonitors.Value = "";
            LocalCoop.PlayerOrder.Value = "";
        });

        /// <summary>The players with a row: those on this PC now, or Players 1 and 2 to set up before anyone joins.</summary>
        private static List<int> RowPlayers() => Launcher.HasGuests ? Launcher.Players : new List<int> { 1, 2 };

        private static string Signature() => string.Join(",", RowPlayers()) + "|" + WindowLayout.MonitorCount();

        private static void Place(int player, int value)
        {
            if (WindowLayout.UsesMonitors)
            {
                if (WindowLayout.MonitorOf(player) != value) WindowLayout.SetMonitor(player, value);
            }
            else
            {
                var players = RowPlayers();
                if (WindowLayout.PositionOf(player, players) != value) WindowLayout.SetPosition(player, value, players);
            }
        }

        // Every row reports its value whenever it is redrawn, also when we set it: only the player's own changes count.
        private void Apply(Action change)
        {
            if (refreshing) return;
            Guard.Run("CoopSettings", () =>
            {
                change();
                if (Launcher.HasGuests) Launcher.WriteLayout();
                Refresh();
            });
        }

        private void Refresh()
        {
            refreshing = true;
            try
            {
                Set(mode, new[] { "A monitor each", "Split screen" }, LocalCoop.Layout.Value == WindowLayout.Mode.SplitScreen ? 1 : 0);
                mode.interactable = WindowLayout.MonitorCount() > 1;
                Set(split, new[] { "Side by side", "Top / bottom" }, LocalCoop.SplitDirection.Value == WindowLayout.Split.Stacked ? 1 : 0);
                var players = RowPlayers();
                bool byMonitor = WindowLayout.UsesMonitors;
                string[] names = byMonitor ? WindowLayout.MonitorNames() : WindowLayout.PositionNames(players.Count);
                for (int i = 0; i < playerRows.Count; i++)
                {
                    int p = i + 1;
                    bool on = players.Contains(p);
                    playerRows[i].gameObject.SetActive(on);
                    if (on) Set(playerRows[i], names, byMonitor ? WindowLayout.MonitorOf(p) : WindowLayout.PositionOf(p, players));
                }
                shown = Signature();
            }
            finally { refreshing = false; }
        }

        private static void Set(GUISettingsArrows row, string[] texts, int value)
        {
            string[] keys = texts.Select(Key).ToArray();
            if (row.TextValues == null || !row.TextValues.SequenceEqual(keys))
            {
                row.TextValues = keys;
                clearBars.Invoke(row, null);   // one bar per option
                initBars.Invoke(row, null);
            }
            row.Value = Mathf.Clamp(value, 0, keys.Length - 1);
            row.UpdateValue();
        }

        // An empty copy of the Video tab's column, at the same height.
        private Transform Column(float x)
        {
            var col = Instantiate(Template.transform.parent.gameObject, transform);
            col.name = "Co-op Column";
            foreach (Transform child in col.transform.Cast<Transform>().ToList()) DestroyImmediate(child.gameObject);
            var rt = (RectTransform)col.transform;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            return col.transform;
        }

        private GUISettingsArrows Row(Transform column, string name, Action<int> onChange)
        {
            var go = Instantiate(Template.gameObject, column);
            go.name = name;
            var label = go.transform.Find("Name Text")?.GetComponent<AutoLocalizedText>();
            if (label != null) label.text = Key(name);
            var row = go.GetComponent<GUISettingsArrows>();
            setDefaultOf(row) = false;   // its Awake would put the Fullscreen default back
            var nav = row.navigation;
            nav.mode = Navigation.Mode.Automatic;   // the copy's links point into the Video tab
            row.navigation = nav;
            row.ValueChanged += onChange;
            return row;
        }
    }
}
