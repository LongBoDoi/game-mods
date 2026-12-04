using System;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Every number of Heat, Chef's Road and the Pantry Farm, in one place so they can be tuned
    /// without a code search (ROAD_AND_FARM_PROPOSAL.md §10). Arrays indexed by an enum are in
    /// that enum's order. Starting numbers only: tune them in play.
    /// </summary>
    internal static class RoadTuning
    {
        // ---- Heat (§3.1): multipliers per Heat step, stacked as factor^Heat --------------------

        internal const int MaxHeat = 18;                        // Chapter 6 boss at Road+8 (15 + 3)
        internal const float OrderGapPerHeat = 0.94f;           // time between new orders
        internal const float LifetimePerHeat = 0.95f;           // order lifetime
        internal static readonly int[] ExtraOrderHeats = { 4, 8, 12 }; // +1 open order at each of these
        internal const float PlateReturnPerHeat = 1.05f;        // plate return time
        internal const float BurnTimePerHeat = 0.95f;           // time from cooked to burnt
        internal const float ExpiryPerHeat = 0.02f;             // an expired order costs this share of the target extra, per Heat
        internal const float MinOrderGap = 6f;                  // clamp: orders no faster than every 6 s
        internal const float MinLifetime = 25f;                 // clamp: lifetimes no shorter than 25 s

        // ---- Score target (§3.2): ThreeStarScore x (1 + TargetPerHeat x Heat) x twist factor -----

        internal const float TargetPerHeat = 0.04f;

        // ---- Heat over the campaign (§3.3) ------------------------------------------------------

        internal const int ChapterOneHeat = 2;                  // Chapter 1 Kitchen
        internal const int HeatPerChapter = 1;                  // each later chapter (Chapter 6 Kitchen = 7)
        internal const int EliteHeat = 2;                       // Elite: chapter Heat + 2
        internal const int BossHeat = 3;                        // Boss: chapter Heat + 3
        internal const int MaxRoadPlus = 8;                     // Road+N adds N to everything, up to Road+8

        /// <summary>The Heat of a node of this type in this chapter (1..6) at this Road+ tier.</summary>
        internal static int HeatFor(int chapter, NodeType type, int roadPlus)
        {
            int heat = ChapterOneHeat + HeatPerChapter * (Mathf.Clamp(chapter, 1, RoadTables.Chapters) - 1) +
                Mathf.Clamp(roadPlus, 0, MaxRoadPlus);
            if (type == NodeType.Elite) heat += EliteHeat;
            else if (type == NodeType.Boss) heat += BossHeat;
            return Mathf.Clamp(heat, 0, MaxHeat);
        }

        /// <summary>Extra open orders at this Heat (one per threshold reached).</summary>
        internal static int ExtraOrdersAt(int heat)
        {
            int extra = 0;
            for (int i = 0; i < ExtraOrderHeats.Length; i++)
                if (heat >= ExtraOrderHeats[i]) extra++;
            return extra;
        }

        // ---- Twists (§4.4) ----------------------------------------------------------------------

        internal const int KitchenTwists = 1;                   // twists rolled on a Kitchen node
        internal const int EliteTwists = 2;                     // twists rolled on an Elite node
        internal const float RushHourGap = 0.7f;                // order gap x
        internal const float ShortFuseLifetime = 0.75f;         // order lifetime x
        internal const int CrowdedBoardOrders = 1;              // + open orders
        internal const float SlowDishesReturn = 1.5f;           // plate return time x
        internal const float HotPansBurnTime = 0.6f;            // cooked-to-burnt time x
        internal const float SilentPassTarget = 0.8f;           // target x (no tips at all)
        internal const float HarshCriticExpiry = 2f;            // expiry cost x
        internal const int WrongDishPoints = 20;                // No second plates: points lost per wrong dish
        internal const float DullKnivesChop = 0.75f;            // both chefs' chop speed x
        internal const float TiredLegsMove = 0.9f;              // both chefs' move speed x
        internal const float BlindTicketsReveal = 15f;          // an order's recipe shows in its last 15 s
        internal const float GreaseFireMin = 40f, GreaseFireMax = 60f; // a random stove catches fire every 40-60 s

        /// <summary>Each twist's factor on the score target (index = (int)Twist); only Silent pass lowers it.</summary>
        internal static readonly float[] TwistTarget =
        {
            1f, 1f, 1f, 1f, 1f, 1f,
            SilentPassTarget,
            1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f,
        };

        /// <summary>The target factor of a set of twists (their factors multiply).</summary>
        internal static float TwistFactor(System.Collections.Generic.IList<int> twists)
        {
            float factor = 1f;
            if (twists == null) return factor;
            for (int i = 0; i < twists.Count; i++)
                if (twists[i] > 0 && twists[i] < TwistTarget.Length) factor *= TwistTarget[twists[i]];
            return factor;
        }

        // ---- Reputation (§4.3, Q4) ---------------------------------------------------------------

        internal const int StartRep = 5;                        // each chapter starts at 5 (+ Insurance)
        internal const int RepCap = 5;                          // cap before Golden onions
        internal const int MaxGoldenOnions = 2;                 // each raises the cap by 1: 7 at most
        internal const int LossRep = 1;                         // any lost Kitchen or Elite
        internal const int BossLossRep = 2;                     // a lost boss
        internal const float WinBonusRatio = 1.2f;              // a win at 120% of the target or more...
        internal const int WinBonusRep = 1;                     // ...gives back 1, up to the cap
        internal const int RestHeal = 1;                        // Rest node: get back 1

        // ---- Map (§4.1, §4.2) --------------------------------------------------------------------

        internal const int MapColumns = 5;                      // columns before the boss
        internal const int MapMinRows = 2, MapMaxRows = 3;      // nodes per column
        internal const int MapMinNodes = 8, MapMaxNodes = 10;   // nodes per chapter map, boss included
        internal const int MinEventsPerChapter = 2, MaxEventsPerChapter = 3;

        // ---- Unlocks and relics (§4.6) -----------------------------------------------------------

        internal const int StartPassives = 6, StartActives = 2, StartQuirks = 2; // the 10 skills each chef starts with
        internal const int MaxRelics = 3;                       // a 4th replaces one
        internal const int RelicChoices = 3;                    // an Elite offers 1 relic out of 3
        internal const float EliteSkillChance = 0.3f;           // an Elite also offers a skill unlock instead
        internal const int SkillChoices = 3;                    // a boss (and Road+ start) offers 1 skill out of 3, per chef

        /// <summary>
        /// The 10 specials every chef starts Road with: one passive for each basic job (moving,
        /// throwing, chopping, washing, burning, tips), all level 1-2 so they fit the passive budget
        /// together; two actives that save a level (a stuck board, a fire); and two mild quirks that
        /// never lock a station (no Heavy Boots, Germaphobe or Vegetarian). None is versus-only.
        /// </summary>
        internal static readonly int[] StartingPool =
        {
            (int)Special.DoubleDash,    // passive 1: movement
            (int)Special.Lob,           // passive 1: throwing over counters
            (int)Special.Butler,        // passive 1: plates back faster
            (int)Special.FreshDelivery, // passive 1: tips
            (int)Special.LuckyKnife,    // passive 2: chopping
            (int)Special.ColdHands,     // passive 2: burning
            (int)Special.PowerChop,     // active: prep
            (int)Special.FireBlast,     // active: fire
            (int)Special.Fragile,       // quirk
            (int)Special.ShowOff,       // quirk
        };

        // ---- Coins and node rewards (§5.1, §4.2) -------------------------------------------------

        internal const float CoinShare = 0.5f;                  // coins = 50% of the level's tips
        internal const float EliteCoinFactor = 2f;              // Elite: coins x2 (tips share and node reward)
        internal const float RoadPlusCoinStep = 0.1f;           // Road+N: coins x (1 + 0.1 N)
        internal const float KitchenSeedChance = 0.35f;         // a won Kitchen sometimes gives a seed

        /// <summary>Coins for winning a node, by NodeType (Kitchen, Elite before x2, Market, Event, Rest, Boss).</summary>
        internal static readonly int[] NodeCoins = { 40, 40, 0, 0, 0, 150 };

        internal const int EventBetCoins = 50;                  // the rival cook's bet (§4.2)

        // ---- Shop (§5.3) -------------------------------------------------------------------------

        /// <summary>Seed price by Crop; 0 = never sold (Truffle only from bosses, Golden onion only from the story).</summary>
        internal static readonly int[] SeedPrice = { 0, 30, 45, 45, 70, 120, 60, 0, 0 };

        /// <summary>Recipe book price by tier (index 1..3): a skill of the buyer's choice from that tier.</summary>
        internal static readonly int[] BookPrice = { 0, 200, 400, 700 };

        /// <summary>Consumable price by Consumable (None, Sharpened knives, Extra crew).</summary>
        internal static readonly int[] ConsumablePrice = { 0, 80, 150 };

        // ---- The farm (§5.4) ---------------------------------------------------------------------

        internal const int StartPlots = 2;
        internal const int MaxPlots = 9;                        // StartPlots + Seed shelf's 7

        internal const int GrowAlways = 0, GrowHeat = 1, GrowOnLoss = 2; // growth conditions
        internal const int GrowHeatMin = 5;                     // Peppers grow only on levels at Heat >= 5

        /// <summary>Services to grow, by Crop.</summary>
        internal static readonly int[] CropServices = { 0, 2, 3, 3, 4, 6, 5, 8, 10 };

        /// <summary>Growth condition by Crop (GrowAlways, GrowHeat, GrowOnLoss).</summary>
        internal static readonly int[] CropCondition =
            { GrowAlways, GrowAlways, GrowAlways, GrowAlways, GrowHeat, GrowAlways, GrowOnLoss, GrowAlways, GrowAlways };

        internal const int WinPoints = 1;                       // quality points for each win while growing
        internal const int BigWinPoints = 2;                    // ...or a win at 120% of the target or more
        internal const float FinePerService = 1f;               // Fine at points >= services x 1
        internal const float GoldPerService = 1.5f;             // Gold at points >= services x 1.5

        /// <summary>The quality a crop is harvested at, from its points.</summary>
        internal static Quality QualityFor(Crop crop, int points)
        {
            int services = CropServices[Mathf.Clamp((int)crop, 0, CropServices.Length - 1)];
            if (services <= 0) return Quality.Normal;
            if (points >= Mathf.CeilToInt(services * GoldPerService)) return Quality.Gold;
            if (points >= Mathf.CeilToInt(services * FinePerService)) return Quality.Fine;
            return Quality.Normal;
        }

        /// <summary>Base sale price by Crop, then by Quality (Normal, Fine, Gold); 0 = can't be sold.</summary>
        internal static readonly int[][] CropSale =
        {
            new[] { 0, 0, 0 },        // None
            new[] { 20, 35, 60 },     // Herbs
            new[] { 30, 50, 90 },     // Tomatoes
            new[] { 30, 50, 90 },     // Rice
            new[] { 50, 85, 150 },    // Peppers
            new[] { 120, 200, 360 },  // Saffron: sells high
            new[] { 40, 70, 120 },    // Mushrooms
            new[] { 300, 500, 900 },  // Truffle: a large coin sale
            new[] { 0, 0, 0 },        // Golden onion: only raises the Reputation cap
        };

        internal static int SalePrice(Crop crop, Quality quality)
        {
            int c = (int)crop, q = (int)quality;
            if (c < 0 || c >= CropSale.Length || q < 0 || q > 2) return 0;
            return CropSale[c][q];
        }

        internal const float HerbsTipBonus = 0.05f;             // Herbs boost: +5% tips for one level
        internal const int PeppersRelicChoices = 1;             // Peppers boost: +1 relic choice at the next Elite
        internal const int TruffleBookTier = 3;                 // a Truffle can pay for a recipe book of any tier (up to 3)

        // ---- Premium orders (§5.5) ---------------------------------------------------------------

        internal const int MaxPremium = 2;                      // produce brought into one level (+ Bigger pass)
        internal const int PremiumOrdersEach = 3;               // orders each produce turns premium
        /// <summary>Premium order score factor by Quality (Normal, Fine, Gold).</summary>
        internal static readonly float[] PremiumFactor = { 2f, 2f, 3f };
        internal const float SaffronPremiumFactor = 3f;         // Saffron premium orders are x3 at any quality

        // ---- Kitchen upgrades (§5.6) -------------------------------------------------------------

        internal const float UpgradeGrowth = 1.6f;              // each level costs 1.6x the last

        /// <summary>Max level by Upgrade.</summary>
        internal static readonly int[] UpgradeMax = { 3, 3, 2, 3, 2, 7, 1, 2, 1 };

        /// <summary>Price of the first level by Upgrade.</summary>
        internal static readonly int[] UpgradeBase = { 250, 250, 300, 250, 400, 120, 600, 800, 700 };

        /// <summary>
        /// Effect per level by Upgrade: chop +5%, plate return -6%, move +3%, burn time +6%,
        /// +1 premium, +1 plot, +1 growth service (won at Heat >= GreenhouseHeat), +1 passive budget,
        /// +1 starting Reputation.
        /// </summary>
        internal static readonly float[] UpgradeEffect = { 0.05f, 0.06f, 0.03f, 0.06f, 1f, 1f, 1f, 1f, 1f };

        internal const int GreenhouseHeat = 6;

        /// <summary>The price of the next level of an upgrade now at <paramref name="level"/> (0 at max).</summary>
        internal static int UpgradePrice(Upgrade upgrade, int level)
        {
            int u = (int)upgrade;
            if (u < 0 || u >= UpgradeMax.Length || level < 0 || level >= UpgradeMax[u]) return 0;
            return (int)Math.Round(UpgradeBase[u] * Math.Pow(UpgradeGrowth, level));
        }

        // ---- Short stock (§5.7) ------------------------------------------------------------------

        internal const int ShortStockBase = 10;                 // items per crate with the Short stock twist
        internal const int FamineStock = 5;                     // items per crate at the Famine boss
        internal const int SuppliesStep = 5;                    // +5 per crate for each produce spent on supplies
        internal const float ClosedCrateSeconds = 20f;          // fallback if finite crates fail: crate closed for 20 s...
        internal const int ClosedCratePickups = 10;             // ...after every 10 pickups

        // ---- Bosses (§4.5) -----------------------------------------------------------------------

        internal const float RushEvery = 60f;                   // The Rush: order rate speeds up every 60 s...
        internal const float RushFactor = 0.9f;                 // ...x0.9 each time
        internal const float InfernoFireEvery = 30f;            // The Inferno: grease fire every 30 s
        internal const float InfernoBurnLimit = 10f;            // a fire left burning 10 s...
        internal const int InfernoRepLoss = 1;                  // ...costs 1 Reputation
        internal const float InfernoFallbackBurn = 0.4f;        // if fires can't be started: Hot pans x0.4 plus Slow dishes
        internal const int CriticEvery = 3;                     // The Blind Critic: every 3rd order is a critic order
        internal const float CriticScore = 3f;                  // x3 score if served
        internal const int CriticRepLoss = 1;                   // -1 Reputation if it expires
        internal const int FamineRefill = 2;                    // The Famine: serving a dish adds 2 stock to a random crate
        internal const float FamineLockSeconds = 20f;           // fallback: each ingredient locked for 20 s in turn
        internal const float SplitSwapEvery = 45f;              // The Split: duties swap every 45 s
        internal const float GauntletEvery = 60f;               // The Gauntlet: a new random twist every 60 s...
        internal const int GauntletMaxTwists = 4;               // ...stacking up to 4
        internal const float GauntletHalfway = 0.5f;            // 50% of the target by halfway, or lose at once
    }
}
