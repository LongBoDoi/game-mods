using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The skill bar: for each chef played on this machine, two fixed ACTIVE SLOTS at the bottom of
    /// the screen, SLOT 1 (fired by the SKILL KEY) and SLOT 2 (fired by the SKILL 2 KEY), each a round
    /// button with its key cap under it (over the chef's head, a key badge on its top corner instead), then small round icons for the
    /// passives and quirk (with any recharge sweep or count a module sets, see ChefState.SetTimer/SetCount).
    /// The SWITCH KEY makes the two actives trade slots: their buttons fly across to each other's
    /// place, while the badges and key caps stay with the slots (see ChefState.Swapped).
    ///
    /// Each button shows its active's cooldown as a clock (a dark sweep with a hand, a bright arc
    /// filling back, the seconds left), a white ring draining while its effect runs, and a flash, a
    /// ring and "READY!" when it comes back. Whatever happens to an active plays on that active's own
    /// button, wherever it sits: a burst and a pop when it goes off, a shake and a red flash when a
    /// press is refused, a bright pulse while its target is being chosen.
    ///
    /// Each local player picks where theirs goes (<see cref="SkillBarSettings"/>): on screen
    /// (several players' bars spread over the bottom in lanes, each tagged P1..P4 and underlined in
    /// that player's colour), over their chef's head (small, following the chef, no key caps), or hidden.
    /// With ChefCam's views (see <see cref="ChefCamViews"/>), each bar and details card goes in the view
    /// of the player who owns that chef, laid out within that view.
    /// </summary>
    internal sealed class SpecialHud
    {
        private const float ActiveSize = 112f;
        // The two active slots sit side by side, the same size (both are fired directly).
        private const float SlotGap = 14f;
        private const float SmallSize = 58f;
        private const float SmallGap = 10f;
        private const float BarGap = 56f;
        private const float BottomMargin = 26f;
        // How long each animation runs (real seconds).
        private const float SwapSeconds = 0.32f;
        private const float UsedSeconds = 0.55f;
        private const float DenySeconds = 0.45f;
        private const float ReadySeconds = 0.9f;
        private const float KeysRefreshSeconds = 0.5f;

        private static readonly Color ShadowColour = new Color(0.03f, 0.05f, 0.09f, 0.6f);
        private static readonly Color OutlineColour = new Color(0.04f, 0.06f, 0.1f, 0.9f);
        private static readonly Color SweepColour = new Color(0.02f, 0.03f, 0.06f, 0.62f);
        private static readonly Color DenyColour = new Color(1f, 0.38f, 0.34f, 1f);
        /// <summary>Each slot's own colour (its badge and key cap frame): SLOT 1 gold, SLOT 2 sky blue.</summary>
        private static readonly Color[] SlotColours = { new Color(1f, 0.78f, 0.26f, 1f), new Color(0.38f, 0.8f, 1f, 1f) };

        // Per chef and loadout slot (the skill: it keeps its place in these when the two trade bar
        // slots): when it last went off, and when a press of it was refused.
        private static readonly Dictionary<ChefState, float[]> s_usedAt = new Dictionary<ChefState, float[]>();
        private static readonly Dictionary<ChefState, float[]> s_deniedAt = new Dictionary<ChefState, float[]>();
        // Per chef: when the two actives last traded slots, and when a refusal tied to no active came.
        private static readonly Dictionary<ChefState, float> s_switchedAt = new Dictionary<ChefState, float>();
        private static readonly Dictionary<ChefState, float> s_barDeniedAt = new Dictionary<ChefState, float>();

        /// <summary>The loadout slots shown as small icons, in card order: the passives, then the quirk.</summary>
        private static readonly int[] SmallSlots = { 1, 2, 4, 3 };

        private sealed class Icon
        {
            public RectTransform Root;
            public Image Back, Sweep, Ring, Glow, Picture;
            public Text Glyph, Seconds, Count;
            // Actives only: a burst behind the button, a flash over it, the cooldown clock's hand,
            // a ring going out, and the READY! word.
            public Image Burst, Flash, Hand, Pulse;
            public Text Ready;
            public Special Special = (Special)(-1);
        }

        /// <summary>What stays with an active slot when the actives trade places: its key badge and key cap.</summary>
        private sealed class SlotDeco
        {
            public RectTransform Badge, Cap;
            public Image CapBack, CapFrame;
            public Text CapText, BadgeText;
        }

        private sealed class Bar
        {
            public RectTransform Root;
            // Per loadout slot (active 1, active 2): its button, which moves to whichever bar slot holds it.
            public readonly Icon[] Actives = new Icon[2];
            // Per bar slot (SLOT 1, SLOT 2).
            public readonly SlotDeco[] Slots = new SlotDeco[2];
            // Between the slots, over them: the switch key (when SLOT 2 has a key of its own).
            public RectTransform SwapPill;
            public Text SwapText;
            // The passives, then the quirk (see SmallSlots).
            public readonly Icon[] Small = new Icon[SmallSlots.Length];
            public Text Reason, Player, DetailsHint;
            public readonly List<Chip> Chips = new List<Chip>();
            public Image PlayerBack, Strip;
            // Per loadout slot: was it cooling last frame, and when it became ready.
            public readonly bool[] WasCooling = new bool[2];
            public readonly float[] ReadyAt = { -10f, -10f };
            // Key names, read every KeysRefreshSeconds (not every frame): SLOT 1's, SLOT 2's, the switch key's.
            public readonly string[] Keys = new string[3];
            public float KeysAt = -10f;
            // Over a chef: how wide what is shown is (the bar is centred on it).
            public float CompactWidth = 112f;
        }

        private readonly GameObject _root;
        private readonly Canvas _canvas;
        private readonly Dictionary<ChefState, Bar> _bars = new Dictionary<ChefState, Bar>();
        private readonly SpecialDetails _details;

        /// <summary>One ChefCam view's own canvas, for the bars and details cards of the players it shows.</summary>
        private sealed class ViewCanvas
        {
            public Camera World, Ui;
            public Canvas Canvas;
            public RectTransform Details;
            public Canvas DetailsSorting;
        }

        private readonly List<ViewCanvas> _views = new List<ViewCanvas>();

        private static readonly System.Reflection.FieldInfo InRoundResults =
            HarmonyLib.AccessTools.Field(typeof(T17InGameFlow), "m_bInRoundResults");
        private static int s_menuFrame = -1;
        private static bool s_menuOpen;

        /// <summary>
        /// Is a game menu over the level (pause menu, its options, a dialog, the round results)?
        /// Everything this mod draws on screen hides then.
        /// </summary>
        internal static bool GameMenuOpen()
        {
            if (s_menuFrame == Time.frameCount) return s_menuOpen;
            s_menuFrame = Time.frameCount;
            bool open = false;
            try
            {
                if (T17DialogBoxManager.HasAnyOpenDialogs()) open = true;
                T17InGameFlow flow = T17InGameFlow.Instance;
                if (!open && flow != null)
                {
                    if (flow.m_Rootmenu != null && flow.m_Rootmenu.GetCurrentOpenMenu() != null) open = true;
                    else if (flow.IsPauseMenuOpen()) open = true;
                    else if (InRoundResults != null && (bool)InRoundResults.GetValue(flow)) open = true;
                }
            }
            catch (Exception)
            {
            }
            s_menuOpen = open;
            return open;
        }

        private static int s_kitchenFrame = -1;
        private static bool s_kitchenHidden;
        private static Canvas s_hoverIcons;
        private static ScreenTransitionManager s_transitions;

        /// <summary>
        /// Has the game put something over the kitchen that hides its own icons: a tutorial popup,
        /// a cutscene, a level transition (all switch the kitchen's icon layer off), or the screen
        /// wipe between scenes? The mod's words and skill bar stay under those, so they hide too.
        /// </summary>
        internal static bool KitchenUiHidden()
        {
            if (s_kitchenFrame == Time.frameCount) return s_kitchenHidden;
            s_kitchenFrame = Time.frameCount;
            bool hidden = false;
            try
            {
                if (s_hoverIcons == null)
                {
                    GameObject named = GameUtils.GetNamedCanvas("HoverIconCanvas");
                    s_hoverIcons = named != null ? named.GetComponent<Canvas>() : null;
                }
                if (s_hoverIcons != null && !s_hoverIcons.isActiveAndEnabled) hidden = true;
                if (!hidden)
                {
                    if (s_transitions == null) s_transitions = GameUtils.RequestManager<ScreenTransitionManager>();
                    if (s_transitions != null && !s_transitions.IsIdle) hidden = true;
                }
            }
            catch (Exception)
            {
            }
            s_kitchenHidden = hidden;
            return hidden;
        }

        internal SpecialHud()
        {
            _root = new GameObject("ChefSkills_SkillBar", typeof(RectTransform));
            Object.DontDestroyOnLoad(_root);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) _root.layer = uiLayer;
            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            _canvas = canvas;
            CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _details = new SpecialDetails((RectTransform)_root.transform);
            s_deniedAt.Clear();
            s_usedAt.Clear();
            s_switchedAt.Clear();
            s_barDeniedAt.Clear();
        }

        internal static void Deny(ChefState state)
        {
            Deny(state, null);
        }

        /// <summary>
        /// Something this chef tried was refused (and why, if known), not tied to an active (a
        /// passive or a quirk; an active's refusal names its slot): the whole bar shakes.
        /// </summary>
        internal static void Deny(ChefState state, string reason)
        {
            Deny(state, reason, -1);
        }

        /// <summary>
        /// A press of the active in loadout slot <paramref name="slot"/> was refused (and why, if
        /// known): its button shakes and flashes red wherever it sits on the bar, the reason floats
        /// up over the chef, "no" sound. -1: tied to no active, the whole bar shakes.
        /// </summary>
        internal static void Deny(ChefState state, string reason, int slot)
        {
            if (state == null) return;
            if (slot == 0 || slot == 1) Stamp(s_deniedAt, state, slot);
            else s_barDeniedAt[state] = Time.unscaledTime;
            // Why: a floating word over the chef, like every other word (the bar only shakes).
            if (!string.IsNullOrEmpty(reason)) SpecialFx.Text(state.Chef, ReasonText(reason), DenyColour);
            try
            {
                GameUtils.TriggerAudio(GameOneShotAudioTag.UIBack, LayerMask.NameToLayer("UI"));
            }
            catch (Exception)
            {
            }
        }

        private static void Stamp(Dictionary<ChefState, float[]> map, ChefState state, int slot)
        {
            float[] times;
            if (!map.TryGetValue(state, out times))
            {
                times = new[] { -100f, -100f };
                map[state] = times;
            }
            times[slot] = Time.unscaledTime;
        }

        /// <summary>Real seconds since <see cref="Stamp"/> for this chef's slot (large when never).</summary>
        private static float Age(Dictionary<ChefState, float[]> map, ChefState state, int slot, float real)
        {
            float[] times;
            return map.TryGetValue(state, out times) ? real - times[slot] : 100f;
        }

        /// <summary>
        /// A refusal as this player reads it. Reasons travel between machines in both languages
        /// (Lang.Both), so this player's wording is picked here; a plain English reason from the
        /// framework is still put in the language in use, and any other reason is shown as sent.
        /// </summary>
        internal static string ReasonText(string reason)
        {
            reason = Lang.Pick(reason);
            if (reason == null) return reason;
            switch (reason)
            {
                case "NOT READY": return Lang.T("NOT READY", "ĐANG HỒI CHIÊU");
                case "NOT SYNCED YET": return Lang.T("NOT SYNCED YET", "CHƯA ĐỒNG BỘ XONG");
                case "NOT AVAILABLE": return Lang.T("NOT AVAILABLE", "KHÔNG DÙNG ĐƯỢC");
                case "ERROR (SEE LOG)": return Lang.T("ERROR (SEE LOG)", "LỖI (XEM LOG)");
                case "NOTHING TO USE IT ON": return Lang.T("NOTHING TO USE IT ON", "KHÔNG CÓ MỤC TIÊU");
                default: return reason;
            }
        }

        /// <summary>This chef's <paramref name="special"/> went off: its button (in whichever slot it sits) bursts and pops.</summary>
        internal static void Used(ChefState state, Special special)
        {
            if (state == null) return;
            int slot = state.SlotOf(special);
            if (slot >= 0) Stamp(s_usedAt, state, slot);
        }

        /// <summary>The two actives traded slots (ChefState.Swapped just flipped): the buttons fly across, with a click.</summary>
        internal static void Switched(ChefState state)
        {
            if (state == null) return;
            s_switchedAt[state] = Time.unscaledTime;
            try
            {
                GameUtils.TriggerAudio(GameOneShotAudioTag.UIHighlight, LayerMask.NameToLayer("UI"));
            }
            catch (Exception)
            {
            }
        }

        // --- every frame ------------------------------------------------------------------------

        // On screen, several players' bars are spread over the middle of the bottom edge (the score
        // and the timer keep the corners), each in its own lane.
        private const float LanesHalfWidth = 660f;
        private const float PackedGap = 90f;
        // Over a chef: how high above its feet the bar sits, and how big it is drawn.
        private const float HeadHeight = 2.2f;
        private const float OverheadScale = 0.42f;

        // Reused every frame (Update runs every frame next to the game).
        private readonly List<PlayerInputLookup.Player> _players = new List<PlayerInputLookup.Player>();
        private readonly List<ChefState> _shown = new List<ChefState>();
        private readonly List<ChefState> _auto = new List<ChefState>();
        private readonly Dictionary<ChefState, SkillBarMode> _modes = new Dictionary<ChefState, SkillBarMode>();
        private readonly Dictionary<ChefState, float> _scales = new Dictionary<ChefState, float>();
        private readonly Dictionary<ChefState, Vector2> _spots = new Dictionary<ChefState, Vector2>();
        private readonly HashSet<ChefState> _seen = new HashSet<ChefState>();
        private readonly List<ChefState> _gone = new List<ChefState>();
        private static readonly Comparison<ChefState> ByPlayer = delegate(ChefState a, ChefState b)
        {
            return ((int)PlayerOf(a)).CompareTo((int)PlayerOf(b));
        };

        internal void Update(IList<ChefState> chefs)
        {
            if (_root == null) return;
            bool menu = GameMenuOpen();
            bool hidden = SkillSelectScreen.IsOpen || menu || KitchenUiHidden();
            // Hidden as a whole: a game menu, the skill screen, a tutorial popup, a cutscene or a
            // screen wipe is over the level.
            if (_canvas != null && _canvas.enabled == hidden) _canvas.enabled = !hidden;
            bool split = SyncViews();
            foreach (ViewCanvas v in _views)
                if (v.Canvas.enabled == hidden) v.Canvas.enabled = !hidden;

            // The players on this machine in player order: each one's rank picks their own DISPLAY
            // setting, and their own info key opens their own details card.
            List<PlayerInputLookup.Player> players = _players;
            players.Clear();
            foreach (ChefState state in chefs)
                if (state.Local && state.Chef != null && !players.Contains(PlayerOf(state))) players.Add(PlayerOf(state));
            players.Sort();
            foreach (PlayerInputLookup.Player player in players)
                if (SpecialInput.DetailsPressed(player) && !hidden) _details.Toggle(player);

            List<ChefState> shown = _shown;
            shown.Clear();
            foreach (ChefState state in chefs)
            {
                if (!state.Local || state.Chef == null) continue;
                if (!Array.Exists(state.Loadout, pick => pick != 0)) continue;
                shown.Add(state);
            }
            shown.Sort(ByPlayer);

            // Bars on screen at their player's own spot, and the rest sharing the bottom in lanes.
            List<ChefState> auto = _auto;
            Dictionary<ChefState, SkillBarMode> modes = _modes;
            Dictionary<ChefState, float> scales = _scales;
            Dictionary<ChefState, Vector2> spots = _spots;
            auto.Clear();
            modes.Clear();
            scales.Clear();
            spots.Clear();
            _owners.Clear();
            _holders.Clear();
            foreach (ChefState state in shown)
            {
                // Each player's bar and card go in the view that player looks through.
                ViewCanvas owner = split ? OwnerOf(state) : null;
                _owners[state] = owner;
                if (owner != null) _holders[state] = owner.Details;
                int rank = players.IndexOf(PlayerOf(state));
                SkillBarMode mode = SkillBarSettings.Get(rank);
                modes[state] = mode;
                scales[state] = SkillBarSettings.Scale(rank);
                Vector2 spot;
                if (mode != SkillBarMode.OnScreen) continue;
                if (SkillBarSettings.Position(rank, out spot)) spots[state] = spot;
                else auto.Add(state);
            }
            // The bars sharing the bottom of one canvas (the screen, or a view) get lanes across it.
            _lefts.Clear();
            _lanes.Clear();
            for (int g = split ? 0 : -1; g < (split ? _views.Count : 0); g++)
            {
                ViewCanvas view = g >= 0 ? _views[g] : null;
                _group.Clear();
                foreach (ChefState state in auto)
                    if (_owners[state] == view) _group.Add(state);
                if (_group.Count == 0) continue;
                float half = Mathf.Min(LanesHalfWidth, HolderOf(view).rect.width * 0.5f);
                float lane;
                foreach (KeyValuePair<ChefState, float> pair in LayOut(_group, scales, half, out lane))
                {
                    _lefts[pair.Key] = pair.Value;
                    if (_group.Count > 1) _lanes[pair.Key] = lane;
                }
            }
            Dictionary<ChefState, float> lefts = _lefts;
            bool several = players.Count > 1;
            Camera camera = SpecialFx.GameCamera();

            HashSet<ChefState> seen = _seen;
            seen.Clear();
            foreach (ChefState state in shown)
            {
                seen.Add(state);
                Bar bar = BarFor(state);
                TrackReady(state, bar);
                SkillBarMode mode = modes[state];
                float scale = scales[state];
                ViewCanvas view = _owners[state];
                RectTransform holder = HolderOf(view);
                if (bar.Root.parent != holder) bar.Root.SetParent(holder, false);
                Rect canvas = holder.rect;
                bool visible = !hidden && mode != SkillBarMode.Hidden;
                if (visible && mode == SkillBarMode.AboveHead)
                    visible = view != null ? PlaceOverhead(state, bar, view.World, view.Ui, view.Canvas, scale) : PlaceOverhead(state, bar, camera, null, _canvas, scale);
                else if (visible)
                {
                    bar.Root.localScale = new Vector3(scale, scale, 1f);
                    Vector2 spot;
                    if (spots.TryGetValue(state, out spot))
                    {
                        bar.Root.anchorMin = bar.Root.anchorMax = Vector2.zero;
                        bar.Root.anchoredPosition = SpotToCorner(spot, BarWidth(state) * scale, BarHeight * scale, canvas);
                    }
                    else
                    {
                        bar.Root.anchorMin = bar.Root.anchorMax = new Vector2(0.5f, 0f);
                        bar.Root.anchoredPosition = new Vector2(lefts[state], BottomMargin);
                    }
                }
                if (bar.Root.gameObject.activeSelf != visible) bar.Root.gameObject.SetActive(visible);
                // Chips wrap within the bar's lane when bars share the bottom (in the bar's own units).
                float lane;
                float chipRow = _lanes.TryGetValue(state, out lane) ? (lane - 20f) / scale : ChipMaxRow;
                if (visible) Draw(state, bar, several, mode, chipRow);
            }
            List<ChefState> gone = _gone;
            gone.Clear();
            foreach (KeyValuePair<ChefState, Bar> pair in _bars)
                if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (ChefState state in gone)
            {
                if (_bars[state].Root != null) Object.Destroy(_bars[state].Root.gameObject);
                _bars.Remove(state);
            }
            if (!hidden)
            {
                // The cards are read, so they go over the kitchen's words (which go over the skill bar).
                int order = FxLabels.SortingOrder + 10;
                foreach (ViewCanvas v in _views)
                {
                    if (!v.DetailsSorting.overrideSorting) v.DetailsSorting.overrideSorting = true;
                    if (v.DetailsSorting.sortingOrder != order) v.DetailsSorting.sortingOrder = order;
                }
                _details.Update(shown, players, _holders);
            }
        }

        // Reused every frame: each bar's view (null: the screen-wide canvas), the details cards' places,
        // the bars of one canvas, and where each on-screen bar goes and how wide its lane is.
        private readonly Dictionary<ChefState, ViewCanvas> _owners = new Dictionary<ChefState, ViewCanvas>();
        private readonly Dictionary<ChefState, RectTransform> _holders = new Dictionary<ChefState, RectTransform>();
        private readonly List<ChefState> _group = new List<ChefState>();
        private readonly Dictionary<ChefState, float> _lefts = new Dictionary<ChefState, float>();
        private readonly Dictionary<ChefState, float> _lanes = new Dictionary<ChefState, float>();

        private RectTransform HolderOf(ViewCanvas view)
        {
            return view != null ? (RectTransform)view.Canvas.transform : (RectTransform)_root.transform;
        }

        /// <summary>The view showing this chef's player (the first view if none does).</summary>
        private ViewCanvas OwnerOf(ChefState state)
        {
            ChefCamViews.View view = ChefCamViews.Of(state.Chef, PlayerOf(state));
            foreach (ViewCanvas v in _views)
                if (view != null && v.Ui == view.Ui) return v;
            return _views[0];
        }

        /// <summary>
        /// Follows ChefCam's views: true while each has its own UI camera (and so its own canvas here).
        /// ChefCam makes them again when players or settings change; so are the canvases here.
        /// </summary>
        private bool SyncViews()
        {
            List<ChefCamViews.View> views = ChefCamViews.Current();
            bool same = views.Count == _views.Count;
            for (int i = 0; same && i < views.Count; i++)
                same = _views[i].Canvas != null && _views[i].World == views[i].World && _views[i].Ui == views[i].Ui;
            if (!same)
            {
                DropViews();
                for (int i = 0; i < views.Count; i++) _views.Add(MakeView(views[i], i));
            }
            foreach (ViewCanvas v in _views)
            {
                float scale = ChefCamViews.Scale(v.Ui);
                if (!Mathf.Approximately(v.Canvas.scaleFactor, scale)) v.Canvas.scaleFactor = scale;
            }
            return _views.Count > 0;
        }

        private ViewCanvas MakeView(ChefCamViews.View view, int index)
        {
            Canvas canvas = ChefCamViews.MakeCanvas("ChefSkills_SkillBar view " + (index + 1), view, _root.layer, 4000);
            RectTransform details = Rect("Details", canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero);
            details.anchorMax = Vector2.one;
            details.offsetMin = details.offsetMax = Vector2.zero;
            CanvasGroup group = details.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            Canvas sorting = details.gameObject.AddComponent<Canvas>();
            sorting.overrideSorting = true;
            return new ViewCanvas { World = view.World, Ui = view.Ui, Canvas = canvas, Details = details, DetailsSorting = sorting };
        }

        /// <summary>
        /// Removes the views' canvases, the bars and cards on them first taken back onto the screen-wide
        /// one (a camera canvas without its camera would cover the whole screen).
        /// </summary>
        private void DropViews()
        {
            foreach (Bar bar in _bars.Values)
                if (bar.Root != null && bar.Root.parent != _root.transform) bar.Root.SetParent(_root.transform, false);
            _details.Reclaim();
            foreach (ViewCanvas v in _views)
                if (v.Canvas != null) Object.Destroy(v.Canvas.gameObject);
            _views.Clear();
        }

        /// <summary>
        /// Where each on-screen bar's left edge goes. One bar sits in the middle; several get a lane
        /// each across the middle of the screen, in player order, so they stand well apart (packed
        /// with a wide gap when they don't fit their lanes). <paramref name="lane"/>: each lane's width.
        /// </summary>
        private static Dictionary<ChefState, float> LayOut(List<ChefState> bars, Dictionary<ChefState, float> scales, float halfWidth, out float lane)
        {
            var lefts = new Dictionary<ChefState, float>();
            int n = bars.Count;
            lane = n > 0 ? 2f * halfWidth / n : 0f;
            if (n == 0) return lefts;
            if (n == 1)
            {
                lefts[bars[0]] = -BarWidth(bars[0]) * scales[bars[0]] * 0.5f;
                return lefts;
            }
            bool fits = true;
            float total = 0f;
            foreach (ChefState state in bars)
            {
                float w = BarWidth(state) * scales[state];
                total += w;
                if (w + PackedGap > lane) fits = false;
            }
            if (fits)
            {
                for (int i = 0; i < n; i++)
                    lefts[bars[i]] = -halfWidth + lane * (i + 0.5f) - BarWidth(bars[i]) * scales[bars[i]] * 0.5f;
                return lefts;
            }
            total += (n - 1) * PackedGap;
            float x = -total * 0.5f;
            foreach (ChefState state in bars)
            {
                lefts[state] = x;
                x += BarWidth(state) * scales[state] + PackedGap;
            }
            lane = total / n;
            return lefts;
        }

        /// <summary>
        /// About how tall a bar is from its bottom (the key label) to the top of the active button,
        /// in its own units: used to keep a bar placed by its player on the screen.
        /// </summary>
        internal const float BarHeight = ActiveSize + 34f;

        /// <summary>
        /// The bottom-left corner for a bar whose bottom centre is at <paramref name="spot"/>
        /// (screen fractions), kept wholly on the canvas.
        /// </summary>
        internal static Vector2 SpotToCorner(Vector2 spot, float width, float height, Rect canvas)
        {
            float x = spot.x * canvas.width - width * 0.5f;
            float y = spot.y * canvas.height;
            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, canvas.width - width));
            y = Mathf.Clamp(y, 0f, Mathf.Max(0f, canvas.height - height));
            return new Vector2(x, y);
        }

        /// <summary>The width of this chef's bar as drawn on screen (its own units), for previews.</summary>
        internal static float FullWidth(int[] loadout)
        {
            int small = 0;
            foreach (int i in SmallSlots)
                if (loadout != null && i < loadout.Length && loadout[i] != 0) small++;
            return ActivesWidth(SpecialCatalog.ActiveIn(loadout, 0) != Special.None || SpecialCatalog.ActiveIn(loadout, 1) != Special.None,
                SpecialCatalog.TwoActives(loadout), small);
        }

        /// <summary>The bar's width: the active slot(s), then the small passive and quirk icons.</summary>
        private static float ActivesWidth(bool any, bool two, int small)
        {
            float width = any ? ActiveSize : 0f;
            if (two) width += SlotGap + ActiveSize;
            if (small > 0) width += (width > 0f ? 16f : 0f) + small * SmallSize + (small - 1) * SmallGap;
            return Mathf.Max(width, ActiveSize);
        }

        /// <summary>
        /// Puts the bar over its chef's head as <paramref name="camera"/> sees it, drawn small on
        /// <paramref name="canvas"/> (<paramref name="ui"/>: its camera, null for the overlay). False
        /// when the chef isn't in front of the camera (nothing to show it over).
        /// </summary>
        private bool PlaceOverhead(ChefState state, Bar bar, Camera camera, Camera ui, Canvas canvas, float size)
        {
            if (camera == null || canvas == null) return false;
            Vector3 screen = camera.WorldToScreenPoint(state.Position + Vector3.up * HeadHeight);
            if (screen.z <= 0f) return false;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, screen, ui, out local))
                return false;
            float scale = OverheadScale * size;
            bar.Root.anchorMin = bar.Root.anchorMax = new Vector2(0.5f, 0.5f);
            bar.Root.localScale = new Vector3(scale, scale, 1f);
            // Centred over the head (Draw packs what it shows from the left, see Compact); the key
            // label under the button isn't drawn here, so drop by its height.
            bar.Root.anchoredPosition = local + new Vector2(-bar.CompactWidth * scale * 0.5f, -30f * scale);
            // Its top on the screen, so the words over this chef go above it (FxLabels).
            s_overheadTop[state.Chef.GetInstanceID()] = new Overhead
            {
                Frame = Time.frameCount, Top = screen.y + (ActiveSize - 30f) * scale * canvas.scaleFactor, Camera = camera
            };
            return true;
        }

        /// <summary>An over-head bar: when it was drawn, its top in screen pixels, and the camera it was placed through.</summary>
        private struct Overhead
        {
            public int Frame;
            public float Top;
            public Camera Camera;
        }

        // Chef instance ID -> its over-head bar.
        private static readonly Dictionary<int, Overhead> s_overheadTop = new Dictionary<int, Overhead>();

        /// <summary>
        /// The top (screen pixels) of the bar drawn over this chef's head this frame or the last, if it was
        /// placed through <paramref name="camera"/> (a view without the bar has nothing to keep clear of).
        /// </summary>
        internal static bool OverheadTop(GameObject chef, Camera camera, out float top)
        {
            Overhead entry;
            top = 0f;
            if (chef == null || !s_overheadTop.TryGetValue(chef.GetInstanceID(), out entry) || Time.frameCount - entry.Frame > 2 || entry.Camera != camera)
                return false;
            top = entry.Top;
            return true;
        }

        /// <summary>When an active is ready again: a ring goes out under the chef (and its button flashes, if shown).</summary>
        private static void TrackReady(ChefState state, Bar bar)
        {
            for (int slot = 0; slot < bar.WasCooling.Length; slot++)
            {
                Special active = state.ActiveAt(slot);
                if (active == Special.None)
                {
                    bar.WasCooling[slot] = false;
                    continue;
                }
                bool cooling = SpecialRuntime.Now < state.Timing[slot].CooldownUntil;
                if (bar.WasCooling[slot] && !cooling)
                {
                    bar.ReadyAt[slot] = Time.unscaledTime;
                    SpecialFx.Burst(state.Position, SpecialFx.ColourOf(active), 1.1f, 0.45f);
                }
                bar.WasCooling[slot] = cooling;
            }
        }

        private static PlayerInputLookup.Player PlayerOf(ChefState state)
        {
            return state.Provider != null ? state.Provider.GetID() : PlayerInputLookup.Player.One;
        }

        private static float BarWidth(ChefState state)
        {
            return FullWidth(state.Loadout);
        }

        private void Draw(ChefState state, Bar bar, bool several, SkillBarMode mode, float chipRow)
        {
            float now = SpecialRuntime.Now;
            float real = Time.unscaledTime;

            // --- the active slots: SLOT 1 (SKILL KEY) and SLOT 2 (SKILL 2 KEY) ---------------------
            bool onScreen = mode == SkillBarMode.OnScreen;
            bool hasActive = state.SlotOnKey(0) >= 0;
            bool two = state.SlotOnKey(1) >= 0;
            DrawSlots(state, bar, onScreen, two, now, real);
            float smallX = hasActive ? ActivesWidth(true, two, 0) + 16f : 0f;

            // Over the button holding it: what a press does now. (Why a press was refused floats up
            // over the chef instead, see Deny.)
            int recallKey = -1;
            for (int i = 0; i < 2; i++)
                if (state.ActiveAt(i) == Special.Recall && now < state.Timing[i].ActiveUntil) recallKey = state.KeyOf(i);
            bar.Reason.gameObject.SetActive(recallKey >= 0);
            if (recallKey >= 0)
            {
                bar.Reason.text = Lang.T("PRESS AGAIN TO RETURN", "BẤM LẦN NỮA ĐỂ QUAY VỀ");
                bar.Reason.color = Color.Lerp(SpecialFx.ColourOf(Special.Recall), Color.white, 0.6f);
                bar.Reason.rectTransform.anchoredPosition = new Vector2(SlotX(recallKey), ActiveSize + 42f);
            }

            // A refusal tied to no active: the whole bar shakes.
            float barDenied;
            if (s_barDeniedAt.TryGetValue(state, out barDenied) && real - barDenied < DenySeconds)
            {
                float t = (real - barDenied) / DenySeconds;
                bar.Root.anchoredPosition += new Vector2(Mathf.Sin(t * Mathf.PI * 6f) * 8f * (1f - t), 0f);
            }

            // Which key opens the details panel, next to the small icons.
            string detailsKey = null; // the on-screen bar no longer shows the info-key hint
            bar.DetailsHint.gameObject.SetActive(detailsKey != null);
            if (detailsKey != null)
            {
                bar.DetailsHint.text = detailsKey + ": " + (_details.IsOpen(PlayerOf(state)) ? Lang.T("HIDE INFO", "ẨN THÔNG TIN") : Lang.T("SKILL INFO", "XEM KỸ NĂNG"));
                bar.DetailsHint.rectTransform.anchoredPosition = new Vector2(smallX, 14f);
            }

            // --- passives and quirk ------------------------------------------------------------
            int slot = 0;
            for (int row = 0; row < SmallSlots.Length; row++)
            {
                int i = SmallSlots[row];
                Icon icon = bar.Small[row];
                Special special = (Special)state.Loadout[i];
                if (special == Special.None)
                {
                    icon.Root.gameObject.SetActive(false);
                    continue;
                }
                icon.Root.gameObject.SetActive(true);
                SetSpecial(icon, special);
                icon.Root.anchoredPosition = new Vector2(smallX + slot * (SmallSize + SmallGap) + SmallSize * 0.5f, SmallSize * 0.5f + 30f);
                slot++;
                bool quirk = i == (int)SpecialSlot.Quirk;
                Color colour = SpecialFx.ColourOf(special);
                Vector2 timer;
                bool timing = state.Timers.TryGetValue(special, out timer) && timer.x > now;
                icon.Back.color = timing ? Color.Lerp(colour, Color.black, 0.5f) : colour;
                icon.Sweep.enabled = timing;
                if (timing) icon.Sweep.fillAmount = Mathf.Clamp01((timer.x - now) / timer.y);
                icon.Seconds.text = timing && timer.x - now >= 1f ? Number(Mathf.CeilToInt(timer.x - now)) : "";
                SetGlyphColour(icon, timing ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
                icon.Ring.color = quirk ? new Color(1f, 0.45f, 0.42f, 0.9f) : new Color(1f, 1f, 1f, 0.55f);
                icon.Count.text = CountText(state, special);
            }

            // --- texts --------------------------------------------------------------------------
            if (onScreen) DrawChips(state, bar, BarWidth(state), chipRow);
            else
            {
                ClearChips(bar);
                Compact(state, bar, now, real);
            }
            // Several players: a P1..P4 tag and a line in their colour under the bar say whose it is.
            bool tagged = several && onScreen;
            bar.Player.transform.parent.gameObject.SetActive(tagged);
            bar.Strip.gameObject.SetActive(tagged);
            if (tagged)
            {
                PlayerInputLookup.Player player = PlayerOf(state);
                bar.Player.text = Lang.F("P{0}", "P{0}", (int)player + 1);
                int index = 0;
                try
                {
                    index = GameArt.ColourIndex(GameArt.ColourOf(player));
                }
                catch (Exception)
                {
                }
                Color tint = GameArt.ArrowTints[Mathf.Clamp(index, 0, GameArt.ArrowTints.Length - 1)];
                bar.PlayerBack.color = tint;
                bar.Strip.color = tint;
                bar.Strip.rectTransform.sizeDelta = new Vector2(BarWidth(state) + 24f, 5f);
                bar.Strip.rectTransform.anchoredPosition = new Vector2(BarWidth(state) * 0.5f, 3f);
            }
        }

        // --- status chips -----------------------------------------------------------------------

        private const float ChipHeight = 36f;
        private const float ChipGap = 10f;
        private const float ChipRowGap = 8f;
        private const float ChipMaxRow = 760f;
        // Over the bar, above the refusal text over the active button.
        private const float ChipBaseY = ActiveSize + 30f + 50f;

        private static readonly Color ChipDark = new Color(0.05f, 0.07f, 0.12f, 1f);
        private static readonly Color ChipNeutral = new Color(0.6f, 0.68f, 0.8f, 1f);

        /// <summary>One status line a module set (STREAK +20%, POCKET with pictures of its food...), as a coloured chip.</summary>
        internal sealed class Chip
        {
            public RectTransform Root;
            public Image Halo, Back, Frame, Dot, Picture;
            public Text Label, Glyph;
            public string Key, Text;
            public Special Special = (Special)(-1);
            public List<Sprite> Pictures;
            public readonly List<Image> Foods = new List<Image>();
            public float ChangedAt;
        }

        /// <summary>
        /// The chef's status lines as chips in a row centred over its bar (more rows upwards when
        /// they don't fit). A chip pops and flashes when it appears or its text changes.
        /// </summary>
        private static void ClearChips(Bar bar)
        {
            foreach (Chip chip in bar.Chips)
                if (chip.Root != null) Object.Destroy(chip.Root.gameObject);
            bar.Chips.Clear();
        }

        /// <summary>
        /// Over a chef: everything is always drawn, small and packed together from the left: the
        /// active slots (DrawSlots, without their key caps), then the passives and quirk with their
        /// timers or counts. A ring under the chef still says when an active is ready again.
        /// </summary>
        private static void Compact(ChefState state, Bar bar, float now, float real)
        {
            bool hasActive = state.SlotOnKey(0) >= 0;
            float width = hasActive ? ActivesWidth(true, state.SlotOnKey(1) >= 0, 0) : 0f;
            float x = hasActive ? width + 16f : 0f;
            for (int row = 0; row < SmallSlots.Length; row++)
            {
                Icon icon = bar.Small[row];
                var special = (Special)state.Loadout[SmallSlots[row]];
                if (special == Special.None) continue;
                icon.Root.gameObject.SetActive(true);
                // Small icons sit level with the middle of the active buttons.
                icon.Root.anchoredPosition = new Vector2(x + SmallSize * 0.5f, ActiveSize * 0.5f + 30f);
                width = x + SmallSize;
                x += SmallSize + SmallGap;
            }
            bar.CompactWidth = width;
            if (width <= 0f) bar.Root.gameObject.SetActive(false);
        }

        /// <summary>The middle of bar slot <paramref name="key"/> (0 = SLOT 1, 1 = SLOT 2), from the bar's left.</summary>
        private static float SlotX(int key)
        {
            return ActiveSize * 0.5f + key * (ActiveSize + SlotGap);
        }

        private static Vector2 SlotCentre(int key)
        {
            return new Vector2(SlotX(key), ActiveSize * 0.5f + 30f);
        }

        /// <summary>
        /// Both active buttons (each where its bar slot is, or flying across after a switch), then
        /// each slot's badge and, on screen, its key cap: SLOT 1 the SKILL KEY, SLOT 2 the SKILL 2
        /// KEY or, without one, the switch key that brings it to SLOT 1.
        /// </summary>
        private static void DrawSlots(ChefState state, Bar bar, bool onScreen, bool two, float now, float real)
        {
            if (real - bar.KeysAt > KeysRefreshSeconds)
            {
                // Key names change only in the settings: read twice a second, not every frame.
                bar.KeysAt = real;
                PlayerInputLookup.Player player = PlayerOf(state);
                bar.Keys[0] = SpecialInput.NameFor(player);
                bar.Keys[1] = SpecialInput.Skill2NameFor(player);
                string swap = SpecialInput.SwitchNameFor(player);
                bar.Keys[2] = swap != null ? Lang.F("{0}: SWAP", "{0}: ĐỔI", swap) : null;
            }
            float switched;
            float swapAge = two && s_switchedAt.TryGetValue(state, out switched) ? real - switched : 100f;
            for (int slot = 0; slot < 2; slot++)
            {
                Icon icon = bar.Actives[slot];
                int key = state.KeyOf(slot);
                SetActive(icon.Root.gameObject, key >= 0);
                if (key >= 0) DrawActive(state, bar, icon, slot, key, onScreen, swapAge, now, real);
            }
            for (int key = 0; key < 2; key++)
            {
                SlotDeco deco = bar.Slots[key];
                int slot = state.SlotOnKey(key);
                string name = key == 0 ? bar.Keys[0] : bar.Keys[1] ?? bar.Keys[2];
                // Over the head there are no key caps: the slot's key rides on its badge instead.
                bool badge = !onScreen && slot >= 0 && name != null;
                SetActive(deco.Badge.gameObject, badge);
                if (badge && deco.BadgeText.text != name)
                {
                    deco.BadgeText.text = name;
                    deco.BadgeText.resizeTextForBestFit = false;
                    float width = Mathf.Clamp(deco.BadgeText.preferredWidth + 14f, 34f, ActiveSize);
                    deco.BadgeText.resizeTextForBestFit = true;
                    deco.Badge.sizeDelta = new Vector2(width, deco.Badge.sizeDelta.y);
                    deco.BadgeText.rectTransform.sizeDelta = new Vector2(width - 8f, deco.BadgeText.rectTransform.sizeDelta.y);
                }
                bool cap = onScreen && slot >= 0 && name != null;
                SetActive(deco.Cap.gameObject, cap);
                if (!cap) continue;
                if (deco.CapText.text != name)
                {
                    deco.CapText.text = name;
                    // As wide as its key's name, like the game's keycaps (a single key is near square);
                    // a long one ("D-PAD RIGHT") still shrinks to fit under the button.
                    deco.CapText.resizeTextForBestFit = false;
                    float width = Mathf.Clamp(deco.CapText.preferredWidth + 18f, 30f, ActiveSize - 6f);
                    deco.CapText.resizeTextForBestFit = true;
                    deco.Cap.sizeDelta = new Vector2(width, deco.Cap.sizeDelta.y);
                    deco.CapText.rectTransform.sizeDelta = new Vector2(width - 10f, deco.CapText.rectTransform.sizeDelta.y);
                }
                // A cap pressed in while its key is held; bright while its target is being chosen.
                bool held = key == 0 ? state.EmoteWasDown : state.Skill2WasDown;
                bool aiming = state.Aim != null && (state.Aim.Second ? 1 : 0) == key;
                Color tint = two ? SlotColours[key] : new Color(0.85f, 0.9f, 1f, 1f);
                float glow = aiming ? 0.55f + 0.25f * Mathf.Sin(real * 10f) : held ? 0.45f : 0f;
                deco.CapBack.color = Color.Lerp(Color.white, tint, glow * 0.45f);
                deco.CapFrame.color = new Color(tint.r, tint.g, tint.b, 0.35f + glow * 0.8f);
                // SLOT 2 reached through the switch key reads dimmer than a key of its own.
                deco.CapText.color = key == 1 && bar.Keys[1] == null ? LabelFaded(GameArt.KeyTextColour) : GameArt.KeyTextColour;
                float press = held ? 0.92f : 1f;
                deco.Cap.localScale = new Vector3(press, press, 1f);
            }
            // With a SLOT 2 key of its own, the switch key sits between the two slots.
            bool pill = onScreen && two && bar.Keys[1] != null && bar.Keys[2] != null;
            SetActive(bar.SwapPill.gameObject, pill);
            if (pill)
            {
                if (bar.SwapText.text != bar.Keys[2])
                {
                    // Measured only when the name changes (preferredWidth lays the text out again).
                    bar.SwapText.text = bar.Keys[2];
                    bar.SwapPill.sizeDelta = new Vector2(bar.SwapText.preferredWidth + 16f, 22f);
                }
                float pop = swapAge < SwapSeconds ? 1f + 0.25f * Mathf.Sin(Mathf.PI * swapAge / SwapSeconds) : 1f;
                bar.SwapPill.localScale = new Vector3(pop, pop, 1f);
            }
        }

        /// <summary>
        /// One active's button (<paramref name="slot"/>: its loadout slot, <paramref name="key"/>:
        /// the bar slot it sits in): its cooldown clock and seconds, a ring while its effect runs, a
        /// glow when ready, and what just happened to it (went off, refused, ready again, switched).
        /// </summary>
        private static void DrawActive(ChefState state, Bar bar, Icon icon, int slot, int key, bool onScreen, float swapAge, float now, float real)
        {
            Special active = state.ActiveAt(slot);
            ActiveTimer timing = state.Timing[slot];
            Color colour = SpecialFx.ColourOf(active);
            SetSpecial(icon, active);
            bool cooling = now < timing.CooldownUntil;
            bool running = now < timing.ActiveUntil;
            bool timed = timing.CooldownTotal > 0f && timing.CooldownTotal < 999f;
            bool pending = now < state.PendingUntil && state.PressedSlot == slot;
            bool aiming = state.Aim != null && state.Aim.Special == active;
            float left = timing.CooldownUntil - now;
            float readyAge = real - bar.ReadyAt[slot];
            float ready = Mathf.Clamp01(1f - readyAge / ReadySeconds);
            float usedAge = Age(s_usedAt, state, slot, real);
            float deniedAge = Age(s_deniedAt, state, slot, real);

            icon.Back.color = cooling && !running ? Color.Lerp(colour, Color.black, 0.55f) : colour;

            // The cooldown as a clock: a dark sweep that shrinks back to twelve, a hand on its edge,
            // and a bright arc filling back up round the rim.
            float share = cooling && timed ? Mathf.Clamp01(left / timing.CooldownTotal) : 0f;
            icon.Sweep.enabled = cooling && timed;
            if (icon.Sweep.enabled) icon.Sweep.fillAmount = share;
            bool hand = share > 0.005f && !running;
            if (icon.Hand.enabled != hand) icon.Hand.enabled = hand;
            if (hand) icon.Hand.rectTransform.localEulerAngles = new Vector3(0f, 0f, share * 360f);

            // The rim: white and draining while the effect runs; the recharge arc while cooling;
            // full and breathing once ready.
            float duration = timing.ActiveUntil - now;
            Color ring;
            if (running)
            {
                float total = Mathf.Max(0.01f, timing.ActiveUntil - (timing.CooldownUntil - timing.CooldownTotal));
                if (icon.Ring.fillClockwise) icon.Ring.fillClockwise = false;
                icon.Ring.fillAmount = Mathf.Clamp01(duration / total);
                ring = Color.white;
            }
            else if (cooling)
            {
                if (!icon.Ring.fillClockwise) icon.Ring.fillClockwise = true;
                icon.Ring.fillAmount = timed ? 1f - share : 0f;
                ring = Color.Lerp(colour, Color.white, 0.35f);
                ring.a = 0.9f;
            }
            else
            {
                icon.Ring.fillAmount = 1f;
                ring = colour;
                ring.a = 0.55f + 0.175f * Mathf.Sin(real * 4f) + 0.45f * ready;
            }
            if (aiming) ring = Color.Lerp(ring, Color.white, 0.5f + 0.5f * Mathf.Sin(real * 10f));
            icon.Ring.color = ring;

            Color glow = colour;
            glow.a = !cooling ? 0.35f + 0.5f * ready : 0f;
            if (running) glow.a = 0.4f + 0.15f * Mathf.Sin(real * 6f);
            if (aiming) glow.a = 0.7f + 0.25f * Mathf.Sin(real * 10f);
            icon.Glow.color = glow;

            string seconds = null;
            if (running) seconds = Number(Mathf.CeilToInt(duration));
            else if (cooling && timed) seconds = left >= 10f ? Number(Mathf.CeilToInt(left)) : Tenths(Mathf.CeilToInt(left * 10f));
            else if (cooling) seconds = Lang.T("USED", "HẾT");
            icon.Seconds.text = seconds ?? "";
            icon.Seconds.color = running ? Color.white : new Color(1f, 1f, 1f, 0.95f);
            SetGlyphColour(icon, seconds != null ? new Color(1f, 1f, 1f, 0.28f) : Color.white);
            icon.Count.text = CountText(state, active);

            // --- what just happened to it ---
            float scale = 1f, shake = 0f;
            Color flash = Color.clear;
            // Refused: a shake and a red flash.
            if (deniedAge < DenySeconds)
            {
                float t = deniedAge / DenySeconds;
                shake = Mathf.Sin(t * Mathf.PI * 6f) * 11f * (1f - t);
                icon.Back.color = Color.Lerp(icon.Back.color, DenyColour, 1f - t);
                flash = new Color(DenyColour.r, DenyColour.g, DenyColour.b, 0.55f * (1f - t));
            }
            // Went off: a pop.
            if (usedAge < 0.3f) scale *= 1f + 0.25f * Mathf.Sin(Mathf.PI * usedAge / 0.3f);
            // Ready again: a white flash fading and a pop.
            if (ready > 0f)
            {
                scale *= 1f + 0.14f * ready * Mathf.Sin(Mathf.PI * Mathf.Clamp01(readyAge / 0.6f));
                if (flash.a < 0.7f * ready * ready) flash = new Color(1f, 1f, 1f, 0.7f * ready * ready);
            }
            // Held in while its key is down (not while choosing a target).
            if (!aiming && (key == 0 ? state.EmoteWasDown : state.Skill2WasDown)) scale *= 0.94f;

            // Switched: from the other slot to this one along an arc (the one coming to SLOT 1 over
            // the top, the other underneath), a little smaller mid-flight.
            Vector2 at = SlotCentre(key);
            if (swapAge < SwapSeconds)
            {
                float t = swapAge / SwapSeconds;
                float eased = t * t * (3f - 2f * t);
                at = Vector2.Lerp(SlotCentre(1 - key), at, eased) + new Vector2(0f, (key == 0 ? 30f : -30f) * Mathf.Sin(Mathf.PI * t));
                scale *= 1f - 0.14f * Mathf.Sin(Mathf.PI * t);
                if (flash.a < 0.35f * (1f - t)) flash = new Color(1f, 1f, 1f, 0.35f * (1f - t));
            }
            icon.Root.localScale = new Vector3(scale, scale, 1f);
            icon.Root.anchoredPosition = at + new Vector2(shake, 0f);
            SetFx(icon.Flash, flash);

            // The burst behind and the ring going out: whichever happened last of went off,
            // refused and ready again.
            float burstAge = 100f, burstSpan = 1f, burstGrow = 1f, burstAlpha = 0f;
            Color burstColour = colour;
            if (usedAge < UsedSeconds)
            {
                burstAge = usedAge;
                burstSpan = UsedSeconds;
                burstGrow = 1.3f;
                burstAlpha = 1f;
                burstColour = Color.Lerp(colour, Color.white, 0.45f);
            }
            if (deniedAge < DenySeconds && deniedAge < burstAge)
            {
                burstAge = deniedAge;
                burstSpan = DenySeconds;
                burstGrow = 0.45f;
                burstAlpha = 0.8f;
                burstColour = DenyColour;
            }
            if (readyAge < ReadySeconds && readyAge < burstAge)
            {
                burstAge = readyAge;
                burstSpan = ReadySeconds;
                burstGrow = 0.9f;
                burstAlpha = 0.85f;
                burstColour = Color.Lerp(colour, Color.white, 0.3f);
            }
            if (burstAge < burstSpan)
            {
                float t = burstAge / burstSpan;
                float fade = (1f - t) * (1f - t);
                float grow = 1f + burstGrow * (1f - (1f - t) * (1f - t));
                icon.Pulse.rectTransform.localScale = new Vector3(grow, grow, 1f);
                SetFx(icon.Pulse, new Color(burstColour.r, burstColour.g, burstColour.b, burstAlpha * (1f - t)));
                float back = 1f + burstGrow * 1.2f * t;
                icon.Burst.rectTransform.localScale = new Vector3(back, back, 1f);
                SetFx(icon.Burst, new Color(burstColour.r, burstColour.g, burstColour.b, burstAlpha * 0.9f * fade));
            }
            else
            {
                SetFx(icon.Pulse, Color.clear);
                SetFx(icon.Burst, Color.clear);
            }

            // READY! over the button as it comes back (on screen; over a chef the ring under it says so).
            bool word = onScreen && readyAge < ReadySeconds * 1.2f;
            SetActive(icon.Ready.gameObject, word);
            if (word)
            {
                float t = readyAge / (ReadySeconds * 1.2f);
                float pop = t < 0.2f ? Mathf.Lerp(1.4f, 1f, t / 0.2f) : 1f;
                icon.Ready.rectTransform.anchoredPosition = new Vector2(0f, ActiveSize * 0.62f + 14f * t);
                icon.Ready.rectTransform.localScale = new Vector3(pop, pop, 1f);
                Color c = Color.Lerp(colour, Color.white, 0.55f);
                c.a = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
                icon.Ready.color = c;
            }

            if (pending) SetGlyphColour(icon, new Color(1f, 1f, 1f, 0.5f + 0.5f * Mathf.Sin(real * 12f)));
        }

        /// <summary>An effect image shown in this colour, or switched off (not drawn at all) when clear.</summary>
        private static void SetFx(Image image, Color colour)
        {
            bool on = colour.a > 0.004f;
            if (image.enabled != on) image.enabled = on;
            if (on) image.color = colour;
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        // The timer texts, made once (no new strings every frame).
        private static readonly string[] s_numbers = new string[1000];
        private static readonly string[] s_tenths = new string[100];

        private static string Number(int value)
        {
            if (value < 0 || value >= s_numbers.Length) return value.ToString();
            return s_numbers[value] ?? (s_numbers[value] = value.ToString());
        }

        /// <summary>"4.2" for 42.</summary>
        private static string Tenths(int value)
        {
            if (value < 0 || value >= s_tenths.Length) return (value / 10f).ToString("0.0");
            return s_tenths[value] ?? (s_tenths[value] = (value / 10f).ToString("0.0"));
        }

        private void DrawChips(ChefState state, Bar bar, float barWidth, float maxRow)
        {
            var lines = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> line in state.Statuses) lines[line.Key] = line.Value;
            for (int i = bar.Chips.Count - 1; i >= 0; i--)
            {
                if (bar.Chips[i].Root != null && lines.ContainsKey(bar.Chips[i].Key)) continue;
                if (bar.Chips[i].Root != null) Object.Destroy(bar.Chips[i].Root.gameObject);
                bar.Chips.RemoveAt(i);
            }
            float real = Time.unscaledTime;
            foreach (KeyValuePair<string, string> line in state.Statuses)
            {
                Chip chip = bar.Chips.Find(delegate(Chip c) { return c.Key == line.Key; });
                if (chip == null)
                {
                    chip = MakeChip(bar.Root, line.Key);
                    bar.Chips.Add(chip);
                }
                string text = Lang.Pick(line.Value).Replace("\n", "  ").ToUpperInvariant();
                Special special = state.StatusSpecial(line.Key);
                List<Sprite> pictures = state.StatusPictures(line.Key);
                if (chip.Text != text || chip.Special != special || chip.Pictures != pictures)
                {
                    chip.Text = text;
                    chip.Label.text = text;
                    if (chip.Special != special)
                    {
                        chip.Special = special;
                        SpecialFx.ShowIcon(chip.Picture, chip.Glyph, special);
                    }
                    if (chip.Pictures != pictures)
                    {
                        chip.Pictures = pictures;
                        foreach (Image food in chip.Foods) Object.Destroy(food.gameObject);
                        chip.Foods.Clear();
                        for (int i = 0; pictures != null && i < pictures.Count; i++)
                        {
                            Image food = Img(chip.Root, "Food", pictures[i], ChipHeight - 4f);
                            food.preserveAspect = true;
                            food.rectTransform.anchorMin = food.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                            chip.Foods.Add(food);
                        }
                    }
                    chip.ChangedAt = real;
                }
            }
            if (bar.Chips.Count == 0) return;
            // Same order as the lines (module key order), so chips don't swap places.
            bar.Chips.Sort(delegate(Chip a, Chip b) { return string.CompareOrdinal(a.Key, b.Key); });

            // Rows of chips, bottom row first.
            var widths = new float[bar.Chips.Count];
            for (int i = 0; i < bar.Chips.Count; i++)
            {
                Chip chip = bar.Chips[i];
                bool dot = chip.Special != Special.None;
                chip.Dot.gameObject.SetActive(dot);
                float left = dot ? ChipHeight - 2f : 14f;
                chip.Label.rectTransform.anchoredPosition = new Vector2(left, 0f);
                float right = left + chip.Label.preferredWidth;
                foreach (Image food in chip.Foods)
                {
                    food.rectTransform.anchoredPosition = new Vector2(right + 6f + ChipHeight * 0.5f, 0f);
                    right += ChipHeight;
                }
                widths[i] = right + 16f;
            }
            int start = 0;
            float y = ChipBaseY;
            while (start < bar.Chips.Count)
            {
                int end = start;
                float row = widths[start];
                while (end + 1 < bar.Chips.Count && row + ChipGap + widths[end + 1] <= maxRow)
                {
                    end++;
                    row += ChipGap + widths[end];
                }
                float x = barWidth * 0.5f - row * 0.5f;
                for (int i = start; i <= end; i++)
                {
                    DrawChip(bar.Chips[i], new Vector2(x, y), widths[i], real);
                    x += widths[i] + ChipGap;
                }
                y += ChipHeight + ChipRowGap;
                start = end + 1;
            }
        }

        private static void DrawChip(Chip chip, Vector2 at, float width, float real)
        {
            Color colour = chip.Special != Special.None ? SpecialFx.ColourOf(chip.Special) : ChipNeutral;
            float age = real - chip.ChangedAt;
            // Pops in (and on every change), with a bright flash that settles into a soft glow.
            float pop = age < 0.3f ? 1f + 0.3f * (1f - age / 0.3f) * (1f - age / 0.3f) : 1f;
            float flash = Mathf.Clamp01(1f - age / 0.9f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(real * 3f);

            chip.Root.anchoredPosition = at + new Vector2(width * 0.5f, ChipHeight * 0.5f);
            chip.Root.sizeDelta = new Vector2(width, ChipHeight);
            chip.Root.localScale = new Vector3(pop, pop, 1f);

            Color back = Color.Lerp(ChipDark, colour, 0.32f + 0.3f * flash);
            back.a = 0.94f;
            chip.Back.color = back;
            chip.Frame.color = Color.Lerp(colour, Color.white, 0.2f + 0.6f * flash);
            Color halo = colour;
            halo.a = 0.25f + 0.15f * breathe + 0.5f * flash;
            chip.Halo.color = halo;
            chip.Dot.color = colour;
        }

        private Chip MakeChip(RectTransform parent, string key)
        {
            var chip = new Chip { Key = key };
            chip.Root = Rect("Chip " + key, parent, new Vector2(0f, 0f), Vector2.zero, new Vector2(100f, ChipHeight));
            chip.Halo = Sliced(chip.Root, "Halo", SpecialFx.RoundHalo, 26f);
            chip.Back = Sliced(chip.Root, "Back", SpecialFx.RoundBox, 0f);
            chip.Frame = Sliced(chip.Root, "Frame", SpecialFx.RoundFrame, 0f);

            // The special's icon: a disc with its letters, at the left end.
            float dot = ChipHeight - 10f;
            RectTransform dotRect = Rect("Dot", chip.Root, new Vector2(0f, 0.5f), new Vector2(5f + dot * 0.5f, 0f), new Vector2(dot, dot));
            chip.Dot = dotRect.gameObject.AddComponent<Image>();
            chip.Dot.raycastTarget = false;
            chip.Dot.sprite = SpecialFx.Disc;
            chip.Picture = Img(dotRect, "Picture", null, dot * 0.92f);
            chip.Picture.preserveAspect = true;
            chip.Picture.enabled = false;
            chip.Glyph = MakeText(dotRect, "Glyph", 12, TextAnchor.MiddleCenter);
            chip.Glyph.rectTransform.anchoredPosition = Vector2.zero;
            chip.Glyph.rectTransform.sizeDelta = new Vector2(dot, dot);

            chip.Label = MakeText(chip.Root, "Label", 20, TextAnchor.MiddleLeft);
            chip.Label.rectTransform.anchorMin = chip.Label.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            chip.Label.rectTransform.pivot = new Vector2(0f, 0.5f);
            chip.Label.rectTransform.sizeDelta = new Vector2(600f, ChipHeight);
            return chip;
        }

        /// <summary>A 9-sliced image filling its parent, grown by <paramref name="grow"/> on every side.</summary>
        private Image Sliced(RectTransform parent, string name, Sprite sprite, float grow)
        {
            RectTransform rect = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-grow, -grow);
            rect.offsetMax = new Vector2(grow, grow);
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            return image;
        }

        private static void SetGlyphColour(Icon icon, Color colour)
        {
            icon.Glyph.color = colour;
            // A picture under the seconds stays a little more visible than letters would.
            if (icon.Picture != null) icon.Picture.color = new Color(colour.r, colour.g, colour.b, Mathf.Max(colour.a, 0.42f));
        }

        private static string CountText(ChefState state, Special special)
        {
            int count;
            return state.Counts.TryGetValue(special, out count) && count != 0 ? count.ToString() : "";
        }

        private static void SetSpecial(Icon icon, Special special)
        {
            if (icon.Special == special) return;
            icon.Special = special;
            SpecialFx.ShowIcon(icon.Picture, icon.Glyph, special);
        }

        // --- building ---------------------------------------------------------------------------

        private Bar BarFor(ChefState state)
        {
            Bar bar;
            if (_bars.TryGetValue(state, out bar) && bar.Root != null) return bar;
            bar = new Bar();
            bar.Root = Rect("Bar", _root.transform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 10f));
            bar.Root.pivot = new Vector2(0f, 0f);

            for (int i = 0; i < bar.Actives.Length; i++)
            {
                bar.Actives[i] = MakeIcon(bar.Root, "Active" + (i + 1), ActiveSize, 46, 40, true);
                bar.Actives[i].Root.gameObject.SetActive(false);
            }
            for (int i = 0; i < bar.Small.Length; i++) bar.Small[i] = MakeIcon(bar.Root, "Small" + i, SmallSize, 24, 22, false);

            // Each slot's badge (over its button's outer top corner: top-left for SLOT 1, top-right for
            // SLOT 2, leaving the gap between them to the SWAP pill) and key cap (under it), over the buttons.
            for (int key = 0; key < bar.Slots.Length; key++)
            {
                var deco = new SlotDeco();
                Vector2 centre = SlotCentre(key);
                deco.Badge = Rect("Badge" + (key + 1), bar.Root, Vector2.zero, centre + new Vector2((key == 0 ? -1f : 1f) * ActiveSize * 0.38f, ActiveSize * 0.36f), new Vector2(34f, 34f));
                // A pill that stretches to its key's name (a single key stays round).
                Image rim = Sliced(deco.Badge, "Rim", SpecialFx.RoundBox, 3f);
                rim.color = OutlineColour;
                Image disc = Sliced(deco.Badge, "Disc", SpecialFx.RoundBox, 0f);
                disc.color = SlotColours[key];
                deco.BadgeText = MakeText(deco.Badge, "Key", 22, TextAnchor.MiddleCenter);
                deco.BadgeText.rectTransform.anchoredPosition = new Vector2(0f, 1f);
                deco.BadgeText.rectTransform.sizeDelta = new Vector2(26f, 30f);
                deco.BadgeText.horizontalOverflow = HorizontalWrapMode.Wrap;
                deco.BadgeText.verticalOverflow = VerticalWrapMode.Truncate;
                deco.BadgeText.resizeTextMinSize = 10;
                deco.BadgeText.resizeTextMaxSize = 22;
                deco.Badge.gameObject.SetActive(false);

                deco.Cap = Rect("Cap" + (key + 1), bar.Root, Vector2.zero, new Vector2(centre.x, 15f), new Vector2(ActiveSize - 6f, 28f));
                // The same keycap as the key hints on the menus (GameArt), with a ring in the slot's
                // colour round it that lights up while the key is held or its target is being chosen.
                deco.CapFrame = Sliced(deco.Cap, "Frame", SpecialFx.RoundFrame, 3f);
                deco.CapBack = Sliced(deco.Cap, "Back", GameArt.KeyCapSprite, 0f);
                deco.CapBack.color = Color.white;
                deco.CapText = MakeText(deco.Cap, "Key", 18, TextAnchor.MiddleCenter);
                KeyLettering(deco.CapText);
                // Over the cap's raised top, not the lip under it.
                deco.CapText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                // A long name ("D-PAD RIGHT", "RT: SWAP") shrinks to fit its cap.
                deco.CapText.rectTransform.sizeDelta = new Vector2(ActiveSize - 16f, 26f);
                deco.CapText.horizontalOverflow = HorizontalWrapMode.Wrap;
                deco.CapText.verticalOverflow = VerticalWrapMode.Truncate;
                deco.CapText.resizeTextForBestFit = true;
                deco.CapText.resizeTextMinSize = 10;
                deco.CapText.resizeTextMaxSize = 18;
                deco.Cap.gameObject.SetActive(false);
                bar.Slots[key] = deco;
            }
            // Between the two slots, where the buttons' tops curve apart.
            bar.SwapPill = Rect("SwapPill", bar.Root, Vector2.zero, new Vector2(ActiveSize + SlotGap * 0.5f, ActiveSize + 24f), new Vector2(70f, 22f));
            // The switch key, as the same keycap as every other key hint.
            Image pillBack = Sliced(bar.SwapPill, "Back", GameArt.KeyCapSprite, 0f);
            pillBack.color = Color.white;
            bar.SwapText = MakeText(bar.SwapPill, "Key", 14, TextAnchor.MiddleCenter);
            KeyLettering(bar.SwapText);
            bar.SwapText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            bar.SwapText.color = GameArt.KeyTextColour;
            bar.SwapPill.gameObject.SetActive(false);

            // Centred over the active button (its top is at ActiveSize + 30).
            bar.Reason = MakeText(bar.Root, "Reason", 24, TextAnchor.LowerCenter);
            bar.Reason.rectTransform.pivot = new Vector2(0.5f, 0f);
            bar.Reason.rectTransform.anchoredPosition = new Vector2(ActiveSize * 0.5f, ActiveSize + 42f);
            bar.Reason.gameObject.SetActive(false);

            bar.DetailsHint = MakeText(bar.Root, "DetailsHint", 16, TextAnchor.MiddleLeft);
            bar.DetailsHint.rectTransform.anchorMin = bar.DetailsHint.rectTransform.anchorMax = Vector2.zero;
            bar.DetailsHint.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.DetailsHint.color = new Color(0.86f, 0.9f, 0.96f, 0.8f);

            // A line in the player's colour under the bar (several players on this machine).
            RectTransform strip = Rect("Strip", bar.Root, new Vector2(0f, 0f), Vector2.zero, new Vector2(10f, 5f));
            bar.Strip = strip.gameObject.AddComponent<Image>();
            bar.Strip.raycastTarget = false;
            bar.Strip.sprite = SpecialFx.RoundBox;
            bar.Strip.type = Image.Type.Sliced;
            strip.gameObject.SetActive(false);

            RectTransform chip = Rect("PlayerChip", bar.Root, new Vector2(0f, 0f), new Vector2(-24f, ActiveSize * 0.5f + 30f), new Vector2(40f, 28f));
            bar.PlayerBack = chip.gameObject.AddComponent<Image>();
            bar.PlayerBack.raycastTarget = false;
            bar.PlayerBack.sprite = SpecialFx.Disc;
            bar.Player = MakeText(chip, "Player", 18, TextAnchor.MiddleCenter);
            bar.Player.rectTransform.anchoredPosition = Vector2.zero;
            chip.gameObject.SetActive(false);

            _bars[state] = bar;
            return bar;
        }

        private Icon MakeIcon(RectTransform parent, string name, float size, int glyphSize, int secondsSize, bool active)
        {
            var icon = new Icon();
            icon.Root = Rect(name, parent, new Vector2(0f, 0f), Vector2.zero, new Vector2(size, size));
            if (active)
            {
                // Behind everything: the burst when it goes off.
                icon.Burst = Img(icon.Root, "Burst", SpecialFx.Glow, size * 1.9f);
                icon.Burst.enabled = false;
            }
            Image shadow = Img(icon.Root, "Shadow", SpecialFx.Disc, size + 10f);
            shadow.color = ShadowColour;
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            icon.Glow = Img(icon.Root, "Glow", SpecialFx.Glow, size * 1.7f);
            icon.Glow.color = Color.clear;
            icon.Back = Img(icon.Root, "Back", SpecialFx.Disc, size);
            Image shine = Img(icon.Root, "Shine", SpecialFx.Glow, size * 0.9f);
            shine.color = new Color(1f, 1f, 1f, 0.22f);
            shine.rectTransform.anchoredPosition = new Vector2(-size * 0.12f, size * 0.14f);
            icon.Picture = Img(icon.Root, "Picture", null, size * 0.86f);
            icon.Picture.preserveAspect = true;
            icon.Picture.enabled = false;
            icon.Glyph = MakeText(icon.Root, "Glyph", glyphSize, TextAnchor.MiddleCenter);
            icon.Glyph.rectTransform.anchoredPosition = Vector2.zero;
            icon.Sweep = Img(icon.Root, "Sweep", SpecialFx.Disc, size);
            icon.Sweep.type = Image.Type.Filled;
            icon.Sweep.fillMethod = Image.FillMethod.Radial360;
            icon.Sweep.fillOrigin = (int)Image.Origin360.Top;
            icon.Sweep.fillClockwise = false;
            icon.Sweep.color = SweepColour;
            icon.Sweep.enabled = false;
            if (active)
            {
                // A flash over the picture (red when refused, white when ready), and the cooldown
                // clock's hand: a plain bar from the middle to the rim, turned to the sweep's edge.
                icon.Flash = Img(icon.Root, "Flash", SpecialFx.Disc, size);
                icon.Flash.enabled = false;
                RectTransform hand = Rect("Hand", icon.Root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, size * 0.47f));
                hand.pivot = new Vector2(0.5f, 0f);
                icon.Hand = hand.gameObject.AddComponent<Image>();
                icon.Hand.raycastTarget = false;
                icon.Hand.color = new Color(1f, 1f, 1f, 0.85f);
                icon.Hand.enabled = false;
            }
            icon.Ring = Img(icon.Root, "Ring", SpecialFx.Ring, size + 6f);
            icon.Ring.type = Image.Type.Filled;
            icon.Ring.fillMethod = Image.FillMethod.Radial360;
            icon.Ring.fillOrigin = (int)Image.Origin360.Top;
            icon.Ring.fillClockwise = false;
            if (active)
            {
                icon.Pulse = Img(icon.Root, "Pulse", SpecialFx.Ring, size + 6f);
                icon.Pulse.enabled = false;
            }
            icon.Seconds = MakeText(icon.Root, "Seconds", secondsSize, TextAnchor.MiddleCenter);
            icon.Seconds.rectTransform.anchoredPosition = Vector2.zero;
            icon.Count = MakeText(icon.Root, "Count", Mathf.RoundToInt(secondsSize * 0.75f), TextAnchor.MiddleCenter);
            icon.Count.rectTransform.anchoredPosition = new Vector2(size * 0.36f, size * 0.36f);
            icon.Count.color = new Color(1f, 0.95f, 0.6f, 1f);
            if (active)
            {
                icon.Ready = MakeText(icon.Root, "Ready", 24, TextAnchor.MiddleCenter);
                icon.Ready.text = Lang.T("READY!", "SẴN SÀNG!");
                icon.Ready.gameObject.SetActive(false);
            }
            return icon;
        }

        private RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _root.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private Image Img(RectTransform parent, string name, Sprite sprite, float size)
        {
            RectTransform rect = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            return image;
        }

        /// <summary>
        /// A keycap's lettering as the game's own keycaps have it: the plain font and no outline. The
        /// dark outline every other text on the bar gets smears dark letters on a light cap.
        /// </summary>
        private static void KeyLettering(Text text)
        {
            text.font = GameArt.KeyFont(SpecialFx.Font);
            Outline outline = text.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
        }

        private static Color LabelFaded(Color colour)
        {
            colour.a = 0.7f;
            return colour;
        }

        private Text MakeText(RectTransform parent, string name, int size, TextAnchor alignment)
        {
            Vector2 anchor = parent == null ? Vector2.zero : new Vector2(0.5f, 0.5f);
            if (alignment == TextAnchor.LowerLeft || alignment == TextAnchor.LowerCenter) anchor = new Vector2(0f, 0f);
            RectTransform rect = Rect(name, parent, anchor, Vector2.zero, new Vector2(400f, 40f));
            Text text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.supportRichText = false;
            text.font = SpecialFx.Font;
            text.fontSize = size;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColour;
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        internal void Destroy()
        {
            foreach (ViewCanvas v in _views)
                if (v.Canvas != null) Object.Destroy(v.Canvas.gameObject);
            _views.Clear();
            foreach (Bar bar in _bars.Values)
                if (bar.Root != null) Object.Destroy(bar.Root.gameObject);
            if (_root != null) Object.Destroy(_root);
            _bars.Clear();
        }
    }
}
