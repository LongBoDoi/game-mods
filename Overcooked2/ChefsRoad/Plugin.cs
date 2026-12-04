using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

using ChefSkills;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace ChefsRoad
{
    /// <summary>
    /// Chef's Road: a story campaign on top of Chef Skills (map, bosses, Reputation, each chef's own
    /// unlocks and the Pantry farm), and Heat, every level made harder. Picked on the main menu's
    /// Story tab (MODE row, see <see cref="StoryMenu"/>). Plugs into Chef Skills through its RoadHooks.
    /// </summary>
    [BepInPlugin(Id, "Chef's Road", "1.0.0")]
    // Needs Chef Skills 5.2.0's RoadHooks.
    [BepInDependency(ChefSkills.Plugin.Id, "5.2.0")]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefsroad";

        internal static ManualLogSource Log;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            RoadMode.Bind(Config);
            _harmony = new Harmony(Id);
            // Each patch on its own: one that doesn't fit this game version only turns its part off.
            int total = 0, failed = 0;
            foreach (Type type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                total++;
                try
                {
                    _harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception error)
                {
                    failed++;
                    Log.LogWarning("Không áp dụng được " + type.Name + ": " + error.Message);
                }
            }
            try
            {
                RoadSync.Init();
                RoadFlow.Init();
                RoadHooks.ScreenOpen = delegate { return RoadScreen.IsOpen || RoadScreen.Redirecting; };
                RoadHooks.Intro = RoadScreen.Intro;
                RoadHooks.IntroFailed = RoadScreen.IntroFailed;
                RoadHooks.Allows = RoadUnlocks.Allows;
                RoadHooks.Filter = RoadUnlocks.Filter;
                RoadHooks.TrimForLevel = RoadUnlocks.TrimForLevel;
                RoadHooks.SkillFactor = RoadKnobs.SkillFactor;
                RoadHooks.ExtraPassiveBudget = RoadKnobs.ExtraPassiveBudget;
                RoadHooks.Grants = RoadRelics.Grants;
                RoadHooks.CrateEmpty = delegate(GameObject crate)
                {
                    int left;
                    return RoadStock.Active && RoadStock.Left(crate, out left) && left <= 0;
                };
                RoadHooks.CrateTaken = RoadStock.Taken;
                Log.LogInfo("Đã tải Con đường đầu bếp (" + (total - failed) + "/" + total + " bản vá).");
            }
            catch (Exception error)
            {
                _harmony.UnpatchSelf();
                Log.LogError("Không thể bật Con đường đầu bếp: " + error);
            }
        }

        private void Update()
        {
            RoadSync.Tick();
            RoadNet.Poll();
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
        }
    }
}
