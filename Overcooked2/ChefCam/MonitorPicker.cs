using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChefCam
{
    /// <summary>
    /// Draws PlayerMonitors in MOD Settings (OC2ModSettings, renderer API v1) as the monitors laid
    /// out the way Windows has them, each split the way ChefCam will split it, with a tile per player:
    /// drag a tile onto a monitor, or press it to send that player to the next monitor. The value is
    /// still the plain "2,1" text, so the Configuration Manager and the config file work as before.
    /// Reached by name, so ChefCam loads without MOD Settings.
    /// </summary>
    internal static class MonitorPicker
    {
        internal const string ModSettingsId = "com.ch3ngyz.plugin.overcooked2.modsettings";
        internal const int Players = 4;

        private static IDisposable s_lease;

        internal static void Register(ConfigEntry<string> entry)
        {
            try
            {
                PluginInfo info;
                if (!Chainloader.PluginInfos.TryGetValue(ModSettingsId, out info) || info.Instance == null) return;
                object host = info.Instance;
                Type type = host.GetType();
                MethodInfo apiVersion = type.GetMethod("GetApiVersionV1", BindingFlags.Instance | BindingFlags.Public);
                MethodInfo status = type.GetMethod("GetStatusV1", BindingFlags.Instance | BindingFlags.Public);
                MethodInfo register = type.GetMethod("RegisterRendererV1", BindingFlags.Instance | BindingFlags.Public);
                if (apiVersion == null || status == null || register == null) return;
                if ((int)apiVersion.Invoke(host, null) != 1 || (string)status.Invoke(host, null) != "ready") return;
                var protocol = new Dictionary<string, object>();
                protocol["Version"] = 1;
                protocol["Create"] = (Func<RectTransform, ConfigEntryBase, IDictionary<string, object>, IDisposable>)Create;
                s_lease = register.Invoke(host, new object[] { entry, protocol }) as IDisposable;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Không thêm được bảng chọn màn hình vào MOD Settings: " + error);
            }
        }

        internal static void Unregister()
        {
            if (s_lease == null) return;
            try { s_lease.Dispose(); } catch { }
            s_lease = null;
        }

        private static IDisposable Create(RectTransform area, ConfigEntryBase entry, IDictionary<string, object> context)
        {
            var picker = area.gameObject.AddComponent<Picker>();
            picker.Build(area, (ConfigEntry<string>)entry, context);
            return new Lease(delegate { if (picker != null) picker.Closed(); });
        }

        /// <summary>Monitors this game can open (Windows only, as in <see cref="Views"/>).</summary>
        internal static int DisplayCount()
        {
            return Application.platform == RuntimePlatform.WindowsPlayer ? Math.Max(1, Display.displays.Length) : 1;
        }

        /// <summary>The monitor (0-based) of each of the four players for this value, as ChefCam places them.</summary>
        internal static int[] Assigned(string value, int displays)
        {
            var display = new int[Players];
            Views.Place(ViewMode.Monitors, value, displays, display, new Rect[Players]);
            return display;
        }

        /// <summary>The value for these monitors: empty when it is the default order.</summary>
        internal static string Value(int[] display, int displays)
        {
            bool plain = true;
            for (int i = 0; i < display.Length; i++) if (display[i] != i % displays) plain = false;
            return plain ? "" : string.Join(",", display.Select(d => (d + 1).ToString()).ToArray());
        }

        private sealed class Lease : IDisposable
        {
            private Action release;
            internal Lease(Action release) { this.release = release; }
            public void Dispose()
            {
                Action a = release;
                release = null;
                if (a != null) a();
            }
        }
    }

    /// <summary>
    /// Where the monitors are, for drawing them: each one's area on the Windows desktop (pixels,
    /// y down), in Unity's order (Display.displays: the main monitor first). Elsewhere, or if Windows
    /// can't say, the monitors are put side by side at their sizes.
    /// </summary>
    internal static class MonitorLayout
    {
        internal static Rect[] Areas(int count)
        {
            Rect[] areas = null;
            if (Application.platform == RuntimePlatform.WindowsPlayer)
            {
                try { areas = FromWindows(count); }
                catch (Exception error) { Plugin.Log.LogWarning("Không đọc được vị trí các màn hình: " + error.Message); }
            }
            if (areas != null) return areas;
            areas = new Rect[count];
            float x = 0f;
            for (int i = 0; i < count; i++)
            {
                Display d = i < Display.displays.Length ? Display.displays[i] : null;
                float w = d != null && d.systemWidth > 0 ? d.systemWidth : 1920f;
                float h = d != null && d.systemHeight > 0 ? d.systemHeight : 1080f;
                areas[i] = new Rect(x, 0f, w, h);
                x += w;
            }
            return areas;
        }

        private struct Monitor
        {
            internal Rect Area;
            internal bool Main;
        }

        private static Rect[] FromWindows(int count)
        {
            var found = new List<Monitor>();
            MonitorEnumProc each = delegate(IntPtr monitor, IntPtr hdc, ref RECT clip, IntPtr data)
            {
                var info = new MONITORINFOEX();
                info.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                if (!GetMonitorInfo(monitor, ref info)) return true;
                Rect area = new Rect(info.rcMonitor.left, info.rcMonitor.top,
                    info.rcMonitor.right - info.rcMonitor.left, info.rcMonitor.bottom - info.rcMonitor.top);
                // The real pixels, whatever the game's DPI awareness makes GetMonitorInfo report.
                var mode = new DEVMODE();
                mode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(info.szDevice, -1, ref mode) && mode.dmPelsWidth > 0 && mode.dmPelsHeight > 0)
                    area = new Rect(mode.dmPositionX, mode.dmPositionY, mode.dmPelsWidth, mode.dmPelsHeight);
                found.Add(new Monitor { Area = area, Main = (info.dwFlags & 1) != 0 });
                return true;
            };
            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, each, IntPtr.Zero)) return null;
            GC.KeepAlive(each);
            if (found.Count != count || count == 0) return null;

            // Unity puts the main monitor first; the rest keep Windows' order, matched by size where that tells them apart.
            var left = found.OrderBy(m => m.Main ? 0 : 1).ToList();
            var areas = new Rect[count];
            for (int i = 0; i < count; i++)
            {
                int pick = 0;
                Display d = i < Display.displays.Length ? Display.displays[i] : null;
                if (i > 0 && d != null)
                {
                    int same = left.FindIndex(m => (int)m.Area.width == d.systemWidth && (int)m.Area.height == d.systemHeight);
                    if (same >= 0) pick = same;
                }
                areas[i] = left[pick].Area;
                left.RemoveAt(pick);
            }
            return areas;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref RECT clip, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE devMode);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
    }

    /// <summary>The picker in one MOD Settings row: the monitors on the left, the buttons and a hint on the right.</summary>
    internal sealed class Picker : MonoBehaviour
    {
        internal static readonly Color[] PlayerColors =
        {
            new Color(0.20f, 0.52f, 0.95f), new Color(0.90f, 0.27f, 0.25f),
            new Color(0.26f, 0.72f, 0.33f), new Color(0.95f, 0.72f, 0.15f),
        };
        private static readonly Color Backdrop = new Color(0.09f, 0.09f, 0.09f, 0.95f);
        private static readonly Color MonitorFill = new Color(0.19f, 0.19f, 0.19f, 1f);
        private static readonly Color MonitorEdge = new Color(0.32f, 0.32f, 0.32f, 1f);
        private static readonly Color Accent = new Color(0f, 0.47f, 0.84f, 1f);   // Windows' selected-display blue
        private static readonly Color ButtonFill = new Color(0.22f, 0.22f, 0.22f, 1f);

        private static int s_preview = 2;   // how many players the drawing shows; kept while the game runs
        private const float Header = 18f;   // the strip at the top of a monitor with its number, in board pixels

        private ConfigEntry<string> entry;
        private Func<object, IDictionary<string, object>> commit;
        private Font font;
        private RectTransform board;          // the dark area the monitors are drawn in
        private RectTransform monitorLayer, tileLayer;
        private readonly List<Image> monitorFill = new List<Image>();
        private readonly List<Image> monitorEdge = new List<Image>();
        private readonly List<RectTransform> monitorRect = new List<RectTransform>();
        private readonly Tile[] tiles = new Tile[MonitorPicker.Players];
        private Tile previewButton;
        private Text previewLabel, hint;
        private Rect[] areas;                 // each monitor on the desktop
        private Rect[] boxes;                 // each monitor in the board, 0..1
        private int displays;
        private int[] assigned = new int[MonitorPicker.Players];
        private Vector2 boardSize;
        private bool closed;
        private bool hintEnabled;
        private ScreenLayout hintMode;
        internal Tile Dragging;
        internal int DragOver = -1;
        internal int Focused = -1;            // the player whose tile has the focus

        internal void Build(RectTransform area, ConfigEntry<string> configEntry, IDictionary<string, object> context)
        {
            entry = configEntry;
            commit = (Func<object, IDictionary<string, object>>)context["Commit"];
            Text sample = area.parent != null ? area.parent.GetComponentInChildren<Text>(true) : null;
            font = sample != null && sample.font != null ? sample.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            Action<Selectable> registerSelectable = context.ContainsKey("RegisterSelectable") ? context["RegisterSelectable"] as Action<Selectable> : null;

            displays = MonitorPicker.DisplayCount();
            areas = MonitorLayout.Areas(displays);

            board = Box(area, "Monitors", new Vector2(0f, 0f), new Vector2(0.64f, 1f), Backdrop);
            monitorLayer = Box(board, "Screens", Vector2.zero, Vector2.one, Color.clear);
            tileLayer = Box(board, "Players", Vector2.zero, Vector2.one, Color.clear);
            for (int i = 0; i < displays; i++)
            {
                RectTransform edge = Box(monitorLayer, "Monitor" + (i + 1), Vector2.zero, Vector2.one, MonitorEdge);
                RectTransform fill = Box(edge, "Fill", Vector2.zero, Vector2.one, MonitorFill);
                fill.offsetMin = new Vector2(2f, 2f);
                fill.offsetMax = new Vector2(-2f, -2f);
                // Big and faint in the middle, as Windows draws it (seen when nobody is on it), and in the top strip.
                Text number = Label(fill, "Number", (i + 1).ToString(), 34, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
                number.color = new Color(1f, 1f, 1f, 0.3f);
                Text header = Label(fill, "Header", (i + 1) + (i == 0 ? "  " + Lang.T("main", "chính") : ""), 14, TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
                header.rectTransform.offsetMin = new Vector2(6f, 0f);
                header.rectTransform.offsetMax = new Vector2(-4f, -2f);
                header.fontStyle = FontStyle.Bold;
                monitorRect.Add(edge);
                monitorEdge.Add(edge.GetComponent<Image>());
                monitorFill.Add(fill.GetComponent<Image>());
            }
            for (int p = 0; p < MonitorPicker.Players; p++)
            {
                int player = p;
                Tile tile = Tile.Make(this, tileLayer, "Player" + (p + 1), "P" + (p + 1), font, 20, PlayerColors[p], Color.Lerp(PlayerColors[p], Color.white, 0.3f));
                tile.Player = player;
                tile.onClick.AddListener(() => MoveToNext(player));
                tiles[p] = tile;
                if (registerSelectable != null) registerSelectable(tile);
            }

            RectTransform side = Box(area, "Side", new Vector2(0.66f, 0f), new Vector2(1f, 1f), Color.clear);
            previewButton = Tile.Make(this, side, "Preview", "", font, 18, ButtonFill, Accent);
            Place(previewButton.GetComponent<RectTransform>(), 0f, 1f, 0f, 44f);
            previewLabel = previewButton.GetComponentInChildren<Text>();
            previewButton.onClick.AddListener(() => { s_preview = s_preview % MonitorPicker.Players + 1; Show(); });
            Tile reset = Tile.Make(this, side, "Reset", Lang.T("Default order", "Thứ tự mặc định"), font, 18, ButtonFill, Accent);
            Place(reset.GetComponent<RectTransform>(), 0f, 1f, 50f, 44f);
            reset.onClick.AddListener(() => Save(""));
            if (registerSelectable != null) { registerSelectable(previewButton); registerSelectable(reset); }
            hint = Label(side, "Hint", "", 15, TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            hint.rectTransform.offsetMax = new Vector2(-4f, -102f);
            hint.rectTransform.offsetMin = new Vector2(4f, 0f);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.verticalOverflow = VerticalWrapMode.Truncate;
            hint.color = new Color(1f, 1f, 1f, 0.75f);

            if (context.ContainsKey("SetCallbacks"))
            {
                var callbacks = new Dictionary<string, object>();
                callbacks["Refresh"] = (Action)Show;
                ((Action<IDictionary<string, object>>)context["SetCallbacks"])(callbacks);
            }
            if (context.ContainsKey("SetHeight")) ((Action<float>)context["SetHeight"])(300f);
            Show();
        }

        internal void Closed() { closed = true; }

        /// <summary>Reads the setting again and redraws everything.</summary>
        internal void Show()
        {
            if (closed || this == null) return;
            assigned = MonitorPicker.Assigned(entry.Value, displays);
            if (previewLabel != null)
                previewLabel.text = Lang.F("Players shown: {0}", "Hiện {0} người chơi", s_preview);
            for (int p = 0; p < tiles.Length; p++) tiles[p].gameObject.SetActive(p < s_preview);
            if (hint != null) hint.text = Hint();
            Arrange();
        }

        private string Hint()
        {
            hintEnabled = Plugin.Enabled.Value;
            hintMode = Plugin.Mode.Value;
            var lines = new List<string>();
            if (displays < 2)
                lines.Add(Application.platform == RuntimePlatform.WindowsPlayer
                    ? Lang.T("Only one monitor is connected, so every player shares it.", "Chỉ cắm một màn hình nên mọi người dùng chung.")
                    : Lang.T("Monitors view works on Windows only; here every player shares the window.", "Nhiều màn hình chỉ có trên Windows; ở đây mọi người dùng chung cửa sổ game."));
            else
                lines.Add(Lang.T("Drag a player onto a monitor, or press a player to move them to the next one.",
                    "Kéo người chơi thả vào một màn hình, hoặc bấm vào người chơi để chuyển sang màn hình tiếp theo."));
            if (!Plugin.Enabled.Value)
                lines.Add(Lang.T("Chef Cam is off.", "Chef Cam đang tắt."));
            else if (Plugin.Mode.Value != ScreenLayout.Monitors)
                lines.Add(Lang.T("Used when View is Monitors.", "Chỉ dùng khi Góc nhìn là Nhiều màn hình."));
            return string.Join("\n\n", lines.ToArray());
        }

        private void LateUpdate()
        {
            if (board == null) return;
            Vector2 size = board.rect.size;
            if (size != boardSize) Arrange();
            // The switch and View rows can change while this page is open.
            if (hint != null && (Plugin.Enabled.Value != hintEnabled || Plugin.Mode.Value != hintMode)) hint.text = Hint();
        }

        /// <summary>Fits the monitors into the board keeping their shape and places, then puts every
        /// shown player in the part of their monitor ChefCam would give them.</summary>
        private void Arrange()
        {
            if (board == null) return;
            boardSize = board.rect.size;
            if (boardSize.x < 1f || boardSize.y < 1f) return;

            float minX = areas.Min(a => a.xMin), maxX = areas.Max(a => a.xMax);
            float minY = areas.Min(a => a.yMin), maxY = areas.Max(a => a.yMax);
            float w = Math.Max(1f, maxX - minX), h = Math.Max(1f, maxY - minY);
            const float pad = 14f;
            float scale = Math.Min((boardSize.x - 2 * pad) / w, (boardSize.y - 2 * pad) / h);
            float offX = (boardSize.x - w * scale) / 2f, offY = (boardSize.y - h * scale) / 2f;
            boxes = new Rect[displays];
            for (int i = 0; i < displays; i++)
            {
                Rect a = areas[i];
                // Desktop y grows down, UI y grows up; leave a small gap between touching monitors.
                float x0 = offX + (a.xMin - minX) * scale + 2f, x1 = offX + (a.xMax - minX) * scale - 2f;
                float y1 = boardSize.y - (offY + (a.yMin - minY) * scale) - 2f, y0 = boardSize.y - (offY + (a.yMax - minY) * scale) + 2f;
                boxes[i] = Rect.MinMaxRect(x0 / boardSize.x, y0 / boardSize.y, x1 / boardSize.x, y1 / boardSize.y);
                SetAnchors(monitorRect[i], boxes[i]);
            }

            int shown = Math.Min(s_preview, MonitorPicker.Players);
            var display = new int[shown];
            var cells = new Rect[shown];
            Views.Place(ViewMode.Monitors, entry.Value, displays, display, cells);
            for (int p = 0; p < shown; p++)
            {
                if (tiles[p] == Dragging) continue;
                Rect box = boxes[display[p]];
                box.yMax -= Header / boardSize.y;   // keep the monitor's number in sight
                Rect cell = cells[p];
                // Cell is a camera viewport: y = 0 is the bottom, as in the board.
                Rect r = Rect.MinMaxRect(box.xMin + cell.xMin * box.width, box.yMin + cell.yMin * box.height,
                    box.xMin + cell.xMax * box.width, box.yMin + cell.yMax * box.height);
                float inX = 5f / boardSize.x, inY = 5f / boardSize.y;
                SetAnchors(tiles[p].Shape, Rect.MinMaxRect(r.xMin + inX, r.yMin + inY, r.xMax - inX, r.yMax - inY));
            }
            Paint();
        }

        /// <summary>The monitor the focused or dragged player is on (or is over) shows in blue.</summary>
        internal void Paint()
        {
            int lit = Dragging != null ? DragOver : (Focused >= 0 && Focused < assigned.Length ? assigned[Focused] : -1);
            for (int i = 0; i < monitorFill.Count; i++)
            {
                monitorFill[i].color = i == lit ? Accent : MonitorFill;
                monitorEdge[i].color = i == lit ? Color.Lerp(Accent, Color.white, 0.4f) : MonitorEdge;
            }
        }

        private void MoveToNext(int player)
        {
            if (displays < 2) return;
            MoveTo(player, (assigned[player] + 1) % displays);
        }

        internal void MoveTo(int player, int monitor)
        {
            if (monitor < 0 || monitor >= displays || assigned[player] == monitor) { Arrange(); return; }
            var next = (int[])assigned.Clone();
            next[player] = monitor;
            Save(MonitorPicker.Value(next, displays));
        }

        private void Save(string value)
        {
            if (value != entry.Value)
            {
                try { commit(value); }
                catch (Exception error) { Plugin.Log.LogWarning("Không lưu được màn hình của người chơi: " + error.Message); }
            }
            Show();
        }

        /// <summary>The monitor under this point of the board (0..1), or the nearest one.</summary>
        internal int MonitorAt(Vector2 point)
        {
            if (boxes == null) return -1;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < boxes.Length; i++)
            {
                Rect b = boxes[i];
                float dx = Math.Max(0f, Math.Max(b.xMin - point.x, point.x - b.xMax));
                float dy = Math.Max(0f, Math.Max(b.yMin - point.y, point.y - b.yMax));
                float d = dx * dx + dy * dy;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        /// <summary>A screen point in the board, 0..1.</summary>
        internal bool BoardPoint(PointerEventData data, out Vector2 point)
        {
            Vector2 local;
            point = Vector2.zero;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(board, data.position, data.pressEventCamera, out local)) return false;
            Rect r = board.rect;
            point = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            return true;
        }

        internal void DragEnded(Tile tile, Vector2 point)
        {
            Dragging = null;
            DragOver = -1;
            if (displays < 2) { Arrange(); return; }
            MoveTo(tile.Player, MonitorAt(point));
        }

        internal void Rearrange() { Arrange(); }

        // ---- building blocks ----

        private static RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            if (color.a > 0f)
            {
                Image image = go.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
            return rect;
        }

        internal Text Label(Transform parent, string name, string value, int size, TextAnchor align, Vector2 min, Vector2 max)
        {
            RectTransform rect = Box(parent, name, min, max, Color.clear);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = Color.white;
            text.text = value;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetAnchors(RectTransform rect, Rect r)
        {
            rect.anchorMin = new Vector2(r.xMin, r.yMin);
            rect.anchorMax = new Vector2(r.xMax, r.yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>A strip across the parent, <paramref name="top"/> pixels down, <paramref name="height"/> tall.</summary>
        private static void Place(RectTransform rect, float min, float max, float top, float height)
        {
            rect.anchorMin = new Vector2(min, 1f);
            rect.anchorMax = new Vector2(max, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(0f, -top - height);
            rect.offsetMax = new Vector2(0f, -top);
        }
    }

    /// <summary>A button of the picker (a player tile or a side button): a coloured block with a white
    /// frame and a lighter colour while it has the focus or the pointer. Player tiles can be dragged.</summary>
    internal sealed class Tile : T17Button, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Picker Owner;
        internal int Player = -1;
        internal RectTransform Shape;
        private Image back;
        private Outline frame;
        private Color normal, focus;
        private bool selected, hovered;
        private Vector2 dragFrom;

        internal static Tile Make(Picker owner, Transform parent, string name, string label, Font font, int size, Color normal, Color focus)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Image back = go.AddComponent<Image>();
            back.color = normal;
            Outline frame = go.AddComponent<Outline>();
            frame.effectColor = Color.white;
            frame.effectDistance = new Vector2(2f, -2f);
            frame.enabled = false;
            Tile tile = go.AddComponent<Tile>();
            tile.Owner = owner;
            tile.Shape = (RectTransform)go.transform;
            tile.back = back;
            tile.frame = frame;
            tile.normal = normal;
            tile.focus = focus;
            tile.transition = Transition.None;
            tile.targetGraphic = back;
            Text text = owner.Label(go.transform, "Text", label, size, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            return tile;
        }

        private void Restyle()
        {
            bool lit = selected || hovered;
            if (back != null) back.color = lit ? focus : normal;
            if (frame != null) frame.enabled = lit;
            if (Player >= 0 && Owner != null)
            {
                if (selected) Owner.Focused = Player;
                else if (Owner.Focused == Player) Owner.Focused = -1;
                Owner.Paint();
            }
        }

        public override void OnSelect(BaseEventData eventData) { base.OnSelect(eventData); selected = true; Restyle(); }
        public override void OnDeselect(BaseEventData eventData) { base.OnDeselect(eventData); selected = false; Restyle(); }
        public override void OnPointerEnter(PointerEventData eventData) { base.OnPointerEnter(eventData); hovered = true; Restyle(); }
        public override void OnPointerExit(PointerEventData eventData) { base.OnPointerExit(eventData); hovered = false; Restyle(); }

        public void OnBeginDrag(PointerEventData data)
        {
            if (Player < 0 || data.button != PointerEventData.InputButton.Left) return;
            if (!Owner.BoardPoint(data, out dragFrom)) return;
            Owner.Dragging = this;
            Shape.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData data)
        {
            if (Owner.Dragging != this) return;
            Vector2 point;
            if (!Owner.BoardPoint(data, out point)) return;
            Vector2 shift = point - dragFrom;
            dragFrom = point;
            Shape.anchorMin += shift;
            Shape.anchorMax += shift;
            Owner.DragOver = Owner.MonitorAt((Shape.anchorMin + Shape.anchorMax) / 2f);
            Owner.Paint();
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (Owner.Dragging != this) return;
            Owner.DragEnded(this, (Shape.anchorMin + Shape.anchorMax) / 2f);
        }
    }
}
