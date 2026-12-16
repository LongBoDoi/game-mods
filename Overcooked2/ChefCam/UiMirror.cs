using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefCam
{
    /// <summary>
    /// The UI with several views. The HUD (orders, score, timer, menus, other mods' panels) stays one
    /// per monitor: the game's own on the main one, untouched, and in Monitors mode a copy of every
    /// screen-wide canvas on each other monitor that has a view, mouse included: what is clicked on a copy is
    /// clicked on the original. Hover icons (progress bars, warnings,
    /// respawn counters: the game's HoverIconCanvas) belong to a view: the game's own layer moves into
    /// a canvas on view 1's UI camera, so it lines up with view 1 and is cut off at its edge, and every
    /// other view gets a copy on its own UI camera.
    ///
    /// A copy holds only what is drawn (images, texts, masks, outlines; no game scripts, so nothing
    /// runs twice) and is brought up to date with its original right before canvases are drawn, every
    /// frame. Hover icons are shifted by the game's UI_Move through an "_Offset" in their material, so
    /// a copied icon gets its own material, offset the way HoverIconUIController does it but through
    /// its own view's camera.
    /// </summary>
    internal static class UiMirror
    {
        private const string IconCanvas = "HoverIconCanvas";

        /// <summary>The game's hover icon layer, moved into view 1, and its copies for the other views.</summary>
        private sealed class IconLayer
        {
            internal GameObject Original;
            internal Transform Parent;
            internal int Sibling;
            internal readonly List<Canvas> Roots = new List<Canvas>();
            internal readonly List<Mirror> Copies = new List<Mirror>();
        }

        /// <summary>A screen-wide canvas of the main monitor, and its copies on the other monitors.</summary>
        private sealed class Hud
        {
            internal Canvas Canvas;
            internal int From;   // the display the original is drawn on: it gets no copy
            internal readonly List<Mirror> Copies = new List<Mirror>();
        }

        /// <summary>Marks our canvases, so they are never copied themselves.</summary>
        internal sealed class Copy : MonoBehaviour { }

        private static readonly List<IconLayer> s_icons = new List<IconLayer>();
        private static readonly Dictionary<Canvas, Hud> s_huds = new Dictionary<Canvas, Hud>();
        private static int[] s_displays = new int[0];   // the displays that have a view
        private static bool s_copies;                    // a view is on a display other than 0, so some canvas needs a copy
        private static readonly HashSet<Canvas> s_skip = new HashSet<Canvas>();
        private static readonly List<Canvas> s_letterboxes = new List<Canvas>();
        private static readonly Dictionary<int, Camera> s_hudCameras = new Dictionary<int, Camera>();   // draws the HUD copies of a monitor other than 1
        private static bool s_on;
        private static int s_nextTick;   // scene scans allocate: every few frames is soon enough for new canvases

        private static readonly FieldInfo MoveMaterial = AccessTools.Field(typeof(UI_Move), "m_Material");
        private static readonly FieldInfo FollowOffset = AccessTools.Field(typeof(HoverIconUIController), "m_followOffset");
        private static readonly FieldInfo CanvasRect = AccessTools.Field(typeof(HoverIconUIController), "m_canvasRect");
        private static readonly Action<HoverIconUIController> UpdateFollow =
            (Action<HoverIconUIController>)Delegate.CreateDelegate(typeof(Action<HoverIconUIController>), AccessTools.Method(typeof(HoverIconUIController), "UpdateFollow"));
        private static readonly int OffsetId = Shader.PropertyToID("_Offset");

        internal static void Start()
        {
            if (s_on) return;
            s_on = true;
            s_displays = Views.All.Select(v => v.Display).Distinct().ToArray();
            s_copies = s_displays.Any(d => d != 0);
            Letterbox(true);
            Canvas.willRenderCanvases += Sync;
        }

        /// <summary>
        /// Hides (or brings back) the game's 16:9 bars: they are sized for its own viewport, and the views fill their
        /// rects, so the bars would cover them. Views can call it for a single view too, which needs no mirror.
        /// </summary>
        internal static void Letterbox(bool hide)
        {
            if (!hide)
            {
                foreach (Canvas c in s_letterboxes)
                    if (c != null) c.enabled = true;
                s_letterboxes.Clear();
                return;
            }
            foreach (FixedAspectRatioLetterbox box in Object.FindObjectsOfType<FixedAspectRatioLetterbox>())
            {
                Canvas c = box.GetComponentInParent<Canvas>();
                if (c != null) c = c.rootCanvas;
                if (c == null || !c.enabled || s_letterboxes.Contains(c)) continue;
                c.enabled = false;
                s_letterboxes.Add(c);
            }
        }

        internal static void Stop()
        {
            if (!s_on) return;
            s_on = false;
            Canvas.willRenderCanvases -= Sync;
            foreach (IconLayer layer in s_icons)
            {
                if (layer.Original != null && layer.Parent != null)
                {
                    layer.Original.transform.SetParent(layer.Parent, false);
                    layer.Original.transform.SetSiblingIndex(layer.Sibling);
                    ForgetCanvas(layer.Original);
                }
                foreach (Mirror copy in layer.Copies) copy.Destroy();
                foreach (Canvas root in layer.Roots)
                    if (root != null) Object.Destroy(root.gameObject);
            }
            s_icons.Clear();
            foreach (Hud hud in s_huds.Values)
                foreach (Mirror copy in hud.Copies) copy.Destroy();
            s_huds.Clear();
            foreach (Camera c in s_hudCameras.Values)
                if (c != null) Object.Destroy(c.gameObject);
            s_hudCameras.Clear();
            s_skip.Clear();
            s_nextTick = 0;
            Letterbox(false);
        }

        /// <summary>Takes hover icon layers and (for other monitors) screen-wide canvases that appeared since the last frame.</summary>
        internal static void Tick()
        {
            if (Time.frameCount < s_nextTick) return;
            s_nextTick = Time.frameCount + 10;
            foreach (GameObject go in GameObject.FindGameObjectsWithTag("Canvas"))   // how the game finds it (GameUtils.GetNamedCanvas)
                if (go.name == IconCanvas && go.GetComponentInParent<Copy>() == null && !s_icons.Any(l => l.Original == go)) TakeIcons(go);
            if (!s_copies) return;
            Camera main = Views.Main;
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
            {
                if (!c.isRootCanvas) continue;
                int from = From(c, main);
                Hud hud;
                if (s_huds.TryGetValue(c, out hud))
                {
                    // A mod may mark its canvas as its own after the first frame: then its copies go.
                    bool marked = Marked(c);
                    if (hud.From == from && !marked) continue;
                    foreach (Mirror copy in hud.Copies) copy.Destroy();   // moved to another display or camera: copy it afresh
                    s_huds.Remove(c);
                    if (marked)
                    {
                        s_skip.Add(c);
                        continue;
                    }
                }
                if (from < 0 || s_skip.Contains(c)) continue;
                if (Skip(c))
                {
                    s_skip.Add(c);
                    continue;
                }
                hud = new Hud { Canvas = c, From = from };
                foreach (int d in s_displays)
                    if (d != from) hud.Copies.Add(new Mirror(c.transform, Root(c.name, c, c.GetComponent<CanvasScaler>(), null, d), c, null, false, d));
                s_huds[c] = hud;
            }
        }

        /// <summary>The display a screen-wide canvas is drawn on; -1 for any other (world space, a view's own, one for one monitor).</summary>
        private static int From(Canvas c, Camera main)
        {
            // A camera canvas without a camera is drawn like an overlay.
            if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera == null)
                return c.targetDisplay == 0 ? 0 : -1;
            if (c.renderMode == RenderMode.ScreenSpaceCamera && main != null && c.worldCamera == main) return main.targetDisplay;
            return -1;
        }

        /// <summary>
        /// Canvases never copied: ours, the game's letterbox bars, MOD Settings' page and OC2HudCustomization's editor
        /// (they are used on the main monitor), and any a mod marks as drawn per view by itself: a name ending in
        /// "[ChefCam:local]" or a component named ChefCamNoMirror.
        /// </summary>
        private static bool Skip(Canvas c)
        {
            string name = c.name;
            if (name == "ModSettingsGlobalHost" || name == "HudEditorNativeCanvas" || c.GetComponent<Copy>() != null || Marked(c)) return true;
            return c.GetComponentInChildren<FixedAspectRatioLetterbox>(true) != null;
        }

        /// <summary>A mod's mark that it draws this canvas per view by itself.</summary>
        private static bool Marked(Canvas c)
        {
            if (c.name.EndsWith("[ChefCam:local]", StringComparison.Ordinal)) return true;
            foreach (Component part in c.GetComponents<Component>())
                if (part != null && part.GetType().Name == "ChefCamNoMirror") return true;
            return false;
        }

        /// <summary>A display's size in the pixels Unity draws it at (the game window's for display 0).</summary>
        private static Vector2 Size(int display)
        {
            if (display <= 0 || display >= Display.displays.Length) return new Vector2(Screen.width, Screen.height);
            Display d = Display.displays[display];
            return d.renderingWidth > 0 && d.renderingHeight > 0 ? new Vector2(d.renderingWidth, d.renderingHeight) : new Vector2(d.systemWidth, d.systemHeight);
        }

        private static void TakeIcons(GameObject go)
        {
            Transform t = go.transform;
            Canvas host = t.parent != null ? t.parent.GetComponentInParent<Canvas>() : null;
            CanvasScaler scaler = host != null ? host.rootCanvas.GetComponent<CanvasScaler>() : null;
            var layer = new IconLayer { Original = go, Parent = t.parent, Sibling = t.GetSiblingIndex() };
            List<Views.View> views = Views.All;
            for (int i = 0; i < views.Count; i++)
            {
                views[i].Ui.cullingMask |= 1 << go.layer;
                layer.Roots.Add(Root(IconCanvas + " " + (i + 1), host, scaler, views[i].Ui, views[i].Display));
            }
            t.SetParent(layer.Roots[0].transform, false);
            ForgetCanvas(go);
            for (int i = 1; i < views.Count; i++) layer.Copies.Add(new Mirror(t, layer.Roots[i], null, views[i].World, i == 1, views[i].Display));
            s_icons.Add(layer);
        }

        /// <summary>Hover icons remember the canvas they were sized by; after a move they look it up again.</summary>
        private static void ForgetCanvas(GameObject layer)
        {
            foreach (HoverIconUIController h in layer.GetComponentsInChildren<HoverIconUIController>(true)) CanvasRect.SetValue(h, null);
        }

        /// <summary>A canvas of ours: on a view's UI camera (hover icons), or over a whole monitor (a HUD copy).</summary>
        private static Canvas Root(string name, Canvas like, CanvasScaler scaler, Camera ui, int display)
        {
            var go = new GameObject(name + " (ChefCam)");
            go.layer = like != null ? like.gameObject.layer : 5;
            go.AddComponent<Copy>();
            Canvas root = go.AddComponent<Canvas>();
            bool hud = ui == null;
            // Unity draws an overlay on another monitor at the main monitor's size (shrunk into a corner when the
            // sizes differ): a HUD copy there goes through a camera on that monitor instead.
            if (hud && display > 0) ui = HudCamera(display);
            if (ui != null)
            {
                root.renderMode = RenderMode.ScreenSpaceCamera;
                root.worldCamera = ui;
                root.planeDistance = 10f;
                ui.cullingMask |= 1 << go.layer;
            }
            else
            {
                root.renderMode = RenderMode.ScreenSpaceOverlay;
                root.targetDisplay = display;
            }
            if (like != null)
            {
                root.pixelPerfect = like.pixelPerfect;
                root.additionalShaderChannels = like.additionalShaderChannels;
                root.sortingLayerID = like.sortingLayerID;
                root.sortingOrder = like.sortingOrder;
            }
            if (hud && like != null && (display > 0 || like.GetComponent<FixedAspectRatioRootCanvas>() == null))
            {
                // Not the game's HUD, or on another monitor: laid out in main-window units, so Mirror.Sync scales it to fit
                // this monitor (for the game's HUD that is what its own scaler would give there).
                CanvasScaler s = go.AddComponent<CanvasScaler>();
                s.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                if (scaler != null)
                {
                    s.referencePixelsPerUnit = scaler.referencePixelsPerUnit;
                    s.dynamicPixelsPerUnit = scaler.dynamicPixelsPerUnit;
                }
            }
            else if (scaler != null)
            {
                CanvasScaler s = go.AddComponent<CanvasScaler>();
                s.uiScaleMode = scaler.uiScaleMode;
                s.referenceResolution = scaler.referenceResolution;
                s.screenMatchMode = scaler.screenMatchMode;
                s.matchWidthOrHeight = scaler.matchWidthOrHeight;
                s.scaleFactor = scaler.scaleFactor;
                s.referencePixelsPerUnit = scaler.referencePixelsPerUnit;
                s.physicalUnit = scaler.physicalUnit;
                s.fallbackScreenDPI = scaler.fallbackScreenDPI;
                s.defaultSpriteDPI = scaler.defaultSpriteDPI;
                s.dynamicPixelsPerUnit = scaler.dynamicPixelsPerUnit;
                // The game fits its HUD to the main monitor's shape (FixedAspectRatioRootCanvas); another monitor
                // may have another shape: wider than 16:9 fits the height, else the width, as the game does.
                Vector2 screen = Size(display);
                if (screen.y > 0 && scaler.GetComponent<FixedAspectRatioRootCanvas>() != null)
                    s.matchWidthOrHeight = screen.x * 9 > screen.y * 16 ? 1f : 0f;
                // A camera canvas' scaler reads the main monitor's size whatever monitor its camera draws on: fix the scale to this one's.
                if (display > 0 && screen.y > 0)
                {
                    s.scaleFactor = ScaleOn(s, screen);
                    s.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                }
            }
            // CanvasScaler sizes a canvas by Canvas.targetDisplay: on another monitor that is its size, not the main one's.
            if (display > 0) root.targetDisplay = display;
            return root;
        }

        /// <summary>The scale <paramref name="s"/> gives a screen of <paramref name="screen"/> pixels.</summary>
        private static float ScaleOn(CanvasScaler s, Vector2 screen)
        {
            if (s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return s.scaleFactor;
            Vector2 r = s.referenceResolution;
            if (s.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand) return Mathf.Min(screen.x / r.x, screen.y / r.y);
            if (s.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink) return Mathf.Max(screen.x / r.x, screen.y / r.y);
            return Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(screen.x / r.x, 2f), Mathf.Log(screen.y / r.y, 2f), s.matchWidthOrHeight));
        }

        /// <summary>The camera that draws the HUD copies on a monitor other than 1, over its views.</summary>
        private static Camera HudCamera(int display)
        {
            Camera camera;
            if (s_hudCameras.TryGetValue(display, out camera) && camera != null) return camera;
            var go = new GameObject("ChefCam HUD " + (display + 1));
            go.transform.position = new Vector3(0f, -5000f, 0f);   // far from the kitchen: a copied canvas may add the Default layer to its mask
            camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Depth;
            camera.cullingMask = 1 << 5;
            camera.depth = 100 + display;   // over the views' UI cameras, as an overlay is
            camera.orthographic = true;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 20f;
            camera.useOcclusionCulling = false;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetDisplay = display;
            s_hudCameras[display] = camera;
            return camera;
        }

        private static void Sync()
        {
            if (!s_on) return;
            try
            {
                foreach (IconLayer layer in s_icons)
                    if (layer.Original != null)
                        foreach (Mirror copy in layer.Copies) copy.Sync();
                foreach (Hud hud in s_huds.Values.ToArray())
                {
                    if (hud.Canvas != null)
                    {
                        foreach (Mirror copy in hud.Copies) copy.Sync();
                        continue;
                    }
                    foreach (Mirror copy in hud.Copies) copy.Destroy();
                    s_huds.Remove(hud.Canvas);
                }
            }
            catch (Exception error)
            {
                Views.Fail(error);
            }
        }

        /// <summary>One copy of a canvas (a HUD copy: its root is the copy's canvas) or of a hover icon layer (a child of it).</summary>
        private sealed class Mirror
        {
            private readonly Canvas root;
            private readonly Canvas source;   // a HUD copy's original canvas; null for an icon layer
            private readonly Camera camera;   // the view an icon layer copy is for
            private readonly bool first;      // the first copy also refreshes the original icons, after the cameras moved
            private readonly int display;     // a camera canvas' targetDisplay always reads 0
            private readonly Node top;
            private readonly CanvasScaler fit;   // a HUD copy that is not the game's HUD: scaled to fit its monitor
            private Rect aspect;                  // the game's 16:9 part of this copy's monitor (FixedAspectRatioCanvas)
            private readonly Dictionary<Transform, Node> nodes = new Dictionary<Transform, Node>();
            private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();

            internal Mirror(Transform src, Canvas root, Canvas source, Camera camera, bool first, int display)
            {
                this.display = display;
                this.root = root;
                this.source = source;
                this.camera = camera;
                this.first = first;
                if (source != null)
                {
                    top = new Node { Src = src, Dst = root.transform };
                    AddParts(top);
                    nodes[src] = top;
                    fit = root.GetComponent<CanvasScaler>();
                    if (fit != null && fit.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize) fit = null;
                    if (display > 0) root.gameObject.AddComponent<Clicks>().Mirror = this;
                }
                else top = Make(src, root.transform);
            }

            internal void Destroy()
            {
                foreach (Material m in materials.Values) Object.Destroy(m);
                materials.Clear();
                if (root != null) Object.Destroy(root.gameObject);
            }

            internal void Sync()
            {
                if (source == null)
                {
                    SyncNode(top);
                    return;
                }
                bool on = source.gameObject.activeInHierarchy;
                if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
                if (!on) return;
                root.enabled = source.enabled;
                root.sortingLayerID = source.sortingLayerID;
                root.sortingOrder = source.sortingOrder;
                if (root.renderMode == RenderMode.ScreenSpaceCamera)
                {
                    // Camera canvases of one order are drawn farthest first: nearer for a later original keeps the overlays' order.
                    float plane = 15f - Mathf.Clamp(source.rootCanvas.renderOrder, 0, 4000) * 0.001f;
                    if (root.planeDistance != plane) root.planeDistance = plane;
                }
                Vector2 size = Size(display);
                aspect = FixedAspectRatio.ComputeAspectRatioRect(16f, 9f, size.x, size.y);
                Rect from = source.pixelRect;   // the main window, or Views.Main's rect for a camera canvas
                if (fit != null && from.width > 0 && from.height > 0)
                {
                    // The original's units always fit this monitor; things anchored to an edge still sit at its edge.
                    float scale = source.scaleFactor * Mathf.Min(size.x / from.width, size.y / from.height);
                    if (fit.scaleFactor != scale) fit.scaleFactor = scale;
                }
                SyncParts(top);
                SyncKids(top);
            }

            private void SyncNode(Node n)
            {
                bool on = n.Src.gameObject.activeSelf;
                if (n.Dst.gameObject.activeSelf != on) n.Dst.gameObject.SetActive(on);
                if (!on) return;
                var s = n.Src as RectTransform;
                var d = n.Dst as RectTransform;
                if (s != null && d != null)
                {
                    // The game anchors these to the main window's 16:9 part; a copy uses its own monitor's.
                    Vector2 min = n.Fixed && source != null ? aspect.min : s.anchorMin;
                    Vector2 max = n.Fixed && source != null ? aspect.max : s.anchorMax;
                    if (d.anchorMin != min) d.anchorMin = min;
                    if (d.anchorMax != max) d.anchorMax = max;
                    if (d.pivot != s.pivot) d.pivot = s.pivot;
                    if (d.sizeDelta != s.sizeDelta) d.sizeDelta = s.sizeDelta;
                    if (d.anchoredPosition3D != s.anchoredPosition3D) d.anchoredPosition3D = s.anchoredPosition3D;
                }
                else if (n.Dst.localPosition != n.Src.localPosition) n.Dst.localPosition = n.Src.localPosition;
                if (n.Dst.localRotation != n.Src.localRotation) n.Dst.localRotation = n.Src.localRotation;
                if (n.Dst.localScale != n.Src.localScale) n.Dst.localScale = n.Src.localScale;
                SyncParts(n);
                SyncKids(n);
            }

            /// <summary>Follows children being added, removed and reordered, then syncs each.</summary>
            private void SyncKids(Node n)
            {
                int count = n.Src.childCount;
                bool same = count == n.Kids.Count;
                for (int k = 0; same && k < count; k++) same = n.Kids[k].Src == n.Src.GetChild(k);
                if (!same)
                {
                    var old = new Dictionary<Transform, Node>();
                    foreach (Node kid in n.Kids)
                        if (kid.Src != null && !old.ContainsKey(kid.Src)) old[kid.Src] = kid;
                        else Drop(kid);
                    var kids = new List<Node>(count);
                    for (int k = 0; k < count; k++)
                    {
                        Transform src = n.Src.GetChild(k);
                        Node kid;
                        if (old.TryGetValue(src, out kid)) old.Remove(src);
                        else kid = Make(src, n.Dst);
                        kid.Dst.SetSiblingIndex(k);
                        kids.Add(kid);
                    }
                    foreach (Node gone in old.Values) Drop(gone);
                    n.Kids = kids;
                }
                foreach (Node kid in n.Kids) SyncNode(kid);
            }

            private Node Make(Transform src, Transform parent)
            {
                var go = new GameObject(src.name);
                go.layer = src.gameObject.layer;
                if (src is RectTransform) go.AddComponent<RectTransform>();
                go.SetActive(false);
                go.transform.SetParent(parent, false);
                var n = new Node { Src = src, Dst = go.transform };
                AddParts(n);
                nodes[src] = n;
                return n;
            }

            private void Drop(Node n)
            {
                foreach (Node kid in n.Kids) Drop(kid);
                if (n.Src != null && nodes.ContainsKey(n.Src) && nodes[n.Src] == n) nodes.Remove(n.Src);
                if (n.OwnMaterial != null)
                {
                    Material mine;
                    if (materials.TryGetValue(n.OwnMaterial, out mine)) Object.Destroy(mine);
                    materials.Remove(n.OwnMaterial);
                }
                if (n.Dst != null) Object.Destroy(n.Dst.gameObject);
            }

            /// <summary>Adds the drawn parts of the original: a game Image or Text subclass becomes a plain one.</summary>
            private static void AddParts(Node n)
            {
                GameObject src = n.Src.gameObject, dst = n.Dst.gameObject;
                Graphic g = src.GetComponent<Graphic>();
                if (g is Image) n.DstG = dst.AddComponent<Image>();
                else if (g is RawImage) n.DstG = dst.AddComponent<RawImage>();
                else if (g is Text)
                {
                    Text t = dst.AddComponent<Text>();
                    t.font = ((Text)g).font;
                    n.DstG = t;
                }
                if (n.DstG != null)
                {
                    n.SrcG = g;
                    n.DstG.raycastTarget = false;
                }
                n.SrcGroup = src.GetComponent<CanvasGroup>();
                if (n.SrcGroup != null) n.DstGroup = dst.AddComponent<CanvasGroup>();
                if (dst.GetComponent<Canvas>() == null)   // a nested canvas (the copy's root has its own)
                {
                    n.SrcCanvas = src.GetComponent<Canvas>();
                    if (n.SrcCanvas != null) n.DstCanvas = dst.AddComponent<Canvas>();
                }
                if (n.DstG != null)
                {
                    n.SrcMask = src.GetComponent<Mask>();
                    if (n.SrcMask != null) n.DstMask = dst.AddComponent<Mask>();
                }
                n.SrcRectMask = src.GetComponent<RectMask2D>();
                if (n.SrcRectMask != null) n.DstRectMask = dst.AddComponent<RectMask2D>();
                foreach (Shadow shadow in src.GetComponents<Shadow>())
                {
                    if (shadow.GetType() != typeof(Shadow) && shadow.GetType() != typeof(Outline)) continue;
                    n.Shadows.Add(shadow);
                    n.Shadows.Add((Shadow)dst.AddComponent(shadow.GetType()));
                }
                n.Fixed = src.GetComponent<FixedAspectRatioCanvas>() != null;
                n.Move = src.GetComponent<UI_Move>();
                n.Hover = src.GetComponent<HoverIconUIController>();
            }

            private void SyncParts(Node n)
            {
                if (n.Move != null) SyncMove(n);
                if (n.DstG != null) SyncGraphic(n);
                SyncGroup(n);
                if (n.DstCanvas != null && n.SrcCanvas != null)
                {
                    n.DstCanvas.enabled = n.SrcCanvas.enabled;
                    n.DstCanvas.overrideSorting = n.SrcCanvas.overrideSorting;
                    n.DstCanvas.sortingLayerID = n.SrcCanvas.sortingLayerID;
                    n.DstCanvas.sortingOrder = n.SrcCanvas.sortingOrder;
                }
                if (n.DstMask != null && n.SrcMask != null)
                {
                    n.DstMask.enabled = n.SrcMask.enabled;
                    n.DstMask.showMaskGraphic = n.SrcMask.showMaskGraphic;
                }
                if (n.DstRectMask != null && n.SrcRectMask != null) n.DstRectMask.enabled = n.SrcRectMask.enabled;
                for (int i = 0; i + 1 < n.Shadows.Count; i += 2)
                {
                    Shadow s = n.Shadows[i], d = n.Shadows[i + 1];
                    if (s == null || d == null) continue;
                    d.enabled = s.enabled;
                    d.effectColor = s.effectColor;
                    d.effectDistance = s.effectDistance;
                    d.useGraphicAlpha = s.useGraphicAlpha;
                }
            }

            /// <summary>Mods add and remove canvas groups after the copy was made (OC2HudCustomization's AlphaLayer).</summary>
            private static void SyncGroup(Node n)
            {
                if (n.SrcGroup == null) n.SrcGroup = n.Src.GetComponent<CanvasGroup>();
                CanvasGroup s = n.SrcGroup;
                if (s == null)
                {
                    if (n.DstGroup != null) Object.Destroy(n.DstGroup);
                    n.DstGroup = null;
                    return;
                }
                if (n.DstGroup == null) n.DstGroup = n.Dst.gameObject.AddComponent<CanvasGroup>();
                CanvasGroup d = n.DstGroup;
                if (d.alpha != s.alpha) d.alpha = s.alpha;
                if (d.interactable != s.interactable) d.interactable = s.interactable;
                if (d.blocksRaycasts != s.blocksRaycasts) d.blocksRaycasts = s.blocksRaycasts;
                if (d.ignoreParentGroups != s.ignoreParentGroups) d.ignoreParentGroups = s.ignoreParentGroups;
            }

            // Only changes are set: mods hook some setters (TiengViet hooks Text.text), and those hooks would run every frame.
            private void SyncGraphic(Node n)
            {
                Graphic s = n.SrcG, d = n.DstG;
                if (s == null) return;
                if (d.enabled != s.enabled) d.enabled = s.enabled;
                if (d.color != s.color) d.color = s.color;
                Material m = s.material, mine;
                if (m != null && materials.TryGetValue(m, out mine)) m = mine;
                if (d.material != m) d.material = m;

                var si = s as Image;
                if (si != null)
                {
                    var di = (Image)d;
                    if (di.sprite != si.overrideSprite) di.sprite = si.overrideSprite;
                    if (di.type != si.type) di.type = si.type;
                    if (di.preserveAspect != si.preserveAspect) di.preserveAspect = si.preserveAspect;
                    if (di.fillCenter != si.fillCenter) di.fillCenter = si.fillCenter;
                    if (di.fillMethod != si.fillMethod) di.fillMethod = si.fillMethod;
                    if (di.fillAmount != si.fillAmount) di.fillAmount = si.fillAmount;
                    if (di.fillClockwise != si.fillClockwise) di.fillClockwise = si.fillClockwise;
                    if (di.fillOrigin != si.fillOrigin) di.fillOrigin = si.fillOrigin;
                    return;
                }
                var st = s as Text;
                if (st != null)
                {
                    var dt = (Text)d;
                    if (dt.font != st.font) dt.font = st.font;
                    if (dt.fontSize != st.fontSize) dt.fontSize = st.fontSize;
                    if (dt.fontStyle != st.fontStyle) dt.fontStyle = st.fontStyle;
                    if (dt.lineSpacing != st.lineSpacing) dt.lineSpacing = st.lineSpacing;
                    if (dt.supportRichText != st.supportRichText) dt.supportRichText = st.supportRichText;
                    if (dt.alignment != st.alignment) dt.alignment = st.alignment;
                    if (dt.alignByGeometry != st.alignByGeometry) dt.alignByGeometry = st.alignByGeometry;
                    if (dt.resizeTextForBestFit != st.resizeTextForBestFit) dt.resizeTextForBestFit = st.resizeTextForBestFit;
                    if (dt.resizeTextMinSize != st.resizeTextMinSize) dt.resizeTextMinSize = st.resizeTextMinSize;
                    if (dt.resizeTextMaxSize != st.resizeTextMaxSize) dt.resizeTextMaxSize = st.resizeTextMaxSize;
                    if (dt.horizontalOverflow != st.horizontalOverflow) dt.horizontalOverflow = st.horizontalOverflow;
                    if (dt.verticalOverflow != st.verticalOverflow) dt.verticalOverflow = st.verticalOverflow;
                    string text = st.text;
                    if (!string.Equals(dt.text, text)) dt.text = text;
                    return;
                }
                var sr = s as RawImage;
                if (sr != null)
                {
                    var dr = (RawImage)d;
                    if (dr.texture != sr.texture) dr.texture = sr.texture;
                    if (dr.uvRect != sr.uvRect) dr.uvRect = sr.uvRect;
                }
            }

            /// <summary>
            /// GraphicRaycaster for this copy: when the cursor is on the copy's monitor, the original graphics under it
            /// (topmost first, as GraphicRaycaster orders them), so the EventSystem clicks and hovers the real UI.
            /// </summary>
            internal void Hit(BaseRaycaster module, Vector2 position, List<RaycastResult> results)
            {
                if (display == 0 || source == null || !root.isActiveAndEnabled) return;
                Camera eye = root.worldCamera;   // null for an overlay
                Vector3 at = Display.RelativeMouseAt(position);
                if (at == Vector3.zero || (int)at.z != display) return;
                var p = new Vector2(at.x, at.y);
                s_hits.Clear();
                foreach (Node n in nodes.Values)
                {
                    Graphic g = n.SrcG;
                    if (n.DstG == null || g == null || !g.raycastTarget || g.depth == -1 || !g.isActiveAndEnabled || g.canvasRenderer.cull) continue;
                    // The copy's own groups and masks mirror the original's, so its graphic's Raycast filters like the original's.
                    if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)n.Dst, p, eye) || !n.DstG.Raycast(p, eye)) continue;
                    Canvas c = g.canvas;
                    GraphicRaycaster caster = c != null ? c.GetComponent<GraphicRaycaster>() : null;
                    if (caster != null && caster.isActiveAndEnabled) s_hits.Add(g);   // else the original takes no mouse there either
                }
                s_hits.Sort((a, b) => b.depth.CompareTo(a.depth));
                foreach (Graphic g in s_hits)
                {
                    Canvas c = g.canvas;
                    results.Add(new RaycastResult
                    {
                        gameObject = g.gameObject,
                        module = module,
                        distance = 0f,
                        screenPosition = p,
                        index = results.Count,
                        depth = g.depth,
                        sortingLayer = c.sortingLayerID,
                        sortingOrder = c.sortingOrder
                    });
                }
                s_hits.Clear();
            }

            internal int SortOrder { get { return source != null ? source.sortingOrder : 0; } }
            internal int RenderOrder { get { return source != null ? source.rootCanvas.renderOrder : 0; } }

            /// <summary>This view's copy of a UI_Move material, shifted to where the icon is in this view.</summary>
            private void SyncMove(Node n)
            {
                var src = (Material)MoveMaterial.GetValue(n.Move);
                if (src == null) return;
                if (first && n.Hover != null) UpdateFollow(n.Hover);   // the original, after the cameras moved this frame
                Material mine;
                if (!materials.TryGetValue(src, out mine))
                {
                    mine = new Material(src);
                    materials[src] = mine;
                    n.OwnMaterial = src;
                }
                mine.CopyPropertiesFromMaterial(src);
                mine.SetVector(OffsetId, Offset(n));
            }

            /// <summary>HoverIconUIController.UpdateFollow, through this copy's view camera and canvas.</summary>
            private Vector2 Offset(Node n)
            {
                Vector2 offset = n.Move.Offset;
                HoverIconUIController h = n.Hover;
                if (h == null || !h.ShouldFollow || camera == null) return offset;
                Vector2 size = ((RectTransform)root.transform).rect.size;
                Transform follow = h.GetFollowTransform();
                var at = (Vector3)FollowOffset.GetValue(h);
                Vector2 vp = follow == null ? (Vector2)at : (Vector2)camera.WorldToViewportPoint(follow.TransformPoint(at));
                Vector2 anchor = h.GetOffset();
                return new Vector2((vp.x + anchor.x) * size.x, (vp.y + anchor.y) * size.y);
            }
        }

        private static readonly List<Graphic> s_hits = new List<Graphic>();

        /// <summary>Mouse input for a HUD copy on another monitor, handed to its original (see Mirror.Hit).</summary>
        private sealed class Clicks : BaseRaycaster
        {
            internal Mirror Mirror;

            public override Camera eventCamera { get { return null; } }
            public override int sortOrderPriority { get { return Mirror != null ? Mirror.SortOrder : base.sortOrderPriority; } }
            public override int renderOrderPriority { get { return Mirror != null ? Mirror.RenderOrder : base.renderOrderPriority; } }

            public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
            {
                if (Mirror == null) return;
                try { Mirror.Hit(this, eventData.position, resultAppendList); }
                catch (Exception error) { Views.Fail(error); }
            }
        }

        private sealed class Node
        {
            internal Transform Src;
            internal Transform Dst;
            internal List<Node> Kids = new List<Node>();
            internal Graphic SrcG, DstG;
            internal CanvasGroup SrcGroup, DstGroup;
            internal Canvas SrcCanvas, DstCanvas;
            internal Mask SrcMask, DstMask;
            internal RectMask2D SrcRectMask, DstRectMask;
            internal readonly List<Shadow> Shadows = new List<Shadow>();   // source, copy, source, copy...
            internal bool Fixed;   // the source has FixedAspectRatioCanvas
            internal UI_Move Move;
            internal HoverIconUIController Hover;
            internal Material OwnMaterial;   // the source material this node's copy was made for
        }
    }
}
