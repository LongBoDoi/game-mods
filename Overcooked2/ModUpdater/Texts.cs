using System.Collections.Generic;

namespace ModUpdater
{
    /// <summary>The helper reports codes; these are the words shown for them.</summary>
    internal static class Texts
    {
        internal static string Describe(Updater.Report report)
        {
            string latest = report.Latest;
            bool known = report.Installed != "" && report.Installed != "unknown";
            switch (report.State)
            {
                case "checking": return Lang.T("Checking for a new version...", "Đang kiểm tra bản mới...");
                case "downloading": return Lang.F("Downloading version {0}...", "Đang tải bản {0}...", latest);
                case "uptodate":
                    return Lang.F("Already up to date ({0})", "Đã là bản mới nhất ({0})", known ? report.Installed : latest);
                case "ready":
                    return Lang.F("Version {0} is ready: press Update to install it", "Có bản {0}: bấm Cập nhật để cài", latest);
                case "applying": return Lang.F("Installing version {0}...", "Đang cài bản {0}...", latest);
                case "applied": return Lang.F("Updated to version {0}", "Đã cập nhật lên bản {0}", report.Installed);
                case "changed": return Lang.T("Your mod changes are installed", "Đã cài hoặc gỡ mod theo lựa chọn của bạn");
                case "error": return Error(report);
                default: return Lang.T("Not checked yet", "Chưa kiểm tra");
            }
        }

        private static string Error(Updater.Report report)
        {
            string latest = report.Latest;
            switch (report.Error)
            {
                case "offline":
                    return Lang.T("Couldn't reach GitHub, will try again next time the game starts",
                        "Không kết nối được GitHub, sẽ thử lại lần mở game sau");
                case "norelease": return Lang.T("No release published yet", "Chưa có bản phát hành nào");
                case "download":
                    return Lang.F("Couldn't download version {0}, will try again", "Tải bản {0} không được, sẽ thử lại", latest);
                case "running":
                    return Lang.F("Couldn't install version {0} yet: the game is still running",
                        "Chưa cài được bản {0}: game vẫn đang chạy", latest);
                case "denied":
                    return Lang.F("Couldn't install version {0} yet: can't write to the game folder",
                        "Chưa cài được bản {0}: không ghi được vào thư mục game", latest);
                case "install":
                    return Lang.F("Installing version {0} failed (see BepInEx\\cache\\ModUpdater\\update.log)",
                        "Cài bản {0} không được (xem BepInEx\\cache\\ModUpdater\\update.log)", latest);
                default:
                    return Lang.T("The updater ran into an error (see BepInEx\\cache\\ModUpdater\\update.log)",
                        "Trình cập nhật gặp lỗi (xem BepInEx\\cache\\ModUpdater\\update.log)");
            }
        }

        /// <summary>A mod's row on the MOD Settings page.</summary>
        internal static string ModState(Catalog.Mod mod, string queued)
        {
            if (queued == ModQueue.Install) return Lang.T("Installs on restart", "Cài khi khởi động lại");
            if (queued == ModQueue.Remove) return Lang.T("Removed on restart", "Gỡ khi khởi động lại");
            string version = Catalog.Version(mod);
            if (version != null) return Lang.F("Installed · {0}", "Đã cài · {0}", version);
            if (Catalog.Blocked(mod)) return Lang.F("Needs {0}", "Cần {0}", mod.RequiresName);
            return Lang.T("Not installed", "Chưa cài");
        }

        /// <summary>What the helper did after the game last closed, for the dialog at the next
        /// launch: short sentences run together, so the box wraps them into as few lines as fit and
        /// keeps the game's text size (one line each shrank it to 24).</summary>
        internal static string Outcome(Updater.Report report)
        {
            var lines = new List<string>();
            if (report.State == "applied")
                lines.Add(Lang.F("Version {0} is installed.", "Đã cài bản {0}.", report.Installed));
            if (report.Added != "") lines.Add(Lang.F("Added: {0}.", "Đã cài: {0}.", Names(report.Added)));
            if (report.Removed != "") lines.Add(Lang.F("Removed: {0}.", "Đã gỡ: {0}.", Names(report.Removed)));
            if (report.Failed != "") lines.Add(Lang.F("Couldn't change: {0}.", "Không thay đổi được: {0}.", Names(report.Failed)));
            return string.Join(" ", lines.ToArray());
        }

        /// <summary>"ChefSkills,RandomLevel" as the mods' names, with what a mod still needs.</summary>
        internal static string Names(string keys)
        {
            var names = new List<string>();
            foreach (string key in keys.Split(','))
            {
                if (key.Trim() == "") continue;
                Catalog.Mod mod = Catalog.Find(key.Trim());
                if (mod == null) { names.Add(key.Trim()); continue; }
                string name = mod.Name;
                if (mod.RequiresName != null && Catalog.Blocked(mod) && !Catalog.Installed(mod))
                    name = Lang.F("{0} (needs {1})", "{0} (cần {1})", name, mod.RequiresName);
                names.Add(name);
            }
            return string.Join(", ", names.ToArray());
        }
    }
}
