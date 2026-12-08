using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Game;
using UnityEngine;

namespace LastFrontier.UI
{
    /// <summary>
    /// The Use (chop/interact) press of a local chef, taken before the game acts on it.
    ///
    /// What the game does (ACS.il): each chef's <c>PlayerControls.ControlSchemeData.m_worksurfaceUseButton</c>
    /// is <c>PlayerInputLookup.GetButton(WorkstationInteract, player)</c> wrapped in a
    /// <c>GateLogicalButton</c> (closed while the chef is suppressed or a menu/dialog is open), so it
    /// follows the player's keyboard side, whole pad or half pad exactly as the game's own chopping does
    /// (ControlSchemeData ctor, :513058). That wrapper keeps its own press state: <c>JustPressed()</c>
    /// returns a press once and claims it until the button is seen up (LogicalButtonBase, :100448).
    /// <c>PlayerControls.Update</c> runs <c>ClientPlayerControlsImpl_Default.Update_Impl</c>, which reads
    /// <c>IsUseDown</c> and <c>IsUseJustPressed</c> and starts an interaction while Use is held
    /// (:516721, Update_Interact :516916). So a claim alone is not enough: the private
    /// <c>m_supressUse</c> is also set, which makes <c>IsUseDown</c> false until the game sees the
    /// release (IsUseJustReleased clears it) — the same thing the game's own ClearEvents does.
    ///
    /// The press is read before the game in two places: directly in <see cref="Pressed"/>, and in a
    /// prefix on <c>PlayerControls.Update</c> for chefs <see cref="Pressed"/> was asked about in the
    /// last frames (in range of a station), whichever runs first in a frame.
    /// </summary>
    public static class Use
    {
        private static readonly FieldInfo SuppressUse = AccessTools.Field(typeof(PlayerControls.ControlSchemeData), "m_supressUse");
        private static bool s_warned;

        private sealed class Watch
        {
            internal PlayerControls Controls;
            internal int Asked = -100;
            internal int Latched = -100;
        }

        private static readonly Dictionary<int, Watch> s_watched = new Dictionary<int, Watch>();

        /// <summary>True once when this local chef pressed Use (the press is claimed); seat = its PlayerInputLookup.Player.</summary>
        public static bool Pressed(GameObject chef, out int seat)
        {
            seat = -1;
            try
            {
                if (chef == null || !Frontier.Active) return false;
                PlayerControls controls = chef.GetComponent<PlayerControls>();
                if (controls == null) controls = chef.GetComponentInParent<PlayerControls>();
                PlayerIDProvider id = controls != null ? controls.GetComponent<PlayerIDProvider>() : null;
                if (id == null || !id.IsLocallyControlled()) return false;
                seat = (int)id.GetID();
                if (s_watched.Count > 16) Prune();
                Watch watch;
                if (!s_watched.TryGetValue(controls.GetInstanceID(), out watch))
                {
                    watch = new Watch { Controls = controls };
                    s_watched[controls.GetInstanceID()] = watch;
                }
                int frame = Time.frameCount;
                watch.Asked = frame;
                if (frame - watch.Latched <= 3)
                {
                    watch.Latched = -100;
                    return true;
                }
                return Claim(controls);
            }
            catch (Exception e)
            {
                Plugin.Fail("UI.Use.Pressed", e);
                return false;
            }
        }

        /// <summary>From the PlayerControls.Update prefix: take the press for a chef that is being watched.</summary>
        internal static void BeforeChefUpdate(PlayerControls controls)
        {
            Watch watch;
            if (controls == null || !s_watched.TryGetValue(controls.GetInstanceID(), out watch)) return;
            if (Time.frameCount - watch.Asked > 2) return;
            if (Claim(controls)) watch.Latched = Time.frameCount;
        }

        private static bool Claim(PlayerControls controls)
        {
            PlayerControls.ControlSchemeData scheme = controls.ControlScheme;
            if (scheme == null || scheme.m_worksurfaceUseButton == null) return false;
            if (!scheme.m_worksurfaceUseButton.JustPressed()) return false;
            if (SuppressUse != null) SuppressUse.SetValue(scheme, true);
            else if (!s_warned)
            {
                s_warned = true;
                Plugin.Log.LogWarning("Không tìm thấy PlayerControls.ControlSchemeData.m_supressUse: giữ nút Dùng có thể vẫn thao tác trạm bên cạnh.");
            }
            return true;
        }

        private static void Prune()
        {
            var gone = new List<int>();
            foreach (KeyValuePair<int, Watch> pair in s_watched)
                if (pair.Value.Controls == null || Time.frameCount - pair.Value.Asked > 600) gone.Add(pair.Key);
            for (int i = 0; i < gone.Count; i++) s_watched.Remove(gone[i]);
        }
    }

    [HarmonyPatch(typeof(PlayerControls), "Update")]
    internal static class UsePressPatch
    {
        private static void Prefix(PlayerControls __instance)
        {
            try
            {
                if (!Frontier.Active) return;
                Use.BeforeChefUpdate(__instance);
            }
            catch (Exception e)
            {
                Plugin.Fail("UI.Use.ChefUpdate", e);
            }
        }
    }
}
