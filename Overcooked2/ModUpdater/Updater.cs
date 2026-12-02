using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ModUpdater
{
    /// <summary>
    /// Starts ModUpdater.ps1 and reads back what it reports. All network and file work happens in
    /// that helper: Windows PowerShell speaks the TLS GitHub requires (this game's old Mono does
    /// not), and it outlives the game, which is the only time the mod DLLs can be replaced.
    /// The plugin tells it what to do through files next to state.txt: install.flag (install the
    /// downloaded update), changes.txt (mods to install or remove, see <see cref="ModQueue"/>) and
    /// restart.flag (start the game again afterwards).
    /// </summary>
    internal sealed class Updater
    {
        internal sealed class Report
        {
            internal string State = "";
            internal string Installed = "";
            internal string Latest = "";
            internal string Error = "";
            internal string Detail = "";
            internal string Time = "";
            internal string Added = "";
            internal string Removed = "";
            internal string Failed = "";
        }

        private readonly string gameDir;
        private readonly string script;
        private readonly string stateFile;
        private readonly string installFlag;
        private readonly string restartFlag;
        private readonly string reportedFile;
        internal readonly string StagedDir;
        internal readonly string ChangesFile;
        private Process helper;
        private DateTime retryAfter = DateTime.MinValue;
        private bool startFailed;
        private DateTime nextEnsure = DateTime.MinValue;
        private DateTime readStamp;
        private Report cached = new Report();

        internal Updater(string gameDir, string script, string workDir)
        {
            this.gameDir = gameDir;
            this.script = script;
            stateFile = Path.Combine(workDir, "state.txt");
            installFlag = Path.Combine(workDir, "install.flag");
            restartFlag = Path.Combine(workDir, "restart.flag");
            reportedFile = Path.Combine(workDir, "reported.txt");
            StagedDir = Path.Combine(workDir, "staged");
            ChangesFile = Path.Combine(workDir, "changes.txt");
            Directory.CreateDirectory(workDir);
            // Left over from a run that never got to restart: it must not relaunch the game the
            // next time the player quits.
            TryDelete(restartFlag);
        }

        /// <summary>True while a helper this game started is still running (checking, downloading
        /// or waiting for the game to close).</summary>
        internal bool Busy
        {
            get
            {
                try { return helper != null && !helper.HasExited; }
                catch { return false; }
            }
        }

        internal bool ScriptFound { get { return File.Exists(script); } }

        /// <summary>Starts the helper. <paramref name="installOnly"/> skips asking GitHub and just
        /// waits for the game to close to install what is pending.</summary>
        internal void Start(bool installOnly)
        {
            if (Busy || DateTime.UtcNow < retryAfter) return;
            string windows = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
            string powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(powershell)) powershell = "powershell.exe";
            var info = new ProcessStartInfo(powershell,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File " + Quote(script) +
                " -GameDir " + Quote(gameDir) +
                " -WaitPid " + Process.GetCurrentProcess().Id +
                (installOnly ? " -NoCheck" : ""));
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = gameDir;
            try
            {
                helper = Process.Start(info);
                startFailed = false;
            }
            catch (Exception error)
            {
                helper = null;
                // EnsureWaiting asks every second while something is pending: try again in a
                // minute, and say so in the log only the first time.
                retryAfter = DateTime.UtcNow.AddMinutes(1);
                if (!startFailed) Plugin.Log.LogError("Không chạy được trình cập nhật (PowerShell): " + error.Message);
                startFailed = true;
            }
        }

        /// <summary>The player chose Update: the helper installs the downloaded release when the
        /// game closes.</summary>
        internal void RequestInstall()
        {
            File.WriteAllText(installFlag, DateTime.Now.ToString("o"));
            EnsureWaiting();
        }

        internal bool InstallRequested { get { return File.Exists(installFlag); } }

        /// <summary>Restart: the helper starts the game again once it has installed everything.
        /// The caller quits the game right after.</summary>
        internal void RequestRestart()
        {
            File.WriteAllText(restartFlag, DateTime.Now.ToString("o"));
            EnsureWaiting();
        }

        /// <summary>A helper waits for the game to close, so what is pending gets installed. One
        /// already running (even one still checking) picks the files up when the game closes.</summary>
        internal void EnsureWaiting()
        {
            // A helper that exits straight away (another one holds the lock) is not restarted
            // every second: once every 30 seconds is plenty while the game runs.
            if (Busy || !ScriptFound || DateTime.UtcNow < nextEnsure) return;
            nextEnsure = DateTime.UtcNow.AddSeconds(30);
            Start(true);
        }

        /// <summary>The state.txt time whose outcome was last shown to the player.</summary>
        internal string ReportedTime
        {
            get
            {
                try { return File.Exists(reportedFile) ? File.ReadAllText(reportedFile).Trim() : ""; }
                catch (Exception) { return ""; }
            }
            set
            {
                try { File.WriteAllText(reportedFile, value); }
                catch (Exception error) { Plugin.Log.LogWarning("Không ghi được reported.txt: " + error.Message); }
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception) { }
        }

        internal Report Read()
        {
            try
            {
                if (!File.Exists(stateFile)) return cached = new Report();
                DateTime stamp = File.GetLastWriteTimeUtc(stateFile);
                if (stamp == readStamp) return cached;
                var values = new Dictionary<string, string>();
                foreach (string line in File.ReadAllLines(stateFile, Encoding.UTF8))
                {
                    int split = line.IndexOf('=');
                    if (split > 0) values[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
                var report = new Report();
                report.State = Value(values, "state");
                report.Installed = Value(values, "installed");
                report.Latest = Value(values, "latest");
                report.Error = Value(values, "error");
                report.Detail = Value(values, "detail");
                report.Time = Value(values, "time");
                report.Added = Value(values, "added");
                report.Removed = Value(values, "removed");
                report.Failed = Value(values, "failed");
                readStamp = stamp;
                cached = report;
            }
            catch (IOException)
            {
                // The helper is swapping the file in right now; the next poll reads it.
            }
            return cached;
        }

        private static string Value(Dictionary<string, string> values, string key)
        {
            string value;
            return values.TryGetValue(key, out value) ? value : "";
        }

        private static string Quote(string value)
        {
            // A trailing backslash would escape the closing quote.
            return "\"" + value.TrimEnd('\\') + "\"";
        }
    }
}
