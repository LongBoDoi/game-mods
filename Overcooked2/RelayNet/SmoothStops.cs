using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace RelayNet
{
    /// <summary>
    /// The SmoothStops setting: on an online client, your chef no longer jumps when you stop.
    ///
    /// The game predicts your own chef's movement and pulls it towards the host's position,
    /// matched by time (ClientChefSynchroniser.RunCorrection, lag-compensated through the
    /// PositionRecorder). But as soon as the stick is let go and the chef is within 10 cm of where
    /// it should be, the game stops doing that and, every physics step, puts the chef straight onto
    /// the newest position the host sent. That position is a round trip old: the host hadn't seen
    /// the stop yet. So the chef jumps back along its path, slides forward again as the host
    /// catches up, and ends wherever the host stopped it. A button pressed in that moment uses the
    /// station behind. The faster the chef (Chef Skills' RUNNING) and the longer the round trip,
    /// the bigger the jump.
    ///
    /// This keeps the time-matched correction going after the stick is let go (ControlsMovingPlayer
    /// still says "moving") until the host has simulated past the moment of the stop and its chef
    /// stands still, or for 1 s at most. The chef stays where it stopped and only drifts gently
    /// onto the host's final spot. Only the client needs it.
    /// </summary>
    internal static class SmoothStops
    {
        private const float MaxHold = 1f;
        private const float StillSqr = 0.01f;   // host velocity under 0.1 m/s

        private static readonly FieldInfo StampField = AccessTools.Field(typeof(ClientChefSynchroniser), "m_ReceivedTimeStamp");

        // Chef synchroniser (instance ID) -> Time.time it was last moved by the stick.
        private static readonly Dictionary<int, float> lastMoved = new Dictionary<int, float>();

        internal static void Patch(Harmony harmony)
        {
            if (StampField == null) throw new MissingFieldException("ClientChefSynchroniser.m_ReceivedTimeStamp");
            harmony.Patch(AccessTools.Method(typeof(ClientChefSynchroniser), "ControlsMovingPlayer"),
                postfix: new HarmonyMethod(typeof(SmoothStops), "AfterControlsMovingPlayer"));
        }

        private static void AfterControlsMovingPlayer(ClientChefSynchroniser __instance, ref bool __result)
        {
            int id = __instance.GetInstanceID();
            float now = Time.time;
            if (__result)
            {
                lastMoved[id] = now;
                return;
            }
            float moved;
            if (!lastMoved.TryGetValue(id, out moved)) return;
            if (!Plugin.SmoothStops.Value || now - moved > MaxHold || HostCaughtUp(__instance, moved))
            {
                lastMoved.Remove(id);
                return;
            }
            __result = true;
        }

        /// <summary>
        /// The host's newest position comes from after the stop (its time stamp is the client's
        /// own input time, the same Time.time clock) and its chef stands still there.
        /// </summary>
        private static bool HostCaughtUp(ClientChefSynchroniser sync, float moved)
        {
            return (float)StampField.GetValue(sync) > moved && sync.GetServerVelocity().sqrMagnitude < StillSqr;
        }
    }
}
