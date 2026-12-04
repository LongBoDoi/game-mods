using System;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The Road save file, <c>BepInEx/config/chefskills.road.json</c>. Only the host's PC reads
    /// and writes it. A write goes to <c>.tmp</c> first, then the last three files are kept as
    /// <c>.bak1</c> (newest) to <c>.bak3</c>, then the temp file takes the real name, so a crash
    /// at any point leaves a whole file to load.
    /// </summary>
    internal static class RoadStore
    {
        internal const int CurrentVersion = 1;

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // A save written by a newer Chef Skills: loaded as new, and never overwritten.
        private static bool s_newerFile;

        internal static string FilePath
        {
            get { return Path.Combine(Paths.ConfigPath, "chefskills.road.json"); }
        }

        /// <summary>Always a usable save: the file, else what a crash left (.tmp, .bak1..3), else a new one.</summary>
        internal static RoadSave Load()
        {
            string path = FilePath;
            s_newerFile = false;
            RoadSave save;
            if (TryRead(path, out save)) return save;
            if (s_newerFile) return New();
            if (File.Exists(path))
            {
                try
                {
                    MoveOver(path, path + ".corrupt");
                    Plugin.Log.LogWarning("Tệp lưu Con đường đầu bếp bị hỏng, đã đổi tên thành .corrupt: " + path);
                }
                catch (Exception error)
                {
                    Plugin.Log.LogWarning("Tệp lưu Con đường đầu bếp bị hỏng và không đổi tên được: " + error.Message);
                }
            }
            foreach (string spare in new[] { path + ".tmp", path + ".bak1", path + ".bak2", path + ".bak3" })
            {
                if (!TryRead(spare, out save)) continue;
                Plugin.Log.LogWarning("Đã khôi phục tệp lưu Con đường đầu bếp từ " + Path.GetFileName(spare));
                return save;
            }
            return New();
        }

        /// <summary>A fresh save: no run, the starting plots.</summary>
        internal static RoadSave New()
        {
            var save = new RoadSave { version = CurrentVersion };
            return RoadDataFix.Save(save);
        }

        /// <summary>Writes the save (host only). False when it could not be written.</summary>
        internal static bool Write(RoadSave save)
        {
            if (save == null) return false;
            if (s_newerFile)
            {
                Plugin.Log.LogWarning("Không ghi tệp lưu Con đường đầu bếp: tệp do bản Chef Skills mới hơn tạo ra.");
                return false;
            }
            string path = FilePath;
            string tmp = path + ".tmp";
            try
            {
                save.version = CurrentVersion;
                string json = JsonUtility.ToJson(save, true);
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(tmp, json, Utf8);
                if (File.Exists(path))
                {
                    MoveOver(path + ".bak2", path + ".bak3");
                    MoveOver(path + ".bak1", path + ".bak2");
                    MoveOver(path, path + ".bak1");
                }
                MoveOver(tmp, path);
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không ghi được tệp lưu Con đường đầu bếp: " + error.Message);
                return false;
            }
        }

        private static bool TryRead(string path, out RoadSave save)
        {
            save = null;
            try
            {
                if (!File.Exists(path)) return false;
                string text = File.ReadAllText(path, Utf8);
                if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return false;
                save = JsonUtility.FromJson<RoadSave>(text);
                if (save == null) return false;
                if (save.version > CurrentVersion)
                {
                    s_newerFile = true;
                    Plugin.Log.LogWarning("Tệp lưu Con đường đầu bếp có phiên bản " + save.version +
                        " (mới hơn bản này hiểu được); dùng một tệp lưu mới trong bộ nhớ và không ghi đè tệp đó.");
                    save = null;
                    return false;
                }
                save = RoadDataFix.Save(Migrate(save));
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogDebug("Không đọc được " + Path.GetFileName(path) + ": " + error.Message);
                save = null;
                return false;
            }
        }

        /// <summary>Brings an older save up to CurrentVersion, one step per version.</summary>
        private static RoadSave Migrate(RoadSave save)
        {
            while (save.version < CurrentVersion)
            {
                switch (save.version)
                {
                    // case 1: (when version 2 exists) convert the v1 fields here, then fall through to the bump.
                    default:
                        break;
                }
                save.version++;
            }
            if (save.version < 1) save.version = CurrentVersion;
            return save;
        }

        /// <summary>Moves a file over another (.NET 3.5's File.Move never overwrites).</summary>
        private static void MoveOver(string from, string to)
        {
            if (!File.Exists(from)) return;
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }
    }
}
