using System;
using System.Collections.Generic;

namespace LastFrontier.Core
{
    /// <summary>The chapters (GDD 11.3): each has a few goals read from the world; meeting them all moves the campaign on.</summary>
    public static class Campaign
    {
        /// <summary>How far the team is on a goal (compare with goal.need).</summary>
        public static int Have(World w, GoalDef g)
        {
            if (w == null || g == null) return 0;
            switch (g.kind)
            {
                case "stat":
                {
                    if (w.stats == null) return 0;
                    if (!g.key.EndsWith(".", StringComparison.Ordinal))
                    {
                        int v;
                        return w.stats.TryGetValue(g.key, out v) ? v : 0;
                    }
                    int sum = 0;
                    foreach (var s in w.stats)
                        if (s.Key.StartsWith(g.key, StringComparison.Ordinal)) sum += s.Value;
                    return sum;
                }
                case "profit":
                {
                    int n = 0;
                    if (w.history != null)
                        foreach (Ledger l in w.history)
                            if (l != null && l.income > l.expense) n++;
                    return n;
                }
                case "upgrades": return Upgrades.Tiers(w);
                case "rep": return w.reputation;
                case "found": return w.discoveries != null && w.discoveries.Contains(g.key) ? 1 : 0;
                case "finds": return w.discoveries != null ? w.discoveries.Count : 0;
                case "dishes":
                {
                    int n = 0, v;
                    foreach (DishDef d in Defs.Dishes)
                        if (w.stats != null && w.stats.TryGetValue("dish." + d.id, out v) && v > 0) n++;
                    return n;
                }
                default: return 0;
            }
        }

        public static bool Met(World w, GoalDef g)
        {
            return Have(w, g) >= g.need;
        }

        /// <summary>True once the last chapter is behind the team.</summary>
        public static bool Complete(World w)
        {
            return w != null && Defs.Chapter(w.chapter) == null;
        }

        /// <summary>Moves on while every goal of the current chapter is met: pays its reward and starts the next one.</summary>
        internal static void Check(World w)
        {
            for (int guard = 0; guard < Defs.Chapters.Count; guard++)
            {
                ChapterDef c = Defs.Chapter(w.chapter);
                if (c == null) return;
                foreach (GoalDef g in c.goals)
                    if (!Met(w, g)) return;
                w.chapter++;
                w.coins += c.coins;
                if (w.today != null) w.today.income += c.coins;
                Customers.Rep(w, Defs.ChapterRep);
                FeedLog.Push(w, "chapter", "", "", "", w.chapter);
                if (w.chapter == Defs.FestivalChapter && w.festivalDay == 0) Festival.Invite(w, Sim.Day(w) + Defs.FestivalNotice);
            }
        }
    }

    /// <summary>Warned events (GDD 14): announced a day ahead, each with more than one way through. Up to two run at once
    /// (different kinds), and a dry spell or a shortage can last two days.</summary>
    public static class Events
    {
        private static int Last(Event e)
        {
            return e.last > e.day ? e.last : e.day;
        }

        /// <summary>The event of this kind running today, null if none.</summary>
        public static Event Running(World w, string kind)
        {
            if (w == null || w.events == null) return null;
            int day = Sim.Day(w);
            foreach (Event e in w.events)
                if (e != null && e.kind == kind && e.day <= day && day <= Last(e)) return e;
            return null;
        }

        /// <summary>The event of this kind running or announced, null if none.</summary>
        public static Event Coming(World w, string kind)
        {
            if (w == null || w.events == null) return null;
            int day = Sim.Day(w);
            foreach (Event e in w.events)
                if (e != null && e.kind == kind && day <= Last(e)) return e;
            return null;
        }

        public static bool Active(World w, string kind)
        {
            return Running(w, kind) != null;
        }

        /// <summary>The shop has none of this good today.</summary>
        public static bool Short(World w, string good)
        {
            Event e = Running(w, "shortage");
            return e != null && e.good == good;
        }

        /// <summary>This building stands still today until it is repaired.</summary>
        public static bool Broken(World w, string work)
        {
            Event e = Running(w, "breakdown");
            return e != null && !e.fixedUp && e.good == work;
        }

        /// <summary>The dish the announced critic comes for today, "" if none.</summary>
        public static string CriticDish(World w)
        {
            Event e = Running(w, "critic");
            return e != null ? e.good : "";
        }

        /// <summary>Puts an event on day <paramref name="day"/> (today = it runs now) for <paramref name="days"/> days and announces it.
        /// One event of a kind at a time; a breakdown names a work (default the mill), a critic a dish.</summary>
        public static void Schedule(World w, string kind, string good, int day, int days = 1)
        {
            if (w == null || Array.IndexOf(Defs.EventKinds, kind) < 0) return;
            if (w.events == null) w.events = new List<Event>();
            if (kind == "breakdown" && Defs.Work(good) == null) good = "mill";
            if (kind == "critic" && Defs.Dish(good) == null) good = "";
            if (kind == "drought") good = "";
            w.events.RemoveAll(x => x == null || x.kind == kind);
            var e = new Event { kind = kind, good = good ?? "", day = day, last = day + Math.Max(1, days) - 1 };
            w.events.Add(e);
            w.eventDay = Math.Max(w.eventDay, day);
            FeedLog.Push(w, "event", "", kind, e.good, day);
        }

        /// <summary>Breakdown: the wood goes from the woodpile into the broken machine and it runs again.</summary>
        public static bool Repair(World w, string work, string who)
        {
            if (!Broken(w, work) || Stocks.Count(w, "yard", "wood") < Defs.RepairWood) return false;
            for (int i = 0; i < Defs.RepairWood; i++)
            {
                Lot used;
                Stocks.Withdraw(w, "yard", "wood", out used);
            }
            Running(w, "breakdown").fixedUp = true;
            FeedLog.Push(w, "repaired", who, work, "", Defs.RepairWood);
            return true;
        }

        /// <summary>At dawn: finished events end; from chapter 2, now and then one more is announced for tomorrow
        /// (from chapter 4 they come close together and can overlap).</summary>
        internal static void Dawn(World w)
        {
            int day = Sim.Day(w);
            if (w.events == null) w.events = new List<Event>();
            w.events.RemoveAll(x => x == null || Last(x) < day);
            int gap = w.chapter >= Defs.EventLateChapter ? Defs.EventGapLate : Defs.EventGap;
            if (w.chapter < Defs.EventChapter || w.events.Count >= Defs.MaxEvents || day + 1 < w.eventDay + gap) return;
            if (w.festivalDay == day + 1 || Sim.Roll(w) >= Defs.EventChance) return;   // never on a festival day
            string kind = Defs.EventKinds[Math.Min((int)(Sim.Roll(w) * Defs.EventKinds.Length), Defs.EventKinds.Length - 1)];
            double roll = Sim.Roll(w);
            if (Coming(w, kind) != null) return;
            string good;
            if (kind == "breakdown") good = Pick(BrokenCandidates(w), roll, "mill");
            else if (kind == "critic") good = Pick(w.menu, roll, "");
            else good = Defs.ShortageGoods[Math.Min((int)(roll * Defs.ShortageGoods.Length), Defs.ShortageGoods.Length - 1)];
            Schedule(w, kind, good, day + 1, Defs.EventDays(kind, Sim.Roll(w)));
        }

        // Machines the team actually uses (the breakdown should matter), in a fixed order for a reloaded save.
        private static List<string> BrokenCandidates(World w)
        {
            var list = new List<string>();
            foreach (WorkDef d in Defs.Works)
            {
                int n;
                if (d.animal || d.id == "compost" || w.stats == null || !w.stats.TryGetValue("made." + d.id, out n) || n <= 0) continue;
                list.Add(d.id);
            }
            return list;
        }

        private static string Pick(IList<string> from, double roll, string none)
        {
            if (from == null || from.Count == 0) return none;
            return from[Math.Min((int)(roll * from.Count), from.Count - 1)];
        }
    }

    /// <summary>Catering (chapter 4 on): an order for plates of several dishes, cooked through the pass over two days.</summary>
    public static class Caterings
    {
        public static bool Running(World w)
        {
            return w != null && w.catering != null && w.catering.accepted;
        }

        /// <summary>A new offer: two or three dishes the team can cook, two to four plates each.</summary>
        public static void Offer(World w)
        {
            if (w == null || Running(w)) return;
            var pool = new List<DishDef>();
            foreach (DishDef d in Defs.Dishes)
                if (Menu.Unlocked(w, d.id)) pool.Add(d);
            if (pool.Count == 0) return;
            int want = Math.Min(pool.Count, Sim.Roll(w) < 0.5 ? 2 : 3);
            var c = new Catering();
            int value = 0;
            while (c.parts.Count < want)
            {
                DishDef d = pool[Math.Min((int)(Sim.Roll(w) * pool.Count), pool.Count - 1)];
                pool.Remove(d);
                int qty = 2 + Math.Min((int)(Sim.Roll(w) * 3), 2);
                c.parts.Add(new Part { dish = d.id, qty = qty });
                value += qty * d.price;
            }
            c.reward = (int)Math.Ceiling(value * Defs.CateringPayFactor);
            w.catering = c;
        }

        public static bool Accept(World w, string who)
        {
            if (w == null || w.catering == null || w.catering.accepted) return false;
            w.catering.accepted = true;
            w.catering.due = Sim.Day(w) + Defs.CateringDays;
            FeedLog.Push(w, "catering", who, "", "accepted", w.catering.reward);
            return true;
        }

        /// <summary>Plates of this dish still wanted, not counting <paramref name="open"/> catering tickets already out for it.</summary>
        public static int Left(World w, string dish, int open)
        {
            if (!Running(w)) return 0;
            foreach (Part p in w.catering.parts)
                if (p.dish == dish) return Math.Max(0, p.qty - p.done - open);
            return 0;
        }

        /// <summary>A catering plate went out (it paid <paramref name="paid"/> at the pass); the last one pays the rest of the reward.</summary>
        public static void Served(World w, string dish, string who, int paid)
        {
            if (!Running(w)) return;
            Part part = null;
            foreach (Part p in w.catering.parts)
                if (p.dish == dish && p.done < p.qty) part = p;
            if (part == null) return;
            part.done++;
            w.catering.paid += Math.Max(0, paid);
            foreach (Part p in w.catering.parts)
                if (p.done < p.qty) return;
            int reward = Math.Max(0, w.catering.reward - w.catering.paid);
            w.coins += reward;
            if (w.today != null) w.today.income += reward;
            Customers.Rep(w, Defs.CateringRep);
            Sim.Stat(w, "catering", 1);
            FeedLog.Push(w, "catering", who, "", "done", reward);
            w.catering = null;
        }

        /// <summary>At dawn: a catering past its day is lost (and costs reputation); an unaccepted offer goes; maybe a new one.</summary>
        internal static void Dawn(World w)
        {
            var c = w.catering;
            if (c != null && c.accepted && Sim.Day(w) > c.due)
            {
                Customers.Rep(w, -Defs.CateringRep / 2);
                FeedLog.Push(w, "catering", "", "", "failed", 0);
                w.catering = null;
            }
            else if (c != null && !c.accepted) w.catering = null;
            if (w.catering == null && w.chapter >= Defs.CateringChapter && Sim.Roll(w) < Defs.CateringChance) Offer(w);
        }
    }

    /// <summary>The Grand Culinary Festival (chapter 5, then every week): a day of service at the festival grounds.</summary>
    public static class Festival
    {
        public static void Invite(World w, int day)
        {
            if (w == null) return;
            w.festivalDay = day;
            w.festivalServed = 0;
            FeedLog.Push(w, "festival", "", "", "invited", day);
        }

        /// <summary>Today is the festival (the grounds can be reached all day).</summary>
        public static bool Today(World w)
        {
            return w != null && w.festivalDay > 0 && w.festivalDay == Sim.Day(w);
        }

        /// <summary>Guests are coming: the festival's day, between the opening and closing hours.</summary>
        public static bool Open(World w)
        {
            if (!Today(w)) return false;
            int h = Sim.Hour(w);
            return h >= Defs.FestivalOpenHour && h < Defs.FestivalCloseHour;
        }

        /// <summary>A festival plate went out.</summary>
        public static void Served(World w)
        {
            if (Open(w)) w.festivalServed++;
        }

        /// <summary>At closing time (or when the day passed): the verdict, and the next invitation.</summary>
        internal static void Step(World w)
        {
            if (w.festivalDay <= 0) return;
            int day = Sim.Day(w);
            if (day < w.festivalDay || (day == w.festivalDay && Sim.Hour(w) < Defs.FestivalCloseHour)) return;
            int served = w.festivalServed;
            bool won = served >= w.festivalTarget;
            if (won)
            {
                w.coins += Defs.FestivalPrize;
                if (w.today != null) w.today.income += Defs.FestivalPrize;
                Customers.Rep(w, Defs.FestivalRep);
                Sim.Stat(w, "festival", 1);
                w.festivalTarget += Defs.FestivalTargetStep;
            }
            // The verdict card names the next festival day: no separate invitation.
            w.festivalDay = day + (won ? Defs.FestivalEveryDays : Defs.FestivalRetryDays);
            w.festivalServed = 0;
            FeedLog.Push(w, "festival", "", "", won ? "won" : "lost", served);
        }
    }
}
