using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace RelayCoop
{
    // Plain TCP for two copies of the game on one PC or a LAN. Non-blocking sockets driven from Poll()
    // on the main thread. Frames: 4-byte little-endian length, then the message. "Unreliable" is TCP too.
    public sealed class TcpTransport : ITransport
    {
        private const int MaxFrame = 16 * 1024 * 1024;
        private const float ConnectTimeout = 10f;

        // A growable byte FIFO used for both the receive and the send side of a connection.
        private sealed class Bytes
        {
            public byte[] Buf = new byte[64 * 1024];
            public int Start, End;
            public int Count => End - Start;

            public void Reserve(int n)
            {
                if (End + n <= Buf.Length) return;
                if (Count + n <= Buf.Length) { Compact(); return; }
                var b = new byte[Math.Max(Buf.Length * 2, Count + n)];
                Buffer.BlockCopy(Buf, Start, b, 0, Count);
                End = Count; Start = 0; Buf = b;
            }

            public void Compact()
            {
                if (Start == 0) return;
                Buffer.BlockCopy(Buf, Start, Buf, 0, Count);
                End = Count; Start = 0;
            }

            public void Consume(int n) { Start += n; if (Start == End) Start = End = 0; }
        }

        private sealed class Conn
        {
            public int Id;
            public Socket Sock;
            public bool Connecting;   // client: non-blocking connect not finished yet
            public float StartedAt;
            public string Remote = "";
            public readonly Bytes In = new Bytes();
            public readonly Bytes Out = new Bytes();
            public string Error;      // set when the socket broke; Poll reports it
        }

        // loopbackOnly: the listener for the other windows on this PC (local co-op): 127.0.0.1 only, any free port.
        public TcpTransport(bool loopbackOnly = false) { loopback = loopbackOnly; }

        private readonly bool loopback;
        public int Port { get; private set; }
        public string Name => loopback ? "this PC" : "Direct (TCP)";
        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[], int> Received;

        private readonly Dictionary<int, Conn> conns = new Dictionary<int, Conn>();
        private readonly List<(int conn, string reason)> closedEvents = new List<(int, string)>();
        private Socket listener;
        private byte[] frame = new byte[64 * 1024];
        private int nextId = 1;
        private bool shut, polling;

        public bool StartHost(out string error)
        {
            error = null;
            int port = loopback ? 0 : Plugin.TcpPort.Value;
            try
            {
                listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.Bind(new IPEndPoint(loopback ? IPAddress.Loopback : IPAddress.Any, port));
                listener.Listen(8);
                listener.Blocking = false;
                Port = ((IPEndPoint)listener.LocalEndPoint).Port;
                Log.Info($"TCP host listening on {(loopback ? "127.0.0.1" : "all interfaces")} port {Port}");
                return true;
            }
            catch (Exception e)
            {
                error = $"cannot listen on port {port}: {e.Message}";
                Shutdown();
                return false;
            }
        }

        public bool Connect(string address, out string error)
        {
            error = null;
            if (!ParseAddress(address, out var host, out int port)) { error = $"'{address}' is not host[:port]"; return false; }
            try
            {
                var ip = IPAddress.TryParse(host, out var parsed) ? parsed
                    : Dns.GetHostAddresses(host).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                if (ip == null) { error = $"cannot find {host}"; return false; }
                var s = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, Blocking = false };
                try { s.Connect(new IPEndPoint(ip, port)); }
                catch (SocketException se) when (se.SocketErrorCode == SocketError.WouldBlock || se.SocketErrorCode == SocketError.InProgress) { }
                var c = Add(s, $"{ip}:{port}");
                c.Connecting = true;
                c.StartedAt = Time.realtimeSinceStartup;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                Shutdown();
                return false;
            }
        }

        internal static bool ParseAddress(string address, out string host, out int port)
        {
            host = address?.Trim() ?? "";
            port = Plugin.TcpPort.Value;
            int colon = host.LastIndexOf(':');
            // More than one colon is a bare IPv6 address, which has no port.
            if (colon >= 0 && host.IndexOf(':') == colon)
            {
                if (!int.TryParse(host.Substring(colon + 1), out port) || port <= 0 || port > 65535) return false;
                host = host.Substring(0, colon);
            }
            if (host.Length == 0) host = "127.0.0.1";
            return true;
        }

        private Conn Add(Socket s, string remote)
        {
            var c = new Conn { Id = nextId++, Sock = s, Remote = remote };
            conns[c.Id] = c;
            return c;
        }

        // ------------------------------------------------------------------ sending

        public void Send(int conn, byte[] data, int length, bool reliable)
        {
            if (shut || !conns.TryGetValue(conn, out var c) || c.Error != null) return;
            var o = c.Out;
            o.Reserve(4 + length);
            o.Buf[o.End] = (byte)length;
            o.Buf[o.End + 1] = (byte)(length >> 8);
            o.Buf[o.End + 2] = (byte)(length >> 16);
            o.Buf[o.End + 3] = (byte)(length >> 24);
            Buffer.BlockCopy(data, 0, o.Buf, o.End + 4, length);
            o.End += 4 + length;
            if (!c.Connecting) Flush(c);
        }

        private static void Flush(Conn c)
        {
            var o = c.Out;
            while (o.Count > 0 && c.Error == null)
            {
                int n = c.Sock.Send(o.Buf, o.Start, o.Count, SocketFlags.None, out var err);
                if (err == SocketError.WouldBlock) return;
                if (err != SocketError.Success) { c.Error = $"send failed: {err}"; return; }
                o.Consume(n);
            }
        }

        // ------------------------------------------------------------------ per frame

        public void Poll()
        {
            if (shut) return;
            foreach (var c in conns.Values) if (!c.Connecting) Flush(c);
            // Session calls Poll from inside Received to push a message out; only flushing is safe then.
            if (polling) return;
            polling = true;
            try
            {
                Accept();
                foreach (var c in conns.Values.ToList())
                {
                    if (shut) break;
                    if (!conns.ContainsKey(c.Id)) continue;
                    if (c.Connecting) CheckConnect(c);
                    if (!c.Connecting && c.Error == null) Read(c);
                    if (c.Error != null && conns.ContainsKey(c.Id)) { CloseSocket(c, false); closedEvents.Add((c.Id, c.Error)); }
                }
                while (!shut && closedEvents.Count > 0)
                {
                    var (id, why) = closedEvents[0];
                    closedEvents.RemoveAt(0);
                    Disconnected?.Invoke(id, why);
                }
            }
            finally { polling = false; }
        }

        private void Accept()
        {
            while (!shut && listener != null && listener.Poll(0, SelectMode.SelectRead))
            {
                Socket s;
                try { s = listener.Accept(); }
                catch (SocketException) { return; }
                s.NoDelay = true;
                s.Blocking = false;
                var c = Add(s, s.RemoteEndPoint?.ToString() ?? "?");
                Log.Info($"TCP connection {c.Id} from {c.Remote}");
                Connected?.Invoke(c.Id);
            }
        }

        private void CheckConnect(Conn c)
        {
            if (c.Sock.Poll(0, SelectMode.SelectError))
            {
                var code = (SocketError)(int)c.Sock.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error);
                c.Error = $"cannot reach {c.Remote}: {code}";
            }
            else if (c.Sock.Poll(0, SelectMode.SelectWrite))
            {
                c.Connecting = false;
                Connected?.Invoke(c.Id);
                if (!shut && conns.ContainsKey(c.Id)) Flush(c);
            }
            else if (Time.realtimeSinceStartup - c.StartedAt > ConnectTimeout)
                c.Error = $"cannot reach {c.Remote}: timed out";
        }

        private void Read(Conn c)
        {
            var i = c.In;
            while (c.Error == null)
            {
                i.Reserve(64 * 1024);
                int n = c.Sock.Receive(i.Buf, i.End, i.Buf.Length - i.End, SocketFlags.None, out var err);
                if (err == SocketError.WouldBlock) break;
                if (err != SocketError.Success) { c.Error = $"connection lost: {err}"; break; }
                if (n == 0) { c.Error = "closed by the other side"; break; }
                i.End += n;
            }
            // Deliver whole frames received so far, even if the socket broke right after them.
            while (!shut && conns.ContainsKey(c.Id) && i.Count >= 4)
            {
                int len = i.Buf[i.Start] | i.Buf[i.Start + 1] << 8 | i.Buf[i.Start + 2] << 16 | i.Buf[i.Start + 3] << 24;
                if (len < 0 || len > MaxFrame) { c.Error = $"bad frame length {len}"; return; }
                if (i.Count < 4 + len) break;
                if (frame.Length < len) frame = new byte[Math.Max(len, frame.Length * 2)];
                Buffer.BlockCopy(i.Buf, i.Start + 4, frame, 0, len);
                i.Consume(4 + len);
                Received?.Invoke(c.Id, frame, len);
            }
            i.Compact();
        }

        // ------------------------------------------------------------------ closing

        public void Disconnect(int conn, string reason)
        {
            if (shut || !conns.TryGetValue(conn, out var c)) return;
            CloseSocket(c, true);
            closedEvents.Add((conn, reason));
        }

        // Pushes out what is still queued (a refusal, a goodbye) with a short blocking send, then closes.
        private void CloseSocket(Conn c, bool drain)
        {
            conns.Remove(c.Id);
            try
            {
                if (drain && !c.Connecting && c.Error == null && c.Out.Count > 0)
                {
                    c.Sock.Blocking = true;
                    c.Sock.SendTimeout = 1000;
                    c.Sock.Send(c.Out.Buf, c.Out.Start, c.Out.Count, SocketFlags.None);
                }
                if (!c.Connecting && c.Error == null) c.Sock.Shutdown(SocketShutdown.Send);
            }
            catch (Exception e) { Log.Debug($"TCP close {c.Id}: {e.Message}"); }
            try { c.Sock.Close(); } catch { }
        }

        public void Shutdown()
        {
            if (shut) return;
            foreach (var c in conns.Values.ToList()) CloseSocket(c, true);
            try { listener?.Close(); } catch { }
            listener = null;
            shut = true;
            closedEvents.Clear();
            Connected = null; Disconnected = null; Received = null;
        }

        // ------------------------------------------------------------------ stats

        public int PingMs(int conn) => -1;
        public string Describe(int conn) => conns.TryGetValue(conn, out var c) ? $"direct TCP {c.Remote}" : "closed";
        public ulong RemoteSteamId(int conn) => 0;
    }
}
