using UnityEngine;

namespace RelayCoop
{
    // On-screen prompts for local co-op. Guests: which player this window is and what it waits for.
    // Player 1: why the other windows wait, after Player 1 left the session they had.
    internal static class LocalOverlay
    {
        private static GUIStyle big, small;
        private static Texture2D bg;

        public static void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            if (LocalCoop.IsGuest) DrawGuest(scale);
            else DrawHost(scale);
        }

        private static void DrawGuest(float scale)
        {
            string who = "Player " + LocalCoop.Player;
            if (InputOwnership.WaitingForOtherGuest)
            {
                Box($"{who}\nWaiting for the other players to pick their controllers...", big, scale, 0.45f);
                return;
            }
            if (InputOwnership.MyPad == null)
            {
                Box($"{who}\nPress LB + RB together on your controller", big, scale, 0.45f);
                return;
            }
            switch (LocalLink.State)
            {
                case LocalLink.GuestState.WaitingForHost:
                    Box($"{who} - waiting for Player 1 to host (Co-op in Player 1's menu)", small, scale, 0.08f);
                    break;
                case LocalLink.GuestState.Joining:
                    Box($"{who} - joining Player 1...", small, scale, 0.08f);
                    break;
                case LocalLink.GuestState.WaitingForKitchen:
                    if (!GameManager.DuringGame) Box($"{who} - waiting for Player 1 to open a kitchen (Career or Sandbox)", small, scale, 0.08f);
                    break;
            }
        }

        private static void DrawHost(float scale)
        {
            if (Launcher.HasGuests && LocalLink.HostingSuppressed && !Session.Active)
                Box($"Local co-op: the other windows wait until you host again (Co-op menu, {Plugin.PanelKey.Value})", small, scale, 0.08f);
        }

        private static void Box(string text, GUIStyle style, float scale, float yFraction)
        {
            var content = new GUIContent(text);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            float textW = Mathf.Min(w * 0.9f, style.CalcSize(content).x + 8f);   // slack: at exactly its own width the label wraps a line it was not sized for
            float textH = style.CalcHeight(content, textW);
            var rect = new Rect((w - textW) / 2f, h * yFraction - textH / 2f, textW, textH);
            rect.y = Mathf.Clamp(rect.y, 0f, h - textH);
            Color c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(rect, bg);
            GUI.color = c;
            GUI.Label(rect, content, style);
            GUI.matrix = old;
        }

        private static void EnsureStyles()
        {
            if (big != null) return;
            bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 1f));
            bg.Apply();
            big = new GUIStyle(GUI.skin.label)
            {
                fontSize = 40,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(36, 36, 24, 24),
            };
            big.normal.textColor = Color.white;
            small = new GUIStyle(big) { fontSize = 22, fontStyle = FontStyle.Normal, padding = new RectOffset(18, 18, 10, 10) };
            small.normal.textColor = Color.white;
        }
    }
}
