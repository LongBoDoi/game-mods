using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ModUpdater
{
    /// <summary>
    /// Mod Updater's dialogs, in the game's own dialog box and kept to its style: a title and one
    /// or two short lines, the buttons saying what they do.
    ///
    ///   MOD UPDATE - Version 5.5.1 is ready (you have 5.5.0). / Chef Skills 5.0.1 → 5.0.2
    ///   [UPDATE]   install it when the game closes, then asks about restarting
    ///   [DETAILS]  open the release page, then ask again
    ///   [LATER]    keep the current version; asked again the next time the game starts
    ///
    ///   RESTART TO FINISH - The update is installed when the game closes. Restart now?
    ///   [RESTART]  close the game; the helper installs everything and starts it again
    ///   [LATER]    it is installed whenever the game is closed
    ///
    /// Button labels are kept to one short word where possible: longer ones (VIEW DETAILS,
    /// RESTART NOW) were shrunk from the game's 70 to 55.
    ///
    /// At the next launch a note says what was installed or removed, once. The Check button in MOD
    /// Settings shows a spinner while checking, then the offer, "up to date" or what went wrong.
    ///
    /// Dialogs only open on the main menu outside an online room and when no other dialog is up;
    /// until then they wait.
    /// </summary>
    internal sealed class UpdateDialog
    {
        private const string ReleasePage = "https://github.com/LongBoDoi/game-mods/releases/tag/Overcooked2-v";
        private const int ListedChanges = 3;

        private readonly Plugin plugin;
        private readonly Updater updater;

        private string answered = "";     // the version the player answered this session
        private bool reopen;              // Details: ask again when the browser is back
        private bool manual;              // the Check button was pressed: report its result
        private bool manualSawWork;
        private float manualUntil;
        private bool restartAsked;        // Update or the Restart button: offer to restart
        private Updater.Report outcome;   // what the helper did last time, to report once
        private T17DialogBox shown;
        private T17DialogBox spinner;
        private string changesFor;
        private List<StagedRelease.Change> cachedChanges;

        internal UpdateDialog(Plugin plugin, Updater updater)
        {
            this.plugin = plugin;
            this.updater = updater;
        }

        /// <summary>At launch: the state the helper left when the game last closed. Reported once
        /// (the helper's time stamp is remembered), if it installed or removed anything or failed
        /// to.</summary>
        internal void ShowOutcomeOnce(Updater.Report last)
        {
            bool worthSaying = last.State == "applied" || last.State == "changed" ||
                (last.State == "error" && (last.Error == "running" || last.Error == "denied" || last.Error == "install"));
            if (worthSaying && last.Time != "" && last.Time != updater.ReportedTime) outcome = last;
        }

        /// <summary>The Check button: show how the check goes, whatever it finds.</summary>
        internal void CheckRequested()
        {
            manual = true;
            manualSawWork = false;
            manualUntil = Time.realtimeSinceStartup + 120f;
            answered = "";   // a version put off with Later is offered again
        }

        /// <summary>After Update, or from the Restart button: offer to restart now.</summary>
        internal void AskRestart()
        {
            restartAsked = true;
        }

        /// <summary>Called about once a second.</summary>
        internal void Poll(Updater.Report report)
        {
            bool working = report.State == "checking" || report.State == "downloading";
            if (manual)
            {
                if (Time.realtimeSinceStartup > manualUntil) manual = false;
                if (working)
                {
                    // The spinner is a dialog too, so nothing else opens while it is up.
                    manualSawWork = true;
                    if (spinner == null && CanShow()) ShowSpinner();
                    return;
                }
                if (spinner != null) { Close(spinner); spinner = null; return; }
            }
            if (shown != null && !shown.IsActive) shown = null;
            if (shown != null || !CanShow()) return;

            if (outcome != null)
            {
                Updater.Report last = outcome;
                outcome = null;
                updater.ReportedTime = last.Time;
                ShowOutcome(last);
                return;
            }
            if (restartAsked)
            {
                restartAsked = false;
                if (plugin.Pending) ShowRestart();
                return;
            }
            if (plugin.UpdateReady(report) && (report.Latest != answered || reopen))
            {
                manual = false;
                Offer(report);
                return;
            }
            if (!manual || !manualSawWork) return;

            manual = false;
            if (report.State == "uptodate")
                ShowNote(Lang.T("Up to date", "Đã là bản mới nhất"), Texts.Describe(report) + ".");
            else if (report.State == "error")
                ShowNote(Lang.T("Update check failed", "Kiểm tra cập nhật thất bại"), Texts.Describe(report) + ".");
            else if (report.State == "ready" && updater.InstallRequested)
                ShowRestart();
        }

        private static bool CanShow()
        {
            try
            {
                return StagedRelease.SafeNow() && T17DialogBoxManager.Instance != null && !T17DialogBoxManager.HasAnyOpenDialogs();
            }
            catch (Exception) { return false; }
        }

        private void Offer(Updater.Report report)
        {
            string latest = report.Latest;
            // Read once per version: the dialog may wait a while for a player to take control.
            if (changesFor != latest)
            {
                cachedChanges = StagedRelease.Changes(updater.StagedDir);
                changesFor = latest;
            }
            bool known = report.Installed != "" && report.Installed != "unknown";
            string message = known
                ? Lang.F("Version {0} is ready (you have {1}).",
                    "Đã có bản {0} (bạn đang dùng {1}).", latest, report.Installed)
                : Lang.F("Version {0} is ready.", "Đã có bản {0}.", latest);
            string changes = ChangeLine(cachedChanges);
            if (changes != "") message += "\n" + changes;

            T17DialogBox dialog = Open(Lang.T("Mod update", "Cập nhật mod"), message,
                Lang.T("Update", "Cập nhật"), Lang.T("Details", "Chi tiết"), Lang.T("Later", "Để sau"));
            if (dialog == null) return;
            answered = latest;
            reopen = false;
            dialog.OnConfirm = delegate { plugin.ChooseUpdate(); };
            dialog.OnDecline = delegate
            {
                reopen = true;
                try { Application.OpenURL(ReleasePage + latest); }
                catch (Exception error) { Plugin.Log.LogWarning("Không mở được trang phát hành: " + error.Message); }
            };
            dialog.OnCancel = delegate { Plugin.Log.LogInfo("Để sau: giữ bản đang dùng, chưa cập nhật lên " + latest + "."); };
            dialog.Show();
        }

        /// <summary>"Chef Skills 5.0.1 → 5.0.2, Graphics Plus 1.2.0 → 1.3.0 +2": the first few, so
        /// the box keeps the game's text size.</summary>
        private static string ChangeLine(List<StagedRelease.Change> changes)
        {
            var parts = new List<string>();
            for (int i = 0; i < changes.Count && i < ListedChanges; i++)
            {
                StagedRelease.Change change = changes[i];
                parts.Add(change.OldVersion == change.NewVersion
                    ? Lang.F("{0} {1} (fixes)", "{0} {1} (bản sửa)", change.Name, change.NewVersion)
                    : change.Name + " " + change.OldVersion + " → " + change.NewVersion);
            }
            string line = string.Join(", ", parts.ToArray());
            if (changes.Count > ListedChanges)
                line = Lang.F("{0} and {1} more", "{0} và {1} mod khác", line, changes.Count - ListedChanges);
            return line;
        }

        private void ShowRestart()
        {
            if (!updater.ScriptFound) return;
            T17DialogBox dialog = Open(Lang.T("Restart to finish", "Khởi động lại để hoàn tất"),
                PendingText() + "\n" + Lang.T("Restart now?", "Khởi động lại ngay?"),
                Lang.T("Restart", "Khởi động lại"), "", Lang.T("Later", "Để sau"));
            if (dialog == null) return;
            dialog.OnConfirm = delegate { plugin.RestartNow(); };
            dialog.OnCancel = delegate { Plugin.Log.LogInfo("Để sau: các thay đổi được cài khi tắt game."); };
            dialog.Show();
        }

        /// <summary>What is waiting for the game to close, in one line.</summary>
        private string PendingText()
        {
            List<string> installs = plugin.Queue.Keys(ModQueue.Install);
            List<string> removes = plugin.Queue.Keys(ModQueue.Remove);
            bool update = updater.InstallRequested;
            int changes = installs.Count + removes.Count;
            if (update && changes == 0)
                return Lang.T("The update is installed when the game closes.", "Bản cập nhật được cài khi tắt game.");
            if (!update && changes == 1)
            {
                string name = Texts.Names(installs.Count == 1 ? installs[0] : removes[0]);
                return installs.Count == 1
                    ? Lang.F("{0} is installed when the game closes.", "{0} được cài khi tắt game.", name)
                    : Lang.F("{0} is removed when the game closes.", "{0} được gỡ khi tắt game.", name);
            }
            return update
                ? Lang.T("The update and your mod changes are installed when the game closes.",
                    "Bản cập nhật và các thay đổi mod được cài khi tắt game.")
                : Lang.T("Your mod changes are installed when the game closes.", "Các thay đổi mod được cài khi tắt game.");
        }

        private void ShowOutcome(Updater.Report last)
        {
            if (last.State == "error")
            {
                ShowNote(Lang.T("Update failed", "Cập nhật không xong"), Texts.Describe(last) + ".");
                return;
            }
            string title = last.State == "applied" ? Lang.T("Mods updated", "Đã cập nhật mod") : Lang.T("Mods changed", "Đã thay đổi mod");
            ShowNote(title, Texts.Outcome(last));
        }

        private void ShowNote(string title, string message)
        {
            T17DialogBox dialog = Open(title, message, Lang.T("OK", "OK"), "", "");
            if (dialog != null) dialog.Show();
        }

        private void ShowSpinner()
        {
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog == null) return;
            dialog.Initialize(Caps(Lang.T("Checking for updates", "Đang kiểm tra cập nhật")),
                Lang.T("Asking GitHub for a new version...", "Đang hỏi GitHub xem có bản mới không..."),
                "", "", "", T17DialogBox.Symbols.Spinner, false, false);
            dialog.Show();
            spinner = dialog;
        }

        private static void Close(T17DialogBox dialog)
        {
            try { if (dialog.IsActive) dialog.Hide(); }
            catch (Exception) { }
        }

        /// <summary>A dialog with our own words: a quoted tag is shown as it is.</summary>
        private T17DialogBox Open(string title, string message, string confirm, string decline, string cancel)
        {
            T17DialogBox dialog = T17DialogBoxManager.GetDialog(false);
            if (dialog == null) return null;
            dialog.Initialize(Caps(title), message, Quote(confirm), Quote(decline), Quote(cancel),
                T17DialogBox.Symbols.Unassigned, false, false);
            shown = dialog;
            return dialog;
        }

        /// <summary>The game's own dialogs have their title and buttons in capitals (QUIT, CANCEL)
        /// and one short sentence of body text, which keeps the body at its full size (30): a longer
        /// message is shrunk to fit the box.</summary>
        private static string Caps(string text)
        {
            return text.ToUpper(CultureInfo.InvariantCulture);
        }

        private static string Quote(string text)
        {
            return string.IsNullOrEmpty(text) ? "" : "\"" + Caps(text) + "\"";
        }
    }
}
