using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace RelayCoop
{
    // SteamNetworkingSockets P2P over Steam Datagram Relay. Host listens on virtual port 0, clients
    // ConnectP2P to the host's SteamID. Steam callbacks only queue work; events fire from Poll().
    public sealed class SteamTransport : ITransport
    {
        private const int VirtualPort = 0;
        private const int SendBufferBytes = 32 * 1024 * 1024;
        private const float MembershipWait = 5f;   // a joiner's lobby entry can reach us after its connect request

        private sealed class Conn
        {
            public int Id;
            public HSteamNetConnection Handle;
            public ulong SteamId;
            public bool Announced;   // Connected fired
            public readonly Queue<byte[]> Backlog = new Queue<byte[]>();   // reliable messages Steam had no room for
            public int PingMs = -1;
            public string Desc = "connecting";
            public float InfoAt = -10f;
        }

        public string Name => "Steam relay";
        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[], int> Received;

        private readonly Dictionary<int, Conn> byId = new Dictionary<int, Conn>();
        private readonly Dictionary<uint, Conn> byHandle = new Dictionary<uint, Conn>();
        private readonly Queue<SteamNetConnectionStatusChangedCallback_t> statusQueue = new Queue<SteamNetConnectionStatusChangedCallback_t>();
        private readonly Dictionary<uint, float> awaitingMembership = new Dictionary<uint, float>();
        private readonly List<(int conn, string reason)> closedEvents = new List<(int, string)>();
        private readonly IntPtr[] batch = new IntPtr[64];
        private byte[] recvBuf = new byte[64 * 1024];
        private Callback<SteamNetConnectionStatusChangedCallback_t> statusCb;
        private HSteamListenSocket listen = HSteamListenSocket.Invalid;
        private HSteamNetPollGroup group = HSteamNetPollGroup.Invalid;
        private bool isHost, shut, polling;
        private int nextId = 1;
        private static bool configured;

        public bool StartHost(out string error)
        {
            if (!Begin(out error)) return false;
            isHost = true;
            listen = SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort, 0, null);
            if (listen == HSteamListenSocket.Invalid) { error = "Steam would not open a listen socket"; Shutdown(); return false; }
            return true;
        }

        public bool Connect(string address, out string error)
        {
            if (!ulong.TryParse(address?.Trim(), out var hostId) || !new CSteamID(hostId).IsValid()) { error = $"'{address}' is not a SteamID64"; return false; }
            if (!Begin(out error)) return false;
            if (hostId == SteamUser.GetSteamID().m_SteamID) { error = "that is your own Steam account"; Shutdown(); return false; }
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(hostId);
            var h = SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort, 0, null);
            if (h == HSteamNetConnection.Invalid) { error = "Steam would not start the connection"; Shutdown(); return false; }
            Add(h, hostId);
            return true;
        }

        private bool Begin(out string error)
        {
            error = null;
            if (!CallbackDispatcher.IsInitialized) { error = "Steam is not running"; return false; }
            SteamNetworkingUtils.InitRelayNetworkAccess();
            if (!configured) configured = SetGlobalInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize, SendBufferBytes);
            statusCb = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus);
            group = SteamNetworkingSockets.CreatePollGroup();
            if (group == HSteamNetPollGroup.Invalid) { error = "Steam would not create a poll group"; Shutdown(); return false; }
            return true;
        }

        private static bool SetGlobalInt(ESteamNetworkingConfigValue key, int value)
        {
            var p = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(p, value);
                return SteamNetworkingUtils.SetConfigValue(key, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global, IntPtr.Zero,
                    ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, p);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        private Conn Add(HSteamNetConnection h, ulong steamId)
        {
            var c = new Conn { Id = nextId++, Handle = h, SteamId = steamId };
            byId[c.Id] = c;
            byHandle[h.m_HSteamNetConnection] = c;
            SteamNetworkingSockets.SetConnectionPollGroup(h, group);
            return c;
        }

        // Runs inside SteamAPI.RunCallbacks, where exceptions are swallowed; only queue here.
        private void OnStatus(SteamNetConnectionStatusChangedCallback_t s)
        {
            try { if (!shut) statusQueue.Enqueue(s); }
            catch (Exception e) { Guard.Report("SteamTransport.OnStatus", e); }
        }

        // ------------------------------------------------------------------ sending

        public void Send(int conn, byte[] data, int length, bool reliable)
        {
            if (shut || !byId.TryGetValue(conn, out var c)) return;
            if (!reliable) { SendNow(c, data, length, Steamworks.Constants.k_nSteamNetworkingSend_UnreliableNoNagle); return; }
            if (c.Backlog.Count > 0) { c.Backlog.Enqueue(Copy(data, length)); return; }
            var r = SendNow(c, data, length, Steamworks.Constants.k_nSteamNetworkingSend_Reliable);
            if (r == EResult.k_EResultLimitExceeded) c.Backlog.Enqueue(Copy(data, length));
            else if (r != EResult.k_EResultOK) Log.Warn($"Steam send to {c.Id} failed: {r}");
        }

        private static EResult SendNow(Conn c, byte[] data, int length, int flags)
        {
            var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try { return SteamNetworkingSockets.SendMessageToConnection(c.Handle, pin.AddrOfPinnedObject(), (uint)length, flags, out _); }
            finally { pin.Free(); }
        }

        private static byte[] Copy(byte[] data, int length)
        {
            var b = new byte[length];
            Buffer.BlockCopy(data, 0, b, 0, length);
            return b;
        }

        private static void FlushBacklog(Conn c)
        {
            while (c.Backlog.Count > 0)
            {
                var m = c.Backlog.Peek();
                var r = SendNow(c, m, m.Length, Steamworks.Constants.k_nSteamNetworkingSend_Reliable);
                if (r == EResult.k_EResultLimitExceeded) return;
                if (r != EResult.k_EResultOK) Log.Warn($"Steam send to {c.Id} failed: {r}");
                c.Backlog.Dequeue();
            }
        }

        // ------------------------------------------------------------------ per frame

        public void Poll()
        {
            if (shut) return;
            foreach (var c in byId.Values) FlushBacklog(c);
            // Session calls Poll from inside Received to push a message out; only flushing is safe then.
            if (polling) return;
            polling = true;
            try
            {
                while (!shut && statusQueue.Count > 0) HandleStatus(statusQueue.Dequeue());
                if (!shut) CheckAwaitingMembership();
                FireClosed();
                Receive();
                FireClosed();
            }
            finally { polling = false; }
        }

        private void HandleStatus(SteamNetConnectionStatusChangedCallback_t s)
        {
            uint h = s.m_hConn.m_HSteamNetConnection;
            byHandle.TryGetValue(h, out var c);
            switch (s.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (c == null && isHost && s.m_info.m_hListenSocket == listen) awaitingMembership[h] = Time.realtimeSinceStartup;
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (c != null) Announce(c);
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    awaitingMembership.Remove(h);
                    SteamNetworkingSockets.CloseConnection(s.m_hConn, 0, null, false);
                    if (c != null)
                    {
                        Remove(c);
                        string why = s.m_info.m_szEndDebug;
                        if (string.IsNullOrEmpty(why)) why = s.m_info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer
                            ? "closed by the other side" : "connection problem";
                        closedEvents.Add((c.Id, $"{why} ({s.m_info.m_eEndReason})"));
                    }
                    break;
            }
        }

        // Accepts lobby members only; the joiner may show up in the member list a moment after its connect request.
        private void CheckAwaitingMembership()
        {
            if (awaitingMembership.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            foreach (var h in new List<uint>(awaitingMembership.Keys))
            {
                var handle = new HSteamNetConnection(h);
                ulong sid = SteamNetworkingSockets.GetConnectionInfo(handle, out var info) ? info.m_identityRemote.GetSteamID64() : 0;
                bool member = Lobby.CurrentLobby == CSteamID.Nil || Lobby.IsMember(sid);
                if (member)
                {
                    awaitingMembership.Remove(h);
                    var r = SteamNetworkingSockets.AcceptConnection(handle);
                    if (r == EResult.k_EResultOK) { Add(handle, sid); Log.Info($"Accepted Steam connection from {sid}"); }
                    else { Log.Warn($"Could not accept {sid}: {r}"); SteamNetworkingSockets.CloseConnection(handle, 0, "accept failed", false); }
                }
                else if (now - awaitingMembership[h] > MembershipWait)
                {
                    awaitingMembership.Remove(h);
                    Log.Warn($"Refused a Steam connection from {sid}: not in our lobby");
                    SteamNetworkingSockets.CloseConnection(handle, 0, "not in the lobby", false);
                }
            }
        }

        private void Announce(Conn c)
        {
            if (c.Announced) return;
            c.Announced = true;
            Connected?.Invoke(c.Id);
        }

        private void Receive()
        {
            while (!shut)
            {
                int n = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(group, batch, batch.Length);
                if (n <= 0) return;
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        if (shut) continue;
                        var m = SteamNetworkingMessage_t.FromIntPtr(batch[i]);
                        if (m.m_cbSize < 0 || m.m_pData == IntPtr.Zero) continue;
                        if (!byHandle.TryGetValue(m.m_conn.m_HSteamNetConnection, out var c)) continue;
                        // A message can beat the Connected callback to us.
                        Announce(c);
                        if (shut || !byId.ContainsKey(c.Id)) continue;
                        if (recvBuf.Length < m.m_cbSize) recvBuf = new byte[Math.Max(m.m_cbSize, recvBuf.Length * 2)];
                        Marshal.Copy(m.m_pData, recvBuf, 0, m.m_cbSize);
                        Received?.Invoke(c.Id, recvBuf, m.m_cbSize);
                    }
                    catch (Exception e) { Guard.Report("SteamTransport.Receive", e); }
                    finally { SteamNetworkingMessage_t.Release(batch[i]); }
                }
            }
        }

        private void FireClosed()
        {
            while (!shut && closedEvents.Count > 0)
            {
                var (id, why) = closedEvents[0];
                closedEvents.RemoveAt(0);
                Disconnected?.Invoke(id, why);
            }
        }

        private void Remove(Conn c)
        {
            byId.Remove(c.Id);
            byHandle.Remove(c.Handle.m_HSteamNetConnection);
        }

        // ------------------------------------------------------------------ closing

        public void Disconnect(int conn, string reason)
        {
            if (shut || !byId.TryGetValue(conn, out var c)) return;
            Close(c, reason);
            closedEvents.Add((conn, reason));
        }

        private void Close(Conn c, string reason)
        {
            FlushBacklog(c);
            if (c.Backlog.Count > 0) Log.Warn($"Closing {c.Id} with {c.Backlog.Count} reliable messages unsent");
            // Linger lets Steam deliver what it already holds (a refusal, a goodbye) before closing.
            SteamNetworkingSockets.CloseConnection(c.Handle, 0, reason, true);
            Remove(c);
        }

        public void Shutdown()
        {
            if (shut) return;
            try
            {
                foreach (var c in new List<Conn>(byId.Values)) Close(c, "session ended");
                foreach (var h in awaitingMembership.Keys) SteamNetworkingSockets.CloseConnection(new HSteamNetConnection(h), 0, "session ended", false);
                if (listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(listen);
                if (group != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(group);
            }
            catch (Exception e) { Guard.Report("SteamTransport.Shutdown", e); }
            finally
            {
                shut = true;
                statusCb?.Dispose();
                statusCb = null;
                listen = HSteamListenSocket.Invalid;
                group = HSteamNetPollGroup.Invalid;
                awaitingMembership.Clear();
                closedEvents.Clear();
                statusQueue.Clear();
                Connected = null; Disconnected = null; Received = null;
            }
        }

        // ------------------------------------------------------------------ stats

        public int PingMs(int conn) => byId.TryGetValue(conn, out var c) ? Refresh(c).PingMs : -1;
        public string Describe(int conn) => byId.TryGetValue(conn, out var c) ? Refresh(c).Desc : "closed";
        public ulong RemoteSteamId(int conn) => byId.TryGetValue(conn, out var c) ? c.SteamId : 0;

        // The overlay asks every frame; Steam's numbers only change about once a second.
        private static Conn Refresh(Conn c)
        {
            float now = Time.realtimeSinceStartup;
            if (now - c.InfoAt < 0.5f) return c;
            c.InfoAt = now;
            try
            {
                var st = new SteamNetConnectionRealTimeStatus_t();
                var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
                if (SteamNetworkingSockets.GetConnectionRealTimeStatus(c.Handle, ref st, 0, ref lanes) == EResult.k_EResultOK
                    && st.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
                    c.PingMs = st.m_nPing;
                if (!SteamNetworkingSockets.GetConnectionInfo(c.Handle, out var info)) { c.Desc = "closed"; return c; }
                if (info.m_eState != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
                    c.Desc = info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_FindingRoute ? "finding a route" : "connecting";
                else if ((info.m_nFlags & Steamworks.Constants.k_nSteamNetworkConnectionInfoFlags_Relayed) != 0)
                    c.Desc = $"relay {c.PingMs} ms via {Pop(info.m_idPOPRelay)}";
                else
                    c.Desc = $"direct {c.PingMs} ms";
            }
            catch (Exception e) { Guard.Report("SteamTransport.Refresh", e); }
            return c;
        }

        // A POP id packs its 3-4 letter code (e.g. "fra") into a uint.
        private static string Pop(SteamNetworkingPOPID id)
        {
            uint v = id.m_SteamNetworkingPOPID;
            if (v == 0) return "?";
            var s = new string(new[] { (char)((v >> 16) & 0xFF), (char)((v >> 8) & 0xFF), (char)(v & 0xFF) });
            char d = (char)(v >> 24);
            return d != 0 ? s + d : s;
        }
    }
}
