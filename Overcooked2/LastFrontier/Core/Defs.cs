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
        public string recipe;       // game order node name
        public int price;
        public string[] goods;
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
        public const double BiteRealSeconds = 8;
        public const double BiteGapMinRealSeconds = 20;
        public const double BiteGapMaxRealSeconds = 60;

        public const int UnknownDishPrice = 15;
        public const int ExpiredReputationLoss = 5;
        public const int ServedReputationGain = 2;
        public const int ReputationMax = 1000;
        public const double RareSellFactor = 4;
        public const double SpoiledSellFactor = 0.2;

        public static readonly string[] Scenes = { "homestead", "greenvale" };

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
            AddGood("wood", "material", 999999, 3, "");
            AddGood("honey", "forage", 999999, 14, "");

            AddCrop("lettuce", 480, 2, "leaf");
            AddCrop("tomato", 720, 3, "nightshade");
            AddCrop("carrot", 960, 3, "root");
            AddCrop("potato", 960, 4, "nightshade");
            AddCrop("onion", 1200, 3, "allium");
            AddCrop("wheat", 1200, 3, "grain");

            AddDish("tomato_salad", "Salad_Tomato", 18, "lettuce", "tomato");
            AddDish("mushroom_soup", "Soup_Mushroom", 26, "mushroom", "mushroom", "mushroom");
            AddDish("pancake", "Cake_Plain", 30, "flour", "egg");
            AddDish("carrot_bun", "Steamed_Carrot", 30, "flour", "carrot");
            AddDish("steamed_fish", "Steamed_Fish", 22, "fish");
        }

        private static void AddGood(string id, string cat, double shelf, int price, string family)
        {
            Goods[id] = new GoodDef { id = id, cat = cat, shelfMinutes = shelf, price = price, family = family };
        }

        private static void AddCrop(string good, double grow, int yield, string family)
        {
            Crops[good] = new CropDef { good = good, growMinutes = grow, yield = yield, family = family };
        }

        private static void AddDish(string id, string recipe, int price, params string[] goods)
        {
            Dishes.Add(new DishDef { id = id, recipe = recipe, price = price, goods = goods });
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
                default: return 1.0;   // pantry, world, unknown
            }
        }

        public static int ForageRefill(string good)
        {
            return good == "wood" ? 1 : 2;
        }

        public static double ForageRegrowMinutes(string good)
        {
            return good == "wood" ? 360 : 240;
        }

        public static string RareDiscovery(string good)
        {
            if (good == "mushroom") return "golden_morel";
            if (good == "fish") return "silver_trout";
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
