using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace ChefSkills
{
    /// <summary>
    /// Saved builds (skill levels and special picks) under names the players give them. One list
    /// for everyone on this PC, kept in <c>BepInEx\config\com.manhl.overcooked2.chefskills.sets.txt</c>:
    /// one set per line, <c>name TAB levels TAB specials</c>.
    /// </summary>
    internal static class SkillSets
    {
        internal const int MaxName = 20;

        internal sealed class Set
        {
            public string Name;
            public int[] Levels;
            public int[] Specials;
        }

        private static List<Set> s_sets;

        private static string FilePath
        {
            get { return Path.Combine(Paths.ConfigPath, "com.manhl.overcooked2.chefskills.sets.txt"); }
        }

        internal static List<Set> All
        {
            get
            {
                if (s_sets == null) s_sets = Load();
                return s_sets;
            }
        }

        private static List<Set> Load()
        {
            var sets = new List<Set>();
            try
            {
                if (!File.Exists(FilePath)) return sets;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    Set set = ParseLine(line);
                    if (set != null) sets.Add(set);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Không đọc được bộ kỹ năng đã lưu: " + error.Message);
            }
            return sets;
        }

        internal static Set ParseLine(string line)
        {
            string[] parts = line.Split('\t');
            if (parts.Length < 3) return null;
            string name = CleanName(parts[0]);
            if (name.Length == 0) return null;
            int[] levels = SkillStats.Empty();
            string[] numbers = parts[1].Split(',');
            for (int i = 0; i < levels.Length && i < numbers.Length; i++)
                int.TryParse(numbers[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out levels[i]);
            return new Set { Name = name, Levels = levels, Specials = SpecialCatalog.Parse(parts[2]) };
        }

        internal static string FormatLine(Set set)
        {
            var levels = new string[set.Levels.Length];
            for (int i = 0; i < levels.Length; i++) levels[i] = set.Levels[i].ToString(CultureInfo.InvariantCulture);
            return set.Name + "\t" + string.Join(",", levels) + "\t" + SpecialCatalog.Format(set.Specials);
        }

        /// <summary>A name as kept: no tabs or line breaks (the file's separators), trimmed, at most <see cref="MaxName"/> long.</summary>
        internal static string CleanName(string name)
        {
            if (name == null) return "";
            var text = new StringBuilder();
            foreach (char c in name)
                if (!char.IsControl(c)) text.Append(c);
            string clean = text.ToString().Trim();
            return clean.Length > MaxName ? clean.Substring(0, MaxName).TrimEnd() : clean;
        }

        /// <summary>Writes the list out (through a temporary file, so a failed write never loses the old one).</summary>
        internal static bool Save()
        {
            try
            {
                var lines = new List<string>();
                foreach (Set set in All) lines.Add(FormatLine(set));
                string path = FilePath, temp = path + ".tmp";
                File.WriteAllLines(temp, lines.ToArray(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Không lưu được bộ kỹ năng: " + error.Message);
                return false;
            }
        }

        /// <summary>"SET 3": the first such name not in use.</summary>
        internal static string NewName()
        {
            for (int n = All.Count + 1; ; n++)
            {
                string name = Lang.F("SET {0}", "BỘ {0}", n);
                if (All.Find(delegate(Set s) { return s.Name == name; }) == null) return name;
            }
        }
    }

    /// <summary>The SAVED SETS panel on a player's card (see <see cref="SkillSets"/>).</summary>
    internal static partial class SkillSelectScreen
    {
        // What SELECT does on a saved set; LEFT / RIGHT step through them.
        private const int LoadSet = 0, SaveOverSet = 1, RenameSet = 2, DeleteSet = 3, SetActions = 4;

        // Letters a controller steps through with UP / DOWN while naming a set.
        private const string NameLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -";

        private static string[] SetActionNames
        {
            get
            {
                return new[]
                {
                    Lang.T("LOAD", "DÙNG"), Lang.T("SAVE HERE", "LƯU ĐÈ"),
                    Lang.T("RENAME", "ĐỔI TÊN"), Lang.T("DELETE", "XÓA"),
                };
            }
        }

        private static void OpenSets(Slot slot)
        {
            slot.SetsOpen = true;
            slot.SetFocus = 0;
            slot.SetAction = LoadSet;
            slot.DeleteArmed = false;
            slot.Selected = SkillSelectView.SetsRow;
            PlaySound(GameOneShotAudioTag.UISelect);
        }

        private static void CloseSets(Slot slot)
        {
            slot.SetsOpen = false;
            slot.Naming = null;
            PlaySound(GameOneShotAudioTag.UIBack);
        }

        /// <summary>
        /// The SAVED SETS panel is open: row 0 saves the build as a new set, every other row is a
        /// saved set. UP / DOWN pick a row, LEFT / RIGHT pick what SELECT does to the set, BACK closes.
        /// </summary>
        private static void HandleSets(Slot slot)
        {
            if (slot.Naming != null)
            {
                HandleNaming(slot);
                return;
            }
            bool back = slot.Cancel.JustPressed();
            bool up = slot.Up.JustPressed(), down = slot.Down.JustPressed();
            bool left = slot.Left.JustPressed(), right = slot.Right.JustPressed();
            bool select = slot.Select.JustPressed();
            ClaimAll(slot);
            if (back)
            {
                if (slot.DeleteArmed)
                {
                    slot.DeleteArmed = false;
                    PlaySound(GameOneShotAudioTag.UIBack);
                }
                else CloseSets(slot);
                return;
            }
            int count = SkillSets.All.Count + 1;
            slot.SetFocus = Mathf.Clamp(slot.SetFocus, 0, count - 1);
            int move = (down ? 1 : 0) - (up ? 1 : 0);
            if (move != 0)
            {
                slot.SetFocus = (slot.SetFocus + move + count) % count;
                slot.SetAction = LoadSet;
                slot.DeleteArmed = false;
                PlaySound(GameOneShotAudioTag.UIHighlight);
                return;
            }
            if (select)
            {
                UseSet(slot);
                return;
            }
            int step = (right ? 1 : 0) - (left ? 1 : 0);
            if (step == 0 || slot.SetFocus == 0) return;
            slot.SetAction = (slot.SetAction + step + SetActions) % SetActions;
            slot.DeleteArmed = false;
            PlaySound(GameOneShotAudioTag.UIHighlight);
        }

        /// <summary>What SELECT (or a click) does on the highlighted row of the SAVED SETS panel.</summary>
        private static void UseSet(Slot slot)
        {
            List<SkillSets.Set> sets = SkillSets.All;
            if (slot.SetFocus <= 0 || slot.SetFocus > sets.Count)
            {
                StartNaming(slot, SkillSets.NewName(), null);
                return;
            }
            SkillSets.Set set = sets[slot.SetFocus - 1];
            switch (slot.SetAction)
            {
                case LoadSet:
                    // Under this level's rules: picks it doesn't offer are left out, and levels are
                    // kept inside their limits, as the last build is.
                    slot.Specials = SpecialCatalog.Enforce(set.Specials);
                    slot.Levels = SkillStats.Sanitise(set.Levels, slot.Specials);
                    slot.SetsOpen = false;
                    SetNotice(slot, Lang.F("LOADED {0}", "ĐÃ DÙNG {0}", set.Name));
                    PlaySound(GameOneShotAudioTag.UISelect);
                    break;
                case SaveOverSet:
                    set.Levels = (int[])slot.Levels.Clone();
                    set.Specials = (int[])slot.Specials.Clone();
                    Saved(slot, Lang.F("SAVED {0}", "ĐÃ LƯU {0}", set.Name));
                    break;
                case RenameSet:
                    StartNaming(slot, set.Name, set);
                    break;
                default:
                    if (!slot.DeleteArmed)
                    {
                        slot.DeleteArmed = true;
                        PlaySound(GameOneShotAudioTag.UIHighlight);
                        break;
                    }
                    sets.RemoveAt(slot.SetFocus - 1);
                    slot.DeleteArmed = false;
                    slot.SetAction = LoadSet;
                    slot.SetFocus = Mathf.Min(slot.SetFocus, sets.Count);
                    Saved(slot, Lang.F("DELETED {0}", "ĐÃ XÓA {0}", set.Name));
                    break;
            }
        }

        private static void StartNaming(Slot slot, string name, SkillSets.Set renaming)
        {
            slot.Naming = name;
            slot.Renaming = renaming;
            PlaySound(GameOneShotAudioTag.UISelect);
        }

        /// <summary>
        /// Naming a set. Keyboard: type it, Backspace deletes, Enter keeps it, Esc cancels (the
        /// player's own buttons are ignored, since they are letters too). Controller: UP / DOWN
        /// change the last letter, RIGHT adds one, LEFT removes one, SELECT keeps it, BACK cancels.
        /// </summary>
        private static void HandleNaming(Slot slot)
        {
            bool done, cancel;
            string name = slot.Naming;
            if (SpecialInput.IsKeyboard(slot.Player))
            {
                ClaimAll(slot);
                done = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                cancel = Input.GetKeyDown(KeyCode.Escape);
                foreach (char c in Input.inputString)
                {
                    if (c == '\b') { if (name.Length > 0) name = name.Substring(0, name.Length - 1); }
                    else if (!char.IsControl(c) && name.Length < SkillSets.MaxName) name += c;
                }
            }
            else
            {
                bool up = slot.Up.JustPressed(), down = slot.Down.JustPressed();
                bool left = slot.Left.JustPressed(), right = slot.Right.JustPressed();
                done = slot.Select.JustPressed();
                cancel = slot.Cancel.JustPressed();
                ClaimAll(slot);
                if (right && name.Length < SkillSets.MaxName) name += "A";
                if (left && name.Length > 0) name = name.Substring(0, name.Length - 1);
                int turn = (up ? -1 : 0) + (down ? 1 : 0);
                if (turn != 0)
                {
                    if (name.Length == 0) name = "A";
                    int at = NameLetters.IndexOf(char.ToUpperInvariant(name[name.Length - 1]));
                    at = at < 0 ? 0 : (at + turn + NameLetters.Length) % NameLetters.Length;
                    name = name.Substring(0, name.Length - 1) + NameLetters[at];
                }
                if (up || down || left || right) PlaySound(GameOneShotAudioTag.UIHighlight);
            }
            slot.Naming = name;
            if (cancel)
            {
                slot.Naming = null;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            if (!done) return;
            string clean = SkillSets.CleanName(name);
            if (clean.Length == 0)
            {
                Deny(slot, Lang.T("TYPE A NAME FIRST", "HÃY ĐẶT TÊN TRƯỚC"));
                return;
            }
            List<SkillSets.Set> sets = SkillSets.All;
            // A set another player deleted meanwhile is not brought back.
            if (slot.Renaming != null) slot.Renaming.Name = clean;
            else
            {
                sets.Add(new SkillSets.Set { Name = clean, Levels = (int[])slot.Levels.Clone(), Specials = (int[])slot.Specials.Clone() });
                slot.SetFocus = sets.Count;
                slot.SetAction = LoadSet;
            }
            slot.Naming = null;
            Saved(slot, Lang.F("SAVED {0}", "ĐÃ LƯU {0}", clean));
        }

        /// <summary>Writes the list out and says so (or that it couldn't).</summary>
        private static void Saved(Slot slot, string notice)
        {
            if (SkillSets.Save())
            {
                SetNotice(slot, notice);
                PlaySound(GameOneShotAudioTag.UISelect);
            }
            else Deny(slot, Lang.T("COULDN'T SAVE THE SETS (SEE LOG)", "KHÔNG LƯU ĐƯỢC CÁC BỘ (XEM LOG)"));
        }

        private static void SetNotice(Slot slot, string notice)
        {
            slot.Notice = notice;
            slot.NoticeAt = Time.unscaledTime;
        }

        /// <summary>The first saved set shown in the panel's rows: the highlighted one stays in view.</summary>
        private static int SetWindowStart(Slot slot)
        {
            int rows = SkillSelectView.SettingCount, count = SkillSets.All.Count + 1;
            return Mathf.Clamp(slot.SetFocus - rows / 2, 0, Mathf.Max(0, count - rows));
        }

        /// <summary>A click on the panel's row <paramref name="row"/>: highlights it, or uses it when it already is.</summary>
        private static void ClickSet(Slot slot, int row)
        {
            int index = SetWindowStart(slot) + row;
            if (index > SkillSets.All.Count) return;
            if (index == slot.SetFocus)
            {
                UseSet(slot);
                return;
            }
            slot.SetFocus = index;
            slot.SetAction = LoadSet;
            slot.DeleteArmed = false;
            PlaySound(GameOneShotAudioTag.UIHighlight);
        }

        /// <summary>What the card shows for the SAVED SETS panel (it draws in the SETTINGS panel's place).</summary>
        private static void FillSets(ref SkillSelectView.CardInfo info, Slot slot)
        {
            List<SkillSets.Set> sets = SkillSets.All;
            info.SetCount = sets.Count;
            if (!slot.SetsOpen) return;
            // Another player here may have deleted sets since.
            slot.SetFocus = Mathf.Clamp(slot.SetFocus, 0, sets.Count);
            int start = SetWindowStart(slot), rows = Mathf.Min(SkillSelectView.SettingCount, sets.Count + 1 - start);
            info.SettingsOpen = true;
            info.SetsOpen = true;
            info.Setting = slot.SetFocus - start;
            info.SetsTitle = sets.Count > 0
                ? Lang.F("SAVED SETS {0}/{1}", "BỘ ĐÃ LƯU {0}/{1}", Mathf.Max(1, slot.SetFocus), sets.Count)
                : Lang.T("SAVED SETS", "BỘ ĐÃ LƯU");
            info.SetNames = new string[rows];
            info.SetValues = new string[rows];
            for (int r = 0; r < rows; r++)
            {
                int index = start + r;
                bool here = index == slot.SetFocus;
                bool naming = here && slot.Naming != null;
                string name = index == 0 ? Lang.T("+ NEW SET", "+ BỘ MỚI") : sets[index - 1].Name;
                // The name being typed, with a blinking cursor; a new set's in the + NEW SET row.
                info.SetNames[r] = naming ? slot.Naming + (Time.unscaledTime % 0.8f < 0.4f ? "_" : " ") : name;
                info.SetValues[r] = !here ? ""
                    : naming ? Lang.T("NAMING...", "ĐANG ĐẶT TÊN...")
                    : index == 0 ? Lang.T("SAVE", "LƯU")
                    : slot.DeleteArmed ? Lang.T("SURE?", "CHẮC CHƯA?")
                    : SetActionNames[slot.SetAction];
            }
            info.SetNaming = slot.Naming != null;
            info.SetStepped = slot.SetFocus > 0 && slot.Naming == null;
            info.SetHint = slot.Naming != null ? Lang.T("DONE", "XONG") : slot.DeleteArmed ? SetActionNames[DeleteSet] : info.SetValues[info.Setting];
            info.SetAbout = SetAbout(slot, sets);
        }

        /// <summary>The line under the panel: how to name, or what the highlighted set holds.</summary>
        private static string SetAbout(Slot slot, List<SkillSets.Set> sets)
        {
            if (slot.Naming != null)
                return SpecialInput.IsKeyboard(slot.Player)
                    ? Lang.T("Type a name. Enter: keep it, Esc: cancel", "Gõ tên. Enter: lưu, Esc: hủy")
                    : Lang.T("UP / DOWN: change the letter, RIGHT: add one, LEFT: remove one. SELECT: keep it, BACK: cancel",
                        "LÊN / XUỐNG: đổi chữ, PHẢI: thêm chữ, TRÁI: xóa chữ. SELECT: lưu, BACK: hủy");
            if (slot.SetFocus == 0)
                return Lang.T("Save your skills and special picks as a new set, for any player on this PC to load later",
                    "Lưu kỹ năng và kỹ năng đặc biệt đang chọn thành một bộ mới, mọi người chơi trên máy này đều dùng lại được");
            if (slot.DeleteArmed) return Lang.T("SELECT again to delete this set, BACK to keep it", "SELECT lần nữa để xóa bộ này, BACK để giữ lại");
            SkillSets.Set set = sets[Mathf.Clamp(slot.SetFocus - 1, 0, sets.Count - 1)];
            string levels = SetLevels(set.Levels);
            string picks = PickNames(set.Specials);
            string holds = levels != null && picks != null ? levels + ". " + picks : levels ?? picks ?? Lang.T("No changes", "Không đổi gì");
            return holds + ". " + Lang.T("LEFT / RIGHT: load, save here, rename or delete", "TRÁI / PHẢI: dùng, lưu đè, đổi tên hoặc xóa");
        }

        /// <summary>"COOKING +2, RUNNING -2", or null for no changes.</summary>
        private static string SetLevels(int[] levels)
        {
            var parts = new List<string>();
            for (int i = 0; i < SkillStats.Count && levels != null && i < levels.Length; i++)
                if (levels[i] != 0) parts.Add(SkillStats.Names[i] + " " + (levels[i] > 0 ? "+" : "") + levels[i]);
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : null;
        }

        private static string PickNames(int[] specials)
        {
            var parts = new List<string>();
            for (int i = 0; specials != null && i < specials.Length; i++)
                if (specials[i] != 0) parts.Add(SpecialCatalog.NameOf((Special)specials[i]));
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : null;
        }
    }
}
