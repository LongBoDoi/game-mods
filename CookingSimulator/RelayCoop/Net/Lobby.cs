using System;
using CS.GUI;
using Steamworks;

namespace RelayCoop
{
    // Steam matchmaking around a session: a friends-only lobby that carries the host's SteamID (its owner),
    // invites, "Join game" from the friends list, and +connect_lobby on the command line.
    public static class Lobby
    {
        public static CSteamID CurrentLobby { get; private set; } = CSteamID.Nil;
        public static string BusyText { get; private set; } = "";    // what is in progress, "" when idle
        public static bool Busy => BusyText.Length > 0 && pendingJoin == 0;   // a join waiting for the main menu does not block the panel
        public static string LastError { get; private set; } = "";
        public static bool SteamReady => CallbackDispatcher.IsInitialized;

        private static CallResult<LobbyCreated_t> createResult;
        private static CallResult<LobbyEnter_t> enterResult;
        private static Callback<GameLobbyJoinRequested_t> joinRequestCb;
        private static Callback<GameRichPresenceJoinRequested_t> presenceJoinCb;
        private static ulong pendingJoin;   // waits for Steam and the main menu
        private static int op;              // bumped by Leave so late Steam results from an abandoned attempt are dropped
        private static bool presenceSet;

        // ------------------------------------------------------------------ public API

        public static void HostOnline()
        {
            if (!Ready("host")) return;
            Leave();
            Session.Leave("hosting online");
            int my = ++op;
            BusyText = "Creating a Steam lobby...";
            LastError = "";
            var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Plugin.MaxPlayers.Value);
            if (call == SteamAPICall_t.Invalid) { BusyText = ""; LastError = "Steam could not create a lobby (offline?)."; return; }
            createResult.Set(call,
                (r, ioFail) => Safe("LobbyCreated", () => OnCreated(r, ioFail, my)));
        }

        public static void InviteFriends()
        {
            if (CurrentLobby == CSteamID.Nil) { LastError = "Host online first, then invite."; return; }
            SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
        }

        public static void Join(CSteamID lobby) => Join(lobby.m_SteamID);

        // Waits for Steam and the main menu, so it is safe from an invite at startup or while in a kitchen.
        public static void Join(ulong lobbyId)
        {
            if (!new CSteamID(lobbyId).IsValid()) { LastError = $"{lobbyId} is not a Steam lobby id"; return; }
            if (Session.Active && CurrentLobby.m_SteamID == lobbyId) return;
            LastError = "";
            pendingJoin = lobbyId;
            BusyText = "Joining a friend (waiting for the main menu)...";
            TryPendingJoin();
        }

        public static void HostDirect()
        {
            Session.Leave("hosting directly");
            Leave();
            LastError = Session.Host(new TcpTransport()) ? "" : Session.Status;
        }

        public static void JoinDirect(string address)
        {
            Session.Leave("joining directly");
            Leave();
            LastError = Session.Join(new TcpTransport(), address) ? "" : Session.Status;
        }

        public static void Leave()
        {
            op++;
            pendingJoin = 0;
            BusyText = "";
            if (!SteamReady) { CurrentLobby = CSteamID.Nil; return; }
            if (CurrentLobby != CSteamID.Nil)
            {
                SteamMatchmaking.LeaveLobby(CurrentLobby);
                Log.Info($"Left Steam lobby {CurrentLobby.m_SteamID}");
                CurrentLobby = CSteamID.Nil;
            }
            if (presenceSet) { SteamFriends.ClearRichPresence(); presenceSet = false; }
        }

        public static bool IsMember(ulong steamId)
        {
            if (CurrentLobby == CSteamID.Nil || steamId == 0 || !SteamReady) return false;
            int n = SteamMatchmaking.GetNumLobbyMembers(CurrentLobby);
            for (int i = 0; i < n; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(CurrentLobby, i).m_SteamID == steamId) return true;
            return false;
        }

        // ------------------------------------------------------------------ internals

        private static bool Ready(string what)
        {
            if (!SteamReady) { LastError = $"Steam is not running, cannot {what} online."; return false; }
            EnsureCallbacks();
            if (createResult.IsActive() || enterResult.IsActive()) { LastError = $"Still busy: {BusyText}"; return false; }
            return true;
        }

        private static void EnsureCallbacks()
        {
            if (createResult != null) return;
            createResult = CallResult<LobbyCreated_t>.Create();
            enterResult = CallResult<LobbyEnter_t>.Create();
            joinRequestCb = Callback<GameLobbyJoinRequested_t>.Create(r => Safe("GameLobbyJoinRequested", () =>
            {
                Log.Info($"Steam join request from {r.m_steamIDFriend.m_SteamID} for lobby {r.m_steamIDLobby.m_SteamID}");
                Join(r.m_steamIDLobby);
            }));
            presenceJoinCb = Callback<GameRichPresenceJoinRequested_t>.Create(r => Safe("GameRichPresenceJoinRequested", () =>
            {
                Log.Info($"Steam rich-presence join from {r.m_steamIDFriend.m_SteamID}: {r.m_rgchConnect}");
                ulong id = ParseConnect((r.m_rgchConnect ?? "").Split(' '));
                if (id != 0) Join(id);
            }));
        }

        private static void OnCreated(LobbyCreated_t r, bool ioFail, int my)
        {
            if (my != op)
            {
                if (!ioFail && r.m_eResult == EResult.k_EResultOK) SteamMatchmaking.LeaveLobby(new CSteamID(r.m_ulSteamIDLobby));
                return;
            }
            BusyText = "";
            if (ioFail || r.m_eResult != EResult.k_EResultOK) { LastError = $"Steam could not create a lobby ({(ioFail ? "network error" : r.m_eResult.ToString())})."; return; }
            CurrentLobby = new CSteamID(r.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(CurrentLobby, "relaycoop", Wire.Protocol.ToString());
            SteamMatchmaking.SetLobbyData(CurrentLobby, "name", SteamFriends.GetPersonaName());
            Log.Info($"Created Steam lobby {CurrentLobby.m_SteamID}");
            if (!Session.Host(new SteamTransport())) { LastError = Session.Status; Leave(); return; }
            presenceSet = true;
            SteamFriends.SetRichPresence("status", "Hosting a co-op kitchen");
            SteamFriends.SetRichPresence("connect", $"+connect_lobby {CurrentLobby.m_SteamID}");
            UpdateJoinable();
        }

        private static bool AtMainMenu => GUIMenu.Me != null;

        private static void TryPendingJoin()
        {
            if (pendingJoin == 0 || !SteamReady || !AtMainMenu) return;
            EnsureCallbacks();
            ulong id = pendingJoin;
            Leave();
            Session.Leave("joining a friend");
            int my = ++op;
            BusyText = "Entering the Steam lobby...";
            Log.Info($"Joining Steam lobby {id}");
            var call = SteamMatchmaking.JoinLobby(new CSteamID(id));
            if (call == SteamAPICall_t.Invalid) { BusyText = ""; LastError = "Steam could not join the lobby (offline?)."; return; }
            enterResult.Set(call, (r, ioFail) => Safe("LobbyEnter", () => OnEntered(r, ioFail, my)));
        }

        private static void OnEntered(LobbyEnter_t r, bool ioFail, int my)
        {
            var lobby = new CSteamID(r.m_ulSteamIDLobby);
            if (my != op)
            {
                if (!ioFail) SteamMatchmaking.LeaveLobby(lobby);
                return;
            }
            BusyText = "";
            if (ioFail || r.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                LastError = ioFail ? "Could not reach Steam to join." : $"Could not enter the lobby ({(EChatRoomEnterResponse)r.m_EChatRoomEnterResponse}).";
                return;
            }
            CurrentLobby = lobby;
            string proto = SteamMatchmaking.GetLobbyData(lobby, "relaycoop");
            if (proto != Wire.Protocol.ToString())
            {
                LastError = string.IsNullOrEmpty(proto) ? "That is not a Relay Co-op lobby." : "The host has a different Relay Co-op version.";
                Leave();
                return;
            }
            var owner = SteamMatchmaking.GetLobbyOwner(lobby);
            if (!owner.IsValid() || owner == SteamUser.GetSteamID()) { LastError = "That lobby has no host."; Leave(); return; }
            Log.Info($"In lobby {lobby.m_SteamID}, connecting to host {owner.m_SteamID}");
            if (!Session.Join(new SteamTransport(), owner.m_SteamID.ToString())) { LastError = Session.Status; Leave(); }
        }

        private static void UpdateJoinable()
        {
            if (CurrentLobby == CSteamID.Nil || !Session.IsHost || !SteamReady) return;
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, Session.Players.Count < Plugin.MaxPlayers.Value);
        }

        internal static ulong ParseConnect(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) return id;
            return 0;
        }

        // Steamworks.NET swallows exceptions from callbacks, so report them ourselves.
        private static void Safe(string where, Action a)
        {
            try { a(); }
            catch (Exception e) { BusyText = ""; Guard.Report("Lobby." + where, e); }
        }

        internal static void Init()
        {
            Session.Ended += _ => { ulong keep = pendingJoin; Leave(); if (keep != 0) Join(keep); };   // an invite accepted mid-session runs once we reach the menu
            Session.PlayerJoined += _ => Safe("PlayerJoined", UpdateJoinable);
            Session.PlayerLeft += _ => Safe("PlayerLeft", UpdateJoinable);
            ulong id = ParseConnect(Environment.GetCommandLineArgs());
            if (id != 0) { Log.Info($"Started with +connect_lobby {id}"); Join(id); }
        }

        internal static void Update()
        {
            // Registered early so a "Join game" click is not missed while nobody has opened the co-op menu.
            if (createResult == null && SteamReady) EnsureCallbacks();
            if (pendingJoin != 0) TryPendingJoin();
        }
    }

    internal sealed class LobbyModule : Module
    {
        // Another player's window on this PC (local co-op) is Player 1's Steam account: it must not take
        // Player 1's invites or rich presence.
        public override void Init() { if (!LocalCoop.IsGuest) Lobby.Init(); }
        public override void Update() { if (!LocalCoop.IsGuest) Lobby.Update(); }
    }
}
