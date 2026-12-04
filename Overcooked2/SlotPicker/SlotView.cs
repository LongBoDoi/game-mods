using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SlotPicker
{
    /// <summary>
    /// The spot screen, built from the game's own UI art and fonts (see <see cref="GameArt"/>) on an
    /// overlay canvas of its own. The kitchen stays in view: this screen is about places in it. A
    /// numbered marker floats over every spot in its occupant's colour, with their name (or FREE),
    /// and a taped panel along the bottom holds one card per player (their chef character, name, the spot with
    /// the player's coloured arrows, and READY! once confirmed), under a CHOOSE YOUR SPOT plate with
    /// a ready count, above the game's control legend bar.
    /// </summary>
    internal sealed class SlotView
    {
        internal enum CardState { Choosing, Ready, Waiting, Loading, NoMod }

        /// <summary>What one card shows.</summary>
        internal struct CardInfo
        {
            public string Key;
            public string Title;
            public bool IsLocal;
            public PlayerInputLookup.Player Player;
            public ChefColourData Colour;
            /// <summary>The chef LEFT / RIGHT moves, pictured on the card (null: the chef hat instead).</summary>
            public GameObject Pictured;
            /// <summary>The spot of the chef LEFT / RIGHT moves.</summary>
            public int Spot;
            /// <summary>Online: asked of the host, not there yet.</summary>
            public bool Pending;
            /// <summary>A player alone with two chefs: which one (1 or 2) is shown; 0 otherwise.</summary>
            public int Chef;
            /// <summary>A player alone with two chefs: where the other one is.</summary>
            public string Other;
            public CardState State;
            public float PunchAt;
            public float DeniedAt;
        }

        /// <summary>What one spot's marker shows.</summary>
        internal struct MarkerInfo
        {
            public int Number;
            public Vector3 World;
            public int Team;
            /// <summary>Who stands there (null: nobody).</summary>
            public string Label;
            public ChefColourData Colour;
            /// <summary>The chef this PC's player is moving right now.</summary>
            public bool Active;
            public bool Ready;
        }

        private sealed class CardView
        {
            public string Key;
            public bool IsLocal;
            public RectTransform Root;
            public Image Back;
            public Color Tint;
            public RawImage Portrait;
            public GameObject Hat;
            public Text Spot;
            public RectTransform SpotRect;
            public Image Left, Right;
            public Text Other;
            public GameObject Badge;
            public GameObject Hint;
            public GameObject ConfirmIcon;
            public Text HintText;
        }

        private sealed class MarkerView
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Badge;
            public Text Number;
            public Text Label;
        }

        private const float GroupHeight = 460f;
        private const float LegendY = 36f;
        private const float PanelY = 218f;
        private const float PanelHeight = 280f;
        private const float CardsY = 208f;
        private const float CardWidth = 300f;
        private const float CardHeight = 196f;
        private const float CardGap = 22f;
        private const float SideMargin = 70f;
        private const float MinPanelWidth = 1000f;
        private const float MaxPanelWidth = 1880f;
        private const float PlateHeight = 116f;
        private const float TitleSize = 54f;
        private const float TagWidth = 280f;
        private const float TagGap = 26f;
        // How far above a spot (in the kitchen's units) its marker floats: about over a chef's head.
        private const float MarkerHeight = 1.9f;

        private const float OpenSeconds = 0.3f;
        private const float HideSeconds = 0.2f;
        private const float CloseSeconds = 0.25f;
        private const float HiddenScale = 0.86f;
        private const float PunchSeconds = 0.18f;
        private const float DeniedSeconds = 0.35f;
        private const float PeekY = -60f;
        private const float PeekHiddenY = 50f;

        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color NeutralColour = new Color(0.8f, 0.86f, 0.93f, 1f);
        private static readonly Color DeniedColour = new Color(1f, 0.58f, 0.48f, 1f);
        private static readonly Color ReadyColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.65f);
        private static readonly Color FreeColour = new Color(0.55f, 0.6f, 0.68f, 1f);
        private static readonly Color CardBackColour = new Color(0.12f, 0.18f, 0.28f, 0.92f);
        private static readonly Color PortraitBackColour = new Color(0.1f, 0.14f, 0.22f, 1f);

        private GameArt _art;
        private GameObject _root;
        private CanvasGroup _rootGroup;
        private RectTransform _markersRoot;
        private RectTransform _group;
        private CanvasGroup _groupAlpha;
        private RectTransform _panel;
        private RectTransform _plate;
        private RectTransform _title;
        private Text _titleText;
        private float _titleWidth;
        private RectTransform _tagBox;
        private Text _tag;
        private float _plateWidth;
        private GameObject _peek;
        private CanvasGroup _peekGroup;
        private GameObject _skipTrack;
        private RectTransform _skipFill;
        private bool _hidden;
        private float _shownFrom;
        private float _changedAt;
        private bool _closing;
        private float _closedAt;
        private string _signature;
        private Sprite _panelSprite;
        private Sprite _cardSprite;
        private Camera _camera;
        private readonly List<CardView> _cards = new List<CardView>();
        private readonly List<MarkerView> _markers = new List<MarkerView>();

        /// <summary>Built and not yet closed (a closing screen is only fading out).</summary>
        internal bool IsAlive
        {
            get { return _root != null && !_closing; }
        }

        /// <summary>The panel is hidden so the players can look at the kitchen.</summary>
        internal bool Hidden
        {
            get { return _hidden; }
        }

        internal static SlotView Build(GameArt art, PlayerInputLookup.Player legendPlayer, bool showSwitch, string skipLabel)
        {
            var view = new SlotView();
            view._art = art;
            view.BuildCanvas();
            view.BuildPanel();
            view.BuildLegend(legendPlayer, showSwitch, skipLabel);
            view._shownFrom = 0f;
            view._changedAt = Time.unscaledTime;
            view.ApplyShown(0f, Time.unscaledTime);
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

            // The markers sit under everything else, so the panel covers a marker behind it.
            _markersRoot = Stretch(Child("Markers", _root.transform));
        }

        private void BuildPanel()
        {
            // Everything along the bottom, scaled and faded together when hidden.
            _group = Child("Panel", _root.transform);
            _group.anchorMin = _group.anchorMax = new Vector2(0.5f, 0f);
            _group.pivot = new Vector2(0.5f, 0f);
            _group.anchoredPosition = Vector2.zero;
            _group.sizeDelta = new Vector2(1920f, GroupHeight);
            _groupAlpha = _group.gameObject.AddComponent<CanvasGroup>();

            _panelSprite = _art.Sliced(GameArt.CardSprites[0], new Vector4(120f, 95f, 120f, 95f), 135f);
            _panel = Child("Back", _group, Y(PanelY), new Vector2(MinPanelWidth, PanelHeight));
            Image back = AddImage(_panel, _panelSprite, new Color(0.3f, 0.4f, 0.52f, 0.95f));
            if (_panelSprite != null) back.type = Image.Type.Sliced;

            Sprite box = _art.Get(GameArt.BoxSprite);
            if (box != null)
            {
                float border = Mathf.Min(box.rect.width, box.rect.height) * 0.3f;
                _cardSprite = _art.Sliced(GameArt.BoxSprite, new Vector4(border, border, border, border), border * 100f / 22f);
            }

            _plate = Child("Header", _group, Vector2.zero, new Vector2(620f, PlateHeight));
            AddImage(_plate, _art.Get(GameArt.HeaderSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            _title = Child("Title", _plate, new Vector2(0f, 8f), new Vector2(520f, 80f));
            _titleText = AddText(_title, _art.Header, (int)TitleSize, TitleColour, TextAnchor.MiddleCenter,
                Lang.T("CHOOSE YOUR SPOT", "CHỌN CHỖ ĐỨNG"), false);
            _titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleText.verticalOverflow = VerticalWrapMode.Overflow;
            _titleWidth = _titleText.preferredWidth;
            if (_titleWidth <= 0f) _titleWidth = 560f;

            _tagBox = Child("Status", _group, Vector2.zero, new Vector2(TagWidth, 72f));
            AddImage(_tagBox, _art.Get(GameArt.BoxSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            RectTransform tagText = Child("Text", _tagBox, new Vector2(-3f, 5f), new Vector2(TagWidth - 40f, 50f));
            _tag = AddText(tagText, _art.Header, 30, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(_tag.gameObject);

            Layout(1);
        }

        /// <summary>A position in the bottom group, from its height above the screen's bottom edge.</summary>
        private static Vector2 Y(float fromBottom)
        {
            return new Vector2(0f, fromBottom - GroupHeight / 2f);
        }

        /// <summary>Sizes the panel for <paramref name="count"/> cards and places them in a row.</summary>
        private void Layout(int count)
        {
            count = Mathf.Max(1, count);
            float cardsWidth = count * CardWidth + (count - 1) * CardGap;
            float plateNeeded = _titleWidth + 150f;
            float width = Mathf.Max(MinPanelWidth, cardsWidth + 2f * SideMargin, plateNeeded + TagGap + TagWidth + 80f);
            width = Mathf.Min(width, MaxPanelWidth);
            _panel.sizeDelta = new Vector2(width, PanelHeight);

            _plateWidth = Mathf.Min(plateNeeded, width - 80f - TagGap - TagWidth);
            _plate.sizeDelta = new Vector2(_plateWidth, PlateHeight);
            float room = _plateWidth - 130f;
            _title.sizeDelta = new Vector2(room, 80f);
            _titleText.fontSize = room >= _titleWidth ? (int)TitleSize : Mathf.Max(26, (int)(TitleSize * room / _titleWidth));
            float group = _plateWidth + TagGap + TagWidth;
            float left = -group / 2f;
            float top = PanelY + PanelHeight / 2f;
            _plate.anchoredPosition = Y(top) + new Vector2(left + _plateWidth / 2f, 0f);
            _tagBox.anchoredPosition = Y(top) + new Vector2(left + _plateWidth + TagGap + TagWidth / 2f, 8f);

            float x = -cardsWidth / 2f + CardWidth / 2f;
            foreach (CardView card in _cards)
            {
                card.Root.anchoredPosition = Y(CardsY) + new Vector2(x, 0f);
                x += CardWidth + CardGap;
            }
        }

        private void SetCards(List<CardInfo> infos)
        {
            var signature = new StringBuilder();
            foreach (CardInfo info in infos)
                signature.Append(info.Key).Append(info.IsLocal ? "+" : "-")
                    .Append(info.Colour != null ? info.Colour.GetInstanceID() : 0).Append(info.Other != null ? "2" : "1").Append('/');
            string value = signature.ToString();
            if (value == _signature) return;
            _signature = value;
            foreach (CardView card in _cards)
                if (card.Root != null) Object.Destroy(card.Root.gameObject);
            _cards.Clear();
            for (int i = 0; i < infos.Count; i++) _cards.Add(BuildCard(infos[i]));
            Layout(_cards.Count);
        }

        private CardView BuildCard(CardInfo info)
        {
            var card = new CardView { Key = info.Key, IsLocal = info.IsLocal };
            card.Root = Child("Card " + info.Key, _group, Y(CardsY), new Vector2(CardWidth, CardHeight));
            card.Back = AddImage(card.Root, _cardSprite, CardBackColour);
            if (_cardSprite != null)
            {
                card.Back.type = Image.Type.Sliced;
                card.Back.color = new Color(0.78f, 0.86f, 0.95f, 1f);
            }

            int arrow = info.Colour != null ? NearestArrow(info.Colour.UIColour) : Mathf.Clamp((int)info.Player, 0, GameArt.ArrowColours.Length - 1);
            card.Tint = GameArt.ArrowTints[arrow];

            // The player's chef, or their chef hat when the chef can't be drawn (see ShowCard).
            var face = new Vector2(-CardWidth / 2f + 44f, 58f);
            if (info.Colour != null && info.Colour.Background != null)
            {
                RectTransform hat = Child("Hat", card.Root, face, new Vector2(56f, 50f));
                AddImage(hat, info.Colour.Background, Color.white).preserveAspect = true;
                card.Hat = hat.gameObject;
            }
            card.Portrait = AddPortrait(card.Root, face, 56f, card.Tint);
            const float nameX = 24f;
            RectTransform name = Child("Name", card.Root, new Vector2(nameX, 58f), new Vector2(CardWidth - 40f - 2f * nameX, 40f));
            AddShadow(AddText(name, _art.Header, 30, TitleColour, TextAnchor.MiddleCenter, info.Title, true).gameObject);

            card.SpotRect = Child("Spot", card.Root, new Vector2(0f, 8f), new Vector2(180f, 48f));
            card.Spot = AddText(card.SpotRect, _art.Header, 40, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(card.Spot.gameObject);
            // Only this PC's players get arrows: they're the ones who can move here.
            if (info.IsLocal)
            {
                card.Left = Arrow(card.Root, "L", arrow, -108f);
                card.Right = Arrow(card.Root, "R", arrow, 108f);
            }

            RectTransform other = Child("Other", card.Root, new Vector2(0f, -34f), new Vector2(CardWidth - 30f, 30f));
            card.Other = AddText(other, _art.Body, 22, NeutralColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(card.Other.gameObject);

            RectTransform badge = Child("Ready", card.Root, new Vector2(0f, -70f), new Vector2(180f, 50f));
            AddImage(badge, _art.Get(GameArt.BadgeSprite), ReadyColour).color = ReadyColour;
            RectTransform badgeText = Child("Text", badge, new Vector2(-3f, 3f), new Vector2(150f, 38f));
            AddShadow(AddText(badgeText, _art.Header, 28, Color.white, TextAnchor.MiddleCenter, Lang.T("READY!", "SẴN SÀNG!"), true).gameObject);
            card.Badge = badge.gameObject;

            RectTransform hint = Child("Hint", card.Root, new Vector2(0f, -70f), new Vector2(CardWidth - 20f, 44f));
            HorizontalLayoutGroup row = MakeRow(hint, 8f);
            if (info.IsLocal)
            {
                RectTransform icon = Child("Confirm", row.transform);
                MakeRow(icon, 0f);
                GameArt.AddButtonIcon(icon, PlayerInputLookup.LogicalButtonID.UISelectNotStart, info.Player, 34f, "A", _art.Header);
                card.ConfirmIcon = icon.gameObject;
            }
            card.HintText = AddLabel(row.transform, _art.Header, 24, NeutralColour, "");
            card.Hint = hint.gameObject;
            return card;
        }

        private Image Arrow(RectTransform parent, string side, int colourIndex, float x)
        {
            Sprite sprite = _art.Get("UI_ChefSelectArrows" + side + "_" + GameArt.ArrowColours[colourIndex]);
            if (sprite == null)
                sprite = _art.Get(side == "L" ? "t_ui_arrow_left_standard_01" : "t_ui_arrow_right_standard_01");
            RectTransform rect = Child("Arrow" + side, parent, new Vector2(x, 8f), new Vector2(22f, 34f));
            Image image = AddImage(rect, sprite, GameArt.ArrowTints[colourIndex]);
            image.preserveAspect = true;
            return image;
        }

        private void BuildLegend(PlayerInputLookup.Player player, bool showSwitch, string skipLabel)
        {
            RectTransform bar = Child("Legend", _group, Y(LegendY), new Vector2(1600f, 56f));
            AddImage(bar, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform items = Child("Items", bar, new Vector2(0f, 2f), new Vector2(1560f, 50f));
            HorizontalLayoutGroup row = MakeRow(items, 8f);

            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UILeft, player, 38f, "<", _art.Header);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UIRight, player, 38f, ">", _art.Header);
            AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("MOVE", "ĐỔI CHỖ"));
            Spacer(row.transform, 16f);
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
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UIChangeMode, player, 38f, "TAB", _art.Header);
            AddLabel(row.transform, _art.Header, 26, TitleColour, Lang.T("HIDE", "ẨN"));
            Spacer(row.transform, 16f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISkip, player, 38f, "SKIP", _art.Header);
            Text skip = AddLabel(row.transform, _art.Header, 26, TitleColour, skipLabel);

            // Shown instead of the panel while it is hidden to look at the kitchen.
            RectTransform peekBar = Child("Peek", _root.transform, Vector2.zero, new Vector2(560f, 60f));
            peekBar.anchorMin = peekBar.anchorMax = new Vector2(0.5f, 1f);
            peekBar.anchoredPosition = new Vector2(0f, PeekHiddenY);
            _peekGroup = peekBar.gameObject.AddComponent<CanvasGroup>();
            AddImage(peekBar, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform peekItems = Child("Items", peekBar, new Vector2(0f, 2f), new Vector2(540f, 52f));
            HorizontalLayoutGroup peekRow = MakeRow(peekItems, 8f);
            GameArt.AddButtonIcon(peekRow.transform, PlayerInputLookup.LogicalButtonID.UIChangeMode, player, 38f, "TAB", _art.Header);
            AddLabel(peekRow.transform, _art.Header, 26, TitleColour, Lang.T("SHOW SPOTS", "HIỆN BẢNG CHỌN CHỖ"));
            _peek = peekBar.gameObject;
            _peek.SetActive(false);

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
            marker.Root.sizeDelta = new Vector2(240f, 96f);
            marker.Group = marker.Root.gameObject.AddComponent<CanvasGroup>();
            RectTransform badge = Child("Badge", marker.Root, new Vector2(0f, 18f), new Vector2(64f, 52f));
            marker.Badge = AddImage(badge, _art.Get(GameArt.BadgeSprite), FreeColour);
            RectTransform digits = Child("Number", badge, new Vector2(-2f, 3f), new Vector2(56f, 44f));
            marker.Number = AddText(digits, _art.Header, 36, Color.white, TextAnchor.MiddleCenter,
                number.ToString(System.Globalization.CultureInfo.InvariantCulture), false);
            AddShadow(marker.Number.gameObject);
            RectTransform label = Child("Label", marker.Root, new Vector2(0f, -24f), new Vector2(240f, 32f));
            marker.Label = AddText(label, _art.Header, 26, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(marker.Label.gameObject);
            return marker;
        }

        /// <summary>
        /// Hides the panel (leaving a small "show" bar at the top), or shows it again, animated by
        /// <see cref="Render"/> from wherever the last change had got to. The markers stay.
        /// </summary>
        internal void SetHidden(bool hidden)
        {
            if (!IsAlive || _hidden == hidden) return;
            float now = Time.unscaledTime;
            _shownFrom = ShownAmount(now);
            _changedAt = now;
            _hidden = hidden;
        }

        private float ShownAmount(float now)
        {
            float seconds = _hidden ? HideSeconds : OpenSeconds;
            float progress = Mathf.Clamp01((now - _changedAt) / seconds);
            return Mathf.Lerp(_shownFrom, _hidden ? 0f : 1f, progress);
        }

        private void ApplyShown(float shown, float now)
        {
            bool showing = !_hidden;
            float fade = showing ? Mathf.Clamp01(shown * 2f) : shown;
            float scale = Mathf.LerpUnclamped(HiddenScale, 1f, showing ? EaseOutBack(shown) : shown);
            _group.localScale = new Vector3(scale, scale, 1f);
            _groupAlpha.alpha = fade;
            bool groupOn = showing || shown > 0f;
            if (_group.gameObject.activeSelf != groupOn) _group.gameObject.SetActive(groupOn);

            float peek = showing ? Mathf.Clamp01(1f - shown * 3f) : 1f - shown;
            bool peekOn = peek > 0f;
            if (_peek.activeSelf != peekOn) _peek.SetActive(peekOn);
            if (!peekOn) return;
            var bar = (RectTransform)_peek.transform;
            bar.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(PeekHiddenY, PeekY, EaseOutBack(peek)));
            bar.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(now * 3f));
            _peekGroup.alpha = Mathf.Clamp01(peek * 1.5f);
        }

        /// <summary>Shows how far the Skip hold has got (0 hides the bar).</summary>
        internal void ShowSkipProgress(float progress)
        {
            if (!IsAlive || _skipTrack == null) return;
            progress = Mathf.Clamp01(progress);
            if (_skipTrack.activeSelf != progress > 0f) _skipTrack.SetActive(progress > 0f);
            _skipFill.localScale = new Vector3(progress, 1f, 1f);
        }

        /// <summary>Draws one frame: the cards, the markers over the spots, and the ready count.</summary>
        internal void Render(List<CardInfo> infos, List<MarkerInfo> markers, string tag, bool everyoneReady)
        {
            if (!IsAlive) return;
            SetCards(infos);
            float now = Time.unscaledTime;
            ApplyShown(ShownAmount(now), now);
            _tag.text = tag;
            _tag.color = everyoneReady ? ReadyColour : TitleColour;

            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 3f));
            for (int i = 0; i < _cards.Count && i < infos.Count; i++) ShowCard(_cards[i], infos[i], now, pulse);
            ShowMarkers(markers, now);
        }

        private static void ShowCard(CardView card, CardInfo info, float now, float pulse)
        {
            bool known = info.State == CardState.Choosing || info.State == CardState.Ready || info.State == CardState.Waiting;
            bool ready = info.State == CardState.Ready || info.State == CardState.Waiting;
            bool choosing = card.IsLocal && info.State == CardState.Choosing;

            string spot = known ? Lang.F("SPOT {0}", "CHỖ {0}", info.Spot) : "";
            if (info.Chef > 0 && known) spot = Lang.F("CHEF {0}: SPOT {1}", "ĐẦU BẾP {0}: CHỖ {1}", info.Chef, info.Spot);
            ShowPortrait(card.Portrait, card.Hat, info.Pictured);
            card.Spot.text = spot;
            float deniedAge = now - info.DeniedAt;
            card.Spot.color = deniedAge >= 0f && deniedAge < DeniedSeconds ? DeniedColour
                : info.Pending ? WithAlpha(TitleColour, 0.6f) : TitleColour;
            card.SpotRect.localScale = Punch(now - info.PunchAt, 0.14f);
            if (card.Left != null)
            {
                card.Left.enabled = choosing;
                card.Right.enabled = choosing;
                if (choosing)
                {
                    Color tint = WithAlpha(Color.white, pulse);
                    card.Left.color = card.Left.sprite != null ? tint : WithAlpha(card.Tint, pulse);
                    card.Right.color = card.Right.sprite != null ? tint : WithAlpha(card.Tint, pulse);
                }
            }
            card.Other.text = known && info.Other != null ? info.Other : "";

            card.Back.color = ready
                ? (card.Back.sprite != null ? new Color(0.72f, 1f, 0.72f, 1f) : new Color(0.16f, 0.36f, 0.2f, 0.92f))
                : known ? (card.Back.sprite != null ? new Color(0.78f, 0.86f, 0.95f, 1f) : CardBackColour)
                : (card.Back.sprite != null ? new Color(0.62f, 0.64f, 0.7f, 1f) : new Color(0.2f, 0.22f, 0.26f, 0.92f));

            bool badge = info.State == CardState.Ready;
            if (card.Badge.activeSelf != badge) card.Badge.SetActive(badge);
            if (card.Hint.activeSelf == badge) card.Hint.SetActive(!badge);
            if (card.ConfirmIcon != null && card.ConfirmIcon.activeSelf != choosing) card.ConfirmIcon.SetActive(choosing);
            card.HintText.text = HintFor(card.IsLocal, info.State);
            card.HintText.color = info.State == CardState.Waiting ? ReadyColour : NeutralColour;
        }

        private static string HintFor(bool local, CardState state)
        {
            switch (state)
            {
                case CardState.Choosing: return local ? Lang.T("CONFIRM", "CHỐT") : Lang.T("CHOOSING...", "ĐANG CHỌN...");
                case CardState.Waiting: return Lang.T("WAITING FOR THE OTHERS...", "ĐANG CHỜ NGƯỜI KHÁC...");
                case CardState.Loading: return Lang.T("LOADING...", "ĐANG TẢI...");
                case CardState.NoMod: return Lang.T("NO MOD", "CHƯA CÀI MOD");
                default: return "";
            }
        }

        private void ShowMarkers(List<MarkerInfo> markers, float now)
        {
            while (_markers.Count < markers.Count) _markers.Add(BuildMarker(_markers.Count + 1));
            Camera camera = KitchenCamera();
            for (int i = 0; i < _markers.Count; i++)
            {
                MarkerView view = _markers[i];
                bool shown = i < markers.Count && camera != null;
                Vector3 screen = Vector3.zero;
                if (shown)
                {
                    screen = camera.WorldToScreenPoint(markers[i].World + Vector3.up * MarkerHeight);
                    shown = screen.z > 0f;
                }
                if (view.Root.gameObject.activeSelf != shown) view.Root.gameObject.SetActive(shown);
                if (!shown) continue;

                MarkerInfo info = markers[i];
                // An overlay canvas is laid out in screen pixels: place the marker by them.
                view.Root.position = new Vector3(screen.x, screen.y, 0f);
                view.Number.text = info.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                bool free = string.IsNullOrEmpty(info.Label);
                Color colour = free || info.Colour == null ? FreeColour : info.Colour.UIColour;
                colour.a = 1f;
                view.Badge.color = view.Badge.sprite != null ? colour : WithAlpha(colour, 0.9f);
                view.Label.text = free ? Lang.T("FREE", "TRỐNG") : info.Label;
                view.Label.color = free ? FreeColour : info.Ready ? ReadyColour : TitleColour;
                view.Group.alpha = free ? 0.7f : 1f;
                float grow = info.Active ? 1.12f + 0.1f * Mathf.Abs(Mathf.Sin(now * 4f)) : 1f;
                view.Root.localScale = new Vector3(grow, grow, 1f);
            }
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
            if (_panelSprite != null) Object.Destroy(_panelSprite);
            if (_cardSprite != null) Object.Destroy(_cardSprite);
            _panelSprite = null;
            _cardSprite = null;
            _cards.Clear();
            _markers.Clear();
        }

        // --- small helpers -------------------------------------------------------------------

        private static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        private static int NearestArrow(Color colour)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < GameArt.ArrowTints.Length; i++)
            {
                Color tint = GameArt.ArrowTints[i];
                float dr = tint.r - colour.r, dg = tint.g - colour.g, db = tint.b - colour.b;
                float distance = dr * dr + dg * dg + db * db;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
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
        /// <summary>A square frame in the player's colour for their chef's picture, hidden until there is one.</summary>
        private static RawImage AddPortrait(RectTransform parent, Vector2 position, float size, Color frame)
        {
            RectTransform box = Child("Portrait", parent, position, new Vector2(size, size));
            AddImage(box, null, frame);
            RectTransform inside = Child("Back", box, Vector2.zero, new Vector2(size - 6f, size - 6f));
            AddImage(inside, null, PortraitBackColour);
            RawImage image = Child("Chef", box, Vector2.zero, new Vector2(size - 6f, size - 6f)).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = ChefPortrait.TextureFor(image.gameObject);
            box.gameObject.SetActive(false);
            return image;
        }

        /// <summary>Draws the chef (it moves, and can change, as the screen runs); the chef hat when there is none.</summary>
        private static void ShowPortrait(RawImage portrait, GameObject hat, GameObject chef)
        {
            bool shown = ChefPortrait.Draw(chef, (RenderTexture)portrait.texture);
            GameObject box = portrait.transform.parent.gameObject;
            if (box.activeSelf != shown) box.SetActive(shown);
            if (hat != null && hat.activeSelf == shown) hat.SetActive(!shown);
        }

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
