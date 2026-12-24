// Plays the rounds and prints what came of them; run.sh starts it.
// sim.exe <file>: each dish alone. sim.exe <file> <bots> <rounds> <seconds> [trace]: a line of the table; with trace the last of these
// rounds alone, job by job.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace ChefBots
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Kitchen.Load(args[0]);
            if (args.Length == 1)
            {
                List<OrderDefinitionNode> never = Kitchen.Dishes.FindAll(d => Play(1, 1, 150f, new List<OrderDefinitionNode> { d }).Dishes == 0);
                Console.WriteLine("each dish alone, one bot, 150 s: {0} of {1} served", Kitchen.Dishes.Count - never.Count, Kitchen.Dishes.Count);
                foreach (OrderDefinitionNode d in never) Console.WriteLine("  never: " + d.name + " (zone " + d.Zone + ")");
                return never.Count > 0 ? 1 : 0;
            }
            Kitchen.Trace = args.Length > 4;
            int bots = int.Parse(args[1]), n = int.Parse(args[2]);
            var r = (Kitchen.Trace ? Enumerable.Range(n, 1) : Enumerable.Range(1, n)).Select(seed => Play(bots, seed, float.Parse(args[3]), Kitchen.Dishes)).ToList();
            Console.WriteLine("bots  score  dishes  burnt  expired  wrong  dropped   each round");
            Console.WriteLine("{0,4}{1,7:F0}{2,8:F1}{3,7:F1}{4,9:F1}{5,7:F1}{6,9:F1}   {7}",
                bots, r.Average(s => s.Score), r.Average(s => s.Dishes), r.Average(s => s.Burnt), r.Average(s => s.Expired),
                r.Average(s => s.Wrong), r.Average(s => s.Dropped), string.Join(" ", r.Select(s => s.Score)));
            return 0;
        }

        /// <summary>One round with orders from this menu; with a menu of one dish, until it is served.</summary>
        private static TeamMonitor.TeamScoreStats Play(int bots, int seed, float seconds, List<OrderDefinitionNode> menu)
        {
            Brain.Reset();
            Kitchen.Open(bots, seed, menu);
            for (int frame = 0; frame < (int)(seconds * 55f) && (menu.Count > 1 || Kitchen.Score.Dishes == 0); frame++)
            {
                Time.time = frame / 55f;
                Kitchen.RoundLeft = seconds - Time.time;
                Kitchen.Tick();
                Brain.Update();
            }
            // the planner's Menu says nothing itself when it can't read the round's data
            if (Menu.All.Count != Kitchen.Dishes.Count) throw new Exception("Menu (Ahead.cs) reads something that Engine.cs doesn't have");
            return Kitchen.Score;
        }
    }
}
