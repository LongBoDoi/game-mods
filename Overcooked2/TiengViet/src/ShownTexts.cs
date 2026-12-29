using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace TiengViet
{
    /// <summary>
    /// Other mods' own words on screen, from the <c>Text</c> rows of mods.tsv
    /// (<c>Text TAB Shown TAB English TAB Vietnamese TAB zh-CN TAB zh-TW</c>): mods that have no text table to hook
    /// (DIY level and chef tools, the recipe viewer…) put fixed strings straight on screen, so
    /// each string is matched where every text reaches the screen:
    ///
    /// - uGUI: <see cref="Text"/>'s text setter, which the game's T17Text uses too (not what the
    ///   player types into an InputField);
    /// - IMGUI: <c>GUIContent.Temp</c>, which every GUI/GUILayout call taking a string goes
    ///   through, and GUIContent's constructor (not text fields, whose content is the player's);
    /// - the game's lookup of a quoted tag, <c>"\"words\""</c>, which mods use to put their own
    ///   words on the game's dialogs (see <see cref="LocalizationGet"/>).
    ///
    /// Shown is the string the mod shows (in English, which the game answers in English and
    /// Vietnamese modes); empty when it is the English column. A mod with only Chinese has the
    /// Chinese there. The English and Simplified Chinese wordings are matched too, as many mods
    /// have those two and show one of them in Traditional Chinese. An empty Chinese cell leaves
    /// the mod's own words. <c>{0}</c>…<c>{9}</c> stand for parts that change (numbers, names);
    /// each such part is looked up again on its own. Nothing is changed on Default (Steam).
    /// </summary>
    internal static class ShownTexts
    {
        private sealed class Row
        {
            internal string Shown;
            /// <summary>By the codes of <see cref="Plugin.Codes"/>; null keeps the mod's own words.</summary>
            internal string[] Words;
        }

        private sealed class Pattern
        {
            internal Regex Match;
            internal string Head, Tail;
            internal Row Row;
            /// <summary>Letters outside the placeholders: the more, the more particular.</summary>
            internal int Fixed;
        }

        private static readonly Regex Placeholder = new Regex(@"\{(\d)\}");

        private static readonly Dictionary<string, Row> exact = new Dictionary<string, Row>();
        private static readonly List<Pattern> patterns = new List<Pattern>();

        /// <summary>Every wording of every exact row, for turning texts already on screen.</summary>
        private static readonly Dictionary<string, Row> anyWording = new Dictionary<string, Row>();

        /// <summary>Pattern answers by text, for the language in <see cref="memoCode"/>; texts that
        /// change every frame (timers) would otherwise run every pattern every frame.</summary>
        private static readonly Dictionary<string, string> memo = new Dictionary<string, string>();
        private static string memoCode;
        private const int MemoLimit = 4096;

        internal static int Count { get { return exact.Count + patterns.Count; } }

        internal static void Add(string shown, string[] words, int line)
        {
            var row = new Row { Shown = shown, Words = words };
            AddWording(shown, row, line);
            foreach (string wording in new[] { words[0], words[1] })
                if (!string.IsNullOrEmpty(wording) && wording != shown) AddWording(wording, row, 0);
            if (Placeholder.IsMatch(shown)) return;
            anyWording[shown] = row;
            foreach (string wording in words)
                if (!string.IsNullOrEmpty(wording) && !anyWording.ContainsKey(wording)) anyWording[wording] = row;
        }

        /// <summary>Matches one wording of a row. The words a mod shows (<paramref name="line"/> above 0)
        /// go before another row's wording in a second language.</summary>
        private static void AddWording(string shown, Row row, int line)
        {
            MatchCollection holes = Placeholder.Matches(shown);
            if (holes.Count == 0)
            {
                if (line > 0 || !exact.ContainsKey(shown)) exact[shown] = row;
                return;
            }
            var regex = new StringBuilder("^");
            int at = 0;
            var named = new HashSet<string>();
            foreach (Match hole in holes)
            {
                regex.Append(Regex.Escape(shown.Substring(at, hole.Index - at)));
                string name = "p" + hole.Groups[1].Value;
                // The same placeholder twice must be the same words both times.
                regex.Append(named.Add(name) ? "(?<" + name + ">.*?)" : "\\k<" + name + ">");
                at = hole.Index + hole.Length;
            }
            regex.Append(Regex.Escape(shown.Substring(at))).Append('$');
            string head = shown.Substring(0, holes[0].Index), tail = shown.Substring(at);
            if (head.Length + tail.Length < 3)
            {
                if (line > 0) Plugin.Log.LogWarning("mods.tsv line " + line + ": a Text pattern needs 3 fixed letters at its start or end; skipped.");
                return;
            }
            var pattern = new Pattern { Match = new Regex(regex.ToString(), RegexOptions.Singleline), Head = head, Tail = tail, Row = row,
                Fixed = Placeholder.Replace(shown, "").Length };
            // The most fixed letters first: "Saved layout {0} for this level." before "Saved {0}".
            int index = patterns.FindIndex(delegate(Pattern other) { return other.Fixed < pattern.Fixed; });
            patterns.Insert(index < 0 ? patterns.Count : index, pattern);
        }

        /// <summary>The text in the language in use, or the text itself.</summary>
        internal static string Translate(string text)
        {
            string code = Plugin.Code;
            if (string.IsNullOrEmpty(text) || code == null) return text;
            Row row;
            if (exact.TryGetValue(text, out row)) return Words.Own(row.Words, code) ?? text;
            if (patterns.Count == 0 && text.IndexOf('\n') < 0) return text;
            if (memoCode != code) { memo.Clear(); memoCode = code; }
            string result;
            if (memo.TryGetValue(text, out result)) return result;
            result = Fill(text, code);
            if (result == text && text.IndexOf('\n') >= 0) result = ByLine(text, code);
            if (memo.Count >= MemoLimit) memo.Clear();
            memo[text] = result;
            return result;
        }

        /// <summary>The same words, exact rows and patterns, in the language given.</summary>
        private static string Find(string text, string code)
        {
            if (string.IsNullOrEmpty(text)) return text;
            Row row;
            return exact.TryGetValue(text, out row) ? Words.Own(row.Words, code) ?? text : Fill(text, code);
        }

        /// <summary>Messages a mod joins into one text a line each (several warnings in one
        /// dialog): each line on its own, when the whole has no row.</summary>
        private static string ByLine(string text, string code)
        {
            string[] lines = text.Split('\n');
            bool changed = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = Find(lines[i], code);
                if (line != lines[i]) { lines[i] = line; changed = true; }
            }
            return changed ? string.Join("\n", lines) : text;
        }

        private static string Fill(string text, string code)
        {
            foreach (Pattern pattern in patterns)
            {
                if (text.Length <= pattern.Head.Length + pattern.Tail.Length) continue;
                if (!text.StartsWith(pattern.Head, StringComparison.Ordinal) || !text.EndsWith(pattern.Tail, StringComparison.Ordinal)) continue;
                Match match = pattern.Match.Match(text);
                if (!match.Success) continue;
                string words = Words.Own(pattern.Row.Words, code);
                if (words == null) return text;
                return Placeholder.Replace(words, delegate(Match hole)
                {
                    // Each part is shorter than the text (a pattern has fixed letters), so this ends.
                    return Find(match.Groups["p" + hole.Groups[1].Value].Value, code);
                });
            }
            return text;
        }

        /// <summary>
        /// After a switch: uGUI texts a mod set once keep their words until it sets them again,
        /// so each one showing a known wording is given the new one (Shown on Default). IMGUI is
        /// drawn again every frame, and tagged texts are looked up again by <see cref="Refresh"/>.
        /// </summary>
        internal static void Sweep()
        {
            if (anyWording.Count == 0) return;
            foreach (Text text in Resources.FindObjectsOfTypeAll<Text>())
            {
                try
                {
                    if (!Refresh.InScene(text) || Typed(text)) continue;
                    string now = text.text;
                    Row row;
                    if (string.IsNullOrEmpty(now) || !anyWording.TryGetValue(now, out row)) continue;
                    string want = Words.Own(row.Words, Plugin.Code) ?? row.Shown;
                    if (want != now) text.text = want;
                }
                catch (Exception) { }
            }
        }

        /// <summary>The text an InputField shows the player's typing in.</summary>
        private static bool Typed(Text text)
        {
            InputField field = text.GetComponentInParent<InputField>();
            return field != null && field.textComponent == text;
        }

        // ---- Hooks -------------------------------------------------------------------------

        [HarmonyPatch(typeof(Text), "text", MethodType.Setter)]
        internal static class TextSet
        {
            private static void Prefix(Text __instance, ref string value)
            {
                try
                {
                    string text = Translate(value);
                    if (text != value && !Typed(__instance)) value = text;
                }
                catch (Exception) { }
            }
        }

        /// <summary>Above zero while a GUI text field runs: its content is the player's typing,
        /// and what it returns is kept by the mod, so it must come back untouched.</summary>
        private static int typing;

        [HarmonyPatch]
        internal static class GuiTemp
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GUIContent), "Temp", new[] { typeof(string) });
                yield return AccessTools.Method(typeof(GUIContent), "Temp", new[] { typeof(string), typeof(string) });
            }

            private static void Prefix(ref string t)
            {
                if (typing > 0) return;
                try { t = Translate(t); }
                catch (Exception) { }
            }
        }

        [HarmonyPatch(typeof(GUIContent), MethodType.Constructor, new[] { typeof(string), typeof(Texture), typeof(string) })]
        internal static class GuiContentNew
        {
            private static void Prefix(ref string text)
            {
                if (typing > 0) return;
                try { text = Translate(text); }
                catch (Exception) { }
            }
        }

        [HarmonyPatch]
        internal static class GuiTyping
        {
            private static readonly string[] Names = { "TextField", "TextArea", "PasswordField", "DoTextField" };

            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type type in new[] { typeof(GUI), typeof(GUILayout) })
                    foreach (MethodInfo method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (Array.IndexOf(Names, method.Name) >= 0 && !method.IsGenericMethodDefinition) yield return method;
            }

            private static void Prefix() { typing++; }

            private static Exception Finalizer(Exception __exception)
            {
                if (typing > 0) typing--;
                return __exception;
            }
        }
    }
}
