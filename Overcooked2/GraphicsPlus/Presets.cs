using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>What sets the quality settings: the game's Quality level, the Highest preset (the
    /// game's top level plus more), or the player (Custom).</summary>
    internal enum QualityPreset { FollowGame, Highest, Custom }

    /// <summary>
    /// The quality settings follow the game's Quality option: each of its levels (Super Low, Low,
    /// Medium, High) has a preset, and the Quality row gets two more choices after them:
    /// <b>Highest</b> (the game's top level, and Graphics Plus's own top preset) and <b>Custom</b>
    /// (Graphics Plus's settings are left as the player set them). Changing one of those settings
    /// by hand anywhere (Advanced Graphics, the pause menu, MOD Settings, the config file) turns
    /// Quality to Custom.
    ///
    /// Like the game's own choices, a new Quality takes effect when Game Settings is saved, and
    /// Cancel drops it. The look settings (bloom, vignette, colour) and the master switch are not
    /// part of the presets and keep their values whatever Quality says.
    /// </summary>
    internal static class Presets
    {
        /// <summary>The settings the presets set, in the order of <see cref="Table"/>.</summary>
        private static ConfigEntryBase[] covered;

        /// <summary>One row per preset: Super Low, Low, Medium, High, Highest.</summary>
        private static readonly object[][] Table =
        {
            //          scale  anti-aliasing             shadows          resolution        cascades                 dist  AO     AO str  AO spread  AO quality       lights  filtering       detail  full-res
            new object[] { 1f,    AntiAliasingMode.Game,   ShadowMode.Game, ShadowRes.Game,     ShadowCascadeMode.Game, 0f,   false, 1.25f,  0.35f,     AoQuality.Low,    0,      AnisoMode.Game, 0f,     false },
            new object[] { 1f,    AntiAliasingMode.Fxaa,   ShadowMode.Hard, ShadowRes.Medium,   ShadowCascadeMode.One,  0f,   false, 1.25f,  0.35f,     AoQuality.Low,    4,      AnisoMode.X4,   1f,     true },
            new object[] { 1.25f, AntiAliasingMode.Msaa2x, ShadowMode.Soft, ShadowRes.High,     ShadowCascadeMode.Two,  0f,   true,  1.25f,  0.35f,     AoQuality.Low,    6,      AnisoMode.X8,   1.5f,   true },
            new object[] { 1.5f,  AntiAliasingMode.Msaa4x, ShadowMode.Soft, ShadowRes.VeryHigh, ShadowCascadeMode.Two,  0f,   true,  1.25f,  0.35f,     AoQuality.Medium, 8,      AnisoMode.X16,  2f,     true },
            new object[] { 2f,    AntiAliasingMode.Msaa8x, ShadowMode.Soft, ShadowRes.Ultra,    ShadowCascadeMode.Four, 0f,   true,  1.25f,  0.35f,     AoQuality.High,   16,     AnisoMode.X16,  3f,     true },
        };

        private const int HighestRow = 4;

        private static ConfigFile config;
        private static bool quiet;

        internal static void Init(ConfigFile file)
        {
            config = file;
            covered = new ConfigEntryBase[]
            {
                Settings.RenderScale, Settings.AntiAliasing, Settings.Shadows, Settings.ShadowResolution,
                Settings.ShadowCascades, Settings.ShadowDistance, Settings.AmbientOcclusion, Settings.AoIntensity,
                Settings.AoRadius, Settings.AoSamples, Settings.PixelLights, Settings.Anisotropic, Settings.LodBias,
                Settings.FullResTextures,
            };
            config.SettingChanged += OnSettingChanged;
            Apply();
        }

        internal static void Release()
        {
            if (config != null) config.SettingChanged -= OnSettingChanged;
        }

        private static void OnSettingChanged(object sender, SettingChangedEventArgs change)
        {
            if (quiet) return;
            try
            {
                if (change.ChangedSetting == Settings.Preset) { Apply(); MenuRows.SyncAll(); }
                else if (Array.IndexOf(covered, change.ChangedSetting) >= 0 && Settings.Preset.Value != QualityPreset.Custom)
                {
                    Quietly(delegate { Settings.Preset.Value = QualityPreset.Custom; });
                    QualityChoice.Instance.Discard();
                    MenuRows.SyncAll();
                }
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (quality): " + error); }
        }

        /// <summary>Sets the quality settings for the Quality in force (nothing for Custom).</summary>
        internal static void Apply()
        {
            int row;
            switch (Settings.Preset.Value)
            {
                case QualityPreset.Custom: return;
                case QualityPreset.Highest: row = HighestRow; break;
                default: row = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, HighestRow - 1); break;
            }
            Quietly(delegate
            {
                for (int i = 0; i < covered.Length; i++)
                    if (!Equals(covered[i].BoxedValue, Table[row][i])) covered[i].BoxedValue = Table[row][i];
            });
            MenuRows.SyncAll();
        }

        /// <summary>Runs <paramref name="change"/> without it counting as a change by hand, and
        /// saves the config file once at the end.</summary>
        internal static void Quietly(Action change)
        {
            bool wasQuiet = quiet;
            bool saveEach = config.SaveOnConfigSet;
            quiet = true;
            config.SaveOnConfigSet = false;
            try { change(); }
            finally
            {
                quiet = wasQuiet;
                config.SaveOnConfigSet = saveEach;
                if (saveEach) config.Save();
            }
        }

        // ---- the game's options being saved, reset or checked ----------------------------------------

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(OptionsData), "AddToSave"),
                postfix: new HarmonyMethod(typeof(Presets), "AfterSave"));
            harmony.Patch(AccessTools.Method(typeof(OptionsData), "LoadFromSave"),
                prefix: new HarmonyMethod(typeof(Presets), "BeforeLoad"),
                postfix: new HarmonyMethod(typeof(Presets), "AfterLoad"));
            harmony.Patch(AccessTools.Method(typeof(OptionsData), "AnyChangesToCommit"),
                postfix: new HarmonyMethod(typeof(Presets), "AfterCheck"));
        }

        /// <summary>Game Settings saved: a Quality chosen there takes effect.</summary>
        private static void AfterSave()
        {
            try
            {
                QualityChoice.Instance.Keep();
                Apply();
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (quality save): " + error); }
        }

        /// <summary>Game Settings cancelled (or the save loaded): a Quality chosen there is dropped.</summary>
        private static void BeforeLoad()
        {
            QualityChoice.Instance.Discard();
        }

        private static void AfterLoad()
        {
            try { Apply(); }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (quality load): " + error); }
        }

        /// <summary>Highest or Custom chosen and not saved yet counts as an unsaved change, so
        /// leaving Game Settings asks about it like any other.</summary>
        private static void AfterCheck(ref bool __result)
        {
            if (!__result && QualityChoice.Instance.Pending) __result = true;
        }
    }

    /// <summary>
    /// The game's Quality row, with Highest and Custom after the game's own levels. Stands in for the
    /// game's Quality option on that row; the game's levels still go through the game's option, so
    /// they are saved and applied as before.
    /// </summary>
    internal sealed class QualityChoice : INameListOption
    {
        internal static readonly QualityChoice Instance = new QualityChoice();

        private static readonly object QualityType = Enum.Parse(typeof(OptionsData.OptionType), "Quality");

        /// <summary>The choice made since the last save, as a row index; -1 = none.</summary>
        private int pending = -1;

        private static INameListOption Game
        {
            get
            {
                MetaGameProgress progress = GameUtils.GetMetaGameProgress();
                OptionsData options = progress != null ? progress.AccessOptionsData : null;
                return options != null ? options.GetOption((OptionsData.OptionType)QualityType) as INameListOption : null;
            }
        }

        private static int Levels
        {
            get
            {
                INameListOption game = Game;
                return game != null ? game.GetNames().Length : 4;
            }
        }

        public string Label { get { return "OptionType.Quality"; } }
        public OptionsData.Categories Category { get { INameListOption game = Game; return game != null ? game.Category : OptionsData.Categories.Graphics; } }
        public void Commit() { }

        public string[] GetNames()
        {
            INameListOption game = Game;
            string[] levels = game != null ? game.GetNames() : new string[0];
            var names = new string[levels.Length + 2];
            for (int i = 0; i < levels.Length; i++)
            {
                string text;
                names[i] = Localization.Get(levels[i], out text) && !string.IsNullOrEmpty(text) ? text : levels[i];
            }
            names[levels.Length] = Lang.T("Highest", "Cao nhất");
            names[levels.Length + 1] = Lang.T("Custom", "Tùy chỉnh");
            return names;
        }

        public int GetOption()
        {
            return pending >= 0 ? pending : Saved();
        }

        /// <summary>The row for the Quality in force.</summary>
        private int Saved()
        {
            switch (Settings.Preset.Value)
            {
                case QualityPreset.Highest: return Levels;
                case QualityPreset.Custom: return Levels + 1;
                default:
                    INameListOption game = Game;
                    return game != null ? game.GetOption() : 0;
            }
        }

        public void SetOption(int value)
        {
            int levels = Levels;
            value = ((value % (levels + 2)) + levels + 2) % (levels + 2);
            INameListOption game = Game;
            if (game != null)
            {
                if (value < levels) game.SetOption(value);
                else if (value == levels) game.SetOption(levels - 1);   // Highest: the game's top level
            }
            pending = value;
        }

        internal bool Pending { get { return pending >= 0 && pending != Saved(); } }

        /// <summary>Game Settings saved: the choice becomes the Quality in force.</summary>
        internal void Keep()
        {
            if (pending < 0) return;
            int levels = Levels;
            QualityPreset preset = pending < levels ? QualityPreset.FollowGame
                : pending == levels ? QualityPreset.Highest : QualityPreset.Custom;
            pending = -1;
            Presets.Quietly(delegate { Settings.Preset.Value = preset; });
        }

        internal void Discard() { pending = -1; }
    }
}
