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
        private static readonly HashSet<int> s_shortIn = new HashSet<int>();   // the halls that had no free board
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
            if (s_row)
            {
                var waits = new Dictionary<uint, int>();
                foreach (Ticket t in s_order) waits[t.Id.m_id] = Waits(t);
                s_order.Sort((a, b) => waits[a.Id.m_id].CompareTo(waits[b.Id.m_id]));
            }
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
            if (part is CookedCompositeAssembledNode && v.Cook != null)   // a fire burnt low gets the bellows or wood (Stoke): the middle speed, 0.66
                s += Mathf.Max(0f, 1f - v.Progress) * (Kitchen.HeatFor(v) > 0f && (FuelCrate() != null || s_things.Exists(t => t.Kind == Kind.Bellows && Inside(t, s_in))) ? Mathf.Min(v.Time, v.Cook.AccessCookingTime / 0.66f) : v.Time);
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
            if (depth == 0)
            {
                // it comes to the plate, which is there by then. A batter that has yet to ride to its oven meets it over there, once it bakes
                s_wantsPlate |= !mixing || !SelfMix(v, part) || Kitchen.Stations.Exists(s => s.Kind == Spot.Cooker && Kitchen.Heats(s, v) && !BakesByPass(s.Pos));
                if (v.On.Pot != null) { s_farPot = v.On; s_farDue = Mathf.Max(0f, left - 4f); }   // a big pot can't: the plate goes to its side (Plan), in time for a bot there to bring it up
            }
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
        private static bool Early(Job j, Bot full = null)   // full: as if this bot had free hands
        {
            if ((j.Wait <= 0f && j.Due <= 0f) || j.Only != null) return false;
            float best = float.MaxValue;
            foreach (Bot b in Team.Bots)
            {
                if (b.Job != null && b.Job.Key == j.Key) return false;
                if (b == full || (b.Ready && Kitchen.Held(b.Chef) == null)) best = Mathf.Min(best, j.Due > 0f ? b.Cost(j) : b.PickupCost(j));
            }
            return best < float.MaxValue && best + 1f < Mathf.Max(j.Wait, j.Due);
        }

        // a plate can still come to a ticket that has none: a clean one, one to wash, one on its way back from the pass, or one with food on it, which is served before long
        private static bool PlatesComing(bool fed = true)
        {
            if (fed && Kitchen.CleanPlates > 0) return true;
            // a delivered plate is only a timer until the level's return time is up (PlateReturnController.FoodDelivered)
            if (HarmonyLib.Traverse.Create(Kitchen.Flow).Field("m_plateReturnController").Field("m_platesToReturn").Property("Count").GetValue<int>() > 0) return true;
            foreach (Thing t in Kitchen.Things) if (t.Kind == Kind.DirtyStack || (fed && t.Kind == Kind.Plate && t.Count > 0)) return true;
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Sink && Kitchen.SinkPlates(s) > 0) return true;
            return false;
        }

        // --- who does what ----------------------------------------------------------------------------------

        private struct Option { internal float Score; internal Job Job; internal Bot Catcher; }

        private static readonly Job s_catches = new Job();   // stands for the job of a bot that waits for another's throw

        /// <summary>The free bots' jobs chosen together (the best pair first can lose to a swap): the most bots busy (who waits to
        /// catch a throw is), then the highest total score. <paramref name="pairs"/> comes sorted, best first.</summary>
        private static List<KeyValuePair<Bot, Job>> Match(List<KeyValuePair<float, KeyValuePair<Bot, Job>>> pairs)
        {
            // a bot's job in a best plan is among its own best (bot count): any other leaves one of those free, and the swap scores more
            var bots = new List<Bot>();
            var opts = new List<List<Option>>();
            foreach (var p in pairs)
            {
                Bot c = p.Value.Key.Catcher(p.Value.Value);
                if (c != null && (!c.Ready || Kitchen.Held(c.Chef) != null)) continue;   // not now (Assign)
                int i = Place(bots, opts, p.Value.Key);
                if (c != null) Place(bots, opts, c);
                if (opts[i].Count < Team.Bots.Count) opts[i].Add(new Option { Score = p.Key, Job = p.Value.Value, Catcher = c });
            }
            Job[] pick = new Job[bots.Count], best = new Job[bots.Count];
            int bestN = -1;
            float bestSum = float.MinValue;
            Search(bots, opts, 0, 0, 0f, pick, best, ref bestN, ref bestSum);
            var plan = new List<KeyValuePair<Bot, Job>>();
            for (int i = 0; i < bots.Count; i++) if (best[i] != null && best[i] != s_catches) plan.Add(new KeyValuePair<Bot, Job>(bots[i], best[i]));
            return plan;
        }

        private static int Place(List<Bot> bots, List<List<Option>> opts, Bot b)
        {
            if (!bots.Contains(b)) { bots.Add(b); opts.Add(new List<Option>()); }
            return bots.IndexOf(b);
        }

        private static void Search(List<Bot> bots, List<List<Option>> opts, int i, int n, float sum, Job[] pick, Job[] best, ref int bestN, ref float bestSum)
        {
            if (i == opts.Count)
            {
                for (int k = 0; k < i; k++)   // a throw is work for two, unless one of them leaves a better job undone for it
                    foreach (Option o in opts[k])
                        if (o.Catcher != null && pick[k] == o.Job && !Better(opts[k], o.Score, pick) && !Better(opts[bots.IndexOf(o.Catcher)], o.Score, pick)) { n++; sum += o.Score; }
                if (n > bestN || (n == bestN && sum > bestSum)) { bestN = n; bestSum = sum; Array.Copy(pick, best, pick.Length); }
                return;
            }
            if (pick[i] != null) { Search(bots, opts, i + 1, n, sum, pick, best, ref bestN, ref bestSum); return; }   // it catches an earlier bot's throw
            foreach (Option o in opts[i])
            {
                if (Array.IndexOf(pick, o.Job) >= 0) continue;   // an earlier bot has it
                int c = o.Catcher != null ? bots.IndexOf(o.Catcher) : -1;
                if (c >= 0 && pick[c] != null) continue;   // its catcher has other work
                pick[i] = o.Job;
                if (c >= 0) pick[c] = s_catches;
                Search(bots, opts, i + 1, n + 1, sum + o.Score, pick, best, ref bestN, ref bestSum);
                if (c >= 0) pick[c] = null;
            }
            pick[i] = null;
            Search(bots, opts, i + 1, n, sum, pick, best, ref bestN, ref bestSum);
        }

        private static bool Better(List<Option> own, float than, Job[] pick)
        {
            return own.Exists(o => o.Score > than && Array.IndexOf(pick, o.Job) < 0);
        }
    }
}
