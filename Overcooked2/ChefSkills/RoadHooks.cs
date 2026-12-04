using System;
using System.Collections;
using System.Runtime.CompilerServices;
using UnityEngine;

// Chef's Road (its own mod, ChefsRoad.dll) reads Chef Skills' internals and sets the hooks below.
[assembly: InternalsVisibleTo("ChefsRoad")]

namespace ChefSkills
{
    /// <summary>
    /// The places Chef's Road plugs into Chef Skills. Each default leaves Chef Skills as it is, so
    /// without Chef's Road installed nothing changes; Chef's Road replaces them in its Awake.
    /// </summary>
    internal static class RoadHooks
    {
        /// <summary>A Chef's Road screen is over the kitchen (or the host is loading another one):
        /// the pause menu, emotes and skill HUD stay away, as for the skill screen.</summary>
        internal static Func<bool> ScreenOpen = delegate { return false; };

        /// <summary>Runs before the skill screen (the map, story and pre-level choices). It may throw;
        /// then <see cref="IntroFailed"/> runs and the level is played the normal way.</summary>
        internal static Func<IEnumerator> Intro = NoIntro;

        internal static Action IntroFailed = delegate { };

        /// <summary>A special this player may pick (Chef's Road unlocks each chef's own).</summary>
        internal static Func<PlayerInputLookup.Player, Special, bool> Allows = delegate { return true; };

        /// <summary>A loadout without the specials this player has not unlocked.</summary>
        internal static Func<PlayerInputLookup.Player, int[], int[]> Filter = delegate(PlayerInputLookup.Player p, int[] s) { return s; };

        /// <summary>A joining player's loadout under this level's rules (the host's, for remote builds).</summary>
        internal static Func<int[], int[]> TrimForLevel = delegate(int[] s) { return s; };

        /// <summary>A level knob on top of a skill's multiplier.</summary>
        internal static Func<GameObject, Skill, float> SkillFactor = delegate { return 1f; };

        /// <summary>Passive levels a loadout may hold over the base 3.</summary>
        internal static Func<int> ExtraPassiveBudget = delegate { return 0; };

        /// <summary>A special every chef counts as holding (Chef's Road relics).</summary>
        internal static Func<Special, bool> Grants = delegate { return false; };

        /// <summary>The crate has nothing left to give (Chef's Road short stock).</summary>
        internal static Func<GameObject, bool> CrateEmpty = delegate { return false; };

        /// <summary>A special took one item out of the crate.</summary>
        internal static Action<ServerPickupItemSpawner> CrateTaken = delegate { };

        private static IEnumerator NoIntro()
        {
            yield break;
        }
    }
}
