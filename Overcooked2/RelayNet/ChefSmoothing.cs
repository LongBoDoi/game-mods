using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace RelayNet
{
    /// <summary>
    /// The chef smoothing half of the SmoothStops setting, on an online client. Visual only: the
    /// host never reads where a client draws a chef, so nothing here can disagree with it.
    ///
    /// The other players' chefs: each position the host sends starts a straight glide from where
    /// the chef is drawn to the new spot (BasicLerp), and the game makes that glide last the send
    /// interval plus a fixed 0.1 s. The chef is then always drawn about 133 ms behind the newest
    /// position, 100 ms of it for nothing. Here the glide lasts the host's send interval (timed by
    /// the host's own send clock in the message, so late or bunched packets don't skew it) plus
    /// about three times the measured arrival jitter, so the next position normally arrives before
    /// the glide ends and the chef doesn't stall. It is never longer than the game's own. First
    /// position, parent changes and pauses still go through the game's code.
    ///
    /// Your own chef: when the game's correction gives up and teleports it (a wall between where
    /// you are and where the host says), the body still jumps at once, but the mesh slides over
    /// 0.3 s with the game's own, unused ChefLerp. Only for jumps of 5 cm to 2 m on the level,
    /// never for portals, respawns, falls or while standing on something that moves.
    /// </summary>
    internal static class ChefSmoothing
    {
        private const int WarmUp = 8;            // positions measured before the glide is shortened
        private const float MaxPad = 0.1f;       // the game's own pad: never glide longer than it does
        private const float MinJumpSqr = 0.0025f; // 5 cm
        private const float MaxJumpSqr = 4f;      // 2 m
        private const float MaxRise = 0.25f;

        private static readonly FieldInfo LerpTimeField = AccessTools.Field(typeof(BasicLerp), "m_fLerpTime");
        private static readonly FieldInfo LerperField = AccessTools.Field(typeof(ClientWorldObjectSynchroniser), "m_Lerper");
        private static readonly FieldInfo ChefLerpField = AccessTools.Field(typeof(ClientChefSynchroniser), "m_ChefLerp");
        private static readonly FieldInfo LerpTimerField = AccessTools.Field(typeof(ChefLerp), "m_LerpTimer");

        private sealed class Remote
        {
            public ClientChefSynchroniser Sync;
            public float LastSent, LastArrived, Interval, Jitter;
            public int Samples;
        }

        // BasicLerp (instance ID) of a remote chef -> its timing.
        private static readonly Dictionary<int, Remote> remotes = new Dictionary<int, Remote>();

        private static ChefLerp pendingLerp;
        private static Vector3 pendingFrom;

        // The host builds client synchronisers too (its loopback client gets every update), so
        // without this the host's own copy of a client's chef would glide differently.
        private static Func<bool> isInSession, isHost;

        private static bool OnlineClient
        {
            get { return Plugin.SmoothStops.Value && isInSession() && !isHost(); }
        }

        internal static void Patch(Harmony harmony)
        {
            Type status = AccessTools.TypeByName("ConnectionStatus");
            MethodInfo inSession = status == null ? null : AccessTools.Method(status, "IsInSession");
            MethodInfo host = status == null ? null : AccessTools.Method(status, "IsHost");
            if (inSession == null) throw new MissingMethodException("ConnectionStatus.IsInSession");
            if (host == null) throw new MissingMethodException("ConnectionStatus.IsHost");
            isInSession = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), inSession);
            isHost = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), host);
            if (LerpTimeField == null) throw new MissingFieldException("BasicLerp.m_fLerpTime");
            if (LerperField == null) throw new MissingFieldException("ClientWorldObjectSynchroniser.m_Lerper");
            if (ChefLerpField == null) throw new MissingFieldException("ClientChefSynchroniser.m_ChefLerp");
            if (LerpTimerField == null) throw new MissingFieldException("ChefLerp.m_LerpTimer");
            MethodInfo receive = AccessTools.Method(typeof(BasicLerp), "ReceiveServerUpdate");
            MethodInfo teleport = AccessTools.Method(typeof(PositionRecorder), "Teleport", new Type[] { typeof(Vector3), typeof(Transform) });
            if (receive == null) throw new MissingMethodException("BasicLerp.ReceiveServerUpdate");
            if (teleport == null) throw new MissingMethodException("PositionRecorder.Teleport");
            harmony.Patch(receive, postfix: new HarmonyMethod(typeof(ChefSmoothing), "AfterReceiveServerUpdate"));
            harmony.Patch(teleport, prefix: new HarmonyMethod(typeof(ChefSmoothing), "BeforeTeleport"),
                postfix: new HarmonyMethod(typeof(ChefSmoothing), "AfterTeleport"));
        }

        /// <summary>
        /// Overwrites the glide length the game just set, for the lerp a remote chef is drawn with
        /// (other objects with a BasicLerp are left alone). m_RemoteServerTime is the host's send
        /// time of this very message, stored just before the lerp is given the new position.
        /// </summary>
        private static void AfterReceiveServerUpdate(BasicLerp __instance)
        {
            if (!OnlineClient) return;
            int id = __instance.GetInstanceID();
            float now = Time.time;
            Remote r;
            if (!remotes.TryGetValue(id, out r))
            {
                ClientChefSynchroniser sync = __instance.GetComponent<ClientChefSynchroniser>();
                if (sync == null || !ReferenceEquals(LerperField.GetValue(sync), __instance)) return;
                r = new Remote();
                r.Sync = sync;
                r.LastSent = sync.m_RemoteServerTime;
                r.LastArrived = now;
                remotes[id] = r;
                return;
            }
            float sent = r.Sync.m_RemoteServerTime - r.LastSent;
            float arrived = now - r.LastArrived;
            r.LastSent = r.Sync.m_RemoteServerTime;
            r.LastArrived = now;
            // Out-of-order or repeated message, or a pause: measure from the next one.
            if (sent <= 0f || sent > 0.25f || arrived > 0.5f) return;
            r.Interval = r.Samples == 0 ? sent : r.Interval + (sent - r.Interval) * 0.1f;
            // How far arrivals stray from the send interval: network jitter, host send timing and
            // this client's frame steps together, as an average deviation (RFC 3550 style).
            r.Jitter += (Mathf.Abs(arrived - r.Interval) - r.Jitter) / 16f;
            if (++r.Samples < WarmUp) return;
            LerpTimeField.SetValue(__instance, r.Interval + Mathf.Min(3f * r.Jitter, MaxPad));
        }

        /// <summary>
        /// Notes where the mesh of your chef is drawn before the game's correction teleports the
        /// chef, if the jump is a small level one. Skipped while the mesh child isn't at its rest
        /// spot (unless our own slide is moving it), because ChefLerp ends by putting it at zero.
        /// </summary>
        private static void BeforeTeleport(PositionRecorder __instance, Vector3 newGlobalPosition, Transform currentParent)
        {
            pendingLerp = null;
            if (currentParent != null || !OnlineClient) return;
            Vector3 jump = newGlobalPosition - __instance.transform.position;
            float flat = jump.x * jump.x + jump.z * jump.z;
            if (flat < MinJumpSqr || flat > MaxJumpSqr || Mathf.Abs(jump.y) > MaxRise) return;
            ClientChefSynchroniser sync = __instance.GetComponent<ClientChefSynchroniser>();
            if (sync == null) return;
            ChefLerp lerp = ChefLerpField.GetValue(sync) as ChefLerp;
            if (lerp == null) return;
            Transform mesh = lerp.transform;
            if ((float)LerpTimerField.GetValue(lerp) <= 0f && mesh.localPosition.sqrMagnitude > 1e-6f) return;
            pendingLerp = lerp;
            pendingFrom = mesh.position;
        }

        /// <summary>The body has moved: put the mesh back where it was and let it slide after.</summary>
        private static void AfterTeleport()
        {
            if (pendingLerp == null) return;
            ChefLerp lerp = pendingLerp;
            pendingLerp = null;
            lerp.StartLerp(pendingFrom);
        }
    }
}
