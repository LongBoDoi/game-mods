using System;
using System.Collections.Generic;

namespace LastFrontier.Core
{
    public sealed class GoodDef
    {
        public string id;
        public string cat;          // crop | forage | animal | fish | processed | material
        public double shelfMinutes; // fresh to spoiled at location factor 1
        public int price;           // market base, coins
        public string family;       // crop family or ""
    }

    public sealed class CropDef
    {
        public string good;
        public double growMinutes;
        public int yield;
        public string family;
    }

    public sealed class DishDef
    {
        public string id;
        public string recipe;       // the order node's runtime name (its asset file name, not the index's *_SO name)
        public int price;
        public string[] goods;
        public string unlock = "";  // upgrade or discovery id that puts the dish on the menu boards, "" = from the start
    }

    /// <summary>A kind of restaurant customer: how long they wait, what they pay, the reputation they give or take.</summary>
    public sealed class CustomerDef
    {
        public string id;
        public double patience;    // order lifetime factor
        public double pay;         // dish price factor (the traveler's only when served quickly)
        public int repGain;
        public int repLoss;
    }

    /// <summary>A merchant contract the board may offer: a good, how many, and the list price factor paid.</summary>
    public sealed class ContractDef
    {
        public string good;
        public int min, max;
    }

    /// <summary>One chapter goal: kind stat (a stats key; "x." sums every "x.*"), profit (days in the black), upgrades (tiers bought),
    /// rep, found (a discovery), finds (discoveries), dishes (dishes ever served). icon = the label icon key.</summary>
    public sealed class GoalDef
    {
        public string kind;
        public string key = "";
        public int need;
        public string icon;
    }

    public sealed class ChapterDef
    {
        public int n;
        public int coins;           // paid when its goals are met
        public GoalDef[] goals;
    }

    public sealed class UpgradeDef
    {
        public string id;
        public int[] prices;   // per tier
        public int[] values;   // what each tier sets (wagon: its capacity; others: 1)
        public int[] wood;     // wood from the woodpile per tier, null = none
    }

    /// <summary>
    /// A building or pen: chefs put an accepted good on its counter (one input unit each), it works through
    /// perOut units into one output, and the output waits on the counter. A full output stops it (the bottleneck).
    /// </summary>
    public sealed class WorkDef
    {
        public string id;
        public string[] accepts;   // null = any good (the compost bin)
        public int inCap;
        public int perOut;
        public string output;      // "" = compost units, not an item
        public int outCap;
        public double minutes;     // per output unit
        public string byproduct;   // "compost" (onto the bin) or "feed" (into the feed store), one unit per output, or ""
        public string second = ""; // a second ingredient each output takes (the pickle crock's salt), "" = none
        public int secondCap;
        public bool animal;        // drinks, makes a mess, has health (Animals)
        public string upgrade = "";// the production upgrade that speeds it up, "" = none
        public string needs = "";  // an upgrade that must be bought before it works (the pig pen), "" = none
        public bool dryOnly;       // stands still in rain and storms (the drying rack)
    }

    public static class Defs
    {
        public const double DayMinutes = 1440;
        public const double HalfDayMinutes = 720;
        public const double StepMinutes = 5;               // Sim.Tick never advances more than this at once
        public const double MaxTickMinutes = 14 * 1440;    // one Tick call never simulates more than this (fast-forward guard)
        public const double DefaultRealSecondsPerMinute = 16.0 * 60 / 1440;
        public const int FeedCap = 24;
        public const int HistoryCap = 14;

        public const double ChanceSun = 0.50, ChanceCloud = 0.25, ChanceRain = 0.20; // storm = the rest (0.05)
        public const double WaterDecayMinutes = 720;       // a full plot dries out in this long

        public const double SameFamilyFertilityLoss = 0.25;
        public const double OtherFamilyFertilityLoss = 0.1;
        public const double LowFertility = 0.4;            // yield -1 below this
        public const double GoodFertility = 0.8;           // quality 2 at or above this

        public const double RareForageChance = 0.08;
        public const double RareFishChance = 0.06;
        public const double RodBiteFactor = 1.75;          // the rod: a bite lasts this much longer
        public const double RodRareFactor = 2;             // and a rare fish bites this much more often
        public const double ColdBoxFactor = 0.35;          // the cold box: wagon cargo spoils at this share of its speed
        public const int DiscoveryReputation = 25;         // word of a find spreads once
        public const string TrailDiscovery = "old_trail";  // the landmark in Greenvale that opens Sunridge Meadow
        public const double BiteRealSeconds = 8;
        public const double BiteGapMinRealSeconds = 20;
        public const double BiteGapMaxRealSeconds = 60;

        public const int UnknownDishPrice = 15;
        public const int ExpiredReputationLoss = 5;
        public const int ServedReputationGain = 2;
        public const int ReputationMax = 1000;
        public const double RareSellFactor = 4;
        public const double BuyFactor = 1.5;               // the shop: possible in a pinch, dearer than growing it
        public const int PriceSwingPct = 20;               // each dawn every price is redrawn in 80..120 % of list
        public const double DryBelow = 0.4;                // plot water under this: dry soil, slow growth
        public const double DryGrowthFactor = 0.25;
        public const int UpkeepBase = 6;                   // charged at midnight, never below 0 coins
        public const int UpkeepPerTier = 4;
        public const double ColdRoomUpgradeFactor = 0.5;   // spoil speed in the upgraded cold room

        // The shop sells what the farm, the animals and the kitchen make; forest and river finds stay trip rewards.
        public static readonly string[] ShopGoods = { "tomato", "lettuce", "carrot", "potato", "onion", "wheat", "egg", "milk", "flour", "cheese", "cucumber", "rice" };
        public static readonly string[] Bed2Plots = { "homestead.05", "homestead.06", "homestead.07", "homestead.08" };
        public static readonly List<UpgradeDef> Upgrades = new List<UpgradeDef>
        {
            // Wood comes only from the forest and the meadow (M5): building needs expeditions.
            new UpgradeDef { id = "wagon", prices = new[] { 150, 320 }, values = new[] { 20, 30 }, wood = new[] { 4, 8 } },
            new UpgradeDef { id = "bed2", prices = new[] { 200 }, values = new[] { 1 }, wood = new[] { 6 } },
            new UpgradeDef { id = "sprinkler", prices = new[] { 260 }, values = new[] { 1 }, wood = new[] { 2 } },
            new UpgradeDef { id = "coldroom", prices = new[] { 180 }, values = new[] { 1 }, wood = new[] { 4 } },
            // Travel gear: the cold box slows spoiling in the wagon; the rod holds a bite longer and hooks more rare fish.
            new UpgradeDef { id = "coldbox", prices = new[] { 160 }, values = new[] { 1 }, wood = new[] { 4 } },
            new UpgradeDef { id = "rod", prices = new[] { 120 }, values = new[] { 1 }, wood = new[] { 2 } },
            // The restaurant: more tables (orders at once 4, then 5), decor (customers wait longer), the pizza oven (pizza on the menu).
            new UpgradeDef { id = "tables", prices = new[] { 180, 360 }, values = new[] { 4, 5 }, wood = new[] { 4, 8 } },
            new UpgradeDef { id = "decor", prices = new[] { 220 }, values = new[] { 1 }, wood = new[] { 6 } },
            new UpgradeDef { id = "oven", prices = new[] { 240 }, values = new[] { 1 }, wood = new[] { 3 } },
            // M8: production upgrades (faster, bigger queues; each tier also raises upkeep) and the pig pen.
            new UpgradeDef { id = "mill2", prices = new[] { 200 }, values = new[] { 1 }, wood = new[] { 5 } },
            new UpgradeDef { id = "dairy2", prices = new[] { 220 }, values = new[] { 1 }, wood = new[] { 5 } },
            new UpgradeDef { id = "preserve2", prices = new[] { 200 }, values = new[] { 1 }, wood = new[] { 5 } },
            new UpgradeDef { id = "pigpen", prices = new[] { 240 }, values = new[] { 1 }, wood = new[] { 8 } },
        };
        public const double WorkUpgradeMinutes = 0.6;      // a production upgrade: each unit takes this share of the time
        public const int WorkUpgradeIn = 4, WorkUpgradeOut = 2;

        // M8: animal care (GDD 6.4): light, never punishing beyond slower work.
        public const double ThirstMinutes = 1440;          // a full trough lasts a day
        public const double ThirstyBelow = 0.25;
        public const int MessDirty = 3;                    // units made since the last mucking out
        public const double HealthUpMinutes = 720;         // from 0 to 1 while every need is met
        public const double HealthDownMinutes = 1440;      // from 1 to 0 with one need unmet (faster with more)
        public const double SickBelow = 0.5;

        public const int BaseOrders = 3;                   // orders open at once before the tables upgrade (the game caps at 5)
        public const double DecorPatience = 1.25;
        public const double QuickLeft = 0.5;               // served with at least this share of the wait left: quick service
        public const int QuickRepBonus = 1;
        public const double TravelerShare = 0.45;          // of non-critic customers; the rest are local regulars
        public const double FavouriteChance = 0.6;         // a regular orders the team's most served dish on the menu
        public const int CriticReputation = 250;           // critics come from 1.25 stars (HUD: reputation / 200)
        public const double CriticChance = 0.15;           // per order, at most one critic a day
        public const int CriticVarietyMenu = 4;            // a menu this broad impresses the critic
        public const int CriticVarietyBonus = 15;
        public const int ContractDays = 2;                 // an accepted contract is due at the end of the day after tomorrow
        public const double ContractPayFactor = 2.2;       // of the list price
        public const int ContractRepGain = 20;
        public const int ContractRepLoss = 25;

        // M6: the campaign (GDD 11.3), warned events (14), catering and the festival.
        public const int ChapterRep = 20;
        public const int EventChapter = 2;                 // events start with chapter 2
        public const int EventGap = 3;                     // days from one event to the next at least
        public const int EventLateChapter = 4, EventGapLate = 1;   // from chapter 4 events come close together and can overlap
        public const double EventChance = 0.6;             // per dawn once the gap has passed
        public const double DroughtDryFactor = 2;          // a dry spell: plots dry this much faster, and no rain falls
        public const double ShortageSellFactor = 1.5;      // a shortage: the shop has none, and the market pays more for it
        public const int RepairWood = 2;                   // a breakdown: the mill stops until repaired with this much wood
        public static readonly string[] EventKinds = { "drought", "shortage", "breakdown", "critic" };
        public const int MaxEvents = 2;                    // events running or warned at once (different kinds)
        public const int CriticSignatureRep = 15;          // the critic's announced dish served: extra reputation
        public static int EventDays(string kind, double roll)
        {
            if (kind == "drought") return 2;
            if (kind == "shortage") return roll < 0.5 ? 1 : 2;
            return 1;
        }
        public static readonly string[] ShortageGoods = { "tomato", "lettuce", "carrot", "egg", "flour", "cheese" };
        public const int CateringChapter = 4;
        public const double CateringChance = 0.5;          // per dawn with no catering running
        public const int CateringDays = 2;
        public const double CateringPayFactor = 2.0;       // of the plates' menu price
        public const int CateringRep = 40;                 // gained when filled; half of it lost when missed
        public const int CateringOpen = 2;                 // catering tickets open at once
        public const int FestivalChapter = 5;
        public const int FestivalNotice = 2;               // days from the invitation to the festival
        public const int FestivalOpenHour = 8, FestivalCloseHour = 20;
        public const int FestivalTarget = 10, FestivalTargetStep = 4;
        public const int FestivalPrize = 500, FestivalRep = 100;
        public const int FestivalRetryDays = 3, FestivalEveryDays = 7;
        public const double FestivalInterval = 0.55;       // customers come this much sooner at the festival

        public static readonly List<ChapterDef> Chapters = new List<ChapterDef>
        {
            // 1. A New Beginning: stabilise the inherited restaurant.
            new ChapterDef { n = 1, coins = 100, goals = new[] {
                new GoalDef { kind = "profit", need = 3, icon = "coin" }, new GoalDef { kind = "upgrades", need = 1, icon = "house" },
                new GoalDef { kind = "stat", key = "served", need = 10, icon = "tick" } } },
            // 2. Growing Roots: dependable production at home.
            new ChapterDef { n = 2, coins = 200, goals = new[] {
                new GoalDef { kind = "stat", key = "harvested", need = 15, icon = "wheat" }, new GoalDef { kind = "stat", key = "made.", need = 6, icon = "good:flour" },
                new GoalDef { kind = "stat", key = "served", need = 30, icon = "tick" } } },
            // 3. Beyond the Borders: a new region and a rare regional dish.
            new ChapterDef { n = 3, coins = 300, goals = new[] {
                new GoalDef { kind = "found", key = TrailDiscovery, need = 1, icon = "flower" }, new GoalDef { kind = "stat", key = "dish.honey_cake", need = 1, icon = "dish:honey_cake" },
                new GoalDef { kind = "stat", key = "contracts", need = 2, icon = "crate" } } },
            // 4. The Golden Age: a regional destination.
            new ChapterDef { n = 4, coins = 400, goals = new[] {
                new GoalDef { kind = "rep", need = 500, icon = "star" }, new GoalDef { kind = "stat", key = "catering", need = 1, icon = "cloche" },
                new GoalDef { kind = "upgrades", need = 6, icon = "house" } } },
            // 5. The Grand Culinary Festival.
            new ChapterDef { n = 5, coins = 0, goals = new[] { new GoalDef { kind = "stat", key = "festival", need = 1, icon = "trophy" } } },
            // Endgame (GDD 11.4): every rare find, every dish, a top rating.
            new ChapterDef { n = 6, coins = 1000, goals = new[] {
                new GoalDef { kind = "finds", need = 4, icon = "pine" }, new GoalDef { kind = "dishes", need = 10, icon = "cloche" },
                new GoalDef { kind = "rep", need = 900, icon = "star" } } },
        };

        /// <summary>The chapter's definition, null past the last (the campaign is complete).</summary>
        public static ChapterDef Chapter(int n)
        {
            for (int i = 0; i < Chapters.Count; i++)
                if (Chapters[i].n == n) return Chapters[i];
            return null;
        }

        public static readonly List<CustomerDef> Customers = new List<CustomerDef>
        {
            new CustomerDef { id = "regular", patience = 1.3, pay = 1.0, repGain = 2, repLoss = 4 },
            new CustomerDef { id = "traveler", patience = 0.75, pay = 1.3, repGain = 2, repLoss = 5 },
            new CustomerDef { id = "critic", patience = 1.0, pay = 2.0, repGain = 30, repLoss = 40 },
            // A catering plate pays its menu price at the pass; the rest of the order's reward comes with the last plate. It never walks out.
            new CustomerDef { id = "caterer", patience = 2.0, pay = 1.0, repGain = 0, repLoss = 0 },
            // Festival guests: a crowd that pays well.
            new CustomerDef { id = "guest", patience = 1.0, pay = 1.5, repGain = 1, repLoss = 2 },
        };

        public static readonly List<ContractDef> Contracts = new List<ContractDef>
        {
            new ContractDef { good = "flour", min = 3, max = 6 }, new ContractDef { good = "egg", min = 4, max = 8 },
            new ContractDef { good = "cheese", min = 2, max = 4 }, new ContractDef { good = "milk", min = 3, max = 6 },
            new ContractDef { good = "wheat", min = 4, max = 8 }, new ContractDef { good = "tomato", min = 5, max = 9 },
            new ContractDef { good = "carrot", min = 5, max = 9 }, new ContractDef { good = "potato", min = 5, max = 9 },
            new ContractDef { good = "mushroom", min = 4, max = 7 }, new ContractDef { good = "fish", min = 2, max = 4 },
            new ContractDef { good = "jam", min = 2, max = 4 }, new ContractDef { good = "pickles", min = 2, max = 4 },
        };

        public static CustomerDef Customer(string id)
        {
            for (int i = 0; i < Customers.Count; i++)
                if (Customers[i].id == id) return Customers[i];
            return null;
        }

        public static DishDef Dish(string id)
        {
            for (int i = 0; i < Dishes.Count; i++)
                if (Dishes[i].id == id) return Dishes[i];
            return null;
        }

        public const double CompostFertility = 0.5;        // one compost unit on one plot

        public static readonly List<WorkDef> Works = new List<WorkDef>
        {
            // Wheat to flour; the bran goes into the feed store (sacks for the animals).
            new WorkDef { id = "mill", accepts = new[] { "wheat" }, inCap = 6, perOut = 1, output = "flour", outCap = 4, minutes = 120, byproduct = "feed", upgrade = "mill2" },
            // Two milk to one cheese (keeps for weeks); the whey goes on the compost.
            new WorkDef { id = "dairy", accepts = new[] { "milk" }, inCap = 6, perOut = 2, output = "cheese", outCap = 3, minutes = 240, byproduct = "compost", upgrade = "dairy2" },
            // Three hens: an egg about every three hours while they have grain or feed.
            new WorkDef { id = "coop", accepts = new[] { "feed", "wheat" }, inCap = 8, perOut = 1, output = "egg", outCap = 6, minutes = 180, byproduct = "", animal = true },
            // The cow eats feed, grain or vegetables; her manure goes on the compost.
            new WorkDef { id = "barn", accepts = new[] { "feed", "wheat", "carrot", "lettuce", "potato" }, inCap = 6, perOut = 2, output = "milk", outCap = 3, minutes = 360, byproduct = "compost", animal = true },
            // Anything organic rots down in four hours into a sack of compost (put it on a tired plot).
            new WorkDef { id = "compost", accepts = null, inCap = 10, perOut = 1, output = "compost", outCap = 6, minutes = 240, byproduct = "" },
            // The bakery table kneads flour into pizza dough.
            new WorkDef { id = "bakery", accepts = new[] { "flour" }, inCap = 6, perOut = 1, output = "dough", outCap = 4, minutes = 30, byproduct = "", upgrade = "mill2" },
            // M8 preserving station (GDD 7.1): jam pot, pickle crock (needs salt from the coast), drying rack (only in dry weather).
            new WorkDef { id = "jam", accepts = new[] { "berries" }, inCap = 6, perOut = 2, output = "jam", outCap = 3, minutes = 180, byproduct = "", upgrade = "preserve2" },
            new WorkDef { id = "pickle", accepts = new[] { "cucumber" }, inCap = 6, perOut = 2, output = "pickles", outCap = 3, minutes = 360, byproduct = "", upgrade = "preserve2", second = "salt", secondCap = 3 },
            new WorkDef { id = "dryer", accepts = new[] { "mushroom" }, inCap = 6, perOut = 2, output = "dried_mushroom", outCap = 3, minutes = 240, byproduct = "", upgrade = "preserve2", dryOnly = true },
            // M8: the pig eats feed and kitchen scraps; meat for burgers and steamed meat buns; manure on the compost.
            new WorkDef { id = "sty", accepts = new[] { "feed", "potato", "carrot", "lettuce", "tomato", "cucumber", "berries" }, inCap = 6, perOut = 2, output = "meat", outCap = 2, minutes = 480, byproduct = "compost", animal = true, needs = "pigpen" },
            // The bun table bakes flour into burger buns.
            new WorkDef { id = "buns", accepts = new[] { "flour" }, inCap = 6, perOut = 1, output = "bun", outCap = 4, minutes = 40, byproduct = "", upgrade = "mill2" },
        };

        public static WorkDef Work(string id)
        {
            for (int i = 0; i < Works.Count; i++)
                if (Works[i].id == id) return Works[i];
            return null;
        }

        public static UpgradeDef Upgrade(string id)
        {
            for (int i = 0; i < Upgrades.Count; i++)
                if (Upgrades[i].id == id) return Upgrades[i];
            return null;
        }
        public const double SpoiledSellFactor = 0.2;

        public static readonly string[] Scenes = { "homestead", "greenvale", "meadow", "festival", "coast" };
        /// <summary>What the festival kitchen cooks (levels/build_frontier.py FESTIVAL_RECIPES).</summary>
        public static readonly string[] FestivalDishes =
            { "tomato_salad", "cucumber_salad", "mushroom_soup", "onion_soup", "pancake", "carrot_bun", "steamed_fish", "pizza" };
        public const int CoastChapter = 3;                 // the coast road opens with chapter 3 (Beyond the Borders)
        public const string WreckDiscovery = "shipwreck";  // the landmark on the coast (a sailor's recipe: cucumber sushi)
        public const double TideHighFrom = 120, TideHighMinutes = 180, TidePeriod = 720;   // high tide 02:00-05:00 and 14:00-17:00
        public const double BeeAngryMinutes = 45;          // a hive's swarm stays out this long after honey is taken
        public const float BeeSlow = 0.5f;                 // chefs in a swarm move at this share of their speed
        public const float BeeRadius = 2.2f;               // metres

        public static readonly Dictionary<string, GoodDef> Goods = new Dictionary<string, GoodDef>();
        public static readonly Dictionary<string, CropDef> Crops = new Dictionary<string, CropDef>();
        public static readonly List<DishDef> Dishes = new List<DishDef>();

        // loc, good, qty of a fresh campaign
        public static readonly object[][] Starter =
        {
            new object[] { "pantry", "tomato", 4 }, new object[] { "pantry", "lettuce", 4 },
            new object[] { "pantry", "mushroom", 3 }, new object[] { "pantry", "flour", 3 },
            new object[] { "cold", "egg", 4 }, new object[] { "cold", "fish", 2 },
            new object[] { "seed", "tomato", 2 }, new object[] { "seed", "lettuce", 2 },
            new object[] { "seed", "carrot", 2 }, new object[] { "seed", "wheat", 2 },
        };

        static Defs()
        {
            AddGood("tomato", "crop", 4320, 6, "nightshade");
            AddGood("lettuce", "crop", 2880, 5, "leaf");
            AddGood("carrot", "crop", 8640, 6, "root");
            AddGood("potato", "crop", 14400, 5, "nightshade");
            AddGood("onion", "crop", 14400, 5, "allium");
            AddGood("wheat", "crop", 43200, 4, "grain");
            AddGood("egg", "animal", 8640, 4, "");
            AddGood("milk", "animal", 2880, 6, "");
            AddGood("mushroom", "forage", 2880, 8, "");
            AddGood("berries", "forage", 2880, 7, "");
            AddGood("fish", "fish", 1440, 10, "");
            AddGood("flour", "processed", 43200, 8, "");
            AddGood("cheese", "processed", 28800, 18, "");
            AddGood("dough", "processed", 1440, 10, "");
            AddGood("wood", "material", 999999, 3, "");
            AddGood("honey", "forage", 999999, 14, "");
            AddGood("cucumber", "crop", 4320, 6, "gourd");
            // M8: the pig, the coast, the preserving station, and compost and feed as sacks.
            AddGood("meat", "animal", 1440, 12, "");
            AddGood("bun", "processed", 2880, 6, "");
            AddGood("prawn", "fish", 1440, 12, "");
            AddGood("seaweed", "forage", 4320, 5, "");
            AddGood("salt", "material", 999999, 4, "");
            AddGood("rice", "processed", 43200, 4, "");
            AddGood("jam", "processed", 86400, 22, "");
            AddGood("pickles", "processed", 86400, 18, "");
            AddGood("dried_mushroom", "processed", 86400, 20, "");
            AddGood("compost", "material", 999999, 1, "");
            AddGood("feed", "material", 999999, 1, "");

            AddCrop("lettuce", 480, 2, "leaf");
            AddCrop("tomato", 720, 3, "nightshade");
            AddCrop("carrot", 960, 3, "root");
            AddCrop("potato", 960, 4, "nightshade");
            AddCrop("onion", 1200, 3, "allium");
            AddCrop("wheat", 1200, 3, "grain");
            AddCrop("cucumber", 900, 3, "gourd");

            AddDish("tomato_salad", "Salad_Tomato", 18, "lettuce", "tomato");
            AddDish("mushroom_soup", "Soup_Mushroom", 26, "mushroom", "mushroom", "mushroom");
            AddDish("pancake", "Pancake_Plain", 30, "flour", "egg");
            AddDish("carrot_bun", "SteamedSpecial_Carrot", 30, "flour", "carrot");
            AddDish("steamed_fish", "SteamedSpecial_Fish", 22, "fish");
            AddDish("pizza", "MargheritaPizza", 48, "dough", "tomato", "cheese").unlock = "oven";
            AddDish("honey_cake", "Cake_Plain", 50, "flour", "egg", "honey").unlock = TrailDiscovery;
            // M6: chapters teach recipes (GDD 11.1 culinary knowledge).
            AddDish("cucumber_salad", "Salad_Cucumber", 34, "lettuce", "tomato", "cucumber").unlock = "chapter:2";
            AddDish("onion_soup", "Soup_Onion", 28, "onion", "onion", "onion").unlock = "chapter:2";
            AddDish("carrot_cake", "Cake_Carrot", 58, "flour", "egg", "honey", "carrot").unlock = "chapter:3";
            // M8: the coast and the pig.
            AddDish("steamed_prawns", "SteamedSpecial_Prawns", 34, "flour", "prawn").unlock = "chapter:3";   // the coast road opens with chapter 3
            AddDish("cucumber_sushi", "Sushi_Cucumber", 38, "seaweed", "rice", "cucumber").unlock = WreckDiscovery;
            AddDish("steamed_meat", "SteamedSpecial_Meat", 34, "flour", "meat").unlock = "pigpen";
            AddDish("burger", "BeefBurger", 36, "bun", "meat").unlock = "pigpen";
            AddDish("cheeseburger", "BeefBurgerCheese", 48, "bun", "meat", "cheese").unlock = "pigpen";
        }

        private static void AddGood(string id, string cat, double shelf, int price, string family)
        {
            Goods[id] = new GoodDef { id = id, cat = cat, shelfMinutes = shelf, price = price, family = family };
        }

        private static void AddCrop(string good, double grow, int yield, string family)
        {
            Crops[good] = new CropDef { good = good, growMinutes = grow, yield = yield, family = family };
        }

        private static DishDef AddDish(string id, string recipe, int price, params string[] goods)
        {
            var d = new DishDef { id = id, recipe = recipe, price = price, goods = goods };
            Dishes.Add(d);
            return d;
        }

        public static GoodDef Good(string id)
        {
            GoodDef g;
            return id != null && Goods.TryGetValue(id, out g) ? g : null;
        }

        public static CropDef Crop(string good)
        {
            CropDef c;
            return good != null && Crops.TryGetValue(good, out c) ? c : null;
        }

        public static DishDef DishByRecipe(string recipeName)
        {
            if (string.IsNullOrEmpty(recipeName)) return null;
            string name = recipeName.EndsWith("_SO", StringComparison.OrdinalIgnoreCase)
                ? recipeName.Substring(0, recipeName.Length - 3) : recipeName;
            for (int i = 0; i < Dishes.Count; i++)
                if (string.Equals(Dishes[i].recipe, name, StringComparison.OrdinalIgnoreCase)) return Dishes[i];
            return null;
        }

        public static double LocSpoilFactor(string loc)
        {
            switch (loc)
            {
                case "cold": return 0.3;
                case "seed": return 0.5;
                case "cargo": return 1.2;
                case "feed": return 0;     // sacks of bran keep
                default: return 1.0;   // pantry, world, unknown
            }
        }

        // Discoveries teach the team (GDD 11.1 exploration knowledge): a golden morel shows where mushrooms grow thick,
        // the king prawn where prawns hide, the golden comb how to calm a hive so it refills sooner.
        public static int ForageRefill(World w, string good)
        {
            int n = good == "wood" ? 3 : 2;
            if ((good == "mushroom" && Found(w, "golden_morel")) || (good == "prawn" && Found(w, "king_prawn"))) n++;
            return n;
        }

        public static double ForageRegrowMinutes(World w, string good)
        {
            if (good == "wood") return 360;
            if (good == "honey" && Found(w, "golden_comb")) return 180;
            return 240;
        }

        public const double TroutBiteFactor = 0.75;        // the silver trout found: bites come this much sooner

        public static bool Found(World w, string discovery)
        {
            return w != null && w.discoveries != null && w.discoveries.Contains(discovery);
        }

        public static string RareDiscovery(string good)
        {
            if (good == "mushroom") return "golden_morel";
            if (good == "honey") return "golden_comb";
            if (good == "fish") return "silver_trout";
            if (good == "prawn") return "king_prawn";
            return "";
        }

        public static double QualityFactor(int quality)
        {
            return quality >= 3 ? 1.8 : quality == 2 ? 1.3 : 1.0;
        }

        public static double FreshFactor(string stage)
        {
            switch (stage)
            {
                case "Fresh": return 1.0;
                case "Aging": return 0.8;
                case "Stale": return 0.5;
                default: return SpoiledSellFactor;
            }
        }
    }
}
