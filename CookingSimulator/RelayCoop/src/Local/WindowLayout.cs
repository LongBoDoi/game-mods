using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // Puts this copy's window where Player 1 said (layout.txt): borderless, at an exact screen
    // rectangle. Guest windows also never take focus, so the keyboard stays with Player 1 even
    // when someone clicks a guest window. Instead they follow Player 1's window: in front, behind
    // other apps and hidden together with it.
    // The mouse stays inside Player 1's window while that window is in front, also in an online session without other windows.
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
            harmony.Patch(AccessTools.Method(typeof(UnityEngine.UI.CanvasScaler), "HandleScaleWithScreenSize"),
                prefix: new HarmonyMethod(typeof(WindowLayout), nameof(FitUiPrefix)));
        }

        // The game's UI is made for 16:9 and scales with the window's height, so in a half-screen window
        // (narrower than 16:9) the HUD and menus spill past its sides. While laid out, every UI gets a reference
        // size of the window's own shape: it then scales to fit inside, and the game's own UI maths (which read
        // the reference size, e.g. GUIKitchen.Scale and the virtual cursor) stay right. Key: instance id -> original size.
        private static readonly Dictionary<int, Vector2> s_uiSize = new Dictionary<int, Vector2>();

        private static void FitUiPrefix(UnityEngine.UI.CanvasScaler __instance)
        {
            int id = __instance.GetInstanceID();
            if (!s_uiSize.TryGetValue(id, out Vector2 size))
            {
                if (s_target == null) return;
                s_uiSize[id] = size = __instance.referenceResolution;
            }
            else if (s_target == null)
            {
                __instance.referenceResolution = size;
                s_uiSize.Remove(id);
                return;
            }
            if (Screen.height <= 0 || size.y <= 0f) return;
            float aspect = (float)Screen.width / Screen.height;
            __instance.referenceResolution = aspect < size.x / size.y
                ? new Vector2(size.x, size.x / aspect)      // narrower: full width, taller canvas
                : new Vector2(size.y * aspect, size.y);     // wider: full height, wider canvas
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

            LockMouse();
            if (s_target == null) return;
            if (LocalCoop.IsGuest) FollowHost();
            // Minimized or hidden: leave it, and check its place once it is back.
            if (s_applyStage == 0 || Away(Hwnd())) return;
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

        /// <summary>Minimized or hidden. Unity runs a frame in the middle of minimizing, when the window is already
        /// parked at -32000 but Windows does not call it minimized yet.</summary>
        private static bool Away(IntPtr hwnd) =>
            IsIconic(hwnd) || !IsWindowVisible(hwnd) || GetWindowRect(hwnd, out RECT r) && r.Left <= -32000;

        private static RECT? s_clip;

        /// <summary>Player 1, while windows are laid out or in a session: the mouse can't leave this window as long as it is in front.</summary>
        private static void LockMouse()
        {
            if (LocalCoop.IsGuest) return;
            GetClipCursor(out RECT now);
            IntPtr hwnd = Hwnd();
            if ((s_target != null || Session.Active) && hwnd != IntPtr.Zero && GetForegroundWindow() == hwnd && !Away(hwnd) && GetClientRect(hwnd, out RECT w))
            {
                // The picture without the frame: a maximized window's frame reaches onto the next monitor.
                MapWindowPoints(hwnd, IntPtr.Zero, ref w, 2);
                // Checked every frame: Unity frees the mouse whenever the game shows its cursor. A smaller area inside
                // the window is Unity's own lock while the player looks around; leave that one.
                if (now.Left >= w.Left && now.Top >= w.Top && now.Right <= w.Right && now.Bottom <= w.Bottom) return;
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    // Windows dropped Unity's lock (another window was in front for a moment) and Unity does not renew it.
                    w.Left = w.Right = (w.Left + w.Right) / 2;
                    w.Top = w.Bottom = (w.Top + w.Bottom) / 2;
                }
                if (ClipCursor(ref w)) s_clip = w;
            }
            else if (s_clip != null)
            {
                // Only our own lock: the app now in front may have set one too.
                if (now.Equals(s_clip.Value)) ClipCursor(IntPtr.Zero);
                s_clip = null;
            }
        }

        private static IntPtr s_host;
        private static bool s_hostInFront;

        /// <summary>Guests: hidden while Player 1's window is minimized, brought to the front together with it, never in focus.</summary>
        private static void FollowHost()
        {
            IntPtr me = Hwnd();
            if (s_host == IntPtr.Zero || !IsWindow(s_host)) s_host = FindUnityWindow((uint)LocalCoop.HostPid);
            if (me == IntPtr.Zero || s_host == IntPtr.Zero) return;

            if (IsIconic(s_host))
            {
                // Hidden, not minimized: with no taskbar button, a minimized window leaves its title bar on the desktop.
                if (IsWindowVisible(me)) ShowWindow(me, SW_HIDE);
                s_hostInFront = false;
                return;
            }
            bool back = IsIconic(me) || !IsWindowVisible(me);
            if (back) ShowWindow(me, SW_SHOWNOACTIVATE);
            // Checked every frame: Unity can take the focus long after the window opened, and then holds the
            // keyboard and locks the mouse in this window. Only the window in front may hand it over.
            IntPtr front = GetForegroundWindow();
            if (front == me && SetForegroundWindow(s_host))
            {
                Log.Info("Local co-op: gave the keyboard back to Player 1's window.");
                front = s_host;
            }
            bool hostInFront = front == s_host;
            if (back || hostInFront && !s_hostInFront)
                SetWindowPos(me, s_host, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            s_hostInFront = hostInFront;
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
        }

        private static void Place(Rect r)
        {
            IntPtr hwnd = Hwnd();
            if (hwnd == IntPtr.Zero) return;
            long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            style &= ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MAXIMIZEBOX | WS_MAXIMIZE);
            style |= WS_POPUP | WS_VISIBLE | WS_MINIMIZEBOX;   // the minimize box lets the taskbar button minimize it
            SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
            MarkNoActivate();
            // Guests go right behind Player 1's window, see FollowHost.
            if (LocalCoop.IsGuest && s_host != IntPtr.Zero) SetWindowPos(hwnd, s_host, r.X, r.Y, r.W, r.H, SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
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

        /// <summary>Each player gets a monitor (Local.PlayerMonitors, or all on Player 1's with SplitScreen);
        /// players on one monitor split it in Local.PlayerOrder order.</summary>
        public static List<KeyValuePair<int, Rect>> Plan(IList<int> players)
        {
            var result = new List<KeyValuePair<int, Rect>>();
            List<Monitor> monitors = Monitors();
            if (monitors.Count == 0) return result;
            int home = Home(monitors);
            foreach (var group in players.OrderBy(Rank).GroupBy(p => MonitorOf(p, monitors, home)))
            {
                var list = group.ToList();
                for (int i = 0; i < list.Count && i < 4; i++)
                    // Shared: keep off the taskbar, which stays over a window that does not cover the whole monitor.
                    result.Add(new KeyValuePair<int, Rect>(list[i], Part(list.Count == 1 ? monitors[group.Key].Bounds : monitors[group.Key].Work, list.Count, i)));
            }
            return result;
        }

        // --- Settings > Co-op ---------------------------------------------------------------

        /// <summary>True when each player picks a monitor; otherwise everybody shares one and picks a part of it.</summary>
        public static bool UsesMonitors => LocalCoop.Layout.Value != Mode.SplitScreen && Monitors().Count > 1;

        public static int MonitorCount() => Monitors().Count;

        /// <summary>"Monitor 1 (main)", "Monitor 2 (right)", ... in the numbering of Local.PlayerMonitors.</summary>
        public static string[] MonitorNames()
        {
            List<Monitor> monitors = Monitors();
            Rect main = monitors.Count > 0 ? monitors[0].Bounds : default;
            return monitors.Select((m, i) => $"Monitor {i + 1} (" + (i == 0 ? "main"
                : m.Bounds.X >= main.X + main.W ? "right" : m.Bounds.X + m.Bounds.W <= main.X ? "left"
                : m.Bounds.Y < main.Y ? "above" : "below") + ")").ToArray();
        }

        public static int MonitorOf(int player)
        {
            List<Monitor> monitors = Monitors();
            return monitors.Count == 0 ? 0 : MonitorOf(player, monitors, Home(monitors));
        }

        /// <summary>Saves every player's monitor, so it no longer depends on where Player 1's window is.</summary>
        public static void SetMonitor(int player, int monitor)
        {
            List<Monitor> monitors = Monitors();
            if (monitors.Count == 0) return;
            int home = Home(monitors);
            int[] set = Enumerable.Range(1, 4).Select(p => MonitorOf(p, monitors, home) + 1).ToArray();
            set[player - 1] = monitor + 1;
            LocalCoop.PlayerMonitors.Value = string.Join(",", set.Select(m => m.ToString(CultureInfo.InvariantCulture)).ToArray());
        }

        /// <summary>Where <paramref name="player"/> is among <paramref name="players"/> sharing a monitor (0 = left or top).</summary>
        public static int PositionOf(int player, IList<int> players) => players.OrderBy(Rank).ToList().IndexOf(player);

        /// <summary>Puts <paramref name="player"/> at <paramref name="position"/>; whoever was there takes their old place.</summary>
        public static void SetPosition(int player, int position, IList<int> players)
        {
            List<int> order = players.OrderBy(Rank).ToList();
            int i = order.IndexOf(player);
            if (i < 0 || position < 0 || position >= order.Count || i == position) return;
            order[i] = order[position];
            order[position] = player;
            order.AddRange(Enumerable.Range(1, 4).Where(p => !order.Contains(p)).OrderBy(Rank).ToList());
            LocalCoop.PlayerOrder.Value = string.Join(",", order.Select(p => p.ToString(CultureInfo.InvariantCulture)).ToArray());
        }

        /// <summary>The parts of a monitor <paramref name="n"/> players share, in <see cref="Part"/> order.</summary>
        public static string[] PositionNames(int n) =>
            n == 2 ? (LocalCoop.SplitDirection.Value == Split.Stacked ? new[] { "Top", "Bottom" } : new[] { "Left", "Right" })
                   : new[] { "Top left", "Top right", "Bottom left", "Bottom right" }.Take(n).ToArray();

        private static int Home(List<Monitor> monitors)
        {
            IntPtr hwnd = Hwnd();
            if (hwnd == IntPtr.Zero) return 0;
            IntPtr hm = MonitorFromWindow(hwnd, MONITOR_DEFAULTTOPRIMARY);
            return Math.Max(0, monitors.FindIndex(m => m.Handle == hm));
        }

        private static int MonitorOf(int player, List<Monitor> monitors, int home)
        {
            if (LocalCoop.Layout.Value == Mode.SplitScreen || monitors.Count < 2) return home;
            int[] set = Numbers(LocalCoop.PlayerMonitors.Value);
            if (player - 1 < set.Length && set[player - 1] >= 1 && set[player - 1] <= monitors.Count) return set[player - 1] - 1;
            // Not set: Player 1's monitor, then the others in order; more players than monitors share them.
            var order = new List<int> { home };
            order.AddRange(Enumerable.Range(0, monitors.Count).Where(i => i != home));
            return order[(player - 1) % order.Count];
        }

        private static int Rank(int player)
        {
            int i = Array.IndexOf(Numbers(LocalCoop.PlayerOrder.Value), player);
            return i >= 0 ? i : 10 + player;
        }

        private static int[] Numbers(string text) =>
            (text ?? "").Split(',').Select(s => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0).ToArray();

        /// <summary>Part <paramref name="i"/> of monitor area <paramref name="b"/> shared by <paramref name="n"/> players: halves for two, quarters for more.</summary>
        private static Rect Part(Rect b, int n, int i)
        {
            if (n == 1) return b;
            if (n == 2)
                return LocalCoop.SplitDirection.Value == Split.Stacked
                    ? new Rect { X = b.X, Y = b.Y + i * (b.H / 2), W = b.W, H = i == 0 ? b.H / 2 : b.H - b.H / 2 }
                    : new Rect { X = b.X + i * (b.W / 2), Y = b.Y, W = i == 0 ? b.W / 2 : b.W - b.W / 2, H = b.H };
            int halfW = b.W / 2, halfH = b.H / 2, col = i % 2, row = i / 2;
            return new Rect
            {
                X = b.X + col * halfW,
                Y = b.Y + row * halfH,
                W = col == 0 ? halfW : b.W - halfW,
                H = row == 0 ? halfH : b.H - halfH,
            };
        }

        private sealed class Monitor
        {
            public IntPtr Handle;
            public Rect Bounds, Work;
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
                        Work = new Rect { X = info.rcWork.Left, Y = info.rcWork.Top, W = info.rcWork.Right - info.rcWork.Left, H = info.rcWork.Bottom - info.rcWork.Top },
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
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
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
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern int MapWindowPoints(IntPtr from, IntPtr to, ref RECT points, uint count);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out RECT rect);
        [DllImport("user32.dll")] private static extern bool ClipCursor(ref RECT rect);
        [DllImport("user32.dll")] private static extern bool ClipCursor(IntPtr none);
        private const int SW_SHOWNOACTIVATE = 4, SW_HIDE = 0;
    }
}
