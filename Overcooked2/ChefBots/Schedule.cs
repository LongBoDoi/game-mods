using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// The planner against the clock: tickets that can't be made in time wait their turn, plates come while their parts
    /// are still being made, a bot is at a pot when it is done, and the free bots' jobs are chosen all together.
    /// </summary>
    internal static partial class Brain
    {
        private static bool s_wantsPlate;     // a part of the ticket being planned waits for its plate, or soon will
        private static bool s_begun;          // a top-level part of it exists: ready, in a pot with food in it, or raw on a board
        private static float s_plateShort;    // the most urgent plate fetch this tick that found no clean plate
        private static float s_boardShort;    // the most urgent chop this tick that found no free board
        private static readonly Dictionary<Station, int> s_fetched = new Dictionary<Station, int>();   // plates lifted off each stack this tick
        private static float s_need;          // seconds the ticket being planned needs at least: its slowest part
        private static Dictionary<uint, float> s_etaWas = new Dictionary<uint, float>(), s_eta = new Dictionary<uint, float>();
        private static readonly List<Ticket> s_order = new List<Ticket>();

        // --- tickets against the clock ----------------------------------------------------------------------

        /// <summary>The order tickets are planned in (the earlier claims pots and plates first): left to right for the
        /// combo, but one not yet under way that can't be made before it runs out (or the bell) after the others. Running out only restarts
        /// its clock (ServerKitchenFlowControllerBase.OnOrderExpired), so what was made for it still counts then.</summary>
        private static List<Ticket> Order()
        {
            Dictionary<uint, float> swap = s_etaWas;
            s_etaWas = s_eta;
            s_eta = swap;
            s_eta.Clear();
            s_order.Clear();
            s_order.AddRange(Kitchen.Tickets);
            s_order.Sort(delegate (Ticket a, Ticket b) { bool x = Doomed(a), y = Doomed(b); return x != y ? (x ? 1 : -1) : a.Index.CompareTo(b.Index); });
            if (Trace) foreach (Ticket t in s_order) if (Doomed(t)) s_why.Append(" | không kịp " + t.Def.name + " (cần " + s_etaWas[t.Id.m_id].ToString("F0") + "s)");
            return s_order;
        }

        private static bool Doomed(Ticket t)
        {
            float eta;
            return s_etaWas.TryGetValue(t.Id.m_id, out eta) && (t.Remaining < eta || Kitchen.RoundLeft < eta);
        }

        // a top-level part's least time to done: parts are made side by side, so the slowest one counts
        private static void Need(int depth, float secs)
        {
            if (depth == 0) s_need = Mathf.Max(s_need, secs);
        }

        // a cake bakes its batter: mixed, then cooked
        private static int Stages(AssembledDefinitionNode part)
        {
            CompositeAssembledNode c = part as CookedCompositeAssembledNode;
            return c != null && c.m_composition.Length == 1 && c.m_composition[0] is MixedCompositeAssembledNode ? 2 : 1;
        }

        // seconds of mixing and cooking the pot still needs for this part
        private static float Left(Thing v, AssembledDefinitionNode part, bool mixing)
        {
            float s = mixing && v.Mix != null ? Mathf.Max(0f, 1f - v.Mixed) * MixTime(v) : 0f;
            if (part is CookedCompositeAssembledNode && v.Cook != null) s += Mathf.Max(0f, 1f - v.Progress) * v.Time;
            return s;
        }

        // --- pots and plates in time ------------------------------------------------------------------------

        /// <summary>A full pot on its heat (a bowl on its mixer) done within a few seconds gets its next carry now, the same
        /// job it gets once done (the same key: nothing changes hands then). The bot is there when it is done (Bot.PickUp
        /// waits for the game to say so), and the heat is free that much sooner.</summary>
        private static void Soon(Thing v, AssembledDefinitionNode part, Thing into, Station dest, bool mixing, float prio, string why, int depth)
        {
            float left = mixing ? Mathf.Max(0f, 1f - v.Mixed) * MixTime(v) : Mathf.Max(0f, 1f - v.Progress) * v.Time;
            if (depth == 0 && !(mixing && SelfMix(v, part)) && Comes(v, part, into)) { s_pots.Add(new KeyValuePair<Thing, float>(v, left)); return; }   // the plate comes to it (Collect)
            if (depth == 0) s_wantsPlate = true;   // it comes to the plate, which is there by then
            if (left <= 0f || left > 8f) return;
            if (mixing && SelfMix(v, part))   // a cake's batter: on to an oven
            {
                Station oven = FreeSlot(Spot.Cooker, v.Pos, v, null);
                if (oven != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = oven, Prio = prio + 70f, Wait = left, Why = "chờ nồi, nấu " + why });
            }
            else if (dest != null && (into.Kind != Kind.Plate || Kitchen.PlateTakes(into, part)))
                Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = dest, Prio = prio + 120f, Wait = left, Why = "chờ nồi " + why });
        }

        /// <summary>A job sent ahead to a pot that the nearest bot with free hands would reach well before it is done: not
        /// offered yet, so that bot works meanwhile instead of standing by the pot. One already on its way keeps it.</summary>
        private static bool Early(Job j)
        {
            if ((j.Wait <= 0f && j.Due <= 0f) || j.Only != null) return false;
            float best = float.MaxValue;
            foreach (Bot b in Team.Bots)
            {
                if (b.Job != null && b.Job.Key == j.Key) return false;
                if (b.Ready && Kitchen.Held(b.Chef) == null) best = Mathf.Min(best, j.Due > 0f ? b.Cost(j) : b.PickupCost(j));
            }
            return best < float.MaxValue && best + 1f < Mathf.Max(j.Wait, j.Due);
        }

        // a plate can still come to a ticket that has none: a clean one, one to wash, or one on its way back from the pass
        private static bool PlatesComing()
        {
            if (Kitchen.CleanPlates > 0) return true;
            // a delivered plate is only a timer until the level's return time is up (PlateReturnController.FoodDelivered)
            if (HarmonyLib.Traverse.Create(Kitchen.Flow).Field("m_plateReturnController").Field("m_platesToReturn").Property("Count").GetValue<int>() > 0) return true;
            foreach (Thing t in Kitchen.Things) if (t.Kind == Kind.DirtyStack) return true;
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Sink && Kitchen.SinkPlates(s) > 0) return true;
            return false;
        }

        // --- who does what ----------------------------------------------------------------------------------

        /// <summary>The free bots' jobs chosen together (the best pair first can lose to a swap): the most bots busy, then the
        /// highest total score. <paramref name="pairs"/> comes sorted, best first.</summary>
        private static List<KeyValuePair<Bot, Job>> Match(List<KeyValuePair<float, KeyValuePair<Bot, Job>>> pairs)
        {
            // a bot's job in a best plan is among its own best (bot count): any other leaves one of those free, and the swap scores more
            var bots = new List<Bot>();
            var opts = new List<List<KeyValuePair<float, Job>>>();
            foreach (var p in pairs)
            {
                int i = bots.IndexOf(p.Value.Key);
                if (i < 0) { i = bots.Count; bots.Add(p.Value.Key); opts.Add(new List<KeyValuePair<float, Job>>()); }
                if (opts[i].Count < Team.Bots.Count) opts[i].Add(new KeyValuePair<float, Job>(p.Key, p.Value.Value));
            }
            Job[] pick = new Job[bots.Count], best = new Job[bots.Count];
            int bestN = -1;
            float bestSum = float.MinValue;
            Search(opts, 0, 0, 0f, pick, best, ref bestN, ref bestSum);
            var plan = new List<KeyValuePair<Bot, Job>>();
            for (int i = 0; i < bots.Count; i++) if (best[i] != null) plan.Add(new KeyValuePair<Bot, Job>(bots[i], best[i]));
            return plan;
        }

        private static void Search(List<List<KeyValuePair<float, Job>>> opts, int i, int n, float sum, Job[] pick, Job[] best, ref int bestN, ref float bestSum)
        {
            if (i == opts.Count)
            {
                if (n > bestN || (n == bestN && sum > bestSum)) { bestN = n; bestSum = sum; Array.Copy(pick, best, pick.Length); }
                return;
            }
            foreach (KeyValuePair<float, Job> o in opts[i])
            {
                if (Array.IndexOf(pick, o.Value, 0, i) >= 0) continue;   // an earlier bot has it
                pick[i] = o.Value;
                Search(opts, i + 1, n + 1, sum + o.Key, pick, best, ref bestN, ref bestSum);
            }
            pick[i] = null;
            Search(opts, i + 1, n, sum, pick, best, ref bestN, ref bestSum);
        }
    }
}
