using System;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using Steamworks;

namespace ChefSkills
{
    /// <summary>
    /// Which language this mod's own text is shown in. The TiengViet mod's option in the game's
    /// Settings (LANGUAGE / NGÔN NGỮ) sets it for the game and every mod in this collection at
    /// once, by putting "vi" or "en" in a slot of the AppDomain that all of them read, so no mod
    /// needs a reference to another. Without TiengViet, or with its option on Default (Steam),
    /// the slot is empty and the mod follows Steam's language: Vietnamese when the Steam client
    /// is in Vietnamese, English otherwise. (Steam can never give the game itself Vietnamese, as
    /// the game does not offer it, so the client's language is the one that counts.)
    /// Read it when text is built (it can change while the game runs); never cache it.
    /// </summary>
    internal static class Lang
    {
        internal const string Slot = "com.manhl.overcooked2.language";

        internal static bool Vi
        {
            get
            {
                string value = AppDomain.CurrentDomain.GetData(Slot) as string;
                return value == null ? SteamVi : value == "vi";
            }
        }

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

        /// <summary>The English or the Vietnamese wording, whichever is in use.</summary>
        internal static string T(string en, string vi) { return Vi ? vi : en; }

        /// <summary>Separates the two wordings in a <see cref="Both"/> text.</summary>
        internal const char Split = '\u001F';

        /// <summary>
        /// Both wordings in one string, for text made on one machine and shown on others (the
        /// host's refusal reasons, floating words and ring labels go over the network): each
        /// player's screen then shows it in that player's own language, via <see cref="Pick"/>.
        /// Build the whole sentence inside each argument: nothing may be appended afterwards.
        /// </summary>
        internal static string Both(string en, string vi) { return en + Split + vi; }

        /// <summary>The wording in use from a <see cref="Both"/> text; any other text unchanged.
        /// Every place that puts mod text on screen passes it through this.</summary>
        internal static string Pick(string text)
        {
            if (text == null) return null;
            int at = text.IndexOf(Split);
            if (at < 0) return text;
            return Vi ? text.Substring(at + 1) : text.Substring(0, at);
        }
    }
}
