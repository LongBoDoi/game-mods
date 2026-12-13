using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace RelayNet
{
    /// <summary>
    /// Two changes on the host's side that no client has to understand, so mixed lobbies are fine.
    ///
    /// Chef positions at 60 Hz: the game sends the chefs' positions to the clients 30 times a
    /// second (ServerSynchronisationScheduler's fast list, which holds only chefs), so the host's
    /// chef a client draws is on average 17 ms older than it has to be, and a client without
    /// RelayNet smooths it over a longer interval too. While this PC hosts an online session (and
    /// RelayNet is on) that list goes out every 1/60 s instead. The game still sends a list at most
    /// once a frame, so a host under 60 fps simply sends every frame. Same unreliable message,
    /// just more often, and every client keeps the newest one. Idle chefs are sent too (the game
    /// sends any active chef), about 50 bytes per chef per client each time: a few KB/s more.
    ///
    /// Quiet input log: ServerInputReceiver writes "AheadMessageRecived" (and
    /// "MultiMessageRecived", "SHOULD BE IMPOSSIBLE") to the Unity log whenever a client's input
    /// arrives early next to the one before, which ordinary network jitter or a message read one
    /// frame late does many times a second. Each line costs the host a stack trace written to
    /// output_log and BepInEx's log, hitches that delay every message. Only those log calls are
    /// taken out; what the method does with the input is unchanged. They are only ever written on
    /// the host (the method handles the clients' input there).
    /// </summary>
    internal static class HostTweaks
    {
        private const float GameFastDelay = 1f / 30f;
        private const float FastDelay = 1f / 60f;

        private static readonly string[] QuietLines = { "AheadMessageRecived", "MultiMessageRecived", "SHOULD BE IMPOSSIBLE" };
        private static readonly FieldInfo FastListField = AccessTools.Field(typeof(ServerSynchronisationScheduler), "m_FastEntitiesList");
        private static readonly MethodInfo DebugLog = AccessTools.Method(typeof(Debug), "Log", new[] { typeof(object) });

        internal static void Patch(Harmony harmony)
        {
            if (FastListField == null) throw new MissingFieldException("ServerSynchronisationScheduler.m_FastEntitiesList");
            MethodInfo sync = AccessTools.Method(typeof(ServerSynchronisationScheduler), "SynchroniseList");
            if (sync == null) throw new MissingMethodException("ServerSynchronisationScheduler.SynchroniseList");
            MethodInfo input = AccessTools.Method(typeof(ServerInputReceiver), "InputServerMessageReceived");
            if (input == null) throw new MissingMethodException("ServerInputReceiver.InputServerMessageReceived");
            if (DebugLog == null) throw new MissingMethodException("Debug.Log(object)");
            harmony.Patch(input, transpiler: new HarmonyMethod(typeof(HostTweaks), "QuietInputLog"));
            harmony.Patch(sync, prefix: new HarmonyMethod(typeof(HostTweaks), "BeforeSynchroniseList"));
        }

        private static void BeforeSynchroniseList(ServerSynchronisationScheduler __instance, FastList<EntitySerialisationEntry> entities,
            ref float fFrameDelay, ref float fNextUpdate)
        {
            // Only the chefs' list at the game's 30 Hz ('Fast NetworkChefs' on, its default); the
            // 10 Hz list of everything else goes through the same method and stays as it is.
            if (entities == null || Mathf.Abs(fFrameDelay - GameFastDelay) > 0.001f) return;
            if (!Plugin.Enabled.Value || !Relay.SessionOpen) return;   // only runs on a host: SessionOpen = online host
            if (!ReferenceEquals(entities, FastListField.GetValue(__instance))) return;
            fFrameDelay = FastDelay;
            // A host under 60 fps adds more than it takes each frame; cap the backlog so it never
            // owes sends after a slow stretch or once this stops applying.
            if (fNextUpdate > 2f * FastDelay) fNextUpdate = 2f * FastDelay;
        }

        private static IEnumerable<CodeInstruction> QuietInputLog(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int removed = 0;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Ldstr || Array.IndexOf(QuietLines, code[i].operand as string) < 0) continue;
                if (code[i + 1].opcode != OpCodes.Call || !Equals(code[i + 1].operand, DebugLog)) continue;
                // Turned into nops in place, so a jump that lands on the ldstr still lands here.
                code[i].opcode = OpCodes.Nop; code[i].operand = null;
                code[i + 1].opcode = OpCodes.Nop; code[i + 1].operand = null;
                removed++;
            }
            if (removed == 0) Plugin.Log.LogWarning("HostTweaks: không thấy dòng log nhập liệu nào để bỏ (bản game khác?).");
            return code;
        }
    }
}
