using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GameMods.Shared;
using HarmonyLib;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace LocalCoop
{
    // A guest copy must not touch Player 1's data, and must not look like Player 1 to the
    // game's room service:
    //   - saves and every other file under persistentDataPath go to
    //     <persistentDataPath>\LocalCoop\Player<n>\ (seeded once from Player 1's saves, so the
    //     guest's title screen looks like Player 1's and skips first-run screens);
    //   - PlayerPrefs reads fall through to Player 1's (language, keybinds, volume...), but writes
    //     land in an overlay file of the guest's own - including its window size;
    //   - Unity Services sign in with their own profile, so the room service sees a different
    //     player (it rejects a player joining their own room);
    //   - the display name gets " (P<n>)" so the players can be told apart;
    //   - Steam Input's native API is skipped: it would merge every controller into one.
    internal static class GuestIsolation
    {
        private static string s_realDataPath;
        private static string s_guestDataPath;
        private static bool s_quitting;
        private static float s_nextCheck;

        public static void Apply(Harmony harmony)
        {
            s_realDataPath = Application.persistentDataPath;
            s_guestDataPath = Path.Combine(Path.Combine(s_realDataPath, "LocalCoop"), "Player" + Coop.Player);
            Directory.CreateDirectory(s_guestDataPath);
            Seed();

            harmony.Patch(AccessTools.PropertyGetter(typeof(Application), nameof(Application.persistentDataPath)),
                postfix: new HarmonyMethod(typeof(GuestIsolation), nameof(DataPathPostfix)));

            PrefsOverlay.Load(Path.Combine(s_guestDataPath, "LocalCoop.prefs"), Plugin.Log);
            PrefsOverlay.Install(harmony);
            // Start windowed at the size Player 1 picked; GameSettings.Bootstrap reads these keys at boot.
            PrefsOverlay.SetOwnInt("tc_settings_fullscreen", (int)FullScreenMode.Windowed);
            if (WindowLayout.LaunchWidth > 0 && WindowLayout.LaunchHeight > 0)
            {
                PrefsOverlay.SetOwnInt("tc_settings_resolution_width", WindowLayout.LaunchWidth);
                PrefsOverlay.SetOwnInt("tc_settings_resolution_height", WindowLayout.LaunchHeight);
            }

            harmony.Patch(AccessTools.Method(typeof(UnityServices), nameof(UnityServices.InitializeAsync), Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(GuestIsolation), nameof(InitializeServicesPrefix)));

            harmony.Patch(AccessTools.Method(typeof(MultiplayerLobbySessionPresenter), nameof(MultiplayerLobbySessionPresenter.GetOrCreateLocalDisplayName)),
                postfix: new HarmonyMethod(typeof(GuestIsolation), nameof(DisplayNamePostfix)));

            // Rooms look a member's name up from Steam by the Steam id it publishes. Every window is
            // the same Steam account, so a guest publishes none and is shown by its own name.
            harmony.Patch(AccessTools.Method(typeof(UnityRestaurantMultiplayerSessionsGateway), "ApplySteamPlayerIdentity"),
                prefix: new HarmonyMethod(typeof(GuestIsolation), nameof(Skip)));

            harmony.Patch(AccessTools.Method(typeof(Steamworks.SteamInput), nameof(Steamworks.SteamInput.Init)),
                prefix: new HarmonyMethod(typeof(GuestIsolation), nameof(SteamInputInitPrefix)));

            Plugin.Log.LogInfo("Guest data folder: " + s_guestDataPath);
        }

        /// <summary>Copies Player 1's saves the first time this guest number runs.</summary>
        private static void Seed()
        {
            foreach (string folder in new[] { "Saves", "SkinPaintSkins", "BearPaintSkins" })
            {
                string from = Path.Combine(s_realDataPath, folder);
                string to = Path.Combine(s_guestDataPath, folder);
                if (!Directory.Exists(from) || Directory.Exists(to)) continue;
                try
                {
                    CopyDirectory(from, to);
                    Plugin.Log.LogInfo($"Copied Player 1's {folder} for this player.");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Could not copy {folder}: {e.Message}");
                }
            }
        }

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(from))
                CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)));
        }

        private static void DataPathPostfix(ref string __result)
        {
            if (s_guestDataPath != null) __result = s_guestDataPath;
        }

        private static bool InitializeServicesPrefix(ref Task __result)
        {
            // Profiles: letters, digits, '-' and '_', at most 30 characters.
            var options = new InitializationOptions().SetProfile("LocalCoopPlayer" + Coop.Player);
            __result = UnityServices.InitializeAsync(options);
            return false;
        }

        private static void DisplayNamePostfix(ref string __result)
        {
            if (string.IsNullOrEmpty(__result) || __result.StartsWith("__", StringComparison.Ordinal)) return;
            string suffix = " (P" + Coop.Player + ")";
            // The game caps names at 48 UTF-8 bytes.
            int budget = 48 - Encoding.UTF8.GetByteCount(suffix);
            var sb = new StringBuilder();
            var e = StringInfo.GetTextElementEnumerator(__result);
            int used = 0;
            while (e.MoveNext())
            {
                string element = e.GetTextElement();
                int bytes = Encoding.UTF8.GetByteCount(element);
                if (used + bytes > budget) break;
                sb.Append(element);
                used += bytes;
            }
            __result = sb.ToString().TrimEnd() + suffix;
        }

        private static bool Skip() => false;

        private static bool SteamInputInitPrefix(ref bool __result)
        {
            __result = false;
            return false;
        }

        /// <summary>Closes this guest when Player 1 asks, or when Player 1's game is gone.</summary>
        public static void Update()
        {
            PrefsOverlay.SaveIfDirty(false);
            if (s_quitting || Time.realtimeSinceStartup < s_nextCheck) return;
            s_nextCheck = Time.realtimeSinceStartup + 1f;

            string reason = null;
            if (!Coop.IsAlive(Coop.HostPid)) reason = "Player 1's game has closed";
            else if (File.Exists(Coop.FilePath("quit-" + Coop.Player))) reason = "Player 1 closed this window";
            if (reason == null) return;

            s_quitting = true;
            Coop.Delete("quit-" + Coop.Player);
            Plugin.Log.LogInfo(reason + "; quitting.");
            Flush();
            Application.Quit();
        }

        public static void Flush()
        {
            if (Coop.IsGuest) PrefsOverlay.SaveIfDirty(true);
        }
    }
}
