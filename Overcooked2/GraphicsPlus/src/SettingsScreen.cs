using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// Puts Graphics Plus in Settings → Game Settings: an ADVANCED GRAPHICS row right after the
    /// game's own Quality row, which opens a screen of its own with every setting, the way the
    /// Screen Area Adjustment row opens its screen. The row is a copy of that one (a plain
    /// clickable row), the screen a copy of Game Settings itself, so both look, sound and navigate
    /// like the game's. Both are added before the list first sets itself up, so the list knows the
    /// row like its own.
    ///
    /// Patched in <see cref="Plugin"/> (T17ScrollView.SingleTimeInitialize, prefix).
    /// </summary>
    internal static class SettingsScreen
    {
        internal const string RowName = MenuRows.Prefix + "Open";
        internal const string ScreenName = MenuRows.Prefix + "SettingsScreen";

        internal static string Title { get { return Lang.T("Advanced Graphics", "Đồ họa nâng cao"); } }

        internal static void Prefix(T17ScrollView __instance)
        {
            try { Add(__instance); }
            catch (Exception error) { Plugin.Log.LogError("Could not add Graphics Plus to Game Settings: " + error); }
        }

        private static void Add(T17ScrollView scroll)
        {
            FrontendOptionsMenu menu = PauseScreen.Parent<FrontendOptionsMenu>(scroll.transform);
            if (menu == null || menu.m_ScrollView != scroll) return;
            RectTransform content = scroll.m_ContentParent;
            if (content == null || content.Find(RowName) != null) return;
            Transform resolution = content.Find("Resolution");
            if (resolution == null) return;   // another screen reusing the options menu
            MenuRows.EnsurePausePool(resolution);

            Transform adjuster = content.Find("ScreenAdjuster");
            if (adjuster == null || adjuster.GetComponent<T17Button>() == null)
            {
                Plugin.Log.LogWarning("Game Settings has no Screen Area Adjustment row to copy; no Advanced Graphics row.");
                return;
            }

            AdvancedMenu screen = AdvancedMenu.Create(menu, resolution, adjuster);

            // The game's Quality row gets Highest and Custom (see Presets).
            Transform qualityRow = content.Find("Quality");
            if (qualityRow != null) MenuRows.Take(qualityRow, QualityChoice.Instance);
            else Plugin.Log.LogWarning("Game Settings has no Quality row; no Highest or Custom there.");

            var holder = new GameObject(MenuRows.Prefix + "Build");
            holder.SetActive(false);
            try
            {
                GameObject row = UnityEngine.Object.Instantiate(adjuster.gameObject, holder.transform, false);
                row.name = RowName;
                row.SetActive(true);
                T17Button click = row.GetComponent<T17Button>();
                click.onClick = new Button.ButtonClickedEvent();   // drop the copied "open Screen Area Adjustment"
                click.onClick.AddListener(delegate { screen.Open(menu); });
                Transform title = row.transform.Find("Title");
                MenuRows.Label(title != null ? title.GetComponent<T17Text>() : row.GetComponentInChildren<T17Text>(true),
                    delegate { return Title; });

                Transform quality = content.Find("Quality");
                row.transform.SetParent(content, false);
                row.transform.SetSiblingIndex(quality != null ? quality.GetSiblingIndex() + 1 : content.childCount - 1);
            }
            finally { UnityEngine.Object.Destroy(holder); }
            Plugin.Log.LogInfo("Graphics Plus added to Settings → Game Settings.");
        }
    }

    /// <summary>
    /// The Advanced Graphics screen of the main menu's Settings. Takes the place of the options
    /// menu's own script on a copy of Game Settings, keeping its look, list and Save/Cancel
    /// buttons, with the settings rows in its list. It opens over Game Settings the way the game
    /// opens a screen from another, and Back returns there, on the Advanced Graphics row.
    ///
    /// Settings apply as they are changed. Save and Back keep them; Cancel puts back what they were
    /// when the screen opened.
    /// </summary>
    internal sealed class AdvancedMenu : FrontendMenuBehaviour
    {
        private static readonly FieldInfo UserField = AccessTools.Field(typeof(BaseMenuBehaviour), "m_CurrentGamepadUser");

        private T17ScrollView scroll;
        private T17Button confirm;
        private T17Button cancel;
        private T17Text header;
        private readonly List<Selectable> rows = new List<Selectable>();
        private object[] snapshot;

        /// <summary>Copies <paramref name="options"/> (Game Settings) next to it and turns the copy
        /// into this screen, with rows copied from <paramref name="resolution"/>. Nothing of the
        /// copy wakes before it is set up.</summary>
        internal static AdvancedMenu Create(FrontendOptionsMenu options, Transform resolution, Transform buttonRow)
        {
            var holder = new GameObject(MenuRows.Prefix + "Build");
            holder.SetActive(false);
            try
            {
                GameObject copy = Instantiate(options.gameObject, holder.transform, false);
                copy.name = SettingsScreen.ScreenName;
                copy.SetActive(false);
                FrontendOptionsMenu original = copy.GetComponent<FrontendOptionsMenu>();

                AdvancedMenu menu = copy.AddComponent<AdvancedMenu>();
                foreach (Type type in new[] { typeof(BaseMenuBehaviour), typeof(FrontendMenuBehaviour) })
                    foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!typeof(Delegate).IsAssignableFrom(field.FieldType)) field.SetValue(menu, field.GetValue(original));
                menu.m_bShouldBlockParentCancelHandler = true;   // Back closes this screen, not Game Settings too
                menu.scroll = original.m_ScrollView;
                foreach (T17Button button in copy.GetComponentsInChildren<T17Button>(true))
                {
                    string method = button.onClick.GetPersistentEventCount() > 0 ? button.onClick.GetPersistentMethodName(0) : null;
                    if (method == "SaveAndClose") menu.confirm = button;
                    else if (method == "OnCancelClicked") menu.cancel = button;
                }
                DestroyImmediate(original);
                if (menu.scroll == null || menu.scroll.m_ContentParent == null || menu.confirm == null || menu.cancel == null)
                    throw new MissingMemberException("Game Settings has no list or no Save/Cancel buttons");

                // Rows only for the PC list; the console one stays off.
                Transform console = copy.transform.Find("SettingsBody/ContentConsole");
                if (console != null) DestroyImmediate(console.gameObject);
                RectTransform list = menu.scroll.m_ContentParent;
                for (int i = list.childCount - 1; i >= 0; i--) DestroyImmediate(list.GetChild(i).gameObject);
                GameObject bench = BenchmarkRow.Build(buttonRow, holder.transform, MenuRows.RowFont(resolution));
                if (bench != null)
                {
                    bench.transform.SetParent(list, false);
                    menu.rows.Add(bench.GetComponent<Selectable>());
                }
                foreach (MenuChoice choice in MenuChoice.All)
                {
                    MenuChoice each = choice;
                    GameObject row = MenuRows.Build(resolution, each, delegate { return each.Title; }, holder.transform);
                    row.transform.SetParent(list, false);
                    menu.rows.Add(row.GetComponent<Selectable>());
                }
                menu.m_BorderSelectables.selectOnUp = menu.rows[0];
                Func<GameObject> selected = delegate { return menu.m_CachedEventSystem != null ? menu.m_CachedEventSystem.currentSelectedGameObject : null; };
                PreviewPanel.Attach((RectTransform)menu.scroll.transform, list, MenuRows.RowFont(menu.rows[0]), selected);
                ListFollow.Attach(menu.scroll, list, selected);

                menu.confirm.onClick = new Button.ButtonClickedEvent();
                menu.confirm.onClick.AddListener(menu.Keep);
                menu.cancel.onClick = new Button.ButtonClickedEvent();
                menu.cancel.onClick.AddListener(menu.Revert);
                NavigateOnUICancel back = copy.GetComponent<NavigateOnUICancel>();
                if (back != null)
                {
                    back.m_DoThisOnUICancel = new UnityEvent();
                    back.m_DoThisOnUICancel.AddListener(menu.Keep);
                }

                Transform headerBacker = copy.transform.Find("SettingsBody/HeaderBacker");
                menu.header = headerBacker != null ? headerBacker.GetComponentInChildren<T17Text>(true) : null;
                MenuRows.FitHeader(menu.header);
                MenuRows.Label(menu.header, delegate { return SettingsScreen.Title.ToUpperInvariant(); });
                // Game Settings fills in the build number itself; this copy has nothing to show there.
                foreach (T17Text text in copy.GetComponentsInChildren<T17Text>(true))
                    if (text.name == "VersionNumber") text.gameObject.SetActive(false);

                // The root menu keeps a stack of open screens for Back; join it like its own do.
                FrontendRootMenu root = PauseScreen.Parent<FrontendRootMenu>(options.transform);
                MethodInfo onShow = AccessTools.Method(typeof(FrontendRootMenu), "OnMenuShow");
                MethodInfo onHide = AccessTools.Method(typeof(FrontendRootMenu), "OnMenuHide");
                if (root != null && onShow != null && onHide != null)
                {
                    menu.OnShow = (BaseMenuBehaviourEvent)Delegate.Combine(menu.OnShow,
                        Delegate.CreateDelegate(typeof(BaseMenuBehaviourEvent), root, onShow));
                    menu.OnHide = (BaseMenuBehaviourEvent)Delegate.Combine(menu.OnHide,
                        Delegate.CreateDelegate(typeof(BaseMenuBehaviourEvent), root, onHide));
                }

                copy.transform.SetParent(options.transform.parent, false);
                copy.transform.SetSiblingIndex(options.transform.GetSiblingIndex() + 1);
                return menu;
            }
            finally { Destroy(holder); }
        }

        /// <summary>The Advanced Graphics row: Game Settings makes way for this screen, and comes
        /// back when it closes.</summary>
        internal void Open(FrontendOptionsMenu options)
        {
            try
            {
                var user = UserField.GetValue(options) as GamepadUser;
                Show(user, options, options.gameObject, true);
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (open): " + error); }
        }

        public override bool Show(GamepadUser currentGamer, BaseMenuBehaviour parent, GameObject invoker, bool hideInvoker = false)
        {
            // As Game Settings does: its list is a menu of its own, shown with it.
            if (scroll != null) scroll.Show(currentGamer, parent, null, false);
            if (!base.Show(currentGamer, parent, invoker, hideInvoker)) return false;
            try
            {
                snapshot = MenuChoice.Snapshot();
                MenuRows.SyncAll();
                Link();
                if (rows.Count > 0 && m_CachedEventSystem != null)
                {
                    m_CachedEventSystem.SetSelectedGameObject(rows[0].gameObject);
                    scroll.ResetPosition();
                }
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (show): " + error); }
            return true;
        }

        public override bool Hide(bool restoreInvokerState = true, bool isTabSwitch = false)
        {
            if (scroll != null) scroll.Hide(restoreInvokerState, isTabSwitch);
            return base.Hide(restoreInvokerState, isTabSwitch);
        }

        /// <summary>The list links its rows itself; Save and Cancel go up to the last row.</summary>
        private void Link()
        {
            foreach (Selectable row in rows)
                if (row != null)
                    foreach (T17Button button in row.GetComponentsInChildren<T17Button>(true))
                        button.SetEventSystem(m_CachedEventSystem);
            Selectable last = rows.Count > 0 ? rows[rows.Count - 1] : null;
            if (last == null) return;
            foreach (T17Button button in new[] { confirm, cancel })
            {
                Navigation navigation = button.navigation;
                if (navigation.mode != Navigation.Mode.Explicit) continue;
                navigation.selectOnUp = last;
                button.navigation = navigation;
            }
        }

        /// <summary>Save, and Back: keep the settings as they are now.</summary>
        private void Keep()
        {
            snapshot = null;
            Close();
        }

        /// <summary>Cancel: put back what the settings were when the screen opened.</summary>
        private void Revert()
        {
            if (snapshot != null && MenuChoice.Differs(snapshot)) MenuChoice.Restore(snapshot);
            snapshot = null;
            Close();
        }
    }
}
