using System.Collections.Generic;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// What Heat, the twists, the boss extras and the kitchen upgrades do to the game's own numbers
    /// (ROAD_AND_FARM_PROPOSAL.md §3.1, §4.4, §5.6), as plain factors that HeatPatches and
    /// SkillManager.Multiplier apply. Every input is the same on every machine (the host's
    /// RoadLevel and save from the snapshot, RoadBosses' synced extras, the chefs' entity IDs), so
    /// knobs read by client-side code (chop bars, movement, CanInteract) agree everywhere.
    /// A level that isn't a Road/Heat level gets 1 / 0 / false from everything.
    /// </summary>
    internal static class RoadKnobs
    {
        /// <summary>This level has the twist: its own, its boss's fixed ones, or one the boss added during play.</summary>
        internal static bool Has(Twist twist)
        {
            RoadLevel level = RoadMode.Level;
            if (!level.active || twist == Twist.None) return false;
            int t = (int)twist;
            if (level.twists != null && level.twists.Contains(t)) return true;
            if (level.boss > 0 && level.boss < RoadTables.BossTwists.Length &&
                System.Array.IndexOf(RoadTables.BossTwists[level.boss], t) >= 0) return true;
            List<int> extra = RoadBosses.ExtraTwists;
            return extra != null && extra.Contains(t);
        }

        /// <summary>Time between new orders x this (before the 6 s floor).</summary>
        internal static float OrderGap()
        {
            if (!RoadMode.LevelActive) return 1f;
            float factor = Mathf.Pow(RoadTuning.OrderGapPerHeat, Heat());
            if (Has(Twist.RushHour)) factor *= RoadTuning.RushHourGap;
            return factor * RoadBosses.OrderGapFactor();
        }

        /// <summary>Order lifetime x this (before the 25 s floor).</summary>
        internal static float Lifetime()
        {
            if (!RoadMode.LevelActive) return 1f;
            float factor = Mathf.Pow(RoadTuning.LifetimePerHeat, Heat());
            if (Has(Twist.ShortFuse)) factor *= RoadTuning.ShortFuseLifetime;
            return factor;
        }

        /// <summary>Open orders on top of the level's own limit.</summary>
        internal static int ExtraOrders()
        {
            if (!RoadMode.Level.active) return 0;
            return RoadTuning.ExtraOrdersAt(Heat()) + (Has(Twist.CrowdedBoard) ? RoadTuning.CrowdedBoardOrders : 0);
        }

        /// <summary>The most extra open orders any level can reach (the order bar is sized for it up front).</summary>
        internal static int MaxExtraOrders
        {
            get { return RoadTuning.ExtraOrdersAt(RoadTuning.MaxHeat) + RoadTuning.CrowdedBoardOrders; }
        }

        /// <summary>Plate return time x this (Heat and Slow dishes longer, Dish rack shorter).</summary>
        internal static float PlateReturn()
        {
            if (!RoadMode.Level.active) return 1f;
            float factor = Mathf.Pow(RoadTuning.PlateReturnPerHeat, Heat());
            if (Has(Twist.SlowDishes)) factor *= RoadTuning.SlowDishesReturn;
            factor *= 1f - RoadTuning.UpgradeEffect[(int)Upgrade.DishRack] * UpgradeLevel(Upgrade.DishRack);
            return Mathf.Max(0.1f, factor);
        }

        /// <summary>How fast cooked food burns (or a mix over-mixes): above 1 = sooner.</summary>
        internal static float BurnSpeed()
        {
            if (!RoadMode.LevelActive) return 1f;
            float burnTime = Mathf.Pow(RoadTuning.BurnTimePerHeat, Heat());
            if (Has(Twist.HotPans)) burnTime *= RoadTuning.HotPansBurnTime;
            burnTime *= 1f + RoadTuning.UpgradeEffect[(int)Upgrade.CastIron] * UpgradeLevel(Upgrade.CastIron);
            return 1f / Mathf.Max(0.05f, burnTime);
        }

        /// <summary>
        /// Points an expired order costs on top of the game's own loss: 2% of the target per Heat,
        /// and with Harsh critic the whole cost (game's + Heat's) doubled.
        /// </summary>
        internal static int ExpiryExtra(int target)
        {
            if (!RoadMode.LevelActive) return 0;
            int heatExtra = Mathf.RoundToInt(Mathf.Max(0, target) * RoadTuning.ExpiryPerHeat * Heat());
            if (!Has(Twist.HarshCritic)) return heatExtra;
            int loss = GameLoss();
            return Mathf.RoundToInt((loss + heatExtra) * RoadTuning.HarshCriticExpiry) - loss;
        }

        /// <summary>A delivery's tip x this (Silent pass: none; Herbs boost: +5%).</summary>
        internal static float TipFactor()
        {
            if (!RoadMode.LevelActive) return 1f;
            if (Has(Twist.SilentPass)) return 0f;
            List<int> boosts = RoadMode.Level.boosts;
            return boosts != null && boosts.Contains((int)Crop.Herbs) ? 1f + RoadTuning.HerbsTipBonus : 1f;
        }

        /// <summary>Points a wrong dish at the pass costs (No second plates), else 0.</summary>
        internal static int WrongDishPenalty()
        {
            return RoadMode.LevelActive && Has(Twist.NoSecondPlates) ? RoadTuning.WrongDishPoints : 0;
        }

        /// <summary>
        /// Extra passive levels a loadout may hold on a Road level (the Big loadout upgrade). Read by
        /// SpecialCatalog.PassiveBudget on every machine, from the host's snapshot, so they all agree.
        /// </summary>
        internal static int ExtraPassiveBudget()
        {
            return UpgradeLevel(Upgrade.BigLoadout);
        }

        /// <summary>
        /// Folded into SkillManager.Multiplier on every machine: Dull knives and Whetstone on
        /// chopping, Tired legs and Good boots on running.
        /// </summary>
        internal static float SkillFactor(GameObject chef, Skill skill)
        {
            if (!RoadMode.LevelActive) return 1f;
            if (skill == Skill.Chopping)
            {
                float factor = Has(Twist.DullKnives) ? RoadTuning.DullKnivesChop : 1f;
                return factor * (1f + RoadTuning.UpgradeEffect[(int)Upgrade.Whetstone] * UpgradeLevel(Upgrade.Whetstone));
            }
            if (skill == Skill.Running)
            {
                float factor = Has(Twist.TiredLegs) ? RoadTuning.TiredLegsMove : 1f;
                return factor * (1f + RoadTuning.UpgradeEffect[(int)Upgrade.GoodBoots] * UpgradeLevel(Upgrade.GoodBoots));
            }
            return 1f;
        }

        /// <summary>Split duties: this chef may not use sinks (chef 1, or chef 2 while The Split has them swapped).</summary>
        internal static bool BlockSinks(GameObject chef)
        {
            int rank = SplitRank(chef);
            return rank >= 0 && rank == (Swapped() ? 1 : 0);
        }

        /// <summary>Split duties: this chef may not hand dishes in at the pass (chef 2, or chef 1 while swapped).</summary>
        internal static bool BlockPass(GameObject chef)
        {
            int rank = SplitRank(chef);
            return rank >= 0 && rank == (Swapped() ? 0 : 1);
        }

        // ---- helpers ------------------------------------------------------------------------------

        private static int Heat()
        {
            return Mathf.Clamp(RoadMode.Level.heat, 0, RoadTuning.MaxHeat);
        }

        // Upgrades are the Road profile's: Heat-only levels play without them.
        private static int UpgradeLevel(Upgrade upgrade)
        {
            if (!RoadMode.IsRoadLevel) return 0;
            RoadSave save = RoadSync.Save;
            int[] levels = save != null && save.profile != null ? save.profile.upgrades : null;
            int u = (int)upgrade;
            if (levels == null || u >= levels.Length) return 0;
            return Mathf.Clamp(levels[u], 0, RoadTuning.UpgradeMax[u]);
        }

        private static int GameLoss()
        {
            GameConfig config = GameUtils.GetGameConfig();
            return config != null ? Mathf.Max(0, config.RecipeTimeOutPointLoss) : 0;
        }

        /// <summary>
        /// 0 = chef 1, 1 = chef 2 by network entity ID (the same order on every machine), -1 = not
        /// barred (no Split duties, a third or fourth chef, or fewer than two chefs).
        /// </summary>
        private static int SplitRank(GameObject chef)
        {
            if (chef == null || !RoadMode.LevelActive) return -1;
            if (!Has(Twist.SplitDuties) && RoadMode.Level.boss != (int)Boss.Split) return -1;
            ChefState state = SpecialRuntime.StateOf(chef);
            if (state == null || state.Id == 0) return -1;
            int below = 0, chefs = 0;
            IList<ChefState> all = SpecialRuntime.Chefs;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Id == 0) continue;
                chefs++;
                if (all[i].Id < state.Id) below++;
            }
            return chefs >= 2 && below <= 1 ? below : -1;
        }

        // The host's round clock decides (RoadBosses); each machine's own LevelTime starts at a different moment.
        private static bool Swapped()
        {
            return RoadMode.Level.boss == (int)Boss.Split && RoadBosses.SplitSwapped;
        }
    }
}
