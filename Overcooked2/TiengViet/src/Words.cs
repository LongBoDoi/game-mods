using System;
using System.Collections.Generic;

namespace TiengViet
{
    /// <summary>
    /// This mod's own few words in every language it offers, by the codes of <see cref="Plugin.Codes"/>.
    /// </summary>
    internal static class Words
    {
        /// <summary>The language row's title. Each one but English keeps "(Language)" after it, so a
        /// player who can't read the language on screen still finds the row.</summary>
        internal static readonly string[] Language = { "Language", "语言 (Language)", "語言 (Language)", "Ngôn ngữ (Language)" };

        /// <summary>The Default (Steam) choice.</summary>
        internal static readonly string[] Default = { "Default (Steam)", "默认 (Steam)", "預設 (Steam)", "Mặc định (Steam)" };

        // ---- The mod's settings, as MOD Settings shows them ----------------------------------

        internal static readonly string[] LanguageName = { "Language", "语言", "語言", "Ngôn ngữ" };

        internal static readonly string[] LanguageAbout =
        {
            "Language of the game and of this collection's mods: English, Vietnamese, Simplified or Traditional Chinese. " +
            "Also in game: Settings → Game Settings → LANGUAGE. Default (Steam) keeps the game on its Steam language and " +
            "turns off everything this mod changes, as if it were not installed.",
            "游戏及本合集各模组的语言：英语、越南语、简体中文或繁体中文。也可在游戏中更改：设置 → 游戏设置 → 语言。" +
            "默认 (Steam) 让游戏保持 Steam 的语言，并关闭本模组的所有改动，如同没有安装。",
            "遊戲及本合集各模組的語言：英文、越南文、簡體中文或繁體中文。也可在遊戲中變更：設定 → 遊戲設定 → 語言。" +
            "預設 (Steam) 讓遊戲維持 Steam 的語言，並關閉本模組的所有變更，如同沒有安裝。",
            "Ngôn ngữ của game và các mod trong bộ này: tiếng Anh, tiếng Việt, tiếng Trung giản thể hoặc phồn thể. " +
            "Đổi được ngay trong game: Cài đặt → Cài đặt trò chơi → NGÔN NGỮ. Mặc định (Steam): game theo ngôn ngữ của Steam " +
            "và mod này tắt hết mọi thay đổi, như khi chưa cài.",
        };

        internal static readonly string[] TitleFontName = { "Title font", "标题字体", "標題字體", "Phông tiêu đề" };

        internal static readonly string[] TitleFontAbout =
        {
            "Font for the game's titles and buttons in Vietnamese, since the game's own lacks letters such as ạ, ả, ơ, ư. " +
            "The first choice is the game's own font with those letters added by the mod on your PC; the next six come with " +
            "the mod, Segoe UI is Windows'; changes show at once.",
            "越南语时游戏标题和按钮所用的字体，因为游戏自带的字体缺少 ạ、ả、ơ、ư 等字母。第一项是游戏自己的字体，" +
            "由模组在你的电脑上补上这些字母；后面六种随模组附带，Segoe UI 来自 Windows；更改立即生效。",
            "越南文時遊戲標題與按鈕所用的字體，因為遊戲內建字體缺少 ạ、ả、ơ、ư 等字母。第一項是遊戲自己的字體，" +
            "由模組在你的電腦上補上這些字母；後面六種隨模組附帶，Segoe UI 來自 Windows；變更立即生效。",
            "Phông cho tiêu đề và nút của game khi chơi tiếng Việt, vì phông gốc thiếu các chữ như ạ, ả, ơ, ư. " +
            "Mục đầu là phông gốc của game, được mod vá thêm các chữ đó ngay trên máy bạn; sáu phông tiếp theo đi kèm mod, " +
            "Segoe UI lấy từ Windows; đổi là thấy ngay.",
        };

        /// <summary>The TitleFont choice NaughtySquirrel.</summary>
        internal static readonly string[] GameFontAdded =
        {
            "Game's font, with Vietnamese letters", "游戏字体（补上越南语字母）", "遊戲字體（補上越南文字母）", "Phông của game, thêm chữ tiếng Việt",
        };

        /// <summary>The TitleFont choice GameFont.</summary>
        internal static readonly string[] GameFontAsIs =
        {
            "Game's own font (no Vietnamese letters)", "游戏原字体（缺少越南语字母）", "遊戲原字體（缺少越南文字母）", "Phông gốc của game (thiếu chữ tiếng Việt)",
        };

        private static readonly string[][] SettingWords = { LanguageName, LanguageAbout, TitleFontName, TitleFontAbout };

        /// <summary>Descriptions as written into the config file → their words in each language.</summary>
        private static readonly Dictionary<string, string[]> filed = new Dictionary<string, string[]>();

        /// <summary>A setting's description for the config file, which has no language switch:
        /// the Vietnamese, then the English. MOD Settings shows it in one language (<see cref="Reword"/>).</summary>
        internal static string Filed(string[] about)
        {
            string text = about[3] + "\n" + about[0];
            filed[text] = about;
            return text;
        }

        /// <summary>The word for the language <paramref name="code"/>; English for any other.</summary>
        internal static string Pick(string[] words, string code)
        {
            int index = Array.IndexOf(Plugin.Codes, code);
            return words[index < 0 ? 0 : index];
        }

        /// <summary>The words of another mod's text for the language <paramref name="code"/>; null
        /// when there are none, so that mod's own stay (also for a null code, Default (Steam)).</summary>
        internal static string Own(string[] words, string code)
        {
            int index = Array.IndexOf(Plugin.Codes, code);
            return index < 0 || string.IsNullOrEmpty(words[index]) ? null : words[index];
        }

        /// <summary>
        /// One of this mod's setting names or descriptions, in any language, in the language
        /// <paramref name="code"/>; null for any other text. Left in the same AppDomain list as
        /// the other mods' Lang.Reword, which MOD Settings' names go through (<see cref="ModTexts"/>).
        /// </summary>
        internal static string Reword(string text, string code)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] words;
            if (filed.TryGetValue(text, out words)) return Pick(words, code);
            foreach (string[] each in SettingWords)
                if (Array.IndexOf(each, text) >= 0) return Pick(each, code);
            return null;
        }

        internal static void Register()
        {
            try
            {
                var list = AppDomain.CurrentDomain.GetData(ModTexts.RewordSlot) as List<Func<string, string, string>>;
                if (list == null)
                {
                    list = new List<Func<string, string, string>>();
                    AppDomain.CurrentDomain.SetData(ModTexts.RewordSlot, list);
                }
                list.Add(Reword);
            }
            catch (Exception error) { Plugin.Log.LogWarning("Could not word this mod's settings in each language: " + error.Message); }
        }
    }
}
