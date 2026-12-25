using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace UIFixes
{
    /// <summary>
    /// UI Fixes: repairs to how the game draws its UI in a kitchen. One file per fix.
    /// <see cref="UtensilSign"/>: what is in a pot, pan or mixer, and how far it is cooked, stays on its own tile.
    /// <see cref="HudRoom"/>: the orders, the coins and the clock hide no crate or counter.
    /// </summary>
    [BepInPlugin(Id, "UI Fixes", Version)]
    [BepInProcess("Overcooked2.exe")]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ChefCam, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.uifixes";
        internal const string ChefCam = "com.manhl.overcooked2.chefcam";
        public const string Version = "1.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> UtensilIcons, ClearHud;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            string general = Lang.Key("General", "Chung");
            UtensilIcons = Config.Bind(general, "UtensilIcons", true, new ConfigDescription(
                Lang.T("On: what is in a pot, pan or mixer, and its cooking bar, show on its own tile, so they hide no crate behind it. Off: the game's own icons and bars. Changes show straight away.",
                    "Bật: nguyên liệu trong nồi, chảo, máy trộn và thanh nấu hiện gọn trên ô của chính nó, không che thùng đồ phía sau. Tắt: biểu tượng và thanh nấu gốc của game. Đổi là thấy ngay."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("Ingredients stay on their pot", "Nguyên liệu nằm gọn trên nồi"), Order = 1 }));
            ClearHud = Config.Bind(general, "ClearHud", true, new ConfigDescription(
                Lang.T("On: the kitchen's camera makes room for the orders, the coins and the clock, so they hide no crate, counter or cooker. In some kitchens it goes a little further away for that. Off: the game's own camera. Changes show straight away.",
                    "Bật: camera chừa chỗ cho đơn món, tiền và đồng hồ để chúng không che thùng đồ, quầy hay bếp nấu. Ở vài màn, camera lùi ra xa hơn một chút. Tắt: camera gốc của game. Đổi là thấy ngay."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("HUD hides no stations", "HUD không che quầy bếp"), Order = 0 }));
            UtensilIcons.SettingChanged += (sender, args) => UtensilSign.Switch();
            harmony = new Harmony(Id);
            try
            {
                harmony.PatchAll(typeof(Plugin).Assembly);
                Log.LogInfo("UI Fixes " + Version + " ready.");
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("Patching failed; the game's UI is left as it is: " + e);
            }
        }

        private void OnDestroy()
        {
            harmony.UnpatchSelf();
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
