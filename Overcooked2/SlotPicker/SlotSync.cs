using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;

namespace SlotPicker
{
    /// <summary>
    /// Online play: the host owns who stands where, and everyone else follows it. It needs no network
    /// message of its own: like ChefSkills' SkillSync it uses Steam lobby data, a key/value store
    /// Steam keeps per lobby (and per lobby member) and sends to everyone in it; the game never reads it.
    ///
    /// Each PC writes into its own lobby member data <c>slotpicker</c>:
    /// "1|round|chef.ready.want.counter;..." with one entry per seat (chef) its players play. A seat
    /// "wants" a spot each time its player moves it; the counter makes a repeat press count again.
    /// Round 0 means "has the mod, no screen open". A PC with the mod off writes nothing, which counts
    /// as not having it.
    ///
    /// The host applies the requests in the order it reads them (trade rule A, never moving a seat
    /// whose player has confirmed), and writes the result into the lobby data <c>slotpicker.state</c>:
    /// "1|round|phase|scene|chef:spot:state,...". Every PC moves the chefs whenever it changes, and
    /// the screen closes everywhere when the host writes phase Go (everyone ready) or Skip. A new
    /// round number is written each time the host's screen opens, so the last level's data is never
    /// read as this level's.
    /// </summary>
    internal sealed class SlotSync
    {
        internal enum Phase { Picking = 0, Go = 1, Skip = 2 }

        /// <summary>A seat as the host shows it to everyone.</summary>
        internal enum SeatState { Choosing = 0, Ready = 1, Loading = 2, NoMod = 3 }

        /// <summary>One seat of a PC's players, as that PC writes it for the host.</summary>
        internal struct Request
        {
            public uint Chef;
            public bool Ready;
            public int Want;
            public int Counter;
        }

        /// <summary>Another PC in the lobby, as the host reads it.</summary>
        internal sealed class Member
        {
            public CSteamID Id;
            public bool HasMod;
            public int Round;
            public readonly List<Request> Requests = new List<Request>();
        }

        /// <summary>The host's word on this round.</summary>
        internal sealed class State
        {
            public int Round;
            public Phase Phase;
            public string Scene;
            public readonly Dictionary<uint, int> Spots = new Dictionary<uint, int>();
            public readonly Dictionary<uint, SeatState> Seats = new Dictionary<uint, SeatState>();
        }

        private const string MemberKey = "slotpicker";
        private const string StateKey = "slotpicker.state";
        private const string Version = "1";
        private const float TickSeconds = 0.5f;

        // A client that has never taken part in a round in this lobby waits this long before it
        // trusts a round the host has already finished: by then a newer one would have been written.
        private const float FinishedRoundTrustSeconds = 5f;

        private static readonly FieldInfo LobbyField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");

        private static int s_lastRound;
        private static CSteamID s_roundLobby;
        private static float s_nextTick;

        private static int LastRound(CSteamID lobby)
        {
            return s_roundLobby == lobby ? s_lastRound : 0;
        }

        private static void Remember(CSteamID lobby, int round)
        {
            s_roundLobby = lobby;
            s_lastRound = round;
        }

        private readonly CSteamID _lobby;
        private readonly CSteamID _self;
        private readonly bool _host;
        private readonly float _startedAt;
        private string _writtenMine;
        private string _writtenState;

        internal int Round { get; private set; }
        internal bool IsHost { get { return _host; } }

        /// <summary>A client still waiting for the host's screen to open this level's round.</summary>
        internal bool WaitingForHost { get { return !_host && Round <= 0; } }

        /// <summary>The lobby is gone (left, or the session ended): nobody left to wait for.</summary>
        internal bool SessionEnded { get; private set; }

        internal CSteamID Self { get { return _self; } }

        private SlotSync(CSteamID lobby, CSteamID self, bool host)
        {
            _lobby = lobby;
            _self = self;
            _host = host;
            _startedAt = Time.unscaledTime;
        }

        /// <summary>
        /// Starts syncing for this level's screen, or null when there's nobody to sync with: offline,
        /// or alone in the lobby. The host opens a new round at once.
        /// </summary>
        internal static SlotSync Begin(Dictionary<uint, int> spots, Dictionary<uint, SeatState> seats)
        {
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (!TryLobby(out coordinator, out lobby)) return null;
                CSteamID self = SteamUser.GetSteamID();
                bool anyoneElse = false;
                foreach (IOnlineMultiplayerSessionUserId member in coordinator.Members())
                {
                    var steam = member as SteamOnlineMultiplayerSessionUserId;
                    if (steam != null && steam.m_steamId != self) anyoneElse = true;
                }
                if (!anyoneElse) return null;

                var sync = new SlotSync(lobby, self, coordinator.IsHost());
                if (sync._host)
                {
                    State last = ReadState(lobby);
                    sync.Round = Math.Max(last != null ? last.Round : 0, LastRound(lobby)) + 1;
                    Remember(lobby, sync.Round);
                    SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, Version + "|" + sync.Round.ToString(CultureInfo.InvariantCulture) + "|");
                    sync.WriteState(Phase.Picking, spots, seats);
                    Plugin.Log.LogInfo("Đồng bộ chọn chỗ: lượt " + sync.Round + " (chủ phòng).");
                }
                else sync.TryJoin();
                return sync;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không đồng bộ được màn chọn chỗ qua phòng Steam: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// Host: plays this level from the lobby spots because not everyone has the mod. A round is
        /// opened and skipped at once, so a screen already open elsewhere closes.
        /// </summary>
        internal static void IgnoreLevel(Dictionary<uint, int> spots)
        {
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (!TryLobby(out coordinator, out lobby) || !coordinator.IsHost()) return;
                State last = ReadState(lobby);
                int round = Math.Max(last != null ? last.Round : 0, LastRound(lobby)) + 1;
                Remember(lobby, round);
                SteamMatchmaking.SetLobbyData(lobby, StateKey, FormatState(round, Phase.Skip, Spots.Scene, spots, null));
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không báo được cho phòng Steam rằng màn này giữ chỗ trong phòng chờ: " + error.Message);
            }
        }

        /// <summary>
        /// Online with other PCs: the names of the players whose PC doesn't have Slot Picker (or has it
        /// turned off). Empty offline, alone, or when everyone has it.
        /// </summary>
        internal static List<string> PlayersWithoutMod()
        {
            var missing = new List<string>();
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (!TryLobby(out coordinator, out lobby)) return missing;
                CSteamID self = SteamUser.GetSteamID();
                IOnlineMultiplayerSessionUserId[] members = coordinator.Members();
                if (members == null) return missing;
                foreach (IOnlineMultiplayerSessionUserId member in members)
                {
                    var steam = member as SteamOnlineMultiplayerSessionUserId;
                    if (steam == null || !steam.m_steamId.IsValid() || steam.m_steamId == self) continue;
                    if (ReadMember(lobby, steam.m_steamId) != null) continue;
                    missing.Add(string.IsNullOrEmpty(member.DisplayName) ? "?" : member.DisplayName);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không kiểm tra được ai trong phòng có Slot Picker: " + error.Message);
            }
            return missing;
        }

        /// <summary>In an online lobby, and not its host (the host decides where everyone stands).</summary>
        internal static bool IsGuest()
        {
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                return TryLobby(out coordinator, out lobby) && !coordinator.IsHost();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The Steam ID of a session user (0 offline or unknown).</summary>
        internal static ulong SteamIdOf(User user)
        {
            if (user == null) return 0;
            var steam = user.SessionId as SteamOnlineMultiplayerSessionUserId;
            return steam != null && steam.m_steamId.IsValid() ? steam.m_steamId.m_SteamID : 0;
        }

        /// <summary>
        /// A client joins the round the host opened for this level: one newer than any it took part
        /// in, for this scene. One the host has already finished is only trusted after a moment when
        /// this PC never took part in a round in this lobby (it may be the last level's).
        /// </summary>
        private void TryJoin()
        {
            if (_host || Round > 0) return;
            State state = ReadState(_lobby);
            if (state == null || state.Round <= 0 || state.Scene != (Spots.Scene ?? "").Replace('|', '_')) return;
            int last = LastRound(_lobby);
            if (state.Round <= last) return;
            if (state.Phase != Phase.Picking && last <= 0 && Time.unscaledTime - _startedAt < FinishedRoundTrustSeconds) return;
            Round = state.Round;
            Remember(_lobby, Round);
            Plugin.Log.LogInfo("Đồng bộ chọn chỗ: lượt " + Round + ".");
        }

        /// <summary>
        /// Client: writes this PC's seats for the round, then reads the host's word on it (null while
        /// the round hasn't been joined).
        /// </summary>
        internal State Exchange(List<Request> mine)
        {
            try
            {
                if (!StillInLobby()) return null;
                TryJoin();
                if (Round <= 0) return null;
                string value = FormatMember(Round, mine);
                if (value != _writtenMine)
                {
                    SteamMatchmaking.SetLobbyMemberData(_lobby, MemberKey, value);
                    _writtenMine = value;
                }
                State state = ReadState(_lobby);
                return state != null && state.Round == Round ? state : null;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không trao đổi được chỗ đứng với chủ phòng: " + error.Message);
                return null;
            }
        }

        /// <summary>Host: every other PC in the lobby and what it wrote.</summary>
        internal List<Member> ReadMembers()
        {
            var members = new List<Member>();
            try
            {
                if (!StillInLobby()) return members;
                int count = SteamMatchmaking.GetNumLobbyMembers(_lobby);
                for (int i = 0; i < count; i++)
                {
                    CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(_lobby, i);
                    if (id == _self) continue;
                    Member member = ReadMember(_lobby, id) ?? new Member();
                    member.Id = id;
                    members.Add(member);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được chỗ đứng người chơi khác muốn: " + error.Message);
            }
            return members;
        }

        /// <summary>Host: writes the round's state (only when it changed).</summary>
        internal void WriteState(Phase phase, Dictionary<uint, int> spots, Dictionary<uint, SeatState> seats)
        {
            if (!_host || Round <= 0) return;
            try
            {
                string value = FormatState(Round, phase, Spots.Scene, spots, seats);
                if (value == _writtenState) return;
                SteamMatchmaking.SetLobbyData(_lobby, StateKey, value);
                _writtenState = value;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không ghi được chỗ đứng vào phòng Steam: " + error.Message);
            }
        }

        private bool StillInLobby()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (TryLobby(out coordinator, out lobby) && lobby == _lobby) return true;
            SessionEnded = true;
            return false;
        }

        /// <summary>
        /// Called every frame by the plugin. While this PC is in an online lobby it tells the lobby
        /// that it has Slot Picker (so the host waits for its players), or that it hasn't when the mod
        /// is turned off.
        /// </summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < s_nextTick) return;
            s_nextTick = Time.unscaledTime + TickSeconds;
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (!TryLobby(out coordinator, out lobby)) return;
                string mine = SteamMatchmaking.GetLobbyMemberData(lobby, SteamUser.GetSteamID(), MemberKey);
                if (!Plugin.Enabled.Value)
                {
                    if (!string.IsNullOrEmpty(mine)) SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, "");
                    return;
                }
                if (string.IsNullOrEmpty(mine) || !mine.StartsWith(Version + "|", StringComparison.Ordinal))
                    SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, Version + "|0|");
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không cập nhật được dữ liệu Slot Picker trong phòng Steam: " + error.Message);
            }
        }

        // --- reading and writing ----------------------------------------------------------------

        private static bool TryLobby(out SteamOnlineMultiplayerSessionCoordinator coordinator, out CSteamID lobby)
        {
            coordinator = null;
            lobby = default(CSteamID);
            if (LobbyField == null || !SteamPlayerManager.Initialized) return false;
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            if (platform == null) return false;
            coordinator = platform.OnlineMultiplayerSessionCoordinator() as SteamOnlineMultiplayerSessionCoordinator;
            if (coordinator == null || coordinator.Members() == null) return false;
            lobby = (CSteamID)LobbyField.GetValue(coordinator);
            return lobby.IsValid() && lobby.IsLobby();
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Number(uint value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryNumber(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static string FormatMember(int round, List<Request> requests)
        {
            var text = new StringBuilder();
            text.Append(Version).Append('|').Append(Number(round)).Append('|');
            for (int i = 0; requests != null && i < requests.Count; i++)
            {
                if (i > 0) text.Append(';');
                Request r = requests[i];
                text.Append(Number(r.Chef)).Append('.').Append(r.Ready ? '1' : '0').Append('.')
                    .Append(Number(r.Want)).Append('.').Append(Number(r.Counter));
            }
            return text.ToString();
        }

        /// <summary>A member's data, or null when it has none (no Slot Picker, or another version).</summary>
        private static Member ReadMember(CSteamID lobby, CSteamID id)
        {
            string value = SteamMatchmaking.GetLobbyMemberData(lobby, id, MemberKey);
            if (string.IsNullOrEmpty(value)) return null;
            string[] parts = value.Split('|');
            int round;
            if (parts.Length < 3 || parts[0] != Version || !TryNumber(parts[1], out round)) return null;
            var member = new Member { Id = id, HasMod = true, Round = round };
            foreach (string item in parts[2].Split(';'))
            {
                string[] fields = item.Split('.');
                uint chef;
                int want, counter;
                if (fields.Length < 4 ||
                    !uint.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out chef) || chef == 0 ||
                    !TryNumber(fields[2], out want) || !TryNumber(fields[3], out counter)) continue;
                member.Requests.Add(new Request { Chef = chef, Ready = fields[1] == "1", Want = want, Counter = counter });
            }
            return member;
        }

        private static string FormatState(int round, Phase phase, string scene, Dictionary<uint, int> spots, Dictionary<uint, SeatState> seats)
        {
            var text = new StringBuilder();
            text.Append(Version).Append('|').Append(Number(round)).Append('|').Append(Number((int)phase)).Append('|')
                .Append((scene ?? "").Replace('|', '_')).Append('|');
            var chefs = new List<uint>(spots.Keys);
            chefs.Sort();
            for (int i = 0; i < chefs.Count; i++)
            {
                if (i > 0) text.Append(',');
                SeatState state;
                if (seats == null || !seats.TryGetValue(chefs[i], out state)) state = SeatState.Ready;
                text.Append(Number(chefs[i])).Append(':').Append(Number(spots[chefs[i]])).Append(':').Append(Number((int)state));
            }
            return text.ToString();
        }

        private static State ReadState(CSteamID lobby)
        {
            string value = SteamMatchmaking.GetLobbyData(lobby, StateKey);
            if (string.IsNullOrEmpty(value)) return null;
            string[] parts = value.Split('|');
            int round, phase;
            if (parts.Length < 5 || parts[0] != Version || !TryNumber(parts[1], out round) ||
                !TryNumber(parts[2], out phase) || phase < 0 || phase > (int)Phase.Skip) return null;
            var state = new State { Round = round, Phase = (Phase)phase, Scene = parts[3] };
            foreach (string item in parts[4].Split(','))
            {
                string[] fields = item.Split(':');
                uint chef;
                int spot, seat;
                if (fields.Length < 3 ||
                    !uint.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out chef) ||
                    !TryNumber(fields[1], out spot) || !TryNumber(fields[2], out seat)) continue;
                state.Spots[chef] = spot;
                state.Seats[chef] = seat >= 0 && seat <= (int)SeatState.NoMod ? (SeatState)seat : SeatState.Loading;
            }
            return state;
        }
    }
}
