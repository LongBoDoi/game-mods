using System;
using BepInEx.Configuration;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// The F10 panel: every setting with arrows to change it, live, while the kitchen stays in
    /// view, plus the frame rate and the resolution the scene is drawn at. Used with the mouse;
    /// the cursor is shown while the panel is open. Changes are saved to the same config file
    /// MOD Settings edits.
    /// </summary>
    internal sealed class Panel
    {
        private bool open;
        private Rect window;
        private Vector2 scroll;
        private bool cursorTaken;
        private bool cursorWasVisible;
        private CursorLockMode cursorWasLocked;

        private float fps;
        private int frames;
        private float fpsSince;

        private string flash;
        private float flashUntil;

        private GUIStyle label, value, button, header, small, box;
        private float styledFor;

        internal void Toggle()
        {
            open = !open;
            if (!open) ReleaseCursor();
        }

        internal void Close()
        {
            open = false;
            ReleaseCursor();
        }

        internal void Flash(string text)
        {
            flash = text;
            flashUntil = Time.unscaledTime + 2.5f;
        }

        internal void Tick()
        {
            frames++;
            float now = Time.unscaledTime;
            if (now - fpsSince >= 0.5f)
            {
                fps = frames / (now - fpsSince);
                frames = 0;
                fpsSince = now;
            }
            if (open)
            {
                if (!cursorTaken)
                {
                    cursorWasVisible = Cursor.visible;
                    cursorWasLocked = Cursor.lockState;
                    cursorTaken = true;
                }
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        private void ReleaseCursor()
        {
            if (!cursorTaken) return;
            Cursor.visible = cursorWasVisible;
            Cursor.lockState = cursorWasLocked;
            cursorTaken = false;
        }

        internal void Draw()
        {
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Style(scale);

            if (flash != null && Time.unscaledTime < flashUntil)
            {
                var content = new GUIContent(flash);
                Vector2 size = box.CalcSize(content);
                GUI.Box(new Rect((Screen.width - size.x) / 2f, 40f * scale, size.x, size.y), content, box);
            }
            if (!open) return;

            float width = 620f * scale;
            float height = Mathf.Min(Screen.height - 40f * scale, 900f * scale);
            window = new Rect(20f * scale, (Screen.height - height) / 2f, width, height);
            GUI.Box(window, GUIContent.none, box);
            GUILayout.BeginArea(new Rect(window.x + 12f * scale, window.y + 10f * scale, window.width - 24f * scale, window.height - 20f * scale));

            GUILayout.BeginHorizontal();
            GUILayout.Label("Graphics Plus " + Plugin.Version, header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Lang.T("Close", "Đóng"), button, GUILayout.Width(110f * scale))) Close();
            GUILayout.EndHorizontal();

            GUILayout.Label(Status(), small);
            GUILayout.Space(6f * scale);

            scroll = GUILayout.BeginScrollView(scroll);
            string section = null;
            string tooltip = null;
            foreach (Settings.Row row in Settings.Rows)
            {
                if (row.Entry.SettingType == typeof(KeyboardShortcut)) continue;
                if (row.Entry.Definition.Section != section)
                {
                    section = row.Entry.Definition.Section;
                    GUILayout.Space(6f * scale);
                    GUILayout.Label(SectionName(section), header);
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(Settings.Name(row), row.Names.Description), label, GUILayout.Width(300f * scale));
                if (GUILayout.Button("<", button, GUILayout.Width(44f * scale))) Step(row, -1);
                GUILayout.Label(Show(row), value, GUILayout.Width(150f * scale));
                if (GUILayout.Button(">", button, GUILayout.Width(44f * scale))) Step(row, 1);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(GUI.tooltip)) tooltip = GUI.tooltip;
            GUILayout.Label(tooltip ?? Lang.T("Point at a setting to see what it does. F11 compares with the game's own look.",
                "Trỏ chuột vào một cài đặt để xem nó làm gì. F11 để so với hình gốc của game."), small, GUILayout.Height(64f * scale));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Settings.Active ? Lang.T("Turn off (F11)", "Tắt (F11)") : Lang.T("Turn on (F11)", "Bật (F11)"), button))
                Settings.Enabled.Value = !Settings.Enabled.Value;
            if (GUILayout.Button(Lang.T("Restore defaults", "Về mặc định"), button))
            {
                foreach (Settings.Row row in Settings.Rows)
                    if (row.Entry.SettingType != typeof(KeyboardShortcut)) row.Entry.BoxedValue = row.Entry.DefaultValue;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private string Status()
        {
            string text = Lang.T("FPS ", "Khung hình/giây ") + Mathf.RoundToInt(fps);
            foreach (CameraFx fx in CameraFx.All)
            {
                if (fx == null || fx.RenderWidth == 0) continue;
                text += Lang.T("   ·   scene drawn at ", "   ·   cảnh vẽ ở ") + fx.RenderWidth + "×" + fx.RenderHeight;
                break;
            }
            text += Lang.T("   ·   screen ", "   ·   màn hình ") + Screen.width + "×" + Screen.height;
            if (!Settings.Active) text += Lang.T("   ·   OFF", "   ·   ĐANG TẮT");
            return text;
        }

        private static string SectionName(string section)
        {
            switch (section)
            {
                case "General": return Lang.T("General", "Chung");
                case "Image": return Lang.T("Image", "Hình ảnh");
                case "Lighting": return Lang.T("Lighting", "Ánh sáng");
                case "Textures": return Lang.T("Textures", "Kết cấu");
                case "Effects": return Lang.T("Effects", "Hiệu ứng");
                default: return section;
            }
        }

        private static string Show(Settings.Row row)
        {
            object v = row.Entry.BoxedValue;
            if (v is bool) return (bool)v ? Lang.T("On", "Bật") : Lang.T("Off", "Tắt");
            if (v is Enum) return Settings.EnumLabel(v);
            if (v is float)
            {
                float f = (float)v;
                if (f == 0f && (row.Entry == Settings.ShadowDistance || row.Entry == Settings.LodBias)) return Lang.T("Game", "Theo game");
                if (row.Entry == Settings.RenderScale) return f == 1f ? Lang.T("Off (1x)", "Tắt (1x)") : f.ToString("0.##") + "x";
                return f.ToString("0.##");
            }
            if (v is int)
            {
                int i = (int)v;
                if (i == 0 && row.Entry == Settings.PixelLights) return Lang.T("Game", "Theo game");
                return i.ToString();
            }
            return Convert.ToString(v);
        }

        private static void Step(Settings.Row row, int direction)
        {
            ConfigEntryBase entry = row.Entry;
            object v = entry.BoxedValue;
            if (v is bool) { entry.BoxedValue = !(bool)v; return; }
            if (v is Enum)
            {
                Array values = Enum.GetValues(v.GetType());
                int index = Array.IndexOf(values, v);
                index = (index + direction + values.Length) % values.Length;
                entry.BoxedValue = values.GetValue(index);
                return;
            }
            var floatRange = entry.Description.AcceptableValues as AcceptableValueRange<float>;
            if (v is float && floatRange != null)
            {
                float next = (float)v + direction * row.Step;
                next = Mathf.Round(next / row.Step) * row.Step;
                entry.BoxedValue = (float)Math.Round(Mathf.Clamp(next, floatRange.MinValue, floatRange.MaxValue), 3);
                return;
            }
            var intRange = entry.Description.AcceptableValues as AcceptableValueRange<int>;
            if (v is int && intRange != null)
                entry.BoxedValue = Mathf.Clamp((int)v + direction, intRange.MinValue, intRange.MaxValue);
        }

        private void Style(float scale)
        {
            if (label != null && styledFor == scale) return;
            styledFor = scale;
            int font = Mathf.RoundToInt(17 * scale);
            box = new GUIStyle(GUI.skin.box);
            box.normal.background = Solid(new Color(0.07f, 0.08f, 0.1f, 0.92f));
            box.fontSize = font;
            box.normal.textColor = Color.white;
            box.padding = new RectOffset(Mathf.RoundToInt(14 * scale), Mathf.RoundToInt(14 * scale), Mathf.RoundToInt(8 * scale), Mathf.RoundToInt(8 * scale));
            label = new GUIStyle(GUI.skin.label) { fontSize = font, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = new Color(0.9f, 0.92f, 0.95f);
            value = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            value.normal.textColor = new Color(1f, 0.85f, 0.4f);
            header = new GUIStyle(label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold };
            header.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(15 * scale), wordWrap = true, alignment = TextAnchor.UpperLeft };
            small.normal.textColor = new Color(0.75f, 0.78f, 0.82f);
            button = new GUIStyle(GUI.skin.button) { fontSize = font };
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
