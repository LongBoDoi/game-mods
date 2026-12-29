using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Win32;
using Steamworks;

namespace GraphicsPlus
{
    /// <summary>
    /// Which language this mod's own text is shown in, and its wording in that language: English,
    /// Vietnamese, Simplified Chinese or Traditional Chinese. Any other language shows English.
    ///
    /// The TiengViet mod's option in the game's Settings (LANGUAGE / NGÔN NGỮ) sets the language
    /// for the game and every mod in this collection at once, by putting a code from
    /// <see cref="Codes"/> in a slot of the AppDomain that all of them read, so no mod needs a
    /// reference to another. Without TiengViet, or with its option on Default (Steam), the slot is
    /// empty and the mod follows the game's own language (Steam's): Chinese when the game is in
    /// Chinese, Vietnamese when the game is in English and the Steam client is in Vietnamese (Steam
    /// can never give the game itself Vietnamese), else English. Read it when text is built (it
    /// can change while the game runs); never cache it.
    ///
    /// Each text is written in code as <c>Lang.T("English", "Tiếng Việt")</c>. The Chinese comes
    /// from <c>lang.tsv</c>, built into the DLL: one row per English text, one column per
    /// language. A text the table lacks shows in English. <c>Overcooked2\tools\langtable.py</c>
    /// lists every text the code uses and checks the table.
    /// </summary>
    internal static class Lang
    {
        internal const string Slot = "com.manhl.overcooked2.language";

        /// <summary>Where each mod of the collection leaves its <see cref="Reword"/>, for TiengViet.</summary>
        internal const string RewordSlot = "com.manhl.overcooked2.reword";

        /// <summary>The languages the mod is worded in: English, Simplified and Traditional
        /// Chinese (from lang.tsv), and Vietnamese (in the code).</summary>
        internal static readonly string[] Codes = { "en", "zh-CN", "zh-TW", "vi" };

        /// <summary>The code of the language in use (see <see cref="Codes"/>); "en" for any other.</summary>
        internal static string Code
        {
            get
            {
                string value = AppDomain.CurrentDomain.GetData(Slot) as string;
                if (string.IsNullOrEmpty(value)) return GameCode();
                return Array.IndexOf(Codes, value) < 0 ? "en" : value;
            }
        }

        internal static bool Vi { get { return Code == "vi"; } }

        /// <summary>The wording in use: English, Vietnamese, or the table's for the English.</summary>
        internal static string T(string en, string vi)
        {
            // Kept in every language, so Reword can turn a setting worded in English when the mod
            // loaded into Vietnamese after a switch.
            if (vi != null && en != null && vi != en && !viByEn.ContainsKey(en)) viByEn[en] = vi;
            string code = Code;
            if (code == "en") return en;
            if (code == "vi") return vi;
            return Find(en, code) ?? en;
        }

        /// <summary>Marks an English text kept in a data table (shown later through <see cref="T"/>),
        /// so tools\langtable.py lists it. Returns it unchanged.</summary>
        internal static string En(string en) { return en; }

        /// <summary>A config section's name: always the English, so the config file never changes
        /// with the language, with the Vietnamese kept for <see cref="Reword"/>, which MOD Settings
        /// shows it through (the Chinese comes from lang.tsv). Returns <paramref name="en"/>.</summary>
        internal static string Key(string en, string vi)
        {
            if (vi != null && en != null && vi != en && !viByEn.ContainsKey(en)) viByEn[en] = vi;
            return en;
        }

        /// <summary><see cref="T"/> of a template with <c>{0}</c>-style parts, filled in. Put the
        /// whole sentence in the template, so each language can order its parts.</summary>
        internal static string F(string en, string vi, params object[] args)
        {
            string template = T(en, vi);
            try { return string.Format(template, args); }
            catch (FormatException) { return string.Format(en, args); }
        }

        /// <summary>
        /// <see cref="F"/> for a setting's name or description that MOD Settings shows. Settings
        /// are worded once, when the mod loads, so this remembers the parts, and
        /// <see cref="Reword"/> can word the same setting in another language after a switch.
        /// </summary>
        internal static string Setting(string en, string vi, params object[] args)
        {
            string text = F(en, vi, args);
            var setting = new FilledSetting { En = en, Vi = vi, Args = args };
            settings[text] = setting;
            return text;
        }

        private sealed class FilledSetting
        {
            internal string En, Vi;
            internal object[] Args;
        }

        /// <summary>Each wording <see cref="Setting"/> or <see cref="Reword"/> gave → its parts.</summary>
        private static readonly Dictionary<string, FilledSetting> settings = new Dictionary<string, FilledSetting>();

        // ---- Text made on one machine and shown on others --------------------------------------

        /// <summary>Separates the two wordings in a <see cref="Both"/> text.</summary>
        internal const char Split = '\u001F';

        /// <summary>Separates a <see cref="BothF"/> template from its parts.</summary>
        internal const char PartSplit = '\u001E';

        /// <summary>Separates the two wordings of one <see cref="BothF"/> part.</summary>
        internal const char PartPair = '\u001D';

        /// <summary>
        /// Both wordings in one string, for text made on one machine and shown on others: each
        /// player's screen then shows it in that player's own language, via <see cref="Pick"/>.
        /// Build the whole sentence inside each argument: nothing may be appended afterwards.
        /// </summary>
        internal static string Both(string en, string vi) { return en + Split + vi; }

        /// <summary><see cref="Both"/> for a template with <c>{0}</c>-style parts. A part made by
        /// <see cref="Part"/> is shown in each player's language too; any other part as it is.</summary>
        internal static string BothF(string en, string vi, params string[] parts)
        {
            var text = new StringBuilder(en).Append(Split).Append(vi);
            if (parts != null)
                foreach (string part in parts) text.Append(PartSplit).Append(part ?? "");
            return text.ToString();
        }

        /// <summary>A <see cref="BothF"/> part with both wordings.</summary>
        internal static string Part(string en, string vi) { return en + PartPair + vi; }

        /// <summary>The wording in use from a <see cref="Both"/> or <see cref="BothF"/> text; any
        /// other text unchanged. Every place that puts mod text on screen passes it through this.</summary>
        internal static string Pick(string text)
        {
            if (text == null) return null;
            int at = text.IndexOf(Split);
            if (at < 0) return text;
            string[] pieces = text.Substring(at + 1).Split(PartSplit);
            string en = text.Substring(0, at);
            if (pieces.Length == 1) return T(en, pieces[0]);
            var parts = new object[pieces.Length - 1];
            for (int i = 1; i < pieces.Length; i++)
            {
                int pair = pieces[i].IndexOf(PartPair);
                parts[i - 1] = pair < 0 ? pieces[i] : T(pieces[i].Substring(0, pair), pieces[i].Substring(pair + 1));
            }
            return F(en, pieces[0], parts);
        }

        // ---- The table -------------------------------------------------------------------------

        /// <summary>English → wording per <see cref="Codes"/> index (null where the table has none).</summary>
        private static Dictionary<string, string[]> table;

        /// <summary>The Vietnamese each English text was given in code, as <see cref="T"/> met them.</summary>
        private static readonly Dictionary<string, string> viByEn = new Dictionary<string, string>();

        private static string Find(string en, string code)
        {
            if (en == null) return null;
            int index = Array.IndexOf(Codes, code);
            if (index <= 0) return null;
            if (table == null) table = Load();
            string[] row;
            return table.TryGetValue(en, out row) ? row[index] : null;
        }

        private static Dictionary<string, string[]> Load()
        {
            var result = new Dictionary<string, string[]>();
            try
            {
                Stream stream = typeof(Lang).Assembly.GetManifestResourceStream(typeof(Lang).Namespace + ".lang.tsv");
                if (stream == null) return result;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    int[] columns = null;
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        string[] cells = line.Split('\t');
                        if (columns == null)
                        {
                            // The first row names each column's language.
                            columns = new int[cells.Length];
                            for (int i = 0; i < cells.Length; i++) columns[i] = Array.IndexOf(Codes, cells[i].Trim());
                            continue;
                        }
                        var row = new string[Codes.Length];
                        for (int i = 1; i < cells.Length && i < columns.Length; i++)
                            if (columns[i] > 0 && cells[i].Length > 0) row[columns[i]] = Unescape(cells[i]);
                        result[Unescape(cells[0])] = row;
                    }
                }
            }
            catch (Exception) { }
            return result;
        }

        /// <summary>Cells are in C# escape form: \n is a line break, \t a tab, \\ a backslash.</summary>
        private static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var result = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '\\' || i + 1 == text.Length) { result.Append(c); continue; }
                char next = text[++i];
                result.Append(next == 'n' ? '\n' : next == 't' ? '\t' : next);
            }
            return result.ToString();
        }

        // ---- Rewording for TiengViet -----------------------------------------------------------

        /// <summary>Any wording of this mod's texts (in any language) → its English.</summary>
        private static Dictionary<string, string> english;
        private static int englishFrom = -1;

        static Lang()
        {
            // MOD Settings shows each setting as it was worded when the mod loaded; TiengViet asks
            // every mod of the collection to reword them after a switch.
            try
            {
                var list = AppDomain.CurrentDomain.GetData(RewordSlot) as List<Func<string, string, string>>;
                if (list == null)
                {
                    list = new List<Func<string, string, string>>();
                    AppDomain.CurrentDomain.SetData(RewordSlot, list);
                }
                list.Add(Reword);
            }
            catch (Exception) { }
        }

        /// <summary>A wording this mod gave, in any language, in the language <paramref name="code"/>;
        /// null when the text is not one of this mod's.</summary>
        internal static string Reword(string text, string code)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (table == null) table = Load();
            FilledSetting setting;
            if (settings.TryGetValue(text, out setting))
            {
                string template = code == "en" ? setting.En : code == "vi" ? setting.Vi : Find(setting.En, code) ?? setting.En;
                string filled;
                try { filled = string.Format(template, setting.Args); }
                catch (FormatException) { filled = string.Format(setting.En, setting.Args); }
                settings[filled] = setting;
                return filled;
            }
            if (english == null || englishFrom != viByEn.Count)
            {
                english = new Dictionary<string, string>();
                foreach (KeyValuePair<string, string[]> row in table)
                    foreach (string wording in row.Value)
                        if (wording != null && !english.ContainsKey(wording)) english[wording] = row.Key;
                foreach (KeyValuePair<string, string> pair in viByEn)
                    if (!english.ContainsKey(pair.Value)) english[pair.Value] = pair.Key;
                englishFrom = viByEn.Count;
            }
            string en;
            if (table.ContainsKey(text) || viByEn.ContainsKey(text)) en = text;
            else if (!english.TryGetValue(text, out en)) return null;
            if (code == "en") return en;
            string vi;
            if (code == "vi") return viByEn.TryGetValue(en, out vi) ? vi : null;
            return Find(en, code) ?? en;
        }

        // ---- The game's and Steam's language ---------------------------------------------------

        /// <summary>The language with no choice from TiengViet: the game's own (Steam's) when it is
        /// Chinese, Vietnamese when it is English and the Steam client is in Vietnamese, else English.</summary>
        private static string GameCode()
        {
            int game = 0;
            try { game = GameLanguage(); }
            catch (Exception) { }
            if (game == ChineseSimplified) return "zh-CN";
            if (game == ChineseTraditional) return "zh-TW";
            if (game != 0) return "en";
            return SteamVi ? "vi" : "en";
        }

        /// <summary>The game's <c>SupportedLanguages.Chinese</c> and <c>.ChineseTraditional</c>.</summary>
        private const int ChineseSimplified = 8, ChineseTraditional = 11;

        /// <summary>Kept apart so a missing game type fails inside the caller's try.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int GameLanguage() { return (int)Localization.GetLanguage(); }

        /// <summary>The Steam client's language as Steam reports it, once Steam is running.</summary>
        private static bool? steamVi;

        /// <summary>The language Steam keeps in the registry, for before Steam is running.</summary>
        private static bool? registryVi;

        /// <summary>The Steam client is in Vietnamese.</summary>
        private static bool SteamVi
        {
            get
            {
                if (steamVi.HasValue) return steamVi.Value;
                string language = null;
                try { language = SteamClientLanguage(); }
                catch (Exception) { }
                if (!string.IsNullOrEmpty(language))
                {
                    steamVi = IsVietnamese(language);
                    return steamVi.Value;
                }
                if (!registryVi.HasValue)
                {
                    try
                    {
                        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                            registryVi = key != null && IsVietnamese(key.GetValue("Language") as string);
                    }
                    catch (Exception) { registryVi = false; }
                }
                return registryVi.Value;
            }
        }

        /// <summary>Null until Steam is running. Kept apart so a missing Steam fails inside the caller's try.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string SteamClientLanguage()
        {
            return SteamPlayerManager.Initialized ? SteamUtils.GetSteamUILanguage() : null;
        }

        private static bool IsVietnamese(string language)
        {
            return string.Equals(language, "vietnamese", StringComparison.OrdinalIgnoreCase);
        }
    }
}
