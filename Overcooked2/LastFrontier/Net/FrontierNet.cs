using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using LastFrontier.UI;
using Steamworks;
using Team17.Online;
using UnityEngine;

namespace LastFrontier.Net
{
    // Our messages on the game's own connection (EmoteSync's path): sent with the public SendData, taken out
    // of the game's stream by the OnDataEvent prefix below. Pieces.cs keeps every packet within 1024 bytes.
    internal static class FrontierNet
    {
        internal const string MemberKey = "lastfrontier";
        internal const int Protocol = 3;   // 2: World v8 (homestead layout); 3: the one-world level

        internal sealed class Message
        {
            public ulong from;
            public byte kind;
            public byte[] payload;
        }

        private static readonly FieldInfo LobbyField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        private static readonly FieldInfo TransportField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_transportCoordinator");
        private static readonly FieldInfo StatusField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionTransportCoordinator), "m_status");
        private const int StatusOpen = 1;   // Status.eOpen

        private static readonly object s_lock = new object();
        private static readonly Rebuilder s_rebuild = new Rebuilder();
        private static List<Message> s_inbox = new List<Message>();
        private static List<Message> s_spare = new List<Message>();
        private static bool s_listening;
        private static uint s_message = (uint)Environment.TickCount;
        private static ulong s_writtenLobby;
        private static string s_written;
        private static float s_nextPublish;
        private static bool s_warnedFields;

        internal static string MemberValue
        {
            get
            {
                return Protocol.ToString(CultureInfo.InvariantCulture) + "|" + new World().version.ToString(CultureInfo.InvariantCulture)
                    + "|cc=" + (LastFrontier.Game.Split.LocalChefCam() ? "1" : "0");
            }
        }

        // Received messages are kept only while FrontierSync runs.
        internal static bool Listening
        {
            get { lock (s_lock) return s_listening; }
            set
            {
                lock (s_lock)
                {
                    s_listening = value;
                    s_inbox.Clear();
                    s_rebuild.Clear();
                }
            }
        }

        internal static bool TryLobby(out SteamOnlineMultiplayerSessionCoordinator coordinator, out CSteamID lobby)
        {
            coordinator = null;
            lobby = CSteamID.Nil;
            if (LobbyField == null || !SteamPlayerManager.Initialized) return false;
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            if (platform == null) return false;
            coordinator = platform.OnlineMultiplayerSessionCoordinator() as SteamOnlineMultiplayerSessionCoordinator;
            if (coordinator == null || coordinator.Members() == null) return false;
            lobby = (CSteamID)LobbyField.GetValue(coordinator);
            return lobby.IsValid() && lobby.IsLobby();
        }

        // In a session: the game's own host flag. Offline and couch: host. When the lobby can't be read,
        // the game's ConnectionStatus rule (in a session = coordinator with Members()), so a client never turns host.
        internal static bool IsHostNow()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (TryLobby(out coordinator, out lobby)) return coordinator.IsHost();
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            IOnlineMultiplayerSessionCoordinator session = platform != null ? platform.OnlineMultiplayerSessionCoordinator() : null;
            return session == null || session.Members() == null || session.IsHost();
        }

        internal static bool OnlineNow()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            return TryLobby(out coordinator, out lobby) && SteamMatchmaking.GetNumLobbyMembers(lobby) > 1;
        }

        internal static ulong Owner()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!TryLobby(out coordinator, out lobby)) return 0;
            return SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID;
        }

        internal static bool IsMember(ulong id)
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (id == 0 || !TryLobby(out coordinator, out lobby)) return false;
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == id) return true;
            return false;
        }

        private static bool HasOurs(CSteamID lobby, CSteamID id)
        {
            Member m = Pieces.ParseMember(SteamMatchmaking.GetLobbyMemberData(lobby, id, MemberKey));
            return m != null && m.proto == Protocol;
        }

        /// <summary>Every other lobby member runs ChefCam with its views on (true offline or alone).</summary>
        internal static bool EveryoneChefCam()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!TryLobby(out coordinator, out lobby)) return true;
            CSteamID self = SteamUser.GetSteamID();
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (!id.IsValid() || id == self) continue;
                Member m = Pieces.ParseMember(SteamMatchmaking.GetLobbyMemberData(lobby, id, MemberKey));
                if (m == null || !m.chefCam) return false;
            }
            return true;
        }

        private static SteamOnlineMultiplayerSessionTransportCoordinator Transport(SteamOnlineMultiplayerSessionCoordinator coordinator)
        {
            if (TransportField == null || coordinator == null) return null;
            var transport = TransportField.GetValue(coordinator) as SteamOnlineMultiplayerSessionTransportCoordinator;
            if (transport == null) return null;
            if (StatusField != null && Convert.ToInt32(StatusField.GetValue(transport), CultureInfo.InvariantCulture) != StatusOpen) return null;
            return transport;
        }

        // null when everyone can play together online (or offline/alone); otherwise the reason for the players.
        internal static string Check()
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!TryLobby(out coordinator, out lobby) || SteamMatchmaking.GetNumLobbyMembers(lobby) < 2) return null;
            if (Transport(coordinator) == null)
                return Lang.T("The game's connection cannot be reached, so online Last Frontier cannot start.",
                    "Không dùng được kết nối của trò chơi nên không thể chơi Last Frontier trực tuyến.");
            var names = new List<string>();
            CSteamID self = SteamUser.GetSteamID();
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (!id.IsValid() || id == self || HasOurs(lobby, id)) continue;
                names.Add(NameOf(coordinator, id));
            }
            return names.Count == 0 ? null : string.Join(", ", names.ToArray());
        }

        private static string NameOf(SteamOnlineMultiplayerSessionCoordinator coordinator, CSteamID id)
        {
            var names = new List<string>();
            IOnlineMultiplayerSessionUserId[] members = coordinator.Members();
            if (members != null)
                foreach (IOnlineMultiplayerSessionUserId member in members)
                {
                    var steam = member as SteamOnlineMultiplayerSessionUserId;
                    if (steam != null && steam.m_steamId == id && !string.IsNullOrEmpty(member.DisplayName)) names.Add(member.DisplayName);
                }
            if (names.Count > 0) return string.Join(" + ", names.ToArray());
            string persona = SteamFriends.GetFriendPersonaName(id);
            return string.IsNullOrEmpty(persona) ? "?" : persona;
        }

        // Writes our member key while in a lobby, so the other machines' LobbyOk sees this one.
        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now < s_nextPublish) return;
            s_nextPublish = now + 0.5f;
            if ((TransportField == null || LobbyField == null) && !s_warnedFields)
            {
                s_warnedFields = true;
                Plugin.Log.LogWarning("Last Frontier: không tìm thấy m_lobbyId/m_transportCoordinator của trò chơi; không chơi trực tuyến được.");
            }
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!TryLobby(out coordinator, out lobby))
            {
                s_writtenLobby = 0;
                return;
            }
            string value = MemberValue;
            if (s_writtenLobby == lobby.m_SteamID && s_written == value) return;
            SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, value);
            s_writtenLobby = lobby.m_SteamID;
            s_written = value;
        }

        internal static bool Send(ulong to, byte kind, byte[] payload)
        {
            List<byte[]> packets = Pieces.Cut(kind, ++s_message, payload);
            if (packets == null)
            {
                Plugin.Log.LogWarning("Last Frontier: tin quá lớn, không gửi (" + payload.Length + " byte).");
                return false;
            }
            return SendPackets(new CSteamID(to), packets);
        }

        // To every other lobby member that runs this protocol. False when nothing could be sent.
        internal static bool SendAll(byte kind, byte[] payload)
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!TryLobby(out coordinator, out lobby)) return false;
            List<byte[]> packets = Pieces.Cut(kind, ++s_message, payload);
            if (packets == null)
            {
                Plugin.Log.LogWarning("Last Frontier: tin quá lớn, không gửi (" + payload.Length + " byte).");
                return false;
            }
            CSteamID self = SteamUser.GetSteamID();
            bool all = true;
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (!id.IsValid() || id == self || !HasOurs(lobby, id)) continue;
                if (!SendPackets(id, packets)) all = false;
            }
            return all;
        }

        private static bool SendPackets(CSteamID to, List<byte[]> packets)
        {
            SteamOnlineMultiplayerSessionCoordinator coordinator;
            CSteamID lobby;
            if (!to.IsValid() || !TryLobby(out coordinator, out lobby)) return false;
            var transport = Transport(coordinator);
            if (transport == null) return false;
            for (int i = 0; i < packets.Count; i++)
                if (!transport.SendData(to, packets[i], packets[i].Length, true)) return false;
            return true;
        }

        // From the OnDataEvent prefix: true when the packet is ours (it must never reach the game).
        internal static bool Take(CSteamID sender, byte[] data, int size)
        {
            if (!Pieces.IsOurs(data, size)) return false;
            lock (s_lock)
            {
                if (!s_listening) return true;
                byte kind;
                byte[] payload;
                if (s_rebuild.Add(sender.m_SteamID, data, size, out kind, out payload))
                    s_inbox.Add(new Message { from = sender.m_SteamID, kind = kind, payload = payload });
            }
            return true;
        }

        // The messages received since the last call (main thread); the list is reused, read it before the next call.
        internal static List<Message> Drain()
        {
            lock (s_lock)
            {
                var full = s_inbox;
                s_inbox = s_spare;
                s_inbox.Clear();
                s_spare = full;
                return full;
            }
        }
    }

    [HarmonyPatch(typeof(SteamOnlineMultiplayerSessionTransportCoordinator), "OnDataEvent")]
    internal static class FrontierNetDataPatch
    {
        // Runs outside Frontier scenes too: it only removes packets that carry our prefix.
        private static bool Prefix(CSteamID fromSteamId, byte[] data, int dataSizeInBytes)
        {
            if (!Pieces.IsOurs(data, dataSizeInBytes)) return true;
            try
            {
                FrontierNet.Take(fromSteamId, data, dataSizeInBytes);
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.Receive", e);
            }
            return false;
        }
    }
}
