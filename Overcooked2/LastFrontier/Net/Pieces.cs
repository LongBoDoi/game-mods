using System;
using System.Collections.Generic;
using System.IO;

namespace LastFrontier.Net
{
    // Pure packet logic (no game, Unity or Steam types) so tests/NetTests.cs runs it under plain mono.
    // Packet: 00 FF 'L' 'F' 'N' | kind u8 | message id u32 | piece index u16 | piece count u16 | body.
    public sealed class Member
    {
        public int proto;
        public bool chefCam;   // ChefCam runs there with its views on: that machine shows each local player their own place
    }

    public static class Pieces
    {
        public static readonly byte[] Prefix = { 0x00, 0xFF, (byte)'L', (byte)'F', (byte)'N' };
        public const int MaxPacket = 1024;   // OnlineMultiplayerConfig.MaxTransportMessageSize: the game never reads a bigger packet
        public const int HeaderSize = 9;
        public const int Overhead = 5 + HeaderSize;
        public const int MaxBody = MaxPacket - Overhead;
        public const int MaxMessage = 1 << 20;
        public const int MaxPieces = (MaxMessage + MaxBody - 1) / MaxBody;

        public const byte Snapshot = 1;   // host -> all: epoch, revision, Json(World)
        public const byte Request = 2;    // client -> host: seq, Json(Op)
        public const byte Ack = 3;        // host -> client: seq, epoch, revision
        public const byte Resend = 4;     // client -> host: send me the current snapshot

        public const int ResendSeconds = 2;
        public const int FreshSeconds = 5;

        /// <summary>A lobby member's "lastfrontier" value, "proto|version[|cc=0|1]" (no cc = an older build, no ChefCam); null if unreadable.</summary>
        public static Member ParseMember(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            string[] parts = value.Split('|');
            int proto;
            if (!int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out proto)) return null;
            var m = new Member { proto = proto };
            for (int i = 2; i < parts.Length; i++) if (parts[i] == "cc=1") m.chefCam = true;
            return m;
        }

        public static bool IsOurs(byte[] data, int size)
        {
            if (data == null || size < Prefix.Length || size > data.Length) return false;
            for (int i = 0; i < Prefix.Length; i++)
                if (data[i] != Prefix[i]) return false;
            return true;
        }

        // Whole packets, each at most MaxPacket bytes; null when the payload is over MaxMessage.
        public static List<byte[]> Cut(byte kind, uint message, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            if (payload.Length > MaxMessage) return null;
            int count = Math.Max(1, (payload.Length + MaxBody - 1) / MaxBody);
            var packets = new List<byte[]>(count);
            for (int i = 0; i < count; i++)
            {
                int offset = i * MaxBody;
                int len = Math.Min(MaxBody, payload.Length - offset);
                var p = new byte[Overhead + len];
                Buffer.BlockCopy(Prefix, 0, p, 0, Prefix.Length);
                p[5] = kind;
                PutU32(p, 6, message);
                PutU16(p, 10, i);
                PutU16(p, 12, count);
                Buffer.BlockCopy(payload, offset, p, Overhead, len);
                packets.Add(p);
            }
            return packets;
        }

        // Client applies a snapshot when it has none, the host restarted (new epoch), or it is newer.
        public static bool ShouldApply(bool hasSnapshot, int haveEpoch, int haveRevision, int epoch, int revision)
        {
            return !hasSnapshot || epoch != haveEpoch || revision > haveRevision;
        }

        // Client asks the host again: never more than every ResendSeconds, and only when it has nothing,
        // knows of a newer revision (from an ack), or heard no snapshot (the host repeats one every 2 s) for FreshSeconds.
        public static bool NeedResend(bool hasSnapshot, int haveRevision, int seenRevision, double sinceSnapshot, double sinceAsk)
        {
            if (sinceAsk < ResendSeconds) return false;
            return !hasSnapshot || seenRevision > haveRevision || sinceSnapshot > FreshSeconds;
        }

        public static void PutU16(byte[] b, int at, int v)
        {
            b[at] = (byte)(v >> 8);
            b[at + 1] = (byte)v;
        }

        public static int GetU16(byte[] b, int at)
        {
            return (b[at] << 8) | b[at + 1];
        }

        public static void PutU32(byte[] b, int at, uint v)
        {
            b[at] = (byte)(v >> 24);
            b[at + 1] = (byte)(v >> 16);
            b[at + 2] = (byte)(v >> 8);
            b[at + 3] = (byte)v;
        }

        public static uint GetU32(byte[] b, int at)
        {
            return ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3];
        }
    }

    // Rebuilds messages per sender. Our pieces arrive in order (reliable channel), so one partial message
    // per sender is enough; anything out of order drops it and the snapshot heartbeat or a resend repairs.
    public sealed class Rebuilder
    {
        private sealed class Partial
        {
            public byte kind;
            public uint message;
            public int count;
            public int next;
            public MemoryStream data;
        }

        private readonly Dictionary<ulong, Partial> _parts = new Dictionary<ulong, Partial>();

        public int Dropped;

        // True when this packet completed a message.
        public bool Add(ulong sender, byte[] packet, int size, out byte kind, out byte[] payload)
        {
            kind = 0;
            payload = null;
            if (!Pieces.IsOurs(packet, size) || size < Pieces.Overhead || size > Pieces.MaxPacket)
            {
                Dropped++;
                return false;
            }
            byte k = packet[5];
            uint message = Pieces.GetU32(packet, 6);
            int index = Pieces.GetU16(packet, 10);
            int count = Pieces.GetU16(packet, 12);
            int len = size - Pieces.Overhead;
            if (count < 1 || count > Pieces.MaxPieces || index >= count || (index < count - 1 && len != Pieces.MaxBody))
            {
                Forget(sender);
                Dropped++;
                return false;
            }
            if (count == 1)
            {
                Forget(sender);
                kind = k;
                payload = new byte[len];
                Buffer.BlockCopy(packet, Pieces.Overhead, payload, 0, len);
                return true;
            }

            Partial part;
            _parts.TryGetValue(sender, out part);
            if (index == 0)
            {
                if (part != null) Dropped++;
                part = new Partial { kind = k, message = message, count = count, data = new MemoryStream(Math.Min(count * Pieces.MaxBody, 64 * 1024)) };
                _parts[sender] = part;
            }
            else if (part == null || part.message != message || part.kind != k || part.count != count || part.next != index)
            {
                Forget(sender);
                Dropped++;
                return false;
            }
            if (part.data.Length + len > Pieces.MaxMessage)
            {
                Forget(sender);
                Dropped++;
                return false;
            }
            part.data.Write(packet, Pieces.Overhead, len);
            part.next = index + 1;
            if (part.next < count) return false;
            _parts.Remove(sender);
            kind = part.kind;
            payload = part.data.ToArray();
            return true;
        }

        public void Forget(ulong sender)
        {
            _parts.Remove(sender);
        }

        public void Clear()
        {
            _parts.Clear();
        }
    }
}
