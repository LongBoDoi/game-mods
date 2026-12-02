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

        /// <summary>The word for the language <paramref name="code"/>; English for any other.</summary>
        internal static string Pick(string[] words, string code)
        {
            int index = System.Array.IndexOf(Plugin.Codes, code);
            return words[index < 0 ? 0 : index];
        }
    }
}
