using System;

namespace RelayCoop
{
    // A connection-oriented message pipe. Session.cs is the only user.
    //
    // Contract every implementation keeps:
    //   - Everything runs on Unity's main thread: events fire only from inside Poll().
    //   - A host accepts many connections; a client has exactly one (to the host).
    //   - Reliable messages arrive once, in send order, per connection. Any size and any number of
    //     them may be sent at once: when the underlying send buffer is full the transport queues them
    //     itself and keeps sending from Poll(). Session never sees a "buffer full" error.
    //   - Unreliable messages may be dropped or arrive out of order; they are at most MaxUnreliable bytes.
    //   - Send() to a closed/unknown connection is a silent no-op.
    //   - Received's byte[] is only valid during the callback (implementations may reuse it).
    public interface ITransport
    {
        string Name { get; }                       // "Steam relay" / "Direct (TCP)"
        bool StartHost(out string error);
        bool Connect(string address, out string error);   // Steam: SteamID64 of the host. TCP: host[:port]
        void Send(int conn, byte[] data, int length, bool reliable);
        void Poll();
        void Disconnect(int conn, string reason);  // closes one connection; Disconnected fires for it
        void Shutdown();                           // closes everything; no events after this

        int PingMs(int conn);                      // -1 if unknown
        string Describe(int conn);                 // one line for the overlay, e.g. "relay 48 ms via fra"
        ulong RemoteSteamId(int conn);             // 0 if the transport does not know it

        event Action<int> Connected;               // host: a client connected. client: we reached the host
        event Action<int, string> Disconnected;    // conn, reason
        event Action<int, byte[], int> Received;   // conn, buffer, length
    }

    public static class TransportLimits
    {
        public const int MaxUnreliable = 1100;     // keep poses in one MTU
        public const int ChunkSize = 256 * 1024;   // Session splits bigger reliable messages into these
    }
}
