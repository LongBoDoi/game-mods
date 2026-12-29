using System;
using UnityEngine;
using UnityEngine.UI;

namespace GraphicsPlus
{
    /// <summary>The benchmark's strip while it runs, top left over the game: kitchen, what is being
    /// tested, the frame rate, a progress bar, and how to stop. Refreshed four times a second,
    /// the same for every test, and text is only rebuilt when it changes, so it costs the same
    /// little in every test.</summary>
    internal sealed class BenchOverlay : MonoBehaviour
    {
        internal string Kitchen = "";
        internal string Status = "";
        internal float Fps;
        internal int Served;

        private static readonly Color Orange = new Color(0.96f, 0.55f, 0.13f, 1f);

        private Func<float> progress;
        private Text line;
        private Text hint;
        private Text percent;
        private RectTransform fill;
        private float nextRefresh, nextFps;
        private float shownFps, shownFill = -1f;
        private string lineKitchen, lineStatus;
        private int lineFps = -1, hintServed = -1;
        private int shownPercent = -1;

        internal static BenchOverlay Create(Font font, Func<float> progress)
        {
            var root = new GameObject(MenuRows.Prefix + "BenchmarkOverlay");
            DontDestroyOnLoad(root);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            BenchOverlay overlay = root.AddComponent<BenchOverlay>();
            overlay.progress = progress;

            RectTransform back = Box("Back", root.transform, new Vector2(24f, -24f), new Vector2(980f, 118f), new Color(0.05f, 0.08f, 0.12f, 0.72f));

            overlay.line = Make("Line", back, font, 32, new Vector2(18f, -10f), 950f);

            // The bar: a dark track and an orange fill (the benchmark button's colour) that grows
            // by its right anchor, with the percentage beside it.
            RectTransform track = Box("Track", back, new Vector2(18f, -56f), new Vector2(860f, 14f), new Color(1f, 1f, 1f, 0.15f));
            overlay.fill = Box("Fill", track, Vector2.zero, Vector2.zero, Orange);
            overlay.fill.anchorMin = Vector2.zero;
            overlay.fill.anchorMax = new Vector2(0f, 1f);
            overlay.fill.offsetMin = overlay.fill.offsetMax = Vector2.zero;
            overlay.percent = Make("Percent", back, font, 22, new Vector2(892f, -50f), 80f);

            overlay.hint = Make("Hint", back, font, 22, new Vector2(18f, -80f), 950f);
            overlay.hint.color = new Color(1f, 1f, 1f, 0.7f);
            return overlay;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 at, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text Make(string name, RectTransform parent, Font font, int size, Vector2 at, float width)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(width, size + 10f);
            Text text = go.AddComponent<Text>();
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = size;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextRefresh) return;
            long mark = OwnTime.Start();
            nextRefresh = now + 0.25f;
            // The number changes twice a second, readable rather than flickering.
            if (now >= nextFps) { shownFps = Fps; nextFps = now + 0.5f; }

            int fps = Mathf.RoundToInt(shownFps);
            if (!ReferenceEquals(Kitchen, lineKitchen) || !ReferenceEquals(Status, lineStatus) || fps != lineFps)
            {
                lineKitchen = Kitchen; lineStatus = Status; lineFps = fps;
                line.text = Lang.T("BENCHMARK", "ĐO HIỆU NĂNG") + "  ·  " + Kitchen + "  ·  " + Status
                    + (fps > 0 ? "  ·  " + fps + " fps" : "");
            }
            if (Served != hintServed)
            {
                hintServed = Served;
                hint.text = Lang.T("Back / Esc: stop (nothing changes)", "Quay lại / Esc: dừng (không thay đổi gì)")
                    + (Served > 0 ? "   ·   " + Lang.F("{0} served", "đã giao {0} món", Served) : "");
            }

            float p = 0f;
            try { if (progress != null) p = Mathf.Clamp01(progress()); }
            catch (Exception) { }
            if (Mathf.Abs(p - shownFill) >= 0.001f) { shownFill = p; fill.anchorMax = new Vector2(p, 1f); }
            int pc = Mathf.FloorToInt(p * 100f);
            if (pc != shownPercent) { shownPercent = pc; percent.text = pc + "%"; }
            OwnTime.Stop(mark, OwnTime.Strip);
        }
    }
}
