using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// Puts Graphics Plus in Settings → Game Settings, right after the game's own Quality row: one
    /// GRAPHICS PLUS row (Show / Hide) with every setting in rows of its own beneath it, indented,
    /// hidden until it is opened. Pressing the row, or left/right on it, opens and closes them.
    /// The rows are copies of the game's (see <see cref="MenuRows"/>), added before the list first
    /// sets itself up, so the list knows them like its own rows.
    ///
    /// Changes apply and are saved straight away: the screen's Save/Cancel only cover the game's
    /// own options. Patched in <see cref="Plugin"/> (T17ScrollView.SingleTimeInitialize, prefix).
    /// </summary>
    internal static class SettingsScreen
    {
        internal const string ParentName = MenuRows.Prefix + "Section";

        internal static void Prefix(T17ScrollView __instance)
        {
            try { Add(__instance); }
            catch (Exception error) { Plugin.Log.LogError("Could not add Graphics Plus to Game Settings: " + error); }
        }

        private static void Add(T17ScrollView scroll)
        {
            FrontendOptionsMenu menu = Owner(scroll);
            if (menu == null || menu.m_ScrollView != scroll) return;
            RectTransform content = scroll.m_ContentParent;
            if (content == null || content.Find(ParentName) != null) return;
            Transform resolution = content.Find("Resolution");
            if (resolution == null) return;   // another screen reusing the options menu
            MenuRows.EnsurePausePool(resolution);

            Transform quality = content.Find("Quality");
            int index = quality != null ? quality.GetSiblingIndex() + 1 : content.childCount;

            var holder = new GameObject(MenuRows.Prefix + "Build");
            holder.SetActive(false);
            try
            {
                var section = new Section();
                GameObject parent = MenuRows.Build(resolution, section, delegate { return "Graphics Plus"; }, holder.transform);
                parent.name = ParentName;
                var view = parent.AddComponent<SectionView>();
                view.Section = section;
                view.Content = content;
                section.View = view;
                parent.GetComponent<Button>().onClick.AddListener(delegate { section.SetOption(section.GetOption() + 1); });
                parent.transform.SetParent(content, false);
                parent.transform.SetSiblingIndex(index++);

                foreach (MenuChoice choice in MenuChoice.All)
                {
                    MenuChoice each = choice;
                    GameObject row = MenuRows.Build(resolution, each, delegate { return "      " + each.Title; }, holder.transform);
                    row.SetActive(Section.Open);
                    row.transform.SetParent(content, false);
                    row.transform.SetSiblingIndex(index++);
                    view.Children.Add(row);
                }
            }
            finally { UnityEngine.Object.Destroy(holder); }
            Plugin.Log.LogInfo("Graphics Plus added to Settings → Game Settings.");
        }

        private static FrontendOptionsMenu Owner(Component scroll)
        {
            for (Transform at = scroll.transform; at != null; at = at.parent)
            {
                FrontendOptionsMenu menu = at.GetComponent<FrontendOptionsMenu>();
                if (menu != null) return menu;
            }
            return null;
        }

        /// <summary>The GRAPHICS PLUS row's value: whether its settings are shown.</summary>
        private sealed class Section : INameListOption
        {
            /// <summary>Open or closed, kept while the game runs; closed when it starts.</summary>
            internal static bool Open;
            internal SectionView View;

            public OptionsData.Categories Category { get { return OptionsData.Categories.Graphics; } }
            public string Label { get { return "Graphics Plus"; } }
            public void Commit() { }
            public string[] GetNames() { return new[] { Lang.T("Show", "Hiện"), Lang.T("Hide", "Ẩn") }; }
            public int GetOption() { return Open ? 1 : 0; }

            public void SetOption(int value)
            {
                bool open = (((value % 2) + 2) % 2) == 1;
                if (open == Open) return;
                Open = open;
                if (View != null) View.Apply();
            }
        }

        /// <summary>
        /// Shows or hides the setting rows under the GRAPHICS PLUS row, and links up/down
        /// navigation past the hidden ones: the list links its rows once, when it is set up, and
        /// would otherwise lead the selection into a hidden row.
        /// </summary>
        private sealed class SectionView : MonoBehaviour
        {
            internal Section Section;
            internal RectTransform Content;
            internal readonly List<GameObject> Children = new List<GameObject>();
            private bool relink;

            internal void Apply()
            {
                foreach (GameObject child in Children)
                    if (child != null && child.activeSelf != Section.Open) child.SetActive(Section.Open);
                Option().SyncUIWithOption();
                relink = true;
            }

            private SelectorOption Option() { return GetComponent<SelectorOption>(); }

            private void OnEnable()
            {
                Apply();
            }

            private void LateUpdate()
            {
                if (!relink || Content == null) return;
                relink = false;
                var shown = new List<Selectable>();
                for (int i = 0; i < Content.childCount; i++)
                {
                    Transform child = Content.GetChild(i);
                    if (!child.gameObject.activeSelf) continue;
                    Selectable selectable = child.GetComponent<Selectable>();
                    if (selectable != null) shown.Add(selectable);
                }
                if (shown.Count < 2) return;
                // The top row's way up and the bottom row's way down (to Cancel/Save) stay as
                // the game set them; only the links between rows are redone.
                for (int i = 0; i < shown.Count; i++)
                {
                    Navigation navigation = shown[i].navigation;
                    if (navigation.mode != Navigation.Mode.Explicit) continue;
                    if (i > 0) navigation.selectOnUp = shown[i - 1];
                    if (i < shown.Count - 1) navigation.selectOnDown = shown[i + 1];
                    shown[i].navigation = navigation;
                }
            }
        }
    }
}
