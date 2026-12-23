using System;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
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
    /// With ChefCam's split views (or a view per monitor), every view has a camera of its own: each
    /// view then gets its own markers, on a canvas of its UI camera, placed through its camera and
    /// cut off at its edge; the plate and the legend stay one per screen (ChefCam copies them to its other monitors).
    /// </summary>
    internal sealed class SlotView
    {
        internal enum Status { None, Choosing, Ready, Waiting, Loading, NoMod, Bot, Away }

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
            /// <summary>The bot button: a free spot a bot could go on (a faint "+ BOT"), or, with arrows, the spot picked
            /// (free: add one there; a bot's: take it out).</summary>
            public bool BotSpot;
            /// <summary>The spot picked is the player's own: a bot plays for them.</summary>
            public bool BotSelf;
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
        // How far in from a view's edge a marker of a spot outside it is pinned (canvas units: half a marker), and its size there.
        private const float EdgeMarginX = 130f;
        private const float EdgeMarginY = 75f;
        private const float EdgeScale = 0.8f;

        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color NeutralColour = new Color(0.8f, 0.86f, 0.93f, 1f);
        private static readonly Color DeniedColour = new Color(1f, 0.42f, 0.32f, 1f);
        private static readonly Color ReadyColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.8f);
        private static readonly Color FreeColour = new Color(0.55f, 0.6f, 0.68f, 1f);
        // Everything about bots (their status, the spots one can go on) is drawn in this one colour.
        private static readonly Color BotColour = new Color(0.45f, 0.88f, 1f, 1f);

        private GameArt _art;
        private GameObject _root;
        private CanvasGroup _rootGroup;
        private RectTransform _markersRoot;
        private RectTransform _top;
        private RectTransform _legend;
        private GameObject _legendItems, _botLegend, _botHint;
        private Text _botsLabel, _botSelect, _botHintText;
        private Text _tag;
        private GameObject _skipTrack;
        private RectTransform _skipFill;
        private float _openedAt;
        private bool _closing;
        private float _closedAt;
        private Camera _camera;
        private readonly List<MarkerView> _markers = new List<MarkerView>();

        /// <summary>A ChefCam view and the markers drawn in it.</summary>
        private sealed class ViewLayer
        {
            public Camera World, Ui;
            public Canvas Canvas;
            public CanvasGroup Group;
            public RectTransform Layer;
            public readonly List<MarkerView> Markers = new List<MarkerView>();
        }

        private readonly List<ViewLayer> _views = new List<ViewLayer>();
        private readonly List<Vector3> _points = new List<Vector3>();   // where each marker floats, from the last Render
        private Canvas _canvas;
        private bool _late;
        private static readonly List<Camera> s_wanted = new List<Camera>();   // world, UI, world, UI...
        private static FieldInfo s_chefCamAll, s_viewWorld, s_viewUi, s_viewChefs;
        private static bool s_chefCamLooked;

        /// <summary>Built and not yet closed (a closing screen is only fading out).</summary>
        internal bool IsAlive
        {
            get { return _root != null && !_closing; }
        }

        /// <param name="botsLabel">The label of ChefBots' add-bots button; null: not shown.</param>
        internal static SlotView Build(GameArt art, PlayerInputLookup.Player legendPlayer, bool showSwitch, string skipLabel, string botsLabel)
        {
            var view = new SlotView();
            view._art = art;
            view.BuildCanvas();
            view.BuildTop();
            view.BuildLegend(legendPlayer, showSwitch, skipLabel, botsLabel);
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
            _canvas = canvas;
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

        private void BuildLegend(PlayerInputLookup.Player player, bool showSwitch, string skipLabel, string botsLabel)
        {
            _legend = Child("Legend", _root.transform);
            _legend.anchorMin = _legend.anchorMax = new Vector2(0.5f, 0f);
            _legend.pivot = new Vector2(0.5f, 0f);
            _legend.sizeDelta = new Vector2(1500f, 56f);
            _legend.anchoredPosition = new Vector2(0f, 24f);
            AddImage(_legend, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform items = Child("Items", _legend, new Vector2(0f, 2f), new Vector2(1460f, 50f));
            _legendItems = items.gameObject;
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
            if (botsLabel != null)
            {
                Spacer(row.transform, 16f);
                GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.Curse, player, 38f, "Y", _art.Header);
                _botsLabel = AddLabel(row.transform, _art.Header, 26, BotColour, botsLabel);
                BuildBotLegend(player);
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

        /// <summary>
        /// While a bot is being placed: the legend says what each button does now, and a line under the plate says
        /// what is going on (the rest of the screen is still the kitchen, with every free spot marked "+ BOT").
        /// </summary>
        private void BuildBotLegend(PlayerInputLookup.Player player)
        {
            RectTransform items = Child("BotItems", _legend, new Vector2(0f, 2f), new Vector2(1460f, 50f));
            HorizontalLayoutGroup row = MakeRow(items, 8f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISelectNotStart, player, 38f, "SELECT", _art.Header);
            _botSelect = AddLabel(row.transform, _art.Header, 26, BotColour, Lang.T("ADD THE BOT HERE", "THÊM ĐẦU BẾP MÁY Ở ĐÂY"));
            Spacer(row.transform, 16f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UICancel, player, 38f, "BACK", _art.Header);
            AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("CANCEL", "THÔI"));
            _botLegend = items.gameObject;
            _botLegend.SetActive(false);

            // Under the plate (which sits 62 below the middle of the top strip, 104 tall).
            RectTransform hint = Child("BotHint", _top, new Vector2(0f, -150f), new Vector2(1100f, 52f));
            AddImage(hint, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform hintText = Child("Text", hint, new Vector2(0f, 2f), new Vector2(1060f, 44f));
            _botHintText = AddText(hintText, _art.Header, 28, BotColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(_botHintText.gameObject);
            _botHint = hint.gameObject;
            _botHint.SetActive(false);
        }

        /// <summary>
        /// The bot legend: how many more bots fit and how many added here can be taken out (none of either greys it
        /// out), and whether someone is picking a spot for the button now (the legend then shows what confirming does
        /// there, <paramref name="onBot"/>: take that bot out, <paramref name="onSelf"/>: a bot plays for them, and the
        /// hint line shows under the plate). <paramref name="self"/>: a player here can have a bot play for them.
        /// </summary>
        internal void ShowBots(int left, int removable, bool placing, bool onBot, bool onSelf, bool self)
        {
            if (!IsAlive || _botsLabel == null) return;
            string label = left > 0 && removable > 0 ? Lang.F("ADD / REMOVE BOT ({0} LEFT)", "THÊM / BỎ ĐẦU BẾP MÁY (CÒN {0})", left)
                : left > 0 ? Lang.F("ADD BOT ({0} LEFT)", "THÊM ĐẦU BẾP MÁY (CÒN {0})", left)
                : removable > 0 ? Lang.T("REMOVE BOT", "BỎ ĐẦU BẾP MÁY")
                : self ? Lang.T("BOT PLAYS FOR ME", "MÁY CHƠI THAY")
                : Lang.T("NO ROOM FOR BOTS", "HẾT CHỖ CHO ĐẦU BẾP MÁY");
            if (_botsLabel.text != label) _botsLabel.text = label;
            _botsLabel.color = left > 0 || removable > 0 || self ? BotColour : FreeColour;
            string select = onSelf ? Lang.T("LET A BOT PLAY FOR ME", "ĐỂ MÁY CHƠI THAY") : onBot ? Lang.T("REMOVE THIS BOT", "BỎ ĐẦU BẾP MÁY NÀY") : Lang.T("ADD THE BOT HERE", "THÊM ĐẦU BẾP MÁY Ở ĐÂY");
            if (_botSelect.text != select) _botSelect.text = select;
            _botSelect.color = onBot ? DeniedColour : BotColour;
            string hint = onSelf ? Lang.T("A BOT PLAYS FOR YOU UNTIL YOU PRESS ANY KEY", "MÁY CHƠI THAY BẠN CHO ĐẾN KHI BẠN BẤM PHÍM BẤT KỲ")
                : self && left > 0 ? Lang.T("+ BOT SPOT: ADD A BOT.  YOUR OWN SPOT: A BOT PLAYS FOR YOU", "CHỖ + MÁY: THÊM MÁY.  CHỖ CỦA BẠN: MÁY CHƠI THAY")
                : removable == 0 ? Lang.T("ADDING A BOT CHEF: MOVE TO A + BOT SPOT AND CONFIRM", "THÊM ĐẦU BẾP MÁY: CHỌN MỘT CHỖ + MÁY RỒI CHỐT")
                : left == 0 ? Lang.T("REMOVING A BOT CHEF: MOVE TO IT AND CONFIRM", "BỎ ĐẦU BẾP MÁY: CHỌN ĐẦU BẾP ĐÓ RỒI CHỐT")
                : Lang.T("CONFIRM ON A + BOT SPOT TO ADD A BOT, ON A BOT TO REMOVE IT", "CHỐT Ở CHỖ + MÁY ĐỂ THÊM, Ở ĐẦU BẾP MÁY ĐỂ BỎ");
            if (_botHintText.text != hint) _botHintText.text = hint;
            if (_legendItems.activeSelf == placing) _legendItems.SetActive(!placing);
            if (_botLegend.activeSelf != placing) _botLegend.SetActive(placing);
            if (_botHint.activeSelf != placing) _botHint.SetActive(placing);
        }

        private MarkerView BuildMarker(int number, RectTransform parent)
        {
            var marker = new MarkerView();
            marker.Root = Child("Spot " + number, parent);
            marker.Root.anchorMin = marker.Root.anchorMax = new Vector2(0.5f, 0.5f);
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

        /// <summary>
        /// Where a point of the kitchen is on screen, in pixels (false when behind the camera), as the player of
        /// <paramref name="chef"/> sees it: through their own ChefCam view when there is one.
        /// </summary>
        internal bool TryScreen(Vector3 world, GameObject chef, out Vector2 point)
        {
            point = Vector2.zero;
            Camera camera = CameraOf(chef);
            if (camera == null) return false;
            Vector3 screen = camera.WorldToScreenPoint(world);
            point = new Vector2(screen.x, screen.y);
            return screen.z > 0f;
        }

        /// <summary>The camera a chef's player looks through: the ChefCam view that follows the chef, else the kitchen camera.</summary>
        private Camera CameraOf(GameObject chef)
        {
            IList all = chef != null ? ChefCamViews() : null;
            PlayerControls controls = chef != null ? chef.GetComponent<PlayerControls>() : null;
            if (all != null && s_viewChefs != null && controls != null)
                foreach (object view in all)
                {
                    var chefs = s_viewChefs.GetValue(view) as IList;
                    var world = s_viewWorld.GetValue(view) as Camera;
                    if (world != null && world.isActiveAndEnabled && chefs != null && chefs.Contains(controls)) return world;
                }
            return KitchenCamera();
        }

        /// <summary>Draws one frame: the markers over the spots and the ready count.</summary>
        internal void Render(List<MarkerInfo> markers, string tag, bool everyoneReady)
        {
            if (!IsAlive) return;
            float now = Time.unscaledTime;
            ApplyOpen(now);
            _tag.text = tag;
            _tag.color = everyoneReady ? ReadyColour : TitleColour;

            _points.Clear();
            foreach (MarkerInfo marker in markers) _points.Add(marker.World + Vector3.up * MarkerHeight);
            if (!_late)
            {
                // ChefCam (and the game's own camera) move in LateUpdate, after this: the markers are placed again
                // right before the canvases are drawn, so they never trail a gliding camera by a frame.
                Canvas.willRenderCanvases += Late;
                _late = true;
            }

            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 4f));
            bool split = SyncViews();
            // The overlay's markers would line up with one view only: hidden while the views have their own.
            if (_markersRoot.gameObject.activeSelf == split) _markersRoot.gameObject.SetActive(!split);
            if (!split)
            {
                DrawMarkers(_markers, _markersRoot, KitchenCamera(), null, RootScale(), markers, now, pulse);
                return;
            }
            foreach (ViewLayer v in _views)
                DrawMarkers(v.Markers, v.Layer, v.World, v.Ui, ViewScale(v), markers, now, pulse);
        }

        /// <summary>One set of markers, placed over the spots as <paramref name="world"/> sees them (ui: the canvas's camera, null for the overlay).</summary>
        private void DrawMarkers(List<MarkerView> views, RectTransform layer, Camera world, Camera ui, float scale,
            List<MarkerInfo> markers, float now, float pulse)
        {
            while (views.Count < markers.Count) views.Add(BuildMarker(views.Count + 1, layer));
            for (int i = 0; i < views.Count; i++)
            {
                MarkerView view = views[i];
                Vector2 local = Vector2.zero;
                bool edge = false;
                bool shown = i < markers.Count && world != null && Locate(layer, world, ui, scale, _points[i], out local, out edge);
                if (view.Root.gameObject.activeSelf != shown) view.Root.gameObject.SetActive(shown);
                if (!shown) continue;
                view.Root.anchoredPosition = local;
                ShowMarker(view, markers[i], now, pulse, edge);
            }
        }

        /// <summary>The markers again, from where the cameras are now (they moved since <see cref="Render"/>).</summary>
        private void Late()
        {
            try
            {
                if (_root == null)
                {
                    Unhook();
                    return;
                }
                if (_markersRoot.gameObject.activeSelf) Reposition(_markers, _markersRoot, KitchenCamera(), null, RootScale());
                foreach (ViewLayer v in _views)
                {
                    // ChefCam took the view away since Render: a canvas without its camera would be drawn over the whole main screen.
                    if (v.Canvas != null && v.Ui == null && v.Canvas.enabled) v.Canvas.enabled = false;
                    if (v.Canvas != null && v.World != null && v.Ui != null) Reposition(v.Markers, v.Layer, v.World, v.Ui, ViewScale(v));
                }
            }
            catch (Exception error)
            {
                Unhook();
                Plugin.Log.LogDebug("Không đặt lại được số chỗ theo máy quay: " + error.Message);
            }
        }

        private void Reposition(List<MarkerView> views, RectTransform layer, Camera world, Camera ui, float scale)
        {
            if (world == null) return;
            for (int i = 0; i < views.Count && i < _points.Count; i++)
            {
                MarkerView view = views[i];
                Vector2 local;
                bool edge;
                if (view.Root.gameObject.activeSelf && Locate(layer, world, ui, scale, _points[i], out local, out edge))
                    view.Root.anchoredPosition = local;
            }
        }

        private void Unhook()
        {
            if (!_late) return;
            Canvas.willRenderCanvases -= Late;
            _late = false;
        }

        private float RootScale()
        {
            return _canvas != null ? Mathf.Max(0.01f, _canvas.scaleFactor) : 1f;
        }

        /// <summary>
        /// A view's canvas is sized by the view's height, as the kitchen in it is (the camera keeps its vertical field of view),
        /// and belongs to the view's monitor (a canvas reads its own display's size, not the camera's).
        /// </summary>
        private static float ViewScale(ViewLayer v)
        {
            float scale = Mathf.Max(0.01f, v.Ui.pixelHeight / 1080f);
            if (!Mathf.Approximately(v.Canvas.scaleFactor, scale)) v.Canvas.scaleFactor = scale;
            if (v.Canvas.targetDisplay != v.Ui.targetDisplay) v.Canvas.targetDisplay = v.Ui.targetDisplay;   // ChefCam's World and Ui share it
            return scale;
        }

        /// <summary>
        /// Where a point of the kitchen falls in <paramref name="layer"/> (false when behind the camera). A point
        /// outside the camera's part of the screen (a ChefCam view shows only part of the kitchen) is pinned to
        /// that part's edge, toward the point (<paramref name="edge"/>), so every spot stays in sight.
        /// </summary>
        private static bool Locate(RectTransform layer, Camera world, Camera ui, float scale, Vector3 point, out Vector2 local, out bool edge)
        {
            local = Vector2.zero;
            edge = false;
            Vector3 screen = world.WorldToScreenPoint(point);
            if (screen.z <= 0f) return false;
            Rect area = world.pixelRect;
            Vector2 centre = area.center;
            Vector2 offset = new Vector2(screen.x, screen.y) - centre;
            if (Mathf.Abs(offset.x) > area.width * 0.5f || Mathf.Abs(offset.y) > area.height * 0.5f)
            {
                float halfX = Mathf.Max(1f, area.width * 0.5f - EdgeMarginX * scale);
                float halfY = Mathf.Max(1f, area.height * 0.5f - EdgeMarginY * scale);
                float t = 1f;
                if (Mathf.Abs(offset.x) > halfX) t = Mathf.Min(t, halfX / Mathf.Abs(offset.x));
                if (Mathf.Abs(offset.y) > halfY) t = Mathf.Min(t, halfY / Mathf.Abs(offset.y));
                offset *= t;
                edge = true;
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, centre + offset, ui, out local);
        }

        /// <summary>
        /// Follows ChefCam's views (read by name, as it is optional): true when every view has its own UI camera (two or
        /// more views, or one on another monitor). ChefCam makes them again when players or settings change; so are the canvases here.
        /// </summary>
        private bool SyncViews()
        {
            s_wanted.Clear();
            IList all = ChefCamViews();
            if (all != null && all.Count > 0)
                foreach (object view in all)
                {
                    var world = s_viewWorld.GetValue(view) as Camera;
                    var ui = s_viewUi.GetValue(view) as Camera;
                    if (world == null || ui == null)
                    {
                        s_wanted.Clear();
                        break;
                    }
                    s_wanted.Add(world);
                    s_wanted.Add(ui);
                }
            bool same = s_wanted.Count == _views.Count * 2;
            for (int i = 0; same && i < _views.Count; i++)
                same = _views[i].Canvas != null && _views[i].World == s_wanted[2 * i] && _views[i].Ui == s_wanted[2 * i + 1];
            if (!same)
            {
                DropViews();
                for (int i = 0; i + 1 < s_wanted.Count; i += 2) _views.Add(MakeView(s_wanted[i], s_wanted[i + 1], i / 2));
            }
            return _views.Count > 0;
        }

        private static IList ChefCamViews()
        {
            if (!s_chefCamLooked)
            {
                s_chefCamLooked = true;
                Type views = AccessTools.TypeByName("ChefCam.Views");
                Type view = AccessTools.TypeByName("ChefCam.Views+View");
                if (views != null && view != null)
                {
                    s_chefCamAll = AccessTools.Field(views, "All");
                    s_viewWorld = AccessTools.Field(view, "World");
                    s_viewUi = AccessTools.Field(view, "Ui");
                    s_viewChefs = AccessTools.Field(view, "Chefs");   // optional: which view a chef's player looks at
                }
                if (s_chefCamAll == null || s_viewWorld == null || s_viewUi == null) s_chefCamAll = null;
                else Plugin.Log.LogInfo("Slot Picker: có Chef Cam, số chỗ sẽ hiện trong từng góc nhìn.");
            }
            return s_chefCamAll == null ? null : s_chefCamAll.GetValue(null) as IList;
        }

        private ViewLayer MakeView(Camera world, Camera ui, int index)
        {
            var go = new GameObject("SlotPicker_SpotSelect view " + (index + 1), typeof(RectTransform));
            go.layer = _root.layer;   // the UI layer, which ChefCam's UI cameras draw
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = ui;
            canvas.planeDistance = 10f;
            canvas.sortingOrder = 5000;   // over the view's hover icons
            CanvasGroup group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            group.alpha = _rootGroup != null ? _rootGroup.alpha : 1f;
            return new ViewLayer { World = world, Ui = ui, Canvas = canvas, Group = group, Layer = Stretch(Child("Markers", go.transform)) };
        }

        private void DropViews()
        {
            foreach (ViewLayer v in _views)
                if (v.Canvas != null) Object.Destroy(v.Canvas.gameObject);   // its markers with it
            _views.Clear();
        }

        private void ShowMarker(MarkerView view, MarkerInfo info, float now, float pulse, bool edge)
        {
            bool free = string.IsNullOrEmpty(info.Label);
            bool cursor = info.Arrows >= 0;
            // Placing a bot: the picked spot reads as the bot that will stand there, every other free spot as a place it could go.
            bool botPick = info.BotSpot && cursor && free, botFree = info.BotSpot && !cursor && free;
            bool botSelf = info.BotSelf && cursor;
            bool botRemove = info.BotSpot && cursor && !free && !botSelf;   // on a bot added here: confirming takes it out
            Color colour = botRemove ? DeniedColour : botPick || botSelf ? BotColour : free || info.Colour == null ? FreeColour : info.Colour.UIColour;
            colour.a = 1f;
            float deniedAge = now - info.DeniedAt;
            if (deniedAge >= 0f && deniedAge < DeniedSeconds) colour = Color.Lerp(DeniedColour, colour, deniedAge / DeniedSeconds);
            view.BadgeImage.color = view.BadgeImage.sprite != null ? colour : WithAlpha(colour, 0.9f);
            view.Label.text = botRemove ? Lang.T("REMOVE BOT?", "BỎ MÁY NÀY?") : botPick ? Lang.T("BOT HERE?", "MÁY Ở ĐÂY?")
                : botSelf ? Lang.T("BOT PLAYS FOR ME?", "MÁY CHƠI THAY?") : botFree ? Lang.T("+ BOT", "+ MÁY") : free ? Lang.T("FREE", "TRỐNG") : info.Label;
            view.Label.color = botRemove ? DeniedColour : botPick || botFree || botSelf ? BotColour : free ? FreeColour
                : info.Status == Status.Ready || info.Status == Status.Waiting ? ReadyColour : info.Status == Status.Bot || info.Status == Status.Away ? BotColour : TitleColour;
            view.Status.text = botRemove ? Lang.T("CONFIRM TO REMOVE", "CHỐT ĐỂ BỎ") : botPick ? Lang.T("CONFIRM TO ADD", "CHỐT ĐỂ THÊM") : botSelf ? Lang.T("CONFIRM", "CHỐT") : StatusText(info.Status);
            view.Status.color = botRemove ? DeniedColour : botPick || botSelf || info.Status == Status.Bot || info.Status == Status.Away ? BotColour
                : info.Status == Status.Ready || info.Status == Status.Waiting ? ReadyColour : NeutralColour;

            SetArrows(view, info.Arrows);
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
            // A spot outside this view, pinned to its edge, is drawn smaller and fainter.
            view.Group.alpha = (botFree ? 0.55f + 0.3f * pulse : free && !cursor ? 0.7f : 1f) * (edge ? 0.75f : 1f);
            float grow = (cursor && !info.Asked ? 1.12f : 1f) * (edge ? EdgeScale : 1f);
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
                case Status.Away: return Lang.T("BOT - ANY KEY TO PLAY", "MÁY - BẤM PHÍM ĐỂ CHƠI");
                case Status.Bot: return Lang.T("BOT CHEF", "ĐẦU BẾP MÁY");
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
            float alpha = 1f - progress * progress;
            if (_rootGroup != null) _rootGroup.alpha = alpha;
            foreach (ViewLayer v in _views)
            {
                if (v.Group != null) v.Group.alpha = alpha;
                // ChefCam took the view away meanwhile: a canvas without its camera would cover the whole screen.
                if (v.Canvas != null && v.Ui == null) v.Canvas.enabled = false;
            }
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
            DropViews();
            Unhook();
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
