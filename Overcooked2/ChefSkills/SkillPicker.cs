using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The special picker: CHOOSE SKILLS on a card (or a click on one of the card's special icons)
    /// opens it. Along the top are the three groups of picks, ACTIVES (two slots), PASSIVES (three,
    /// with the level budget as gem sockets) and QUIRK (one), each slot drawn in its own style
    /// (see <see cref="SlotIcon"/>); under them, every choice for the group in focus is a tile
    /// (icon and name) in a grid, grouped by category under headers; a strip at the bottom tells
    /// what the highlighted one does and whether it can be picked (one per kitchen and taken, too
    /// heavy, the group full, or clashing with another pick), and under it the keys.
    ///
    /// A group is picked as a whole, not slot by slot: in the grid, SELECT on a tile adds it to the
    /// group's first free slot, and SELECT on one already picked takes it out (the rest move up),
    /// so both actives or all three passives are chosen without leaving the grid. The quirk is a
    /// single choice: SELECT swaps it. On the groups, LEFT / RIGHT move between them, DOWN or
    /// SELECT goes into the grid, BACK closes. In the grid, the directions move (UP from the top
    /// row goes back to the groups), BACK goes back to the groups. The mouse can point, click a
    /// group or a tile, and scroll; a right click closes.
    ///
    /// One per local player. With one player on this machine it opens as a dialog over the dimmed
    /// screen; with several, each player's picker stays in their own lane of the screen, over their
    /// own card, so the others can keep choosing while it is open. Built on the skill screen's
    /// canvas with the game's dialog art, like the rest of the screen.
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

        // The groups along the top, left to right.
        internal const int Actives = 0, Passives = 1, Quirks = 2, GroupCount = 3;

        private static readonly List<SkillPicker> s_open = new List<SkillPicker>();
        private static GameObject s_dim;
        private static bool s_padNoticeLogged;

        private sealed class Tile
        {
            public Special Special;
            public RectTransform Root;
            public Image Back, Frame, Disc, Picture;
            public Text Glyph, Name, Badge;
            public Image BadgeBack;
            public CanvasGroup Group;
            public Vector2 Position; // top-left in content space (y down, positive)
            public int Row;
        }

        /// <summary>One slot in a group along the top: the pick in the slot's style, and its name.</summary>
        private sealed class SlotBox
        {
            public int Slot;
            public RectTransform Root;
            public Image Back, Frame;
            public SlotIcon Icon;
            public Text Name;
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
        }

        internal readonly PlayerInputLookup.Player Player;
        /// <summary>The player plays alone with two chefs: a quirk then applies to both.</summary>
        internal bool Solo;
        private readonly GameArt _art;
        private readonly RectTransform _panel, _viewport, _content;
        private readonly Sprite _panelSprite;
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly GroupBox[] _groups;
        private readonly RectTransform _stripLegend, _gridLegend;
        private readonly Image _footIcon, _footDisc;
        private readonly LevelBadge _footLevel;
        private readonly Text _footGlyph, _footName, _footTag, _footText, _footStatus;
        private readonly Text _titleText, _ownerText;
        private bool _narrow;
        private readonly float _openedAt;
        // The group in focus, and whether the grid (rather than the groups along the top) has the focus.
        private int _group;
        private bool _inGrid;
        private int _cursor;
        private float _scroll, _scrollTarget, _contentHeight;
        private float _shownWidth = -1f;
        private Vector3 _lastMouse;
        // The mouse only points and clicks once it has really moved (or opened the picker): a
        // resting or jittering pointer, or a controller set up to also click, never takes over.
        private bool _mouseMode;
        private Vector3 _mouseAnchor;
        private readonly SpecialInput.PadNav _pad;
        private float _deniedAt = -10f;
        private int _deniedTile = -1;
        // The part of the screen this picker keeps to, when several players share the screen.
        private bool _hasLane;
        private float _laneLeft, _laneRight;

        private SkillPicker(Transform canvas, GameArt art, PlayerInputLookup.Player player, string owner, SpecialSlot slot,
            int[] loadout, bool shared)
        {
            Player = player;
            _group = GroupOf(slot);
            _art = art;
            _openedAt = Time.unscaledTime;
            _lastMouse = Input.mousePosition;
            _mouseAnchor = _lastMouse;
            _pad = new SpecialInput.PadNav(player);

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
            if (!string.IsNullOrEmpty(owner))
            {
                // Its own object: a GameObject can hold only one Text.
                RectTransform ownerRect = Child("Owner", title);
                Stretch(ownerRect);
                _ownerText = AddText(ownerRect, Header, 30, MutedColour, TextAnchor.MiddleRight, owner);
                AddShadow(_ownerText.gameObject);
            }

            // The groups, side by side under the header, each as wide as its share of the slots.
            // They keep half a gap in from their share of the row, so the row is widened by that
            // much either side.
            RectTransform strip = Child("Groups", _panel);
            strip.anchorMin = new Vector2(0f, 1f);
            strip.anchorMax = new Vector2(1f, 1f);
            strip.pivot = new Vector2(0.5f, 1f);
            strip.offsetMin = new Vector2(SidePad - GroupGap / 2f, -Pad - HeaderHeight - StripHeight);
            strip.offsetMax = new Vector2(-SidePad + GroupGap / 2f, -Pad - HeaderHeight);
            _groups = new GroupBox[GroupCount];
            int before = 0;
            for (int g = 0; g < GroupCount; g++)
            {
                _groups[g] = MakeGroup(strip, g, before, SpecialCatalog.SlotCount);
                before += SlotsOf(g).Length;
            }

            // The grid, scrolled inside a masked viewport.
            _viewport = Child("Grid", _panel);
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(SidePad - 6f, Pad + LegendHeight + FooterHeight);
            _viewport.offsetMax = new Vector2(-SidePad + 6f, -Pad - HeaderHeight - StripHeight - StripGap);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Child("Content", _viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = Vector2.zero;
            BuildTiles(loadout);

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

            // The keys, inside the panel under the details: one set for the slots, one for the grid.
            _stripLegend = MakeLegend(true);
            _gridLegend = MakeLegend(false);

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
        /// out); the picker stays open. Returned: went back from the grid to the groups.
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
            bool[] pad = _pad.Poll();
            // The press that opened it.
            if (Time.unscaledTime - _openedAt < 0.05f) return Outcome.None;

            var game = new[]
            {
                up.JustPressed(), down.JustPressed(), left.JustPressed(), right.JustPressed(), select.JustPressed(),
                cancel.JustPressed(),
            };
            for (int i = 0; i < game.Length && i < pad.Length; i++)
            {
                if (pad[i] && !game[i] && !s_padNoticeLogged)
                {
                    s_padNoticeLogged = true;
                    Plugin.Log.LogInfo("Bảng chọn kỹ năng: nút menu của tay cầm không tới được (nơi khác đã dùng); đọc thẳng từ tay cầm.");
                }
                game[i] |= pad[i];
            }
            bool goUp = game[SpecialInput.PadNav.Up], goDown = game[SpecialInput.PadNav.Down];
            bool goLeft = game[SpecialInput.PadNav.Left], goRight = game[SpecialInput.PadNav.Right];
            bool choose = game[SpecialInput.PadNav.Select];
            bool back = game[SpecialInput.PadNav.Cancel];

            if (back)
            {
                if (!_inGrid) return Outcome.Closed;
                _inGrid = false;
                return Outcome.Returned;
            }

            int before = _cursor;
            int groupBefore = _group;
            bool gridBefore = _inGrid;
            bool pick = false;
            if (!_inGrid)
            {
                // On the groups: LEFT / RIGHT pick the group, DOWN or SELECT go into its choices.
                if (goLeft) SetGroup((_group + GroupCount - 1) % GroupCount, loadout);
                if (goRight) SetGroup((_group + 1) % GroupCount, loadout);
                if (goDown || choose) EnterGrid(loadout);
            }
            else
            {
                if (goLeft) MoveFlat(-1);
                if (goRight) MoveFlat(1);
                if (goUp)
                {
                    // From the top row, back up to the groups.
                    if (_tiles[_cursor].Row == 0) _inGrid = false;
                    else MoveRow(-1);
                }
                if (goDown) MoveRow(1);
                pick = choose;
            }

            // The mouse: once it has moved (or it opened the picker), pointing at a tile moves the
            // highlight, a click on a group puts it in focus, a click on a tile picks it (or takes
            // it out), and a right click or a click outside closes. Keys and buttons hand control
            // back until it moves again. The wheel always scrolls.
            Vector3 mouse = Input.mousePosition;
            bool keyed = goUp || goDown || goLeft || goRight || choose;
            if (keyed)
            {
                _mouseMode = false;
                _mouseAnchor = mouse;
            }
            else if (!_mouseMode && (mouse - _mouseAnchor).sqrMagnitude > 144f) _mouseMode = true;
            bool mouseMoved = (mouse - _lastMouse).sqrMagnitude > 4f;
            _lastMouse = mouse;
            bool inPanel = RectTransformUtility.RectangleContainsScreenPoint(_panel, mouse, null);
            if (_mouseMode && !keyed)
            {
                int under = TileUnder(mouse);
                int group = GroupUnder(mouse);
                if (under >= 0 && mouseMoved)
                {
                    _cursor = under;
                    _inGrid = true;
                }
                if (Input.GetMouseButtonDown(0))
                {
                    if (group >= 0)
                    {
                        SetGroup(group, loadout);
                        _inGrid = false;
                    }
                    else if (under >= 0)
                    {
                        _cursor = under;
                        _inGrid = true;
                        pick = true;
                    }
                    else if (!inPanel && s_open.Count == 1) return Outcome.Closed;
                }
                if (Input.GetMouseButtonDown(1) && inPanel) return Outcome.Closed;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && inPanel) _scrollTarget = Mathf.Clamp(_scrollTarget - wheel * 90f, 0f, MaxScroll());

            if (_cursor != before) ScrollToCursor(false);

            if (pick && _cursor < _tiles.Count)
            {
                Special candidate = _tiles[_cursor].Special;
                int target;
                Outcome outcome = Choose(loadout, _group, candidate, taken, out target);
                if (outcome == Outcome.Refused)
                {
                    _deniedAt = Time.unscaledTime;
                    _deniedTile = _cursor;
                }
                else if (target >= 0)
                {
                    // Added: the grid keeps the focus, so the group's other picks can be made straight away.
                    _groups[_group].Boxes[BoxIndexOf(target)].PunchAt = Time.unscaledTime;
                    picked = candidate;
                }
                else _groups[_group].PunchAt = Time.unscaledTime;
                return outcome;
            }
            return _cursor != before || _group != groupBefore || _inGrid != gridBefore ? Outcome.Moved : Outcome.None;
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
                : group == Quirks ? Lang.T("CHOOSE A QUIRK", "CHỌN MỘT TẬT") : Lang.T("CHOOSE YOUR PASSIVES", "CHỌN KỸ NĂNG BỊ ĐỘNG");
        }

        private static string GroupName(int group)
        {
            return group == Actives ? Lang.T("ACTIVES", "CHỦ ĐỘNG")
                : group == Passives ? Lang.T("PASSIVES", "BỊ ĐỘNG") : SpecialCatalog.SlotNames[(int)SpecialSlot.Quirk];
        }

        /// <summary>Puts another group in focus: the grid then shows that group's choices.</summary>
        private void SetGroup(int group, int[] loadout)
        {
            if (group == _group) return;
            _group = group;
            _titleText.text = TitleFor(group);
            _groups[group].PunchAt = Time.unscaledTime;
            BuildTiles(loadout);
        }

        /// <summary>Into the grid, on the group's first pick.</summary>
        private void EnterGrid(int[] loadout)
        {
            // A group with nothing to choose (every choice turned off) has no grid to go into.
            if (_tiles.Count == 0) return;
            _inGrid = true;
            _cursor = FirstPickedTile(loadout);
            ScrollToCursor(false);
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

        private void MoveFlat(int step)
        {
            _cursor = (_cursor + step + _tiles.Count) % _tiles.Count;
        }

        /// <summary>Up/down: the tile in the row above/below nearest the current one's column.</summary>
        private void MoveRow(int step)
        {
            Tile here = _tiles[_cursor];
            int lastRow = _tiles[_tiles.Count - 1].Row;
            int target = here.Row + step;
            if (target < 0) target = lastRow;
            if (target > lastRow) target = 0;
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

        private float MaxScroll()
        {
            return Mathf.Max(0f, _contentHeight - _viewport.rect.height);
        }

        private void ScrollToCursor(bool instant)
        {
            if (_tiles.Count == 0 || _viewport == null) return;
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
            FitLegend(_inGrid ? _gridLegend : _stripLegend);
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
            float width = _viewport.rect.width;
            if (width > 1f && Mathf.Abs(width - _shownWidth) > 0.5f)
            {
                _shownWidth = width;
                Fit(_panel.sizeDelta.x < NarrowWidth);
                LayoutTiles(width);
                ScrollToCursor(true);
            }

            // Opens with a little pop, like the game's dialogs.
            float open = Mathf.Clamp01((now - _openedAt) / 0.22f);
            float scale = Mathf.LerpUnclamped(0.9f, 1f, EaseOutBack(open));
            _panel.localScale = new Vector3(scale, scale, 1f);

            _scroll = Mathf.Lerp(_scroll, _scrollTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));
            _content.anchoredPosition = new Vector2(0f, _scroll);

            if (_stripLegend.gameObject.activeSelf == _inGrid || _gridLegend.gameObject.activeSelf != _inGrid)
            {
                _stripLegend.gameObject.SetActive(!_inGrid);
                _gridLegend.gameObject.SetActive(_inGrid);
                FitLegend(_inGrid ? _gridLegend : _stripLegend);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5f);
            float denied = now - _deniedAt;
            Special cursorSpecial = _inGrid && _cursor < _tiles.Count ? _tiles[_cursor].Special : Special.None;
            int target = TargetSlot(loadout);
            int holding = SlotHolding(loadout, cursorSpecial);
            bool cursorFits = holding < 0 && Allowed(cursorSpecial, loadout, taken, target);

            for (int g = 0; g < _groups.Length; g++)
            {
                GroupBox group = _groups[g];
                bool focus = g == _group;
                group.Back.color = focus ? Color.Lerp(GroupColour, TileCursorColour, 0.45f) : GroupColour;
                group.Frame.enabled = focus;
                // Bright and pulsing while the groups have the focus; steady while its grid has it.
                group.Frame.color = focus && !_inGrid ? Color.Lerp(CursorFrame, Color.white, 0.35f * pulse) : WithAlpha(CursorFrame, 0.6f);
                float grow = focus && !_inGrid ? 1.02f : 1f;
                group.Root.localScale = Punch(now - group.PunchAt, 0.05f) * grow;

                int count = PickedIn(loadout, g);
                if (group.Count != null)
                {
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
                    if (box.Shown != pickHere)
                    {
                        if (box.Shown != -1) box.PunchAt = now;
                        box.Shown = pickHere;
                        ShowBox(box, (Special)pickHere);
                    }
                    // In the grid, the slot the highlighted tile would go into (or comes out of) is marked.
                    bool into = focus && _inGrid && cursorSpecial != Special.None &&
                                (box.Slot == holding || (holding < 0 && cursorFits && box.Slot == target));
                    box.Frame.enabled = into;
                    if (into) box.Frame.color = box.Slot == holding ? WithAlpha(BlockedColour, 0.5f + 0.5f * pulse)
                        : WithAlpha(CurrentColour, 0.45f + 0.55f * pulse);
                    box.Root.localScale = Punch(now - box.PunchAt, 0.1f);
                }
            }

            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile tile = _tiles[i];
                bool cursor = _inGrid && i == _cursor;
                int mineAt = SlotHolding(loadout, tile.Special);
                bool mine = mineAt >= 0;
                bool isTaken = taken != null && taken.Contains(tile.Special);
                bool allowed = mine || Allowed(tile.Special, loadout, taken, target);

                tile.Group.alpha = allowed ? 1f : 0.42f;
                tile.Back.color = cursor ? TileCursorColour : mine ? Color.Lerp(TileColour, CurrentColour, 0.16f) : TileColour;
                tile.Frame.enabled = cursor || mine;
                tile.Frame.color = cursor ? Color.Lerp(CursorFrame, Color.white, 0.35f * pulse) : CurrentColour;

                float shake = 0f;
                if (i == _deniedTile && denied < 0.35f) shake = Mathf.Sin(denied / 0.35f * Mathf.PI * 6f) * 6f * (1f - denied / 0.35f);
                float grow = cursor ? 1.08f : 1f;
                tile.Root.localScale = new Vector3(grow, grow, 1f);
                tile.Root.anchoredPosition = new Vector2(tile.Position.x + TileWidth / 2f + shake, -tile.Position.y - TileHeight / 2f);

                // An active says which of the two it is (the SKILL KEY uses ACTIVE 1).
                string badge = mine ? (_group == Actives ? SpecialCatalog.SlotNames[mineAt] : Lang.T("PICKED", "ĐÃ CHỌN"))
                    : isTaken ? Lang.T("TAKEN", "ĐÃ BỊ LẤY")
                    : LevelQuirks.Off(tile.Special) ? Lang.T("NOT HERE", "KHÔNG DÙNG")
                    : target < 0 ? null
                    : !allowed && SpecialCatalog.OverBudget(loadout, (SpecialSlot)target, tile.Special) ? Lang.F("NEEDS {0}", "CẦN {0}", SpecialCatalog.LevelOf(tile.Special))
                    : !allowed ? Lang.T("CLASH", "KỴ NHAU") : null;
                tile.BadgeBack.gameObject.SetActive(badge != null);
                if (badge != null)
                {
                    tile.Badge.text = badge;
                    tile.BadgeBack.color = mine ? CurrentColour : BlockedColour;
                }
            }
            ShowDetails(cursorSpecial, loadout, taken, target, now);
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
        /// The details strip: in the grid, the highlighted tile and whether it can be picked; on
        /// the groups, the focused group and what is in it.
        /// </summary>
        private void ShowDetails(Special special, int[] loadout, HashSet<Special> taken, int target, float now)
        {
            if (!_inGrid)
            {
                ShowGroupDetails(loadout);
                return;
            }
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
            else if (SlotHolding(loadout, special) >= 0) status = Lang.T("YOUR CURRENT PICK: SELECT AGAIN TO REMOVE IT", "ĐANG CHỌN: SELECT LẦN NỮA ĐỂ BỎ");
            else if (taken != null && taken.Contains(special))
            {
                status = Lang.T("ANOTHER PLAYER HAS IT: ONE PER KITCHEN", "NGƯỜI KHÁC ĐÃ CHỌN: MỖI BẾP MỘT NGƯỜI");
                colour = BlockedColour;
            }
            else if (target < 0)
            {
                status = _group == Actives
                    ? Lang.T("BOTH ACTIVES PICKED: SELECT ONE OF THEM TO REMOVE IT", "ĐÃ ĐỦ HAI KỸ NĂNG CHỦ ĐỘNG: SELECT VÀO MỘT CÁI ĐỂ BỎ")
                    : Lang.T("ALL THREE PASSIVES PICKED: SELECT ONE OF THEM TO REMOVE IT", "ĐÃ ĐỦ BA KỸ NĂNG BỊ ĐỘNG: SELECT VÀO MỘT CÁI ĐỂ BỎ");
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
                status = Lang.F("NEEDS {0} LEVELS, {1} LEFT (PASSIVES ADD UP TO {2})", "CẦN {0} CẤP, CÒN {1} (CẤP BỊ ĐỘNG CỘNG LẠI TỐI ĐA {2})",
                    SpecialCatalog.LevelOf(special), left, SpecialCatalog.PassiveBudget);
                colour = BlockedColour;
            }
            else if (!SpecialCatalog.Fits(loadout, (SpecialSlot)target, special))
            {
                Special with = SpecialCatalog.ClashWith(loadout, (SpecialSlot)target, special);
                status = with != Special.None ? Lang.F("CAN'T GO WITH {0} (YOUR OTHER PICK)", "KỴ VỚI {0} (LỰA CHỌN KHÁC CỦA BẠN)", SpecialCatalog.NameOf(with)) : Lang.T("NOT AVAILABLE HERE", "KHÔNG DÙNG ĐƯỢC Ở ĐÂY");
                colour = BlockedColour;
            }
            else
            {
                status = _group == Actives ? Lang.F("SELECT TO ADD AS {0}", "SELECT ĐỂ THÊM LÀM {0}", SpecialCatalog.SlotNames[target])
                    : _group == Quirks && current != Special.None ? Lang.F("SELECT TO SWAP {0} FOR IT", "SELECT ĐỂ ĐỔI {0} LẤY TẬT NÀY", SpecialCatalog.NameOf(current))
                    : _group == Quirks ? Lang.T("SELECT TO PICK", "SELECT ĐỂ CHỌN")
                    : Lang.T("SELECT TO ADD", "SELECT ĐỂ THÊM");
                colour = MutedColour;
            }
            float denied = now - _deniedAt;
            if (denied < 0.4f) colour = Color.Lerp(BlockedColour, Color.white, 0.5f * Mathf.Sin(denied / 0.4f * Mathf.PI));
            _footStatus.text = status;
            _footStatus.color = colour;
        }

        /// <summary>On the groups: the group's name, what is in it, and what it is for.</summary>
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
            if (first == Special.None) _footGlyph.text = "+";
            _footLevel.Show(0);
            _footName.text = GroupName(_group) + (slots.Length > 1 ? "  " + names.Count + "/" + slots.Length : "");
            _footTag.text = names.Count > 0 ? string.Join("  +  ", names.ToArray())
                : _group == Actives ? Lang.T("NO ACTIVE", "KHÔNG CHỦ ĐỘNG") : _group == Quirks ? Lang.T("NO QUIRK", "KHÔNG TẬT") : Lang.T("NO PASSIVE", "KHÔNG BỊ ĐỘNG");
            if (_group == Passives)
                _footTag.text += "  -  " + Lang.F("LEVELS {0}/{1}", "CẤP {0}/{1}", SpecialCatalog.PassiveLevels(loadout, -1), SpecialCatalog.PassiveBudget);
            _footText.text = SpecialCatalog.SlotHelp[(int)FirstSlotOf(_group)];
            _footStatus.text = names.Count == 0 ? Lang.T("EMPTY: SELECT TO CHOOSE ONE", "ĐANG TRỐNG: SELECT ĐỂ CHỌN")
                : Lang.T("SELECT TO CHANGE", "SELECT ĐỂ ĐỔI");
            _footStatus.color = MutedColour;
        }

        private string TagFor(Special special, SpecialInfo info)
        {
            if (info == null) return _group == Actives ? Lang.T("NO ACTIVE", "KHÔNG CHỦ ĐỘNG") : _group == Quirks ? Lang.T("NO QUIRK", "KHÔNG TẬT") : Lang.T("NO PASSIVE", "KHÔNG BỊ ĐỘNG");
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

        /// <summary>The focused group's choices as tiles (the highlight on its first pick).</summary>
        private void BuildTiles(int[] loadout)
        {
            foreach (Tile old in _tiles)
                if (old.Root != null) Object.Destroy(old.Root.gameObject);
            _tiles.Clear();
            // No "none" tile: SELECT on a pick takes it out instead.
            foreach (Special choice in SpecialCatalog.Choices(FirstSlotOf(_group)))
            {
                if (choice == Special.None) continue;
                // Chef's Road: each chef sees only the specials they have unlocked.
                if (!RoadHooks.Allows(Player, choice)) continue;
                _tiles.Add(MakeTile(choice));
            }
            _cursor = FirstPickedTile(loadout);
            _deniedTile = -1;
            _scroll = _scrollTarget = 0f;
            float width = _viewport.rect.width;
            if (width > 1f)
            {
                _shownWidth = width;
                LayoutTiles(width);
                ScrollToCursor(true);
            }
            else _shownWidth = -1f;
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
            group.Root = Child("Group" + index, strip);
            group.Root.anchorMin = new Vector2((float)before / total, 0f);
            group.Root.anchorMax = new Vector2((float)(before + slots.Length) / total, 1f);
            group.Root.offsetMin = new Vector2(GroupGap / 2f, 0f);
            group.Root.offsetMax = new Vector2(-GroupGap / 2f, 0f);
            group.Back = Sliced(group.Root, "Back", SpecialFx.RoundBox, 0f);
            group.Back.color = GroupColour;
            group.Frame = Sliced(group.Root, "Frame", SpecialFx.RoundFrame, 3f);
            group.Frame.enabled = false;

            Color colour = SlotIcon.ColourOf(FirstSlotOf(index));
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

            SpecialSlot which = (SpecialSlot)slot;
            if (SpecialCatalog.KindFor(which) == SpecialKind.Active)
            {
                // Which active it is: the SKILL KEY uses the first.
                RectTransform number = Child("Number", box.Root);
                number.anchorMin = number.anchorMax = new Vector2(0f, 1f);
                number.pivot = new Vector2(0f, 1f);
                number.anchoredPosition = new Vector2(8f, -3f);
                number.sizeDelta = new Vector2(24f, 24f);
                Text text = AddText(number, Header, 20, SlotIcon.ActiveColour, TextAnchor.UpperLeft, (index + 1).ToString());
                AddShadow(text.gameObject);
            }

            // The pick, drawn the same way as on the card, in the room above its name.
            RectTransform holder = Child("Icon", box.Root);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
            holder.anchoredPosition = new Vector2(0f, -6f - StripIcon / 2f);
            holder.sizeDelta = new Vector2(StripIcon, StripIcon);
            box.Icon = new SlotIcon(holder, which, StripIcon * SlotIcon.SizeOf(which), Header);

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

        /// <summary>Wraps a text and lets it shrink to fit its box.</summary>
        private static void Shrink(Text text, int size)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.resizeTextMinSize = 10;
        }

        /// <summary>The keys on the panel's bottom rim, for the slots or for the grid.</summary>
        private RectTransform MakeLegend(bool slots)
        {
            RectTransform legend = Child(slots ? "SlotKeys" : "PickKeys", _panel);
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
            AddButton(legend, PlayerInputLookup.LogicalButtonID.UISelectNotStart, "SELECT");
            AddLabel(legend, slots ? Lang.T("CHOOSE", "CHỌN") : Lang.T("ADD / REMOVE", "THÊM / BỎ"));
            AddGap(legend, 26f);
            AddButton(legend, PlayerInputLookup.LogicalButtonID.UICancel, "BACK");
            AddLabel(legend, slots ? Lang.T("CLOSE", "ĐÓNG") : Lang.T("BACK", "QUAY LẠI"));
            legend.gameObject.SetActive(slots);
            return legend;
        }

        /// <summary>Places the tiles in rows, each category starting a new row under its header.</summary>
        private void LayoutTiles(float width)
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Transform child = _content.GetChild(i);
                if (child.name == "Section") Object.Destroy(child.gameObject);
            }
            int columns = Mathf.Max(1, Mathf.FloorToInt((width - 8f + TileGap) / (TileWidth + TileGap)));
            float rowWidth = columns * TileWidth + (columns - 1) * TileGap;
            float left = (width - rowWidth) / 2f;
            float y = 4f;
            int row = -1, column = columns;
            int section = -2;
            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile tile = _tiles[i];
                int category = tile.Special == Special.None ? -1 : SpecialCatalog.CategoryOf(tile.Special);
                if (category != section)
                {
                    // A new category: its header, then a fresh row.
                    if (section != -2) y += TileHeight + SectionGap;
                    section = category;
                    MakeSection(category, left, y, rowWidth);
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
                column++;
            }
            _contentHeight = y + TileHeight + 8f;
            _content.sizeDelta = new Vector2(0f, _contentHeight);
        }

        private void MakeSection(int category, float left, float y, float width)
        {
            RectTransform header = Child("Section", _content);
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

        private Tile MakeTile(Special special)
        {
            var tile = new Tile { Special = special };
            tile.Root = Child("Tile", _content);
            tile.Root.anchorMin = tile.Root.anchorMax = new Vector2(0.5f, 1f);
            tile.Root.sizeDelta = new Vector2(TileWidth, TileHeight);
            tile.Group = tile.Root.gameObject.AddComponent<CanvasGroup>();
            tile.Group.interactable = false;
            tile.Group.blocksRaycasts = false;

            tile.Back = Sliced(tile.Root, "Back", SpecialFx.RoundBox, 0f);
            tile.Frame = Sliced(tile.Root, "Frame", SpecialFx.RoundFrame, 3f);
            tile.Frame.enabled = false;

            RectTransform disc = Child("Disc", tile.Root);
            disc.anchorMin = disc.anchorMax = new Vector2(0.5f, 1f);
            disc.anchoredPosition = new Vector2(0f, -8f - DiscSize / 2f);
            disc.sizeDelta = new Vector2(DiscSize, DiscSize);
            tile.Disc = disc.gameObject.AddComponent<Image>();
            tile.Disc.raycastTarget = false;
            tile.Disc.sprite = SpecialFx.Disc;
            tile.Disc.color = special == Special.None ? NoneColour : SpecialFx.ColourOf(special);
            RectTransform picture = Child("Picture", disc);
            picture.sizeDelta = new Vector2(DiscSize * 0.9f, DiscSize * 0.9f);
            tile.Picture = picture.gameObject.AddComponent<Image>();
            tile.Picture.raycastTarget = false;
            tile.Picture.preserveAspect = true;
            RectTransform glyph = Child("Glyph", disc);
            glyph.sizeDelta = new Vector2(DiscSize, DiscSize);
            tile.Glyph = AddText(glyph, Header, 26, Color.white, TextAnchor.MiddleCenter, "");
            AddShadow(tile.Glyph.gameObject);
            SpecialFx.ShowIcon(tile.Picture, tile.Glyph, special);
            if (special == Special.None) tile.Glyph.text = "-";

            // A passive's level: its gem tag on the bottom of the disc.
            int level = SpecialCatalog.LevelOf(special);
            if (level > 0) new LevelBadge(disc, new Vector2(0f, -DiscSize / 2f + 1f), 10f).Show(level);

            RectTransform name = Child("Name", tile.Root);
            name.anchorMin = name.anchorMax = new Vector2(0.5f, 0f);
            name.pivot = new Vector2(0.5f, 0f);
            name.anchoredPosition = new Vector2(0f, 5f);
            name.sizeDelta = new Vector2(TileWidth - 6f, 36f);
            SpecialInfo info = SpecialCatalog.Info(special);
            tile.Name = AddText(name, Header, 15, TitleColour, TextAnchor.MiddleCenter, info != null ? info.Name : Lang.T("NONE", "KHÔNG CÓ"));
            tile.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            tile.Name.resizeTextForBestFit = true;
            tile.Name.resizeTextMaxSize = 15;
            tile.Name.resizeTextMinSize = 10;
            tile.Name.lineSpacing = 0.85f;
            AddShadow(tile.Name.gameObject);

            // CURRENT / TAKEN / CLASH, on the tile's top edge.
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
            tile.Badge = AddText(badgeText, Header, 13, new Color(0.08f, 0.08f, 0.1f, 1f), TextAnchor.MiddleCenter, "");
            badge.gameObject.SetActive(false);
            return tile;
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
