using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// Badges over stations, on one overlay canvas, projected from their world anchor each frame
    /// (the FxLabels way: size follows the camera zoom). A badge is a row of icons and short numbers;
    /// the station nearest a chef shows its words instead. Optional progress bar under the row.
    /// </summary>
    public static class Labels
    {
        private const int FontSize = 40;
        private const float IconSize = 84f;
        // Letter height at the station, in metres, and its on-screen limits in pixels.
        private const float Metres = 0.3f, MinPixels = 14f, MaxPixels = 44f;
        private const float BarWidth = 150f, BarHeight = 14f;
        // A chef this close (metres, flat) to a station reads its words.
        private const float NearReach = 1.7f;
        private const char Mark = '\u0001';

        /// <summary>The tint of a label that is out of reach or idle; its icons fade with it.</summary>
        public static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);

        /// <summary>An icon inside label text: "good:tomato", "dish:pizza", "coin", "wood", "lock", "tick"...</summary>
        public static string I(string key)
        {
            return Mark + key + Mark;
        }

        private sealed class Part
        {
            internal Graphic G;
            internal Color Base;
            internal bool Icon;
        }

        private sealed class Entry
        {
            internal Transform Anchor;
            internal float Top;
            internal float TopAt = -10f;
            internal RectTransform Rect, Row;
            internal string Far, Near, Shown;
            internal bool NearNow;
            internal Color Tint = Color.white;
            internal readonly List<Part> Parts = new List<Part>();
            internal RectTransform Bar, Fill;
            internal Image FillImage;
            internal bool HasBar;
        }

        private static readonly Dictionary<object, Entry> s_entries = new Dictionary<object, Entry>();
        private static readonly List<object> s_gone = new List<object>();
        private static readonly List<Vector3> s_chefs = new List<Vector3>();
        private static Canvas s_canvas;
        private static RectTransform s_layer;

        /// <summary>
        /// Adds or updates the label under <paramref name="key"/>: <paramref name="far"/> for everyone, <paramref name="near"/>
        /// (null: the same) when a chef stands at it. Either may hold icons (<see cref="I"/>). progress01 &lt; 0: no bar.
        /// </summary>
        public static void Put(object key, Transform anchor, string far, string near, float progress01, Color tint)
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
            entry.Far = far ?? "";
            entry.Near = near;
            if (entry.Tint != tint)
            {
                entry.Tint = tint;
                Paint(entry);
            }
            Show(entry);
            bool bar = progress01 >= 0f;
            if (bar != entry.HasBar)
            {
                entry.HasBar = bar;
                entry.Bar.gameObject.SetActive(bar);
                entry.Row.anchoredPosition = new Vector2(0f, bar ? BarHeight + 6f : 0f);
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

        // Rebuilds the row when the wanted text changed (rare: values change by the game minute).
        private static void Show(Entry entry)
        {
            string want = entry.NearNow && entry.Near != null ? entry.Near : entry.Far;
            if (want == entry.Shown) return;
            entry.Shown = want;
            foreach (Part part in entry.Parts)
                if (part.G != null) Object.Destroy(part.G.gameObject);
            entry.Parts.Clear();
            string[] bits = want.Split(Mark);
            for (int i = 0; i < bits.Length; i++)
            {
                if (bits[i].Length == 0) continue;
                Sprite sprite;
                Color colour;
                if (i % 2 == 1 && Icons.Get(bits[i], out sprite, out colour))
                {
                    Image image = Ui.AddImage(entry.Row, "LF_Icon", sprite, colour);
                    image.type = Image.Type.Simple;
                    image.preserveAspect = true;
                    LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
                    // A coin sits beside its number like a currency mark: smaller than the goods and dish pictures.
                    layout.preferredWidth = layout.preferredHeight = bits[i] == "coin" ? IconSize * 0.6f : IconSize;
                    Outline rim = image.gameObject.AddComponent<Outline>();
                    rim.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.75f);
                    rim.effectDistance = new Vector2(2.5f, -2.5f);
                    entry.Parts.Add(new Part { G = image, Base = colour, Icon = true });
                    continue;
                }
                Text text = Ui.AddText(entry.Row, GameArt.Header, FontSize, Color.white, TextAnchor.MiddleCenter);
                text.text = i % 2 == 1 ? Icons.Word(bits[i]) : bits[i];
                Outline outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.9f);
                outline.effectDistance = new Vector2(3f, -3f);
                entry.Parts.Add(new Part { G = text, Base = Color.white });
            }
            Paint(entry);
            entry.Row.gameObject.SetActive(entry.Parts.Count > 0);
        }

        // Words take the tint; icons keep their colours, greyed with a dim label.
        private static void Paint(Entry entry)
        {
            bool dim = entry.Tint == Dim;
            foreach (Part part in entry.Parts)
            {
                if (part.G == null) continue;
                if (!part.Icon) part.G.color = entry.Tint;
                else part.G.color = dim ? new Color(part.Base.r * 0.6f, part.Base.g * 0.6f, part.Base.b * 0.6f, 0.85f) : part.Base;
            }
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
            MarkNear();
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
                Show(entry);
                bool visible = screen.z > 0f && entry.Anchor.gameObject.activeInHierarchy && (entry.Parts.Count > 0 || entry.HasBar);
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

        // Each chef reads the one labelled station nearest to it (words of every station in reach would overlap).
        private static void MarkNear()
        {
            s_chefs.Clear();
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                {
                    PlayerIDProvider p = all._items[i];
                    if (p != null && p.gameObject.activeInHierarchy && p.GetComponent<PlayerControls>() != null) s_chefs.Add(p.transform.position);
                }
            foreach (Entry entry in s_entries.Values) entry.NearNow = false;
            foreach (Vector3 chef in s_chefs)
            {
                Entry best = null;
                float bestSq = NearReach * NearReach;
                foreach (Entry entry in s_entries.Values)
                {
                    if (entry.Near == null || entry.Anchor == null) continue;
                    Vector3 d = entry.Anchor.position - chef;
                    float sq = d.x * d.x + d.z * d.z;
                    if (sq < bestSq) { bestSq = sq; best = entry; }
                }
                if (best != null) best.NearNow = true;
            }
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
            entry.Rect.sizeDelta = new Vector2(1200f, IconSize + BarHeight + 6f);

            entry.Row = Ui.Row(entry.Rect, "LF_Row", 6f);
            entry.Row.anchorMin = entry.Row.anchorMax = entry.Row.pivot = new Vector2(0.5f, 0f);
            entry.Row.anchoredPosition = Vector2.zero;
            ContentSizeFitter fit = entry.Row.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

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
