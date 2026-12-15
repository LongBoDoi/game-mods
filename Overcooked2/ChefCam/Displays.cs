using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace ChefCam
{
    /// <summary>
    /// The monitors once Unity has opened more than one (Windows only). Unity can't close a monitor it opened, and
    /// its "Unity Secondary Display" windows are ordinary windows: they keep covering the monitor, sit in the
    /// taskbar, and a click on one takes the focus from the game (full screen, the game then minimises). So each
    /// one is made a window that never takes the focus, shown while a view uses its monitor and hidden otherwise.
    /// Also paces the frames while two monitors are open, and finds which monitor the mouse is on. Checked every
    /// frame from Plugin.LateUpdate, after the views, so settings changed in menus and a rebuild inside one frame
    /// (no flicker) are both caught.
    /// </summary>
    internal static class Displays
    {
        private const string SecondaryTitle = "Unity Secondary Display";
        private static int s_active = 1;      // displays open, the main one included
        private static int s_shown = -1;      // bit d: display d's window is shown (d > 0); -1 until first set, so every window gets styled
        private static int s_vsync = -1, s_fps;
        private static bool s_patched;
        private static Rect[] s_monitors;     // each display's monitor on the desktop, in Unity's order; read only in Show
        private static IntPtr s_mainWindow;
        private static bool s_warned;

        internal static void Tick()
        {
            int active = 1;
            Display[] all = Display.displays;
            for (int i = 1; i < all.Length; i++) if (all[i].active) active++;
            s_active = active;

            // Two monitors each waiting for their own vsync make the frame rate jump between their refresh rates: pace the
            // frames by the main monitor instead, for as long as a second monitor is open (Unity keeps drawing to it).
            if (active > 1 && s_vsync < 0)
            {
                s_vsync = QualitySettings.vSyncCount;
                s_fps = Application.targetFrameRate;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Screen.currentResolution.refreshRate > 0 ? Screen.currentResolution.refreshRate : 60;
            }
            else if (active <= 1 && s_vsync >= 0)
            {
                QualitySettings.vSyncCount = s_vsync;
                Application.targetFrameRate = s_fps;
                s_vsync = -1;
            }

            if (active <= 1 || Application.platform != RuntimePlatform.WindowsPlayer) return;
            if (!s_patched)
            {
                s_patched = true;
                Patches.SecondaryDisplays();
            }
            int wanted = 0;
            foreach (Views.View v in Views.All)
                if (v.Display > 0 && v.Display < 31) wanted |= 1 << v.Display;
            if (wanted != s_shown) Show(wanted);
        }

        /// <summary>The mouse: x, y in the pixels of the display it is on (y up), z that display. Over the main window it is
        /// Input.mousePosition on display 0, and so it is with one display; on no shown display, display 0 at a point
        /// outside the main window.</summary>
        internal static Vector3 Cursor()
        {
            Vector3 mouse = Input.mousePosition;
            mouse.z = 0f;
            if (s_active <= 1 || Application.platform != RuntimePlatform.WindowsPlayer) return mouse;
            POINT p;
            if (!GetCursorPos(out p)) return mouse;
            if (s_mainWindow == IntPtr.Zero || !IsWindow(s_mainWindow)) FindWindows(null);
            RECT client;
            POINT origin = new POINT();
            if (s_mainWindow != IntPtr.Zero && GetClientRect(s_mainWindow, out client) && ClientToScreen(s_mainWindow, ref origin)
                && p.x >= origin.x && p.x < origin.x + client.right && p.y >= origin.y && p.y < origin.y + client.bottom)
                return mouse;
            Display[] all = Display.displays;
            for (int d = 1; s_monitors != null && d < all.Length && d < s_monitors.Length; d++)
            {
                if ((s_shown & (1 << d)) == 0 || !all[d].active) continue;
                // Unity puts the window at the monitor's corner, at its rendering size.
                int left = (int)s_monitors[d].x, top = (int)s_monitors[d].y;
                int w = all[d].renderingWidth, h = all[d].renderingHeight;
                if (p.x >= left && p.x < left + w && p.y >= top && p.y < top + h)
                    return new Vector3(p.x - left, top + h - p.y, d);
            }
            return mouse;
        }

        /// <summary>Shows the windows of the displays in <paramref name="wanted"/> and hides the others.</summary>
        private static void Show(int wanted)
        {
            s_shown = wanted;
            s_monitors = Monitors();
            if (s_monitors == null)
            {
                if (!s_warned) Plugin.Log.LogWarning("Không biết cửa sổ màn hình phụ nào thuộc màn hình nào, nên không ẩn/hiện được.");
                s_warned = true;
                return;
            }
            var log = new StringBuilder();
            FindWindows(delegate(IntPtr window, int display)
            {
                long style = GetExStyle(window);
                if ((style & WS_EX_NOACTIVATE) == 0)
                {
                    // Never takes the focus, and out of the taskbar (which reads the style when the window is shown again).
                    ShowWindow(window, SW_HIDE);
                    SetExStyle(window, style | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
                    SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                }
                bool used = (wanted & (1 << display)) != 0;
                ShowWindow(window, used ? SW_SHOWNA : SW_HIDE);
                log.Append(" ").Append(display + 1).Append(used ? " hiện" : " ẩn");
            });
            if (log.Length > 0) Plugin.Log.LogInfo("Cửa sổ màn hình phụ:" + log);
        }

        private static Rect[] Monitors()
        {
            try { return MonitorLayout.FromWindows(Display.displays.Length); }
            catch (Exception error)
            {
                if (!s_warned) Plugin.Log.LogWarning("Không đọc được vị trí các màn hình: " + error.Message);
                s_warned = true;
                return null;
            }
        }

        /// <summary>This game's windows: remembers the main one and hands each secondary one, with its display, to
        /// <paramref name="each"/> (matched by its top-left corner against the monitors in Unity's order).</summary>
        private static void FindWindows(Action<IntPtr, int> each)
        {
            uint self = GetCurrentProcessId();
            var name = new StringBuilder(64);
            EnumWindowsProc visit = delegate(IntPtr window, IntPtr data)
            {
                uint process;
                GetWindowThreadProcessId(window, out process);
                if (process != self) return true;
                name.Length = 0;
                GetClassNameW(window, name, name.Capacity);
                if (name.ToString() != "UnityWndClass") return true;
                name.Length = 0;
                GetWindowTextW(window, name, name.Capacity);
                if (name.ToString() != SecondaryTitle)
                {
                    s_mainWindow = window;
                    return true;
                }
                RECT r;
                if (each == null || s_monitors == null || !GetWindowRect(window, out r)) return true;
                for (int d = 1; d < s_monitors.Length; d++)
                    if (s_monitors[d].Contains(new Vector2(r.left, r.top)))
                    {
                        each(window, d);
                        break;
                    }
                return true;
            };
            EnumWindows(visit, IntPtr.Zero);
            GC.KeepAlive(visit);
        }

        private static long GetExStyle(IntPtr window)
        {
            return IntPtr.Size == 8 ? GetWindowLongPtr64(window, GWL_EXSTYLE).ToInt64() : GetWindowLong32(window, GWL_EXSTYLE);
        }

        private static void SetExStyle(IntPtr window, long style)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(window, GWL_EXSTYLE, new IntPtr(style));
            else SetWindowLong32(window, GWL_EXSTYLE, (int)style);
        }

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
        private const int SW_HIDE = 0, SW_SHOWNA = 8;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr window, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr window, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out RECT rect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref POINT point);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr64(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr64(IntPtr window, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong32(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong32(IntPtr window, int index, int value);
    }
}
