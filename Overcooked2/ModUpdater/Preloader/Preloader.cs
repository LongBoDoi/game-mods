using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

// No file version on purpose: Release.ps1 asks every changed DLL with one for a version bump in its
// own sources, and this one ships with ModUpdater, whose version is bumped instead.

namespace ModUpdater.Preloader
{
    /// <summary>
    /// Mod Updater's launch step, a BepInEx preloader patcher (BepInEx\patchers). BepInEx runs it
    /// while the game starts, before any plugin is loaded. It runs ModUpdater.ps1 -AtLaunch and waits
    /// for it: the helper installs a newer release and the mods chosen in MOD Settings, so this same
    /// launch loads them and nobody has to restart. It patches nothing.
    /// </summary>
    public static class Patcher
    {
        // The helper caps its own downloads; this only keeps a stuck one from holding the game forever.
        private const int Limit = 5 * 60 * 1000;

        public static IEnumerable<string> TargetDLLs { get { return new string[0]; } }

        public static void Patch(AssemblyDefinition assembly) { }

        public static void Initialize()
        {
            ManualLogSource log = Logger.CreateLogSource("Mod Updater");
            try { Run(log); }
            catch (Exception error) { log.LogError("Không chạy được bước cập nhật khi mở game: " + error.Message); }
        }

        private static void Run(ManualLogSource log)
        {
            // The helper is Windows PowerShell.
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            string script = Path.Combine(Path.Combine(Paths.PluginPath, "ModUpdater"), "ModUpdater.ps1");
            if (!File.Exists(script)) return;   // Mod Updater was removed by hand
            bool check = CheckOnStart(Path.Combine(Paths.ConfigPath, "com.manhl.overcooked2.modupdater.cfg"));
            string work = Path.Combine(Paths.CachePath, "ModUpdater");
            // Switched off, it only runs for queued installs, or a version the Check button found.
            if (!check && !File.Exists(Path.Combine(work, "changes.txt")) && !CheckFound(Path.Combine(work, "state.txt"))) return;

            string windows = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
            string powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(powershell)) powershell = "powershell.exe";
            var info = new ProcessStartInfo(powershell,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File " + Quote(script) +
                " -GameDir " + Quote(Paths.GameRootPath) + " -AtLaunch" + (check ? "" : " -NoCheck"));
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Paths.GameRootPath;

            log.LogInfo(check ? "Kiểm tra và cài bản mới trước khi nạp mod..." : "Cài các mod đã chọn trước khi nạp mod...");
            var watch = Stopwatch.StartNew();
            using (Process helper = Process.Start(info))
            {
                if (!helper.WaitForExit(Limit))
                {
                    log.LogWarning("Trình cập nhật chạy quá lâu; mở game luôn.");
                    try { helper.Kill(); } catch (Exception) { }
                    return;
                }
            }
            log.LogInfo("Xong sau " + watch.Elapsed.TotalSeconds.ToString("0.0") + " giây.");
        }

        /// <summary>The plugin's "CheckOnStart" setting, read from its config file (on unless set to false).</summary>
        private static bool CheckOnStart(string config)
        {
            try
            {
                if (!File.Exists(config)) return true;
                foreach (string line in File.ReadAllLines(config))
                {
                    string[] parts = line.Split('=');
                    if (parts.Length == 2 && parts[0].Trim() == "CheckOnStart")
                        return !string.Equals(parts[1].Trim(), "false", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception) { }
            return true;
        }

        private static bool CheckFound(string state)
        {
            try { return File.Exists(state) && File.ReadAllText(state).StartsWith("state=available"); }
            catch (Exception) { return false; }
        }

        private static string Quote(string value)
        {
            // A trailing backslash would escape the closing quote.
            return "\"" + value.TrimEnd('\\') + "\"";
        }
    }
}
