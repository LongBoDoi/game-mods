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
    /// A GRAPHICS button in the pause menu inside a level, opening a screen with every Graphics
    /// Plus setting, so they can be changed while the kitchen is in view.
    ///
    /// Both are copies of the game's own pause-menu parts: the button of its Controls button, the
    /// screen of its Mode Settings screen (a scrolling list with Confirm and Cancel), so they look,
    /// sound and navigate like the rest of the menu. The rows are the ones kept by
    /// <see cref="MenuRows"/>, lent to each level. Set up whenever the level's menu scene
    /// ("InGameMenu") loads.
    /// </summary>
    internal static class PauseScreen
    {
        internal const string ButtonName = MenuRows.Prefix + "Button";
        internal const string ScreenName = MenuRows.Prefix + "Screen";

        internal static void Setup()
        {
            foreach (InGamePauseMenu pause in Resources.FindObjectsOfTypeAll<InGamePauseMenu>())
            {
                if (pause == null || pause.gameObject.scene.name == null) continue;
                try { Setup(pause); }
                catch (Exception error) { Plugin.Log.LogError("Could not add Graphics Plus to the pause menu: " + error); }
            }
        }

        private static void Setup(InGamePauseMenu pause)
        {
            if (pause.m_buttons == null) return;
            Transform buttons = pause.m_buttons.transform;
            if (buttons.Find(ButtonName) != null) return;
            if (!MenuRows.PoolReady)
            {
                Plugin.Log.LogWarning("The pause menu has no Graphics Plus button this time: its rows are made in the main menu, which has not been loaded since they were lost.");
                return;
            }
            InGameRootMenu root = Parent<InGameRootMenu>(pause.transform);
            Transform controls = buttons.Find("Controls");
            Transform modeSettings = pause.transform.Find("MenuBodies/InGameModeSettings");
            if (root == null || controls == null || modeSettings == null)
            {
                Plugin.Log.LogWarning("The pause menu is not laid out as expected; no Graphics Plus button. root=" + (root != null)
                    + " Controls=" + (controls != null) + " InGameModeSettings=" + (modeSettings != null));
                return;
            }

            GraphicsMenu screen = GraphicsMenu.Create(modeSettings, root);

            // The button: a copy of Controls, just above Quit (or last).
            GameObject button = UnityEngine.Object.Instantiate(controls.gameObject, buttons, false);
            button.name = ButtonName;
            Transform quit = buttons.Find("Quit");
            button.transform.SetSiblingIndex(quit != null ? quit.GetSiblingIndex() : buttons.childCount - 1);
            T17Button click = button.GetComponent<T17Button>();
            click.onClick = new Button.ButtonClickedEvent();   // drop the copied "open Controls"
            click.onClick.AddListener(delegate { screen.Open(); });
            screen.Invoker = button;
            MenuRows.Label(button.GetComponentInChildren<T17Text>(true), delegate { return Lang.T("Graphics", "Đồ họa"); });
            Plugin.Log.LogInfo("Graphics Plus added to the pause menu.");
        }

        internal static T Parent<T>(Transform from) where T : Component
        {
            for (Transform at = from; at != null; at = at.parent)
            {
                T found = at.GetComponent<T>();
                if (found != null) return found;
            }
            return null;
        }
    }

    /// <summary>
    /// The pause menu's Graphics screen. Takes the place of the Mode Settings screen's own script
    /// on a copy of that screen, keeping its menu set-up (transitions, cancel handling) and
    /// filling its list with the settings rows instead of the mode's switches.
    ///
    /// Settings apply as they are changed, so the kitchen behind shows the result. Confirm and
    /// Back (B / Esc) keep them; Cancel puts back what they were when the screen opened.
    /// </summary>
    internal sealed class GraphicsMenu : InGameMenuBehaviour
    {
        private static readonly FieldInfo ParentField = AccessTools.Field(typeof(InGameModeSettingsBehaviour), "m_elementParent");
        private static readonly FieldInfo ConfirmField = AccessTools.Field(typeof(InGameModeSettingsBehaviour), "m_confirmButton");
        private static readonly FieldInfo CancelField = AccessTools.Field(typeof(InGameModeSettingsBehaviour), "m_cancelButton");
        private static readonly FieldInfo UserField = AccessTools.Field(typeof(BaseMenuBehaviour), "m_CurrentGamepadUser");

        /// <summary>The GRAPHICS button; selected again when the screen closes.</summary>
        internal GameObject Invoker;
        private InGameRootMenu root;
        private T17Button confirm;
        private T17Button cancel;
        private T17Text header;
        private readonly List<Selectable> rows = new List<Selectable>();
        private object[] snapshot;

        /// <summary>Copies <paramref name="modeSettings"/> next to it and turns the copy into this
        /// screen. Nothing of the copy wakes before it is set up.</summary>
        internal static GraphicsMenu Create(Transform modeSettings, InGameRootMenu root)
        {
            var holder = new GameObject(MenuRows.Prefix + "Build");
            holder.SetActive(false);
            try
            {
                GameObject copy = Instantiate(modeSettings.gameObject, holder.transform, false);
                copy.name = PauseScreen.ScreenName;
                copy.SetActive(false);
                InGameModeSettingsBehaviour original = copy.GetComponent<InGameModeSettingsBehaviour>();
                if (original == null) throw new MissingComponentException("InGameModeSettingsBehaviour");

                GraphicsMenu menu = copy.AddComponent<GraphicsMenu>();
                foreach (Type type in new[] { typeof(BaseMenuBehaviour), typeof(InGameMenuBehaviour) })
                    foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        field.SetValue(menu, field.GetValue(original));
                menu.root = root;
                var list = ParentField.GetValue(original) as RectTransform;
                menu.confirm = ConfirmField.GetValue(original) as T17Button;
                menu.cancel = CancelField.GetValue(original) as T17Button;
                DestroyImmediate(original);
                if (list == null || menu.confirm == null || menu.cancel == null)
                    throw new MissingMemberException("The Mode Settings screen has no list or buttons");

                for (int i = list.childCount - 1; i >= 0; i--) DestroyImmediate(list.GetChild(i).gameObject);
                foreach (GameObject row in MenuRows.PausePool)
                {
                    row.transform.SetParent(list, false);
                    row.SetActive(true);
                    menu.rows.Add(row.GetComponent<Selectable>());
                }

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

                T17ScrollView scroll = PauseScreen.Parent<T17ScrollView>(list);   // the copy is inactive: GetComponentInParent would miss it
                Func<GameObject> selected = delegate { return menu.m_CachedEventSystem != null ? menu.m_CachedEventSystem.currentSelectedGameObject : null; };
                if (scroll != null && menu.rows.Count > 0)
                {
                    PreviewPanel.Attach((RectTransform)scroll.transform, list, MenuRows.RowFont(menu.rows[0]), selected);
                    ListFollow.Attach(scroll, list, selected);
                }

                // The root menu keeps a stack of open screens for Back; join it like its own do.
                MethodInfo onShow = AccessTools.Method(typeof(InGameRootMenu), "OnMenuShow");
                MethodInfo onHide = AccessTools.Method(typeof(InGameRootMenu), "OnMenuHide");
                if (onShow != null && onHide != null)
                {
                    menu.OnShow = (BaseMenuBehaviourEvent)Delegate.Combine(menu.OnShow,
                        Delegate.CreateDelegate(typeof(BaseMenuBehaviourEvent), root, onShow));
                    menu.OnHide = (BaseMenuBehaviourEvent)Delegate.Combine(menu.OnHide,
                        Delegate.CreateDelegate(typeof(BaseMenuBehaviourEvent), root, onHide));
                }

                copy.transform.SetParent(modeSettings.parent, false);
                copy.transform.SetSiblingIndex(modeSettings.GetSiblingIndex() + 1);
                return menu;
            }
            finally { Destroy(holder); }
        }

        /// <summary>The GRAPHICS button: shown the way the root menu shows its own screens.</summary>
        internal void Open()
        {
            try
            {
                var user = UserField.GetValue(root) as GamepadUser;
                Show(user, root, root.gameObject, false);
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (open): " + error); }
        }

        public override bool Show(GamepadUser currentGamer, BaseMenuBehaviour parent, GameObject invoker, bool hideInvoker = false)
        {
            if (!base.Show(currentGamer, parent, invoker, hideInvoker)) return false;
            try
            {
                snapshot = MenuChoice.Snapshot();
                // Hide selects what was selected before Show; with a mouse click that may be
                // nothing, which would leave a pad or keyboard with nothing to move from.
                if (Invoker != null) m_ObjectSelectedBeforeShow = Invoker;
                if (header != null)
                {
                    header.m_bNeedsLocalization = false;
                    header.m_LocalizationTag = "";
                    header.SetNonLocalizedText(SettingsScreen.Title.ToUpperInvariant());
                }
                Link();
                MenuRows.SyncAll();
                if (rows.Count > 0 && m_CachedEventSystem != null) m_CachedEventSystem.SetSelectedGameObject(rows[0].gameObject);
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (show): " + error); }
            return true;
        }

        /// <summary>Up/down through the rows, then Confirm and Cancel, the way Mode Settings links
        /// its list. Left/right on a row changes it (the row handles that itself).</summary>
        private void Link()
        {
            var all = new List<Selectable>(rows);
            all.RemoveAll(delegate(Selectable row) { return row == null; });
            foreach (Selectable row in all)
                foreach (T17Button button in row.GetComponentsInChildren<T17Button>(true))
                    button.SetEventSystem(m_CachedEventSystem);
            for (int i = 0; i < all.Count; i++)
            {
                Navigation navigation = all[i].navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = i > 0 ? all[i - 1] : null;
                navigation.selectOnDown = i < all.Count - 1 ? all[i + 1] : (Selectable)confirm;
                all[i].navigation = navigation;
            }
            if (all.Count == 0) return;
            Selectable last = all[all.Count - 1];
            foreach (T17Button button in new[] { confirm, cancel })
            {
                Navigation navigation = button.navigation;
                navigation.selectOnUp = last;
                button.navigation = navigation;
            }
            m_BorderSelectables.selectOnUp = all[0];
            m_BorderSelectables.selectOnLeft = all[0];
            m_BorderSelectables.selectOnRight = all[0];
        }

        /// <summary>Confirm, and Back: keep the settings as they are now.</summary>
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
