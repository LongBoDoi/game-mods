using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CS.Settings;
using GameMods.Shared;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RelayCoop
{
    // A guest copy must not touch Player 1's data:
    //   - saves (and the co-op snapshot it loads) go to <Documents>\Wastelands-Interactive\CookingSim\LocalCoop\Player<n>\
    //     instead of Player 1's folder;
    //   - settings.ini (kept in the game folder, shared by every copy) is copied from Player 1's at every
    //     start into the guest's folder, set to a window at the size Player 1 picked, and only that copy
    //     is ever written;
    //   - PlayerPrefs (in the registry, shared too) read through to Player 1's - keybinds, glyph style -
    //     but the guest's writes land in a file of its own;
    //   - no Steam lobby, invites or rich presence (it is Player 1's Steam account), see LobbyModule.
    // It also closes when Player 1 asks, or when Player 1's game is gone.
    internal static class GuestIsolation
    {
        private static readonly HashSet<string> savedFolders = new HashSet<string>();   // created and logged once each
        private static string settingsFolder;  // settings.ini, PlayerPrefs, Unity log
        private static bool quitting;
        private static float nextCheck;

        public static string GuestFolder(string realBase, int player) =>
            Path.Combine(Path.Combine(realBase, "LocalCoop"), "Player" + player.ToString(CultureInfo.InvariantCulture));

        /// <summary>Where a guest keeps settings.ini, PlayerPrefs and its Unity log (the game keeps its own data under Documents).</summary>
        public static string SettingsFolder(int player) =>
            GuestFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "\\Wastelands-Interactive\\CookingSim", player);

        public static void Apply(Harmony harmony)
        {
            // Settings and PlayerPrefs are read before Game.Saves exists.
            settingsFolder = SettingsFolder(LocalCoop.Player);
            Directory.CreateDirectory(settingsFolder);
            PrefsOverlay.Load(Path.Combine(settingsFolder, "prefs.txt"), Log.Source);

            // Below BaseGameDataDirectory: the save list and SaveExists read these two directly.
            foreach (string p in new[] { nameof(Saves.PrimaryPath), nameof(Saves.SecondaryPath) })
                harmony.Patch(AccessTools.PropertyGetter(typeof(Saves), p), postfix: new HarmonyMethod(typeof(GuestIsolation), nameof(BaseDirPostfix)));
            harmony.Patch(AccessTools.Method(typeof(INI), nameof(INI.InitGlobal), new[] { typeof(string) }),
                prefix: new HarmonyMethod(typeof(GuestIsolation), nameof(InitGlobalPrefix)),
                postfix: new HarmonyMethod(typeof(GuestIsolation), nameof(InitGlobalPostfix)));
            // A guest window never has focus (the keyboard stays with Player 1); its uGUI must still take input.
            harmony.Patch(AccessTools.Method(typeof(EventSystem), "OnApplicationFocus"),
                prefix: new HarmonyMethod(typeof(GuestIsolation), nameof(FocusPrefix)));

            PrefsOverlay.Install(harmony);
            Log.Info($"Local co-op: Player {LocalCoop.Player}'s saves, settings and PlayerPrefs are kept apart from Player 1's.");
        }

        private static void BaseDirPostfix(ref string __result)
        {
            if (string.IsNullOrEmpty(__result)) return;
            string dir = GuestFolder(__result, LocalCoop.Player);
            if (savedFolders.Add(dir))
            {
                try { Directory.CreateDirectory(dir); } catch (Exception e) { Log.Warn($"Could not create {dir}: {e.Message}"); }
                Log.Info("Local co-op: this window's save folder is " + dir);
            }
            __result = dir;
        }

        private static string GuestSettingsPath() => Path.Combine(settingsFolder, "settings.ini");

        private static void InitGlobalPrefix(ref string path)
        {
            string mine = GuestSettingsPath();
            // Player 1's newest settings (language, sensitivity, FOV...) every start; never written back.
            try { if (File.Exists(path)) File.Copy(path, mine, true); }
            catch (Exception e) { Log.Warn("Local co-op: could not refresh this window's settings.ini from Player 1's: " + e.Message); }
            Log.Info($"Local co-op: settings from {path}, kept in {mine}");
            path = mine;   // always: this window must never write Player 1's file
        }

        private static void InitGlobalPostfix()
        {
            INI ini = INI.GlobalConfig;
            if (ini == null) return;
            // A window at the size Player 1 picked, on the main monitor (WindowLayout moves it to its place).
            ini.SetInt("video", QualityType.Fullscreen.ToString(), 0);
            if (WindowLayout.LaunchWidth > 0 && WindowLayout.LaunchHeight > 0)
                ini.Set("video", QualityType.Resolution.ToString(), $"{WindowLayout.LaunchWidth}x{WindowLayout.LaunchHeight}");
            ini.SetInt("video", "selectMonitor", 0);
            ini.SetInt("video", QualityType.VerticalSynchronization.ToString(), 0);
        }

        private static void FocusPrefix(ref bool hasFocus) => hasFocus = true;

        /// <summary>Closes this window when Player 1 asks, or when Player 1's game is gone.</summary>
        public static void Update()
        {
            PrefsOverlay.SaveIfDirty(false);
            if (quitting || Time.realtimeSinceStartup < nextCheck) return;
            nextCheck = Time.realtimeSinceStartup + 1f;

            string reason = null;
            if (!LocalCoop.IsAlive(LocalCoop.HostPid)) reason = "Player 1's game has closed";
            else if (File.Exists(LocalCoop.FilePath("quit-" + LocalCoop.Player))) reason = "Player 1 closed this window";
            if (reason == null) return;

            quitting = true;
            LocalCoop.Delete("quit-" + LocalCoop.Player);
            Log.Info($"Local co-op: {reason}; quitting.");
            Session.Leave(reason);
            Flush();
            Application.Quit();
        }

        public static void Flush()
        {
            if (LocalCoop.IsGuest) PrefsOverlay.SaveIfDirty(true);
        }
    }
}
