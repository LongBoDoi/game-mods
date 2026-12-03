using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace GraphicsPlus
{
    /// <summary>
    /// The benchmark's own cost on the main thread while a test is measured: every piece of its
    /// code that runs in a frame is timed, by part (the chefs and fire, the on-screen strip, the
    /// Back check), so each test's log line shows how much of the frame was the benchmark rather
    /// than the game. The timer's own cost is measured too (an empty start/stop each frame).
    /// </summary>
    internal static class OwnTime
    {
        internal const int Play = 0, Fire = 1, Strip = 2, Back = 3, Timer = 4;
        private static readonly string[] Names = { "chefs", "fire", "strip", "Back", "timer" };

        private static int frame = -1;
        private static long frameTicks;
        private static readonly long[] parts = new long[5];
        private static long worstFrame, gcTicks;
        private static int frames, gcPauses, gcAtStart;
        private static bool on;

        internal static void Begin()
        {
            frame = -1;
            frameTicks = worstFrame = gcTicks = 0;
            gcPauses = 0;
            Array.Clear(parts, 0, parts.Length);
            frames = 0;
            on = true;
        }

        internal static void End() { on = false; }

        /// <summary>A test is being measured now.</summary>
        internal static bool Measuring { get { return on; } }

        internal static long Start()
        {
            if (!on) return 0;
            gcAtStart = GC.CollectionCount(0);
            return Stopwatch.GetTimestamp();
        }

        internal static void Stop(long start, int part)
        {
            if (!on || start == 0) return;
            long spent = Stopwatch.GetTimestamp() - start;
            // A garbage collection that happened to start inside this code stops the whole game,
            // whoever's memory filled the heap: kept apart, not counted as the benchmark's work.
            if (GC.CollectionCount(0) != gcAtStart) { gcPauses++; gcTicks += spent; return; }
            int now = UnityEngine.Time.frameCount;
            if (now != frame)
            {
                frame = now;
                frameTicks = 0;
                frames++;
                // What a start/stop pair costs by itself, once a frame.
                long t = Stopwatch.GetTimestamp();
                parts[Timer] += Stopwatch.GetTimestamp() - t;
            }
            frameTicks += spent;
            parts[part] += spent;
            if (frameTicks > worstFrame) worstFrame = frameTicks;
        }

        private static double Micro(long ticks) { return ticks * 1000000.0 / Stopwatch.Frequency; }

        internal static double AverageMicro
        {
            get { return frames > 0 ? Micro(parts[Play] + parts[Fire] + parts[Strip] + parts[Back]) / frames : 0.0; }
        }

        internal static string Summary()
        {
            if (frames == 0) return "own work not measured";
            var text = new System.Text.StringBuilder("own work ");
            text.Append(AverageMicro.ToString("0.0")).Append(" µs/frame (");
            for (int i = 0; i < parts.Length; i++)
                text.Append(i == 0 ? "" : ", ").Append(Names[i]).Append(' ').Append((Micro(parts[i]) / frames).ToString("0.0"));
            text.Append("), worst frame ").Append(Micro(worstFrame).ToString("0")).Append(" µs");
            if (gcPauses > 0) text.Append(", ").Append(gcPauses).Append(" GC pause(s) inside it, ").Append(Micro(gcTicks).ToString("0")).Append(" µs");
            return text.ToString();
        }

        /// <summary>Compiles the methods of <paramref name="types"/> now (Mono compiles each method
        /// the first time it runs, a stall of a millisecond or more), so that happens while the
        /// kitchen loads, not in a measured frame.</summary>
        internal static void Precompile(params Type[] types)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (Type type in types)
            {
                foreach (MethodInfo m in type.GetMethods(all))
                    if (!m.IsAbstract && !m.ContainsGenericParameters)
                        try { RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { }
                foreach (ConstructorInfo c in type.GetConstructors(all))
                    try { RuntimeHelpers.PrepareMethod(c.MethodHandle); } catch (Exception) { }
                foreach (Type nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                    Precompile(nested);
            }
        }
    }
}
