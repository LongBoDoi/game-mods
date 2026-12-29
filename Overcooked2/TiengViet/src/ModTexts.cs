using System;

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace TiengViet
{
    /// <summary>
    /// Other mods' own texts in the language chosen, built into the DLL from mods.tsv
    /// (<c>Source TAB Key TAB English TAB Vietnamese TAB zh-CN TAB zh-TW</c>):
    ///
    /// - <b>ModSettings</b>: MOD Settings (OC2ModSettings) labels its page from a table of 12
    ///   languages keyed by its UiText names (Title, Close, Refresh...).
    /// - <b>HostTools</b>: Arcade MOD (HostTools) looks every text up by key in its own table,
    ///   for its settings, panels and dialogs alike.
    /// - <b>Setting</b>: the names, sections and descriptions other mods give their settings, as
    ///   MOD Settings shows them, matched by their exact text.
    /// - <b>Text</b>: words mods put on screen themselves (<see cref="ShownTexts"/>).
    ///
    /// An empty Chinese cell means the mod has its own Chinese, which stays. Texts are in C# escape
    /// form (<c>\n</c>, <c>\"</c>), as the mods' own sources write them. A mod that is not
    /// installed, or that changed, is skipped and keeps its own words.
    /// </summary>
    internal static class ModTexts
    {
        // Each text in every language, by the codes of Plugin.Codes.
        private static readonly Dictionary<string, string[]> modSettings = new Dictionary<string, string[]>();
        private static readonly Dictionary<string, string[]> hostTools = new Dictionary<string, string[]>();

        /// <summary>Setting rows by the wording the mod shows, and by the English and Chinese.</summary>
        private static readonly Dictionary<string, string[]> settings = new Dictionary<string, string[]>();
        private static readonly HashSet<string> missed = new HashSet<string>();
        private static int settingRows;

        internal static int Count { get { return modSettings.Count + hostTools.Count + settingRows + ShownTexts.Count; } }

        internal static void Load()
        {
            Stream stream = typeof(ModTexts).Assembly.GetManifestResourceStream("TiengViet.mods.tsv");
            if (stream == null) return;
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                int number = 0;
                while ((line = reader.ReadLine()) != null)
                {
                    number++;
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] cells = line.Split('\t');
                    if (cells.Length != 6 || cells[3].Length == 0)
                    {
                        Plugin.Log.LogWarning("mods.tsv line " + number + " is not Source<TAB>Key<TAB>English<TAB>Vietnamese<TAB>zh-CN<TAB>zh-TW; skipped.");
                        continue;
                    }
                    var words = new[] { Unescape(cells[2]), Unescape(cells[4]), Unescape(cells[5]), Unescape(cells[3]) };   // as Plugin.Codes
                    string shown = cells[1].Length > 0 ? Unescape(cells[1]) : words[0];
                    switch (cells[0])
                    {
                        case "ModSettings": modSettings[cells[1]] = words; break;
                        case "HostTools": hostTools[cells[1]] = words; break;
                        case "Setting":
                            settingRows++;
                            settings[shown] = words;
                            foreach (string wording in new[] { words[0], words[1] })
                                if (wording.Length > 0 && !settings.ContainsKey(wording)) settings[wording] = words;
                            break;
                        case "Text": ShownTexts.Add(shown, words, number); break;
                    }
                }
            }
            // Arcade MOD's settings also show its texts by their English or by their bare key (its sounds).
            foreach (KeyValuePair<string, string[]> row in hostTools)
                foreach (string wording in new[] { row.Key, row.Value[0] })
                    if (!settings.ContainsKey(wording)) settings[wording] = row.Value;
        }

        private static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var result = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '\\' || i + 1 == text.Length) { result.Append(c); continue; }
                char next = text[++i];
                switch (next)
                {
                    case 'n': result.Append('\n'); break;
                    case 't': result.Append('\t'); break;
                    case 'r': result.Append('\r'); break;
                    default: result.Append(next); break;
                }
            }
            return result.ToString();
        }

        // ---- Hooks -------------------------------------------------------------------------

        private static Type pageType, pluginType;

        /// <summary>Every plugin has loaded by now, so the other mods' types can be found.</summary>
        internal static void Patch(Harmony harmony)
        {
            Hook(harmony, AccessTools.TypeByName("OC2ModSettings.Texts"), "Resolve", "ModSettingsText");
            Type catalog = AccessTools.TypeByName("OC2ModSettings.TranslationCatalog");
            if (catalog != null)
            {
                // MOD Settings 1.4 and later: every name, section and description it shows goes
                // through here, after the languages the mods registered with it.
                Hook(harmony, catalog, "Resolve", "SettingText");
                MethodInfo label = AccessTools.Method(AccessTools.TypeByName("OC2ModSettings.NativeUi"), "Label");
                if (label != null) harmony.Patch(label, prefix: new HarmonyMethod(typeof(ModTexts), "ChoiceText"));
            }
            else
            {
                Type metadata = AccessTools.TypeByName("OC2ModSettings.EntryMetadata");
                Hook(harmony, metadata, "Read", "SettingNames");
                Hook(harmony, AccessTools.TypeByName("OC2ModSettings.RegisteredAction"), "Metadata", "SettingNames");
                if (metadata != null)
                    settingFields = new[] { AccessTools.Field(metadata, "Name"), AccessTools.Field(metadata, "Category"), AccessTools.Field(metadata, "Description") };
            }
            Type search = AccessTools.TypeByName("OC2DIYLevelSearchTool.SearchState");
            if (search != null) searchQuery = AccessTools.Field(search, "Query");
            Hook(harmony, search, "Contains", "FoundByShownName");
            Hook(harmony, AccessTools.TypeByName("OC2DIYLevelSorting.SearchMatcher"), "Matches", "FoundByShownName");
            Hook(harmony, AccessTools.TypeByName("Overcooked2RecipeViewer.RecipeUiText"), "Text", "RecipeUnnamed");
            pageType = AccessTools.TypeByName("OC2ModSettings.NativePage");
            pluginType = AccessTools.TypeByName("OC2ModSettings.ModSettingsPlugin");
            FindHostTools();

            // Arcade MOD handed its setting names to MOD Settings while loading, before the
            // texts here were in place, so both are asked to look them up again.
            if (Plugin.ModsCode != "en") Relabel();
        }

        private static void Hook(Harmony harmony, Type type, string method, string postfix)
        {
            if (type == null) return;
            MethodInfo target = AccessTools.Method(type, method);
            if (target == null)
            {
                Plugin.Log.LogWarning(type.FullName + "." + method + " not found; that mod keeps its own words.");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(ModTexts), postfix));
        }

        /// <summary>MOD Settings: <c>Texts.Resolve(UiText key, SupportedLanguages language)</c>.</summary>
        private static void ModSettingsText(object[] __args, ref string __result)
        {
            if (__args == null || __args.Length == 0 || __args[0] == null) return;
            string[] words;
            if (modSettings.TryGetValue(__args[0].ToString(), out words)) __result = Words.Own(words, Plugin.Code) ?? __result;
        }

        /// <summary>MOD Settings 1.4: <c>TranslationCatalog.Resolve(owner, key, fallback, allowEmpty)</c>.</summary>
        private static void SettingText(ref string __result) { __result = Setting(__result); }

        /// <summary>MOD Settings 1.4: a setting's value on its button or in its list, "Throw ▾" or "✓ Throw".</summary>
        private static void ChoiceText(ref string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            int from = value.StartsWith("✓ ", StringComparison.Ordinal) ? 2 : 0;
            int to = value.EndsWith(" ▾", StringComparison.Ordinal) ? value.Length - 2 : value.Length;
            if (to > from) value = value.Substring(0, from) + Setting(value.Substring(from, to - from)) + value.Substring(to);
        }

        private static FieldInfo searchQuery;

        /// <summary>
        /// Both level searches (DIYLevel Search's <c>Contains(name)</c>, Experience Optimization's
        /// <c>Matches(name, query)</c>) compare with the name in the level's file. A level whose
        /// name is translated here is found by the name on the screen too, in capitals or not.
        /// </summary>
        private static void FoundByShownName(object[] __args, ref bool __result)
        {
            if (__result) return;
            var name = __args[0] as string;
            string shown = ShownTexts.Translate(name);
            var query = (__args.Length > 1 ? __args[1] : searchQuery == null ? null : searchQuery.GetValue(null)) as string;
            if (shown != name && query != null) __result = shown.IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Recipe Viewer, after a card was dragged: its English calls the recipe by the name in the
        /// level's file, its Chinese leaves that out. So does this, for the words in mods.tsv.
        /// </summary>
        private static void RecipeUnnamed(object[] __args, ref string __result)
        {
            if (Plugin.Off) return;
            string key = __args[0].ToString();
            if (key == "MovedRecipe") __result = "Moved the recipe.";
            else if (key == "CreatedRow") __result = "Created a new row for the recipe.";
        }

        private static FieldInfo[] settingFields;

        /// <summary>MOD Settings before 1.4: what it read about a setting from its mod.</summary>
        private static void SettingNames(object __result)
        {
            if (__result == null || settingFields == null) return;
            foreach (FieldInfo field in settingFields)
                if (field != null) field.SetValue(__result, Setting(field.GetValue(__result) as string));
        }

        /// <summary>Where each mod of the collection leaves its Lang.Reword (see a mod's Lang.cs).</summary>
        internal const string RewordSlot = "com.manhl.overcooked2.reword";

        /// <summary>A wording of one of this collection's mods in the language <paramref name="code"/>,
        /// from the mod itself; null when no mod knows the text.</summary>
        private static string Reword(string text, string code)
        {
            var mods = AppDomain.CurrentDomain.GetData(RewordSlot) as List<Func<string, string, string>>;
            if (mods == null) return null;
            foreach (Func<string, string, string> reword in mods)
            {
                try
                {
                    string result = reword(text, code);
                    if (result != null) return result;
                }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>
        /// A setting's name, section or description in the language in use. This collection's mods
        /// word theirs once, when they load, so each is asked to reword its own (in the language
        /// they are in, <see cref="Plugin.ModsCode"/>, also on Default (Steam)); other mods' come
        /// from the Setting rows, and are left alone on Default (Steam).
        /// </summary>
        private static string Setting(string shown)
        {
            if (Plugin.Language == null || string.IsNullOrEmpty(shown)) return shown;
            string text = Reword(shown, Plugin.ModsCode);
            if (text != null) return text;
            string[] words;
            if (settings.TryGetValue(shown, out words)) return Words.Own(words, Plugin.Code) ?? shown;
            text = ShownTexts.Translate(shown);
            if (text == shown && !Plugin.Off && missed.Add(shown))
                Plugin.Log.LogDebug("No row for MOD Settings text: " + shown.Replace("\n", "\\n"));
            return text;
        }

        // ---- Arcade MOD ----------------------------------------------------------------------

        private const string HostToolsId = "com.ch3ngyz.plugin.HostUtilities";
        private static Dictionary<string, Dictionary<string, string>> hostTable;
        private static readonly List<FieldInfo> hostLanguages = new List<FieldInfo>();

        /// <summary>The codes its table has English and both kinds of Chinese under; before 2.1 en-us, zh-cn, zh-tw.</summary>
        private static string[] hostSlots = { "en", "zh-CN", "zh-TW" };

        /// <summary>
        /// Arcade MOD's text table (key → language code → text). Its class and member names change
        /// with each build (from 2.1 on they are scrambled), so the table is found by its type, and
        /// each language's words are written into it instead of hooking its lookup.
        /// </summary>
        private static void FindHostTools()
        {
            BepInEx.PluginInfo info;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(HostToolsId, out info) || info.Instance == null) return;
            const BindingFlags own = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (Type type in AccessTools.GetTypesFromAssembly(info.Instance.GetType().Assembly))
            {
                if (type.ContainsGenericParameters) continue;
                foreach (FieldInfo field in type.GetFields(own))
                {
                    if (field.FieldType != typeof(Dictionary<string, Dictionary<string, string>>)) continue;
                    var table = field.GetValue(null) as Dictionary<string, Dictionary<string, string>>;
                    if (table == null || !table.ContainsKey("MOD_Settings")) continue;
                    hostTable = table;
                    if (table["MOD_Settings"].ContainsKey("en-us")) hostSlots = new[] { "en-us", "zh-cn", "zh-tw" };
                    foreach (FieldInfo other in type.GetFields(own))
                    {
                        if (other.FieldType == typeof(string) && !other.IsLiteral && !other.IsInitOnly) hostLanguages.Add(other);
                        var keys = other.FieldType == typeof(Dictionary<string, string>) ? other.GetValue(null) as Dictionary<string, string> : null;
                        if (keys != null) LearnKeys(keys);
                    }
                    return;
                }
            }
            Plugin.Log.LogWarning("Arcade MOD's text table not found; it keeps its own words.");
        }

        /// <summary>Arcade MOD also leads a setting's shown name back to its key, so the names in
        /// the other languages are added where its English one is.</summary>
        private static void LearnKeys(Dictionary<string, string> keyByText)
        {
            foreach (KeyValuePair<string, string[]> row in hostTools)
            {
                Dictionary<string, string> texts;
                string english, key;
                if (!hostTable.TryGetValue(row.Key, out texts) || !texts.TryGetValue(hostSlots[0], out english) ||
                    !keyByText.TryGetValue(english, out key) || key != row.Key) continue;
                foreach (string code in new[] { "vi", "zh-TW" })
                {
                    string text = Words.Own(row.Value, code);
                    if (text != null && !keyByText.ContainsKey(text)) keyByText[text] = key;
                }
            }
        }

        /// <summary>
        /// Writes the words of the language chosen where Arcade MOD looks: under English for
        /// Vietnamese (the game answers English then), and under both Chinese codes for Traditional
        /// Chinese. Its own words are kept beside them, under a code it never asks for, and put
        /// back for any other language.
        /// </summary>
        private static void WordHostTools()
        {
            string code = Plugin.Code;
            foreach (KeyValuePair<string, string[]> row in hostTools)
            {
                Dictionary<string, string> texts;
                if (!hostTable.TryGetValue(row.Key, out texts)) continue;
                foreach (string slot in hostSlots)
                {
                    string kept = "own-" + slot, original;
                    if (!texts.TryGetValue(kept, out original))
                    {
                        texts.TryGetValue(slot, out original);
                        texts[kept] = original;   // null: it has none
                    }
                    string text = (code == (slot == hostSlots[0] ? "vi" : "zh-TW") ? Words.Own(row.Value, code) : null) ?? original;
                    if (text != null) texts[slot] = text; else texts.Remove(slot);
                }
            }
            // It relabels everything when the game's language changes, so it is told it was in another one.
            foreach (FieldInfo field in hostLanguages)
            {
                var now = field.GetValue(null) as string;
                if (now == "en-us") field.SetValue(null, "zh-cn");
                else if (now == "zh-cn" || now == "zh-tw") field.SetValue(null, "en-us");
            }
        }

        /// <summary>
        /// The language changed. Both mods relabel themselves when the game's language changes,
        /// which it does not between English and Vietnamese, so each is told its language is out
        /// of date.
        /// </summary>
        internal static void Relabel()
        {
            try
            {
                if (hostTable != null) WordHostTools();
                if (pluginType != null)
                {
                    object plugin = AccessTools.Field(pluginType, "Instance").GetValue(null);
                    if (plugin != null)
                    {
                        object catalog = AccessTools.Field(pluginType, "Catalog").GetValue(plugin);
                        if (catalog != null) AccessTools.Method(catalog.GetType(), "Invalidate").Invoke(catalog, null);
                        object entry = AccessTools.Field(pluginType, "entry").GetValue(plugin);
                        if (entry != null) Forget(entry);
                    }
                }
                if (pageType != null)
                    foreach (UnityEngine.Object page in Resources.FindObjectsOfTypeAll(pageType))
                        Forget(page);
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Could not relabel MOD Settings: " + error.Message);
            }
        }

        /// <summary>Makes a MOD Settings part think the game's language changed since it last looked.</summary>
        private static void Forget(object owner)
        {
            FieldInfo field = AccessTools.Field(owner.GetType(), "language");
            if (field != null && field.FieldType.IsEnum) field.SetValue(owner, Enum.ToObject(field.FieldType, -1));
        }
    }
}
