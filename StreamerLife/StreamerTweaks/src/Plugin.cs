using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace StreamerTweaks
{
    // Streamer Life Tweaks: an in-game panel (F1) with switchable tweaks.
    // - Instant bag <-> hand: no 2s progress bar when moving or swapping items between bag and hand.
    // - Instant pick-up: holding E picks an object up at once.
    // - No hack attacks: hackers never attack the player's PC.
    // - Easy bots: every Countar Strika bot is the Low level.
    // Every other timer in the game (PC boot, loading screens...) is left alone.
    // C# 5 only: build.cmd compiles with the csc.exe that ships with Windows.
    [BepInPlugin(Guid, "Streamer Life Tweaks", "1.0.1")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "manhl.streamerlife.tweaks";
        private const float Instant = 0.01f; // the game's own "instant" delay (save loading uses it)

        internal static ManualLogSource Log;
        internal static ConfigEntry<string> ToggleKey;
        internal static ConfigEntry<bool> InstantBag;
        internal static ConfigEntry<bool> InstantPickUp;
        internal static ConfigEntry<bool> NoHackAttacks;
        internal static ConfigEntry<bool> EasyBots;


        private void Awake()
        {
            Log = Logger;
            ToggleKey = Config.Bind("General", "ToggleKey", "F1",
                "Key that opens and closes the panel (Unity KeyCode name, e.g. F1, F2, Insert).");
            InstantBag = Config.Bind("Hand", "InstantBag", true,
                "Moving or swapping items between bag and hand happens at once, without the 2 second progress bar.");
            InstantPickUp = Config.Bind("Hand", "InstantPickUp", true,
                "Holding E picks an object up at once. A quick tap still does the object's own action.");
            NoHackAttacks = Config.Bind("Computer", "NoHackAttacks", true,
                "Hackers never attack the player's computer (no hack mini-game, no money or BTC lost).");
            EasyBots = Config.Bind("Computer", "EasyBots", true,
                "Countar Strika bots are all the easiest level: slow fire, short sight, little armor, low damage. Applies from the next round.");

            var h = Harmony.CreateAndPatchAll(typeof(Plugin), Guid);
            // 3 hold-E code paths in the current game. Any other count of 110s means a game update changed
            // them, and a 110 that is not the timer must not be touched: then the game keeps its own.
            var pickUp = new HarmonyMethod(typeof(Plugin), "PickUpEndCall");
            var holdE = new[] { AccessTools.Method(typeof(PlayerRay), "Update"), AccessTools.Method(typeof(PlayerRay), "CheckTriggerPoint") };
            int found = 0;
            foreach (var m in holdE)
                foreach (var i in PatchProcessor.GetOriginalInstructions(m))
                    if (IsPickUpEnd(i)) found++;
            if (found == 3) foreach (var m in holdE) h.Patch(m, null, null, pickUp);
            else Log.LogWarning("Pick-up timer: found " + found + " of 3 places, left the game's own (game updated?).");

            // Our own object rather than the plugin's, so the panel survives every scene load.
            var host = new GameObject("StreamerTweaks.UI");
            host.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(host);
            host.AddComponent<TweakUI>();
            Log.LogInfo("Streamer Life Tweaks loaded - press " + ToggleKey.Value + " in game for the panel.");
        }

        // ---- Bag <-> hand: a 2s wait behind a progress bar that locks the inventory ----

        // Bag -> hand. A delay of 1s or less already skips the progress bar in the original.
        [HarmonyPrefix, HarmonyPatch(typeof(PlayerRay), "HandItemAdded")]
        private static void Added(ref float _delay) { if (InstantBag.Value) _delay = Mathf.Min(_delay, Instant); }

        // Hand -> bag. The original always shows the bar; hide it again before it ever draws.
        [HarmonyPrefix, HarmonyPatch(typeof(PlayerRay), "HandItemExit")]
        private static void Exit(ref float delay) { if (InstantBag.Value) delay = Mathf.Min(delay, Instant); }

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerRay), "HandItemExit")]
        private static void ExitDone(PlayerRay __instance) { if (InstantBag.Value) __instance.handProgressBarObj.SetActive(false); }

        // Swap bag item with hand item: the original waits a hard-coded 2s, then exits and adds.
        // Exit plays the bag sound once; isLoading skips a second sound on the add.
        [HarmonyPrefix, HarmonyPatch(typeof(PlayerRay), "HandItemChange")]
        private static bool Change(PlayerRay __instance, Item _changeItem, Item _item)
        {
            if (!InstantBag.Value) return true;
            __instance.HandItemExit(_changeItem, Instant);
            __instance.HandItemAdded(_item, Instant, true);
            return false;
        }

        // ---- Hold E to pick up: the timer fills 10 -> 110; finishing at 10 keeps a quick tap (<= 9) a tap ----

        private static float PickUpEnd() { return InstantPickUp.Value ? 10f : 110f; }

        private static bool IsPickUpEnd(CodeInstruction i) { return i.opcode == OpCodes.Ldc_R4 && (float)i.operand == 110f; }

        private static IEnumerable<CodeInstruction> PickUpEndCall(IEnumerable<CodeInstruction> code)
        {
            MethodInfo end = AccessTools.Method(typeof(Plugin), "PickUpEnd");
            foreach (var i in code)
            {
                if (IsPickUpEnd(i))
                {
                    i.opcode = OpCodes.Call; // keeps the instruction's labels
                    i.operand = end;
                }
                yield return i;
            }
        }

        // ---- Hack attacks: every 500-700s at the PC, 10+ viruses open the hack mini-game; failing it costs money/BTC ----

        [HarmonyPrefix, HarmonyPatch(typeof(SendHackManager), "CheckHackIsAvaiable")]
        private static bool NoHack() { return !NoHackAttacks.Value; }

        // ---- Countar Strika bots: rank/tournament rolls mostly Pro/Ultimate (0.2s fire, 60m sight, 100 armor, 50% one-shot) ----

        // Every bot becomes Low, with the stats the original gives Low (SetBot's own values).
        // The level also sets the damage the player takes (CsPlayerMovement.HitPlayer reads it).
        [HarmonyPostfix, HarmonyPatch(typeof(CounterAi), "SetBot")]
        private static void EasyBot(CounterAi __instance)
        {
            if (!EasyBots.Value) return;
            __instance.botLevel = BotLevel.Low;
            __instance.distanceLimit = 25f;
            __instance.fireDelay = 1.5f;
            __instance.armor = Random.Range(0, 20);
        }

        // ---- While the panel is open: free cursor, still camera ----

        // CursorManager re-locks the cursor every frame when no game panel is open.
        [HarmonyPrefix, HarmonyPatch(typeof(CursorManager), "Update")]
        private static bool FreeCursor()
        {
            if (!TweakUI.Open) return true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(VHS.InputHandler), "GetCameraInput")]
        private static void StillCamera(VHS.InputHandler __instance)
        {
            if (!TweakUI.Open) return;
            __instance.cameraInputData.InputVectorX = 0f;
            __instance.cameraInputData.InputVectorY = 0f;
        }
    }
}
