using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LastFrontier.Core;
using UnityEngine;

namespace LastFrontier.Net
{
    // Host-authoritative replication of World: whole snapshots with (epoch, revision), requests with a per-client seq, acks.
    public static class FrontierSync
    {
        private const float SendGap = 0.25f;       // at most 4 snapshots a second
        private const float Heartbeat = 2f;
        private const float RetryGap = 2f;
        private const int MaxSends = 3;

        private sealed class Pending
        {
            public int seq;
            public byte[] payload;
            public float sentAt;
            public int sends;
        }

        private static World s_world;
        private static bool s_started, s_host, s_has, s_dirty;
        private static int s_rev, s_epoch, s_seenRev;
        private static float s_lastSend = -999f, s_lastSnapshot = -999f, s_lastAsk = -999f;
        private static int s_seq = Environment.TickCount & 0x3FFFFFFF;
        private static readonly List<Pending> s_pending = new List<Pending>();
        private static readonly Dictionary<ulong, int> s_lastSeq = new Dictionary<ulong, int>();
        private static float s_roleAt = -999f;
        private static bool s_roleHost = true, s_roleOnline;
        private static bool s_warnedNoHandler;

        public static Func<Op, bool> OnRequest;
        public static Action OnSnapshot;

        // While running, the role chosen at Start (a lost lobby read must never turn a client into a host).
        public static bool IsHost
        {
            get
            {
                if (s_started) return s_host;
                Role();
                return s_roleHost;
            }
        }

        public static bool Online
        {
            get
            {
                Role();
                return s_roleOnline;
            }
        }

        public static World World { get { return s_world; } }
        public static int Revision { get { return s_rev; } }
        public static bool HasSnapshot { get { return s_has; } }

        private static void Role()
        {
            float now = Time.realtimeSinceStartup;
            if (now - s_roleAt < 0.5f && now >= s_roleAt) return;
            s_roleAt = now;
            s_roleHost = FrontierNet.IsHostNow();
            s_roleOnline = FrontierNet.OnlineNow();
        }

        public static void Start(World hostWorld)
        {
            s_roleAt = -999f;
            s_started = true;
            s_host = hostWorld != null;
            s_world = hostWorld ?? Sim.New("", 0);
            s_has = s_host;
            s_dirty = s_host;
            s_rev = 0;
            s_seenRev = 0;
            s_epoch = s_host ? (new System.Random().Next(1, int.MaxValue)) : 0;
            s_lastSend = -999f;
            s_lastSnapshot = -999f;
            s_lastAsk = -999f;
            s_pending.Clear();
            s_lastSeq.Clear();
            FrontierNet.Listening = true;
            if (s_host != FrontierNet.IsHostNow())
                Plugin.Log.LogWarning("Last Frontier: vai trò khi bắt đầu (chủ phòng=" + s_host + ") khác với trò chơi.");
        }

        public static void Stop()
        {
            if (s_started && s_host && s_dirty) Flush(Time.realtimeSinceStartup);
            s_started = false;
            s_pending.Clear();
            FrontierNet.Listening = false;
        }

        public static void Commit()
        {
            if (s_started && s_host) s_dirty = true;
        }

        public static void Request(Op op)
        {
            if (op == null) return;
            if (IsHost)
            {
                Handle(op);
                return;
            }
            if (!s_started) return;
            s_seq = (s_seq + 1) & 0x7FFFFFFF;
            op.seq = s_seq;
            byte[] json = Encoding.UTF8.GetBytes(Json.Write(op));
            var payload = new byte[4 + json.Length];
            Pieces.PutU32(payload, 0, (uint)op.seq);
            Buffer.BlockCopy(json, 0, payload, 4, json.Length);
            var p = new Pending { seq = op.seq, payload = payload };
            s_pending.Add(p);
            SendPending(p, Time.realtimeSinceStartup);
        }

        public static bool LobbyOk(out string missing)
        {
            missing = "";
            try
            {
                missing = FrontierNet.Check() ?? "";
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.LobbyOk", e);
                missing = "?";
            }
            return missing.Length == 0;
        }

        public static void Tick()
        {
            try
            {
                FrontierNet.Tick();
                List<FrontierNet.Message> inbox = FrontierNet.Drain();
                if (!s_started) return;
                float now = Time.realtimeSinceStartup;
                for (int i = 0; i < inbox.Count; i++) Receive(inbox[i], now);
                if (!s_started) return;
                if (s_host) HostTick(now);
                else ClientTick(now);
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.Tick", e);
            }
        }

        private static void HostTick(float now)
        {
            if (s_dirty && now - s_lastSend >= SendGap) Flush(now);
            else if (now - s_lastSend >= Heartbeat)
            {
                Broadcast(now);
                ForgetGone();
            }
        }

        // A player who left and comes back may restart their seq lower.
        private static void ForgetGone()
        {
            if (s_lastSeq.Count == 0) return;
            var gone = new List<ulong>();
            foreach (ulong id in s_lastSeq.Keys)
                if (!FrontierNet.IsMember(id)) gone.Add(id);
            for (int i = 0; i < gone.Count; i++) s_lastSeq.Remove(gone[i]);
        }

        private static void Flush(float now)
        {
            s_rev++;
            s_dirty = false;
            Broadcast(now);
        }

        private static void Broadcast(float now)
        {
            s_lastSend = now;
            if (!Online) return;
            FrontierNet.SendAll(Pieces.Snapshot, SnapshotPayload());
        }

        private static byte[] SnapshotPayload()
        {
            byte[] json = Encoding.UTF8.GetBytes(Json.Write(s_world));
            var payload = new byte[8 + json.Length];
            Pieces.PutU32(payload, 0, (uint)s_epoch);
            Pieces.PutU32(payload, 4, (uint)s_rev);
            Buffer.BlockCopy(json, 0, payload, 8, json.Length);
            return payload;
        }

        private static void ClientTick(float now)
        {
            if (!Online) return;
            ulong owner = FrontierNet.Owner();
            if (owner == 0) return;
            if (Pieces.NeedResend(s_has, s_rev, s_seenRev, now - s_lastSnapshot, now - s_lastAsk))
            {
                s_lastAsk = now;
                FrontierNet.Send(owner, Pieces.Resend, new byte[0]);
            }
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                Pending p = s_pending[i];
                if (now - p.sentAt < RetryGap) continue;
                if (p.sends >= MaxSends)
                {
                    Plugin.Log.LogWarning("Last Frontier: chủ phòng không trả lời yêu cầu #" + p.seq.ToString(CultureInfo.InvariantCulture) + ", bỏ qua.");
                    s_pending.RemoveAt(i);
                    continue;
                }
                SendPending(p, now);
            }
        }

        private static void SendPending(Pending p, float now)
        {
            p.sentAt = now;
            p.sends++;
            ulong owner = FrontierNet.Owner();
            if (owner != 0) FrontierNet.Send(owner, Pieces.Request, p.payload);
        }

        private static void Receive(FrontierNet.Message m, float now)
        {
            byte[] b = m.payload;
            switch (m.kind)
            {
                case Pieces.Snapshot:
                    if (s_host || b.Length < 8 || m.from != FrontierNet.Owner()) return;
                    ApplySnapshot((int)Pieces.GetU32(b, 0), (int)Pieces.GetU32(b, 4), b, now);
                    return;
                case Pieces.Ack:
                    if (s_host || b.Length < 12 || m.from != FrontierNet.Owner()) return;
                    int acked = (int)Pieces.GetU32(b, 0);
                    s_pending.RemoveAll(p => p.seq == acked);
                    if ((int)Pieces.GetU32(b, 4) == s_epoch) s_seenRev = Math.Max(s_seenRev, (int)Pieces.GetU32(b, 8));
                    return;
                case Pieces.Request:
                    if (!s_host || b.Length < 4 || !FrontierNet.IsMember(m.from)) return;
                    HostRequest(m.from, (int)Pieces.GetU32(b, 0), b);
                    return;
                case Pieces.Resend:
                    if (!s_host || !FrontierNet.IsMember(m.from)) return;
                    FrontierNet.Send(m.from, Pieces.Snapshot, SnapshotPayload());
                    return;
            }
        }

        private static void ApplySnapshot(int epoch, int rev, byte[] b, float now)
        {
            if (!Pieces.ShouldApply(s_has, s_epoch, s_rev, epoch, rev))
            {
                if (epoch == s_epoch && rev == s_rev) s_lastSnapshot = now;   // the host's heartbeat
                return;
            }
            World w;
            try
            {
                w = Json.Read<World>(Encoding.UTF8.GetString(b, 8, b.Length - 8));
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.Snapshot", e);
                return;
            }
            if (w == null) return;
            s_world = w;
            s_epoch = epoch;
            s_rev = rev;
            s_seenRev = Math.Max(s_seenRev, rev);
            s_has = true;
            s_lastSnapshot = now;
            if (OnSnapshot == null) return;
            try
            {
                OnSnapshot();
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.OnSnapshot", e);
            }
        }

        private static void HostRequest(ulong from, int seq, byte[] b)
        {
            int last;
            bool seen = s_lastSeq.TryGetValue(from, out last) && seq <= last;
            if (!seen)
            {
                s_lastSeq[from] = seq;
                Op op = null;
                try
                {
                    op = Json.Read<Op>(Encoding.UTF8.GetString(b, 4, b.Length - 4));
                }
                catch (Exception e)
                {
                    Plugin.Fail("Net.Request", e);
                }
                if (op != null)
                {
                    op.seq = seq;
                    // A client may only act as one of its own players.
                    string own = from.ToString(CultureInfo.InvariantCulture) + ".";
                    if (op.who == null || !op.who.StartsWith(own, StringComparison.Ordinal)) op.who = own + "0";
                    Handle(op);
                }
            }
            var ack = new byte[12];
            Pieces.PutU32(ack, 0, (uint)seq);
            Pieces.PutU32(ack, 4, (uint)s_epoch);
            Pieces.PutU32(ack, 8, (uint)s_rev);
            FrontierNet.Send(from, Pieces.Ack, ack);
        }

        private static void Handle(Op op)
        {
            if (OnRequest == null)
            {
                if (!s_warnedNoHandler) Plugin.Log.LogWarning("Last Frontier: chưa có OnRequest, bỏ yêu cầu " + op.kind);
                s_warnedNoHandler = true;
                return;
            }
            try
            {
                if (OnRequest(op)) Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Net.OnRequest", e);
            }
        }
    }
}
