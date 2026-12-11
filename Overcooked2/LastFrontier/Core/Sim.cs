using System;
using System.Collections.Generic;

namespace LastFrontier.Core
{
    public static class Sim
    {
        public static World New(string id, int seed)
        {
            var w = new World();
            w.id = id ?? "";
            w.seed = seed;
            w.rng = new Rng(seed).State;
            w.weatherUntil = NextHalfDay(w.minutes);
            w.forecast = RollWeather(w);
            w.today.day = Day(w);
            for (int i = 0; i < Defs.Starter.Length; i++)
            {
                var s = Defs.Starter[i];
                Stocks.Deposit(w, (string)s[0], (string)s[1], new Lot { qty = (int)s[2], born = w.minutes });
            }
            Contracts.Offer(w);
            return w;
        }

        public static void Tick(World w, double dtMinutes, double realSecondsPerMinute)
        {
            if (w == null || !(dtMinutes > 0) || double.IsInfinity(dtMinutes)) return;
            if (!(realSecondsPerMinute > 0) || double.IsInfinity(realSecondsPerMinute))
                realSecondsPerMinute = Defs.DefaultRealSecondsPerMinute;
            double left = Math.Min(dtMinutes, Defs.MaxTickMinutes);
            while (left > 1e-9)
            {
                double step = Math.Min(left, Defs.StepMinutes);
                Step(w, step, realSecondsPerMinute);
                left -= step;
            }
        }

        private static void Step(World w, double dt, double rspm)
        {
            Fix(w);
            int dayBefore = Day(w);
            w.minutes += dt;
            if (Day(w) != dayBefore) Rollover(w);

            if (w.weatherUntil <= 0) w.weatherUntil = NextHalfDay(w.minutes);
            for (int guard = 0; w.minutes >= w.weatherUntil && guard < 64; guard++)
            {
                w.weather = w.forecast;
                if (Events.Active(w, "drought") && (w.weather == "rain" || w.weather == "storm")) w.weather = "cloud";   // a dry spell: no rain
                w.forecast = RollWeather(w);
                w.weatherUntil += Defs.HalfDayMinutes;
            }
            bool wet = w.weather == "rain" || w.weather == "storm";
            double dry = Events.Active(w, "drought") ? Defs.DroughtDryFactor : 1;

            for (int i = 0; i < w.plots.Count; i++)
            {
                var p = w.plots[i];
                if (p == null) continue;
                bool sprinkled = p.id != null && p.id.StartsWith("homestead.", StringComparison.Ordinal) && Upgrades.Level(w, "sprinkler") > 0;
                p.water = wet || sprinkled ? 1 : Math.Max(0, p.water - dt * dry / Defs.WaterDecayMinutes);
                GrowPlot(p, Farm.Dry(p) ? dt * Defs.DryGrowthFactor : dt);
            }

            for (int i = 0; i < w.nodes.Count; i++)
            {
                var n = w.nodes[i];
                if (n == null) continue;
                if (n.kind == "forage") StepForage(w, n, wet);
                else if (n.kind == "fish") StepFish(w, n, rspm);
            }

            Works.Step(w, dt);
            Spoil(w);
            Festival.Step(w);
            if (w.restaurantOpen && Festival.Open(w)) Restaurant.SetOpen(w, false, "");   // closed for the festival
            Campaign.Check(w);
        }

        // Null lists can only come from a hand-edited save ("x": null keeps defaults in Json.Read); repair cheaply.
        private static void Fix(World w)
        {
            if (w.today == null) w.today = new Ledger { day = Day(w) };
            if (w.history == null) w.history = new List<Ledger>();
            if (w.plots == null) w.plots = new List<Plot>();
            if (w.nodes == null) w.nodes = new List<Node>();
            if (w.stock == null) w.stock = new List<Stock>();
            if (w.feed == null) w.feed = new List<Feed>();
            if (w.stats == null) w.stats = new Dictionary<string, int>();
            if (w.discoveries == null) w.discoveries = new List<string>();
            if (w.unlocks == null) w.unlocks = new List<string>();
            if (w.upgrades == null) w.upgrades = new Dictionary<string, int>();
            if (w.prices == null) w.prices = new Dictionary<string, int>();
            if (w.works == null) w.works = new List<Work>();
            if (w.menu == null || w.menu.Count == 0) w.menu = new List<string> { "tomato_salad", "pancake", "steamed_fish" };
            if (w.events == null) w.events = new List<Event>();
            if (w.seated == null) w.seated = new Dictionary<string, string>();
            // v6 saves: the one event joins the list (a breakdown then always hit the mill), and ready compost goes onto the bin.
            if (w.evt != null)
            {
                if (w.evt.kind == "breakdown" && string.IsNullOrEmpty(w.evt.good)) w.evt.good = "mill";
                w.events.Add(w.evt);
                w.evt = null;
            }
            if (w.compost > 0)
            {
                Work bin = Works.Get(w, "compost");
                bin.output += w.compost;
                w.compost = 0;
            }
        }

        private static void Rollover(World w)
        {
            // Upkeep closes the day's books; a poor day leaves 0 coins, never a debt (GDD 10.5).
            int paid = Math.Min(Math.Max(0, w.coins), Defs.UpkeepBase + Defs.UpkeepPerTier * Upgrades.Tiers(w));
            w.coins -= paid;
            w.today.upkeep += paid;
            w.today.expense += paid;
            Stat(w, "upkeep", paid);
            w.history.Add(w.today);
            while (w.history.Count > Defs.HistoryCap) w.history.RemoveAt(0);
            w.today = new Ledger { day = Day(w) };
            Market.RollPrices(w);
            Contracts.Dawn(w);
            Events.Dawn(w);
            Caterings.Dawn(w);
            FeedLog.Push(w, "day", "", "", "", Day(w));
        }

        private static void GrowPlot(Plot p, double dt)
        {
            if (string.IsNullOrEmpty(p.crop) || p.growth >= 1) return;
            var c = Defs.Crop(p.crop);
            if (c == null) return;
            p.growth += dt / c.growMinutes;
            if (p.growth < 1 - 1e-9) return;   // summed 5-minute steps can land a hair under 1
            p.growth = 1;
            p.yieldLeft = Math.Max(1, c.yield - (p.fertility < Defs.LowFertility ? 1 : 0));
            p.quality = p.fertility >= Defs.GoodFertility ? 2 : 1;
        }

        private static void StepForage(World w, Node n, bool wet)
        {
            if (n.regrowAt > 0 && w.minutes >= n.regrowAt)
            {
                if (wet && n.good == "salt") return;   // salt pans dry out only under a dry sky
                n.left = Defs.ForageRefill(w, n.good);
                n.regrowAt = 0;
            }
        }

        private static void StepFish(World w, Node n, double rspm)
        {
            if (n.biteUntil > 0)
            {
                if (w.minutes < n.biteUntil) return;
                n.biteUntil = 0;
                n.rareBite = false;
                n.nextBite = w.minutes + BiteGap(w, rspm);
                return;
            }
            if (n.nextBite <= 0)
            {
                n.nextBite = w.minutes + BiteGap(w, rspm);
                return;
            }
            if (w.minutes < n.nextBite) return;
            bool rod = Upgrades.Level(w, "rod") > 0;
            n.biteUntil = w.minutes + Defs.BiteRealSeconds * (rod ? Defs.RodBiteFactor : 1) / rspm;
            n.rareBite = n.rareNode && Roll(w) < Defs.RareFishChance * (rod ? Defs.RodRareFactor : 1);
        }

        private static double BiteGap(World w, double rspm)
        {
            double s = Defs.BiteGapMinRealSeconds + Roll(w) * (Defs.BiteGapMaxRealSeconds - Defs.BiteGapMinRealSeconds);
            if (Defs.Found(w, "silver_trout")) s *= Defs.TroutBiteFactor;
            return s / rspm;
        }

        private static void Spoil(World w)
        {
            for (int i = 0; i < w.stock.Count; i++)
            {
                var s = w.stock[i];
                if (s == null || s.lots == null) continue;
                int gone = 0;
                for (int j = s.lots.Count - 1; j >= 0; j--)
                {
                    var lot = s.lots[j];
                    if (lot != null && Stocks.Stage(w, s.good, lot, s.loc) != "Spoiled") continue;
                    if (lot != null) gone += Math.Max(0, lot.qty);
                    s.lots.RemoveAt(j);
                }
                if (gone <= 0) continue;
                Stat(w, "spoiled", gone);
                FeedLog.Push(w, "spoiled", "", s.good, s.loc, gone);
            }
        }

        private static double NextHalfDay(double minutes)
        {
            return (Math.Floor(minutes / Defs.HalfDayMinutes) + 1) * Defs.HalfDayMinutes;
        }

        /// <summary>Tomorrow's weather as it will come: a dry spell turns forecast rain into cloud (see Step).</summary>
        public static string Forecast(World w)
        {
            bool wet = w.forecast == "rain" || w.forecast == "storm";
            return wet && Events.Active(w, "drought") ? "cloud" : w.forecast;
        }

        private static string RollWeather(World w)
        {
            double r = Roll(w);
            if (r < Defs.ChanceSun) return "sun";
            if (r < Defs.ChanceSun + Defs.ChanceCloud) return "cloud";
            if (r < Defs.ChanceSun + Defs.ChanceCloud + Defs.ChanceRain) return "rain";
            return "storm";
        }

        // Every random draw goes through the world's stored state so a reloaded save continues the same sequence.
        internal static double Roll(World w)
        {
            var r = new Rng(w.seed);
            if (w.rng != 0) r.State = w.rng;
            double d = r.NextDouble();
            w.rng = r.State;
            return d;
        }

        internal static void Stat(World w, string key, int n)
        {
            if (w.stats == null) w.stats = new Dictionary<string, int>();
            int v;
            w.stats.TryGetValue(key, out v);
            w.stats[key] = v + n;
        }

        private static double DayMinute(World w)
        {
            double m = w.minutes % Defs.DayMinutes;
            return m < 0 ? m + Defs.DayMinutes : m;
        }

        public static int Day(World w)
        {
            return (int)Math.Floor(w.minutes / Defs.DayMinutes) + 1;
        }

        public static int Hour(World w)
        {
            return Math.Min(23, (int)(DayMinute(w) / 60));
        }

        public static int Minute(World w)
        {
            return Math.Min(59, (int)(DayMinute(w) % 60));
        }

        // Daylight from 05:00 to 19:00, peak at 12:00, 0 outside.
        public static double Light(World w)
        {
            double h = DayMinute(w) / 60.0;
            double x = (h - 5) / 14.0;
            if (x <= 0 || x >= 1) return 0;
            double s = Math.Sin(Math.PI * x);
            return s * s * (3 - 2 * s);
        }
    }
}
