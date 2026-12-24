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
        // The file was there but couldn't be read: saving now would replace every set with the few in memory.
        private static bool s_unreadable;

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
                // A save cut off between its delete and its move leaves only the temporary file.
                string path = File.Exists(FilePath) ? FilePath : FilePath + ".tmp";
                if (!File.Exists(path)) return sets;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    Set set = ParseLine(line);
                    if (set != null) sets.Add(set);
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Không đọc được bộ kỹ năng đã lưu: " + error.Message);
                s_unreadable = true;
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
                if (s_unreadable)
                {
                    Plugin.Log.LogError("Không lưu bộ kỹ năng: tệp cũ không đọc được, ghi đè sẽ mất các bộ trong đó.");
                    return false;
                }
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
        // What SELECT does on a saved set: LOAD in the list; the rest are its action list, opened with
        // RIGHT (SetAction != LoadSet means that list is open, one row per action from SaveOverSet).
        private const int LoadSet = 0, SaveOverSet = 1, RenameSet = 2, DeleteSet = 3, SetActions = 4;

        // Letters a controller steps through with UP / DOWN while naming a set.
        private const string NameLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -";

        // A held UP / DOWN while naming steps on by itself after a moment.
        private const float RepeatDelay = 0.4f, RepeatEvery = 0.07f;

        // The set each player last loaded or saved (this session): the panel opens on it.
        private static readonly Dictionary<PlayerInputLookup.Player, SkillSets.Set> s_lastSet =
            new Dictionary<PlayerInputLookup.Player, SkillSets.Set>();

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

        /// <summary>Opens the panel on the set this player last used, else the first set, else + NEW SET.</summary>
        private static void OpenSets(Slot slot)
        {
            List<SkillSets.Set> sets = SkillSets.All;
            SkillSets.Set last;
            int at = s_lastSet.TryGetValue(slot.Player, out last) ? sets.IndexOf(last) : -1;
            slot.SetsOpen = true;
            slot.SetFocus = at >= 0 ? at + 1 : sets.Count > 0 ? 1 : 0;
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
        /// saved set. UP / DOWN pick a row, SELECT loads the set, RIGHT opens its action list (save
        /// over, rename, delete), LEFT / BACK closes that list, BACK closes the panel.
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
            int count = SkillSets.All.Count + 1;
            slot.SetFocus = Mathf.Clamp(slot.SetFocus, 0, count - 1);
            // Another player here may have deleted the set whose actions are open.
            if (slot.SetFocus == 0) slot.SetAction = LoadSet;
            bool menu = slot.SetAction != LoadSet;
            if (back && slot.DeleteArmed)
            {
                slot.DeleteArmed = false;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            if (menu && (back || left))
            {
                slot.SetAction = LoadSet;
                slot.DeleteArmed = false;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            if (back)
            {
                CloseSets(slot);
                return;
            }
            int move = (down ? 1 : 0) - (up ? 1 : 0);
            if (move != 0)
            {
                int actions = SetActions - SaveOverSet;
                if (menu) slot.SetAction = SaveOverSet + (slot.SetAction - SaveOverSet + move + actions) % actions;
                else slot.SetFocus = (slot.SetFocus + move + count) % count;
                slot.DeleteArmed = false;
                PlaySound(GameOneShotAudioTag.UIHighlight);
                return;
            }
            if (select)
            {
                UseSet(slot);
                return;
            }
            if (menu || !right || slot.SetFocus == 0) return;
            slot.SetAction = SaveOverSet;
            PlaySound(GameOneShotAudioTag.UISelect);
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
                    int[] specials, levels;
                    AsLoaded(set, out specials, out levels);
                    slot.Specials = specials;
                    slot.Levels = levels;
                    slot.SetsOpen = false;
                    s_lastSet[slot.Player] = set;
                    SetNotice(slot, Lang.F("LOADED {0}", "ĐÃ ĐỔI SANG {0}", set.Name));
                    PlaySound(GameOneShotAudioTag.UISelect);
                    break;
                case SaveOverSet:
                    set.Levels = (int[])slot.Levels.Clone();
                    set.Specials = (int[])slot.Specials.Clone();
                    s_lastSet[slot.Player] = set;
                    slot.SetAction = LoadSet;
                    Saved(slot, Lang.F("SAVED {0}", "ĐÃ LƯU {0}", set.Name));
                    break;
                case RenameSet:
                    // The new name is typed in the set's own row of the list.
                    slot.SetAction = LoadSet;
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

        /// <summary>What loading the set gives on this level: its picks this level offers, and its levels kept inside their limits.</summary>
        private static void AsLoaded(SkillSets.Set set, out int[] specials, out int[] levels)
        {
            specials = SpecialCatalog.Enforce(set.Specials);
            levels = SkillStats.Sanitise(set.Levels, specials);
        }

        private static void StartNaming(Slot slot, string name, SkillSets.Set renaming)
        {
            slot.Naming = name;
            slot.NamingAt = Time.unscaledTime;
            slot.Renaming = renaming;
            PlaySound(GameOneShotAudioTag.UISelect);
        }

        /// <summary>Is any player here typing a set's name?</summary>
        private static bool SomeoneNaming()
        {
            if (_slots != null)
                foreach (Slot slot in _slots)
                    if (slot.Naming != null) return true;
            return false;
        }

        /// <summary>
        /// The player the keyboard types for: the one who started naming last (several may be naming at once).
        /// </summary>
        private static bool TypesOnKeyboard(Slot slot)
        {
            if (_slots == null) return true;
            foreach (Slot other in _slots)
                if (other != slot && other.Naming != null && other.NamingAt > slot.NamingAt) return false;
            return true;
        }

        /// <summary>
        /// Naming a set. Everyone can type it on the keyboard: Backspace deletes, Enter keeps it, Esc
        /// cancels (a keyboard player's own buttons are ignored meanwhile, since they are letters too).
        /// On a controller, also: UP / DOWN change the last letter (held, they keep going), RIGHT adds
        /// one, LEFT removes one, SELECT keeps it, BACK cancels.
        /// </summary>
        private static void HandleNaming(Slot slot)
        {
            bool done = false, cancel = false;
            string name = slot.Naming;
            if (TypesOnKeyboard(slot))
            {
                done = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                cancel = Input.GetKeyDown(KeyCode.Escape);
                foreach (char c in Input.inputString)
                {
                    if (c == '\b') { if (name.Length > 0) name = name.Substring(0, name.Length - 1); }
                    else if (!char.IsControl(c) && name.Length < SkillSets.MaxName) name += c;
                }
            }
            if (SpecialInput.IsKeyboard(slot.Player)) ClaimAll(slot);
            else
            {
                bool up = slot.Up.JustPressed(), down = slot.Down.JustPressed();
                bool left = slot.Left.JustPressed(), right = slot.Right.JustPressed();
                done |= slot.Select.JustPressed();
                cancel |= slot.Cancel.JustPressed();
                ClaimAll(slot);
                float now = Time.unscaledTime;
                int turn = (up ? -1 : 0) + (down ? 1 : 0);
                if (turn != 0) slot.RepeatAt = now + RepeatDelay;
                else if ((slot.Up.IsDown() || slot.Down.IsDown()) && now >= slot.RepeatAt)
                {
                    turn = slot.Up.IsDown() ? -1 : 1;
                    slot.RepeatAt = now + RepeatEvery;
                }
                if (right && name.Length < SkillSets.MaxName) name += "A";
                if (left && name.Length > 0) name = name.Substring(0, name.Length - 1);
                if (turn != 0)
                {
                    if (name.Length == 0) name = "A";
                    int at = NameLetters.IndexOf(char.ToUpperInvariant(name[name.Length - 1]));
                    at = at < 0 ? 0 : (at + turn + NameLetters.Length) % NameLetters.Length;
                    name = name.Substring(0, name.Length - 1) + NameLetters[at];
                }
                if (turn != 0 || left || right) PlaySound(GameOneShotAudioTag.UIHighlight);
            }
            slot.Naming = name;
            if (cancel)
            {
                slot.Naming = null;
                PlaySound(GameOneShotAudioTag.UIBack);
                return;
            }
            if (done) KeepName(slot);
        }

        /// <summary>Keeps the name being typed: renames the set, or saves the card (all nine skill levels and the special picks) as a new one.</summary>
        private static void KeepName(Slot slot)
        {
            string clean = SkillSets.CleanName(slot.Naming);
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
                var set = new SkillSets.Set { Name = clean, Levels = (int[])slot.Levels.Clone(), Specials = (int[])slot.Specials.Clone() };
                sets.Add(set);
                s_lastSet[slot.Player] = set;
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
            int rows = SkillSelectView.SetRows, count = SkillSets.All.Count + 1;
            return Mathf.Clamp(slot.SetFocus - rows / 2, 0, Mathf.Max(0, count - rows));
        }

        /// <summary>A click on the panel's row <paramref name="row"/>: highlights it, or uses it when it already is.</summary>
        private static void ClickSet(Slot slot, int row)
        {
            if (slot.SetAction != LoadSet)
            {
                int action = SaveOverSet + row;
                if (action >= SetActions) return;
                if (action == slot.SetAction)
                {
                    UseSet(slot);
                    return;
                }
                slot.SetAction = action;
                slot.DeleteArmed = false;
                PlaySound(GameOneShotAudioTag.UIHighlight);
                return;
            }
            if (row >= SkillSelectView.SetRows) return;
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

        private static bool Same(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static bool InUse(Slot slot, SkillSets.Set set)
        {
            if (Same(set.Specials, slot.Specials) && Same(set.Levels, slot.Levels)) return true;
            SkillSets.Set last;
            if (!s_lastSet.TryGetValue(slot.Player, out last) || last != set) return false;
            int[] specials, levels;
            AsLoaded(set, out specials, out levels);
            return Same(specials, slot.Specials) && Same(levels, slot.Levels);
        }

        private static int Picks(int[] specials)
        {
            int count = 0;
            for (int i = 0; specials != null && i < specials.Length; i++)
                if (specials[i] != 0) count++;
            return count;
        }

        /// <summary>What the card shows for the SAVED SETS panel (it draws in the SETTINGS panel's place).</summary>
        private static void FillSets(ref SkillSelectView.CardInfo info, Slot slot)
        {
            List<SkillSets.Set> sets = SkillSets.All;
            info.SetCount = sets.Count;
            if (!slot.SetsOpen) return;
            // Another player here may have deleted sets since.
            slot.SetFocus = Mathf.Clamp(slot.SetFocus, 0, sets.Count);
            if (slot.SetFocus == 0) slot.SetAction = LoadSet;
            info.SetsOpen = true;
            info.SettingsOpen = true;
            info.SetAbout = SetAbout(slot);
            if (slot.SetAction != LoadSet && slot.Naming == null)
            {
                // The highlighted set's action list, in the rows' place, under the set's name.
                int actions = SetActions - SaveOverSet;
                info.Setting = slot.SetAction - SaveOverSet;
                info.SetsTitle = sets[slot.SetFocus - 1].Name;
                info.SetNames = new string[actions];
                info.SetValues = new string[actions];
                info.SetInUse = new bool[actions];
                for (int r = 0; r < actions; r++)
                {
                    info.SetNames[r] = SetActionNames[SaveOverSet + r];
                    info.SetValues[r] = r == info.Setting && slot.DeleteArmed ? Lang.T("DELETE?", "XÓA?") : "";
                }
                info.SetDanger = slot.DeleteArmed;
                info.SetHint = SetActionNames[slot.SetAction];
                SetPreview(ref info, slot, sets);
                return;
            }
            int start = SetWindowStart(slot), rows = Mathf.Min(SkillSelectView.SetRows, sets.Count + 1 - start);
            info.Setting = slot.SetFocus - start;
            info.SetsTitle = sets.Count > 0
                ? Lang.F("SAVED SETS {0}/{1}", "BỘ ĐÃ LƯU {0}/{1}", Mathf.Max(1, slot.SetFocus), sets.Count)
                : Lang.T("SAVED SETS", "BỘ ĐÃ LƯU");
            info.SetNames = new string[rows];
            info.SetValues = new string[rows];
            info.SetInUse = new bool[rows];
            string inUse = Lang.T("IN USE", "ĐANG DÙNG");
            for (int r = 0; r < rows; r++)
            {
                int index = start + r;
                bool here = index == slot.SetFocus;
                bool naming = here && slot.Naming != null;
                string name = index == 0 ? Lang.T("+ NEW SET", "+ BỘ MỚI") : sets[index - 1].Name;
                // The name being typed, with a blinking cursor; a new set's in the + NEW SET row.
                info.SetNames[r] = naming ? slot.Naming + (Time.unscaledTime % 0.8f < 0.4f ? "_" : " ") : name;
                // The set as saved matches the card; or it is the one loaded last and the card is still
                // as it loaded (picks this level doesn't offer were left out). A set this level merely
                // trims down to the card (an empty card, say) isn't the build in use.
                if (index > 0) info.SetInUse[r] = InUse(slot, sets[index - 1]);
                info.SetValues[r] = naming ? slot.Naming.Length + "/" + SkillSets.MaxName
                    : !here ? (info.SetInUse[r] ? inUse : "")
                    : index == 0 ? Lang.T("SAVE", "LƯU")
                    : SetActionNames[LoadSet];
            }
            info.SetNaming = slot.Naming != null;
            info.SetDanger = slot.DeleteArmed;
            info.SetStepped = slot.SetFocus > 0 && slot.Naming == null;
            info.SetHint = slot.Naming != null ? Lang.T("DONE", "XONG") : info.SetValues[info.Setting];
            SetPreview(ref info, slot, sets);
        }

        /// <summary>
        /// The build the highlighted row stands for, drawn under the list: a set as it would load on
        /// this level, or the card's own build for + NEW SET (what it would save).
        /// </summary>
        private static void SetPreview(ref SkillSelectView.CardInfo info, Slot slot, List<SkillSets.Set> sets)
        {
            SkillSets.Set set = slot.SetFocus > 0 && slot.SetFocus <= sets.Count ? sets[slot.SetFocus - 1] : null;
            if (set == null || (slot.Naming != null && slot.Renaming == null))
            {
                info.PreviewLevels = slot.Levels;
                info.PreviewSpecials = slot.Specials;
                info.PreviewTitle = Lang.T("YOUR CARD NOW", "LỰA CHỌN HIỆN TẠI");
                info.PreviewWarning = false;
                return;
            }
            int[] specials, levels;
            AsLoaded(set, out specials, out levels);
            info.PreviewLevels = levels;
            info.PreviewSpecials = specials;
            int dropped = Picks(set.Specials) - Picks(specials);
            int free = SkillStats.FreePoints(levels, specials);
            info.PreviewWarning = dropped > 0 || free != 0;
            info.PreviewTitle = dropped == 1 ? Lang.T("1 PICK ISN'T OFFERED ON THIS LEVEL", "1 KỸ NĂNG KHÔNG CÓ Ở MÀN NÀY")
                : dropped > 1 ? Lang.F("{0} PICKS AREN'T OFFERED ON THIS LEVEL", "{0} KỸ NĂNG KHÔNG CÓ Ở MÀN NÀY", dropped)
                : free > 0 ? Lang.F("NOT BALANCED: {0} TO SPEND", "CHƯA CÂN BẰNG: CÒN {0} ĐIỂM", free)
                : free < 0 ? Lang.F("NOT BALANCED: {0} OVER", "CHƯA CÂN BẰNG: LỐ {0} ĐIỂM", -free)
                : Lang.T("READY TO LOCK IN", "CHỐT ĐƯỢC NGAY");
        }

        /// <summary>The line under the panel: how to name, or what SELECT does on the highlighted row.</summary>
        private static string SetAbout(Slot slot)
        {
            if (slot.Naming != null)
                return SpecialInput.IsKeyboard(slot.Player)
                    ? Lang.T("Type a name. Enter: keep it, Esc: cancel", "Gõ tên. Enter: lưu, Esc: hủy")
                    : Lang.T("Type it on the keyboard, or UP / DOWN: letter, RIGHT: add, LEFT: remove. SELECT: keep it, BACK: cancel",
                        "Gõ bằng bàn phím, hoặc LÊN / XUỐNG: đổi chữ, PHẢI: thêm, TRÁI: xóa. CHỌN: lưu, QUAY LẠI: hủy");
            if (slot.SetFocus == 0)
                return Lang.T("Save your card as a new set, for any player on this PC to load later",
                    "Lưu lựa chọn trên thẻ thành một bộ mới, mọi người chơi trên máy này đều dùng lại được");
            if (slot.DeleteArmed) return Lang.T("SELECT again to delete this set, BACK to keep it", "Bấm CHỌN lần nữa để xóa bộ này, QUAY LẠI để giữ");
            switch (slot.SetAction)
            {
                case LoadSet:
                    return Lang.T("SELECT puts this set on your card. RIGHT: save over, rename or delete it",
                        "Bấm CHỌN để dùng bộ này. PHẢI: lưu đè, đổi tên hoặc xóa");
                case SaveOverSet:
                    return Lang.T("SELECT replaces this set with your card. LEFT: back", "Bấm CHỌN để thay bộ này bằng lựa chọn trên thẻ. TRÁI: quay lại");
                case RenameSet:
                    return Lang.T("SELECT to give this set a new name. LEFT: back", "Bấm CHỌN để đặt tên mới cho bộ này. TRÁI: quay lại");
                default:
                    return Lang.T("SELECT to delete this set. LEFT: back", "Bấm CHỌN để xóa bộ này. TRÁI: quay lại");
            }
        }
    }
}
