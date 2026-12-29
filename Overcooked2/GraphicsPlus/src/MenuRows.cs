using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Builds the settings rows for both menus out of the game's own Resolution row (a left/right
    /// selector from Settings → Game Settings), so they look, sound and navigate like the game's
    /// rows with mouse, keyboard or pad. The same trick as TiengViet's language row.
    ///
    /// The Resolution row comes with the main menu, which is unloaded during a level, and a copy
    /// made after that has lost its scripts (they belong to the main menu's asset bundle). So the
    /// pause menu's rows are made while the main menu is loaded and kept for as long as the game
    /// runs (<see cref="EnsurePausePool"/>): lent to each level's pause menu, and taken back out
    /// just before a level is unloaded (<see cref="Rescue"/>), so they are never destroyed with it.
    /// </summary>
    internal static class MenuRows
    {
        internal const string Prefix = "GraphicsPlus.";

        private static readonly FieldInfo OptionType = AccessTools.Field(typeof(BaseUIOption<INameListOption>), "m_OptionType");
        private static readonly FieldInfo OptionValue = AccessTools.Field(typeof(BaseUIOption<INameListOption>), "m_Option");
        private static readonly FieldInfo LocalizeOption = AccessTools.Field(typeof(SelectorOption), "m_LocalizeOption");

        /// <summary>A value <see cref="OptionsData.OptionType"/> does not define, so a copy's Awake
        /// leaves the game's own Resolution option alone.</summary>
        private const OptionsData.OptionType NoGameOption = (OptionsData.OptionType)(-1);

        private static GameObject keep;      // inactive, survives scene loads: holds the pause rows between levels
        private static readonly List<GameObject> pausePool = new List<GameObject>();
        private static readonly List<RowView> views = new List<RowView>();

        /// <summary>The pause menu's rows exist (they are lost only if a level was unloaded
        /// without <see cref="Rescue"/>; the next visit to the main menu makes them again).</summary>
        internal static bool PoolReady
        {
            get
            {
                if (pausePool.Count == 0) return false;
                foreach (GameObject row in pausePool) if (row == null) return false;
                return true;
            }
        }

        internal static List<GameObject> PausePool { get { return pausePool; } }

        /// <summary>Makes the pause menu's rows if they are missing and the main menu's Settings
        /// are loaded. Run on every scene load.</summary>
        internal static void EnsurePausePool()
        {
            if (PoolReady) return;
            foreach (FrontendOptionsMenu menu in Resources.FindObjectsOfTypeAll<FrontendOptionsMenu>())
            {
                if (menu == null || menu.gameObject.scene.name == null) continue;
                if (menu.m_ScrollView == null || menu.m_ScrollView.m_ContentParent == null) continue;
                Transform row = menu.m_ScrollView.m_ContentParent.Find("Resolution");
                if (row == null) continue;
                EnsurePausePool(row);
                return;
            }
        }

        internal static void EnsurePausePool(Transform resolutionRow)
        {
            if (PoolReady || resolutionRow == null) return;
            if (keep == null)
            {
                keep = new GameObject(Prefix + "Kept");
                keep.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(keep);
            }
            foreach (GameObject old in pausePool) if (old != null) UnityEngine.Object.Destroy(old);
            pausePool.Clear();
            foreach (MenuChoice choice in MenuChoice.All)
                pausePool.Add(Build(resolutionRow, choice, delegate { return choice.Title; }, keep.transform));
            Plugin.Log.LogInfo("Made the pause menu's Graphics Plus rows (" + pausePool.Count + ").");
        }

        /// <summary>Takes the pause rows back out of a level that is about to be unloaded.</summary>
        internal static void Rescue()
        {
            if (keep == null) return;
            int moved = 0;
            foreach (GameObject row in pausePool)
            {
                if (row == null || row.transform.parent == keep.transform) continue;
                row.transform.SetParent(keep.transform, false);
                moved++;
            }
            if (moved > 0) Plugin.Log.LogDebug("Took " + moved + " Graphics Plus rows back out of the level.");
        }

        /// <summary>A new row copied from <paramref name="source"/> (the game's Resolution row,
        /// which must be in a loaded scene) showing <paramref name="option"/>, under
        /// <paramref name="holder"/> (inactive, so nothing of it wakes yet).</summary>
        internal static GameObject Build(Transform source, INameListOption option, Func<string> title, Transform holder)
        {
            GameObject row = UnityEngine.Object.Instantiate(source.gameObject, holder, false);
            row.name = Prefix + option.Label;
            SelectorOption selector = null;
            foreach (SelectorOption each in row.GetComponents<SelectorOption>())
            {
                OptionType.SetValue(each, NoGameOption);
                OptionValue.SetValue(each, option);
                if (LocalizeOption != null) LocalizeOption.SetValue(each, false);
                if (selector == null) selector = each;
            }
            if (selector == null) throw new MissingMemberException("The Resolution row has no SelectorOption");
            var view = row.AddComponent<RowView>();
            view.Option = selector;
            view.Choice = option as MenuChoice;
            view.TitleText = title;
            Transform titleObject = row.transform.Find("Title");
            view.Title = titleObject != null ? titleObject.GetComponent<T17Text>() : null;
            if (view.Title != null)
            {
                view.Title.m_bNeedsLocalization = false;
                view.Title.m_LocalizationTag = "";
            }
            view.Retitle();
            views.Add(view);
            return row;
        }

        /// <summary>Makes one of the game's own selector rows (in a menu still being set up) show
        /// <paramref name="option"/> instead of its game option.</summary>
        internal static void Take(Transform row, INameListOption option)
        {
            SelectorOption selector = null;
            foreach (SelectorOption each in row.GetComponents<SelectorOption>())
            {
                OptionType.SetValue(each, NoGameOption);
                OptionValue.SetValue(each, option);
                if (LocalizeOption != null) LocalizeOption.SetValue(each, false);
                if (selector == null) selector = each;
            }
            if (selector == null) throw new MissingMemberException("The " + row.name + " row has no SelectorOption");
            var view = row.gameObject.AddComponent<RowView>();
            view.Option = selector;
            views.Add(view);
        }

        /// <summary>The font of a row's title, for text of our own next to the rows.</summary>
        internal static Font RowFont(Component row)
        {
            if (row == null) return null;
            Transform title = row.transform.Find("Title");
            UnityEngine.UI.Text text = title != null ? title.GetComponent<UnityEngine.UI.Text>() : row.GetComponentInChildren<UnityEngine.UI.Text>(true);
            return text != null ? text.font : null;
        }

        /// <summary>Shows every row's current value (one setting may have changed another's, or
        /// the language changed).</summary>
        internal static void SyncAll()
        {
            views.RemoveAll(delegate(RowView view) { return view == null; });
            foreach (RowView view in views)
            {
                try
                {
                    view.Retitle();
                    view.Grey();
                    if (view.Option != null && view.Option.isActiveAndEnabled) view.Option.SyncUIWithOption();
                }
                catch (Exception) { }
            }
        }

        /// <summary>Gives <paramref name="text"/> (one of the game's texts, on a copied button or
        /// header) our own words, kept in the language in use.</summary>
        internal static void Label(T17Text text, Func<string> words)
        {
            if (text == null) return;
            var label = text.gameObject.AddComponent<TextLabel>();
            label.Text = text;
            label.Words = words;
            label.Retitle();
        }

        /// <summary>Lets a screen's header shrink to fit our longer title on one line, never
        /// growing past the size the game gave it.</summary>
        internal static void FitHeader(T17Text header)
        {
            if (header == null) return;
            header.resizeTextMaxSize = header.fontSize;
            header.resizeTextMinSize = Math.Max(1, header.fontSize / 3);
            header.resizeTextForBestFit = true;
            header.horizontalOverflow = HorizontalWrapMode.Wrap;
            header.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private sealed class TextLabel : MonoBehaviour
        {
            internal T17Text Text;
            internal Func<string> Words;

            internal void Retitle()
            {
                if (Text == null || Words == null) return;
                Text.m_bNeedsLocalization = false;
                Text.m_LocalizationTag = "";
                Text.SetNonLocalizedText(Words());
            }

            private void OnEnable() { Retitle(); }
        }

        /// <summary>Keeps a row's title and value right whenever it appears.</summary>
        internal sealed class RowView : MonoBehaviour
        {
            internal SelectorOption Option;
            /// <summary>The setting this row shows (none on the game's own Quality row).</summary>
            internal MenuChoice Choice;
            internal Func<string> TitleText;
            internal T17Text Title;
            private string shown;
            private bool indented;
            private CanvasGroup group;

            /// <summary>How far a child row's title sits right of its parent's.</summary>
            private const float Indent = 36f;

            internal void Retitle()
            {
                if (Title == null || TitleText == null) return;
                if (Choice != null && Choice.Parent != null && !indented)
                {
                    RectTransform rect = Title.rectTransform;
                    rect.offsetMin = new Vector2(rect.offsetMin.x + Indent, rect.offsetMin.y);
                    indented = true;
                }
                string text = TitleText();
                if (Choice != null && Choice.Parent != null) text = "– " + text;
                if (text == shown) return;
                Title.SetNonLocalizedText(text);
                shown = text;
            }

            /// <summary>A child row is drawn faded while its parent setting is off.</summary>
            internal void Grey()
            {
                if (Choice == null || Choice.Parent == null) return;
                if (group == null) group = gameObject.GetComponent<CanvasGroup>();
                if (group == null) group = gameObject.AddComponent<CanvasGroup>();
                group.alpha = Choice.Available ? 1f : 0.4f;
            }

            private void OnEnable()
            {
                shown = null;
                Retitle();
                Grey();
                if (Option != null) Option.SyncUIWithOption();
            }
        }
    }
}
