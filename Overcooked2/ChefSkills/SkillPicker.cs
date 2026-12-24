using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The special picker: CHOOSE SKILLS on a card (or a click on one of the card's special icons)
    /// opens it. Along the top are the three groups of picks as tabs, ACTIVES (two slots, each
    /// marked with the key that fires it in the kitchen), PASSIVES (three, with the level budget as
    /// gem sockets) and QUIRK (one), each slot drawn in its own style (see <see cref="SlotIcon"/>),
    /// with the tab keys drawn at the strip's ends and a glowing line under the group in focus;
    /// under them, every choice for that group is a tile (icon and name) in a grid, grouped by
    /// category under headers; a strip at the bottom tells what the highlighted one does and
    /// whether it can be picked (one per kitchen and taken, too heavy, the group full, or clashing
    /// with another pick), and under it the keys.
    ///
    /// It opens straight into the grid of the group in focus. The directions move the highlight
    /// in the grid (they stop at its edges: nothing wraps round); the tab keys (Q / E on the
    /// keyboard, U / O for the right-hand player of a shared one, LB / RB on a controller, or a
    /// shared controller half's trigger and shoulder) switch to the previous / next group from
    /// anywhere; BACK closes. A group is picked as a whole, not slot by slot: SELECT on a tile adds
    /// it to the group's first free slot (it flies up into it), and SELECT on one already picked
    /// takes it out (the rest move up), so both actives or all three passives are chosen without
    /// leaving the grid. The quirk is a single choice: SELECT swaps it. The mouse can point, click
    /// a group, a tab key or a tile, and scroll; a right click closes.
    ///
    /// One per local player. With one player on this machine it opens as a dialog over the dimmed
    /// screen; with several, each player's picker stays in their own lane of the screen, over their
    /// own card, so the others can keep choosing while it is open. Built on the skill screen's
    /// canvas with the game's dialog art, like the rest of the screen.
    ///
    /// Each group's tiles are built once per picker: the group in focus as it opens, the others a
    /// few tiles a frame after that, and a switch only shows one grid and hides another. A tile is
    /// only redrawn when what it shows changes.
    /// </summary>
    internal sealed class SkillPicker
    {
        // Layout (1920x1080 reference units).
        private const float MaxWidth = 1240f;
        private const float ScreenWidth = 1840f;
        private const float PanelGap = 20f;
        private const float PanelHeight = 940f;
        private const float PanelY = 10f;
        private const float Pad = 46f;
        // Left and right, the taped panel's paper rim is wider than Pad: content kept only Pad in
        // ran onto the rim (the QUIRK group at the right end, most visibly).
        private const float SidePad = 64f;
        private const float HeaderHeight = 70f;
        private const float FooterHeight = 170f;
        // The key legend, inside the panel under the details strip.
        private const float LegendHeight = 44f;
        private const float TileWidth = 96f;
        private const float TileHeight = 118f;
        private const float TileGap = 10f;
        private const float DiscSize = 66f;
        // A tile's name: as big as fits its box, from NameMax down to NameMin.
        private const int NameMax = 15, NameMin = 10;
        private const float NameHeight = 36f;
        // A category's header: its title and the line under it (SectionTitle tall), then room for
        // the badge on a tile's top edge and the highlighted tile's grow to clear that line.
        private const float SectionTitle = 30f;
        private const float SectionHeader = 46f;
        private const float SectionGap = 14f;
        // The groups along the top (actives, passives, quirk), each a panel with a header and its
        // slots side by side in it.
        private const float StripHeight = 152f;
        private const float StripGap = 12f;
        private const float GroupGap = 14f;
        private const float GroupHeader = 30f;
        private const float GroupPad = 6f;
        private const float StripBoxGap = 6f;
        // The active's icon across; the others are smaller (see SlotIcon).
        private const float StripIcon = 54f;
        // The passive budget's gem sockets in the PASSIVES header.
        private const float MeterGem = 17f;
        // The tab keys at the strip's ends: the room kept for each, and how big it is.
        private const float BumperRoom = 52f;
        private const float BumperSize = 36f;
        // Tiles built a frame for the groups not shown yet.
        private const int TilesPerFrame = 10;
        // A pick's flight from its tile up into its slot.
        private const float FlySeconds = 0.3f;

        private static readonly Color PanelTint = new Color(0.3f, 0.4f, 0.52f, 1f);
        private static readonly Color TileColour = new Color(0.08f, 0.11f, 0.18f, 0.82f);
        private static readonly Color TileCursorColour = new Color(0.2f, 0.28f, 0.42f, 0.95f);
        private static readonly Color CursorFrame = new Color(1f, 0.86f, 0.3f, 1f);
        private static readonly Color CurrentColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color BlockedColour = new Color(1f, 0.5f, 0.44f, 1f);
        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color BodyColour = new Color(0.86f, 0.9f, 0.96f, 1f);
        private static readonly Color MutedColour = new Color(0.62f, 0.68f, 0.78f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.65f);
        private static readonly Color NoneColour = new Color(0.45f, 0.5f, 0.6f, 1f);
        private static readonly Color GroupColour = new Color(0.05f, 0.08f, 0.13f, 0.72f);
        private static readonly Color BoxColour = new Color(0.1f, 0.14f, 0.22f, 0.85f);
        private static readonly Color InkColour = new Color(0.08f, 0.08f, 0.1f, 1f);

        // The groups along the top, left to right.
        internal const int Actives = 0, Passives = 1, Quirks = 2, GroupCount = 3;

        // What a tile's badge says (see Render).
        private const int BadgeNone = 0, BadgeMine = 1, BadgeTaken = 2, BadgeOff = 3, BadgeNeeds = 4, BadgeClash = 5;

        private static readonly List<SkillPicker> s_open = new List<SkillPicker>();
        private static GameObject s_dim;
        private static bool s_padNoticeLogged;
        // A tile name's font size, by the name: measured once, not every time a tile is made.
        private static readonly Dictionary<string, int> s_nameSizes = new Dictionary<string, int>();
        private static TextGenerator s_measure;
        private static Sprite s_check;

        private sealed class Tile
        {
            public Special Special;
            public RectTransform Root;
            public Image Back, Frame, Check;
            public Text Badge;
            public Image BadgeBack;
            public CanvasGroup Group;
            public Vector2 Position; // top-left in content space (y down, positive)
            public int Row;
            // What the tile shows now (see Render): it is only redrawn when this changes.
            public int State = -1;
            public bool Shaking;
        }

        /// <summary>One group's grid: its tiles (built once per picker), where it was scrolled to and what was highlighted.</summary>
        private sealed class Grid
        {
            public RectTransform Content;
            public readonly List<Tile> Tiles = new List<Tile>();
            public List<Special> Choices;
            public int Built;
            public float Width = -1f, Height;
            public int Cursor = -1;
            public float Scroll;
        }

        /// <summary>One slot in a group along the top: the pick in the slot's style, and its name.</summary>
        private sealed class SlotBox
        {
            public int Slot;
            public RectTransform Root, Holder;
            public Image Back, Frame;
            public SlotIcon Icon;
            public Text Name;
            // An active's key (SKILL, SKILL 2): in full, and short for a narrow panel (null: the same).
            public GameObject KeyLong, KeyShort;
            public int Shown = -1;
            public float PunchAt = -10f;
        }

        /// <summary>A group along the top: its title, how full it is, and its slots.</summary>
        private sealed class GroupBox
        {
            public RectTransform Root;
            public Image Back, Frame;
            public Text Title, Count;
            // The PASSIVES group: the level budget.
            public LevelMeter Meter;
            public SlotBox[] Boxes;
            public float PunchAt = -10f;
            public int ShownCount = -1;
            // Its share of the strip (0..1), for the line under the group in focus.
            public float From, To;
            public Color Colour;
        }

        internal readonly PlayerInputLookup.Player Player;
        /// <summary>The player plays alone with two chefs: a quirk then applies to both.</summary>
        internal bool Solo;
        private readonly GameArt _art;
        private readonly RectTransform _panel, _viewport, _strip;
        private readonly Sprite _panelSprite;
        private readonly Grid[] _grids;
        // The focused group's grid: its content and tiles.
        private RectTransform _content;
        private List<Tile> _tiles;
        private readonly GroupBox[] _groups;
        private readonly RectTransform _legend;
        private readonly Image _footIcon, _footDisc;
        private readonly LevelBadge _footLevel;
        private readonly Text _footGlyph, _footName, _footTag, _footText, _footStatus;
        private readonly Text _titleText, _ownerText;
        private bool _narrow;
        private readonly float _openedAt;
        private readonly float _canvasScale;
        // The group in focus.
        private int _group;
        private int _cursor;
        private float _scroll, _scrollTarget;
        private float _shownWidth = -1f;
        private Vector3 _lastMouse;
        // The mouse only points and clicks once it has really moved (or opened the picker): a
        // resting or jittering pointer, or a controller set up to also click, never takes over.
        private bool _mouseMode;
        private Vector3 _mouseAnchor;
        private readonly SpecialInput.PadNav _pad;
        // This frame's presses (the PadNav indices), kept to save an array a frame.
        private readonly bool[] _keys = new bool[8];
        private float _deniedAt = -10f;
        private int _deniedTile = -1;
        // The part of the screen this picker keeps to, when several players share the screen.
        private bool _hasLane;
        private float _laneLeft, _laneRight;
        // The tab keys at the strip's ends (previous, next) and when each was last pressed.
        private readonly RectTransform[] _bumpers = new RectTransform[2];
        private readonly float[] _bumperPunch = { -10f, -10f };
        // Which tab keys the player has (a tab with no free key has no icon).
        private readonly bool[] _bumperKeyed = new bool[2];
        // The glowing line under the group in focus, sliding from one to the next.
        private readonly RectTransform _tabLine;
        private readonly Image _tabLineImage, _tabGlow;
        private float _lineFrom = -1f, _lineTo = -1f;
        // The highlight gliding from tile to tile: a frame over the tiles and a glow behind them.
        private readonly RectTransform _cursorFrame, _cursorGlow;
        private readonly Image _cursorFrameImage, _cursorGlowImage;
        private Vector2 _glide;
        private bool _glideSnap = true;
        private float _pickedAt = -10f;
        // A pick flying up into its slot.
        private readonly RectTransform _flyer;
        private readonly Image _flyDisc, _flyIcon;
        private readonly Text _flyGlyph;
        private SlotBox _flyBox;
        private float _flyAt;
        private Vector3 _flyFrom;
        // The key names on actives' tiles (SKILL, SKILL 2), and what the details strip last showed.
        private readonly string[] _activeKeys = new string[2];
        private int _detailsKey = int.MinValue;
        private Color _detailsColour;
        // What the tiles were last worked out from, and when to work them out again anyway.
        private int _tilesKey = int.MinValue;
        private float _tilesRefreshAt;

        private SkillPicker(Transform canvas, GameArt art, PlayerInputLookup.Player player, string owner, SpecialSlot slot,
            int[] loadout, bool shared)
        {
            Player = player;
            _group = GroupOf(slot);
            _art = art;
            _openedAt = Time.unscaledTime;
            ChefCamViews.MouseOnMain(out _lastMouse);
            _mouseAnchor = _lastMouse;
            _pad = new SpecialInput.PadNav(player);
            _activeKeys[0] = SpecialInput.NameFor(player);
            _activeKeys[1] = SpecialInput.Skill2NameFor(player);

            // One player on this machine: the picker is a dialog over a dimmed screen. With several,
            // the others are still choosing, so nothing is dimmed.
            if (s_dim == null && !shared)
            {
                RectTransform dim = Child("PickerDim", canvas);
                Stretch(dim);
                Image dimImage = dim.gameObject.AddComponent<Image>();
                dimImage.color = new Color(0.03f, 0.05f, 0.08f, 0.55f);
                s_dim = dim.gameObject;
            }
            if (s_dim != null) s_dim.transform.SetAsLastSibling();

            _panel = Child("Picker" + (int)player, canvas);
            _panel.sizeDelta = new Vector2(MaxWidth, PanelHeight);
            _panelSprite = art != null ? art.Sliced(GameArt.CardSprites[(int)player % GameArt.CardSprites.Length],
                new Vector4(120f, 95f, 120f, 95f), 135f) : null;
            Image back = _panel.gameObject.AddComponent<Image>();
            back.raycastTarget = false;
            back.sprite = _panelSprite;
            back.type = _panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            back.color = _panelSprite != null ? Color.white : PanelTint;

            // Header: what's being chosen (and for whom when several players share the screen).
            RectTransform title = Child("Title", _panel);
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = new Vector2(1f, 1f);
            title.pivot = new Vector2(0.5f, 1f);
            title.offsetMin = new Vector2(SidePad, -Pad - HeaderHeight + 10f);
            title.offsetMax = new Vector2(-SidePad, -Pad + 6f);
            _titleText = AddText(title, Header, 44, TitleColour, TextAnchor.MiddleLeft, TitleFor(_group));
            AddShadow(_titleText.gameObject);
            // The canvas's scale, for measuring tile names as they will be drawn.
            _canvasScale = _titleText.pixelsPerUnit > 0f ? _titleText.pixelsPerUnit : 1f;
            if (!string.IsNullOrEmpty(owner))
            {
                // Its own object: a GameObject can hold only one Text.
                RectTransform ownerRect = Child("Owner", title);
                Stretch(ownerRect);
                _ownerText = AddText(ownerRect, Header, 30, MutedColour, TextAnchor.MiddleRight, owner);
                AddShadow(_ownerText.gameObject);
            }

            // The groups, side by side under the header, each as wide as its share of the slots,
            // between the tab keys. They keep half a gap in from their share of the row, so the
            // row is widened by that much either side.
            _strip = Child("Groups", _panel);
            _strip.anchorMin = new Vector2(0f, 1f);
            _strip.anchorMax = new Vector2(1f, 1f);
            _strip.pivot = new Vector2(0.5f, 1f);
            _strip.offsetMin = new Vector2(SidePad - GroupGap / 2f + BumperRoom, -Pad - HeaderHeight - StripHeight);
            _strip.offsetMax = new Vector2(-SidePad + GroupGap / 2f - BumperRoom, -Pad - HeaderHeight);
            _groups = new GroupBox[GroupCount];
            int before = 0;
            for (int g = 0; g < GroupCount; g++)
            {
                _groups[g] = MakeGroup(_strip, g, before, SpecialCatalog.SlotCount);
                before += SlotsOf(g).Length;
            }

            // The line under the group in focus, with a soft glow round it.
            _tabLine = Child("TabLine", _strip);
            _tabLine.anchorMin = _tabLine.anchorMax = new Vector2(0f, 0f);
            _tabLine.offsetMin = new Vector2(GroupGap / 2f + 14f, -9f);
            _tabLine.offsetMax = new Vector2(-GroupGap / 2f - 14f, -4f);
            RectTransform tabGlow = Child("Glow", _tabLine);
            Stretch(tabGlow);
            tabGlow.offsetMin = new Vector2(-24f, -12f);
            tabGlow.offsetMax = new Vector2(24f, 12f);
            _tabGlow = tabGlow.gameObject.AddComponent<Image>();
            _tabGlow.raycastTarget = false;
            _tabGlow.sprite = SpecialFx.Glow;
            _tabLineImage = _tabLine.gameObject.AddComponent<Image>();
            _tabLineImage.raycastTarget = false;
            _tabLineImage.sprite = SpecialFx.RoundBox;
            _tabLineImage.type = Image.Type.Sliced;
            ShowTabColour();

            // The tab keys, like a console's tab bar: [LB] ACTIVES | PASSIVES | QUIRK [RB].
            for (int i = 0; i < 2; i++)
            {
                _bumpers[i] = GameArt.AddTabIcon(_panel, player, i == 1, BumperSize, Header);
                _bumpers[i].anchorMin = _bumpers[i].anchorMax = new Vector2(i, 1f);
                _bumpers[i].pivot = new Vector2(0.5f, 0.5f);
                _bumperKeyed[i] = _bumpers[i].gameObject.activeSelf;
            }
            PlaceBumpers(BumperRoom);

            // The grids, one per group, scrolled inside a masked viewport.
            _viewport = Child("Grid", _panel);
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(SidePad - 6f, Pad + LegendHeight + FooterHeight);
            _viewport.offsetMax = new Vector2(-SidePad + 6f, -Pad - HeaderHeight - StripHeight - StripGap);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _grids = new Grid[GroupCount];
            for (int g = 0; g < GroupCount; g++)
            {
                var grid = new Grid();
                grid.Content = Child("Content" + g, _viewport);
                grid.Content.anchorMin = new Vector2(0f, 1f);
                grid.Content.anchorMax = new Vector2(1f, 1f);
                grid.Content.pivot = new Vector2(0.5f, 1f);
                grid.Content.offsetMin = Vector2.zero;
                grid.Content.offsetMax = Vector2.zero;
                grid.Content.gameObject.SetActive(false);
                // No "none" tile: SELECT on a pick takes it out instead.
                grid.Choices = new List<Special>();
                foreach (Special choice in SpecialCatalog.Choices(FirstSlotOf(g)))
                    if (choice != Special.None) grid.Choices.Add(choice);
                _grids[g] = grid;
            }

            // The highlight: a glow (moved into the grid in focus, behind its tiles) and a frame over them.
            _cursorGlow = Child("CursorGlow", _viewport);
            _cursorGlow.anchorMin = _cursorGlow.anchorMax = new Vector2(0.5f, 1f);
            _cursorGlow.sizeDelta = new Vector2(TileWidth + 54f, TileHeight + 54f);
            _cursorGlowImage = _cursorGlow.gameObject.AddComponent<Image>();
            _cursorGlowImage.raycastTarget = false;
            _cursorGlowImage.sprite = SpecialFx.RoundHalo;
            _cursorGlowImage.type = Image.Type.Sliced;
            _cursorFrame = Child("Cursor", _viewport);
            _cursorFrame.anchorMin = _cursorFrame.anchorMax = new Vector2(0.5f, 1f);
            _cursorFrame.sizeDelta = new Vector2(TileWidth * 1.08f + 12f, TileHeight * 1.08f + 12f);
            _cursorFrameImage = _cursorFrame.gameObject.AddComponent<Image>();
            _cursorFrameImage.raycastTarget = false;
            _cursorFrameImage.sprite = SpecialFx.RoundFrame;
            _cursorFrameImage.type = Image.Type.Sliced;
            ShowGrid(loadout);

            // Footer: the highlighted choice.
            RectTransform foot = Child("Details", _panel);
            foot.anchorMin = new Vector2(0f, 0f);
            foot.anchorMax = new Vector2(1f, 0f);
            foot.pivot = new Vector2(0.5f, 0f);
            foot.offsetMin = new Vector2(SidePad, Pad + LegendHeight);
            foot.offsetMax = new Vector2(-SidePad, Pad + LegendHeight + FooterHeight - 14f);
            Image footBack = foot.gameObject.AddComponent<Image>();
            footBack.raycastTarget = false;
            footBack.sprite = SpecialFx.RoundBox;
            footBack.type = Image.Type.Sliced;
            footBack.color = new Color(0.05f, 0.08f, 0.13f, 0.75f);

            RectTransform disc = Child("Disc", foot);
            disc.anchorMin = disc.anchorMax = new Vector2(0f, 0.5f);
            disc.sizeDelta = new Vector2(112f, 112f);
            disc.anchoredPosition = new Vector2(84f, 0f);
            _footDisc = disc.gameObject.AddComponent<Image>();
            _footDisc.raycastTarget = false;
            _footDisc.sprite = SpecialFx.Disc;
            RectTransform footPicture = Child("Picture", disc);
            footPicture.sizeDelta = new Vector2(100f, 100f);
            _footIcon = footPicture.gameObject.AddComponent<Image>();
            _footIcon.raycastTarget = false;
            _footIcon.preserveAspect = true;
            RectTransform footGlyph = Child("Glyph", disc);
            footGlyph.sizeDelta = new Vector2(112f, 112f);
            _footGlyph = AddText(footGlyph, Header, 40, Color.white, TextAnchor.MiddleCenter, "");
            AddShadow(_footGlyph.gameObject);
            _footLevel = new LevelBadge(disc, new Vector2(0f, -54f), 15f);

            _footName = FootText(foot, "Name", 34, TitleColour, 16f, 40f, Header);
            _footTag = FootText(foot, "Tag", 20, MutedColour, 52f, 26f, Header);
            _footText = FootText(foot, "About", 22, BodyColour, 80f, 54f, Body);
            _footText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _footStatus = FootText(foot, "Status", 20, CurrentColour, 128f, 26f, Header);

            // The keys, inside the panel under the details.
            _legend = MakeLegend();

            // Last, so it flies over everything else on the panel.
            _flyer = Child("Flyer", _panel);
            _flyer.sizeDelta = new Vector2(DiscSize, DiscSize);
            _flyDisc = _flyer.gameObject.AddComponent<Image>();
            _flyDisc.raycastTarget = false;
            _flyDisc.sprite = SpecialFx.Disc;
            RectTransform flyPicture = Child("Picture", _flyer);
            flyPicture.sizeDelta = new Vector2(DiscSize * 0.9f, DiscSize * 0.9f);
            _flyIcon = flyPicture.gameObject.AddComponent<Image>();
            _flyIcon.raycastTarget = false;
            _flyIcon.preserveAspect = true;
            RectTransform flyGlyph = Child("Glyph", _flyer);
            flyGlyph.sizeDelta = new Vector2(DiscSize, DiscSize);
            _flyGlyph = AddText(flyGlyph, Header, 26, Color.white, TextAnchor.MiddleCenter, "");
            _flyer.gameObject.SetActive(false);

            s_open.Add(this);
            s_open.Sort(delegate(SkillPicker a, SkillPicker b) { return ((int)a.Player).CompareTo((int)b.Player); });
            LayoutAll();
            ScrollToCursor(true);
        }

        /// <summary>
        /// Opens a picker for this player's specials on the skill screen's canvas, with
        /// <paramref name="slot"/> in focus.
        /// </summary>
        internal static SkillPicker Open(Transform canvas, GameArt art, PlayerInputLookup.Player player, string owner,
            SpecialSlot slot, int[] loadout, bool byMouse, bool shared)
        {
            var picker = new SkillPicker(canvas, art, player, owner, slot, loadout, shared);
            picker._mouseMode = byMouse;
            return picker;
        }

        internal bool IsOpen
        {
            get { return _panel != null; }
        }

        internal void Close()
        {
            s_open.Remove(this);
            if (_panel != null) Object.Destroy(_panel.gameObject);
            if (_panelSprite != null) Object.Destroy(_panelSprite);
            if (s_open.Count == 0 && s_dim != null)
            {
                Object.Destroy(s_dim);
                s_dim = null;
            }
            else LayoutAll();
        }

        /// <summary>The skill screen closed: every picker goes with it.</summary>
        internal static void CloseAll()
        {
            foreach (SkillPicker picker in new List<SkillPicker>(s_open)) picker.Close();
            s_open.Clear();
            if (s_dim != null) Object.Destroy(s_dim);
            s_dim = null;
        }

        /// <summary>
        /// Keeps this picker inside its player's lane of the screen (from <paramref name="left"/> to
        /// <paramref name="right"/>, in reference units from the middle), over their own card.
        /// </summary>
        internal void SetLane(float left, float right)
        {
            if (_hasLane && Mathf.Abs(_laneLeft - left) < 0.5f && Mathf.Abs(_laneRight - right) < 0.5f) return;
            _hasLane = true;
            _laneLeft = left;
            _laneRight = right;
            LayoutAll();
        }

        /// <summary>Is this screen point on any open picker?</summary>
        internal static bool AnyAt(Vector3 point)
        {
            foreach (SkillPicker picker in s_open)
                if (picker._panel != null && RectTransformUtility.RectangleContainsScreenPoint(picker._panel, point, null)) return true;
            return false;
        }

        /// <summary>
        /// A picker with a lane sits in it, as wide as the lane allows. The rest (one player on this
        /// machine) share the screen's width side by side, in player order.
        /// </summary>
        private static void LayoutAll()
        {
            var shared = new List<SkillPicker>();
            foreach (SkillPicker picker in s_open)
            {
                if (picker._panel == null) continue;
                picker._panel.anchorMin = picker._panel.anchorMax = new Vector2(0.5f, 0.5f);
                picker._panel.SetAsLastSibling();
                if (!picker._hasLane)
                {
                    shared.Add(picker);
                    continue;
                }
                float laneWidth = Mathf.Max(200f, picker._laneRight - picker._laneLeft - PanelGap);
                picker._panel.sizeDelta = new Vector2(Mathf.Min(MaxWidth, laneWidth), PanelHeight);
                picker._panel.anchoredPosition = new Vector2((picker._laneLeft + picker._laneRight) / 2f, PanelY);
            }
            int n = shared.Count;
            if (n == 0) return;
            float width = Mathf.Min(MaxWidth, (ScreenWidth - (n - 1) * PanelGap) / n);
            float x = -(n * width + (n - 1) * PanelGap) / 2f + width / 2f;
            foreach (SkillPicker picker in shared)
            {
                picker._panel.sizeDelta = new Vector2(width, PanelHeight);
                picker._panel.anchoredPosition = new Vector2(x, PanelY);
                x += width + PanelGap;
            }
        }

        // --- every frame ------------------------------------------------------------------------

        /// <summary>
        /// What a frame of input did. Picked: the loadout changed (a pick added, swapped or taken
        /// out); the picker stays open. Returned is no longer used (the picker has no level to go
        /// back to: BACK closes it).
        /// </summary>
        internal enum Outcome { None, Moved, Picked, Refused, Returned, Closed }

        /// <summary>
        /// Reads this player's buttons (and the mouse). A pick changes <paramref name="loadout"/>
        /// in place; then the outcome is Picked and <paramref name="picked"/> is what was added
        /// (<see cref="Special.None"/> when one was taken out).
        /// </summary>
        internal Outcome HandleInput(ILogicalButton up, ILogicalButton down, ILogicalButton left, ILogicalButton right,
            ILogicalButton select, ILogicalButton cancel, int[] loadout, HashSet<Special> taken, out Special picked)
        {
            picked = Special.None;
            if (_panel == null) return Outcome.Closed;
            // The player's own pad, read directly as well: the menu buttons can be used up by
            // something else first, and this keeps a controller working whatever happens to them.
            // It is also the only way to the tab keys (for the keyboard too: Q / E aren't menu buttons).
            bool[] pad = _pad.Poll();
            // The press that opened it.
            if (Time.unscaledTime - _openedAt < 0.05f) return Outcome.None;

            bool[] keys = _keys;
            keys[SpecialInput.PadNav.Up] = up.JustPressed();
            keys[SpecialInput.PadNav.Down] = down.JustPressed();
            keys[SpecialInput.PadNav.Left] = left.JustPressed();
            keys[SpecialInput.PadNav.Right] = right.JustPressed();
            keys[SpecialInput.PadNav.Select] = select.JustPressed();
            keys[SpecialInput.PadNav.Cancel] = cancel.JustPressed();
            keys[SpecialInput.PadNav.TabLeft] = false;
            keys[SpecialInput.PadNav.TabRight] = false;
            for (int i = 0; i < keys.Length && i < pad.Length; i++)
            {
                if (i < SpecialInput.PadNav.TabLeft && pad[i] && !keys[i] && !s_padNoticeLogged)
                {
                    s_padNoticeLogged = true;
                    Plugin.Log.LogInfo("Bảng chọn kỹ năng: nút menu của tay cầm không tới được (nơi khác đã dùng); đọc thẳng từ tay cầm.");
                }
                keys[i] |= pad[i];
            }
            bool goUp = keys[SpecialInput.PadNav.Up], goDown = keys[SpecialInput.PadNav.Down];
            bool goLeft = keys[SpecialInput.PadNav.Left], goRight = keys[SpecialInput.PadNav.Right];
            bool choose = keys[SpecialInput.PadNav.Select];
            bool back = keys[SpecialInput.PadNav.Cancel];
            int tab = (keys[SpecialInput.PadNav.TabRight] ? 1 : 0) - (keys[SpecialInput.PadNav.TabLeft] ? 1 : 0);

            Vector3 mouse;
            // On another monitor the mouse is over ChefCam's picture of this screen: as good as away.
            bool hasMouse = ChefCamViews.MouseOnMain(out mouse);
            if (tab != 0 && !choose && !back)
            {
                // A tab press on a frame that also brought SELECT or BACK is that menu button instead.
                TabTo(tab, loadout);
                _mouseMode = false;
                if (hasMouse) _mouseAnchor = mouse;
                return Outcome.Moved;
            }
            if (back) return Outcome.Closed;

            int before = _cursor;
            int groupBefore = _group;
            bool pick = false;
            if (_tiles.Count > 0)
            {
                // The directions stop at the grid's edges (UP on the top row, DOWN on the last).
                if (goLeft) MoveFlat(-1);
                if (goRight) MoveFlat(1);
                if (goUp) MoveRow(-1);
                if (goDown) MoveRow(1);
                if (_cursor != before) ScrollToCursor(false);
                pick = choose;
            }

            // The mouse: once it has moved (or it opened the picker), pointing at a tile moves the
            // highlight, a click on a group or a tab key puts that group in focus, a click on a tile
            // picks it (or takes it out), and a right click or a click outside closes. Keys and
            // buttons hand control back until it moves again. The wheel always scrolls.
            bool keyed = goUp || goDown || goLeft || goRight || choose;
            if (keyed)
            {
                _mouseMode = false;
                if (hasMouse) _mouseAnchor = mouse;
            }
            else if (hasMouse && !_mouseMode && (mouse - _mouseAnchor).sqrMagnitude > 144f) _mouseMode = true;
            bool mouseMoved = hasMouse && (mouse - _lastMouse).sqrMagnitude > 4f;
            if (hasMouse) _lastMouse = mouse;
            bool inPanel = hasMouse && RectTransformUtility.RectangleContainsScreenPoint(_panel, mouse, null);
            if (hasMouse && _mouseMode && !keyed)
            {
                int under = TileUnder(mouse);
                // Pointing doesn't scroll: the grid moving under a still pointer would move the highlight again.
                if (under >= 0 && mouseMoved) _cursor = under;
                if (Input.GetMouseButtonDown(0))
                {
                    int group = GroupUnder(mouse);
                    int bumper = BumperUnder(mouse);
                    if (group >= 0) SetGroup(group, loadout);
                    else if (bumper >= 0) TabTo(bumper == 0 ? -1 : 1, loadout);
                    else if (under >= 0)
                    {
                        _cursor = under;
                        pick = true;
                    }
                    else if (!inPanel && s_open.Count == 1) return Outcome.Closed;
                }
                if (Input.GetMouseButtonDown(1) && inPanel) return Outcome.Closed;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && inPanel) _scrollTarget = Mathf.Clamp(_scrollTarget - wheel * 90f, 0f, MaxScroll());

            if (pick && _cursor < _tiles.Count)
            {
                Special candidate = _tiles[_cursor].Special;
                int target;
                Outcome outcome = Choose(loadout, _group, candidate, taken, out target);
                if (outcome == Outcome.Refused)
                {
                    if (_deniedTile >= 0 && _deniedTile < _tiles.Count) PlaceTile(_tiles[_deniedTile], 0f);
                    _deniedAt = Time.unscaledTime;
                    _deniedTile = _cursor;
                }
                else if (target >= 0)
                {
                    // Added: it flies up into its slot; the grid keeps the focus, so the group's
                    // other picks can be made straight away.
                    Fly(_tiles[_cursor], _groups[_group].Boxes[BoxIndexOf(target)], candidate);
                    picked = candidate;
                }
                else _groups[_group].PunchAt = Time.unscaledTime;
                _pickedAt = Time.unscaledTime;
                return outcome;
            }
            return _cursor != before || _group != groupBefore ? Outcome.Moved : Outcome.None;
        }

        // --- the groups ---------------------------------------------------------------------------

        /// <summary>The loadout slots of a group, in the order they are filled.</summary>
        private static int[] SlotsOf(int group)
        {
            return group == Actives ? SpecialCatalog.ActiveSlots
                : group == Passives ? SpecialCatalog.PassiveSlots : new[] { (int)SpecialSlot.Quirk };
        }

        private static Special CurrentIn(int[] loadout, SpecialSlot slot)
        {
            return loadout != null && (int)slot < loadout.Length ? (Special)loadout[(int)slot] : Special.None;
        }

        /// <summary>The group a slot belongs to.</summary>
        private static int GroupOf(SpecialSlot slot)
        {
            SpecialKind kind = SpecialCatalog.KindFor(slot);
            return kind == SpecialKind.Active ? Actives : kind == SpecialKind.Passive ? Passives : Quirks;
        }

        private static SpecialSlot FirstSlotOf(int group)
        {
            return (SpecialSlot)SlotsOf(group)[0];
        }

        /// <summary>Where a slot sits in its group (0 = first).</summary>
        private int BoxIndexOf(int slot)
        {
            int[] slots = SlotsOf(_group);
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == slot) return i;
            return 0;
        }

        /// <summary>The slot of the focused group that holds <paramref name="special"/> (-1: none).</summary>
        private int SlotHolding(int[] loadout, Special special)
        {
            return SlotHolding(loadout, _group, special);
        }

        private int TargetSlot(int[] loadout)
        {
            return TargetSlot(loadout, _group);
        }

        // The group rules as static methods with no Unity calls, so a test can run them over every
        // loadout: what a pick does to the loadout is all the other machines ever see of it.

        /// <summary>The slot of <paramref name="group"/> that holds <paramref name="special"/> (-1: none).</summary>
        internal static int SlotHolding(int[] loadout, int group, Special special)
        {
            if (loadout == null || special == Special.None) return -1;
            foreach (int slot in SlotsOf(group))
                if (slot < loadout.Length && loadout[slot] == (int)special) return slot;
            return -1;
        }

        /// <summary>
        /// Where a new pick for <paramref name="group"/> goes: its first free slot, or the quirk's
        /// slot (a quirk is swapped). -1 when the group is full.
        /// </summary>
        internal static int TargetSlot(int[] loadout, int group)
        {
            int[] slots = SlotsOf(group);
            if (group == Quirks) return slots[0];
            if (loadout == null) return -1;
            foreach (int slot in slots)
                if (slot < loadout.Length && loadout[slot] == (int)Special.None) return slot;
            return -1;
        }

        /// <summary>Takes a pick out of its slot; the group's later picks move up to close the gap.</summary>
        internal static void TakeOut(int[] loadout, int group, int slot)
        {
            loadout[slot] = (int)Special.None;
            int[] slots = SlotsOf(group);
            var kept = new List<int>();
            foreach (int s in slots)
                if (s < loadout.Length && loadout[s] != (int)Special.None) kept.Add(loadout[s]);
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] < loadout.Length) loadout[slots[i]] = i < kept.Count ? kept[i] : (int)Special.None;
        }

        /// <summary>
        /// SELECT on <paramref name="candidate"/> in <paramref name="group"/>'s grid: takes it out
        /// when the group holds it, or else adds it to the group's first free slot (the quirk is
        /// swapped) when it is allowed there. Picked (the loadout changed, <paramref name="target"/>
        /// = the slot it went into, or -1 when one was taken out) or Refused (unchanged).
        /// </summary>
        internal static Outcome Choose(int[] loadout, int group, Special candidate, HashSet<Special> taken, out int target)
        {
            target = -1;
            if (loadout == null || loadout.Length < SpecialCatalog.SlotCount || candidate == Special.None) return Outcome.Refused;
            int holding = SlotHolding(loadout, group, candidate);
            if (holding >= 0)
            {
                TakeOut(loadout, group, holding);
                return Outcome.Picked;
            }
            int slot = TargetSlot(loadout, group);
            if (slot < 0 || !Allowed(candidate, loadout, taken, slot)) return Outcome.Refused;
            loadout[slot] = (int)candidate;
            target = slot;
            return Outcome.Picked;
        }

        /// <summary>How many of the focused group's slots hold a pick.</summary>
        private static int PickedIn(int[] loadout, int group)
        {
            int count = 0;
            if (loadout == null) return 0;
            foreach (int slot in SlotsOf(group))
                if (slot < loadout.Length && loadout[slot] != (int)Special.None) count++;
            return count;
        }

        private static string TitleFor(int group)
        {
            return group == Actives ? Lang.T("CHOOSE YOUR ACTIVES", "CHỌN KỸ NĂNG CHỦ ĐỘNG")
                : group == Quirks ? Lang.T("CHOOSE A QUIRK", "CHỌN TẬT") : Lang.T("CHOOSE YOUR PASSIVES", "CHỌN KỸ NĂNG BỊ ĐỘNG");
        }

        private static string GroupName(int group)
        {
            return group == Actives ? Lang.T("ACTIVES", "CHỦ ĐỘNG")
                : group == Passives ? Lang.T("PASSIVES", "BỊ ĐỘNG") : SpecialCatalog.SlotNames[(int)SpecialSlot.Quirk];
        }

        /// <summary>A tab key: the previous (<paramref name="step"/> -1) or next group, round the three.</summary>
        private void TabTo(int step, int[] loadout)
        {
            _bumperPunch[step < 0 ? 0 : 1] = Time.unscaledTime;
            SetGroup((_group + step + GroupCount) % GroupCount, loadout);
        }

        /// <summary>Puts another group in focus: the grid then shows that group's choices.</summary>
        private void SetGroup(int group, int[] loadout)
        {
            if (group == _group) return;
            Grid old = _grids[_group];
            old.Cursor = _cursor;
            old.Scroll = _scrollTarget;
            if (_deniedTile >= 0 && _deniedTile < _tiles.Count) PlaceTile(_tiles[_deniedTile], 0f);
            _deniedTile = -1;
            old.Content.gameObject.SetActive(false);
            _group = group;
            _titleText.text = TitleFor(group);
            _groups[group].PunchAt = Time.unscaledTime;
            ShowTabColour();
            ShowGrid(loadout);
        }

        /// <summary>
        /// Shows the focused group's grid, built in full if the frames after opening haven't got to
        /// it yet, on the tile it was left on (first time: the group's first pick).
        /// </summary>
        private void ShowGrid(int[] loadout)
        {
            Grid grid = _grids[_group];
            BuildSome(grid, int.MaxValue);
            _tiles = grid.Tiles;
            _content = grid.Content;
            _content.gameObject.SetActive(true);
            float width = _viewport.rect.width;
            if (width > 1f && Mathf.Abs(width - grid.Width) > 0.5f) LayoutTiles(grid, width);
            _cursor = grid.Cursor >= 0 && grid.Cursor < _tiles.Count ? grid.Cursor : FirstPickedTile(loadout);
            _scroll = _scrollTarget = grid.Scroll;
            ScrollToCursor(true);
            _content.anchoredPosition = new Vector2(0f, _scroll);
            _cursorGlow.SetParent(_content, false);
            _cursorGlow.SetAsFirstSibling();
            // The frame sits behind the tiles too, just outside the highlighted one's edge, so it
            // never covers that tile's own badge, tick or key (nor a neighbour).
            _cursorFrame.SetParent(_content, false);
            _cursorFrame.SetSiblingIndex(1);
            _glideSnap = true;
            _detailsKey = int.MinValue;
            _tilesKey = int.MinValue;
        }

        /// <summary>The tile of the group's first pick (0 when it has none).</summary>
        private int FirstPickedTile(int[] loadout)
        {
            if (loadout == null) return 0;
            foreach (int slot in SlotsOf(_group))
            {
                if (slot >= loadout.Length || loadout[slot] == (int)Special.None) continue;
                for (int i = 0; i < _tiles.Count; i++)
                    if ((int)_tiles[i].Special == loadout[slot]) return i;
            }
            return 0;
        }

        private static bool Allowed(Special candidate, int[] loadout, HashSet<Special> taken, int target)
        {
            if (candidate == Special.None) return true;
            if (target < 0) return false;
            if (taken != null && taken.Contains(candidate)) return false;
            return SpecialCatalog.Fits(loadout, (SpecialSlot)target, candidate);
        }

        /// <summary>Left/right: the previous/next tile, stopping at the first and the last.</summary>
        private void MoveFlat(int step)
        {
            int next = _cursor + step;
            if (next >= 0 && next < _tiles.Count) _cursor = next;
        }

        /// <summary>Up/down: the tile in the row above/below nearest the current one's column (none past the top or the bottom).</summary>
        private void MoveRow(int step)
        {
            Tile here = _tiles[_cursor];
            int lastRow = _tiles[_tiles.Count - 1].Row;
            int target = here.Row + step;
            if (target < 0 || target > lastRow) return;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (_tiles[i].Row != target) continue;
                float distance = Mathf.Abs(_tiles[i].Position.x - here.Position.x);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            if (best >= 0) _cursor = best;
        }

        private int TileUnder(Vector3 mouse)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(_viewport, mouse, null)) return -1;
            for (int i = 0; i < _tiles.Count; i++)
                if (_tiles[i].Root != null && RectTransformUtility.RectangleContainsScreenPoint(_tiles[i].Root, mouse, null))
                    return i;
            return -1;
        }

        private int GroupUnder(Vector3 mouse)
        {
            for (int i = 0; i < _groups.Length; i++)
                if (_groups[i].Root != null && RectTransformUtility.RectangleContainsScreenPoint(_groups[i].Root, mouse, null))
                    return i;
            return -1;
        }

        private int BumperUnder(Vector3 mouse)
        {
            for (int i = 0; i < _bumpers.Length; i++)
                if (_bumpers[i] != null && _bumpers[i].gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(_bumpers[i], mouse, null))
                    return i;
            return -1;
        }

        private float MaxScroll()
        {
            return Mathf.Max(0f, _grids[_group].Height - _viewport.rect.height);
        }

        private void ScrollToCursor(bool instant)
        {
            if (_tiles.Count == 0 || _viewport == null || _cursor >= _tiles.Count) return;
            float view = _viewport.rect.height;
            if (view <= 1f) view = PanelHeight - 2f * Pad - HeaderHeight - StripHeight - StripGap - FooterHeight - LegendHeight;
            Tile tile = _tiles[_cursor];
            float top = tile.Position.y - SectionHeader - 8f;
            float bottom = tile.Position.y + TileHeight + 8f;
            if (top < _scrollTarget) _scrollTarget = top;
            if (bottom > _scrollTarget + view) _scrollTarget = bottom - view;
            _scrollTarget = Mathf.Clamp(_scrollTarget, 0f, MaxScroll());
            if (instant) _scroll = _scrollTarget;
        }

        // Below this panel width (a lane on a screen shared by three or four players) the header and
        // the details strip are packed tighter.
        private const float NarrowWidth = 640f;

        private void Fit(bool narrow)
        {
            FitLegend(_legend);
            // The strip's width changed: place the tab line again (its inset depends on it).
            _lineFrom = _lineTo = -1f;
            if (narrow == _narrow) return;
            _narrow = narrow;
            _titleText.fontSize = narrow ? 30 : 44;
            // The picker sits over its owner's card then, so the owner's name can go.
            if (_ownerText != null) _ownerText.gameObject.SetActive(!narrow);
            _footDisc.gameObject.SetActive(!narrow);
            foreach (Text text in new[] { _footName, _footTag, _footText, _footStatus })
            {
                RectTransform rect = text.rectTransform;
                rect.offsetMin = new Vector2(narrow ? 20f : 160f, rect.offsetMin.y);
            }
            // The tab keys go (the legend still shows them) and the slots' icons shrink, so six
            // slots still fit across.
            float room = narrow ? 0f : BumperRoom;
            _strip.offsetMin = new Vector2(SidePad - GroupGap / 2f + room, _strip.offsetMin.y);
            _strip.offsetMax = new Vector2(-SidePad + GroupGap / 2f - room, _strip.offsetMax.y);
            for (int i = 0; i < _bumpers.Length; i++) _bumpers[i].gameObject.SetActive(!narrow && _bumperKeyed[i]);
            foreach (GroupBox group in _groups)
                foreach (SlotBox box in group.Boxes)
                {
                    float iconScale = narrow ? 0.8f : 1f;
                    box.Holder.localScale = new Vector3(iconScale, iconScale, 1f);
                    if (box.KeyShort == null) continue;
                    box.KeyShort.SetActive(narrow);
                    box.KeyLong.SetActive(!narrow);
                }
        }

        /// <summary>The tab keys in the middle of the room kept for them at the strip's ends.</summary>
        private void PlaceBumpers(float room)
        {
            float x = SidePad - GroupGap / 2f + room / 2f;
            float y = -Pad - HeaderHeight - StripHeight / 2f;
            _bumpers[0].anchoredPosition = new Vector2(x, y);
            _bumpers[1].anchoredPosition = new Vector2(-x, y);
        }

        /// <summary>
        /// Shrinks a key legend to fit the panel whatever its width. Only an active legend can be
        /// measured (an inactive one's layout reads as empty), so this runs as one is shown.
        /// </summary>
        private void FitLegend(RectTransform legend)
        {
            if (!legend.gameObject.activeInHierarchy) return;
            float room = _panel.sizeDelta.x - 2f * SidePad;
            legend.localScale = Vector3.one;
            LayoutRebuilder.ForceRebuildLayoutImmediate(legend);
            float wanted = LayoutUtility.GetPreferredWidth(legend);
            float scale = wanted > room && wanted > 1f ? room / wanted : 1f;
            legend.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Draws a frame: the groups, tiles' states, the highlight, the details strip.</summary>
        internal void Render(int[] loadout, HashSet<Special> taken)
        {
            if (_panel == null) return;
            float now = Time.unscaledTime;
            float step = Time.unscaledDeltaTime;
            // The groups not shown yet, a few tiles a frame, so a first switch to them is instant too.
            if (now - _openedAt > 0.05f) BuildPending();

            float width = _viewport.rect.width;
            if (width > 1f && Mathf.Abs(width - _shownWidth) > 0.5f)
            {
                _shownWidth = width;
                Fit(_panel.sizeDelta.x < NarrowWidth);
            }
            Grid grid = _grids[_group];
            if (width > 1f && Mathf.Abs(width - grid.Width) > 0.5f)
            {
                LayoutTiles(grid, width);
                ScrollToCursor(true);
                _glideSnap = true;
            }

            // Opens with a little pop, like the game's dialogs.
            float open = Mathf.Clamp01((now - _openedAt) / 0.22f);
            if (open < 1f || _panel.localScale.x != 1f)
            {
                float scale = Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(open));
                _panel.localScale = new Vector3(scale, scale, 1f);
            }

            float scrollBefore = _scroll;
            _scroll = Mathf.Lerp(_scroll, _scrollTarget, 1f - Mathf.Exp(-step * 16f));
            if (Mathf.Abs(_scroll - _scrollTarget) < 0.25f) _scroll = _scrollTarget;
            if (_scroll != scrollBefore || _content.anchoredPosition.y != _scroll) _content.anchoredPosition = new Vector2(0f, _scroll);

            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5f);
            float denied = now - _deniedAt;
            bool hasCursor = _cursor < _tiles.Count;
            Special cursorSpecial = hasCursor ? _tiles[_cursor].Special : Special.None;
            int target = TargetSlot(loadout);
            int holding = SlotHolding(loadout, cursorSpecial);
            bool cursorFits = holding < 0 && Allowed(cursorSpecial, loadout, taken, target);

            RenderTabs(now, step);
            RenderFlight(now);

            for (int g = 0; g < _groups.Length; g++)
            {
                GroupBox group = _groups[g];
                bool focus = g == _group;
                group.Back.color = focus ? Color.Lerp(GroupColour, TileCursorColour, 0.45f) : GroupColour;
                group.Frame.enabled = focus;
                group.Frame.color = Color.Lerp(WithAlpha(group.Colour, 0.75f), Color.white, 0.2f * pulse);
                group.Root.localScale = Punch(now - group.PunchAt, 0.05f);

                int count = PickedIn(loadout, g);
                if (group.Count != null && count != group.ShownCount)
                {
                    group.ShownCount = count;
                    int slots = SlotsOf(g).Length;
                    group.Count.text = count + "/" + slots;
                    group.Count.color = count == slots ? CurrentColour : MutedColour;
                }
                if (group.Meter != null)
                {
                    // The passive under the cursor shows where it would go in the budget.
                    int preview = focus && holding < 0 ? SpecialCatalog.LevelOf(cursorSpecial) : 0;
                    bool fits = preview > 0 && target >= 0 && !SpecialCatalog.OverBudget(loadout, (SpecialSlot)target, cursorSpecial);
                    group.Meter.Show(loadout, preview, fits, pulse);
                }

                foreach (SlotBox box in group.Boxes)
                {
                    int pickHere = (int)CurrentIn(loadout, (SpecialSlot)box.Slot);
                    // A slot a pick is flying into shows it as it lands.
                    if (box.Shown != pickHere && box != _flyBox)
                    {
                        if (box.Shown != -1) box.PunchAt = now;
                        box.Shown = pickHere;
                        ShowBox(box, (Special)pickHere);
                    }
                    // The slot the highlighted tile would go into (or comes out of) is marked.
                    bool into = focus && cursorSpecial != Special.None &&
                                (box.Slot == holding || (holding < 0 && cursorFits && box.Slot == target));
                    box.Frame.enabled = into;
                    if (into) box.Frame.color = box.Slot == holding ? WithAlpha(BlockedColour, 0.5f + 0.5f * pulse)
                        : WithAlpha(CurrentColour, 0.45f + 0.55f * pulse);
                    box.Root.localScale = Punch(now - box.PunchAt, 0.14f);
                    box.Icon.Tick(now);
                }
            }

            // The tiles only change with the picks, what others hold, the highlight and the group;
            // a slow refresh catches the rest (a level's quirk numbers arriving from the host).
            // Enum lookups box on this Mono, so skipping them on a still frame saves garbage too.
            int tilesKey = _group * 31 + _cursor;
            if (loadout != null)
                for (int i = 0; i < loadout.Length; i++) tilesKey = tilesKey * 31 + loadout[i];
            if (taken != null)
                foreach (Special other in taken) tilesKey += ((int)other + 1) * 7919;
            if (tilesKey != _tilesKey || now >= _tilesRefreshAt)
            {
                _tilesKey = tilesKey;
                _tilesRefreshAt = now + 0.5f;
                ShowTiles(loadout, taken, target);
            }
            if (_deniedTile >= 0 && _deniedTile < _tiles.Count)
            {
                Tile shaken = _tiles[_deniedTile];
                if (denied < 0.35f)
                {
                    PlaceTile(shaken, Mathf.Sin(denied / 0.35f * Mathf.PI * 6f) * 6f * (1f - denied / 0.35f));
                    shaken.Shaking = true;
                }
                else if (shaken.Shaking)
                {
                    PlaceTile(shaken, 0f);
                    shaken.Shaking = false;
                }
            }
            RenderCursor(now, step, pulse);
            ShowDetails(cursorSpecial, loadout, taken, target, now);
        }

        /// <summary>Works out each tile's state and redraws the ones whose state changed.</summary>
        private void ShowTiles(int[] loadout, HashSet<Special> taken, int target)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile tile = _tiles[i];
                int mineAt = SlotHolding(loadout, tile.Special);
                bool mine = mineAt >= 0;
                bool allowed = mine || Allowed(tile.Special, loadout, taken, target);
                int badge = mine ? BadgeMine
                    : taken != null && taken.Contains(tile.Special) ? BadgeTaken
                    : LevelQuirks.Off(tile.Special) ? BadgeOff
                    : target < 0 || allowed ? BadgeNone
                    : SpecialCatalog.OverBudget(loadout, (SpecialSlot)target, tile.Special) ? BadgeNeeds : BadgeClash;
                bool cursor = i == _cursor;
                int state = (cursor ? 1 : 0) | (allowed ? 2 : 0) | (badge << 2) | ((mineAt + 1) << 5);
                if (state != tile.State)
                {
                    tile.State = state;
                    ShowTile(tile, cursor, allowed, badge, mineAt);
                }
            }
        }

        /// <summary>The line under the group in focus slides to it; the tab keys pop when pressed.</summary>
        private void RenderTabs(float now, float step)
        {
            GroupBox focus = _groups[_group];
            if (_lineFrom != focus.From || _lineTo != focus.To)
            {
                float k = _lineFrom < 0f ? 1f : 1f - Mathf.Exp(-step * 18f);
                _lineFrom = Mathf.Lerp(_lineFrom, focus.From, k);
                _lineTo = Mathf.Lerp(_lineTo, focus.To, k);
                if (Mathf.Abs(_lineFrom - focus.From) < 0.0005f && Mathf.Abs(_lineTo - focus.To) < 0.0005f)
                {
                    _lineFrom = focus.From;
                    _lineTo = focus.To;
                }
                _tabLine.anchorMin = new Vector2(_lineFrom, 0f);
                _tabLine.anchorMax = new Vector2(_lineTo, 0f);
                // Inset from the group's edges, but never so far that the line turns inside out.
                float inset = Mathf.Min(GroupGap / 2f + 14f, (_lineTo - _lineFrom) * _strip.rect.width / 4f);
                _tabLine.offsetMin = new Vector2(inset, -9f);
                _tabLine.offsetMax = new Vector2(-inset, -4f);
            }
            for (int i = 0; i < _bumpers.Length; i++)
                _bumpers[i].localScale = Punch(now - _bumperPunch[i], 0.3f);
        }

        /// <summary>The line under the tabs in the focused group's colour.</summary>
        private void ShowTabColour()
        {
            Color colour = _groups[_group].Colour;
            _tabLineImage.color = Color.Lerp(colour, Color.white, 0.25f);
            _tabGlow.color = WithAlpha(colour, 0.4f);
        }

        /// <summary>The highlight glides to the tile in focus (a pop on a pick); none on an empty grid.</summary>
        private void RenderCursor(float now, float step, float pulse)
        {
            bool show = _cursor < _tiles.Count;
            if (_cursorFrame.gameObject.activeSelf != show)
            {
                _cursorFrame.gameObject.SetActive(show);
                _cursorGlow.gameObject.SetActive(show);
            }
            if (!show) return;
            Tile tile = _tiles[_cursor];
            var at = new Vector2(tile.Position.x + TileWidth / 2f, -tile.Position.y - TileHeight / 2f);
            if (_glideSnap)
            {
                _glide = at;
                _glideSnap = false;
            }
            else if (_glide != at)
            {
                _glide = Vector2.Lerp(_glide, at, 1f - Mathf.Exp(-step * 22f));
                if ((_glide - at).sqrMagnitude < 0.04f) _glide = at;
            }
            _cursorGlow.anchoredPosition = _glide;
            _cursorFrame.anchoredPosition = _glide;
            _cursorFrame.localScale = Punch(now - _pickedAt, 0.12f);
            _cursorFrameImage.color = Color.Lerp(CursorFrame, Color.white, 0.35f * pulse);
            _cursorGlowImage.color = WithAlpha(CursorFrame, 0.16f + 0.14f * pulse);
        }

        /// <summary>A pick on its way up to its slot: an arc, shrinking to the slot icon's size.</summary>
        private void RenderFlight(float now)
        {
            if (_flyBox == null) return;
            float t = (now - _flyAt) / FlySeconds;
            if (t >= 1f || _flyBox.Icon.Root == null)
            {
                _flyBox = null;
                _flyer.gameObject.SetActive(false);
                return;
            }
            float eased = t * t * (3f - 2f * t);
            Vector3 at = Vector3.Lerp(_flyFrom, _flyBox.Icon.Root.position, eased);
            at.y += Mathf.Sin(t * Mathf.PI) * 70f * _panel.lossyScale.y;
            _flyer.position = at;
            // A pop as it leaves the tile, then down to the slot's icon size.
            float size = Mathf.Lerp(1.15f, StripIcon / DiscSize, eased) + 0.15f * Mathf.Sin(Mathf.Min(1f, t * 3f) * Mathf.PI);
            _flyer.localScale = new Vector3(size, size, 1f);
        }

        /// <summary>Sends <paramref name="special"/> flying from its tile up into <paramref name="box"/>.</summary>
        private void Fly(Tile tile, SlotBox box, Special special)
        {
            // A flight still on its way lands at once.
            _flyBox = box;
            _flyAt = Time.unscaledTime;
            _flyFrom = tile.Root.position;
            _flyDisc.color = SpecialFx.ColourOf(special);
            SpecialFx.ShowIcon(_flyIcon, _flyGlyph, special);
            _flyer.position = _flyFrom;
            _flyer.gameObject.SetActive(true);
            _flyer.SetAsLastSibling();
        }

        /// <summary>Redraws a tile whose state changed: dimmed when it can't be picked, its pick mark and badge.</summary>
        private void ShowTile(Tile tile, bool cursor, bool allowed, int badge, int mineAt)
        {
            bool mine = badge == BadgeMine;
            tile.Group.alpha = allowed ? 1f : 0.42f;
            tile.Back.color = cursor ? TileCursorColour : mine ? Color.Lerp(TileColour, CurrentColour, 0.16f) : TileColour;
            float grow = cursor ? 1.08f : 1f;
            tile.Root.localScale = new Vector3(grow, grow, 1f);
            if (mine && tile.Frame == null)
            {
                tile.Frame = Sliced(tile.Root, "Frame", SpecialFx.RoundFrame, 3f);
                tile.Frame.color = CurrentColour;
                tile.Frame.rectTransform.SetSiblingIndex(1);
            }
            if (tile.Frame != null) tile.Frame.enabled = mine;
            // Picked: a tick on the corner, not a word.
            if (mine && tile.Check == null) tile.Check = MakeCheck(tile.Root);
            if (tile.Check != null) tile.Check.gameObject.SetActive(mine);

            // An active says which key fires it; the rest say why they can't be picked.
            string text = mine ? (_group == Actives ? ActiveLabel(mineAt) : null)
                : badge == BadgeTaken ? Lang.T("TAKEN", "CÓ NGƯỜI LẤY")
                : badge == BadgeOff ? Lang.T("NOT HERE", "KHÔNG HỢP")
                : badge == BadgeNeeds ? Lang.F("NEEDS {0}", "CẦN {0} CẤP", SpecialCatalog.LevelOf(tile.Special))
                : badge == BadgeClash ? Lang.T("CLASH", "KỴ NHAU") : null;
            if (text != null && tile.BadgeBack == null) MakeBadge(tile);
            if (tile.BadgeBack == null) return;
            tile.BadgeBack.gameObject.SetActive(text != null);
            if (text == null) return;
            tile.Badge.text = text;
            tile.BadgeBack.color = mine ? CurrentColour : BlockedColour;
            // As wide as its words; the tick stays on top where a long one reaches the corner.
            tile.BadgeBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(TileWidth - 14f, tile.Badge.preferredWidth + 16f), 20f);
            if (mine) tile.Check.transform.SetAsLastSibling();
        }

        /// <summary>An active's slot on its tile: the key that fires it in the kitchen, or ACTIVE 1 / 2.</summary>
        private string ActiveLabel(int slot)
        {
            int index = slot == SpecialCatalog.ActiveSlots[0] ? 0 : 1;
            string key = _activeKeys[index];
            return key != null && key.Length <= 6 ? key : SpecialCatalog.SlotNames[slot];
        }

        /// <summary>Puts a tile at its place in the grid, <paramref name="shake"/> to the side.</summary>
        private static void PlaceTile(Tile tile, float shake)
        {
            tile.Root.anchoredPosition = new Vector2(tile.Position.x + TileWidth / 2f + shake, -tile.Position.y - TileHeight / 2f);
        }

        private void ShowBox(SlotBox box, Special pick)
        {
            SpecialInfo info = SpecialCatalog.Info(pick);
            box.Icon.Show(pick);
            box.Name.text = info == null ? Lang.T("EMPTY", "TRỐNG")
                : info.Kind == SpecialKind.Quirk ? info.Name + " +" + info.Refund : info.Name;
            box.Name.color = info == null ? MutedColour : TitleColour;
        }

        /// <summary>
        /// The details strip: the highlighted tile and whether it can be picked (on a group with
        /// nothing to choose, the group and what is in it). Its words only change with what they
        /// describe; only a refused pick's flash runs every frame.
        /// </summary>
        private void ShowDetails(Special special, int[] loadout, HashSet<Special> taken, int target, float now)
        {
            int key = (int)special;
            key = key * 31 + _group;
            key = key * 31 + target;
            key = key * 31 + (_tiles.Count > 0 ? 1 : 0);
            key = key * 31 + (_narrow ? 1 : 0);
            key = key * 31 + (taken != null && taken.Contains(special) ? 1 : 0);
            if (loadout != null)
                for (int i = 0; i < loadout.Length; i++) key = key * 31 + loadout[i];
            if (key != _detailsKey)
            {
                _detailsKey = key;
                if (_tiles.Count == 0) ShowGroupDetails(loadout);
                else ShowSpecialDetails(special, loadout, taken, target);
            }
            Color colour = _detailsColour;
            float denied = now - _deniedAt;
            if (denied < 0.4f) colour = Color.Lerp(BlockedColour, Color.white, 0.5f * Mathf.Sin(denied / 0.4f * Mathf.PI));
            _footStatus.color = colour;
        }

        private void ShowSpecialDetails(Special special, int[] loadout, HashSet<Special> taken, int target)
        {
            SpecialInfo info = SpecialCatalog.Info(special);
            _footDisc.color = special == Special.None ? NoneColour : SpecialFx.ColourOf(special);
            SpecialFx.ShowIcon(_footIcon, _footGlyph, special);
            if (special == Special.None) _footGlyph.text = "-";
            _footLevel.Show(SpecialCatalog.LevelOf(special));
            _footName.text = info != null ? (info.Kind == SpecialKind.Quirk ? info.Name + "  +" + info.Refund : info.Name) : Lang.T("EMPTY", "TRỐNG");
            _footTag.text = TagFor(special, info);
            _footText.text = info != null ? info.Description : SpecialCatalog.SlotHelp[(int)FirstSlotOf(_group)];

            string status;
            Color colour = CurrentColour;
            Special current = target >= 0 && loadout != null && target < loadout.Length ? (Special)loadout[target] : Special.None;
            if (special == Special.None)
            {
                status = "";
            }
            else if (SlotHolding(loadout, special) >= 0) status = Lang.T("YOUR CURRENT PICK: SELECT AGAIN TO REMOVE IT", "BẠN ĐANG MANG: BẤM CHỌN LẦN NỮA ĐỂ BỎ");
            else if (taken != null && taken.Contains(special))
            {
                status = Lang.T("ANOTHER PLAYER HAS IT: ONE PER KITCHEN", "NGƯỜI KHÁC ĐÃ CHỌN: MỖI BẾP MỘT NGƯỜI");
                colour = BlockedColour;
            }
            else if (target < 0)
            {
                status = _group == Actives
                    ? Lang.T("BOTH ACTIVES PICKED: SELECT ONE OF THEM TO REMOVE IT", "ĐÃ ĐỦ HAI KỸ NĂNG CHỦ ĐỘNG: BẤM CHỌN MỘT CÁI ĐỂ BỎ")
                    : Lang.T("ALL THREE PASSIVES PICKED: SELECT ONE OF THEM TO REMOVE IT", "ĐÃ ĐỦ BA KỸ NĂNG BỊ ĐỘNG: BẤM CHỌN MỘT CÁI ĐỂ BỎ");
                colour = BlockedColour;
            }
            else if (LevelQuirks.Off(special))
            {
                status = Lang.F("CAN'T BE PICKED ON THIS LEVEL: {0}", "MÀN NÀY KHÔNG CHỌN ĐƯỢC: {0}", LevelQuirks.Reason(special));
                colour = BlockedColour;
            }
            else if (SpecialCatalog.OverBudget(loadout, (SpecialSlot)target, special))
            {
                int left = SpecialCatalog.BudgetLeft(loadout, (SpecialSlot)target);
                status = Lang.F("NEEDS {0} LEVELS, {1} LEFT (PASSIVES ADD UP TO {2})", "CẦN {0} CẤP, CÒN {1} (TỔNG CẤP BỊ ĐỘNG TỐI ĐA {2})",
                    SpecialCatalog.LevelOf(special), left, SpecialCatalog.PassiveBudget);
                colour = BlockedColour;
            }
            else if (!SpecialCatalog.Fits(loadout, (SpecialSlot)target, special))
            {
                Special with = SpecialCatalog.ClashWith(loadout, (SpecialSlot)target, special);
                status = with != Special.None ? Lang.F("CAN'T GO WITH {0} (YOUR OTHER PICK)", "KỴ VỚI {0} (BẠN ĐÃ CHỌN)", SpecialCatalog.NameOf(with)) : Lang.T("NOT AVAILABLE HERE", "KHÔNG DÙNG ĐƯỢC Ở ĐÂY");
                colour = BlockedColour;
            }
            else
            {
                status = _group == Actives ? Lang.F("SELECT TO ADD AS {0}", "BẤM CHỌN ĐỂ THÊM VÀO {0}", SpecialCatalog.SlotNames[target])
                    : _group == Quirks && current != Special.None ? Lang.F("SELECT TO SWAP {0} FOR IT", "BẤM CHỌN ĐỂ ĐỔI {0} LẤY TẬT NÀY", SpecialCatalog.NameOf(current))
                    : _group == Quirks ? Lang.T("SELECT TO PICK", "BẤM CHỌN ĐỂ LẤY")
                    : Lang.T("SELECT TO ADD", "BẤM CHỌN ĐỂ THÊM");
                colour = MutedColour;
            }
            _footStatus.text = status;
            _detailsColour = colour;
        }

        /// <summary>A group with nothing to choose (every choice turned off): its name, what is in it, and what it is for.</summary>
        private void ShowGroupDetails(int[] loadout)
        {
            int[] slots = SlotsOf(_group);
            Special first = Special.None;
            var names = new List<string>();
            foreach (int slot in slots)
            {
                Special pick = CurrentIn(loadout, (SpecialSlot)slot);
                if (pick == Special.None) continue;
                if (first == Special.None) first = pick;
                names.Add(SpecialCatalog.NameOf(pick));
            }
            _footDisc.color = first == Special.None ? NoneColour : Color.Lerp(SlotIcon.ColourOf(FirstSlotOf(_group)), Color.black, 0.25f);
            SpecialFx.ShowIcon(_footIcon, _footGlyph, first);
            if (first == Special.None) _footGlyph.text = "-";
            _footLevel.Show(0);
            _footName.text = GroupName(_group) + (slots.Length > 1 ? "  " + names.Count + "/" + slots.Length : "");
            _footTag.text = names.Count > 0 ? string.Join("  +  ", names.ToArray())
                : _group == Actives ? Lang.T("NO ACTIVE", "KHÔNG CÓ CHỦ ĐỘNG") : _group == Quirks ? Lang.T("NO QUIRK", "KHÔNG CÓ TẬT") : Lang.T("NO PASSIVE", "KHÔNG CÓ BỊ ĐỘNG");
            if (_group == Passives)
                _footTag.text += "  -  " + Lang.F("LEVELS {0}/{1}", "CẤP {0}/{1}", SpecialCatalog.PassiveLevels(loadout, -1), SpecialCatalog.PassiveBudget);
            _footText.text = SpecialCatalog.SlotHelp[(int)FirstSlotOf(_group)];
            _footStatus.text = Lang.T("NOTHING TO PICK IN THIS GROUP", "NHÓM NÀY KHÔNG CÓ GÌ ĐỂ CHỌN");
            _detailsColour = MutedColour;
        }

        private string TagFor(Special special, SpecialInfo info)
        {
            if (info == null) return _group == Actives ? Lang.T("NO ACTIVE", "KHÔNG CÓ CHỦ ĐỘNG") : _group == Quirks ? Lang.T("NO QUIRK", "KHÔNG CÓ TẬT") : Lang.T("NO PASSIVE", "KHÔNG CÓ BỊ ĐỘNG");
            int category = SpecialCatalog.CategoryOf(special);
            string tag = category >= 0 ? SpecialCatalog.CategoryNames[category] : "";
            if (info.Kind == SpecialKind.Active)
                tag += "  -  " + (info.Cooldown >= 999f ? Lang.T("ONCE PER LEVEL", "MỖI MÀN MỘT LẦN") : Lang.F("{0} S COOLDOWN", "HỒI CHIÊU {0} S", Mathf.RoundToInt(info.Cooldown)));
            if (info.Kind == SpecialKind.Passive && info.Level > 0) tag += "  -  " + Lang.F("LEVEL {0}", "CẤP {0}", info.Level);
            if (info.Kind == SpecialKind.Quirk && !LevelQuirks.Off(special))
            {
                tag += "  -  " + (info.Refund == 1 ? Lang.F("FREES {0} POINT", "THÊM {0} ĐIỂM", info.Refund) : Lang.F("FREES {0} POINTS", "THÊM {0} ĐIỂM", info.Refund));
                string reason = LevelQuirks.Reason(special);
                // The tag line doesn't wrap: a half-width picker (split screen) has no room for it.
                if (reason != null && !_narrow) tag += " (" + reason + ")";
            }
            if (info.TeamWide) tag += "  -  " + Lang.T("WHOLE TEAM, ONE PER KITCHEN", "CẢ ĐỘI, MỖI BẾP MỘT NGƯỜI");
            if (info.Kind == SpecialKind.Quirk && Solo) tag += "  -  " + Lang.T("SOLO: BOTH CHEFS", "CHƠI MỘT MÌNH: CẢ HAI ĐẦU BẾP");
            return tag;
        }

        // --- building ---------------------------------------------------------------------------

        /// <summary>A few more tiles of the first group not fully built yet (none once all are).</summary>
        private void BuildPending()
        {
            foreach (Grid grid in _grids)
                if (grid.Built < grid.Choices.Count)
                {
                    BuildSome(grid, TilesPerFrame);
                    return;
                }
        }

        /// <summary>Builds up to <paramref name="count"/> more of a grid's tiles, in order (hidden until it is shown and laid out).</summary>
        private void BuildSome(Grid grid, int count)
        {
            for (; count > 0 && grid.Built < grid.Choices.Count; count--)
                grid.Tiles.Add(MakeTile(grid.Content, grid.Choices[grid.Built++]));
        }

        /// <summary>
        /// A group along the top: a panel as wide as its share of the slots (it comes after
        /// <paramref name="before"/> of the <paramref name="total"/>), its name in its kind's colour
        /// (gold actives, green passives, red quirk) with how full it is, and its slots under that.
        /// </summary>
        private GroupBox MakeGroup(RectTransform strip, int index, int before, int total)
        {
            int[] slots = SlotsOf(index);
            var group = new GroupBox();
            group.From = (float)before / total;
            group.To = (float)(before + slots.Length) / total;
            group.Root = Child("Group" + index, strip);
            group.Root.anchorMin = new Vector2(group.From, 0f);
            group.Root.anchorMax = new Vector2(group.To, 1f);
            group.Root.offsetMin = new Vector2(GroupGap / 2f, 0f);
            group.Root.offsetMax = new Vector2(-GroupGap / 2f, 0f);
            group.Back = Sliced(group.Root, "Back", SpecialFx.RoundBox, 0f);
            group.Back.color = GroupColour;
            group.Frame = Sliced(group.Root, "Frame", SpecialFx.RoundFrame, 3f);
            group.Frame.enabled = false;

            Color colour = SlotIcon.ColourOf(FirstSlotOf(index));
            group.Colour = colour;
            RectTransform header = Child("Header", group.Root);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(12f, -GroupHeader - 2f);
            header.offsetMax = new Vector2(-10f, -2f);

            // What's on the header's right: the passive budget's sockets, or how many actives.
            float right = 0f;
            if (index == Passives)
            {
                group.Meter = new LevelMeter(header, MeterGem);
                group.Meter.Root.anchorMin = group.Meter.Root.anchorMax = new Vector2(1f, 0.5f);
                group.Meter.Root.pivot = new Vector2(1f, 0.5f);
                group.Meter.Root.anchoredPosition = Vector2.zero;
                right = group.Meter.Width + 8f;
            }
            else if (slots.Length > 1)
            {
                RectTransform count = Child("Count", header);
                Stretch(count);
                group.Count = AddText(count, Header, 20, MutedColour, TextAnchor.MiddleRight, "");
                AddShadow(group.Count.gameObject);
                right = 40f;
            }

            RectTransform title = Child("Title", header);
            Stretch(title);
            title.offsetMax = new Vector2(-right, 0f);
            group.Title = AddText(title, Header, 21, Color.Lerp(colour, Color.white, 0.2f), TextAnchor.MiddleLeft, GroupName(index));
            Shrink(group.Title, 21);
            AddShadow(group.Title.gameObject);

            RectTransform line = Child("Line", group.Root);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.offsetMin = new Vector2(10f, -GroupHeader - 4f);
            line.offsetMax = new Vector2(-10f, -GroupHeader - 2f);
            Image lineImage = line.gameObject.AddComponent<Image>();
            lineImage.raycastTarget = false;
            lineImage.color = WithAlpha(colour, 0.35f);

            RectTransform boxes = Child("Slots", group.Root);
            Stretch(boxes);
            boxes.offsetMin = new Vector2(GroupPad - StripBoxGap / 2f, GroupPad);
            boxes.offsetMax = new Vector2(-GroupPad + StripBoxGap / 2f, -GroupHeader - 8f);
            group.Boxes = new SlotBox[slots.Length];
            for (int i = 0; i < slots.Length; i++) group.Boxes[i] = MakeSlotBox(boxes, slots[i], i, slots.Length);
            return group;
        }

        private SlotBox MakeSlotBox(RectTransform parent, int slot, int index, int count)
        {
            var box = new SlotBox { Slot = slot };
            box.Root = Child("Slot" + slot, parent);
            box.Root.anchorMin = new Vector2((float)index / count, 0f);
            box.Root.anchorMax = new Vector2((float)(index + 1) / count, 1f);
            box.Root.offsetMin = new Vector2(StripBoxGap / 2f, 0f);
            box.Root.offsetMax = new Vector2(-StripBoxGap / 2f, 0f);
            box.Back = Sliced(box.Root, "Back", SpecialFx.RoundBox, 0f);
            box.Back.color = BoxColour;
            box.Frame = Sliced(box.Root, "Frame", SpecialFx.RoundFrame, 2f);
            box.Frame.enabled = false;

            // The pick, drawn the same way as on the card, in the room above its name.
            SpecialSlot which = (SpecialSlot)slot;
            box.Holder = Child("Icon", box.Root);
            box.Holder.anchorMin = box.Holder.anchorMax = new Vector2(0.5f, 1f);
            box.Holder.anchoredPosition = new Vector2(0f, -6f - StripIcon / 2f);
            box.Holder.sizeDelta = new Vector2(StripIcon, StripIcon);
            box.Icon = new SlotIcon(box.Holder, which, StripIcon * SlotIcon.SizeOf(which), Header);

            if (SpecialCatalog.KindFor(which) == SpecialKind.Active)
            {
                // The key that fires it in the kitchen (SKILL, SKILL 2), as a keycap on its corner;
                // a long one ("EMOTE (Y)") is just the slot's number on a narrow panel.
                string number = (index + 1).ToString();
                string key = index == 0 ? SpecialInput.NameFor(Player) : SpecialInput.Skill2NameFor(Player);
                string full = key ?? number;
                string brief = key != null && key.Length <= 3 ? key : number;
                box.KeyLong = KeyCap(box.Root, full);
                if (brief != full)
                {
                    box.KeyShort = KeyCap(box.Root, brief);
                    box.KeyShort.SetActive(false);
                }
            }

            RectTransform name = Child("Name", box.Root);
            name.anchorMin = new Vector2(0f, 0f);
            name.anchorMax = new Vector2(1f, 0f);
            name.pivot = new Vector2(0.5f, 0f);
            name.offsetMin = new Vector2(5f, 3f);
            name.offsetMax = new Vector2(-5f, 31f);
            box.Name = AddText(name, Header, 16, TitleColour, TextAnchor.MiddleCenter, "");
            Shrink(box.Name, 16);
            box.Name.lineSpacing = 0.85f;
            AddShadow(box.Name.gameObject);
            return box;
        }

        /// <summary>A small keycap with <paramref name="label"/> on a slot's top-left corner.</summary>
        private GameObject KeyCap(RectTransform parent, string label)
        {
            RectTransform cap = GameArt.AddIconRect(parent, null, 26f, label, Header, null);
            cap.anchorMin = cap.anchorMax = new Vector2(0f, 1f);
            cap.pivot = new Vector2(0f, 1f);
            cap.anchoredPosition = new Vector2(5f, -4f);
            return cap.gameObject;
        }

        /// <summary>Wraps a text and lets it shrink to fit its box.</summary>
        private static void Shrink(Text text, int size)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.resizeTextMinSize = 10;
        }

        /// <summary>The keys on the panel's bottom rim: the tab keys, SELECT and BACK.</summary>
        private RectTransform MakeLegend()
        {
            RectTransform legend = Child("Keys", _panel);
            legend.anchorMin = legend.anchorMax = new Vector2(0.5f, 0f);
            legend.anchoredPosition = new Vector2(0f, Pad + LegendHeight / 2f - 4f);
            legend.sizeDelta = new Vector2(900f, 40f);
            HorizontalLayoutGroup row = legend.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 8f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            // The directions aren't listed: moving with them is a given.
            GameArt.AddTabIcon(legend, Player, false, 36f, Header);
            GameArt.AddTabIcon(legend, Player, true, 36f, Header);
            AddLabel(legend, Lang.T("GROUPS", "NHÓM"));
            AddGap(legend, 26f);
            AddButton(legend, PlayerInputLookup.LogicalButtonID.UISelectNotStart, Lang.T("SELECT", "CHỌN"));
            AddLabel(legend, Lang.T("ADD / REMOVE", "THÊM / BỎ"));
            AddGap(legend, 26f);
            AddButton(legend, PlayerInputLookup.LogicalButtonID.UICancel, Lang.T("BACK", "QUAY LẠI"));
            AddLabel(legend, Lang.T("CLOSE", "ĐÓNG"));
            return legend;
        }

        /// <summary>Places a grid's tiles in rows, each category starting a new row under its header.</summary>
        private void LayoutTiles(Grid grid, float width)
        {
            RectTransform content = grid.Content;
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                if (child.name == "Section") Object.Destroy(child.gameObject);
            }
            List<Tile> tiles = grid.Tiles;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width - 8f + TileGap) / (TileWidth + TileGap)));
            float rowWidth = columns * TileWidth + (columns - 1) * TileGap;
            float left = (width - rowWidth) / 2f;
            float y = 4f;
            int row = -1, column = columns;
            int section = -2;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile tile = tiles[i];
                int category = tile.Special == Special.None ? -1 : SpecialCatalog.CategoryOf(tile.Special);
                if (category != section)
                {
                    // A new category: its header, then a fresh row.
                    if (section != -2) y += TileHeight + SectionGap;
                    section = category;
                    MakeSection(content, category, left, y, rowWidth);
                    y += SectionHeader;
                    row++;
                    column = 0;
                }
                else if (column >= columns)
                {
                    y += TileHeight + TileGap;
                    row++;
                    column = 0;
                }
                tile.Position = new Vector2(left + column * (TileWidth + TileGap) - width / 2f, y);
                tile.Row = row;
                PlaceTile(tile, 0f);
                tile.Shaking = false;
                column++;
            }
            grid.Width = width;
            // Room under the last row for the highlighted tile's grow, so the last row shows in full.
            grid.Height = tiles.Count > 0 ? y + TileHeight + 12f : 0f;
            content.sizeDelta = new Vector2(0f, grid.Height);
        }

        private void MakeSection(RectTransform content, int category, float left, float y, float width)
        {
            RectTransform header = Child("Section", content);
            // Headers are rebuilt on every layout, after the tiles: keep them behind the tiles.
            header.SetAsFirstSibling();
            header.anchorMin = header.anchorMax = new Vector2(0f, 1f);
            header.pivot = new Vector2(0f, 1f);
            header.anchoredPosition = new Vector2(left, -y);
            header.sizeDelta = new Vector2(width, SectionTitle);
            Color colour = category >= 0 ? SpecialFx.ColourOf(FirstOf(category)) : NoneColour;
            RectTransform bar = Child("Bar", header);
            bar.anchorMin = bar.anchorMax = new Vector2(0f, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(8f, 22f);
            Image barImage = bar.gameObject.AddComponent<Image>();
            barImage.raycastTarget = false;
            barImage.sprite = SpecialFx.RoundBox;
            barImage.type = Image.Type.Sliced;
            barImage.color = colour;
            RectTransform textRect = Child("Text", header);
            Stretch(textRect);
            textRect.offsetMin = new Vector2(18f, 0f);
            Text text = AddText(textRect, Header, 24, Color.Lerp(colour, Color.white, 0.45f), TextAnchor.MiddleLeft,
                category >= 0 ? SpecialCatalog.CategoryNames[category] : Lang.T("NO SPECIAL", "KHÔNG CÓ KỸ NĂNG"));
            AddShadow(text.gameObject);
            RectTransform line = Child("Line", header);
            line.anchorMin = new Vector2(0f, 0f);
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, 2f);
            Image lineImage = line.gameObject.AddComponent<Image>();
            lineImage.raycastTarget = false;
            lineImage.color = new Color(colour.r, colour.g, colour.b, 0.35f);
        }

        private static Special FirstOf(int category)
        {
            for (int n = 1; n <= SpecialCatalog.LastNumber; n++)
                if (SpecialCatalog.CategoryOf((Special)n) == category) return (Special)n;
            return Special.None;
        }

        /// <summary>
        /// A tile: its back, the icon on a disc (with a passive's level tag), and its name. The
        /// pick frame, tick and badge are only made once a tile first needs them.
        /// </summary>
        private Tile MakeTile(RectTransform content, Special special)
        {
            var tile = new Tile { Special = special };
            tile.Root = Child("Tile", content);
            tile.Root.anchorMin = tile.Root.anchorMax = new Vector2(0.5f, 1f);
            tile.Root.sizeDelta = new Vector2(TileWidth, TileHeight);
            tile.Group = tile.Root.gameObject.AddComponent<CanvasGroup>();
            tile.Group.interactable = false;
            tile.Group.blocksRaycasts = false;

            tile.Back = Sliced(tile.Root, "Back", SpecialFx.RoundBox, 0f);
            tile.Back.color = TileColour;

            RectTransform disc = Child("Disc", tile.Root);
            disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 1f);
            disc.anchoredPosition = new Vector2(0f, -8f - DiscSize / 2f);
            disc.sizeDelta = new Vector2(DiscSize, DiscSize);
            Image discImage = disc.gameObject.AddComponent<Image>();
            discImage.raycastTarget = false;
            discImage.sprite = SpecialFx.Disc;
            discImage.color = special == Special.None ? NoneColour : SpecialFx.ColourOf(special);
            Sprite icon = SpecialFx.IconOf(special);
            if (icon != null)
            {
                RectTransform picture = Child("Picture", disc);
                picture.sizeDelta = new Vector2(DiscSize * 0.9f, DiscSize * 0.9f);
                Image pictureImage = picture.gameObject.AddComponent<Image>();
                pictureImage.raycastTarget = false;
                pictureImage.preserveAspect = true;
                pictureImage.sprite = icon;
            }
            else
            {
                // No picture: two letters instead.
                RectTransform glyph = Child("Glyph", disc);
                glyph.sizeDelta = new Vector2(DiscSize, DiscSize);
                Text glyphText = AddText(glyph, Header, 26, Color.white, TextAnchor.MiddleCenter,
                    special == Special.None ? "-" : SpecialFx.Glyph(special));
                AddShadow(glyphText.gameObject);
            }

            // A passive's level: its gem tag on the bottom of the disc.
            int level = SpecialCatalog.LevelOf(special);
            if (level > 0) new LevelBadge(disc, new Vector2(0f, -DiscSize / 2f + 1f), 10f).Show(level);

            RectTransform name = Child("Name", tile.Root);
            name.anchorMin = name.anchorMax = new Vector2(0.5f, 0f);
            name.pivot = new Vector2(0.5f, 0f);
            name.anchoredPosition = new Vector2(0f, 5f);
            name.sizeDelta = new Vector2(TileWidth - 6f, NameHeight);
            SpecialInfo info = SpecialCatalog.Info(special);
            string value = info != null ? info.Name : Lang.T("NONE", "KHÔNG CÓ");
            Text nameText = AddText(name, Header, NameMax, TitleColour, TextAnchor.MiddleCenter, value);
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameText.lineSpacing = 0.85f;
            nameText.fontSize = NameSize(nameText, value);
            AddShadow(nameText.gameObject);
            PlaceTile(tile, 0f);
            return tile;
        }

        /// <summary>
        /// The biggest size (NameMax down to NameMin) at which a tile name fits its box without
        /// breaking a word, worked out once per name. Best fit did the same search on every tile
        /// every time a grid was built, at sizes the font then had to add to its atlas.
        /// </summary>
        private int NameSize(Text text, string name)
        {
            int size;
            if (string.IsNullOrEmpty(name)) return NameMax;
            if (s_nameSizes.TryGetValue(name, out size)) return size;
            size = NameMin;
            try
            {
                if (s_measure == null) s_measure = new TextGenerator();
                float room = TileWidth - 6f;
                TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(room, NameHeight));
                // As the canvas will draw it (a hidden grid's text can't see its canvas).
                settings.scaleFactor = _canvasScale;
                settings.generateOutOfBounds = true;
                string[] words = name.Split(' ');
                for (int candidate = NameMax; candidate >= NameMin; candidate--)
                {
                    settings.fontSize = candidate;
                    settings.horizontalOverflow = HorizontalWrapMode.Wrap;
                    if (s_measure.GetPreferredHeight(name, settings) / _canvasScale > NameHeight + 0.5f) continue;
                    settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                    bool fits = true;
                    foreach (string word in words)
                        if (s_measure.GetPreferredWidth(word, settings) / _canvasScale > room) fits = false;
                    if (!fits) continue;
                    size = candidate;
                    break;
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đo được tên kỹ năng: " + error.Message);
                size = 13;
            }
            s_nameSizes[name] = size;
            return size;
        }

        /// <summary>The pick's tick: a green disc on the tile's top-right corner.</summary>
        private static Image MakeCheck(RectTransform tile)
        {
            RectTransform disc = Child("Check", tile);
            disc.anchorMin = disc.anchorMax = new Vector2(1f, 1f);
            disc.anchoredPosition = new Vector2(-10f, -10f);
            disc.sizeDelta = new Vector2(24f, 24f);
            Image back = disc.gameObject.AddComponent<Image>();
            back.raycastTarget = false;
            back.sprite = SpecialFx.Disc;
            back.color = CurrentColour;
            RectTransform mark = Child("Mark", disc);
            mark.sizeDelta = new Vector2(20f, 20f);
            Image markImage = mark.gameObject.AddComponent<Image>();
            markImage.raycastTarget = false;
            markImage.sprite = CheckMark;
            markImage.color = InkColour;
            return back;
        }

        /// <summary>TAKEN / CLASH / NEEDS n, or an active's key, on the tile's top edge.</summary>
        private void MakeBadge(Tile tile)
        {
            RectTransform badge = Child("Badge", tile.Root);
            badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 1f);
            badge.anchoredPosition = new Vector2(0f, -2f);
            badge.sizeDelta = new Vector2(TileWidth - 14f, 20f);
            tile.BadgeBack = badge.gameObject.AddComponent<Image>();
            tile.BadgeBack.raycastTarget = false;
            tile.BadgeBack.sprite = SpecialFx.RoundBox;
            tile.BadgeBack.type = Image.Type.Sliced;
            RectTransform badgeText = Child("Text", badge);
            Stretch(badgeText);
            tile.Badge = AddText(badgeText, Header, 13, InkColour, TextAnchor.MiddleCenter, "");
        }

        /// <summary>A tick, white so it takes any colour; made once.</summary>
        private static Sprite CheckMark
        {
            get
            {
                if (s_check != null) return s_check;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float px = (x + 0.5f) / size, py = (y + 0.5f) / size;
                        float d = Mathf.Min(Segment(px, py, 0.2f, 0.52f, 0.42f, 0.28f), Segment(px, py, 0.42f, 0.28f, 0.82f, 0.74f));
                        float alpha = Mathf.Clamp01((0.09f - d) * size);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                s_check = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
                s_check.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s_check;
            }
        }

        /// <summary>Distance from a point to a line segment.</summary>
        private static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy));
            float dx = px - ax - vx * t, dy = py - ay - vy * t;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // --- small helpers ------------------------------------------------------------------------

        private Font Header
        {
            get { return _art != null ? _art.Header : SpecialFx.Font; }
        }

        private Font Body
        {
            get { return _art != null ? _art.Body : SpecialFx.BodyFont; }
        }

        private Text FootText(RectTransform foot, string name, int size, Color colour, float top, float height, Font font)
        {
            RectTransform rect = Child(name, foot);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(160f, -top - height);
            rect.offsetMax = new Vector2(-20f, -top);
            Text text = AddText(rect, font, size, colour, TextAnchor.UpperLeft, "");
            AddShadow(text.gameObject);
            return text;
        }

        private void AddButton(RectTransform row, PlayerInputLookup.LogicalButtonID id, string fallback)
        {
            GameArt.AddButtonIcon(row, id, Player, 36f, fallback, Header);
        }

        private void AddLabel(RectTransform row, string value)
        {
            RectTransform rect = Child("Label", row);
            Text text = AddText(rect, Header, 24, TitleColour, TextAnchor.MiddleCenter, value);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            AddShadow(text.gameObject);
        }

        private static void AddGap(RectTransform row, float width)
        {
            LayoutElement layout = Child("Gap", row).gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = 1f;
        }

        private static Image Sliced(RectTransform parent, string name, Sprite sprite, float grow)
        {
            RectTransform rect = Child(name, parent);
            Stretch(rect);
            rect.offsetMin = new Vector2(-grow, -grow);
            rect.offsetMax = new Vector2(grow, grow);
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            return image;
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Text AddText(RectTransform rect, Font font, int size, Color colour, TextAnchor alignment, string value)
        {
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            return text;
        }

        private static void AddShadow(GameObject target)
        {
            Shadow shadow = target.AddComponent<Shadow>();
            shadow.effectColor = ShadowColour;
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static Color WithAlpha(Color colour, float alpha)
        {
            colour.a = alpha;
            return colour;
        }

        /// <summary>A quick grow-and-settle, <paramref name="amount"/> bigger at the peak.</summary>
        private static Vector3 Punch(float age, float amount)
        {
            const float seconds = 0.18f;
            if (age < 0f || age >= seconds) return Vector3.one;
            float s = 1f + amount * Mathf.Sin(Mathf.PI * age / seconds);
            return new Vector3(s, s, 1f);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
