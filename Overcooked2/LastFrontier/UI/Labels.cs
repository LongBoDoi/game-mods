using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace LastFrontier.UI
{
    /// <summary>
    /// Badges over stations, on one overlay canvas, projected from their world anchor each frame
    /// (the FxLabels way: size follows the camera zoom). A badge is a row of icons and short numbers;
    /// the station nearest a chef shows its words instead. Optional progress bar under the row.
    /// With ChefCam's views (split screen, a view per monitor, or one view on another monitor), each view gets copies
    /// of the labels on a canvas of its own UI camera, placed through that view's camera and cut off at its edge.
    /// Prompt and Tutorial draw into the same views through <see cref="Views"/> and <see cref="ViewCanvases"/>.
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
        internal const char Mark = '\u0001';
        // Under all of the game's own UI (its order tickets and kitchen icons sit on overlay canvases of order 0) and the
        // mod's HUD: labels belong to the world, which every screen overlay covers.
        private const int Order = -1;

        /// <summary>The tint of a label that is out of reach or idle; its icons fade with it.</summary>
        public static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);

        /// <summary>An icon inside label text: "good:tomato", "dish:pizza", "coin", "wood", "lock", "tick"...</summary>
        public static string I(string key)
        {
            return Mark + key + Mark;
        }

        internal sealed class Part
        {
            internal Graphic G;
            internal Color Base;
            internal bool Icon;
        }

        internal sealed class Entry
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
            internal int Version;   // bumped when the look changes, so the views' copies are made again
        }

        /// <summary>A ChefCam view and its copies of the labels.</summary>
        internal sealed class View
        {
            internal Camera World, Ui;
            internal IList Chefs;   // ChefCam's own list of the chefs this view follows (null: unknown)
            internal Canvas Canvas;
            internal RectTransform Layer;
            internal readonly Dictionary<Entry, Copy> Copies = new Dictionary<Entry, Copy>();
            internal readonly List<KeyValuePair<float, Transform>> Stack = new List<KeyValuePair<float, Transform>>();
        }

        internal sealed class Copy
        {
            internal RectTransform Rect, Fill;
            internal Image FillImage;
            internal int Version;
        }

        private static readonly Dictionary<object, Entry> s_entries = new Dictionary<object, Entry>();
        private static readonly List<object> s_gone = new List<object>();
        private static readonly List<Vector3> s_chefs = new List<Vector3>();
        private static readonly List<KeyValuePair<float, Transform>> s_stack = new List<KeyValuePair<float, Transform>>();
        private static Canvas s_canvas;
        private static RectTransform s_layer;
        private static readonly List<View> s_views = new List<View>();
        private static readonly List<Camera> s_wanted = new List<Camera>();   // world, UI, world, UI...
        private static readonly List<IList> s_wantedChefs = new List<IList>();
        private static FieldInfo s_chefCamAll, s_viewWorld, s_viewUi, s_viewChefs;
        private static bool s_chefCamLooked;
        private static int s_syncedFrame = -1;
        // Every canvas drawn by a view's UI camera (labels, prompts, tutorial arrows), for Guard.
        private static readonly List<Canvas> s_viewCanvases = new List<Canvas>();
        private static bool s_guarded;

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
                entry.Version++;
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
            foreach (View v in s_views) Drop(v, entry);
        }

        public static void Clear()
        {
            foreach (Entry entry in s_entries.Values)
                if (entry.Rect != null) Object.Destroy(entry.Rect.gameObject);
            s_entries.Clear();
            DropViews();
        }

        // Rebuilds the row when the wanted text changed (rare: values change by the game minute).
        private static void Show(Entry entry)
        {
            string want = entry.NearNow && entry.Near != null ? entry.Near : entry.Far;
            if (want == entry.Shown) return;
            entry.Shown = want;
            entry.Version++;
            foreach (Part part in entry.Parts)
                if (part.G != null)
                {
                    // Out of the row first: Destroy waits for the frame's end, and a view's copy made before then would keep it.
                    part.G.transform.SetParent(null, false);
                    Object.Destroy(part.G.gameObject);
                }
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
            entry.Version++;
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
            bool split = Views().Count > 0;
            Camera camera = Ui.GameCamera();
            bool show = !hidden && camera != null && s_entries.Count > 0;
            bool whole = show && !split;
            if (s_canvas.enabled != whole) s_canvas.enabled = whole;
            const int order = Order;
            foreach (View v in s_views)
            {
                if (v.Canvas.enabled != show) v.Canvas.enabled = show;
                v.Canvas.sortingOrder = order;
            }
            if (!show) return;
            s_canvas.sortingOrder = order;
            float scale = Mathf.Max(0.01f, s_canvas.scaleFactor);
            float now = Time.unscaledTime;
            s_gone.Clear();
            s_stack.Clear();
            foreach (View v in s_views) v.Stack.Clear();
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
                Show(entry);
                bool live = entry.Anchor.gameObject.activeInHierarchy && (entry.Parts.Count > 0 || entry.HasBar);
                if (!split)
                {
                    Place(entry.Rect, camera, null, s_layer, scale, at, live);
                    if (live) s_stack.Add(new KeyValuePair<float, Transform>(Depth(camera, at, entry), entry.Rect));
                    continue;
                }
                foreach (View v in s_views)
                {
                    Copy copy = CopyOf(v, entry);
                    if (copy.Fill != null)
                    {
                        copy.Fill.anchorMax = entry.Fill.anchorMax;
                        copy.FillImage.color = entry.FillImage.color;
                    }
                    Place(copy.Rect, v.World, v.Ui, v.Layer, Mathf.Max(0.01f, v.Canvas.scaleFactor), at, live);
                    if (live) v.Stack.Add(new KeyValuePair<float, Transform>(Depth(v.World, at, entry), copy.Rect));
                }
            }
            Restack(s_stack);
            foreach (View v in s_views) Restack(v.Stack);
            for (int i = 0; i < s_gone.Count; i++) Remove(s_gone[i]);
        }

        // How far ahead of the camera a label stands; the one a chef reads counts as nearest of all.
        private static float Depth(Camera camera, Vector3 at, Entry entry)
        {
            return entry.NearNow && entry.Near != null ? float.MinValue : Vector3.Dot(at - camera.transform.position, camera.transform.forward);
        }

        /// <summary>Draw order: the farthest label first, so a nearer one (and the one a chef reads) covers it, as in the world.
        /// Only labels whose place changed are moved.</summary>
        private static void Restack(List<KeyValuePair<float, Transform>> stack)
        {
            stack.Sort(delegate(KeyValuePair<float, Transform> a, KeyValuePair<float, Transform> b) { return b.Key.CompareTo(a.Key); });
            for (int i = 0; i < stack.Count; i++)
                if (stack[i].Value.GetSiblingIndex() != i) stack[i].Value.SetSiblingIndex(i);
            // A label under the words a chef reads fades, so those words stay legible.
            s_read.Clear();
            foreach (KeyValuePair<float, Transform> item in stack)
                if (item.Key == float.MinValue) s_read.Add(Bounds(item.Value));
            foreach (KeyValuePair<float, Transform> item in stack)
            {
                bool under = false;
                if (item.Key != float.MinValue)
                {
                    Rect mine = Bounds(item.Value);
                    foreach (Rect read in s_read) under |= read.Overlaps(mine);
                }
                CanvasGroup group = item.Value.GetComponent<CanvasGroup>();
                float alpha = under ? 0.2f : 1f;
                if (group != null && group.alpha != alpha) group.alpha = alpha;
            }
        }

        private static readonly List<Rect> s_read = new List<Rect>();
        private static readonly Vector3[] s_corners = new Vector3[4];

        // A label's row (its icons and words) in its canvas's world space.
        private static Rect Bounds(Transform label)
        {
            var row = label.Find("LF_Row") as RectTransform;
            if (row == null || !row.gameObject.activeSelf) return new Rect(float.MaxValue, float.MaxValue, 0f, 0f);
            row.GetWorldCorners(s_corners);
            return Rect.MinMaxRect(s_corners[0].x, s_corners[0].y, s_corners[2].x, s_corners[2].y);
        }

        /// <summary>Puts a label over its world point as <paramref name="camera"/> sees it (ui: the canvas's camera, null for an overlay).</summary>
        private static void Place(RectTransform rect, Camera camera, Camera ui, RectTransform layer, float scale, Vector3 at, bool live)
        {
            Vector3 screen = camera.WorldToScreenPoint(at);
            bool visible = live && screen.z > 0f;
            if (rect.gameObject.activeSelf != visible) rect.gameObject.SetActive(visible);
            if (!visible) return;
            float perMetre = Mathf.Max(1f, ((Vector2)camera.WorldToScreenPoint(at + camera.transform.up) - (Vector2)screen).magnitude);
            // A view's canvas is scaled to its monitor (Fit), so the limits grow on a 4K monitor; the screen's stay in plain pixels.
            float k = ui != null ? scale : 1f;
            float height = Mathf.Clamp(Metres * perMetre, MinPixels * k, MaxPixels * k) / scale;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, ui, out local)) return;
            rect.anchoredPosition = local;
            float size = height / FontSize;
            rect.localScale = new Vector3(size, size, 1f);
        }

        /// <summary>
        /// ChefCam's views this frame (read by name, as it is optional), when every view has its own UI camera (two or more
        /// views, or one on another monitor); empty: draw screen-wide. ChefCam makes them again when players or settings
        /// change; so are the canvases here. Each view's canvas is fitted to it again every frame.
        /// </summary>
        internal static List<View> Views()
        {
            if (s_syncedFrame == Time.frameCount) return s_views;
            s_syncedFrame = Time.frameCount;
            s_wanted.Clear();
            s_wantedChefs.Clear();
            IList all = ChefCamViews();
            if (all != null)
                foreach (object view in all)
                {
                    var world = s_viewWorld.GetValue(view) as Camera;
                    var ui = s_viewUi.GetValue(view) as Camera;
                    if (world == null || ui == null)
                    {
                        s_wanted.Clear();
                        s_wantedChefs.Clear();
                        break;
                    }
                    s_wanted.Add(world);
                    s_wanted.Add(ui);
                    s_wantedChefs.Add(s_viewChefs != null ? s_viewChefs.GetValue(view) as IList : null);
                }
            bool same = s_wanted.Count == s_views.Count * 2;
            for (int i = 0; same && i < s_views.Count; i++)
                same = s_views[i].Canvas != null && s_views[i].World == s_wanted[2 * i] && s_views[i].Ui == s_wanted[2 * i + 1];
            if (!same)
            {
                DropViews();
                s_syncedFrame = Time.frameCount;
                for (int i = 0; i + 1 < s_wanted.Count; i += 2) s_views.Add(MakeView(s_wanted[i], s_wanted[i + 1], s_wantedChefs[i / 2], i / 2));
            }
            foreach (View v in s_views) Fit(v.Canvas, v);
            return s_views;
        }

        /// <summary>Which of <see cref="Views"/> follows one of these chefs (ChefCam's view Chefs); -1: none.</summary>
        internal static int ViewOf(List<PlayerControls> chefs)
        {
            List<View> views = Views();
            for (int i = 0; i < views.Count; i++)
                if (views[i].Chefs != null)
                    foreach (PlayerControls chef in chefs)
                        if (chef != null && views[i].Chefs.Contains(chef)) return i;
            return -1;
        }

        /// <summary>
        /// Keeps one canvas per view in <paramref name="canvases"/>, in <see cref="Views"/> order and fitted this frame;
        /// false when there are no views (draw screen-wide then). A canvas whose view is gone is destroyed, after its
        /// children moved to <paramref name="keep"/> (null: they go with it).
        /// </summary>
        internal static bool ViewCanvases(List<Canvas> canvases, string name, int order, Transform keep)
        {
            List<View> views = Views();
            bool same = canvases.Count == views.Count;
            for (int i = 0; same && i < views.Count; i++) same = canvases[i] != null && canvases[i].worldCamera == views[i].Ui;
            if (!same)
            {
                foreach (Canvas old in canvases)
                {
                    if (old == null) continue;
                    if (keep != null)
                        for (int c = old.transform.childCount - 1; c >= 0; c--) old.transform.GetChild(c).SetParent(keep, false);
                    Object.Destroy(old.gameObject);
                }
                canvases.Clear();
                for (int i = 0; i < views.Count; i++) canvases.Add(ViewCanvas(name + " view " + (i + 1), views[i], order));
            }
            for (int i = 0; i < canvases.Count; i++)
            {
                Fit(canvases[i], views[i]);
                if (canvases[i].sortingOrder != order) canvases[i].sortingOrder = order;
            }
            return canvases.Count > 0;
        }

        /// <summary>A canvas drawn by one view's UI camera only: cut off at the view's edge, never copied by ChefCam.</summary>
        private static Canvas ViewCanvas(string name, View v, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Object.DontDestroyOnLoad(go);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) go.layer = uiLayer;   // the UI layer, which ChefCam's UI cameras draw
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = v.Ui;
            canvas.planeDistance = 10f;
            canvas.sortingOrder = order;
            Fit(canvas, v);
            s_viewCanvases.Add(canvas);
            if (!s_guarded)
            {
                Canvas.willRenderCanvases += Guard;
                s_guarded = true;
            }
            return canvas;
        }

        /// <summary>
        /// A view's canvas is scaled as the screen canvas's CanvasScaler would scale it on the view's monitor (a scaler
        /// only knows whole screens), so panels and limits keep their size in a quarter view, and belongs to that monitor
        /// (a canvas reads its own display's size; ChefCam's World and Ui cameras share it).
        /// </summary>
        private static void Fit(Canvas canvas, View v)
        {
            int d = v.Ui.targetDisplay;
            float w = Screen.width, h = Screen.height;
            if (d > 0 && d < Display.displays.Length) { w = Display.displays[d].renderingWidth; h = Display.displays[d].renderingHeight; }
            float scale = Mathf.Max(0.01f, Mathf.Sqrt(w / 1920f * h / 1080f));   // Ui.MakeCanvas: 1920x1080, half width half height
            if (!Mathf.Approximately(canvas.scaleFactor, scale)) canvas.scaleFactor = scale;
            if (canvas.targetDisplay != v.Ui.targetDisplay) canvas.targetDisplay = v.Ui.targetDisplay;
        }

        /// <summary>
        /// Right before the canvases are drawn: ChefCam may have made its views again after this mod's LateUpdate, and a
        /// canvas whose camera is gone would be drawn over the whole main screen for a frame. It stays off; the next frame replaces it.
        /// </summary>
        private static void Guard()
        {
            try
            {
                for (int i = s_viewCanvases.Count - 1; i >= 0; i--)
                {
                    Canvas canvas = s_viewCanvases[i];
                    if (canvas == null) s_viewCanvases.RemoveAt(i);
                    else if (canvas.enabled && canvas.worldCamera == null) canvas.enabled = false;
                }
            }
            catch (System.Exception error)
            {
                Canvas.willRenderCanvases -= Guard;
                Plugin.Log.LogDebug("Không tắt được khung của góc nhìn Chef Cam đã mất: " + error.Message);
            }
        }

        private static IList ChefCamViews()
        {
            if (!s_chefCamLooked)
            {
                s_chefCamLooked = true;
                System.Type views = AccessTools.TypeByName("ChefCam.Views");
                System.Type view = AccessTools.TypeByName("ChefCam.Views+View");
                if (views != null && view != null)
                {
                    s_chefCamAll = AccessTools.Field(views, "All");
                    s_viewWorld = AccessTools.Field(view, "World");
                    s_viewUi = AccessTools.Field(view, "Ui");
                    s_viewChefs = AccessTools.Field(view, "Chefs");   // optional: which view a seat's prompt goes to
                }
                if (s_chefCamAll == null || s_viewWorld == null || s_viewUi == null) s_chefCamAll = null;
                else Plugin.Log.LogInfo("Last Frontier: có Chef Cam, nhãn sẽ hiện trong từng góc nhìn.");
            }
            return s_chefCamAll == null ? null : s_chefCamAll.GetValue(null) as IList;
        }

        private static View MakeView(Camera world, Camera ui, IList chefs, int index)
        {
            var v = new View { World = world, Ui = ui, Chefs = chefs };
            v.Canvas = ViewCanvas("LF_Labels view " + (index + 1), v, Order);
            v.Canvas.enabled = false;
            v.Layer = Ui.Child(v.Canvas.transform, "LF_Words");
            Ui.Stretch(v.Layer);
            return v;
        }

        private static Copy CopyOf(View v, Entry entry)
        {
            Copy copy;
            if (v.Copies.TryGetValue(entry, out copy) && copy.Rect != null && copy.Version == entry.Version) return copy;
            Drop(v, entry);
            var rect = (RectTransform)Object.Instantiate(entry.Rect.gameObject, v.Layer, false).transform;
            copy = new Copy { Rect = rect, Version = entry.Version, Fill = rect.Find("LF_Bar/LF_Track/LF_Fill") as RectTransform };
            if (copy.Fill != null) copy.FillImage = copy.Fill.GetComponent<Image>();
            if (copy.FillImage == null) copy.Fill = null;
            v.Copies[entry] = copy;
            return copy;
        }

        private static void Drop(View v, Entry entry)
        {
            Copy copy;
            if (!v.Copies.TryGetValue(entry, out copy)) return;
            v.Copies.Remove(entry);
            if (copy.Rect != null) Object.Destroy(copy.Rect.gameObject);
        }

        private static void DropViews()
        {
            foreach (View v in s_views)
                if (v.Canvas != null) Object.Destroy(v.Canvas.gameObject);   // its copies with it
            s_views.Clear();
            s_syncedFrame = -1;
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
            CanvasGroup fade = entry.Rect.gameObject.AddComponent<CanvasGroup>();   // faded under the words a chef reads (Restack)
            fade.blocksRaycasts = false;
            fade.interactable = false;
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
            s_canvas = Ui.MakeCanvas("LF_Labels", Order);
            s_canvas.enabled = false;
            s_layer = Ui.Child(s_canvas.transform, "LF_Words");
            Ui.Stretch(s_layer);
            return true;
        }
    }
}
