using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

namespace TiengViet
{
    /// <summary>The languages the row offers: English, Vietnamese, the game's Simplified and
    /// Traditional Chinese (named as in the game's <c>SupportedLanguages</c>), and GameDefault,
    /// which leaves the game on Steam's language and the mod out of the way, as if it were not
    /// installed. The config keeps the name, so the first three keep their places for configs
    /// written before the others.</summary>
    internal enum GameLanguage { English, Vietnamese, GameDefault, Chinese, ChineseTraditional }

    /// <summary>Title fonts with every Vietnamese letter: the game's own with the letters added
    /// (made on the player's PC), six built into the mod, one from Windows, or the game's own as
    /// it is (which lacks them).</summary>
    internal enum TitleFont { NaughtySquirrel, Coiny, Grandstander, Baloo2, Nunito, PaytoneOne, FiraSans, SegoeUI, GameFont }

    /// <summary>Read by name by MOD Settings and the Configuration Manager.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public Func<object, string> ObjToStr;
        public int? Order;
    }

    /// <summary>
    /// Tiếng Việt: plays Overcooked! 2 and every mod in this collection in Vietnamese.
    ///
    /// The game has no language menu on PC (it follows Steam's language), so this adds one: a
    /// LANGUAGE / NGÔN NGỮ row at the top of Settings → Game Settings (see <see cref="LanguageRow"/>),
    /// with English, Vietnamese, Simplified and Traditional Chinese, and Default (Steam). Chinese
    /// is the game's own table, chosen without changing Steam. While Vietnamese is chosen, every text the game looks up by tag comes from the bundled
    /// table (vi.tsv, see <see cref="Translations"/>), and the choice is published to the other
    /// mods through <see cref="Slot"/>, which each of them reads through its own Lang class. The
    /// change applies at once: text on screen is redrawn in the new language.
    ///
    /// The game's title font has no Vietnamese letters such as ạ, ả, ơ or ư, so a title that
    /// needs one is drawn in a font that has them: by default the game's own with the missing
    /// letters added (<see cref="HeaderFont"/>, <see cref="GameTitleFont"/>).
    /// </summary>
    [BepInPlugin(Id, "Tieng Viet", Version)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.tiengviet";
        public const string Version = "1.2.1";

        /// <summary>The AppDomain slot every mod in the collection reads: a code from <see cref="Codes"/>.</summary>
        internal const string Slot = "com.manhl.overcooked2.language";

        /// <summary>The language codes the mods read (the same list as each mod's Lang.Codes); any
        /// other language is shown in English.</summary>
        internal static readonly string[] Codes = { "en", "zh-CN", "zh-TW", "vi" };

        internal static ManualLogSource Log;
        internal static ConfigEntry<GameLanguage> Language;
        internal static ConfigEntry<TitleFont> Titles;

        internal static bool Vietnamese { get { return Language != null && Language.Value == GameLanguage.Vietnamese; } }

        /// <summary>"Default (Steam)": the game's own language and no changes from this mod, apart
        /// from the language row, so the player can switch back.</summary>
        internal static bool Off { get { return Language != null && Language.Value == GameLanguage.GameDefault; } }

        /// <summary>The game's language for a choice. Vietnamese is English underneath: a text the
        /// Vietnamese table lacks shows in English.</summary>
        internal static SupportedLanguages GameLanguageOf(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.Chinese: return SupportedLanguages.Chinese;
                case GameLanguage.ChineseTraditional: return SupportedLanguages.ChineseTraditional;
                default: return SupportedLanguages.English;
            }
        }

        /// <summary>The code of the language chosen, or null on Default (Steam).</summary>
        internal static string Code
        {
            get
            {
                if (Language == null || Off) return null;
                return Vietnamese ? "vi" : CodeOf(GameLanguageOf(Language.Value));
            }
        }

        /// <summary>The mods' code for a language of the game's: Chinese or English.</summary>
        internal static string CodeOf(SupportedLanguages language)
        {
            switch (language)
            {
                case SupportedLanguages.Chinese: return "zh-CN";
                case SupportedLanguages.ChineseTraditional: return "zh-TW";
                default: return "en";
            }
        }

        /// <summary>The language this collection's mods show: the one chosen, or on Default (Steam)
        /// the game's (Steam's) when it is Chinese, else English or Vietnamese, as they read it
        /// themselves when <see cref="Slot"/> is empty.</summary>
        internal static string ModsCode { get { return Off ? SteamLanguage.ModsCode : Code; } }

        internal static bool ModsVietnamese { get { return ModsCode == "vi"; } }

        /// <summary>The language the game's own text is in: as <see cref="ModsCode"/>, but never
        /// Vietnamese on Default (Steam), where the game has no Vietnamese.</summary>
        internal static string GameCode { get { return Off ? SteamLanguage.GameCode : Code; } }

        /// <summary>Other mods' own words stay as those mods wrote them: on Default (Steam), and in
        /// Chinese, which the few mods worded only in Chinese are written in.</summary>
        internal static bool OthersOwnWords
        {
            get
            {
                return Language == null || Off || Language.Value == GameLanguage.Chinese || Language.Value == GameLanguage.ChineseTraditional;
            }
        }

        /// <summary>How each choice reads in the language row and MOD Settings: each language in its
        /// own words, so a player can find theirs whatever is on screen.</summary>
        internal static string LanguageLabel(object value)
        {
            if (!(value is GameLanguage)) return Convert.ToString(value);
            switch ((GameLanguage)value)
            {
                case GameLanguage.English: return "English";
                case GameLanguage.Vietnamese: return "Tiếng Việt";
                case GameLanguage.Chinese: return "简体中文";
                case GameLanguage.ChineseTraditional: return "繁體中文";
                default: return Words.Pick(Words.Default, ModsCode);
            }
        }

        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            Language = Config.Bind("General", "Language", GameLanguage.GameDefault, new ConfigDescription(
                "Ngôn ngữ của game và các mod trong bộ này: tiếng Anh, tiếng Việt, tiếng Trung giản thể hoặc phồn thể. Đổi được ngay trong game: Cài đặt → Cài đặt trò chơi → NGÔN NGỮ. " +
                "GameDefault (Mặc định) giữ ngôn ngữ Steam của game và tắt mọi thay đổi của mod này, như khi chưa cài.\n" +
                "Language of the game and of this collection's mods: English, Vietnamese, Simplified or Traditional Chinese. Also in game: Settings → Game Settings → LANGUAGE. " +
                "GameDefault keeps the game on its Steam language and turns off everything this mod changes, as if it were not installed.",
                null, new ConfigurationManagerAttributes { ObjToStr = LanguageLabel, Order = 0 }));
            Titles = Config.Bind("General", "TitleFont", TitleFont.NaughtySquirrel, new ConfigDescription(
                "Phông cho tiêu đề và nút của game khi chơi tiếng Việt, vì phông gốc thiếu các chữ như ạ, ả, ơ, ư. " +
                "NaughtySquirrel là chính phông của game, được mod thêm các chữ đó ngay trên máy bạn; " +
                "sáu phông sau có sẵn trong mod, Segoe UI lấy từ Windows; đổi là thấy ngay.\n" +
                "Font for the game's titles and buttons in Vietnamese, since the game's own lacks letters such as ạ, ả, ơ, ư. " +
                "NaughtySquirrel is the game's own font with those letters added by the mod on your PC; " +
                "the next six come with the mod, Segoe UI is Windows'; changes show at once.",
                null, new ConfigurationManagerAttributes { ObjToStr = HeaderFont.Label, Order = -1 }));

            Publish();
            Translations.Load();
            ModTexts.Load();

            harmony = new Harmony(Id);
            Patch(typeof(LocalizationGet), "the game's text lookup");
            Patch(typeof(LanguageGet), "the game's language");
            Patch(typeof(LanguageRow), "the language option in Game Settings");
            Patch(typeof(HeaderFont.TextSet), "the title font fix");
            Patch(typeof(HeaderFont.TextEnable), "the title font fix");
            Patch(typeof(ShownTexts.TextSet), "other mods' words on screen (uGUI)");
            Patch(typeof(ShownTexts.GuiTyping), "other mods' words on screen (IMGUI text fields)");
            Patch(typeof(ShownTexts.GuiTemp), "other mods' words on screen (IMGUI)");
            Patch(typeof(ShownTexts.GuiContentNew), "other mods' words on screen (IMGUI)");

            Language.SettingChanged += delegate { Apply(); };
            Titles.SettingChanged += delegate { HeaderFont.Reset(); HeaderFont.Sweep(); };
            Log.LogInfo("Tiếng Việt " + Version + ": " + LanguageLabel(Language.Value) + ", " +
                Translations.Count + " game texts and " + ModTexts.Count + " texts of other mods translated.");
        }

        /// <summary>Every plugin has loaded by now, so other mods' types can be found.</summary>
        private void Start()
        {
            try { HeaderFont.PatchFontReaders(harmony); }
            catch (Exception error) { Log.LogError("Could not patch MOD Settings' font check: " + error); }
            try { ModTexts.Patch(harmony); }
            catch (Exception error) { Log.LogError("Could not patch other mods' text tables: " + error); }
            // Loaded into a running game by Mod Updater: take over what the older copy left.
            try
            {
                int titles = HeaderFont.Adopt();
                int rows = LanguageRow.Adopt();
                if (titles + rows > 0)
                {
                    Log.LogInfo("Took over " + titles + " titles and " + rows + " language rows from the previous version.");
                    HeaderFont.Sweep();
                    Refresh.All();
                }
            }
            catch (Exception error) { Log.LogError("Could not take over from the previous version: " + error); }
        }

        private void Patch(Type patch, string what)
        {
            try { harmony.PatchAll(patch); }
            catch (Exception error) { Log.LogError("Could not patch " + what + ": " + error); }
        }

        private static void Publish()
        {
            // Nothing for Default: each mod then shows the language it has without TiengViet,
            // which is the game's (Steam's, see SteamLanguage).
            AppDomain.CurrentDomain.SetData(Slot, Code);
        }

        /// <summary>Switches everything on screen to the language just chosen.</summary>
        internal static void Apply()
        {
            Publish();
            Refresh.All();
            ShownTexts.Sweep();
            HeaderFont.Sweep();
            ModTexts.Relabel();
            LanguageRow.SyncAll();
            Log.LogInfo("Language: " + LanguageLabel(Language.Value));
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
        }
    }
}
