using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// Words over stations, on one overlay canvas, projected from their world anchor each frame
    /// (the FxLabels way: size follows the camera zoom). Optional progress bar under the text.
    /// </summary>
    public static class Labels
    {
        private const int FontSize = 40;
        // Letter height at the station, in metres, and its on-screen limits in pixels.
        private const float Metres = 0.3f, MinPixels = 14f, MaxPixels = 44f;
        private const float BarWidth = 150f, BarHeight = 14f;

        private sealed class Entry
        {
            internal Transform Anchor;
            internal float Top;
            internal float TopAt = -10f;
            internal RectTransform Rect;
            internal Text Text;
            internal RectTransform Bar, Fill;
            internal Image FillImage;
            internal bool HasBar;
        }

        private static readonly Dictionary<object, Entry> s_entries = new Dictionary<object, Entry>();
        private static readonly List<object> s_gone = new List<object>();
        private static Canvas s_canvas;
        private static RectTransform s_layer;

        /// <summary>Adds or updates the label under <paramref name="key"/>. progress01 &lt; 0: no bar.</summary>
        public static void Put(object key, Transform anchor, string text, float progress01, Color tint)
        {
            if (key == null || anchor == null) return;
            Ui.Ensure();
            if (!Layer()) return;
            Entry entry;
            if (!s_entries.TryGetValue(key, out entry))
            {
                entry = Make();
                s_entries[key] = entry;
            }
            if (entry.Anchor != anchor)
            {
                entry.Anchor = anchor;
                entry.TopAt = -10f;
            }
            if (entry.Text.text != text) entry.Text.text = text ?? "";
            if (entry.Text.font != GameArt.Header) entry.Text.font = GameArt.Header;
            entry.Text.color = tint;
            bool bar = progress01 >= 0f;
            if (bar != entry.HasBar)
            {
                entry.HasBar = bar;
                entry.Bar.gameObject.SetActive(bar);
                entry.Text.rectTransform.offsetMin = new Vector2(0f, bar ? BarHeight + 6f : 0f);
            }
            if (bar)
            {
                entry.Fill.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);
                Color fill = tint;
                fill.a = 1f;
                entry.FillImage.color = fill;
            }
        }

        public static void Remove(object key)
        {
            Entry entry;
            if (key == null || !s_entries.TryGetValue(key, out entry)) return;
            s_entries.Remove(key);
            if (entry.Rect != null) Object.Destroy(entry.Rect.gameObject);
        }

        public static void Clear()
        {
            foreach (Entry entry in s_entries.Values)
                if (entry.Rect != null) Object.Destroy(entry.Rect.gameObject);
            s_entries.Clear();
        }

        internal static void Frame(bool hidden)
        {
            if (s_canvas == null) return;
            Camera camera = Ui.GameCamera();
            bool show = !hidden && camera != null && s_entries.Count > 0;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            if (!show) return;
            s_canvas.sortingOrder = Ui.BaseOrder();
            float scale = Mathf.Max(0.01f, s_canvas.scaleFactor);
            float now = Time.unscaledTime;
            s_gone.Clear();
            foreach (KeyValuePair<object, Entry> pair in s_entries)
            {
                Entry entry = pair.Value;
                if (entry.Anchor == null || entry.Rect == null)
                {
                    s_gone.Add(pair.Key);
                    continue;
                }
                // Plants and crates change size; measure the anchor's top now and then, not every frame.
                if (now - entry.TopAt > 2f)
                {
                    entry.TopAt = now;
                    entry.Top = TopOf(entry.Anchor);
                }
                Vector3 at = entry.Anchor.position + Vector3.up * entry.Top;
                Vector3 screen = camera.WorldToScreenPoint(at);
                bool visible = screen.z > 0f && entry.Anchor.gameObject.activeInHierarchy;
                if (entry.Rect.gameObject.activeSelf != visible) entry.Rect.gameObject.SetActive(visible);
                if (!visible) continue;
                float perMetre = Mathf.Max(1f, ((Vector2)camera.WorldToScreenPoint(at + camera.transform.up) - (Vector2)screen).magnitude);
                float height = Mathf.Clamp(Metres * perMetre, MinPixels, MaxPixels) / scale;
                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(s_layer, screen, null, out local)) continue;
                entry.Rect.anchoredPosition = local;
                float size = height / FontSize;
                entry.Rect.localScale = new Vector3(size, size, 1f);
            }
            for (int i = 0; i < s_gone.Count; i++) Remove(s_gone[i]);
        }

        /// <summary>Height over the anchor's pivot to draw at: its renderers' top + 0.35 m (0.8 m with none).</summary>
        private static float TopOf(Transform anchor)
        {
            bool any = false;
            float top = 0f;
            foreach (Renderer renderer in anchor.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer == null || !renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                float y = renderer.bounds.max.y;
                if (!any || y > top) top = y;
                any = true;
            }
            if (!any) return 0.8f;
            // Anything far above is an effect or a hidden icon, not the station's top.
            return Mathf.Clamp(top - anchor.position.y, 0f, 2.5f) + 0.35f;
        }

        private static Entry Make()
        {
            var entry = new Entry();
            entry.Rect = Ui.Child(s_layer, "LF_Label");
            entry.Rect.anchorMin = entry.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            entry.Rect.pivot = new Vector2(0.5f, 0f);
            entry.Rect.sizeDelta = new Vector2(1200f, FontSize * 1.2f + BarHeight + 6f);

            entry.Text = Ui.AddText(entry.Rect, GameArt.Header, FontSize, Color.white, TextAnchor.LowerCenter);
            Ui.Stretch(entry.Text.rectTransform);
            Outline outline = entry.Text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);

            Image back = Ui.AddImage(entry.Rect, "LF_Bar", null, new Color(0.08f, 0.05f, 0.03f, 0.85f));
            entry.Bar = back.rectTransform;
            entry.Bar.anchorMin = entry.Bar.anchorMax = entry.Bar.pivot = new Vector2(0.5f, 0f);
            entry.Bar.sizeDelta = new Vector2(BarWidth, BarHeight);
            RectTransform track = Ui.Child(entry.Bar, "LF_Track");
            Ui.Stretch(track);
            track.offsetMin = new Vector2(3f, 3f);
            track.offsetMax = new Vector2(-3f, -3f);
            entry.FillImage = Ui.AddImage(track, "LF_Fill", null, Color.white);
            entry.Fill = entry.FillImage.rectTransform;
            Ui.Stretch(entry.Fill);
            entry.Bar.gameObject.SetActive(false);
            return entry;
        }

        private static bool Layer()
        {
            if (s_layer != null) return true;
            s_canvas = Ui.MakeCanvas("LF_Labels", Ui.BaseOrder());
            s_canvas.enabled = false;
            s_layer = Ui.Child(s_canvas.transform, "LF_Words");
            Ui.Stretch(s_layer);
            return true;
        }
    }
}
