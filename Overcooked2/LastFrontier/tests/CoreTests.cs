using System;
using System.Collections.Generic;
using LastFrontier.Core;

namespace LastFrontier.Tests
{
    public enum Shade { Red, Green }

    public sealed class Holder
    {
        public Shade shade = Shade.Red;
        public int[] nums = new int[0];
        public float f;
        public long big;
        public Dictionary<string, List<int>> map = new Dictionary<string, List<int>>();
        public Holder child;
        public string text = "default";
    }

    public static class CoreTests
    {
        private const double Rate = 16.0 * 60 / 1440;   // real seconds per world minute at the default 16-minute day
        private static int pass, fail;

        public static int Run()
        {
            pass = fail = 0;
            Section("Json round trip", JsonRoundTrip);
            Section("Json bad input", JsonBadInput);
            Section("Json generic types", JsonGeneric);
            Section("migration default fill", Migration);
            Section("Rng", RngTests);
            Section("Stocks", StocksTests);
            Section("spoilage", Spoilage);
            Section("Farm", FarmTests);
            Section("Nodes forage", ForageTests);
            Section("Nodes fish", FishTests);
            Section("Market and restaurant", MarketTests);
            Section("clock and day rollover", DayTests);
            Section("weather", WeatherTests);
            Section("determinism and reload", Determinism);
            Console.WriteLine(fail == 0 ? "PASS " + pass : "FAIL " + fail + " of " + (pass + fail));
            return fail;
        }

        private static void Section(string name, Action body)
        {
            int before = fail;
            try { body(); }
            catch (Exception e) { Bad(name + " threw " + e); }
            Console.WriteLine((fail == before ? "  ok   " : "  FAIL ") + name);
        }

        private static void Bad(string msg) { fail++; Console.WriteLine("FAIL " + msg); }

        private static void Check(bool ok, string what)
        {
            if (ok) pass++; else Bad(what);
        }

        private static void Eq(object want, object got, string what)
        {
            Check(Equals(want, got), what + ": want " + want + ", got " + got);
        }

        private static void Near(double want, double got, double tol, string what)
        {
            Check(Math.Abs(want - got) <= tol, what + ": want " + want + ", got " + got);
        }

        private static void Throws<T>(Action a, string what) where T : Exception
        {
            try { a(); Bad(what + ": no exception"); }
            catch (T) { pass++; }
            catch (Exception e) { Bad(what + ": threw " + e.GetType().Name + " instead of " + typeof(T).Name); }
        }

        private static int Feeds(World w, string kind)
        {
            int n = 0;
            foreach (var f in w.feed) if (f.kind == kind) n++;
            return n;
        }

        private static int StatOf(World w, string key)
        {
            int v;
            return w.stats.TryGetValue(key, out v) ? v : 0;
        }

        // A world with the weather pinned to sun so water and growth tests are not disturbed by rain.
        private static World Dry()
        {
            var w = Sim.New("t", 1);
            w.weather = "sun";
            w.forecast = "sun";
            w.weatherUntil = 1e9;
            return w;
        }

        private static void JsonRoundTrip()
        {
            var w = Json.Sample();
            Check(w.stock.Count > 0 && w.plots.Count > 0 && w.nodes.Count > 0 && w.feed.Count > 0 && w.history.Count > 0
                && w.stats.Count > 0 && w.unlocks.Count > 0 && w.discoveries.Count > 0, "sample fills every list");
            string a = Json.Write(w);
            var back = Json.Read<World>(a);
            string err;
            Check(Json.Same(w, back, "world", 0, out err), "exact deep compare: " + err);
            Eq(a, Json.Write(back), "write(read(write)) is stable");
            Check(a.Contains("\\u0001") && a.Contains("\\/") && a.Contains("\\\"") && a.Contains("\\n"), "escapes written");
            Check(a.Contains("Tiếng Việt") && a.Contains("🍅"), "unicode written raw");
            Eq(1.0 / 3, back.plots[0].planted, "1/3 exact");
            Eq(1e-300, back.nodes[0].regrowAt, "1e-300 exact");
            Eq(1.7976931348623157e308, back.nodes[1].nextBite, "max double exact");
            Eq(4321.123456789, back.minutes, "minutes exact");
            Eq(2147483647, back.cargoCap, "int max");
            Eq(-1, back.stats["khoá \"lạ\""], "unicode dictionary key");
            Check(Json.SelfTest(out err), "SelfTest: " + err);
            Eq("Aạ🍅", Json.Read<Holder>("{\"text\":\"\\u0041\\u1EA1\\ud83c\\udf45\"}").text, "\\u escapes incl. surrogate pair");
            Eq("{\"seq\":0,\"kind\":\"\",\"who\":\"\",\"a\":\"\",\"b\":\"\",\"n\":0,\"at\":0}", Json.Write(new Feed()), "compact field order");
            Eq("null", Json.Write(null), "null writes null");
            Eq("{\"x\":null}", Json.Write(new Dictionary<string, object> { { "x", double.NaN } }), "NaN writes null");
        }

        private static void JsonBadInput()
        {
            string[] bad = { "", "{", "{\"coins\":}", "[1,]", "{\"coins\":\"x\"}", "{\"coins\":1.5}", "\"open", "{} x", "nul",
                "{\"coins\":1e40}", "{\"id\":\"\\q\"}", "{\"id\":\"\\u12\"}", "null", "{'coins':1}", "{\"coins\":01x}" };
            foreach (var s in bad)
            {
                string text = s;
                Throws<FormatException>(() => Json.Read<World>(text), "bad json " + text);
            }
            Throws<FormatException>(() => Json.Read<World>(null), "null input");
            Throws<FormatException>(() => Json.Read<World>(new string('[', 200) + new string(']', 200)), "deep nesting");
            Eq(7, Json.Read<World>(" \r\n{ \"coins\" : 7 }\t").coins, "whitespace tolerated");
            Eq(3, Json.Read<World>("{\"coins\":3.0}").coins, "integral double into int");
        }

        private static void JsonGeneric()
        {
            var h = new Holder { shade = Shade.Green, nums = new[] { 1, -2, 3 }, f = 0.1f, big = 9007199254740993L, text = null };
            h.map["a"] = new List<int> { 4, 5 };
            h.child = new Holder();
            string s = Json.Write(h);
            Check(s.Contains("\"shade\":\"Green\""), "enum as string");
            var r = Json.Read<Holder>(s);
            Eq(Shade.Green, r.shade, "enum back");
            Eq("1,-2,3", string.Join(",", Array.ConvertAll(r.nums, x => x.ToString())), "int array");
            Eq(0.1f, r.f, "float");
            Eq(9007199254740993L, r.big, "long beyond double precision");
            Eq(5, r.map["a"][1], "dictionary of lists");
            Check(r.child != null && r.child.child == null, "nested class and null child");
            Eq("default", r.text, "null keeps default");
            Eq(Shade.Green, Json.Read<Holder>("{\"shade\":1}").shade, "enum from number");
        }

        private static void Migration()
        {
            var w = Json.Read<World>("{\"version\":1,\"coins\":5,\"futureField\":[1,{\"x\":2}],\"stock\":null,"
                + "\"plots\":[{\"id\":\"homestead.p01\",\"crop\":\"lettuce\"}],\"today\":{\"day\":1}}");
            Eq(5, w.coins, "given field");
            Eq(100, w.reputation, "missing int default");
            Eq(360.0, w.minutes, "missing double default");
            Eq("homestead", w.scene, "missing string default");
            Check(w.stock != null && w.stock.Count == 0, "null list keeps the empty default");
            Check(w.unlocks != null && w.stats != null && w.history != null && w.today != null, "collections present");
            Eq(1.0, w.plots[0].water, "nested missing water = 1");
            Eq(1.0, w.plots[0].fertility, "nested missing fertility = 1");
            Eq("", w.plots[0].lastFamily, "nested missing string");
            Eq(0, w.rng, "old save has no rng state");
            Sim.Tick(w, 600, Rate);
            Check(Farm.Ripe(w, "homestead.p01"), "old save keeps simulating (lettuce ripe)");
            Check(w.rng != 0, "rng seeded on first roll");
        }

        private static void RngTests()
        {
            var a = new Rng(42);
            var b = new Rng(42);
            bool same = true;
            for (int i = 0; i < 100; i++) same &= a.NextDouble() == b.NextDouble();
            Check(same, "same seed same sequence");
            var c = new Rng(7);
            c.State = a.State;
            Eq(a.Next(1000), c.Next(1000), "State continues the sequence");
            Check(new Rng(1).NextDouble() != new Rng(2).NextDouble(), "different seeds differ");
            var z = new Rng(0);
            z.State = 0;
            Check(z.NextDouble() != z.NextDouble(), "state 0 is not stuck");
            int lo = int.MaxValue, hi = int.MinValue;
            double sum = 0;
            for (int i = 0; i < 20000; i++)
            {
                int v = a.Next(6);
                lo = Math.Min(lo, v); hi = Math.Max(hi, v);
                double d = a.NextDouble();
                Check(d >= 0 && d < 1, "NextDouble in [0,1)");
                sum += d;
            }
            Check(lo == 0 && hi == 5, "Next(6) covers 0..5 only: " + lo + ".." + hi);
            Near(0.5, sum / 20000, 0.02, "NextDouble mean");
            Eq(0, a.Next(0), "Next(0)");
        }

        private static void StocksTests()
        {
            var w = Dry();
            w.stock.Clear();
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 2, born = 10 });
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 1, born = 5 });
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 1, born = 10 });
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 1, born = 10, quality = 2 });
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 1, born = 10, rare = true, quality = 3 });
            var carrots = new Lot { qty = 4, born = 1 };
            Stocks.Deposit(w, "pantry", "carrot", carrots);
            carrots.qty = 99;
            Stocks.Deposit(w, "cold", "egg", null);
            Stocks.Deposit(w, "pantry", "tomato", new Lot { qty = 0, born = 1 });
            Eq(6, Stocks.Count(w, "pantry", "tomato"), "count");
            Eq(4, w.stock[0].lots.Count, "merged equal born/quality/rare only");
            Eq(4, Stocks.Count(w, "pantry", "carrot"), "deposit copies the lot");
            Eq(10, Stocks.Total(w, "pantry"), "total pantry");
            Eq(1, Stocks.Total(w, "cold"), "null lot deposits one");
            Eq(0, Stocks.Count(w, "seed", "tomato"), "other loc");
            Lot l;
            Check(Stocks.Withdraw(w, "pantry", "tomato", out l) && l.born == 5 && l.qty == 1, "oldest first");
            Check(Stocks.Withdraw(w, "pantry", "tomato", out l) && l.born == 10 && l.qty == 1, "then next oldest");
            Eq(4, Stocks.Count(w, "pantry", "tomato"), "count after two withdrawals");
            Check(!Stocks.Withdraw(w, "pantry", "onion", out l) && l == null, "empty withdraw fails");

            var lot = new Lot { born = w.minutes };
            Eq("Fresh", Stocks.Stage(w, "tomato", lot, "pantry"), "stage fresh");
            lot.born = w.minutes - 0.5 * 4320;
            Eq("Aging", Stocks.Stage(w, "tomato", lot, "pantry"), "stage aging at 0.5");
            lot.born = w.minutes - 0.8 * 4320;
            Eq("Stale", Stocks.Stage(w, "tomato", lot, "pantry"), "stage stale at 0.8");
            lot.born = w.minutes - 4320;
            Eq("Spoiled", Stocks.Stage(w, "tomato", lot, "pantry"), "stage spoiled at 1.0");
            Eq("Fresh", Stocks.Stage(w, "tomato", lot, "cold"), "cold room factor 0.3");
            Eq("Stale", Stocks.Stage(w, "tomato", new Lot { born = w.minutes - 0.7 * 4320 }, "cargo"), "cargo factor 1.2");
            Eq("Fresh", Stocks.Stage(w, "unknown", lot, "pantry"), "unknown good never spoils");
        }

        private static void Spoilage()
        {
            var w = Dry();
            w.stock.Clear();
            Stocks.Deposit(w, "pantry", "fish", new Lot { qty = 2, born = w.minutes });
            Stocks.Deposit(w, "cold", "fish", new Lot { qty = 3, born = w.minutes });
            Stocks.Deposit(w, "pantry", "wood", new Lot { qty = 1, born = w.minutes });
            Sim.Tick(w, 1430, Rate);
            Eq(2, Stocks.Count(w, "pantry", "fish"), "not yet spoiled");
            Sim.Tick(w, 20, Rate);
            Eq(0, Stocks.Count(w, "pantry", "fish"), "pantry fish spoiled after 1440 min");
            Eq(3, Stocks.Count(w, "cold", "fish"), "cold fish still good");
            Eq(1, Stocks.Count(w, "pantry", "wood"), "wood keeps");
            Eq(2, StatOf(w, "spoiled"), "stats spoiled");
            var f = w.feed.FindLast(x => x.kind == "spoiled");
            Check(f != null && f.a == "fish" && f.b == "pantry" && f.n == 2, "feed spoiled");
        }

        private static void FarmTests()
        {
            var w = Dry();
            const string p = "homestead.p01";
            Check(Farm.CanPlant(w, p, "tomato"), "can plant on a missing plot");
            Check(!Farm.CanPlant(w, p, "fish"), "fish is not plantable");
            Check(!Farm.Plant(w, p, "mushroom", null, "a"), "mushroom refused");
            Eq(0, w.plots.Count, "CanPlant does not create plots");
            Check(Farm.Plant(w, p, "tomato", new Lot(), "a"), "plant tomato");
            Check(!Farm.CanPlant(w, p, "lettuce"), "planted plot refuses");
            Check(!Farm.Plant(w, p, "lettuce", null, "a"), "no double planting");
            Eq(1, Farm.Stage(w, p), "stage 1 right after planting");
            Sim.Tick(w, 360, Rate);
            Near(0.5, Farm.Get(w, p).growth, 1e-9, "half grown at 360 of 720");
            Eq(2, Farm.Stage(w, p), "stage 2");
            Near(0.5, Farm.Get(w, p).water, 1e-9, "water decays 1.0 per 720 min");
            Check(!Farm.Ripe(w, p), "not ripe");
            Lot l;
            Check(!Farm.TakeYield(w, p, "a", out l), "cannot take unripe");
            Sim.Tick(w, 360, Rate);
            Check(Farm.Ripe(w, p), "ripe at exactly 720 min");
            Eq(4, Farm.Stage(w, p), "stage 4");
            Eq(3, Farm.Get(w, p).yieldLeft, "tomato yield 3");
            Eq(2, Farm.Get(w, p).quality, "fertility 1 -> quality 2");
            Near(0, Farm.Get(w, p).water, 1e-9, "dry after 720 min of sun");
            int harvested = w.today.harvested;
            for (int i = 0; i < 3; i++)
                Check(Farm.TakeYield(w, p, "a", out l) && l.qty == 1 && l.quality == 2 && l.born == w.minutes, "take " + i);
            Check(!Farm.TakeYield(w, p, "a", out l), "empty after yield");
            Eq(harvested + 3, w.today.harvested, "ledger harvested");
            var plot = Farm.Get(w, p);
            Eq("", plot.crop, "plot emptied");
            Near(0.9, plot.fertility, 1e-9, "new family -0.1");
            Eq("nightshade", plot.lastFamily, "family remembered");
            Eq(0, Farm.Stage(w, p), "stage 0 empty");

            Farm.Plant(w, p, "potato", null, "a");
            Sim.Tick(w, 960, Rate);
            Eq(4, plot.yieldLeft, "potato yield 4");
            Eq(2, plot.quality, "fertility 0.9 -> quality 2");
            while (Farm.TakeYield(w, p, "a", out l)) { }
            Near(0.65, plot.fertility, 1e-9, "same family -0.25");

            plot.fertility = 0.3;
            Farm.Plant(w, p, "lettuce", null, "a");
            Sim.Tick(w, 480, Rate);
            Eq(1, plot.yieldLeft, "low fertility: lettuce 2-1");
            Eq(1, plot.quality, "low fertility quality 1");
            Check(Farm.TakeYield(w, p, "a", out l) && l.quality == 1, "take low quality");
            Near(0.2, plot.fertility, 1e-9, "fertility 0.3-0.1");
            plot.fertility = 0.1;
            Farm.Plant(w, p, "lettuce", null, "a");
            while (Farm.TakeYield(w, p, "a", out l)) { }
            Sim.Tick(w, 480, Rate);
            Farm.TakeYield(w, p, "a", out l);
            Eq(0.0, plot.fertility, "fertility floors at 0");

            plot.water = 0.1;
            w.weather = "rain";
            Sim.Tick(w, 1, Rate);
            Eq(1.0, plot.water, "rain waters plots");
            Eq(4, StatOf(w, "planted"), "planted counted");
        }

        private static void ForageTests()
        {
            var w = Dry();
            var n = Nodes.Get(w, "greenvale.mushroom.01", "forage", "mushroom", false);
            Eq(2, n.left, "mushroom refill 2");
            Eq(1, Nodes.Get(w, "greenvale.wood.01", "forage", "wood", false).left, "wood refill 1");
            Check(Nodes.Get(w, "greenvale.mushroom.01", "forage", "mushroom", false) == n, "Get returns the same node");
            Check(Nodes.Available(w, n.id), "available");
            Lot l;
            double t0 = w.minutes;
            Check(Nodes.Take(w, n.id, "a", out l) && !l.rare && l.quality == 1, "take 1");
            Near(t0 + 240, n.regrowAt, 1e-9, "regrow scheduled 240 min");
            Sim.Tick(w, 100, Rate);
            Check(Nodes.Take(w, n.id, "a", out l), "take 2");
            Near(t0 + 240, n.regrowAt, 1e-9, "second take keeps the first schedule");
            Check(!Nodes.Available(w, n.id) && !Nodes.Take(w, n.id, "a", out l), "empty");
            Sim.Tick(w, 139, Rate);
            Eq(0, n.left, "not back before 240");
            Sim.Tick(w, 2, Rate);
            Eq(2, n.left, "refilled after 240");
            Eq(0.0, n.regrowAt, "schedule cleared");
            Check(!Nodes.Available(w, "nope"), "unknown node unavailable");

            var r = Nodes.Get(w, "greenvale.mushroom.r1", "forage", "mushroom", true);
            int rare = 0, plain = 0;
            for (int i = 0; i < 4000; i++)
            {
                r.left = 1;
                Nodes.Take(w, r.id, "a", out l);
                if (l.rare) { rare++; Check(l.quality == 3, "rare quality 3"); }
                n.left = 1;
                Nodes.Take(w, n.id, "a", out l);
                if (l.rare) plain++;
            }
            Near(0.08, rare / 4000.0, 0.02, "rare chance about 8%");
            Eq(0, plain, "normal node never rare");
            Eq(1, w.discoveries.FindAll(x => x == "golden_morel").Count, "golden_morel discovered once");
            Eq(1, Feeds(w, "discovered"), "one discovery feed");
            Eq(rare, StatOf(w, "rare"), "rare stat");
        }

        private static void FishTests()
        {
            var w = Dry();
            var n = Nodes.Get(w, "homestead.fish.01", "fish", "fish", false);
            Check(!Nodes.Available(w, n.id), "no bite at start");
            Sim.Tick(w, 0.01, Rate);
            double gap = n.nextBite - w.minutes;
            Check(gap >= 20 / Rate - 1e-6 && gap <= 60 / Rate + 1e-6, "first bite 20..60 real s away: " + gap);
            Sim.Tick(w, n.nextBite - w.minutes + 0.01, Rate);
            Check(Nodes.Available(w, n.id), "bite open");
            Near(8 / Rate, n.biteUntil - w.minutes, 0.02, "bite lasts 8 real s");
            Lot l;
            Check(Nodes.Take(w, n.id, "a", out l) && l.qty == 1 && !l.rare, "catch");
            Check(!Nodes.Available(w, n.id) && !Nodes.Take(w, n.id, "a", out l), "bite over after catch");
            Sim.Tick(w, 0.01, Rate);
            Check(n.nextBite > w.minutes, "next bite scheduled after catch");

            Sim.Tick(w, n.nextBite - w.minutes + 0.01, Rate);
            Check(Nodes.Available(w, n.id), "second bite");
            Sim.Tick(w, 8 / Rate + 0.1, Rate);
            Check(!Nodes.Available(w, n.id), "bite expires untaken");
            Check(n.nextBite > w.minutes, "expiry schedules the next bite");
            int before = Feeds(w, "fish_away");
            Nodes.Missed(w, n.id);
            Eq(before + 1, Feeds(w, "fish_away"), "Missed feeds fish_away");
            Check(n.nextBite > w.minutes, "Missed after expiry keeps the schedule");

            Sim.Tick(w, n.nextBite - w.minutes + 0.01, Rate);
            Check(Nodes.Available(w, n.id), "third bite");
            Nodes.Missed(w, n.id);
            Check(!Nodes.Available(w, n.id), "Missed ends an open bite");
            Sim.Tick(w, 0.01, Rate);
            Check(n.nextBite > w.minutes, "rescheduled after Missed");

            double min = 1e9, max = 0;
            for (int i = 0; i < 300; i++)
            {
                Sim.Tick(w, n.nextBite - w.minutes + 0.01, Rate);
                double open = w.minutes;
                Nodes.Take(w, n.id, "a", out l);
                Sim.Tick(w, 0.01, Rate);
                double g = n.nextBite - open;
                min = Math.Min(min, g); max = Math.Max(max, g);
            }
            Check(min >= 20 / Rate && max <= 60 / Rate + 0.02 && max - min > 40 / Rate * 0.8, "gaps spread over 20..60 s: " + min + ".." + max);

            var r = Nodes.Get(w, "greenvale.fish.r1", "fish", "fish", true);
            int rare = 0, bites = 0;
            for (int i = 0; i < 2000; i++)
            {
                Sim.Tick(w, Math.Max(0.01, r.nextBite - w.minutes + 0.01), Rate);
                if (!Nodes.Available(w, r.id)) continue;
                bites++;
                bool rb = r.rareBite;
                Nodes.Take(w, r.id, "a", out l);
                if (l.rare) rare++;
                Check(l.rare == rb && (!l.rare || l.quality == 3), "catch matches the bite");
                Sim.Tick(w, 0.01, Rate);
            }
            Check(bites > 1500, "rare node bites: " + bites);
            Near(0.06, rare / (double)bites, 0.02, "rare fish about 6%");
            Check(w.discoveries.Contains("silver_trout"), "silver_trout discovered");
        }

        private static void MarketTests()
        {
            var w = Dry();
            double now = w.minutes;
            Eq(6, Market.SellPrice(w, "tomato", new Lot { born = now }), "base price");
            Eq(8, Market.SellPrice(w, "tomato", new Lot { born = now, quality = 2 }), "q2 7.8 -> 8");
            Eq(11, Market.SellPrice(w, "tomato", new Lot { born = now, quality = 3 }), "q3 10.8 -> 11");
            Eq(43, Market.SellPrice(w, "tomato", new Lot { born = now, quality = 3, rare = true }), "rare x4");
            Eq(5, Market.SellPrice(w, "tomato", new Lot { born = now - 0.6 * 4320 }), "aging 4.8 -> 5");
            Eq(3, Market.SellPrice(w, "tomato", new Lot { born = now - 0.9 * 4320 }), "stale 3");
            Eq(1, Market.SellPrice(w, "tomato", new Lot { born = now - 2 * 4320 }), "spoiled min 1");
            Eq(1, Market.SellPrice(w, "nope", new Lot()), "unknown good 1");
            Eq(6, Market.SellPrice(w, "tomato", null), "null lot = fresh");
            int coins = w.coins;
            Eq(10, Market.Sell(w, "fish", new Lot { born = now }, "Ann"), "sell fish");
            Eq(coins + 10, w.coins, "coins");
            Check(w.today.income == 10 && w.today.sold == 1, "ledger sold");
            var f = w.feed[w.feed.Count - 1];
            Check(f.kind == "sold" && f.who == "Ann" && f.a == "fish" && f.n == 10, "feed sold");

            coins = w.coins;
            Eq(23, Restaurant.Paid(w, "Salad_Tomato", 5, "Ann"), "dish + tip");
            Eq(26, Restaurant.Paid(w, "Soup_Mushroom_SO", -3, "Ann"), "_SO suffix and negative tip");
            Eq(15, Restaurant.Paid(w, "Burger_Meat", 0, "Ann"), "unknown recipe 15");
            Eq(coins + 64, w.coins, "paid coins");
            Eq(3, w.today.served, "served");
            Eq(106, w.reputation, "reputation +2 per served");
            Eq("tomato_salad", w.feed.Find(x => x.kind == "served").a, "served feed carries dish id");
            Restaurant.Expired(w, "Salad_Tomato");
            Eq(101, w.reputation, "expired -5");
            Eq(1, w.today.lost, "lost");
            w.reputation = 3;
            Restaurant.Expired(w, "x");
            Eq(0, w.reputation, "reputation floors at 0");
            w.reputation = 999;
            Restaurant.Paid(w, "Salad_Tomato", 0, "a");
            Eq(1000, w.reputation, "reputation caps at 1000");

            Check(!Sim.New("x", 1).restaurantOpen, "a new campaign starts closed");
            Restaurant.SetOpen(w, true, "a");
            Check(w.restaurantOpen && Feeds(w, "open") == 1, "open");
            Restaurant.SetOpen(w, true, "a");
            Eq(1, Feeds(w, "open"), "no feed when unchanged");
            Restaurant.SetOpen(w, false, "a");
            Check(!w.restaurantOpen && Feeds(w, "closed") == 1, "closed");

            Check(Travel.CanGo(w, "greenvale"), "can go greenvale");
            Check(!Travel.CanGo(w, "homestead"), "not to the current scene");
            Check(!Travel.CanGo(w, "atlantis"), "unknown scene");
            Travel.Arrive(w, "greenvale");
            Check(w.scene == "greenvale" && Feeds(w, "arrived") == 1, "arrive");
            Check(Discoveries.Add(w, "x", "a") && !Discoveries.Add(w, "x", "a"), "discovery once");

            for (int i = 0; i < 40; i++) FeedLog.Push(w, "k", null, null, null, i);
            Eq(24, w.feed.Count, "feed capped at 24");
            Eq(39, w.feed[23].n, "newest last");
            Eq(w.feedSeq, w.feed[23].seq, "seq increases");
            Eq("", w.feed[23].who, "null strings become empty");
        }

        private static void DayTests()
        {
            var w = Dry();
            Check(Sim.Day(w) == 1 && Sim.Hour(w) == 6 && Sim.Minute(w) == 0, "starts day 1 06:00");
            Eq(1, w.today.day, "today is day 1");
            Market.Sell(w, "tomato", null, "a");
            Sim.Tick(w, 1079, Rate);
            Check(Sim.Day(w) == 1 && Sim.Hour(w) == 23 && Sim.Minute(w) == 59, "23:59");
            Eq(0, w.history.Count, "no rollover yet");
            Sim.Tick(w, 2, Rate);
            Check(Sim.Day(w) == 2 && Sim.Hour(w) == 0 && Sim.Minute(w) == 1, "day 2 00:01");
            Eq(1, w.history.Count, "rolled over");
            Check(w.history[0].day == 1 && w.history[0].income == 6 && w.history[0].sold == 1, "yesterday in history");
            Check(w.today.day == 2 && w.today.income == 0, "fresh today");
            var f = w.feed.FindLast(x => x.kind == "day");
            Check(f != null && f.n == 2, "feed day 2");
            Sim.Tick(w, 30 * 1440, Rate);
            Eq(16, Sim.Day(w), "one Tick simulates at most 14 days");
            Sim.Tick(w, 10 * 1440, Rate);
            Eq(14, w.history.Count, "history capped at 14");
            Eq(Sim.Day(w) - 1, w.history[13].day, "newest history is yesterday");
            Eq(Sim.Day(w) - 14, w.history[0].day, "oldest kept is 14 days back");

            w.minutes = 12 * 60;
            Near(1, Sim.Light(w), 1e-9, "noon light 1");
            w.minutes = 2 * 60;
            Eq(0.0, Sim.Light(w), "night light 0");
            w.minutes = 8 * 60;
            double morning = Sim.Light(w);
            w.minutes = 16 * 60;
            Check(morning > 0.1 && morning < 0.9 && Math.Abs(morning - Sim.Light(w)) < 1e-9, "symmetric soft light " + morning);

            var before = Json.Write(w);
            Sim.Tick(w, 0, Rate);
            Sim.Tick(w, -5, Rate);
            Sim.Tick(w, double.NaN, Rate);
            Sim.Tick(null, 5, Rate);
            Eq(before, Json.Write(w), "zero/negative/NaN dt do nothing");
            Sim.Tick(w, 5, 0);
            Check(w.minutes == 16 * 60 + 5, "bad clock rate falls back to the default");
        }

        private static void WeatherTests()
        {
            var w = Sim.New("wx", 99);
            Eq(720.0, w.weatherUntil, "first change at 12:00");
            var counts = new Dictionary<string, int> { { "sun", 0 }, { "cloud", 0 }, { "rain", 0 }, { "storm", 0 } };
            const int halves = 4000;
            int forecastOk = 0;
            for (int i = 0; i < halves; i++)
            {
                string fc = w.forecast;
                double until = w.weatherUntil;
                Sim.Tick(w, 720, Rate);
                if (w.weather == fc && w.weatherUntil == until + 720) forecastOk++;
                counts[w.weather]++;
            }
            Eq(halves, forecastOk, "each half day becomes the forecast");
            Near(0.50, counts["sun"] / (double)halves, 0.03, "sun 50%");
            Near(0.25, counts["cloud"] / (double)halves, 0.03, "cloud 25%");
            Near(0.20, counts["rain"] / (double)halves, 0.03, "rain 20%");
            Near(0.05, counts["storm"] / (double)halves, 0.015, "storm 5%");
        }

        // A busy campaign: farming, foraging, fishing, selling and serving over 1000 frames of varying length.
        private static string Campaign(int seed, bool reloadHalfway)
        {
            var w = Sim.New("det", seed);
            for (int i = 1; i <= 4; i++) Farm.Plant(w, "homestead.p0" + i, i % 2 == 0 ? "lettuce" : "tomato", null, "a");
            Nodes.Get(w, "homestead.mushroom.01", "forage", "mushroom", false);
            Nodes.Get(w, "greenvale.mushroom.r1", "forage", "mushroom", true);
            Nodes.Get(w, "homestead.fish.01", "fish", "fish", false);
            Nodes.Get(w, "greenvale.fish.r1", "fish", "fish", true);
            for (int i = 0; i < 1000; i++)
            {
                if (reloadHalfway && i == 500) w = Json.Read<World>(Json.Write(w));
                double dt = i % 100 == 99 ? 61.3 : 0.05 + (i % 13) * 0.37;
                Sim.Tick(w, dt, Rate);
                Lot l;
                foreach (var n in w.nodes)
                    if (Nodes.Available(w, n.id) && (n.kind == "forage" || i % 3 != 0) && Nodes.Take(w, n.id, "a", out l))
                        Stocks.Deposit(w, n.kind == "fish" ? "cold" : "cargo", n.good, l);
                foreach (var p in w.plots)
                {
                    if (!Farm.TakeYield(w, p.id, "b", out l)) continue;
                    Stocks.Deposit(w, "pantry", l.quality > 1 ? p.crop : "x", l);
                    if (p.crop == "") Farm.Plant(w, p.id, i % 2 == 0 ? "carrot" : "lettuce", null, "b");
                }
                if (i % 50 == 0 && Stocks.Withdraw(w, "pantry", "tomato", out l)) Market.Sell(w, "tomato", l, "c");
                if (i % 70 == 0) Restaurant.Paid(w, "Salad_Tomato", i % 7, "c");
            }
            return Json.Write(w);
        }

        private static void Determinism()
        {
            string a = Campaign(1234, false);
            string b = Campaign(1234, false);
            Eq(a, b, "same seed, same world after 1000 ticks");
            Check(a != Campaign(4321, false), "different seed, different world");
            Eq(a, Campaign(1234, true), "save/reload halfway continues identically (rng state persisted)");
            var w = Json.Read<World>(a);
            Check(w.minutes > 360 + 1000 * 0.05 && w.history.Count > 0 && w.feed.Count > 0 && StatOf(w, "fished") > 0
                && StatOf(w, "foraged") > 0 && StatOf(w, "harvested") > 0, "campaign exercised the systems");
        }
    }
}
