using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace ChefSkills
{
    /// <summary>
    /// MOD Settings (OC2ModSettings) and BepInEx's ConfigurationManager read these fields by name
    /// from a config entry's tags: the name shown, and how the value is written.
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public Func<object, string> ObjToStr;
        public int? Order;
        /// <summary>MOD Settings lists sections by this, highest first: General, Specials,
        /// Controls, Display.</summary>
        public int? CategoryOrder;
        public bool? Browsable;
    }

    /// <summary>
    /// A controller button a binding can use. None: no button (for the skill button, the game's
    /// EMOTE, as before 4.4.0); Emote: the game's EMOTE button, chosen on purpose. Settings are
    /// saved by name, so new entries go at the end.
    /// </summary>
    internal enum PadKey { None, A, B, X, Y, LB, RB, LT, RT, Back, LS, RS, DPadUp, DPadDown, DPadLeft, DPadRight, Emote }

    /// <summary>Which binding a capture on the skill screen sets.</summary>
    internal enum CaptureTarget { Skill, Details, Switch, Skill2 }

    /// <summary>
    /// The skill key (uses the active in SLOT 1 of a chef's skill bar), the skill 2 key (SLOT 2),
    /// the switch key (the two actives trade slots) and the skill info key (shows or hides that
    /// player's skill details in a level). Each has a keyboard key (<c>[Controls] SkillKey</c>,
    /// <c>DetailsKey</c>) and a controller button (<c>SkillButton</c>, <c>DetailsButton</c>), so
    /// players on the keyboard and on controllers keep their own. Any key or button works,
    /// shoulders, triggers, d-pad and stick clicks included. Both are set by pressing them: on the
    /// skill screen's key rows, or in MOD Settings.
    ///
    /// A controller button is read from each player's own controller through the game's input
    /// layer (and, on a controller shared by two players, only for the player whose half has it),
    /// so local players never trigger each other's chef. The skill key's default (None) is the
    /// game's EMOTE button; the right-hand player of a shared keyboard keeps EMOTE too.
    ///
    /// Also here: each player's LOCK IN button on the skill screen, chosen so it is never one of
    /// that player's other menu buttons.
    /// </summary>
    internal static class SpecialInput
    {
        private const int FirstJoystickCode = (int)KeyCode.JoystickButton0;
        private const int ButtonsPerJoystick = 20;

        private static ConfigEntry<KeyCode> s_key;
        private static ConfigEntry<KeyCode> s_detailsKey;
        private static ConfigEntry<PadKey> s_button;
        private static ConfigEntry<KeyCode> s_key2;
        private static ConfigEntry<PadKey> s_button2;
        private static ConfigEntry<PadKey> s_detailsButton;
        private static ConfigEntry<KeyCode> s_switchKey;
        private static ConfigEntry<KeyCode> s_switchKeyRight;
        private static ConfigEntry<PadKey> s_switchButton;
        private static ConfigEntry<int> s_inputLayout;
        private static ConfigEntry<bool> s_switchAfterUse;

        /// <summary>With two actives: after the one in SLOT 1 is used, the two trade slots by themselves.</summary>
        internal static bool SwitchAfterUse
        {
            get { return s_switchAfterUse != null && s_switchAfterUse.Value; }
        }

        /// <summary>The controller defaults since 4.4.0: SKILL on RB, SWITCH on RT (mirrored on a left half).</summary>
        private const PadKey DefaultSkillButton = PadKey.RB, DefaultSwitchButton = PadKey.RT;
        /// <summary>The SKILL 2 button's default: LB (the left half of a shared controller mirrors it to RB).</summary>
        private const PadKey DefaultSkill2Button = PadKey.LB;
        private const int CurrentInputLayout = 2;

        // When a default button is one the game already uses for this player, the next of these
        // that is free on their half of the controller is used instead (as LOCK IN does).
        private static readonly ControlPadInput.Button[] SkillFallbacks =
        {
            ControlPadInput.Button.RB, ControlPadInput.Button.LB, ControlPadInput.Button.RTrigger, ControlPadInput.Button.LTrigger,
            ControlPadInput.Button.RightAnalog, ControlPadInput.Button.LeftAnalog,
            ControlPadInput.Button.DPadUp, ControlPadInput.Button.DPadRight,
        };
        private static readonly ControlPadInput.Button[] Skill2Fallbacks =
        {
            ControlPadInput.Button.LB, ControlPadInput.Button.RB, ControlPadInput.Button.LTrigger, ControlPadInput.Button.RTrigger,
            ControlPadInput.Button.LeftAnalog, ControlPadInput.Button.RightAnalog,
            ControlPadInput.Button.DPadLeft, ControlPadInput.Button.DPadDown,
        };
        private static readonly ControlPadInput.Button[] SwitchFallbacks =
        {
            ControlPadInput.Button.RTrigger, ControlPadInput.Button.LTrigger, ControlPadInput.Button.RB, ControlPadInput.Button.LB,
            ControlPadInput.Button.LeftAnalog, ControlPadInput.Button.RightAnalog,
            ControlPadInput.Button.DPadDown, ControlPadInput.Button.DPadLeft,
        };

        // Keyboard SWITCH KEY when none is set: the first of these the game doesn't use (left or
        // whole keyboard; the right-hand player of a shared keyboard).
        private static readonly KeyCode[] SwitchKeyChoices =
        {
            KeyCode.Q, KeyCode.R, KeyCode.F, KeyCode.Z, KeyCode.X, KeyCode.C, KeyCode.G,
        };
        private static readonly KeyCode[] SwitchKeyRightChoices =
        {
            KeyCode.RightControl, KeyCode.Period, KeyCode.Comma, KeyCode.Semicolon, KeyCode.Quote, KeyCode.O, KeyCode.U,
            KeyCode.Keypad0,
        };

        // The game's button for each PadKey.
        private static readonly ControlPadInput.Button[] PadButtons =
        {
            ControlPadInput.Button.Invalid, ControlPadInput.Button.A, ControlPadInput.Button.B, ControlPadInput.Button.X,
            ControlPadInput.Button.Y, ControlPadInput.Button.LB, ControlPadInput.Button.RB, ControlPadInput.Button.LTrigger,
            ControlPadInput.Button.RTrigger, ControlPadInput.Button.Back, ControlPadInput.Button.LeftAnalog,
            ControlPadInput.Button.RightAnalog, ControlPadInput.Button.DPadUp, ControlPadInput.Button.DPadDown,
            ControlPadInput.Button.DPadLeft, ControlPadInput.Button.DPadRight,
        };

        // Unity / DirectInput button numbers, as older versions stored a controller button in the key setting.
        private static readonly ControlPadInput.Button[] LegacyButtons =
        {
            ControlPadInput.Button.A, ControlPadInput.Button.B, ControlPadInput.Button.X, ControlPadInput.Button.Y,
            ControlPadInput.Button.LB, ControlPadInput.Button.RB, ControlPadInput.Button.Back, ControlPadInput.Button.Start,
            ControlPadInput.Button.LeftAnalog, ControlPadInput.Button.RightAnalog,
        };

        // Each half of a controller shared by two players (the game's PadSidednessDefinition).
        private static readonly ControlPadInput.Button[] LeftSide =
        {
            ControlPadInput.Button.LB, ControlPadInput.Button.LTrigger, ControlPadInput.Button.Back, ControlPadInput.Button.LeftAnalog,
            ControlPadInput.Button.DPadLeft, ControlPadInput.Button.DPadRight, ControlPadInput.Button.DPadUp, ControlPadInput.Button.DPadDown,
        };
        private static readonly ControlPadInput.Button[] RightSide =
        {
            ControlPadInput.Button.RB, ControlPadInput.Button.RTrigger, ControlPadInput.Button.A, ControlPadInput.Button.B,
            ControlPadInput.Button.X, ControlPadInput.Button.Y, ControlPadInput.Button.Start, ControlPadInput.Button.RightAnalog,
        };

        internal static void Bind(ConfigFile config)
        {
            s_key = config.Bind(Lang.Key("Controls", "Điều khiển"), "SkillKey", KeyCode.None, new ConfigDescription(
                Lang.T("Keyboard: the key that uses the active special in SLOT 1 of your skill bar (any key). None = the game's EMOTE key. " +
                    "Press Rebind, then the key; Backspace clears it. Also set on the skill screen's SKILL KEY row.",
                    "Bàn phím: phím dùng kỹ năng chủ động ở Ô 1 trên thanh kỹ năng (phím nào cũng được). Để trống thì dùng phím " +
                    "BIỂU CẢM của game. Bấm Đổi phím rồi bấm phím muốn dùng; Backspace để xóa. Chỉnh được cả ở dòng PHÍM KỸ NĂNG của bảng chọn kỹ năng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill key (keyboard)", "Phím kỹ năng (bàn phím)"), ObjToStr = FormatSkillKey, Order = 0, CategoryOrder = 20 }));
            s_button = config.Bind(Lang.Key("Controls", "Điều khiển"), "SkillButton", DefaultSkillButton, new ConfigDescription(
                Lang.T("Controller: the button that uses the active special in SLOT 1 of your skill bar (any button: shoulders, triggers, d-pad and stick clicks too). " +
                    "Default RB (LB on the left half of a shared controller; another free button if the game uses it, e.g. to switch chefs alone). " +
                    "Emote = the game's EMOTE button (Y). Each player's own controller is read. " +
                    "Also set on the skill screen's SKILL KEY row by pressing the button.",
                    "Tay cầm: nút dùng kỹ năng chủ động ở Ô 1 trên thanh kỹ năng (nút nào cũng được, kể cả vai, cò, d-pad " +
                    "và bấm cần analog). Mặc định là RB (hai người chung một tay cầm thì nửa trái là LB; nếu game đã dùng " +
                    "nút đó, ví dụ để đổi đầu bếp khi chơi một mình, thì lấy một nút trống khác). BIỂU CẢM (Y) = nút biểu " +
                    "cảm của game. Ai bấm trên tay cầm của người nấy. Chỉnh được cả ở dòng PHÍM KỸ NĂNG của bảng chọn kỹ năng: chọn dòng đó rồi bấm nút muốn dùng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill button (controller)", "Nút kỹ năng (tay cầm)"), ObjToStr = FormatSkillButton, Order = -1, CategoryOrder = 20 }));
            s_detailsKey = config.Bind(Lang.Key("Controls", "Điều khiển"), "DetailsKey", KeyCode.Tab, new ConfigDescription(
                Lang.T("Keyboard: the key that shows or hides your skills' details during a level (any key). " +
                    "Press Rebind, then the key; Backspace clears it (no key). Also set on the skill screen's INFO KEY row.",
                    "Bàn phím: phím hiện/ẩn chi tiết kỹ năng khi đang chơi (phím nào cũng được). Bấm Đổi phím " +
                    "rồi bấm phím muốn dùng; Backspace để bỏ phím. Chỉnh được cả ở dòng PHÍM XEM của bảng chọn kỹ năng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill info key (keyboard)", "Phím xem kỹ năng (bàn phím)"), ObjToStr = FormatDetailsKey, Order = -8, CategoryOrder = 20 }));
            s_detailsButton = config.Bind(Lang.Key("Controls", "Điều khiển"), "DetailsButton", PadKey.None, new ConfigDescription(
                Lang.T("Controller: the button that shows or hides your skills' details during a level (any button; Back or a stick " +
                    "click work well). None = no button. Also set on the skill screen's INFO KEY row by pressing the button.",
                    "Tay cầm: nút hiện/ẩn chi tiết kỹ năng khi đang chơi (nút nào cũng được; Back hoặc bấm cần analog là tiện " +
                    "nhất). Không có = không dùng nút. Chỉnh được cả ở dòng PHÍM XEM của bảng chọn kỹ năng: chọn dòng đó rồi bấm nút muốn dùng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill info button (controller)", "Nút xem kỹ năng (tay cầm)"), ObjToStr = FormatDetailsButton, Order = -9, CategoryOrder = 20 }));

            s_switchButton = config.Bind(Lang.Key("Controls", "Điều khiển"), "SwitchButton", DefaultSwitchButton, new ConfigDescription(
                Lang.T("Controller: the button that makes your two active specials trade slots on the skill bar (SLOT 1 and SLOT 2). Default RT (LT on the left half " +
                    "of a shared controller; another free button if the game uses it). None = no button. " +
                    "Also set on the skill screen's SWITCH KEY row by pressing the button.",
                    "Tay cầm: nút đổi chỗ hai kỹ năng chủ động trên thanh kỹ năng (Ô 1 và Ô 2). Mặc định là RT (hai " +
                    "người chung một tay cầm thì nửa trái là LT; nếu game đã dùng nút đó thì lấy một nút trống khác). " +
                    "Không có = không dùng nút. Chỉnh được cả ở dòng PHÍM ĐỔI của bảng chọn kỹ năng: chọn dòng đó rồi bấm nút muốn dùng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Switch button (controller)", "Nút đổi (tay cầm)"), ObjToStr = FormatSwitchButton, Order = -6, CategoryOrder = 20 }));
            s_switchKey = config.Bind(Lang.Key("Controls", "Điều khiển"), "SwitchKey", KeyCode.None, new ConfigDescription(
                Lang.T("Keyboard: the key that makes your two active specials trade slots on the skill bar (SLOT 1 and SLOT 2). None = the first of Q, R, F, Z, X, C, G " +
                    "the game doesn't use. Also set on the skill screen's SWITCH KEY row.",
                    "Bàn phím: phím đổi chỗ hai kỹ năng chủ động trên thanh kỹ năng (Ô 1 và Ô 2). Tự động = phím " +
                    "đầu tiên trong Q, R, F, Z, X, C, G mà game không dùng. Chỉnh được cả ở dòng PHÍM ĐỔI của bảng chọn kỹ năng."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Switch key (keyboard)", "Phím đổi (bàn phím)"), ObjToStr = FormatSwitchKey, Order = -4, CategoryOrder = 20 }));
            s_switchKeyRight = config.Bind(Lang.Key("Controls", "Điều khiển"), "SwitchKeyRight", KeyCode.None, new ConfigDescription(
                Lang.T("Keyboard, the right-hand player of a shared keyboard: the switch key. None = the first of R CONTROL, " +
                    "PERIOD, COMMA, SEMICOLON, QUOTE, O, U, NUM 0 the game doesn't use. Also set on that player's SWITCH KEY row.",
                    "Hai người chung bàn phím: phím đổi của người ngồi bên phải. Tự động = phím đầu tiên trong R CONTROL, " +
                    "PERIOD, COMMA, SEMICOLON, QUOTE, O, U, NUM 0 mà game không dùng. Chỉnh được cả ở dòng PHÍM ĐỔI của người đó."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Switch key (right-hand keyboard player)", "Phím đổi (người chơi bên phải bàn phím)"), ObjToStr = FormatSwitchKeyRight, Order = -5, CategoryOrder = 20 }));
            s_button2 = config.Bind(Lang.Key("Controls", "Điều khiển"), "Skill2Button", DefaultSkill2Button, new ConfigDescription(
                Lang.T("Controller: the button that uses the active special in SLOT 2 of your skill bar (the Skill button uses SLOT 1; " +
                    "the Switch button makes the two trade slots). Default LB (on the left half of a shared controller, where the Skill " +
                    "button is LB, the next free button there; another free button too if the game or your other buttons use it). None = no button.",
                    "Tay cầm: nút dùng kỹ năng chủ động ở Ô 2 trên thanh kỹ năng (Nút kỹ năng dùng Ô 1; Nút đổi cho hai " +
                    "ô đổi chỗ). Mặc định là LB (hai người chung một tay cầm thì nửa trái đã lấy LB làm Nút kỹ năng, nên " +
                    "lấy nút trống kế tiếp ở nửa đó; nếu game hay các nút khác của bạn đã dùng thì cũng lấy nút trống khác). Không có = không dùng nút."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill 2 button (controller)", "Nút kỹ năng 2 (tay cầm)"), ObjToStr = FormatSkill2Button, Order = -3, CategoryOrder = 20 }));
            s_key2 = config.Bind(Lang.Key("Controls", "Điều khiển"), "Skill2Key", KeyCode.None, new ConfigDescription(
                Lang.T("Keyboard: the key that uses the active special in SLOT 2 of your skill bar (the Skill key uses SLOT 1; the Switch key " +
                    "makes the two trade slots) (any key; pick one yourself). None = no key: reach SLOT 2 with the Switch key. " +
                    "Not for the right-hand player of a shared keyboard. Press Rebind, then the key; Backspace clears it.",
                    "Bàn phím: phím dùng kỹ năng chủ động ở Ô 2 trên thanh kỹ năng (Phím kỹ năng dùng Ô 1; Phím đổi cho hai " +
                    "ô đổi chỗ). Phím nào cũng được, bạn tự chọn. Không có = không dùng phím: muốn dùng Ô 2 thì bấm Phím " +
                    "đổi trước. Người ngồi bên phải khi chung bàn phím không dùng được phím này. Bấm Đổi phím rồi bấm phím muốn dùng; Backspace để xóa."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Skill 2 key (keyboard)", "Phím kỹ năng 2 (bàn phím)"), ObjToStr = FormatSkill2Key, Order = -2, CategoryOrder = 20 }));
            s_inputLayout = config.Bind(Lang.Key("Controls", "Điều khiển"), "InputLayout", 0, new ConfigDescription(
                Lang.T("Which version of the default buttons this file has been moved to (set by the mod).",
                    "Phiên bản nút mặc định mà tệp này đã được chuyển sang (do mod tự đặt)."),
                null,
                new ConfigurationManagerAttributes { Browsable = false, CategoryOrder = 20 }));
            s_switchAfterUse = config.Bind(Lang.Key("Controls", "Điều khiển"), "SwitchAfterUse", false, new ConfigDescription(
                Lang.T("With two actives: after the one in SLOT 1 is used, the two trade slots by themselves, so the SKILL KEY uses the other next.",
                    "Khi có hai kỹ năng chủ động: dùng xong kỹ năng ở Ô 1 thì hai ô tự đổi chỗ, lần sau PHÍM KỸ NĂNG sẽ dùng kỹ năng còn lại."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.T("Switch after use", "Tự đổi sau khi dùng"), Order = -7, CategoryOrder = 20 }));
            MigrateLayout();

            // Older versions kept a controller button in the key setting: move it to the button setting.
            Migrate(s_key, s_button);
            Migrate(s_detailsKey, s_detailsButton);
            Migrate(s_key2, s_button2);
            s_key.SettingChanged += delegate { Migrate(s_key, s_button); };
            s_detailsKey.SettingChanged += delegate { Migrate(s_detailsKey, s_detailsButton); };
            s_key2.SettingChanged += delegate { Migrate(s_key2, s_button2); };
        }

        /// <summary>
        /// Once, on the first start of 4.4.0: a skill button still at the old default (None, the
        /// game's EMOTE) moves to RB. A player who chose EMOTE on purpose can't be told apart from
        /// the old default; they set it back on the SKILL KEY row (the release notes say so).
        /// </summary>
        private static void MigrateLayout()
        {
            if (s_inputLayout == null || s_inputLayout.Value >= CurrentInputLayout) return;
            if (s_button != null && s_button.Value == PadKey.None)
            {
                s_button.Value = DefaultSkillButton;
                Plugin.Log.LogInfo("Nút kỹ năng (tay cầm) chuyển từ BIỂU CẢM sang " + DefaultSkillButton + " (4.4.0). Chọn lại BIỂU CẢM ở hàng PHÍM KỸ NĂNG nếu muốn.");
            }
            s_inputLayout.Value = CurrentInputLayout;
            Save(s_inputLayout.ConfigFile);
        }

        private static void Migrate(ConfigEntry<KeyCode> key, ConfigEntry<PadKey> button)
        {
            if (key == null || button == null || !IsJoystick(key.Value)) return;
            int index = ((int)key.Value - FirstJoystickCode) % ButtonsPerJoystick;
            ControlPadInput.Button legacy = index < LegacyButtons.Length ? LegacyButtons[index] : ControlPadInput.Button.Invalid;
            PadKey moved = ToPadKey(legacy);
            key.Value = KeyCode.None;
            if (moved != PadKey.None) button.Value = moved;
            Plugin.Log.LogInfo("Đã chuyển nút tay cầm sang cài đặt riêng cho tay cầm: " + key.Definition.Key + " -> " + button.Definition.Key + " = " + moved);
        }

        // --- settings as shown ------------------------------------------------------------------

        private static string FormatSkillKey(object value)
        {
            KeyCode key = value is KeyCode ? (KeyCode)value : KeyCode.None;
            if (key == KeyCode.None) return Lang.T("EMOTE", "BIỂU CẢM");
            return IsJoystick(key) ? Lang.T("Controller button (moves to Skill button)", "Nút tay cầm (chuyển sang Nút kỹ năng)") : KeyName(key);
        }

        private static string FormatDetailsKey(object value)
        {
            KeyCode key = value is KeyCode ? (KeyCode)value : KeyCode.None;
            if (key == KeyCode.None) return Lang.T("None", "Không có");
            return IsJoystick(key) ? Lang.T("Controller button (moves to Skill info button)", "Nút tay cầm (chuyển sang Nút xem kỹ năng)") : KeyName(key);
        }

        private static string FormatSkillButton(object value)
        {
            PadKey key = value is PadKey ? (PadKey)value : PadKey.None;
            return key == PadKey.None || key == PadKey.Emote ? Lang.T("EMOTE (Y)", "BIỂU CẢM (Y)") : ButtonName(ToButton(key));
        }

        private static string FormatSkill2Key(object value)
        {
            KeyCode key = value is KeyCode ? (KeyCode)value : KeyCode.None;
            if (key == KeyCode.None) return Lang.T("None", "Không có");
            return IsJoystick(key) ? Lang.T("Controller button (moves to Skill 2 button)", "Nút tay cầm (chuyển sang Nút kỹ năng 2)") : KeyName(key);
        }

        private static string FormatSkill2Button(object value)
        {
            PadKey key = value is PadKey ? (PadKey)value : PadKey.None;
            return key == PadKey.None || key == PadKey.Emote ? Lang.T("None", "Không có") : ButtonName(ToButton(key));
        }

        private static string FormatSwitchButton(object value)
        {
            PadKey key = value is PadKey ? (PadKey)value : PadKey.None;
            return key == PadKey.None || key == PadKey.Emote ? Lang.T("None", "Không có") : ButtonName(ToButton(key));
        }

        private static string FormatSwitchKey(object value)
        {
            KeyCode key = value is KeyCode ? (KeyCode)value : KeyCode.None;
            return key == KeyCode.None ? Lang.F("Automatic ({0})", "Tự động ({0})", KeyName(AutoSwitchKey(false))) : KeyName(key);
        }

        private static string FormatSwitchKeyRight(object value)
        {
            KeyCode key = value is KeyCode ? (KeyCode)value : KeyCode.None;
            return key == KeyCode.None ? Lang.F("Automatic ({0})", "Tự động ({0})", KeyName(AutoSwitchKey(true))) : KeyName(key);
        }

        private static string FormatDetailsButton(object value)
        {
            PadKey key = value is PadKey ? (PadKey)value : PadKey.None;
            return key == PadKey.None ? Lang.T("None", "Không có") : ButtonName(ToButton(key));
        }

        // --- the bindings -------------------------------------------------------------------------

        private static KeyCode Key
        {
            get { return s_key != null && !IsJoystick(s_key.Value) ? s_key.Value : KeyCode.None; }
        }

        private static KeyCode Key2
        {
            get { return s_key2 != null && !IsJoystick(s_key2.Value) ? s_key2.Value : KeyCode.None; }
        }

        private static KeyCode DetailsKey
        {
            get { return s_detailsKey != null && !IsJoystick(s_detailsKey.Value) ? s_detailsKey.Value : KeyCode.None; }
        }

        /// <summary>The skill button as set (Invalid: the game's EMOTE).</summary>
        private static ControlPadInput.Button Button
        {
            get { return s_button != null ? ToButton(s_button.Value) : ControlPadInput.Button.Invalid; }
        }

        private static ControlPadInput.Button DetailsButton
        {
            get { return s_detailsButton != null ? ToButton(s_detailsButton.Value) : ControlPadInput.Button.Invalid; }
        }

        private static bool IsJoystick(KeyCode key)
        {
            return (int)key >= FirstJoystickCode;
        }

        private static ControlPadInput.Button ToButton(PadKey key)
        {
            int index = (int)key;
            return index > 0 && index < PadButtons.Length ? PadButtons[index] : ControlPadInput.Button.Invalid;
        }

        private static PadKey ToPadKey(ControlPadInput.Button button)
        {
            int index = Array.IndexOf(PadButtons, button);
            return index > 0 ? (PadKey)index : PadKey.None;
        }

        // --- players' controls --------------------------------------------------------------------

        /// <summary>True when the player plays on the keyboard (false if unknown).</summary>
        internal static bool IsKeyboard(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            return Device(player, out keyboard, out side, out pad) && keyboard;
        }

        /// <summary>The player's controls: keyboard or a controller, which half of it (Both when not shared), and its number.</summary>
        private static bool Device(PlayerInputLookup.Player player, out bool keyboard, out PadSide side, out ControlPadInput.PadNum pad)
        {
            keyboard = false;
            side = PadSide.Both;
            pad = ControlPadInput.PadNum.Invalid;
            try
            {
                GameInputConfig config = PlayerInputLookup.GetInputConfig();
                PlayerGameInput input = config != null ? config.GetInputData(player) : null;
                if (input == null) return false;
                pad = input.Pad;
                keyboard = KeyboardUtils.IsKeyboard(input);
                side = input.Side;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Is this button on the player's half of a shared controller (always, on an unshared one)?</summary>
        private static bool OnSide(PadSide side, ControlPadInput.Button button)
        {
            if (button == ControlPadInput.Button.Invalid) return false;
            if (side == PadSide.Left) return Array.IndexOf(LeftSide, button) >= 0;
            if (side == PadSide.Right) return Array.IndexOf(RightSide, button) >= 0;
            return true;
        }

        private static bool PadDown(ControlPadInput.PadNum pad, ControlPadInput.Button button)
        {
            if (button == ControlPadInput.Button.Invalid) return false;
            try
            {
                return Singleton<PCPadInputProvider>.Get().IsDown(pad, button);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // --- which controller buttons a player really gets ---------------------------------------

        // Players playing alone with two chefs (the game's chef switch is then in use).
        private static readonly HashSet<PlayerInputLookup.Player> s_solo = new HashSet<PlayerInputLookup.Player>();

        /// <summary>This player controls two chefs (set by the skill screen and the kitchen).</summary>
        internal static void SetSolo(PlayerInputLookup.Player player, bool solo)
        {
            if (solo ? s_solo.Add(player) : s_solo.Remove(player)) ForgetResolved();
        }

        // The buttons and keys are read every frame but only change with settings, solo play or the
        // game's bindings: worked out at most once a second (and at once after a setting changes).
        private const float ResolveSeconds = 1f;

        private sealed class Resolved
        {
            public float At;
            public PadSide Side;
            public ControlPadInput.Button[] Buttons;
        }

        private static readonly Dictionary<PlayerInputLookup.Player, Resolved> s_resolved =
            new Dictionary<PlayerInputLookup.Player, Resolved>();
        private static readonly KeyCode[] s_switchKeys = new KeyCode[2];
        private static readonly float[] s_switchKeysAt = { -100f, -100f };

        private static void ForgetResolved()
        {
            s_resolved.Clear();
            s_switchKeysAt[0] = s_switchKeysAt[1] = -100f;
        }

        /// <summary>
        /// This controller player's skill button ([0]; Invalid = the game's EMOTE) and switch
        /// button ([1]; Invalid = none) and skill 2 button ([2]; Invalid = none), on their half of the controller.
        /// </summary>
        private static ControlPadInput.Button[] PadButtonsFor(PlayerInputLookup.Player player, PadSide side)
        {
            Resolved cached;
            if (s_resolved.TryGetValue(player, out cached) && cached.Side == side && Time.unscaledTime - cached.At < ResolveSeconds)
                return cached.Buttons;
            HashSet<ControlPadInput.Button> game = GameButtons(player);
            PadKey skillSetting = s_button != null ? s_button.Value : DefaultSkillButton;
            PadKey switchSetting = s_switchButton != null ? s_switchButton.Value : DefaultSwitchButton;
            ControlPadInput.Button skill = skillSetting == PadKey.None || skillSetting == PadKey.Emote
                ? ControlPadInput.Button.Invalid
                : Resolve(side, skillSetting, DefaultSkillButton, SkillFallbacks, game, ControlPadInput.Button.Invalid);
            ControlPadInput.Button change = switchSetting == PadKey.None || switchSetting == PadKey.Emote
                ? ControlPadInput.Button.Invalid
                : Resolve(side, switchSetting, DefaultSwitchButton, SwitchFallbacks, game,
                    skill == ControlPadInput.Button.Invalid ? ControlPadInput.Button.Y : skill);
            // SKILL 2: never the skill or switch button, nor the game's or the info button, unless chosen.
            var taken = new HashSet<ControlPadInput.Button>(game) { change, DetailsButton };
            PadKey skill2Setting = s_button2 != null ? s_button2.Value : DefaultSkill2Button;
            ControlPadInput.Button second = skill2Setting == PadKey.None || skill2Setting == PadKey.Emote
                ? ControlPadInput.Button.Invalid
                : Resolve(side, skill2Setting, DefaultSkill2Button, Skill2Fallbacks, taken,
                    skill == ControlPadInput.Button.Invalid ? ControlPadInput.Button.Y : skill);
            if (second == change) second = ControlPadInput.Button.Invalid;
            var result = new[] { skill, change, second };
            s_resolved[player] = new Resolved { At = Time.unscaledTime, Side = side, Buttons = result };
            return result;
        }

        /// <summary>
        /// A setting as a button on the player's half: mirrored (RB to LB, RT to LT) when it is on
        /// the other half; and when it is still the default and the game uses it (or it is
        /// <paramref name="avoid"/>), the first free fallback instead.
        /// </summary>
        private static ControlPadInput.Button Resolve(PadSide side, PadKey setting, PadKey fallbackFor,
            ControlPadInput.Button[] fallbacks, HashSet<ControlPadInput.Button> game, ControlPadInput.Button avoid)
        {
            ControlPadInput.Button button = ToButton(setting);
            if (!OnSide(side, button)) button = Mirror(button);
            if (!OnSide(side, button)) button = ControlPadInput.Button.Invalid;
            bool isDefault = setting == fallbackFor;
            // A button the player chose is kept even if the game uses it; the default steps aside.
            // One that can't be used here (the other half, the other binding) falls back too.
            if (button != ControlPadInput.Button.Invalid && button != avoid && !(isDefault && game.Contains(button))) return button;
            foreach (ControlPadInput.Button choice in fallbacks)
            {
                ControlPadInput.Button candidate = OnSide(side, choice) ? choice : Mirror(choice);
                if (OnSide(side, candidate) && candidate != avoid && !game.Contains(candidate)) return candidate;
            }
            return ControlPadInput.Button.Invalid;
        }

        private static ControlPadInput.Button Mirror(ControlPadInput.Button button)
        {
            switch (button)
            {
                case ControlPadInput.Button.RB: return ControlPadInput.Button.LB;
                case ControlPadInput.Button.LB: return ControlPadInput.Button.RB;
                case ControlPadInput.Button.RTrigger: return ControlPadInput.Button.LTrigger;
                case ControlPadInput.Button.LTrigger: return ControlPadInput.Button.RTrigger;
                default: return button;
            }
        }

        /// <summary>
        /// The controller buttons the game uses for this player in the kitchen: pick up, chop,
        /// dash, emote and pause, and, when they play alone, the chef switch.
        /// </summary>
        private static HashSet<ControlPadInput.Button> GameButtons(PlayerInputLookup.Player player)
        {
            var used = new HashSet<ControlPadInput.Button> { ControlPadInput.Button.Start };
            AddReal(used, player, AmbiPadButton.One);
            AddReal(used, player, AmbiPadButton.Two);
            AddReal(used, player, AmbiPadButton.Three);
            AddReal(used, player, AmbiPadButton.Four);
            if (s_solo.Contains(player)) AddReal(used, player, AmbiPadButton.Five);
            return used;
        }

        // --- the game's keyboard keys --------------------------------------------------------------

        private static HashSet<string> s_gameKeys;
        private static float s_gameKeysAt = -100f;

        /// <summary>Every key the game's keyboard bindings use (names, lower case), refreshed now and then.</summary>
        private static HashSet<string> GameKeys()
        {
            if (s_gameKeys != null && Time.unscaledTime - s_gameKeysAt < 5f) return s_gameKeys;
            s_gameKeysAt = Time.unscaledTime;
            var keys = new HashSet<string>();
            try
            {
                var bindings = HarmonyLib.AccessTools.Field(typeof(PCPadInputProvider), "m_UserKeyboardBindings").GetValue(null) as KeyboardBindings;
                if (bindings != null)
                    foreach (KeyboardBindingSet set in new[] { bindings.m_CombinedKeyboard, bindings.m_SplitKeyboard })
                    {
                        if (set == null) continue;
                        AddKeys(keys, set.m_ButtonBindings);
                        AddKeys(keys, set.m_PositiveValueBindings);
                        AddKeys(keys, set.m_NegativeValueBindings);
                    }
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được phím của game: " + error.Message);
            }
            s_gameKeys = keys;
            return keys;
        }

        private static void AddKeys<T>(HashSet<string> into, Dictionary<T, List<InControl.Key>> map)
        {
            if (map == null) return;
            foreach (List<InControl.Key> list in map.Values)
                if (list != null)
                    foreach (InControl.Key key in list) into.Add(NormalKeyName(key.ToString()));
        }

        /// <summary>A key name the game's and Unity's spellings share ("alpha1" and "key1" both "1").</summary>
        private static string NormalKeyName(string name)
        {
            name = name.ToLowerInvariant();
            if (name.StartsWith("alpha")) return name.Substring(5);
            if (name.StartsWith("key") && name.Length == 4 && char.IsDigit(name[3])) return name.Substring(3);
            if (name.StartsWith("keypad")) return "pad" + name.Substring(6);
            return name;
        }

        /// <summary>The keyboard SWITCH KEY used when none is set: the first choice the game and the other keys leave free.</summary>
        private static KeyCode AutoSwitchKey(bool right)
        {
            HashSet<string> game = GameKeys();
            // Both players of a shared keyboard press the same keys: keep off every key either of
            // them has (the skill and info keys, and the other side's switch key; the left side's
            // own pick never depends on the right's, so this can't loop).
            KeyCode otherSwitch = right ? SwitchKeyFor(false) : ConfiguredSwitchKey(true);
            foreach (KeyCode key in right ? SwitchKeyRightChoices : SwitchKeyChoices)
            {
                if (game.Contains(NormalKeyName(key.ToString()))) continue;
                if (key == Key || key == Key2 || key == DetailsKey || key == otherSwitch) continue;
                return key;
            }
            return KeyCode.None;
        }

        /// <summary>The switch key as set for one side (None when automatic).</summary>
        private static KeyCode ConfiguredSwitchKey(bool right)
        {
            ConfigEntry<KeyCode> entry = right ? s_switchKeyRight : s_switchKey;
            return entry != null && !IsJoystick(entry.Value) ? entry.Value : KeyCode.None;
        }

        /// <summary>The keyboard SWITCH KEY for the left (or only) player, or the right-hand one.</summary>
        private static KeyCode SwitchKeyFor(bool right)
        {
            int i = right ? 1 : 0;
            if (Time.unscaledTime - s_switchKeysAt[i] < ResolveSeconds) return s_switchKeys[i];
            KeyCode key = ConfiguredSwitchKey(right);
            s_switchKeys[i] = key != KeyCode.None ? key : AutoSwitchKey(right);
            s_switchKeysAt[i] = Time.unscaledTime;
            return s_switchKeys[i];
        }

        // --- the skill key -----------------------------------------------------------------------

        /// <summary>Is this local chef's skill button (SLOT 1) held now?</summary>
        internal static bool IsDown(ChefState state)
        {
            if (state == null || state.Controls == null || state.Provider == null) return false;
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            PlayerInputLookup.Player player = state.Provider.GetID();
            if (Device(player, out keyboard, out side, out pad))
            {
                if (keyboard && side != PadSide.Right && Key != KeyCode.None) return Input.GetKey(Key);
                if (!keyboard)
                {
                    ControlPadInput.Button button = PadButtonsFor(player, side)[0];
                    if (button != ControlPadInput.Button.Invalid) return PadDown(pad, button);
                }
            }
            PlayerControls.ControlSchemeData scheme = state.Controls.ControlScheme;
            return scheme != null && scheme.m_curseButton != null && scheme.m_curseButton.IsDown();
        }

        /// <summary>What to print for this player's skill button ("Y", "Q", "RT", "EMOTE").</summary>
        internal static string NameFor(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            bool known = Device(player, out keyboard, out side, out pad);
            if (known)
            {
                if (keyboard && side != PadSide.Right && Key != KeyCode.None) return KeyName(Key);
                if (!keyboard)
                {
                    ControlPadInput.Button button = PadButtonsFor(player, side)[0];
                    if (button != ControlPadInput.Button.Invalid) return ButtonName(button);
                }
            }
            return known && !keyboard ? Lang.T("EMOTE (Y)", "BIỂU CẢM (Y)") : Lang.T("EMOTE", "BIỂU CẢM");
        }

        // --- the skill 2 key ---------------------------------------------------------------------

        /// <summary>Is this local chef's skill 2 key (or button, SLOT 2) held now? Never for the right-hand keyboard player.</summary>
        internal static bool IsSkill2Down(ChefState state)
        {
            if (state == null || state.Provider == null) return false;
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            PlayerInputLookup.Player player = state.Provider.GetID();
            if (!Device(player, out keyboard, out side, out pad)) return false;
            if (keyboard) return side != PadSide.Right && Key2 != KeyCode.None && Input.GetKey(Key2);
            ControlPadInput.Button button = PadButtonsFor(player, side)[2];
            return button != ControlPadInput.Button.Invalid && PadDown(pad, button);
        }

        /// <summary>What to print for this player's skill 2 key ("LB", "H"), or null when they have none.</summary>
        internal static string Skill2NameFor(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad)) return null;
            if (keyboard) return side != PadSide.Right && Key2 != KeyCode.None ? KeyName(Key2) : null;
            ControlPadInput.Button button = PadButtonsFor(player, side)[2];
            return button != ControlPadInput.Button.Invalid ? ButtonName(button) : null;
        }

        // --- the switch key ----------------------------------------------------------------------

        /// <summary>Is this local chef's switch key (or button: the two actives trade slots) held now?</summary>
        internal static bool IsSwitchDown(ChefState state)
        {
            if (state == null || state.Provider == null) return false;
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            PlayerInputLookup.Player player = state.Provider.GetID();
            if (!Device(player, out keyboard, out side, out pad)) return false;
            if (keyboard)
            {
                KeyCode key = SwitchKeyFor(side == PadSide.Right);
                return key != KeyCode.None && Input.GetKey(key);
            }
            ControlPadInput.Button button = PadButtonsFor(player, side)[1];
            return button != ControlPadInput.Button.Invalid && PadDown(pad, button);
        }

        /// <summary>What to print for this player's switch key ("RT", "Q"), or null when they have none.</summary>
        internal static string SwitchNameFor(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad)) return null;
            if (keyboard)
            {
                KeyCode key = SwitchKeyFor(side == PadSide.Right);
                return key != KeyCode.None ? KeyName(key) : null;
            }
            ControlPadInput.Button button = PadButtonsFor(player, side)[1];
            return button != ControlPadInput.Button.Invalid ? ButtonName(button) : null;
        }

        // --- the skill info key ------------------------------------------------------------------

        private static readonly Dictionary<PlayerInputLookup.Player, bool> s_detailsWasDown = new Dictionary<PlayerInputLookup.Player, bool>();
        private static readonly Dictionary<PlayerInputLookup.Player, int> s_detailsFrame = new Dictionary<PlayerInputLookup.Player, int>();
        private static readonly Dictionary<PlayerInputLookup.Player, bool> s_detailsResult = new Dictionary<PlayerInputLookup.Player, bool>();

        /// <summary>
        /// Was this player's skill info key just pressed (their keyboard key, or the button on their
        /// own controller)? Call it every frame for each local player, so a press is counted once.
        /// </summary>
        internal static bool DetailsPressed(PlayerInputLookup.Player player)
        {
            int frame;
            bool result;
            if (s_detailsFrame.TryGetValue(player, out frame) && frame == Time.frameCount && s_detailsResult.TryGetValue(player, out result))
                return result;
            bool down = DetailsDown(player);
            bool was;
            s_detailsWasDown.TryGetValue(player, out was);
            result = down && !was;
            s_detailsWasDown[player] = down;
            s_detailsFrame[player] = Time.frameCount;
            s_detailsResult[player] = result;
            return result;
        }

        private static bool DetailsDown(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad)) return false;
            // Both players of a shared keyboard use the key: it only opens each one's own card.
            if (keyboard) return DetailsKey != KeyCode.None && Input.GetKey(DetailsKey);
            return OnSide(side, DetailsButton) && PadDown(pad, DetailsButton);
        }

        /// <summary>This player's skill info key to print ("TAB", "BACK"), or null when they have none.</summary>
        internal static string DetailsNameFor(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad)) return null;
            if (keyboard) return DetailsKey != KeyCode.None ? KeyName(DetailsKey) : null;
            return OnSide(side, DetailsButton) ? ButtonName(DetailsButton) : null;
        }

        // --- the skill screen's LOCK IN button ----------------------------------------------------

        // Tried in this order for a controller player's LOCK IN: the first on their half of the
        // controller that none of their other menu buttons use.
        private static readonly ControlPadInput.Button[] LockInChoices =
        {
            ControlPadInput.Button.X, ControlPadInput.Button.Y, ControlPadInput.Button.RB, ControlPadInput.Button.LB,
            ControlPadInput.Button.RTrigger, ControlPadInput.Button.LTrigger, ControlPadInput.Button.Back,
            ControlPadInput.Button.RightAnalog, ControlPadInput.Button.LeftAnalog, ControlPadInput.Button.B, ControlPadInput.Button.A,
        };

        /// <summary>The controller buttons the game gives this player for SELECT, BACK, HIDE and pause, plus the d-pad.</summary>
        private static HashSet<ControlPadInput.Button> MenuButtons(PlayerInputLookup.Player player)
        {
            var used = new HashSet<ControlPadInput.Button>
            {
                ControlPadInput.Button.DPadUp, ControlPadInput.Button.DPadDown,
                ControlPadInput.Button.DPadLeft, ControlPadInput.Button.DPadRight, ControlPadInput.Button.Start,
            };
            AddReal(used, player, AmbiPadButton.Confirm);
            AddReal(used, player, AmbiPadButton.Cancel);
            AddReal(used, player, AmbiPadButton.Four);
            AddReal(used, player, AmbiPadButton.Start);
            return used;
        }

        private static void AddReal(HashSet<ControlPadInput.Button> into, PlayerInputLookup.Player player, AmbiPadButton button)
        {
            try
            {
                GameInputConfig config = PlayerInputLookup.GetInputConfig();
                if (config == null) return;
                foreach (ControlPadInput.ButtonIdentifier id in config.GetRealButtons(player, button)) into.Add(id.button);
            }
            catch (Exception)
            {
            }
        }

        private static string RealNames(PlayerInputLookup.Player player, AmbiPadButton button)
        {
            var found = new HashSet<ControlPadInput.Button>();
            AddReal(found, player, button);
            var names = new List<string>();
            foreach (ControlPadInput.Button b in found) names.Add(b.ToString());
            return names.Count > 0 ? string.Join("/", names.ToArray()) : "-";
        }

        /// <summary>
        /// A controller player's LOCK IN button: X on a whole controller, or whichever free button
        /// their half of a shared one has. Invalid for a keyboard player (they use Enter).
        /// </summary>
        internal static ControlPadInput.Button LockInPadButton(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad) || keyboard) return ControlPadInput.Button.Invalid;
            HashSet<ControlPadInput.Button> used = MenuButtons(player);
            // Nor the player's SKILL or SWITCH button.
            foreach (ControlPadInput.Button mine in PadButtonsFor(player, side)) used.Add(mine);
            foreach (ControlPadInput.Button choice in LockInChoices)
                if (OnSide(side, choice) && !used.Contains(choice)) return choice;
            return ControlPadInput.Button.Invalid;
        }

        /// <summary>The LOCK IN button to read for this player on the skill screen (never their SELECT).</summary>
        internal static ILogicalButton LockInButton(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            bool known = Device(player, out keyboard, out side, out pad);
            if (known && keyboard)
                return new ComboLogicalButton(new ILogicalButton[]
                {
                    new LogicalKeycodeButton(KeyCode.Return, ControlPadInput.Button.Start),
                    new LogicalKeycodeButton(KeyCode.KeypadEnter, ControlPadInput.Button.Start)
                });
            ControlPadInput.Button button = known ? LockInPadButton(player) : ControlPadInput.Button.Invalid;
            if (button != ControlPadInput.Button.Invalid)
            {
                try
                {
                    return PlayerInputLookup.ConstructDebugBoundButton(pad, button);
                }
                catch (Exception error)
                {
                    Plugin.Log.LogDebug("Không tạo được nút chốt: " + error.Message);
                }
            }
            return PlayerInputLookup.GetButton(PlayerInputLookup.LogicalButtonID.UIResultsToggleProfile, player);
        }

        /// <summary>One line for the log: the player's controls and menu buttons on the skill screen.</summary>
        internal static string Describe(PlayerInputLookup.Player player)
        {
            bool keyboard;
            PadSide side;
            ControlPadInput.PadNum pad;
            if (!Device(player, out keyboard, out side, out pad)) return "không rõ thiết bị";
            if (keyboard) return "bàn phím" + (side != PadSide.Both ? " (" + side + ")" : "") + ": chọn = Space, chốt = Enter, đổi = " + SwitchKeyFor(side == PadSide.Right);
            ControlPadInput.Button lockIn = LockInPadButton(player);
            ControlPadInput.Button[] mine = PadButtonsFor(player, side);
            return "tay cầm " + pad + (side != PadSide.Both ? " (nửa " + side + ")" : "") +
                ": chọn = " + RealNames(player, AmbiPadButton.Confirm) + ", hủy = " + RealNames(player, AmbiPadButton.Cancel) +
                ", ẩn = " + RealNames(player, AmbiPadButton.Four) +
                ", chốt = " + (lockIn != ControlPadInput.Button.Invalid ? lockIn.ToString() : "nút X của game") +
                ", kỹ năng = " + (mine[0] != ControlPadInput.Button.Invalid ? mine[0].ToString() : "biểu cảm") +
                ", đổi = " + (mine[1] != ControlPadInput.Button.Invalid ? mine[1].ToString() : "không có") +
                ", đổi đầu bếp của game = " + RealNames(player, AmbiPadButton.Five);
        }

        // --- reading a pad directly (menus) -------------------------------------------------------

        /// <summary>
        /// A player's own controller read straight from the game's pad layer, for menus: the
        /// d-pad or left stick (as the game's menu directions read them), A and B. Each press
        /// counts once. Nothing for keyboard players or a pad shared by two players.
        /// </summary>
        internal sealed class PadNav
        {
            private readonly PlayerInputLookup.Player _player;
            private readonly bool[] _was = new bool[Count];
            // This frame's readings, kept to save two arrays a frame.
            private readonly bool[] _pressed = new bool[Count];
            private readonly bool[] _down = new bool[Count];
            private bool _primed;

            internal PadNav(PlayerInputLookup.Player player)
            {
                _player = player;
            }

            internal const int Up = 0, Down = 1, Left = 2, Right = 3, Select = 4, Cancel = 5;
            /// <summary>The picker's group tabs: LB / RB on a controller, Q / E on the keyboard (U / O for the right-hand player of a shared one).</summary>
            internal const int TabLeft = 6, TabRight = 7;
            private const int Count = 8;

            /// <summary>Call once a frame: which of the eight were just pressed.</summary>
            internal bool[] Poll()
            {
                bool[] pressed = _pressed;
                bool[] down = _down;
                Array.Clear(pressed, 0, Count);
                Array.Clear(down, 0, Count);
                bool keyboard;
                PadSide side;
                ControlPadInput.PadNum pad;
                if (!Device(_player, out keyboard, out side, out pad)) return pressed;
                TabChoice tabs = TabsFor(_player, keyboard, side);
                if (keyboard)
                {
                    // Only the tabs: the rest of the keyboard comes through the game's menu buttons.
                    down[TabLeft] = tabs.KeyLeft != KeyCode.None && Input.GetKey(tabs.KeyLeft);
                    down[TabRight] = tabs.KeyRight != KeyCode.None && Input.GetKey(tabs.KeyRight);
                }
                else
                {
                    if (pad == ControlPadInput.PadNum.Invalid) return pressed;
                    try
                    {
                        PCPadInputProvider provider = Singleton<PCPadInputProvider>.Get();
                        if (provider == null) return pressed;
                        if (side == PadSide.Both)
                        {
                            float stickY = provider.GetValue(pad, ControlPadInput.Value.LStickY);
                            float stickX = provider.GetValue(pad, ControlPadInput.Value.LStickX);
                            float dpadY = provider.GetValue(pad, ControlPadInput.Value.DPadY);
                            float dpadX = provider.GetValue(pad, ControlPadInput.Value.DPadX);
                            down[Up] = provider.IsDown(pad, ControlPadInput.Button.DPadUp) || stickY < -0.75f || dpadY < -0.75f;
                            down[Down] = provider.IsDown(pad, ControlPadInput.Button.DPadDown) || stickY > 0.75f || dpadY > 0.75f;
                            down[Left] = provider.IsDown(pad, ControlPadInput.Button.DPadLeft) || stickX < -0.75f || dpadX < -0.75f;
                            down[Right] = provider.IsDown(pad, ControlPadInput.Button.DPadRight) || stickX > 0.75f || dpadX > 0.75f;
                            down[Select] = provider.IsDown(pad, ControlPadInput.Button.A);
                            down[Cancel] = provider.IsDown(pad, ControlPadInput.Button.B);
                        }
                        down[TabLeft] = tabs.Left != ControlPadInput.Button.Invalid && provider.IsDown(pad, tabs.Left);
                        down[TabRight] = tabs.Right != ControlPadInput.Button.Invalid && provider.IsDown(pad, tabs.Right);
                    }
                    catch (Exception)
                    {
                        return pressed;
                    }
                }
                // The first reading only learns what is already held (the press that opened the menu).
                for (int i = 0; i < Count; i++)
                {
                    pressed[i] = _primed && down[i] && !_was[i];
                    _was[i] = down[i];
                }
                _primed = true;
                return pressed;
            }

            // The tab buttons to try, in order, on a whole controller and on each half of a shared
            // one (a half has one shoulder: its trigger is the other tab).
            private static readonly ControlPadInput.Button[] WholeTabChoices =
            {
                ControlPadInput.Button.LB, ControlPadInput.Button.RB, ControlPadInput.Button.LTrigger, ControlPadInput.Button.RTrigger,
            };
            private static readonly ControlPadInput.Button[] LeftTabChoices =
            {
                ControlPadInput.Button.LTrigger, ControlPadInput.Button.LB, ControlPadInput.Button.Back, ControlPadInput.Button.LeftAnalog,
            };
            private static readonly ControlPadInput.Button[] RightTabChoices =
            {
                ControlPadInput.Button.RB, ControlPadInput.Button.RTrigger, ControlPadInput.Button.RightAnalog,
            };

            private sealed class TabChoice
            {
                internal float At;
                internal bool Keyboard;
                internal PadSide Side;
                internal KeyCode KeyLeft, KeyRight;
                internal ControlPadInput.Button Left, Right;
            }

            private static readonly Dictionary<PlayerInputLookup.Player, TabChoice> s_tabs =
                new Dictionary<PlayerInputLookup.Player, TabChoice>();

            /// <summary>
            /// This player's tab keys, worked out again now and then (it reads the game's bindings):
            /// never one of their menu buttons (SELECT, BACK, HIDE, pause) or their LOCK IN button,
            /// on the keyboard always Q / E (U / O). Invalid when no controller button is free.
            /// </summary>
            private static TabChoice TabsFor(PlayerInputLookup.Player player, bool keyboard, PadSide side)
            {
                TabChoice choice;
                if (!s_tabs.TryGetValue(player, out choice))
                {
                    choice = new TabChoice { At = -100f };
                    s_tabs[player] = choice;
                }
                if (choice.Keyboard == keyboard && choice.Side == side && Time.unscaledTime - choice.At < 1f) return choice;
                choice.At = Time.unscaledTime;
                choice.Keyboard = keyboard;
                choice.Side = side;
                choice.KeyLeft = choice.KeyRight = KeyCode.None;
                choice.Left = choice.Right = ControlPadInput.Button.Invalid;
                if (keyboard)
                {
                    // Always Q / E (U / O): the kitchen's keys do nothing on the skill screen, and a press
                    // that is also the menu's SELECT or BACK acts as that (SkillPicker.HandleInput).
                    choice.KeyLeft = side == PadSide.Right ? KeyCode.U : KeyCode.Q;
                    choice.KeyRight = side == PadSide.Right ? KeyCode.O : KeyCode.E;
                    return choice;
                }
                HashSet<ControlPadInput.Button> used = MenuButtons(player);
                used.Add(LockInPadButton(player));
                var free = new List<ControlPadInput.Button>();
                foreach (ControlPadInput.Button button in side == PadSide.Left ? LeftTabChoices
                    : side == PadSide.Right ? RightTabChoices : WholeTabChoices)
                    if (!used.Contains(button)) free.Add(button);
                // Just one free: it goes to the next group (the tabs go round, so that reaches them all).
                if (free.Count >= 2) choice.Left = free[0];
                if (free.Count >= 1) choice.Right = free[free.Count >= 2 ? 1 : 0];
                return choice;
            }

            /// <summary>
            /// The tab keys as this player presses them: keyboard keys (<paramref name="keyboard"/> true,
            /// keyLeft/keyRight set) or controller buttons (buttonLeft/buttonRight set). A tab with no
            /// free key is KeyCode.None / Button.Invalid (the mouse still clicks the groups).
            /// </summary>
            internal static void Tabs(PlayerInputLookup.Player player, out bool keyboard, out KeyCode keyLeft, out KeyCode keyRight,
                out ControlPadInput.Button buttonLeft, out ControlPadInput.Button buttonRight)
            {
                PadSide side;
                ControlPadInput.PadNum pad;
                if (!Device(player, out keyboard, out side, out pad)) side = PadSide.Both;
                TabChoice tabs = TabsFor(player, keyboard, side);
                keyLeft = tabs.KeyLeft;
                keyRight = tabs.KeyRight;
                buttonLeft = tabs.Left;
                buttonRight = tabs.Right;
            }
        }

        // --- names ------------------------------------------------------------------------------

        internal static string KeyName(KeyCode key)
        {
            string name = key.ToString();
            if (name.StartsWith("Alpha")) return name.Substring(5);
            if (name.StartsWith("Keypad")) return "NUM " + name.Substring(6).ToUpperInvariant();
            if (name.StartsWith("Mouse")) return Lang.F("MOUSE {0}", "CHUỘT {0}", int.Parse(name.Substring(5)) + 1);
            if (name.StartsWith("Left")) return "L " + name.Substring(4).ToUpperInvariant();
            if (name.StartsWith("Right")) return "R " + name.Substring(5).ToUpperInvariant();
            return name.ToUpperInvariant();
        }

        internal static string ButtonName(ControlPadInput.Button button)
        {
            switch (button)
            {
                case ControlPadInput.Button.Invalid: return "?";
                case ControlPadInput.Button.LTrigger: return "LT";
                case ControlPadInput.Button.RTrigger: return "RT";
                case ControlPadInput.Button.LeftAnalog: return "LS";
                case ControlPadInput.Button.RightAnalog: return "RS";
                case ControlPadInput.Button.DPadUp: return Lang.T("D-PAD UP", "D-PAD LÊN");
                case ControlPadInput.Button.DPadDown: return Lang.T("D-PAD DOWN", "D-PAD XUỐNG");
                case ControlPadInput.Button.DPadLeft: return Lang.T("D-PAD LEFT", "D-PAD TRÁI");
                case ControlPadInput.Button.DPadRight: return Lang.T("D-PAD RIGHT", "D-PAD PHẢI");
                default: return button.ToString().ToUpperInvariant();
            }
        }

        // --- rebinding on the skill screen -------------------------------------------------------

        /// <summary>
        /// One player waiting to press their new skill key, switch key or skill info key: a
        /// keyboard player sets the keyboard key, a controller player the controller button.
        /// </summary>
        internal sealed class Capture
        {
            internal readonly PlayerInputLookup.Player Player;
            internal readonly CaptureTarget Target;
            /// <summary>Setting the skill info key.</summary>
            internal bool Details
            {
                get { return Target == CaptureTarget.Details; }
            }
            /// <summary>Setting the SKILL 2 key.</summary>
            internal bool Second
            {
                get { return Target == CaptureTarget.Skill2; }
            }
            /// <summary>A new key was saved.</summary>
            internal bool Saved { get; private set; }
            internal readonly bool Keyboard;
            internal readonly ControlPadInput.PadNum Pad;
            internal readonly PadSide Side;
            internal readonly float Started;
            private readonly HashSet<ControlPadInput.Button> _held = new HashSet<ControlPadInput.Button>();
            private readonly ILogicalButton[] _gameButtons;
            private bool _keysReleased;

            internal Capture(PlayerInputLookup.Player player, CaptureTarget target)
            {
                Player = player;
                Target = target;
                Started = Time.unscaledTime;
                bool keyboard;
                PadSide side;
                ControlPadInput.PadNum pad;
                Device(player, out keyboard, out side, out pad);
                Keyboard = keyboard;
                Pad = pad;
                Side = side;
                // The game's own buttons: one of these can still be picked, but the player is told
                // it also does that in the kitchen.
                var ids = new[]
                {
                    PlayerInputLookup.LogicalButtonID.PickupAndDrop, PlayerInputLookup.LogicalButtonID.WorkstationInteract,
                    PlayerInputLookup.LogicalButtonID.Dash, PlayerInputLookup.LogicalButtonID.Pause,
                    PlayerInputLookup.LogicalButtonID.PlayerSwitch,
                    PlayerInputLookup.LogicalButtonID.UIUp, PlayerInputLookup.LogicalButtonID.UIDown,
                    PlayerInputLookup.LogicalButtonID.UILeft, PlayerInputLookup.LogicalButtonID.UIRight,
                };
                var buttons = new List<ILogicalButton>();
                foreach (PlayerInputLookup.LogicalButtonID id in ids)
                {
                    try
                    {
                        ILogicalButton button = PlayerInputLookup.GetButton(id, player);
                        if (button != null) buttons.Add(button);
                    }
                    catch (Exception)
                    {
                    }
                }
                _gameButtons = buttons.ToArray();
                if (!Keyboard)
                    foreach (ControlPadInput.Button b in Enum.GetValues(typeof(ControlPadInput.Button)))
                        if (b != ControlPadInput.Button.Invalid && PadDown(Pad, b)) _held.Add(b);
            }

            /// <summary>The game uses this input for something else in the kitchen.</summary>
            private bool GameUses()
            {
                for (int i = 0; i < _gameButtons.Length; i++)
                    if (_gameButtons[i].IsDown()) return true;
                return false;
            }

            /// <summary>
            /// Call every frame. True once done: <paramref name="result"/> is a message to show
            /// ("SKILL KEY: Q", "CANCELLED", "X IS YOUR SKILL KEY").
            /// </summary>
            internal bool Poll(out string result)
            {
                result = null;
                if (Time.unscaledTime - Started > 8f)
                {
                    result = Lang.T("NO KEY PRESSED", "CHƯA BẤM PHÍM NÀO");
                    return true;
                }
                return Keyboard ? PollKeyboard(out result) : PollPad(out result);
            }

            private static string LabelOf(CaptureTarget target)
            {
                switch (target)
                {
                    case CaptureTarget.Details: return Lang.T("INFO KEY", "PHÍM XEM KỸ NĂNG");
                    case CaptureTarget.Switch: return Lang.T("SWITCH KEY", "PHÍM ĐỔI");
                    case CaptureTarget.Skill2: return Lang.T("SKILL 2 KEY", "PHÍM KỸ NĂNG 2");
                    default: return Lang.T("SKILL KEY", "PHÍM KỸ NĂNG");
                }
            }

            /// <summary>"Q IS YOUR SKILL KEY": <paramref name="name"/> is already this player's key for <paramref name="target"/>.</summary>
            private static string IsYours(string name, CaptureTarget target)
            {
                switch (target)
                {
                    case CaptureTarget.Details: return Lang.F("{0} IS YOUR INFO KEY", "{0} ĐÃ LÀ PHÍM XEM KỸ NĂNG CỦA BẠN", name);
                    case CaptureTarget.Switch: return Lang.F("{0} IS YOUR SWITCH KEY", "{0} ĐÃ LÀ PHÍM ĐỔI CỦA BẠN", name);
                    case CaptureTarget.Skill2: return Lang.F("{0} IS YOUR SKILL 2 KEY", "{0} ĐÃ LÀ PHÍM KỸ NĂNG 2 CỦA BẠN", name);
                    default: return Lang.F("{0} IS YOUR SKILL KEY", "{0} ĐÃ LÀ PHÍM KỸ NĂNG CỦA BẠN", name);
                }
            }

            private bool Done(out string result, string shown, bool gameButton)
            {
                Saved = true;
                result = gameButton
                    ? Lang.F("{0}: {1} (ALSO A GAME BUTTON)", "{0}: {1} (CŨNG LÀ NÚT CỦA GAME)", LabelOf(Target), shown)
                    : LabelOf(Target) + ": " + shown;
                return true;
            }

            private bool PollKeyboard(out string result)
            {
                result = null;
                if (!_keysReleased)
                {
                    // Wait for the key that started the capture to be let go.
                    if (Input.anyKey) return false;
                    _keysReleased = true;
                }
                if (!Input.anyKeyDown) return false;
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    result = Lang.T("CANCELLED", "ĐÃ HỦY");
                    return true;
                }
                bool right = Side == PadSide.Right;
                if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
                {
                    SaveKey(Target, right, KeyCode.None);
                    string cleared = Target == CaptureTarget.Details || Target == CaptureTarget.Skill2 ? Lang.T("NONE", "KHÔNG CÓ")
                        : Target == CaptureTarget.Switch ? Lang.F("AUTOMATIC ({0})", "TỰ ĐỘNG ({0})", KeyName(SwitchKeyFor(right)))
                        : Lang.T("EMOTE", "BIỂU CẢM");
                    return Done(out result, cleared, false);
                }
                foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                {
                    if (key == KeyCode.None || key == KeyCode.Mouse0 || IsJoystick(key)) continue;
                    if (!Input.GetKeyDown(key)) continue;
                    // Neither this player's other keys nor the other player's on a shared keyboard
                    // (they press the same keys): the skill and info keys, and both switch keys.
                    var others = new Dictionary<CaptureTarget, KeyCode>
                    {
                        { CaptureTarget.Skill, Key }, { CaptureTarget.Details, DetailsKey }, { CaptureTarget.Switch, SwitchKeyFor(right) },
                        { CaptureTarget.Skill2, Key2 },
                    };
                    foreach (KeyValuePair<CaptureTarget, KeyCode> other in others)
                    {
                        if (other.Key == Target || other.Value != key) continue;
                        result = IsYours(KeyName(key), other.Key);
                        return true;
                    }
                    if (key == SwitchKeyFor(!right) && Side != PadSide.Both)
                    {
                        result = Lang.F("{0} IS THE OTHER PLAYER'S SWITCH KEY", "{0} LÀ PHÍM ĐỔI CỦA NGƯỜI KIA", KeyName(key));
                        return true;
                    }
                    if (Target == CaptureTarget.Skill && right)
                    {
                        // The right-hand player of a shared keyboard keeps EMOTE (their keys are the game's).
                        result = Lang.T("RIGHT-HAND PLAYER: SKILL KEY STAYS EMOTE", "NGƯỜI CHƠI BÊN PHẢI: PHÍM KỸ NĂNG LÀ BIỂU CẢM");
                        return true;
                    }
                    if (Target == CaptureTarget.Skill2 && right)
                    {
                        // Same as the skill key: the right-hand player's keys are the game's.
                        result = Lang.T("RIGHT-HAND PLAYER: NO SKILL 2 KEY", "NGƯỜI CHƠI BÊN PHẢI: KHÔNG CÓ PHÍM KỸ NĂNG 2");
                        return true;
                    }
                    SaveKey(Target, right, key);
                    return Done(out result, KeyName(key), GameUses());
                }
                return false;
            }

            private bool PollPad(out string result)
            {
                result = null;
                ControlPadInput.Button pressed = ControlPadInput.Button.Invalid;
                foreach (ControlPadInput.Button b in Enum.GetValues(typeof(ControlPadInput.Button)))
                {
                    if (b == ControlPadInput.Button.Invalid) continue;
                    if (!PadDown(Pad, b))
                    {
                        _held.Remove(b);
                        continue;
                    }
                    if (_held.Contains(b)) continue;
                    _held.Add(b);
                    // On a shared controller, the other half's buttons belong to the other player.
                    if (pressed == ControlPadInput.Button.Invalid && OnSide(Side, b)) pressed = b;
                }
                if (pressed == ControlPadInput.Button.Invalid) return false;
                if (pressed == ControlPadInput.Button.Start)
                {
                    result = Lang.T("CANCELLED", "ĐÃ HỦY");
                    return true;
                }
                PadKey key = ToPadKey(pressed);
                // Y is EMOTE: picking it for the skill means the game's EMOTE, chosen on purpose.
                if (Target == CaptureTarget.Skill && pressed == ControlPadInput.Button.Y)
                {
                    SaveButton(CaptureTarget.Skill, PadKey.Emote);
                    return Done(out result, Lang.T("EMOTE (Y)", "BIỂU CẢM (Y)"), false);
                }
                // The info or switch button pressed again clears it.
                ConfigEntry<PadKey> own = Target == CaptureTarget.Details ? s_detailsButton : Target == CaptureTarget.Switch ? s_switchButton
                    : Target == CaptureTarget.Skill2 ? s_button2 : null;
                ControlPadInput.Button[] mine = PadButtonsFor(Player, Side);
                ControlPadInput.Button current = Target == CaptureTarget.Switch ? mine[1] : Target == CaptureTarget.Skill2 ? mine[2]
                    : Target == CaptureTarget.Details ? DetailsButton : mine[0];
                if (own != null && pressed == current)
                {
                    SaveButton(Target, PadKey.None);
                    return Done(out result, Lang.T("NONE", "KHÔNG CÓ"), false);
                }
                var others = new Dictionary<CaptureTarget, ControlPadInput.Button>
                {
                    { CaptureTarget.Skill, mine[0] == ControlPadInput.Button.Invalid ? ControlPadInput.Button.Y : mine[0] },
                    { CaptureTarget.Details, DetailsButton },
                    { CaptureTarget.Switch, mine[1] },
                    { CaptureTarget.Skill2, mine[2] },
                };
                foreach (KeyValuePair<CaptureTarget, ControlPadInput.Button> other in others)
                {
                    if (other.Key == Target || other.Value != pressed) continue;
                    result = IsYours(ButtonName(pressed), other.Key);
                    return true;
                }
                SaveButton(Target, key);
                return Done(out result, ButtonName(pressed), GameUses());
            }
        }

        private static void SaveKey(CaptureTarget target, bool right, KeyCode value)
        {
            ConfigEntry<KeyCode> entry = target == CaptureTarget.Details ? s_detailsKey
                : target == CaptureTarget.Switch ? (right ? s_switchKeyRight : s_switchKey)
                : target == CaptureTarget.Skill2 ? s_key2 : s_key;
            if (entry == null) return;
            entry.Value = value;
            Save(entry.ConfigFile);
            ForgetResolved();
            Plugin.Log.LogInfo("Phím (bàn phím) " + entry.Definition.Key + ": " + value);
        }

        private static void SaveButton(CaptureTarget target, PadKey value)
        {
            ConfigEntry<PadKey> entry = target == CaptureTarget.Details ? s_detailsButton
                : target == CaptureTarget.Switch ? s_switchButton
                : target == CaptureTarget.Skill2 ? s_button2 : s_button;
            if (entry == null) return;
            entry.Value = value;
            Save(entry.ConfigFile);
            ForgetResolved();
            Plugin.Log.LogInfo("Nút (tay cầm) " + entry.Definition.Key + ": " + value);
        }

        private static void Save(ConfigFile file)
        {
            try
            {
                file.Save();
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không lưu được phím: " + error.Message);
            }
        }
    }
}
