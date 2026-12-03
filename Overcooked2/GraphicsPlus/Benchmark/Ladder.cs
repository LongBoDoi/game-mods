using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace GraphicsPlus
{
    /// <summary>
    /// One set of settings the benchmark can test: a value for every setting the Quality presets
    /// cover (in <see cref="Presets.Covered"/> order) and the game's own Quality level.
    /// </summary>
    internal sealed class BenchStep
    {
        internal object[] Values;
        internal int GameLevel;
        /// <summary>The preset row (0 Super Low … 4 Highest) these settings are exactly, or -1.</summary>
        internal int Milestone = -1;
        /// <summary>The setting this step lowered from the one before, or null (a game level change).</summary>
        internal ConfigEntryBase Changed;

        /// <summary>What this step is, for the overlay: a preset's name, or the setting just lowered.</summary>
        internal string Label
        {
            get
            {
                if (Milestone >= 0) return Ladder.PresetName(Milestone);
                MenuChoice row = Changed != null ? MenuChoice.Of(Changed) : null;
                if (row != null)
                    return Lang.F("{0}: {1}", "{0}: {1}", row.Title, row.Display(Values[Array.IndexOf(Presets.Covered, Changed)]));
                return Lang.F("Game Quality: {0}", "Chất lượng game: {0}", Ladder.PresetName(GameLevel));
            }
        }
    }

    /// <summary>
    /// The benchmark's ladder: one-notch steps from the Highest preset down to Super Low, passing
    /// through every preset on the way, so a result that stops on a preset is exactly that preset.
    /// Between two presets the settings that cost the most frame time for the least visible
    /// difference are lowered first (the cost order in the README).
    /// </summary>
    internal static class Ladder
    {
        /// <summary>Most expensive first. Settings not listed come after, in table order.</summary>
        private static ConfigEntryBase[] CostOrder
        {
            get
            {
                return new ConfigEntryBase[]
                {
                    Settings.RenderScale, Settings.ShadowResolution, Settings.ShadowCascades, Settings.Shadows,
                    Settings.LightShafts, Settings.BetterAO, Settings.AoSamples, Settings.Miniature,
                    Settings.AntiAliasing, Settings.FloorReflections, Settings.FilmLook, Settings.KitchenLights,
                    Settings.PixelLights, Settings.RichMaterials, Settings.LiveLamps, Settings.AmbientOcclusion,
                    Settings.HeatHaze, Settings.Anisotropic, Settings.LodBias, Settings.FullResTextures,
                };
            }
        }

        /// <summary>Whether the benchmark tunes <paramref name="entry"/>: not the look-only settings
        /// (outlines, colour, bloom, vignette, light strength), which a Custom result leaves as the
        /// player set them.</summary>
        internal static bool Tuned(ConfigEntryBase entry)
        {
            return entry != Settings.Outlines && entry != Settings.Bloom && entry != Settings.BloomIntensity
                && entry != Settings.BloomThreshold && entry != Settings.Vignette && entry != Settings.Saturation
                && entry != Settings.Contrast && entry != Settings.Brightness && entry != Settings.KitchenLightStrength;
        }

        /// <summary>The game's Quality level each preset uses: Highest and High the top level,
        /// the others their own.</summary>
        internal static int GameLevelOf(int preset, int topLevel)
        {
            topLevel = Math.Min(topLevel, Presets.HighestRow - 1);
            return preset >= Presets.HighestRow - 1 ? topLevel : Math.Min(preset, topLevel);
        }

        /// <summary>The ladder, Highest first. <paramref name="topLevel"/> is the game's top
        /// Quality level (QualitySettings.names.Length - 1).</summary>
        internal static List<BenchStep> Build(int topLevel)
        {
            ConfigEntryBase[] covered = Presets.Covered;
            var order = new List<int>();
            foreach (ConfigEntryBase entry in CostOrder)
            {
                int i = Array.IndexOf(covered, entry);
                if (i >= 0 && !order.Contains(i)) order.Add(i);
            }
            for (int i = 0; i < covered.Length; i++) if (!order.Contains(i)) order.Add(i);

            var ladder = new List<BenchStep>();
            var values = (object[])Presets.Row(Presets.HighestRow).Clone();
            int level = GameLevelOf(Presets.HighestRow, topLevel);
            ladder.Add(new BenchStep { Values = (object[])values.Clone(), GameLevel = level, Milestone = Presets.HighestRow });

            for (int preset = Presets.HighestRow - 1; preset >= 0; preset--)
            {
                object[] target = Presets.Row(preset);
                foreach (int i in order)
                {
                    if (Equals(values[i], target[i])) continue;
                    foreach (object notch in Notches(covered[i], values[i], target[i]))
                    {
                        values[i] = notch;
                        ladder.Add(new BenchStep { Values = (object[])values.Clone(), GameLevel = level, Changed = covered[i] });
                    }
                }
                int targetLevel = GameLevelOf(preset, topLevel);
                if (targetLevel != level || ladder[ladder.Count - 1].Milestone >= 0)
                {
                    level = targetLevel;
                    ladder.Add(new BenchStep { Values = (object[])values.Clone(), GameLevel = level });
                }
                ladder[ladder.Count - 1].Milestone = preset;
            }
            return ladder;
        }

        /// <summary>The values from just below <paramref name="from"/> down to <paramref name="to"/>,
        /// one menu step at a time for numbers; a switch or a mode goes straight to its target.</summary>
        private static IEnumerable<object> Notches(ConfigEntryBase entry, object from, object to)
        {
            MenuChoice row = MenuChoice.Of(entry);
            if (row == null || !(from is float || from is int))
            {
                yield return to;
                yield break;
            }
            object[] steps = row.Values;
            int a = Nearest(steps, from), b = Nearest(steps, to);
            int dir = b < a ? -1 : 1;
            for (int i = a + dir; i != b; i += dir) yield return steps[i];
            yield return to;
        }

        private static int Nearest(object[] steps, object value)
        {
            int best = 0;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < steps.Length; i++)
            {
                double distance = Math.Abs(Convert.ToDouble(steps[i]) - Convert.ToDouble(value));
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        /// <summary>A preset's name as the Quality row shows it (the game's level names, then Highest).</summary>
        internal static string PresetName(int preset)
        {
            string[] names = QualityChoice.Instance.GetNames();
            // names: the game's levels, then Highest, then Custom.
            int levels = names.Length - 2;
            if (levels <= 0) return preset.ToString();
            if (preset >= Presets.HighestRow) return names[levels];
            return names[Math.Max(0, Math.Min(preset, levels - 1))];
        }
    }
}
