using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RelayCoop
{
    // Local co-op: every extra player on this PC gets their own copy of the game in their own window
    // (a monitor each, or a share of Player 1's monitor), started by Player 1's game and joined to
    // Player 1's co-op session over a loopback TCP connection - the same session online friends join
    // over Steam, so everything Relay Co-op syncs works for them too.
    //
    // Player 1 is the copy started normally. Guests are started by Player 1 with
    //   -relaycoop-local <n> -relaycoop-localhost <Player 1's process id>
    // and the copies of one session share %TEMP%\CookingSimLocalCoop\<Player 1's process id>\:
    //   layout.txt  "<player> <x> <y> <w> <h>" per open window (written by Player 1)
    //   claims.txt  "<player> <utc ticks>" per controller a guest took (guests; Player 1 prunes it)
    //   host.txt    the loopback port Player 1's session listens on, empty when none (Player 1)
    //   quit-<n>    asks guest n to close (Player 1)
    //
    //   LocalCoop.cs        who this copy is, settings, the shared folder; Player 1 opens/closes windows
    //   LocalLink.cs        Player 1 hosts for the guests; guests join
    //   MultiTransport.cs   one host session over Steam/LAN and loopback at once
    //   GuestIsolation.cs   guests: own saves, settings.ini and PlayerPrefs; no Steam lobby
    //   InputOwnership.cs   every copy drops the input of controllers that are someone else's
    //   WindowLayout.cs     every copy: its window at the rectangle Player 1 assigned
    //   FramePacing.cs      frame-rate cap so the windows share the graphics card fairly
    //   ScreenPrefsGuard.cs (Shared\LocalCoop) Unity's window settings are put back once every copy has closed
    //   LocalOverlay.cs     on-screen prompts
    internal static class LocalCoop
    {
        public const string PlayerArg = "-relaycoop-local";
        public const string HostArg = "-relaycoop-localhost";
        public const string PlayersArg = "-relaycoop-players";

        public static int Player { get; private set; } = 1;
        public static int HostPid { get; private set; }
        public static bool IsGuest => Player > 1;
        public static string Dir { get; private set; }

        /// <summary>Guests: always. Player 1: while at least one guest window is open.</summary>
        public static bool Active => IsGuest || Launcher.HasGuests;

        /// <summary>" (P2)" for a guest, so the players can be told apart; empty for Player 1.</summary>
        public static string NameSuffix => IsGuest ? $" (P{Player})" : "";

        public static int MaxPlayers => Mathf.Clamp(Plugin.MaxPlayers.Value, 2, 4);

        internal static ConfigEntry<string> AddPlayerKey;
        internal static ConfigEntry<WindowLayout.Mode> Layout;
        internal static ConfigEntry<WindowLayout.Split> SplitDirection;
        internal static ConfigEntry<string> PlayerMonitors, PlayerOrder;
        internal static ConfigEntry<int> FrameRateCap;
        internal static ConfigEntry<bool> GuestSound;
        internal static ConfigEntry<bool> AutoHost;
        internal static ConfigEntry<int> PlayersAtStart;

        /// <summary>Reads the command line. Runs first in Plugin.Awake: a guest must not write the shared config file.</summary>
        public static void ReadArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            int self = Process.GetCurrentProcess().Id;
            HostPid = self;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == PlayerArg && int.TryParse(args[i + 1], out int p) && p >= 2 && p <= 4) Player = p;
                else if (args[i] == HostArg && int.TryParse(args[i + 1], out int h) && h > 0) HostPid = h;
            }
            if (!IsGuest || HostPid == self) { Player = 1; HostPid = self; }
            Dir = Path.Combine(Root, HostPid.ToString(CultureInfo.InvariantCulture));
        }

        public static void Bind(ConfigFile cfg)
        {
            AddPlayerKey = cfg.Bind("Local", "AddPlayerKey", "F7",
                "Player 1: opens a window for one more player on this PC. With Shift held: closes the most recently opened one.");
            Layout = cfg.Bind("Local", "Layout", WindowLayout.Mode.Auto,
                "Auto: each player on the monitor PlayerMonitors gives them (by default a monitor each; with more players than monitors, " +
                "players on one monitor share it). SplitScreen: everybody shares Player 1's monitor. Also in Settings > Co-op.");
            SplitDirection = cfg.Bind("Local", "TwoPlayerSplit", WindowLayout.Split.SideBySide,
                "How two players share one monitor: SideBySide (left / right) or Stacked (top / bottom). Three or four get a quarter each.");
            PlayerMonitors = cfg.Bind("Local", "PlayerMonitors", "",
                "Auto layout: the monitor of Player 1, 2, 3, 4, e.g. \"2,1\" puts Player 1 on monitor 2 and Player 2 on monitor 1. " +
                "Monitor 1 is the main one, then left to right. Empty = Player 1's monitor first, then the others. Set in Settings > Co-op.");
            PlayerOrder = cfg.Bind("Local", "PlayerOrder", "",
                "Players sharing a monitor split it in this order (left to right, or top to bottom, then the lower quarters), " +
                "e.g. \"2,1\" puts Player 2 on the left. Empty = 1,2,3,4. Set in Settings > Co-op.");
            FrameRateCap = cfg.Bind("Local", "FrameRateCap", 0,
                new ConfigDescription("While other windows are open, no window draws faster than this (fps). 0 = each window's own monitor " +
                    "refresh rate, or the game's FPS setting when lower. The windows share one graphics card.", new AcceptableValueRange<int>(0, 500)));
            GuestSound = cfg.Bind("Local", "GuestSound", false,
                "Play sound in the other players' windows too. Off by default: every window is in the same kitchen, so it only doubles Player 1's sound.");
            AutoHost = cfg.Bind("Local", "AutoHost", true,
                "While other players' windows are open and Player 1 is not in a co-op session, Player 1 hosts one for them " +
                "(on this PC only). Hosting online over Steam instead lets online friends and the players here play together.");
            PlayersAtStart = cfg.Bind("Local", "PlayersAtStart", 1,
                new ConfigDescription("Open this many windows (Player 1 included) once the main menu shows. 1 = only when you press AddPlayerKey. " +
                    "Also -relaycoop-players <n> on the command line.", new AcceptableValueRange<int>(1, 4)));
        }

        /// <summary>Patches that must be in place before the game reads its settings, saves or input.</summary>
        public static void Install(Harmony harmony)
        {
            Try("GuestIsolation", () => { if (IsGuest) GuestIsolation.Apply(harmony); });
            Try("InputOwnership", () => InputOwnership.Install(harmony));
            Try("WindowLayout", () => WindowLayout.Install(harmony));
            Try("FramePacing", () => { if (IsGuest) FramePacing.BoostThisProcess(); });
            Try("Launcher", () => { if (!IsGuest) Launcher.Init(); });
            Log.Info(IsGuest
                ? $"Local co-op: this is Player {Player}'s window (Player 1 is process {HostPid})."
                : $"Local co-op: press {AddPlayerKey.Value} to open a window for another player on this PC.");
        }

        private static void Try(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Log.Error($"Local co-op {what} setup failed, that part is off: {e}"); }
        }

        // ------------------------------------------------------------------ the shared folder

        public static string Root => Path.Combine(Path.GetTempPath(), "CookingSimLocalCoop");

        public static string FilePath(string name) => Path.Combine(Dir, name);

        public static string Read(string name)
        {
            string path = FilePath(name);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null; }
                catch (IOException) { Thread.Sleep(5); }
                catch (UnauthorizedAccessException) { Thread.Sleep(5); }
            }
            return null;
        }

        /// <summary>Writes through a temp file so readers never see half a file.</summary>
        public static void Write(string name, string text)
        {
            Directory.CreateDirectory(Dir);
            string path = FilePath(name);
            string temp = path + "." + Process.GetCurrentProcess().Id + ".tmp";
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    File.WriteAllText(temp, text, new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    return;
                }
                catch (IOException) { Thread.Sleep(10); }
                catch (UnauthorizedAccessException) { Thread.Sleep(10); }
            }
            Log.Warn("Could not write " + path);
        }

        /// <summary>Appends one line; claims from several guests can arrive at once.</summary>
        public static void AppendLine(string name, string line)
        {
            Directory.CreateDirectory(Dir);
            string path = FilePath(name);
            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.None))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
                        fs.Write(bytes, 0, bytes.Length);
                    }
                    return;
                }
                catch (IOException) { Thread.Sleep(10); }
            }
            Log.Warn("Could not append to " + path);
        }

        public static void Delete(string name)
        {
            try { File.Delete(FilePath(name)); } catch { }
        }

        public static IEnumerable<string[]> Lines(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0) yield return line.Split(' ');
            }
        }

        public static bool IsAlive(int pid)
        {
            try { using (var p = Process.GetProcessById(pid)) return !p.HasExited; }
            catch { return false; }
        }
    }

    // Player 1's side: opens and closes the other players' windows, tells every window where to sit
    // (layout.txt), and forgets a guest's controller when it leaves.
    internal static class Launcher
    {
        private const string SteamAppId = "641320";

        private static readonly SortedDictionary<int, Process> guests = new SortedDictionary<int, Process>();
        private static float nextCheck;
        private static string lastLayout;
        private static int playersAtStart;
        private static bool openedAtStart;

        public static bool HasGuests => guests.Count > 0;
        public static int GuestCount => guests.Count;
        public static List<int> Players => new List<int> { 1 }.Concat(guests.Keys).ToList();

        public static void Init()
        {
            CleanStaleSessions();
            playersAtStart = LocalCoop.PlayersAtStart.Value;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == LocalCoop.PlayersArg && int.TryParse(args[i + 1], out int n)) playersAtStart = Mathf.Clamp(n, 1, 4);
        }

        private static void CleanStaleSessions()
        {
            try
            {
                if (!Directory.Exists(LocalCoop.Root)) return;
                foreach (string dir in Directory.GetDirectories(LocalCoop.Root))
                    if (int.TryParse(Path.GetFileName(dir), out int pid) && pid != LocalCoop.HostPid && !LocalCoop.IsAlive(pid))
                        Directory.Delete(dir, true);
                if (Directory.Exists(LocalCoop.Dir)) Directory.Delete(LocalCoop.Dir, true);
            }
            catch { }
        }

        public static void Update()
        {
            if (LocalCoop.IsGuest) return;

            if (KeyPressed(LocalCoop.AddPlayerKey.Value, out bool shift))
            {
                if (shift) RemoveLast();
                else Add();
            }

            if (!openedAtStart && playersAtStart > 1 && AutoStart.MenuUp())
            {
                openedAtStart = true;
                while (guests.Count + 1 < playersAtStart && Add()) { }
            }

            if (Time.realtimeSinceStartup < nextCheck) return;
            nextCheck = Time.realtimeSinceStartup + 1f;

            var gone = guests.Where(kv => HasExited(kv.Value)).Select(kv => kv.Key).ToList();
            foreach (int p in gone)
            {
                Log.Info($"Local co-op: Player {p}'s window closed.");
                Overlay.Toast($"Player {p}'s window closed");
                guests[p].Dispose();
                guests.Remove(p);
                ForgetClaims(p);
                LocalCoop.Delete("quit-" + p);
            }
            if (gone.Count > 0) WriteLayout();
        }

        public static bool Add()
        {
            int player = Enumerable.Range(2, LocalCoop.MaxPlayers - 1).FirstOrDefault(p => !guests.ContainsKey(p));
            if (player == 0)
            {
                Overlay.Toast($"Already {LocalCoop.MaxPlayers} players on this PC (Session.MaxPlayers).");
                return false;
            }
            if (Session.IsClient)
            {
                Overlay.Toast("Players on this PC join Player 1's kitchen: leave your friend's session and host, then add them.");
                return false;
            }

            var players = new List<int> { 1 };
            players.AddRange(guests.Keys);
            players.Add(player);
            players.Sort();
            WindowLayout.Rect rect = WindowLayout.Plan(players).First(kv => kv.Key == player).Value;

            string exe = Process.GetCurrentProcess().MainModule.FileName;
            string guestData = GuestIsolation.SettingsFolder(player);
            Directory.CreateDirectory(guestData);
            var cmd = new StringBuilder();
            cmd.Append($"{LocalCoop.PlayerArg} {player} {LocalCoop.HostArg} {LocalCoop.HostPid} -screen-fullscreen 0 -popupwindow ");
            cmd.Append($"-screen-width {rect.W} -screen-height {rect.H} -logFile \"{Path.Combine(guestData, "Player.log")}\"");
            // Test runs: the guest checks the same things Player 1 does.
            foreach (string a in Environment.GetCommandLineArgs())
                if (a == "-relaycoop-selftest" || a.StartsWith("-relaycoop-check-")) cmd.Append(' ').Append(a);
            var psi = new ProcessStartInfo(exe, cmd.ToString())
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            // What Steam sets for the games it starts; lets the guest's Steam API find the game without restarting through Steam.
            psi.EnvironmentVariables["SteamAppId"] = SteamAppId;
            psi.EnvironmentVariables["SteamGameId"] = SteamAppId;
            // BepInEx's loader (Doorstop) marks this process with DOORSTOP_* variables; inherited, they make
            // the guest's loader think mods are already loaded, and it skips them.
            foreach (string key in psi.EnvironmentVariables.Keys.Cast<string>().ToList())
                if (key.StartsWith("DOORSTOP_", StringComparison.OrdinalIgnoreCase)) psi.EnvironmentVariables.Remove(key);

            try
            {
                Directory.CreateDirectory(LocalCoop.Dir);
                GameMods.Shared.ScreenPrefsGuard.Arm(LocalCoop.FilePath("restore-window-settings.ps1"), Log.Source);
                LocalCoop.Delete("quit-" + player);
                guests[player] = Process.Start(psi);
                Log.Info($"Local co-op: opened a window for Player {player} (process {guests[player].Id}) at {rect}.");
                Overlay.Toast($"Opening Player {player}'s window...");
                LocalLink.GuestAdded();
                WriteLayout();
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Local co-op: could not start another copy of the game: " + e);
                Overlay.Toast("Could not open another window - see BepInEx\\LogOutput.log.");
                return false;
            }
        }

        public static void RemoveLast()
        {
            if (guests.Count == 0) return;
            int player = guests.Keys.Last();
            LocalCoop.Write("quit-" + player, "");
            Overlay.Toast($"Closing Player {player}'s window...");
        }

        /// <summary>Tells every window where to sit; also after the co-op menu changed the layout settings.</summary>
        internal static void WriteLayout()
        {
            var players = new List<int>();
            if (guests.Count > 0)
            {
                players.Add(1);
                players.AddRange(guests.Keys);
            }
            var sb = new StringBuilder();
            foreach (var kv in WindowLayout.Plan(players))
                sb.Append(kv.Key).Append(' ').Append(kv.Value.X).Append(' ').Append(kv.Value.Y).Append(' ')
                  .Append(kv.Value.W).Append(' ').Append(kv.Value.H).Append('\n');
            string text = sb.ToString();
            if (text == lastLayout) return;
            lastLayout = text;
            LocalCoop.Write("layout.txt", text);
        }

        private static void ForgetClaims(int player)
        {
            string text = LocalCoop.Read("claims.txt");
            if (text == null) return;
            var kept = LocalCoop.Lines(text).Where(f => f[0] != player.ToString(CultureInfo.InvariantCulture)).Select(f => string.Join(" ", f));
            LocalCoop.Write("claims.txt", string.Concat(kept.Select(l => l + "\n")));
        }

        public static void Shutdown()
        {
            if (LocalCoop.IsGuest) return;
            foreach (int p in guests.Keys) LocalCoop.Write("quit-" + p, "");
            LocalCoop.Write("host.txt", "");
        }

        private static bool HasExited(Process p)
        {
            try { return p.HasExited; } catch { return true; }
        }

        private static bool KeyPressed(string keyName, out bool shift)
        {
            shift = false;
            if (!CoopMenu.KeyPressed(keyName)) return false;
            var kb = Keyboard.current;
            shift = kb != null && kb.shiftKey.isPressed;
            return true;
        }
    }

    // Drives the local co-op parts every frame, in order.
    internal sealed class LocalCoopModule : Module
    {
        public override void Update()
        {
            Guard.Run("Local.Launcher", Launcher.Update);
            Guard.Run("Local.Input", InputOwnership.Update);
            Guard.Run("Local.Window", WindowLayout.Update);
            Guard.Run("Local.Link", LocalLink.Update);
            Guard.Run("Local.Frames", FramePacing.Update);
            Guard.Run("Local.FrameStats", FrameStats.Update);
            if (LocalCoop.IsGuest) Guard.Run("Local.Guest", GuestIsolation.Update);
        }

        public override void LateUpdate()
        {
            if (LocalCoop.IsGuest && !LocalCoop.GuestSound.Value) AudioListener.volume = 0f;
        }

        public override void OnGUI() => LocalOverlay.Draw();
    }
}
