using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace RelayCoop
{
    // Top-right connection overlay while in a session, plus short toasts ("Alice joined").
    public class Overlay : Module
    {
        private struct Note { public string Text; public float Until; }
        private static readonly List<Note> toasts = new List<Note>();
        private static GUIStyle style;
        private readonly StringBuilder sb = new StringBuilder();

        public static void Toast(string text)
        {
            Log.Info($"Toast: {text}");
            toasts.Add(new Note { Text = text, Until = Time.unscaledTime + 5f });
            if (toasts.Count > 5) toasts.RemoveAt(0);
        }

        public override void Init()
        {
            Session.PlayerJoined += p => { if (!p.IsLocal) Toast($"{p.Name} joined"); };
            Session.PlayerLeft += p => { if (!p.IsLocal) Toast($"{p.Name} left"); };
            Session.Ended += reason => Toast($"Co-op ended: {reason}");
        }

        public override void Update()
        {
            if (CoopPanel.KeyPressed(Plugin.StatsKey.Value)) Plugin.ShowStats.Value = !Plugin.ShowStats.Value;
            toasts.RemoveAll(t => Time.unscaledTime > t.Until);
        }

        public override void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            bool stats = Session.Active && Plugin.ShowStats.Value;
            if (!stats && toasts.Count == 0) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, wordWrap = false };

            sb.Length = 0;
            if (stats)
            {
                sb.Append("Co-op: ").Append(Session.Status);
                foreach (var p in Session.Players.Values)
                {
                    if (p.IsLocal) continue;
                    sb.Append('\n').Append(p.Name).Append("  ").Append(p.PingMs >= 0 ? $"{p.PingMs} ms" : "...");
                    if (p.State != PeerState.Ready) sb.Append("  (").Append(p.State).Append(')');
                    if (Session.IsHost && p.Conn >= 0 && Session.Transport != null) sb.Append("  ").Append(Session.Transport.Describe(p.Conn));
                }
            }
            foreach (var t in toasts) { if (sb.Length > 0) sb.Append('\n'); sb.Append(t.Text); }

            var content = new GUIContent(sb.ToString());
            var size = style.CalcSize(content);
            GUI.Box(new Rect(Screen.width - size.x - 10, 10, size.x, size.y), content, style);
        }
    }
}
