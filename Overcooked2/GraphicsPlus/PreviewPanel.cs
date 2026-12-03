using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// The preview beside the settings list (Advanced Graphics and the pause menu's Graphics
    /// screen): for the selected row, a picture of the game with that setting at the value the row
    /// is on, and the setting's description under it. Stepping the value swaps the picture in
    /// place, so what the setting changes stands out. A strip under the picture names the value
    /// (and marks the default), shows where it is among the row's values, and says how far the
    /// picture is zoomed in. The list shrinks to the left half of the screen to make room. With a
    /// mouse, the preview follows the row under the pointer; a pad or keyboard move goes back to
    /// the selected row.
    ///
    /// The pictures are screenshots from the game itself (PreviewCapture\ takes them and makes
    /// them), kept in the DLL as GraphicsPlus.preview.&lt;config key&gt;.&lt;value index&gt;.jpg, one
    /// for each value of the row (MenuChoice.Values), every other setting at its default unless
    /// one would hide this one. Each is cropped to where the setting makes its difference; how
    /// far, by key, is in GraphicsPlus.preview.zoom.tsv. The pictures of the row on screen are
    /// kept in memory while it stays there, so stepping through them is instant.
    /// </summary>
    internal sealed class PreviewPanel : MonoBehaviour
    {
        private static readonly Color Panel = new Color(0.20f, 0.33f, 0.48f, 1f);
        private static readonly Color Ink = new Color(0.953f, 0.918f, 0.929f, 1f);
        private static readonly Color Strip = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color DotOff = new Color(0.953f, 0.918f, 0.929f, 0.3f);
        private static readonly Color DotDefault = new Color(0.98f, 0.78f, 0.35f, 0.75f);

        // Layout, in the menu's units. The panel keeps to the space right of the list, between
        // the screen's title and its Save/Cancel buttons (in both screens): the 16:9 picture on
        // the left with the strip along its bottom edge, the description in a column on the right.
        private const float Width = 830f, Pad = 10f, Gap = 14f;
        private const float PictureH = 326f, PictureW = PictureH * 16f / 9f;
        private const float Height = PictureH + 2f * Pad;
        private const float TextW = Width - 2f * Pad - PictureW - Gap;
        private const float StripH = 36f;
        private const float Dot = 10f, DotGap = 4f;

        private static Dictionary<string, float> zooms;

        private Func<GameObject> selected;
        private RectTransform list;
        private RectTransform view;
        private GameObject lastSelected;
        private Vector3 lastMouse;
        private RectTransform hovered;
        private RawImage picture;
        private Text value, zoom, note, description;
        private GameObject strip;
        private RectTransform dots;
        private readonly List<Image> dotImages = new List<Image>();
        private readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();
        private MenuChoice shown;
        private int shownIndex = -1;
        private string shownLanguage;
        private bool shownAvailable;
        private bool benchShown;
        private float benchRefresh;

        /// <summary>Makes room beside <paramref name="scroll"/> (the screen's list, a child of
        /// its body) and puts the preview there. <paramref name="selected"/> gives the screen's
        /// selected object; <paramref name="list"/> is the list the rows are children of.</summary>
        internal static void Attach(RectTransform scroll, RectTransform list, Font font, Func<GameObject> selected)
        {
            var body = scroll.parent as RectTransform;
            if (body == null || font == null) return;

            // The list: three quarters of its size, on the left.
            scroll.localScale = new Vector3(0.74f, 0.74f, 1f);
            scroll.anchoredPosition = new Vector2(-440f, scroll.anchoredPosition.y);

            GameObject root = NewUi("GraphicsPlus.Preview", body);
            var rect = (RectTransform)root.transform;
            Place(rect, new Vector2(450f, 18f), new Vector2(Width, Height));
            Image back = root.AddComponent<Image>();
            back.color = Panel;
            back.raycastTarget = false;

            PreviewPanel panel = root.AddComponent<PreviewPanel>();
            panel.selected = selected;
            panel.list = list;
            T17ScrollView scrollView = scroll.GetComponent<T17ScrollView>();
            panel.view = scrollView != null && scrollView.m_ViewPort != null ? scrollView.m_ViewPort : scroll;

            GameObject pictureObject = NewUi("Picture", rect);
            var pictureRect = (RectTransform)pictureObject.transform;
            Place(pictureRect, new Vector2(-Width / 2f + Pad + PictureW / 2f, 0f), new Vector2(PictureW, PictureH));
            panel.picture = pictureObject.AddComponent<RawImage>();
            panel.picture.raycastTarget = false;

            panel.note = NewText("Note", pictureRect, font, 24, TextAnchor.MiddleCenter);
            Place((RectTransform)panel.note.transform, Vector2.zero, new Vector2(PictureW - 60f, PictureH - 40f));
            panel.note.resizeTextForBestFit = true;
            panel.note.resizeTextMinSize = 14;
            panel.note.resizeTextMaxSize = 24;

            // The strip along the picture's bottom edge: zoom on the left, the value in the middle,
            // a dot per value on the right.
            panel.strip = NewUi("Strip", pictureRect);
            var stripRect = (RectTransform)panel.strip.transform;
            Place(stripRect, new Vector2(0f, -PictureH / 2f + StripH / 2f), new Vector2(PictureW, StripH));
            Image stripBack = panel.strip.AddComponent<Image>();
            stripBack.color = Strip;
            stripBack.raycastTarget = false;
            const float side = 150f;
            panel.value = NewText("Value", stripRect, font, 24, TextAnchor.MiddleCenter);
            Place((RectTransform)panel.value.transform, Vector2.zero, new Vector2(PictureW - 2f * side - 16f, StripH - 4f));
            panel.value.resizeTextForBestFit = true;
            panel.value.resizeTextMinSize = 13;
            panel.value.resizeTextMaxSize = 24;
            panel.zoom = NewText("Zoom", stripRect, font, 18, TextAnchor.MiddleLeft);
            Place((RectTransform)panel.zoom.transform, new Vector2(-PictureW / 2f + 10f + side / 2f, 0f), new Vector2(side, StripH - 4f));
            panel.zoom.resizeTextForBestFit = true;
            panel.zoom.resizeTextMinSize = 11;
            panel.zoom.resizeTextMaxSize = 18;
            panel.dots = (RectTransform)NewUi("Steps", stripRect).transform;
            Place(panel.dots, new Vector2(PictureW / 2f - 10f - side / 2f, 0f), new Vector2(side, Dot));

            panel.description = NewText("Description", rect, font, 22, TextAnchor.UpperLeft);
            Place((RectTransform)panel.description.transform,
                new Vector2(Width / 2f - Pad - TextW / 2f, 0f), new Vector2(TextW, PictureH));
            panel.description.resizeTextForBestFit = true;
            panel.description.resizeTextMinSize = 13;
            panel.description.resizeTextMaxSize = 22;
            panel.Clear();
        }

        private void Update()
        {
            try
            {
                GameObject at = selected != null ? selected() : null;
                // A pad or keyboard move wins over the pointer until the mouse moves again.
                if (at != lastSelected)
                {
                    lastSelected = at;
                    hovered = null;
                }
                // Only a real move of the pointer (a few pixels) counts as a hover, so a cursor
                // resting over the list doesn't take over from the pad.
                Vector3 mouse = Input.mousePosition;
                if ((mouse - lastMouse).sqrMagnitude > 4f)
                {
                    lastMouse = mouse;
                    hovered = RowUnder(mouse);
                }
                RectTransform holder = hovered != null ? hovered : ListFollow.RowOf(at, list);
                if (holder != null && holder.GetComponent<BenchmarkRow.Marker>() != null) { ShowBenchmark(); return; }
                MenuRows.RowView row = holder != null ? holder.GetComponent<MenuRows.RowView>() : null;
                MenuChoice choice = row != null ? row.Choice : null;
                // On Save, Cancel or nothing, the last row stays in view.
                if (choice == null) return;
                string language = Lang.Code;
                bool available = choice.Available;
                int index = choice.GetOption();
                if (choice == shown && index == shownIndex && language == shownLanguage && available == shownAvailable) return;
                Show(choice, index);
                shownLanguage = language;
                shownAvailable = available;
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Graphics Plus preview: " + error);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            shown = null;
            hovered = null;
            lastSelected = null;
            lastMouse = Input.mousePosition;   // a pointer resting over a row is not a hover until it moves
        }

        /// <summary>The settings row under the pointer, if it is over the visible part of the list.</summary>
        private RectTransform RowUnder(Vector3 mouse)
        {
            if (list == null || view == null) return null;
            Canvas canvas = list.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            canvas = canvas.rootCanvas;
            Camera eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.RectangleContainsScreenPoint(view, mouse, eye)) return null;
            for (int i = 0; i < list.childCount; i++)
            {
                var child = list.GetChild(i) as RectTransform;
                if (child == null || !child.gameObject.activeInHierarchy) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(child, mouse, eye)) continue;
                return child;
            }
            return null;
        }

        private void OnDisable() { Clear(); }

        private void OnDestroy() { Clear(); }

        private void Show(MenuChoice choice, int index)
        {
            if (choice != shown) Forget();
            shown = choice;
            shownIndex = index;
            benchShown = false;
            string key = choice.Entry.Definition.Key;
            description.text = Description(choice);
            if (!choice.Available)
                description.text += "\n" + Lang.F("Turn on {0} to use this.", "Bật {0} để dùng mục này.", choice.Parent.Title);

            Texture2D texture;
            if (!cache.TryGetValue(index, out texture))
            {
                texture = Load(key + "." + index);
                cache[index] = texture;
            }
            bool hasPicture = texture != null;
            picture.texture = texture;
            picture.color = hasPicture ? Color.white : new Color(0f, 0f, 0f, 0.25f);
            note.gameObject.SetActive(!hasPicture);
            strip.SetActive(hasPicture);
            if (hasPicture)
            {
                object[] values = choice.Values;
                string label = choice.Display(values[index]);
                if (Equals(values[index], choice.Entry.DefaultValue)) label += "  (" + Lang.T("default", "mặc định") + ")";
                value.text = label;
                float times = Zoom(key);
                zoom.text = times > 1.05f ? Lang.F("{0}x zoom", "Phóng to {0} lần", times.ToString("0.#")) : "";
                ShowSteps(values, index, choice.Entry.DefaultValue);
            }
            else
            {
                note.text = key == "LodBias" || key == "FullResTextures"
                    ? Lang.T("No picture: this makes no visible difference in the game's own kitchens, which load every texture and model at full detail at any Quality.",
                             "Không có ảnh: tùy chọn này không tạo khác biệt nhìn thấy được trong các bếp của game, vốn đã tải mọi kết cấu và mô hình ở mức chi tiết đầy đủ ở mọi mức Chất lượng.")
                    : key == "Anisotropic"
                    ? Lang.T("No picture: the camera looks almost straight down on the kitchens, so floors and counters are never seen at the steep angle where this sharpens them.",
                             "Không có ảnh: máy quay nhìn gần như thẳng xuống bếp, nên sàn và mặt quầy không bao giờ bị nhìn nghiêng đủ để tùy chọn này làm chúng nét hơn.")
                    : key == "ShadowCascades"
                    ? Lang.T("No picture: in the sunny kitchens tried, even with shadows drawn 150 m out, every value gave exactly the same picture.",
                             "Không có ảnh: ở các bếp có nắng đã thử, kể cả khi bóng được vẽ xa 150 m, mọi giá trị đều cho cùng một hình.")
                    : Lang.T("No picture for this setting.", "Không có ảnh cho cài đặt này.");
            }
        }

        /// <summary>A dot per value, right-aligned: the one shown lit, the default tinted.</summary>
        private void ShowSteps(object[] values, int index, object byDefault)
        {
            while (dotImages.Count < values.Length)
            {
                Image made = NewUi("Dot", dots).AddComponent<Image>();
                made.raycastTarget = false;
                dotImages.Add(made);
            }
            float width = values.Length * Dot + (values.Length - 1) * DotGap;
            float right = dots.sizeDelta.x / 2f;
            for (int i = 0; i < dotImages.Count; i++)
            {
                Image dot = dotImages[i];
                bool used = i < values.Length;
                dot.gameObject.SetActive(used);
                if (!used) continue;
                bool current = i == index;
                float size = current ? Dot + 4f : Dot;
                Place(dot.rectTransform, new Vector2(right - width + i * (Dot + DotGap) + Dot / 2f, 0f), new Vector2(size, size));
                dot.color = current ? Ink : Equals(values[i], byDefault) ? DotDefault : DotOff;
            }
        }

        /// <summary>The benchmark row: no picture, its explanation in the picture's place.</summary>
        private void ShowBenchmark()
        {
            string language = Lang.Code;
            if (benchShown && language == shownLanguage)
            {
                if (Time.unscaledTime > benchRefresh) { note.text = BenchmarkRow.Description; benchRefresh = Time.unscaledTime + 0.5f; }
                return;
            }
            Clear();
            benchShown = true;
            shownLanguage = language;
            picture.color = new Color(0f, 0f, 0f, 0.25f);
            strip.SetActive(false);
            note.gameObject.SetActive(true);
            note.text = BenchmarkRow.Description;
            description.text = "";
        }

        /// <summary>Lets go of the pictures of the row that was shown.</summary>
        private void Forget()
        {
            foreach (Texture2D texture in cache.Values)
                if (texture != null) Destroy(texture);
            cache.Clear();
        }

        private void Clear()
        {
            benchShown = false;
            Forget();
            shown = null;
            shownIndex = -1;
            if (picture != null) picture.texture = null;
        }

        private static string Description(MenuChoice choice)
        {
            foreach (Settings.Row row in Settings.Rows)
                if (row.Entry == choice.Entry) return Settings.Description(row);
            return "";
        }

        /// <summary>How many times the pictures of <paramref name="key"/> are enlarged.</summary>
        private static float Zoom(string key)
        {
            if (zooms == null)
            {
                zooms = new Dictionary<string, float>();
                using (Stream stream = typeof(PreviewPanel).Assembly.GetManifestResourceStream("GraphicsPlus.preview.zoom.tsv"))
                {
                    if (stream != null)
                        using (var reader = new StreamReader(stream))
                        {
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                string[] cells = line.Split('\t');
                                float times;
                                if (cells.Length >= 2 && float.TryParse(cells[1], System.Globalization.NumberStyles.Float,
                                        System.Globalization.CultureInfo.InvariantCulture, out times))
                                    zooms[cells[0]] = times;
                            }
                        }
                }
            }
            float found;
            return zooms.TryGetValue(key, out found) ? found : 1f;
        }

        /// <summary>The picture called <paramref name="name"/>, or null when there is none.</summary>
        private static Texture2D Load(string name)
        {
            using (Stream stream = typeof(PreviewPanel).Assembly.GetManifestResourceStream("GraphicsPlus.preview." + name + ".jpg"))
            {
                if (stream == null) return null;
                var data = new byte[stream.Length];
                int read = 0;
                while (read < data.Length)
                {
                    int n = stream.Read(data, read, data.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                var loaded = new Texture2D(2, 2, TextureFormat.RGB24, false)
                {
                    name = "GraphicsPlus preview " + name,
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                if (!ImageConversion.LoadImage(loaded, data, true))
                {
                    Destroy(loaded);
                    return null;
                }
                return loaded;
            }
        }

        private static GameObject NewUi(string name, Transform parent)
        {
            var made = new GameObject(name, typeof(RectTransform));
            made.layer = parent.gameObject.layer;
            made.transform.SetParent(parent, false);
            return made;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Text NewText(string name, RectTransform parent, Font font, int size, TextAnchor anchor)
        {
            Text text = NewUi(name, parent).AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Ink;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }
    }
}
