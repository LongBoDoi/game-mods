using System;
using System.Collections;
using System.Collections.Generic;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// The skill-select step of the level intro. Each local player gets a card listing every
    /// skill: UP/DOWN picks a skill, LEFT lowers it (freeing a point), RIGHT raises it (spending
    /// one, or going over), SELECT picks a special or a key, LOCK IN (X on a pad, Enter on the
    /// keyboard) locks the build in only when it adds up to exactly zero, BACK
    /// unlocks it. So every locked-in build adds up to zero. Online, every other player gets a
    /// card too, showing their build and whether they've locked in (see <see cref="SkillSync"/>). There is no
    /// time limit: the screen closes once every player has locked in, or when a player holds the
    /// game's Skip button for a second, the way a cutscene is skipped (the host's skip ends it for
    /// everyone).
    ///
    /// The screen is not a BepInEx/IMGUI overlay: <see cref="SkillSelectView"/> builds it from the
    /// game's own UI art and fonts (see that class).
    /// </summary>
    internal static partial class SkillSelectScreen
    {
        private const float ArtWaitSeconds = 5f;
        private const float ArtPollSeconds = 0.25f;
        private const float ReadyHoldSeconds = 0.5f;

        // Skipping uses the game's own Skip button, held like skipping a cutscene.
        private const float SkipHoldSeconds = 1f;

        private static SkillSelectView _view;
        private static SkillSync _sync;
        private static List<Slot> _slots;
        private static bool _open;

        // When the screen's loop last ran. If the level is torn down while the screen is up, the
        // loop just stops; the screen then stops counting as open, so it can't keep the pause menu
        // (or the HUD) blocked afterwards.
        private static float _tick = -10f;

        internal static bool IsOpen
        {
            get { return _open && Time.unscaledTime - _tick < 1f; }
        }

        /// <summary>Runs the skill-select screen, then the game's own intro (Ready... Go!).</summary>
        internal static IEnumerator Wrap(IEnumerator original)
        {
            Plugin.Skills.Clear();
            LevelState.Reset();
            SkillSync.NewLevel();
            DashSync.Reset();
            SpecialRuntime.NewLevel();

            // Versus picks that only work against a rival team are offered only when there is one,
            // and what each quirk frees depends on the level: both are read before any build is
            // checked (SkillSync re-checks the other machines' builds from the moment it begins).
            SpecialCatalog.CompetitiveLevel = IsCompetitiveLevel();
            LevelQuirks.Scan();

            if (Plugin.Enabled.Value)
            {
                // Freeze the kitchen while players choose. The game's intro pauses the same layer
                // with its own key, so the two pauses don't interfere.
                TimeManager time = GameUtils.RequestManager<TimeManager>();
                object pauseKey = new object();
                if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, true, pauseKey);

                IEnumerator screen = Run();
                while (true)
                {
                    bool more;
                    _tick = Time.unscaledTime;
                    try
                    {
                        more = screen.MoveNext();
                    }
                    catch (Exception error)
                    {
                        Plugin.Log.LogError("Màn chọn kỹ năng bị lỗi, bắt đầu màn với kỹ năng mặc định: " + error);
                        Plugin.Skills.Clear();
                        Close();
                        more = false;
                    }
                    if (!more) break;
                    yield return screen.Current;
                }

                // Loadouts are set: the specials start working with the level.
                try
                {
                    SpecialRuntime.StartLevel();
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không bật được kỹ năng đặc biệt cho màn này: " + error);
                }

                // Let the game's intro take its own pause before releasing ours, so the kitchen
                // never runs for a frame in between.
                bool hasMore;
                try
                {
                    hasMore = original.MoveNext();
                }
                finally
                {
                    if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, false, pauseKey);
                }
                if (!hasMore) yield break;
                yield return original.Current;
            }

            while (original.MoveNext())
                yield return original.Current;
        }

        private sealed class Slot
        {
            public PlayerInputLookup.Player Player;
            // Which player on this PC this is (0 = first, in player order): picks their DISPLAY setting.
            public int Rank;
            public string Title;
            public ChefColourData Colour;
            public int ColourIndex;
            public uint[] Chefs;
            public int[] Levels;
            public int[] Specials;
            public int Selected;
            public bool Ready;
            // Chef Bots: a bot plays for this player until they press any key. Locked in with their last build.
            public bool Away;
            public float DeniedAt = -10f;
            public string DeniedReason;
            public ILogicalButton Up;
            public ILogicalButton Down;
            public ILogicalButton Left;
            public ILogicalButton Right;
            public ILogicalButton Select;
            public ILogicalButton Cancel;
            public ILogicalButton Skip;
            public ILogicalButton Hide;
            // Locks the build in (X on a pad, Enter on the keyboard): separate from SELECT, which
            // only picks, so locking in never opens a picker or starts setting a key by accident.
            public ILogicalButton LockIn;
            public bool SkipArmed;
            public float SkipHeld;
            // Waiting for this player to press a new skill key (the KEY row), and what came of the last try.
            public SpecialInput.Capture Capture;
            // The special picker, while it is open for this player.
            public SkillPicker Picker;
            // The SETTINGS panel (keys and skill bar) is open over this player's card, on this row.
            public bool SettingsOpen;
            public int Setting;
            // Moving the skill bar's preview (the panel's BAR POSITION row): where it is now.
            public bool Placing;
            public Vector2 PlaceSpot;
            public string Notice;
            public float NoticeAt = -10f;
            // The SAVED SETS panel (SkillSets.cs): the highlighted row (0 = + NEW SET, then each
            // set), what SELECT does to a set, the name being typed (null when not naming) and the set
            // being renamed (null: naming a new one).
            public bool SetsOpen;
            public int SetFocus;
            public int SetAction;
            public bool DeleteArmed;
            public string Naming;
            public SkillSets.Set Renaming;
            // When this player started naming: the keyboard types for whoever started last.
            public float NamingAt;
            // When a held UP / DOWN next steps the letter being named.
            public float RepeatAt;

            public int FreePoints
            {
                get { return SkillStats.FreePoints(Levels, Specials); }
            }
        }

        /// <summary>
        /// How far (0..1) the longest current hold of the Skip button is. A hold only counts once
        /// the button has been seen released, so one held through the loading screen doesn't skip.
        /// </summary>
        private static float SkipProgress(List<Slot> slots)
        {
            float progress = 0f;
            foreach (Slot slot in slots)
            {
                // Keyboard: the Skip key may not exist, so holding Esc (the keyboard's Back) skips too;
                // a tap of it still only undoes a lock-in, as B does on a pad.
                // Not while choosing in the picker or setting a key: their BACK (Esc) and buttons are
                // theirs, and the press that closes them must be let go before it can skip.
                if (slot.Picker != null || slot.Capture != null || slot.Naming != null ||
                    (SpecialInput.IsKeyboard(slot.Player) && SomeoneNaming()))
                {
                    slot.SkipArmed = false;
                    slot.SkipHeld = 0f;
                    continue;
                }
                bool down = slot.Skip.IsDown() || (SpecialInput.IsKeyboard(slot.Player) && Input.GetKey(KeyCode.Escape));
                if (!down)
                {
                    slot.SkipArmed = true;
                    slot.SkipHeld = 0f;
                    continue;
                }
                if (!slot.SkipArmed) continue;
                slot.SkipHeld += Time.unscaledDeltaTime;
                progress = Mathf.Max(progress, slot.SkipHeld / SkipHoldSeconds);
            }
            return progress;
        }

        private static IEnumerator Run()
        {
            // Online, everyone must have Chef Skills, or the level is played the normal way on
            // every machine: no screen, no skills.
            List<string> missing = SkillSync.PlayersWithoutMod();
            if (missing.Count > 0)
            {
                Plugin.Log.LogInfo("Không phải ai trong phòng cũng cài Chef Skills (thiếu: " +
                    string.Join(", ", missing.ToArray()) + "); màn này chơi bình thường, không dùng kỹ năng.");
                SkillSync.IgnoreLevel();
                yield break;
            }

            Dictionary<PlayerInputLookup.Player, List<uint>> chefs = FindLocalPlayers();
            if (chefs.Count == 0)
            {
                Plugin.Log.LogWarning("Không tìm thấy người chơi nào trên máy này; bỏ qua màn chọn kỹ năng.");
                yield break;
            }
            var players = new List<PlayerInputLookup.Player>(chefs.Keys);
            players.Sort();
            // From here on the kitchen behind can't be used (no pause menu, no emote wheel), also
            // while the screen's art is still loading.
            _open = true;

            // The dialog art comes from the in-game menu scene, which the kitchen loads
            // additively; give it a moment. The view still works (plainer) without it.
            GameArt art = GameArt.Load();
            float waited = 0f;
            float sinceLoad = 0f;
            while (!art.HasDialogArt && waited < ArtWaitSeconds)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                sinceLoad += Time.unscaledDeltaTime;
                if (sinceLoad >= ArtPollSeconds)
                {
                    art = GameArt.Load();
                    sinceLoad = 0f;
                }
            }
            if (!art.HasDialogArt)
                Plugin.Log.LogWarning("Chưa tải được hình giao diện của game; dùng màn chọn kỹ năng đơn giản.");

            // Online, the other machines' players get cards too, and nobody starts until everyone
            // is locked in (see SkillSync). Offline this is null and only local players take part.
            _sync = SkillSync.Begin();
            _view = SkillSelectView.Build(art, players[0],
                _sync != null && _sync.IsHost ? Lang.T("HOLD: SKIP FOR ALL", "GIỮ: BỎ QUA CHO CẢ PHÒNG") : Lang.T("HOLD: SKIP", "GIỮ: BỎ QUA"));
            _open = true;

            var slots = new List<Slot>();
            foreach (PlayerInputLookup.Player player in players)
            {
                ChefColourData colour = GameArt.ColourOf(player);
                var slot = new Slot
                {
                    Player = player,
                    Title = PlayerNames.Local(chefs[player], players.IndexOf(player)),
                    Colour = colour,
                    ColourIndex = GameArt.ColourIndex(colour),
                    Chefs = chefs[player].ToArray(),
                    Levels = PickedLevels(player, chefs[player].Count),
                    Specials = Plugin.Skills.LastPickedSpecials(player),
                    Up = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIUp, player),
                    Down = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIDown, player),
                    Left = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UILeft, player),
                    Right = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIRight, player),
                    Select = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISelectNotStart, player),
                    Cancel = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UICancel, player),
                    Skip = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UISkip, player),
                    Hide = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIChangeMode, player),
                    // Each player's own: X on a whole controller, Enter on the keyboard, and a free
                    // button on half of a shared controller, never the same as their SELECT.
                    LockIn = SpecialInput.LockInButton(player),
                    Rank = slots.Count,
                };
                Plugin.Log.LogInfo("Người chơi " + ((int)player + 1) + ": " + SpecialInput.Describe(player));
                slot.Hide.ClaimPressEvent();
                // Ignore presses left over from the loading screen.
                slot.Up.ClaimPressEvent();
                slot.Down.ClaimPressEvent();
                slot.Left.ClaimPressEvent();
                slot.Right.ClaimPressEvent();
                slot.Select.ClaimPressEvent();
                slot.Cancel.ClaimPressEvent();
                slot.LockIn.ClaimPressEvent();
                slot.Away = slot.Ready = Away(player);
                slots.Add(slot);
            }
            _slots = slots;

            Plugin.Log.LogInfo(string.Format("Mở màn chọn kỹ năng cho {0} người chơi trên máy này{1}.",
                slots.Count, _sync != null ? " (chơi trực tuyến: chờ mọi người trong phòng)" : ""));

            // The other machines' cards as last read (for "one per kitchen" specials).
            List<SkillSync.RemoteCard> lastRemote = null;

            // No time limit: the screen stays until every player has locked in (or someone holds Skip).
            while (true)
            {
                float skipProgress = SkipProgress(slots);
                _view.ShowSkipProgress(skipProgress);
                if (skipProgress >= 1f)
                {
                    foreach (Slot slot in slots) NoChanges(slot);
                    if (_sync != null) _sync.Finish(Entries(slots, true), true);
                    Plugin.Log.LogInfo(_sync != null && _sync.IsHost
                        ? "Chủ phòng đã bỏ qua màn chọn kỹ năng cho cả phòng."
                        : "Đã bỏ qua màn chọn kỹ năng.");
                    // Skipping only clears this level's skills, not the build offered next time.
                    Close();
                    yield break;
                }
                if (!_view.IsAlive) break;

                // Once the host's level has started, a locked build here can't be unlocked again.
                bool canUnlock = _sync == null || !_sync.HostStarted;
                foreach (Slot slot in slots)
                {
                    if (!slot.Away || Away(slot.Player)) continue;
                    slot.Away = false;
                    slot.Ready = !canUnlock;
                    ClaimAll(slot);   // the press that brought them back does nothing else
                }
                if (HandleHide(slots))
                {
                    // Hidden to look at the kitchen: nothing on the cards changes meanwhile.
                    foreach (Slot slot in slots) ClaimAll(slot);
                }
                else
                {
                    HandleMouse(slots);
                    foreach (Slot slot in slots) HandleInput(slot, canUnlock, TakenByOthers(slot, slots, lastRemote));
                }

                bool everyoneReady = true;
                foreach (Slot slot in slots) everyoneReady &= slot.Ready;

                List<SkillSync.RemoteCard> remote = null;
                if (_sync != null)
                {
                    bool othersReady;
                    _sync.Publish(Entries(slots, false));
                    remote = _sync.Poll(out othersReady);
                    lastRemote = remote;
                    everyoneReady &= othersReady;
                    // The host's quirk points for this level can arrive after a build here was
                    // picked or locked in (Poll joins the round): a quirk the host's level turns off
                    // is taken out, and a locked build that no longer adds up is unlocked and
                    // trimmed, so nobody plays a build the other machines would reset to 0.
                    foreach (Slot slot in slots)
                    {
                        int quirk = slot.Specials != null && slot.Specials.Length > (int)SpecialSlot.Quirk ? slot.Specials[(int)SpecialSlot.Quirk] : 0;
                        bool dropped = quirk != 0 && LevelQuirks.Off((Special)quirk);
                        if (dropped) slot.Specials[(int)SpecialSlot.Quirk] = 0;
                        if (!dropped && (!slot.Ready || slot.FreePoints == 0)) continue;
                        slot.Levels = SkillStats.Sanitise(slot.Levels, slot.Specials);
                        if (slot.Away) continue;   // nobody there to lock it in again; a point left over does no harm
                        slot.Ready = false;
                        everyoneReady = false;
                    }
                    if (_sync.MissingMod)
                    {
                        // Someone without the mod is in the game after all: nobody gets skills.
                        foreach (Slot slot in slots) NoChanges(slot);
                        _sync.Finish(Entries(slots, true), true);
                        Plugin.Log.LogInfo("Có người chơi không cài Chef Skills; màn này chơi bình thường, không dùng kỹ năng.");
                        Close();
                        yield break;
                    }
                    if (_sync.HostSkipped)
                    {
                        foreach (Slot slot in slots) NoChanges(slot);
                        _sync.Finish(Entries(slots, true), false);
                        Plugin.Log.LogInfo("Chủ phòng đã bỏ qua màn chọn kỹ năng; mọi người dùng kỹ năng mặc định.");
                        Close();
                        yield break;
                    }
                }

                _view.Render(Cards(slots, remote), everyoneReady, _sync != null && _sync.WaitingForHost);
                RenderPickers(slots, remote);
                RenderPreviews(slots);

                if (everyoneReady)
                {
                    if (_sync != null) _sync.Finish(Entries(slots, false), false);
                    // Keep animating briefly so everyone sees the last READY! land.
                    float hold = 0f;
                    while (hold < ReadyHoldSeconds && _view.IsAlive)
                    {
                        yield return null;
                        hold += Time.unscaledDeltaTime;
                        _view.Render(Cards(slots, remote), true, false);
                    }
                    break;
                }
                yield return null;
            }

            foreach (Slot slot in slots)
            {
                Plugin.Skills.Set(slot.Player, slot.Levels, slot.Specials);
                Plugin.Log.LogInfo(string.Format("Người chơi {0}: {1}; {2}", (int)slot.Player + 1,
                    SkillStats.Summary(slot.Levels), SpecialCatalog.Summary(SpecialCatalog.Enforce(slot.Specials))));
            }
            Close();
        }

        /// <summary>This machine's builds as sent to the other machines.</summary>
        private static List<SkillSync.Entry> Entries(List<Slot> slots, bool allReady)
        {
            var entries = new List<SkillSync.Entry>();
            foreach (Slot slot in slots)
                entries.Add(new SkillSync.Entry
                {
                    Slot = (int)slot.Player, Ready = allReady || slot.Ready, Colour = slot.ColourIndex,
                    Levels = (int[])slot.Levels.Clone(), Chefs = slot.Chefs, Specials = (int[])slot.Specials.Clone()
                });
            return entries;
        }

        private static bool s_awayLooked;
        private static System.Reflection.MethodInfo s_away;

        /// <summary>A Chef Bots bot plays for this player (found by name; false without it).</summary>
        private static bool Away(PlayerInputLookup.Player player)
        {
            if (!s_awayLooked)
            {
                s_awayLooked = true;
                System.Type takeover = HarmonyLib.AccessTools.TypeByName("ChefBots.Takeover");
                s_away = takeover != null ? HarmonyLib.AccessTools.Method(takeover, "IsAway") : null;
            }
            return s_away != null && (bool)s_away.Invoke(null, new object[] { player });
        }

        /// <summary>No skill changes and no specials (skipped, or someone lacks the mod).</summary>
        private static void NoChanges(Slot slot)
        {
            slot.Levels = SkillStats.Empty();
            slot.Specials = SpecialCatalog.Empty();
        }

        /// <summary>
        /// "One per kitchen" specials already locked in by another player (here or on another
        /// machine): this slot can't lock in with them.
        /// </summary>
        private static HashSet<Special> TakenByOthers(Slot self, List<Slot> slots, List<SkillSync.RemoteCard> remote)
        {
            var taken = new HashSet<Special>();
            // In versus, "one per kitchen" means one per team: the other team's picks don't count.
            TeamID? team = TeamOf(self.Chefs);
            foreach (Slot slot in slots)
                if (slot != self && slot.Ready && SameTeam(team, TeamOf(slot.Chefs))) AddTeamWide(taken, slot.Specials);
            if (remote != null)
                foreach (SkillSync.RemoteCard card in remote)
                    if (card.State == SkillSync.CardState.Ready && SameTeam(team, TeamOf(card.Chefs)))
                        AddTeamWide(taken, card.Specials);
            return taken;
        }

        private static void AddTeamWide(HashSet<Special> taken, int[] specials)
        {
            if (specials == null) return;
            foreach (int pick in specials)
            {
                SpecialInfo info = SpecialCatalog.Info((Special)pick);
                if (info != null && info.TeamWide) taken.Add(info.Id);
                // Picks that can't share a kitchen with this one (Second Chance and Combo Keeper).
                foreach (Special other in SpecialCatalog.KitchenExclusiveWith((Special)pick)) taken.Add(other);
            }
        }

        /// <summary>
        /// The team a player's chefs play for, on a competitive level (null in co-op, or when it
        /// can't be told yet: then every pick counts, as before).
        /// </summary>
        private static TeamID? TeamOf(uint[] chefs)
        {
            if (!SpecialCatalog.CompetitiveLevel || chefs == null) return null;
            foreach (uint chef in chefs)
            {
                try
                {
                    if (chef == 0) continue;
                    GameObject go = EntitySerialisationRegistry.GetEntry(chef) != null ? EntitySerialisationRegistry.GetEntry(chef).m_GameObject : null;
                    PlayerIDProvider provider = go != null ? go.GetComponent<PlayerIDProvider>() : null;
                    if (provider != null) return provider.GetTeam();
                }
                catch (Exception error)
                {
                    Plugin.Log.LogDebug("Không đọc được đội của đầu bếp: " + error.Message);
                }
            }
            return null;
        }

        private static bool SameTeam(TeamID? a, TeamID? b)
        {
            return a == null || b == null || a.Value == b.Value;
        }

        /// <summary>
        /// Where the Slot Picker mod leaves the spots players chose for this level: chef entity ID →
        /// spot number (1..4). Empty without it (or before its screen has closed).
        /// </summary>
        private const string SlotsKey = "com.manhl.overcooked2.slots";

        /// <summary>
        /// This machine's cards first, then everyone else's in the session's order; or, when Slot
        /// Picker has said where everyone stands, every card in spot order.
        /// </summary>
        /// <summary>A player's first chef in the kitchen (the one their card pictures), or null.</summary>
        private static GameObject FirstChef(uint[] chefs)
        {
            if (chefs == null || chefs.Length == 0) return null;
            EntitySerialisationEntry entry = EntitySerialisationRegistry.GetEntry(chefs[0]);
            return entry != null ? entry.m_GameObject : null;
        }

        private static List<SkillSelectView.CardInfo> Cards(List<Slot> slots, List<SkillSync.RemoteCard> remote)
        {
            var cards = new List<SkillSelectView.CardInfo>();
            var chefs = new List<uint[]>();
            foreach (Slot slot in slots) chefs.Add(slot.Chefs);
            if (remote != null)
                foreach (SkillSync.RemoteCard card in remote) chefs.Add(card.Chefs);
            foreach (Slot slot in slots)
                cards.Add(new SkillSelectView.CardInfo
                {
                    Key = "L" + (int)slot.Player, Title = slot.Title, IsLocal = true, Player = slot.Player,
                    Colour = slot.Colour, Chef = FirstChef(slot.Chefs), Levels = slot.Levels, Selected = slot.Selected,
                    FreePoints = slot.FreePoints, DeniedAt = slot.DeniedAt, DeniedReason = slot.DeniedReason,
                    State = slot.Ready ? SkillSync.CardState.Ready : SkillSync.CardState.Choosing,
                    Specials = slot.Specials, KeyName = SpecialInput.NameFor(slot.Player),
                    SwitchKeyName = SpecialInput.SwitchNameFor(slot.Player) ?? Lang.T("NONE", "KHÔNG CÓ"),
                    CapturingSwitch = slot.Capture != null && slot.Capture.Target == CaptureTarget.Switch,
                    Skill2KeyName = SpecialInput.Skill2NameFor(slot.Player) ?? Lang.T("NONE", "KHÔNG CÓ"),
                    CapturingSkill2 = slot.Capture != null && slot.Capture.Second,
                    DetailsKeyName = SpecialInput.DetailsNameFor(slot.Player) ?? Lang.T("NONE", "KHÔNG CÓ"),
                    BarMode = SkillBarSettings.Name(SkillBarSettings.Get(slot.Rank)), Keyboard = SpecialInput.IsKeyboard(slot.Player),
                    BarSize = SkillBarSettings.SizePercent(slot.Rank) + "%", BarSizePercent = SkillBarSettings.SizePercent(slot.Rank), BarSpot = SkillBarSettings.PositionName(slot.Rank), Placing = slot.Placing,
                    Capturing = slot.Capture != null, CapturingDetails = slot.Capture != null && slot.Capture.Details, Notice = slot.Notice, NoticeAt = slot.NoticeAt,
                    SettingsOpen = slot.SettingsOpen, Setting = slot.Setting
                });
            for (int i = 0; i < cards.Count; i++)
            {
                SkillSelectView.CardInfo info = cards[i];
                FillSets(ref info, slots[i]);
                cards[i] = info;
            }
            if (remote != null)
                foreach (SkillSync.RemoteCard card in remote)
                    cards.Add(new SkillSelectView.CardInfo
                    {
                        Key = "R" + card.Key, Title = card.Name, IsLocal = false,
                        Colour = GameArt.ColourAt(card.Colour), Chef = FirstChef(card.Chefs), Levels = card.Levels, Selected = -1,
                        FreePoints = SkillStats.FreePoints(card.Levels, card.Specials), DeniedAt = -10f,
                        State = card.State, Specials = card.Specials
                    });
            SortBySpot(cards, chefs);
            return cards;
        }

        /// <summary>
        /// Orders the cards by the lowest spot among each card's chefs, when Slot Picker has published
        /// the spots. A card whose chefs aren't known yet keeps its place after the others.
        /// </summary>
        private static void SortBySpot(List<SkillSelectView.CardInfo> cards, List<uint[]> chefs)
        {
            Dictionary<uint, int> spots;
            try
            {
                spots = AppDomain.CurrentDomain.GetData(SlotsKey) as Dictionary<uint, int>;
            }
            catch (Exception)
            {
                return;
            }
            if (spots == null || spots.Count == 0 || chefs.Count != cards.Count) return;
            var lowest = new int[cards.Count];
            var order = new List<int>();
            for (int i = 0; i < cards.Count; i++)
            {
                lowest[i] = int.MaxValue;
                if (chefs[i] != null)
                    foreach (uint chef in chefs[i])
                    {
                        int spot;
                        if (spots.TryGetValue(chef, out spot) && spot < lowest[i]) lowest[i] = spot;
                    }
                order.Add(i);
            }
            order.Sort(delegate(int a, int b) { return lowest[a] != lowest[b] ? lowest[a].CompareTo(lowest[b]) : a.CompareTo(b); });
            List<SkillSelectView.CardInfo> sorted = order.ConvertAll(delegate(int i) { return cards[i]; });
            cards.Clear();
            cards.AddRange(sorted);
        }

        /// <summary>
        /// HIDE (the game's change-mode button: Y on a pad, Ctrl on the keyboard; or Tab) hides the
        /// screen so the players can look at the kitchen, and shows it again; SELECT, LOCK IN or BACK also
        /// bring it back. True while it is hidden.
        /// </summary>
        private static bool HandleHide(List<Slot> slots)
        {
            bool capturing = false;
            foreach (Slot slot in slots) capturing |= slot.Capture != null || slot.Picker != null || slot.Placing || slot.SettingsOpen || slot.SetsOpen;
            if (capturing) return false;
            bool toggle = false;
            foreach (Slot slot in slots)
                if (slot.Hide.JustPressed())
                {
                    slot.Hide.ClaimPressEvent();
                    toggle = true;
                }
            if (Input.GetKeyDown(KeyCode.Tab)) toggle = true;
            if (_view.Hidden)
                foreach (Slot slot in slots)
                    // JustPressed claims the press it reports, so neither press does anything else.
                    if (slot.Select.JustPressed() || slot.Cancel.JustPressed() || slot.LockIn.JustPressed())
                    {
                        _view.SetHidden(false);
                        PlaySound(GameOneShotAudioTag.UIHighlight);
                        return false;
                    }
            if (toggle)
            {
                _view.SetHidden(!_view.Hidden);
                PlaySound(GameOneShotAudioTag.UIHighlight);
            }
            return _view.Hidden;
        }

        /// <summary>Throws away this player's pending presses (they meant nothing just now).</summary>
        private static void ClaimAll(Slot slot)
        {
            Discard(slot.Up);
            Discard(slot.Down);
            Discard(slot.Left);
            Discard(slot.Right);
            Discard(slot.Select);
            Discard(slot.Cancel);
            Discard(slot.Hide);
            Discard(slot.LockIn);
        }

        /// <summary>
        /// Throws away a pending press by reading it. A bare ClaimPressEvent stays in force until the
        /// game next sees the button up, so claiming every frame without reading the button would
        /// swallow the next real press (that is what made the hidden screen impossible to bring back).
        /// </summary>
        private static void Discard(ILogicalButton button)
        {
            if (button != null) button.JustPressed();
        }

        private static void HandleInput(Slot slot, bool canUnlock, HashSet<Special> taken)
        {
            if (slot.Away) return;
            if (slot.Naming == null && SpecialInput.IsKeyboard(slot.Player) && SomeoneNaming())
            {
                // Another player is typing a set's name on the keyboard: its keys are letters now.
                ClaimAll(slot);
                return;
            }
            if (slot.Capture != null)
            {
                // Setting a new skill or details key: every press goes to that until it's done.
                string result;
                bool done = slot.Capture.Poll(out result);
                ClaimAll(slot);
                if (!done) return;
                bool saved = slot.Capture.Saved;
                slot.Capture = null;
                slot.Notice = result;
                slot.NoticeAt = Time.unscaledTime;
                PlaySound(saved ? GameOneShotAudioTag.UISelect : GameOneShotAudioTag.UIBack);
                return;
            }
            if (slot.Picker != null)
            {
                // The special picker is open: every press goes to it (its tab keys, Q / E or LB / RB,
                // it reads itself; nothing else here uses them). It stays open after a pick, so the
                // group's other picks (and the other groups) can be made too, until the player
                // closes it. A pick changes slot.Specials in place.
                Special picked = Special.None;
                SkillPicker.Outcome outcome;
                try
                {
                    outcome = slot.Picker.HandleInput(slot.Up, slot.Down, slot.Left, slot.Right,
                        slot.Select, slot.Cancel, slot.Specials, taken, out picked);
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Bảng chọn kỹ năng bị lỗi: " + error);
                    outcome = SkillPicker.Outcome.Closed;
                }
                ClaimAll(slot);
                switch (outcome)
                {
                    case SkillPicker.Outcome.Moved:
                        PlaySound(GameOneShotAudioTag.UIHighlight);
                        break;
                    case SkillPicker.Outcome.Refused:
                    case SkillPicker.Outcome.Returned:
                        PlaySound(GameOneShotAudioTag.UIBack);
                        break;
                    case SkillPicker.Outcome.Picked:
                        KeepAboveFloors(slot);
                        PlaySound(picked == Special.None ? GameOneShotAudioTag.UIBack : GameOneShotAudioTag.UISelect);
                        break;
                    case SkillPicker.Outcome.Closed:
                        ClosePicker(slot);
                        PlaySound(GameOneShotAudioTag.UIBack);
                        break;
                }
                return;
            }
            if (slot.Placing)
            {
                HandlePlacing(slot);
                return;
            }
            if (slot.SettingsOpen)
            {
                HandleSettings(slot);
                return;
            }
            if (slot.SetsOpen)
            {
                HandleSets(slot);
                return;
            }
            if (!slot.Ready && slot.Selected == SkillSelectView.EditRow && slot.Select.JustPressed())
            {
                slot.Select.ClaimPressEvent();
                OpenPicker(slot, SpecialSlot.Active, false);
                return;
            }
            if (!slot.Ready && slot.Selected == SkillSelectView.SettingsRow && slot.Select.JustPressed())
            {
                slot.Select.ClaimPressEvent();
                OpenSettings(slot);
                return;
            }
            if (!slot.Ready && slot.Selected == SkillSelectView.SetsRow && slot.Select.JustPressed())
            {
                slot.Select.ClaimPressEvent();
                OpenSets(slot);
                return;
            }
            // SELECT on a skill row does nothing: locking in has its own button.
            Discard(slot.Select);
            if (slot.LockIn.JustPressed())
            {
                if (!slot.Ready)
                {
                    // The host's floors may have arrived since (online): they apply first.
                    KeepAboveFloors(slot);
                    // A build can only be locked in when it adds up to exactly zero: no point left
                    // to spend and none overspent. And a "one per kitchen" special can't be
                    // locked in once another player has it.
                    Special clash = Special.None;
                    foreach (int pick in slot.Specials)
                        if (taken.Contains((Special)pick)) clash = (Special)pick;
                    if (clash != Special.None)
                        Deny(slot, Lang.F("{0} IS TAKEN: ONE PER KITCHEN", "{0} ĐÃ CÓ NGƯỜI CHỌN: MỖI BẾP MỘT NGƯỜI", SpecialCatalog.NameOf(clash)));
                    else if (SpecialCatalog.TwoActives(SpecialCatalog.Enforce(slot.Specials)) &&
                             SpecialInput.SwitchNameFor(slot.Player) == null && SpecialInput.Skill2NameFor(slot.Player) == null)
                        // Without a SKILL 2 or switch key the skill in slot 2 could never be used.
                        Deny(slot, Lang.T("TWO ACTIVES NEED A SKILL 2 OR SWITCH KEY: SET ONE IN SETTINGS",
                            "CÓ HAI CHỦ ĐỘNG THÌ CẦN PHÍM KỸ NĂNG 2 HOẶC PHÍM ĐỔI: CHỈNH TRONG CÀI ĐẶT"));
                    else if (slot.FreePoints == 0)
                    {
                        PlaySound(GameOneShotAudioTag.UISelect);
                        slot.Ready = true;
                    }
                    else Deny(slot);
                }
            }
            if (slot.Cancel.JustPressed())
            {
                slot.Cancel.ClaimPressEvent();
                if (slot.Ready && canUnlock)
                {
                    PlaySound(GameOneShotAudioTag.UIBack);
                    slot.Ready = false;
                }
            }
            if (slot.Ready) return;

            // SETTINGS and SAVED SETS share the last line: UP / DOWN move by line (landing on
            // SETTINGS), LEFT / RIGHT between the two.
            int lines = SkillSelectView.RowCount - 1;
            if (slot.Selected >= SkillSelectView.RowCount) slot.Selected = SkillSelectView.RowCount - 1;
            int line = slot.Selected == SkillSelectView.SetsRow ? SkillSelectView.SettingsRow : slot.Selected;
            int move = 0;
            if (slot.Up.JustPressed()) { slot.Up.ClaimPressEvent(); move = -1; }
            if (slot.Down.JustPressed()) { slot.Down.ClaimPressEvent(); move = 1; }
            if (move != 0)
            {
                slot.Selected = (line + move + lines) % lines;
                PlaySound(GameOneShotAudioTag.UIHighlight);
            }

            if (slot.Selected >= SkillStats.Count)
            {
                // EDIT SKILLS, SETTINGS and SAVED SETS: SELECT opens them.
                bool side = slot.Left.JustPressed() | slot.Right.JustPressed();
                if (side && slot.Selected != SkillSelectView.EditRow)
                {
                    slot.Selected = slot.Selected == SkillSelectView.SetsRow ? SkillSelectView.SettingsRow : SkillSelectView.SetsRow;
                    PlaySound(GameOneShotAudioTag.UIHighlight);
                }
                return;
            }

            int max = SkillStats.MaxLevel;
            int index = slot.Selected;
            if (slot.Left.JustPressed())
            {
                slot.Left.ClaimPressEvent();
                int floor = SkillStats.MinLevel((Skill)index, slot.Specials);
                if (slot.Levels[index] > floor)
                {
                    slot.Levels[index]--;
                    PlaySound(GameOneShotAudioTag.UIHighlight);
                }
                else Deny(slot, FloorReason((Skill)index, slot.Specials, floor, max));
            }
            if (slot.Right.JustPressed())
            {
                slot.Right.ClaimPressEvent();
                // Raising costs a point. It's allowed with none free (the build goes over), but
                // then it can't be locked in until something else is lowered to pay for it.
                if (slot.Levels[index] < max)
                {
                    slot.Levels[index]++;
                    PlaySound(GameOneShotAudioTag.UIHighlight);
                }
                else Deny(slot);
            }
        }

        /// <summary>Does the kitchen being loaded have rival teams (a versus level)?</summary>
        private static bool IsCompetitiveLevel()
        {
            try
            {
                return Object.FindObjectOfType<ServerCompetitiveFlowController>() != null ||
                       Object.FindObjectOfType<ClientCompetitiveFlowController>() != null;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không biết màn này có phải màn đối kháng không: " + error.Message);
                return false;
            }
        }

        /// <summary>Why a skill can't go lower (null at the usual bottom, -MaxLevel).</summary>
        private static string FloorReason(Skill skill, int[] specials, int floor, int max)
        {
            if (floor <= -max) return null;
            string name = SkillStats.Names[(int)skill];
            Special quirk = SpecialCatalog.SkillLock(specials, skill);
            if (quirk != Special.None)
                return Lang.F("{0}: {1} STAYS AT 0 OR ABOVE", "{0}: {1} KHÔNG HẠ DƯỚI 0 ĐƯỢC", SpecialCatalog.NameOf(quirk), name);
            return Lang.F("{0} CAN'T GO BELOW {1}", "{0} KHÔNG HẠ DƯỚI {1} ĐƯỢC", name, floor);
        }

        /// <summary>
        /// Keeps every level at or above its floor: picking a quirk that takes a skill away (Heavy
        /// Boots and DASHING...) brings that skill back up to 0.
        /// </summary>
        private static void KeepAboveFloors(Slot slot)
        {
            for (int i = 0; i < SkillStats.Count && i < slot.Levels.Length; i++)
            {
                int floor = SkillStats.MinLevel((Skill)i, slot.Specials);
                if (slot.Levels[i] < floor) slot.Levels[i] = floor;
            }
        }

        /// <summary>
        /// Makes this player's skill bar bigger or smaller (saved for next time). Past either end it
        /// does nothing: no refusal, since that flashes the points line, which is about the build.
        /// </summary>
        private static void StepSize(Slot slot, int step)
        {
            if (SkillBarSettings.StepSize(slot.Rank, step)) PlaySound(GameOneShotAudioTag.UIHighlight);
        }

        // How fast the preview moves while a direction is held, in screen widths/heights per second.
        private const float PlaceSpeed = 0.4f;

        /// <summary>BAR POSITION: shows the bar's preview where it sits now, for the player to move.</summary>
        private static void StartPlacing(Slot slot)
        {
            if (SkillBarSettings.Get(slot.Rank) != SkillBarMode.OnScreen)
            {
                // Said under the rows, not as a refusal: that would flash the points line too.
                slot.Notice = Lang.T("ONLY FOR A BAR ON SCREEN", "CHỈ DÙNG KHI THANH Ở TRÊN MÀN HÌNH");
                slot.NoticeAt = Time.unscaledTime;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            Vector2 spot;
            if (!SkillBarSettings.Position(slot.Rank, out spot)) spot = AutoSpot(slot);
            slot.PlaceSpot = spot;
            slot.Placing = true;
            PlaySound(GameOneShotAudioTag.UISelect);
        }

        /// <summary>
        /// About where the bar sits when automatic: its lane along the bottom among this machine's
        /// players (see SpecialHud.LayOut), as screen fractions; alone in the middle of its player's
        /// ChefCam view, when there are views.
        /// </summary>
        private static Vector2 AutoSpot(Slot slot)
        {
            if (ChefCamViews.Of(null, slot.Player) != null) return new Vector2(0.5f, 26f / 1080f);
            int count = _slots != null ? Mathf.Max(1, _slots.Count) : 1;
            float lane = 1320f / count;
            float x = count == 1 ? 0f : -660f + lane * (slot.Rank + 0.5f);
            return new Vector2(0.5f + x / 1920f, 26f / 1080f);
        }

        /// <summary>
        /// Moving the preview: the directions move it (held, it keeps going), SELECT or LOCK IN
        /// keeps it there, BACK puts it back, HIDE goes back to automatic.
        /// </summary>
        private static void HandlePlacing(Slot slot)
        {
            float step = PlaceSpeed * Time.unscaledDeltaTime;
            Vector2 move = Vector2.zero;
            if (slot.Left.IsDown()) move.x -= 1f;
            if (slot.Right.IsDown()) move.x += 1f;
            if (slot.Up.IsDown()) move.y += 1f;
            if (slot.Down.IsDown()) move.y -= 1f;
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            // With ChefCam's views the spot is in the player's view, so it moves by that view's shape.
            ChefCamViews.View view = ChefCamViews.Of(null, slot.Player);
            if (view != null && view.World.pixelHeight > 0) aspect = (float)view.World.pixelWidth / view.World.pixelHeight;
            slot.PlaceSpot = new Vector2(Mathf.Clamp01(slot.PlaceSpot.x + move.x * step / aspect * (16f / 9f)),
                Mathf.Clamp01(slot.PlaceSpot.y + move.y * step));
            bool done = slot.Select.JustPressed() | slot.LockIn.JustPressed();
            bool cancel = slot.Cancel.JustPressed();
            bool auto = slot.Hide.JustPressed();
            ClaimAll(slot);
            if (done)
            {
                SkillBarSettings.SetPosition(slot.Rank, slot.PlaceSpot);
                slot.Placing = false;
                PlaySound(GameOneShotAudioTag.UISelect);
            }
            else if (auto)
            {
                SkillBarSettings.SetPosition(slot.Rank, null);
                slot.Placing = false;
                PlaySound(GameOneShotAudioTag.UISelect);
            }
            else if (cancel)
            {
                slot.Placing = false;
                PlaySound(GameOneShotAudioTag.UIBack);
            }
        }

        /// <summary>Draws the previews of the bars being placed.</summary>
        private static void RenderPreviews(List<Slot> slots)
        {
            if (_view == null) return;
            var previews = new List<SkillSelectView.BarPreview>();
            foreach (Slot slot in slots)
            {
                if (!slot.Placing) continue;
                float scale = SkillBarSettings.Scale(slot.Rank);
                previews.Add(new SkillSelectView.BarPreview
                {
                    CardKey = "L" + (int)slot.Player,
                    Player = slot.Player,
                    Label = slot.Title,
                    Spot = slot.PlaceSpot,
                    Width = Mathf.Max(SpecialHud.FullWidth(slot.Specials), 220f) * scale,
                    Height = SpecialHud.BarHeight * scale,
                });
            }
            _view.ShowPreviews(previews);
        }

        /// <summary>Changes where this player's skill bar shows in a level (saved for next time).</summary>
        private static void StepBar(Slot slot, int step)
        {
            SkillBarSettings.Step(slot.Rank, step);
            PlaySound(GameOneShotAudioTag.UIHighlight);
        }

        /// <summary>The player's last levels; also tells the input layer whether they play two chefs (their chef switch is then in use).</summary>
        private static int[] PickedLevels(PlayerInputLookup.Player player, int chefs)
        {
            SpecialInput.SetSolo(player, chefs > 1);
            return Plugin.Skills.LastPicked(player);
        }

        /// <summary>Opens the SETTINGS panel (keys and skill bar) over this player's card.</summary>
        private static void OpenSettings(Slot slot)
        {
            slot.SettingsOpen = true;
            slot.Setting = 0;
            slot.Selected = SkillSelectView.SettingsRow;
            PlaySound(GameOneShotAudioTag.UISelect);
        }

        private static void CloseSettings(Slot slot)
        {
            slot.SettingsOpen = false;
            PlaySound(GameOneShotAudioTag.UIBack);
        }

        /// <summary>
        /// The SETTINGS panel is open: UP / DOWN pick a setting, SELECT uses it (sets a key, steps
        /// the display or size, starts moving the bar), LEFT / RIGHT step DISPLAY and BAR SIZE, BACK
        /// closes the panel. LOCK IN does nothing until it is closed.
        /// </summary>
        private static void HandleSettings(Slot slot)
        {
            bool back = slot.Cancel.JustPressed();
            bool up = slot.Up.JustPressed(), down = slot.Down.JustPressed();
            bool left = slot.Left.JustPressed(), right = slot.Right.JustPressed();
            bool select = slot.Select.JustPressed();
            ClaimAll(slot);
            if (back)
            {
                CloseSettings(slot);
                return;
            }
            int count = SkillSelectView.SettingCount;
            int move = (down ? 1 : 0) - (up ? 1 : 0);
            if (move != 0)
            {
                slot.Setting = (slot.Setting + move + count) % count;
                PlaySound(GameOneShotAudioTag.UIHighlight);
                return;
            }
            if (select)
            {
                UseSetting(slot);
                return;
            }
            int step = (right ? 1 : 0) - (left ? 1 : 0);
            if (step == 0) return;
            if (slot.Setting == SkillSelectView.BarSetting) StepBar(slot, step);
            else if (slot.Setting == SkillSelectView.SizeSetting) StepSize(slot, step);
        }

        /// <summary>What SELECT (or a click) does on the panel's highlighted setting.</summary>
        private static void UseSetting(Slot slot)
        {
            switch (slot.Setting)
            {
                case SkillSelectView.KeySetting:
                case SkillSelectView.SwitchSetting:
                case SkillSelectView.DetailsSetting:
                case SkillSelectView.Skill2Setting:
                    CaptureTarget what = slot.Setting == SkillSelectView.DetailsSetting ? CaptureTarget.Details
                        : slot.Setting == SkillSelectView.SwitchSetting ? CaptureTarget.Switch
                        : slot.Setting == SkillSelectView.Skill2Setting ? CaptureTarget.Skill2 : CaptureTarget.Skill;
                    slot.Capture = new SpecialInput.Capture(slot.Player, what);
                    PlaySound(GameOneShotAudioTag.UISelect);
                    break;
                case SkillSelectView.BarSetting:
                    StepBar(slot, 1);
                    break;
                case SkillSelectView.SizeSetting:
                    StepSize(slot, SkillBarSettings.SizePercent(slot.Rank) >= SkillBarSettings.MaxSize ? -10 : 1);
                    break;
                default:
                    StartPlacing(slot);
                    break;
            }
        }

        /// <summary>Opens the special picker for this player, with <paramref name="which"/> slot in focus.</summary>
        private static void OpenPicker(Slot slot, SpecialSlot which, bool byMouse)
        {
            if (_view == null || _view.Overlay == null) return;
            slot.Selected = SkillSelectView.EditRow;
            string owner = _slots != null && _slots.Count > 1 ? slot.Title : null;
            try
            {
                // With several players here, each picker keeps to its own player's part of the
                // screen, so everyone else can still see their card and carry on.
                bool shared = _slots != null && _slots.Count > 1;
                slot.Picker = SkillPicker.Open(_view.Overlay, _view.Art, slot.Player, owner, which, slot.Specials, byMouse, shared);
                if (slot.Picker != null) slot.Picker.Solo = slot.Chefs != null && slot.Chefs.Length > 1;
                if (_slots != null) PlacePickers(_slots);
                PlaySound(GameOneShotAudioTag.UISelect);
            }
            catch (Exception error)
            {
                // A broken picker must not end the whole skill screen: close it and say why.
                Plugin.Log.LogError("Không mở được bảng chọn kỹ năng: " + error);
                SkillPicker.CloseAll();
                foreach (Slot other in _slots ?? new List<Slot>()) other.Picker = null;
                Deny(slot, Lang.T("CAN'T OPEN THE LIST (SEE LOG)", "KHÔNG MỞ ĐƯỢC DANH SÁCH (XEM LOG)"));
            }
        }

        private static void ClosePicker(Slot slot)
        {
            if (slot.Picker != null) slot.Picker.Close();
            slot.Picker = null;
        }

        /// <summary>
        /// The mouse on this machine's cards (when the click isn't on someone's open picker and the
        /// screen isn't hidden): on an open SETTINGS panel, a click on a setting uses it and a click
        /// off the panel closes it (with one player here); otherwise a click on a special icon or
        /// EDIT SKILLS opens the picker, and on SETTINGS opens the panel.
        /// </summary>
        private static void HandleMouse(List<Slot> slots)
        {
            if (_view == null || _view.Hidden || !Input.GetMouseButtonDown(0)) return;
            Vector3 mouse;
            // A click on another monitor is on ChefCam's picture of this screen, not on it.
            if (!ChefCamViews.MouseOnMain(out mouse) || SkillPicker.AnyAt(mouse)) return;
            foreach (Slot slot in slots)
            {
                if (!(slot.SettingsOpen || slot.SetsOpen) || slot.Capture != null || slot.Placing || slot.Naming != null) continue;
                int setting;
                if (_view.SettingAt(mouse, "L" + (int)slot.Player, out setting))
                {
                    if (setting < 0) return;
                    if (slot.SetsOpen)
                    {
                        ClickSet(slot, setting);
                        return;
                    }
                    slot.Setting = setting;
                    UseSetting(slot);
                    return;
                }
                if (slots.Count == 1)
                {
                    if (slot.SetsOpen) CloseSets(slot);
                    else CloseSettings(slot);
                    return;
                }
            }
            string key;
            int row, which;
            if (!_view.ControlAt(mouse, out key, out row, out which)) return;
            foreach (Slot slot in slots)
            {
                if ("L" + (int)slot.Player != key || slot.Ready || slot.Picker != null || slot.Capture != null ||
                    slot.SettingsOpen || slot.SetsOpen || slot.Placing) continue;
                if (row == SkillSelectView.SettingsRow) OpenSettings(slot);
                else if (row == SkillSelectView.SetsRow) OpenSets(slot);
                else OpenPicker(slot, (SpecialSlot)which, true);
                return;
            }
        }

        // Half the screen's width in the canvas's reference units, less a margin.
        private const float PickerScreenHalf = 920f;

        /// <summary>
        /// With several players on this machine, the screen is split into one lane per player
        /// (split halfway between neighbouring cards), and each open picker stays in its player's
        /// lane over their own card, leaving the other players' cards in view.
        /// </summary>
        private static void PlacePickers(List<Slot> slots)
        {
            if (_view == null || slots.Count < 2) return;
            var placed = new List<KeyValuePair<float, Slot>>();
            foreach (Slot slot in slots)
            {
                float x;
                if (_view.CardX("L" + (int)slot.Player, out x)) placed.Add(new KeyValuePair<float, Slot>(x, slot));
            }
            if (placed.Count < 2) return;
            placed.Sort(delegate(KeyValuePair<float, Slot> a, KeyValuePair<float, Slot> b) { return a.Key.CompareTo(b.Key); });
            for (int i = 0; i < placed.Count; i++)
            {
                Slot slot = placed[i].Value;
                if (slot.Picker == null) continue;
                float left = i == 0 ? -PickerScreenHalf : (placed[i - 1].Key + placed[i].Key) / 2f;
                float right = i == placed.Count - 1 ? PickerScreenHalf : (placed[i].Key + placed[i + 1].Key) / 2f;
                slot.Picker.SetLane(left, right);
            }
        }

        /// <summary>Draws the open pickers (over the cards).</summary>
        private static void RenderPickers(List<Slot> slots, List<SkillSync.RemoteCard> remote)
        {
            PlacePickers(slots);
            foreach (Slot slot in slots)
            {
                if (slot.Picker == null) continue;
                try
                {
                    slot.Picker.Render(slot.Specials, TakenByOthers(slot, slots, remote));
                }
                catch (Exception error)
                {
                    // A broken picker closes; the skill screen carries on.
                    Plugin.Log.LogError("Bảng chọn kỹ năng bị lỗi: " + error);
                    ClosePicker(slot);
                }
            }
        }

        private static void Deny(Slot slot)
        {
            Deny(slot, null);
        }

        private static void Deny(Slot slot, string reason)
        {
            slot.DeniedAt = Time.unscaledTime;
            slot.DeniedReason = reason;
            PlaySound(GameOneShotAudioTag.UIBack);
        }

        private static void PlaySound(GameOneShotAudioTag tag)
        {
            try
            {
                GameUtils.TriggerAudio(tag, LayerMask.NameToLayer("UI"));
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không phát được âm thanh UI: " + error.Message);
            }
        }

        private static void Close()
        {
            // However the screen ended (including an error or the level being torn down), tell
            // the other machines this one is done, so nobody waits for its players.
            if (_sync != null && !_sync.Finished && _slots != null) _sync.Finish(Entries(_slots, true), false);
            _sync = null;
            SkillPicker.CloseAll();
            _slots = null;
            // Fades out on its own while the game's intro starts.
            if (_view != null) _view.Close();
            _view = null;
            _open = false;
        }

        /// <summary>
        /// Players with a chef on this machine (one card even if a player controls two chefs), each
        /// with the network entity IDs of their chefs.
        /// </summary>
        private static Dictionary<PlayerInputLookup.Player, List<uint>> FindLocalPlayers()
        {
            var players = new Dictionary<PlayerInputLookup.Player, List<uint>>();
            foreach (PlayerIDProvider provider in Object.FindObjectsOfType<PlayerIDProvider>())
            {
                if (!provider.IsLocallyControlled()) continue;
                if (provider.GetComponent<PlayerControls>() == null) continue;
                if (provider.GetID() >= PlayerInputLookup.Player.Five) continue;   // Chef Bots' computer chefs: no player to pick skills
                PlayerInputLookup.Player id = provider.GetID();
                List<uint> chefs;
                if (!players.TryGetValue(id, out chefs))
                {
                    chefs = new List<uint>();
                    players[id] = chefs;
                }
                uint entity = SkillManager.EntityId(provider.gameObject);
                if (entity != 0 && !chefs.Contains(entity)) chefs.Add(entity);
            }
            return players;
        }
    }
}
