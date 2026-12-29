using System;
using System.Collections.Generic;
using System.Linq;

namespace RelayCoop
{
    // A host listening on several transports at once, as one: online friends over the Steam relay (or a
    // LAN over TCP) and the players on this PC over loopback TCP. Session wraps every host transport in
    // one, so the loopback listener can be added whenever the first local window opens.
    // Each sub-transport keeps its own connection ids; this hands out its own and maps them.
    public sealed class MultiTransport : ITransport
    {
        private readonly List<ITransport> subs = new List<ITransport>();
        private readonly Dictionary<int, (ITransport t, int conn)> byId = new Dictionary<int, (ITransport, int)>();
        private readonly Dictionary<(ITransport, int), int> ids = new Dictionary<(ITransport, int), int>();
        private int nextId = 1;
        private bool hosting, shut;

        public MultiTransport(ITransport first) { subs.Add(first); }

        public string Name => string.Join(" + ", subs.Select(s => s.Name));
        public bool Has(ITransport t) => subs.Contains(t);

        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[], int> Received;

        public bool StartHost(out string error)
        {
            error = null;
            foreach (var t in subs)
            {
                if (!t.StartHost(out error)) { Shutdown(); return false; }
                Hook(t);
            }
            hosting = true;
            return true;
        }

        /// <summary>Starts one more listener while already hosting.</summary>
        public bool AddHost(ITransport t, out string error)
        {
            error = null;
            if (!hosting || shut) { error = "not hosting"; return false; }
            if (!t.StartHost(out error)) return false;
            Hook(t);
            subs.Add(t);
            return true;
        }

        public bool Connect(string address, out string error)
        {
            error = "a combined transport only hosts";
            return false;
        }

        private void Hook(ITransport t)
        {
            t.Connected += c =>
            {
                int id = nextId++;
                byId[id] = (t, c);
                ids[(t, c)] = id;
                Connected?.Invoke(id);
            };
            t.Disconnected += (c, reason) =>
            {
                if (!ids.TryGetValue((t, c), out int id)) return;
                ids.Remove((t, c));
                byId.Remove(id);
                Disconnected?.Invoke(id, reason);
            };
            t.Received += (c, buf, len) =>
            {
                if (ids.TryGetValue((t, c), out int id)) Received?.Invoke(id, buf, len);
            };
        }

        public void Send(int conn, byte[] data, int length, bool reliable)
        {
            if (byId.TryGetValue(conn, out var m)) m.t.Send(m.conn, data, length, reliable);
        }

        public void Poll()
        {
            if (shut) return;
            // A handler may add a listener (or shut everything down) while we poll.
            foreach (var t in subs.ToArray())
            {
                if (shut) return;
                t.Poll();
            }
        }

        public void Disconnect(int conn, string reason)
        {
            if (byId.TryGetValue(conn, out var m)) m.t.Disconnect(m.conn, reason);
        }

        public void Shutdown()
        {
            if (shut) return;
            shut = true;
            foreach (var t in subs) { try { t.Shutdown(); } catch (Exception e) { Log.Warn($"Shutting down {t.Name}: {e.Message}"); } }
            byId.Clear();
            ids.Clear();
            Connected = null; Disconnected = null; Received = null;
        }

        public int PingMs(int conn) => byId.TryGetValue(conn, out var m) ? m.t.PingMs(m.conn) : -1;
        public string Describe(int conn) => byId.TryGetValue(conn, out var m) ? m.t.Describe(m.conn) : "closed";
        public ulong RemoteSteamId(int conn) => byId.TryGetValue(conn, out var m) ? m.t.RemoteSteamId(m.conn) : 0;
    }
}
