using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using LastFrontier.Game;
using LastFrontier.Net;
using LastFrontier.UI;

[assembly: System.Reflection.AssemblyVersion("1.0.3.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.3.0")]

namespace LastFrontier
{
    /// <summary>
    /// The Last Frontier: a farming, foraging and restaurant campaign played in the level set
    /// "lastfrontier" (scenes named s_lf_*). Outside those scenes the mod does nothing. The host owns
    /// the campaign state (Core), sends it to the other players (Net) and saves it; the stations of
    /// the scene are vanilla stations given new rules by name (Game); the look is built at runtime (Art).
    /// </summary>
    [BepInPlugin(Id, "Last Frontier", Version)]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    // Loads after ChefCam when it is installed, so its views can be patched (chapter pans) and read (labels).
    [BepInDependency("com.manhl.overcooked2.chefcam", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("dev.gua.overcooked.diylevel", "0.10.0")]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.lastfrontier";
        public const string Version = "1.0.3";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;

        private static ConfigEntry<float> s_dayMinutes;
        private static ConfigEntry<bool> s_relaxedClock;
        private static ConfigEntry<bool> s_debug;
        private static readonly HashSet<string> s_failed = new HashSet<string>();

        /// <summary>Real minutes in one world day (config, 4..120).</summary>
        public static float DayMinutes
        {
            get
            {
                float value = s_dayMinutes != null ? s_dayMinutes.Value : 16f;
                if (float.IsNaN(value) || value < 4f) return 4f;
                return value > 120f ? 120f : value;
            }
        }

        /// <summary>Relaxed clock: days last 1.75 times longer.</summary>
        public static bool RelaxedClock { get { return s_relaxedClock != null && s_relaxedClock.Value; } }

        /// <summary>More detailed logs.</summary>
        public static bool Debug { get { return s_debug != null && s_debug.Value; } }

        private void Awake()
        {
            Log = Logger;
            string general = Lang.Key("General", "Chung");
            s_dayMinutes = Config.Bind(general, "DayMinutes", 16f,
                new ConfigDescription(Lang.T("Real minutes in one day of the campaign (4 to 120).",
                    "Một ngày trong chiến dịch dài bao nhiêu phút ngoài đời (4 đến 120)."), new AcceptableValueRange<float>(4f, 120f),
                    new ConfigurationManagerAttributes { DispName = Lang.T("Day length (minutes)", "Độ dài một ngày (phút)") }));
            s_relaxedClock = Config.Bind(general, "RelaxedClock", false,
                new ConfigDescription(Lang.T("Relaxed clock: each day lasts 1.75 times longer.",
                    "Đồng hồ thong thả: mỗi ngày dài gấp 1,75 lần."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("Relaxed clock", "Đồng hồ thong thả") }));
            s_debug = Config.Bind(general, "Debug", false,
                new ConfigDescription(Lang.T("Writes more details to the log.", "Ghi thêm chi tiết vào log."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("Detailed log", "Ghi log chi tiết") }));

            Harmony = new Harmony(Id);
            int total = 0, failed = 0;
            foreach (Type type in PatchTypes())
            {
                total++;
                try
                {
                    Harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception error)
                {
                    failed++;
                    Log.LogWarning("Không áp dụng được bản vá " + type.FullName + " (phần đó sẽ không hoạt động): " + error);
                }
            }
            Frontier.Hook();
            Log.LogInfo("Đã tải Last Frontier " + Version + " (" + (total - failed) + "/" + total + " bản vá).");
        }

        private static List<Type> PatchTypes()
        {
            var result = new List<Type>();
            Type[] types;
            try
            {
                types = typeof(Plugin).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException error)
            {
                types = error.Types;
                Log.LogWarning("Một số kiểu trong Last Frontier không tải được: " + error.Message);
            }
            foreach (Type type in types)
                if (type != null && type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0) result.Add(type);
            return result;
        }

        private void Update()
        {
            try
            {
                FrontierSync.Tick();
            }
            catch (Exception error)
            {
                Fail("FrontierSync.Tick", error);
            }
            try
            {
                Frontier.Update();
            }
            catch (Exception error)
            {
                Fail("Frontier.Update", error);
            }
        }

        private void OnApplicationQuit()
        {
            try
            {
                Frontier.Shutdown();
            }
            catch (Exception error)
            {
                Fail("Frontier.Quit", error);
            }
        }

        private void OnDestroy()
        {
            try
            {
                Frontier.Shutdown();
            }
            catch (Exception error)
            {
                Fail("Frontier.Destroy", error);
            }
            if (Harmony != null) Harmony.UnpatchSelf();
        }

        /// <summary>Logs an error once per name, so a failing per-frame part does not flood the log.</summary>
        public static void Fail(string name, Exception error)
        {
            if (name == null) name = "?";
            if (!s_failed.Add(name)) return;
            if (Log != null) Log.LogError("Last Frontier: lỗi ở " + name + " (chỉ ghi một lần): " + error);
        }

        /// <summary>A log line only when Debug is on.</summary>
        internal static void Verbose(string text)
        {
            if (Debug && Log != null) Log.LogInfo(text);
        }
    }

    /// <summary>MOD Settings (OC2ModSettings) reads these fields by name from a setting's tags.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
    }
}
