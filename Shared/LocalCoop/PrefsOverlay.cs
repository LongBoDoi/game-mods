using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GameMods.Shared
{
    // Shared by TastyChef LocalCoop and CookingSimulator RelayCoop (linked into both projects).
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
        private static ManualLogSource log;

        public static void Load(string file, ManualLogSource logTo)
        {
            log = logTo;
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
            catch (Exception e) { log.LogWarning("Could not read " + file + ": " + e.Message); }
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
                log.LogWarning("Could not save " + path + ": " + e.Message);
            }
        }

        private static string Encode(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? string.Empty));
        private static string Decode(string s) => Encoding.UTF8.GetString(Convert.FromBase64String(s));

        /// <summary>A guest-only value written by the mod itself (not through the patched PlayerPrefs.SetInt).</summary>
        public static void SetOwnInt(string key, int value) => Set(key, new Entry { Kind = Kind.Int, I = value });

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
