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
    /// it should be, the game stops pulling, and once a correction has teleported the chef it puts
    /// the chef straight onto the newest position the host sent, every physics step. That position
    /// is a round trip old: the host hadn't seen the stop yet. So the chef can jump back along its
    /// path, slide forward again as the host catches up, and end wherever the host stopped it. A
    /// button pressed in that moment uses the station behind. The faster the chef (Chef Skills'
    /// RUNNING) and the longer the round trip, the bigger the jump.
    ///
    /// This keeps the time-matched correction going after the stick is let go (ControlsMovingPlayer
    /// still says "moving") until the host has simulated past the moment of the stop and its chef
    /// stands still, or for 1 s at most. "Stands still" is the velocity the host sent with that
    /// same position: the game keeps a host velocity only for other players' chefs, so it is
    /// recorded here for your own. The chef stays where it stopped and only drifts gently onto the
    /// host's final spot. Only the client needs it.
    ///
    /// The same setting also smooths how chefs are drawn (ChefSmoothing): the other players'
    /// chefs about 80-100 ms fresher, and your own chef's correction teleports as a short slide.
    /// </summary>
    internal static class SmoothStops
    {
        private const float MaxHold = 1f;
        private const float StillSqr = 0.01f;   // host velocity under 0.1 m/s

        private static readonly FieldInfo StampField = AccessTools.Field(typeof(ClientChefSynchroniser), "m_ReceivedTimeStamp");

        // Chef synchroniser (instance ID) -> Time.time it was last moved by the stick.
        private static readonly Dictionary<int, float> lastMoved = new Dictionary<int, float>();

        // Chef synchroniser (instance ID) -> the host's velocity sent with your own chef's newest position.
        private static readonly Dictionary<int, Vector3> hostVelocity = new Dictionary<int, Vector3>();

        internal static void Patch(Harmony harmony)
        {
            if (StampField == null) throw new MissingFieldException("ClientChefSynchroniser.m_ReceivedTimeStamp");
            MethodInfo moving = AccessTools.Method(typeof(ClientChefSynchroniser), "ControlsMovingPlayer");
            MethodInfo receive = AccessTools.Method(typeof(ClientChefSynchroniser), "LocalChefReceiveData");
            if (moving == null) throw new MissingMethodException("ClientChefSynchroniser.ControlsMovingPlayer");
            if (receive == null) throw new MissingMethodException("ClientChefSynchroniser.LocalChefReceiveData");
            harmony.Patch(receive, postfix: new HarmonyMethod(typeof(SmoothStops), "AfterLocalChefReceiveData"));
            harmony.Patch(moving, postfix: new HarmonyMethod(typeof(SmoothStops), "AfterControlsMovingPlayer"));
            // Separate, so a game build without what ChefSmoothing needs still keeps the stop hold.
            try { ChefSmoothing.Patch(harmony); }
            catch (Exception error) { Plugin.Log.LogWarning("SmoothStops: phần làm mượt chef không dùng được với bản game này: " + error.Message); }
        }

        private static void AfterLocalChefReceiveData(ClientChefSynchroniser __instance, ChefPositionMessage dataReceived)
        {
            hostVelocity[__instance.GetInstanceID()] = dataReceived.Velocity;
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
        /// own input time, the same Time.time clock) and its chef stands still there. Only the
        /// level speed counts: a standing chef can keep a little vertical velocity from gravity.
        /// </summary>
        private static bool HostCaughtUp(ClientChefSynchroniser sync, float moved)
        {
            Vector3 v;
            return (float)StampField.GetValue(sync) > moved
                && hostVelocity.TryGetValue(sync.GetInstanceID(), out v) && v.x * v.x + v.z * v.z < StillSqr;
        }
    }
}
