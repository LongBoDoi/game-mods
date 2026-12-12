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
    /// Updates install while the game starts, so there is nothing to ask at launch: once on the main
    /// menu a note says what the launch step installed or removed. The Check button in MOD Settings
    /// shows a spinner while checking, then "up to date", what went wrong, or:
    ///
    ///   MOD UPDATE - Version 5.5.1 is out (you have 5.5.0). It installs when the game starts again.
    ///   [RESTART]  close the game and start it again, which installs it
    ///   [DETAILS]  open the release page, then ask again
    ///   [LATER]    it installs the next time the game starts
    ///
    ///   RESTART TO FINISH - Graphics Plus is installed when the game starts again. Restart now?
    ///   (after Install or Uninstall, from the Restart button)
    ///
    /// Button labels are kept to one short word where possible: longer ones (VIEW DETAILS,
    /// RESTART NOW) were shrunk from the game's 70 to 55.
    ///
    /// Dialogs only open on the main menu outside an online room and when no other dialog is up;
    /// until then they wait.
    /// </summary>
    internal sealed class UpdateDialog
    {
        private const string ReleasePage = "https://github.com/LongBoDoi/game-mods/releases/tag/Overcooked2-v";

        private readonly Plugin plugin;
        private readonly Updater updater;

        private bool reopen;              // Details: ask again when the browser is back
        private bool manual;              // the Check button was pressed: report its result
        private bool manualSawWork;
        private float manualUntil;
        private bool restartAsked;        // Update or the Restart button: offer to restart
        private Updater.Report outcome;   // what the helper did last time, to report once
        private T17DialogBox shown;
        private T17DialogBox spinner;

        internal UpdateDialog(Plugin plugin, Updater updater)
        {
            this.plugin = plugin;
            this.updater = updater;
        }

        /// <summary>At launch: the state the launch step left. Reported once (the helper's time stamp
        /// is remembered), if it installed or removed anything or failed to.</summary>
        internal void ShowOutcomeOnce(Updater.Report last)
        {
            bool worthSaying = last.State == "applied" || last.State == "changed" ||
                (last.State == "error" && (last.Error == "denied" || last.Error == "install"));
            if (worthSaying && last.Time != "" && last.Time != updater.ReportedTime) outcome = last;
        }

        /// <summary>The Check button: show how the check goes, whatever it finds.</summary>
        internal void CheckRequested()
        {
            manual = true;
            manualSawWork = false;
            manualUntil = Time.realtimeSinceStartup + 120f;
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
            if (reopen && report.State == "available")
            {
                Offer(report);
                return;
            }
            if (!manual || !manualSawWork) return;

            manual = false;
            if (report.State == "available")
                Offer(report);
            else if (report.State == "uptodate")
                ShowNote(Lang.T("Up to date", "Đã là bản mới nhất"), Texts.Describe(report) + ".");
            else if (report.State == "error")
                ShowNote(Lang.T("Update check failed", "Không kiểm tra được bản mới"), Texts.Describe(report) + ".");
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
            bool known = report.Installed != "" && report.Installed != "unknown";
            string message = (known
                ? Lang.F("Version {0} is out (you have {1}).", "Đã có bản {0} (bạn đang dùng {1}).", latest, report.Installed)
                : Lang.F("Version {0} is out.", "Đã có bản {0}.", latest)) + " " +
                Lang.T("It installs when the game starts again.", "Bản mới sẽ tự cài khi bạn mở lại game.");

            T17DialogBox dialog = Open(Lang.T("Mod update", "Cập nhật mod"), message,
                Lang.T("Restart", "Khởi động lại"), Lang.T("Details", "Chi tiết"), Lang.T("Later", "Để sau"));
            if (dialog == null) return;
            reopen = false;
            dialog.OnConfirm = delegate { plugin.RestartNow(); };
            dialog.OnDecline = delegate
            {
                reopen = true;
                try { Application.OpenURL(ReleasePage + latest); }
                catch (Exception error) { Plugin.Log.LogWarning("Không mở được trang phát hành: " + error.Message); }
            };
            dialog.OnCancel = delegate { Plugin.Log.LogInfo("Để sau: bản " + latest + " được cài khi mở game lần sau."); };
            dialog.Show();
        }

        private void ShowRestart()
        {
            if (!updater.ScriptFound) return;
            T17DialogBox dialog = Open(Lang.T("Restart to finish", "Khởi động lại để hoàn tất"),
                PendingText() + "\n" + Lang.T("Restart now?", "Khởi động lại ngay?"),
                Lang.T("Restart", "Khởi động lại"), "", Lang.T("Later", "Để sau"));
            if (dialog == null) return;
            dialog.OnConfirm = delegate { plugin.RestartNow(); };
            dialog.OnCancel = delegate { Plugin.Log.LogInfo("Để sau: các thay đổi được cài khi mở game lần sau."); };
            dialog.Show();
        }

        /// <summary>What is installed when the game starts again, in one line.</summary>
        private string PendingText()
        {
            List<string> installs = plugin.Queue.Keys(ModQueue.Install);
            List<string> removes = plugin.Queue.Keys(ModQueue.Remove);
            bool update = plugin.UpdateAvailable;
            int changes = installs.Count + removes.Count;
            if (update && changes == 0)
                return Lang.T("The update is installed when the game starts again.", "Bản cập nhật sẽ tự cài khi bạn mở lại game.");
            if (!update && changes == 1)
            {
                string name = Texts.Names(installs.Count == 1 ? installs[0] : removes[0]);
                return installs.Count == 1
                    ? Lang.F("{0} is installed when the game starts again.", "{0} sẽ được cài khi bạn mở lại game.", name)
                    : Lang.F("{0} is removed when the game starts again.", "{0} sẽ được gỡ khi bạn mở lại game.", name);
            }
            return update
                ? Lang.T("The update and your mod changes are installed when the game starts again.",
                    "Bản cập nhật và các mod bạn chọn sẽ được cài/gỡ khi bạn mở lại game.")
                : Lang.T("Your mod changes are installed when the game starts again.", "Các mod bạn chọn sẽ được cài/gỡ khi bạn mở lại game.");
        }

        private void ShowOutcome(Updater.Report last)
        {
            if (last.State == "error")
            {
                ShowNote(Lang.T("Update failed", "Không cập nhật được"), Texts.Describe(last) + ".");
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
