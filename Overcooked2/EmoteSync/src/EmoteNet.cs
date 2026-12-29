using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using UnityEngine;

namespace EmoteSync
{
    /// <summary>
    /// Shares emote settings and emotes between the machines in an online game through Steam lobby
    /// member data, the per-member key/value store Steam keeps for each lobby and sends to everyone
    /// in it (the game itself never uses it). Each machine writes two keys of its own:
    ///   emotesync.profile  its emote settings (see <see cref="EmoteProfile"/>), rewritten whenever
    ///                      they change, or "4|off" when HostTools' emote text is off;
    ///   emotesync.emote    the last emote one of its players started (see <see cref="SentEmote"/>),
    ///                      only when it couldn't reach everyone over the game's own connection.
    /// Emotes go over the game's own connection to every machine that has this version, marked with
    /// <see cref="GamePrefix"/> and taken out before the game reads it. The game only ever connects
    /// each client to the host, so a client sends its emotes to the host, which passes them on at
    /// once: a packet straight to another client would first have to open a connection, which takes
    /// Steam seconds. So an emote arrives with the game's own emote message, by the same path
    /// (RelayNet's relay too), and two quick emotes are both seen.
    /// A machine that writes neither has no Emote Sync (or an older one), and its chefs' bubbles are
    /// left as the game draws them.
    /// </summary>
    internal static class EmoteNet
    {
        private const string ProfileKey = "emotesync.profile";
        private const string EmoteKey = "emotesync.emote";
        private const float LocalRefreshSeconds = 0.25f;
        private const float PublishSeconds = 0.5f;
        private const float PollSeconds = 0.05f;

        private sealed class Member
        {
            public string RawProfile;
            public EmoteProfile Profile;
            public bool HasSync;
            public string RawEmote;
            public bool HasSeq;
            public int LastSeq;
        }

        private static readonly FieldInfo LobbyField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_lobbyId");
        private static readonly FieldInfo TransportField =
            AccessTools.Field(typeof(SteamOnlineMultiplayerSessionCoordinator), "m_transportCoordinator");
        private static readonly byte[] GamePrefix = { 0x00, 0xFF, (byte)'E', (byte)'M', (byte)'S' };

        private static readonly Dictionary<ulong, Member> s_members = new Dictionary<ulong, Member>();
        private static readonly List<ulong> s_gone = new List<ulong>();
        private static readonly HashSet<ulong> s_present = new HashSet<ulong>();

        private static CSteamID s_lobby = CSteamID.Nil;
        private static CSteamID s_self = CSteamID.Nil;
        private static string s_writtenProfile;
        private static EmoteProfile s_local;
        private static bool s_localRead;
        private static float s_nextLocal, s_nextPublish, s_nextPoll;
        private static int s_seq = Environment.TickCount & 0xFFFFF;

        /// <summary>In an online Steam lobby with Emote Sync running.</summary>
        internal static bool Online { get { return s_lobby.IsValid(); } }

        /// <summary>
        /// Online, and every other machine in the lobby runs this Emote Sync, so every in-kitchen
        /// emote arrives as a <see cref="SentEmote"/> naming exactly whose chef it is.
        /// </summary>
        internal static bool EveryoneHasSync { get; private set; }

        /// <summary>This machine's settings (null when HostTools' emote text feature is off).</summary>
        internal static EmoteProfile Local
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                if (!s_localRead || now >= s_nextLocal)
                {
                    s_local = HostTools.ReadLocal();
                    s_localRead = true;
                    s_nextLocal = now + LocalRefreshSeconds;
                }
                return s_local;
            }
        }

        internal static EmoteProfile ProfileOf(CSteamID member)
        {
            Member m;
            return s_members.TryGetValue(member.m_SteamID, out m) ? m.Profile : null;
        }

        internal static bool HasSync(CSteamID member)
        {
            Member m;
            return s_members.TryGetValue(member.m_SteamID, out m) && m.HasSync;
        }

        /// <summary>Tells the other machines about an emote one of this machine's players started.</summary>
        internal static void Publish(SentEmote sent)
        {
            if (!Online) return;
            s_seq = (s_seq + 1) & 0x7FFFFFFF;
            sent.Seq = s_seq;
            bool all = SendOverGame(sent);
            if (!all || !EveryoneHasSync) SteamMatchmaking.SetLobbyMemberData(s_lobby, EmoteKey, sent.Format());
        }

        /// <summary>
        /// Over the game's connection: from a client to the host, which passes it on, and from the
        /// host to every other machine with Emote Sync. A client whose host doesn't have it sends to
        /// the others itself. False when the connection isn't open, it doesn't fit the game's receive
        /// buffer, or a send failed: then it goes in lobby data (a machine that got both ignores the
        /// second by its Seq).
        /// </summary>
        private static bool SendOverGame(SentEmote sent)
        {
            if (TransportField == null) return false;
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            var coordinator = platform != null ? platform.OnlineMultiplayerSessionCoordinator() as SteamOnlineMultiplayerSessionCoordinator : null;
            var transport = coordinator != null ? TransportField.GetValue(coordinator) as SteamOnlineMultiplayerSessionTransportCoordinator : null;
            if (transport == null) return false;
            byte[] body = Encoding.UTF8.GetBytes(sent.Format());
            if (GamePrefix.Length + body.Length > OnlineMultiplayerConfig.MaxTransportMessageSize) return false;
            var packet = new byte[GamePrefix.Length + body.Length];
            Buffer.BlockCopy(GamePrefix, 0, packet, 0, GamePrefix.Length);
            Buffer.BlockCopy(body, 0, packet, GamePrefix.Length, body.Length);

            CSteamID host = SteamMatchmaking.GetLobbyOwner(s_lobby);
            if (HasSync(host)) return transport.SendData(host, packet, packet.Length, true);
            bool all = true;
            foreach (KeyValuePair<ulong, Member> other in s_members)
                if (other.Value.HasSync && other.Key != sent.Origin &&
                    !transport.SendData(new CSteamID(other.Key), packet, packet.Length, true)) all = false;
            return all;
        }

        /// <summary>From the game's OnDataEvent: true when the packet was an emote and must not reach the game.</summary>
        internal static bool TakeGamePacket(CSteamID sender, byte[] data, int size)
        {
            if (data == null || size < GamePrefix.Length || size > data.Length) return false;
            for (int i = 0; i < GamePrefix.Length; i++)
                if (data[i] != GamePrefix[i]) return false;
            Member member;
            if (!Plugin.Enabled.Value || !s_members.TryGetValue(sender.m_SteamID, out member)) return true;
            try
            {
                SentEmote sent = SentEmote.Parse(Encoding.UTF8.GetString(data, GamePrefix.Length, size - GamePrefix.Length));
                if (sent == null) return true;
                CSteamID host = SteamMatchmaking.GetLobbyOwner(s_lobby);
                if (sent.Origin != 0)
                {
                    // Only the host speaks for others.
                    if (sender != host || !s_members.TryGetValue(sent.Origin, out member)) return true;
                    sender = new CSteamID(sent.Origin);
                }
                else if (host == s_self)
                {
                    sent.Origin = sender.m_SteamID;
                    SendOverGame(sent);
                }
                Accept(sender, member, sent);
            }
            catch (Exception error)
            {
                EmoteView.LogOnce("receive", error);
            }
            return true;
        }

        private static void Accept(CSteamID id, Member member, SentEmote sent)
        {
            if (sent == null || (member.HasSeq && sent.Seq <= member.LastSeq)) return;
            member.HasSeq = true;
            member.LastSeq = sent.Seq;
            EmoteView.RemoteEmote(id, sent);
        }

        internal static void Tick(bool enabled)
        {
            CSteamID lobby;
            if (!TryLobby(out lobby))
            {
                if (s_lobby.IsValid()) Reset(CSteamID.Nil);
                return;
            }
            if (lobby != s_lobby) Reset(lobby);

            float now = Time.realtimeSinceStartup;
            if (now >= s_nextPublish)
            {
                s_nextPublish = now + PublishSeconds;
                string value = "";
                if (enabled)
                {
                    EmoteProfile local = Local;
                    value = local != null ? local.Format() : EmoteProfile.Off;
                }
                if (value != s_writtenProfile)
                {
                    SteamMatchmaking.SetLobbyMemberData(lobby, ProfileKey, value);
                    s_writtenProfile = value;
                }
            }

            if (enabled && now >= s_nextPoll)
            {
                s_nextPoll = now + PollSeconds;
                Poll(lobby);
            }
        }

        private static void Reset(CSteamID lobby)
        {
            s_lobby = lobby;
            s_members.Clear();
            s_writtenProfile = null;
            s_nextPublish = 0f;
            s_nextPoll = 0f;
            EveryoneHasSync = false;
            s_self = lobby.IsValid() ? SteamUser.GetSteamID() : CSteamID.Nil;
        }

        private static void Poll(CSteamID lobby)
        {
            s_present.Clear();
            bool everyone = true;
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (!id.IsValid() || id == s_self) continue;
                s_present.Add(id.m_SteamID);

                Member member;
                bool isNew = !s_members.TryGetValue(id.m_SteamID, out member);
                if (isNew)
                {
                    member = new Member();
                    s_members[id.m_SteamID] = member;
                }

                string profile = SteamMatchmaking.GetLobbyMemberData(lobby, id, ProfileKey);
                if (profile != member.RawProfile)
                {
                    member.RawProfile = profile;
                    member.Profile = EmoteProfile.Parse(profile);
                    member.HasSync = EmoteProfile.IsOurs(profile);
                }
                if (!member.HasSync) everyone = false;

                string emote = SteamMatchmaking.GetLobbyMemberData(lobby, id, EmoteKey);
                if (emote != member.RawEmote)
                {
                    member.RawEmote = emote;
                    // Whatever a member had written before this machine first saw them is old news.
                    if (!isNew)
                    {
                        try
                        {
                            Accept(id, member, SentEmote.Parse(emote));
                        }
                        catch (Exception error)
                        {
                            EmoteView.LogOnce("receive", error);
                        }
                    }
                }
            }
            EveryoneHasSync = everyone && s_present.Count > 0;

            s_gone.Clear();
            foreach (ulong id in s_members.Keys)
                if (!s_present.Contains(id)) s_gone.Add(id);
            for (int i = 0; i < s_gone.Count; i++) s_members.Remove(s_gone[i]);
        }

        private static bool TryLobby(out CSteamID lobby)
        {
            lobby = CSteamID.Nil;
            if (LobbyField == null || !SteamPlayerManager.Initialized) return false;
            var platform = GameUtils.RequestManagerInterface<IOnlinePlatformManager>();
            if (platform == null) return false;
            var coordinator = platform.OnlineMultiplayerSessionCoordinator() as SteamOnlineMultiplayerSessionCoordinator;
            if (coordinator == null || coordinator.Members() == null) return false;
            lobby = (CSteamID)LobbyField.GetValue(coordinator);
            return lobby.IsValid() && lobby.IsLobby();
        }
    }
}
