using System;
using System.Collections.Generic;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Each chef's own pool of specials in Chef's Road (unlocks are per chef, not shared). A chef
    /// profile is keyed by voter key (RoadPlayers) and made the first time the host sees the player,
    /// with <see cref="RoadTuning.StartingPool"/>. While a Road level is set up, the picker and the
    /// loadout checks ask <see cref="Allows"/> / <see cref="Filter"/>; outside Road every special is
    /// allowed. Versus-only specials are never offered or unlocked here.
    /// </summary>
    internal static class RoadUnlocks
    {
        private static readonly Random s_rng = new Random();

        /// <summary>The pool filter is on: a Chef's Road level is set up (the skill screen and the level after it).</summary>
        internal static bool PoolActive
        {
            get { return RoadMode.IsRoadLevel && RoadMode.HostMode == RoadModeKind.Road && RoadMode.Available(); }
        }

        /// <summary>The chef profile of a voter key, or null.</summary>
        internal static ChefProfile Find(RoadSave save, string key)
        {
            if (save == null || save.profile == null || save.profile.chefs == null || string.IsNullOrEmpty(key)) return null;
            foreach (ChefProfile chef in save.profile.chefs)
                if (chef != null && chef.key == key) return chef;
            return null;
        }

        /// <summary>Index of a chef in <c>save.profile.chefs</c> (what BuyBook codes carry); -1 when none.</summary>
        internal static int IndexOf(RoadSave save, string key)
        {
            if (save == null || save.profile == null || save.profile.chefs == null) return -1;
            for (int i = 0; i < save.profile.chefs.Count; i++)
                if (save.profile.chefs[i] != null && save.profile.chefs[i].key == key) return i;
            return -1;
        }

        /// <summary>Host: the voter's chef profile, made with the starting pool if new; its name kept up to date.</summary>
        internal static ChefProfile Ensure(RoadSave save, string key, string name)
        {
            if (save == null || string.IsNullOrEmpty(key)) return null;
            ChefProfile chef = Find(save, key);
            if (chef == null)
            {
                chef = new ChefProfile { key = key, name = name ?? "" };
                foreach (int special in RoadTuning.StartingPool)
                    if (Offerable(special) && !chef.unlocked.Contains(special)) chef.unlocked.Add(special);
                save.profile.chefs.Add(chef);
                Plugin.Log.LogInfo("Con đường đầu bếp: hồ sơ đầu bếp mới " + key + " (" + name + ")");
            }
            else if (!string.IsNullOrEmpty(name) && chef.name != name)
            {
                chef.name = name;
            }
            return chef;
        }

        /// <summary>Host: a profile for every player of the session.</summary>
        internal static void EnsureAll(RoadSave save)
        {
            foreach (RoadVoter voter in RoadPlayers.All()) Ensure(save, voter.Key, voter.Name);
        }

        /// <summary>A special that exists and may be used in Road (not retired, not versus-only).</summary>
        internal static bool Offerable(int special)
        {
            if (special <= 0) return false;
            SpecialInfo info = SpecialCatalog.Info((Special)special);
            return info != null && !info.Versus;
        }

        internal static bool Has(ChefProfile chef, int special)
        {
            if (chef == null) return Array.IndexOf(RoadTuning.StartingPool, special) >= 0;
            return chef.unlocked != null && chef.unlocked.Contains(special);
        }

        /// <summary>Host: unlocks a special for a chef. False when it was already theirs or can't be used in Road.</summary>
        internal static bool Unlock(ChefProfile chef, int special)
        {
            if (chef == null || !Offerable(special) || chef.unlocked.Contains(special)) return false;
            chef.unlocked.Add(special);
            Plugin.Log.LogInfo("Con đường đầu bếp: " + chef.name + " mở khóa " + SpecialCatalog.EnglishNameOf((Special)special));
            return true;
        }

        /// <summary>
        /// May this machine's player on <paramref name="localPad"/> pick <paramref name="s"/>? Always
        /// true outside Road, for "none", and for a pad that isn't a local player here (another
        /// machine's chef: its own machine checks it with the same snapshot).
        /// </summary>
        internal static bool Allows(PlayerInputLookup.Player localPad, Special s)
        {
            if (s == Special.None || !PoolActive) return true;
            string key = RoadPlayers.KeyOf(localPad);
            if (key == null) return true;
            if (!Offerable((int)s)) return false;
            return Has(Find(RoadSync.Save, key), (int)s);
        }

        /// <summary>
        /// The loadout this player may take into the level: locked picks emptied (Road only), and the
        /// second active emptied when the level has One-trick (Road and Heat mode).
        /// </summary>
        internal static int[] Filter(PlayerInputLookup.Player localPad, int[] loadout)
        {
            if (loadout == null) return null;
            var kept = (int[])loadout.Clone();
            if (PoolActive)
                for (int i = 0; i < kept.Length; i++)
                    if (kept[i] != 0 && !Allows(localPad, (Special)kept[i])) kept[i] = 0;
            return TrimForLevel(kept);
        }

        /// <summary>
        /// The level's rule for any chef's loadout, this machine's or another's: the second active emptied
        /// when the level set up has One-trick. Read from the synced level, so every machine agrees.
        /// </summary>
        internal static int[] TrimForLevel(int[] loadout)
        {
            RoadLevel level = RoadMode.Level;
            int second = (int)SpecialSlot.Active2;
            if (loadout == null || !level.active || level.twists == null || !level.twists.Contains((int)Twist.OneTrick) ||
                second >= loadout.Length || loadout[second] == 0)
                return loadout;
            var kept = (int[])loadout.Clone();
            kept[second] = 0;
            return kept;
        }

        /// <summary>
        /// Up to <paramref name="count"/> random specials the chef has not unlocked, from a tier: 0 any;
        /// 1 level-1 passives and quirks; 2 level-2 passives and actives; 3 level-3 passives. When the
        /// tier is used up the offer comes from any tier; empty when the chef has everything.
        /// </summary>
        internal static List<int> Offer(ChefProfile chef, int count, int tier)
        {
            List<int> pool = Locked(chef, tier);
            if (pool.Count == 0 && tier != 0) pool = Locked(chef, 0);
            var offer = new List<int>();
            while (offer.Count < count && pool.Count > 0)
            {
                int pick = s_rng.Next(pool.Count);
                offer.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return offer;
        }

        /// <summary>Every special of a tier (see <see cref="Offer"/>) the chef hasn't unlocked.</summary>
        internal static List<int> Locked(ChefProfile chef, int tier)
        {
            var list = new List<int>();
            for (int n = 1; n <= SpecialCatalog.LastNumber; n++)
            {
                if (!Offerable(n) || Has(chef, n) || !InTier(SpecialCatalog.Info((Special)n), tier)) continue;
                list.Add(n);
            }
            return list;
        }

        private static bool InTier(SpecialInfo info, int tier)
        {
            switch (tier)
            {
                case 1: return (info.Kind == SpecialKind.Passive && info.Level <= 1) || info.Kind == SpecialKind.Quirk;
                case 2: return (info.Kind == SpecialKind.Passive && info.Level == 2) || info.Kind == SpecialKind.Active;
                case 3: return info.Kind == SpecialKind.Passive && info.Level >= 3;
                default: return true;
            }
        }
    }
}
