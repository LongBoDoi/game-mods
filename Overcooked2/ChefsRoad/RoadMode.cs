using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using Steamworks;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Chef's Road settings (<c>[Chef's Road]</c>) and who runs what: the host decides everything and
    /// its <c>Mode</c> is the one in play; a client follows the host's snapshot and lobby key.
    /// <list type="bullet">
    /// <item><c>Mode</c>: Off, Heat (every level at the <c>Heat</c> below, with the <c>Twists</c> below) or Road (the campaign).</item>
    /// <item><c>Heat</c>: the Heat of every level in Heat mode, 0-18.</item>
    /// <item><c>Twists</c>: twist names for Heat mode, comma-separated (e.g. <c>RushHour, HotPans</c>).</item>
    /// </list>
    /// The save file is fixed: <c>BepInEx/config/chefskills.road.json</c> (RoadStore).
    /// </summary>
    internal static class RoadMode
    {
        private static ConfigEntry<RoadModeKind> s_mode;
        private static ConfigEntry<int> s_heat;
        private static ConfigEntry<string> s_twists;

        private static int s_kitchenFrame = -1;
        private static bool s_kitchenVersus;

        internal static void Bind(ConfigFile config)
        {
            // BepInEx refuses = \n \t \ " ' [ ] in section names (an apostrophe stopped the whole plugin loading).
            string section = Lang.Key("Heat", "Độ nóng");
            s_mode = config.Bind(section, "Mode", RoadModeKind.Off, new ConfigDescription(
                Lang.Setting("Off: the game as usual. Heat: every level is harder, at the Heat and with the twists set below (any mode but versus). " +
                    "Road: the Chef's Road campaign in the story (map, bosses, Reputation, unlocks and the Pantry farm), saved on this PC. Online, the host's setting is used.",
                    "Tắt: chơi như bình thường. Độ nóng: mọi màn khó hơn, theo Độ nóng và các biến cố đặt bên dưới (mọi chế độ trừ đối kháng). " +
                    "Con đường: chiến dịch Con đường đầu bếp trong cốt truyện (bản đồ, trùm, Danh tiếng, mở khóa và nông trại Kho bếp), lưu trên máy này. Khi chơi trực tuyến dùng cài đặt của chủ phòng."),
                null,
                // Picked on the main menu (Story tab, MODE row), so not shown in MOD Settings.
                new ConfigurationManagerAttributes { DispName = Lang.Setting("Mode", "Chế độ"), ObjToStr = FormatMode, Order = 0, CategoryOrder = 35, Browsable = false }));
            s_heat = config.Bind(section, "Heat", 4, new ConfigDescription(
                Lang.Setting("Heat mode: how hard every level is, from 0 (as usual) to 18. Each step brings orders sooner, makes them last less, " +
                    "slows plate return and makes food burn sooner; Heat 4, 8 and 12 each add an open order.",
                    "Chế độ Độ nóng: mọi màn khó đến đâu, từ 0 (như bình thường) đến 18. Mỗi bậc làm đơn đến sớm hơn, hết hạn nhanh hơn, " +
                    "đĩa trả về chậm hơn và đồ ăn cháy sớm hơn; Độ nóng 4, 8 và 12 mỗi mức thêm một đơn mở."),
                new AcceptableValueRange<int>(0, RoadTuning.MaxHeat),
                new ConfigurationManagerAttributes { DispName = Lang.Setting("Heat", "Độ nóng"), Order = -1, CategoryOrder = 35 }));
            s_twists = config.Bind(section, "Twists", "", new ConfigDescription(
                Lang.Setting("Heat mode: twists on every level, separated by commas. Names: RushHour, ShortFuse, CrowdedBoard, SlowDishes, HotPans, SilentPass, " +
                    "HarshCritic, NoSecondPlates, DullKnives, TiredLegs, SplitDuties, OneTrick, BlindTickets, GreaseFire, ShortStock.",
                    "Chế độ Độ nóng: các biến cố trên mọi màn, cách nhau bằng dấu phẩy. Tên: RushHour, ShortFuse, CrowdedBoard, SlowDishes, HotPans, SilentPass, " +
                    "HarshCritic, NoSecondPlates, DullKnives, TiredLegs, SplitDuties, OneTrick, BlindTickets, GreaseFire, ShortStock."),
                null,
                new ConfigurationManagerAttributes { DispName = Lang.Setting("Twists", "Biến cố"), Order = -2, CategoryOrder = 35 }));
        }

        /// <summary>This machine's own Mode setting.</summary>
        internal static RoadModeKind Configured
        {
            get
            {
                if (s_mode == null) return RoadModeKind.Off;
                RoadModeKind mode = s_mode.Value;
                return Enum.IsDefined(typeof(RoadModeKind), mode) ? mode : RoadModeKind.Off;
            }
        }

        /// <summary>The Story tab's MODE row: Off → Heat → Road → Off.</summary>
        internal static void Cycle()
        {
            if (s_mode == null) return;
            s_mode.Value = Configured == RoadModeKind.Off ? RoadModeKind.Heat
                         : Configured == RoadModeKind.Heat ? RoadModeKind.Road : RoadModeKind.Off;
        }

        /// <summary>Heat mode's Heat from config, 0..MaxHeat.</summary>
        internal static int ConfigHeat
        {
            get { return s_heat == null ? 0 : Mathf.Clamp(s_heat.Value, 0, RoadTuning.MaxHeat); }
        }

        /// <summary>Heat mode's twists from config (Twist ints, no duplicates; names in any case, or numbers).</summary>
        internal static List<int> ConfigTwists()
        {
            return ParseTwists(s_twists == null ? null : s_twists.Value);
        }

        internal static List<int> ParseTwists(string text)
        {
            var twists = new List<int>();
            if (string.IsNullOrEmpty(text)) return twists;
            foreach (string raw in text.Split(',', ';', ' '))
            {
                string name = raw.Trim();
                if (name.Length == 0) continue;
                int value;
                if (!int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                {
                    value = 0;
                    foreach (Twist twist in Enum.GetValues(typeof(Twist)))
                        if (string.Equals(twist.ToString(), name, StringComparison.OrdinalIgnoreCase)) value = (int)twist;
                }
                if (value > 0 && value < RoadTables.TwistCount && !twists.Contains(value)) twists.Add(value);
            }
            return twists;
        }

        /// <summary>This machine decides Road: offline, or the lobby owner.</summary>
        internal static bool IsHost
        {
            get { return SpecialNet.IsServer; }
        }

        /// <summary>The mode in play: the host's own setting; on a client, the host's (lobby key, else snapshot; Off if neither).</summary>
        internal static RoadModeKind HostMode
        {
            get
            {
                if (IsHost) return Configured;
                int mode = RoadSync.LobbyMode;
                if (mode < 0) mode = RoadSync.Session != null ? RoadSync.Session.mode : 0;
                return Enum.IsDefined(typeof(RoadModeKind), mode) ? (RoadModeKind)mode : RoadModeKind.Off;
            }
        }

        /// <summary>
        /// Road or Heat can run here and now: Chef Skills on, offline or everyone online on this
        /// version, and a fitting game: the story for Road, anything but versus for Heat.
        /// </summary>
        internal static bool Available()
        {
            if (ChefSkills.Plugin.Enabled == null || !ChefSkills.Plugin.Enabled.Value) return false;
            RoadModeKind mode = HostMode;
            if (mode == RoadModeKind.Off) return false;
            CSteamID lobby;
            bool host;
            if (SkillSync.TryGetLobby(out lobby, out host) && !RoadNet.Online) return false;
            GameMode game = IsHost ? ServerGameSetup.Mode : ClientGameSetup.Mode;
            if (mode == RoadModeKind.Road) return game == GameMode.Campaign;
            return game != GameMode.Versus && !VersusKitchen();
        }

        /// <summary>The level being played, as the host configured it (inactive when none).</summary>
        internal static RoadLevel Level
        {
            get
            {
                RoadSession session = RoadSync.Session;
                if (session == null) return Inactive;
                if (session.level == null) session.level = new RoadLevel();
                return session.level;
            }
        }

        private static readonly RoadLevel Inactive = new RoadLevel();

        /// <summary>A Road/Heat level is being played right now (after the skill screen).</summary>
        internal static bool LevelActive
        {
            get { return Level.active && SpecialRuntime.InLevel; }
        }

        /// <summary>The level being played is a Chef's Road level (not Heat mode).</summary>
        internal static bool IsRoadLevel
        {
            get { return Level.active && RoadSync.Session != null && RoadSync.Session.mode == (int)RoadModeKind.Road && HostMode == RoadModeKind.Road; }
        }

        // An arcade kitchen can be a versus one too; the flow controller tells (checked once a frame).
        private static bool VersusKitchen()
        {
            if (s_kitchenFrame == Time.frameCount) return s_kitchenVersus;
            s_kitchenFrame = Time.frameCount;
            try
            {
                s_kitchenVersus = UnityEngine.Object.FindObjectOfType<ServerCompetitiveFlowController>() != null ||
                                  UnityEngine.Object.FindObjectOfType<ClientCompetitiveFlowController>() != null;
            }
            catch (Exception)
            {
                s_kitchenVersus = false;
            }
            return s_kitchenVersus;
        }

        private static string FormatMode(object value)
        {
            RoadModeKind mode = value is RoadModeKind ? (RoadModeKind)value : RoadModeKind.Off;
            switch (mode)
            {
                case RoadModeKind.Heat: return Lang.T("Heat", "Độ nóng");
                case RoadModeKind.Road: return Lang.T("Chef's Road", "Con đường đầu bếp");
                default: return Lang.T("Off", "Tắt");
            }
        }
    }
}
