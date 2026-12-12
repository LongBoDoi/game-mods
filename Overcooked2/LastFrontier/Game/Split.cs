using System;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Net;

namespace LastFrontier.Game
{
    /// <summary>
    /// D1: players travel alone only when every PC in the room shows each of its players their own place, that is,
    /// runs ChefCam with its views on. Otherwise a road sign moves the whole team and the game's one camera follows it.
    /// </summary>
    internal static class Split
    {
        private static PropertyInfo s_value;
        private static object s_mode;
        private static bool s_looked;
        private static object s_enabled;
        private static PropertyInfo s_enabledValue;

        /// <summary>Every machine reads the same answer: its own ChefCam and the others' lobby values.</summary>
        internal static bool Allowed { get { return LocalChefCam() && FrontierNet.EveryoneChefCam(); } }

        /// <summary>ChefCam is installed here, switched on (its Enabled, when it has one) and its Mode is not Off
        /// (read by name: it is optional).</summary>
        internal static bool LocalChefCam()
        {
            try
            {
                if (!s_looked)
                {
                    s_looked = true;
                    Type plugin = AccessTools.TypeByName("ChefCam.Plugin");
                    FieldInfo mode = plugin != null ? AccessTools.Field(plugin, "Mode") : null;
                    s_mode = mode != null ? mode.GetValue(null) : null;   // ConfigEntry<ViewMode>, bound in ChefCam's Awake
                    s_value = s_mode != null ? s_mode.GetType().GetProperty("Value") : null;
                    FieldInfo enabled = plugin != null ? AccessTools.Field(plugin, "Enabled") : null;   // ConfigEntry<bool>; older ChefCams have none
                    s_enabled = enabled != null ? enabled.GetValue(null) : null;
                    s_enabledValue = s_enabled != null ? s_enabled.GetType().GetProperty("Value") : null;
                }
                if (s_enabledValue != null && !(bool)s_enabledValue.GetValue(s_enabled, null)) return false;
                object v = s_value != null ? s_value.GetValue(s_mode, null) : null;
                return v != null && v.ToString() != "Off";
            }
            catch (Exception e)
            {
                s_value = null;
                Plugin.Fail("Split.LocalChefCam", e);
                return false;
            }
        }
    }
}
