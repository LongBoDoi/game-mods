using System;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using Steamworks;

namespace TiengViet
{
    /// <summary>
    /// Steam's language as this collection's mods read it on Default (Steam) or without this mod
    /// (each mod's Lang class does the same): the game's own when it is Chinese, Vietnamese when
    /// it is English and the Steam client is in Vietnamese, else English. The game's own Steam
    /// language can never be Vietnamese, as the game does not offer it, so there the client's
    /// language is the one that counts. Taken from Steam once it is running, before that from the setting Steam keeps in
    /// the registry.
    /// </summary>
    internal static class SteamLanguage
    {
        private static bool? steamVi;
        private static bool? registryVi;

        /// <summary>The code of the game's own language as Steam sets it, Chinese or English (read on
        /// Default (Steam), where this mod leaves the game's answer alone).</summary>
        internal static string GameCode
        {
            get
            {
                try { return Plugin.CodeOf(Localization.GetLanguage()); }
                catch (Exception) { return "en"; }
            }
        }

        /// <summary>What the mods show on Default (Steam): the game's language (Chinese or English,
        /// see <see cref="GameCode"/>), and Vietnamese when that is English and the Steam client is
        /// in Vietnamese.</summary>
        internal static string ModsCode
        {
            get
            {
                string game = GameCode;
                return game == "en" && Vietnamese ? "vi" : game;
            }
        }

        internal static bool Vietnamese
        {
            get
            {
                if (steamVi.HasValue) return steamVi.Value;
                string language = null;
                try { language = ClientLanguage(); }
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
        private static string ClientLanguage()
        {
            return SteamPlayerManager.Initialized ? SteamUtils.GetSteamUILanguage() : null;
        }

        private static bool IsVietnamese(string language)
        {
            return string.Equals(language, "vietnamese", StringComparison.OrdinalIgnoreCase);
        }
    }
}
