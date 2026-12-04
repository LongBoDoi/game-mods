using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Steamworks;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Road's shared state and its votes, host-authoritative:
    /// <list type="bullet">
    /// <item>The host owns <see cref="Save"/> (its file) and <see cref="Session"/>. Every change ends in
    /// <see cref="Commit"/>, which stamps a new revision, sends the whole snapshot to the clients on
    /// RoadNet and writes the small lobby key <c>chefskills.road</c> = <c>"1|rev|mode"</c>.</item>
    /// <item>A client keeps the newest snapshot it got. When the lobby key names a revision it doesn't
    /// have (it joined late, a packet was lost, a scene load), it asks the host again.</item>
    /// <item>Votes: each player's cursor and confirmed option for the current prompt, keyed by voter
    /// key (RoadPlayers). Clients send theirs to the host, which checks the key belongs to the sender,
    /// keeps them, sends them all back (Presence), and decides when the prompt's voters agree.</item>
    /// </list>
    /// Offline (or Steam not running) everything stays on this machine and the same code runs.
    /// </summary>
    internal static class RoadSync
    {
        internal const string LobbyKey = "chefskills.road";
        internal const int NoVote = int.MinValue;
        private const int Protocol = 1;
        private const float TickSeconds = 0.5f;
        private const float RequestSeconds = 2f;

        /// <summary>A player's place on the current prompt: the option under their cursor (index), and the
        /// option code they confirmed (<see cref="NoVote"/> for none).</summary>
        internal struct Vote
        {
            public int Cursor;
            public int Confirmed;
        }

        /// <summary>Host: its save file. Client: the host's, from the last snapshot.</summary>
        internal static RoadSave Save = RoadStore.New();

        internal static RoadSession Session = new RoadSession();

        /// <summary>The revision of the state this machine holds (host: the last committed).</summary>
        internal static int Rev;

        /// <summary>Goes up whenever the lobby, its owner or this machine's role changes: contexts handled before are someone else's.</summary>
        internal static int Epoch;

        /// <summary>Every machine: after a snapshot was applied (or committed) and when votes changed.</summary>
        internal static event Action Changed;

        /// <summary>Host: the prompt's voters agreed. Option code, and the prompt's voter ("" = everyone agreed).</summary>
        internal static event Action<int, string> Decided;

        private static RoadSave s_own;
        private static bool s_hostRole = true;
        private static ulong s_lobby, s_owner;
        private static string s_lastJson;
        private static int s_applied;
        private static float s_nextTick, s_requestAt = -10f;
        private static string s_lobbyWritten;
        private static bool s_presenceDirty;
        private static int s_voteSeq;
        private static readonly Dictionary<string, Vote> s_votes = new Dictionary<string, Vote>();
        // This machine's own cursors, shown at once instead of after a trip to the host.
        private static readonly Dictionary<string, int> s_localCursor = new Dictionary<string, int>();
        private static readonly Dictionary<ulong, float> s_answeredAt = new Dictionary<ulong, float>();
        private static int s_lobbyFrame = -1, s_lobbyMode = -1, s_lobbyRev;

        /// <summary>From Plugin.Awake: loads the save and registers the RoadNet handlers.</summary>
        internal static void Init()
        {
            RoadNet.Register(RoadNet.Snapshot, OnSnapshot);
            RoadNet.Register(RoadNet.Presence, OnPresence);
            RoadNet.Register(RoadNet.Request, OnRequest);
            RoadNet.Register(RoadNet.Vote, OnVote);
            RoadNet.Register(RoadNet.Cursor, OnCursor);
            s_own = RoadStore.Load();
            Save = s_own;
            Session = new RoadSession();
            Rev = 1;
            s_hostRole = true;
        }

        // ---- host -------------------------------------------------------------------------------

        /// <summary>
        /// Host: publishes the current Save and Session as a new revision (persist: also writes the
        /// file). Clears the votes when the prompt is a new one.
        /// </summary>
        internal static void Commit(bool persist)
        {
            CheckLobby();
            if (!RoadMode.IsHost)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: máy khách không lưu trạng thái (Commit bỏ qua).");
                return;
            }
            Save = RoadDataFix.Save(Save);
            s_own = Save;
            Session = RoadDataFix.Session(Session);
            Session.mode = (int)RoadMode.Configured;
            Rev++;
            s_applied = Rev;
            if (persist) RoadStore.Write(Save);
            s_lastJson = Serialize();
            RoadNet.ToClients(RoadNet.Snapshot, s_lastJson);
            WriteLobbyKey();
            if (Session.prompt.seq != s_voteSeq) NewPrompt(Session.prompt.seq);
            RaiseChanged();
        }

        private static string Serialize()
        {
            return JsonUtility.ToJson(new RoadSnapshot { protocol = Protocol, rev = Rev, save = Save, session = Session });
        }

        private static void WriteLobbyKey()
        {
            CSteamID lobby;
            bool host;
            if (!SkillSync.TryGetLobby(out lobby, out host) || !host) return;
            string value = "1|" + Rev.ToString(CultureInfo.InvariantCulture) + "|" +
                ((int)RoadMode.Configured).ToString(CultureInfo.InvariantCulture);
            if (value == s_lobbyWritten && SteamMatchmaking.GetLobbyData(lobby, LobbyKey) == value) return;
            SteamMatchmaking.SetLobbyData(lobby, LobbyKey, value);
            s_lobbyWritten = value;
        }

        private static void OnRequest(CSteamID from, string text)
        {
            CheckLobby();
            if (!RoadMode.IsHost) return;
            // A client asks at most every 2 s; more than that is not worth a full snapshot each.
            float at;
            if (s_answeredAt.TryGetValue(from.m_SteamID, out at) && Time.unscaledTime - at < 0.5f && Time.unscaledTime >= at) return;
            s_answeredAt[from.m_SteamID] = Time.unscaledTime;
            if (s_lastJson == null) s_lastJson = Serialize();
            RoadNet.SendTo(from, RoadNet.Snapshot, s_lastJson);
            RoadNet.SendTo(from, RoadNet.Presence, FormatPresence());
        }

        private static void OnCursor(CSteamID from, string text)
        {
            CheckLobby();
            if (!RoadMode.IsHost) return;
            int seq, value;
            string key;
            if (!ParseVote(text, out seq, out key, out value) || seq != Session.prompt.seq || !Allowed(from, key)) return;
            Vote vote = StoredVote(key);
            if (vote.Cursor == value) return;
            vote.Cursor = value;
            s_votes[key] = vote;
            s_presenceDirty = true;
            RaiseChanged();
        }

        private static void OnVote(CSteamID from, string text)
        {
            CheckLobby();
            if (!RoadMode.IsHost) return;
            int seq, option;
            string key;
            if (!ParseVote(text, out seq, out key, out option) || seq != Session.prompt.seq || !Allowed(from, key)) return;
            RoadPrompt prompt = Session.prompt;
            if (option != NoVote)
            {
                bool mayVote = string.IsNullOrEmpty(prompt.voter) ? Voters().Contains(key) : prompt.voter == key;
                if (!mayVote || !prompt.options.Contains(option)) return;
            }
            Vote vote = StoredVote(key);
            if (vote.Confirmed == option) return;
            vote.Confirmed = option;
            s_votes[key] = vote;
            s_presenceDirty = true;
            RaiseChanged();
            TryDecide();
        }

        /// <summary>The sender may speak for this key: a player of this session on the sender's machine.</summary>
        private static bool Allowed(CSteamID from, string key)
        {
            string machine = RoadPlayers.MachineOf(key);
            if (machine == null) return false;
            RoadVoter voter = RoadPlayers.Find(key);
            if (voter == null) return false;
            if (from == RoadNet.Self()) return voter.Local;
            return !voter.Local && machine == from.m_SteamID.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Host: decides the prompt when its voter (or every voter, on the same option) confirmed.</summary>
        private static void TryDecide()
        {
            RoadPrompt prompt = Session.prompt;
            if (prompt == null || prompt.kind == (int)PromptKind.None || prompt.options == null || prompt.options.Count == 0) return;
            string voter = prompt.voter ?? "";
            int option = NoVote;
            Vote vote;
            if (voter.Length > 0)
            {
                if (!s_votes.TryGetValue(voter, out vote) || !prompt.options.Contains(vote.Confirmed)) return;
                option = vote.Confirmed;
            }
            else
            {
                IList<string> keys = Voters();
                if (keys.Count == 0) return;
                foreach (string key in keys)
                {
                    if (!s_votes.TryGetValue(key, out vote) || !prompt.options.Contains(vote.Confirmed)) return;
                    if (option == NoVote) option = vote.Confirmed;
                    else if (vote.Confirmed != option) return;
                }
            }
            DecideNow(option, voter);
        }

        /// <summary>
        /// Host only: decides the current prompt with <paramref name="option"/> as if every voter it needs had
        /// confirmed it (the host's "hold Skip to decide"). Ignored when the option isn't one of the prompt's.
        /// </summary>
        internal static void Force(int option)
        {
            CheckLobby();
            if (!RoadMode.IsHost) return;
            RoadPrompt prompt = Session.prompt;
            if (prompt == null || prompt.kind == (int)PromptKind.None || prompt.options == null || !prompt.options.Contains(option)) return;
            DecideNow(option, prompt.voter ?? "");
        }

        private static void DecideNow(int option, string voter)
        {
            // Cursors stay (a Pantry may keep the same prompt); confirmations are used up.
            var keep = new List<string>(s_votes.Keys);
            foreach (string key in keep)
            {
                Vote cleared = s_votes[key];
                cleared.Confirmed = NoVote;
                s_votes[key] = cleared;
            }
            s_presenceDirty = true;
            RaiseChanged();
            Action<int, string> decided = Decided;
            if (decided == null) return;
            foreach (Action<int, string> handler in decided.GetInvocationList())
            {
                try
                {
                    handler(option, voter);
                }
                catch (Exception error)
                {
                    SpecialRuntime.Fail("Road.Decided", error);
                }
            }
        }

        private static string FormatPresence()
        {
            var text = new StringBuilder();
            text.Append(s_voteSeq.ToString(CultureInfo.InvariantCulture)).Append('|');
            bool first = true;
            foreach (KeyValuePair<string, Vote> pair in s_votes)
            {
                if (!first) text.Append(';');
                first = false;
                text.Append(pair.Key).Append('=').Append(pair.Value.Cursor.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(pair.Value.Confirmed.ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        // ---- client -----------------------------------------------------------------------------

        private static void OnSnapshot(CSteamID from, string json)
        {
            CheckLobby();
            if (RoadMode.IsHost) return;
            RoadSnapshot snapshot;
            try
            {
                snapshot = JsonUtility.FromJson<RoadSnapshot>(json);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Con đường đầu bếp: ảnh chụp trạng thái hỏng: " + error.Message);
                return;
            }
            if (snapshot == null || snapshot.protocol != Protocol) return;
            ReadLobbyKey();
            // Older revisions are stale, unless the lobby itself names this one (the host started over).
            if (snapshot.rev <= s_applied && !(snapshot.rev == s_lobbyRev && snapshot.rev != s_applied)) return;
            s_applied = snapshot.rev;
            Rev = snapshot.rev;
            Save = RoadDataFix.Save(snapshot.save);
            Session = RoadDataFix.Session(snapshot.session);
            if (Session.prompt.seq != s_voteSeq) NewPrompt(Session.prompt.seq);
            RaiseChanged();
        }

        private static void OnPresence(CSteamID from, string text)
        {
            CheckLobby();
            if (RoadMode.IsHost || string.IsNullOrEmpty(text)) return;
            int bar = text.IndexOf('|');
            int seq;
            if (bar < 0 || !int.TryParse(text.Substring(0, bar), NumberStyles.Integer, CultureInfo.InvariantCulture, out seq)) return;
            if (seq != Session.prompt.seq) return;
            s_votes.Clear();
            foreach (string entry in text.Substring(bar + 1).Split(';'))
            {
                int equals = entry.IndexOf('=');
                if (equals <= 0) continue;
                string key = entry.Substring(0, equals);
                string[] values = entry.Substring(equals + 1).Split(':');
                int cursor, confirmed;
                if (values.Length != 2 || RoadPlayers.MachineOf(key) == null ||
                    !int.TryParse(values[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out cursor) ||
                    !int.TryParse(values[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out confirmed))
                    continue;
                s_votes[key] = new Vote { Cursor = cursor, Confirmed = confirmed };
            }
            RaiseChanged();
        }

        // ---- every machine ----------------------------------------------------------------------

        /// <summary>Moves a local player's cursor on the current prompt (shown here at once, then sent to the host).</summary>
        internal static void Move(string key, int cursor)
        {
            if (string.IsNullOrEmpty(key)) return;
            int old;
            if (s_localCursor.TryGetValue(key, out old) && old == cursor) return;
            s_localCursor[key] = cursor;
            RaiseChanged();
            RoadNet.ToHost(RoadNet.Cursor, FormatVote(key, cursor));
        }

        /// <summary>Confirms an option code for a local player (<see cref="NoVote"/> takes it back).</summary>
        internal static void Confirm(string key, int option)
        {
            if (string.IsNullOrEmpty(key)) return;
            RoadNet.ToHost(RoadNet.Vote, FormatVote(key, option));
        }

        /// <summary>A player's cursor and confirmation on the current prompt.</summary>
        internal static Vote VoteOf(string key)
        {
            Vote vote = StoredVote(key);
            int cursor;
            if (key != null && s_localCursor.TryGetValue(key, out cursor)) vote.Cursor = cursor;
            return vote;
        }

        /// <summary>Who must confirm the current prompt: its one voter, or every player of the session.</summary>
        internal static IList<string> Voters()
        {
            var keys = new List<string>();
            RoadPrompt prompt = Session != null ? Session.prompt : null;
            if (prompt != null && !string.IsNullOrEmpty(prompt.voter))
            {
                keys.Add(prompt.voter);
                return keys;
            }
            foreach (RoadVoter voter in RoadPlayers.All()) keys.Add(voter.Key);
            return keys;
        }

        /// <summary>Client: the mode in the host's lobby key (-1 on the host, offline, or before the host wrote it).</summary>
        internal static int LobbyMode
        {
            get
            {
                ReadLobbyKey();
                return s_lobbyMode;
            }
        }

        /// <summary>Every frame from Plugin.Update: sends waiting votes, and twice a second keeps the lobby key
        /// (host) or catches up with the host's revision (client).</summary>
        internal static void Tick()
        {
            try
            {
                if (s_presenceDirty)
                {
                    s_presenceDirty = false;
                    if (RoadMode.IsHost) RoadNet.ToClients(RoadNet.Presence, FormatPresence());
                }
                if (Time.unscaledTime < s_nextTick && s_nextTick - Time.unscaledTime <= TickSeconds) return;
                s_nextTick = Time.unscaledTime + TickSeconds;
                CheckLobby();
                if (RoadMode.IsHost)
                {
                    WriteLobbyKey();
                    try
                    {
                        RoadFlow.SkipAbsentVoter();
                    }
                    catch (Exception error)
                    {
                        SpecialRuntime.Fail("Road.SkipAbsent", error);
                    }
                    // A voter who left may have been the only one missing.
                    TryDecide();
                    return;
                }
                ReadLobbyKey();
                if (s_lobbyRev > 0 && s_lobbyRev != s_applied &&
                    (Time.unscaledTime - s_requestAt > RequestSeconds || Time.unscaledTime < s_requestAt))
                {
                    s_requestAt = Time.unscaledTime;
                    RoadNet.ToHost(RoadNet.Request, "");
                }
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Sync", error);
            }
        }

        // ---- helpers ----------------------------------------------------------------------------

        /// <summary>
        /// Notices a new lobby, a new owner, or this machine becoming host or client: revision tracking
        /// and votes start over, and the state in use switches between this PC's save and the host's.
        /// </summary>
        private static void CheckLobby()
        {
            CSteamID lobby;
            bool host;
            bool online = SkillSync.TryGetLobby(out lobby, out host);
            if (online) RoadNet.Announce(lobby);
            ulong id = online ? lobby.m_SteamID : 0UL;
            ulong owner = online ? SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID : 0UL;
            bool isHost = !online || host;
            bool changed = false;
            if (id != s_lobby || owner != s_owner)
            {
                s_lobby = id;
                s_owner = owner;
                s_applied = 0;
                s_requestAt = -10f;
                s_lobbyWritten = null;
                s_lobbyFrame = -1;
                s_lastJson = null;
                s_answeredAt.Clear();
                s_votes.Clear();
                s_localCursor.Clear();
                if (!isHost)
                {
                    Save = RoadStore.New();
                    Session = new RoadSession();
                    Rev = 0;
                }
                changed = true;
            }
            if (isHost != s_hostRole)
            {
                s_hostRole = isHost;
                s_votes.Clear();
                s_localCursor.Clear();
                s_lastJson = null;
                if (isHost)
                {
                    if (s_own == null) s_own = RoadStore.Load();
                    Save = s_own;
                    Session = new RoadSession();
                    Rev = Math.Max(Rev, 0) + 1;
                    s_applied = Rev;
                }
                else
                {
                    Save = RoadStore.New();
                    Session = new RoadSession();
                    Rev = 0;
                    s_applied = 0;
                }
                changed = true;
            }
            if (changed)
            {
                Epoch++;
                RaiseChanged();
            }
        }

        private static void ReadLobbyKey()
        {
            if (s_lobbyFrame == Time.frameCount) return;
            s_lobbyFrame = Time.frameCount;
            s_lobbyMode = -1;
            s_lobbyRev = 0;
            CSteamID lobby;
            bool host;
            if (!SkillSync.TryGetLobby(out lobby, out host) || host) return;
            string value = SteamMatchmaking.GetLobbyData(lobby, LobbyKey);
            if (string.IsNullOrEmpty(value)) return;
            string[] parts = value.Split('|');
            int rev, mode;
            if (parts.Length < 3 || parts[0] != "1" ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out rev) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out mode))
                return;
            s_lobbyRev = rev;
            s_lobbyMode = mode;
        }

        private static void NewPrompt(int seq)
        {
            s_voteSeq = seq;
            s_votes.Clear();
            s_localCursor.Clear();
            s_presenceDirty = true;
        }

        private static Vote StoredVote(string key)
        {
            Vote vote;
            if (key == null || !s_votes.TryGetValue(key, out vote)) vote = new Vote { Cursor = 0, Confirmed = NoVote };
            return vote;
        }

        private static string FormatVote(string key, int value)
        {
            int seq = Session != null && Session.prompt != null ? Session.prompt.seq : 0;
            return seq.ToString(CultureInfo.InvariantCulture) + "|" + key + "|" + value.ToString(CultureInfo.InvariantCulture);
        }

        private static bool ParseVote(string text, out int seq, out string key, out int value)
        {
            seq = 0;
            value = 0;
            key = null;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split('|');
            if (parts.Length != 3) return false;
            key = parts[1];
            return int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out seq) &&
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) &&
                RoadPlayers.MachineOf(key) != null;
        }

        private static void RaiseChanged()
        {
            Action changed = Changed;
            if (changed == null) return;
            foreach (Action handler in changed.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch (Exception error)
                {
                    SpecialRuntime.Fail("Road.Changed", error);
                }
            }
        }
    }
}
