using System;
using System.Collections.Generic;

namespace GraphicsPlus
{
    /// <summary>Frame times of one test and the pass rule.</summary>
    internal sealed class FrameMeter
    {
        internal struct Result
        {
            internal float AverageFps;
            internal float P95FrameMs;
            internal int Frames;
        }

        private readonly List<float> times = new List<float>(1024);

        /// <summary>The frame rate to hold: 60, or the monitor's refresh rate if that is lower.</summary>
        internal static float Target(int refreshRate)
        {
            return Math.Min(60f, refreshRate > 0 ? refreshRate : 60f);
        }

        internal void Begin() { times.Clear(); }

        internal void Add(float seconds) { if (seconds > 0f) times.Add(seconds); }

        internal Result Measure()
        {
            var result = new Result { Frames = times.Count };
            if (times.Count == 0) return result;
            var sorted = new List<float>(times);
            sorted.Sort();
            // A one-off hitch (a shader or texture loading for the new settings) is not the
            // settings' frame rate: frames over 4× the median are left out of the average when
            // they are rare (≤ 1 %). Frequent slow frames are stutter and count; p95 shows them too.
            float median = sorted[sorted.Count / 2];
            int slow = 0;
            foreach (float t in times) if (t > 4f * median) slow++;
            bool dropHitches = slow * 100 <= times.Count;
            float sum = 0f;
            int counted = 0;
            foreach (float t in times)
            {
                if (dropHitches && t > 4f * median) continue;
                sum += t;
                counted++;
            }
            result.AverageFps = counted / sum;
            result.P95FrameMs = sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * 0.95) - 1)] * 1000f;
            return result;
        }

        /// <summary>Holds the target: average ≥ 97 % of it, and 95 % of frames no slower than
        /// 1 / (85 % of it). V-Sync capping the average at the target still passes.</summary>
        internal static bool Passes(Result r, float target)
        {
            return r.Frames > 0 && r.AverageFps >= 0.97f * target && r.P95FrameMs <= 1000f / (0.85f * target);
        }

        /// <summary>Within 3 % of either pass line: worth measuring once more.</summary>
        internal static bool Borderline(Result r, float target)
        {
            float fpsLine = 0.97f * target, msLine = 1000f / (0.85f * target);
            return Math.Abs(r.AverageFps - fpsLine) <= 0.03f * fpsLine || Math.Abs(r.P95FrameMs - msLine) <= 0.03f * msLine;
        }

        /// <summary>Two runs of the same test, averaged.</summary>
        internal static Result Average(Result a, Result b)
        {
            return new Result
            {
                AverageFps = (a.AverageFps + b.AverageFps) / 2f,
                P95FrameMs = (a.P95FrameMs + b.P95FrameMs) / 2f,
                Frames = a.Frames + b.Frames,
            };
        }
    }

    /// <summary>
    /// Which ladder step to test next. First kitchen: the presets from the top down until one
    /// passes, then a binary search between it and the preset above for the highest step that
    /// passes. Second kitchen (<see cref="Continue"/>): from the first kitchen's answer down one
    /// step at a time until one passes. No Unity calls: driven by <see cref="Next"/> and
    /// <see cref="Report"/>.
    /// </summary>
    internal sealed class Search
    {
        private readonly List<int> milestones = new List<int>();
        private readonly int last;
        private int milestone;      // index into milestones while going down them
        private int low = -1;       // highest step known to fail (binary search)
        private int high = -1;      // lowest step known to pass
        private int testing = -1;
        private bool linear;        // second kitchen: one step at a time
        private int answer = -1;

        internal Search(List<BenchStep> ladder)
        {
            for (int i = 0; i < ladder.Count; i++) if (ladder[i].Milestone >= 0) milestones.Add(i);
            last = ladder.Count - 1;
        }

        /// <summary>The second kitchen: start at <paramref name="from"/>, go down until one passes.</summary>
        internal static Search Continue(List<BenchStep> ladder, int from)
        {
            var search = new Search(ladder) { linear = true, testing = from };
            return search;
        }

        internal bool Done { get { return answer >= 0; } }

        /// <summary>The most tests still to come before <see cref="Done"/>, the one
        /// <see cref="Next"/> gave included until it is reported. The second kitchen counts one:
        /// it usually agrees at once.</summary>
        internal int MaxLeft
        {
            get
            {
                if (Done) return 0;
                if (linear) return 1;
                if (high >= 0) return Halvings(high - low);
                // Going down the presets: passing at preset j (after j - milestone more fails)
                // leaves a binary search over the gap above it; failing them all ends the search.
                int worst = milestones.Count - milestone;
                for (int j = milestone; j < milestones.Count; j++)
                {
                    int gap = j == 0 ? 0 : milestones[j] - milestones[j - 1];
                    worst = Math.Max(worst, (j - milestone + 1) + Halvings(gap));
                }
                return worst;
            }
        }

        /// <summary>Tests a binary search needs at most to close a gap of <paramref name="gap"/> steps.</summary>
        private static int Halvings(int gap)
        {
            int n = 0;
            for (int span = 1; span < gap; span *= 2) n++;
            return n;
        }

        /// <summary>The highest step that passed (the last step if none did).</summary>
        internal int Answer { get { return answer; } }

        /// <summary>The step to test now, or -1 when done.</summary>
        internal int Next()
        {
            if (Done) return -1;
            if (linear) return testing;
            if (high < 0) return testing = milestones[milestone];
            return testing = (low + high) / 2;
        }

        internal void Report(bool passed)
        {
            if (Done || testing < 0) return;
            if (linear)
            {
                if (passed || testing >= last) answer = testing;
                else testing++;
                return;
            }
            if (high < 0)
            {
                if (passed)
                {
                    if (milestone == 0) { answer = testing; return; }
                    high = testing;
                    low = milestones[milestone - 1];
                }
                else if (milestone == milestones.Count - 1) { answer = last; return; }
                else { milestone++; return; }
            }
            else if (passed) high = testing;
            else low = testing;
            if (high - low <= 1) answer = high;
        }
    }
}
