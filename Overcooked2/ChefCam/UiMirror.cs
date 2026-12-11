using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefCam
{
    /// <summary>
    /// The UI with several views. The HUD (orders, score, timer, menus, other mods' panels) stays one
    /// per monitor: the game's own on the main one, untouched, and in Monitors mode a copy of every
    /// screen-wide canvas on each other monitor that has a view. Hover icons (progress bars, warnings,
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
            internal readonly List<Mirror> Copies = new List<Mirror>();
        }

        /// <summary>Marks our canvases, so they are never copied themselves.</summary>
        internal sealed class Copy : MonoBehaviour { }

        private static readonly List<IconLayer> s_icons = new List<IconLayer>();
        private static readonly Dictionary<Canvas, Hud> s_huds = new Dictionary<Canvas, Hud>();
        private static int[] s_otherDisplays = new int[0];
        private static bool s_on;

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
            s_otherDisplays = Views.All.Select(v => v.Display).Where(d => d != 0).Distinct().ToArray();
            Canvas.willRenderCanvases += Sync;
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
        }

        /// <summary>Takes hover icon layers and (for other monitors) screen-wide canvases that appeared since the last frame.</summary>
        internal static void Tick()
        {
            foreach (GameObject go in GameObject.FindGameObjectsWithTag("Canvas"))   // how the game finds it (GameUtils.GetNamedCanvas)
                if (go.name == IconCanvas && go.GetComponentInParent<Copy>() == null && !s_icons.Any(l => l.Original == go)) TakeIcons(go);
            if (s_otherDisplays.Length == 0) return;
            Camera main = Views.Main;
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
            {
                if (!c.isRootCanvas || s_huds.ContainsKey(c) || c.GetComponent<Copy>() != null) continue;
                bool screen = c.renderMode == RenderMode.ScreenSpaceOverlay && c.targetDisplay == 0
                    || c.renderMode == RenderMode.ScreenSpaceCamera && (c.worldCamera == null || c.worldCamera == main);
                if (!screen) continue;
                var hud = new Hud { Canvas = c };
                foreach (int d in s_otherDisplays) hud.Copies.Add(new Mirror(c.transform, Root(c.name, c, c.GetComponent<CanvasScaler>(), null, d), c, null, false));
                s_huds[c] = hud;
            }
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
            for (int i = 1; i < views.Count; i++) layer.Copies.Add(new Mirror(t, layer.Roots[i], null, views[i].World, i == 1));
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
            if (ui != null)
            {
                root.renderMode = RenderMode.ScreenSpaceCamera;
                root.worldCamera = ui;
                root.planeDistance = 10f;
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
            if (scaler != null)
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
                Display screen = display > 0 && display < Display.displays.Length ? Display.displays[display] : null;
                if (screen != null && screen.systemHeight > 0 && scaler.GetComponent<FixedAspectRatioRootCanvas>() != null)
                    s.matchWidthOrHeight = screen.systemWidth * 9 > screen.systemHeight * 16 ? 1f : 0f;
            }
            // CanvasScaler sizes a canvas by Canvas.targetDisplay: on another monitor that is its size, not the main one's.
            if (display > 0) root.targetDisplay = display;
            return root;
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
            private readonly Node top;
            private readonly Dictionary<Transform, Node> nodes = new Dictionary<Transform, Node>();
            private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();

            internal Mirror(Transform src, Canvas root, Canvas source, Camera camera, bool first)
            {
                this.root = root;
                this.source = source;
                this.camera = camera;
                this.first = first;
                if (source != null)
                {
                    top = new Node { Src = src, Dst = root.transform };
                    AddParts(top);
                    nodes[src] = top;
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
                    if (d.anchorMin != s.anchorMin) d.anchorMin = s.anchorMin;
                    if (d.anchorMax != s.anchorMax) d.anchorMax = s.anchorMax;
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
                n.Move = src.GetComponent<UI_Move>();
                n.Hover = src.GetComponent<HoverIconUIController>();
            }

            private void SyncParts(Node n)
            {
                if (n.Move != null) SyncMove(n);
                if (n.DstG != null) SyncGraphic(n);
                if (n.DstGroup != null && n.SrcGroup != null) n.DstGroup.alpha = n.SrcGroup.alpha;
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

            // UGUI's setters do nothing when the value is unchanged, so these mark nothing dirty in a still frame.
            private void SyncGraphic(Node n)
            {
                Graphic s = n.SrcG, d = n.DstG;
                if (s == null) return;
                d.enabled = s.enabled;
                d.color = s.color;
                Material m = s.material, mine;
                d.material = m != null && materials.TryGetValue(m, out mine) ? mine : m;

                var si = s as Image;
                if (si != null)
                {
                    var di = (Image)d;
                    di.sprite = si.overrideSprite;
                    di.type = si.type;
                    di.preserveAspect = si.preserveAspect;
                    di.fillCenter = si.fillCenter;
                    di.fillMethod = si.fillMethod;
                    di.fillAmount = si.fillAmount;
                    di.fillClockwise = si.fillClockwise;
                    di.fillOrigin = si.fillOrigin;
                    return;
                }
                var st = s as Text;
                if (st != null)
                {
                    var dt = (Text)d;
                    dt.font = st.font;
                    dt.fontSize = st.fontSize;
                    dt.fontStyle = st.fontStyle;
                    dt.lineSpacing = st.lineSpacing;
                    dt.supportRichText = st.supportRichText;
                    dt.alignment = st.alignment;
                    dt.alignByGeometry = st.alignByGeometry;
                    dt.resizeTextForBestFit = st.resizeTextForBestFit;
                    dt.resizeTextMinSize = st.resizeTextMinSize;
                    dt.resizeTextMaxSize = st.resizeTextMaxSize;
                    dt.horizontalOverflow = st.horizontalOverflow;
                    dt.verticalOverflow = st.verticalOverflow;
                    dt.text = st.text;
                    return;
                }
                var sr = s as RawImage;
                if (sr != null)
                {
                    var dr = (RawImage)d;
                    dr.texture = sr.texture;
                    dr.uvRect = sr.uvRect;
                }
            }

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
            internal UI_Move Move;
            internal HoverIconUIController Hover;
            internal Material OwnMaterial;   // the source material this node's copy was made for
        }
    }
}
