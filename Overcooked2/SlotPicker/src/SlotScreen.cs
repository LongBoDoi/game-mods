using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Team17.Online;
using UnityEngine;

namespace SlotPicker
{
    /// <summary>
    /// The CHOOSE YOUR SPOT step of the level intro, played on the kitchen itself. This PC's players
    /// move their chef with the game's UI directions to the nearest spot that way on screen (the chef
    /// moves in the kitchen at once, trading places with whoever stood there unless that player has
    /// confirmed), confirm with the game's select button and unlock with Back. A player alone with two chefs switches which one
    /// moves with the game's chef-switch button. The level starts once every player has confirmed, or
    /// when someone holds the game's Skip button (everyone back on their lobby spot; online only the
    /// host's skip ends it for everyone). Online, the host decides (see <see cref="SlotSync"/>).
    /// </summary>
    internal static class SlotScreen
    {
        /// <summary>Where the chosen spots are left for other mods (ChefSkills): chef entity ID → spot number.</summary>
        internal const string SlotsKey = "com.manhl.overcooked2.slots";

        private const float ArtWaitSeconds = 5f;
        private const float ArtPollSeconds = 0.25f;
        private const float ReadyHoldSeconds = 0.5f;
        private const float SkipHoldSeconds = 1f;
        // A guest whose host never opens this level's round gives up after this long, on the lobby spots.
        private const float HostWaitSeconds = 30f;
        // How long a guest's move waits for the host's answer before the next press starts from the host's spot again.
        private const float PendingSeconds = 1.5f;
        // How long the kitchen stays frozen after the screen for a guest's moved chefs to get the host's position.
        private const float ResyncWaitSeconds = 4f;
        // A spot counts as "that way" within 60 degrees of the pressed direction.
        private const float DirectionCos = 0.5f;

        /// <summary>One chef a player plays (a player alone has two), and where it stands.</summary>
        private sealed class Seat
        {
            public uint Chef;
            public int Lobby;
            public int Spot;
            public int Applied;
            public int Team;
            public Card Owner;
            // A guest's own seats: the spot last asked of the host, and how many times it asked.
            public int Want;
            public int Counter;
            public int Pending;
            public float PendingAt;
            // Host: the last request of another PC's seat that has been dealt with.
            public int Handled;
            // Guests: the host's word on this seat (for other PCs' cards).
            public SlotSync.SeatState Told = SlotSync.SeatState.Loading;
        }

        /// <summary>One player: their seats and what they are doing.</summary>
        private sealed class Card
        {
            public string Key;
            public string Name;
            public bool Local;
            public bool Bot;
            // A bot added on this screen, by this PC: it can be taken out again here.
            public bool Removable;
            // A Chef Bots bot plays for this player of this PC until they press any key: ready, and not asked.
            public bool Away;
            public int Rank;
            public PlayerInputLookup.Player Player;
            public ChefColourData Colour;
            public int Arrows;
            public ulong Machine;
            public readonly List<Seat> Seats = new List<Seat>();
            public int Active;
            public bool Ready;
            // A guest who held Skip: back on their lobby spots, confirmed, waiting for the others.
            public bool Waiting;
            public SlotSync.SeatState Shown = SlotSync.SeatState.Choosing;
            public float PunchAt = -10f;
            public float DeniedAt = -10f;
            public ILogicalButton Left, Right, Up, Down, Select, Cancel, Skip, Switch, Bots;
            public bool SwitchWasDown = true;
            public bool SkipArmed;
            // The bot button: the spot this player has picked for a Chef Bots bot (0: not doing that).
            public int Placing;
            public float SkipHeld;
        }

        private static SlotView _view;
        private static SlotSync _sync;
        private static bool _open;

        // When the screen's loop last ran: if the level is torn down while it is open, it stops
        // counting as open within a second, so it can't keep the pause menu blocked.
        private static float _tick = -10f;

        // The picks of the last level played (restarting the same level starts from them).
        private static string s_memoryScene;
        private static string s_memoryPlayers;
        private static List<int> s_memory;   // each seat's spot, in the seats' order

        internal static bool IsOpen
        {
            get { return _open && Time.unscaledTime - _tick < 1f; }
        }

        /// <summary>Runs the spot screen, then whatever comes next (ChefSkills' screen, then Ready... Go!).</summary>
        internal static IEnumerator Wrap(IEnumerator original)
        {
            // Never leave the last load's chef IDs for other mods to read.
            SetShared(null);

            if (Plugin.Enabled.Value)
            {
                // The kitchen stays frozen while players choose, under a pause key of its own.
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
                        Plugin.Log.LogError("Màn chọn chỗ đứng bị lỗi, bắt đầu màn với chỗ hiện tại: " + error);
                        Close();
                        more = false;
                    }
                    if (!more) break;
                    yield return screen.Current;
                }

                // The chefs nobody plays go now, as the game would have done at load; a bot added on the screen keeps its own.
                try
                {
                    Spares.Release(s_keep);
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không bỏ được các đầu bếp không ai chơi: " + error);
                }
                s_keep.Clear();

                // A guest's moved chefs get the host's exact position before the kitchen runs.
                float synced = 0f;
                while (Resync.Busy && synced < ResyncWaitSeconds)
                {
                    yield return null;
                    synced += Time.unscaledDeltaTime;
                }

                // Let the next step take its own pause before releasing ours, so the kitchen never
                // runs for a frame in between.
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

        private static IEnumerator Run()
        {
            if (Spots.All.Count == 0)
            {
                Plugin.Log.LogWarning("Không có chỗ đứng nào được ghi lại cho màn này; bỏ qua màn chọn chỗ.");
                yield break;
            }
            Spots.TakeRespawns();

            List<Card> cards = BuildCards();
            List<Seat> seats = SeatsOf(cards);
            if (seats.Count == 0)
            {
                Plugin.Log.LogWarning("Không tìm thấy đầu bếp nào của người chơi; bỏ qua màn chọn chỗ.");
                yield break;
            }
            if (!AnyChoice(seats))
            {
                Plugin.Log.LogInfo("Màn này không có chỗ nào khác để chọn; giữ chỗ trong phòng chờ.");
                SetShared(Assignment(seats));
                yield break;
            }

            // Online, everyone needs the mod, or everyone plays from their lobby spot.
            List<string> missing = SlotSync.PlayersWithoutMod();
            if (missing.Count > 0)
            {
                Plugin.Log.LogInfo("Không phải ai trong phòng cũng cài Slot Picker (thiếu: " +
                    string.Join(", ", missing.ToArray()) + "); mọi người giữ chỗ trong phòng chờ.");
                SlotSync.IgnoreLevel(Assignment(seats));
                SetShared(Assignment(seats));
                yield break;
            }

            List<Card> locals = cards.FindAll(delegate(Card c) { return c.Local; });
            if (locals.Count == 0)
            {
                Plugin.Log.LogWarning("Không có người chơi nào trên máy này; bỏ qua màn chọn chỗ.");
                yield break;
            }

            // From here the kitchen behind can't be used (no pause menu, no emote wheel).
            _open = true;

            // Offline and on the host, a restart of the same level starts from the last picks.
            if (!SlotSync.IsGuest()) RestorePicks(seats);
            ApplyMoves(seats);
            _sync = SlotSync.Begin(Assignment(seats), Told(cards));

            // The dialog art comes from the in-game menu scene, which the kitchen loads additively;
            // give it a moment. The view still works (plainer) without it.
            GameArt art = GameArt.Load();
            float waited = 0f, sinceLoad = 0f;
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
                Plugin.Log.LogWarning("Chưa tải được hình giao diện của game; dùng màn chọn chỗ đơn giản.");

            bool anySolo = locals.Exists(delegate(Card c) { return c.Seats.Count > 1; });
            bool host = _sync == null || _sync.IsHost;
            int botSeats = BotSeats();
            foreach (Card card in cards) card.Removable = host && card.Bot && IsLevelBot(card.Seats[0].Chef);   // kept through a restart
            _offerBots = host && (RemovableBots(cards) > 0 || (Spares.Free > 0 && botSeats > 0));
            _offerSelf = locals.Exists(delegate(Card c) { return Stand("CanLeave", c.Player); });
            _view = SlotView.Build(art, locals.ConvertAll(delegate(Card c) { return c.Player; }), anySolo,
                _sync != null && _sync.IsHost
                    ? Lang.T("HOLD: LOBBY SPOTS FOR ALL", "GIỮ: CẢ PHÒNG VỀ CHỖ BAN ĐẦU")
                    : Lang.T("HOLD: LOBBY SPOTS", "GIỮ: VỀ CHỖ BAN ĐẦU"),
                _offerBots || _offerSelf ? "" : null);

            foreach (Card card in locals)
            {
                SetUpInput(card);
                card.Away = card.Ready = Stand("IsAway", card.Player);
            }
            Plugin.Log.LogInfo(string.Format("Mở màn chọn chỗ: {0} người chơi, {1} chỗ{2}.", cards.Count, Spots.All.Count,
                _sync == null ? "" : _sync.IsHost ? " (chủ phòng)" : " (chờ chủ phòng)"));

            float openedAt = Time.unscaledTime;
            while (true)
            {
                if (!_view.IsAlive) break;
                FindNewBots(cards, seats);
                foreach (Card card in locals)
                {
                    if (!card.Away || Stand("IsAway", card.Player)) continue;
                    card.Away = card.Ready = card.Waiting = false;
                    ClaimAll(card);   // the press that brought them back does nothing else
                }

                float skip = SkipProgress(locals);
                _view.ShowSkipProgress(skip);
                if (skip >= 1f)
                {
                    foreach (Card card in locals) card.SkipArmed = false;
                    if (_sync == null || _sync.IsHost)
                    {
                        ToLobby(seats);
                        if (_sync != null) _sync.WriteState(SlotSync.Phase.Skip, Assignment(seats), null);
                        Plugin.Log.LogInfo(_sync != null ? "Chủ phòng đã bỏ qua màn chọn chỗ cho cả phòng." : "Đã bỏ qua màn chọn chỗ.");
                        Finish(seats, true);
                        yield break;
                    }
                    // A guest's skip is their own: their chefs go back to their lobby spots, confirmed.
                    GuestSkip(locals);
                    PlaySound(GameOneShotAudioTag.UISelect);
                }

                bool waitingForHost = _sync != null && _sync.WaitingForHost;
                if (waitingForHost)
                    foreach (Card card in locals) ClaimAll(card);
                else
                    foreach (Card card in locals) HandleInput(card, cards, seats);

                bool everyoneReady = false;
                if (_sync == null)
                {
                    ApplyMoves(seats);
                    everyoneReady = cards.TrueForAll(delegate(Card c) { return c.Ready; });
                }
                else if (_sync.IsHost)
                {
                    bool missingMod;
                    HostStep(cards, seats, out missingMod, out everyoneReady);
                    if (missingMod)
                    {
                        ToLobby(seats);
                        _sync.WriteState(SlotSync.Phase.Skip, Assignment(seats), null);
                        Plugin.Log.LogInfo("Có người chơi không cài Slot Picker; mọi người giữ chỗ trong phòng chờ.");
                        Finish(seats, true);
                        yield break;
                    }
                    ApplyMoves(seats);
                    _sync.WriteState(everyoneReady ? SlotSync.Phase.Go : SlotSync.Phase.Picking, Assignment(seats), Told(cards));
                }
                else
                {
                    SlotSync.State state = _sync.Exchange(Requests(locals));
                    if (_sync.SessionEnded)
                    {
                        Plugin.Log.LogInfo("Phiên chơi trực tuyến đã kết thúc; đóng màn chọn chỗ.");
                        Finish(seats, false);
                        yield break;
                    }
                    if (state != null)
                    {
                        FollowHost(state, cards, seats);
                        ApplyMoves(seats);
                        if (state.Phase == SlotSync.Phase.Skip)
                        {
                            Plugin.Log.LogInfo("Chủ phòng đã bỏ qua màn chọn chỗ.");
                            Finish(seats, true);
                            yield break;
                        }
                        everyoneReady = state.Phase == SlotSync.Phase.Go;
                    }
                    else if (_sync.WaitingForHost && Time.unscaledTime - openedAt > HostWaitSeconds)
                    {
                        Plugin.Log.LogWarning("Chủ phòng chưa mở màn chọn chỗ; giữ chỗ trong phòng chờ.");
                        ToLobby(seats);
                        Finish(seats, true);
                        yield break;
                    }
                }

                Render(cards, seats, everyoneReady, _sync != null && _sync.WaitingForHost);

                if (everyoneReady)
                {
                    // Keep drawing briefly so everyone sees the last READY! land.
                    float hold = 0f;
                    while (hold < ReadyHoldSeconds && _view.IsAlive)
                    {
                        yield return null;
                        hold += Time.unscaledDeltaTime;
                        Render(cards, seats, true, false);
                    }
                    Finish(seats, false);
                    yield break;
                }
                yield return null;
            }
            Close();
        }

        // --- players and seats ------------------------------------------------------------------

        /// <summary>
        /// A card for every player in the game (this PC's first, in player order, then the others),
        /// each with the chefs they play and the spot each chef was placed on (its lobby spot).
        /// </summary>
        private static List<Card> BuildCards()
        {
            var locals = new List<Card>();
            var others = new List<Card>();
            FastList<User> users = ClientUserSystem.m_Users;
            if (users == null) return locals;
            // The game gives only a PC's first player its Steam ID (the extra players who joined with
            // it get none), so every player of a PC goes by its first player's.
            var pcs = new Dictionary<User.MachineID, ulong>();
            for (int i = 0; i < users.Count; i++)
            {
                User user = users._items[i];
                ulong id = SlotSync.SteamIdOf(user);
                if (id != 0 && !pcs.ContainsKey(user.Machine)) pcs[user.Machine] = id;
            }
            for (int i = 0; i < users.Count; i++)
            {
                User user = users._items[i];
                if (user == null) continue;
                var chefs = new List<uint>();
                foreach (uint id in new[] { user.EntityID, user.Entity2ID })
                    if (id != 0 && !chefs.Contains(id) && Spots.ByEntity(id) != null && Spots.Chef(id) != null) chefs.Add(id);
                if (chefs.Count == 0) continue;

                ulong pc;
                // A Chef Bots computer chef (a player with no pad engaged) picks nothing: it is ready from the
                // start and stays where it is unless a player trades spots with it.
                bool bot = user.Engagement >= EngagementSlot.Count;
                var card = new Card { Local = user.IsLocal && !bot, Bot = bot, Machine = pcs.TryGetValue(user.Machine, out pc) ? pc : 0 };
                if (bot)
                {
                    card.Ready = true;
                    card.Shown = SlotSync.SeatState.Ready;
                }
                GameObject first = Spots.Chef(chefs[0]);
                if (card.Local)
                {
                    PlayerIDProvider provider = first.GetComponent<PlayerIDProvider>();
                    card.Rank = locals.Count;
                    card.Player = provider != null ? provider.GetID() : (PlayerInputLookup.Player)card.Rank;
                    card.Name = PlayerNames.Local(chefs, card.Rank);
                    card.Key = "L" + (int)card.Player;
                    locals.Add(card);
                }
                else
                {
                    card.Name = string.IsNullOrEmpty(user.DisplayName) ? Lang.F("PLAYER {0}", "NGƯỜI CHƠI {0}", i + 1) : user.DisplayName.Trim();
                    card.Key = "R" + i;
                    others.Add(card);
                }
                card.Colour = ColourOf(first, user);
                card.Arrows = SlotView.ArrowColourOf(card.Colour, card.Player);
                foreach (uint chef in chefs)
                {
                    Spot spot = Spots.ByEntity(chef);
                    card.Seats.Add(new Seat
                    {
                        Chef = chef, Lobby = spot.Number, Spot = spot.Number, Applied = spot.Number, Team = spot.Team, Owner = card
                    });
                }
                card.Seats.Sort(delegate(Seat a, Seat b) { return a.Lobby.CompareTo(b.Lobby); });
            }
            locals.AddRange(others);
            return locals;
        }

        private static List<Seat> SeatsOf(List<Card> cards)
        {
            var seats = new List<Seat>();
            foreach (Card card in cards) seats.AddRange(card.Seats);
            return seats;
        }

        private static ChefColourData ColourOf(GameObject chef, User user)
        {
            try
            {
                ChefMeshReplacer replacer = chef.GetComponent<ChefMeshReplacer>();
                if (replacer == null) replacer = chef.GetComponentInChildren<ChefMeshReplacer>(true);
                GameSession.SelectedChefData data = replacer != null ? replacer.GetChefData() : null;
                if (data != null && data.Colour != null) return data.Colour;
                AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
                if (directory != null && directory.Colours != null && user.Colour < directory.Colours.Length)
                    return directory.Colours[user.Colour];
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được màu đầu bếp: " + error.Message);
            }
            return null;
        }

        /// <summary>Is there anywhere else to go? Some seat's team has another spot.</summary>
        private static bool AnyChoice(List<Seat> seats)
        {
            foreach (Seat seat in seats)
                if (TeamSpots(seat.Team).Count > 1) return true;
            return false;
        }

        /// <summary>The spots a seat of this team may use, in spot order.</summary>
        private static List<Spot> TeamSpots(int team)
        {
            return Spots.All.FindAll(delegate(Spot s) { return s.Team == team; });
        }

        private static Dictionary<uint, int> Assignment(List<Seat> seats)
        {
            var assignment = new Dictionary<uint, int>();
            foreach (Seat seat in seats) assignment[seat.Chef] = seat.Spot;
            return assignment;
        }

        private static void ToLobby(List<Seat> seats)
        {
            foreach (Seat seat in seats) seat.Spot = seat.Lobby;
        }

        // --- the trade rule ---------------------------------------------------------------------

        /// <summary>A seat that can't be moved by <paramref name="mover"/>: its player has confirmed (their own other chef can always trade).</summary>
        private static bool Locked(Seat seat, Seat mover)
        {
            return seat.Owner != mover.Owner && seat.Owner.Ready && !seat.Owner.Bot;   // a bot is ready from the start but trades
        }

        private static Seat HolderOf(List<Seat> seats, int spot)
        {
            foreach (Seat seat in seats)
                if (seat.Spot == spot) return seat;
            return null;
        }

        /// <summary>
        /// Puts a seat on a spot of its team, trading with whoever stands there (rule A) unless that
        /// player has confirmed. False when nothing changed.
        /// </summary>
        private static bool TryMove(List<Seat> seats, Seat seat, int target)
        {
            Spot spot = Spots.ByNumber(target);
            if (spot == null || spot.Team != seat.Team || seat.Spot == target) return false;
            Seat holder = HolderOf(seats, target);
            if (holder != null)
            {
                if (Locked(holder, seat)) return false;
                holder.Spot = seat.Spot;
            }
            seat.Spot = target;
            return true;
        }

        /// <summary>
        /// The spot of the seat's team the player points at from <paramref name="from"/>: the nearest one
        /// that way on screen, or, with none that way, the farthest one straight the other way (it
        /// wraps around).
        /// Spots held by confirmed players are skipped. 0: none.
        /// </summary>
        private static int NextSpot(List<Seat> seats, Seat seat, int from, Vector2 direction, bool forBot = false)
        {
            Spot start = Spots.ByNumber(from);
            Vector2 origin;
            if (start == null || _view == null || !_view.TryScreen(start.WorldPosition, out origin)) return 0;
            int best = 0, wrap = 0;
            float bestScore = float.MaxValue, wrapScore = float.MaxValue;
            foreach (Spot spot in TeamSpots(seat.Team))
            {
                if (spot.Number == from) continue;
                Seat holder = HolderOf(seats, spot.Number);
                if (forBot ? !BotTarget(holder, seat) || PickedByOther(seats, seat, spot.Number) : holder != null && holder != seat && Locked(holder, seat)) continue;
                Vector2 point;
                if (!_view.TryScreen(spot.WorldPosition, out point)) continue;
                Vector2 offset = point - origin;
                float distance = Mathf.Max(offset.magnitude, 1f);
                float along = Vector2.Dot(offset, direction);
                if (along / distance >= DirectionCos)
                {
                    // Nearer, and more squarely that way, wins.
                    float score = distance * (2f - along / distance);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = spot.Number;
                    }
                }
                // Wrapping: farther the other way, and less to the side, wins.
                float side = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                if (along / distance <= -DirectionCos && along + side < wrapScore)
                {
                    wrapScore = along + side;
                    wrap = spot.Number;
                }
            }
            return best != 0 ? best : wrap;
        }

        /// <summary>Moves every chef whose spot changed since it was last moved.</summary>
        private static void ApplyMoves(List<Seat> seats)
        {
            foreach (Seat seat in seats)
            {
                if (seat.Spot == seat.Applied) continue;
                try
                {
                    Spots.Move(Spots.Chef(seat.Chef), Spots.ByNumber(seat.Spot));
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Không di chuyển được đầu bếp " + seat.Chef + " tới chỗ " + seat.Spot + ": " + error);
                }
                seat.Applied = seat.Spot;
            }
        }

        // --- restarting the same level ----------------------------------------------------------

        /// <summary>The players, chef by chef: the last picks only apply to the same line-up. Without their lobby spots
        /// and a bot's name: a bot added on the screen had another chef, and may have another name, after the restart.</summary>
        private static string LineUp(List<Seat> seats)
        {
            var text = new StringBuilder();
            foreach (Seat seat in seats) text.Append(seat.Owner.Bot ? "B" : (seat.Owner.Local ? "L" : "R") + seat.Owner.Name).Append('/');
            return text.ToString();
        }

        private static void RestorePicks(List<Seat> seats)
        {
            if (s_memory == null || s_memoryScene != Spots.Scene || s_memoryPlayers != LineUp(seats)) return;
            var used = new HashSet<int>();
            for (int i = 0; i < seats.Count; i++)
            {
                Seat seat = seats[i];
                int spot = s_memory[i];
                Spot target = Spots.ByNumber(spot);
                if (target == null || target.Team != seat.Team || !used.Add(spot))
                {
                    // Not a valid line-up any more: start from the lobby spots.
                    ToLobby(seats);
                    return;
                }
                seat.Spot = spot;
            }
            Plugin.Log.LogInfo("Chơi lại màn này: mọi người bắt đầu ở chỗ đã chọn lần trước.");
        }

        private static void RememberPicks(List<Seat> seats, bool skipped)
        {
            if (_sync != null && !_sync.IsHost) return;
            s_memoryScene = Spots.Scene;
            s_memoryPlayers = LineUp(seats);
            s_memory = skipped ? null : seats.ConvertAll(delegate(Seat s) { return s.Spot; });
        }

        // --- online -----------------------------------------------------------------------------

        /// <summary>What every seat is doing, as the host tells everyone.</summary>
        private static Dictionary<uint, SlotSync.SeatState> Told(List<Card> cards)
        {
            var told = new Dictionary<uint, SlotSync.SeatState>();
            foreach (Card card in cards)
            {
                SlotSync.SeatState state = card.Local ? (card.Ready ? SlotSync.SeatState.Ready : SlotSync.SeatState.Choosing) : card.Shown;
                foreach (Seat seat in card.Seats) told[seat.Chef] = state;
            }
            return told;
        }

        /// <summary>A guest's seats as written for the host.</summary>
        private static List<SlotSync.Request> Requests(List<Card> locals)
        {
            var requests = new List<SlotSync.Request>();
            foreach (Card card in locals)
                foreach (Seat seat in card.Seats)
                    requests.Add(new SlotSync.Request { Chef = seat.Chef, Ready = card.Ready, Want = seat.Want, Counter = seat.Counter });
            return requests;
        }

        /// <summary>
        /// Host: reads every other PC's requests and applies them in order, then works out who is
        /// ready. A PC in the lobby without the mod ends the screen for everyone.
        /// </summary>
        private static void HostStep(List<Card> cards, List<Seat> seats, out bool missingMod, out bool everyoneReady)
        {
            missingMod = false;
            var members = new Dictionary<ulong, SlotSync.Member>();
            foreach (SlotSync.Member member in _sync.ReadMembers())
            {
                if (!member.HasMod)
                {
                    missingMod = true;
                    continue;
                }
                members[member.Id.m_SteamID] = member;
            }
            foreach (Card card in cards)
            {
                if (card.Local || card.Bot) continue;
                SlotSync.Member member;
                if (!members.TryGetValue(card.Machine, out member) || member.Round != _sync.Round)
                {
                    // Still loading the level (or its screen hasn't opened yet).
                    card.Ready = false;
                    card.Shown = SlotSync.SeatState.Loading;
                    continue;
                }
                bool ready = true;
                foreach (Seat seat in card.Seats)
                {
                    int index = member.Requests.FindIndex(delegate(SlotSync.Request r) { return r.Chef == seat.Chef; });
                    if (index < 0)
                    {
                        ready = false;
                        continue;
                    }
                    SlotSync.Request request = member.Requests[index];
                    if (request.Counter > seat.Handled)
                    {
                        seat.Handled = request.Counter;
                        if (request.Want > 0) TryMove(seats, seat, request.Want);
                    }
                    ready &= request.Ready;
                }
                card.Ready = ready;
                card.Shown = ready ? SlotSync.SeatState.Ready : SlotSync.SeatState.Choosing;
            }
            everyoneReady = !missingMod && cards.TrueForAll(delegate(Card c) { return c.Ready; });
        }

        /// <summary>Guest: every chef goes where the host says.</summary>
        private static void FollowHost(SlotSync.State state, List<Card> cards, List<Seat> seats)
        {
            s_keep.Clear();   // the host's chefs now, a bot's this PC hasn't heard of yet included (not one taken out again)
            foreach (uint chef in state.Spots.Keys) s_keep.Add(chef);
            foreach (Seat seat in seats)
            {
                int spot;
                if (state.Spots.TryGetValue(seat.Chef, out spot) && Spots.ByNumber(spot) != null) seat.Spot = spot;
                SlotSync.SeatState told;
                if (state.Seats.TryGetValue(seat.Chef, out told)) seat.Told = told;
                if (seat.Pending != 0 && (seat.Spot == seat.Pending || Time.unscaledTime - seat.PendingAt > PendingSeconds)) seat.Pending = 0;
            }
            foreach (Card card in cards)
            {
                if (card.Local || card.Seats.Count == 0) continue;
                card.Shown = card.Seats[0].Told;
                card.Ready = card.Shown == SlotSync.SeatState.Ready;
            }
        }

        /// <summary>
        /// A guest held Skip: their own call. Each of their chefs asks for its lobby spot back (a
        /// confirmed player there keeps it, and so this chef keeps its current spot) and they confirm.
        /// </summary>
        private static void GuestSkip(List<Card> locals)
        {
            foreach (Card card in locals)
            {
                foreach (Seat seat in card.Seats)
                {
                    seat.Want = seat.Lobby;
                    seat.Counter++;
                    seat.Pending = seat.Lobby;
                    seat.PendingAt = Time.unscaledTime;
                }
                card.Ready = true;
                card.Waiting = true;
            }
            Plugin.Log.LogInfo("Đã về chỗ ban đầu và chốt; chờ những người khác.");
        }

        // --- input ------------------------------------------------------------------------------

        /// <summary>
        /// The button this player uses for one of the game's menu buttons: the same one, except on half a keyboard, where the
        /// game's Space, Esc and arrows are both halves' at once. There each half has its own: pick up confirms, chop goes
        /// back (held: skips, as a pad's Back does), and its movement keys move (<see cref="Toward"/>).
        /// </summary>
        internal static PlayerInputLookup.LogicalButtonID ButtonFor(PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.Player player)
        {
            if (!HalfKeyboard(player)) return id;
            if (id == PlayerInputLookup.LogicalButtonID.UISelectNotStart) return PlayerInputLookup.LogicalButtonID.PickupAndDrop;
            return id == PlayerInputLookup.LogicalButtonID.UICancel || id == PlayerInputLookup.LogicalButtonID.UISkip ? PlayerInputLookup.LogicalButtonID.WorkstationInteract : id;
        }

        private static bool HalfKeyboard(PlayerInputLookup.Player player)
        {
            PlayerGameInput input = PlayerInputLookup.GetInputConfig().GetInputData(player);
            return input != null && input.Side != PadSide.Both && KeyboardUtils.IsKeyboard(input);
        }

        private static ILogicalButton Toward(PlayerInputLookup.LogicalButtonID id, PlayerInputLookup.LogicalValueID axis, float sign, PlayerInputLookup.Player player)
        {
            if (!HalfKeyboard(player)) return PlayerInputLookup.GetButton(id, player);
            return new ValueThresholdButton(PlayerInputLookup.GetValue(axis, player),
                sign > 0f ? ValueThresholdButton.ThresholdType.Greater : ValueThresholdButton.ThresholdType.LessThan, 0.75f * sign);
        }

        private static void SetUpInput(Card card)
        {
            PlayerInputLookup.Player player = card.Player;
            card.Left = Toward(PlayerInputLookup.LogicalButtonID.UILeft, PlayerInputLookup.LogicalValueID.MovementX, -1f, player);
            card.Right = Toward(PlayerInputLookup.LogicalButtonID.UIRight, PlayerInputLookup.LogicalValueID.MovementX, 1f, player);
            card.Up = Toward(PlayerInputLookup.LogicalButtonID.UIUp, PlayerInputLookup.LogicalValueID.MovementY, -1f, player);   // down is positive
            card.Down = Toward(PlayerInputLookup.LogicalButtonID.UIDown, PlayerInputLookup.LogicalValueID.MovementY, 1f, player);
            card.Select = PlayerInputLookup.GetButton(ButtonFor(PlayerInputLookup.LogicalButtonID.UISelectNotStart, player), player);
            card.Cancel = PlayerInputLookup.GetButton(ButtonFor(PlayerInputLookup.LogicalButtonID.UICancel, player), player);
            card.Skip = PlayerInputLookup.GetButton(ButtonFor(PlayerInputLookup.LogicalButtonID.UISkip, player), player);
            card.Switch = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.PlayerSwitch, player);
            card.Bots = PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.Curse, player);
            // Start on the chef the game has selected.
            card.Active = 0;
            GameObject selected = ChefSwitch.Selected(player);
            for (int i = 0; i < card.Seats.Count; i++)
                if (selected != null && Spots.Chef(card.Seats[i].Chef) == selected) card.Active = i;
            // Ignore presses left over from the loading screen.
            ClaimAll(card);
        }

        /// <summary>
        /// How far (0..1) the longest current hold of the Skip button is. A hold only counts once the
        /// button has been seen released, so one held through the loading screen doesn't skip.
        /// </summary>
        private static float SkipProgress(List<Card> locals)
        {
            float progress = 0f;
            // A held Esc counts too (as the first local player's), whatever key the game binds Skip to.
            bool esc = Input.GetKey(KeyCode.Escape);
            foreach (Card card in locals)
            {
                if (card.Skip == null && card != locals[0]) continue;
                if (!(card.Skip != null && card.Skip.IsDown()) && !(esc && card == locals[0]))
                {
                    card.SkipArmed = true;
                    card.SkipHeld = 0f;
                    continue;
                }
                if (!card.SkipArmed) continue;
                card.SkipHeld += Time.unscaledDeltaTime;
                progress = Mathf.Max(progress, card.SkipHeld / SkipHoldSeconds);
            }
            return progress;
        }

        private static void HandleInput(Card card, List<Card> cards, List<Seat> seats)
        {
            if (card.Away) return;
            if ((_offerBots || _offerSelf) && PlaceBot(card, cards, seats)) return;

            // The chef-switch button: the game ignores it while the kitchen is frozen, so it is read
            // here by its own up/down edge (not as a press the game might take first).
            bool switchDown = card.Switch != null && card.Switch.IsDown();
            bool switched = switchDown && !card.SwitchWasDown;
            card.SwitchWasDown = switchDown;
            if (switched && card.Seats.Count > 1 && !card.Ready)
            {
                card.Active = (card.Active + 1) % card.Seats.Count;
                // The game's own selection follows, so a camera that follows the selected chef
                // shows the chef being moved, and the level starts with it.
                ChefSwitch.Select(card.Player, Spots.Chef(card.Seats[card.Active].Chef));
                card.PunchAt = Time.unscaledTime;
                PlaySound(GameOneShotAudioTag.UIHighlight);
            }

            if (card.Select.JustPressed() && !card.Ready)
            {
                card.Ready = true;
                card.Waiting = false;
                PlaySound(GameOneShotAudioTag.UISelect);
            }
            if (card.Cancel.JustPressed() && card.Ready)
            {
                card.Ready = false;
                card.Waiting = false;
                PlaySound(GameOneShotAudioTag.UIBack);
            }

            var direction = new Vector2(
                (Pressed(card.Right) ? 1f : 0f) - (Pressed(card.Left) ? 1f : 0f),
                (Pressed(card.Up) ? 1f : 0f) - (Pressed(card.Down) ? 1f : 0f));
            if (card.Ready || direction == Vector2.zero) return;
            Seat seat = card.Seats[Mathf.Clamp(card.Active, 0, card.Seats.Count - 1)];
            bool guest = _sync != null && !_sync.IsHost;
            int from = guest && seat.Pending != 0 ? seat.Pending : seat.Spot;
            int target = NextSpot(seats, seat, from, direction.normalized);
            if (target == 0)
            {
                card.DeniedAt = Time.unscaledTime;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            if (guest)
            {
                // The host moves it (and everyone sees the move together).
                seat.Want = target;
                seat.Counter++;
                seat.Pending = target;
                seat.PendingAt = Time.unscaledTime;
            }
            else TryMove(seats, seat, target);
            card.PunchAt = Time.unscaledTime;
            PlaySound(GameOneShotAudioTag.UIHighlight);
        }

        private static bool Pressed(ILogicalButton button)
        {
            return button != null && button.JustPressed();
        }

        /// <summary>Throws away this player's pending presses (they meant nothing just now).</summary>
        private static void ClaimAll(Card card)
        {
            Discard(card.Left);
            Discard(card.Right);
            Discard(card.Up);
            Discard(card.Down);
            Discard(card.Select);
            Discard(card.Cancel);
            Discard(card.Bots);
            if (card.Switch != null) card.SwitchWasDown = card.Switch.IsDown();
        }

        /// <summary>
        /// Throws away a pending press by reading it (a bare ClaimPressEvent would swallow the next
        /// real press too).
        /// </summary>
        private static void Discard(ILogicalButton button)
        {
            if (button != null) button.JustPressed();
        }

        // --- ChefBots ---------------------------------------------------------------------------

        // ChefBots, found by name (neither mod references the other): a bot on a free spot, for this level only,
        // playing one of the chefs nobody plays (kept by Spares), with no reload; or a bot that plays for a player
        // who is busy, on the player's own chef, until they press any key.
        private static bool _offerBots, _offerSelf;
        private static readonly HashSet<uint> s_keep = new HashSet<uint>();
        private static bool s_botsLooked;
        private static MethodInfo s_botSeats, s_addBot, s_removeBot, s_isLevelBot;
        private static bool s_takeoverLooked;
        private static Type s_takeover;

        /// <summary>How many bots ChefBots could add to this level now (host or offline, co-op kitchen); 0 without ChefBots.</summary>
        private static int BotSeats()
        {
            if (!s_botsLooked)
            {
                s_botsLooked = true;
                Type team = AccessTools.TypeByName("ChefBots.Team");
                s_botSeats = team != null ? AccessTools.Method(team, "LevelSeats") : null;
                s_addBot = team != null ? AccessTools.Method(team, "AddLevelBot") : null;
                s_removeBot = team != null ? AccessTools.Method(team, "RemoveLevelBot") : null;   // older Chef Bots: none
                s_isLevelBot = team != null ? AccessTools.Method(team, "IsLevelBot") : null;
                if (s_addBot == null) s_botSeats = null;
            }
            try { return s_botSeats != null ? (int)s_botSeats.Invoke(null, null) : 0; }
            catch (Exception error) { Plugin.Log.LogWarning("Không hỏi được Chef Bots: " + error); return 0; }
        }

        /// <summary>Host or offline: a bot added on this screen before the level was restarted plays this chef.</summary>
        private static bool IsLevelBot(uint chef)
        {
            try { return s_isLevelBot != null && (bool)s_isLevelBot.Invoke(null, new object[] { chef }); }
            catch (Exception error) { Plugin.Log.LogWarning("Không hỏi được Chef Bots: " + error); return false; }
        }

        /// <summary>Asks (or tells) ChefBots about a bot playing for this player: CanLeave, IsAway or Leave. False without it.</summary>
        private static bool Stand(string call, PlayerInputLookup.Player player)
        {
            if (!s_takeoverLooked)
            {
                s_takeoverLooked = true;
                s_takeover = AccessTools.TypeByName("ChefBots.Takeover");   // older Chef Bots: none
            }
            if (s_takeover == null) return false;
            try { return AccessTools.Method(s_takeover, call).Invoke(null, new object[] { player }) as bool? ?? true; }
            catch (Exception error) { Plugin.Log.LogDebug("Không hỏi được Chef Bots: " + error.Message); return false; }
        }

        /// <summary>
        /// The bot button: the player picks a free spot, a bot added here, or their own spot, with the directions
        /// (starting from the free one nearest their chef) and confirms to put a bot there, take that one out, or have
        /// a bot play for them; Back, or the button again, does nothing. True while this player picks.
        /// </summary>
        private static bool PlaceBot(Card card, List<Card> cards, List<Seat> seats)
        {
            Seat seat = card.Seats[Mathf.Clamp(card.Active, 0, card.Seats.Count - 1)];
            if (Pressed(card.Bots) && !card.Ready)
            {
                if (card.Placing != 0)
                {
                    card.Placing = 0;
                    PlaySound(GameOneShotAudioTag.UIBack);
                }
                else if ((card.Placing = NearestFree(seats, seat)) == 0)
                {
                    card.DeniedAt = Time.unscaledTime;
                    PlaySound(GameOneShotAudioTag.UIBack);
                }
                else
                {
                    card.PunchAt = Time.unscaledTime;
                    PlaySound(GameOneShotAudioTag.UIHighlight);
                }
                return true;
            }
            if (card.Placing == 0) return false;
            if (card.Ready) card.Placing = 0;
            else if (!BotTarget(HolderOf(seats, card.Placing), seat))
            {
                // Someone else took the spot, or the last bot: on to another free spot, never onto a bot or the player's own
                // spot, where the confirm they are about to press would do something else.
                card.Placing = NearestFree(seats, seat);
                if (HolderOf(seats, card.Placing) != null) card.Placing = 0;
                if (card.Placing == 0)
                {
                    card.DeniedAt = Time.unscaledTime;
                    PlaySound(GameOneShotAudioTag.UIBack);
                    ClaimAll(card);
                    return true;
                }
            }
            if (card.Placing == 0) return false;

            if (card.Cancel.JustPressed())
            {
                card.Placing = 0;
                PlaySound(GameOneShotAudioTag.UIBack);
                return true;
            }
            if (card.Select.JustPressed())
            {
                Seat bot = HolderOf(seats, card.Placing);
                if (bot != null && bot.Owner == card)
                {
                    Stand("Leave", card.Player);
                    card.Placing = 0;
                    card.Away = card.Ready = true;
                    PlaySound(GameOneShotAudioTag.UISelect);
                    return true;
                }
                bool done = bot != null ? RemoveBot(bot, cards, seats) : AddBot(card.Placing, cards, seats);
                card.Placing = 0;
                if (!done) card.DeniedAt = Time.unscaledTime;
                PlaySound(done ? GameOneShotAudioTag.UISelect : GameOneShotAudioTag.UIBack);
                return true;
            }
            var direction = new Vector2(
                (Pressed(card.Right) ? 1f : 0f) - (Pressed(card.Left) ? 1f : 0f),
                (Pressed(card.Up) ? 1f : 0f) - (Pressed(card.Down) ? 1f : 0f));
            if (direction == Vector2.zero) return true;
            int target = NextSpot(seats, seat, card.Placing, direction.normalized, true);
            if (target == 0) card.DeniedAt = Time.unscaledTime;
            else
            {
                card.Placing = target;
                card.PunchAt = Time.unscaledTime;
            }
            PlaySound(target == 0 ? GameOneShotAudioTag.UIBack : GameOneShotAudioTag.UIHighlight);
            return true;
        }

        /// <summary>The spot of the seat's team nearest the seat's own that the bot button can pick, a free one before a bot's, else its own; 0: none.</summary>
        private static int NearestFree(List<Seat> seats, Seat seat)
        {
            Spot from = Spots.ByNumber(seat.Spot);
            int best = 0;
            float bestDistance = float.MaxValue;
            foreach (Spot spot in TeamSpots(seat.Team))
            {
                Seat holder = HolderOf(seats, spot.Number);
                if (spot.Number == seat.Spot || !BotTarget(holder, seat) || PickedByOther(seats, seat, spot.Number)) continue;
                float distance = from != null ? (spot.WorldPosition - from.WorldPosition).sqrMagnitude : spot.Number;
                if (holder != null) distance += 1e6f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = spot.Number;
                }
            }
            return best == 0 && BotTarget(seat, seat) ? seat.Spot : best;
        }

        /// <summary>What the bot button can pick for this seat's player: a free spot while a bot can be added, a bot added
        /// on this screen, or their own spot (a bot plays for them).</summary>
        private static bool BotTarget(Seat holder, Seat seat)
        {
            if (holder == null) return _offerBots && Spares.Free > 0 && BotSeats() > 0;
            return holder.Owner.Removable || (holder.Owner == seat.Owner && Stand("CanLeave", seat.Owner.Player));
        }

        /// <summary>Another player here is picking this spot with their bot button: two confirms on it would add a bot and take it out again.</summary>
        private static bool PickedByOther(List<Seat> seats, Seat seat, int spot)
        {
            return seats.Exists(delegate(Seat s) { return s.Owner != seat.Owner && s.Owner.Placing == spot; });
        }

        private static int RemovableBots(List<Card> cards)
        {
            return cards.FindAll(delegate(Card c) { return c.Removable; }).Count;
        }

        /// <summary>Host or offline: a bot added on this screen leaves; its chef is kept again (hidden) for the next one.</summary>
        private static bool RemoveBot(Seat seat, List<Card> cards, List<Seat> seats)
        {
            bool removed = false;
            try
            {
                removed = s_removeBot != null && (bool)s_removeBot.Invoke(null, new object[] { seat.Chef });
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Chef Bots không bỏ được đầu bếp máy: " + error);
            }
            if (!removed) return false;
            seats.Remove(seat);
            cards.Remove(seat.Owner);
            Spares.Return(seat.Chef);
            Plugin.Log.LogInfo("Bỏ " + seat.Owner.Name + " ở chỗ " + seat.Spot + ".");
            return true;
        }

        /// <summary>Host or offline: ChefBots adds a bot playing a kept chef, which goes on this spot.</summary>
        private static bool AddBot(int spot, List<Card> cards, List<Seat> seats)
        {
            uint chef = Spares.Take();
            User user = null;
            try
            {
                if (chef != 0 && BotSeats() > 0) user = s_addBot.Invoke(null, new object[] { chef }) as User;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Chef Bots không thêm được đầu bếp máy: " + error);
            }
            if (user == null)
            {
                Spares.Return(chef);
                return false;
            }
            Seat seat = AddBotCard(cards, seats, user, chef);
            seat.Owner.Removable = s_removeBot != null;
            seat.Spot = spot;
            seat.Applied = 0;   // put on the spot even if it is the chef's own (the preview may have moved it)
            Plugin.Log.LogInfo("Thêm " + user.DisplayName + " ở chỗ " + spot + ".");
            return true;
        }

        /// <summary>Guests (and the host, which already has it): a bot added on the screen, found in this PC's players;
        /// a bot no longer there (taken out again) goes.</summary>
        private static void FindNewBots(List<Card> cards, List<Seat> seats)
        {
            // The host's own list changes at once; the copy every PC keeps, a moment later.
            FastList<User> now = _sync == null || _sync.IsHost ? ServerUserSystem.m_Users : ClientUserSystem.m_Users;
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                Card card = cards[i];
                if (!card.Bot || card.Seats.Count == 0) continue;
                bool there = false;
                for (int u = 0; u < now.Count && !there; u++) there = now._items[u].EntityID == card.Seats[0].Chef;
                if (there) continue;
                cards.RemoveAt(i);
                seats.Remove(card.Seats[0]);
                Spares.Return(card.Seats[0].Chef);
            }
            FastList<User> users = ClientUserSystem.m_Users;
            for (int i = 0; users != null && i < users.Count; i++)
            {
                User user = users._items[i];
                uint chef = user.EntityID;
                if (user.Engagement < EngagementSlot.Count || chef == 0 || Spots.ByEntity(chef) == null || Spots.Chef(chef) == null) continue;
                if (seats.Exists(delegate(Seat s) { return s.Chef == chef; })) continue;
                AddBotCard(cards, seats, user, chef);
            }
        }

        /// <summary>A bot's card: ready from the start, on the spot its chef was placed on until moved.</summary>
        private static Seat AddBotCard(List<Card> cards, List<Seat> seats, User user, uint chef)
        {
            AvatarDirectoryData directory = GameUtils.GetAvatarDirectoryData();
            var card = new Card
            {
                Bot = true, Ready = true, Shown = SlotSync.SeatState.Ready, Key = "B" + chef,
                Name = string.IsNullOrEmpty(user.DisplayName) ? Lang.T("BOT", "MÁY") : user.DisplayName.Trim(),
                Colour = directory != null && directory.Colours != null && user.Colour < directory.Colours.Length ? directory.Colours[user.Colour] : null,
            };
            card.Arrows = SlotView.ArrowColourOf(card.Colour, card.Player);
            Spot spot = Spots.ByEntity(chef);
            var seat = new Seat { Chef = chef, Lobby = spot.Number, Spot = spot.Number, Applied = spot.Number, Team = spot.Team, Owner = card, Told = SlotSync.SeatState.Ready };
            card.Seats.Add(seat);
            cards.Add(card);
            seats.Add(seat);
            return seat;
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

        // --- drawing ----------------------------------------------------------------------------

        private static void Render(List<Card> cards, List<Seat> seats, bool everyoneReady, bool waitingForHost)
        {
            if (_view == null) return;
            int counted = 0, ready = 0;
            Card placing = null;
            foreach (Card card in cards)
            {
                // with several placing, the legend and the preview follow the one who moved last
                if (card.Local && !card.Ready && card.Placing != 0 && (placing == null || card.PunchAt > placing.PunchAt)) placing = card;
                if (card.Bot) continue;   // always ready: the count is of the people
                if (StatusOf(card) != SlotView.Status.NoMod) counted++;
                if (card.Ready) ready++;
            }
            int placingTeam = placing != null ? placing.Seats[Mathf.Clamp(placing.Active, 0, placing.Seats.Count - 1)].Team : -1;

            var markers = new List<SlotView.MarkerInfo>();
            foreach (Spot spot in Spots.All)
            {
                var marker = new SlotView.MarkerInfo { Number = spot.Number, World = spot.WorldPosition, Arrows = -1, PunchAt = -10f, DeniedAt = -10f };
                Seat holder = HolderOf(seats, spot.Number);
                if (holder != null)
                {
                    Card owner = holder.Owner;
                    marker.Label = owner.Seats.Count > 1 ? owner.Name + " " + (owner.Seats.IndexOf(holder) + 1) : owner.Name;
                    marker.Colour = owner.Colour;
                    marker.Status = StatusOf(owner);
                }
                else if (placing != null && spot.Team == placingTeam && BotTarget(null, null)) marker.BotSpot = true;
                // The spot each of this PC's choosing players is moving (or, online, has asked the host for).
                foreach (Card card in cards)
                {
                    if (!card.Local || card.Ready) continue;
                    Seat active = card.Seats[Mathf.Clamp(card.Active, 0, card.Seats.Count - 1)];
                    int at = card.Placing != 0 ? card.Placing : active.Pending != 0 ? active.Pending : active.Spot;
                    if (at != spot.Number) continue;
                    marker.BotSpot = card.Placing != 0;
                    marker.BotSelf = card.Placing != 0 && holder != null && holder.Owner == card;
                    marker.Arrows = card.Arrows;
                    marker.Asked = card.Placing == 0 && active.Pending != 0 && active.Pending != active.Spot;
                    marker.PunchAt = card.PunchAt;
                    marker.DeniedAt = card.DeniedAt;
                }
                markers.Add(marker);
            }

            string tag = waitingForHost
                ? Lang.T("WAITING FOR HOST...", "ĐANG CHỜ CHỦ PHÒNG...")
                : Lang.F("{0}/{1} READY", "{0}/{1} SẴN SÀNG", ready, counted);
            _view.Render(markers, tag, everyoneReady);
            if (!_offerBots && !_offerSelf) return;
            Seat picked = placing != null ? HolderOf(seats, placing.Placing) : null;
            bool onSelf = picked != null && picked.Owner == placing, onBot = picked != null && !onSelf;
            _view.ShowBots(_offerBots ? Mathf.Min(Spares.Free, BotSeats()) : 0, RemovableBots(cards), placing != null, onBot, onSelf, _offerSelf);
            if (!_offerBots) return;
            try
            {
                Spares.Preview(placing != null && picked == null ? Spots.ByNumber(placing.Placing) : null);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không hiện được đầu bếp máy xem trước: " + error.Message);
            }
        }

        private static SlotView.Status StatusOf(Card card)
        {
            if (card.Bot) return SlotView.Status.Bot;
            if (card.Away) return SlotView.Status.Away;
            if (card.Local)
                return card.Ready ? (card.Waiting ? SlotView.Status.Waiting : SlotView.Status.Ready) : SlotView.Status.None;
            switch (card.Shown)
            {
                case SlotSync.SeatState.Ready: return SlotView.Status.Ready;
                case SlotSync.SeatState.Loading: return SlotView.Status.Loading;
                case SlotSync.SeatState.NoMod: return SlotView.Status.NoMod;
                default: return SlotView.Status.Choosing;
            }
        }

        // --- closing ----------------------------------------------------------------------------

        /// <summary>The spots are final: the chefs stand on them, other mods are told, the picks are kept for a restart.</summary>
        private static void Finish(List<Seat> seats, bool skipped)
        {
            ApplyMoves(seats);
            Dictionary<uint, int> assignment = Assignment(seats);
            SetShared(assignment);
            RememberPicks(seats, skipped);
            var text = new StringBuilder();
            foreach (Seat seat in seats)
            {
                if (text.Length > 0) text.Append(", ");
                text.Append(seat.Owner.Name).Append(": ").Append(seat.Lobby).Append("->").Append(seat.Spot);
            }
            Plugin.Log.LogInfo("Chỗ đứng: " + text);
            foreach (uint chef in assignment.Keys) s_keep.Add(chef);
            Close();
        }

        private static void SetShared(Dictionary<uint, int> assignment)
        {
            try
            {
                AppDomain.CurrentDomain.SetData(SlotsKey, assignment);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không ghi được chỗ đứng cho mod khác: " + error.Message);
            }
        }

        private static void Close()
        {
            _sync = null;
            if (_view != null) _view.Close();
            _view = null;
            _open = false;
        }
    }
}
