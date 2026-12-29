using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace EmoteSync
{
    /// <summary>
    /// Reads the emote settings of Arcade MOD (HostTools). The DLL updates itself and from 2.1 on its
    /// members' names are scrambled anew in each build, so the settings are read from its config
    /// (the section and setting names players see in its .cfg), and the two methods needed are found
    /// by their signature in the classes whose names it keeps.
    /// </summary>
    internal static class HostTools
    {
        internal const string Guid = "com.ch3ngyz.plugin.HostUtilities";

        internal enum Mode { Keep = 0, CustomText = 1, VoicePackName = 2 }

        /// <summary>HostTools' UpdateEmoteWheel postfix, which rewrites bubbles with local settings.</summary>
        internal static MethodInfo TextPostfix;
        internal static readonly MethodInfo UpdateWheel = AccessTools.Method(typeof(ClientEmoteWheel), "UpdateEmoteWheel");
        /// <summary>HostTools rewrites bubbles at all (it leaves its emote text off in score mode).</summary>
        internal static bool TextOn;

        private const string WheelSection = "Config_Range_Emote_Wheel";
        private const string TextSection = "Config_Range_Emote_Custom_Text";

        private static ConfigFile s_config;
        private static MethodInfo s_voiceName;
        // HostTools' words for each setting value, by its name and language: a config written by an
        // older HostTools can hold the shown words instead of the name.
        private static Dictionary<string, Dictionary<string, string>> s_words;

        internal static bool Init()
        {
            try
            {
                Type text = AccessTools.TypeByName("HostUtilities.CustomizationEmoteText");
                Type audio = AccessTools.TypeByName("HostUtilities.CustomizationAudioPack");
                BepInEx.PluginInfo info;
                if (text == null || audio == null ||
                    !BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out info) || info.Instance == null) return false;

                s_config = info.Instance.Config;
                TextPostfix = OnlyMethod(text, typeof(void), typeof(ClientEmoteWheel).MakeByRefType());
                s_voiceName = OnlyMethod(audio, typeof(bool), typeof(GameOneShotAudioTag), typeof(string).MakeByRefType());
                if (TextPostfix == null || s_voiceName == null) return false;
                s_words = FindWords(text.Assembly);

                Patches patches = Harmony.GetPatchInfo(UpdateWheel);
                TextOn = patches != null && patches.Postfixes.Any(p => p.PatchMethod == TextPostfix);
                foreach (string setting in Emotes.Settings)   // it has none of them when its emote text is off
                {
                    if (!TextOn || (Entry(WheelSection, setting) != null && Entry(TextSection, setting) != null)) continue;
                    Plugin.Log.LogWarning("Arcade MOD (HostTools) không có mục " + setting + ".");
                    return false;
                }
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Đọc Arcade MOD (HostTools) thất bại: " + error.Message);
                return false;
            }
        }

        /// <summary>The one static method of a class with this signature, or null when none or several have it.</summary>
        private static MethodInfo OnlyMethod(Type type, Type returns, params Type[] parameters)
        {
            MethodInfo[] found = AccessTools.GetDeclaredMethods(type).Where(m => m.IsStatic && m.ReturnType == returns &&
                m.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters)).ToArray();
            return found.Length == 1 ? found[0] : null;
        }

        private static Dictionary<string, Dictionary<string, string>> FindWords(Assembly assembly)
        {
            foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            {
                if (type.ContainsGenericParameters) continue;
                foreach (FieldInfo field in type.GetFields(AccessTools.allDeclared))
                {
                    if (!field.IsStatic || field.FieldType != typeof(Dictionary<string, Dictionary<string, string>>)) continue;
                    var words = field.GetValue(null) as Dictionary<string, Dictionary<string, string>>;
                    if (words != null && words.ContainsKey("Use_Custom_Text")) return words;
                }
            }
            return null;
        }

        private static ConfigEntry<string> Entry(string section, string setting)
        {
            ConfigEntry<string> entry;
            return s_config.TryGetEntry(section, setting, out entry) ? entry : null;
        }

        /// <summary>
        /// HostTools' setting that applies to an emote on this machine. The OK bubble follows
        /// Emote_Good when this game runs in Chinese (where the bubble reads "好！", which is what
        /// HostTools matches Emote_Good on) and Emote_OK otherwise.
        /// </summary>
        private static string SettingFor(int emote)
        {
            return emote == Emotes.OK && GameIsChinese() ? Emotes.ChineseOKSetting : Emotes.Settings[emote];
        }

        /// <summary>The emote whose bubble HostTools recognises by this exact text (its custom text's
        /// default), or -1.</summary>
        internal static int EmoteForDefaultText(string shown)
        {
            for (int e = 0; e < Emotes.Count; e++)
                if (IsDefaultText(Emotes.Settings[e], shown)) return e;
            return IsDefaultText(Emotes.ChineseOKSetting, shown) ? Emotes.OK : Emotes.None;
        }

        private static bool IsDefaultText(string setting, string shown)
        {
            ConfigEntry<string> entry = Entry(TextSection, setting);
            return entry != null && shown.Equals(entry.DefaultValue);
        }

        /// <summary>
        /// This machine's emote settings, resolved per game emote, or null when HostTools hasn't
        /// turned its emote text feature on (it leaves it off in score mode).
        /// </summary>
        internal static EmoteProfile ReadLocal()
        {
            if (Entry(WheelSection, Emotes.Settings[0]) == null) return null;
            ConfigEntry<int> size;
            ConfigEntry<Color> colour;

            var profile = new EmoteProfile();
            if (s_config.TryGetEntry(WheelSection, "Emote_Font_Size", out size)) profile.FontSize = size.Value;
            if (s_config.TryGetEntry(WheelSection, "Emote_Font_Color", out colour)) profile.Colour = colour.Value;
            for (int e = 0; e < Emotes.Count; e++)
            {
                string setting = SettingFor(e);
                ConfigEntry<string> mode = Entry(WheelSection, setting), custom = Entry(TextSection, setting);
                if (mode == null) profile.Modes[e] = Mode.Keep;
                else if (Matches(mode.Value, "Use_Custom_Text")) profile.Modes[e] = Mode.CustomText;
                else if (Matches(mode.Value, "Use_Voice_Pack_File_Name")) profile.Modes[e] = Mode.VoicePackName;
                else profile.Modes[e] = Mode.Keep;
                profile.Texts[e] = custom != null ? custom.Value ?? "" : "";
            }
            return profile;
        }

        /// <summary>The voice-pack file name HostTools last picked for this sound ("" when none).</summary>
        internal static string VoiceName(GameOneShotAudioTag tag)
        {
            object[] args = { tag, null };
            bool found = (bool)s_voiceName.Invoke(null, args);
            string name = args[1] as string;
            return found && !string.IsNullOrEmpty(name) ? name : "";
        }

        private static bool GameIsChinese()
        {
            try
            {
                SupportedLanguages language = Localization.GetLanguage();
                return language == SupportedLanguages.Chinese || language == SupportedLanguages.ChineseTraditional;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Matches(string value, string choice)
        {
            Dictionary<string, string> words;
            return value == choice || (s_words != null && s_words.TryGetValue(choice, out words) && words.ContainsValue(value));
        }
    }
}
