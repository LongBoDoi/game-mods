using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// A group of special skills. Every non-abstract class implementing this in the assembly is
    /// created once when the plugin loads and its <see cref="Register"/> called, where it hooks
    /// into <see cref="SpecialRuntime"/> (actives, speed modifiers, tick, net topics). Harmony
    /// patches in the same file are applied by the plugin's PatchAll as usual.
    /// </summary>
    internal interface ISpecialModule
    {
        void Register();
    }

    /// <summary>What an active special does. Only <see cref="Execute"/> is required.</summary>
    internal sealed class ActiveHandler
    {
        /// <summary>
        /// Server only: do it. False when there's nothing to use it on (no cooldown is started and
        /// the player hears a "no"). Called with the activating chef's state.
        /// </summary>
        public Func<ChefState, bool> Execute;

        /// <summary>
        /// Optional, the player's own machine when it isn't the server: what to show or move at
        /// once, before the server answers (its effect must match what Execute will do).
        /// </summary>
        public Action<ChefState> Predict;

        /// <summary>Optional, every machine once the server has confirmed it (buffs, effects).</summary>
        public Action<ChefState> OnActivated;

        /// <summary>
        /// Optional, the player's own machine: what it can be used on right now, the one it would
        /// pick anyway first. With this, holding the skill key lets the player choose among them
        /// (see <see cref="SpecialAim"/>) and Execute gets the choice in
        /// <see cref="ChefState.HasAimPoint"/>, <see cref="ChefState.AimPoint"/> and
        /// <see cref="ChefState.AimChef"/>.
        /// </summary>
        public Func<ChefState, List<AimTarget>> Targets;

        /// <summary>Seconds the effect lasts (shown on the HUD; ChefState.ActiveUntil).</summary>
        public float Duration;
    }

    /// <summary>A timed effect on a chef, the same on every machine.</summary>
    internal struct Buff
    {
        public float Until;
        public float Strength;
        public uint Source;
    }

    /// <summary>Buff IDs the framework applies itself. Modules may use any other number.</summary>
    internal static class BuffId
    {
        /// <summary>Run speed +Strength (0.3 = +30%). Applied in movement on every machine.</summary>
        internal const int RunSpeed = 1;
        /// <summary>Dash speed +Strength.</summary>
        internal const int DashSpeed = 2;
        /// <summary>No dash recharge while it lasts.</summary>
        internal const int NoDashCooldown = 3;
        /// <summary>Every skill level +Strength (may be negative).</summary>
        internal const int SkillBonus = 4;
        /// <summary>Can't move or dash while it lasts (sneezing, yawning, posing).</summary>
        internal const int Frozen = 5;
        /// <summary>Running and Dashing levels +Strength.</summary>
        internal const int MoveBonus = 6;
        /// <summary>Chopping and washing go (1 + Strength) times as fast (FOCUS). Applied in Skills.Multiplier.</summary>
        internal const int WorkSpeed = 7;
    }

    /// <summary>One active slot's timing (SpecialRuntime.Now): its cooldown and how long its effect runs.</summary>
    internal sealed class ActiveTimer
    {
        /// <summary>When it can be used again, and its full cooldown.</summary>
        public float CooldownUntil;
        public float CooldownTotal;
        /// <summary>When its effect (if it has one) ends.</summary>
        public float ActiveUntil;
    }

    /// <summary>One chef in the kitchen, as the specials see it, on this machine.</summary>
    internal sealed class ChefState
    {
        public GameObject Chef;
        public PlayerControls Controls;
        public PlayerIDProvider Provider;
        public uint Id;
        /// <summary>Its player is on this machine.</summary>
        public bool Local;
        /// <summary>Its loadout (never null), refreshed twice a second.</summary>
        public int[] Loadout = SpecialCatalog.Empty();

        /// <summary>
        /// Each active slot's cooldown and effect (index 0 = active 1, 1 = active 2; see
        /// <see cref="SpecialCatalog.ActiveSlots"/>). Every machine keeps them, from the host's confirmations.
        /// </summary>
        public readonly ActiveTimer[] Timing = { new ActiveTimer(), new ActiveTimer() };
        /// <summary>
        /// The player's machine: the two actives have traded places on the skill bar (the SWITCH
        /// KEY flips it), so SLOT 1 (the SKILL KEY) holds active 2 and SLOT 2 (the SKILL 2 KEY)
        /// active 1. Only the bar and the keys follow it: <see cref="Timing"/> stays with the
        /// loadout slot. Back to false whenever the chef's actives change (see <see cref="CheckSwap"/>).
        /// </summary>
        internal bool Swapped;
        // The actives Swapped was set for: a new pick or a reorder puts them back in picker order.
        private Special _swapFirst, _swapSecond;
        /// <summary>The player's machine: the loadout slot last pressed (-1: none), and when (Time.unscaledTime).</summary>
        internal int PressedSlot = -1;
        internal float PressedAt = -10f;
        /// <summary>
        /// The active being used right now (in its Execute, Predict, OnActivated) and its slot:
        /// handlers read this, never "the" active, as a chef can have two.
        /// </summary>
        public Special Using;
        public int UsingSlot;
        /// <summary>After any use, neither active can be used again until then (no two in a few frames).</summary>
        internal float LockoutUntil;
        internal bool EmoteWasDown;
        internal bool SwitchWasDown;
        internal bool Skill2WasDown;
        internal float PendingUntil;

        /// <summary>
        /// Where the player's own machine had the chef, and which way it faced, when the active was
        /// pressed. The host's view of a remote chef lags its owner's by a few frames, so an
        /// Execute that aims (vault, blink, the teammate you face...) should aim from these. On the
        /// host's own chefs they are simply the chef's position and facing at the press.
        /// </summary>
        public Vector3 RequestPosition;
        public Vector3 RequestForward = Vector3.forward;

        /// <summary>
        /// The press chose a target (held the skill key and picked one): Execute uses the one at
        /// <see cref="AimPoint"/> (flat, within a little of it) or, for a chef, <see cref="AimChef"/>,
        /// whichever way the chef faces. <see cref="RequestForward"/> then points at it.
        /// </summary>
        public bool HasAimPoint;
        public Vector3 AimPoint;
        public ChefState AimChef;

        /// <summary>Flat distance from the chosen target's spot (MaxValue when none was chosen).</summary>
        public float AimDistance(Vector3 point)
        {
            if (!HasAimPoint) return float.MaxValue;
            Vector3 offset = point - AimPoint;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>Every machine: holding the skill key to choose a target until then (can't run meanwhile).</summary>
        internal float AimingUntil;
        /// <summary>The player's machine: choosing a target now.</summary>
        internal SpecialAim.Session Aim;
        /// <summary>Other machines: what this chef has chosen.</summary>
        internal SpecialAim.Remote RemoteAim;

        /// <summary>Set by Execute (with <see cref="Refuse"/>) when it returns false: shown to the player.</summary>
        internal string RefuseReason;

        /// <summary>
        /// Execute: say why it can't be used now (e.g. "NO COUNTER IN FRONT"); returns false so it
        /// reads <c>return state.Refuse("...");</c>. The player sees it over their skill bar.
        /// </summary>
        public bool Refuse(string reason)
        {
            RefuseReason = reason;
            return false;
        }

        /// <summary>
        /// Timers the skill bar shows on a special's icon (a passive's recharge, a charge
        /// building up...): special -> (until, total) in <see cref="SpecialRuntime.Now"/> seconds.
        /// </summary>
        internal readonly Dictionary<Special, Vector2> Timers = new Dictionary<Special, Vector2>();

        /// <summary>
        /// Shows a recharge sweep on this special's icon in the skill bar until <paramref name="until"/>
        /// (SpecialRuntime.Now), out of <paramref name="total"/> seconds. Local chefs only matter.
        /// </summary>
        public void SetTimer(Special special, float until, float total)
        {
            Timers[special] = new Vector2(until, Mathf.Max(0.01f, total));
        }

        /// <summary>A number on the special's icon (charges, stacks, stored items); 0 hides it.</summary>
        internal readonly Dictionary<Special, int> Counts = new Dictionary<Special, int>();

        public void SetCount(Special special, int count)
        {
            if (count == 0) Counts.Remove(special);
            else Counts[special] = count;
        }

        public readonly Dictionary<int, Buff> Buffs = new Dictionary<int, Buff>();

        /// <summary>Scratch space for modules, cleared with the level. Key by your special's name.</summary>
        public readonly Dictionary<string, object> Data = new Dictionary<string, object>();

        // Status chips over the skill bar (local chefs only), one per module key: text and the
        // special it belongs to (its colour and icon letters).
        private readonly SortedDictionary<string, string> _statuses = new SortedDictionary<string, string>();
        private readonly Dictionary<string, Special> _statusSpecials = new Dictionary<string, Special>();
        private readonly Dictionary<string, List<Sprite>> _statusPictures = new Dictionary<string, List<Sprite>>();
        private string _status;

        /// <summary>
        /// Sets (or clears, with null/empty) this module's status chip over the skill bar. Each
        /// module uses its own key, so modules never overwrite each other.
        /// </summary>
        public void SetStatus(string module, string text)
        {
            SetStatus(module, text, Special.None);
        }

        /// <summary>
        /// The same, with the special the chip belongs to (shown in its colour, with its icon) and
        /// pictures to show after the text.
        /// </summary>
        public void SetStatus(string module, string text, Special special, List<Sprite> pictures = null)
        {
            string current;
            bool had = _statuses.TryGetValue(module, out current);
            if (string.IsNullOrEmpty(text))
            {
                if (!had) return;
                _statuses.Remove(module);
                _statusSpecials.Remove(module);
                _statusPictures.Remove(module);
            }
            else
            {
                _statusSpecials[module] = special;
                // The same pictures again stay the same list: the bar takes another one for a change.
                List<Sprite> shown = StatusPictures(module);
                if (shown == null || pictures == null || !shown.SequenceEqual(pictures)) _statusPictures[module] = pictures;
                if (had && current == text) return;
                _statuses[module] = text;
            }
            _status = _statuses.Count > 0 ? string.Join("\n", new List<string>(_statuses.Values).ToArray()) : null;
        }

        /// <summary>Every module's chip: key, text (in key order).</summary>
        public IEnumerable<KeyValuePair<string, string>> Statuses
        {
            get { return _statuses; }
        }

        /// <summary>The special a module's chip belongs to (None when not given).</summary>
        public Special StatusSpecial(string module)
        {
            Special special;
            return _statusSpecials.TryGetValue(module, out special) ? special : Special.None;
        }

        /// <summary>The pictures on a module's chip (null when not given).</summary>
        public List<Sprite> StatusPictures(string module)
        {
            List<Sprite> pictures;
            return _statusPictures.TryGetValue(module, out pictures) ? pictures : null;
        }

        /// <summary>Every module's line, joined (null when none).</summary>
        public string Status
        {
            get { return _status; }
        }

        /// <summary>The active in slot <paramref name="index"/> (0 = active 1, 1 = active 2).</summary>
        public Special ActiveAt(int index)
        {
            return SpecialCatalog.ActiveIn(Loadout, index);
        }

        /// <summary>The active slot (0 or 1) holding <paramref name="special"/>, or -1.</summary>
        public int SlotOf(Special special)
        {
            if (special == Special.None) return -1;
            for (int i = 0; i < Timing.Length; i++)
                if (ActiveAt(i) == special) return i;
            return -1;
        }

        public bool HasActive(Special special)
        {
            return SlotOf(special) >= 0;
        }

        /// <summary>Does the chef have any active at all?</summary>
        public bool AnyActive
        {
            get { return ActiveAt(0) != Special.None || ActiveAt(1) != Special.None; }
        }

        /// <summary>
        /// The loadout slot (0 = active 1, 1 = active 2) sitting in skill bar slot
        /// <paramref name="key"/> (0 = SLOT 1, fired by the SKILL KEY; 1 = SLOT 2, fired by the
        /// SKILL 2 KEY), or -1 when that bar slot is empty. A chef with one active has it in SLOT 1.
        /// </summary>
        public int SlotOnKey(int key)
        {
            bool first = ActiveAt(0) != Special.None, second = ActiveAt(1) != Special.None;
            if (!first || !second)
            {
                if (key != 0) return -1;
                return first ? 0 : second ? 1 : -1;
            }
            if (key != 0 && key != 1) return -1;
            return (key == 0) != Swapped ? 0 : 1;
        }

        /// <summary>The skill bar slot (0 = SLOT 1, 1 = SLOT 2) holding loadout slot <paramref name="slot"/>, or -1.</summary>
        public int KeyOf(int slot)
        {
            if (slot < 0) return -1;
            if (SlotOnKey(0) == slot) return 0;
            return SlotOnKey(1) == slot ? 1 : -1;
        }

        /// <summary>
        /// After the loadout was read: when the actives are not the ones <see cref="Swapped"/> was
        /// set for (a new level's chef, a re-pick, a reorder in the picker, a sync update), they go
        /// back to picker order, ACTIVE 1 in SLOT 1.
        /// </summary>
        internal void CheckSwap()
        {
            Special first = ActiveAt(0), second = ActiveAt(1);
            if (first == _swapFirst && second == _swapSecond) return;
            _swapFirst = first;
            _swapSecond = second;
            Swapped = false;
        }

        /// <summary>
        /// The loadout slot in SLOT 1, the one the SKILL KEY uses (0 when the chef has no active).
        /// </summary>
        public int SelectedSlot
        {
            get
            {
                int slot = SlotOnKey(0);
                return slot >= 0 ? slot : 0;
            }
        }

        /// <summary>The active the SKILL KEY uses now (None if the chef has none).</summary>
        public Special SelectedActive
        {
            get { return ActiveAt(SelectedSlot); }
        }

        /// <summary>The timing of the slot holding <paramref name="special"/> (null if the chef doesn't have it).</summary>
        public ActiveTimer TimingOf(Special special)
        {
            int slot = SlotOf(special);
            return slot >= 0 ? Timing[slot] : null;
        }

        /// <summary>When <paramref name="special"/>'s effect ends (0 if the chef doesn't have it).</summary>
        public float RunningUntil(Special special)
        {
            ActiveTimer timing = TimingOf(special);
            return timing != null ? timing.ActiveUntil : 0f;
        }

        public bool Has(Special special)
        {
            for (int i = 0; i < Loadout.Length; i++)
                if (Loadout[i] == (int)special) return true;
            return false;
        }

        public TeamID Team
        {
            get { return Provider != null ? Provider.GetTeam() : TeamID.One; }
        }

        public Vector3 Position
        {
            get { return Chef != null ? Chef.transform.position : Vector3.zero; }
        }

        public Vector3 Forward
        {
            get { return Chef != null ? Chef.transform.forward : Vector3.forward; }
        }

        public T Get<T>(string key, T fallback)
        {
            object value;
            return Data.TryGetValue(key, out value) && value is T ? (T)value : fallback;
        }

        public void Set(string key, object value)
        {
            Data[key] = value;
        }
    }

    /// <summary>
    /// Runs the special skills during a level on every machine: keeps track of the chefs and their
    /// loadouts, turns a local player's EMOTE press into their active (done by the server, then
    /// confirmed to every machine), times cooldowns and buffs, feeds speed changes to movement
    /// (which every machine simulates, see MovementPatch), and gives the modules a tick.
    ///
    /// Time here is <see cref="Now"/>, which stops while the game is paused.
    /// </summary>
    internal static class SpecialRuntime
    {
        private const float RefreshSeconds = 0.5f;
        private const float PendingSeconds = 0.6f;
        // A client's view of its cooldown can run a little ahead of the host's.
        private const float CooldownSlack = 0.3f;
        /// <summary>
        /// The most all specials and buffs together can multiply run or dash speed by, before the
        /// RUNNING or DASHING skill (so Sprinter, Tiny Chef, Momentum, Rally Cry... can't pile up).
        /// </summary>
        internal const float MaxSpecialSpeed = 1.6f;
        /// <summary>The most specials and buffs together can add to a skill's level (or take away).</summary>
        internal const int MaxBonusLevels = 2, MaxMoveBonusLevels = 3, MinBonusLevels = -3;

        private static readonly List<ChefState> s_chefs = new List<ChefState>();
        private static readonly Dictionary<int, ChefState> s_byObject = new Dictionary<int, ChefState>();
        private static readonly Dictionary<Special, ActiveHandler> s_actives = new Dictionary<Special, ActiveHandler>();
        private static readonly HashSet<string> s_failed = new HashSet<string>();
        private static float s_nextRefresh;
        private static bool s_inLevel;
        private static float s_now;
        private static float s_levelStartedAt;
        private static SpecialHud s_hud;

        /// <summary>Changes to run speed: multipliers (1 = none), every machine, every frame.</summary>
        internal static readonly List<Func<ChefState, float>> RunSpeedModifiers = new List<Func<ChefState, float>>();
        /// <summary>Changes to dash speed (so distance). Together capped at <see cref="MaxSpecialSpeed"/>.</summary>
        internal static readonly List<Func<ChefState, float>> DashSpeedModifiers = new List<Func<ChefState, float>>();
        /// <summary>
        /// Dash speed changes outside that cap: a dash a special itself is about (Charge Dash's
        /// charged release), not a stacking bonus.
        /// </summary>
        internal static readonly List<Func<ChefState, float>> UncappedDashSpeedModifiers = new List<Func<ChefState, float>>();
        /// <summary>Changes to the dash recharge time (0 = none).</summary>
        internal static readonly List<Func<ChefState, float>> DashCooldownModifiers = new List<Func<ChefState, float>>();
        /// <summary>False from any of these: the chef can't start a dash now.</summary>
        internal static readonly List<Func<ChefState, bool>> DashAllowed = new List<Func<ChefState, bool>>();
        /// <summary>Extra skill levels (may be negative).</summary>
        internal static readonly List<Func<ChefState, Skill, int>> LevelBonusProviders = new List<Func<ChefState, Skill, int>>();

        /// <summary>Every frame during a level, every machine (check SpecialNet.IsServer for server work).</summary>
        internal static event Action<float> Tick;
        /// <summary>Every frame during a level, every machine, even while the game is paused (UI work).</summary>
        internal static event Action Frame;
        /// <summary>Once the skill screen has closed and the level is about to start.</summary>
        internal static event Action LevelStarted;
        /// <summary>The level was left (or a new one is loading).</summary>
        internal static event Action LevelEnded;
        /// <summary>Every machine: a chef used its active (after the server confirmed it).</summary>
        internal static event Action<ChefState, Special> Activated;

        /// <summary>Seconds of play: stops while the game is paused.</summary>
        internal static float Now
        {
            get { return s_now; }
        }

        /// <summary>Seconds since the level started (after the skill screen).</summary>
        internal static float LevelTime
        {
            get { return s_now - s_levelStartedAt; }
        }

        internal static bool InLevel
        {
            get { return s_inLevel; }
        }

        internal static IList<ChefState> Chefs
        {
            get { return s_chefs; }
        }

        internal static bool IsServer
        {
            get { return SpecialNet.IsServer; }
        }

        // --- setup ------------------------------------------------------------------------------

        /// <summary>Creates every module and lets it register (from Plugin.Awake).</summary>
        internal static void RegisterModules()
        {
            SpecialNet.Register(SpecialNet.Topic.ActivateRequest, OnActivateRequest);
            SpecialNet.Register(SpecialNet.Topic.Activated, OnActivated);
            SpecialNet.Register(SpecialNet.Topic.Denied, OnDenied);
            SpecialNet.Register(SpecialNet.Topic.Buff, OnBuff);
            SpecialFx.Register();
            SpecialAim.Register();

            int count = 0;
            foreach (Type type in typeof(SpecialRuntime).Assembly.GetTypes())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(ISpecialModule).IsAssignableFrom(type)) continue;
                try
                {
                    ((ISpecialModule)Activator.CreateInstance(type)).Register();
                    count++;
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không bật được nhóm kỹ năng đặc biệt " + type.Name + ": " + error);
                }
            }
            var missing = new List<string>();
            foreach (Special special in Enum.GetValues(typeof(Special)))
            {
                SpecialInfo info = SpecialCatalog.Info(special);
                if (info != null && info.Kind == SpecialKind.Active && !s_actives.ContainsKey(special))
                    missing.Add(info.NameEn);
            }
            Plugin.Log.LogInfo("Kỹ năng đặc biệt: " + count + " nhóm" +
                (missing.Count > 0 ? "; chưa có cách dùng: " + string.Join(", ", missing.ToArray()) : ""));
        }

        internal static void RegisterActive(Special special, ActiveHandler handler)
        {
            s_actives[special] = handler;
        }

        /// <summary>A new level is loading (before the skill screen): forget the last one.</summary>
        internal static void NewLevel()
        {
            if (s_inLevel) Raise(LevelEnded, "LevelEnded");
            s_inLevel = false;
            s_chefs.Clear();
            s_byObject.Clear();
            if (s_hud != null) s_hud.Destroy();
            s_hud = null;
            SpecialFx.Clear();
            SpecialAim.Destroy();
        }

        /// <summary>The skill screen has closed: loadouts are set, the level starts.</summary>
        internal static void StartLevel()
        {
            s_inLevel = Plugin.Enabled.Value;
            if (!s_inLevel) return;
            s_levelStartedAt = s_now;
            s_nextRefresh = 0f;
            Refresh();
            Raise(LevelStarted, "LevelStarted");
            foreach (ChefState state in s_chefs)
                if (state.Local && Array.Exists(state.Loadout, pick => pick != 0))
                {
                    s_hud = new SpecialHud();
                    break;
                }
        }

        // --- lookups ----------------------------------------------------------------------------

        /// <summary>The state of the chef this object is (or is part of); null if none.</summary>
        internal static ChefState StateOf(GameObject chef)
        {
            if (chef == null || !s_inLevel) return null;
            ChefState state;
            if (s_byObject.TryGetValue(chef.GetInstanceID(), out state)) return state;
            PlayerControls controls = chef.GetComponentInParent<PlayerControls>();
            if (controls != null && s_byObject.TryGetValue(controls.gameObject.GetInstanceID(), out state)) return state;
            return null;
        }

        internal static ChefState StateById(uint id)
        {
            if (id == 0) return null;
            for (int i = 0; i < s_chefs.Count; i++)
                if (s_chefs[i].Id == id) return s_chefs[i];
            return null;
        }

        /// <summary>Does this chef have this special or quirk (cached, cheap)?</summary>
        internal static bool Has(GameObject chef, Special special)
        {
            ChefState state = StateOf(chef);
            return state != null && state.Has(special);
        }

        /// <summary>Does any chef in the kitchen have it (team-wide specials never stack)?</summary>
        internal static bool AnyHas(Special special)
        {
            if (!s_inLevel) return false;
            for (int i = 0; i < s_chefs.Count; i++)
                if (s_chefs[i].Has(special)) return true;
            return false;
        }

        /// <summary>Chefs on the same team as this one, not counting it.</summary>
        internal static List<ChefState> Teammates(ChefState chef)
        {
            var list = new List<ChefState>();
            if (chef == null) return list;
            for (int i = 0; i < s_chefs.Count; i++)
                if (s_chefs[i] != chef && s_chefs[i].Team == chef.Team) list.Add(s_chefs[i]);
            return list;
        }

        /// <summary>
        /// Are these two chefs played by the same player (a player alone controls two chefs)? The
        /// same answer on every machine: the player's own machine knows its players' chefs, the
        /// others know them from the builds each machine published (see SkillSync).
        /// </summary>
        internal static bool SamePlayer(ChefState a, ChefState b)
        {
            if (a == null || b == null) return false;
            if (a == b) return true;
            if (a.Local != b.Local) return false;
            if (a.Local)
                return a.Provider != null && b.Provider != null && a.Provider.GetID() == b.Provider.GetID();
            string ownerA = SkillSync.RemoteOwner(a.Id), ownerB = SkillSync.RemoteOwner(b.Id);
            return ownerA != null && ownerA == ownerB;
        }

        /// <summary>The other chefs of this chef's player (none unless they play alone).</summary>
        internal static List<ChefState> SiblingsOf(ChefState chef)
        {
            var list = new List<ChefState>();
            if (chef == null) return list;
            for (int i = 0; i < s_chefs.Count; i++)
                if (s_chefs[i] != chef && SamePlayer(s_chefs[i], chef)) list.Add(s_chefs[i]);
            return list;
        }

        /// <summary>
        /// Is a player steering this chef right now (not the parked one of a player alone)? Every
        /// machine agrees: the game keeps the controls of the parked chef switched off everywhere.
        /// </summary>
        internal static bool PlayerControlled(ChefState chef)
        {
            PlayerControls controls = chef != null ? chef.Controls : null;
            return controls != null && controls.enabled && !controls.IsSuppressed();
        }

        // --- buffs ------------------------------------------------------------------------------

        /// <summary>
        /// Starts a buff on this machine only. Use <see cref="BroadcastBuff"/> for anything that
        /// changes movement or skills, which every machine must agree on.
        /// </summary>
        internal static void AddBuffLocal(ChefState target, int buff, float duration, float strength, ChefState source)
        {
            if (target == null) return;
            // Lone Wolf: nothing from a teammate.
            if (source != null && source != target && source.Team == target.Team && target.Has(Special.LoneWolf)) return;
            Buff current;
            float until = s_now + duration;
            if (target.Buffs.TryGetValue(buff, out current) && current.Until > s_now)
            {
                // Refreshing keeps the longer time and the stronger effect.
                if (Mathf.Abs(current.Strength) > Mathf.Abs(strength)) strength = current.Strength;
                if (current.Until > until) until = current.Until;
            }
            target.Buffs[buff] = new Buff { Until = until, Strength = strength, Source = source != null ? source.Id : 0 };
        }

        /// <summary>Starts a buff on every machine (from any machine; it goes through the host).</summary>
        internal static void BroadcastBuff(ChefState target, int buff, float duration, float strength, ChefState source)
        {
            if (target == null) return;
            if (target.Id == 0)
            {
                AddBuffLocal(target, buff, duration, strength, source);
                return;
            }
            SpecialNet.SendToAll(new SpecialMessage
            {
                Topic = SpecialNet.Topic.Buff, Chef = target.Id, I = buff, A = duration, B = strength,
                D = source != null ? source.Id : 0
            });
        }

        internal static bool HasBuff(ChefState chef, int buff)
        {
            Buff value;
            return chef != null && chef.Buffs.TryGetValue(buff, out value) && value.Until > s_now;
        }

        /// <summary>The strength of an active buff, or 0.</summary>
        internal static float BuffStrength(ChefState chef, int buff)
        {
            Buff value;
            return chef != null && chef.Buffs.TryGetValue(buff, out value) && value.Until > s_now ? value.Strength : 0f;
        }

        /// <summary>Longest buff a message may ask for; anything longer (or not a number) is a bad packet.</summary>
        private const float MaxBuffSeconds = 60f;

        private static void OnBuff(SpecialMessage message)
        {
            if (!(message.A >= 0f && message.A <= MaxBuffSeconds) || float.IsNaN(message.B) || float.IsInfinity(message.B)) return;
            ChefState target = StateById(message.Chef);
            AddBuffLocal(target, message.I, message.A, message.B, StateById((uint)message.D));
        }

        // --- what movement and skills read ------------------------------------------------------

        internal static float RunMultiplier(GameObject chef)
        {
            ChefState state = StateOf(chef);
            if (state == null) return 1f;
            if (HasBuff(state, BuffId.Frozen) || SpecialAim.Aiming(state)) return 0f;
            float value = 1f + BuffStrength(state, BuffId.RunSpeed);
            value *= Product(RunSpeedModifiers, state, "RunSpeed");
            // Upper bound only: a stop (0) still stops.
            return Mathf.Clamp(value, 0f, MaxSpecialSpeed);
        }

        /// <summary>
        /// Chopping and washing speed from buffs (FOCUS), 1 outside a level. Every machine has the
        /// same buffs, so every machine's chop and wash patches agree.
        /// </summary>
        internal static float WorkFactor(GameObject chef)
        {
            if (!s_inLevel || chef == null) return 1f;
            ChefState state = StateOf(chef);
            if (state == null || state.Buffs.Count == 0) return 1f;
            return 1f + Mathf.Max(0f, BuffStrength(state, BuffId.WorkSpeed));
        }

        internal static float DashMultiplier(GameObject chef)
        {
            ChefState state = StateOf(chef);
            if (state == null) return 1f;
            float value = 1f + BuffStrength(state, BuffId.DashSpeed);
            value *= Product(DashSpeedModifiers, state, "DashSpeed");
            value = Mathf.Min(value, MaxSpecialSpeed);
            value *= Product(UncappedDashSpeedModifiers, state, "DashSpeedUncapped");
            return Mathf.Clamp(value, 0.1f, 4f);
        }

        internal static float DashCooldownMultiplier(GameObject chef)
        {
            ChefState state = StateOf(chef);
            if (state == null) return 1f;
            if (HasBuff(state, BuffId.NoDashCooldown)) return 0f;
            return Mathf.Max(0f, Product(DashCooldownModifiers, state, "DashCooldown"));
        }

        internal static bool CanDash(GameObject chef)
        {
            ChefState state = StateOf(chef);
            if (state == null) return true;
            if (HasBuff(state, BuffId.Frozen) || SpecialAim.Aiming(state)) return false;
            for (int i = 0; i < DashAllowed.Count; i++)
            {
                try
                {
                    if (!DashAllowed[i](state)) return false;
                }
                catch (Exception error)
                {
                    Fail("DashAllowed", error);
                }
            }
            return true;
        }

        /// <summary>Extra levels for a skill from buffs and specials (0 outside a level).</summary>
        internal static int LevelBonus(GameObject chef, Skill skill)
        {
            if (!s_inLevel) return 0;
            ChefState state = StateOf(chef);
            if (state == null) return 0;
            int bonus = Mathf.RoundToInt(BuffStrength(state, BuffId.SkillBonus));
            if (skill == Skill.Running || skill == Skill.Dashing)
                bonus += Mathf.RoundToInt(BuffStrength(state, BuffId.MoveBonus));
            for (int i = 0; i < LevelBonusProviders.Count; i++)
            {
                try
                {
                    bonus += LevelBonusProviders[i](state, skill);
                }
                catch (Exception error)
                {
                    Fail("LevelBonus", error);
                }
            }
            // Each special keeps its full strength; only piles of them are cut.
            bool move = skill == Skill.Running || skill == Skill.Dashing;
            return Mathf.Clamp(bonus, MinBonusLevels, move ? MaxMoveBonusLevels : MaxBonusLevels);
        }

        private static float Product(List<Func<ChefState, float>> list, ChefState state, string what)
        {
            float value = 1f;
            for (int i = 0; i < list.Count; i++)
            {
                try
                {
                    value *= list[i](state);
                }
                catch (Exception error)
                {
                    Fail(what, error);
                }
            }
            return value;
        }

        // --- every frame ------------------------------------------------------------------------

        /// <summary>Called every frame by the plugin.</summary>
        internal static void Update()
        {
            if (!s_inLevel) return;
            if (!TimeManager.IsPaused(TimeManager.PauseLayer.Main)) s_now += Time.deltaTime;

            if (Time.unscaledTime >= s_nextRefresh) Refresh();
            if (!s_inLevel) return;

            for (int i = s_chefs.Count - 1; i >= 0; i--)
            {
                ChefState state = s_chefs[i];
                if (state.Chef == null)
                {
                    s_chefs.RemoveAt(i);
                    continue;
                }
                if (state.Local) ReadActivation(state);
            }
            try
            {
                SpecialAim.Draw(s_chefs);
            }
            catch (Exception error)
            {
                Fail("Aim", error);
            }

            if (!TimeManager.IsPaused(TimeManager.PauseLayer.Main)) Raise(Tick, Time.deltaTime, "Tick");
            if (s_hud != null) s_hud.Update(s_chefs);
            if (Frame != null)
            {
                try
                {
                    Frame();
                }
                catch (Exception error)
                {
                    Fail("Frame", error);
                }
            }
            try
            {
                SpecialFx.Update();
            }
            catch (Exception error)
            {
                Fail("Fx", error);
            }
        }

        /// <summary>Finds the chefs (new ones, gone ones) and refreshes their loadouts.</summary>
        private static void Refresh()
        {
            s_nextRefresh = Time.unscaledTime + RefreshSeconds;
            PlayerControls[] all = Object.FindObjectsOfType<PlayerControls>();
            // s_byObject, not s_chefs: Update drops destroyed chefs from s_chefs first, s_byObject waits for NewLevel.
            if (all.Length == 0 && s_byObject.Count > 0)
            {
                // The kitchen is gone: the level was left.
                NewLevel();
                return;
            }
            // Online with someone who lacks this version of Chef Skills: no specials for anybody.
            // Their machine couldn't follow them (no channel, no patches), so they'd only drift apart.
            bool allowed = SkillSync.PlayersWithoutMod().Count == 0;
            var seen = new HashSet<int>();
            foreach (PlayerControls controls in all)
            {
                GameObject chef = controls.gameObject;
                int key = chef.GetInstanceID();
                seen.Add(key);
                ChefState state;
                if (!s_byObject.TryGetValue(key, out state))
                {
                    state = new ChefState { Chef = chef, Controls = controls, Provider = chef.GetComponent<PlayerIDProvider>() };
                    s_byObject[key] = state;
                    s_chefs.Add(state);
                }
                if (state.Id == 0) state.Id = SkillManager.EntityId(chef);
                state.Local = state.Provider != null && state.Provider.IsLocallyControlled();
                int[] loadout = allowed ? Plugin.Skills.SpecialsOf(chef) : null;
                state.Loadout = loadout != null ? (int[])loadout.Clone() : SpecialCatalog.Empty();
                state.CheckSwap();
            }
            // A player on this machine with two chefs plays alone: the game's chef switch is then in
            // use, so the skill and switch buttons keep off it (SpecialInput).
            var perPlayer = new Dictionary<PlayerInputLookup.Player, int>();
            foreach (ChefState state in s_chefs)
            {
                if (!state.Local || state.Provider == null) continue;
                PlayerInputLookup.Player player = state.Provider.GetID();
                int count;
                perPlayer.TryGetValue(player, out count);
                perPlayer[player] = count + 1;
            }
            foreach (KeyValuePair<PlayerInputLookup.Player, int> pair in perPlayer) SpecialInput.SetSolo(pair.Key, pair.Value > 1);
            for (int i = s_chefs.Count - 1; i >= 0; i--)
            {
                if (seen.Contains(s_chefs[i].Chef != null ? s_chefs[i].Chef.GetInstanceID() : 0)) continue;
                if (s_chefs[i].Chef != null) s_byObject.Remove(s_chefs[i].Chef.GetInstanceID());
                s_chefs.RemoveAt(i);
            }
        }

        // --- actives ----------------------------------------------------------------------------

        /// <summary>
        /// After any active is used, how long before either can be used again: SKILL, SWITCH,
        /// SKILL can't fire both in a few frames.
        /// </summary>
        internal const float ActiveLockout = 0.5f;

        /// <summary>
        /// A local player's keys. The skill bar has two fixed active slots: the SKILL KEY fires
        /// whatever sits in SLOT 1 and the SKILL 2 KEY whatever sits in SLOT 2; SWITCH makes the
        /// two actives trade slots (<see cref="ChefState.Swapped"/>). A press uses the active, or,
        /// for one with targets, starts choosing one, held and let go on that same key (see
        /// <see cref="SpecialAim"/>).
        /// </summary>
        private static void ReadActivation(ChefState state)
        {
            bool down = SpecialInput.IsDown(state);
            bool pressed = down && !state.EmoteWasDown;
            state.EmoteWasDown = down;
            bool switchDown = SpecialInput.IsSwitchDown(state);
            bool switched = switchDown && !state.SwitchWasDown;
            state.SwitchWasDown = switchDown;
            bool down2 = SpecialInput.IsSkill2Down(state);
            bool pressed2 = down2 && !state.Skill2WasDown;
            state.Skill2WasDown = down2;
            if (switched && SpecialCatalog.TwoActives(state.Loadout) && CanUseNow(state))
            {
                // Switching is free and instant; while aiming it cancels the aim (nothing was used).
                if (state.Aim != null) SpecialAim.Cancel(state);
                state.Swapped = !state.Swapped;
                SpecialHud.Switched(state);
                // A press in the same frame uses what now sits in that slot.
            }
            if (state.Aim != null)
            {
                SpecialAim.Hold(state, state.Aim.Second ? down2 : down);
                return;
            }
            if (pressed) TryUse(state, 0);
            else if (pressed2) TryUse(state, 1);
        }

        /// <summary>
        /// The key of skill bar slot <paramref name="key"/> (0 = SKILL, 1 = SKILL 2) was pressed: use
        /// the active sitting there, or start choosing its target. An empty slot does nothing.
        /// </summary>
        private static void TryUse(ChefState state, int key)
        {
            int slot = state.SlotOnKey(key);
            Special active = slot >= 0 ? state.ActiveAt(slot) : Special.None;
            if (active == Special.None) return;
            if (!CanUseNow(state)) return;
            state.PressedSlot = slot;
            state.PressedAt = Time.unscaledTime;
            ActiveTimer timing = state.Timing[slot];
            if (s_now < timing.CooldownUntil || s_now < state.PendingUntil || s_now < state.LockoutUntil)
            {
                SpecialHud.Deny(state, s_now < state.PendingUntil || (s_now < state.LockoutUntil && s_now >= timing.CooldownUntil)
                    ? null : Lang.Both("NOT READY", "ĐANG HỒI CHIÊU"), slot);
                return;
            }
            ActiveHandler handler;
            if (s_actives.TryGetValue(active, out handler) && handler.Targets != null && SpecialAim.Begin(state, active, handler.Targets))
            {
                // Held and let go on the key that opened it.
                state.Aim.Second = key == 1;
                return;
            }
            Fire(state, active, null);
        }

        /// <summary>The player's own machine: their chef can use its active now (not knocked out, no menu).</summary>
        internal static bool CanUseNow(ChefState state)
        {
            PlayerControls controls = state.Controls;
            return controls != null && controls.enabled && !controls.IsSuppressed() && !controls.m_bRespawning &&
                   !HasBuff(state, BuffId.Frozen) && !SpecialHud.GameMenuOpen();
        }

        /// <summary>Sets what the handlers read as the active being used.</summary>
        private static void Use(ChefState state, Special special)
        {
            state.Using = special;
            state.UsingSlot = Mathf.Max(0, state.SlotOf(special));
        }

        /// <summary>
        /// The player's own machine: use the chef's <paramref name="active"/>, on
        /// <paramref name="target"/> when one was chosen (null: whatever the special picks itself,
        /// from where the chef stands and faces).
        /// </summary>
        internal static void Fire(ChefState state, Special active, AimTarget target)
        {
            if (active == Special.None || !state.HasActive(active)) return;
            Vector3 forward = state.Forward;
            float reach = 0f;
            if (target != null)
            {
                Vector3 offset = target.Current - state.Position;
                offset.y = 0f;
                Vector3 direction = target.Direction;
                direction.y = 0f;
                if (direction.sqrMagnitude > 1e-4f) forward = direction.normalized;
                else if (offset.sqrMagnitude > 1e-4f) forward = offset.normalized;
                // The chosen spot is sent as a distance along that facing (a target right at the
                // chef, like the pot in its hands, still counts as chosen).
                reach = Mathf.Max(0.05f, offset.magnitude);
            }
            state.RequestPosition = state.Position;
            state.RequestForward = forward;
            state.HasAimPoint = target != null;
            state.AimPoint = state.Position + forward * reach;
            state.AimChef = target != null ? target.Chef : null;
            if (IsServer)
            {
                ServerActivate(state, active);
                return;
            }
            state.PendingUntil = s_now + PendingSeconds;
            SpecialNet.SendToHost(new SpecialMessage
            {
                Topic = SpecialNet.Topic.ActivateRequest, Chef = state.Id, I = (int)active,
                Vector1 = state.Position, Vector2 = forward, G = reach,
                Text = state.AimChef != null && state.AimChef.Id != 0 ? state.AimChef.Id.ToString() : null
            });
            ActiveHandler handler;
            if (s_actives.TryGetValue(active, out handler) && handler.Predict != null)
            {
                try
                {
                    Use(state, active);
                    handler.Predict(state);
                }
                catch (Exception error)
                {
                    Fail(active + ".Predict", error);
                }
            }
        }

        private static void OnActivateRequest(SpecialMessage message)
        {
            ChefState state = StateById(message.Chef);
            if (state == null) return;
            // Only the chef's own machine may use its specials (an unknown owner has no loadout yet: denied below).
            string owner = state.Local ? null : SkillSync.RemoteOwner(state.Id);
            if (state.Local ? message.From != SpecialNet.Self()
                            : owner != null && !owner.StartsWith(message.From.m_SteamID.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":"))
                return;
            var special = (Special)message.I;
            if (!state.HasActive(special))
            {
                // The loadouts disagree (one machine hasn't refreshed yet): say so rather than
                // leaving the player's press hanging.
                SpecialNet.SendToAll(new SpecialMessage { Topic = SpecialNet.Topic.Denied, Chef = state.Id, I = message.I, Text = Lang.Both("NOT SYNCED YET", "CHƯA ĐỒNG BỘ XONG") });
                return;
            }
            state.RequestPosition = message.Vector1;
            state.RequestForward = message.Vector2.sqrMagnitude > 0.01f ? message.Vector2 : state.Forward;
            // A chosen target: G metres along the facing (and Text its chef's ID).
            Vector3 forward = state.RequestForward;
            forward.y = 0f;
            state.HasAimPoint = message.G > 0.01f && forward.sqrMagnitude > 1e-4f;
            state.AimPoint = state.HasAimPoint ? message.Vector1 + forward.normalized * message.G : message.Vector1;
            uint aimed;
            state.AimChef = state.HasAimPoint && !string.IsNullOrEmpty(message.Text) && uint.TryParse(message.Text, out aimed)
                ? StateById(aimed)
                : null;
            // The player has let go of the skill key, whether or not its "done aiming" got here first.
            state.AimingUntil = 0f;
            ServerActivate(state, special);
        }

        /// <summary>
        /// Host: the cooldown <paramref name="special"/> starts when used by a chef with this
        /// loadout: its catalog cooldown, 25% longer when both active slots are filled
        /// (not for a near-instant toggle like Pocket, nor a once-per-level one, nor when the host
        /// turned that off).
        /// </summary>
        internal static float CooldownFor(int[] loadout, Special special)
        {
            SpecialInfo info = SpecialCatalog.Info(special);
            float cooldown = info != null ? info.Cooldown : 10f;
            if (SpecialCatalog.TwoActives(loadout) && cooldown >= 1f && cooldown < 999f && SkillSync.TwoActivesPenalty)
                cooldown *= 1.25f;
            return cooldown;
        }

        /// <summary>Server: use a chef's active if it's ready and has something to work on.</summary>
        internal static void ServerActivate(ChefState state, Special special)
        {
            ActiveHandler handler;
            bool ok = false;
            state.RefuseReason = null;
            ActiveTimer timing = state.TimingOf(special);
            if (timing == null) state.RefuseReason = Lang.Both("NOT AVAILABLE", "KHÔNG DÙNG ĐƯỢC");
            else if (s_now + CooldownSlack < timing.CooldownUntil || s_now + CooldownSlack < state.LockoutUntil)
                state.RefuseReason = Lang.Both("NOT READY", "ĐANG HỒI CHIÊU");
            else if (!s_actives.TryGetValue(special, out handler)) state.RefuseReason = Lang.Both("NOT AVAILABLE", "KHÔNG DÙNG ĐƯỢC");
            else
            {
                try
                {
                    Use(state, special);
                    ok = handler.Execute(state);
                }
                catch (Exception error)
                {
                    Fail(special + ".Execute", error);
                    state.RefuseReason = Lang.Both("ERROR (SEE LOG)", "LỖI (XEM LOG)");
                }
            }
            if (!ok)
            {
                string reason = state.RefuseReason ?? Lang.Both("NOTHING TO USE IT ON", "KHÔNG CÓ MỤC TIÊU");
                Plugin.Log.LogInfo("Kỹ năng " + SpecialCatalog.EnglishNameOf(special) + " không dùng được: " + SpecialNet.EnglishOf(reason));
                SpecialNet.SendToAll(new SpecialMessage { Topic = SpecialNet.Topic.Denied, Chef = state.Id, I = (int)special, Text = reason });
                return;
            }
            float cooldown = CooldownFor(state.Loadout, special);
            float duration = s_actives[special].Duration;
            // Where it was used (where the player saw their chef), so every machine shows it there:
            // the owner's chef may already be somewhere else by then (Blink, Vault...).
            SpecialNet.SendToAll(new SpecialMessage
            {
                Topic = SpecialNet.Topic.Activated, Chef = state.Id, I = (int)special, A = cooldown, B = duration,
                Vector2 = state.RequestPosition, G = 1f
            });
        }

        private static void OnActivated(SpecialMessage message)
        {
            ChefState state = StateById(message.Chef);
            if (state == null) return;
            Special special = (Special)message.I;
            state.PendingUntil = 0f;
            state.LockoutUntil = s_now + ActiveLockout;
            // A player alone: the lockout covers both their chefs (switch chef, fire the other active).
            foreach (ChefState sibling in SiblingsOf(state)) sibling.LockoutUntil = state.LockoutUntil;
            ActiveTimer timing = state.TimingOf(special);
            if (timing != null)
            {
                timing.CooldownUntil = s_now + message.A;
                timing.CooldownTotal = message.A;
                timing.ActiveUntil = s_now + message.B;
            }
            ShareCooldown(state, special, message.A);
            Use(state, special);
            ActiveHandler handler;
            if (s_actives.TryGetValue(special, out handler) && handler.OnActivated != null)
            {
                try
                {
                    handler.OnActivated(state);
                }
                catch (Exception error)
                {
                    Fail(special + ".OnActivated", error);
                }
            }
            if (Activated != null)
            {
                foreach (Action<ChefState, Special> listener in Activated.GetInvocationList())
                {
                    try
                    {
                        listener(state, special);
                    }
                    catch (Exception error)
                    {
                        Fail("Activated", error);
                    }
                }
            }
            if (state.Local)
            {
                SpecialHud.Used(state, special);
                // Switch after use: the one just used leaves SLOT 1, so the SKILL KEY fires the other
                // next (one used from SLOT 2 stays put: swapping would bring it back under SKILL).
                if (SpecialInput.SwitchAfterUse && SpecialCatalog.TwoActives(state.Loadout) && state.KeyOf(state.SlotOf(special)) == 0)
                {
                    state.Swapped = !state.Swapped;
                    SpecialHud.Switched(state);
                }
            }
            // Everyone sees that a special went off, and whose, at the same spot.
            Vector3 at = message.G > 0.5f && Vector3.Distance(message.Vector2, state.Position) < 12f ? message.Vector2 : state.Position;
            SpecialFx.Burst(at, SpecialFx.ColourOf(special), 1.6f, 0.55f);
            SpecialFx.Text(at + Vector3.up * 2.1f, SpecialCatalog.NameOf(special) + "!", SpecialFx.ColourOf(special));
        }

        private static void OnDenied(SpecialMessage message)
        {
            ChefState state = StateById(message.Chef);
            if (state == null) return;
            state.PendingUntil = 0f;
            if (state.Local) SpecialHud.Deny(state, message.Text, state.SlotOf((Special)message.I));
        }

        /// <summary>
        /// Every machine, as an active goes off: the chefs of the same player share each slot's
        /// cooldown (a player alone can't use an active once per chef), and a "one per kitchen"
        /// active puts the same special on cooldown for every chef of the team. Only the slot
        /// holding that special is touched, never the chef's other active.
        /// </summary>
        private static void ShareCooldown(ChefState state, Special special, float cooldown)
        {
            SpecialInfo info = SpecialCatalog.Info(special);
            bool teamWide = info != null && info.TeamWide;
            float until = s_now + cooldown;
            for (int i = 0; i < s_chefs.Count; i++)
            {
                ChefState other = s_chefs[i];
                if (other == state) continue;
                ActiveTimer timing = other.TimingOf(special);
                if (timing == null) continue;
                bool share = SamePlayer(other, state) || (teamWide && other.Team == state.Team);
                if (!share || timing.CooldownUntil >= until) continue;
                timing.CooldownUntil = until;
                timing.CooldownTotal = cooldown;
            }
        }

        /// <summary>
        /// Shortens the cooldown of the slot holding <paramref name="special"/> by
        /// <paramref name="seconds"/> (every machine), and the same slot of its player's other
        /// chef, which shares it.
        /// </summary>
        internal static void ShortenCooldownLocal(ChefState state, Special special, float seconds)
        {
            if (state == null) return;
            ActiveTimer timing = state.TimingOf(special);
            if (timing != null) timing.CooldownUntil = Mathf.Max(s_now, timing.CooldownUntil - seconds);
            foreach (ChefState sibling in SiblingsOf(state))
            {
                ActiveTimer theirs = sibling.TimingOf(special);
                if (theirs != null) theirs.CooldownUntil = Mathf.Max(s_now, theirs.CooldownUntil - seconds);
            }
        }

        // --- safety -----------------------------------------------------------------------------

        private static void Raise(Action action, string what)
        {
            if (action == null) return;
            foreach (Action listener in action.GetInvocationList())
            {
                try
                {
                    listener();
                }
                catch (Exception error)
                {
                    Fail(what, error);
                }
            }
        }

        private static void Raise(Action<float> action, float value, string what)
        {
            if (action == null) return;
            foreach (Action<float> listener in action.GetInvocationList())
            {
                try
                {
                    listener(value);
                }
                catch (Exception error)
                {
                    Fail(what + " " + listener.Method.DeclaringType.Name, error);
                }
            }
        }

        /// <summary>Logs a module error once (per place), so one broken special can't flood the log.</summary>
        internal static void Fail(string where, Exception error)
        {
            if (s_failed.Add(where)) Plugin.Log.LogWarning("Lỗi kỹ năng đặc biệt (" + where + "): " + error);
        }
    }
}
