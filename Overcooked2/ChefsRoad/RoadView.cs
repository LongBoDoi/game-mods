using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>One player's place on the prompt, as the view draws it.</summary>
    internal struct RoadMark
    {
        public string Name;
        public Color Colour;
        /// <summary>Index into the prompt's options.</summary>
        public int Cursor;
        public bool Confirmed;
    }

    /// <summary>
    /// The Road overlay, built like the skill-select screen (its own canvas over everything, the
    /// game's dialog panel, header plate and legend bar): a strip with the chapter, Reputation,
    /// relics and coins; a text block (story, results, farm); the prompt's options as cards in a
    /// scrolling grid, with each player's cursor as a frame and name tag in their colour (filled
    /// with a tick once they confirm); on the map, the whole chapter as a graph above the cards.
    /// Draws whatever RoadSync.Session.prompt holds; every string comes from RoadText.
    /// </summary>
    internal sealed class RoadView
    {
        private const float DialogWidth = 1760f;
        private const float DialogHeight = 1081f;
        private const float DialogY = -7.5f;
        // Where the game's dialog art draws its rims inside the image (see SkillSelectView).
        private const float TopInset = 0.079f;
        private const float BottomInset = 0.086f;
        private const float LegendY = 44f;
        private const float ContentWidth = 1560f;
        private const float ContentTop = 312f;
        private const float OptionsBottom = -405f;
        private const float StatusY = -426f;
        private const float StripY = 340f;
        private const float CardGap = 26f;
        // Room above the first row for the cursor name tags, which sit on a card's top edge.
        private const float TagRoom = 30f;
        private const float OpenSeconds = 0.3f;
        private const float CloseSeconds = 0.25f;
        private const float DimAlpha = 0.82f;

        private static readonly Color DimColour = new Color(0.06f, 0.09f, 0.1f, DimAlpha);
        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.65f);
        private static readonly Color CardBack = new Color(0.09f, 0.13f, 0.21f, 0.94f);
        private static readonly Color BodyColour = new Color(0.86f, 0.9f, 0.96f, 1f);
        // Text straight on the light-blue dialog (strip, body, status, map key and labels): near-white is unreadable there.
        private static readonly Color InkColour = new Color(0.1f, 0.18f, 0.3f, 1f);
        private static readonly Color CoinInk = new Color(0.62f, 0.36f, 0.02f, 1f);
        private static readonly Color FooterColour = new Color(1f, 0.86f, 0.38f, 1f);
        private static readonly Color DeniedColour = new Color(1f, 0.52f, 0.45f, 1f);
        private static readonly Color SelectedColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color HeartColour = new Color(1f, 0.36f, 0.42f, 1f);
        private static readonly Color EmptyPip = new Color(0.05f, 0.08f, 0.14f, 0.35f);
        private static readonly Color LinkColour = new Color(0.16f, 0.26f, 0.4f, 0.75f);
        private static readonly Color LinkWalked = new Color(0.1f, 0.18f, 0.3f, 1f);
        private static readonly Color LinkLit = new Color(1f, 0.58f, 0.08f, 1f);
        private static readonly Color Neutral = new Color(0.45f, 0.62f, 0.82f, 1f);

        /// <summary>Colour of each NodeType (Kitchen, Elite, Market, Event, Rest, Boss).</summary>
        private static readonly Color[] NodeColours =
        {
            new Color(0.36f, 0.66f, 0.95f, 1f), new Color(0.74f, 0.45f, 0.95f, 1f), new Color(0.35f, 0.82f, 0.45f, 1f),
            new Color(1f, 0.78f, 0.3f, 1f), new Color(0.42f, 0.85f, 0.85f, 1f), new Color(0.95f, 0.3f, 0.3f, 1f),
        };

        private sealed class OptionCard
        {
            public RectTransform Root;
            public Vector2 Size;
        }

        private sealed class Marker
        {
            public RectTransform Frame, Tag;
            public Image FrameImage, TagImage;
            public Text Name;
            public GameObject Tick;
            public Image[] TickParts;
        }

        private GameArt _art;
        private GameObject _root;
        private Image _dim;
        private RectTransform _dialog;
        private CanvasGroup _dialogGroup;
        private Text _title;
        private RectTransform _strip;
        private Text _body;
        private RectTransform _bodyRect;
        private RectTransform _graph;
        private RectTransform _viewport;
        private RectTransform _content;
        private Text _status;
        private GameObject _skipTrack;
        private RectTransform _skipFill;
        private readonly List<OptionCard> _cards = new List<OptionCard>();
        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Image> _nodeRings = new List<Image>();
        private readonly List<Image> _reachable = new List<Image>();
        private readonly Dictionary<int, Vector2> _nodeAt = new Dictionary<int, Vector2>();
        private string _cardSignature, _graphSignature, _stripSignature;
        private int _kind = -1;
        private float _viewHeight, _startY, _rowStep, _totalHeight, _scroll;
        private int _columns = 1;
        private float _openedAt;
        private bool _closing;
        private float _closedAt, _closeAlpha, _closeScale, _closeDim;

        internal bool IsAlive
        {
            get { return _root != null && !_closing; }
        }

        /// <summary>How many cards a row holds for this many options (the screen moves cursors by it).</summary>
        internal static int ColumnsFor(int kind, int count)
        {
            if (count <= 3) return Mathf.Max(1, count);
            return count <= 8 ? 4 : 5;
        }

        /// <param name="host">The host's legend also shows the hold-Skip override.</param>
        internal static RoadView Build(GameArt art, PlayerInputLookup.Player legendPad, bool host)
        {
            var view = new RoadView();
            view._art = art;
            view.BuildFrame(legendPad, host);
            view._openedAt = Time.unscaledTime;
            view.Animate();
            return view;
        }

        private void BuildFrame(PlayerInputLookup.Player pad, bool host)
        {
            _root = new GameObject("ChefSkills_Road", typeof(RectTransform));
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
            _dim = AddImage(Stretch(Child("Dim", _root.transform)), null, DimColour);

            _dialog = Child("Dialog", _root.transform, new Vector2(0f, DialogY), new Vector2(DialogWidth, DialogHeight));
            AddImage(_dialog, _art.Get(GameArt.DialogSprite), new Color(0.62f, 0.8f, 0.92f, 1f));
            _dialogGroup = _dialog.gameObject.AddComponent<CanvasGroup>();

            float top = DialogHeight / 2f - TopInset * DialogHeight;
            RectTransform plate = Child("Header", _dialog, new Vector2(0f, top), new Vector2(920f, 168f));
            AddImage(plate, _art.Get(GameArt.HeaderSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            _title = AddText(Child("Title", plate, new Vector2(0f, 11f), new Vector2(770f, 113f)), _art.Header, 64, TitleColour,
                TextAnchor.MiddleCenter, "", true);
            _title.resizeTextMinSize = 28;

            _strip = Child("Strip", _dialog, new Vector2(0f, StripY), new Vector2(ContentWidth, 48f));
            MakeRow(_strip, 10f);

            _bodyRect = Child("Body", _dialog, Vector2.zero, new Vector2(ContentWidth, 100f));
            _body = AddText(_bodyRect, _art.Body, 32, InkColour, TextAnchor.MiddleCenter, "", true);
            _body.resizeTextMinSize = 15;

            _graph = Child("Map", _dialog, Vector2.zero, new Vector2(ContentWidth, 360f));

            _viewport = Child("Options", _dialog, Vector2.zero, new Vector2(ContentWidth + 40f, 300f));
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Child("Content", _viewport, Vector2.zero, new Vector2(ContentWidth, 10f));

            _status = AddText(Child("Status", _dialog, new Vector2(0f, StatusY), new Vector2(ContentWidth, 38f)), _art.Header, 28,
                InkColour, TextAnchor.MiddleCenter, "", true);

            BuildLegend(pad, host);
        }

        private void BuildLegend(PlayerInputLookup.Player pad, bool host)
        {
            RectTransform bar = Child("Legend", _dialog, Vector2.zero, new Vector2(host ? 1600f : 1400f, 64f));
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, LegendY);
            AddImage(bar, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform items = Child("Items", bar, new Vector2(0f, 2f), new Vector2(host ? 1560f : 1360f, 56f));
            HorizontalLayoutGroup row = MakeRow(items, 8f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UIUp, pad, 42f, "UP", _art.Header);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UIDown, pad, 42f, "DOWN", _art.Header);
            AddLabel(row.transform, _art.Header, 28, TitleColour, RoadText.LegendMove());
            Spacer(row.transform, 24f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISelectNotStart, pad, 42f, "A", _art.Header);
            AddLabel(row.transform, _art.Header, 28, TitleColour, RoadText.LegendConfirm());
            Spacer(row.transform, 24f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UICancel, pad, 42f, "B", _art.Header);
            AddLabel(row.transform, _art.Header, 28, TitleColour, RoadText.LegendUndo());
            if (!host) return;
            Spacer(row.transform, 24f);
            // Skip on the keyboard is Esc (see RoadScreen.SkipProgress), as on the skill screen.
            if (SpecialInput.IsKeyboard(pad))
                GameArt.AddIcon(row.transform, GameArt.KeySprite("Escape"), 42f, GameArt.KeyLabel("Escape"), _art.Header);
            else
                GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISkip, pad, 42f, "SKIP", _art.Header);
            Text skip = AddLabel(row.transform, _art.Header, 28, TitleColour, RoadText.LegendForce());
            // Fills under the label while Skip is held (a child of the label, so the row's layout leaves it alone).
            RectTransform track = Child("SkipTrack", skip.transform);
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0f, 0.5f);
            track.sizeDelta = new Vector2(0f, 6f);
            track.anchoredPosition = new Vector2(0f, -2f);
            AddImage(track, null, new Color(0f, 0f, 0f, 0.35f));
            _skipFill = Stretch(Child("Fill", track));
            _skipFill.pivot = new Vector2(0f, 0.5f);
            AddImage(_skipFill, null, SelectedColour);
            _skipTrack = track.gameObject;
            ShowSkipProgress(0f);
        }

        /// <summary>Host: how far (0..1) the hold-Skip override is.</summary>
        internal void ShowSkipProgress(float progress)
        {
            if (!IsAlive || _skipTrack == null) return;
            progress = Mathf.Clamp01(progress);
            if (_skipTrack.activeSelf != progress > 0f) _skipTrack.SetActive(progress > 0f);
            _skipFill.localScale = new Vector3(progress, 1f, 1f);
        }

        // ---- rendering --------------------------------------------------------------------------

        /// <summary>Before the host's prompt arrives: the title and one line, nothing else.</summary>
        internal void ShowWaiting(string text)
        {
            if (!IsAlive) return;
            SetText(_title, Lang.T("CHEF'S ROAD", "CON ĐƯỜNG ĐẦU BẾP"));
            Show(_strip, false);
            Show(_graph, false);
            Show(_viewport, false);
            Show(_bodyRect, true);
            Place(_bodyRect, 0f, 300f);
            SetText(_body, text);
            SetText(_status, "");
            _kind = -1;
            _cardSignature = _graphSignature = _stripSignature = null;
            Animate();
        }

        /// <param name="focus">The option whose card must be scrolled into view (a local player's cursor).</param>
        internal void Render(RoadSession session, RoadSave save, IList<RoadMark> marks, int focus, string status)
        {
            if (!IsAlive || session == null || save == null) return;
            RoadPrompt prompt = session.prompt;
            int kind = prompt.kind;
            if (kind != _kind)
            {
                _kind = kind;
                _cardSignature = _graphSignature = null;
                _scroll = 0f;
            }
            SetText(_title, RoadText.Title(session, save));
            RenderStrip(session, save);
            Layout((PromptKind)kind, prompt.options.Count, session, save);
            RenderCards(session, save);
            RenderMarks(prompt, marks);
            Scroll(focus);
            SetText(_status, status ?? "");
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            foreach (Image ring in _reachable)
                if (ring != null) ring.color = WithAlpha(LinkLit, pulse);
            Animate();
        }

        /// <summary>Places the body, the map and the options for this kind of prompt.</summary>
        private void Layout(PromptKind kind, int count, RoadSession session, RoadSave save)
        {
            float optionsTop;
            bool map = kind == PromptKind.Map;
            Show(_graph, map);
            if (map)
            {
                Show(_bodyRect, false);
                Place(_graph, ContentTop, 380f);
                RenderGraph(session, save);
                optionsTop = -82f;
            }
            else
            {
                bool story = kind == PromptKind.Card || kind == PromptKind.Event || kind == PromptKind.Results || kind == PromptKind.Redirect;
                float height = story ? 330f : 110f;
                Show(_bodyRect, true);
                Place(_bodyRect, ContentTop, height);
                _body.alignment = story ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
                SetText(_body, RoadText.Body(session, save));
                optionsTop = ContentTop - height - 16f;
            }
            Show(_viewport, count > 0);
            _viewHeight = optionsTop - OptionsBottom;
            Place(_viewport, optionsTop, _viewHeight);
        }

        private void RenderStrip(RoadSession session, RoadSave save)
        {
            bool road = session.mode == (int)RoadModeKind.Road;
            var signature = new StringBuilder();
            signature.Append(RoadSync.Rev).Append('|').Append(Lang.Code).Append('|').Append(session.mode).Append('|').Append(session.level.heat);
            string value = signature.ToString();
            Show(_strip, true);
            if (value == _stripSignature) return;
            _stripSignature = value;
            Clear(_strip);
            if (!road)
            {
                AddLabel(_strip, _art.Header, 30, InkColour, RoadText.HudHeat(session.level.heat));
                string twists = RoadText.TwistSummary(session.level.twists);
                if (twists.Length > 0)
                {
                    Spacer(_strip, 30f);
                    AddLabel(_strip, _art.Body, 26, InkColour, twists);
                }
                return;
            }
            AddLabel(_strip, _art.Header, 30, InkColour, RoadText.Chapter(save));
            Spacer(_strip, 40f);
            int cap = RoadText.RepCap(save);
            AddLabel(_strip, _art.Header, 26, InkColour, Lang.T("REPUTATION", "DANH TIẾNG"));
            for (int i = 0; i < cap; i++) AddPip(_strip, 26f, i < save.run.reputation ? HeartColour : EmptyPip);
            if (save.run.relics.Count > 0)
            {
                Spacer(_strip, 40f);
                AddLabel(_strip, _art.Header, 26, InkColour, Lang.T("RELICS", "BẢO VẬT"));
                foreach (int relic in save.run.relics) AddSpecial(_strip, relic, 40f, _art.Header);
            }
            Spacer(_strip, 40f);
            AddLabel(_strip, _art.Header, 30, CoinInk, RoadText.Coins(save.profile.coins).ToUpperInvariant());
        }

        private void RenderCards(RoadSession session, RoadSave save)
        {
            RoadPrompt prompt = session.prompt;
            var signature = new StringBuilder();
            signature.Append(prompt.seq).Append('|').Append(prompt.kind).Append('|').Append(prompt.voter).Append('|')
                .Append(RoadSync.Rev).Append('|').Append(Lang.Code).Append('|');
            foreach (int option in prompt.options) signature.Append(option).Append(',');
            signature.Append('|');
            foreach (int arg in prompt.args) signature.Append(arg).Append(',');
            string value = signature.ToString();
            if (value == _cardSignature) return;
            _cardSignature = value;

            foreach (OptionCard card in _cards)
                if (card.Root != null) Object.Destroy(card.Root.gameObject);
            _cards.Clear();
            int count = prompt.options.Count;
            if (count == 0) return;

            var kind = (PromptKind)prompt.kind;
            _columns = ColumnsFor(prompt.kind, count);
            int rows = (count + _columns - 1) / _columns;
            float width = Mathf.Min(count <= 3 ? 480f : 400f, (ContentWidth - (_columns - 1) * CardGap) / _columns);
            float maxHeight = kind == PromptKind.Card || kind == PromptKind.Results ? 110f : kind == PromptKind.Map ? 250f : 300f;
            float fit = (_viewHeight - TagRoom - 8f - (rows - 1) * CardGap) / rows;
            // A shop card needs about 150 to show its description under the title and price; the grid scrolls.
            float height = Mathf.Clamp(fit, kind == PromptKind.Pantry ? 150f : 120f, maxHeight);
            _rowStep = height + CardGap;
            _totalHeight = rows * height + (rows - 1) * CardGap;
            // Centred when everything fits; otherwise from the top, scrolling to follow the cursor.
            _startY = _totalHeight + TagRoom <= _viewHeight ? _totalHeight / 2f - height / 2f - TagRoom / 2f
                : _viewHeight / 2f - TagRoom - height / 2f;

            for (int i = 0; i < count; i++)
            {
                int row = i / _columns, column = i % _columns;
                int inRow = Mathf.Min(_columns, count - row * _columns);
                float x = (column - (inRow - 1) / 2f) * (width + CardGap);
                float y = _startY - row * _rowStep;
                _cards.Add(BuildCard(session, save, prompt.options[i], new Vector2(x, y), new Vector2(width, height)));
            }
            // Cursor frames stay above the cards.
            foreach (Marker marker in _markers)
            {
                marker.Frame.SetAsLastSibling();
                marker.Tag.SetAsLastSibling();
            }
        }

        private OptionCard BuildCard(RoadSession session, RoadSave save, int option, Vector2 position, Vector2 size)
        {
            RoadOptionText text = RoadText.Option(session, save, option);
            var card = new OptionCard { Size = size };
            card.Root = Child("Card", _content, position, size);
            Image panel = AddImage(card.Root, SpecialFx.RoundBox, CardBack);
            panel.type = Image.Type.Sliced;
            panel.color = text.Dim ? WithAlpha(CardBack, 0.55f) : CardBack;
            Color accent = AccentOf(session, save, option);
            Image band = AddImage(Child("Accent", card.Root, new Vector2(0f, size.y / 2f - 7f), new Vector2(size.x - 24f, 8f)), SpecialFx.RoundBox, accent);
            band.type = Image.Type.Sliced;
            band.color = text.Dim ? WithAlpha(accent, 0.4f) : accent;
            if (text.Selected)
            {
                Image frame = AddImage(Child("Selected", card.Root, Vector2.zero, size + new Vector2(6f, 6f)), SpecialFx.RoundFrame, SelectedColour);
                frame.type = Image.Type.Sliced;
                frame.color = SelectedColour;
            }

            const float pad = 16f;
            float inner = size.x - 2f * pad;
            float titleHeight = 42f;
            float titleLeft = 0f;
            float iconSize = Mathf.Min(64f, size.y * 0.38f);
            if (ShowsSpecial(session.prompt.kind, option))
            {
                RectTransform holder = Child("Icon", card.Root, new Vector2(-size.x / 2f + pad + iconSize / 2f + 4f, size.y / 2f - 18f - iconSize / 2f),
                    new Vector2(iconSize, iconSize));
                var icon = new SlotIcon(holder, SlotFor(option), iconSize * 0.86f, _art.Header);
                icon.Show((Special)option, true);
                titleLeft = iconSize + 12f;
                titleHeight = Mathf.Max(titleHeight, iconSize);
            }
            float titleY = size.y / 2f - 16f - titleHeight / 2f;
            Text title = AddText(Child("Title", card.Root, new Vector2(titleLeft / 2f, titleY), new Vector2(inner - titleLeft, titleHeight)),
                _art.Header, 30, text.Dim ? WithAlpha(TitleColour, 0.55f) : TitleColour,
                titleLeft > 0f ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, text.Title, true);
            AddShadow(title.gameObject);

            bool footer = !string.IsNullOrEmpty(text.Footer);
            float footerHeight = footer ? 30f : 0f;
            float bodyTop = titleY - titleHeight / 2f - 4f;
            float bodyBottom = -size.y / 2f + 12f + footerHeight;
            if (!string.IsNullOrEmpty(text.Body) && bodyTop - bodyBottom > 18f)
            {
                Text body = AddText(Child("Text", card.Root, new Vector2(0f, (bodyTop + bodyBottom) / 2f), new Vector2(inner, bodyTop - bodyBottom)),
                    _art.Body, 24, text.Dim ? WithAlpha(BodyColour, 0.5f) : BodyColour, TextAnchor.MiddleCenter, text.Body, true);
                body.resizeTextMinSize = 12;
            }
            if (footer)
            {
                Color colour = text.Selected ? SelectedColour : text.Dim ? DeniedColour : FooterColour;
                AddText(Child("Footer", card.Root, new Vector2(0f, -size.y / 2f + 10f + footerHeight / 2f), new Vector2(inner, footerHeight)),
                    _art.Header, 24, colour, TextAnchor.MiddleCenter, text.Footer, true);
            }
            return card;
        }

        private static bool ShowsSpecial(int kind, int option)
        {
            if (kind != (int)PromptKind.RelicPick && kind != (int)PromptKind.RelicReplace && kind != (int)PromptKind.SkillPick) return false;
            return option > 0 && SpecialCatalog.Info((Special)option) != null;
        }

        private static SpecialSlot SlotFor(int special)
        {
            SpecialInfo info = SpecialCatalog.Info((Special)special);
            if (info == null || info.Kind == SpecialKind.Passive) return SpecialSlot.Passive1;
            return info.Kind == SpecialKind.Active ? SpecialSlot.Active : SpecialSlot.Quirk;
        }

        /// <summary>The colour band of an option: its node type, its kind of purchase, its kind of special.</summary>
        private static Color AccentOf(RoadSession session, RoadSave save, int option)
        {
            switch ((PromptKind)session.prompt.kind)
            {
                case PromptKind.Map:
                    if (option == RoadIds.VisitFarm) return NodeColours[(int)NodeType.Market];
                    RoadNode node = RoadText.FindNode(save, option);
                    return node != null ? NodeColour(node.type) : Neutral;
                case PromptKind.RelicPick:
                case PromptKind.RelicReplace:
                case PromptKind.SkillPick:
                    return ShowsSpecial(session.prompt.kind, option) ? SlotIcon.ColourOf(SlotFor(option)) : Neutral;
                case PromptKind.Rest:
                    return option == RoadIds.RestHeal ? HeartColour : NodeColours[(int)NodeType.Market];
                case PromptKind.Pantry:
                case PromptKind.PreLevel:
                    int category = RoadIds.Category(option);
                    if (option == RoadIds.Leave) return NodeColours[(int)NodeType.Rest];
                    if (category == RoadIds.BuySeed || category == RoadIds.Plant) return NodeColours[(int)NodeType.Market];
                    if (category == RoadIds.BuyUpgrade) return NodeColours[(int)NodeType.Kitchen];
                    if (category == RoadIds.BuyBook) return NodeColours[(int)NodeType.Elite];
                    if (category == RoadIds.Sell || category == RoadIds.Bring) return FooterColour;
                    return NodeColours[(int)NodeType.Event];
                default:
                    return Neutral;
            }
        }

        private static Color NodeColour(int type)
        {
            return type >= 0 && type < NodeColours.Length ? NodeColours[type] : Neutral;
        }

        private void RenderMarks(RoadPrompt prompt, IList<RoadMark> marks)
        {
            int count = marks != null ? marks.Count : 0;
            while (_markers.Count < count) _markers.Add(BuildMarker());
            var stacked = new Dictionary<int, int>();
            // How many tags each card carries, so they share its width instead of spilling onto the next card.
            var perCard = new Dictionary<int, int>();
            for (int j = 0; j < count; j++)
            {
                int n;
                perCard.TryGetValue(marks[j].Cursor, out n);
                perCard[marks[j].Cursor] = n + 1;
            }
            for (int i = 0; i < _markers.Count; i++)
            {
                Marker marker = _markers[i];
                bool shown = i < count && marks[i].Cursor >= 0 && marks[i].Cursor < _cards.Count;
                Show(marker.Frame, shown);
                Show(marker.Tag, shown);
                if (!shown) continue;
                RoadMark mark = marks[i];
                OptionCard card = _cards[mark.Cursor];
                int stack;
                stacked.TryGetValue(mark.Cursor, out stack);
                stacked[mark.Cursor] = stack + 1;
                Vector2 at = card.Root.anchoredPosition;
                float grow = 12f + stack * 12f;
                marker.Frame.anchoredPosition = at;
                marker.Frame.sizeDelta = card.Size + new Vector2(grow, grow);
                marker.FrameImage.color = mark.Colour;
                int onCard = perCard[mark.Cursor];
                float tagWidth = Mathf.Min(170f, (card.Size.x - 20f - 8f * (onCard - 1)) / onCard);
                marker.Tag.sizeDelta = new Vector2(tagWidth, 34f);
                marker.Tag.anchoredPosition = at + new Vector2(-card.Size.x / 2f + tagWidth / 2f + 10f + stack * (tagWidth + 8f), card.Size.y / 2f + grow / 2f);
                marker.TagImage.color = mark.Confirmed ? mark.Colour : new Color(0.05f, 0.07f, 0.12f, 0.95f);
                marker.Name.color = mark.Confirmed ? new Color(0.06f, 0.08f, 0.12f, 1f) : mark.Colour;
                SetText(marker.Name, mark.Name);
                // A narrow tag drops the tick (its filled colour still says "confirmed") to keep the name readable.
                bool tick = mark.Confirmed && tagWidth >= 90f;
                ((RectTransform)marker.Name.transform).sizeDelta = new Vector2(tagWidth - (tick ? 40f : 8f), 30f);
                ((RectTransform)marker.Name.transform).anchoredPosition = new Vector2(tick ? -12f : 0f, 1f);
                if (marker.Tick.activeSelf != tick) marker.Tick.SetActive(tick);
                ((RectTransform)marker.Tick.transform).anchoredPosition = new Vector2(tagWidth / 2f - 18f, 0f);
            }
            // Name tags above every frame: a second player's wider frame would otherwise cover the first one's tag.
            for (int i = 0; i < _markers.Count && i < count; i++)
                if (_markers[i].Tag.gameObject.activeSelf) _markers[i].Tag.SetAsLastSibling();

            // On the map, the node under each cursor gets a ring in that player's colour too.
            while (_nodeRings.Count < count)
            {
                Image ring = AddImage(Child("Cursor", _graph, Vector2.zero, new Vector2(96f, 96f)), SpecialFx.Ring, Color.white);
                ring.color = Color.white;
                // Under the nodes and their labels, so the ring frames a node without hiding its "1-2".
                ring.transform.SetAsFirstSibling();
                _nodeRings.Add(ring);
            }
            var ringStack = new Dictionary<int, int>();
            for (int i = 0; i < _nodeRings.Count; i++)
            {
                Image ring = _nodeRings[i];
                int node = i < count && prompt.kind == (int)PromptKind.Map && marks[i].Cursor >= 0 && marks[i].Cursor < prompt.options.Count
                    ? prompt.options[marks[i].Cursor] : -1;
                Vector2 at;
                bool shown = node >= 0 && _nodeAt.TryGetValue(node, out at);
                if (ring.gameObject.activeSelf != shown) ring.gameObject.SetActive(shown);
                if (!shown) continue;
                int stack;
                ringStack.TryGetValue(node, out stack);
                ringStack[node] = stack + 1;
                ring.rectTransform.anchoredPosition = _nodeAt[node];
                float size = 98f + stack * 14f;
                ring.rectTransform.sizeDelta = new Vector2(size, size);
                ring.color = marks[i].Colour;
                ring.transform.SetAsLastSibling();
            }
        }

        private Marker BuildMarker()
        {
            var marker = new Marker();
            marker.Frame = Child("Cursor", _content, Vector2.zero, new Vector2(100f, 100f));
            marker.FrameImage = AddImage(marker.Frame, SpecialFx.RoundFrame, Color.white);
            marker.FrameImage.type = Image.Type.Sliced;
            marker.Tag = Child("Tag", _content, Vector2.zero, new Vector2(150f, 34f));
            marker.TagImage = AddImage(marker.Tag, SpecialFx.RoundBox, Color.white);
            marker.TagImage.type = Image.Type.Sliced;
            marker.Name = AddText(Child("Name", marker.Tag, Vector2.zero, new Vector2(134f, 30f)), _art.Header, 22, Color.white,
                TextAnchor.MiddleCenter, "", true);
            RectTransform tick = Child("Tick", marker.Tag, Vector2.zero, new Vector2(24f, 24f));
            Color dark = new Color(0.06f, 0.08f, 0.12f, 1f);
            marker.TickParts = new[]
            {
                AddLine(tick, new Vector2(-9f, 1f), new Vector2(-3f, -6f), 5f, dark),
                AddLine(tick, new Vector2(-3f, -6f), new Vector2(10f, 8f), 5f, dark),
            };
            marker.Tick = tick.gameObject;
            marker.Tick.SetActive(false);
            return marker;
        }

        /// <summary>Keeps the focused card's row inside the options area (smoothly).</summary>
        private void Scroll(int focus)
        {
            float max = Mathf.Max(0f, _totalHeight + TagRoom + 8f - _viewHeight);
            float target = _scroll;
            if (max <= 0f) target = 0f;
            else if (focus >= 0 && focus < _cards.Count)
            {
                int row = focus / Mathf.Max(1, _columns);
                float half = _cards[focus].Size.y / 2f;
                float cardTop = _startY - row * _rowStep + half;
                float cardBottom = cardTop - 2f * half;
                if (cardTop + target > _viewHeight / 2f - TagRoom) target = _viewHeight / 2f - TagRoom - cardTop;
                if (cardBottom + target < -_viewHeight / 2f + 8f) target = -_viewHeight / 2f + 8f - cardBottom;
            }
            target = Mathf.Clamp(target, 0f, max);
            _scroll = Mathf.Lerp(_scroll, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(_scroll - target) < 0.5f) _scroll = target;
            _content.anchoredPosition = new Vector2(0f, _scroll);
        }

        // ---- the map ----------------------------------------------------------------------------

        private void RenderGraph(RoadSession session, RoadSave save)
        {
            RoadPrompt prompt = session.prompt;
            var signature = new StringBuilder();
            signature.Append(prompt.seq).Append('|').Append(RoadSync.Rev).Append('|').Append(Lang.Code);
            string value = signature.ToString();
            if (value == _graphSignature) return;
            _graphSignature = value;

            foreach (Transform child in ChildrenOf(_graph))
            {
                bool ring = false;
                foreach (Image cursor in _nodeRings)
                    if (cursor != null && cursor.transform == child) ring = true;
                if (!ring) Object.Destroy(child.gameObject);
            }
            _reachable.Clear();
            _nodeAt.Clear();

            const float height = 380f;
            // Node type key along the top of the map.
            RectTransform key = Child("Key", _graph, new Vector2(0f, height / 2f - 18f), new Vector2(ContentWidth, 34f));
            MakeRow(key, 8f);
            for (int t = 0; t < NodeColours.Length; t++)
            {
                AddPip(key, 22f, NodeColours[t]);
                AddLabel(key, _art.Header, 22, InkColour, RoadText.NodeName((NodeType)t));
                if (t < NodeColours.Length - 1) Spacer(key, 18f);
            }

            List<RoadNode> nodes = save.run.nodes;
            if (nodes.Count == 0) return;
            int maxColumn = 0;
            var perColumn = new Dictionary<int, List<RoadNode>>();
            foreach (RoadNode node in nodes)
            {
                maxColumn = Mathf.Max(maxColumn, node.column);
                List<RoadNode> column;
                if (!perColumn.TryGetValue(node.column, out column))
                {
                    column = new List<RoadNode>();
                    perColumn[node.column] = column;
                }
                column.Add(node);
            }
            float areaTop = height / 2f - 50f, areaBottom = -height / 2f + 30f;
            float margin = 90f;
            float step = maxColumn > 0 ? (ContentWidth - 2f * margin) / maxColumn : 0f;
            foreach (KeyValuePair<int, List<RoadNode>> pair in perColumn)
            {
                pair.Value.Sort(delegate(RoadNode a, RoadNode b) { return a.row.CompareTo(b.row); });
                int n = pair.Value.Count;
                float gap = Mathf.Min(115f, (areaTop - areaBottom) / Mathf.Max(1, n));
                float x = maxColumn > 0 ? -ContentWidth / 2f + margin + pair.Key * step : 0f;
                for (int i = 0; i < n; i++)
                    _nodeAt[pair.Value[i].id] = new Vector2(x, (areaTop + areaBottom) / 2f + ((n - 1) / 2f - i) * gap);
            }

            int position = save.run.position;
            var links = Child("Links", _graph, Vector2.zero, new Vector2(ContentWidth, height));
            foreach (RoadNode node in nodes)
            {
                Vector2 from;
                if (!_nodeAt.TryGetValue(node.id, out from)) continue;
                foreach (int next in node.next)
                {
                    Vector2 to;
                    if (!_nodeAt.TryGetValue(next, out to)) continue;
                    bool lit = node.id == position && prompt.options.Contains(next);
                    RoadNode target = RoadText.FindNode(save, next);
                    bool walked = node.done && target != null && target.done;
                    AddLine(links, from, to, lit ? 7f : 5f, lit ? LinkLit : walked ? LinkWalked : LinkColour);
                }
            }
            foreach (RoadNode node in nodes)
            {
                Vector2 at;
                if (_nodeAt.TryGetValue(node.id, out at)) BuildNode(save, node, at, node.id == position, prompt.options.Contains(node.id));
            }
            foreach (Image cursor in _nodeRings)
                if (cursor != null) cursor.transform.SetAsLastSibling();
        }

        private void BuildNode(RoadSave save, RoadNode node, Vector2 at, bool current, bool reachable)
        {
            const float size = 70f;
            RectTransform root = Child("Node", _graph, at, new Vector2(size, size));
            Color colour = NodeColour(node.type);
            if (node.done && !current) colour = Color.Lerp(colour, new Color(0.4f, 0.44f, 0.5f, 1f), 0.6f);
            float bigger = node.type == (int)NodeType.Boss ? 1.25f : 1f;
            root.localScale = new Vector3(bigger, bigger, 1f);
            Image disc = AddImage(Child("Disc", root, Vector2.zero, new Vector2(size, size)), SpecialFx.Disc, colour);
            disc.color = colour;
            if (current || reachable)
            {
                Image ring = AddImage(Child("Ring", root, Vector2.zero, new Vector2(size + 14f, size + 14f)), SpecialFx.Ring, Color.white);
                ring.color = current ? TitleColour : LinkLit;
                if (reachable) _reachable.Add(ring);
            }
            string glyph = RoadText.Playable(node) ? RoadText.N(node.heat) : FirstLetter(RoadText.NodeName((NodeType)node.type));
            Text text = AddText(Child("Glyph", root, new Vector2(0f, 1f), new Vector2(size, size)), _art.Header, 32, Color.white,
                TextAnchor.MiddleCenter, glyph, false);
            AddShadow(text.gameObject);
            List<int> twists = RoadText.PlayedTwists(save, node);
            if (RoadText.Playable(node) && twists.Count > 0)
            {
                RectTransform badge = Child("Twists", root, new Vector2(size / 2f - 4f, size / 2f - 4f), new Vector2(26f, 26f));
                Image back = AddImage(badge, SpecialFx.Disc, Color.white);
                back.color = new Color(0.08f, 0.1f, 0.16f, 1f);
                AddText(Child("Count", badge, Vector2.zero, new Vector2(26f, 26f)), _art.Header, 18, LinkLit, TextAnchor.MiddleCenter,
                    RoadText.N(twists.Count), false);
            }
            if (node.done)
            {
                RectTransform tick = Child("Done", root, new Vector2(-size / 2f + 6f, size / 2f - 6f), new Vector2(26f, 26f));
                Image back = AddImage(tick, SpecialFx.Disc, Color.white);
                back.color = SelectedColour;
                Color dark = new Color(0.06f, 0.08f, 0.12f, 1f);
                AddLine(tick, new Vector2(-7f, 1f), new Vector2(-2f, -5f), 4f, dark);
                AddLine(tick, new Vector2(-2f, -5f), new Vector2(8f, 6f), 4f, dark);
            }
            string label = RoadText.NodeLabel(node);
            if (current) label = label.Length > 0 ? label + "  " + RoadText.MapHere() : RoadText.MapHere();
            if (label.Length > 0)
            {
                AddText(Child("Label", root, new Vector2(0f, -size / 2f - 15f), new Vector2(200f, 26f)), _art.Header, 20,
                    current ? CoinInk : InkColour, TextAnchor.MiddleCenter, label, true);
            }
        }

        private static string FirstLetter(string name)
        {
            return string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        }

        // ---- open / close -------------------------------------------------------------------------

        /// <summary>Pops the dialog in (grow with a little overshoot, fade in) over its first moments.</summary>
        private void Animate()
        {
            if (_dialog == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _openedAt) / OpenSeconds);
            float scale = Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(t));
            _dialog.localScale = new Vector3(scale, scale, 1f);
            float fade = Mathf.Clamp01(t * 2f);
            if (_dialogGroup != null) _dialogGroup.alpha = fade;
            _dim.color = WithAlpha(DimColour, DimAlpha * fade);
        }

        /// <summary>Fades the overlay out (after <paramref name="delay"/> seconds still shown), then destroys it.</summary>
        internal void Close(float delay = 0f)
        {
            if (_root == null || _closing) return;
            if (!_root.activeInHierarchy)
            {
                Destroy();
                return;
            }
            _closing = true;
            _closedAt = Time.unscaledTime + Mathf.Max(0f, delay);
            _closeAlpha = _dialogGroup != null ? _dialogGroup.alpha : 1f;
            _closeScale = _dialog != null ? _dialog.localScale.x : 1f;
            _closeDim = _dim != null ? _dim.color.a : 0f;
            _root.AddComponent<CloseFade>().View = this;
        }

        private bool StepClose()
        {
            if (Time.unscaledTime < _closedAt) return false;
            float progress = Mathf.Clamp01((Time.unscaledTime - _closedAt) / CloseSeconds);
            float left = 1f - progress * progress;
            if (_dialog != null)
            {
                float scale = Mathf.Lerp(0.9f * _closeScale, _closeScale, left);
                _dialog.localScale = new Vector3(scale, scale, 1f);
            }
            if (_dialogGroup != null) _dialogGroup.alpha = _closeAlpha * left;
            if (_dim != null) _dim.color = WithAlpha(DimColour, _closeDim * left);
            return progress >= 1f;
        }

        private sealed class CloseFade : MonoBehaviour
        {
            internal RoadView View;

            private void Update()
            {
                bool done;
                try
                {
                    done = View == null || View.StepClose();
                }
                catch (Exception error)
                {
                    Plugin.Log.LogDebug("Con đường đầu bếp: màn hình không mờ dần được: " + error.Message);
                    done = true;
                }
                if (!done) return;
                if (View != null) View.Destroy();
                else Object.Destroy(gameObject);
                View = null;
            }
        }

        internal void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _cards.Clear();
            _markers.Clear();
            _nodeRings.Clear();
            _reachable.Clear();
        }

        // ---- small helpers (copies of SkillSelectView's private ones) ------------------------------

        private static void Show(RectTransform rect, bool shown)
        {
            if (rect != null && rect.gameObject.activeSelf != shown) rect.gameObject.SetActive(shown);
        }

        /// <summary>Sizes a full-width block and puts its top edge at <paramref name="top"/>.</summary>
        private static void Place(RectTransform rect, float top, float height)
        {
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            rect.anchoredPosition = new Vector2(0f, top - height / 2f);
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static List<Transform> ChildrenOf(Transform parent)
        {
            var children = new List<Transform>();
            for (int i = 0; i < parent.childCount; i++) children.Add(parent.GetChild(i));
            return children;
        }

        private static void Clear(Transform parent)
        {
            foreach (Transform child in ChildrenOf(parent))
            {
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
        }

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

        /// <summary>A straight bar from <paramref name="from"/> to <paramref name="to"/> (map links, ticks).</summary>
        private static Image AddLine(Transform parent, Vector2 from, Vector2 to, float width, Color colour)
        {
            Vector2 delta = to - from;
            RectTransform rect = Child("Line", parent, (from + to) / 2f, new Vector2(delta.magnitude, width));
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            return AddImage(rect, null, colour);
        }

        private static Text AddText(RectTransform rect, Font font, int size, Color colour, TextAnchor alignment, string value, bool shrinkToFit)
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

        /// <summary>A round pip in a layout row (Reputation, the map key).</summary>
        internal static void AddPip(Transform row, float size, Color colour)
        {
            RectTransform rect = Child("Pip", row);
            LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = size;
            layout.preferredHeight = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = SpecialFx.Disc;
            image.color = colour;
        }

        /// <summary>A special's icon in a layout row, drawn as a passive (relics are team-wide passives).</summary>
        internal static void AddSpecial(Transform row, int special, float size, Font font)
        {
            RectTransform holder = Child("Relic", row);
            LayoutElement layout = holder.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = size;
            layout.preferredHeight = size;
            var icon = new SlotIcon(holder, SlotFor(special), size * 0.8f, font);
            icon.Show((Special)special, true);
        }
    }
}
