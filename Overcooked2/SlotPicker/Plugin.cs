using System;
using System.Collections;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

namespace SlotPicker
{
    /// <summary>
    /// Slot Picker: when a kitchen has loaded, a CHOOSE YOUR SPOT screen lets each player move their
    /// chef to any of the level's starting spots (trading with whoever stands there) before the level
    /// starts. The game still hands out chefs by lobby place; this mod only moves the chefs and their
    /// respawn points (see Spots.cs), so colours, controls and network ownership are untouched.
    /// </summary>
    [BepInPlugin(Id, "Slot Picker", "1.2.1")]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.slotpicker";

        /// <summary>ChefSkills' plugin ID: its intro wrapper is wrapped again, so this screen runs first.</summary>
        internal const string ChefSkillsId = "com.manhl.overcooked2.chefskills";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind(Lang.Key("General", "Chung"), "Enabled", true,
                Lang.T("Shows the spot screen before each level.", "Hiện bảng chọn chỗ đứng trước mỗi màn."));

            _harmony = new Harmony(Id);
            try
            {
                _harmony.PatchAll(typeof(Plugin).Assembly);
                ClientKitchenLoader.OnChefsSetupComplete += KeepSpares;
                Log.LogInfo("Đã tải Slot Picker: mỗi màn sẽ hiện màn chọn chỗ đứng trước khi bắt đầu.");
            }
            catch (Exception error)
            {
                _harmony.UnpatchSelf();
                Log.LogError("Không thể bật Slot Picker: " + error);
            }
        }

        private void Update()
        {
            SlotSync.Tick();
            Resync.Tick();
            Spares.Tick();
        }

        /// <summary>The game's step between giving players their chefs and destroying the rest.</summary>
        private static void KeepSpares()
        {
            try
            {
                Spares.Keep();
            }
            catch (Exception error)
            {
                Log.LogError("Không giữ được các đầu bếp không ai chơi: " + error);
            }
        }

        private void OnDestroy()
        {
            ClientKitchenLoader.OnChefsSetupComplete -= KeepSpares;
            if (_harmony != null) _harmony.UnpatchSelf();
        }
    }

    /// <summary>
    /// Records every starting spot just before the game destroys the chefs nobody plays and
    /// renumbers the rest (see <see cref="Spots.Record"/>).
    /// </summary>
    [HarmonyPatch(typeof(ClientKitchenLoader), "AssignChefOwnershipFromNetwork")]
    internal static class RecordSpotsPatch
    {
        private static void Prefix(ClientKitchenLoader __instance)
        {
            try
            {
                Spots.Record(__instance);
            }
            catch (Exception error)
            {
                Spots.Forget();
                Plugin.Log.LogError("Không ghi lại được các chỗ đứng của màn này: " + error);
            }
        }
    }

    /// <summary>
    /// Shows the spot screen as the first step of the level intro, before ChefSkills' screen when
    /// that is installed: both wrap the enumerator <c>Run</c> returns, and this postfix runs after
    /// ChefSkills', so it wraps ChefSkills' wrapper and its screen comes first.
    /// </summary>
    [HarmonyPatch(typeof(LevelIntroFlowroutine), "Run")]
    internal static class LevelIntroPatch
    {
        [HarmonyAfter(Plugin.ChefSkillsId)]
        private static void Postfix(ref IEnumerator __result)
        {
            __result = SlotScreen.Wrap(__result);
        }
    }

    /// <summary>
    /// While the spot screen is open the pause menu doesn't open; a Start / Esc press then is thrown
    /// away, so it doesn't open the menu the moment the screen closes either.
    /// </summary>
    [HarmonyPatch(typeof(PauseMenuManager), "UpdateWhileClosed")]
    internal static class SpotScreenPausePatch
    {
        private static readonly FieldInfo StartButtonsField =
            AccessTools.Field(typeof(PauseMenuManager), "m_startButtons");

        private static bool Prefix(PauseMenuManager __instance)
        {
            if (!SlotScreen.IsOpen) return true;
            ILogicalButton[] buttons = StartButtonsField != null ? StartButtonsField.GetValue(__instance) as ILogicalButton[] : null;
            if (buttons != null)
                foreach (ILogicalButton button in buttons)
                    if (button != null) button.JustPressed();
            return false;
        }
    }

    /// <summary>No emote wheel opens while the spot screen is open.</summary>
    [HarmonyPatch(typeof(EmoteWheel), "CanShow")]
    internal static class SpotScreenEmotePatch
    {
        private static void Postfix(ref bool __result)
        {
            if (SlotScreen.IsOpen) __result = false;
        }
    }
}
