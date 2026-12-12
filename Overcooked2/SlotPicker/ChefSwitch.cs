using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SlotPicker
{
    /// <summary>
    /// The game's chef selection for a player alone with two chefs (PlayerSwitchingManager). The spot screen
    /// moves it with its own switch, so whatever follows the selected chef (ChefCam's view, the game's
    /// single-player camera) follows the chef being moved. The game's own switch is refused while the
    /// kitchen is frozen and would leave its transition sparkle hanging there, so the selection is set
    /// directly, then announced the way the game does.
    /// </summary>
    internal static class ChefSwitch
    {
        private static readonly FieldInfo Sets = AccessTools.Field(typeof(PlayerSwitchingManager), "m_avatarSets");
        private static readonly FieldInfo Changed = AccessTools.Field(typeof(PlayerSwitchingManager), "AvatarSelectChangeCallback");
        private static readonly Type SetType = AccessTools.Inner(typeof(PlayerSwitchingManager), "AvatarSet");
        private static readonly FieldInfo Avatars = SetType != null ? AccessTools.Field(SetType, "Avatars") : null;
        private static readonly PropertyInfo Active = SetType != null ? AccessTools.Property(SetType, "ActiveAvatar") : null;

        /// <summary>The chef the game has selected for this player (null: none, or not a switching level).</summary>
        internal static GameObject Selected(PlayerInputLookup.Player player)
        {
            try
            {
                PlayerSwitchingManager manager = Manager();
                PlayerControls chef = manager != null ? manager.SelectedAvatar(player) : null;
                return chef != null ? chef.gameObject : null;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được đầu bếp đang chọn: " + error.Message);
                return null;
            }
        }

        /// <summary>Makes <paramref name="chef"/> the player's selected chef, if it is one of theirs.</summary>
        internal static void Select(PlayerInputLookup.Player player, GameObject chef)
        {
            if (chef == null || Sets == null || Avatars == null || Active == null) return;
            try
            {
                PlayerSwitchingManager manager = Manager();
                if (manager == null) return;
                var sets = Sets.GetValue(manager) as IDictionary;
                object set = sets != null && sets.Contains(player) ? sets[player] : null;
                var avatars = set != null ? Avatars.GetValue(set) as GameObject[] : null;
                int index = avatars != null ? Array.IndexOf(avatars, chef) : -1;
                if (index < 0 || (int)Active.GetValue(set, null) == index) return;
                Active.SetValue(set, index, null);   // hands the controls to it
                var callback = Changed != null ? Changed.GetValue(manager) as Delegate : null;
                if (callback != null) callback.DynamicInvoke(player, chef.GetComponent<PlayerControls>());
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đổi được đầu bếp đang chọn: " + error.Message);
            }
        }

        private static PlayerSwitchingManager Manager()
        {
            return GameUtils.RequestManager<PlayerSwitchingManager>();
        }
    }
}
