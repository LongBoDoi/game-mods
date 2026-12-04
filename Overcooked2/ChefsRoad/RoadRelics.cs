using System.Collections.Generic;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Relics (ROAD_AND_FARM_PROPOSAL.md §4.6): team-wide copies of existing passives, held for the
    /// current chapter (<c>Save.run.relics</c>). No effect code of their own: ChefState.Has asks
    /// <see cref="Grants"/> first, so during a Road level every chef "has" the team's relics and
    /// the passives' own code does the rest, on every machine (the run is in the host's snapshot).
    /// </summary>
    internal static class RoadRelics
    {
        /// <summary>
        /// The passives that can be relics. Each is checked once per team, once per order or once
        /// per dish (by its placer), so a whole team "having" it never counts it twice.
        /// </summary>
        internal static readonly List<int> Whitelist = new List<int>
        {
            (int)Special.MaitreD,       // TeamHas: every order lives longer, a yes/no for the team
            (int)Special.SecondChance,  // TeamHas, recharge kept per team (SendTeamRecharge)
            (int)Special.ComboKeeper,   // TeamHas, recharge kept per team
            (int)Special.CloseEnough,   // TeamHas, recharge kept per team
            (int)Special.FortuneTeller, // TeamHas: one foretold order per team
            (int)Special.BountyHunter,  // TeamHas: one bounty per team
            (int)Special.GoldenHour,    // checked on the dish's placer: one dish, one x2
            (int)Special.Charmer,       // checked on the dish's placer: one dish, one +50%
            (int)Special.Clutch,        // checked on the dish's placer: one dish, one x1.5
        };

        // Pairs the catalog keeps out of one kitchen (the combo would never break): never offered together.
        private static readonly int[][] Exclusive =
        {
            new[] { (int)Special.SecondChance, (int)Special.ComboKeeper },
        };

        // ChefSkills' ChefState.Has asks this through RoadHooks.Grants: how relics take effect.
        /// <summary>The team holds this relic in the Road level being played (false outside Road levels).</summary>
        internal static bool Grants(Special special)
        {
            // ChefState.Has runs this many times a frame: the cheap checks first.
            if (!RoadMode.IsRoadLevel) return false;
            RoadSave save = RoadSync.Save;
            List<int> relics = save != null && save.run != null ? save.run.relics : null;
            if (relics == null || relics.Count == 0) return false;
            int s = (int)special;
            return relics.Contains(s) && Whitelist.Contains(s);
        }

        /// <summary>Up to <paramref name="count"/> different relics the team doesn't hold, at random (host).</summary>
        internal static List<int> Offer(int count)
        {
            RoadSave save = RoadSync.Save;
            List<int> held = save != null && save.run != null && save.run.relics != null ? save.run.relics : new List<int>();
            var pool = new List<int>();
            foreach (int relic in Whitelist)
                if (!held.Contains(relic) && !ClashesWith(relic, held)) pool.Add(relic);
            var offer = new List<int>();
            while (offer.Count < count && pool.Count > 0)
            {
                int i = Random.Range(0, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
                // Two halves of an exclusive pair would leave the team unable to keep both.
                for (int j = pool.Count - 1; j >= 0; j--)
                    if (ClashesWith(pool[j], offer)) pool.RemoveAt(j);
            }
            return offer;
        }

        private static bool ClashesWith(int relic, List<int> others)
        {
            foreach (int[] pair in Exclusive)
            {
                int other = pair[0] == relic ? pair[1] : pair[1] == relic ? pair[0] : 0;
                if (other != 0 && others.Contains(other)) return true;
            }
            return false;
        }
    }
}
