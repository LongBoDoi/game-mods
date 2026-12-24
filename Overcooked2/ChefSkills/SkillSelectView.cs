using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The skill-select screen: the game's dimmed dialog overlay and large dialog panel with its
    /// blue header plate, one taped card per player in the game (the player's chef character in their colour,
    /// every skill as a row of level pips, red to the left and green to the right, with what the
    /// level changes, the points still to spend and a READY! badge), a ready-count tag and the
    /// game's control legend bar with real button icons. Local players' cards highlight the skill
    /// being changed, with the player's coloured chef-select arrows; other machines' cards show
    /// those players' builds as they change them. Built on its own overlay canvas, so none of the
    /// game's menu logic is copied or disturbed.
    /// Changes show as they happen, on every card alike: a level's pip pops in (or out) and its
    /// effect ticks, the points line ticks in a pill coloured by what's left, the focus glides to
    /// the next row, and locking in slams a LOCKED IN stamp over the chef. The two active slots
    /// carry the key that fires each (SKILL fires ACTIVE 1, SKILL 2 fires ACTIVE 2).
    /// </summary>
    internal sealed class SkillSelectView
    {
        /// <summary>What one card shows.</summary>
        internal struct CardInfo
        {
            public string Key;
            public string Title;
            public bool IsLocal;
            public PlayerInputLookup.Player Player;
            public ChefColourData Colour;
            /// <summary>The player's chef, pictured on the card (null: the chef hat instead).</summary>
            public GameObject Chef;
            public int[] Levels;
            /// <summary>The highlighted skill (local cards), or -1.</summary>
            public int Selected;
            public int FreePoints;
            /// <summary>When this player last tried something the rules don't allow.</summary>
            public float DeniedAt;
            public SkillSync.CardState State;
            /// <summary>Special-skill loadout (see <see cref="SpecialSlot"/>); null = none.</summary>
            public int[] Specials;
            /// <summary>Why the last lock-in was refused, shown in place of the description for a moment.</summary>
            public string DeniedReason;
            /// <summary>Local cards: the key or button that uses the active special.</summary>
            public string KeyName;
            /// <summary>Local cards: the key or button that opens the skill details panel in the kitchen.</summary>
            public string DetailsKeyName;
            /// <summary>Local cards: the key or button that switches between two actives.</summary>
            public string SwitchKeyName;
            public bool CapturingSwitch;
            /// <summary>Local cards: the key or button that uses the other active directly, and whether it is being set.</summary>
            public string Skill2KeyName;
            public bool CapturingSkill2;
            /// <summary>Local cards: waiting for the player to press their new skill key.</summary>
            public bool Capturing;
            /// <summary>The key being set is the details key.</summary>
            public bool CapturingDetails;
            /// <summary>Local cards: where this player's skill bar shows in a level (the DISPLAY row).</summary>
            public string BarMode;
            /// <summary>Local cards: the BAR SIZE and BAR POSITION rows.</summary>
            public string BarSize, BarSpot;
            /// <summary>Local cards: the BAR SIZE row's value in percent (its arrows fade at either end).</summary>
            public int BarSizePercent;
            /// <summary>Local cards: moving the skill bar's preview to place it (the BAR POSITION row).</summary>
            public bool Placing;
            /// <summary>Local cards: the player is on the keyboard (what the key-setting help says).</summary>
            public bool Keyboard;
            /// <summary>A short message (the new key, or why it wasn't taken), shown in place of the description for a moment.</summary>
            public string Notice;
            public float NoticeAt;
            /// <summary>Local cards: the SETTINGS panel is open over the card, with <see cref="Setting"/> highlighted.</summary>
            public bool SettingsOpen;
            public int Setting;
            /// <summary>Local cards: how many sets are saved, for the SAVED SETS button's line.</summary>
            public int SetCount;
            /// <summary>Local cards: the panel shows the SAVED SETS (with <see cref="SettingsOpen"/>):
            /// its title, the rows in view (<see cref="Setting"/> is the highlighted one among them),
            /// whether LEFT / RIGHT step the highlighted row, a name being typed, and what SELECT does
            /// and the line under the panel.</summary>
            public bool SetsOpen;
            public string SetsTitle;
            public string[] SetNames, SetValues;
            public bool SetStepped, SetNaming;
            public string SetHint, SetAbout;
            /// <summary>Per row in view: the set matches the card now. Delete is waiting for its second SELECT.</summary>
            public bool[] SetInUse;
            public bool SetDanger;
            /// <summary>The highlighted row's build, drawn under the list, with a line about it (a warning, in red).</summary>
            public int[] PreviewLevels, PreviewSpecials;
            public string PreviewTitle;
            public bool PreviewWarning;
        }

        /// <summary>One of the setting rows in a card's SETTINGS panel: its name and value.</summary>
        private sealed class SettingRow
        {
            public RectTransform Root;
            public Text Name, Value;
            // The value sits in a box of its own (framed while the row is highlighted).
            public Image Pill, PillFrame;
            public float PunchAt = -10f;
        }

        /// <summary>A button on a card (EDIT SKILLS, SETTINGS): a row SELECT (or a click) uses.</summary>
        private sealed class CardButton
        {
            public RectTransform Root;
            public Image Back, Frame;
            public Text Label;
        }

        /// <summary>
        /// The highlight behind the focused row, with a bar in the player's colour on its left: one
        /// per list, gliding (and resizing) from row to row instead of jumping.
        /// </summary>
        private sealed class FocusBar
        {
            public RectTransform Rect;
            public bool Placed;
            public float X, Y, Width, Height;

            /// <summary>Eases towards the target; snaps there when it (re)appears.</summary>
            public void Glide(bool show, float y, float width, float height, float dt, float x = 0f)
            {
                if (Rect.gameObject.activeSelf != show) Rect.gameObject.SetActive(show);
                if (!show)
                {
                    Placed = false;
                    return;
                }
                if (!Placed)
                {
                    X = x;
                    Y = y;
                    Width = width;
                    Height = height;
                    Placed = true;
                }
                else
                {
                    float k = 1f - Mathf.Exp(-dt * FocusSpeed);
                    X = Mathf.Lerp(X, x, k);
                    Y = Mathf.Lerp(Y, y, k);
                    Width = Mathf.Lerp(Width, width, k);
                    Height = Mathf.Lerp(Height, height, k);
                }
                var position = new Vector2(X, Y);
                if (Rect.anchoredPosition != position) Rect.anchoredPosition = position;
                var size = new Vector2(Width, Height);
                if (Rect.sizeDelta != size) Rect.sizeDelta = size;
            }
        }

        /// <summary>
        /// Rows on a card: the nine skills, then (with specials on) the EDIT SKILLS button under the
        /// special icons and the SETTINGS button.
        /// </summary>
        internal static int RowCount
        {
            get { return SkillStats.Count + 3; }
        }

        /// <summary>The EDIT SKILLS button, which opens the special picker </summary>
        internal static int EditRow
        {
            get { return SkillStats.Count; }
        }

        /// <summary>The SETTINGS button, which opens the keys and skill bar panel </summary>
        internal static int SettingsRow
        {
            get { return SkillStats.Count + 1; }
        }

        /// <summary>The SAVED SETS button, which opens the saved builds in the same panel </summary>
        internal static int SetsRow
        {
            get { return SkillStats.Count + 2; }
        }

        /// <summary>The rows of the SETTINGS panel, in order: the keys in the order they are used
        /// (skill, skill 2, switch, info, as in MOD Settings), then the skill bar.</summary>
        internal const int KeySetting = 0, Skill2Setting = 1, SwitchSetting = 2, DetailsSetting = 3,
            BarSetting = 4, SizeSetting = 5, SpotSetting = 6;
        internal const int SettingCount = 7;

        /// <summary>How many saved sets the SAVED SETS panel lists at once (its first rows; a preview of the highlighted one fills the rest).</summary>
        internal const int SetRows = 5;

        private static string[] SettingNames
        {
            get
            {
                return new[]
                {
                    Lang.T("SKILL KEY", "PHÍM KỸ NĂNG"), Lang.T("SKILL 2 KEY", "PHÍM KỸ NĂNG 2"),
                    Lang.T("SWITCH KEY", "PHÍM ĐỔI"), Lang.T("INFO KEY", "PHÍM XEM"),
                    Lang.T("DISPLAY", "HIỂN THỊ"), Lang.T("BAR SIZE", "CỠ THANH"), Lang.T("BAR POSITION", "VỊ TRÍ THANH"),
                };
            }
        }

        /// <summary>A skill row's centre, in the card's row space.</summary>
        private static float RowY(int index)
        {
            return RowTop - RowStep * index;
        }

        /// <summary>The row of special icons, under the nine skills.</summary>
        private static float IconsY
        {
            get { return RowY(SkillStats.Count - 1) - RowStep / 2f - IconsGap - IconSize / 2f; }
        }

        /// <summary>A row's centre: a skill, or one of the buttons under the special icons.</summary>
        private static float RowCentre(int row)
        {
            if (row >= 0 && row == EditRow) return IconsY - IconSize / 2f - ButtonGap - ButtonHeight / 2f;
            if (row >= 0 && row == SettingsRow) return RowCentre(EditRow) - ButtonHeight - SettingsGap;
            // SAVED SETS sits beside SETTINGS, so the card's rows still fit without scrolling.
            if (row >= 0 && row == SetsRow) return RowCentre(SettingsRow);
            return RowY(row);
        }

        /// <summary>How far down the card's rows go (the scroll window's content).</summary>
        private static float RowsBottom
        {
            get
            {
                return RowCentre(SettingsRow) - ButtonHeight / 2f;
            }
        }

        private sealed class Row
        {
            public RectTransform Root;
            public Text Percent;
            // The pip that just filled or emptied, popping (flashing white) into its colour.
            public Image Pop;
            public Color PopColour;
            public Image[] Minus;
            public Image[] Plus;
            public int Shown = int.MinValue;
            public int ShownFloor = int.MinValue;
            public float PunchAt = -10f;
        }

        private sealed class Card
        {
            public string Key;
            public bool IsLocal;
            public RectTransform Root;
            public RawImage Portrait;
            public Image Panel;
            public Color PanelColour;
            public Color PanelReadyColour;
            public Color PanelIdleColour;
            public Color Tint;
            public CanvasGroup RowsGroup;
            public Row[] Rows;
            // The special picks as icons, with a highlight behind them, and the buttons under them
            // (local cards only).
            public SlotIcon[] Icons;
            public float[] IconPunchAt;
            // Local cards: under ACTIVE 1 and ACTIVE 2, the key that fires each (SKILL, SKILL 2).
            public GameObject[] KeyTags;
            public Text[] KeyTexts;
            public FocusBar Focus;
            public CardButton EditButton, SettingsButton, SetsButton;
            // The panel's title (SETTINGS, or SAVED SETS), and which of the two it shows now.
            public Text PanelTitle;
            public bool SetsShown;
            // The SAVED SETS preview under the list: its line, the picks' icons and a line per changed skill.
            public RectTransform Preview;
            public Text PreviewTitle;
            public SlotIcon[] PreviewIcons;
            public Text[] PreviewLines;
            // The SETTINGS panel over the card (local cards): SKILL KEY, INFO KEY, DISPLAY, BAR
            // SIZE, BAR POSITION, and its own arrows for the rows that step.
            public RectTransform SettingsPanel;
            public SettingRow[] Settings;
            public FocusBar SettingFocus;
            // Reused every frame for the settings' values.
            public string[] SettingValues;
            public bool[] SettingWaiting;
            public Image SettingLeft, SettingRight;
            public bool SettingsShown;
            public float SettingsOpenedAt = -10f;
            // The hint's CLOSE part, shown in place of LOCK IN while the panel is open.
            public GameObject ClosePart;
            // The window the rows scroll in, the rows themselves, and how far they are scrolled up.
            public RectTransform Viewport, Content;
            public float Scroll, ScrollTarget;
            public Image MoreUp, MoreDown;
            // The hint at the bottom: what SELECT does on this row, and LOCK IN.
            public GameObject PickPart;
            public Text PickText;
            public CanvasGroup LockGroup;
            public Image Left;
            public Image Right;
            public Text Points;
            // The pill behind the points line, framed in what the points say (gold, green, red).
            public RectTransform PointsPill;
            public Image PointsFrame;
            public float PointsPunchAt = -10f;
            public Text Description;
            public GameObject Badge;
            // The LOCKED IN stamp over the chef, slammed down when the card locks in.
            public RectTransform Stamp;
            public CanvasGroup StampGroup;
            public Image StampSplash;
            public bool StampIn;
            public float StampAt = -10f;
            public GameObject Hint;
            public CanvasGroup HintGroup;
            public Text HintText;
            public bool Initialised;
            public int ColourId;
            // Texts worked out again only when what they show changes (not every frame).
            public int[] SummaryOf;
            public int SummaryRefund;
            public string Summary;
            public string EditText;
            public int EditUsed = -1, EditBudget = -1;
            public string SettingsText;
            public string[] SettingsTextOf;
            public int ShownSelected = -2;
            public int ShownFree = -1;
            public SkillSync.CardState ShownState;
            public float ReadyPunchAt = -10f;
        }

        // Layout, in 1920x1080 reference units.
        private const float CardWidth = 380f;
        private const float CardHeight = 760f;
        private const float CardGap = 40f;
        // The game draws its large dialog art inset from the image's box: about 7.9% of the height
        // is empty above the panel's top rim and 8.6% below its bottom rim (measured in game), and
        // nothing at the sides. Everything vertical is placed from those visible edges. The box is
        // a little taller than the screen so the visible panel runs from just under the top of
        // the screen down to the control bar.
        private const float DialogY = -7.5f;
        private const float DialogHeight = 1081f;
        private const float TopInset = 0.079f;
        private const float BottomInset = 0.086f;
        // The control bar, above the box's (empty) bottom edge so it sits at the foot of the screen.
        private const float LegendY = 44f;
        private const float PlateHeight = 168f;
        private const float TagWidth = 330f;
        private const float TagGap = 30f;
        private const float TitleSize = 70f;
        // Panel showing either side of the row of cards (or of the header), and the widest the
        // dialog can get.
        private const float SideMargin = 150f;
        private const float HeaderMargin = 60f;
        private const float MinDialogWidth = 1200f;
        private const float MaxDialogWidth = 1900f;
        // The title's text box is 150 narrower than the plate (its slanted ends), plus some air.
        private const float PlateExtra = 170f;

        // Inside a card, relative to its centre.
        private const float HatY = 318f;
        private const float NameY = 254f;
        private const float PointsY = 216f;
        private const float RowTop = 178f;
        private const float RowStep = 28f;
        // The window the rows scroll in (card units): from just under the points line down to
        // above the description.
        private const float ViewTop = RowTop + RowStep / 2f + 2f;
        private const float ViewBottom = -212f;
        // Keep this much of the next row in view while scrolling.
        private const float ScrollMargin = RowStep;
        // Under the nine skills: the special picks as a row of icons (in the catalog's row order:
        // the actives, the passives, the quirk), then the CHOOSE SKILLS and SETTINGS buttons.
        // An active's icon is IconSize across; the others are smaller (see SlotIcon), IconGap apart.
        // Six of them, rings included, fit the card's 300-wide interior.
        private const float IconsGap = 10f;
        private const float IconSize = 42f;
        private const float IconGap = 9f;
        // How far the quirk icon's refund tag (+1, +2) reaches past the icon's right edge (SlotIcon).
        private const float QuirkTagOverhang = 12f;
        // The keycap under each active on this machine's cards: which key fires it.
        private const float KeyTagHeight = 20f;
        // How much wider than the card its paper is drawn, either side, and how far right each
        // panel sprite (GameArt.CardSprites) is moved to centre its blue middle (see BuildCard).
        private const float PaperGrow = 14f;
        private static readonly float[] PaperShift = { 5f, 1.5f };
        // CHOOSE SKILLS sits a little further under the icons than SETTINGS under it.
        private const float ButtonGap = 24f;
        private const float SettingsGap = 6f;
        private const float ButtonWidth = 230f;
        private const float ButtonHeight = 30f;
        // SETTINGS and SAVED SETS share a line under CHOOSE SKILLS, each half of the row's width.
        private const float HalfButtonWidth = (RowWidth - 8f) / 2f;
        private const float HalfButtonX = HalfButtonWidth / 2f + 4f;
        // The SETTINGS panel covers the card from under its name down to the description.
        private const float PanelTop = 232f;
        private const float PanelBottom = -212f;
        private const float PanelTitleY = 204f;
        private const float SettingTop = 158f;
        private const float SettingStep = 40f;
        // A setting row: its name on the left in small muted letters; its value on the right, in a
        // box of its own (between its arrows, inside the box, for the rows that step).
        private const float SettingNameX = -78f;
        private const float SettingNameWidth = 136f;
        private const float SettingValueX = 76f;
        private const float SettingValueWidth = 140f;
        private const float SettingPillHeight = 30f;
        private const float SteppedValueWidth = 92f;
        private const float SettingArrowLeftX = 18f;
        private const float SettingArrowRightX = 134f;
        // The description has its own room under the rows' window (-214..-294), up to three lines,
        // above the hint (its icons start at -301).
        private const float DescriptionY = -254f;
        private const float DescriptionHeight = 78f;
        private const float HintY = -322f;
        // Rows fill the card art's dark interior (304 wide, measured in game) evenly, 8 in from
        // each side: name -144..-34, arrow, pips -12..84, arrow, effect 104..144.
        private const float RowWidth = 300f;
        private const float NameX = -89f;
        private const float NameWidth = 110f;
        private const float PipsX = 36f;
        private const float PipsWidth = 96f;
        private const float PipGap = 3f;
        private const float PipHeight = 16f;
        private const float ArrowLeftX = -23f;
        private const float ArrowRightX = 95f;
        private const float PercentX = 124f;
        private const float PercentWidth = 40f;

        // What the points line shows for a card whose build isn't known yet (loading, no mod).
        private const int UnknownPoints = int.MinValue;

        private const float OpenSeconds = 0.3f;
        // Hiding (to look at the kitchen) and closing (the level starting) are quicker than opening.
        private const float HideSeconds = 0.2f;
        private const float CloseSeconds = 0.25f;
        // How small the dialog is when it pops in, and when it has shrunk away.
        private const float HiddenScale = 0.86f;
        private const float ClosedScale = 0.9f;
        // The "show skills" bar drops in from above the screen's top edge.
        private const float PeekY = -60f;
        private const float PeekHiddenY = 50f;
        private const float PunchSeconds = 0.18f;
        // A level's pip popping in or out, the focus's glide (per second), and the stamp's fall.
        private const float PopSeconds = 0.28f;
        private const float FocusSpeed = 18f;
        private const float SlamSeconds = 0.16f;
        private const float SplashSeconds = 0.4f;
        private const float UnstampSeconds = 0.15f;
        // The LOCKED IN stamp: tilted over the chef's top right, like a rubber stamp on a photo.
        private const float StampX = 40f;
        private const float StampY = 312f;
        private const float StampWidth = 220f;
        private const float StampHeight = 56f;
        private const float StampAngle = 9f;
        private const float DeniedSeconds = 0.35f;
        private const float DimAlpha = 0.82f;

        private static readonly Color DimColour = new Color(0.06f, 0.09f, 0.1f, DimAlpha);
        private static readonly Color TitleColour = new Color(0.95f, 0.92f, 0.93f, 1f);
        private static readonly Color BuffColour = new Color(0.62f, 1f, 0.5f, 1f);
        private static readonly Color NerfColour = new Color(1f, 0.58f, 0.48f, 1f);
        private static readonly Color NeutralColour = new Color(0.8f, 0.86f, 0.93f, 1f);
        private static readonly Color PointsColour = new Color(1f, 0.86f, 0.38f, 1f);
        private static readonly Color ReadyBadgeColour = new Color(0.55f, 1f, 0.5f, 1f);
        private static readonly Color ShadowColour = new Color(0.08f, 0.14f, 0.22f, 0.65f);
        private static readonly Color EmptyPipColour = new Color(0.05f, 0.08f, 0.14f, 0.45f);
        private static readonly Color ButtonColour = new Color(0.1f, 0.15f, 0.24f, 0.85f);
        // Opaque: the card's rows and buttons under it showed through even at 0.97.
        private static readonly Color PanelBackColour = new Color(0.07f, 0.1f, 0.16f, 1f);
        private static readonly Color PillColour = new Color(0.17f, 0.25f, 0.38f, 1f);
        private static readonly Color PillSelectedColour = new Color(0.26f, 0.38f, 0.56f, 1f);
        private static readonly Color SettingNameColour = new Color(0.66f, 0.72f, 0.82f, 1f);
        private static readonly Color PillBackColour = new Color(0.04f, 0.07f, 0.12f, 0.6f);
        private static readonly Color StampBackColour = new Color(0.04f, 0.12f, 0.07f, 0.82f);
        private static readonly Color TagReadyColour = new Color(0.72f, 1f, 0.72f, 1f);

        private GameArt _art;
        private GameObject _root;
        private Image _dim;
        private RectTransform _dialog;
        private RectTransform _plate;
        private RectTransform _title;
        private Text _titleText;
        private float _titleWidth;
        private Text _tag;
        private RectTransform _tagBox;
        private bool _tagShown = true;
        private float _plateWidth;
        private CanvasGroup _dialogGroup;
        // The dialog's show/hide transition: it runs from _shownFrom (when it last changed
        // direction, at _changedAt) towards 1 when shown or 0 when hidden.
        private float _shownFrom;
        private float _changedAt;
        // Closing: the screen fades out from how it looked at _closedAt, then destroys itself.
        private bool _closing;
        private float _closedAt;
        private float _closeDialogAlpha;
        private float _closeScale;
        private float _closeDim;
        private float _closePeekAlpha;
        private int _builtMaxLevel = -1;
        private Image _tagBack;
        // The ready tag's text is worked out again only when its state changes (see TagState).
        private int _tagState = int.MinValue;
        private float _tagPunchAt = -10f;
        private bool _everyone;
        private float _everyoneAt = -10f;
        private GameObject _skipTrack;
        private GameObject _peek;
        private CanvasGroup _peekGroup;
        private bool _hidden;
        private RectTransform _skipFill;
        private readonly Sprite[] _cardSprites = new Sprite[2];
        private readonly List<Card> _cards = new List<Card>();

        /// <summary>Built and not yet closed (a closing screen is only fading out).</summary>
        internal bool IsAlive
        {
            get { return _root != null && !_closing; }
        }

        /// <summary>The screen's canvas: the special picker is built on it, over the cards.</summary>
        internal Transform Overlay
        {
            get { return _root != null ? _root.transform : null; }
        }

        internal GameArt Art
        {
            get { return _art; }
        }

        /// <summary>
        /// The control of one of this machine's cards under the mouse: a special icon or EDIT SKILLS
        /// (<paramref name="row"/> = <see cref="EditRow"/>, <paramref name="slot"/> = the icon's slot,
        /// or the ACTIVE slot for the button), or SETTINGS (<see cref="SettingsRow"/>).
        /// </summary>
        internal bool ControlAt(Vector3 mouse, out string cardKey, out int row, out int slot)
        {
            cardKey = null;
            row = -1;
            slot = 0;
            if (!IsAlive || _hidden) return false;
            foreach (Card card in _cards)
            {
                if (!card.IsLocal || card.Icons == null || card.SettingsShown) continue;
                // A row scrolled out of the window can't be clicked.
                if (card.Viewport == null || !RectTransformUtility.RectangleContainsScreenPoint(card.Viewport, mouse, null)) continue;
                cardKey = card.Key;
                for (int i = 0; i < card.Icons.Length; i++)
                {
                    if (!Contains(card.Icons[i].Root, mouse)) continue;
                    row = EditRow;
                    slot = (int)SpecialCatalog.SlotAtRow(i);
                    return true;
                }
                if (card.EditButton != null && Contains(card.EditButton.Root, mouse))
                {
                    row = EditRow;
                    return true;
                }
                if (card.SettingsButton != null && Contains(card.SettingsButton.Root, mouse))
                {
                    row = SettingsRow;
                    return true;
                }
                if (card.SetsButton != null && Contains(card.SetsButton.Root, mouse))
                {
                    row = SetsRow;
                    return true;
                }
            }
            cardKey = null;
            return false;
        }

        /// <summary>The row of a card's open SETTINGS panel under the mouse (-1: on the panel, but not on a row).</summary>
        internal bool SettingAt(Vector3 mouse, string cardKey, out int setting)
        {
            setting = -1;
            if (!IsAlive || _hidden) return false;
            foreach (Card card in _cards)
            {
                if (card.Key != cardKey || !card.SettingsShown || !Contains(card.SettingsPanel, mouse)) continue;
                for (int i = 0; i < card.Settings.Length; i++)
                    if (Contains(card.Settings[i].Root, mouse)) setting = i;
                return true;
            }
            return false;
        }

        private static bool Contains(RectTransform rect, Vector3 mouse)
        {
            return rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, mouse, null);
        }

        /// <summary>A player's skill bar, drawn where it will sit in the kitchen while they place it.</summary>
        internal struct BarPreview
        {
            public string CardKey;
            public string Label;
            /// <summary>Whose bar: with ChefCam's views it is drawn in that player's view.</summary>
            public PlayerInputLookup.Player Player;
            /// <summary>The bar's bottom centre, as fractions of the screen (or the player's view) from its bottom-left.</summary>
            public Vector2 Spot;
            /// <summary>Its size in the skill bar's own canvas units (already scaled by the player's size).</summary>
            public float Width, Height;
        }

        private readonly Dictionary<string, RectTransform> _previews = new Dictionary<string, RectTransform>();

        /// <summary>Draws these bar previews over the screen (and removes any others).</summary>
        internal void ShowPreviews(List<BarPreview> previews)
        {
            if (!IsAlive) return;
            // The usual frame: nobody is placing a bar, and nothing to clear.
            if (previews.Count == 0 && _previews.Count == 0) return;
            var keep = new HashSet<string>();
            RectTransform canvas = (RectTransform)_root.transform;
            Canvas own = _root.GetComponent<Canvas>();
            // The skill bar's canvas scales 1920x1080 to the screen matching width and height halfway.
            float barFactor = Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f));
            float factor = own != null && own.scaleFactor > 0f ? barFactor / own.scaleFactor : 1f;
            float now = Time.unscaledTime;
            foreach (BarPreview preview in previews)
            {
                keep.Add(preview.CardKey);
                RectTransform rect;
                if (!_previews.TryGetValue(preview.CardKey, out rect) || rect == null)
                {
                    rect = BuildPreview(preview.CardKey);
                    _previews[preview.CardKey] = rect;
                }
                float w = preview.Width * factor, h = preview.Height * factor;
                rect.sizeDelta = new Vector2(w, h);
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = SpecialHud.SpotToCorner(preview.Spot, w, h, canvas.rect);
                ChefCamViews.View view = ChefCamViews.Of(null, preview.Player);
                if (view != null) InView(rect, preview, view, own != null ? own.scaleFactor : 1f);
                rect.SetAsLastSibling();
                Color tint = TintOf(preview.CardKey);
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5f);
                rect.Find("Back").GetComponent<Image>().color = WithAlpha(tint, 0.35f + 0.1f * pulse);
                rect.Find("Frame").GetComponent<Image>().color = Color.Lerp(tint, Color.white, 0.3f + 0.4f * pulse);
                Text label = rect.Find("Label").GetComponent<Text>();
                if (label.text != preview.Label) label.text = preview.Label;
            }
            var gone = new List<string>();
            foreach (KeyValuePair<string, RectTransform> pair in _previews)
                if (!keep.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (string key in gone)
            {
                if (_previews[key] != null) Object.Destroy(_previews[key].gameObject);
                _previews.Remove(key);
            }
        }

        private Color TintOf(string cardKey)
        {
            foreach (Card card in _cards)
                if (card.Key == cardKey) return card.Tint;
            return TitleColour;
        }

        /// <summary>
        /// A preview of a bar that will sit in a ChefCam view: placed within that view's part of its
        /// monitor (as a fraction of the screen, so ChefCam's copy of this screen on that monitor shows
        /// it there), sized as the view's canvas will draw it.
        /// </summary>
        private static void InView(RectTransform rect, BarPreview preview, ChefCamViews.View view, float ownScale)
        {
            Vector2 monitor = new Vector2(Screen.width, Screen.height);
            if (view.Display > 0 && view.Display < Display.displays.Length)
                monitor = new Vector2(Display.displays[view.Display].renderingWidth, Display.displays[view.Display].renderingHeight);
            Vector2 px = Vector2.Scale(view.Rect.size, monitor);
            float viewScale = Mathf.Max(0.01f, Mathf.Sqrt(px.x / 1920f * (px.y / 1080f)));
            float w = preview.Width * viewScale, h = preview.Height * viewScale;
            Vector2 corner = SpecialHud.SpotToCorner(preview.Spot, w, h, new Rect(0f, 0f, px.x, px.y));
            rect.anchorMin = rect.anchorMax = view.Rect.min + new Vector2(corner.x / Mathf.Max(1f, monitor.x), corner.y / Mathf.Max(1f, monitor.y));
            rect.anchoredPosition = Vector2.zero;
            // This canvas' units on that monitor: ChefCam scales its copy so the main window's layout fits that monitor.
            float scale = view.Display > 0
                ? Mathf.Max(0.01f, ownScale * Mathf.Min(monitor.x / Mathf.Max(1f, Screen.width), monitor.y / Mathf.Max(1f, Screen.height)))
                : Mathf.Max(0.01f, ownScale);
            rect.sizeDelta = new Vector2(w, h) / scale;
        }

        private RectTransform BuildPreview(string key)
        {
            RectTransform rect = Child("BarPreview" + key, _root.transform);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            Image back = AddImage(Stretch(Child("Back", rect)), SpecialFx.RoundBox, TitleColour);
            back.type = Image.Type.Sliced;
            RectTransform frameRect = Stretch(Child("Frame", rect));
            frameRect.offsetMin = new Vector2(-3f, -3f);
            frameRect.offsetMax = new Vector2(3f, 3f);
            Image frame = AddImage(frameRect, SpecialFx.RoundFrame, TitleColour);
            frame.type = Image.Type.Sliced;
            RectTransform label = Stretch(Child("Label", rect));
            label.offsetMin = new Vector2(6f, 4f);
            label.offsetMax = new Vector2(-6f, -4f);
            AddShadow(AddText(label, _art.Header, 28, TitleColour, TextAnchor.MiddleCenter, "", true).gameObject);
            return rect;
        }

        /// <summary>Where a card's centre is across the screen, in the canvas's reference units (0 = middle).</summary>
        internal bool CardX(string cardKey, out float x)
        {
            x = 0f;
            if (!IsAlive) return false;
            foreach (Card card in _cards)
            {
                if (card.Key != cardKey || card.Root == null) continue;
                x = _dialog.anchoredPosition.x + card.Root.anchoredPosition.x;
                return true;
            }
            return false;
        }

        /// <summary>Builds the frame; the legend shows <paramref name="legendPlayer"/>'s buttons.</summary>
        internal static SkillSelectView Build(GameArt art, PlayerInputLookup.Player legendPlayer, string skipLabel)
        {
            var view = new SkillSelectView();
            view._art = art;
            view.BuildCanvas();
            view.BuildFrame();
            view.BuildLegend(legendPlayer, skipLabel);
            view._shownFrom = 0f;
            view._changedAt = Time.unscaledTime;
            view.ApplyShown(0f, Time.unscaledTime);
            return view;
        }

        private void BuildCanvas()
        {
            _root = new GameObject("ChefSkills_SkillSelect", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) _root.layer = uiLayer;
            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Fit the 1920x1080 layout inside the screen whatever its shape (ChefCam scales its copies
            // on other monitors so this layout fits each of them too).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            RectTransform dim = Stretch(Child("Dim", _root.transform));
            _dim = AddImage(dim, null, DimColour);
        }

        private void BuildFrame()
        {
            _dialog = Child("Dialog", _root.transform, new Vector2(0f, DialogY), new Vector2(MinDialogWidth, DialogHeight));
            AddImage(_dialog, _art.Get(GameArt.DialogSprite), new Color(0.62f, 0.8f, 0.92f, 1f));
            _dialogGroup = _dialog.gameObject.AddComponent<CanvasGroup>();

            // Header plate straddling the top-left edge, as on the game's own dialogs.
            _plate = Child("Header", _dialog, Vector2.zero, new Vector2(840f, 168f));
            AddImage(_plate, _art.Get(GameArt.HeaderSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            // Centred on the banner (its slanted ends are the same width either side).
            _title = Child("Title", _plate, new Vector2(0f, 11f), new Vector2(690f, 113f));
            // Always one line: the dialog is made wide enough for the title (see Layout), and the
            // text is only made smaller if even the widest dialog can't fit it.
            _titleText = AddText(_title, _art.Header, (int)TitleSize, TitleColour, TextAnchor.MiddleCenter,
                Lang.T("CHOOSE YOUR SKILLS", "CHỌN KỸ NĂNG"), false);
            _titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _titleText.verticalOverflow = VerticalWrapMode.Overflow;
            _titleWidth = _titleText.preferredWidth;
            if (_titleWidth <= 0f) _titleWidth = 800f;

            // Ready-count tag on the top-right edge.
            _tagBox = Child("Status", _dialog, Vector2.zero, new Vector2(TagWidth, 86f));
            _tagBack = AddImage(_tagBox, _art.Get(GameArt.BoxSprite), new Color(0.27f, 0.72f, 0.86f, 1f));
            RectTransform tagText = Child("Text", _tagBox, new Vector2(-4f, 6f), new Vector2(TagWidth - 44f, 60f));
            _tag = AddText(tagText, _art.Header, 36, TitleColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(_tag.gameObject);

            // The taped panels from the controls screen, sliced so their corners keep their shape.
            for (int i = 0; i < _cardSprites.Length; i++)
                _cardSprites[i] = _art.Sliced(GameArt.CardSprites[i], new Vector4(120f, 95f, 120f, 95f), 135f);

            Layout(1);
        }

        /// <summary>Sizes the dialog for <paramref name="count"/> cards and places them in a row.</summary>
        private void Layout(int count)
        {
            count = Mathf.Max(1, count);
            float cardsWidth = count * CardWidth + (count - 1) * CardGap;
            // Wide enough for the cards with panel either side, and for the title plate on one
            // line next to the ready tag.
            float plateNeeded = _titleWidth + PlateExtra;
            float headerNeeded = plateNeeded + TagGap + TagWidth;
            float width = Mathf.Max(MinDialogWidth, cardsWidth + 2f * SideMargin, headerNeeded + 2f * HeaderMargin);
            width = Mathf.Min(width, MaxDialogWidth);
            _dialog.sizeDelta = new Vector2(width, DialogHeight);

            _plateWidth = Mathf.Min(plateNeeded, width - 2f * HeaderMargin - TagGap - TagWidth);
            _plate.sizeDelta = new Vector2(_plateWidth, PlateHeight);
            _title.sizeDelta = new Vector2(_plateWidth - 150f, 113f);
            float room = _plateWidth - 150f;
            _titleText.fontSize = room >= _titleWidth ? (int)TitleSize : Mathf.Max(30, (int)(TitleSize * room / _titleWidth));
            PlaceHeader(_tagShown);

            float x = -cardsWidth / 2f + CardWidth / 2f;
            foreach (Card card in _cards)
            {
                card.Root.anchoredPosition = new Vector2(x, CardY);
                x += CardWidth + CardGap;
            }
        }

        /// <summary>Where the panel's top rim is drawn, relative to the dialog's centre.</summary>
        private static float VisibleTop
        {
            get { return DialogHeight / 2f - TopInset * DialogHeight; }
        }

        /// <summary>
        /// The cards sit centred on the panel, between its top and bottom rims (the title plate's
        /// art ends above the cards' tops either way).
        /// </summary>
        private static float CardY
        {
            get
            {
                float visibleBottom = -DialogHeight / 2f + BottomInset * DialogHeight;
                return (VisibleTop + visibleBottom) / 2f;
            }
        }

        /// <summary>
        /// The title plate sits centred on the panel's top rim, and with the ready tag beside it the
        /// two are centred together; on its own the plate is centred.
        /// </summary>
        private void PlaceHeader(bool tagShown)
        {
            _tagShown = tagShown;
            float y = VisibleTop;
            float group = _plateWidth + (tagShown ? TagGap + TagWidth : 0f);
            float left = -group / 2f;
            _plate.anchoredPosition = new Vector2(left + _plateWidth / 2f, y);
            // Level with the title text, which sits a little above the plate's middle.
            _tagBox.anchoredPosition = new Vector2(left + _plateWidth + TagGap + TagWidth / 2f, y + 11f);
        }

        private void ShowTag(bool show)
        {
            if (_tagBox.gameObject.activeSelf != show) _tagBox.gameObject.SetActive(show);
            if (_tagShown != show) PlaceHeader(show);
        }

        /// <summary>Rebuilds the cards when players arrive or leave; keeps them otherwise.</summary>
        private void SetCards(List<CardInfo> infos)
        {
            if (SameCards(infos)) return;
            _builtMaxLevel = SkillStats.MaxLevel;

            foreach (Card card in _cards)
                if (card.Root != null) Object.Destroy(card.Root.gameObject);
            _cards.Clear();
            for (int i = 0; i < infos.Count; i++) _cards.Add(BuildCard(infos[i], i));
            Layout(_cards.Count);
        }

        /// <summary>
        /// The cards already built are these players' (checked every frame without building a string).
        /// A card is rebuilt when its player's chef colour turns up (other machines send it with
        /// their first update), so the hat appears.
        /// </summary>
        private bool SameCards(List<CardInfo> infos)
        {
            if (_builtMaxLevel != SkillStats.MaxLevel || _cards.Count != infos.Count)
                return false;
            for (int i = 0; i < infos.Count; i++)
            {
                Card card = _cards[i];
                CardInfo info = infos[i];
                if (card.Key != info.Key || card.IsLocal != info.IsLocal || card.ColourId != ColourIdOf(info)) return false;
            }
            return true;
        }

        private static int ColourIdOf(CardInfo info)
        {
            return info.Colour != null ? info.Colour.GetInstanceID() : 0;
        }

        private Card BuildCard(CardInfo info, int index)
        {
            var card = new Card { Key = info.Key, IsLocal = info.IsLocal, ColourId = ColourIdOf(info) };
            card.Root = Child("Card" + (index + 1), _dialog, new Vector2(0f, CardY), new Vector2(CardWidth, CardHeight));

            int look = index % _cardSprites.Length;
            Sprite panel = _cardSprites[look];
            // The game's panel art is lopsided: a thicker paper rim and a drop shadow on the right
            // leave its blue middle about 306 wide and left of centre on a 380 card, so the 300-wide
            // content had no room on the right. The paper is drawn wider than the card and shifted
            // so its blue middle is centred on the content (measured from the two sprites).
            RectTransform paper = Stretch(Child("Paper", card.Root));
            paper.offsetMin = new Vector2(-PaperGrow + PaperShift[look], 0f);
            paper.offsetMax = new Vector2(PaperGrow + PaperShift[look], 0f);
            card.Panel = AddImage(paper, panel, new Color(0.3f, 0.4f, 0.52f, 1f));
            if (panel != null) card.Panel.type = Image.Type.Sliced;
            card.PanelColour = card.Panel.color;
            card.PanelReadyColour = panel != null ? new Color(0.72f, 1f, 0.72f, 1f) : new Color(0.25f, 0.5f, 0.3f, 1f);
            card.PanelIdleColour = panel != null ? new Color(0.7f, 0.72f, 0.78f, 1f) : new Color(0.3f, 0.33f, 0.38f, 1f);

            int arrowIndex = Mathf.Clamp((int)info.Player, 0, GameArt.ArrowColours.Length - 1);
            if (info.Colour != null) arrowIndex = NearestArrow(info.Colour.UIColour);
            card.Tint = GameArt.ArrowTints[arrowIndex];

            // The player's chef (see Render).
            card.Portrait = AddPortrait(card.Root, new Vector2(0f, HatY), 100f);

            RectTransform label = Child("Label", card.Root, new Vector2(0f, NameY), new Vector2(320f, 44f));
            AddShadow(AddText(label, _art.Header, 34, TitleColour, TextAnchor.MiddleCenter, info.Title, true).gameObject);
            BuildStamp(card);

            // The points line sits in a dark pill whose frame says how it stands at a glance.
            card.PointsPill = Child("PointsPill", card.Root, new Vector2(0f, PointsY), new Vector2(240f, 34f));
            Image pill = AddImage(card.PointsPill, SpecialFx.RoundBox, PillBackColour);
            pill.type = Image.Type.Sliced;
            pill.color = PillBackColour;
            RectTransform pointsFrame = Stretch(Child("Frame", card.PointsPill));
            pointsFrame.offsetMin = new Vector2(-2f, -2f);
            pointsFrame.offsetMax = new Vector2(2f, 2f);
            card.PointsFrame = AddImage(pointsFrame, SpecialFx.RoundFrame, PointsColour);
            card.PointsFrame.type = Image.Type.Sliced;
            card.PointsPill.gameObject.SetActive(false);
            RectTransform points = Child("Points", card.Root, new Vector2(0f, PointsY), new Vector2(RowWidth - 50f, 34f));
            card.Points = AddText(points, _art.Header, 26, PointsColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(card.Points.gameObject);

            // Every skill as a row: name, level pips (red below 0, green above) and the effect. The
            // rows scroll inside a window (keeping the highlighted one in view), so the line under
            // them always has room.
            card.Viewport = Child("Rows", card.Root, new Vector2(0f, (ViewTop + ViewBottom) / 2f), new Vector2(CardWidth, ViewTop - ViewBottom));
            card.Viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform rows = Child("Skills", card.Viewport, new Vector2(0f, -(ViewTop + ViewBottom) / 2f), new Vector2(CardWidth, CardHeight));
            card.Content = rows;
            card.RowsGroup = rows.gameObject.AddComponent<CanvasGroup>();
            card.RowsGroup.interactable = false;
            card.RowsGroup.blocksRaycasts = false;
            // First, so it stays behind the rows it glides between.
            card.Focus = BuildFocus(rows, card.Tint, 0.3f);
            card.Rows = new Row[SkillStats.Count];
            for (int i = 0; i < card.Rows.Length; i++) card.Rows[i] = BuildRow(rows, i);
            // The special picks as one row of icons. Only this machine's players get the buttons
            // under them: other players' cards show what they picked, not their keys and settings.
            card.Icons = new SlotIcon[0];
            card.IconPunchAt = new float[0];
            BuildIcons(card, rows);
            if (info.IsLocal)
            {
                card.EditButton = BuildButton(rows, "Edit", RowCentre(EditRow), Lang.T("CHOOSE SKILLS", "CHỌN KỸ NĂNG"));
                card.SettingsButton = BuildButton(rows, "Settings", -HalfButtonX, RowCentre(SettingsRow), HalfButtonWidth, Lang.T("SETTINGS", "CÀI ĐẶT"));
                card.SetsButton = BuildButton(rows, "Sets", HalfButtonX, RowCentre(SetsRow), HalfButtonWidth, Lang.T("SAVED SETS", "BỘ ĐÃ LƯU"));
            }

            // Only this machine's players get arrows: they're the ones who can change a level here.
            if (info.IsLocal)
            {
                card.Left = Arrow(rows, "L", arrowIndex, ArrowLeftX);
                card.Right = Arrow(rows, "R", arrowIndex, ArrowRightX);
            }

            // Little arrows at the window's edges when there are more rows above or below.
            card.MoreUp = ScrollMark(card.Root, ViewTop - 8f, -90f);
            card.MoreDown = ScrollMark(card.Root, ViewBottom + 8f, 90f);

            // Over the rows, under the description (which explains the highlighted setting).
            card.Settings = new SettingRow[0];
            if (info.IsLocal) BuildSettingsPanel(card, arrowIndex);

            RectTransform description = Child("About", card.Root, new Vector2(0f, DescriptionY), new Vector2(292f, DescriptionHeight));
            card.Description = AddText(description, _art.Body, 22, NeutralColour, TextAnchor.MiddleCenter, "", true);
            AddShadow(card.Description.gameObject);

            // Bottom: READY! badge once locked in; otherwise the lock-in button (this machine's
            // players) or what that player is doing (everyone else).
            RectTransform badge = Child("Ready", card.Root, new Vector2(0f, HintY), new Vector2(220f, 64f));
            AddImage(badge, _art.Get(GameArt.BadgeSprite), ReadyBadgeColour).color = ReadyBadgeColour;
            RectTransform badgeText = Child("Text", badge, new Vector2(-4f, 4f), new Vector2(186f, 48f));
            AddShadow(AddText(badgeText, _art.Header, 34, Color.white, TextAnchor.MiddleCenter, Lang.T("READY!", "SẴN SÀNG!"), true).gameObject);
            card.Badge = badge.gameObject;
            card.Badge.SetActive(false);

            // Local cards: the player's own buttons. On a row where SELECT does something, its
            // button and what it does ("[A] CHOOSE"), then always the lock-in button ("[X] LOCK IN").
            RectTransform hint = Child("Hint", card.Root, new Vector2(0f, HintY), new Vector2(340f, 52f));
            card.HintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            HorizontalLayoutGroup row = MakeRow(hint, 18f);
            RectTransform lockPart = Child("LockIn", row.transform);
            MakeRow(lockPart, 8f);
            card.LockGroup = lockPart.gameObject.AddComponent<CanvasGroup>();
            card.HintText = AddLabel(lockPart, _art.Header, 30, NeutralColour, "");
            card.Hint = hint.gameObject;
            return card;
        }

        /// <summary>The special picks, one icon per slot, side by side under the skills.</summary>
        private void BuildIcons(Card card, RectTransform parent)
        {
            float y = IconsY;
            int count = SpecialCatalog.SlotCount;
            if (card.IsLocal)
            {
                card.KeyTags = new GameObject[2];
                card.KeyTexts = new Text[2];
            }

            // Side by side in the catalog's row order (icon i shows slot SlotAtRow(i)), each slot in
            // its own style and size (the actives biggest), centred.
            card.Icons = new SlotIcon[count];
            card.IconPunchAt = new float[count];
            float total = (count - 1) * IconGap;
            for (int i = 0; i < count; i++) total += IconSize * SlotIcon.SizeOf(SpecialCatalog.SlotAtRow(i));
            // The quirk's refund tag pokes out past its icon on the right: centre the row with it.
            float x = -total / 2f - QuirkTagOverhang / 2f;
            for (int i = 0; i < count; i++)
            {
                SpecialSlot shows = SpecialCatalog.SlotAtRow(i);
                float size = IconSize * SlotIcon.SizeOf(shows);
                var icon = new SlotIcon(parent, shows, size, _art.Header);
                icon.Root.anchoredPosition = new Vector2(x + size / 2f, y);
                x += size + IconGap;
                card.Icons[i] = icon;
                card.IconPunchAt[i] = -10f;
                // This machine's players see which key fires each active slot, on the ring's bottom
                // edge (where a passive shows its level), so it punches with the icon.
                int active = shows == SpecialSlot.Active ? 0 : shows == SpecialSlot.Active2 ? 1 : -1;
                if (active >= 0 && card.KeyTags != null) BuildKeyTag(card, active, icon.Root, size);
            }
        }

        /// <summary>A small dark tag rimmed in the actives' gold, with a key's name.</summary>
        private void BuildKeyTag(Card card, int index, RectTransform icon, float size)
        {
            // The same keycap as every key hint on the screen (GameArt), sized to the key's name.
            RectTransform tag = Child("Key", icon, new Vector2(0f, -size / 2f - 4f), new Vector2(KeyTagHeight, KeyTagHeight));
            Image back = AddImage(tag, GameArt.KeyCapSprite, Color.white);
            back.type = Image.Type.Sliced;
            back.color = Color.white;
            RectTransform text = Stretch(Child("Text", tag));
            // Over the cap's raised top, not the lip under it.
            text.offsetMin = new Vector2(3f, KeyTagHeight * 0.2f);
            text.offsetMax = new Vector2(-3f, -KeyTagHeight * 0.06f);
            Text label = AddText(text, GameArt.KeyFont(_art.Header), 12, GameArt.KeyTextColour, TextAnchor.MiddleCenter, "", true);
            label.resizeTextMinSize = 7;
            card.KeyTags[index] = tag.gameObject;
            card.KeyTexts[index] = label;
            tag.gameObject.SetActive(false);
        }

        /// <summary>
        /// The LOCKED IN stamp: a dark plate with a green rim and lettering, tilted over the chef,
        /// with a soft green splash behind it for the moment it lands. Hidden until the card locks in.
        /// </summary>
        private void BuildStamp(Card card)
        {
            card.Stamp = Child("Stamp", card.Root, new Vector2(StampX, StampY), new Vector2(StampWidth, StampHeight));
            card.Stamp.localRotation = Quaternion.Euler(0f, 0f, StampAngle);
            card.StampGroup = card.Stamp.gameObject.AddComponent<CanvasGroup>();
            card.StampGroup.interactable = false;
            card.StampGroup.blocksRaycasts = false;
            RectTransform splash = Child("Splash", card.Stamp, Vector2.zero, new Vector2(StampWidth + 48f, StampHeight + 48f));
            card.StampSplash = AddImage(splash, SpecialFx.RoundHalo, ReadyBadgeColour);
            card.StampSplash.type = Image.Type.Sliced;
            card.StampSplash.color = WithAlpha(ReadyBadgeColour, 0f);
            Image back = AddImage(Stretch(Child("Back", card.Stamp)), SpecialFx.RoundBox, StampBackColour);
            back.type = Image.Type.Sliced;
            back.color = StampBackColour;
            RectTransform rim = Stretch(Child("Rim", card.Stamp));
            rim.offsetMin = new Vector2(-3f, -3f);
            rim.offsetMax = new Vector2(3f, 3f);
            Image frame = AddImage(rim, SpecialFx.RoundFrame, ReadyBadgeColour);
            frame.type = Image.Type.Sliced;
            frame.color = ReadyBadgeColour;
            RectTransform text = Child("Text", card.Stamp, new Vector2(0f, 1f), new Vector2(StampWidth - 20f, StampHeight - 8f));
            AddShadow(AddText(text, _art.Header, 36, ReadyBadgeColour, TextAnchor.MiddleCenter, Lang.T("LOCKED IN", "ĐÃ CHỐT"), true).gameObject);
            card.Stamp.gameObject.SetActive(false);
        }

        /// <summary>A list's gliding highlight (see <see cref="FocusBar"/>), hidden until a row is focused.</summary>
        private static FocusBar BuildFocus(RectTransform parent, Color tint, float alpha)
        {
            var focus = new FocusBar();
            focus.Rect = Child("Focus", parent, Vector2.zero, new Vector2(RowWidth, RowStep));
            Image back = AddImage(focus.Rect, SpecialFx.RoundBox, tint);
            back.type = Image.Type.Sliced;
            back.color = WithAlpha(tint, alpha);
            RectTransform edge = Child("Edge", focus.Rect);
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.offsetMin = new Vector2(3f, 4f);
            edge.offsetMax = new Vector2(7f, -4f);
            AddImage(edge, null, tint);
            focus.Rect.gameObject.SetActive(false);
            return focus;
        }

        private CardButton BuildButton(RectTransform parent, string name, float y, string label)
        {
            return BuildButton(parent, name, 0f, y, ButtonWidth, label);
        }

        private CardButton BuildButton(RectTransform parent, string name, float x, float y, float width, string label)
        {
            var button = new CardButton();
            button.Root = Child(name, parent, new Vector2(x, y), new Vector2(width, ButtonHeight));
            button.Back = AddImage(Stretch(Child("Back", button.Root)), SpecialFx.RoundBox, ButtonColour);
            button.Back.type = Image.Type.Sliced;
            RectTransform frame = Stretch(Child("Frame", button.Root));
            frame.offsetMin = new Vector2(-3f, -3f);
            frame.offsetMax = new Vector2(3f, 3f);
            button.Frame = AddImage(frame, SpecialFx.RoundFrame, TitleColour);
            button.Frame.type = Image.Type.Sliced;
            button.Frame.enabled = false;
            RectTransform text = Child("Label", button.Root, new Vector2(0f, 1f), new Vector2(width - 16f, ButtonHeight - 4f));
            button.Label = AddText(text, _art.Header, 22, TitleColour, TextAnchor.MiddleCenter, label, true);
            AddShadow(button.Label.gameObject);
            return button;
        }

        /// <summary>The SETTINGS panel: the keys and the skill bar, over the card while it is open.</summary>
        private void BuildSettingsPanel(Card card, int arrowIndex)
        {
            RectTransform panel = Child("SettingsPanel", card.Root, new Vector2(0f, (PanelTop + PanelBottom) / 2f),
                new Vector2(RowWidth + 24f, PanelTop - PanelBottom));
            Image back = AddImage(panel, SpecialFx.RoundBox, PanelBackColour);
            back.type = Image.Type.Sliced;
            back.color = PanelBackColour;
            RectTransform frame = Stretch(Child("Frame", panel));
            frame.offsetMin = new Vector2(-3f, -3f);
            frame.offsetMax = new Vector2(3f, 3f);
            Image frameImage = AddImage(frame, SpecialFx.RoundFrame, card.Tint);
            frameImage.type = Image.Type.Sliced;
            frameImage.color = WithAlpha(card.Tint, 0.85f);

            // Rows are placed in the card's own units, from the card's centre.
            float centre = (PanelTop + PanelBottom) / 2f;
            RectTransform title = Child("Title", panel, new Vector2(0f, PanelTitleY - centre), new Vector2(RowWidth, 40f));
            card.PanelTitle = AddText(title, _art.Header, 30, PointsColour, TextAnchor.MiddleCenter, Lang.T("SETTINGS", "CÀI ĐẶT"), true);
            AddShadow(card.PanelTitle.gameObject);
            AddImage(Child("Line", panel, new Vector2(0f, PanelTitleY - centre - 24f), new Vector2(RowWidth - 24f, 2f)), null,
                WithAlpha(PointsColour, 0.4f));

            string[] names = SettingNames;
            card.SettingFocus = BuildFocus(panel, card.Tint, 0.22f);
            card.SettingValues = new string[SettingCount];
            card.SettingWaiting = new bool[SettingCount];
            card.Settings = new SettingRow[SettingCount];
            for (int i = 0; i < SettingCount; i++)
            {
                var row = new SettingRow();
                bool stepped = i == BarSetting || i == SizeSetting;
                row.Root = Child("Setting" + i, panel, new Vector2(0f, SettingTop - SettingStep * i - centre), new Vector2(RowWidth, SettingStep - 6f));
                RectTransform name = Child("Name", row.Root, new Vector2(SettingNameX, 0f), new Vector2(SettingNameWidth, SettingStep - 12f));
                row.Name = AddText(name, _art.Header, 18, SettingNameColour, TextAnchor.MiddleLeft, names[i], true);

                RectTransform pill = Child("Pill", row.Root, new Vector2(SettingValueX, 0f), new Vector2(SettingValueWidth, SettingPillHeight));
                row.Pill = AddImage(pill, SpecialFx.RoundBox, PillColour);
                row.Pill.type = Image.Type.Sliced;
                row.Pill.color = PillColour;
                RectTransform pillFrame = Stretch(Child("Frame", pill));
                pillFrame.offsetMin = new Vector2(-2f, -2f);
                pillFrame.offsetMax = new Vector2(2f, 2f);
                row.PillFrame = AddImage(pillFrame, SpecialFx.RoundFrame, PointsColour);
                row.PillFrame.type = Image.Type.Sliced;
                row.PillFrame.enabled = false;
                RectTransform value = Child("Value", pill, Vector2.zero,
                    new Vector2(stepped ? SteppedValueWidth : SettingValueWidth - 12f, SettingPillHeight - 4f));
                row.Value = AddText(value, _art.Header, 21, Color.white, TextAnchor.MiddleCenter, "", true);
                AddShadow(row.Value.gameObject);
                card.Settings[i] = row;
            }
            BuildSetPreview(card, panel, centre);
            card.SettingLeft = Arrow(panel, "L", arrowIndex, SettingArrowLeftX);
            card.SettingRight = Arrow(panel, "R", arrowIndex, SettingArrowRightX);
            card.SettingsPanel = panel;
            panel.gameObject.SetActive(false);
        }

        // The SAVED SETS preview, in the card's units: under the list's last row, down to the panel's bottom.
        private const float PreviewTop = -30f;
        private const float PreviewLineStep = 19f;
        private const float PreviewIconScale = 0.8f;

        /// <summary>The SAVED SETS panel's preview of the highlighted set: a line about it, its picks as the card's icons, and its skill changes in two columns.</summary>
        private void BuildSetPreview(Card card, RectTransform panel, float centre)
        {
            RectTransform root = Child("SetPreview", panel, new Vector2(0f, -centre), new Vector2(RowWidth, 10f));
            card.Preview = root;
            AddImage(Child("Line", root, new Vector2(0f, PreviewTop), new Vector2(RowWidth - 24f, 2f)), null, WithAlpha(PointsColour, 0.4f));
            card.PreviewTitle = AddText(Child("Title", root, new Vector2(0f, PreviewTop - 17f), new Vector2(RowWidth - 12f, 24f)),
                _art.Header, 16, NeutralColour, TextAnchor.MiddleCenter, "", true);

            int count = SpecialCatalog.SlotCount;
            float size = IconSize * PreviewIconScale;
            float total = (count - 1) * IconGap;
            for (int i = 0; i < count; i++) total += size * SlotIcon.SizeOf(SpecialCatalog.SlotAtRow(i));
            float x = -total / 2f - QuirkTagOverhang / 2f;
            card.PreviewIcons = new SlotIcon[count];
            for (int i = 0; i < count; i++)
            {
                SpecialSlot shows = SpecialCatalog.SlotAtRow(i);
                float each = size * SlotIcon.SizeOf(shows);
                var icon = new SlotIcon(root, shows, each, _art.Header);
                icon.Root.anchoredPosition = new Vector2(x + each / 2f, PreviewTop - 56f);
                x += each + IconGap;
                card.PreviewIcons[i] = icon;
            }

            // Every skill, in the card's order: five on the left, four on the right.
            card.PreviewLines = new Text[SkillStats.Count];
            for (int i = 0; i < card.PreviewLines.Length; i++)
                card.PreviewLines[i] = AddText(Child("Skill" + i, root,
                    new Vector2((i < 5 ? -1f : 1f) * (RowWidth / 4f - 3f), PreviewTop - 92f - PreviewLineStep * (i % 5)),
                    new Vector2(RowWidth / 2f - 14f, PreviewLineStep)), _art.Header, 16, TitleColour, TextAnchor.MiddleCenter, "", true);
            root.gameObject.SetActive(false);
        }

        private Row BuildRow(RectTransform parent, int index)
        {
            var row = new Row();
            float y = RowY(index);
            row.Root = Child("Skill" + index, parent, new Vector2(0f, y), new Vector2(RowWidth, RowStep - 3f));

            RectTransform name = Child("Name", row.Root, new Vector2(NameX, 0f), new Vector2(NameWidth, RowStep - 5f));
            AddShadow(AddText(name, _art.Header, 21, TitleColour, TextAnchor.MiddleLeft, SkillStats.Names[index], true).gameObject);

            int max = SkillStats.MaxLevel;
            float pip = (PipsWidth - 2f * PipGap - (2 * max - 2) * PipGap) / (2 * max);
            row.Minus = new Image[max];
            row.Plus = new Image[max];
            for (int k = 0; k < max; k++)
            {
                float offset = PipGap + pip / 2f + k * (pip + PipGap);
                row.Minus[k] = AddImage(Child("Minus" + k, row.Root, new Vector2(PipsX - offset, 0f),
                    new Vector2(pip, PipHeight)), null, EmptyPipColour);
                row.Plus[k] = AddImage(Child("Plus" + k, row.Root, new Vector2(PipsX + offset, 0f),
                    new Vector2(pip, PipHeight)), null, EmptyPipColour);
            }
            // A small mark at 0, between the red and green pips.
            AddImage(Child("Zero", row.Root, new Vector2(PipsX, 0f), new Vector2(2f, PipHeight + 8f)), null,
                new Color(1f, 1f, 1f, 0.6f));

            RectTransform percent = Child("Effect", row.Root, new Vector2(PercentX, 0f), new Vector2(PercentWidth, RowStep - 5f));
            row.Percent = AddText(percent, _art.Body, 20, NeutralColour, TextAnchor.MiddleRight, "", true);
            AddShadow(row.Percent.gameObject);
            return row;
        }

        /// <summary>The special picks by name, in slot order ("BLINK, PACK MULE, HEAVY BOOTS +2"); null with none.</summary>
        private static string PicksSummary(int[] specials)
        {
            if (specials == null) return null;
            var names = new List<string>();
            for (int row = 0; row < SpecialCatalog.SlotCount; row++)
            {
                int slot = (int)SpecialCatalog.SlotAtRow(row);
                SpecialInfo info = slot < specials.Length ? SpecialCatalog.Info((Special)specials[slot]) : null;
                if (info == null) continue;
                names.Add(info.Kind == SpecialKind.Quirk ? info.Name + " +" + info.Refund : info.Name);
            }
            return names.Count > 0 ? string.Join(", ", names.ToArray()) : null;
        }

        /// <summary>
        /// <see cref="PicksSummary"/>, worked out again only when the card's picks or its quirk's
        /// refund change (a client takes the host's quirk table while the screen is open).
        /// </summary>
        private static string Summary(Card card, int[] specials)
        {
            int refund = SpecialCatalog.Refund(specials);
            if (!SameLoadout(card.SummaryOf, specials) || card.SummaryRefund != refund)
            {
                card.SummaryOf = specials != null ? (int[])specials.Clone() : null;
                card.SummaryRefund = refund;
                card.Summary = PicksSummary(specials);
                card.EditText = null;
            }
            return card.Summary;
        }

        private static bool SameLoadout(int[] a, int[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>The line under the rows: what the highlighted skill, button or setting does.</summary>
        private static string DescriptionFor(Card card, int selected, CardInfo info)
        {
            if (info.SetsOpen) return info.SetAbout;
            if (info.SettingsOpen) return SettingDescription(info);
            if (selected < 0) return "";
            if (selected < SkillStats.Count) return SkillStats.Descriptions[selected];
            if (selected == EditRow)
            {
                // The picks, and how much of the passive budget they use (built again only when they change).
                string picks = Summary(card, info.Specials);
                int used = SpecialCatalog.PassiveLevels(info.Specials, -1), budget = SpecialCatalog.PassiveBudget;
                if (card.EditText == null || card.EditUsed != used || card.EditBudget != budget)
                {
                    card.EditUsed = used;
                    card.EditBudget = budget;
                    card.EditText = picks != null ? picks + ". " + Lang.F("PASSIVES {0}/{1}", "BỊ ĐỘNG {0}/{1}", used, budget)
                        : Lang.T("No special skills yet. SELECT to choose your actives, passives and quirk",
                            "Chưa có kỹ năng đặc biệt nào. Bấm CHỌN để lấy kỹ năng chủ động, bị động và tật");
                }
                return card.EditText;
            }
            if (selected == SettingsRow)
            {
                if (card.SettingsTextOf == null) card.SettingsTextOf = new string[4];
                string[] of = card.SettingsTextOf;
                if (card.SettingsText == null || of[0] != info.KeyName || of[1] != info.SwitchKeyName || of[2] != info.DetailsKeyName
                    || of[3] != info.Skill2KeyName)
                {
                    of[0] = info.KeyName;
                    of[1] = info.SwitchKeyName;
                    of[2] = info.DetailsKeyName;
                    of[3] = info.Skill2KeyName;
                    card.SettingsText = Lang.F("Skill key {0}, skill 2 key {3}, switch key {1}, info key {2}. SELECT to change",
                        "Phím kỹ năng {0}, phím kỹ năng 2 {3}, phím đổi {1}, phím xem {2}. Bấm CHỌN để đổi", info.KeyName, info.SwitchKeyName, info.DetailsKeyName, info.Skill2KeyName);
                }
                return card.SettingsText;
            }
            if (selected == SetsRow)
                return info.SetCount > 0
                    ? Lang.F("Load one of your {0} saved sets, or save this build as a new one. SELECT to open",
                        "Lấy một trong {0} bộ đã lưu, hoặc lưu lựa chọn này thành bộ mới. Bấm CHỌN để mở", info.SetCount)
                    : Lang.T("Save this build as a set, to load it again later. SELECT to open",
                        "Lưu lựa chọn này thành một bộ để lần sau dùng lại. Bấm CHỌN để mở");
            return "";
        }

        /// <summary>What the highlighted row of the SETTINGS panel does (or how to set it, while setting it).</summary>
        private static string SettingDescription(CardInfo info)
        {
            switch (info.Setting)
            {
                case KeySetting:
                    return info.Capturing
                        ? (info.Keyboard
                            ? Lang.T("Press any key now (Esc: cancel, Backspace: back to emote)", "Bấm một phím bất kỳ (Esc: hủy, Backspace: về phím biểu cảm)")
                            : Lang.T("Press any button now: shoulders, triggers, d-pad... (Start: cancel, Y: back to emote)", "Bấm một nút bất kỳ: vai, cò, d-pad... (Start: hủy, Y: về nút biểu cảm)"))
                        : Lang.T("The key or button that uses the skill in your ACTIVE 1 slot. SELECT to change it",
                            "Phím hoặc nút dùng kỹ năng ở ô CHỦ ĐỘNG 1. Bấm CHỌN để đổi");
                case SwitchSetting:
                    return info.Capturing
                        ? (info.Keyboard
                            ? Lang.T("Press any key now (Esc: cancel, Backspace: automatic)", "Bấm một phím bất kỳ (Esc: hủy, Backspace: tự động)")
                            : Lang.T("Press any button now (Start: cancel, the same button again: none)", "Bấm một nút bất kỳ (Start: hủy, bấm lại nút cũ: bỏ nút)"))
                        : Lang.T("With two actives, the key or button that swaps the skills in your ACTIVE 1 and ACTIVE 2 slots. SELECT to change it",
                            "Khi có hai kỹ năng chủ động: phím hoặc nút đổi chỗ ô CHỦ ĐỘNG 1 và CHỦ ĐỘNG 2. Bấm CHỌN để đổi");
                case Skill2Setting:
                    return info.Capturing
                        ? (info.Keyboard
                            ? Lang.T("Press any key now (Esc: cancel, Backspace: no key)", "Bấm một phím bất kỳ (Esc: hủy, Backspace: bỏ phím)")
                            : Lang.T("Press any button now (Start: cancel, the same button again: none)", "Bấm một nút bất kỳ (Start: hủy, bấm lại nút cũ: bỏ nút)"))
                        : Lang.T("The key or button that uses the skill in your ACTIVE 2 slot. SELECT to change it",
                            "Phím hoặc nút dùng kỹ năng ở ô CHỦ ĐỘNG 2. Bấm CHỌN để đổi");
                case DetailsSetting:
                    string detailsKey = info.DetailsKeyName;
                    return info.Capturing
                        ? (info.Keyboard
                            ? Lang.T("Press any key now (Esc: cancel, Backspace: no key)", "Bấm một phím bất kỳ (Esc: hủy, Backspace: bỏ phím)")
                            : Lang.T("Press any button now (Start: cancel, the same button again: none)", "Bấm một nút bất kỳ (Start: hủy, bấm lại nút cũ: bỏ nút)"))
                        : detailsKey == null || detailsKey == "NONE" || detailsKey == Lang.T("NONE", "KHÔNG CÓ")
                            ? Lang.T("In the kitchen, a key shows or hides your skills' details. SELECT to change it",
                                "Đặt một phím để hiện/ẩn chi tiết kỹ năng khi đang nấu. Bấm CHỌN để đổi")
                            : Lang.F("In the kitchen, {0} shows or hides your skills' details. SELECT to change it",
                                "Khi đang nấu, bấm {0} để hiện/ẩn chi tiết kỹ năng. Bấm CHỌN để đổi", detailsKey);
                case BarSetting:
                    return Lang.T("Your skill bar in the kitchen: on screen, over your chef or hidden. LEFT / RIGHT to change",
                        "Thanh kỹ năng khi nấu: trên màn hình, trên đầu đầu bếp hoặc ẩn đi. TRÁI / PHẢI để đổi");
                case SizeSetting:
                    return Lang.T("How big your skill bar is, on screen and over your head. LEFT / RIGHT to change",
                        "Thanh kỹ năng to hay nhỏ (trên màn hình lẫn trên đầu). TRÁI / PHẢI để đổi");
                default:
                    return info.Placing
                        ? Lang.T("Move the bar with the directions. SELECT: done, BACK: cancel, HIDE: back to automatic",
                            "Dời thanh bằng các phím hướng. CHỌN: xong, QUAY LẠI: hủy, ẨN: về tự động")
                        : Lang.T("Where your bar sits on screen: automatic, or anywhere you put it. SELECT to move it",
                            "Thanh nằm đâu trên màn hình: tự động, hoặc chỗ bạn tự đặt. Bấm CHỌN để dời");
            }
        }

        private Image Arrow(RectTransform parent, string side, int colourIndex, float x)
        {
            Sprite sprite = _art.Get("UI_ChefSelectArrows" + side + "_" + GameArt.ArrowColours[colourIndex]);
            if (sprite == null)
                sprite = _art.Get(side == "L" ? "t_ui_arrow_left_standard_01" : "t_ui_arrow_right_standard_01");
            RectTransform rect = Child("Arrow" + side, parent, new Vector2(x, RowTop), new Vector2(16f, 26f));
            Image image = AddImage(rect, sprite, GameArt.ArrowTints[colourIndex]);
            image.preserveAspect = true;
            return image;
        }

        private void BuildLegend(PlayerInputLookup.Player player, string skipLabel)
        {
            RectTransform bar = Child("Legend", _dialog, Vector2.zero, new Vector2(1600f, 64f));
            // Anchored to the dialog's bottom edge, so it stays put when the dialog resizes.
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, LegendY);
            AddImage(bar, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform items = Child("Items", bar, new Vector2(0f, 2f), new Vector2(1560f, 56f));
            HorizontalLayoutGroup row = MakeRow(items, 8f);

            // The directions aren't listed: moving with them is a given.
            AddLockInIcon(row.transform, player);
            AddLabel(row.transform, _art.Header, 28, TitleColour, Lang.T("LOCK IN", "CHỐT"));
            Spacer(row.transform, 18f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UICancel, player, 42f, Lang.T("BACK", "QUAY LẠI"), _art.Header);
            AddLabel(row.transform, _art.Header, 28, TitleColour, Lang.T("UNDO", "BỎ CHỐT"));
            Spacer(row.transform, 18f);
            GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UIChangeMode, player, 42f, "TAB", _art.Header);
            AddLabel(row.transform, _art.Header, 28, TitleColour, Lang.T("HIDE", "ẨN"));
            Spacer(row.transform, 18f);
            // Skip on the keyboard is Esc (see SkillSelectScreen), whatever the game binds to its Skip.
            if (SpecialInput.IsKeyboard(player))
                GameArt.AddIcon(row.transform, GameArt.KeySprite("Escape"), 42f, GameArt.KeyLabel("Escape"), _art.Header);
            else
                GameArt.AddButtonIcon(row.transform, PlayerInputLookup.LogicalButtonID.UISkip, player, 42f, Lang.T("SKIP", "BỎ QUA"), _art.Header);
            Text skip = AddLabel(row.transform, _art.Header, 28, TitleColour, skipLabel);

            // Shown instead of everything else while the screen is hidden to look at the kitchen.
            RectTransform peekBar = Child("Peek", _root.transform, Vector2.zero, new Vector2(620f, 64f));
            peekBar.anchorMin = peekBar.anchorMax = new Vector2(0.5f, 1f);
            peekBar.anchoredPosition = new Vector2(0f, PeekHiddenY);
            _peekGroup = peekBar.gameObject.AddComponent<CanvasGroup>();
            AddImage(peekBar, _art.Get(GameArt.LegendSprite), new Color(0.2f, 0.42f, 0.55f, 1f));
            RectTransform peekItems = Child("Items", peekBar, new Vector2(0f, 2f), new Vector2(600f, 56f));
            HorizontalLayoutGroup peekRow = MakeRow(peekItems, 8f);
            GameArt.AddButtonIcon(peekRow.transform, PlayerInputLookup.LogicalButtonID.UIChangeMode, player, 42f, "TAB", _art.Header);
            AddLabel(peekRow.transform, _art.Header, 28, TitleColour, Lang.T("SHOW SKILLS", "HIỆN KỸ NĂNG"));
            _peek = peekBar.gameObject;
            _peek.SetActive(false);

            // Fills under the skip label while the button is held, like the game's cutscene skip.
            // A child of the label, so the row's layout leaves it alone.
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
            AddImage(_skipFill, null, ReadyBadgeColour);
            _skipTrack = track.gameObject;
            ShowSkipProgress(0f);
        }

        /// <summary>The screen is hidden so the players can look at the kitchen.</summary>
        internal bool Hidden
        {
            get { return _hidden; }
        }

        /// <summary>
        /// Hides the dialog and the dimming (leaving a small "show skills" bar), or shows them
        /// again. Both are animated by <see cref="Render"/>, starting from wherever the last
        /// change had got to, so a quick hide-and-show doesn't jump.
        /// </summary>
        internal void SetHidden(bool hidden)
        {
            if (!IsAlive || _closing || _hidden == hidden) return;
            float now = Time.unscaledTime;
            _shownFrom = ShownAmount(now);
            _changedAt = now;
            _hidden = hidden;
        }

        /// <summary>How far shown the dialog is: 0 hidden, 1 fully shown.</summary>
        private float ShownAmount(float now)
        {
            float seconds = _hidden ? HideSeconds : OpenSeconds;
            float progress = Mathf.Clamp01((now - _changedAt) / seconds);
            return Mathf.Lerp(_shownFrom, _hidden ? 0f : 1f, progress);
        }

        /// <summary>
        /// Poses the dialog, the dimming and the "show skills" bar for <paramref name="shown"/>:
        /// opening pops the dialog in (grow with a little overshoot, fade in); hiding shrinks and
        /// fades it while the bar drops in from the top.
        /// </summary>
        private void ApplyShown(float shown, float now)
        {
            bool showing = !_hidden;
            float fade = showing ? Mathf.Clamp01(shown * 2f) : shown;
            float scale = Mathf.LerpUnclamped(HiddenScale, 1f, showing ? EaseOutBack(shown) : shown);
            _dialog.localScale = new Vector3(scale, scale, 1f);
            if (_dialogGroup != null) _dialogGroup.alpha = fade;
            bool dialogOn = showing || shown > 0f;
            if (_dialog.gameObject.activeSelf != dialogOn) _dialog.gameObject.SetActive(dialogOn);
            Color dim = DimColour;
            dim.a = DimAlpha * fade;
            _dim.color = dim;

            if (_peek == null) return;
            // The bar comes in as the dialog goes, and leaves quickly when it comes back.
            float peek = showing ? Mathf.Clamp01(1f - shown * 3f) : 1f - shown;
            bool peekOn = peek > 0f;
            if (_peek.activeSelf != peekOn) _peek.SetActive(peekOn);
            if (!peekOn) return;
            RectTransform bar = (RectTransform)_peek.transform;
            bar.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(PeekHiddenY, PeekY, EaseOutBack(peek)));
            bar.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(now * 3f));
            if (_peekGroup != null) _peekGroup.alpha = Mathf.Clamp01(peek * 1.5f);
        }

        /// <summary>
        /// Fades the screen out (shrinking the dialog a little), then destroys it. The screen is
        /// finished as far as the caller is concerned: it is no longer alive and draws nothing new.
        /// </summary>
        internal void Close()
        {
            if (_root == null) return;
            if (_closing) return;
            if (!_root.activeInHierarchy)
            {
                Destroy();
                return;
            }
            ShowPreviews(new List<BarPreview>());
            _closing = true;
            _closedAt = Time.unscaledTime;
            _closeDialogAlpha = _dialog != null && _dialog.gameObject.activeSelf && _dialogGroup != null ? _dialogGroup.alpha : 0f;
            _closeScale = _dialog != null ? _dialog.localScale.x : 1f;
            _closeDim = _dim != null ? _dim.color.a : 0f;
            _closePeekAlpha = _peek != null && _peek.activeSelf && _peekGroup != null ? _peekGroup.alpha : 0f;
            _skipTrack = null;
            _root.AddComponent<CloseFade>().View = this;
        }

        /// <summary>One frame of the close fade; true once it has finished.</summary>
        private bool StepClose()
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - _closedAt) / CloseSeconds);
            float left = 1f - progress * progress;
            if (_dialog != null)
            {
                float scale = Mathf.Lerp(ClosedScale * _closeScale, _closeScale, left);
                _dialog.localScale = new Vector3(scale, scale, 1f);
            }
            if (_dialogGroup != null) _dialogGroup.alpha = _closeDialogAlpha * left;
            if (_dim != null)
            {
                Color dim = DimColour;
                dim.a = _closeDim * left;
                _dim.color = dim;
            }
            if (_peekGroup != null) _peekGroup.alpha = _closePeekAlpha * left;
            return progress >= 1f;
        }

        /// <summary>Runs the close fade on the screen's own object (the screen's loop has ended by then).</summary>
        private sealed class CloseFade : MonoBehaviour
        {
            internal SkillSelectView View;

            private void Update()
            {
                bool done;
                try
                {
                    done = View == null || View.StepClose();
                }
                catch (Exception error)
                {
                    Plugin.Log.LogDebug("Màn chọn kỹ năng không mờ dần được: " + error.Message);
                    done = true;
                }
                if (!done) return;
                if (View != null) View.Destroy();
                else Object.Destroy(gameObject);
                View = null;
            }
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
        /// Draws one frame. <paramref name="waitingForHost"/>: online, and the host's screen isn't
        /// open yet. <paramref name="everyoneReady"/>: every player who can lock in has.
        /// </summary>
        internal void Render(List<CardInfo> infos, bool everyoneReady, bool waitingForHost)
        {
            if (!IsAlive) return;
            SetCards(infos);
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            ApplyShown(ShownAmount(now), now);
            if (everyoneReady && !_everyone) _everyoneAt = now;
            _everyone = everyoneReady;

            int counted = 0, ready = 0;
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 3f));
            for (int i = 0; i < _cards.Count && i < infos.Count; i++)
            {
                Card card = _cards[i];
                CardInfo info = infos[i];
                SkillSync.CardState state = info.State;
                if (state != SkillSync.CardState.NoMod) counted++;
                if (state == SkillSync.CardState.Ready) ready++;
                bool isReady = state == SkillSync.CardState.Ready;
                bool known = state == SkillSync.CardState.Choosing || isReady;
                bool choosing = card.IsLocal && state == SkillSync.CardState.Choosing;
                ShowPortrait(card.Portrait, info.Chef);

                // Rows: levels (a changed pip pops, on other players' cards too), and the focus
                // gliding to the row this player is on.
                int selected = choosing ? info.Selected : -1;
                for (int s = 0; s < card.Rows.Length; s++)
                {
                    int level = known && info.Levels != null && s < info.Levels.Length ? info.Levels[s] : 0;
                    // Only the levels this skill can really go down to get a pip (a quirk that
                    // takes a skill away stops it at 0).
                    int floor = SkillStats.MinLevel((Skill)s, known ? info.Specials : null);
                    ShowLevel(card.Rows[s], (Skill)s, level, floor, card.Initialised, now);
                    AnimateRow(card.Rows[s], now);
                }
                GlideFocus(card, selected, card.Initialised ? dt : 0f);
                for (int s = 0; s < card.Icons.Length; s++)
                {
                    var shows = (int)SpecialCatalog.SlotAtRow(s);
                    int pick = known && info.Specials != null && shows < info.Specials.Length ? info.Specials[shows] : 0;
                    if (card.Icons[s].Show((Special)pick) && card.Initialised) card.IconPunchAt[s] = now;
                    SetScale(card.Icons[s].Root, Punch(now - card.IconPunchAt[s], 0.15f));
                    card.Icons[s].Tick(now);
                }
                ShowKeyTags(card, info);
                ShowButton(card.EditButton, selected >= 0 && selected == EditRow, pulse);
                ShowButton(card.SettingsButton, selected >= 0 && selected == SettingsRow, pulse);
                ShowButton(card.SetsButton, selected >= 0 && selected == SetsRow, pulse);
                card.RowsGroup.alpha = known ? 1f : 0.35f;

                // What the highlighted row does (it changes as the pick under it changes), or for
                // a moment why the lock-in was refused. Other players' cards, and locked-in ones,
                // name their specials (the icons alone don't).
                float deniedAge = now - info.DeniedAt;
                string about = !string.IsNullOrEmpty(info.DeniedReason) && deniedAge >= 0f && deniedAge < 2f
                    ? info.DeniedReason
                    : choosing ? DescriptionFor(card, selected, info) : known ? Summary(card, info.Specials) ?? "" : "";
                float noticeAge = now - info.NoticeAt;
                if (!string.IsNullOrEmpty(info.Notice) && noticeAge >= 0f && noticeAge < 2.5f && !info.Capturing) about = info.Notice;
                ShowSettings(card, info, choosing, pulse, now, dt);
                if (!card.Initialised || card.ShownSelected != selected || card.Description.text != about)
                {
                    card.ShownSelected = selected;
                    card.Description.text = about;
                }

                if (!card.Initialised || card.ShownState != state)
                {
                    // Locking in punches the card as the stamp lands; unlocking straight away.
                    if (card.Initialised && isReady != (card.ShownState == SkillSync.CardState.Ready))
                        card.ReadyPunchAt = now + (isReady ? SlamSeconds : 0f);
                    card.ShownState = state;
                    card.Badge.SetActive(isReady);
                    card.Hint.SetActive(!isReady);
                    card.Panel.color = isReady ? card.PanelReadyColour
                        : state == SkillSync.CardState.Choosing ? card.PanelColour : card.PanelIdleColour;
                }
                ShowStamp(card, isReady, now);
                // A locked-in badge breathes while others are still choosing, and pops when everyone is in.
                if (isReady)
                {
                    float badge = everyoneReady ? PunchAmount(now - _everyoneAt, 0.15f) : 1f + 0.03f * Mathf.Sin(now * 3f);
                    SetScale(card.Badge.transform, new Vector3(badge, badge, 1f));
                }

                ShowPoints(card, known ? info.FreePoints : UnknownPoints, choosing, info.DeniedAt, pulse, now);

                // The lock-in part always says LOCK IN (or what another player is doing); SELECT's
                // own button is shown with what it does, only on rows where it does something.
                card.HintText.text = HintFor(card.IsLocal, state);
                string pickHint = choosing ? PickHint(selected, info) : null;
                if (card.PickPart != null)
                {
                    if (card.PickPart.activeSelf != (pickHint != null)) card.PickPart.SetActive(pickHint != null);
                    if (pickHint != null && card.PickText.text != pickHint) card.PickText.text = pickHint;
                }
                // While the SETTINGS panel is open, BACK closes it; LOCK IN waits until then.
                bool settingsOpen = choosing && info.SettingsOpen;
                if (card.ClosePart != null && card.ClosePart.activeSelf != settingsOpen) card.ClosePart.SetActive(settingsOpen);
                if (card.ClosePart != null && card.LockGroup.gameObject.activeSelf == settingsOpen) card.LockGroup.gameObject.SetActive(!settingsOpen);
                // Locking in only works at exactly 0 points, and not while setting a key or placing the bar.
                card.LockGroup.alpha = choosing && (card.ShownFree != 0 || info.Capturing || info.Placing) ? 0.4f : 1f;
                // Other players' "choosing..." / "loading..." breathe so it reads as live (through the
                // group's alpha, which doesn't make the text lay itself out again every frame).
                bool breathe = !card.IsLocal && (state == SkillSync.CardState.Choosing || state == SkillSync.CardState.Loading);
                card.HintGroup.alpha = breathe ? pulse : 1f;

                if (card.Left != null) ShowArrows(card, info, selected, card.ShownFree, now);
                ScrollRows(card, selected, now);
                card.Initialised = true;
                SetScale(card.Root, Punch(now - card.ReadyPunchAt, 0.06f));
            }

            ShowTag(everyoneReady, waitingForHost, ready, counted, now);
        }

        /// <summary>
        /// The ready tag: LET'S COOK! once everyone is in, WAITING FOR HOST (breathing), or how many
        /// are ready. It pops whenever that changes; its text is only built then.
        /// </summary>
        private void ShowTag(bool everyoneReady, bool waitingForHost, int ready, int counted, float now)
        {
            int state = everyoneReady ? -1 : waitingForHost ? -2 : counted > 1 ? ready * 64 + counted : -3;
            if (state != _tagState)
            {
                if (_tagState != int.MinValue && state != -3) _tagPunchAt = now;
                _tagState = state;
                ShowTag(state != -3);
                if (everyoneReady)
                {
                    _tag.text = Lang.T("LET'S COOK!", "VÀO BẾP THÔI!");
                    _tag.color = ReadyBadgeColour;
                }
                else if (waitingForHost)
                {
                    _tag.text = Lang.T("WAITING FOR HOST", "CHỜ CHỦ PHÒNG");
                    _tag.color = TitleColour;
                }
                else if (state != -3)
                {
                    _tag.text = Lang.F("READY {0}/{1}", "SẴN SÀNG {0}/{1}", ready, counted);
                    _tag.color = ready > 0 ? ReadyBadgeColour : TitleColour;
                }
                if (_tagBack != null && _tagBack.sprite != null) _tagBack.color = everyoneReady ? TagReadyColour : Color.white;
            }
            float scale = PunchAmount(now - _tagPunchAt, 0.14f);
            if (waitingForHost && !everyoneReady) scale *= 1f + 0.03f * Mathf.Sin(now * 3f);
            SetScale(_tagBox, new Vector3(scale, scale, 1f));
        }

        /// <summary>
        /// The points line: the number ticks (pops, flashing white) when it changes, in a pill
        /// framed gold while there are points to spend (pulsing on this player's own card), green
        /// once balanced and red when over; a refused lock-in flashes it red.
        /// </summary>
        private static void ShowPoints(Card card, int free, bool choosing, float deniedAt, float pulse, float now)
        {
            if (!card.Initialised || card.ShownFree != free)
            {
                if (card.Initialised && free != UnknownPoints && card.ShownFree != UnknownPoints) card.PointsPunchAt = now;
                card.ShownFree = free;
                card.Points.text = PointsText(free);
                bool pill = free != UnknownPoints;
                if (card.PointsPill.gameObject.activeSelf != pill) card.PointsPill.gameObject.SetActive(pill);
                if (pill)
                {
                    // Measured at full size: with best fit on, the preferred width can come out at the smallest size.
                    card.Points.resizeTextForBestFit = false;
                    float width = card.Points.preferredWidth;
                    card.Points.resizeTextForBestFit = true;
                    card.PointsPill.sizeDelta = new Vector2(Mathf.Clamp(width + 34f, 140f, RowWidth - 20f), card.PointsPill.sizeDelta.y);
                }
            }
            float denied = now - deniedAt;
            bool flash = denied >= 0f && denied < DeniedSeconds;
            Color colour = flash || free < 0 ? NerfColour : free == 0 ? BuffColour : PointsColour;
            float tick = (now - card.PointsPunchAt) / (PunchSeconds * 1.5f);
            card.Points.color = tick >= 0f && tick < 1f ? Color.Lerp(Color.white, colour, tick) : colour;
            card.PointsFrame.color = choosing && free > 0 && !flash ? Color.Lerp(colour, Color.white, 0.4f * pulse) : colour;
            float scale = Mathf.Max(PunchAmount(denied * PunchSeconds / DeniedSeconds, 0.18f), PunchAmount(now - card.PointsPunchAt, 0.25f));
            var size = new Vector3(scale, scale, 1f);
            SetScale(card.Points.rectTransform, size);
            SetScale(card.PointsPill, size);
        }

        /// <summary>
        /// The LOCKED IN stamp falls onto the card (big and clear to full size), lands with a small
        /// squash and a green splash, and lifts off quickly when the player unlocks.
        /// </summary>
        private static void ShowStamp(Card card, bool locked, float now)
        {
            if (locked != card.StampIn)
            {
                card.StampIn = locked;
                // A card that is already locked in when it's built shows its stamp settled.
                card.StampAt = card.Initialised ? now : now - 10f;
            }
            float age = now - card.StampAt;
            GameObject stamp = card.Stamp.gameObject;
            if (!locked)
            {
                bool lifting = age < UnstampSeconds;
                if (stamp.activeSelf != lifting) stamp.SetActive(lifting);
                if (!lifting) return;
                float u = age / UnstampSeconds;
                SetScale(card.Stamp, Vector3.one * (1f + 0.15f * u));
                card.StampGroup.alpha = 1f - u;
                return;
            }
            if (!stamp.activeSelf) stamp.SetActive(true);
            float scale, alpha;
            if (age < SlamSeconds)
            {
                float t = age / SlamSeconds;
                scale = Mathf.Lerp(2.2f, 1f, t * t);
                alpha = t;
            }
            else
            {
                scale = 1f - 0.07f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - SlamSeconds) / 0.16f));
                alpha = 1f;
            }
            SetScale(card.Stamp, new Vector3(scale, scale, 1f));
            if (card.StampGroup.alpha != alpha) card.StampGroup.alpha = alpha;
            float splash = (age - SlamSeconds) / SplashSeconds;
            bool splashing = splash >= 0f && splash < 1f;
            if (card.StampSplash.enabled != splashing) card.StampSplash.enabled = splashing;
            if (!splashing) return;
            SetScale(card.StampSplash.rectTransform, Vector3.one * (1f + 0.35f * splash));
            card.StampSplash.color = WithAlpha(ReadyBadgeColour, 0.6f * (1f - splash));
        }

        /// <summary>
        /// The focused row's highlight glides there: a skill's row, the special icons with CHOOSE
        /// SKILLS under them (one control), or the SETTINGS button.
        /// </summary>
        private static void GlideFocus(Card card, int selected, float dt)
        {
            if (card.Focus == null) return;
            float x = 0f, y = 0f, width = RowWidth, height = RowStep - 3f;
            if (selected >= 0 && selected < SkillStats.Count) y = RowY(selected);
            else if (selected >= 0 && selected == EditRow)
            {
                float top = IconsY + IconSize / 2f + 7f;
                float bottom = RowCentre(EditRow) - ButtonHeight / 2f - 5f;
                y = (top + bottom) / 2f;
                height = top - bottom;
            }
            else if (selected >= 0 && (selected == SettingsRow || selected == SetsRow))
            {
                y = RowCentre(selected);
                x = selected == SetsRow ? HalfButtonX : -HalfButtonX;
                width = HalfButtonWidth + 10f;
                height = ButtonHeight + 10f;
            }
            card.Focus.Glide(selected >= 0, y, width, height, dt, x);
        }

        /// <summary>The key under each active slot (local cards): SKILL under ACTIVE 1, SKILL 2 (when set) under ACTIVE 2.</summary>
        private static void ShowKeyTags(Card card, CardInfo info)
        {
            if (card.KeyTags == null) return;
            ShowKeyTag(card, 0, info.KeyName);
            ShowKeyTag(card, 1, IsNoKey(info.Skill2KeyName) ? null : info.Skill2KeyName);
        }

        private static void ShowKeyTag(Card card, int index, string key)
        {
            GameObject tag = card.KeyTags[index];
            if (tag == null) return;
            bool show = !string.IsNullOrEmpty(key);
            if (tag.activeSelf != show) tag.SetActive(show);
            Text label = card.KeyTexts[index];
            if (!show || label.text == key) return;
            label.text = key;
            // As wide as the name, up to the room between the neighbouring icons; a longer one
            // ("D-PAD RIGHT") shrinks to fit there instead.
            label.resizeTextForBestFit = false;
            float width = label.preferredWidth + 8f;
            label.resizeTextForBestFit = true;
            var rect = (RectTransform)tag.transform;
            rect.sizeDelta = new Vector2(Mathf.Clamp(width, KeyTagHeight, IconSize + IconGap), KeyTagHeight);
        }

        /// <summary>No key is set (the screen passes NONE, in the language in use, for a missing one).</summary>
        private static bool IsNoKey(string key)
        {
            return string.IsNullOrEmpty(key) || key == "NONE" || key == Lang.T("NONE", "KHÔNG CÓ");
        }

        /// <summary>One frame of a row's change: the row and its effect punch, the changed pip pops in its colour.</summary>
        private static void AnimateRow(Row row, float now)
        {
            float age = now - row.PunchAt;
            SetScale(row.Root, Punch(age, 0.06f));
            SetScale(row.Percent.rectTransform, Punch(age, 0.3f));
            if (row.Pop == null) return;
            RectTransform pip = row.Pop.rectTransform;
            if (age < 0f || age >= PopSeconds)
            {
                pip.localScale = Vector3.one;
                row.Pop.color = row.PopColour;
                row.Pop = null;
                return;
            }
            float t = age / PopSeconds;
            float bump = Mathf.Sin(Mathf.PI * t);
            pip.localScale = new Vector3(1f + 0.35f * bump, 1f + 0.8f * bump, 1f);
            row.Pop.color = Color.Lerp(Color.white, row.PopColour, t);
        }

        /// <summary>The coloured arrows sit either side of the highlighted skill's pips.</summary>
        private static void ShowArrows(Card card, CardInfo info, int selected, int free, float now)
        {
            // Only the skill rows step with Left/Right; the buttons use SELECT.
            bool show = selected >= 0 && selected < SkillStats.Count && !info.SettingsOpen;
            card.Left.enabled = show;
            card.Right.enabled = show;
            if (!show) return;
            float y = RowY(selected);
            int max = SkillStats.MaxLevel;
            int level = info.Levels[selected];
            bool canLower = level > SkillStats.MinLevel((Skill)selected, info.Specials);
            bool canRaise = level < max;
            PlaceArrows(card.Left, card.Right, card.Tint, ArrowLeftX, ArrowRightX, y, canLower, canRaise, now);
        }

        /// <summary>
        /// A pair of arrows either side of a value, nudging outwards like the game's chef-select
        /// arrows, and faded where there's no further to go.
        /// </summary>
        private static void PlaceArrows(Image left, Image right, Color tint, float leftX, float rightX, float y,
            bool canLower, bool canRaise, float now)
        {
            float nudge = 3f * Mathf.Abs(Mathf.Sin(now * 4f));
            left.rectTransform.anchoredPosition = new Vector2(leftX - nudge, y);
            right.rectTransform.anchoredPosition = new Vector2(rightX + nudge, y);
            left.color = new Color(1f, 1f, 1f, canLower ? 1f : 0.3f);
            right.color = new Color(1f, 1f, 1f, canRaise ? 1f : 0.3f);
            if (left.sprite == null) left.color = WithAlpha(tint, left.color.a);
            if (right.sprite == null) right.color = WithAlpha(tint, right.color.a);
        }

        /// <summary>A card button: brighter, framed and pulsing while it is the highlighted row.</summary>
        private static void ShowButton(CardButton button, bool selected, float pulse)
        {
            if (button == null) return;
            button.Back.color = selected ? new Color(0.22f, 0.32f, 0.48f, 0.95f) : ButtonColour;
            button.Frame.enabled = selected;
            if (selected) button.Frame.color = Color.Lerp(PointsColour, Color.white, 0.35f * pulse);
            button.Label.color = selected ? Color.white : NeutralColour;
            float grow = selected ? 1.04f : 1f;
            SetScale(button.Root, new Vector3(grow, grow, 1f));
        }

        /// <summary>
        /// The SETTINGS panel over a local card: shown while it is open (popping in), with every
        /// setting's value, the highlighted one framed and the one being set pulsing.
        /// </summary>
        private static void ShowSettings(Card card, CardInfo info, bool choosing, float pulse, float now, float dt)
        {
            if (card.SettingsPanel == null) return;
            bool open = choosing && info.SettingsOpen;
            if (open != card.SettingsShown)
            {
                card.SettingsShown = open;
                card.SettingsPanel.gameObject.SetActive(open);
                if (open) card.SettingsOpenedAt = now;
                // The panel opens with its focus already on its row, not gliding from where it was last time.
                if (open) card.SettingFocus.Placed = false;
            }
            if (!open) return;
            if (card.SetsShown != info.SetsOpen)
            {
                // The panel switches between SETTINGS and SAVED SETS: its title, names and value boxes.
                card.SetsShown = info.SetsOpen;
                card.PanelTitle.text = info.SetsOpen ? info.SetsTitle : Lang.T("SETTINGS", "CÀI ĐẶT");
                if (card.Preview != null) card.Preview.gameObject.SetActive(info.SetsOpen);
                string[] names = SettingNames;
                for (int s = 0; s < card.Settings.Length; s++)
                {
                    SettingRow row = card.Settings[s];
                    row.Root.gameObject.SetActive(true);
                    row.Name.text = names[s];
                    // Set names are what the players read most: a little bigger than the settings' names.
                    row.Name.resizeTextMaxSize = info.SetsOpen ? 20 : 18;
                    row.Pill.enabled = true;
                    bool narrow = info.SetsOpen || s == BarSetting || s == SizeSetting;
                    row.Value.rectTransform.sizeDelta = new Vector2(narrow ? SteppedValueWidth : SettingValueWidth - 12f, SettingPillHeight - 4f);
                }
            }
            float age = Mathf.Clamp01((now - card.SettingsOpenedAt) / 0.18f);
            float scale = Mathf.LerpUnclamped(0.92f, 1f, EaseOutBack(age));
            SetScale(card.SettingsPanel, new Vector3(scale, scale, 1f));
            bool onRow = info.Setting >= 0 && info.Setting < card.Settings.Length;
            card.SettingFocus.Glide(onRow, onRow ? card.Settings[info.Setting].Root.anchoredPosition.y : 0f, RowWidth, SettingStep - 6f,
                age < 1f ? 0f : dt);
            if (info.SetsOpen)
            {
                ShowSets(card, info, pulse, now);
                return;
            }

            bool capturingSkill = info.Capturing && !info.CapturingDetails && !info.CapturingSwitch && !info.CapturingSkill2;
            bool capturingSwitch = info.Capturing && info.CapturingSwitch;
            bool capturingSkill2 = info.Capturing && info.CapturingSkill2;
            bool capturingDetails = info.Capturing && info.CapturingDetails;
            // Indexed by the rows' own constants, so the values can't drift from the names' order.
            string pressKey = Lang.T("PRESS A KEY...", "BẤM PHÍM...");
            string[] values = card.SettingValues;
            bool[] waiting = card.SettingWaiting;
            values[KeySetting] = capturingSkill ? pressKey : info.KeyName;
            values[Skill2Setting] = capturingSkill2 ? pressKey : info.Skill2KeyName;
            values[SwitchSetting] = capturingSwitch ? pressKey : info.SwitchKeyName;
            values[DetailsSetting] = capturingDetails ? pressKey : info.DetailsKeyName;
            values[BarSetting] = info.BarMode;
            values[SizeSetting] = info.BarSize;
            values[SpotSetting] = info.Placing ? Lang.T("MOVING...", "ĐANG DỜI...") : info.BarSpot;
            waiting[KeySetting] = capturingSkill;
            waiting[Skill2Setting] = capturingSkill2;
            waiting[SwitchSetting] = capturingSwitch;
            waiting[DetailsSetting] = capturingDetails;
            waiting[SpotSetting] = info.Placing;
            for (int s = 0; s < card.Settings.Length && s < values.Length; s++)
            {
                SettingRow setting = card.Settings[s];
                bool here = s == info.Setting;
                setting.Name.color = here ? TitleColour : SettingNameColour;
                setting.Pill.color = here ? PillSelectedColour : PillColour;
                setting.PillFrame.enabled = here;
                if (here) setting.PillFrame.color = Color.Lerp(PointsColour, Color.white, 0.35f * pulse);
                string value = values[s] ?? "";
                if (setting.Value.text != value)
                {
                    if (setting.Value.text != "" && !waiting[s]) setting.PunchAt = now;
                    setting.Value.text = value;
                }
                setting.Value.color = waiting[s] ? WithAlpha(PointsColour, pulse) : value == "-" ? NeutralColour : TitleColour;
                SetScale(setting.Root, Punch(now - setting.PunchAt, 0.06f));
            }

            // DISPLAY and BAR SIZE step with Left/Right: their arrows sit either side of the value.
            bool stepped = !info.Placing && (info.Setting == BarSetting || info.Setting == SizeSetting);
            card.SettingLeft.enabled = stepped;
            card.SettingRight.enabled = stepped;
            if (!stepped) return;
            bool canLower = true, canRaise = true; // the display modes wrap round
            if (info.Setting == SizeSetting)
            {
                canLower = info.BarSizePercent > SkillBarSettings.MinSize;
                canRaise = info.BarSizePercent < SkillBarSettings.MaxSize;
            }
            float y = card.Settings[info.Setting].Root.anchoredPosition.y;
            PlaceArrows(card.SettingLeft, card.SettingRight, card.Tint, SettingArrowLeftX, SettingArrowRightX, y, canLower, canRaise, now);
        }

        /// <summary>
        /// The SAVED SETS in the panel's rows: each set's name, and on the highlighted row what
        /// SELECT does to it (an arrow after it: RIGHT opens its actions), or one set's action list;
        /// rows past the list hide.
        /// </summary>
        private static void ShowSets(Card card, CardInfo info, float pulse, float now)
        {
            if (card.PanelTitle.text != info.SetsTitle) card.PanelTitle.text = info.SetsTitle;
            int rows = info.SetNames != null ? info.SetNames.Length : 0;
            for (int s = 0; s < card.Settings.Length; s++)
            {
                SettingRow row = card.Settings[s];
                bool shown = s < rows;
                if (row.Root.gameObject.activeSelf != shown) row.Root.gameObject.SetActive(shown);
                if (!shown) continue;
                bool here = s == info.Setting;
                bool newRow = s == 0 && info.SetNames[s] == Lang.T("+ NEW SET", "+ BỘ MỚI");
                bool inUse = info.SetInUse != null && s < info.SetInUse.Length && info.SetInUse[s];
                bool danger = here && info.SetDanger;
                if (row.Name.text != info.SetNames[s]) row.Name.text = info.SetNames[s];
                // The name being typed in gold; + NEW SET in green, apart from the sets; the set in use green too.
                row.Name.color = here && info.SetNaming ? PointsColour : newRow ? BuffColour
                    : here ? TitleColour : inUse ? Color.Lerp(SettingNameColour, BuffColour, 0.5f) : SettingNameColour;
                // A set's action list has no values: just the highlight, unless DELETE? is asked.
                bool pill = here && !string.IsNullOrEmpty(info.SetValues[s]);
                row.Pill.enabled = pill;
                row.Pill.color = danger ? new Color(0.45f, 0.16f, 0.14f, 1f) : PillSelectedColour;
                row.PillFrame.enabled = pill;
                if (pill) row.PillFrame.color = Color.Lerp(danger ? NerfColour : PointsColour, Color.white, 0.35f * pulse);
                string value = info.SetValues[s] ?? "";
                if (row.Value.text != value)
                {
                    if (here && row.Value.text != "") row.PunchAt = now;
                    row.Value.text = value;
                }
                row.Value.color = danger ? NerfColour : here && info.SetNaming ? WithAlpha(PointsColour, 0.8f)
                    : here ? TitleColour : WithAlpha(BuffColour, 0.8f);
                SetScale(row.Root, Punch(now - row.PunchAt, 0.06f));
            }
            ShowSetPreview(card, info, now);
            // On a set, an arrow to its right: RIGHT opens its action list.
            bool stepped = info.SetStepped && info.Setting >= 0 && info.Setting < rows;
            card.SettingLeft.enabled = false;
            card.SettingRight.enabled = stepped;
            if (stepped)
                PlaceArrows(card.SettingLeft, card.SettingRight, card.Tint, SettingArrowLeftX, SettingArrowRightX,
                    card.Settings[info.Setting].Root.anchoredPosition.y, true, true, now);
        }

        /// <summary>The highlighted set's build under the list (see <see cref="BuildSetPreview"/>).</summary>
        private static void ShowSetPreview(Card card, CardInfo info, float now)
        {
            if (card.Preview == null) return;
            string title = info.PreviewTitle ?? "";
            if (card.PreviewTitle.text != title) card.PreviewTitle.text = title;
            card.PreviewTitle.color = info.PreviewWarning ? NerfColour : WithAlpha(NeutralColour, 0.8f);
            for (int i = 0; i < card.PreviewIcons.Length; i++)
            {
                int shows = (int)SpecialCatalog.SlotAtRow(i);
                int pick = info.PreviewSpecials != null && shows < info.PreviewSpecials.Length ? info.PreviewSpecials[shows] : 0;
                card.PreviewIcons[i].Show((Special)pick);
                card.PreviewIcons[i].Tick(now);
            }
            // All nine skills, as on the card: five on the left, four on the right; unchanged ones muted.
            for (int k = 0; k < card.PreviewLines.Length; k++)
            {
                int level = info.PreviewLevels != null && k < info.PreviewLevels.Length ? info.PreviewLevels[k] : 0;
                Text text = card.PreviewLines[k];
                string value = SkillStats.Names[k] + " " + (level > 0 ? "+" : "") + level;
                if (text.text != value) text.text = value;
                text.color = level > 0 ? BuffColour : level < 0 ? NerfColour : WithAlpha(NeutralColour, 0.45f);
            }
        }

        /// <summary>
        /// A skill's level as pips: one per level it can go to, red to the left of the 0 mark and
        /// green to the right. Pips below the skill's floor aren't drawn at all.
        /// </summary>
        private static void ShowLevel(Row row, Skill skill, int level, int floor, bool animate, float now)
        {
            int max = SkillStats.MaxLevel;
            level = Mathf.Clamp(level, -max, max);
            if (row.Shown == level && row.ShownFloor == floor) return;
            int old = row.Shown;
            bool changed = animate && old != int.MinValue && old != level;
            if (changed) row.PunchAt = now;
            row.Shown = level;
            row.ShownFloor = floor;
            for (int k = 0; k < max; k++)
            {
                row.Minus[k].enabled = k < -floor;
                row.Minus[k].color = -level > k ? NerfColour : EmptyPipColour;
                row.Plus[k].color = level > k ? BuffColour : EmptyPipColour;
            }
            if (changed)
            {
                // The pip that filled (or emptied, going back towards 0) pops; a pop still running
                // on another pip settles at once (its colour was just set above).
                if (row.Pop != null) row.Pop.rectTransform.localScale = Vector3.one;
                row.Pop = EdgePip(row, Mathf.Abs(level) >= Mathf.Abs(old) ? level : old);
            }
            // A running pop fades into the pip's colour as it is now.
            if (row.Pop != null) row.PopColour = row.Pop.color;
            int percent = SkillStats.PercentChange(skill, level);
            // A muted 0% at no change keeps the right-hand column filled: an empty one left every
            // untouched row hanging off to the left of the card.
            bool none = level == 0 || percent == 0;
            row.Percent.text = none ? "0%" : (percent > 0 ? "+" : "-") + Mathf.Abs(percent) + "%";
            row.Percent.color = none ? WithAlpha(NeutralColour, 0.45f) : percent > 0 ? BuffColour : NerfColour;
        }

        /// <summary>The outermost pip of a level (null at 0).</summary>
        private static Image EdgePip(Row row, int level)
        {
            int max = row.Plus.Length;
            if (level > 0 && level <= max) return row.Plus[level - 1];
            if (level < 0 && -level <= max) return row.Minus[-level - 1];
            return null;
        }

        private static string PointsText(int free)
        {
            if (free == UnknownPoints) return "";
            string text;
            if (free == 0) text = Lang.T("BALANCED", "ĐÃ CÂN BẰNG");
            else if (free > 0) text = free == 1 ? Lang.F("{0} POINT TO SPEND", "CÒN {0} ĐIỂM ĐỂ CỘNG", free) : Lang.F("{0} POINTS TO SPEND", "CÒN {0} ĐIỂM ĐỂ CỘNG", free);
            else text = free == -1 ? Lang.F("{0} POINT OVER", "LỐ {0} ĐIỂM", -free) : Lang.F("{0} POINTS OVER", "LỐ {0} ĐIỂM", -free);
            return text;
        }

        /// <summary>What SELECT does on the highlighted row, or null where it does nothing (skill rows).</summary>
        private static string PickHint(int selected, CardInfo info)
        {
            if (info.SetsOpen) return string.IsNullOrEmpty(info.SetHint) ? null : info.SetHint;
            if (info.SettingsOpen)
            {
                switch (info.Setting)
                {
                    case KeySetting:
                    case Skill2Setting:
                    case SwitchSetting:
                    case DetailsSetting:
                        return info.Capturing ? Lang.T("WAITING...", "ĐANG CHỜ...") : Lang.T("SET KEY", "ĐỔI PHÍM");
                    case BarSetting:
                    case SizeSetting:
                        return Lang.T("CHANGE", "ĐỔI");
                    default:
                        return info.Placing ? Lang.T("DONE", "XONG") : Lang.T("MOVE", "DỜI");
                }
            }
            if (selected < SkillStats.Count) return null;
            if (selected == SettingsRow || selected == SetsRow) return Lang.T("OPEN", "MỞ");
            return Lang.T("CHOOSE", "CHỌN");
        }

        /// <summary>
        /// Scrolls the card's rows so the highlighted one (and a row either side) stays in the
        /// window, easing there; the little arrows show when more rows are above or below.
        /// </summary>
        private static void ScrollRows(Card card, int selected, float now)
        {
            if (card.Content == null) return;
            float max = Mathf.Max(0f, ViewBottom - RowsBottom);
            if (selected >= 0)
            {
                float y = RowCentre(selected);
                float low = ViewBottom + RowStep / 2f + ScrollMargin - y;
                float high = ViewTop - RowStep / 2f - ScrollMargin - y;
                card.ScrollTarget = Mathf.Clamp(card.ScrollTarget, low, Mathf.Max(low, high));
            }
            else card.ScrollTarget = 0f;
            card.ScrollTarget = Mathf.Clamp(card.ScrollTarget, 0f, max);
            card.Scroll = card.Initialised
                ? Mathf.Lerp(card.Scroll, card.ScrollTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f))
                : card.ScrollTarget;
            var position = new Vector2(0f, -(ViewTop + ViewBottom) / 2f + card.Scroll);
            if (card.Content.anchoredPosition != position) card.Content.anchoredPosition = position;
            bool up = card.Scroll > 2f, down = card.Scroll < max - 2f;
            if (card.MoreUp != null && card.MoreUp.enabled != up) card.MoreUp.enabled = up;
            if (card.MoreDown != null && card.MoreDown.enabled != down) card.MoreDown.enabled = down;
            float bob = 2f * Mathf.Sin(now * 4f);
            if (up) card.MoreUp.rectTransform.anchoredPosition = new Vector2(ScrollMarkX, ViewTop - 8f + bob);
            if (down) card.MoreDown.rectTransform.anchoredPosition = new Vector2(ScrollMarkX, ViewBottom + 8f - bob);
        }

        // The scroll arrows sit at the right edge of the card's dark interior.
        private const float ScrollMarkX = 138f;

        /// <summary>A small arrow (the game's menu arrow, turned <paramref name="angle"/>) at the rows' window edge.</summary>
        private Image ScrollMark(RectTransform parent, float y, float angle)
        {
            Sprite arrow = _art.Get("t_ui_arrow_left_standard_01");
            RectTransform rect = Child("More", parent, new Vector2(ScrollMarkX, y), new Vector2(16f, 16f));
            Image image = AddImage(rect, arrow, TitleColour);
            image.color = arrow != null ? new Color(1f, 1f, 1f, 0.85f) : WithAlpha(TitleColour, 0.6f);
            image.preserveAspect = true;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            image.enabled = false;
            return image;
        }

        private static string HintFor(bool local, SkillSync.CardState state)
        {
            switch (state)
            {
                case SkillSync.CardState.Choosing: return local ? "" : Lang.T("CHOOSING...", "ĐANG CHỌN...");
                case SkillSync.CardState.Loading: return Lang.T("LOADING...", "ĐANG TẢI...");
                case SkillSync.CardState.NoMod: return Lang.T("NO MOD", "CHƯA CÀI MOD");
                default: return "";
            }
        }

        internal void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            for (int i = 0; i < _cardSprites.Length; i++)
            {
                if (_cardSprites[i] != null) Object.Destroy(_cardSprites[i]);
                _cardSprites[i] = null;
            }
            _cards.Clear();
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

        /// <summary>A quick grow-and-settle, <paramref name="amount"/> bigger at the peak.</summary>
        private static Vector3 Punch(float age, float amount)
        {
            float s = PunchAmount(age, amount);
            return new Vector3(s, s, 1f);
        }

        private static float PunchAmount(float age, float amount)
        {
            if (age < 0f || age >= PunchSeconds) return 1f;
            return 1f + amount * Mathf.Sin(Mathf.PI * age / PunchSeconds);
        }

        /// <summary>Sets a scale only when it differs, so still rows don't touch the canvas every frame.</summary>
        private static void SetScale(Transform target, Vector3 scale)
        {
            if (target.localScale != scale) target.localScale = scale;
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
        /// <summary>The player's chef, with a soft shadow; hidden until there is a chef to draw.</summary>
        private static RawImage AddPortrait(RectTransform parent, Vector2 position, float width)
        {
            RectTransform bust = Child("Bust", parent, position, new Vector2(width, width));
            RawImage shadow = Child("Shadow", bust, new Vector2(-width * 0.03f, -width * 0.03f), bust.sizeDelta).gameObject.AddComponent<RawImage>();
            shadow.color = new Color(0f, 0f, 0f, 0.39f);
            shadow.raycastTarget = false;
            RawImage image = Child("Chef", bust, Vector2.zero, bust.sizeDelta).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            ChefPortrait.Attach(image);
            shadow.texture = image.texture;
            bust.gameObject.SetActive(false);
            return image;
        }

        /// <summary>Draws the chef (it moves, and can change, as the screen runs); nothing when there is none.</summary>
        private static void ShowPortrait(RawImage portrait, GameObject chef)
        {
            bool shown = ChefPortrait.Draw(chef, portrait);
            GameObject bust = portrait.transform.parent.gameObject;
            if (bust.activeSelf != shown) bust.SetActive(shown);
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

        /// <summary>
        /// The LOCK IN button's icon: the Enter key on the keyboard, otherwise the player's own lock-in
        /// button (X on a whole controller; a free button on half of a shared one).
        /// </summary>
        private void AddLockInIcon(Transform row, PlayerInputLookup.Player player)
        {
            if (SpecialInput.IsKeyboard(player))
            {
                GameArt.AddIcon(row, GameArt.KeySprite("Return"), 42f, GameArt.KeyLabel("Return"), _art.Header);
                return;
            }
            ControlPadInput.Button button = SpecialInput.LockInPadButton(player);
            if (button != ControlPadInput.Button.Invalid)
                GameArt.AddIcon(row, GameArt.PadIcon(button, player), 42f, SpecialInput.ButtonName(button), _art.Header);
            else
                GameArt.AddButtonIcon(row, PlayerInputLookup.LogicalButtonID.UIResultsToggleProfile, player, 42f, "X", _art.Header);
        }

        private static void Spacer(Transform row, float width)
        {
            LayoutElement layout = Child("Gap", row).gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = 1f;
        }
    }
}
