using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace GraphicsPlus
{
    /// <summary>
    /// One setting as a row of the game's own menus: a left/right selector (the game's
    /// <see cref="INameListOption"/>) stepping through a fixed list of values. Numbers get a short
    /// list of useful steps; a value set elsewhere (config file, MOD Settings) that is not in the
    /// list shows as the nearest step. Changes apply and are saved straight away.
    /// </summary>
    internal sealed class MenuChoice : INameListOption
    {
        internal readonly ConfigEntryBase Entry;
        /// <summary>The setting this one belongs to (it does nothing while that one is off), or null.</summary>
        internal MenuChoice Parent { get; private set; }
        private readonly string en;
        private readonly string vi;
        private readonly object[] values;
        private readonly Func<object, string> show;

        private MenuChoice(ConfigEntryBase entry, string en, string vi, object[] values, Func<object, string> show)
        {
            Entry = entry;
            this.en = en;
            this.vi = vi;
            this.values = values;
            this.show = show;
        }

        /// <summary>The values the row steps through, lowest first as listed.</summary>
        internal object[] Values { get { return values; } }

        /// <summary>The row for <paramref name="entry"/>, or null.</summary>
        internal static MenuChoice Of(ConfigEntryBase entry)
        {
            return All.Find(delegate(MenuChoice row) { return row.Entry == entry; });
        }

        /// <summary><paramref name="value"/> as the row shows it, in the language in use.</summary>
        internal string Display(object value) { return show(value); }

        /// <summary>The row's title in the language in use.</summary>
        internal string Title { get { return Lang.T(en, vi); } }

        public OptionsData.Categories Category { get { return OptionsData.Categories.Graphics; } }
        public string Label { get { return en; } }
        public void Commit() { }

        public string[] GetNames()
        {
            var names = new string[values.Length];
            for (int i = 0; i < values.Length; i++) names[i] = show(values[i]);
            return names;
        }

        public int GetOption()
        {
            object current = Entry.BoxedValue;
            int best = 0;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < values.Length; i++)
            {
                if (Equals(values[i], current)) return i;
                if (current is float || current is int)
                {
                    double distance = Math.Abs(Convert.ToDouble(values[i]) - Convert.ToDouble(current));
                    if (distance < bestDistance) { bestDistance = distance; best = i; }
                }
            }
            return best;
        }

        /// <summary>False while the parent setting is off: the row is greyed and can't be changed.</summary>
        internal bool Available { get { return Parent == null || IsOn(Parent.Entry.BoxedValue); } }

        private static bool IsOn(object value)
        {
            if (value is bool) return (bool)value;
            if (value is ShadowMode) return (ShadowMode)value != ShadowMode.Off;
            return true;
        }

        public void SetOption(int value)
        {
            if (!Available)
            {
                MenuRows.SyncAll();   // the row snaps back to its value
                return;
            }
            value = ((value % values.Length) + values.Length) % values.Length;
            if (!Equals(Entry.BoxedValue, values[value])) Entry.BoxedValue = values[value];
            MenuRows.SyncAll();
        }

        // ---- the rows ----------------------------------------------------------------------------

        private static List<MenuChoice> all;

        /// <summary>Every row, in menu order: the order MOD Settings lists them in (Settings.Bind,
        /// grouped by section there), without the Quality preset, which is the game's own Quality row.
        /// Built once the settings are bound.</summary>
        internal static List<MenuChoice> All
        {
            get
            {
                if (all == null) all = Build();
                return all;
            }
        }

        private static List<MenuChoice> Build()
        {
            var rows = new List<MenuChoice>();
            rows.Add(Toggle(Settings.Enabled, Lang.En("Enabled"), "Kích hoạt"));
            rows.Add(Number(Settings.RenderScale, Lang.En("Render Scale"), "Độ phân giải dựng",
                new[] { 1f, 1.25f, 1.5f, 1.75f, 2f, 2.5f, 3f },
                v => v == 1f ? Lang.T("Off", "Tắt") : v.ToString("0.##") + "x"));
            rows.Add(Enum(Settings.AntiAliasing, Lang.En("Anti-Aliasing"), "Khử răng cưa"));
            rows.Add(Toggle(Settings.FullResTextures, Lang.En("Full-Res Textures"), "Kết cấu đầy đủ"));
            rows.Add(Enum(Settings.Anisotropic, Lang.En("Texture Filtering"), "Lọc kết cấu"));
            rows.Add(Number(Settings.LodBias, Lang.En("Detail Distance"), "Tầm chi tiết",
                new[] { 0f, 1f, 1.5f, 2f, 3f, 4f },
                v => v == 0f ? Lang.T("Game", "Theo game") : v.ToString("0.#")));
            rows.Add(Enum(Settings.Shadows, Lang.En("Shadows"), "Bóng đổ"));
            rows.Add(Enum(Settings.ShadowResolution, Lang.En("Shadow Quality"), "Chất lượng bóng"));
            rows.Add(Enum(Settings.ShadowCascades, Lang.En("Shadow Cascades"), "Số tầng bóng"));
            rows.Add(Number(Settings.ShadowDistance, Lang.En("Shadow Distance"), "Tầm xa bóng",
                new[] { 0f, 10f, 15f, 20f, 30f, 40f, 60f, 80f, 100f, 150f },
                v => v == 0f ? Lang.T("Game", "Theo game") : Lang.F("{0} m", "{0} m", v.ToString("0"))));
            rows.Add(Toggle(Settings.AmbientOcclusion, Lang.En("Ambient Occlusion"), "Che khuất (AO)"));
            rows.Add(Toggle(Settings.BetterAO, Lang.En("Better AO"), "AO tốt hơn"));
            rows.Add(Number(Settings.AoIntensity, Lang.En("AO Strength"), "Độ đậm AO",
                new[] { 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f }, Plain));
            rows.Add(Enum(Settings.AoSamples, Lang.En("AO Quality"), "Chất lượng AO"));
            rows.Add(Number(Settings.AoRadius, Lang.En("AO Spread"), "Độ lan AO",
                new[] { 0.15f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f, 0.5f, 0.6f, 0.8f, 1f }, Plain));
            rows.Add(Whole(Settings.PixelLights, Lang.En("Pixel Lights"), "Đèn từng điểm ảnh",
                new[] { 0, 2, 4, 6, 8, 12, 16 },
                v => v == 0 ? Lang.T("Game", "Theo game") : v.ToString()));
            rows.Add(Toggle(Settings.LiveLamps, Lang.En("Live Lamps"), "Đèn sống động"));
            rows.Add(Toggle(Settings.RichMaterials, Lang.En("Rich Materials"), "Chất liệu phong phú"));
            rows.Add(Number(Settings.FloorReflections, Lang.En("Floor Reflections"), "Phản chiếu sàn",
                new[] { 0f, 0.2f, 0.35f, 0.5f, 0.75f, 1f }, v => v == 0f ? Lang.T("Off", "Tắt") : v.ToString("0.##")));
            rows.Add(Number(Settings.LightShafts, Lang.En("Light Shafts"), "Tia sáng",
                new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f }, v => v == 0f ? Lang.T("Off", "Tắt") : v.ToString("0.##")));
            rows.Add(Enum(Settings.Miniature, Lang.En("Miniature"), "Mô hình thu nhỏ"));
            rows.Add(Toggle(Settings.FilmLook, Lang.En("Film Look"), "Màu phim"));
            rows.Add(Toggle(Settings.KitchenLights, Lang.En("Kitchen Lights"), "Ánh sáng bếp"));
            rows.Add(Number(Settings.KitchenLightStrength, Lang.En("Kitchen Light Strength"), "Độ sáng bếp",
                new[] { 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f }, v => v.ToString("0.##") + "x"));
            rows.Add(Toggle(Settings.HeatHaze, Lang.En("Heat Haze"), "Hơi nóng"));
            rows.Add(Enum(Settings.Outlines, Lang.En("Ink Outlines"), "Viền mực"));
            rows.Add(Number(Settings.Brightness, Lang.En("Brightness"), "Độ sáng",
                Steps(-0.5f, 0.5f, 0.1f), v => (v > 0f ? "+" : "") + v.ToString("0.0")));
            rows.Add(Number(Settings.Contrast, Lang.En("Contrast"), "Độ tương phản",
                new[] { 0.8f, 0.85f, 0.9f, 0.95f, 1f, 1.05f, 1.1f, 1.15f, 1.2f, 1.3f }, Plain));
            rows.Add(Number(Settings.Saturation, Lang.En("Saturation"), "Độ bão hòa",
                Steps(0.5f, 1.5f, 0.1f), Plain));
            rows.Add(Toggle(Settings.Bloom, Lang.En("Bloom"), "Bloom"));
            rows.Add(Number(Settings.BloomIntensity, Lang.En("Bloom Strength"), "Độ mạnh Bloom",
                new[] { 0.1f, 0.2f, 0.3f, 0.5f, 0.75f, 1f, 1.5f, 2f }, Plain));
            rows.Add(Number(Settings.BloomThreshold, Lang.En("Bloom Threshold"), "Ngưỡng Bloom",
                new[] { 0.5f, 0.7f, 0.8f, 0.9f, 0.95f, 1f, 1.1f, 1.25f, 1.5f }, Plain));
            rows.Add(Toggle(Settings.Vignette, Lang.En("Vignette"), "Tối viền"));
            Belong(rows, Settings.KitchenLights, Settings.KitchenLightStrength);
            Belong(rows, Settings.AmbientOcclusion, Settings.BetterAO, Settings.AoIntensity, Settings.AoSamples, Settings.AoRadius);
            Belong(rows, Settings.Shadows, Settings.ShadowResolution, Settings.ShadowCascades, Settings.ShadowDistance);
            Belong(rows, Settings.Bloom, Settings.BloomIntensity, Settings.BloomThreshold);
            return rows;
        }

        /// <summary>Makes the <paramref name="children"/>'s rows belong to <paramref name="parent"/>'s.</summary>
        private static void Belong(List<MenuChoice> rows, ConfigEntryBase parent, params ConfigEntryBase[] children)
        {
            MenuChoice owner = rows.Find(delegate(MenuChoice row) { return row.Entry == parent; });
            foreach (MenuChoice row in rows)
                if (Array.IndexOf(children, row.Entry) >= 0) row.Parent = owner;
        }

        private static string Plain(float value) { return value.ToString("0.##"); }

        private static float[] Steps(float from, float to, float step)
        {
            var steps = new List<float>();
            for (int i = 0; from + i * step <= to + step / 2f; i++)
                steps.Add((float)Math.Round(from + i * step, 3));
            return steps.ToArray();
        }

        private static MenuChoice Toggle(ConfigEntry<bool> entry, string en, string vi)
        {
            return new MenuChoice(entry, en, vi, new object[] { false, true },
                v => (bool)v ? Lang.T("On", "Bật") : Lang.T("Off", "Tắt"));
        }

        private static MenuChoice Number(ConfigEntry<float> entry, string en, string vi, float[] steps, Func<float, string> show)
        {
            var values = new object[steps.Length];
            for (int i = 0; i < steps.Length; i++) values[i] = steps[i];
            return new MenuChoice(entry, en, vi, values, v => show((float)v));
        }

        private static MenuChoice Whole(ConfigEntry<int> entry, string en, string vi, int[] steps, Func<int, string> show)
        {
            var values = new object[steps.Length];
            for (int i = 0; i < steps.Length; i++) values[i] = steps[i];
            return new MenuChoice(entry, en, vi, values, v => show((int)v));
        }

        private static MenuChoice Enum<T>(ConfigEntry<T> entry, string en, string vi)
        {
            Array all = System.Enum.GetValues(typeof(T));
            var values = new object[all.Length];
            for (int i = 0; i < all.Length; i++) values[i] = all.GetValue(i);
            return new MenuChoice(entry, en, vi, values, Settings.EnumLabel);
        }

        // ---- undo for the pause menu's Cancel ------------------------------------------------------

        /// <summary>Every setting's value now, and the Quality in force (last), to put back with
        /// <see cref="Restore"/>.</summary>
        internal static object[] Snapshot()
        {
            var values = new object[All.Count + 1];
            for (int i = 0; i < All.Count; i++) values[i] = All[i].Entry.BoxedValue;
            values[All.Count] = Settings.Preset.Value;
            return values;
        }

        internal static bool Differs(object[] snapshot)
        {
            for (int i = 0; i < All.Count; i++)
                if (!Equals(All[i].Entry.BoxedValue, snapshot[i])) return true;
            return !Equals(Settings.Preset.Value, snapshot[All.Count]);
        }

        /// <summary>Puts the settings back as they were, Quality included: undoing a change by
        /// hand undoes the switch to Custom it made.</summary>
        internal static void Restore(object[] snapshot)
        {
            Presets.Quietly(delegate
            {
                for (int i = 0; i < All.Count; i++)
                    if (!Equals(All[i].Entry.BoxedValue, snapshot[i])) All[i].Entry.BoxedValue = snapshot[i];
                Settings.Preset.Value = (QualityPreset)snapshot[All.Count];
            });
            MenuRows.SyncAll();
        }
    }
}
