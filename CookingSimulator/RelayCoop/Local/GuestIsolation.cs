using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CS.Settings;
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
            PrefsOverlay.Load(Path.Combine(settingsFolder, "prefs.txt"));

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

    // PlayerPrefs for a guest: its own values first, Player 1's underneath, never written to.
    internal static class PrefsOverlay
    {
        private enum Kind { Int, Float, String, Deleted }

        private struct Entry
        {
            public Kind Kind;
            public int I;
            public float F;
            public string S;
        }

        private static readonly Dictionary<string, Entry> values = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static bool deletedAll, dirty;
        private static float lastSave;
        private static string path;

        public static void Load(string file)
        {
            if (path == file) return;
            path = file;
            if (!File.Exists(file)) return;
            try
            {
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string[] f = line.Split('\t');
                    if (f.Length == 1 && f[0] == "*") { deletedAll = true; continue; }
                    if (f.Length != 3) continue;
                    string key = Decode(f[1]);
                    switch (f[0])
                    {
                        case "i": values[key] = new Entry { Kind = Kind.Int, I = int.Parse(f[2], CultureInfo.InvariantCulture) }; break;
                        case "f": values[key] = new Entry { Kind = Kind.Float, F = float.Parse(f[2], CultureInfo.InvariantCulture) }; break;
                        case "s": values[key] = new Entry { Kind = Kind.String, S = Decode(f[2]) }; break;
                        case "d": values[key] = new Entry { Kind = Kind.Deleted }; break;
                    }
                }
            }
            catch (Exception e) { Log.Warn("Could not read " + file + ": " + e.Message); }
        }

        public static void SaveIfDirty(bool force)
        {
            if (!dirty || path == null) return;
            if (!force && Time.realtimeSinceStartup - lastSave < 2f) return;
            dirty = false;
            lastSave = Time.realtimeSinceStartup;
            var sb = new StringBuilder();
            if (deletedAll) sb.Append("*\n");
            foreach (var kv in values)
            {
                string key = Encode(kv.Key);
                switch (kv.Value.Kind)
                {
                    case Kind.Int: sb.Append("i\t").Append(key).Append('\t').Append(kv.Value.I.ToString(CultureInfo.InvariantCulture)).Append('\n'); break;
                    case Kind.Float: sb.Append("f\t").Append(key).Append('\t').Append(kv.Value.F.ToString("R", CultureInfo.InvariantCulture)).Append('\n'); break;
                    case Kind.String: sb.Append("s\t").Append(key).Append('\t').Append(Encode(kv.Value.S)).Append('\n'); break;
                    case Kind.Deleted: sb.Append("d\t").Append(key).Append("\t-\n"); break;
                }
            }
            try
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception e)
            {
                dirty = true;
                Log.Warn("Could not save " + path + ": " + e.Message);
            }
        }

        private static string Encode(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? string.Empty));
        private static string Decode(string s) => Encoding.UTF8.GetString(Convert.FromBase64String(s));

        private static void Set(string key, Entry entry)
        {
            if (key == null) return;
            values[key] = entry;
            dirty = true;
        }

        /// <summary>0: not in the overlay (ask Player 1's prefs); 1: found; -1: deleted here.</summary>
        private static int Find(string key, out Entry entry)
        {
            entry = default;
            if (key != null && values.TryGetValue(key, out entry)) return entry.Kind == Kind.Deleted ? -1 : 1;
            return deletedAll ? -1 : 0;
        }

        public static void Install(Harmony harmony)
        {
            var t = typeof(PlayerPrefs);
            void P(string name, Type[] args, string patch) =>
                harmony.Patch(AccessTools.Method(t, name, args), prefix: new HarmonyMethod(typeof(PrefsOverlay), patch));

            P(nameof(PlayerPrefs.SetInt), new[] { typeof(string), typeof(int) }, nameof(SetInt));
            P(nameof(PlayerPrefs.SetFloat), new[] { typeof(string), typeof(float) }, nameof(SetFloat));
            P(nameof(PlayerPrefs.SetString), new[] { typeof(string), typeof(string) }, nameof(SetString));
            P(nameof(PlayerPrefs.GetInt), new[] { typeof(string), typeof(int) }, nameof(GetInt));
            P(nameof(PlayerPrefs.GetInt), new[] { typeof(string) }, nameof(GetInt1));
            P(nameof(PlayerPrefs.GetFloat), new[] { typeof(string), typeof(float) }, nameof(GetFloat));
            P(nameof(PlayerPrefs.GetFloat), new[] { typeof(string) }, nameof(GetFloat1));
            P(nameof(PlayerPrefs.GetString), new[] { typeof(string), typeof(string) }, nameof(GetString));
            P(nameof(PlayerPrefs.GetString), new[] { typeof(string) }, nameof(GetString1));
            P(nameof(PlayerPrefs.HasKey), new[] { typeof(string) }, nameof(HasKey));
            P(nameof(PlayerPrefs.DeleteKey), new[] { typeof(string) }, nameof(DeleteKey));
            P(nameof(PlayerPrefs.DeleteAll), Type.EmptyTypes, nameof(DeleteAll));
            P(nameof(PlayerPrefs.Save), Type.EmptyTypes, nameof(Save));
        }

        private static bool SetInt(string key, int value) { Set(key, new Entry { Kind = Kind.Int, I = value }); return false; }
        private static bool SetFloat(string key, float value) { Set(key, new Entry { Kind = Kind.Float, F = value }); return false; }
        private static bool SetString(string key, string value) { Set(key, new Entry { Kind = Kind.String, S = value ?? string.Empty }); return false; }

        private static bool GetInt(string key, int defaultValue, ref int __result)
        {
            int found = Find(key, out Entry e);
            if (found == 0) return true;
            __result = found < 0 ? defaultValue : e.Kind == Kind.Int ? e.I : e.Kind == Kind.Float ? (int)e.F : defaultValue;
            return false;
        }

        private static bool GetInt1(string key, ref int __result) => GetInt(key, 0, ref __result);

        private static bool GetFloat(string key, float defaultValue, ref float __result)
        {
            int found = Find(key, out Entry e);
            if (found == 0) return true;
            __result = found < 0 ? defaultValue : e.Kind == Kind.Float ? e.F : e.Kind == Kind.Int ? e.I : defaultValue;
            return false;
        }

        private static bool GetFloat1(string key, ref float __result) => GetFloat(key, 0f, ref __result);

        private static bool GetString(string key, string defaultValue, ref string __result)
        {
            int found = Find(key, out Entry e);
            if (found == 0) return true;
            __result = found < 0 ? defaultValue : e.Kind == Kind.String ? e.S : defaultValue;
            return false;
        }

        private static bool GetString1(string key, ref string __result) => GetString(key, string.Empty, ref __result);

        private static bool HasKey(string key, ref bool __result)
        {
            int found = Find(key, out _);
            if (found == 0) return true;
            __result = found > 0;
            return false;
        }

        private static bool DeleteKey(string key) { Set(key, new Entry { Kind = Kind.Deleted }); return false; }

        private static bool DeleteAll()
        {
            values.Clear();
            deletedAll = true;
            dirty = true;
            return false;
        }

        private static bool Save() { SaveIfDirty(true); return false; }
    }
}
