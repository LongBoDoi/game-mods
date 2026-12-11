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
            Section("Shop prices, upgrades, watering, upkeep", BusinessTests);
            Section("Works: mill, dairy, animals, compost", WorksTests);
            Section("Restaurant: menu, customers, contracts", RestaurantTests);
            Section("Expeditions: trail, wood, gear, floods", ExpeditionTests);
            Section("Campaign: chapters, events, catering, festival", CampaignTests);
            Section("M8: preserving, pig, animal care, production upgrades", M8WorksTests);
            Section("M8: events, critic dish, catering, festival stock", M8CampaignTests);
            Section("M8: coast, tide, bees, discoveries, v6 save", M8WorldTests);
            Section("clock and day rollover", DayTests);
            Section("weather", WeatherTests);
            Section("determinism and reload", Determinism);
            Section("review: moved goods keep their stage, pickles wait for salt, drought forecast", ReviewFixes);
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
        private static void BusinessTests()
        {
            // Daily prices: list price on day 1, redrawn at each dawn within 80..120 %, same draw after a reload.
            var w = Dry();
            Eq(100, Market.Pct(w, "tomato"), "day 1 list price");
            Sim.Tick(w, 1440, Rate);
            bool moved = false;
            foreach (string id in Defs.Goods.Keys)
            {
                int pct = Market.Pct(w, id);
                Check(pct >= 80 && pct <= 120, id + " price in 80..120: " + pct);
                if (pct != 100) moved = true;
            }
            Check(moved, "prices moved at dawn");
            var copy = Json.Read<World>(Json.Write(w));
            Sim.Tick(w, 1440, Rate);
            Sim.Tick(copy, 1440, Rate);
            Check(Json.Write(w) == Json.Write(copy), "a reloaded save draws the same prices");
            w.prices["tomato"] = 120;
            Eq(7, Market.SellPrice(w, "tomato", new Lot { born = w.minutes }), "sell 6 x 1.2 = 7.2 -> 7");
            Eq(11, Market.BuyPrice(w, "tomato"), "buy 6 x 1.2 x 1.5 = 10.8 -> 11");
            w.prices["tomato"] = 80;
            Eq(8, Market.BuyPrice(w, "tomato"), "buy 6 x 0.8 x 1.5 = 7.2 -> 8");

            // Upgrades: tiers, prices, effects, never on credit.
            w = Dry();
            w.coins = 1000;
            Eq(150, Upgrades.NextPrice(w, "wagon"), "wagon tier 1 price");
            Check(Upgrades.Buy(w, "wagon", "Ann") && w.cargoCap == 20 && w.coins == 850, "wagon 1: 20 slots");
            Check(Upgrades.Buy(w, "wagon", "Ann") && w.cargoCap == 30 && w.coins == 530, "wagon 2: 30 slots");
            Check(!Upgrades.Buy(w, "wagon", "Ann") && Upgrades.NextPrice(w, "wagon") == 0 && w.coins == 530, "wagon maxed");
            Check(!Upgrades.Buy(w, "rocket", "Ann") && w.coins == 530, "unknown upgrade");
            Eq(470, w.today.expense, "upgrades are expenses");
            var last = w.feed[w.feed.Count - 1];
            Check(last.kind == "upgraded" && last.a == "wagon" && last.b == "2" && last.n == 320, "feed upgraded");
            w.coins = 100;
            Check(!Upgrades.Buy(w, "bed2", "Ann") && w.coins == 100 && Upgrades.Level(w, "bed2") == 0, "too poor for bed 2");

            // The second bed: shut until bought, and a crop already there stays harvestable.
            Check(Farm.Locked(w, "homestead.05") && !Farm.Locked(w, "homestead.01"), "bed 2 locked");
            Check(!Farm.CanPlant(w, "homestead.05", "lettuce") && !Farm.Water(w, "homestead.05", "a"), "no planting or watering on a locked plot");
            w.coins = 200;
            Check(Upgrades.Buy(w, "bed2", "Ann") && !Farm.Locked(w, "homestead.05"), "bed 2 bought");
            Check(Farm.Plant(w, "homestead.05", "lettuce", new Lot(), "a"), "plant in bed 2");

            // Watering: dry soil grows at a quarter speed; rain and the sprinkler water.
            w = Dry();
            Farm.Plant(w, "homestead.01", "lettuce", new Lot(), "a");
            Farm.Plant(w, "homestead.02", "lettuce", new Lot(), "a");
            Farm.Get(w, "homestead.01").water = 0;
            Check(Farm.Dry(Farm.Get(w, "homestead.01")) && !Farm.Dry(Farm.Get(w, "homestead.02")), "dry below 0.4");
            Sim.Tick(w, 240, Rate);
            Near(240.0 / 480 * 0.25, Farm.Get(w, "homestead.01").growth, 1e-6, "dry plot grows at 1/4");
            Check(Farm.Get(w, "homestead.02").growth > 0.49, "watered plot grows at full speed");
            Check(Farm.Water(w, "homestead.01", "a") && Farm.Get(w, "homestead.01").water == 1, "watered");
            Check(!Farm.Water(w, "homestead.01", "a"), "already full");
            Farm.Get(w, "homestead.02").water = 0;
            Farm.Get(w, "greenvale.09");
            Sim.Tick(w, 360, Rate);
            Near(0.5, Farm.Get(w, "greenvale.09").water, 1e-9, "water decays 1.0 per 720 min");
            Sim.Tick(w, 360, Rate);
            Near(0, Farm.Get(w, "greenvale.09").water, 1e-9, "dry after 720 min of sun");
            w.upgrades["sprinkler"] = 1;
            Sim.Tick(w, 5, Rate);
            Check(Farm.Get(w, "homestead.02").water == 1, "the sprinkler waters the homestead farm");
            Check(Farm.Get(w, "greenvale.09").water < 0.4, "but not other places");
            w.weather = "rain";
            Sim.Tick(w, 5, Rate);
            Eq(1.0, Farm.Get(w, "greenvale.09").water, "rain waters everything");

            // The upgraded cold room halves spoilage there only.
            w = Dry();
            var egg = new Lot { born = w.minutes - 0.7 * 8640 / 0.3 };
            Eq("Aging", Stocks.Stage(w, "egg", egg, "cold"), "cold egg aging");
            w.upgrades["coldroom"] = 1;
            Eq("Fresh", Stocks.Stage(w, "egg", egg, "cold"), "upgraded cold room: fresh again");
            Eq("Spoiled", Stocks.Stage(w, "egg", egg, "pantry"), "pantry unchanged");

            // Upkeep at midnight: base + per tier, into the closing day's ledger, never below 0.
            w = Dry();
            w.coins = 50;
            w.upgrades["wagon"] = 2;
            w.minutes = 1440 - 1;
            Sim.Tick(w, 2, Rate);
            Ledger closed = w.history[w.history.Count - 1];
            Check(w.coins == 50 - 14 && closed.upkeep == 14 && closed.expense == 14, "upkeep 6 + 2 x 4: " + w.coins + " " + closed.upkeep);
            w.coins = 3;
            Sim.Tick(w, 1440, Rate);
            Check(w.coins == 0 && w.history[w.history.Count - 1].upkeep == 3, "upkeep stops at 0 coins");
            Sim.Tick(w, 1440, Rate);
            Check(w.coins == 0 && w.history[w.history.Count - 1].upkeep == 0, "no debt");
        }

        private static void WorksTests()
        {
            var w = Dry();
            // Accepts only its goods, up to its input capacity.
            Check(Works.Accepts(w, "mill", "wheat") && !Works.Accepts(w, "mill", "tomato"), "the mill takes wheat only");
            Check(!Works.Accepts(w, "smithy", "wheat") && !Works.Accepts(w, "mill", "nope"), "unknown work or good");
            for (int i = 0; i < 6; i++) Check(Works.Load(w, "mill", "wheat", "a"), "load wheat " + i);
            Check(!Works.Load(w, "mill", "wheat", "a"), "mill input full at 6");
            Check(Works.Accepts(w, "compost", "fish") && Works.Accepts(w, "barn", "carrot") && !Works.Accepts(w, "coop", "carrot"), "compost takes anything; the cow eats carrots, hens do not");

            // 120 minutes a flour; the bran feeds the hens.
            Sim.Tick(w, 119, Rate);
            Check(!Works.Ready(w, "mill"), "no flour before 120 min");
            Sim.Tick(w, 2, Rate);
            Check(Works.Ready(w, "mill") && Works.Get(w, "mill").input == 5, "one flour after 120 min");
            Eq(1, Stocks.Count(w, "feed", "feed"), "the bran went into the feed store");
            Lot lot;
            Check(Works.Take(w, "mill", "a", out lot) && lot != null && lot.born == w.minutes, "take the flour");
            Check(!Works.Take(w, "mill", "a", out lot), "nothing else ready yet");

            // A full output stops the mill: the bottleneck.
            Sim.Tick(w, 120 * 10, Rate);
            Eq(4, Works.Get(w, "mill").output, "output capped at 4");
            Eq(1, Works.Get(w, "mill").input, "the rest waits");
            Eq(0.0, Works.Get(w, "mill").progress, "no progress while the output is full");
            Works.Take(w, "mill", "a", out lot);
            Sim.Tick(w, 120, Rate);
            Check(Works.Get(w, "mill").output == 4 && Works.Get(w, "mill").input == 0, "it resumes once a flour is taken");
            Check(w.today.made >= 5 || w.history.Count > 0, "made counted");

            // Hens: an egg per grain every 180 min; hungry hens just wait.
            w = Dry();
            Works.Load(w, "coop", "wheat", "a");
            Sim.Tick(w, 180, Rate);
            Check(Works.Ready(w, "coop") && Works.Get(w, "coop").input == 0, "an egg");
            Sim.Tick(w, 1000, Rate);
            Eq(1, Works.Get(w, "coop").output, "no grain, no more eggs");
            Eq(0.0, Works.Get(w, "coop").progress, "hungry hens keep no half egg");

            // The cow: two feed a milk, and her manure becomes compost (she was hungry a while, so a little slower).
            Works.Load(w, "barn", "carrot", "a");
            Sim.Tick(w, 400, Rate);
            Check(!Works.Ready(w, "barn"), "one feed is not enough");
            Check(Works.Get(w, "barn").health < 1, "a hungry cow loses health");
            Works.Load(w, "barn", "feed", "a");
            Sim.Tick(w, 480, Rate);
            Check(Works.Ready(w, "barn") && Works.Get(w, "compost").output == 1, "milk and manure");
            Eq(1, Works.Get(w, "barn").mess, "the pen gets messy");

            // The dairy: two milk a cheese, whey to the compost.
            Works.Load(w, "dairy", "milk", "a");
            Works.Load(w, "dairy", "milk", "a");
            Sim.Tick(w, 240, Rate);
            Check(Works.Ready(w, "dairy") && Works.Get(w, "compost").output == 2, "cheese and whey");

            // The compost bin: anything becomes a sack of compost in 240 min; a sack restores a tired plot.
            Works.Load(w, "compost", "fish", "a");
            Sim.Tick(w, 240, Rate);
            Eq(3, Works.Get(w, "compost").output, "a sack from the bin");
            Check(!Works.Accepts(w, "compost", "compost"), "a sack does not go back in");
            Check(Works.Take(w, "compost", "a", out lot) && Works.Get(w, "compost").output == 2, "take a sack");
            Farm.Get(w, "homestead.01").fertility = 0.3;
            Farm.Get(w, "homestead.03").fertility = 1;
            Farm.Get(w, "homestead.05").fertility = 0.2;   // bed 2, still locked
            Check(Farm.CanFertilize(w, "homestead.01") && !Farm.CanFertilize(w, "homestead.03") && !Farm.CanFertilize(w, "homestead.05"),
                "tired open plots take compost; healthy or locked ones do not");
            Check(Farm.Fertilize(w, "homestead.01", "Ann"), "spread a sack");
            Near(0.8, Farm.Get(w, "homestead.01").fertility, 1e-9, "0.3 + 0.5");
            Check(Feeds(w, "composted") == 1, "feed composted");

            // A save keeps the works exactly.
            var back = Json.Read<World>(Json.Write(w));
            Check(Json.Write(back) == Json.Write(w), "works round-trip");
        }

        private static void RestaurantTests()
        {
            // The menu: starts with three dishes, the last one stays, pizza needs the oven.
            var w = Dry();
            Eq(3, Menu.Count(w), "starter menu");
            Check(Menu.On(w, "pancake") && !Menu.On(w, "mushroom_soup"), "starter dishes");
            Check(Menu.Toggle(w, "mushroom_soup", "a") && Menu.On(w, "mushroom_soup") && Menu.Count(w) == 4, "soup on");
            Check(!Menu.Toggle(w, "pizza", "a") && !Menu.On(w, "pizza"), "pizza locked");
            Check(!Menu.Toggle(w, "burger", "a"), "unknown dish");
            w.coins = 1000;
            Check(Upgrades.Buy(w, "oven", "a") && Menu.Toggle(w, "pizza", "a") && Menu.On(w, "pizza"), "oven unlocks pizza");
            w.menu = new List<string> { "pancake" };
            Check(!Menu.Toggle(w, "pancake", "a") && Menu.On(w, "pancake"), "last dish stays");
            Eq("", Menu.Short(w, "pancake"), "starter stock cooks pancakes");
            Eq("", Menu.Short(w, "mushroom_soup"), "3 mushrooms make one soup");
            Lot lot;
            Stocks.Withdraw(w, "pantry", "mushroom", out lot);
            Eq("mushroom", Menu.Short(w, "mushroom_soup"), "2 mushrooms: soup short");
            Eq("dough", Menu.Short(w, "pizza"), "no dough: pizza short");
            var migrated = Json.Read<World>("{\"version\":3,\"menu\":null}");
            Check(migrated.menu != null && migrated.menu.Count == 3, "an older save gets the starter menu");

            // Customers: pay, patience and reputation by kind.
            w = Dry();
            int rep = w.reputation;
            Eq(18, Restaurant.Paid(w, "Salad_Tomato", 0, "a", "regular", 0.2), "regular pays the price");
            Eq(rep + 2, w.reputation, "regular +2");
            Eq(18, Restaurant.Paid(w, "Salad_Tomato", 0, "a", "traveler", 0.2), "slow traveler pays the price");
            Eq(23, Restaurant.Paid(w, "Salad_Tomato", 0, "a", "traveler", 0.8), "quick traveler pays 18 x 1.3 = 23.4");
            Eq(rep + 2 + 2 + 3, w.reputation, "quick service +1");
            Eq(rep + 7, rep + w.today.rep, "the ledger keeps the day's reputation");
            rep = w.reputation;
            Eq(60, Restaurant.Paid(w, "Pancake_Plain", 0, "a", "critic", 0.1), "critic pays double");
            Eq(rep + 30, w.reputation, "critic with a 3-dish menu +30");
            w.menu.Add("carrot_bun");
            rep = w.reputation;
            Restaurant.Paid(w, "Pancake_Plain", 0, "a", "critic", 0.6);
            Eq(rep + 30 + 15 + 1, w.reputation, "critic, broad menu, quick");
            rep = w.reputation;
            Restaurant.Expired(w, "Pancake_Plain", "critic");
            Eq(rep - 40, w.reputation, "a critic left waiting -40");
            Restaurant.Expired(w, "Pancake_Plain", "traveler");
            Eq(rep - 45, w.reputation, "a traveler -5");
            var f = w.feed[w.feed.Count - 1];
            Check(f.kind == "expired" && f.a == "pancake" && f.b == "traveler", "feed expired names the customer");
            Eq(2, StatOf(w, "dish.pancake"), "served dishes are counted");
            Near(1.3, Customers.Patience(w, "regular"), 1e-9, "regular waits longer");
            Near(0.75, Customers.Patience(w, "traveler"), 1e-9, "traveler in a hurry");
            w.coins = 1000;
            Upgrades.Buy(w, "decor", "a");
            Near(1.3 * 1.25, Customers.Patience(w, "regular"), 1e-9, "decor: everyone waits longer");

            // Who comes: no critic under 250 reputation, at most one a day; regulars order the house favourite.
            w = Dry();
            w.reputation = 249;
            for (int i = 0; i < 300; i++) Check(Customers.Pick(w) != "critic", "no critic at 249");
            w.reputation = 400;
            int critics = 0, travelers = 0;
            for (int i = 0; i < 300; i++)
            {
                string c = Customers.Pick(w);
                if (c == "critic") critics++;
                if (c == "traveler") travelers++;
            }
            Eq(1, critics, "one critic a day");
            Check(travelers > 90 && travelers < 180, "about 45 % travelers: " + travelers);
            Sim.Tick(w, 1440, Rate);
            critics = 0;
            for (int i = 0; i < 300; i++) if (Customers.Pick(w) == "critic") critics++;
            Eq(1, critics, "a critic again the next day");
            w.stats["dish.steamed_fish"] = 9;
            var offered = new List<string> { "tomato_salad", "pancake", "steamed_fish" };
            int fav = 0;
            for (int i = 0; i < 300; i++) if (Customers.Choose(w, "regular", offered) == "steamed_fish") fav++;
            Check(fav > 170 && fav < 260, "regulars favour the most served dish: " + fav);
            fav = 0;
            for (int i = 0; i < 300; i++) if (Customers.Choose(w, "traveler", offered) == "steamed_fish") fav++;
            Check(fav > 60 && fav < 140, "travelers pick evenly: " + fav);
            Eq("", Customers.Choose(w, "regular", new List<string>()), "nothing offered");

            // Demand: menu, reputation and tables.
            w = Dry();
            Near(1.5 - 0.24 - 0.05, Customers.Interval(w), 1e-9, "3 dishes, 100 reputation");
            Eq(3, Customers.MaxOrders(w), "3 orders at once");
            w.coins = 1000;
            Upgrades.Buy(w, "tables", "a");
            Eq(4, Customers.MaxOrders(w), "tables 1: 4");
            Upgrades.Buy(w, "tables", "a");
            Eq(5, Customers.MaxOrders(w), "tables 2: 5");
            w.reputation = 1000;
            w.menu = new List<string> { "tomato_salad", "pancake", "steamed_fish", "mushroom_soup", "carrot_bun" };
            Near(0.5, Customers.Interval(w), 1e-9, "busy floor");
            Eq(6 + 4 * 2, Defs.UpkeepBase + Defs.UpkeepPerTier * Upgrades.Tiers(w), "restaurant upgrades raise upkeep");

            // Contracts: offered at the start, accepted, filled; a missed one costs reputation.
            w = Dry();
            Check(w.contract != null && !w.contract.accepted && w.contract.qty > 0 && w.contract.reward > 0, "an offer from day 1");
            var con = w.contract;
            Check(!Contracts.Wants(w, con.good) && !Contracts.Deliver(w, con.good, "a"), "nothing taken before accepting");
            Check(Contracts.Accept(w, "a") && w.contract.due == 3 && !Contracts.Accept(w, "a"), "accept: due day 3");
            Check(!Contracts.Wants(w, con.good == "egg" ? "fish" : "egg"), "only its good");
            int coins = w.coins;
            rep = w.reputation;
            for (int i = 0; i < con.qty; i++) Check(Contracts.Deliver(w, con.good, "a"), "deliver " + i);
            Check(w.contract == null && w.coins == coins + con.reward && w.reputation == rep + 20, "filled: paid and +20");
            Check(!Contracts.Deliver(w, con.good, "a"), "no more after it is filled");
            Sim.Tick(w, 1440, Rate);
            Check(w.contract != null && !w.contract.accepted, "a new offer at dawn");
            Contracts.Accept(w, "a");
            Sim.Tick(w, 1440, Rate);
            Check(w.contract != null && w.contract.accepted, "still running on its due day");
            rep = w.reputation;
            Sim.Tick(w, 1440 * 2, Rate);
            Check(w.contract != null && !w.contract.accepted, "missed: dropped, a new offer");
            Eq(rep - 25, w.reputation, "missed contract -25");
            var copy = Json.Read<World>(Json.Write(w));
            Check(copy.contract != null && copy.contract.good == w.contract.good && copy.contract.qty == w.contract.qty, "contract saved");
        }

        private static void ExpeditionTests()
        {
            // The meadow is locked until the old trail sign is found; the find opens it and honey cake.
            var w = Sim.New("t", 3);
            Check(Travel.CanGo(w, "homestead", "greenvale") && !Travel.CanGo(w, "homestead", "meadow") && Travel.Locked(w, "meadow"), "meadow locked");
            Check(!Menu.Unlocked(w, "honey_cake") && !Menu.Toggle(w, "honey_cake", "a"), "honey cake locked");
            int rep = w.reputation;
            Check(Discoveries.Add(w, Defs.TrailDiscovery, "a") && !Discoveries.Add(w, Defs.TrailDiscovery, "a"), "the trail is found once");
            Eq(rep + 25, w.reputation, "a find spreads the word once");
            Check(Travel.CanGo(w, "homestead", "meadow") && Menu.Toggle(w, "honey_cake", "a"), "meadow and honey cake open");
            Eq("Cake_Plain", Defs.Dish("honey_cake").recipe, "honey cake recipe");
            Check(Defs.DishByRecipe("Cake_Plain").id == "honey_cake" && Defs.DishByRecipe("Pancake_Plain").id == "pancake", "cake and pancake apart");
            Eq("golden_comb", Defs.RareDiscovery("honey"), "rare honey");

            // Wood: upgrades take it from the woodpile, never from the pantry; no wood, no upgrade.
            w = Sim.New("t", 3);
            w.coins = 1000;
            Stocks.Deposit(w, "pantry", "wood", new Lot { qty = 9 });
            Eq(6, Upgrades.NextWood(w, "bed2"), "bed 2 takes 6 wood");
            Check(!Upgrades.Buy(w, "bed2", "a") && w.coins == 1000, "pantry wood does not count");
            Stocks.Deposit(w, "yard", "wood", new Lot { qty = 5 });
            Check(!Upgrades.Buy(w, "bed2", "a"), "5 of 6 wood");
            Stocks.Deposit(w, "yard", "wood", new Lot { qty = 3 });
            Check(Upgrades.Buy(w, "bed2", "a") && Stocks.Count(w, "yard", "wood") == 2 && w.coins == 800, "bed 2: 200 coins and 6 wood");
            Eq(0, Upgrades.NextWood(w, "bed2"), "maxed: no more wood");
            Check(Upgrades.Buy(w, "rod", "a") && Stocks.Count(w, "yard", "wood") == 0, "rod: 2 wood");

            // The cold box: wagon cargo stays fresh about three times longer.
            w = Dry();
            var lot = new Lot { born = w.minutes };
            w.minutes += 1440 * 0.7;   // milk lasts 2880 min; cargo x1.2 -> 2400: 0.42 of it
            Eq("Fresh", Stocks.Stage(w, "milk", lot, "cargo"), "0.42 of the cargo life");
            w.minutes += 1440;
            Eq("Spoiled", Stocks.Stage(w, "milk", lot, "cargo"), "no cold box");
            w.coins = 1000;
            Upgrades.Buy(w, "coldbox", "a");
            Eq("Fresh", Stocks.Stage(w, "milk", lot, "cargo"), "cold box: 2400 / 0.35 = 6857 min");
            Eq("Stale", Stocks.Stage(w, "milk", lot, "pantry"), "the pantry is not the cold box");

            // The rod: longer bites, more rare fish (same seed: rod vs no rod).
            int plain = 0, rodded = 0;
            double plainBite = 0, rodBite = 0;
            for (int k = 0; k < 2; k++)
            {
                w = Dry();
                if (k == 1) { w.coins = 1000; Upgrades.Buy(w, "rod", "a"); }
                var n = Nodes.Get(w, "greenvale.fish.01", "fish", "fish", true);
                int rares = 0;
                double longest = 0;
                for (int i = 0; i < 4000; i++)
                {
                    Sim.Tick(w, 1, Rate);
                    if (n.biteUntil > 0 && n.biteUntil - w.minutes > longest) longest = n.biteUntil - w.minutes;
                    if (n.biteUntil > 0 && n.rareBite) { rares++; n.biteUntil = 0; n.rareBite = false; n.nextBite = 0; }
                }
                if (k == 0) { plain = rares; plainBite = longest; } else { rodded = rares; rodBite = longest; }
            }
            Check(rodBite > plainBite * 1.5, "rod bites last longer: " + plainBite + " -> " + rodBite);
            Check(rodded > plain, "rod hooks more rare fish: " + plain + " -> " + rodded);

            // Floods: rain or a storm floods the bridge until the weather turns; the forecast warns half a day ahead.
            w = Dry();
            Check(!Hazards.Flooded(w) && Hazards.FloodAt(w) < 0, "sun: dry, none coming");
            w.forecast = "rain";
            Near(1e9, Hazards.FloodAt(w), 1e-6, "rain forecast: floods when the weather turns");
            w.weather = "storm";
            Check(Hazards.Flooded(w), "storm floods");
            Eq(-1.0, Hazards.FloodAt(w), "storm then rain: stays flooded past the turn");
            w.forecast = "cloud";
            Near(1e9, Hazards.FloodAt(w), 1e-6, "flooded: clears when the weather turns");
        }

        private static void CampaignTests()
        {
            // Chapter 1: three days in the black, one upgrade, ten dishes served; then chapter 2 and its recipes.
            var w = Dry();
            w.coins = 1000;
            Eq(1, w.chapter, "a new campaign starts at chapter 1");
            Check(!Menu.Unlocked(w, "cucumber_salad") && !Menu.Unlocked(w, "carrot_cake"), "chapter recipes locked");
            for (int i = 0; i < 3; i++) w.history.Add(new Ledger { day = i + 1, income = 50, expense = 10 });
            w.history.Add(new Ledger { day = 4, income = 5, expense = 10 });
            Eq(3, LastFrontier.Core.Campaign.Have(w, Defs.Chapter(1).goals[0]), "three profitable days (a loss does not count)");
            Check(Upgrades.Buy(w, "rod", "a"), "an upgrade");
            for (int i = 0; i < 9; i++) Restaurant.Paid(w, "Salad_Tomato", 0, "a", "regular", 0.9);
            Sim.Tick(w, 5, 1);
            Eq(1, w.chapter, "nine dishes: still chapter 1");
            int coins = w.coins;
            Restaurant.Paid(w, "Salad_Tomato", 0, "a", "regular", 0.9);
            coins = w.coins;
            Sim.Tick(w, 5, 1);
            Eq(2, w.chapter, "chapter 2");
            Eq(coins + 100, w.coins, "chapter 1 pays 100");
            Check(w.feed.Exists(f => f.kind == "chapter" && f.n == 2), "the chapter is announced");
            Check(Menu.Unlocked(w, "cucumber_salad") && Menu.Unlocked(w, "onion_soup") && !Menu.Unlocked(w, "carrot_cake"), "chapter 2 recipes");
            // "made." sums every building's output.
            w.stats["made.mill"] = 4;
            w.stats["made.dairy"] = 3;
            Eq(7, LastFrontier.Core.Campaign.Have(w, Defs.Chapter(2).goals[1]), "made. sums the works");

            // Chapter 4 to 5: the festival invitation two days on.
            w = Dry();
            w.chapter = 4;
            w.reputation = 600;
            w.stats["catering"] = 1;
            w.upgrades["wagon"] = 2; w.upgrades["tables"] = 2; w.upgrades["rod"] = 1; w.upgrades["oven"] = 1;
            Sim.Tick(w, 5, 1);
            Eq(5, w.chapter, "chapter 5");
            Eq(Sim.Day(w) + Defs.FestivalNotice, w.festivalDay, "invited to the festival");
            Check(Travel.Locked(w, "festival"), "the grounds are shut before the day");

            // Events: none before chapter 2; announced a day ahead; a gap between them.
            w = Dry();
            for (int i = 0; i < 6; i++) Sim.Tick(w, 1440, 1);
            Check(w.events.Count == 0 && w.eventDay == 0, "no events in chapter 1");
            w.chapter = 2;
            int seen = 0, last = -10;
            for (int i = 0; i < 40; i++)
            {
                Sim.Tick(w, 1440, 1);
                Event next = w.events.Find(e => e.day == Sim.Day(w) + 1);
                if (next != null)
                {
                    seen++;
                    Check(next.day - last >= Defs.EventGap, "events keep their gap");
                    last = next.day;
                }
            }
            Check(seen >= 4, "events come every few days (" + seen + ")");

            // Drought: no rain, plots dry twice as fast.
            w = Dry();
            w.plots.Add(new Plot { id = "homestead.01", water = 1 });
            Events.Schedule(w, "drought", "", Sim.Day(w));
            Sim.Tick(w, 180, 1);
            Check(Math.Abs(w.plots[0].water - (1 - 2 * 180.0 / Defs.WaterDecayMinutes)) < 1e-6, "dry spell: twice as fast");
            w.forecast = "rain";
            w.weatherUntil = w.minutes + 1;
            Sim.Tick(w, 10, 1);
            Eq("cloud", w.weather, "dry spell: the rain stays away");

            // Shortage: the shop has none, the market pays more.
            w = Dry();
            int sell = Market.SellPrice(w, "tomato", null);
            Events.Schedule(w, "shortage", "tomato", Sim.Day(w));
            Eq(0, Market.BuyPrice(w, "tomato"), "sold out");
            Check(Market.BuyPrice(w, "lettuce") > 0, "other goods still sold");
            Eq((int)Math.Round(sell * Defs.ShortageSellFactor, MidpointRounding.AwayFromZero), Market.SellPrice(w, "tomato", null), "a shortage pays 1.5x");

            // Breakdown: the mill stands still until two wood repair it.
            w = Sim.New("t", 1);
            Works.Load(w, "mill", "wheat", "a");
            Events.Schedule(w, "breakdown", "", Sim.Day(w));
            Sim.Tick(w, 180, 1);
            Check(!Works.Ready(w, "mill"), "broken: no flour");
            Check(!Events.Repair(w, "mill", "a"), "no wood, no repair");
            Stocks.Deposit(w, "yard", "wood", new Lot { qty = 3 });
            Check(!Events.Repair(w, "dairy", "a"), "only the broken machine");
            Check(Events.Repair(w, "mill", "a") && Stocks.Count(w, "yard", "wood") == 1, "repaired with 2 wood");
            Sim.Tick(w, 180, 1);
            Check(Works.Ready(w, "mill"), "the mill runs again");

            // An announced critic comes with the day's first order, whatever the reputation.
            w = Dry();
            w.reputation = 0;
            Events.Schedule(w, "critic", "", Sim.Day(w));
            Eq("critic", Customers.Pick(w), "the critic comes");
            Check(Customers.Pick(w) != "critic", "once a day");

            // Catering: plates through the pass, paid at the last one; a missed one costs reputation.
            w = Dry();
            w.chapter = 4;
            Caterings.Offer(w);
            Check(w.catering != null && w.catering.parts.Count >= 2 && !w.catering.accepted, "an offer");
            Check(Caterings.Left(w, w.catering.parts[0].dish, 0) == 0, "nothing wanted before it is accepted");
            Check(Caterings.Accept(w, "a") && !Caterings.Accept(w, "a"), "accepted once");
            int reward = w.catering.reward, before = w.coins, rep0 = w.reputation;
            var parts = new List<Part>(w.catering.parts);
            Eq(parts[0].qty - 1, Caterings.Left(w, parts[0].dish, 1), "an open ticket counts");
            foreach (Part p in parts)
                for (int i = 0; i < p.qty; i++)
                    Restaurant.Paid(w, Defs.Dish(p.dish).recipe, 25, "a", "caterer", 0.9);   // the game's tip too: plates pay nothing
            Check(w.catering == null, "filled");
            Eq(before + reward, w.coins, "plates paid at the pass, the rest with the last one: the reward in all");
            Eq(rep0 + Defs.CateringRep, w.reputation, "a filled catering lifts the name");
            Eq(1, w.stats["catering"], "counted");
            Caterings.Offer(w);
            Caterings.Accept(w, "a");
            for (int i = 0; i < Defs.CateringDays + 1; i++) Sim.Tick(w, 1440, 1);
            Check(w.feed.Exists(f => f.kind == "catering" && f.b == "failed"), "a missed catering fails");

            // Festival: guests count only while it is open; the verdict at closing time; a win moves the campaign on.
            w = Dry();
            w.chapter = 5;
            Festival.Invite(w, Sim.Day(w));
            Check(!Travel.Locked(w, "festival"), "the grounds open on the day");
            w.minutes = (Sim.Day(w) - 1) * 1440 + 7 * 60;
            Restaurant.Paid(w, "Salad_Tomato", 0, "a", "guest", 0.9);
            Eq(0, w.festivalServed, "before 08:00 nothing counts");
            w.minutes = (Sim.Day(w) - 1) * 1440 + 10 * 60;
            w.festivalTarget = 3;
            for (int i = 0; i < 3; i++) Restaurant.Paid(w, "Salad_Tomato", 0, "a", "guest", 0.9);
            Eq(3, w.festivalServed, "three festival plates");
            coins = w.coins;
            int day = Sim.Day(w);
            Sim.Tick(w, 10 * 60 + 5, 1);
            Check(w.feed.Exists(f => f.kind == "festival" && f.b == "won" && f.n == 3), "won at closing time");
            Eq(coins + Defs.FestivalPrize, w.coins, "the prize");
            Eq(6, w.chapter, "the festival completes chapter 5");
            Eq(day + Defs.FestivalEveryDays, w.festivalDay, "the next festival in a week");
            Eq(3 + Defs.FestivalTargetStep, w.festivalTarget, "a harder one");
            Festival.Invite(w, Sim.Day(w));
            w.minutes = (Sim.Day(w) - 1) * 1440 + 21 * 60;
            Sim.Tick(w, 5, 1);
            Check(w.feed.Exists(f => f.kind == "festival" && f.b == "lost"), "a festival nobody worked is lost");
            Eq(Sim.Day(w) + Defs.FestivalRetryDays, w.festivalDay, "invited again in three days");

            // The new crop and dishes.
            Check(Defs.Crop("cucumber") != null && Array.IndexOf(Defs.ShopGoods, "cucumber") >= 0, "cucumber grows and is sold");
            Eq("carrot_cake", Defs.DishByRecipe("Cake_Carrot").id, "carrot cake recipe");
            Eq(15, Defs.Dishes.Count, "fifteen dishes (the endgame goal asks for ten of them)");
            w = Dry();
            w.chapter = 7;
            Check(LastFrontier.Core.Campaign.Complete(w) && Defs.Chapter(w.chapter) == null, "the campaign can be completed");
        }

        private static void M8WorksTests()
        {
            var w = Dry();
            Lot lot;
            // Jam: two berries a jar; the drying rack waits out the rain.
            Check(Works.Load(w, "jam", "berries", "a") && Works.Load(w, "jam", "berries", "a") && !Works.Accepts(w, "jam", "tomato"), "the jam pot takes berries");
            Sim.Tick(w, 180, Rate);
            Check(Works.Ready(w, "jam") && Works.Take(w, "jam", "a", out lot), "a jar of jam");
            Works.Load(w, "dryer", "mushroom", "a");
            Works.Load(w, "dryer", "mushroom", "a");
            Sim.Tick(w, 120, Rate);
            w.weather = "rain";
            Sim.Tick(w, 600, Rate);
            Check(!Works.Ready(w, "dryer") && Works.Get(w, "dryer").progress > 0.4, "rain pauses the rack, keeping its progress");
            w.weather = "sun";
            Sim.Tick(w, 125, Rate);
            Check(Works.Ready(w, "dryer"), "dried mushrooms once the sky is dry");
            // Pickles: two cucumbers and a salt.
            Works.Load(w, "pickle", "cucumber", "a");
            Works.Load(w, "pickle", "cucumber", "a");
            Sim.Tick(w, 400, Rate);
            Check(!Works.Ready(w, "pickle"), "no salt, no pickles");
            Check(Works.Accepts(w, "pickle", "salt") && Works.Load(w, "pickle", "salt", "a") && Works.Get(w, "pickle").second == 1, "salt goes in the second slot");
            Sim.Tick(w, 360, Rate);
            Check(Works.Ready(w, "pickle") && Works.Get(w, "pickle").second == 0, "pickles use the salt");
            for (int i = 0; i < 3; i++) Works.Load(w, "pickle", "salt", "a");
            Check(!Works.Accepts(w, "pickle", "salt"), "salt cap 3");

            // The pig: nothing until the pen is bought; feed or scraps make meat, manure goes on the compost.
            Check(!Works.Accepts(w, "sty", "feed"), "no pig before the pen");
            w.coins = 1000;
            Check(Upgrades.Buy(w, "pigpen", "a") && Works.Accepts(w, "sty", "potato"), "the pen opens the sty");
            Check(Menu.Unlocked(w, "burger") && Menu.Unlocked(w, "steamed_meat") && Menu.Unlocked(w, "cheeseburger"), "the pig unlocks meat dishes");
            Works.Load(w, "sty", "feed", "a");
            Works.Load(w, "sty", "tomato", "a");
            int compost = Works.Get(w, "compost").output;
            Sim.Tick(w, 480, Rate);
            Check(Works.Ready(w, "sty") && Works.Get(w, "compost").output == compost + 1, "meat and manure");

            // Animal care: thirst, mess and health; tending fixes both and the muck becomes compost.
            w = Dry();
            Work hens = Works.Get(w, "coop");
            for (int i = 0; i < 8; i++) Works.Load(w, "coop", "feed", "a");
            Sim.Tick(w, 180 * 3, Rate);
            Eq(3, hens.mess, "a mess per egg");
            Check(Animals.Dirty(hens) && !Animals.Thirsty(hens), "dirty, not thirsty yet");
            Sim.Tick(w, 900, Rate);
            Check(Animals.Thirsty(hens) && hens.health < 1, "thirsty and dirty hens lose health");
            int bin = Works.Get(w, "compost").output;
            Check(Animals.Tend(w, "coop", "Ann") && hens.water == 1 && hens.mess == 0, "tended");
            Check(Works.Get(w, "compost").output > bin, "the muck goes on the compost");
            Check(!Animals.Tend(w, "coop", "Ann"), "nothing to do right after");
            Check(!Animals.Tend(w, "sty", "Ann") && !Animals.Tend(w, "mill", "Ann"), "no pig yet; a mill is no animal");
            double h = hens.health;
            Sim.Tick(w, 120, Rate);
            Check(hens.health > h, "cared-for hens get better");
            hens.health = 0;
            Near(0.5, Animals.Speed(hens), 1e-9, "a poorly animal works at half speed, never less");
            w.weather = "rain";
            hens.water = 0;
            Sim.Tick(w, 5, Rate);
            Eq(1.0, hens.water, "rain fills the trough");

            // Production upgrades: faster and bigger.
            w = Dry();
            w.coins = 1000;
            WorkDef mill = Defs.Work("mill");
            Check(Upgrades.Buy(w, "mill2", "a"), "buy the mill upgrade");
            Near(mill.minutes * Defs.WorkUpgradeMinutes, Works.Minutes(w, mill), 1e-9, "faster");
            Eq(mill.inCap + Defs.WorkUpgradeIn, Works.InCap(w, mill), "more input");
            Eq(Works.OutCap(w, Defs.Work("bakery")), Defs.Work("bakery").outCap + Defs.WorkUpgradeOut, "the bakery tables too");
            Works.Load(w, "mill", "wheat", "a");
            Sim.Tick(w, mill.minutes * Defs.WorkUpgradeMinutes + 1, Rate);
            Check(Works.Ready(w, "mill"), "flour sooner");
        }

        private static void M8CampaignTests()
        {
            // Two events at once from chapter 4, one of each kind; a dry spell lasts two days.
            var w = Dry();
            w.chapter = 4;
            int day = Sim.Day(w);
            Events.Schedule(w, "drought", "", day, Defs.EventDays("drought", 0));
            Events.Schedule(w, "shortage", "egg", day + 1);
            Check(Events.Active(w, "drought") && !Events.Active(w, "shortage") && Events.Coming(w, "shortage") != null, "today one, tomorrow two");
            Sim.Tick(w, 1440, Rate);
            Check(Events.Active(w, "drought") && Events.Short(w, "egg"), "both run on day two");
            Sim.Tick(w, 1440, Rate);
            Check(!Events.Active(w, "drought") && !Events.Active(w, "shortage"), "both over");
            int overlap = 0;
            w = Dry();
            w.chapter = 4;
            for (int i = 0; i < 60; i++)
            {
                Sim.Tick(w, 1440, Rate);
                int running = 0;
                foreach (Event e in w.events) if (e.day <= Sim.Day(w)) running++;
                if (running >= 2) overlap++;
                Check(w.events.Count <= Defs.MaxEvents, "never more than two");
            }
            Check(overlap > 0, "late events can overlap (" + overlap + ")");

            // A breakdown hits a machine the team uses.
            w = Dry();
            w.chapter = 2;
            w.stats["made.dairy"] = 3;
            for (int i = 0; i < 80 && Events.Coming(w, "breakdown") == null; i++) Sim.Tick(w, 1440, Rate);
            Event b = Events.Coming(w, "breakdown");
            Check(b != null && b.good == "dairy", "the dairy breaks, not an unused mill (" + (b != null ? b.good : "none") + ")");

            // The announced critic orders the signature dish and rewards it.
            w = Dry();
            w.reputation = 300;
            Events.Schedule(w, "critic", "pancake", Sim.Day(w));
            Eq("critic", Customers.Pick(w), "the critic comes");
            Eq("pancake", Customers.Choose(w, "critic", new List<string> { "tomato_salad", "pancake" }), "orders the signature dish");
            int rep = w.reputation;
            Restaurant.Paid(w, Defs.Dish("pancake").recipe, 0, "a", "critic", 0.2);
            Eq(rep + Defs.Customer("critic").repGain + Defs.CriticSignatureRep, w.reputation, "the signature dish pleases");
            Events.Schedule(w, "critic", "nonsense", Sim.Day(w));
            Eq("", Events.CriticDish(w), "an unknown dish is no signature");

            // Catering: each plate pays its price at the pass.
            w = Dry();
            w.chapter = 4;
            Caterings.Offer(w);
            Caterings.Accept(w, "a");
            Part first = w.catering.parts[0];
            int coins = w.coins;
            Restaurant.Paid(w, Defs.Dish(first.dish).recipe, 25, "a", "caterer", 0.9);
            Eq(coins + Defs.Dish(first.dish).price, w.coins, "a plate pays its price, no tip");
            Eq(Defs.Dish(first.dish).price, w.catering.paid, "counted toward the reward");

            // Festival crates: the wagon first, then the stock sent from home.
            w = Dry();
            Eq("pantry", Stocks.FestivalLoc(w, "tomato"), "no tomatoes in the wagon: from the pantry");
            Stocks.Deposit(w, "cargo", "tomato", new Lot { qty = 1 });
            Eq("cargo", Stocks.FestivalLoc(w, "tomato"), "the wagon first");
            Eq("cold", Stocks.FestivalLoc(w, "egg"), "eggs from the cold room");
        }

        private static void M8WorldTests()
        {
            var w = Dry();
            // The coast opens with chapter 3.
            Check(Travel.Locked(w, "coast"), "no coast road in chapter 1");
            w.chapter = 3;
            Check(!Travel.Locked(w, "coast") && Travel.CanGo(w, "homestead", "coast"), "chapter 3 opens it");
            // The tide: high 02:00-05:00 and 14:00-17:00.
            w.minutes = 1440 + 3 * 60;
            Check(Hazards.HighTide(w), "03:00 high");
            Near(1440 + 5 * 60, Hazards.TideAt(w), 1e-9, "turns at 05:00");
            w.minutes = 1440 + 6 * 60;
            Check(!Hazards.HighTide(w), "06:00 low");
            Near(1440 + 14 * 60, Hazards.TideAt(w), 1e-9, "comes in at 14:00");
            w.minutes = 1440 + 15 * 60;
            Check(Hazards.HighTide(w), "15:00 high");
            Node pool = Nodes.Get(w, "coast.prawn.r01", "forage", "prawn", true);
            Check(!Nodes.Available(w, pool.id), "the tide pools are under water");
            w.minutes = 1440 + 18 * 60;
            Check(Nodes.Available(w, pool.id), "low tide: prawns");
            // Salt pans refill only under a dry sky.
            Node pan = Nodes.Get(w, "coast.salt.01", "forage", "salt", false);
            Lot lot;
            Nodes.Take(w, pan.id, "a", out lot);
            Nodes.Take(w, pan.id, "a", out lot);
            w.weather = "rain";
            Sim.Tick(w, 300, Rate);
            Eq(0, pan.left, "rain: the pans stay wet");
            w.weather = "sun";
            Sim.Tick(w, 5, Rate);
            Eq(2, pan.left, "sun: salt again");
            // Bees: after a take the hive swarms for a while.
            Node hive = Nodes.Get(w, "meadow.honey.01", "forage", "honey", false);
            Check(Nodes.Take(w, hive.id, "a", out lot) && Hazards.Swarming(w, hive) && !Nodes.Available(w, hive.id), "the swarm is out");
            Sim.Tick(w, Defs.BeeAngryMinutes + 1, Rate);
            Check(!Hazards.Swarming(w, hive) && Nodes.Available(w, hive.id), "the bees settle");
            // Discoveries teach the team.
            Eq(2, Defs.ForageRefill(w, "mushroom"), "plain mushroom patch");
            Discoveries.Add(w, "golden_morel", "a");
            Eq(3, Defs.ForageRefill(w, "mushroom"), "the golden morel shows thicker patches");
            Discoveries.Add(w, "golden_comb", "a");
            Near(180, Defs.ForageRegrowMinutes(w, "honey"), 1e-9, "calmer hives refill sooner");
            Check(!Menu.Unlocked(w, "cucumber_sushi"), "sushi needs the wreck");
            Discoveries.Add(w, Defs.WreckDiscovery, "a");
            Check(Menu.Unlocked(w, "cucumber_sushi"), "the sailor's recipe");
            Check(Market.BuyPrice(w, "rice") > 0, "rice in the shop");

            // A v6 save: its one event and its compost count move to the new places.
            w = Dry();
            w.evt = new Event { kind = "breakdown", day = Sim.Day(w) };
            w.compost = 4;
            var back = Json.Read<World>(Json.Write(w));
            Sim.Tick(back, 5, Rate);
            Check(back.evt == null && back.events.Count == 1 && Events.Broken(back, "mill"), "the old breakdown is the mill's");
            Check(back.compost == 0 && Works.Get(back, "compost").output == 4, "the compost is on the bin");
        }

        private static World Dry()
        {
            var w = Sim.New("t", 1);
            w.weather = "sun";
            w.forecast = "sun";
            w.weatherUntil = 1e9;
            Stocks.Deposit(w, "yard", "wood", new Lot { qty = 200 });   // upgrades take wood (M5); their own tests start empty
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
            Eq("sun", w.weather, "missing string default");
            Check(w.stock != null && w.stock.Count == 0, "null list keeps the empty default");
            Check(w.unlocks != null && w.stats != null && w.history != null && w.today != null, "collections present");
            Eq(1.0, w.plots[0].water, "nested missing water = 1");
            Eq(1.0, w.plots[0].fertility, "nested missing fertility = 1");
            Eq("", w.plots[0].lastFamily, "nested missing string");
            Eq(0, w.rng, "old save has no rng state");
            Sim.Tick(w, 600, Rate);
            Check(!Farm.Ripe(w, "homestead.p01"), "an old save's plot dries like any other (lettuce not ripe yet)");
            Farm.Water(w, "homestead.p01", "a");
            Sim.Tick(w, 60, Rate);
            Check(Farm.Ripe(w, "homestead.p01"), "old save keeps simulating (watered lettuce ripe)");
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

        private static void ReviewFixes()
        {
            // A day in the cold room is still Fresh when it leaves, and still Fresh packed on the wagon (cargo ages faster).
            var w = Dry();
            w.stock.Clear();
            Stocks.Deposit(w, "cold", "fish", new Lot { qty = 1, born = w.minutes });
            Sim.Tick(w, 1450, Rate);
            Lot moved;
            Check(Stocks.Withdraw(w, "cold", "fish", out moved), "withdraw cold fish");
            Eq("Fresh", Stocks.Stage(w, "fish", moved, "world"), "cold fish fresh out of the cold room");
            Stocks.Deposit(w, "cargo", "fish", moved);
            var cargo = w.stock.Find(x => x.loc == "cargo" && x.good == "fish");
            Check(cargo != null && cargo.lots.Count == 1, "fish on the wagon");
            Eq("Fresh", Stocks.Stage(w, "fish", cargo.lots[0], "cargo"), "and fresh there");
            Sim.Tick(w, 5, Rate);
            Eq(1, Stocks.Count(w, "cargo", "fish"), "not spoiled on the next step");

            // Before the coast opens, no contract asks for pickles.
            w = Dry();
            for (int i = 0; i < 300; i++)
            {
                w.contract = null;
                Contracts.Offer(w);
                if (w.contract.good == "pickles") { Bad("pickles contract in chapter " + w.chapter); break; }
            }
            w.chapter = Defs.CoastChapter;
            bool seen = false;
            for (int i = 0; i < 300 && !seen; i++) { w.contract = null; Contracts.Offer(w); seen = w.contract.good == "pickles"; }
            Check(seen, "pickles contracts once the coast is open");

            // A dry spell: forecast rain shows as cloud, and the bridge shows no flood time.
            w = Dry();
            w.forecast = "rain";
            w.weatherUntil = w.minutes + 60;
            Check(Hazards.FloodAt(w) > 0, "rain forecast: a flood time");
            Events.Schedule(w, "drought", "", Sim.Day(w));
            Eq("cloud", Sim.Forecast(w), "drought: rain shows as cloud");
            Eq(-1.0, Hazards.FloodAt(w), "drought: no flood time");
        }

        private static void FarmTests()
        {
            var w = Dry();
            w.upgrades["sprinkler"] = 1;   // growth timing only here; watering is tested in BusinessTests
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
            Eq(1.0, Farm.Get(w, p).water, "the sprinkler keeps it full");
            Check(!Farm.Ripe(w, p), "not ripe");
            Lot l;
            Check(!Farm.TakeYield(w, p, "a", out l), "cannot take unripe");
            Sim.Tick(w, 360, Rate);
            Check(Farm.Ripe(w, p), "ripe at exactly 720 min");
            Eq(4, Farm.Stage(w, p), "stage 4");
            Eq(3, Farm.Get(w, p).yieldLeft, "tomato yield 3");
            Eq(2, Farm.Get(w, p).quality, "fertility 1 -> quality 2");
            Eq(1.0, Farm.Get(w, p).water, "still full under the sprinkler");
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
            Eq(3, Nodes.Get(w, "greenvale.wood.01", "forage", "wood", false).left, "wood refill 3");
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
            // The names the game reported in Homestead (probe 2026-12-09); every hub recipe must be priced.
            foreach (string name in new[] { "Salad_Tomato", "Soup_Mushroom", "Pancake_Plain", "SteamedSpecial_Carrot", "SteamedSpecial_Fish" })
                Check(Defs.DishByRecipe(name) != null, "dish for " + name);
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
            Eq(9, Market.BuyPrice(w, "tomato"), "buy 6 x 1.5");
            Eq(8, Market.BuyPrice(w, "lettuce"), "buy 5 x 1.5 = 7.5 -> 8");
            Eq(0, Market.BuyPrice(w, "nope"), "unknown good not for sale");
            Eq(0, Market.BuyPrice(w, "mushroom"), "forest finds are not sold at the shop");
            Lot bought;
            w.coins = 10;
            int spent = w.today.expense;
            Check(Market.Buy(w, "tomato", "Ann", out bought) && bought != null && bought.born == w.minutes, "buy");
            Check(w.coins == 1 && w.today.expense == spent + 9 && Feeds(w, "bought") == 1, "buy pays");
            Check(!Market.Buy(w, "tomato", "Ann", out bought) && bought == null && w.coins == 1, "too poor");
            Check(!Market.Buy(w, "nope", "Ann", out bought) && w.coins == 1, "unknown not bought");

            Restaurant.SetOpen(w, true, "a");
            Check(w.restaurantOpen && Feeds(w, "open") == 1, "open");
            Restaurant.SetOpen(w, true, "a");
            Eq(1, Feeds(w, "open"), "no feed when unchanged");
            Restaurant.SetOpen(w, false, "a");
            Check(!w.restaurantOpen && Feeds(w, "closed") == 1, "closed");

            Check(Travel.CanGo(w, "homestead", "greenvale"), "can go greenvale");
            Check(!Travel.CanGo(w, "greenvale", "greenvale"), "not to where the chef is");
            Check(!Travel.CanGo(w, "homestead", "atlantis"), "unknown place");
            Check(w.chapter < Defs.CoastChapter && !Travel.CanGo(w, "homestead", "coast"), "coast locked before its chapter");
            Travel.Arrive(w, "Ann", "greenvale");
            Check(Feeds(w, "arrived") == 1 && w.feed[w.feed.Count - 1].who == "Ann", "arrive names the chef");

            // One order list for two kitchens: the restaurant closes for the festival's opening hours.
            var fz = Dry();
            fz.festivalDay = Sim.Day(fz);
            Sim.Tick(fz, 60 * 3 - 1, Rate);   // 08:59
            Restaurant.SetOpen(fz, true, "a");
            Check(Festival.Open(fz) && !fz.restaurantOpen, "cannot open during the festival");
            fz = Dry();
            fz.festivalDay = Sim.Day(fz);
            Sim.Tick(fz, 60 * 2 - 1, Rate);   // 07:59
            Restaurant.SetOpen(fz, true, "a");
            Check(fz.restaurantOpen, "open before the festival");
            Sim.Tick(fz, 2, Rate);
            Check(Festival.Open(fz) && !fz.restaurantOpen, "the festival closes the restaurant");
            Eq(8, Defs.FestivalDishes.Length, "eight festival dishes");
            foreach (string d in Defs.FestivalDishes) Check(Defs.Dish(d) != null, "festival dish " + d);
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
