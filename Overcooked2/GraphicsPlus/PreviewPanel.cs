using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>
    /// The preview beside the settings list (Advanced Graphics and the pause menu's Graphics
    /// screen): for the selected row, a picture of the same spot in the game with the setting at
    /// two values side by side, each labelled with its value, and the setting's description
    /// under it. The list shrinks to the left half of the screen to make room. With a mouse, the
    /// preview follows the row under the pointer; a pad or keyboard move goes back to the
    /// selected row.
    ///
    /// The pictures are screenshots from the game itself (every other setting at its default),
    /// kept in the DLL as GraphicsPlus.preview.&lt;config key&gt;.jpg: the left and right halves
    /// are 640x360 each. Settings whose change is too small to see at full size are shown
    /// enlarged, marked "2x zoom". Only the picture on screen is kept in memory.
    /// </summary>
    internal sealed class PreviewPanel : MonoBehaviour
    {
        /// <summary>The values in the left and right halves of each picture, by config key.</summary>
        private static readonly Dictionary<string, object[]> Sides = new Dictionary<string, object[]>
        {
            { "Enabled", new object[] { false, true } },
            { "Miniature", new object[] { MiniatureMode.Off, MiniatureMode.Strong } },
            { "KitchenLights", new object[] { false, true } },
            { "KitchenLightStrength", new object[] { 0.25f, 2f } },
            { "FilmLook", new object[] { false, true } },
            { "HeatHaze", new object[] { false, true } },
            { "Outlines", new object[] { OutlineMode.Off, OutlineMode.Bold } },
            { "RichMaterials", new object[] { false, true } },
            { "LiveLamps", new object[] { false, true } },
            { "FloorReflections", new object[] { 0f, 1f } },
            { "LightShafts", new object[] { 0f, 1.5f } },
            { "RenderScale", new object[] { 1f, 2f } },
            { "AntiAliasing", new object[] { AntiAliasingMode.Off, AntiAliasingMode.Msaa8x } },
            { "Shadows", new object[] { ShadowMode.Off, ShadowMode.Soft } },
            { "ShadowResolution", new object[] { ShadowRes.Low, ShadowRes.Ultra } },
            { "ShadowCascades", new object[] { ShadowCascadeMode.One, ShadowCascadeMode.Four } },
            { "ShadowDistance", new object[] { 10f, 60f } },
            { "AmbientOcclusion", new object[] { false, true } },
            { "AOIntensity", new object[] { 0.25f, 3f } },
            { "AORadius", new object[] { 1f, 0.15f } },
            { "AOQuality", new object[] { AoQuality.Low, AoQuality.High } },
            { "BetterAO", new object[] { false, true } },
            { "PixelLights", new object[] { 2, 16 } },
            { "Anisotropic", new object[] { AnisoMode.Off, AnisoMode.X16 } },
            { "Bloom", new object[] { false, true } },
            { "BloomIntensity", new object[] { 0.1f, 2f } },
            { "BloomThreshold", new object[] { 1.5f, 0.5f } },
            { "Vignette", new object[] { false, true } },
            { "Saturation", new object[] { 0.5f, 1.5f } },
            { "Contrast", new object[] { 0.8f, 1.3f } },
            { "Brightness", new object[] { -0.5f, 0.5f } },
        };

        /// <summary>Pictures that show a small part of the screen enlarged twice.</summary>
        private static readonly HashSet<string> Zoomed = new HashSet<string>
        {
            "RenderScale", "AntiAliasing", "Anisotropic", "ShadowResolution", "ShadowCascades",
            "AOQuality", "RichMaterials", "LiveLamps", "PixelLights",
        };

        private static readonly Color Panel = new Color(0.20f, 0.33f, 0.48f, 1f);
        private static readonly Color Ink = new Color(0.953f, 0.918f, 0.929f, 1f);
        private static readonly Color Tag = new Color(0f, 0f, 0f, 0.55f);

        private Func<GameObject> selected;
        private RectTransform list;
        private RectTransform view;
        private GameObject lastSelected;
        private Vector3 lastMouse;
        private RectTransform hovered;
        private RawImage picture;
        private Text left, right, zoom, note, description;
        private GameObject leftTag, rightTag, zoomTag;
        private Texture2D texture;
        private MenuChoice shown;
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
            Place(rect, new Vector2(450f, 18f), new Vector2(830f, 370f));
            Image back = root.AddComponent<Image>();
            back.color = Panel;
            back.raycastTarget = false;

            PreviewPanel panel = root.AddComponent<PreviewPanel>();
            panel.selected = selected;
            panel.list = list;
            T17ScrollView scrollView = scroll.GetComponent<T17ScrollView>();
            panel.view = scrollView != null && scrollView.m_ViewPort != null ? scrollView.m_ViewPort : scroll;

            GameObject pictureObject = NewUi("Picture", rect);
            Place((RectTransform)pictureObject.transform, new Vector2(0f, 59f), new Vector2(810f, 228f));
            panel.picture = pictureObject.AddComponent<RawImage>();
            panel.picture.raycastTarget = false;

            panel.note = NewText("Note", (RectTransform)pictureObject.transform, font, 26, TextAnchor.MiddleCenter);
            Place((RectTransform)panel.note.transform, Vector2.zero, new Vector2(700f, 200f));

            panel.leftTag = NewTag("Left", (RectTransform)pictureObject.transform, font, new Vector2(-202.5f, 96f), out panel.left);
            panel.rightTag = NewTag("Right", (RectTransform)pictureObject.transform, font, new Vector2(202.5f, 96f), out panel.right);
            panel.zoomTag = NewTag("Zoom", (RectTransform)pictureObject.transform, font, new Vector2(0f, -96f), out panel.zoom);

            panel.description = NewText("Description", rect, font, 24, TextAnchor.UpperLeft);
            Place((RectTransform)panel.description.transform, new Vector2(0f, -122f), new Vector2(800f, 116f));
            panel.description.resizeTextForBestFit = true;
            panel.description.resizeTextMinSize = 15;
            panel.description.resizeTextMaxSize = 24;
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
                if (choice == shown && language == shownLanguage && available == shownAvailable) return;
                Show(choice);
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

        private void Show(MenuChoice choice)
        {
            shown = choice;
            benchShown = false;
            string key = choice.Entry.Definition.Key;
            description.text = Description(choice);
            if (!choice.Available)
                description.text += "\n" + Lang.F("Turn on {0} to use this.", "Bật {0} để dùng mục này.", choice.Parent.Title);

            Texture2D next = Load(key);
            if (texture != null) Destroy(texture);
            texture = next;
            object[] sides;
            bool hasPicture = texture != null && Sides.TryGetValue(key, out sides);
            picture.texture = texture;
            picture.color = hasPicture ? Color.white : new Color(0f, 0f, 0f, 0.25f);
            leftTag.SetActive(hasPicture);
            rightTag.SetActive(hasPicture);
            zoomTag.SetActive(hasPicture && Zoomed.Contains(key));
            note.gameObject.SetActive(!hasPicture);
            if (hasPicture)
            {
                sides = Sides[key];
                left.text = choice.Display(sides[0]);
                right.text = choice.Display(sides[1]);
                zoom.text = Lang.T("2x zoom", "Phóng to 2 lần");
            }
            else
            {
                note.text = key == "LodBias" || key == "FullResTextures"
                    ? Lang.T("No picture: this makes no visible difference in the game's own kitchens, which load every texture and model at full detail at any Quality.",
                             "Không có ảnh: tùy chọn này không tạo khác biệt nhìn thấy được trong các bếp của game, vốn đã tải mọi kết cấu và mô hình ở mức chi tiết đầy đủ ở mọi mức Chất lượng.")
                    : Lang.T("No picture for this setting.", "Không có ảnh cho cài đặt này.");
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
            leftTag.SetActive(false);
            rightTag.SetActive(false);
            zoomTag.SetActive(false);
            note.gameObject.SetActive(true);
            note.text = BenchmarkRow.Description;
            description.text = "";
        }

        private void Clear()
        {
            benchShown = false;
            if (texture != null) Destroy(texture);
            texture = null;
            shown = null;
            if (picture != null) picture.texture = null;
        }

        private static string Description(MenuChoice choice)
        {
            foreach (Settings.Row row in Settings.Rows)
                if (row.Entry == choice.Entry) return Settings.Description(row);
            return "";
        }

        /// <summary>The picture for <paramref name="key"/>, or null when there is none.</summary>
        private static Texture2D Load(string key)
        {
            using (Stream stream = typeof(PreviewPanel).Assembly.GetManifestResourceStream("GraphicsPlus.preview." + key + ".jpg"))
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
                    name = "GraphicsPlus preview " + key,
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

        /// <summary>A label on a dark strip over the picture.</summary>
        private static GameObject NewTag(string name, RectTransform parent, Font font, Vector2 position, out Text text)
        {
            GameObject strip = NewUi(name, parent);
            Place((RectTransform)strip.transform, position, new Vector2(240f, 36f));
            Image back = strip.AddComponent<Image>();
            back.color = Tag;
            back.raycastTarget = false;
            text = NewText("Text", (RectTransform)strip.transform, font, 24, TextAnchor.MiddleCenter);
            Place((RectTransform)text.transform, Vector2.zero, new Vector2(232f, 34f));
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 24;
            return strip;
        }
    }
}
