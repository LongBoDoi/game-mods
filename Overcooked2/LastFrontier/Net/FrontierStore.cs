using System;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using LastFrontier.Core;
using LastFrontier.UI;

namespace LastFrontier.Net
{
    // Host save: one of three slots, slot<N>.json, written through .tmp with .bak1..3 rotation. File.Move cannot overwrite on this
    // runtime (map-net.md 3.2), so each step deletes its target first; Load therefore also tries .tmp and the backups.
    public static class FrontierStore
    {
        private sealed class VersionOnly { public int version = 0; }

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static bool s_tested, s_jsonOk, s_blocked;

        private static string Dir { get { return Path.Combine(Paths.ConfigPath, "lastfrontier"); } }
        public const int Slots = 3;
        private static int s_slot = 1;

        /// <summary>The campaign slot (1..Slots) that Load, Save, Exists and Archive use; the main menu picks it.</summary>
        public static int Slot
        {
            get { return s_slot; }
            set
            {
                if (value < 1 || value > Slots) throw new ArgumentOutOfRangeException("value");
                if (value != s_slot) s_blocked = false;   // a newer save blocks only its own slot
                s_slot = value;
            }
        }

        private static string FileOf(int slot) { return Path.Combine(Dir, "slot" + slot + ".json"); }
        private static string Main { get { return FileOf(s_slot); } }
        private static int Current { get { return new World().version; } }

        public static World Load(out string status)
        {
            status = "";
            try
            {
                if (!JsonOk())
                    status = Lang.T("Saving is off: the save format check failed (see the log).",
                        "Đã tắt lưu: kiểm tra định dạng lưu bị lỗi (xem nhật ký).");
                string[] order = Files;
                bool any = false;
                for (int i = 0; i < order.Length; i++)
                {
                    if (!File.Exists(order[i])) continue;
                    any = true;
                    World w = null;
                    try
                    {
                        w = Json.Read<World>(File.ReadAllText(order[i], Utf8));
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("Last Frontier: tệp lưu hỏng " + Path.GetFileName(order[i]) + ": " + e.Message);
                    }
                    if (w == null || string.IsNullOrEmpty(w.id))
                    {
                        MarkCorrupt(order[i]);
                        continue;
                    }
                    if (w.version > Current)
                    {
                        s_blocked = true;
                        status = Lang.F("This save comes from a newer Last Frontier (format {0}). Update the mod; the save is left untouched.",
                            "Bản lưu này từ Last Frontier mới hơn (định dạng {0}). Hãy cập nhật mod; bản lưu được giữ nguyên.", w.version);
                        Plugin.Log.LogWarning("Last Frontier: " + Path.GetFileName(order[i]) + " có định dạng " + w.version + " mới hơn " + Current + "; không đọc và không ghi đè.");
                        return null;
                    }
                    w.version = Current;   // older formats only lack fields, which Json.Read fills with defaults
                    if (i > 0)
                    {
                        Plugin.Log.LogWarning("Last Frontier: khôi phục từ " + Path.GetFileName(order[i]) + ".");
                        if (status.Length == 0)
                            status = Lang.T("The save was damaged; a backup was restored.", "Bản lưu bị hỏng; đã khôi phục từ bản sao lưu.");
                    }
                    return w;
                }
                if (any && status.Length == 0)
                    status = Lang.T("No readable save was found; the damaged files were kept as .corrupt.",
                        "Không đọc được bản lưu nào; các tệp hỏng được giữ lại với đuôi .corrupt.");
                return null;
            }
            catch (Exception e)
            {
                Plugin.Fail("Store.Load", e);
                status = Lang.T("The save could not be read (see the log).", "Không đọc được bản lưu (xem nhật ký).");
                return null;
            }
        }

        public static bool Save(World w)
        {
            if (w == null || s_blocked || !JsonOk()) return false;
            try
            {
                if (w.version > Current || NewerOnDisk()) return false;
                Directory.CreateDirectory(Dir);
                string main = Main, tmp = main + ".tmp";
                string text = Json.Write(w);
                Json.Read<World>(text);   // never rotate a good save away for text we could not read back
                File.WriteAllText(tmp, text, Utf8);
                if (File.Exists(main))
                {
                    Move(main + ".bak2", main + ".bak3");
                    Move(main + ".bak1", main + ".bak2");
                    Move(main, main + ".bak1");
                }
                Move(tmp, main);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Fail("Store.Save", e);
                return false;
            }
        }

        private static bool JsonOk()
        {
            if (s_tested) return s_jsonOk;
            s_tested = true;
            string error;
            try
            {
                s_jsonOk = Json.SelfTest(out error);
            }
            catch (Exception e)
            {
                s_jsonOk = false;
                error = e.ToString();
            }
            if (!s_jsonOk) Plugin.Log.LogError("Last Frontier: Json.SelfTest lỗi, sẽ không ghi bản lưu: " + error);
            return s_jsonOk;
        }

        // Another copy of the game (or a newer mod) may have written since Load.
        private static bool NewerOnDisk()
        {
            if (!File.Exists(Main)) return false;
            VersionOnly v;
            try
            {
                v = Json.Read<VersionOnly>(File.ReadAllText(Main, Utf8));
            }
            catch (Exception)
            {
                return false;
            }
            if (v.version <= Current) return false;
            s_blocked = true;
            Plugin.Log.LogWarning("Last Frontier: " + Path.GetFileName(Main) + " có định dạng mới hơn; không ghi đè.");
            return true;
        }

        private static void Move(string from, string to)
        {
            if (!File.Exists(from)) return;
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        private static string[] Files { get { return FilesOf(s_slot); } }

        private static string[] FilesOf(int slot) { string m = FileOf(slot); return new[] { m, m + ".tmp", m + ".bak1", m + ".bak2", m + ".bak3" }; }

        /// <summary>The campaign in a slot for the menu to describe, read without renaming anything; null when
        /// the slot is empty or unreadable (see <see cref="Exists"/> for which).</summary>
        public static World Peek(int slot)
        {
            foreach (string f in FilesOf(slot))
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    World w = Json.Read<World>(File.ReadAllText(f, Utf8));
                    if (w != null && !string.IsNullOrEmpty(w.id)) return w;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Last Frontier: không đọc được " + Path.GetFileName(f) + ": " + e.Message);
                }
            }
            return null;
        }

        public static bool Exists(int slot)
        {
            foreach (string f in FilesOf(slot)) if (File.Exists(f)) return true;
            return false;
        }

        /// <summary>A campaign is on disk (the save, or one of the files Load would fall back to).</summary>
        public static bool Exists() { return Exists(s_slot); }

        /// <summary>New campaign: the save and its backups move to old-&lt;time&gt; beside them, so nothing is lost.
        /// Returns the folder, or null when it could not (then the old campaign stays and nothing starts over).</summary>
        public static string Archive()
        {
            try
            {
                string dest = Path.Combine(Dir, "old-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(dest);
                foreach (string f in Files)
                    if (File.Exists(f)) File.Move(f, Path.Combine(dest, Path.GetFileName(f)));
                Plugin.Log.LogInfo("Last Frontier: chiến dịch cũ chuyển vào " + dest);
                return Exists() ? null : dest;
            }
            catch (Exception e)
            {
                Plugin.Fail("Store.Archive", e);
                return null;
            }
        }

        private static void MarkCorrupt(string path)
        {
            try
            {
                string to = path + ".corrupt";
                if (File.Exists(to)) to = path + "." + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".corrupt";
                File.Move(path, to);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Last Frontier: không đổi tên được tệp hỏng " + path + ": " + e.Message);
            }
        }
    }
}
