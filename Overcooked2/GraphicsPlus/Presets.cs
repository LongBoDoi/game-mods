using System;
using System.Collections.Generic;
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
    /// Cancel drops it. Every setting is part of the presets but the master switch.
    /// </summary>
    internal static class Presets
    {
        /// <summary>The settings the presets set: every one but the master switch.</summary>
        private static ConfigEntryBase[] covered;

        /// <summary>Each setting's value in each preset: Super Low, Low, Medium, High, Highest.
        /// Super Low is the game's own look; High is every setting's default.</summary>
        private static object[][] table;

        internal const int HighestRow = 4;

        /// <summary>The settings the presets set, in table order (for the benchmark).</summary>
        internal static ConfigEntryBase[] Covered { get { return covered; } }

        /// <summary>Every covered setting's value in preset <paramref name="row"/>: 0 Super Low … 4 Highest.</summary>
        internal static object[] Row(int row) { return table[row]; }

        private static void Build()
        {
            var rows = new List<KeyValuePair<ConfigEntryBase, object[]>>();
            Action<ConfigEntryBase, object[]> row = (entry, values) => rows.Add(new KeyValuePair<ConfigEntryBase, object[]>(entry, values));
            //                                         Super Low                Low                       Medium                    High                        Highest
            row(Settings.Miniature,            Five(MiniatureMode.Off,      MiniatureMode.Off,        MiniatureMode.Light,      MiniatureMode.Light,        MiniatureMode.Light));
            row(Settings.KitchenLights,        Five(false,                  true,                     true,                     true,                       true));
            row(Settings.KitchenLightStrength, Five(1f,                     1f,                       1f,                       1f,                         1f));
            row(Settings.FilmLook,             Five(false,                  false,                    true,                     true,                       true));
            row(Settings.HeatHaze,             Five(false,                  false,                    true,                     true,                       true));
            row(Settings.Outlines,             Five(OutlineMode.Off,        OutlineMode.Off,          OutlineMode.Off,          OutlineMode.Off,            OutlineMode.Off));
            row(Settings.RichMaterials,        Five(false,                  false,                    true,                     true,                       true));
            row(Settings.LiveLamps,            Five(false,                  false,                    false,                    true,                       true));
            row(Settings.FloorReflections,     Five(0f,                     0f,                       0f,                       0.35f,                      0.5f));
            row(Settings.LightShafts,          Five(0f,                     0f,                       0f,                       0.5f,                       0.75f));
            row(Settings.RenderScale,          Five(1f,                     1f,                       1.25f,                    1.5f,                       2f));
            row(Settings.AntiAliasing,         Five(AntiAliasingMode.Game,  AntiAliasingMode.Fxaa,    AntiAliasingMode.Msaa2x,  AntiAliasingMode.Msaa4x,    AntiAliasingMode.Msaa8x));
            row(Settings.Shadows,              Five(ShadowMode.Game,        ShadowMode.Hard,          ShadowMode.Soft,          ShadowMode.Soft,            ShadowMode.Soft));
            row(Settings.ShadowResolution,     Five(ShadowRes.Game,         ShadowRes.Medium,         ShadowRes.High,           ShadowRes.VeryHigh,         ShadowRes.Ultra));
            row(Settings.ShadowCascades,       Five(ShadowCascadeMode.Game, ShadowCascadeMode.One,    ShadowCascadeMode.Two,    ShadowCascadeMode.Two,      ShadowCascadeMode.Four));
            row(Settings.ShadowDistance,       Five(0f,                     0f,                       0f,                       0f,                         0f));
            row(Settings.AmbientOcclusion,     Five(false,                  false,                    true,                     true,                       true));
            row(Settings.AoIntensity,          Five(1.25f,                  1.25f,                    1.25f,                    1.25f,                      1.25f));
            row(Settings.AoRadius,             Five(0.35f,                  0.35f,                    0.35f,                    0.35f,                      0.35f));
            row(Settings.AoSamples,            Five(AoQuality.Low,          AoQuality.Low,            AoQuality.Low,            AoQuality.Medium,           AoQuality.High));
            row(Settings.BetterAO,             Five(false,                  false,                    false,                    true,                       true));
            row(Settings.PixelLights,          Five(0,                      4,                        6,                        8,                          16));
            row(Settings.Anisotropic,          Five(AnisoMode.Game,         AnisoMode.X4,             AnisoMode.X8,             AnisoMode.X16,              AnisoMode.X16));
            row(Settings.LodBias,              Five(0f,                     1f,                       1.5f,                     2f,                         3f));
            row(Settings.FullResTextures,      Five(false,                  true,                     true,                     true,                       true));
            row(Settings.Bloom,                Five(false,                  false,                    false,                    false,                      false));
            row(Settings.BloomIntensity,       Five(0.3f,                   0.3f,                     0.3f,                     0.3f,                       0.3f));
            row(Settings.BloomThreshold,       Five(0.95f,                  0.95f,                    0.95f,                    0.95f,                      0.95f));
            row(Settings.Vignette,             Five(true,                   true,                     true,                     true,                       true));
            row(Settings.Saturation,           Five(1f,                     1f,                       1f,                       1f,                         1f));
            row(Settings.Contrast,             Five(1f,                     1f,                       1f,                       1f,                         1f));
            row(Settings.Brightness,           Five(0f,                     0f,                       0f,                       0f,                         0f));

            covered = new ConfigEntryBase[rows.Count];
            table = new object[5][];
            for (int p = 0; p < 5; p++) table[p] = new object[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                covered[i] = rows[i].Key;
                for (int p = 0; p < 5; p++) table[p][i] = rows[i].Value[p];
            }
        }

        private static object[] Five(object a, object b, object c, object d, object e) { return new[] { a, b, c, d, e }; }

        /// <summary>Every setting the presets don't cover, so a new one can't be forgotten: only
        /// the master switch and Quality itself.</summary>
        internal static IEnumerable<string> Uncovered()
        {
            foreach (Settings.Row row in Settings.Rows)
                if (Array.IndexOf(covered, row.Entry) < 0 && row.Entry != Settings.Enabled && row.Entry != Settings.Preset)
                    yield return row.Entry.Definition.ToString();
        }

        private static ConfigFile config;
        private static bool quiet;

        internal static void Init(ConfigFile file)
        {
            config = file;
            Build();
            foreach (string missing in Uncovered())
                Plugin.Log.LogWarning("Graphics Plus: " + missing + " has no Quality preset value.");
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
                    if (!Equals(covered[i].BoxedValue, table[row][i])) covered[i].BoxedValue = table[row][i];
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
