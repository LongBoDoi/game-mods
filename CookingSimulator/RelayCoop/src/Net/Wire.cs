using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace RelayCoop
{
    // Every packet: [Magic][Msg][origin slot][route] + payload.
    //   origin  the player slot that created the message (0 = host, 1..3 = clients)
    //   route   Route.Host: for the host only. Route.All: the host applies it and forwards it to
    //           every other ready client.
    // Message id ranges belong to one file each, so modules never clash:
    //     1- 19  Session.cs        20- 39  Players.cs       40- 79  Movables.cs
    //    80-109  Appliances.cs    110-139  GameFlow.cs     140-159  Snapshot.cs / Debug
    public enum Msg : byte
    {
        None = 0,

        // --- Session.cs ----------------------------------------------------------------------
        Hello = 1,          // client -> host: proto, mod version, name, steam id
        Welcome = 2,        // host -> client: your slot, player list
        Reject = 3,         // host -> client: reason, then disconnect
        PlayerList = 4,     // host -> all: slot, name, steam id, ready per player
        Chunk = 5,          // a piece of a big message (see Session.SendBig)
        WorldBegin = 6,     // host -> client: epoch; a snapshot follows (big message WorldData)
        WorldData = 7,      // big: the snapshot bytes
        WorldReady = 8,     // client -> host: epoch loaded, start sending me the world
        WorldLeft = 9,      // host -> all: host left the kitchen (to the menu)
        Ping = 10,
        Pong = 11,
        Bye = 12,           // either way: leaving, reason

        // --- Players.cs (20-39) --------------------------------------------------------------
        PlayerPose = 20,

        // --- Movables.cs (40-79) -------------------------------------------------------------
        MovableFirst = 40,
        MovableLast = 79,

        // --- Appliances.cs (80-109) ----------------------------------------------------------
        ApplianceFirst = 80,
        ApplianceLast = 109,

        // --- GameFlow.cs (110-139) -----------------------------------------------------------
        FlowFirst = 110,
        FlowLast = 139,

        // --- Snapshot.cs / Debug (140-159) ----------------------------------------------------
        MiscFirst = 140,
        MiscLast = 159,
    }

    public enum Route : byte { Host = 0, All = 1, Direct = 2 }

    public static class Wire
    {
        public const byte Magic = 0xC5;
        public const int HeaderSize = 4;
        // Bump when any message layout changes, or when ids or ownership are worked out differently; peers with
        // another number are refused at Hello.
        public const int Protocol = 3;

        public static Writer Begin(Msg msg) => new Writer(msg);
        public static Writer Begin(int msg) => new Writer((Msg)msg);
    }

    public sealed class Writer
    {
        private readonly MemoryStream ms = new MemoryStream(64);
        public readonly BinaryWriter W;
        public readonly Msg Msg;

        public Writer(Msg msg)
        {
            Msg = msg;
            W = new BinaryWriter(ms, Encoding.UTF8);
            W.Write(Wire.Magic); W.Write((byte)msg); W.Write((byte)0); W.Write((byte)0); // origin, route set on send
        }

        public int Length => (int)ms.Length;
        public byte[] Buffer => ms.GetBuffer();
        // The top bit of the route byte marks an unreliable message, so the host can forward a client's
        // message with the reliability it was sent with.
        internal void Stamp(int origin, Route route, bool reliable)
        {
            var b = ms.GetBuffer(); b[2] = (byte)origin; b[3] = (byte)((byte)route | (reliable ? 0 : 0x80));
        }
        public byte[] ToArray() => ms.ToArray();

        public Writer Byte(byte v) { W.Write(v); return this; }
        public Writer Bool(bool v) { W.Write(v); return this; }
        public Writer Short(short v) { W.Write(v); return this; }
        public Writer Int(int v) { W.Write(v); return this; }
        public Writer UInt(uint v) { W.Write(v); return this; }
        public Writer Long(long v) { W.Write(v); return this; }
        public Writer ULong(ulong v) { W.Write(v); return this; }
        public Writer Float(float v) { W.Write(v); return this; }
        public Writer Double(double v) { W.Write(v); return this; }
        public Writer Str(string s) { W.Write(s ?? ""); return this; }
        public Writer Vec3(Vector3 v) { W.Write(v.x); W.Write(v.y); W.Write(v.z); return this; }
        public Writer Vec4(Vector4 v) { W.Write(v.x); W.Write(v.y); W.Write(v.z); W.Write(v.w); return this; }
        public Writer Quat(Quaternion q) { W.Write(q.x); W.Write(q.y); W.Write(q.z); W.Write(q.w); return this; }
        public Writer Bytes(byte[] b) { W.Write(b?.Length ?? 0); if (b != null) W.Write(b); return this; }
        public Writer Bytes(byte[] b, int offset, int count) { W.Write(count); W.Write(b, offset, count); return this; }
    }

    public sealed class Reader
    {
        public readonly BinaryReader R;
        public readonly Msg Msg;
        public readonly int Origin;
        public readonly Route Route;
        public readonly bool Reliable;
        public readonly byte[] Data;
        public readonly int Length;

        public Reader(byte[] data, int length)
        {
            Data = data; Length = length;
            if (length < Wire.HeaderSize || data[0] != Wire.Magic) throw new InvalidDataException("not a Relay Co-op packet");
            Msg = (Msg)data[1]; Origin = data[2]; Route = (Route)(data[3] & 0x7F); Reliable = (data[3] & 0x80) == 0;
            R = new BinaryReader(new MemoryStream(data, Wire.HeaderSize, length - Wire.HeaderSize, false), Encoding.UTF8);
        }

        public bool AtEnd => R.BaseStream.Position >= R.BaseStream.Length;
        public byte Byte() => R.ReadByte();
        public bool Bool() => R.ReadBoolean();
        public short Short() => R.ReadInt16();
        public int Int() => R.ReadInt32();
        public uint UInt() => R.ReadUInt32();
        public long Long() => R.ReadInt64();
        public ulong ULong() => R.ReadUInt64();
        public float Float() => R.ReadSingle();
        public double Double() => R.ReadDouble();
        public string Str() => R.ReadString();
        public Vector3 Vec3() => new Vector3(R.ReadSingle(), R.ReadSingle(), R.ReadSingle());
        public Vector4 Vec4() => new Vector4(R.ReadSingle(), R.ReadSingle(), R.ReadSingle(), R.ReadSingle());
        public Quaternion Quat() => new Quaternion(R.ReadSingle(), R.ReadSingle(), R.ReadSingle(), R.ReadSingle());
        public byte[] Bytes()
        {
            int n = R.ReadInt32();
            if (n < 0 || n > Length) throw new InvalidDataException("bad byte array length");
            return R.ReadBytes(n);
        }
    }
}
