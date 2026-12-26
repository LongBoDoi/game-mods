using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;

namespace ModUpdater
{
    /// <summary>
    /// The mods of this collection a player can install or remove from Mod Updater's page in MOD
    /// Settings. The same mods as the Kind = 'Mod' and 'Levels' targets of installer\Install.ps1, except
    /// Mod Updater itself (the installer handles that, the loader and the level pack). An update
    /// installs every one of them, new ones included, except those the player uninstalled (see
    /// ModUpdater.ps1); Mod Updater updates itself too, so a mod added later shows up here with it.
    /// </summary>
    internal static class Catalog
    {
        internal sealed class Mod
        {
            internal string Key;            // DLL and folder name under BepInEx\plugins
            internal string Guid;
            internal string Name;
            internal string En;
            internal string Vi;
            internal string RequiresGuid;   // a third-party plugin it cannot load without
            internal string RequiresName;
            internal bool Levels;           // DIY level sets, not a DLL: installed when the installer's manifest is there
        }

        /// <summary>Written by installer\Install.ps1: the level sets it put in OC2DIYLevel\levels.</summary>
        internal const string LevelsManifest = "com.manhl.overcooked2.customlevels.manifest";

        internal static readonly Mod[] Mods =
        {
            new Mod { Key = "ChefSkills", Guid = "com.manhl.overcooked2.chefskills", Name = "Chef Skills",
                En = Lang.En("Trade skill levels each level: 9 skills, raise some by lowering others."),
                Vi = "Chia lại cấp 9 kỹ năng mỗi màn: tăng cái này thì phải giảm cái khác." },
            new Mod { Key = "SlotPicker", Guid = "com.manhl.overcooked2.slotpicker", Name = "Slot Picker",
                En = Lang.En("Pick your starting spot in each kitchen, trading places with the others. Everyone in the room needs it."),
                Vi = "Chọn chỗ đứng đầu màn ở mỗi bếp, đổi chỗ cho nhau. Cả phòng đều cần cài." },
            new Mod { Key = "ChefCam", Guid = "com.manhl.overcooked2.chefcam", Name = "Chef Cam",
                En = Lang.En("A camera for each player on this PC that keeps their chef in sight: split screen or a monitor each. Only local."),
                Vi = "Mỗi người chơi chung máy có camera riêng luôn bám theo đầu bếp của mình: chia đôi màn hình hoặc mỗi người một màn hình. Chỉ chạy trên máy bạn." },
            new Mod { Key = "EmoteSync", Guid = "com.manhl.overcooked2.emotesync", Name = "Emote Sync",
                En = Lang.En("Arcade MOD (HostTools) emote texts follow each player, synced online."),
                Vi = "Chữ biểu cảm của Arcade MOD (HostTools) hiện theo từng người chơi, chơi online ai cũng thấy." },
            new Mod { Key = "RelayNet", Guid = "com.manhl.overcooked2.relaynet", Name = "Relay Net",
                En = Lang.En("Online play over Steam's relay network (everyone in the room needs it). F9 shows ping."),
                Vi = "Chơi online qua máy chủ relay của Steam (cả phòng đều cần cài). F9 để xem ping." },
            new Mod { Key = "GraphicsPlus", Guid = "com.manhl.overcooked2.graphicsplus", Name = "Graphics Plus",
                En = Lang.En("Sharper image, shadows and lighting. Set it in Settings and in the pause menu."),
                Vi = "Hình nét hơn, bóng đổ và ánh sáng đẹp hơn. Chỉnh trong Cài đặt hoặc menu tạm dừng." },
            new Mod { Key = "UIFixes", Guid = "com.manhl.overcooked2.uifixes", Name = "UI Fixes",
                En = Lang.En("Orders, coins and the clock no longer hide crates or stations, and what is in a pot shows on that pot, not over the ones around it."),
                Vi = "Đơn món, tiền và đồng hồ không còn che thùng đồ hay quầy bếp. Nguyên liệu trong nồi hiện ngay trên nồi đó, không che các nồi xung quanh." },
            new Mod { Key = "LevelBrowser", Guid = "com.manhl.overcooked2.levelbrowser", Name = "Level Browser",
                En = Lang.En("More Levels sets as a grid of level pictures, and random DIY levels: F8 skips, Continue plays the next random level."),
                Vi = "Bộ màn More Levels hiện dạng lưới có ảnh, kèm chơi màn DIY ngẫu nhiên: F8 để bỏ qua màn, Tiếp tục để sang màn ngẫu nhiên khác.",
                RequiresGuid = "dev.gua.overcooked.diylevel", RequiresName = "OC2DIYLevel" },
            new Mod { Key = "ChefMemory", Guid = "com.manhl.overcooked2.chefmemory", Name = "Chef Memory",
                En = Lang.En("Each player on this PC gets back the chef they last picked when the game starts, custom chefs included."),
                Vi = "Mỗi người chơi chung máy được trả lại đầu bếp đã chọn lần trước khi mở game, kể cả đầu bếp tự làm.",
                RequiresGuid = "dev.gua.overcooked.diychef", RequiresName = "OC2DIYChef" },
            new Mod { Key = "ChefBots", Guid = "com.manhl.overcooked2.chefbots", Name = "Chef Bots",
                En = Lang.En("Computer chefs cook with you: press an empty player slot in the lobby, Add bot chef (offline or hosting online, up to 3). Busy? Pause menu: a bot plays for you until you press any key."),
                Vi = "Đầu bếp máy nấu cùng bạn: bấm ô người chơi trống trong phòng chờ, Thêm đầu bếp máy (offline hoặc làm chủ phòng online, tối đa 3). Đang bận? Menu tạm dừng: máy chơi thay đến khi bạn bấm phím bất kỳ." },
            new Mod { Key = "CustomLevels", Name = "Custom Levels", Levels = true,
                En = Lang.En("Our own DIY levels (Orbit Galley, Markets of Vietnam, Kingdom of the Deep) in More Levels. Everyone in the room needs them."),
                Vi = "Màn DIY nhà làm trong Thêm màn chơi (More Levels): Bếp quỹ đạo (Orbit Galley), Chợ Việt Nam (Markets of Vietnam), Vương quốc biển sâu (Kingdom of the Deep). Cả phòng đều cần cài.",
                RequiresGuid = "dev.gua.overcooked.diylevel", RequiresName = "OC2DIYLevel" },
            new Mod { Key = "LastFrontier", Guid = "com.manhl.overcooked2.lastfrontier", Name = "Last Frontier",
                En = Lang.En("Its own game mode: farm, run a restaurant and travel for goods together. Story > LAST FRONTIER. Everyone in the room needs it."),
                Vi = "Một chế độ chơi riêng: cùng nhau làm nông, mở quán và lên đường tìm hàng. Cốt truyện > LAST FRONTIER. Cả phòng đều cần cài.",
                RequiresGuid = "dev.gua.overcooked.diylevel", RequiresName = "OC2DIYLevel" },
            new Mod { Key = "TiengViet", Guid = "com.manhl.overcooked2.tiengviet", Name = "Tiếng Việt",
                En = Lang.En("Vietnamese and a language choice for the game and these mods: Settings > Game Settings > LANGUAGE."),
                Vi = "Tiếng Việt, kèm mục chọn ngôn ngữ cho game và các mod này: Cài đặt > Trò chơi > NGÔN NGỮ." },
        };

        internal static Mod Find(string key)
        {
            foreach (Mod mod in Mods)
                if (string.Equals(mod.Key, key, StringComparison.OrdinalIgnoreCase)) return mod;
            return null;
        }

        internal static string DllPath(Mod mod)
        {
            return Path.Combine(Path.Combine(Paths.PluginPath, mod.Key), mod.Key + ".dll");
        }

        /// <summary>The DLL is on disk; whether it loaded does not matter. Level sets count while one
        /// the installer listed is still in OC2DIYLevel\levels: a third-party pack copied in by hand
        /// replaces that folder and takes them out, but leaves the list behind.</summary>
        internal static bool Installed(Mod mod)
        {
            try
            {
                if (!mod.Levels) return File.Exists(DllPath(mod));
                string list = Path.Combine(Paths.ConfigPath, LevelsManifest);
                if (!File.Exists(list)) return false;
                string levels = Path.Combine(Path.Combine(Paths.PluginPath, "OC2DIYLevel"), "levels");
                foreach (string line in File.ReadAllLines(list))
                {
                    string set = line.Trim();
                    if (set != "" && set.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Directory.Exists(Path.Combine(levels, set)))
                        return true;
                }
                return false;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Not installable here: the third-party plugin it extends is not loaded.</summary>
        internal static bool Blocked(Mod mod)
        {
            return mod.RequiresGuid != null && !Chainloader.PluginInfos.ContainsKey(mod.RequiresGuid);
        }

        private static readonly Dictionary<string, KeyValuePair<DateTime, string>> versions =
            new Dictionary<string, KeyValuePair<DateTime, string>>();

        /// <summary>The version on disk: the loaded plugin's when it is the same file, otherwise
        /// read from the DLL (cached until the file changes). Null when not installed.</summary>
        /// <summary>The release the installer last installed from (levels carry no version of their own).</summary>
        private static string PackageVersion()
        {
            try
            {
                string file = Path.Combine(Paths.ConfigPath, "com.manhl.overcooked2.package.txt");
                string text = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
                return text != "" ? text : "?";
            }
            catch (Exception) { return "?"; }
        }

        internal static string Version(Mod mod)
        {
            if (mod.Levels) return Installed(mod) ? PackageVersion() : null;
            string path = DllPath(mod);
            try
            {
                if (!File.Exists(path)) return null;
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                KeyValuePair<DateTime, string> known;
                if (versions.TryGetValue(mod.Key, out known) && known.Key == stamp) return known.Value;
                string version = null;
                PluginInfo info;
                if (Chainloader.PluginInfos.TryGetValue(mod.Guid, out info) && info != null &&
                    string.Equals(Path.GetFullPath(info.Location), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                    version = info.Metadata.Version.ToString();
                else
                {
                    string guid, name;
                    if (!StagedRelease.ReadPlugin(path, out guid, out name, out version)) version = "?";
                }
                versions[mod.Key] = new KeyValuePair<DateTime, string>(stamp, version);
                return version;
            }
            catch (Exception) { return "?"; }
        }
    }
}
