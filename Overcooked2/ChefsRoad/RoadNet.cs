using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Road's channel between machines: the host's snapshot (any size), and the clients' votes and
    /// cursors. Rides the game's own connection like SpecialNet (so RelayNet's relay carries it
    /// too, in order with the game), marked with <see cref="GamePrefix"/> and cut into pieces that
    /// fit the game's 1024-byte receive buffer; before that connection opens, legacy P2P channel 8.
    /// Unlike SpecialNet it also works between levels. Offline, or on the host, a message to the
    /// host is handled at once.
    /// </summary>
    internal static class RoadNet
    {
        internal const byte Snapshot = 1; // host -> client(s): the snapshot JSON
        internal const byte Presence = 2; // host -> clients: "seq|key=cursor:confirmed;..."
        internal const byte Request = 3;  // client -> host: resend the snapshot
        internal const byte Vote = 4;     // client -> host: "seq|key|option" (int.MinValue = unconfirm)
        internal const byte Cursor = 5;   // client -> host: "seq|key|cursor"

        private const int Channel = 8;
        private const byte Magic = 0xC6;
        // 2: over the game's own connection, in pieces.
        private const byte Protocol = 2;

        // Game-connection piece: prefix, Magic, Protocol, kind, flags, then that piece of the text.
        private static readonly byte[] GamePrefix = { 0x00, 0xFF, (byte)'C', (byte)'R', (byte)'D' };
        private const int PieceHead = 5 + 4;
        private const byte FirstPiece = 1, LastPiece = 2;
        private const int MaxPending = 1 << 20;
        private static readonly Dictionary<ulong, MemoryStream> s_pieces = new Dictionary<ulong, MemoryStream>();

        private static readonly Dictionary<byte, Action<CSteamID, string>> Handlers = new Dictionary<byte, Action<CSteamID, string>>();
        private static byte[] s_buffer = new byte[16384];
        private static float s_gateAt = -10f;
        private static bool s_gate;

        internal static void Register(byte kind, Action<CSteamID, string> handler)
        {
            Handlers[kind] = handler;
        }

        // Each machine with Chef's Road says so in its lobby member data (Chef Skills alone doesn't).
        private const string MemberKey = "chefsroad";

        /// <summary>Marks this machine as having Chef's Road in the lobby. From RoadSync's tick.</summary>
        internal static void Announce(CSteamID lobby)
        {
            string mine = Protocol.ToString(CultureInfo.InvariantCulture);
            if (SteamMatchmaking.GetLobbyMemberData(lobby, SteamUser.GetSteamID(), MemberKey) != mine)
                SteamMatchmaking.SetLobbyMemberData(lobby, MemberKey, mine);
        }

        private static bool EveryoneHasRoad(CSteamID lobby)
        {
            string want = Protocol.ToString(CultureInfo.InvariantCulture);
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberData(lobby, SteamMatchmaking.GetLobbyMemberByIndex(lobby, i), MemberKey) != want)
                    return false;
            return true;
        }

        /// <summary>In a lobby where every machine has this Chef Skills version and Chef's Road (between levels too).</summary>
        internal static bool Online
        {
            get
            {
                // PlayersWithoutMod walks the lobby: cache it.
                if (Time.unscaledTime - s_gateAt > 0.5f || Time.unscaledTime < s_gateAt)
                {
                    CSteamID lobby;
                    bool host;
                    s_gate = SkillSync.TryGetLobby(out lobby, out host) && SkillSync.PlayersWithoutMod().Count == 0 &&
                             EveryoneHasRoad(lobby);
                    s_gateAt = Time.unscaledTime;
                }
                return s_gate;
            }
        }

        /// <summary>To the host (handled here at once offline or on the host).</summary>
        internal static void ToHost(byte kind, string text)
        {
            CSteamID lobby;
            bool host;
            if (!SkillSync.TryGetLobby(out lobby, out host) || host)
            {
                Dispatch(kind, Self(), text);
                return;
            }
            if (Online) SendTo(SteamMatchmaking.GetLobbyOwner(lobby), kind, text);
        }

        /// <summary>Host: to every other machine (offline or on a client: nothing).</summary>
        internal static void ToClients(byte kind, string text)
        {
            CSteamID lobby;
            bool host;
            if (!SkillSync.TryGetLobby(out lobby, out host) || !host || !Online) return;
            try
            {
                CSteamID self = SteamUser.GetSteamID();
                int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < n; i++)
                {
                    CSteamID member = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                    if (member != self) SendTo(member, kind, text);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("RoadNet: không gửi được cho các máy khác: " + error.Message);
            }
        }

        internal static void SendTo(CSteamID to, byte kind, string text)
        {
            if (!to.IsValid()) return;
            try
            {
                byte[] body = Encoding.UTF8.GetBytes(text ?? "");
                if (SendOverGame(to, kind, body)) return;
                var packet = new byte[3 + body.Length];
                packet[0] = Magic;
                packet[1] = Protocol;
                packet[2] = kind;
                Buffer.BlockCopy(body, 0, packet, 3, body.Length);
                SteamNetworking.SendP2PPacket(to, packet, (uint)packet.Length, EP2PSend.k_EP2PSendReliable, Channel);
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("RoadNet: không gửi được: " + error.Message);
            }
        }

        /// <summary>
        /// Sends over the game's connection, in pieces. False when it isn't open or a piece didn't
        /// go: then the caller sends the whole message on channel 8 (a later first piece drops
        /// the half-received one).
        /// </summary>
        private static bool SendOverGame(CSteamID to, byte kind, byte[] body)
        {
            SteamOnlineMultiplayerSessionTransportCoordinator transport = SpecialNet.Transport;
            if (transport == null) return false;
            int room = (int)OnlineMultiplayerConfig.MaxTransportMessageSize - PieceHead;
            var piece = new byte[PieceHead + Math.Min(room, body.Length)];
            Buffer.BlockCopy(GamePrefix, 0, piece, 0, GamePrefix.Length);
            piece[5] = Magic;
            piece[6] = Protocol;
            piece[7] = kind;
            int at = 0;
            do
            {
                int n = Math.Min(room, body.Length - at);
                piece[8] = (byte)((at == 0 ? FirstPiece : 0) | (at + n == body.Length ? LastPiece : 0));
                Buffer.BlockCopy(body, at, piece, PieceHead, n);
                if (!transport.SendData(to, piece, PieceHead + n, true)) return false;
                at += n;
            } while (at < body.Length);
            return true;
        }

        /// <summary>From the game's OnDataEvent: true when the packet was Road's and must not reach the game.</summary>
        internal static bool TakeGamePacket(CSteamID sender, byte[] data, int size)
        {
            if (data == null || size < GamePrefix.Length || size > data.Length) return false;
            for (int i = 0; i < GamePrefix.Length; i++)
                if (data[i] != GamePrefix[i]) return false;
            if (size < PieceHead || data[5] != Magic || data[6] != Protocol) return true;
            try
            {
                byte kind = data[7], flags = data[8];
                ulong id = sender.m_SteamID;
                if ((flags & (FirstPiece | LastPiece)) == (FirstPiece | LastPiece))
                {
                    s_pieces.Remove(id);
                    Handle(sender, kind, Encoding.UTF8.GetString(data, PieceHead, size - PieceHead));
                    return true;
                }
                MemoryStream pending;
                if ((flags & FirstPiece) != 0) s_pieces[id] = pending = new MemoryStream();
                else if (!s_pieces.TryGetValue(id, out pending)) return true;
                pending.Write(data, PieceHead, size - PieceHead);
                if ((flags & LastPiece) == 0)
                {
                    if (pending.Length > MaxPending) s_pieces.Remove(id);
                    return true;
                }
                s_pieces.Remove(id);
                Handle(sender, kind, Encoding.UTF8.GetString(pending.GetBuffer(), 0, (int)pending.Length));
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("RoadNet: không đọc được tin nhắn: " + error.Message);
            }
            return true;
        }

        private static void Handle(CSteamID sender, byte kind, string text)
        {
            CSteamID lobby;
            bool host;
            if (!SkillSync.TryGetLobby(out lobby, out host)) return;
            bool fromHost = kind == Snapshot || kind == Presence;
            // Trust boundary: only the owner's word is state, and only the host reads votes.
            if (fromHost ? sender != SteamMatchmaking.GetLobbyOwner(lobby) : !host) return;
            Dispatch(kind, sender, text);
        }

        /// <summary>Reads everything waiting on the channel. Every frame from Plugin.Update, next to SpecialNet.Poll.</summary>
        internal static void Poll()
        {
            if (!SteamPlayerManager.Initialized) return;
            try
            {
                uint size;
                int guard = 0;
                while (guard++ < 64 && SteamNetworking.IsP2PPacketAvailable(out size, Channel))
                {
                    // Never truncate a snapshot.
                    if (size > s_buffer.Length) s_buffer = new byte[size];
                    uint read;
                    CSteamID sender;
                    if (!SteamNetworking.ReadP2PPacket(s_buffer, (uint)s_buffer.Length, out read, out sender, Channel)) break;
                    if (read < 3 || s_buffer[0] != Magic || s_buffer[1] != Protocol) continue;
                    Handle(sender, s_buffer[2], Encoding.UTF8.GetString(s_buffer, 3, (int)read - 3));
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("RoadNet: không đọc được kênh: " + error.Message);
            }
        }

        private static void Dispatch(byte kind, CSteamID from, string text)
        {
            Action<CSteamID, string> handler;
            if (!Handlers.TryGetValue(kind, out handler)) return;
            try
            {
                handler(from, text);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("RoadNet: lỗi khi xử lý tin nhắn loại " + kind + ": " + error);
            }
        }

        /// <summary>This machine's Steam id, or Nil when Steam isn't running.</summary>
        internal static CSteamID Self()
        {
            try
            {
                return SteamPlayerManager.Initialized ? SteamUser.GetSteamID() : CSteamID.Nil;
            }
            catch (Exception)
            {
                return CSteamID.Nil;
            }
        }
    }

    /// <summary>Takes Road's pieces out of the game's connection before the game reads them.</summary>
    [HarmonyPatch(typeof(SteamOnlineMultiplayerSessionTransportCoordinator), "OnDataEvent")]
    internal static class RoadNetDataPatch
    {
        private static bool Prefix(CSteamID fromSteamId, byte[] data, int dataSizeInBytes)
        {
            return !RoadNet.TakeGamePacket(fromSteamId, data, dataSizeInBytes);
        }
    }
}
