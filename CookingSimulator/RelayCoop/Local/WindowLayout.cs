using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // Puts this copy's window where Player 1 said (layout.txt): borderless, at an exact screen
    // rectangle. Guest windows also never take focus, so the keyboard stays with Player 1 even
    // when someone clicks a guest window.
    // While windows are laid out, the game must not re-apply its own resolution setting (it does at start,
    // on scene loads and when a window gets focus back), or the windows would jump back to its size.
    internal static class WindowLayout
    {
        public enum Mode { Auto, SplitScreen }
        public enum Split { SideBySide, Stacked }

        public struct Rect
        {
            public int X, Y, W, H;
            public override string ToString() => $"{X},{Y} {W}x{H}";
            public bool SameAs(Rect o) => X == o.X && Y == o.Y && W == o.W && H == o.H;
        }

        /// <summary>Players with a window right now (from layout.txt; Player 1 alone otherwise).</summary>
        public static readonly List<int> LivePlayers = new List<int> { 1 };

        /// <summary>The size a guest was started at (from -screen-width / -screen-height).</summary>
        public static int LaunchWidth, LaunchHeight;

        private static string s_layoutText;
        private static Rect? s_target;
        private static float s_nextPoll, s_nextCheck;
        private static int s_applyStage;     // 0 idle, 1 resolution requested, 2 placed
        private static int s_stageFrame;
        private static IntPtr s_hwnd;

        // Player 1's window as it was before co-op, to put back when the last guest leaves.
        private static bool s_saved;
        private static FullScreenMode s_savedMode;
        private static int s_savedW, s_savedH;
        private static long s_savedStyle, s_savedExStyle;
        private static RECT s_savedRect;

        public static void Install(Harmony harmony)
        {
            // Every way the game applies its resolution setting (start, scene loads, focus, the settings menu) ends here.
            harmony.Patch(AccessTools.Method(typeof(QualityManager), nameof(QualityManager.UpdateResolution), new[] { typeof(string) }),
                prefix: new HarmonyMethod(typeof(WindowLayout), nameof(GameResolutionPrefix)));
            harmony.Patch(AccessTools.Method(typeof(QualityManager), nameof(QualityManager.UpdateFullscreen)),
                prefix: new HarmonyMethod(typeof(WindowLayout), nameof(GameResolutionPrefix)));
        }

        /// <summary>True while this window sits where Player 1 put it.</summary>
        public static bool HasTarget => s_target != null;

        private static bool GameResolutionPrefix() => s_target == null;

        static WindowLayout()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-screen-width") int.TryParse(args[i + 1], out LaunchWidth);
                else if (args[i] == "-screen-height") int.TryParse(args[i + 1], out LaunchHeight);
            }
        }

        public static void Update()
        {
            if (Time.realtimeSinceStartup >= s_nextPoll)
            {
                s_nextPoll = Time.realtimeSinceStartup + 0.5f;
                string text = LocalCoop.Read("layout.txt");
                if (text != s_layoutText)
                {
                    s_layoutText = text;
                    ReadLayout(text);
                }
            }

            if (s_target == null || s_applyStage == 0) return;
            Rect r = s_target.Value;
            // Every step waits a few frames for Unity to finish the window change before it.
            if (s_applyStage != Verify && Time.frameCount - s_stageFrame < 3) return;

            switch (s_applyStage)
            {
                case PartialPlace:
                    Place(r);
                    Next(Verify);
                    return;
                case Verify:
                    if (Time.realtimeSinceStartup < s_nextCheck) return;
                    s_nextCheck = Time.realtimeSinceStartup + 1f;
                    if (IsPlaced(r)) return;
                    // The game or the user moved it; put it back - but never fight forever.
                    if (++s_retries > 5)
                    {
                        Log.Warn($"Window for Player {LocalCoop.Player} keeps moving away from {r}; leaving it where it is.");
                        s_applyStage = 0;
                        return;
                    }
                    // Already borderless and windowed but the wrong size: Unity (when the window was not started
                    // borderless) sizes it for the frame it thinks it still has. Put it back without asking
                    // Unity for a new resolution, which would do the same again.
                    if (Screen.fullScreenMode == FullScreenMode.Windowed && IsBorderless())
                    {
                        Place(r);
                        Next(Verify);
                        return;
                    }
                    Begin(r);
                    return;
            }
        }

        private const int PartialPlace = 1, Verify = 2;
        private static int s_retries;

        private static void Next(int stage)
        {
            s_applyStage = stage;
            s_stageFrame = Time.frameCount;
            s_nextCheck = Time.realtimeSinceStartup + 1f;
        }

        private static void ReadLayout(string text)
        {
            LivePlayers.Clear();
            Rect? mine = null;
            foreach (string[] f in LocalCoop.Lines(text))
            {
                if (f.Length < 5 || !int.TryParse(f[0], out int p)) continue;
                LivePlayers.Add(p);
                if (p != LocalCoop.Player) continue;
                mine = new Rect
                {
                    X = int.Parse(f[1], CultureInfo.InvariantCulture),
                    Y = int.Parse(f[2], CultureInfo.InvariantCulture),
                    W = int.Parse(f[3], CultureInfo.InvariantCulture),
                    H = int.Parse(f[4], CultureInfo.InvariantCulture),
                };
            }
            if (LivePlayers.Count == 0) LivePlayers.Add(1);

            if (mine == null)
            {
                // Player 1 with no guests left: give the window back as it was.
                if (!LocalCoop.IsGuest && s_target != null) Restore();
                s_target = null;
                s_applyStage = 0;
                return;
            }
            if (s_target != null && s_target.Value.SameAs(mine.Value)) return;
            s_target = mine;
            s_retries = 0;
            Begin(mine.Value);
        }

        private static void Begin(Rect r)
        {
            if (!LocalCoop.IsGuest && !s_saved) Save();
            Log.Info($"Window for Player {LocalCoop.Player}: {r}");
            // Always a borderless window, even over a whole monitor: this game's fullscreen window minimizes
            // whenever it loses focus, and the other players' windows never have it.
            if (Screen.fullScreenMode != FullScreenMode.Windowed || Screen.width != r.W || Screen.height != r.H)
                Screen.SetResolution(r.W, r.H, FullScreenMode.Windowed);
            Next(PartialPlace);
        }

        /// <summary>Guests never take focus: the keyboard stays with Player 1.</summary>
        private static void MarkNoActivate()
        {
            if (!LocalCoop.IsGuest) return;
            IntPtr hwnd = Hwnd();
            if (hwnd == IntPtr.Zero) return;
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_NOACTIVATE) == 0) SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE));
            // A new window comes up in front and takes the keyboard; while we are in front we may hand it back.
            if (GetForegroundWindow() == hwnd)
            {
                IntPtr host = FindUnityWindow((uint)LocalCoop.HostPid);
                if (host != IntPtr.Zero && SetForegroundWindow(host)) Log.Info("Local co-op: gave the keyboard back to Player 1's window.");
            }
        }

        private static void Place(Rect r)
        {
            IntPtr hwnd = Hwnd();
            if (hwnd == IntPtr.Zero) return;
            if (IsIconic(hwnd)) ShowWindow(hwnd, SW_SHOWNOACTIVATE);   // minimized (Win+D...): bring it back without taking focus
            long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            style &= ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_MAXIMIZE);
            style |= WS_POPUP | WS_VISIBLE;
            SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
            MarkNoActivate();
            // Guests stay on top: they never take focus, so once another app covered one, clicking would not bring it back.
            if (LocalCoop.IsGuest) SetWindowPos(hwnd, HWND_TOPMOST, r.X, r.Y, r.W, r.H, SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            else SetWindowPos(hwnd, IntPtr.Zero, r.X, r.Y, r.W, r.H, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        }

        private static bool IsBorderless()
        {
            IntPtr hwnd = Hwnd();
            return hwnd != IntPtr.Zero && (GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64() & WS_CAPTION) == 0;
        }

        private static bool IsPlaced(Rect r)
        {
            IntPtr hwnd = Hwnd();
            if (hwnd == IntPtr.Zero) return true;
            if (!GetWindowRect(hwnd, out RECT wr)) return true;
            long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            bool ok = wr.Left == r.X && wr.Top == r.Y && wr.Right - wr.Left == r.W && wr.Bottom - wr.Top == r.H
                    && (style & WS_CAPTION) == 0 && Screen.fullScreenMode == FullScreenMode.Windowed;
            if (!ok && s_misplacedLogs++ < 5)
                Log.Info($"Window moved off its place: at {wr.Left},{wr.Top} {wr.Right - wr.Left}x{wr.Bottom - wr.Top}, " +
                    $"style 0x{style:X}, mode {Screen.fullScreenMode} {Screen.width}x{Screen.height}; wanted {r}.");
            return ok;
        }

        private static int s_misplacedLogs;

        private static void Save()
        {
            IntPtr hwnd = Hwnd();
            s_savedMode = Screen.fullScreenMode;
            s_savedW = Screen.width;
            s_savedH = Screen.height;
            if (hwnd != IntPtr.Zero)
            {
                s_savedStyle = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
                s_savedExStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                GetWindowRect(hwnd, out s_savedRect);
            }
            s_saved = true;        }

        private static void Restore()
        {
            if (!s_saved) return;
            s_saved = false;
            Log.Info($"Restoring Player 1's window ({s_savedMode} {s_savedW}x{s_savedH}).");
            IntPtr hwnd = Hwnd();
            if (s_savedMode == FullScreenMode.Windowed && hwnd != IntPtr.Zero)
            {
                SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(s_savedStyle));
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(s_savedExStyle));
                SetWindowPos(hwnd, IntPtr.Zero, s_savedRect.Left, s_savedRect.Top, s_savedRect.Right - s_savedRect.Left,
                    s_savedRect.Bottom - s_savedRect.Top, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            }
            Screen.SetResolution(s_savedW, s_savedH, s_savedMode);
        }

        // --- Player 1: decide everyone's rectangle ------------------------------------------

        public static List<KeyValuePair<int, Rect>> Plan(IList<int> players)
        {
            var result = new List<KeyValuePair<int, Rect>>();
            List<Monitor> monitors = Monitors();
            if (monitors.Count == 0) return result;

            // Player 1's monitor first, then the others left to right.
            Monitor home = monitors[0];
            IntPtr hwnd = Hwnd();
            if (hwnd != IntPtr.Zero)
            {
                IntPtr hm = MonitorFromWindow(hwnd, MONITOR_DEFAULTTOPRIMARY);
                home = monitors.Find(m => m.Handle == hm) ?? home;
            }
            var order = new List<Monitor> { home };
            foreach (Monitor m in monitors)
                if (m != home) order.Add(m);

            if (LocalCoop.Layout.Value == Mode.Auto && order.Count >= players.Count)
            {
                for (int i = 0; i < players.Count; i++) result.Add(new KeyValuePair<int, Rect>(players[i], order[i].Bounds));
                return result;
            }

            Rect b = home.Bounds;
            if (players.Count == 1)
            {
                result.Add(new KeyValuePair<int, Rect>(players[0], b));
            }
            else if (players.Count == 2)
            {
                bool stacked = LocalCoop.SplitDirection.Value == Split.Stacked;
                for (int i = 0; i < 2; i++)
                {
                    Rect r = stacked
                        ? new Rect { X = b.X, Y = b.Y + i * (b.H / 2), W = b.W, H = i == 0 ? b.H / 2 : b.H - b.H / 2 }
                        : new Rect { X = b.X + i * (b.W / 2), Y = b.Y, W = i == 0 ? b.W / 2 : b.W - b.W / 2, H = b.H };
                    result.Add(new KeyValuePair<int, Rect>(players[i], r));
                }
            }
            else
            {
                int halfW = b.W / 2, halfH = b.H / 2;
                for (int i = 0; i < players.Count && i < 4; i++)
                {
                    int col = i % 2, row = i / 2;
                    result.Add(new KeyValuePair<int, Rect>(players[i], new Rect
                    {
                        X = b.X + col * halfW,
                        Y = b.Y + row * halfH,
                        W = col == 0 ? halfW : b.W - halfW,
                        H = row == 0 ? halfH : b.H - halfH,
                    }));
                }
            }
            return result;
        }

        private sealed class Monitor
        {
            public IntPtr Handle;
            public Rect Bounds;
            public bool Primary;
        }

        private static List<Monitor> Monitors()
        {
            var list = new List<Monitor>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data) =>
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref info))
                {
                    list.Add(new Monitor
                    {
                        Handle = hMon,
                        Primary = (info.dwFlags & 1) != 0,
                        Bounds = new Rect { X = info.rcMonitor.Left, Y = info.rcMonitor.Top, W = info.rcMonitor.Right - info.rcMonitor.Left, H = info.rcMonitor.Bottom - info.rcMonitor.Top },
                    });
                }
                return true;
            }, IntPtr.Zero);
            list.Sort((a, b) => a.Primary != b.Primary ? (a.Primary ? -1 : 1) : a.Bounds.X != b.Bounds.X ? a.Bounds.X.CompareTo(b.Bounds.X) : a.Bounds.Y.CompareTo(b.Bounds.Y));
            return list;
        }

        // --- This process's game window -------------------------------------------------------

        public static IntPtr Hwnd()
        {
            if (s_hwnd != IntPtr.Zero && IsWindow(s_hwnd)) return s_hwnd;
            s_hwnd = FindUnityWindow((uint)Process.GetCurrentProcess().Id);
            return s_hwnd;
        }

        private static IntPtr FindUnityWindow(uint pid)
        {
            IntPtr found = IntPtr.Zero;
            var cls = new StringBuilder(64);
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint owner);
                if (owner != pid || !IsWindowVisible(h)) return true;
                cls.Length = 0;
                GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() != "UnityWndClass") return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // --- Win32 --------------------------------------------------------------------------

        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const long WS_POPUP = 0x80000000L, WS_VISIBLE = 0x10000000L, WS_CAPTION = 0x00C00000L,
            WS_THICKFRAME = 0x00040000L, WS_SYSMENU = 0x00080000L, WS_MINIMIZEBOX = 0x00020000L,
            WS_MAXIMIZEBOX = 0x00010000L, WS_MAXIMIZE = 0x01000000L, WS_EX_NOACTIVATE = 0x08000000L;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
        private const uint MONITOR_DEFAULTTOPRIMARY = 1, MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rc, IntPtr data);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        private const int SW_SHOWNOACTIVATE = 4;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    }
}
