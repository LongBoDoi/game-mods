using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SlotPicker
{
    /// <summary>
    /// The spot screen, drawn on the kitchen itself with the game's own UI art and fonts (see
    /// <see cref="GameArt"/>) on an overlay canvas of its own. Every spot has a marker floating over
    /// it: its number in its occupant's colour, their name (or FREE) and what they are doing. The
    /// spot a player of this PC is moving carries their coloured arrows. Only a CHOOSE YOUR SPOT
    /// plate with the ready count at the top and the game's control legend at the bottom sit
    /// around it, so the whole kitchen stays in view.
    /// </summary>
    internal sealed class SlotView
    {
        internal enum Status { None, Choosing, Ready, Waiting, Loading, NoMod }

        /// <summary>What one spot's marker shows.</summary>
        internal struct MarkerInfo
        {
            public int Number;
            public Vector3 World;
            /// <summary>Who stands there (null: nobody).</summary>
            public string Label;
            public ChefColourData Colour;
            public Status Status;
            /// <summary>A player of this PC moves the chef here: their arrows show (-1: none).</summary>
            public int Arrows;
            /// <summary>Online: the spot a guest asked the host for, not there yet (their arrows, faded).</summary>
            public bool Asked;
            public float PunchAt;
            public float DeniedAt;
        }

        private sealed class MarkerView
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public RectTransform Badge;
            public Image BadgeImage;
            public Text Number;
            public Text Label;
            public Text Status;
            public Image Left, Right;
            public int ArrowColour = -1;
        }

        // How far above a spot (in the kitchen's units) its marker floats: about over a chef's head.
        private const float MarkerHeight = 1.9f;
        private const float TitleSize = 50f;
        private const float TagWidth = 260f;
        private const float OpenSeconds = 0.3f;
        private const float CloseSeconds = 0.25f;
        private const float PunchSeconds = 0.18f;
        private const float DeniedSeconds = 0.35f;

        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color NeutralColour = new Color(0.8f, 0.86f, 0.93f, 1f);
        private static readonly Color DeniedColour = new Color(1f, 0.42f, 0.32f, 1f);
        private static readonly Color ReadyColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.8f);
        private static readonly Color FreeColour = new Color(0.55f, 0.6f, 0.68f, 1f);

        private GameArt _art;
        private GameObject _root;
        private CanvasGroup _rootGroup;
        private RectTransform _markersRoot;
        private RectTransform _top;
        private RectTransform _legend;
        private Text _tag;
        private GameObject _skipTrack;
        private RectTransform _skipFill;
        private float _openedAt;
        private bool _closing;
        private float _closedAt;
        private Camera _camera;
        private readonly List<MarkerView> _markers = new List<MarkerView>();

        /// <summary>Built and not yet closed (a closing screen is only fading out).</summary>
        internal bool IsAlive
        {
            get { return _root != null && !_closing; }
        }

        internal static SlotView Build(GameArt art, PlayerInputLookup.Player legendPlayer, bool showSwitch, string skipLabel)
        {
            var view = new SlotView();
            view._art = art;
            view.BuildCanvas();
            view.BuildTop();
            view.BuildLegend(legendPlayer, showSwitch, skipLabel);
            view._openedAt = Time.unscaledTime;
            view.ApplyOpen(Time.unscaledTime);
            return view;
        }

        private void BuildCanvas()
        {
            _root = new GameObject("SlotPicker_SpotSelect", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) _root.layer = uiLayer;
            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            scaler.matchWidthOrHeight = aspect >= 16f / 9f ? 1f : 0f;
            _rootGroup = _root.AddComponent<CanvasGroup>();
            _rootGroup.interactable = false;
            _rootGroup.blocksRaycasts = false;
            _markersRoot = Stretch(Child("Markers", _root.transform));
        }

        /// <summary>The CHOOSE YOUR SPOT plate and the ready count, at the top.</summary>
        private void BuildTop()
        {
            _top = Child("Top", _root.transform);
            _top.anchorMin = _top.anchorMax = new Vector2(0.5f, 1f);
            _top.pivot = new Vector2(0.5f, 1f);
            _top.sizeDelta = new Vector2(1000f, 120f);

            var plate = Child("Header", _top, Vector2.zero, new Vector2(560f, 104f));
            AddImage(plate, _art.Get(GameArt.HeaderSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            RectTransform title = Child("Title", plate, new Vector2(0f, 6f), new Vector2(460f, 72f));
            Text titleText = AddText(title, _art.Header, (int)TitleSize, TitleColour, TextAnchor.MiddleCenter,
                Lang.T("CHOOSE YOUR SPOT", "CHỌN CHỖ ĐỨNG"), true);
            float width = Mathf.Clamp(titleText.preferredWidth + 130f, 420f, 700f);
            plate.sizeDelta = new Vector2(width, 104f);
            title.sizeDelta = new Vector2(width - 110f, 72f);

            RectTransform tagBox = Child("Status", _top, Vector2.zero, new Vector2(TagWidth, 68f));
            AddImage(tagBox, _art.Get(GameArt.BoxSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            RectTransform tagText = Child("Text", tagBox, new Vector2(-3f, 4f), new Vector2(TagWidth - 40f, 48f));
            _tag = AddText(tagText, _art.Header, 28, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(_tag.gameObject);

            float total = width + 20f + TagWidth;
            plate.anchoredPosition = new Vector2(-total / 2f + width / 2f, -62f);
            tagBox.anchoredPosition = new Vector2(total / 2f - TagWidth / 2f, -58f);
        }

        private void BuildLegend(PlayerInputLookup.Player player, bool showSwitch, string skipLabel)
        {
            _legend = Child("Legend", _root.transform);
            _legend.anchorMin = _legend.anchorMax = new Vector2(0.5f, 0f);
            _legend.pivot = new Vector2(0.5f, 0f);
            _legend.sizeDelta = new Vector2(1500f, 56f);
            _legend.anchoredPosition = new Vector2(0f, 24f);
            AddImage(_legend, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform items = Child("Items", _legend, new Vector2(0f, 2f), new Vector2(1460f, 50f));
            HorizontalLayoutGroup row = MakeRow(items, 8f);

            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISelectNotStart, player, 38f, "SELECT", _art.Header);
            AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("CONFIRM", "CHỐT"));
            Spacer(row.transform, 16f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UICancel, player, 38f, "BACK", _art.Header);
            AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("UNDO", "BỎ CHỐT"));
            if (showSwitch)
            {
                Spacer(row.transform, 16f);
                GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.PlayerSwitch, player, 38f, "SWITCH", _art.Header);
                AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("SWITCH CHEF", "ĐỔI ĐẦU BẾP"));
            }
            Spacer(row.transform, 16f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISkip, player, 38f, "SKIP", _art.Header);
            Text skip = AddLabel(row.transform, _art.Header, 26, TitleColour, skipLabel);

            // Fills under the skip label while the button is held, like the game's cutscene skip.
            RectTransform track = Child("SkipTrack", skip.transform);
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0f, 0.5f);
            track.sizeDelta = new Vector2(0f, 6f);
            track.anchoredPosition = new Vector2(0f, -2f);
            AddImage(track, null, new Color(0f, 0f, 0f, 0.35f));
            _skipFill = Child("Fill", track);
            _skipFill.anchorMin = Vector2.zero;
            _skipFill.anchorMax = Vector2.one;
            _skipFill.pivot = new Vector2(0f, 0.5f);
            _skipFill.offsetMin = Vector2.zero;
            _skipFill.offsetMax = Vector2.zero;
            AddImage(_skipFill, null, ReadyColour);
            _skipTrack = track.gameObject;
            ShowSkipProgress(0f);
        }

        private MarkerView BuildMarker(int number)
        {
            var marker = new MarkerView();
            marker.Root = Child("Spot " + number, _markersRoot);
            marker.Root.anchorMin = marker.Root.anchorMax = Vector2.zero;
            marker.Root.pivot = new Vector2(0.5f, 0.5f);
            marker.Root.sizeDelta = new Vector2(260f, 140f);
            marker.Group = marker.Root.gameObject.AddComponent<CanvasGroup>();

            marker.Badge = Child("Badge", marker.Root, new Vector2(0f, 34f), new Vector2(72f, 58f));
            marker.BadgeImage = AddImage(marker.Badge, _art.Get(GameArt.BadgeSprite), FreeColour);
            RectTransform digits = Child("Number", marker.Badge, new Vector2(-2f, 3f), new Vector2(62f, 50f));
            marker.Number = AddText(digits, _art.Header, 40, Color.white, TextAnchor.MiddleCenter,
                number.ToString(CultureInfo.InvariantCulture), false);
            AddShadow(marker.Number.gameObject);

            RectTransform label = Child("Label", marker.Root, new Vector2(0f, -14f), new Vector2(260f, 34f));
            marker.Label = AddText(label, _art.Header, 28, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(marker.Label.gameObject);
            RectTransform status = Child("Status", marker.Root, new Vector2(0f, -44f), new Vector2(260f, 28f));
            marker.Status = AddText(status, _art.Header, 22, NeutralColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(marker.Status.gameObject);
            return marker;
        }

        /// <summary>A player's coloured arrows either side of a marker's number (made when first needed).</summary>
        private void SetArrows(MarkerView marker, int colour)
        {
            if (marker.ArrowColour == colour) return;
            if (marker.Left != null) Object.Destroy(marker.Left.gameObject);
            if (marker.Right != null) Object.Destroy(marker.Right.gameObject);
            marker.Left = marker.Right = null;
            marker.ArrowColour = colour;
            if (colour < 0) return;
            marker.Left = Arrow(marker.Root, "L", colour, -66f);
            marker.Right = Arrow(marker.Root, "R", colour, 66f);
        }

        private Image Arrow(RectTransform parent, string side, int colour, float x)
        {
            Sprite sprite = _art.Get("UI_ChefSelectArrows" + side + "_" + GameArt.ArrowColours[colour]);
            if (sprite == null)
                sprite = _art.Get(side == "L" ? "t_ui_arrow_left_standard_01" : "t_ui_arrow_right_standard_01");
            RectTransform rect = Child("Arrow" + side, parent, new Vector2(x, 34f), new Vector2(28f, 42f));
            Image image = AddImage(rect, sprite, GameArt.ArrowTints[colour]);
            image.preserveAspect = true;
            return image;
        }

        /// <summary>The arrow colour nearest a chef colour (for its player's arrows).</summary>
        internal static int ArrowColourOf(ChefColourData colour, PlayerInputLookup.Player player)
        {
            if (colour == null) return Mathf.Clamp((int)player, 0, GameArt.ArrowTints.Length - 1);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < GameArt.ArrowTints.Length; i++)
            {
                Color tint = GameArt.ArrowTints[i], c = colour.UIColour;
                float dr = tint.r - c.r, dg = tint.g - c.g, db = tint.b - c.b;
                float distance = dr * dr + dg * dg + db * db;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Shows how far the Skip hold has got (0 hides the bar).</summary>
        internal void ShowSkipProgress(float progress)
        {
            if (!IsAlive || _skipTrack == null) return;
            progress = Mathf.Clamp01(progress);
            if (_skipTrack.activeSelf != progress > 0f) _skipTrack.SetActive(progress > 0f);
            _skipFill.localScale = new Vector3(progress, 1f, 1f);
        }

        /// <summary>Where a point of the kitchen is on screen, in pixels (false when behind the camera).</summary>
        internal bool TryScreen(Vector3 world, out Vector2 point)
        {
            point = Vector2.zero;
            Camera camera = KitchenCamera();
            if (camera == null) return false;
            Vector3 screen = camera.WorldToScreenPoint(world);
            point = new Vector2(screen.x, screen.y);
            return screen.z > 0f;
        }

        /// <summary>Draws one frame: the markers over the spots and the ready count.</summary>
        internal void Render(List<MarkerInfo> markers, string tag, bool everyoneReady)
        {
            if (!IsAlive) return;
            float now = Time.unscaledTime;
            ApplyOpen(now);
            _tag.text = tag;
            _tag.color = everyoneReady ? ReadyColour : TitleColour;

            while (_markers.Count < markers.Count) _markers.Add(BuildMarker(_markers.Count + 1));
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 4f));
            for (int i = 0; i < _markers.Count; i++)
            {
                MarkerView view = _markers[i];
                Vector2 screen = Vector2.zero;
                bool shown = i < markers.Count && TryScreen(markers[i].World + Vector3.up * MarkerHeight, out screen);
                if (view.Root.gameObject.activeSelf != shown) view.Root.gameObject.SetActive(shown);
                if (shown) ShowMarker(view, markers[i], screen, now, pulse);
            }
        }

        private void ShowMarker(MarkerView view, MarkerInfo info, Vector2 screen, float now, float pulse)
        {
            // An overlay canvas is laid out in screen pixels: place the marker by them.
            view.Root.position = new Vector3(screen.x, screen.y, 0f);
            bool free = string.IsNullOrEmpty(info.Label);
            Color colour = free || info.Colour == null ? FreeColour : info.Colour.UIColour;
            colour.a = 1f;
            float deniedAge = now - info.DeniedAt;
            if (deniedAge >= 0f && deniedAge < DeniedSeconds) colour = Color.Lerp(DeniedColour, colour, deniedAge / DeniedSeconds);
            view.BadgeImage.color = view.BadgeImage.sprite != null ? colour : WithAlpha(colour, 0.9f);
            view.Label.text = free ? Lang.T("FREE", "TRỐNG") : info.Label;
            view.Label.color = free ? FreeColour : info.Status == Status.Ready || info.Status == Status.Waiting ? ReadyColour : TitleColour;
            view.Status.text = StatusText(info.Status);
            view.Status.color = info.Status == Status.Ready || info.Status == Status.Waiting ? ReadyColour : NeutralColour;

            SetArrows(view, info.Arrows);
            bool cursor = info.Arrows >= 0;
            if (cursor)
            {
                float alpha = info.Asked ? 0.45f : pulse;
                Color tint = WithAlpha(Color.white, alpha);
                view.Left.color = view.Left.sprite != null ? tint : WithAlpha(GameArt.ArrowTints[info.Arrows], alpha);
                view.Right.color = view.Right.sprite != null ? tint : WithAlpha(GameArt.ArrowTints[info.Arrows], alpha);
                float nudge = info.Asked ? 0f : 5f * Mathf.Sin(now * 6f);
                ((RectTransform)view.Left.transform).anchoredPosition = new Vector2(-66f - nudge, 34f);
                ((RectTransform)view.Right.transform).anchoredPosition = new Vector2(66f + nudge, 34f);
            }
            view.Group.alpha = free && !cursor ? 0.7f : 1f;
            float grow = cursor && !info.Asked ? 1.12f : 1f;
            view.Root.localScale = new Vector3(grow, grow, 1f);
            view.Badge.localScale = Punch(now - info.PunchAt, 0.25f);
            // The spot being chosen draws over the others.
            if (cursor) view.Root.SetAsLastSibling();
        }

        private static string StatusText(Status status)
        {
            switch (status)
            {
                case Status.Choosing: return Lang.T("CHOOSING...", "ĐANG CHỌN...");
                case Status.Ready: return Lang.T("READY!", "SẴN SÀNG!");
                case Status.Waiting: return Lang.T("WAITING FOR THE OTHERS...", "ĐANG CHỜ NGƯỜI KHÁC...");
                case Status.Loading: return Lang.T("LOADING...", "ĐANG TẢI...");
                case Status.NoMod: return Lang.T("NO MOD", "CHƯA CÀI MOD");
                default: return "";
            }
        }

        /// <summary>The plate drops in from the top and the legend rises from the bottom as the screen opens.</summary>
        private void ApplyOpen(float now)
        {
            float t = EaseOutBack(Mathf.Clamp01((now - _openedAt) / OpenSeconds));
            _top.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(140f, 0f, t));
            _legend.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-90f, 24f, t));
        }

        /// <summary>The camera that films the kitchen (kept while it lasts).</summary>
        private Camera KitchenCamera()
        {
            if (_camera != null && _camera.isActiveAndEnabled) return _camera;
            _camera = null;
            int layer = LayerMask.NameToLayer("Default");
            float depth = float.MinValue;
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera == null || !camera.isActiveAndEnabled || camera.targetTexture != null) continue;
                if (layer >= 0 && (camera.cullingMask & (1 << layer)) == 0) continue;
                if (camera.depth > depth)
                {
                    depth = camera.depth;
                    _camera = camera;
                }
            }
            if (_camera == null) _camera = Camera.main;
            return _camera;
        }

        /// <summary>Fades the screen out, then destroys it. As far as the caller knows, it is finished now.</summary>
        internal void Close()
        {
            if (_root == null || _closing) return;
            if (!_root.activeInHierarchy)
            {
                Destroy();
                return;
            }
            _closing = true;
            _closedAt = Time.unscaledTime;
            _skipTrack = null;
            _root.AddComponent<CloseFade>().View = this;
        }

        private bool StepClose()
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - _closedAt) / CloseSeconds);
            if (_rootGroup != null) _rootGroup.alpha = 1f - progress * progress;
            return progress >= 1f;
        }

        private sealed class CloseFade : MonoBehaviour
        {
            internal SlotView View;

            private void Update()
            {
                bool done;
                try
                {
                    done = View == null || View.StepClose();
                }
                catch (Exception error)
                {
                    Plugin.Log.LogDebug("Màn chọn chỗ không mờ dần được: " + error.Message);
                    done = true;
                }
                if (!done) return;
                if (View != null) View.Destroy();
                else Object.Destroy(gameObject);
                View = null;
            }
        }

        private void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _markers.Clear();
        }

        // --- small helpers -------------------------------------------------------------------

        private static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static Vector3 Punch(float age, float amount)
        {
            if (age < 0f || age >= PunchSeconds) return Vector3.one;
            float s = 1f + amount * Mathf.Sin(Mathf.PI * age / PunchSeconds);
            return new Vector3(s, s, 1f);
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Child(string name, Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform rect = Child(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>An image of <paramref name="sprite"/>, or a flat <paramref name="fallback"/> panel without it.</summary>
        private static Image AddImage(RectTransform rect, Sprite sprite, Color fallback)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = sprite != null ? Color.white : fallback;
            return image;
        }

        private static Text AddText(RectTransform rect, Font font, int size, Color colour, TextAnchor alignment,
            string value, bool shrinkToFit)
        {
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            if (shrinkToFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMaxSize = size;
                text.resizeTextMinSize = Mathf.Max(10, size / 2);
            }
            text.text = value;
            return text;
        }

        private static void AddShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = ShadowColour;
            shadow.effectDistance = new Vector2(2f, -3f);
        }

        private static HorizontalLayoutGroup MakeRow(RectTransform rect, float spacing)
        {
            HorizontalLayoutGroup row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = spacing;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            return row;
        }

        private static Text AddLabel(Transform row, Font font, int size, Color colour, string value)
        {
            RectTransform rect = Child("Label", row);
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            return text;
        }

        private static void Spacer(Transform row, float width)
        {
            LayoutElement layout = Child("Gap", row).gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = 1f;
        }
    }
}
