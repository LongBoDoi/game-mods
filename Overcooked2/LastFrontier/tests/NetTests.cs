using System;
using System.Collections.Generic;
using LastFrontier.Net;

namespace LastFrontier.Tests
{
    public static class NetTests
    {
        private static int s_pass, s_fail;

        public static int Run()
        {
            s_pass = 0;
            s_fail = 0;
            Header();
            CutSizes();
            RoundTrips();
            Interleaved();
            Oversize();
            Broken();
            Revisions();
            Members();
            Console.WriteLine((s_fail == 0 ? "PASS " : "FAIL ") + s_pass + " passed, " + s_fail + " failed");
            return s_fail;
        }

        private static void Members()
        {
            Member m = Pieces.ParseMember("7|1.0.0|cc=1");
            Check(m != null && m.proto == 7 && m.chefCam, "proto and ChefCam on");
            m = Pieces.ParseMember("7|1.0.0");
            Check(m != null && m.proto == 7 && !m.chefCam, "an older value has no ChefCam");
            m = Pieces.ParseMember("3|8|cc=0");
            Check(m != null && m.proto == 3 && !m.chefCam, "ChefCam off");
            Check(Pieces.ParseMember("x") == null && Pieces.ParseMember("") == null && Pieces.ParseMember(null) == null, "garbage");
        }

        private static void Check(bool ok, string what)
        {
            if (ok) s_pass++;
            else
            {
                s_fail++;
                Console.WriteLine("FAIL " + what);
            }
        }

        private static byte[] Data(int n, int seed)
        {
            var b = new byte[n];
            for (int i = 0; i < n; i++) b[i] = (byte)(i * 31 + seed * 7 + (i >> 8));
            return b;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Feeds packets of one sender; returns the payloads that completed.
        private static List<byte[]> Feed(Rebuilder r, ulong sender, List<byte[]> packets, byte wantKind)
        {
            var done = new List<byte[]>();
            foreach (byte[] p in packets)
            {
                byte kind;
                byte[] payload;
                if (r.Add(sender, p, p.Length, out kind, out payload))
                {
                    Check(kind == wantKind, "kind kept");
                    done.Add(payload);
                }
            }
            return done;
        }

        private static void Header()
        {
            Check(Pieces.Overhead == 14 && Pieces.MaxBody == 1010, "header layout 5 + 9, body 1010");
            List<byte[]> one = Pieces.Cut(Pieces.Ack, 0xDEADBEEF, new byte[] { 1, 2, 3 });
            byte[] p = one[0];
            Check(p[0] == 0x00 && p[1] == 0xFF && p[2] == 'L' && p[3] == 'F' && p[4] == 'N', "prefix 00 FF L F N");
            Check(p[5] == Pieces.Ack && Pieces.GetU32(p, 6) == 0xDEADBEEF && Pieces.GetU16(p, 10) == 0 && Pieces.GetU16(p, 12) == 1, "header fields");
            Check(Pieces.IsOurs(p, p.Length) && !Pieces.IsOurs(p, 4) && !Pieces.IsOurs(new byte[] { 0, 0xFF, (byte)'E', (byte)'M', (byte)'S' }, 5), "IsOurs");
            Check(!Pieces.IsOurs(null, 0) && !Pieces.IsOurs(p, p.Length + 1), "IsOurs bad sizes");
        }

        private static void CutSizes()
        {
            int[] sizes = { 0, 1, Pieces.MaxBody - 1, Pieces.MaxBody, Pieces.MaxBody + 1, 3 * Pieces.MaxBody, 100000, Pieces.MaxMessage };
            foreach (int n in sizes)
            {
                List<byte[]> packets = Pieces.Cut(Pieces.Snapshot, 7, Data(n, 1));
                int want = Math.Max(1, (n + Pieces.MaxBody - 1) / Pieces.MaxBody);
                Check(packets != null && packets.Count == want, "piece count for " + n);
                if (packets == null) continue;
                bool fits = true;
                foreach (byte[] p in packets)
                    if (p.Length > Pieces.MaxPacket || p.Length < Pieces.Overhead) fits = false;
                Check(fits, "every packet <= 1024 bytes for " + n);
            }
        }

        private static void RoundTrips()
        {
            var r = new Rebuilder();
            int[] sizes = { 0, 5, Pieces.MaxBody, Pieces.MaxBody + 1, 25000, Pieces.MaxMessage };
            uint id = 1;
            foreach (int n in sizes)
            {
                byte[] data = Data(n, n);
                List<byte[]> done = Feed(r, 42, Pieces.Cut(Pieces.Snapshot, id++, data), Pieces.Snapshot);
                Check(done.Count == 1 && Same(done[0], data), "round trip " + n);
            }
            Check(r.Dropped == 0, "nothing dropped in order");
        }

        private static void Interleaved()
        {
            var r = new Rebuilder();
            byte[] a = Data(5000, 1), b = Data(3333, 2), c = Data(10, 3);
            List<byte[]> pa = Pieces.Cut(Pieces.Snapshot, 1, a), pb = Pieces.Cut(Pieces.Request, 1, b), pc = Pieces.Cut(Pieces.Ack, 9, c);
            var got = new Dictionary<ulong, byte[]>();
            int max = Math.Max(pa.Count, pb.Count);
            for (int i = 0; i < max; i++)
            {
                if (i < pa.Count) Collect(r, 100, pa[i], got);
                if (i < pb.Count) Collect(r, 200, pb[i], got);
                if (i == 1) Collect(r, 300, pc[0], got);
            }
            Check(got.ContainsKey(100) && Same(got[100], a), "interleaved sender A");
            Check(got.ContainsKey(200) && Same(got[200], b), "interleaved sender B");
            Check(got.ContainsKey(300) && Same(got[300], c), "single piece between others");

            // One sender, two messages back to back.
            var r2 = new Rebuilder();
            var both = new List<byte[]>(Pieces.Cut(Pieces.Snapshot, 5, a));
            both.AddRange(Pieces.Cut(Pieces.Snapshot, 6, b));
            List<byte[]> done = Feed(r2, 1, both, Pieces.Snapshot);
            Check(done.Count == 2 && Same(done[0], a) && Same(done[1], b), "back-to-back messages");
        }

        private static void Collect(Rebuilder r, ulong sender, byte[] p, Dictionary<ulong, byte[]> got)
        {
            byte kind;
            byte[] payload;
            if (r.Add(sender, p, p.Length, out kind, out payload)) got[sender] = payload;
        }

        private static void Oversize()
        {
            Check(Pieces.Cut(Pieces.Snapshot, 1, new byte[Pieces.MaxMessage + 1]) == null, "Cut refuses over 1 MB");

            // A forged header that claims more pieces than 1 MB allows is refused.
            List<byte[]> packets = Pieces.Cut(Pieces.Snapshot, 3, Data(Pieces.MaxBody * 2, 4));
            byte[] forged = (byte[])packets[0].Clone();
            Pieces.PutU16(forged, 12, Pieces.MaxPieces + 1);
            var r = new Rebuilder();
            byte kind;
            byte[] payload;
            Check(!r.Add(9, forged, forged.Length, out kind, out payload) && r.Dropped == 1, "forged piece count refused");

            // A packet over 1024 bytes is refused.
            var big = new byte[Pieces.MaxPacket + 1];
            Buffer.BlockCopy(packets[0], 0, big, 0, Pieces.Overhead);
            Check(!r.Add(9, big, big.Length, out kind, out payload), "packet over 1024 refused");

            // A short middle piece (not the last) is refused.
            byte[] shortMid = new byte[Pieces.Overhead + 10];
            Buffer.BlockCopy(packets[0], 0, shortMid, 0, Pieces.Overhead);
            Check(!r.Add(9, shortMid, shortMid.Length, out kind, out payload), "short non-last piece refused");
        }

        private static void Broken()
        {
            var r = new Rebuilder();
            byte[] a = Data(4000, 5), b = Data(2500, 6);
            List<byte[]> pa = Pieces.Cut(Pieces.Snapshot, 10, a);
            // Missing piece 1: the message never completes, and the next one still does.
            var lost = new List<byte[]>(pa);
            lost.RemoveAt(1);
            Check(Feed(r, 7, lost, Pieces.Snapshot).Count == 0, "missing piece gives nothing");
            List<byte[]> done = Feed(r, 7, Pieces.Cut(Pieces.Snapshot, 11, b), Pieces.Snapshot);
            Check(done.Count == 1 && Same(done[0], b), "recovers on the next message");

            // A new message starting before the old one ended replaces it.
            var r2 = new Rebuilder();
            var cut = new List<byte[]> { pa[0], pa[1] };
            cut.AddRange(Pieces.Cut(Pieces.Snapshot, 12, b));
            done = Feed(r2, 7, cut, Pieces.Snapshot);
            Check(done.Count == 1 && Same(done[0], b), "restart replaces a partial");

            // Pieces of different messages are not mixed.
            var r3 = new Rebuilder();
            List<byte[]> pb = Pieces.Cut(Pieces.Snapshot, 13, Data(4000, 8));
            done = Feed(r3, 7, new List<byte[]> { pa[0], pb[1], pa[1], pa[2], pa[3] }, Pieces.Snapshot);
            Check(done.Count == 0, "foreign piece breaks the partial");
        }

        private static void Revisions()
        {
            Check(Pieces.ShouldApply(false, 0, 0, 5, 1), "first snapshot applies");
            Check(Pieces.ShouldApply(true, 5, 3, 5, 4), "newer revision applies");
            Check(!Pieces.ShouldApply(true, 5, 4, 5, 4), "same revision ignored");
            Check(!Pieces.ShouldApply(true, 5, 4, 5, 2), "older revision ignored");
            Check(Pieces.ShouldApply(true, 5, 40, 6, 1), "new host epoch applies");

            Check(Pieces.NeedResend(false, 0, 0, 999, 999), "joining asks");
            Check(!Pieces.NeedResend(false, 0, 0, 999, 1), "asks at most every 2 s");
            Check(!Pieces.NeedResend(true, 4, 4, 1, 999), "fresh and current: no ask");
            Check(Pieces.NeedResend(true, 4, 6, 1, 999), "ack shows newer revision: ask");
            Check(Pieces.NeedResend(true, 4, 4, 6, 999), "no snapshot for 6 s: ask");
            Check(!Pieces.NeedResend(true, 4, 4, 4.9, 999), "heartbeat gap under 5 s: no ask");
        }
    }
}
