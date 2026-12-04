using ChefSkills;

namespace ChefsRoad
{
    // Every number below is saved or sent between machines: never renumber, add new entries at the end.

    /// <summary>What the host runs: nothing, Heat on every level (from config), or the Chef's Road campaign.</summary>
    internal enum RoadModeKind { Off = 0, Heat = 1, Road = 2 }

    internal enum NodeType { Kitchen = 0, Elite = 1, Market = 2, Event = 3, Rest = 4, Boss = 5 }

    internal enum Twist
    {
        None = 0, RushHour = 1, ShortFuse = 2, CrowdedBoard = 3, SlowDishes = 4, HotPans = 5,
        SilentPass = 6, HarshCritic = 7, NoSecondPlates = 8, DullKnives = 9, TiredLegs = 10, SplitDuties = 11,
        OneTrick = 12, BlindTickets = 13, GreaseFire = 14, ShortStock = 15,
    }

    internal enum Boss { None = 0, Rush = 1, Inferno = 2, BlindCritic = 3, Famine = 4, Split = 5, Gauntlet = 6 }

    internal enum Crop
    {
        None = 0, Herbs = 1, Tomatoes = 2, Rice = 3, Peppers = 4, Saffron = 5, Mushrooms = 6,
        Truffle = 7, GoldenOnion = 8,
    }

    internal enum Quality { Normal = 0, Fine = 1, Gold = 2 }

    internal enum Upgrade
    {
        Whetstone = 0, DishRack = 1, GoodBoots = 2, CastIron = 3, BiggerPass = 4,
        SeedShelf = 5, Greenhouse = 6, BigLoadout = 7, Insurance = 8,
    }

    internal enum Consumable { None = 0, SharpKnives = 1, ExtraCrew = 2 }

    /// <summary>Which of the two Road screens a machine is running: before the skill screen, or on the results.</summary>
    internal enum CtxKind { None = 0, Intro = 1, Results = 2 }

    internal enum PromptKind
    {
        None = 0, Map = 1, Card = 2, Results = 3, RelicPick = 4, RelicReplace = 5,
        SkillPick = 6, Pantry = 7, Rest = 8, PreLevel = 9, Event = 10, Redirect = 11,
    }

    internal enum CardKind
    {
        ChapterOpen = 0, BossIntro = 1, ChapterCleared = 2, ChapterLost = 3, RoadPlusStart = 4,
        StoryEnd = 5, NodeIntro = 6, Harvest = 7,
    }

    /// <summary>
    /// Option codes of the Pantry, PreLevel and RelicPick prompts: a base per action plus a value
    /// (a crop, an upgrade, crop*10+quality...). Map options are plain node ids (under 1000).
    /// </summary>
    internal static class RoadIds
    {
        internal const int Leave = 0;           // Pantry "leave", PreLevel "start", Card/Results "OK"
        internal const int SkillInstead = -100; // RelicPick: take a skill unlock for each chef instead
        internal const int VisitFarm = -200;    // Map: open the farm (plant, sell; no shop) without moving on the map
        internal const int BuySeed = 1000;      // + (int)Crop
        internal const int BuyUpgrade = 2000;   // + (int)Upgrade
        internal const int BuyBook = 3000;      // + chefIndex*10 + tier(1..3)   (chefIndex into Save.profile.chefs)
        internal const int BuyConsumable = 4000;// + (int)Consumable
        internal const int Plant = 5000;        // + (int)Crop  (plant one owned seed of that crop in the first empty plot)
        internal const int Sell = 7000;         // + (int)Crop*10 + (int)Quality
        internal const int Bring = 8000;        // PreLevel: + (int)Crop*10 + (int)Quality (toggle premium produce)
        internal const int Supplies = 8900;     // PreLevel Short stock: spend 1 produce of any kind for +supplies
        internal const int UseConsumable = 8950;// PreLevel: + (int)Consumable
        internal const int RestHeal = 1, RestSeed = 2;

        // Highest first, so Category finds the range a code falls in.
        private static readonly int[] Bases = { UseConsumable, Supplies, Bring, Sell, Plant, BuyConsumable, BuyBook, BuyUpgrade, BuySeed };

        internal static int Code(int baseCode, int value)
        {
            return baseCode + value;
        }

        /// <summary>The action base of an option code (BuySeed, Sell...); 0 for plain codes under 1000, the code itself when negative.</summary>
        internal static int Category(int code)
        {
            if (code < 0) return code;
            for (int i = 0; i < Bases.Length; i++)
                if (code >= Bases[i]) return Bases[i];
            return 0;
        }

        /// <summary>What follows the base: the crop, the upgrade, crop*10+quality, a node id...</summary>
        internal static int Value(int code)
        {
            return code < 0 ? 0 : code - Category(code);
        }

        /// <summary>A produce stack as one int (premium lists, harvest lists, Sell/Bring values).</summary>
        internal static int Produce(Crop crop, Quality quality)
        {
            return (int)crop * 10 + (int)quality;
        }

        internal static Crop CropOf(int produce)
        {
            return (Crop)(produce / 10);
        }

        internal static Quality QualityOf(int produce)
        {
            return (Quality)(produce % 10);
        }

        /// <summary>BuyBook's value: which chef (index into Save.profile.chefs) and which tier (1..3).</summary>
        internal static int Book(int chefIndex, int tier)
        {
            return BuyBook + chefIndex * 10 + tier;
        }

        internal static int BookChef(int code)
        {
            return Value(code) / 10;
        }

        internal static int BookTier(int code)
        {
            return Value(code) % 10;
        }
    }

    /// <summary>Small tables of ids (no text, no tuning numbers: those are in RoadTuning).</summary>
    internal static class RoadTables
    {
        internal const int TwistCount = 16, CropCount = 9, UpgradeCount = 9, Chapters = 6;

        /// <summary>Each chapter's boss (index = chapter 1..6).</summary>
        internal static readonly Boss[] BossOfChapter =
            { Boss.None, Boss.Rush, Boss.Inferno, Boss.BlindCritic, Boss.Famine, Boss.Split, Boss.Gauntlet };

        /// <summary>Each boss's fixed twists (index = (int)Boss); the Gauntlet's come one by one during the level.</summary>
        internal static readonly int[][] BossTwists =
        {
            new int[0],
            new[] { (int)Twist.RushHour },
            new[] { (int)Twist.HotPans },
            new[] { (int)Twist.BlindTickets, (int)Twist.HarshCritic },
            new[] { (int)Twist.ShortStock },
            new[] { (int)Twist.SplitDuties, (int)Twist.OneTrick },
            new int[0],
        };

        /// <summary>
        /// The chapter from which each twist (index = (int)Twist) can be rolled on Kitchen and Elite
        /// nodes; 0 = never. Road+ rolls from the whole pool.
        /// </summary>
        internal static readonly int[] TwistChapter =
        {
            0,  // None
            1,  // RushHour
            1,  // ShortFuse
            2,  // CrowdedBoard
            1,  // SlowDishes
            1,  // HotPans
            3,  // SilentPass
            3,  // HarshCritic
            4,  // NoSecondPlates
            2,  // DullKnives
            2,  // TiredLegs
            5,  // SplitDuties
            5,  // OneTrick
            3,  // BlindTickets
            6,  // GreaseFire
            4,  // ShortStock
        };

        /// <summary>The twists that can be rolled in this chapter at this Road+ tier.</summary>
        internal static System.Collections.Generic.List<int> TwistPool(int chapter, int roadPlus)
        {
            var pool = new System.Collections.Generic.List<int>();
            for (int t = 1; t < TwistCount; t++)
                if (TwistChapter[t] > 0 && (roadPlus > 0 || TwistChapter[t] <= chapter)) pool.Add(t);
            return pool;
        }

        /// <summary>Seeds the Pantry always sells.</summary>
        internal static readonly int[] CommonSeeds = { (int)Crop.Herbs, (int)Crop.Tomatoes, (int)Crop.Rice, (int)Crop.Mushrooms };

        /// <summary>Rare seeds: the Pantry sells one of them, changing each chapter (RareSeedFor).</summary>
        internal static readonly int[] RareSeeds = { (int)Crop.Peppers, (int)Crop.Saffron };

        internal static int RareSeedFor(int chapter)
        {
            return RareSeeds[((chapter - 1) % RareSeeds.Length + RareSeeds.Length) % RareSeeds.Length];
        }

        /// <summary>Produce that can be brought into a level as premium orders.</summary>
        internal static readonly int[] PremiumCrops = { (int)Crop.Tomatoes, (int)Crop.Rice, (int)Crop.Saffron };

        /// <summary>Produce that is used up as a one-level boost (Herbs: tips, Peppers: next Elite, Mushrooms: no Reputation loss).</summary>
        internal static readonly int[] BoostCrops = { (int)Crop.Herbs, (int)Crop.Peppers, (int)Crop.Mushrooms };
    }
}
