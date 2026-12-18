using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace ChefBots
{
    /// <summary>
    /// Chef Bots: when you play a kitchen alone (or with fewer than four players on this PC, offline), up to three
    /// computer chefs join you. They read the tickets, fetch, chop, cook, mix, plate and serve in ticket order, wash
    /// plates, put out fires and keep out of your way, all through the chefs' own controls (<see cref="Bot"/>, planned
    /// by <see cref="Brain"/>). The level plays by the rules for the whole team (<see cref="Team"/>).
    /// </summary>
    [BepInPlugin(Id, "Chef Bots", Version)]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefbots";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<int> Bots;
        private static readonly HashSet<string> s_failed = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            string general = Lang.Key("General", "Chung");
            Bots = Config.Bind(general, "Bots", 1, new ConfigDescription(
                Lang.T("How many computer chefs join you in a kitchen when you play alone or with fewer than four players on this PC (offline, co-op). 0 turns them off. A level with bots plays by the rules for that many players (order pace, star scores, chopping). Takes effect from the next level.",
                    "Số đầu bếp máy vào bếp cùng bạn khi chơi một mình hoặc dưới bốn người chung máy (chơi offline, chế độ hợp tác). 0 là tắt. Màn có đầu bếp máy chơi theo luật của chừng ấy người (nhịp ra món, điểm sao, tốc độ thái). Có hiệu lực từ màn sau."),
                new AcceptableValueRange<int>(0, 3),
                new ConfigurationManagerAttributes { DispName = Lang.T("Bot chefs", "Đầu bếp máy"), Order = 1 }));
            new Harmony(Id).PatchAll();
            SceneManager.activeSceneChanged += (from, to) => Team.Clear();
            Log.LogInfo("Đã tải Chef Bots: tối đa 3 đầu bếp máy nấu cùng bạn.");
        }

        private void Update()
        {
            Brain.Update();
        }

        /// <summary>Logs a failure once per place, so a broken level doesn't flood the log.</summary>
        internal static void Fail(string where, Exception error)
        {
            if (s_failed.Add(where)) Log.LogError("Lỗi ở " + where + ": " + error);
        }
    }

    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
        public Func<object, string> ObjToStr;
    }
}
