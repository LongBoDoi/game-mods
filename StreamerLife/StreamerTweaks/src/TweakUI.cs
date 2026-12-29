using System;
using UnityEngine;

namespace StreamerTweaks
{
    /// <summary>
    /// The F1 panel. IMGUI, drawn in Vietnamese, in the same dark style as the Bone's Cafe and
    /// Kebab Chefs panels. While it is open the cursor is free and the camera stays still
    /// (Plugin.FreeCursor / StillCamera). Clicking a toggle saves the config.
    /// </summary>
    internal class TweakUI : MonoBehaviour
    {
        private const float PanelWidth = 460f;
        private const float Pad = 12f;
        private const float Row = 24f;
        private const int WindowId = 0x51D7EA;

        internal static bool Open;
        private Rect _panel = new Rect(40f, 40f, PanelWidth, 200f);

        private KeyCode _toggleKey = KeyCode.F1;
        private string _toggleKeyText;

        private void Update()
        {
            if (Input.GetKeyDown(ResolveToggleKey())) Open = !Open;
        }

        private KeyCode ResolveToggleKey()
        {
            string text = Plugin.ToggleKey.Value;
            if (text != _toggleKeyText)
            {
                _toggleKeyText = text;
                try { _toggleKey = (KeyCode)Enum.Parse(typeof(KeyCode), text, true); }
                catch (ArgumentException) { _toggleKey = KeyCode.None; }
                if (_toggleKey == KeyCode.None)
                {
                    Plugin.Log.LogWarning("ToggleKey '" + text + "' is not a key name; using F1.");
                    _toggleKey = KeyCode.F1;
                }
            }
            return _toggleKey;
        }

        // --------------------------------------------------------------------- gui

        private void OnGUI()
        {
            if (!Open) return;

            // Swap our skin in around our own drawing only; GUI.skin is global state.
            GUISkin previous = GUI.skin;
            var skin = UiSkin();
            if (skin != null) GUI.skin = skin;
            try
            {
                _panel = GUI.Window(WindowId, _panel, DrawWindow, "", GUIStyle.none);
                // Keep the title bar on screen so the panel can always be dragged back.
                _panel.x = Mathf.Clamp(_panel.x, 0f, Mathf.Max(0f, Screen.width - _panel.width));
                _panel.y = Mathf.Clamp(_panel.y, 0f, Mathf.Max(0f, Screen.height - 30f));
            }
            catch (Exception e)
            {
                LogOnce("Panel failed: " + e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                GUI.skin = previous;
            }
        }

        private void DrawWindow(int id)
        {
            Backdrop(new Rect(0f, 0f, _panel.width, _panel.height));

            float x = Pad, w = PanelWidth - 2f * Pad, y = Pad;

            GUI.Label(new Rect(x, y, w, 22f), "<b>Streamer Life Tweaks</b>   —   " + ResolveToggleKey() + " để đóng");
            GUI.DragWindow(new Rect(0f, 0f, _panel.width, Pad + 22f));
            y += 30f;

            GUI.Label(new Rect(x, y, w, Row), "<b>Tay và túi đồ</b>");
            y += Row;

            Toggle(ref y, x, w, Plugin.InstantBag, "  Chuyển đồ túi ↔ tay ngay lập tức");
            Hint(ref y, x, w, "Lấy ra, cất vào và đổi đồ không phải chờ thanh tiến trình 2 giây.");

            Toggle(ref y, x, w, Plugin.InstantPickUp, "  Nhặt đồ ngay khi giữ E");
            Hint(ref y, x, w, "Bấm nhanh E vẫn dùng đồ vật như bình thường.");

            GUI.Label(new Rect(x, y, w, Row), "<b>Máy tính</b>");
            y += Row;

            Toggle(ref y, x, w, Plugin.NoHackAttacks, "  Không bị hacker tấn công máy tính");
            Hint(ref y, x, w, "Không còn màn hình hack, không mất tiền hay BTC.");

            Toggle(ref y, x, w, Plugin.EasyBots, "  Bot Countar Strika dễ nhất");
            Hint(ref y, x, w, "Bot bắn chậm, nhìn gần, ít giáp, gây ít sát thương. Áp dụng từ hiệp sau.");

            _panel.height = y + Pad;
        }

        private void Toggle(ref float y, float x, float w, BepInEx.Configuration.ConfigEntry<bool> entry, string label)
        {
            bool on = GUI.Toggle(new Rect(x, y, w, Row), entry.Value, label);
            if (on != entry.Value) entry.Value = on; // BepInEx saves the config on set
            y += Row;
        }

        private static void Hint(ref float y, float x, float w, string text)
        {
            GUI.Label(new Rect(x + 18f, y, w - 18f, Row), "<i>" + text + "</i>");
            y += Row + 4f;
        }

        // -------------------------------------------------------------------- theme

        private static readonly Color PanelFill = new Color(0.05f, 0.05f, 0.07f, 0.95f);
        private static readonly Color PanelEdge = new Color(0.55f, 0.58f, 0.66f, 0.9f);
        private static readonly Color TextBright = new Color(0.94f, 0.95f, 0.97f);
        private static Texture2D _fillTex, _edgeTex;
        private static GUISkin _skin;
        private static bool _skinTried;

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>A near-opaque dark ground with a light edge, so text reads over any room.</summary>
        private static void Backdrop(Rect r)
        {
            if (_fillTex == null) _fillTex = Solid(PanelFill);
            if (_edgeTex == null) _edgeTex = Solid(PanelEdge);
            GUI.DrawTexture(r, _fillTex);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), _edgeTex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), _edgeTex);
            GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), _edgeTex);
            GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), _edgeTex);
        }

        /// <summary>
        /// A light-on-dark copy of the IMGUI skin with an OS font: IMGUI's built-in font is not
        /// guaranteed to carry Vietnamese diacritics; Segoe UI ships with Windows and covers them.
        /// </summary>
        private static GUISkin UiSkin()
        {
            if (_skinTried) return _skin;
            _skinTried = true;
            try
            {
                var copy = Instantiate(GUI.skin);
                copy.hideFlags = HideFlags.HideAndDontSave;

                foreach (var name in new[] { "Segoe UI", "Arial", "Tahoma" })
                {
                    var f = Font.CreateDynamicFontFromOSFont(name, 14);
                    if (f != null) { copy.font = f; break; }
                }

                foreach (var s in new[] { copy.label, copy.toggle })
                {
                    s.richText = true;
                    foreach (var st in new[] { s.normal, s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused })
                        st.textColor = TextBright;
                }
                copy.label.wordWrap = true;
                _skin = copy;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("UI theme failed (" + e.Message + "); using the game's IMGUI skin.");
                _skin = null;
            }
            return _skin;
        }

        private static string _lastLog;

        private static void LogOnce(string msg)
        {
            if (msg == _lastLog) return;
            _lastLog = msg;
            Plugin.Log.LogWarning(msg);
        }
    }
}
