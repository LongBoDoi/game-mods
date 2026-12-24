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
    /// not). It installs at the next launch, before any mod loads (ModUpdater.Preloader.dll starts it
    /// then); from the running game it is only started to check GitHub, or to start the game again
    /// after a restart. The mods to install or remove wait in changes.txt (see <see cref="ModQueue"/>).
    /// </summary>
    internal sealed class Updater
    {
        internal sealed class Report
        {
            internal string State = "";
            internal string Installed = "";
            internal string From = "";     // the release before this update; "" when a helper before 3.2 made it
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
        private readonly string reportedFile;
        internal readonly string ChangesFile;
        private Process helper;
        private DateTime readStamp;
        private Report cached = new Report();

        internal Updater(string gameDir, string script, string workDir)
        {
            this.gameDir = gameDir;
            this.script = script;
            stateFile = Path.Combine(workDir, "state.txt");
            reportedFile = Path.Combine(workDir, "reported.txt");
            ChangesFile = Path.Combine(workDir, "changes.txt");
            Directory.CreateDirectory(workDir);
        }

        /// <summary>True while a check this game started is still running.</summary>
        internal bool Busy
        {
            get
            {
                try { return helper != null && !helper.HasExited; }
                catch { return false; }
            }
        }

        internal bool ScriptFound { get { return File.Exists(script); } }

        /// <summary>The Check button: ask GitHub whether a newer release is out.</summary>
        internal void Check()
        {
            if (Busy) return;
            helper = Start("-CheckOnly");
        }

        /// <summary>Restart: a helper waits for the game to close and starts it again through Steam;
        /// the launch step then installs what is pending. The caller quits the game right after.</summary>
        internal bool Restart()
        {
            return Start("-Restart -WaitPid " + Process.GetCurrentProcess().Id) != null;
        }

        private Process Start(string mode)
        {
            string windows = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
            string powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(powershell)) powershell = "powershell.exe";
            var info = new ProcessStartInfo(powershell,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File " + Quote(script) +
                " -GameDir " + Quote(gameDir) + " " + mode);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = gameDir;
            try { return Process.Start(info); }
            catch (Exception error)
            {
                Plugin.Log.LogError("Không chạy được trình cập nhật (PowerShell): " + error.Message);
                return null;
            }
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
                report.From = Value(values, "from");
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
