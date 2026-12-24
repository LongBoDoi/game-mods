// Three machines in one lobby (1 hosts, 2 and 3 are clients) run the real EmoteNet over a pretend Steam.
// Checks who sees an emote, whose it is, and how long it takes. Run with probe/run.sh.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

static class NetSim
{
    static readonly Dictionary<ulong, Type> nodes = new Dictionary<ulong, Type>();
    static readonly HashSet<ulong> without = new HashSet<ulong>();
    static int failed;

    static object On(ulong id, string method, params object[] args)
    {
        ulong was = World.Self;
        World.Self = id;
        try { return nodes[id].GetMethod(method).Invoke(null, args); }
        finally { World.Self = was; }
    }

    static void Run(float seconds)
    {
        for (float end = World.Now + seconds; World.Now < end; World.Now += 0.01f)
        {
            foreach (World.Event e in World.Queue.Where(q => q.At <= World.Now).OrderBy(q => q.At).ToArray()) { World.Queue.Remove(e); e.Do(); }
            foreach (ulong id in nodes.Keys) On(id, "Tick", !without.Contains(id));
        }
    }

    static void Check(string what, float within, params string[] expected)
    {
        float from = World.Now;
        Run(8f);
        string[] got = World.Shown.OrderBy(s => s).ToArray();
        bool ok = got.Length == expected.Length;
        for (int i = 0; ok && i < got.Length; i++)
            ok = got[i].StartsWith(expected[i] + " @") && float.Parse(got[i].Split('@')[1], System.Globalization.CultureInfo.InvariantCulture) - from <= within;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + " (sent @" + from.ToString("0.00") + "): " + string.Join(", ", got));
        if (!ok) failed++;
        World.Shown.Clear();
    }

    static int Main(string[] dlls)
    {
        World.Host = 1;
        for (ulong id = 1; id <= 3; id++)
        {
            ulong me = id;
            nodes[id] = Assembly.LoadFrom(dlls[id - 1]).GetType("EmoteSync.Node");
            World.Members.Add(id);
            World.Receive[id] = (from, data) => On(me, "Receive", from, data);
        }
        Run(6f);
        const float fast = 0.12f;   // two hops and a frame

        On(2, "Emote", "hi"); Check("client to host and client", fast, "1<2 hi", "3<2 hi");
        On(1, "Emote", "yo"); Check("host to both clients", fast, "2<1 yo", "3<1 yo");
        On(2, "Emote", "a"); On(2, "Emote", "b"); Check("two at once", fast, "1<2 a", "1<2 b", "3<2 a", "3<2 b");
        On(3, "Emote", new string('\u597d', 200)); Check("longest text", fast, "1<3 " + new string('\u597d', 200), "2<3 " + new string('\u597d', 200));

        byte[] forged = (byte[])On(3, "Forged", 1ul); forged[1] = 0xFF;
        On(2, "Receive", 3ul, forged); Check("a client can't speak for others", fast);

        without.Add(3); Run(6f);
        On(2, "Emote", "c"); Check("someone without Emote Sync doesn't slow the rest", fast, "1<2 c");
        without.Clear(); without.Add(1); Run(6f);
        World.Shown.Clear();   // 3 reads the last lobby data when it is back
        On(2, "Emote", "d"); Check("host without Emote Sync: still arrives, once", 4f, "3<2 d");
        return failed;
    }
}
