using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RelayCoop
{
    public enum Role { None, Host, Client }
    public enum PeerState { Connecting, Loading, Ready }

    public sealed class Peer
    {
        public int Slot;              // 0 = host, 1..3 = clients
        public int Conn = -1;         // transport connection (host side only; -1 for entries a client mirrors)
        public string Name = "";
        public ulong SteamId;
        public PeerState State;
        public bool IsLocal;
        public int PingMs = -1;
        internal int Epoch;
        internal readonly Queue<byte[]> Pending = new Queue<byte[]>();   // reliable world messages held while Loading
        internal MemoryStream BigIn;  // a chunked message being reassembled
        internal int BigTotal;
        public override string ToString() => $"{Name} (P{Slot + 1})";
    }

    // Star topology: clients talk only to the host; the host applies a client's message and forwards it
    // to the other clients when it was sent with Route.All.
    //
    // World epochs: each time the host enters a kitchen (or a client joins while it is in one) the host
    // sends a full snapshot (WorldBegin + WorldData). From the moment the snapshot is captured, every
    // reliable world message for that client is queued and only flushed once the client reports
    // WorldReady, so the client sees one ordered stream: snapshot, then everything after it.
    // Message ids >= 20 are "world" messages: they are only exchanged with clients that are Ready.
    public static class Session
    {
        public const int FirstWorldMsg = 20;
        public const int MaxMessage = 64 * 1024 * 1024;
        private const int MaxPending = 50000;   // reliable world messages held for one loading client

        public static Role Role { get; private set; }
        public static bool Active => Role != Role.None;
        public static bool IsHost => Role == Role.Host;
        public static bool IsClient => Role == Role.Client;
        public static int LocalSlot { get; private set; }
        public static string LocalName { get; private set; } = "";
        public static ITransport Transport { get; private set; }
        public static int Epoch { get; private set; }
        // The local world is in sync and live: host in a shared kitchen, client finished loading the snapshot.
        public static bool WorldReady { get; private set; }
        // Players by slot, including this one (IsLocal).
        public static readonly SortedDictionary<int, Peer> Players = new SortedDictionary<int, Peer>();
        public static string Status { get; set; } = "";

        // Set by Sync/Snapshot.cs.
        public static Func<bool> HostCanShareWorld = () => false;   // host: is it in a kitchen that can be shared
        public static Func<byte[]> CaptureWorld;                     // host: the snapshot of the current kitchen
        public static Action<byte[]> LoadWorld;                      // client: load it, then call ClientWorldLoaded/Failed

        public static event Action Started;                 // after Host() / when a client is welcomed
        public static event Action<string> Ended;           // reason
        public static event Action<Peer> PlayerJoined;      // any peer, on every machine (from the player list)
        public static event Action<Peer> PlayerLeft;
        public static event Action<Peer> PlayerReady;       // host only: a client finished loading the current epoch
        public static event Action WorldEntered;            // local world became live and synced
        public static event Action WorldExited;             // local world stopped being synced (load, menu, leave)
        public static event Action NetTick;                 // 20 times a second while WorldReady
        public static event Action HostLeftKitchen;         // client: the host went back to the menu; any load in flight is stale

        public delegate void Handler(Reader r);
        private static readonly Handler[] handlers = new Handler[256];
        private static float tickTimer, pingTimer;
        private static int hostConn = -1;
        private static Peer hostPeerForClient;  // client: chunk reassembly + ping for the host connection

        // Set while a remote message is being applied, so local hooks don't send it straight back out.
        public static bool ApplyingRemote { get; private set; }

        public static void On(Msg msg, Handler h)
        {
            if (handlers[(int)msg] != null) Log.Warn($"Handler for {msg} replaced");
            handlers[(int)msg] = h;
        }

        // ------------------------------------------------------------------ start / stop

        public static bool Host(ITransport t)
        {
            if (Active) Leave("starting a new session");
            // Lets the players on this PC (local co-op) join next to the online ones at any time.
            if (!(t is MultiTransport)) t = new MultiTransport(t);
            if (!t.StartHost(out var err)) { Status = $"Could not host: {err}"; Log.Warn(Status); return false; }
            Attach(t);
            Role = Role.Host;
            LocalSlot = 0;
            LocalName = MakeLocalName();
            Players.Clear();
            Players[0] = new Peer { Slot = 0, Name = LocalName, SteamId = LocalSteamId(), State = PeerState.Ready, IsLocal = true };
            Status = $"Hosting over {t.Name}";
            Log.Info(Status);
            Fire(Started, "Started");
            PlayerJoined?.Invoke(Players[0]);
            HostWorldChanged();
            return true;
        }

        public static bool Join(ITransport t, string address)
        {
            if (Active) Leave("joining another session");
            if (!t.Connect(address, out var err)) { Status = $"Could not join: {err}"; Log.Warn(Status); return false; }
            Attach(t);
            Role = Role.Client;
            LocalSlot = -1;
            LocalName = MakeLocalName();
            Players.Clear();
            hostPeerForClient = new Peer { Slot = 0, Name = "host" };
            Status = $"Connecting over {t.Name}...";
            Log.Info($"Joining {address} over {t.Name}");
            return true;
        }

        public static void Leave(string reason)
        {
            if (!Active) return;
            Log.Info($"Leaving session: {reason}");
            var t = Transport;
            Detach();   // the last poll only pushes the goodbye out; nothing it receives may reach Session now
            try
            {
                var bye = Wire.Begin(Msg.Bye).Str(reason);
                bye.Stamp(Math.Max(LocalSlot, 0), Route.Direct, true);
                if (IsHost) foreach (var p in Players.Values) { if (!p.IsLocal && p.Conn >= 0) t.Send(p.Conn, bye.Buffer, bye.Length, true); }
                else if (hostConn >= 0) t.Send(hostConn, bye.Buffer, bye.Length, true);
                t.Poll();
            }
            catch (Exception e) { Guard.Report("Session.Leave bye", e); }
            Transport = t;
            End(reason);
        }

        private static void End(string reason)
        {
            if (Role == Role.None) return;
            var t = Transport;
            Detach();
            Guard.Run("Transport.Shutdown", () => t?.Shutdown());
            SetWorldReady(false);
            var left = Players.Values.Where(p => !p.IsLocal).ToList();
            Players.Clear();
            Role = Role.None;
            LocalSlot = 0;
            hostConn = -1;
            hostPeerForClient = null;
            Status = reason;
            foreach (var p in left) Fire(PlayerLeft, p, "PlayerLeft");
            Fire(Ended, reason, "Ended");
        }

        private static void Attach(ITransport t)
        {
            Transport = t;
            t.Connected += OnConnected;
            t.Disconnected += OnDisconnected;
            t.Received += OnReceived;
        }

        private static void Detach()
        {
            if (Transport == null) return;
            Transport.Connected -= OnConnected;
            Transport.Disconnected -= OnDisconnected;
            Transport.Received -= OnReceived;
            Transport = null;
        }

        // ------------------------------------------------------------------ per frame

        internal static void Update()
        {
            if (!Active) return;
            Transport.Poll();
            if (!Active) return;

            float dt = Time.unscaledDeltaTime;
            pingTimer += dt;
            if (pingTimer >= 1f)
            {
                pingTimer = 0f;
                var ping = Wire.Begin(Msg.Ping).Float(Time.realtimeSinceStartup);
                if (IsHost) foreach (var p in Players.Values) { if (!p.IsLocal && p.Conn >= 0) SendRaw(p.Conn, ping, Route.Direct, false); }
                else if (hostConn >= 0) SendRaw(hostConn, ping, Route.Direct, false);
                if (IsHost) foreach (var p in Players.Values) { if (!p.IsLocal && p.Conn >= 0) p.PingMs = Transport.PingMs(p.Conn) is int pm && pm >= 0 ? pm : p.PingMs; }
            }

            if (WorldReady)
            {
                tickTimer += dt;
                if (tickTimer >= 0.05f)
                {
                    tickTimer = Math.Min(tickTimer - 0.05f, 0.05f);
                    Fire(NetTick, "NetTick");
                }
            }
        }

        // ------------------------------------------------------------------ sending

        // To everyone else in the session. A client sends to the host, which applies it and forwards it.
        public static void SendAll(Writer w, bool reliable = true)
        {
            if (!Active) return;
            if (IsClient) { if (hostConn >= 0 && LocalSlot >= 0) SendRaw(hostConn, w, Route.All, reliable); return; }
            w.Stamp(0, Route.All, reliable);
            Broadcast(w.Buffer, w.Length, reliable, exceptSlot: 0, world: (int)w.Msg >= FirstWorldMsg);
        }

        // Only to the host (requests, client -> host state). No-op on the host itself.
        public static void SendToHost(Writer w, bool reliable = true)
        {
            if (IsClient && hostConn >= 0 && LocalSlot >= 0) SendRaw(hostConn, w, Route.Host, reliable);
        }

        // Host only: to one client.
        public static void SendTo(int slot, Writer w, bool reliable = true)
        {
            if (!IsHost || !Players.TryGetValue(slot, out var p) || p.IsLocal) return;
            w.Stamp(0, Route.Direct, reliable);
            SendToPeer(p, w.Buffer, w.Length, reliable, (int)w.Msg >= FirstWorldMsg);
        }

        private static void SendRaw(int conn, Writer w, Route route, bool reliable)
        {
            w.Stamp(Math.Max(LocalSlot, 0), route, reliable);
            SendBytes(conn, w.Buffer, w.Length, reliable);
        }

        private static void Broadcast(byte[] buf, int len, bool reliable, int exceptSlot, bool world)
        {
            foreach (var p in Players.Values)
                if (!p.IsLocal && p.Slot != exceptSlot) SendToPeer(p, buf, len, reliable, world);
        }

        private static void SendToPeer(Peer p, byte[] buf, int len, bool reliable, bool world)
        {
            if (p.Conn < 0) return;
            if (world)
            {
                if (p.State == PeerState.Connecting) return;
                if (p.State == PeerState.Loading)
                {
                    if (!reliable) return;   // poses etc. are stale by the time it has loaded
                    if (p.Pending.Count >= MaxPending)
                    {
                        // A client gives up loading after 120 s itself; one that never says WorldReady would grow this forever.
                        Log.Warn($"{p} never finished loading; disconnecting it");
                        p.State = PeerState.Connecting; p.Pending.Clear();
                        Transport.Disconnect(p.Conn, "did not finish loading");   // Disconnected fires on the next poll, not inside this loop
                        return;
                    }
                    var copy = new byte[len]; Buffer.BlockCopy(buf, 0, copy, 0, len);
                    p.Pending.Enqueue(copy);
                    return;
                }
            }
            SendBytes(p.Conn, buf, len, reliable);
        }

        // Splits reliable messages over the chunk size; the receiver reassembles them in OnReceived.
        private static void SendBytes(int conn, byte[] buf, int len, bool reliable)
        {
            if (len <= TransportLimits.ChunkSize) { Transport.Send(conn, buf, len, reliable); return; }
            if (!reliable) { Log.Warn($"Dropped a {len}-byte unreliable message"); return; }
            for (int off = 0; off < len; off += TransportLimits.ChunkSize)
            {
                int n = Math.Min(TransportLimits.ChunkSize, len - off);
                var c = Wire.Begin(Msg.Chunk).Int(len).Int(off).Bytes(buf, off, n);
                c.Stamp(Math.Max(LocalSlot, 0), Route.Direct, true);
                Transport.Send(conn, c.Buffer, c.Length, true);
            }
        }

        // ------------------------------------------------------------------ transport events

        private static void OnConnected(int conn)
        {
            if (IsHost)
            {
                Log.Info($"Connection {conn} opened; waiting for its hello");
                return;
            }
            hostConn = conn;
            Status = "Connected, saying hello...";
            var hello = Wire.Begin(Msg.Hello).Int(Wire.Protocol).Str(Plugin.Version).Str(LocalName).ULong(LocalSteamId());
            SendRaw(conn, hello, Route.Direct, true);
        }

        private static void OnDisconnected(int conn, string reason)
        {
            if (IsHost)
            {
                var p = Players.Values.FirstOrDefault(x => x.Conn == conn);
                if (p == null) return;
                Players.Remove(p.Slot);
                Log.Info($"{p} left: {reason}");
                Fire(PlayerLeft, p, "PlayerLeft");
                SendPlayerList();
                return;
            }
            if (conn == hostConn || hostConn < 0) End(string.IsNullOrEmpty(reason) ? "Lost the connection to the host" : $"Disconnected: {reason}");
        }

        private static void OnReceived(int conn, byte[] data, int len)
        {
            try { Receive(conn, data, len); }
            catch (Exception e) { Guard.Report($"Session: dropped a malformed message from connection {conn}", e); }
        }

        private static void Receive(int conn, byte[] data, int len)
        {
            Reader r;
            try { r = new Reader(data, len); }
            catch (Exception e) { Log.Warn($"Dropped a bad packet from {conn}: {e.Message}"); return; }

            Peer from = IsHost ? Players.Values.FirstOrDefault(x => x.Conn == conn) : hostPeerForClient;

            if (r.Msg == Msg.Chunk)
            {
                if (from == null && IsHost) return;
                HandleChunk(conn, from, r);
                return;
            }

            if (IsHost)
            {
                if (r.Msg == Msg.Hello) { HandleHello(conn, r); return; }
                if (from == null) return;                                       // no hello yet
                data[2] = (byte)from.Slot;                                      // a client can't claim another's slot
                r = new Reader(data, len);
                if ((int)r.Msg >= FirstWorldMsg)
                {
                    if (from.State != PeerState.Ready || !WorldReady) return;   // stale: from before its current load
                    Dispatch(r);
                    if (r.Route == Route.All) Broadcast(data, len, r.Reliable, exceptSlot: from.Slot, world: true);
                    return;
                }
                HandleSessionMsg(from, r);
                return;
            }

            // client
            if ((int)r.Msg >= FirstWorldMsg)
            {
                if (!WorldReady) return;
                Dispatch(r);
                return;
            }
            HandleSessionMsg(from, r);
        }

        private static void Dispatch(Reader r)
        {
            var h = handlers[(int)r.Msg];
            if (h == null) return;
            bool was = ApplyingRemote;
            ApplyingRemote = true;
            try { h(r); }
            catch (Exception e) { Guard.Report($"Handler {r.Msg}", e); }
            finally { ApplyingRemote = was; }
        }

        private static void HandleChunk(int conn, Peer from, Reader r)
        {
            var whole = Reassemble(from, r);
            if (whole != null) Receive(conn, whole, whole.Length);
        }

        /// <summary>Adds one chunk; returns the whole message once its last chunk is in, else null (SelfTest checks this).</summary>
        internal static byte[] Reassemble(Peer from, Reader r)
        {
            int total = r.Int(), off = r.Int();
            var bytes = r.Bytes();
            if (total <= 0 || total > MaxMessage || off < 0 || off + bytes.Length > total) { Log.Warn("Bad chunk"); return null; }
            if (off == 0) { from.BigIn = new MemoryStream(); from.BigTotal = total; }   // grows as chunks really arrive
            if (from.BigIn == null || from.BigIn.Length != off || from.BigTotal != total) { Log.Warn("Chunk out of order; dropped"); from.BigIn = null; return null; }
            from.BigIn.Write(bytes, 0, bytes.Length);
            if (from.BigIn.Length < total) return null;
            var whole = from.BigIn.ToArray();
            from.BigIn = null;
            // SendBytes never chunks a chunk; one nested inside another would recurse once per level and copy every time.
            if (whole.Length > 1 && whole[1] == (byte)Msg.Chunk) { Log.Warn("Chunk inside a chunk; dropped"); return null; }
            return whole;
        }

        // ------------------------------------------------------------------ session messages

        private static void HandleSessionMsg(Peer from, Reader r)
        {
            switch (r.Msg)
            {
                case Msg.Ping:
                {
                    var pong = Wire.Begin(Msg.Pong).Float(r.Float());
                    if (IsHost) SendRaw(from.Conn, pong, Route.Direct, false);
                    else if (hostConn >= 0) SendRaw(hostConn, pong, Route.Direct, false);
                    break;
                }
                case Msg.Pong:
                {
                    int ms = (int)((Time.realtimeSinceStartup - r.Float()) * 1000f);
                    if (from != null) from.PingMs = ms;
                    if (IsClient && Players.TryGetValue(0, out var hp)) hp.PingMs = ms;
                    break;
                }
                case Msg.Bye:
                {
                    string reason = r.Str();
                    if (IsHost) { Transport.Disconnect(from.Conn, reason); OnDisconnected(from.Conn, reason); }
                    else End($"The host left: {reason}");
                    break;
                }
                case Msg.WorldReady when IsHost:
                {
                    int epoch = r.Int();
                    if (!WorldReady || epoch != Epoch || from.Epoch != Epoch || from.State != PeerState.Loading) { Log.Info($"{from} reported epoch {epoch}, current is {Epoch}; ignored"); break; }
                    from.State = PeerState.Ready;
                    Log.Info($"{from} is in the kitchen; flushing {from.Pending.Count} queued messages");
                    while (from.Pending.Count > 0) { var b = from.Pending.Dequeue(); SendBytes(from.Conn, b, b.Length, true); }
                    Fire(PlayerReady, from, "PlayerReady");
                    SendPlayerList();
                    break;
                }
                case Msg.Welcome when IsClient: HandleWelcome(r); break;
                case Msg.Reject when IsClient: End($"The host refused: {r.Str()}"); break;
                case Msg.PlayerList when IsClient: HandlePlayerList(r); break;
                case Msg.WorldBegin when IsClient:
                {
                    Epoch = r.Int();
                    Status = "Loading the host's kitchen...";
                    Log.Info($"World epoch {Epoch} begins; waiting for the snapshot");
                    SetWorldReady(false);
                    break;
                }
                case Msg.WorldData when IsClient:
                {
                    int epoch = r.Int();
                    var bytes = r.Bytes();
                    if (epoch != Epoch) { Log.Info($"Snapshot for old epoch {epoch} ignored"); break; }
                    Log.Info($"Snapshot received: {bytes.Length / 1024} KB");
                    if (LoadWorld == null) { Leave("this copy can't load the host's kitchen"); break; }
                    try { LoadWorld(bytes); }
                    catch (Exception e) { Guard.Report("LoadWorld", e); ClientWorldFailed(e.Message); }
                    break;
                }
                case Msg.WorldLeft when IsClient:
                    Epoch = r.Int();
                    Status = "The host left the kitchen; waiting for it to open one";
                    SetWorldReady(false);
                    Fire(HostLeftKitchen, "HostLeftKitchen");
                    break;
            }
        }

        private static void HandleHello(int conn, Reader r)
        {
            int proto = r.Int(); string ver = r.Str(); string name = r.Str(); ulong sid = r.ULong();
            if (Players.Values.Any(p => p.Conn == conn)) return;
            string refuse = null;
            if (proto != Wire.Protocol) refuse = $"different Relay Co-op version (host {Plugin.Version}, you {ver})";
            int slot = -1;
            for (int s = 1; s < Plugin.MaxPlayers.Value && refuse == null; s++) if (!Players.ContainsKey(s)) { slot = s; break; }
            if (refuse == null && slot < 0) refuse = "the kitchen is full";
            if (refuse != null)
            {
                Log.Info($"Refused {name}: {refuse}");
                var rej = Wire.Begin(Msg.Reject).Str(refuse);
                SendRaw(conn, rej, Route.Direct, true);
                Transport.Poll();
                Transport.Disconnect(conn, refuse);
                return;
            }
            if (sid == 0) sid = Transport.RemoteSteamId(conn);
            if (Players.Values.Any(p => p.Name == name)) name = $"{name} {slot + 1}";
            var peer = new Peer { Slot = slot, Conn = conn, Name = name, SteamId = sid, State = PeerState.Connecting };
            Players[slot] = peer;
            Log.Info($"{peer} joined (Relay Co-op {ver})");
            SendRaw(conn, Wire.Begin(Msg.Welcome).Int(slot).Int(Epoch), Route.Direct, true);
            Fire(PlayerJoined, peer, "PlayerJoined");
            SendPlayerList();
            if (WorldReady) SendWorld(peer);
        }

        private static void HandleWelcome(Reader r)
        {
            LocalSlot = r.Int();
            Status = "Joined; waiting for the host's kitchen";
            Log.Info($"Welcomed as player {LocalSlot + 1}");
            Fire(Started, "Started");
        }

        private static void SendPlayerList()
        {
            if (!IsHost) return;
            var w = Wire.Begin(Msg.PlayerList).Int(Players.Count);
            foreach (var p in Players.Values) w.Int(p.Slot).Str(p.Name).ULong(p.SteamId).Bool(p.State == PeerState.Ready);
            w.Stamp(0, Route.Direct, true);
            foreach (var p in Players.Values) if (!p.IsLocal && p.Conn >= 0) SendBytes(p.Conn, w.Buffer, w.Length, true);
        }

        private static void HandlePlayerList(Reader r)
        {
            int n = r.Int();
            var seen = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                int slot = r.Int(); string name = r.Str(); ulong sid = r.ULong(); bool ready = r.Bool();
                seen.Add(slot);
                bool isNew = !Players.TryGetValue(slot, out var p);
                if (isNew) p = Players[slot] = new Peer { Slot = slot, IsLocal = slot == LocalSlot };
                p.Name = name; p.SteamId = sid; p.State = ready ? PeerState.Ready : PeerState.Loading;
                if (p.IsLocal) LocalName = name;
                if (isNew) Fire(PlayerJoined, p, "PlayerJoined");
            }
            foreach (var gone in Players.Keys.Where(s => !seen.Contains(s)).ToList())
            {
                var p = Players[gone];
                Players.Remove(gone);
                Fire(PlayerLeft, p, "PlayerLeft");
            }
        }

        // ------------------------------------------------------------------ world epochs

        // Host: call whenever the host's kitchen changes (entered, left, reloaded). Sends a new
        // snapshot to every client when the host is in a kitchen that can be shared.
        public static void HostWorldChanged()
        {
            if (!IsHost) return;
            bool can = false;
            try { can = HostCanShareWorld(); } catch (Exception e) { Guard.Report("HostCanShareWorld", e); }
            SetWorldReady(false);
            if (!can)
            {
                Epoch++;   // a snapshot still loading on a client is now stale; its WorldReady won't match
                var left = Wire.Begin(Msg.WorldLeft).Int(Epoch);
                left.Stamp(0, Route.Direct, true);
                foreach (var p in Players.Values) if (!p.IsLocal && p.Conn >= 0 && p.State != PeerState.Connecting)
                {
                    p.State = PeerState.Loading; p.Pending.Clear();
                    SendBytes(p.Conn, left.Buffer, left.Length, true);
                }
                Status = "Hosting; open a kitchen to play together";
                return;
            }
            Epoch++;
            SetWorldReady(true);
            Status = $"Hosting over {Transport.Name}";
            foreach (var p in Players.Values) if (!p.IsLocal && p.Conn >= 0) SendWorld(p);
        }

        private static void SendWorld(Peer p)
        {
            byte[] snap;
            try { snap = CaptureWorld?.Invoke(); }
            catch (Exception e) { Guard.Report("CaptureWorld", e); snap = null; }
            if (snap == null)
            {
                // Don't leave it Loading: world messages would queue for it forever.
                Log.Error($"No snapshot for {p}; refusing it");
                p.State = PeerState.Connecting; p.Pending.Clear();
                var rej = Wire.Begin(Msg.Reject).Str("the host could not share its kitchen");
                rej.Stamp(0, Route.Direct, true);
                SendBytes(p.Conn, rej.Buffer, rej.Length, true);
                return;
            }
            p.State = PeerState.Loading;
            p.Pending.Clear();
            p.Epoch = Epoch;
            var begin = Wire.Begin(Msg.WorldBegin).Int(Epoch);
            begin.Stamp(0, Route.Direct, true);
            SendBytes(p.Conn, begin.Buffer, begin.Length, true);
            var data = Wire.Begin(Msg.WorldData).Int(Epoch).Bytes(snap);
            data.Stamp(0, Route.Direct, true);
            SendBytes(p.Conn, data.Buffer, data.Length, true);
            Log.Info($"Sent the kitchen to {p}: {snap.Length / 1024} KB, epoch {Epoch}");
            SendPlayerList();
        }

        // Client: the snapshot finished loading and the kitchen is live.
        public static void ClientWorldLoaded()
        {
            if (!IsClient) return;
            var w = Wire.Begin(Msg.WorldReady).Int(Epoch);
            SendRaw(hostConn, w, Route.Direct, true);
            Status = "Playing together";
            Log.Info($"Kitchen loaded (epoch {Epoch})");
            SetWorldReady(true);
        }

        public static void ClientWorldFailed(string why)
        {
            Log.Error($"Could not load the host's kitchen: {why}");
            Leave($"could not load the host's kitchen: {why}");
        }

        private static void SetWorldReady(bool ready)
        {
            if (WorldReady == ready) return;
            WorldReady = ready;
            tickTimer = 0f;
            Fire(ready ? WorldEntered : WorldExited, ready ? "WorldEntered" : "WorldExited");
        }

        // ------------------------------------------------------------------ helpers

        public static Peer Get(int slot) => Players.TryGetValue(slot, out var p) ? p : null;
        public static string NameOf(int slot) => Players.TryGetValue(slot, out var p) ? p.Name : $"P{slot + 1}";

        private static string MakeLocalName()
        {
            string name = Environment.UserName;
            try { if (Steamworks.CallbackDispatcher.IsInitialized) name = Steamworks.SteamFriends.GetPersonaName(); }
            catch { }
            return name + LocalCoop.NameSuffix;
        }

        public static ulong LocalSteamId()
        {
            if (LocalCoop.IsGuest) return 0;   // the same Steam account as Player 1's window
            try { if (Steamworks.CallbackDispatcher.IsInitialized) return Steamworks.SteamUser.GetSteamID().m_SteamID; }
            catch { }
            return 0;
        }

        private static void Fire(Action e, string what) { try { e?.Invoke(); } catch (Exception ex) { Guard.Report($"Session.{what}", ex); } }
        private static void Fire<T>(Action<T> e, T arg, string what) { try { e?.Invoke(arg); } catch (Exception ex) { Guard.Report($"Session.{what}", ex); } }
    }
}
