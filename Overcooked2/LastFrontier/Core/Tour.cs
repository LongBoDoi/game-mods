using System.Collections.Generic;

namespace LastFrontier.Core
{
    /// <summary>
    /// The guided first day: its steps in order and when each is done, read from the World alone, so every
    /// machine (host or client) follows the same team progress. A step's counters are taken when it starts
    /// (<see cref="Base"/>), so only what is done from then on counts. The steps "welcome", "menu" and
    /// "finish" are done by the game side (a Use at the goals board, a chef at a menu board, a timer).
    /// </summary>
    public static class Tour
    {
        public static readonly string[] Steps =
        {
            "welcome", "menu", "seed", "plant", "open", "cook", "sell", "buy", "harvest",
            "travel", "forage", "pack", "home", "unload", "woodpile", "upgrade", "finish",
        };

        /// <summary>Wood the cheapest upgrade asks for (the fishing rod).</summary>
        public const int WoodNeed = 2;

        /// <summary>Where a step is played: "homestead", "wild" (any region away from home) or "" (anywhere).</summary>
        public static string Where(string step)
        {
            switch (step)
            {
                case "forage": case "pack": case "home": return "wild";
                case "finish": return "";
                default: return "homestead";
            }
        }

        public static bool Wild(string scene)
        {
            return scene != "homestead" && scene != "festival";
        }

        /// <summary>A new player's campaign: nothing served, planted or bought yet, still day 1.</summary>
        public static bool Fresh(World w)
        {
            return Sim.Day(w) <= 1 && Stat(w, "served") == 0 && Stat(w, "planted") == 0 && Stat(w, "upgraded") == 0;
        }

        /// <summary>The counters a step compares against, taken when it starts.</summary>
        public static Dictionary<string, int> Base(World w)
        {
            var b = new Dictionary<string, int>();
            foreach (string k in new[] { "served", "planted", "sold", "bought", "harvested", "foraged", "fished", "upgraded" }) b[k] = Stat(w, k);
            b["seed"] = Stocks.Total(w, "seed");
            b["cargo"] = Stocks.Total(w, "cargo");
            return b;
        }

        /// <summary>Whether a step is done; <paramref name="place"/> is where the local player's chef stands.</summary>
        public static bool Done(string step, World w, Dictionary<string, int> b, string place)
        {
            if (w == null || b == null) return false;
            switch (step)
            {
                case "seed": return Stocks.Total(w, "seed") < b["seed"] || More(w, b, "planted") || Planted(w);
                case "plant": return More(w, b, "planted") || Planted(w);
                case "open": return w.restaurantOpen;
                case "cook": return More(w, b, "served");
                case "sell": return More(w, b, "sold");
                case "buy": return More(w, b, "bought");
                case "harvest": return More(w, b, "harvested");
                case "travel": return Wild(place);
                case "forage": return More(w, b, "foraged") || More(w, b, "fished");
                case "pack": return Wood(w) >= WoodNeed || More(w, b, "upgraded");
                case "home": return place == "homestead";
                case "unload": return Stocks.Total(w, "cargo") == 0 || Stocks.Total(w, "cargo") < b["cargo"];
                case "woodpile": return Stocks.Count(w, "yard", "wood") >= WoodNeed || More(w, b, "upgraded");
                case "upgrade": return More(w, b, "upgraded") || !Buyable(w);   // a tour restarted late: nothing left to buy
                default: return false;
            }
        }

        /// <summary>Wood in the wagon and on the woodpile.</summary>
        public static int Wood(World w)
        {
            return Stocks.Count(w, "cargo", "wood") + Stocks.Count(w, "yard", "wood");
        }

        private static bool Buyable(World w)
        {
            foreach (UpgradeDef d in Defs.Upgrades)
                if (Upgrades.NextPrice(w, d.id) > 0) return true;
            return false;
        }

        /// <summary>A crop already in the ground at home.</summary>
        public static bool Planted(World w)
        {
            foreach (Plot p in w.plots)
                if (p.id.StartsWith("homestead.") && !string.IsNullOrEmpty(p.crop)) return true;
            return false;
        }

        private static bool More(World w, Dictionary<string, int> b, string key)
        {
            return Stat(w, key) > b[key];
        }

        private static int Stat(World w, string key)
        {
            int v;
            return w.stats != null && w.stats.TryGetValue(key, out v) ? v : 0;
        }
    }
}
