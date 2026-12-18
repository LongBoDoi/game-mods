using System;
using System.Collections.Generic;
using HarmonyLib;
using OC2DIYLevel;
using LevelEditorStub;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LevelBrowser
{
    /// <summary>Which level a button of the level menu starts, for its picture.</summary>
    internal sealed class LevelCard : MonoBehaviour
    {
        internal LevelInfoSO Level;
        internal string SetPath;
        internal Image Picture;
        internal int SeenVersion = -1;
    }

    /// <summary>Which set a button of the set menu opens: its cover is its first level's picture.</summary>
    internal sealed class SetCard : MonoBehaviour
    {
        internal LevelSetInfoSO Set;
        internal string SetPath;
        internal Image Picture;
        internal Text Name, Meta;
        internal int SeenVersion = -1;
    }

    /// <summary>
    /// Turns a More Levels menu (the set list or a set's levels) into a grid of picture cards. The
    /// pack's buttons stay (other mods mark, sort, pin and filter them); this only lays them out,
    /// draws them as cards and links gamepad moves in four directions. Buttons that are not a set
    /// or a level (random play, reload) form a row of tiles above. Checked every frame, so it keeps
    /// up with rows the other mods add, hide or move.
    /// </summary>
    internal sealed class GridView : MonoBehaviour
    {
        private const float Gap = 14f, Pad = 6f, Inset = 8f, LevelText = 44f, SetText = 66f, TileHeight = 64f;
        private const float MinLevel = 250f, MinSet = 340f;
        private const int TilesPerRow = 3;
        internal const string RandomName = "RandomLevel_Set";
        private static readonly Color Plain = new Color(0.25f, 0.43f, 0.58f, 1f), Lit = new Color(0.96f, 0.58f, 0.18f, 1f);
        private RectTransform content;
        private LayoutGroup layout;
        private ContentSizeFitter fitter;
        private Selectable outerUp, outerDown;
        private readonly List<RectTransform> tiles = new List<RectTransform>(), cards = new List<RectTransform>();
        private readonly List<List<RectTransform>> rows = new List<List<RectTransform>>();
        private readonly HashSet<Selectable> mine = new HashSet<Selectable>();
        private EventSystem[] systems = new EventSystem[0];
        private static SelectSaveDialog[] dialogs = new SelectSaveDialog[0];
        private GameObject lastSelected;
        private T17ScrollView scrollView;
        private bool scrollerFollows;
        private float goal = -1f;
        private const float Glide = 14f;

        internal static void Attach(FrontendOptionsMenu menu)
        {
            Transform found = menu != null ? menu.transform.Find("SettingsBody/ContentPC/Viewport/Content") : null;
            if (found == null) return;
            GridView grid = found.GetComponent<GridView>();
            if (!Plugin.LevelGrid.Value)
            {
                if (grid != null) DestroyImmediate(grid);
                return;
            }
            if (grid == null) grid = found.gameObject.AddComponent<GridView>();
            grid.enabled = true;
        }

        private void Awake()
        {
            content = (RectTransform)transform;
            layout = GetComponent<LayoutGroup>();
            fitter = GetComponent<ContentSizeFitter>();
            scrollView = GetComponentInParent<T17ScrollView>();
            scrollerFollows = scrollView != null && scrollView.m_bScrollToSelectedElement;
        }

        private void OnEnable()
        {
            SetLayoutOwners(false);
            systems = Resources.FindObjectsOfTypeAll<EventSystem>();
            dialogs = Resources.FindObjectsOfTypeAll<SelectSaveDialog>();
            lastSelected = null;
            goal = -1f;
        }

        private void OnDisable()
        {
            SetLayoutOwners(true);
            Thumbnails.Abort();
        }

        private void OnDestroy() { SetLayoutOwners(true); }

        /// <summary>A level was picked and its save slot is being chosen: FastInit is about to load
        /// the set, so no pictures are loaded meanwhile.</summary>
        internal static bool Picking()
        {
            foreach (SelectSaveDialog dialog in dialogs)
                if (dialog != null && dialog.gameObject.activeInHierarchy) return true;
            return false;
        }

        /// <summary>The menu's own list layout and its follow-the-selection scrolling, off while the
        /// grid places the buttons: the scroller steps one list row per index, so a move to the next
        /// card in the same grid row slid the view by a row.</summary>
        private void SetLayoutOwners(bool on)
        {
            if (layout != null) layout.enabled = on;
            if (fitter != null) fitter.enabled = on;
            if (scrollView != null) scrollView.m_bScrollToSelectedElement = on && scrollerFollows;
        }

        private void LateUpdate()
        {
            try { Arrange(); }
            catch (Exception error)
            {
                Plugin.Log.LogError("Level grid failed, back to the list: " + error);
                Destroy(this);
            }
        }

        private static bool IsCard(Transform child)
        {
            return child.name == RandomName || child.GetComponent<LevelCard>() != null || child.GetComponent<SetCard>() != null;
        }

        private void Arrange()
        {
            tiles.Clear();
            cards.Clear();
            rows.Clear();
            Transform random = transform.Find(RandomName);
            if (random != null && random.GetSiblingIndex() != 0) random.SetAsFirstSibling();
            bool sets = false;
            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf || !(child is RectTransform)) continue;
                if (IsCard(child)) cards.Add((RectTransform)child);
                else tiles.Add((RectTransform)child);
                sets |= child.GetComponent<SetCard>() != null;
            }
            GameObject selected = Selected();

            float width = content.rect.width - 2f * Pad, y = Pad;
            mine.Clear();
            for (int first = 0; first < tiles.Count; first += TilesPerRow)
            {
                int count = Mathf.Min(TilesPerRow, tiles.Count - first);
                float tileWidth = (width - (count - 1) * Gap) / count;
                var row = new List<RectTransform>();
                for (int i = 0; i < count; i++)
                {
                    RectTransform tile = tiles[first + i];
                    Put(tile, Pad + i * (tileWidth + Gap), y, tileWidth, TileHeight);
                    Style(tile, selected, 0f);
                    row.Add(tile);
                }
                rows.Add(row);
                y += TileHeight + Gap;
            }

            int columns = Mathf.Max(1, (int)((width + Gap) / ((sets ? MinSet : MinLevel) + Gap)));
            float cardWidth = (width - (columns - 1) * Gap) / columns;
            float picture = Mathf.Round((cardWidth - 2f * Inset) * 9f / 16f);
            float cardHeight = Inset + picture + (sets ? SetText : LevelText);
            for (int i = 0; i < cards.Count; i++)
            {
                if (i % columns == 0) rows.Add(new List<RectTransform>());
                Put(cards[i], Pad + (i % columns) * (cardWidth + Gap), y + (i / columns) * (cardHeight + Gap), cardWidth, cardHeight);
                Style(cards[i], selected, picture);
                rows[rows.Count - 1].Add(cards[i]);
            }
            if (cards.Count > 0) y += ((cards.Count + columns - 1) / columns) * (cardHeight + Gap);
            float height = y - Gap + Pad;
            if (!Mathf.Approximately(content.sizeDelta.y, height)) content.sizeDelta = new Vector2(content.sizeDelta.x, height);

            foreach (List<RectTransform> row in rows)
                foreach (RectTransform item in row)
                {
                    Selectable selectable = item.GetComponent<Selectable>();
                    if (selectable != null) mine.Add(selectable);
                }
            Link();
            Scroll(height, selected);
        }

        /// <summary>Placed by its centre, so the button's grow-when-selected animation stays centred.</summary>
        private static void Put(RectTransform item, float x, float y, float width, float height)
        {
            Vector2 middle = new Vector2(0.5f, 0.5f), corner = new Vector2(0f, 1f);
            Place(item, corner, corner, middle, new Vector2(x + width / 2f, -(y + height / 2f)), new Vector2(width, height));
        }

        private GameObject Selected()
        {
            foreach (EventSystem system in systems)
                if (system != null && system.isActiveAndEnabled && system.currentSelectedGameObject != null &&
                    system.currentSelectedGameObject.transform.parent == transform) return system.currentSelectedGameObject;
            return null;
        }

        /// <summary>Glides the view to a newly selected item that is out of sight (to the very top or
        /// bottom when that already shows it) and keeps the list within its bounds. Between moves the
        /// wheel and the scrollbar scroll freely.</summary>
        private void Scroll(float height, GameObject selected)
        {
            var viewport = transform.parent as RectTransform;
            if (viewport == null) return;
            float view = viewport.rect.height, scroll = content.anchoredPosition.y, end = Mathf.Max(0f, height - view);
            if (selected != null && selected != lastSelected)
            {
                goal = -1f;
                var rect = (RectTransform)selected.transform;
                float top = -rect.anchoredPosition.y - rect.rect.height / 2f - Gap, bottom = top + rect.rect.height + 2f * Gap;
                if (bottom <= view) goal = 0f;
                else if (top >= end) goal = end;
                else if (top < scroll) goal = top;
                else if (bottom > scroll + view) goal = bottom - view;
                // Just opened, or back from outside the grid: no glide from wherever the view was.
                if (lastSelected == null && goal >= 0f) scroll = goal;
            }
            lastSelected = selected;
            if (goal >= 0f)
            {
                goal = Mathf.Min(goal, end);
                scroll = Mathf.Lerp(scroll, goal, 1f - Mathf.Exp(-Glide * Time.unscaledDeltaTime));
                if (Mathf.Abs(scroll - goal) < 0.5f) { scroll = goal; goal = -1f; }
            }
            scroll = Mathf.Clamp(scroll, 0f, end);
            if (!Mathf.Approximately(scroll, content.anchoredPosition.y)) content.anchoredPosition = new Vector2(content.anchoredPosition.x, scroll);
        }

        /// <summary>Gamepad moves follow the grid: left and right run on through the rows, up and
        /// down go to the nearest item of the row above or below.</summary>
        private void Link()
        {
            var order = new List<Selectable>();
            var rowOf = new List<int>();
            var lines = new List<List<Selectable>>();
            foreach (List<RectTransform> row in rows)
            {
                var line = new List<Selectable>();
                foreach (RectTransform item in row)
                {
                    Selectable selectable = item.GetComponent<Selectable>();
                    if (selectable == null || !selectable.IsInteractable()) continue;
                    line.Add(selectable);
                    order.Add(selectable);
                    rowOf.Add(lines.Count);
                }
                if (line.Count > 0) lines.Add(line);
            }
            if (order.Count == 0) return;
            // Whatever other mods link above and below the list (a search box, say) stays linked.
            Selectable up = order[0].navigation.selectOnUp, down = order[order.Count - 1].navigation.selectOnDown;
            if (up != null && !mine.Contains(up)) outerUp = up;
            if (down != null && !mine.Contains(down)) outerDown = down;
            int last = order.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                float x = ((RectTransform)order[i].transform).anchoredPosition.x;
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = i > 0 ? order[i - 1] : null;
                nav.selectOnRight = i < last ? order[i + 1] : null;
                nav.selectOnUp = rowOf[i] > 0 ? Nearest(lines[rowOf[i] - 1], x) : outerUp;
                nav.selectOnDown = rowOf[i] < lines.Count - 1 ? Nearest(lines[rowOf[i] + 1], x) : outerDown;
                Navigation now = order[i].navigation;
                if (now.mode != nav.mode || now.selectOnLeft != nav.selectOnLeft || now.selectOnRight != nav.selectOnRight ||
                    now.selectOnUp != nav.selectOnUp || now.selectOnDown != nav.selectOnDown) order[i].navigation = nav;
            }
        }

        private static Selectable Nearest(List<Selectable> line, float x)
        {
            Selectable best = line[0];
            foreach (Selectable item in line)
                if (Mathf.Abs(((RectTransform)item.transform).anchoredPosition.x - x) <
                    Mathf.Abs(((RectTransform)best.transform).anchoredPosition.x - x)) best = item;
            return best;
        }

        /// <summary>Draws the button as a card: its own bar picture (which has a clear band at the
        /// bottom) is hidden behind a plain panel that turns orange when selected.</summary>
        private static void Style(RectTransform item, GameObject selected, float picture)
        {
            Image bar = item.GetComponent<Image>();
            // After the button's animator: it sets the bar picture back on every state change.
            if (bar != null && bar.color.a != 0f) bar.color = new Color(bar.color.r, bar.color.g, bar.color.b, 0f);
            Transform back = item.Find("RL_Back");
            if (back == null)
            {
                var made = new GameObject("RL_Back", typeof(RectTransform));
                made.layer = item.gameObject.layer;
                made.transform.SetParent(item, false);
                Image panel = made.AddComponent<Image>();
                panel.raycastTarget = false;
                Shadow shadow = made.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
                shadow.effectDistance = new Vector2(3f, -3f);
                back = made.transform;
            }
            Place((RectTransform)back, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            if (back.GetSiblingIndex() != 0) back.SetAsFirstSibling();
            Image fill = back.GetComponent<Image>();
            Color want = item.gameObject == selected ? Lit : Plain;
            if (fill.color != want) fill.color = want;

            Transform title = item.Find("Title");
            SetCard set = item.GetComponent<SetCard>();
            if (picture <= 0f)
            {
                if (title != null) Fit(title, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2f * Inset, -Inset), 18, 28);
                return;
            }

            LevelCard level = item.GetComponent<LevelCard>();
            Transform box = item.Find("RL_Picture");
            if (box == null) box = MakePicture(item, level, set);
            Place((RectTransform)box, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -Inset), new Vector2(-2f * Inset, picture));
            if (box.GetSiblingIndex() != 1) box.SetSiblingIndex(1);
            float below = item.rect.height - Inset - picture;
            if (set != null) StyleSet(item, set, below);
            else if (title != null)
                Fit(title, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-2f * Inset, below), 16, 24);

            // Other mods' badges on a row: the pin to the picture's top right, the played dot top left.
            Transform pin = item.Find("DIYSorting_Pin");
            if (pin != null) Place((RectTransform)pin, Vector2.one, Vector2.one, Vector2.one, new Vector2(-Inset - 4f, -Inset - 4f), ((RectTransform)pin).sizeDelta);
            Transform dot = item.Find("DIYSorting_Clicked");
            if (dot != null) Place((RectTransform)dot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(Inset + 12f, -Inset - 12f), ((RectTransform)dot).sizeDelta);

            if (Picking()) return;
            if (level != null && level.Picture != null && level.SeenVersion != Thumbnails.Version && level.Picture.sprite == null)
            {
                level.SeenVersion = Thumbnails.Version;
                Show(level.Picture, Thumbnails.Find(level.SetPath, level.Level));
            }
            if (set != null && set.Picture != null && set.SeenVersion != Thumbnails.Version && set.Picture.sprite == null)
            {
                set.SeenVersion = Thumbnails.Version;
                Show(set.Picture, Thumbnails.Cover(set.SetPath, set.Set != null ? set.Set.levelInfos : null));
            }
        }

        private static void Show(Image picture, Sprite sprite)
        {
            if (sprite == null) return;
            picture.sprite = sprite;
            picture.enabled = true;
        }

        /// <summary>A set card's words are its own: name, then version, author and level count.
        /// The row's texts (the pack's or Experience Optimization's) are hidden.</summary>
        private static void StyleSet(RectTransform item, SetCard set, float below)
        {
            foreach (Transform child in item)
            {
                if (child.name.StartsWith("RL_")) continue;
                Text other = child.GetComponent<Text>();
                if (other != null && other.enabled) other.enabled = false;
            }
            if (set.Name == null) set.Name = MakeText(item, "RL_Name", Color.white);
            if (set.Meta == null) set.Meta = MakeText(item, "RL_Meta", new Color(1f, 1f, 1f, 0.8f));
            Fit(set.Name.transform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(-2f * Inset, below - 28f), 18, 28);
            Fit(set.Meta.transform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(-2f * Inset, 24f), 14, 18);
            LevelSetInfoSO info = set.Set;
            if (info == null) return;
            string name = Lang.Code.StartsWith("zh") && !string.IsNullOrEmpty(info.levelSetNameZH) ? info.levelSetNameZH : info.levelSetName;
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(info.version)) parts.Add("v" + info.version);
            if (!string.IsNullOrEmpty(info.author)) parts.Add(info.author);
            parts.Add(Lang.F("{0} levels", "{0} màn", info.levelInfos != null ? info.levelInfos.Length : 0));
            string meta = string.Join("  ·  ", parts.ToArray());
            if (set.Name.text != name) set.Name.text = name;
            if (set.Meta.text != meta) set.Meta.text = meta;
        }

        private static Text MakeText(RectTransform item, string name, Color color)
        {
            var made = new GameObject(name, typeof(RectTransform));
            made.layer = item.gameObject.layer;
            made.transform.SetParent(item, false);
            Text text = made.AddComponent<Text>();
            Text like = item.GetComponentInChildren<Text>(true);
            text.font = like != null && like.font != null ? like.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Places a text and makes it centred, wrapped and shrunk to fit.</summary>
        private static void Fit(Transform target, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size, int least, int most)
        {
            Place((RectTransform)target, min, max, pivot, position, size);
            Text text = target.GetComponent<Text>();
            if (text == null || (text.alignment == TextAnchor.MiddleCenter && text.resizeTextMaxSize == most)) return;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = least;
            text.resizeTextMaxSize = most;
        }

        /// <summary>A dark frame with the picture fitted inside; the random card shows a big "?".</summary>
        private static Transform MakePicture(RectTransform card, LevelCard level, SetCard set)
        {
            var box = new GameObject("RL_Picture", typeof(RectTransform));
            box.layer = card.gameObject.layer;
            box.transform.SetParent(card, false);
            Image back = box.AddComponent<Image>();
            back.color = new Color(0.05f, 0.1f, 0.15f, 0.45f);
            back.raycastTarget = false;
            var inner = new GameObject("Picture", typeof(RectTransform));
            inner.layer = card.gameObject.layer;
            inner.transform.SetParent(box.transform, false);
            Place((RectTransform)inner.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            if (level != null || set != null)
            {
                Image picture = inner.AddComponent<Image>();
                picture.preserveAspect = true;
                picture.raycastTarget = false;
                picture.enabled = false;
                if (level != null) level.Picture = picture;
                else set.Picture = picture;
            }
            else
            {
                Text mark = inner.AddComponent<Text>();
                Text title = card.GetComponentInChildren<Text>();
                mark.font = title != null ? title.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
                mark.text = card.name == RandomName ? "?" : "";
                mark.fontSize = 96;
                mark.alignment = TextAnchor.MiddleCenter;
                mark.color = new Color(1f, 0.95f, 0.85f, 0.9f);
                mark.raycastTarget = false;
            }
            return box.transform;
        }

        /// <summary>Sets a rect only where it differs, so layouts are not dirtied every frame.</summary>
        private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
        {
            if (rect.anchorMin != min) rect.anchorMin = min;
            if (rect.anchorMax != max) rect.anchorMax = max;
            if (rect.pivot != pivot) rect.pivot = pivot;
            if (rect.anchoredPosition != position) rect.anchoredPosition = position;
            if (rect.sizeDelta != size) rect.sizeDelta = size;
        }
    }

    [HarmonyPatch(typeof(DIYLevelEntryUI), "OnLevelSetSelected")]
    internal static class LevelSetOpened
    {
        internal static string SetPath;

        private static void Prefix(LevelSetInfoSO levelSet)
        {
            SetPath = null;
            if (DIYLevelAssetBundleManager.levelSetInfos == null) return;
            foreach (var set in DIYLevelAssetBundleManager.levelSetInfos)
                if (set.Value == levelSet) SetPath = set.Key;
        }

        private static void Postfix(LevelSetInfoSO levelSet)
        {
            try
            {
                var menu = AccessTools.Field(typeof(DIYLevelEntryUI), "levelSelectionMenu").GetValue(null) as FrontendOptionsMenu;
                if (menu == null) return;
                GridView.Attach(menu);
                if (menu.transform.Find("SettingsBody/ContentPC/Viewport/Content/" + GridView.RandomName) != null) return;
                // A set of only Last Frontier scenes has nothing StartRandom would pick.
                if (levelSet == null || levelSet.levelInfos == null || !System.Linq.Enumerable.Any(levelSet.levelInfos, l => l != null
                    && !string.IsNullOrEmpty(l.sceneName) && !l.sceneName.StartsWith("s_lf_", StringComparison.OrdinalIgnoreCase))) return;
                string label = Label();
                T17Button button = OC2DIYLevel.UIUtils.AddButton(menu, GridView.RandomName, label, label, () => Plugin.StartRandom(levelSet));
                if (button == null) return;
                button.transform.SetAsFirstSibling();
                Transform title = button.transform.Find("Title");
                T17Text text = title != null ? title.GetComponent<T17Text>() : null;
                if (text != null)
                {
                    var words = button.gameObject.AddComponent<RandomButtonLabel>();
                    words.Text = text;
                    words.Words = Label;
                }
            }
            catch (Exception error) { Plugin.Log.LogError("Level grid setup failed: " + error); }
        }

        internal static string Label() { return Lang.T("Play random — this set", "Chơi ngẫu nhiên — bộ này"); }
    }

    [HarmonyPatch(typeof(DIYLevelEntryUI), "AddLevelButton")]
    internal static class LevelButtonAdded
    {
        private static void Postfix(LevelInfoSO level, T17Button __result)
        {
            if (__result == null || level == null) return;
            LevelCard card = __result.gameObject.AddComponent<LevelCard>();
            card.Level = level;
            card.SetPath = LevelSetOpened.SetPath;
        }
    }

    [HarmonyPatch(typeof(DIYLevelEntryUI), "AddLevelSetButton")]
    internal static class LevelSetButtonAdded
    {
        private static void Postfix(LevelSetInfoSO levelSet, T17Button __result)
        {
            if (__result == null || levelSet == null) return;
            SetCard card = __result.gameObject.AddComponent<SetCard>();
            card.Set = levelSet;
            if (DIYLevelAssetBundleManager.levelSetInfos == null) return;
            foreach (var set in DIYLevelAssetBundleManager.levelSetInfos)
                if (set.Value == levelSet) card.SetPath = set.Key;
        }
    }
}
