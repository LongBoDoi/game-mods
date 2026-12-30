using System;
using System.Diagnostics;
using System.IO;

namespace ModUpdater
{
    /// <summary>Starts ModUpdater.ps1: with Windows PowerShell on Windows, and with PowerShell 7 through
    /// pwsh.sh, next to the script, on a Mac. Built into both ModUpdater.dll and ModUpdater.Preloader.dll.</summary>
    internal static class HelperProcess
    {
        internal static Process Start(string gameDir, string script, string mode)
        {
            string arguments = Quote(script) + " -GameDir " + Quote(gameDir) + " " + mode;
            ProcessStartInfo info;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                string windows = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
                string powershell = Path.Combine(windows, @"System32\WindowsPowerShell\v1.0\powershell.exe");
                if (!File.Exists(powershell)) powershell = "powershell.exe";
                info = new ProcessStartInfo(powershell,
                    "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File " + arguments);
            }
            else
                info = new ProcessStartInfo("/bin/sh", Quote(Path.Combine(Path.GetDirectoryName(script), "pwsh.sh")) + " " + arguments);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = gameDir;
            return Process.Start(info);
        }

        private static string Quote(string value)
        {
            // A trailing backslash would escape the closing quote.
            return "\"" + value.TrimEnd('\\') + "\"";
        }
    }
}
