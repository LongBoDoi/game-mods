using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.4.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.4.0.0")]

namespace ChefBots
{
    /// <summary>
    /// Chef Bots: computer chefs you add in the lobby, from an empty player slot (<see cref="Lobby"/>), offline or
    /// as the host of an online game. They read the tickets, fetch, chop, cook, mix, plate and serve in ticket
    /// order, wash plates, put out fires and keep out of your way, all through the chefs' own controls
    /// (<see cref="Bot"/>, planned by <see cref="Brain"/>). To the game each bot is a player (<see cref="Team"/>).
    /// </summary>
    [BepInPlugin(Id, "Chef Bots", Version)]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefbots";
        public const string Version = "1.4.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> OneChefAlone;
        private static readonly HashSet<string> s_failed = new HashSet<string>();

        private void Awake()
        {
            Log = Logger;
            OneChefAlone = Config.Bind(Lang.Key("General", "Chung"), "OneChefAlone", true,
                new ConfigDescription(Lang.T("A player alone in a kitchen gets one chef instead of the game's two (no switching between chefs) and chops as fast as a team. From the next level loaded.",
                    "Người chơi một mình trong bếp chỉ có một đầu bếp thay vì hai như trong game (không đổi qua lại giữa hai đầu bếp) và thái nhanh như khi chơi theo đội. Áp dụng từ màn tải tiếp theo."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("One chef when playing alone", "Một đầu bếp khi chơi một mình"), Order = 0 }));
            new Harmony(Id).PatchAll();
            SceneManager.activeSceneChanged += (from, to) =>
            {
                Team.Clear();
                Takeover.SceneChanged(to.name);
                try { Team.SceneChanged(to.name); }
                catch (Exception error) { Fail("SceneChanged", error); }
            };
            Log.LogInfo("Đã tải Chef Bots: thêm đầu bếp máy ở ô người chơi trống trong phòng chờ.");
        }

        private void Update()
        {
            Takeover.Update();
            Brain.Update();
        }

        private void LateUpdate()
        {
            Takeover.LateUpdate();
        }

        /// <summary>Logs a failure once per place, so a broken level doesn't flood the log.</summary>
        internal static void Fail(string where, Exception error)
        {
            if (s_failed.Add(where)) Log.LogError("Lỗi ở " + where + ": " + error);
        }
    }

    /// <summary>Read by name by MOD Settings and the Configuration Manager: the name a setting is
    /// shown by (TiengViet rewords it after a language switch), and its place in the list.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
    }
}
