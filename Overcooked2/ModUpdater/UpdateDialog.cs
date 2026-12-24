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
    /// menu a note says what the launch step installed or removed. After an update it shows what the
    /// new version changed instead, a picture and a short text at a time (see <see cref="News"/>):
    ///
    ///   NEW IN 5.7.21 (1/2) - [picture] Custom Levels, and what is new in it
    ///   [BACK]  [NEXT], and [CLOSE] in place of [NEXT] on the last one only
    ///
    /// The Check button in MOD Settings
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
                updater.ReportedTime = last.Time;
                ShowNote(Lang.T("Update failed", "Không cập nhật được"), Texts.Describe(last) + ".");
                return;
            }
            string title = last.State == "applied" ? Lang.T("Mods updated", "Đã cập nhật mod") : Lang.T("Mods changed", "Đã thay đổi mod");
            List<News.Change> news = last.State == "applied" ? News.Between(last.From, last.Installed) : new List<News.Change>();
            // Not for a mod the player took out, or can't have. Mod Updater itself is not in the catalog.
            news.RemoveAll(delegate(News.Change change)
            {
                Catalog.Mod mod = Catalog.Find(change.Mod);
                return mod != null && !Catalog.Installed(mod);
            });
            // The news says the version; mods that came or went are still worth the note, before it.
            if (news.Count > 0 && last.Added + last.Removed + last.Failed == "") { ShowNews(news, 0, last.Time); return; }
            if (news.Count == 0) updater.ReportedTime = last.Time;
            T17DialogBox note = ShowNote(title, Texts.Outcome(last));
            if (note != null && news.Count > 0) note.OnConfirm = delegate { ShowNews(news, 0, last.Time); };
        }

        /// <summary>One change of the new version: its picture, and the mod and what is new beside it. Only
        /// the last one can be closed, and only that counts as reported: a player who quits before it
        /// gets them all again at the next launch.</summary>
        private void ShowNews(List<News.Change> news, int page, string time)
        {
            News.Change change = news[page];
            string title = Lang.F("New in {0}", "Mới ở bản {0}", change.Release);
            if (news.Count > 1) title += " (" + (page + 1) + "/" + news.Count + ")";
            bool end = page + 1 == news.Count;
            // The game puts the focus on Next (or Close) before Back, so Select goes through the pages.
            T17DialogBox dialog = Open(title, "<color=#2A5B7C>" + Texts.Names(change.Mod) + "</color>\n" + change.Text,
                page > 0 ? Lang.T("Back", "Trước") : "", end ? "" : Lang.T("Next", "Tiếp"), end ? Lang.T("Close", "Đóng") : "");
            if (dialog == null) return;
            dialog.OnConfirm = delegate { ShowNews(news, page - 1, time); };
            dialog.OnDecline = delegate { ShowNews(news, page + 1, time); };
            dialog.OnCancel = delegate { updater.ReportedTime = time; };
            if (change.Picture != null) NewsPicture.Attach(dialog, change.Picture);
            dialog.Show();
        }

        private T17DialogBox ShowNote(string title, string message)
        {
            T17DialogBox dialog = Open(title, message, Lang.T("OK", "OK"), "", "");
            if (dialog != null) dialog.Show();
            return dialog;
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
