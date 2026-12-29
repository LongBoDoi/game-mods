using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace SlotPicker
{
    /// <summary>
    /// Online play: the host owns who stands where, and everyone else follows it.
    ///
    /// The messages ride the game's own connection (as EmoteSync's do), marked with
    /// <see cref="Prefix"/> and taken out before the game reads them, so a move reaches the other
    /// PCs in one ping, in order with the game's own messages:
    ///   seats  guest → host  "2|round|chef.ready.want.counter;..." one entry per seat its players
    ///                        play; a seat "wants" a spot each time its player moves it, and the
    ///                        counter makes a repeat press count again.
    ///   state  host → guests "2|round|rev|phase|scene|chef:spot:state,..." (phase 0 picking,
    ///                        1 go, 2 skip); rev grows with every change.
    ///   resync guest → host  "chef": the guest has paused that chef's position sync and wants the
    ///                        host's exact position for it (see <see cref="Resync"/>).
    /// Both repeat every second while unchanged. The state is also kept in the lobby data
    /// <c>slotpicker.state</c>, so a guest still loading when the host finished finds it; the
    /// higher (round, rev) wins. Each PC says it has this version in its lobby member data
    /// <c>slotpicker</c> = "2|0|"; a PC with the mod off writes nothing, which counts as not having
    /// it, and nothing is sent over the game's connection to a PC that can't read it.
    /// </summary>
    internal sealed class SlotSync
    {
        internal enum Phase { Picking = 0, Go = 1, Skip = 2 }

        /// <summary>A seat as the host shows it to everyone.</summary>
        internal enum SeatState { Choosing = 0, Ready = 1, Loading = 2, NoMod = 3 }

        /// <summary>One seat of a PC's players, as that PC sends it to the host.</summary>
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
            public int Rev;
            public Phase Phase;
            public string Scene;
            public readonly Dictionary<uint, int> Spots = new Dictionary<uint, int>();
            public readonly Dictionary<uint, SeatState> Seats = new Dictionary<uint, SeatState>();
        }

        private const string MemberKey = "slotpicker";
        private const string StateKey = "slotpicker.state";
        // 2: messages over the game's connection, state with a rev.
        private const string Version = "2";
        private const float TickSeconds = 0.5f;
        private const float RepeatSeconds = 1f;

        private const byte SeatsKind = 1, StateKind = 2, ResyncKind = 3;
        private static readonly byte[] Prefix = { 0x00, 0xFF, (byte)'S', (byte)'L', (byte)'P' };

        // A client that has never taken part in a round in this lobby waits this long before it
        // trusts a round the host has already finished: by then a newer one would have been written.
        private const float FinishedRoundTrustSeconds = 5f;

        private static readonly FieldInfo LobbyField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        private static readonly FieldInfo TransportField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_transportCoordinator");

        private static int s_lastRound;
        private static CSteamID s_roundLobby;
        private static float s_nextTick;

        // What came over the game's connection: each guest's seats (host), the host's state (guest).
        private static readonly Dictionary<ulong, string> s_seats = new Dictionary<ulong, string>();
        private static string s_state;
        private static CSteamID s_stateLobby;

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
        private string _sentSeats;
        private float _sentSeatsAt;
        private string _stateBody;
        private string _stateValue;
        private int _rev;
        private float _sentStateAt;

        internal int Round { get; private set; }
        internal bool IsHost { get { return _host; } }

        /// <summary>A client still waiting for the host's screen to open this level's round.</summary>
        internal bool WaitingForHost { get { return !_host && Round <= 0; } }

        /// <summary>The lobby is gone (left, or the session ended): nobody left to wait for.</summary>
        internal bool SessionEnded { get; private set; }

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
                    sync.Round = NextRound(lobby);
                    sync.WriteState(Phase.Picking, spots, seats);
                    Plugin.Log.LogInfo("Đồng bộ chọn chỗ: lượt " + sync.Round + " (chủ phòng).");
                }
                else sync.TryJoin();
                return sync;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không đồng bộ được màn chọn chỗ: " + error.Message);
                return null;
            }
        }

        private static int NextRound(CSteamID lobby)
        {
            State last = ReadState(lobby);
            int round = Math.Max(last != null ? last.Round : 0, LastRound(lobby)) + 1;
            Remember(lobby, round);
            return round;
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
                string value = FormatState(NextRound(lobby), 1, Phase.Skip, Spots.Scene, spots, null);
                SteamMatchmaking.SetLobbyData(lobby, StateKey, value);
                SendToGuests(lobby, StateKind, value);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không báo được cho phòng Steam rằng màn này giữ chỗ trong phòng chờ: " + error.Message);
            }
        }

        /// <summary>
        /// Online with other PCs: the names of the players whose PC doesn't have this Slot Picker (or
        /// has it turned off). Empty offline, alone, or when everyone has it.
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
                    if (HasMod(lobby, steam.m_steamId)) continue;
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
        /// Client: sends this PC's seats for the round to the host, then reads the host's word on it
        /// (null while the round hasn't been joined).
        /// </summary>
        internal State Exchange(List<Request> mine)
        {
            try
            {
                if (!StillInLobby()) return null;
                TryJoin();
                if (Round <= 0) return null;
                string value = FormatMember(Round, mine);
                if (value != _sentSeats || Time.unscaledTime - _sentSeatsAt >= RepeatSeconds)
                {
                    Send(SteamMatchmaking.GetLobbyOwner(_lobby), SeatsKind, value);
                    _sentSeats = value;
                    _sentSeatsAt = Time.unscaledTime;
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

        /// <summary>Host: every other PC in the lobby and the seats it last sent.</summary>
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
                    string seats;
                    Member member = HasMod(_lobby, id) && s_seats.TryGetValue(id.m_SteamID, out seats) ? ParseMember(seats) : null;
                    if (member == null) member = new Member { HasMod = HasMod(_lobby, id) };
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

        /// <summary>Host: tells everyone the round's state (at once when it changed, else every second).</summary>
        internal void WriteState(Phase phase, Dictionary<uint, int> spots, Dictionary<uint, SeatState> seats)
        {
            if (!_host || Round <= 0) return;
            try
            {
                string body = FormatState(Round, 0, phase, Spots.Scene, spots, seats);
                bool changed = body != _stateBody;
                if (changed)
                {
                    _stateBody = body;
                    _stateValue = FormatState(Round, ++_rev, phase, Spots.Scene, spots, seats);
                    SteamMatchmaking.SetLobbyData(_lobby, StateKey, _stateValue);
                }
                if (!changed && Time.unscaledTime - _sentStateAt < RepeatSeconds) return;
                SendToGuests(_lobby, StateKind, _stateValue);
                _sentStateAt = Time.unscaledTime;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không gửi được chỗ đứng cho các máy khác: " + error.Message);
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
                string want = Plugin.Enabled.Value ? Version + "|0|" : "";
                if (mine != want) SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, want);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không cập nhật được dữ liệu Slot Picker trong phòng Steam: " + error.Message);
            }
        }

        // --- the game's connection --------------------------------------------------------------

        /// <summary>Guest: asks the host for its exact position of a chef this PC has paused.</summary>
        internal static void AskResync(uint chef)
        {
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (TryLobby(out coordinator, out lobby)) Send(SteamMatchmaking.GetLobbyOwner(lobby), ResyncKind, Number(chef));
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không xin được vị trí đầu bếp từ chủ phòng: " + error.Message);
            }
        }

        private static void SendToGuests(CSteamID lobby, byte kind, string text)
        {
            CSteamID self = SteamUser.GetSteamID();
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (id != self && HasMod(lobby, id)) Send(id, kind, text);
            }
        }

        private static void Send(CSteamID to, byte kind, string text)
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!to.IsValid() || !TryLobby(out coordinator, out lobby) || TransportField == null) return;
            var transport = TransportField.GetValue(coordinator) as SteamOnlineMultiplayerSessionTransportCoordinator;
            if (transport == null) return;
            byte[] body = Encoding.UTF8.GetBytes(text ?? "");
            var packet = new byte[Prefix.Length + 1 + body.Length];
            if (packet.Length > OnlineMultiplayerConfig.MaxTransportMessageSize)
            {
                Plugin.Log.LogWarning("Tin chọn chỗ quá dài, không gửi được (" + packet.Length + " byte).");
                return;
            }
            Buffer.BlockCopy(Prefix, 0, packet, 0, Prefix.Length);
            packet[Prefix.Length] = kind;
            Buffer.BlockCopy(body, 0, packet, Prefix.Length + 1, body.Length);
            if (!transport.SendData(to, packet, packet.Length, true))
                Plugin.Log.LogDebug("Không gửi được tin chọn chỗ tới " + to.m_SteamID + ".");
        }

        /// <summary>From the game's OnDataEvent: true when the packet was Slot Picker's and must not reach the game.</summary>
        internal static bool TakeGamePacket(CSteamID sender, byte[] data, int size)
        {
            if (data == null || size < Prefix.Length || size > data.Length) return false;
            for (int i = 0; i < Prefix.Length; i++)
                if (data[i] != Prefix[i]) return false;
            if (size < Prefix.Length + 1) return true;
            try
            {
                SteamOnlineMultiplayerSessionCoordinator coordinator;
                CSteamID lobby;
                if (!TryLobby(out coordinator, out lobby)) return true;
                string text = Encoding.UTF8.GetString(data, Prefix.Length + 1, size - Prefix.Length - 1);
                switch (data[Prefix.Length])
                {
                    case SeatsKind:
                        if (coordinator.IsHost()) s_seats[sender.m_SteamID] = text;
                        break;
                    case StateKind:
                        if (sender == SteamMatchmaking.GetLobbyOwner(lobby))
                        {
                            s_state = text;
                            s_stateLobby = lobby;
                        }
                        break;
                    case ResyncKind:
                        if (coordinator.IsHost()) ResyncFor(coordinator, sender, text);
                        break;
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được tin chọn chỗ: " + error.Message);
            }
            return true;
        }

        /// <summary>Host: sends one guest its exact position of a chef (the game's resume data, as after a teleport).</summary>
        private static void ResyncFor(SteamOnlineMultiplayerSessionCoordinator coordinator, CSteamID sender, string text)
        {
            uint chef;
            if (!uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out chef)) return;
            GameObject go = Spots.Chef(chef);
            ServerWorldObjectSynchroniser sync = go != null ? go.GetComponent<ServerWorldObjectSynchroniser>() : null;
            if (sync == null) return;
            foreach (IOnlineMultiplayerSessionUserId member in coordinator.Members())
            {
                var steam = member as SteamOnlineMultiplayerSessionUserId;
                if (steam == null || steam.m_steamId != sender) continue;
                sync.ResumeClient(member);
                return;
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

        /// <summary>This member runs this Slot Picker version (with it turned on).</summary>
        private static bool HasMod(CSteamID lobby, CSteamID id)
        {
            return ParseMember(SteamMatchmaking.GetLobbyMemberData(lobby, id, MemberKey)) != null;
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

        /// <summary>A member's seats, or null when it isn't this version's.</summary>
        private static Member ParseMember(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            string[] parts = value.Split('|');
            int round;
            if (parts.Length < 3 || parts[0] != Version || !TryNumber(parts[1], out round)) return null;
            var member = new Member { HasMod = true, Round = round };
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

        private static string FormatState(int round, int rev, Phase phase, string scene, Dictionary<uint, int> spots, Dictionary<uint, SeatState> seats)
        {
            var text = new StringBuilder();
            text.Append(Version).Append('|').Append(Number(round)).Append('|').Append(Number(rev)).Append('|')
                .Append(Number((int)phase)).Append('|').Append((scene ?? "").Replace('|', '_')).Append('|');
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

        /// <summary>The host's newest word: from its last message or the lobby data, whichever is newer.</summary>
        private static State ReadState(CSteamID lobby)
        {
            State stored = ParseState(SteamMatchmaking.GetLobbyData(lobby, StateKey));
            State sent = s_stateLobby == lobby ? ParseState(s_state) : null;
            if (stored == null) return sent;
            if (sent == null) return stored;
            return sent.Round > stored.Round || (sent.Round == stored.Round && sent.Rev >= stored.Rev) ? sent : stored;
        }

        private static State ParseState(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            string[] parts = value.Split('|');
            int round, rev, phase;
            if (parts.Length < 6 || parts[0] != Version || !TryNumber(parts[1], out round) || !TryNumber(parts[2], out rev) ||
                !TryNumber(parts[3], out phase) || phase < 0 || phase > (int)Phase.Skip) return null;
            var state = new State { Round = round, Rev = rev, Phase = (Phase)phase, Scene = parts[4] };
            foreach (string item in parts[5].Split(','))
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

    /// <summary>Takes Slot Picker's packets out of the game's stream before the game reads them.</summary>
    [HarmonyPatch(typeof(SteamOnlineMultiplayerSessionTransportCoordinator), "OnDataEvent")]
    internal static class SlotSyncDataPatch
    {
        private static bool Prefix(CSteamID fromSteamId, byte[] data, int dataSizeInBytes)
        {
            return !SlotSync.TakeGamePacket(fromSteamId, data, dataSizeInBytes);
        }
    }
}
