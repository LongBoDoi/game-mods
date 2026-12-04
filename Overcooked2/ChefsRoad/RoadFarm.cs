using System;
using System.Collections.Generic;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The Pantry Farm's rules (ROAD_AND_FARM_PROPOSAL.md §5), on the host's save: the shop, kitchen
    /// upgrades, planting, growth by services, quality, harvest, selling, and what a team takes into
    /// the next level (premium produce, boosts, supplies, consumables). No text and no drawing:
    /// RoadText names every option code, RoadView draws it, RoadFlow decides when each list is shown.
    /// <list type="bullet">
    /// <item>Option codes are RoadIds bases plus a value. <c>BuyBook</c> with tier 0 is a Truffle
    /// turned into a recipe book of any tier: it costs one Truffle and no coins.</item>
    /// <item><see cref="Price"/> is the coins an option costs; negative = coins it pays (Sell).</item>
    /// <item>The pre-level choice is held here (<c>Pending*</c>) until RoadFlow configures the level,
    /// copies it into RoadLevel and calls <see cref="ConsumePending"/>.</item>
    /// </list>
    /// </summary>
    internal static class RoadFarm
    {
        /// <summary>Premium produce brought into the next level (Crop*10+Quality, one entry per item).</summary>
        internal static List<int> PendingPremium = new List<int>();

        /// <summary>Produce to spend on Short stock supplies (each adds RoadTuning.SuppliesStep per crate).</summary>
        internal static int PendingSupplies;

        /// <summary>Consumables to use on the next level (Consumable ints, one of each at most).</summary>
        internal static List<int> PendingConsumables = new List<int>();

        /// <summary>Boosts for the next level only (Herbs, Mushrooms): RoadFlow copies them into RoadLevel.boosts.</summary>
        internal static List<int> PendingBoosts = new List<int>();

        /// <summary>Peppers armed in the pre-level: ConsumePending adds them to run.boosts for the next Elite.</summary>
        internal static bool PendingPeppers;

        /// <summary>
        /// Set by an ApplyPantry that bought a recipe book: the chef (index into profile.chefs) who now
        /// picks a skill, and the tier (1..3; 0 = any tier, from a Truffle). -1 = no book; every
        /// ApplyPantry call resets it, so RoadFlow reads it right after a successful one.
        /// </summary>
        internal static int PendingBookChef = -1;
        internal static int PendingBookTier;

        private static RoadProfile Profile
        {
            get { return RoadSync.Save.profile; }
        }

        // ---- Pantry ----------------------------------------------------------------------------

        /// <summary>
        /// The Pantry's options: Leave first, then (at a Market) seeds, upgrades not at max, recipe
        /// books for the chefs playing now, consumables; then always planting, Truffle books and selling.
        /// </summary>
        internal static List<int> PantryOptions(bool market)
        {
            RoadProfile p = Profile;
            var options = new List<int> { RoadIds.Leave };
            if (market)
            {
                foreach (int crop in SeedsOnSale())
                    options.Add(RoadIds.Code(RoadIds.BuySeed, crop));
                for (int u = 0; u < RoadTables.UpgradeCount; u++)
                    if (p.upgrades[u] < RoadTuning.UpgradeMax[u]) options.Add(RoadIds.Code(RoadIds.BuyUpgrade, u));
                for (int chef = 0; chef < p.chefs.Count; chef++)
                    for (int tier = 1; tier < RoadTuning.BookPrice.Length; tier++)
                        if (BookOpen(chef, tier)) options.Add(RoadIds.Book(chef, tier));
                for (int c = 1; c < RoadTuning.ConsumablePrice.Length; c++)
                    options.Add(RoadIds.Code(RoadIds.BuyConsumable, c));
            }
            for (int crop = 1; crop < RoadTables.CropCount; crop++)
                if (p.seeds.Contains(crop)) options.Add(RoadIds.Code(RoadIds.Plant, crop));
            if (Owned((int)Crop.Truffle) > 0)
                for (int chef = 0; chef < p.chefs.Count; chef++)
                    if (BookOpen(chef, 0)) options.Add(RoadIds.Book(chef, 0));
            foreach (int code in Stacks())
                if (RoadTuning.SalePrice(RoadIds.CropOf(code), RoadIds.QualityOf(code)) > 0)
                    options.Add(RoadIds.Code(RoadIds.Sell, code));
            return options;
        }

        /// <summary>Coins the option costs (0 for free actions); negative = coins it pays.</summary>
        internal static int Price(int option)
        {
            int value = RoadIds.Value(option);
            switch (RoadIds.Category(option))
            {
                case RoadIds.BuySeed:
                    return value > 0 && value < RoadTuning.SeedPrice.Length ? RoadTuning.SeedPrice[value] : 0;
                case RoadIds.BuyUpgrade:
                    return value >= 0 && value < RoadTables.UpgradeCount
                        ? RoadTuning.UpgradePrice((Upgrade)value, Profile.upgrades[value]) : 0;
                case RoadIds.BuyBook:
                    int tier = RoadIds.BookTier(option);
                    return tier > 0 && tier < RoadTuning.BookPrice.Length ? RoadTuning.BookPrice[tier] : 0;
                case RoadIds.BuyConsumable:
                    return value > 0 && value < RoadTuning.ConsumablePrice.Length ? RoadTuning.ConsumablePrice[value] : 0;
                case RoadIds.Sell:
                    return -RoadTuning.SalePrice(RoadIds.CropOf(value), RoadIds.QualityOf(value));
                default:
                    return 0;
            }
        }

        /// <summary>The option can be done now: it is on sale / owned / has room, and the team has the coins.</summary>
        internal static bool Affordable(int option)
        {
            return Possible(option) && Profile.coins >= Math.Max(0, Price(option));
        }

        /// <summary>Does a Pantry option on the host's save; false (and nothing changes) when it can't be done.</summary>
        internal static bool ApplyPantry(int option)
        {
            PendingBookChef = -1;
            if (option == RoadIds.Leave) return true;
            if (!Affordable(option)) return false;
            RoadProfile p = Profile;
            int value = RoadIds.Value(option);
            int price = Price(option);
            switch (RoadIds.Category(option))
            {
                case RoadIds.BuySeed:
                    p.seeds.Add(value);
                    break;
                case RoadIds.BuyUpgrade:
                    p.upgrades[value]++;
                    if (value == (int)Upgrade.SeedShelf && p.plots.Count < RoadTuning.MaxPlots) p.plots.Add(new Plot());
                    break;
                case RoadIds.BuyBook:
                    if (RoadIds.BookTier(option) == 0) TakeLowest((int)Crop.Truffle);
                    PendingBookChef = RoadIds.BookChef(option);
                    PendingBookTier = RoadIds.BookTier(option);
                    break;
                case RoadIds.BuyConsumable:
                    p.consumables.Add(value);
                    break;
                case RoadIds.Plant:
                    p.seeds.Remove(value);
                    Plot plot = EmptyPlot();
                    plot.crop = value;
                    plot.services = 0;
                    plot.quality = 0;
                    break;
                case RoadIds.Sell:
                    Take(value);
                    break;
                default:
                    return false;
            }
            p.coins = Math.Max(0, p.coins - price);
            Plugin.Log.LogInfo("Kho bếp: " + option + " (giá " + price + "), còn " + p.coins + " xu.");
            return true;
        }

        private static bool Possible(int option)
        {
            RoadProfile p = Profile;
            int value = RoadIds.Value(option);
            switch (RoadIds.Category(option))
            {
                case RoadIds.BuySeed:
                    return SeedsOnSale().Contains(value);
                case RoadIds.BuyUpgrade:
                    return value >= 0 && value < RoadTables.UpgradeCount && p.upgrades[value] < RoadTuning.UpgradeMax[value];
                case RoadIds.BuyBook:
                    int tier = RoadIds.BookTier(option);
                    if (tier == 0 && Owned((int)Crop.Truffle) <= 0) return false;
                    return tier < RoadTuning.BookPrice.Length && BookOpen(RoadIds.BookChef(option), tier);
                case RoadIds.BuyConsumable:
                    return value > 0 && value < RoadTuning.ConsumablePrice.Length;
                case RoadIds.Plant:
                    return p.seeds.Contains(value) && EmptyPlot() != null;
                case RoadIds.Sell:
                    return Find(value) != null && Price(option) < 0;
                default:
                    return false;
            }
        }

        private static List<int> SeedsOnSale()
        {
            var seeds = new List<int>();
            foreach (int crop in RoadTables.CommonSeeds)
                if (RoadTuning.SeedPrice[crop] > 0) seeds.Add(crop);
            int rare = RoadTables.RareSeedFor(Math.Max(1, RoadSync.Save.run.chapter));
            if (RoadTuning.SeedPrice[rare] > 0 && !seeds.Contains(rare)) seeds.Add(rare);
            return seeds;
        }

        // A book only for a chef playing now (their SkillPick prompt has them as the only voter,
        // so an absent chef would block the Pantry) and only while that tier has a skill left to unlock.
        private static bool BookOpen(int chefIndex, int tier)
        {
            List<ChefProfile> chefs = Profile.chefs;
            if (chefIndex < 0 || chefIndex >= chefs.Count || tier < 0) return false;
            ChefProfile chef = chefs[chefIndex];
            return RoadPlayers.Find(chef.key) != null && RoadUnlocks.Offer(chef, 1, tier).Count > 0;
        }

        private static Plot EmptyPlot()
        {
            foreach (Plot plot in Profile.plots)
                if (plot.crop == (int)Crop.None) return plot;
            return null;
        }

        // ---- Pre-level -------------------------------------------------------------------------

        /// <summary>
        /// What the team can take into this node's level: Leave (start) first, every premium-capable
        /// stack (RoadPremium matches recipes in the level), the boosts owned, supplies on a Short stock
        /// level, and the consumables that do something here.
        /// </summary>
        internal static List<int> PreLevelOptions(RoadNode node)
        {
            RoadProfile p = Profile;
            var options = new List<int> { RoadIds.Leave };
            foreach (int code in Stacks())
                if (Array.IndexOf(RoadTables.PremiumCrops, (int)RoadIds.CropOf(code)) >= 0 && FitsLevel(RoadIds.CropOf(code)))
                    options.Add(RoadIds.Code(RoadIds.Bring, code));
            foreach (int crop in RoadTables.BoostCrops)
            {
                if (crop == (int)Crop.Peppers && RoadSync.Save.run.boosts.Contains(crop) && !PendingPeppers) continue;
                Produce lowest = Lowest(crop);
                if (lowest != null) options.Add(RoadIds.Code(RoadIds.Bring, RoadIds.Produce((Crop)crop, (Quality)lowest.quality)));
            }
            if (node == null) return options;
            if (node.twists.Contains((int)Twist.ShortStock) || node.boss == (int)Boss.Famine)
                options.Add(RoadIds.Supplies);
            if (node.twists.Contains((int)Twist.DullKnives) && p.consumables.Contains((int)Consumable.SharpKnives))
                options.Add(RoadIds.Code(RoadIds.UseConsumable, (int)Consumable.SharpKnives));
            // A boss's twists are part of its rule: Extra crew only works on Kitchens and Elites.
            if (node.type != (int)NodeType.Boss && node.twists.Count > 0 && p.consumables.Contains((int)Consumable.ExtraCrew))
                options.Add(RoadIds.Code(RoadIds.UseConsumable, (int)Consumable.ExtraCrew));
            return options;
        }

        // The pre-level prompt is built on the host with the node's kitchen already loaded (RoadFlow).
        private static bool FitsLevel(Crop crop)
        {
            if (crop == Crop.Saffron) return true;
            LevelConfigBase config = GameUtils.GetLevelConfig();
            List<OrderDefinitionNode> recipes = config != null ? config.GetAllRecipes() : null;
            if (recipes == null) return true;
            foreach (OrderDefinitionNode recipe in recipes)
                if (RoadPremium.Matches(crop, recipe)) return true;
            return false;
        }

        /// <summary>
        /// Changes the pending pre-level choice. Bring on a premium stack adds one more item of it
        /// (up to what is owned and the level's limit), then back to none; Bring on a boost, and
        /// UseConsumable, toggle; Supplies adds one more spare produce, then back to none.
        /// </summary>
        internal static void ApplyPreLevel(int option)
        {
            RoadProfile p = Profile;
            int value = RoadIds.Value(option);
            switch (RoadIds.Category(option))
            {
                case RoadIds.Bring:
                    int crop = (int)RoadIds.CropOf(value);
                    if (crop == (int)Crop.Peppers)
                        PendingPeppers = !PendingPeppers && Owned(crop) > 0;
                    else if (Array.IndexOf(RoadTables.BoostCrops, crop) >= 0)
                    {
                        if (!PendingBoosts.Remove(crop) && Owned(crop) > 0) PendingBoosts.Add(crop);
                    }
                    else if (Array.IndexOf(RoadTables.PremiumCrops, crop) >= 0)
                    {
                        Produce stack = Find(value);
                        int brought = Count(PendingPremium, value);
                        if (stack != null && brought < stack.count && PendingPremium.Count < PremiumMax())
                            PendingPremium.Add(value);
                        else
                            PendingPremium.RemoveAll(delegate(int x) { return x == value; });
                    }
                    break;
                case RoadIds.Supplies:
                    PendingSupplies = PendingSupplies < Spare() ? PendingSupplies + 1 : 0;
                    break;
                case RoadIds.UseConsumable:
                    if (!PendingConsumables.Remove(value) && p.consumables.Contains(value)) PendingConsumables.Add(value);
                    break;
            }
            PendingSupplies = Math.Max(0, Math.Min(PendingSupplies, Spare()));
        }

        /// <summary>How many times a pre-level option is taken in the pending choice (0 = not taken).</summary>
        internal static int Taken(int option)
        {
            int value = RoadIds.Value(option);
            switch (RoadIds.Category(option))
            {
                case RoadIds.Bring:
                    int crop = (int)RoadIds.CropOf(value);
                    if (crop == (int)Crop.Peppers) return PendingPeppers ? 1 : 0;
                    if (Array.IndexOf(RoadTables.BoostCrops, crop) >= 0) return PendingBoosts.Contains(crop) ? 1 : 0;
                    return Count(PendingPremium, value);
                case RoadIds.Supplies:
                    return PendingSupplies;
                case RoadIds.UseConsumable:
                    return PendingConsumables.Contains(value) ? 1 : 0;
            }
            return 0;
        }

        /// <summary>How many premium produce a level takes: RoadTuning.MaxPremium plus one per Bigger pass level.</summary>
        internal static int PremiumMax()
        {
            return RoadTuning.MaxPremium + Profile.upgrades[(int)Upgrade.BiggerPass] * (int)RoadTuning.UpgradeEffect[(int)Upgrade.BiggerPass];
        }

        /// <summary>Forgets the pre-level choice (RoadFlow, when an intro starts).</summary>
        internal static void ResetPending()
        {
            // New lists, not Clear(): RoadLevel may hold the old ones after RoadFlow copied them.
            PendingPremium = new List<int>();
            PendingConsumables = new List<int>();
            PendingBoosts = new List<int>();
            PendingSupplies = 0;
            PendingPeppers = false;
            PendingBookChef = -1;
            PendingBookTier = 0;
        }

        /// <summary>
        /// Takes the pending choice out of the profile once the level is configured: premium items,
        /// one lowest-quality item per boost (Peppers then wait in run.boosts for the next Elite), the
        /// cheapest spare produce for supplies, and the consumables used. Then forgets the choice.
        /// </summary>
        internal static void ConsumePending()
        {
            RoadProfile p = Profile;
            foreach (int code in PendingPremium) Take(code);
            foreach (int crop in PendingBoosts) TakeLowest(crop);
            if (PendingPeppers && TakeLowest((int)Crop.Peppers) && !RoadSync.Save.run.boosts.Contains((int)Crop.Peppers))
                RoadSync.Save.run.boosts.Add((int)Crop.Peppers);
            for (int i = 0; i < PendingSupplies; i++)
            {
                Produce cheapest = null;
                foreach (Produce stack in p.produce)
                    if (cheapest == null || Sale(stack) < Sale(cheapest)) cheapest = stack;
                if (cheapest == null) break;
                Take(RoadIds.Produce((Crop)cheapest.crop, (Quality)cheapest.quality));
            }
            foreach (int c in PendingConsumables) p.consumables.Remove(c);
            ResetPending();
        }

        // Produce not already set aside for premium or boosts: what supplies may spend.
        private static int Spare()
        {
            int total = 0;
            foreach (Produce stack in Profile.produce) total += stack.count;
            return total - PendingPremium.Count - PendingBoosts.Count - (PendingPeppers ? 1 : 0);
        }

        // ---- Growth ----------------------------------------------------------------------------

        /// <summary>
        /// One service (a Road level played to the end) for every planted crop: growth when its
        /// condition holds (+Greenhouse on a win at high Heat), quality points on a win, and harvest
        /// once grown. Harvests go into produce stacks and <c>result.harvested</c>; a Golden onion
        /// raises the Reputation cap instead (profile.goldenOnions, at most RoadTuning.MaxGoldenOnions).
        /// </summary>
        internal static void OnService(bool win, float ratio, int heat, RoadResult result)
        {
            RoadProfile p = Profile;
            int greenhouse = win && heat >= RoadTuning.GreenhouseHeat
                ? p.upgrades[(int)Upgrade.Greenhouse] * (int)RoadTuning.UpgradeEffect[(int)Upgrade.Greenhouse] : 0;
            int points = !win ? 0 : ratio >= RoadTuning.WinBonusRatio ? RoadTuning.BigWinPoints : RoadTuning.WinPoints;
            foreach (Plot plot in p.plots)
            {
                if (plot.crop <= (int)Crop.None || plot.crop >= RoadTables.CropCount) continue;
                plot.quality += points;
                int condition = RoadTuning.CropCondition[plot.crop];
                bool grows = condition == RoadTuning.GrowAlways ||
                    (condition == RoadTuning.GrowHeat && heat >= RoadTuning.GrowHeatMin) ||
                    (condition == RoadTuning.GrowOnLoss && !win);
                if (!grows) continue;
                plot.services += 1 + greenhouse;
                if (plot.services < RoadTuning.CropServices[plot.crop]) continue;

                Crop crop = (Crop)plot.crop;
                Quality quality = RoadTuning.QualityFor(crop, plot.quality);
                if (crop == Crop.GoldenOnion)
                    p.goldenOnions = Math.Min(RoadTuning.MaxGoldenOnions, p.goldenOnions + 1);
                else
                    Add(crop, quality);
                if (result != null) result.harvested.Add(RoadIds.Produce(crop, quality));
                Plugin.Log.LogInfo("Nông trại: thu hoạch " + crop + " (" + quality + ").");
                plot.crop = (int)Crop.None;
                plot.services = 0;
                plot.quality = 0;
            }
        }

        // ---- Produce stacks --------------------------------------------------------------------

        /// <summary>Every owned stack as Crop*10+Quality, by crop then best quality first.</summary>
        private static List<int> Stacks()
        {
            var codes = new List<int>();
            foreach (Produce stack in Profile.produce)
                if (stack.count > 0) codes.Add(RoadIds.Produce((Crop)stack.crop, (Quality)stack.quality));
            codes.Sort(delegate(int a, int b) { return a / 10 != b / 10 ? a / 10 - b / 10 : b % 10 - a % 10; });
            return codes;
        }

        private static Produce Find(int code)
        {
            foreach (Produce stack in Profile.produce)
                if (stack.count > 0 && RoadIds.Produce((Crop)stack.crop, (Quality)stack.quality) == code) return stack;
            return null;
        }

        private static Produce Lowest(int crop)
        {
            Produce lowest = null;
            foreach (Produce stack in Profile.produce)
                if (stack.crop == crop && stack.count > 0 && (lowest == null || stack.quality < lowest.quality)) lowest = stack;
            return lowest;
        }

        private static int Owned(int crop)
        {
            int count = 0;
            foreach (Produce stack in Profile.produce)
                if (stack.crop == crop) count += stack.count;
            return count;
        }

        private static int Sale(Produce stack)
        {
            return RoadTuning.SalePrice((Crop)stack.crop, (Quality)stack.quality);
        }

        private static int Count(List<int> list, int value)
        {
            int count = 0;
            foreach (int x in list)
                if (x == value) count++;
            return count;
        }

        private static void Add(Crop crop, Quality quality)
        {
            Produce stack = Find(RoadIds.Produce(crop, quality));
            if (stack == null)
            {
                stack = new Produce { crop = (int)crop, quality = (int)quality };
                Profile.produce.Add(stack);
            }
            stack.count++;
        }

        private static bool Take(int code)
        {
            Produce stack = Find(code);
            if (stack == null) return false;
            if (--stack.count <= 0) Profile.produce.Remove(stack);
            return true;
        }

        private static bool TakeLowest(int crop)
        {
            Produce stack = Lowest(crop);
            return stack != null && Take(RoadIds.Produce((Crop)stack.crop, (Quality)stack.quality));
        }
    }
}
