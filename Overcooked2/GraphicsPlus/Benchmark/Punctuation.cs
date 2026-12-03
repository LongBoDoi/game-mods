namespace GraphicsPlus
{
    /// <summary>
    /// Punctuation for the benchmark's texts that are put together from pieces (a setting and its
    /// value, a list of settings, two sentences). lang.tsv translates whole texts, and a bare ": "
    /// or ", " has no words to look up, so the joins follow the language here: Chinese uses
    /// full-width marks and no space between sentences; English and Vietnamese use ": ", ", "
    /// and a space.
    /// </summary>
    internal static class Punctuation
    {
        private static bool Chinese
        {
            get { string code = Lang.Code; return code == "zh-CN" || code == "zh-TW"; }
        }

        /// <summary>Between a setting and its value.</summary>
        internal static string Colon { get { return Chinese ? "：" : ": "; } }

        /// <summary>Between the items of a list.</summary>
        internal static string Comma { get { return Chinese ? "、" : ", "; } }

        /// <summary>Between two sentences.</summary>
        internal static string Space { get { return Chinese ? "" : " "; } }
    }
}
