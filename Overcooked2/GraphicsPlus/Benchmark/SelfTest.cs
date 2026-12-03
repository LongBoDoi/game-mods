using System;
using System.Collections.Generic;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Checks of the benchmark's ladder, search and pass rule, run inside the game (they need the
    /// bound settings). Called by a test probe through reflection; logs one line per check and
    /// returns the number of failures.
    /// </summary>
    internal static class BenchSelfTest
    {
        internal static int Run()
        {
            int failed = 0;
            Action<bool, string> check = delegate(bool ok, string what)
            {
                if (!ok) failed++;
                Plugin.Log.LogInfo("SELFTEST " + (ok ? "PASS " : "FAIL ") + what);
            };

            int top = Math.Max(0, QualitySettings.names.Length - 1);
            List<BenchStep> ladder = Ladder.Build(top);
            check(ladder.Count > 10, "ladder has " + ladder.Count + " steps");

            int milestones = 0;
            for (int i = 0; i < ladder.Count; i++)
            {
                BenchStep step = ladder[i];
                if (step.Milestone >= 0)
                {
                    milestones++;
                    object[] row = Presets.Row(step.Milestone);
                    bool same = true;
                    for (int v = 0; v < row.Length; v++) if (!Equals(row[v], step.Values[v])) same = false;
                    check(same && step.GameLevel == Ladder.GameLevelOf(step.Milestone, top),
                        "step " + i + " is preset " + step.Milestone + " (level " + step.GameLevel + ")");
                }
                if (i == 0) continue;
                int differ = 0;
                for (int v = 0; v < step.Values.Length; v++) if (!Equals(step.Values[v], ladder[i - 1].Values[v])) differ++;
                bool levelOnly = differ == 0 && step.GameLevel != ladder[i - 1].GameLevel;
                if (!(differ == 1 || levelOnly)) check(false, "step " + i + " changes " + differ + " values");
            }
            check(milestones == Presets.HighestRow + 1, "milestones: " + milestones);
            check(ladder[0].Milestone == Presets.HighestRow && ladder[ladder.Count - 1].Milestone == 0, "Highest first, Super Low last");

            int worstTests = 0;
            for (int k = 0; k < ladder.Count; k++)
            {
                var search = new Search(ladder);
                int tests = 0;
                for (int s = search.Next(); s >= 0 && tests < 200; s = search.Next(), tests++) search.Report(s >= k);
                worstTests = Math.Max(worstTests, tests);
                if (search.Answer != k) check(false, "search with threshold " + k + " answered " + search.Answer);
            }
            check(worstTests <= 14, "search: every threshold found, at most " + worstTests + " tests");

            // The progress bar's estimate: MaxLeft never undercounts the tests still to come.
            bool bounded = true;
            int startBound = new Search(ladder).MaxLeft;
            for (int k = 0; k < ladder.Count; k++)
            {
                var search = new Search(ladder);
                var bounds = new List<int>();
                for (int s = search.Next(), n = 0; s >= 0 && n < 200; s = search.Next(), n++)
                {
                    bounds.Add(search.MaxLeft);
                    search.Report(s >= k);
                }
                for (int i = 0; i < bounds.Count; i++)
                    if (bounds[i] < bounds.Count - i) { bounded = false; check(false, "threshold " + k + ": test " + i + " bound " + bounds[i] + " < " + (bounds.Count - i)); }
                if (search.MaxLeft != 0) bounded = false;
                if (startBound < bounds.Count) bounded = false;
            }
            check(bounded, "MaxLeft bounds the tests left for every threshold (start " + startBound + ", worst " + worstTests + ")");

            var none = new Search(ladder);
            for (int s = none.Next(), n = 0; s >= 0 && n < 200; s = none.Next(), n++) none.Report(false);
            check(none.Answer == ladder.Count - 1, "nothing passes → Super Low");

            var cont = Search.Continue(ladder, 3);
            for (int s = cont.Next(), n = 0; s >= 0 && n < 200; s = cont.Next(), n++) cont.Report(s >= 7);
            check(cont.Answer == 7, "second kitchen from 3, passes from 7 → " + cont.Answer);
            var keep = Search.Continue(ladder, 3);
            keep.Report(true);
            check(keep.Answer == 3, "second kitchen passes at once → 3");

            check(FrameMeter.Passes(new FrameMeter.Result { AverageFps = 59.9f, P95FrameMs = 18f, Frames = 240 }, 60f), "V-Sync capped 59.9 fps passes");
            check(!FrameMeter.Passes(new FrameMeter.Result { AverageFps = 55f, P95FrameMs = 18f, Frames = 240 }, 60f), "55 fps fails");
            check(!FrameMeter.Passes(new FrameMeter.Result { AverageFps = 70f, P95FrameMs = 25f, Frames = 240 }, 60f), "70 fps with 25 ms stutters fails");
            check(FrameMeter.Target(50) == 50f && FrameMeter.Target(144) == 60f && FrameMeter.Target(0) == 60f, "target 50 Hz → 50, 144 → 60, unknown → 60");

            var meter = new FrameMeter();
            meter.Begin();
            for (int i = 0; i < 100; i++) meter.Add(i < 95 ? 0.01f : 0.05f);
            FrameMeter.Result r = meter.Measure();
            check(Math.Abs(r.P95FrameMs - 10f) < 0.01f && r.Frames == 100, "p95 of 95×10 ms + 5×50 ms is 10 ms (" + r.P95FrameMs + ")");

            meter.Begin();
            for (int i = 0; i < 240; i++) meter.Add(i == 100 ? 2f : 1f / 70f);
            r = meter.Measure();
            check(Math.Abs(r.AverageFps - 70f) < 0.5f, "one 2 s hitch in 240 frames at 70 fps reads 70 fps (" + r.AverageFps + ")");
            meter.Begin();
            for (int i = 0; i < 200; i++) meter.Add(i % 10 == 0 ? 0.1f : 1f / 70f);
            r = meter.Measure();
            check(r.AverageFps < 50f, "a 100 ms stall every 10th frame counts (" + r.AverageFps + " fps)");

            foreach (BenchStep step in ladder) Plugin.Log.LogInfo("LADDER " + step.Milestone + " L" + step.GameLevel + " " + step.Label);
            Plugin.Log.LogInfo("SELFTEST done, failed " + failed);
            return failed;
        }
    }
}
