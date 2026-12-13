using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RelayCoop
{
    // The co-op window (IMGUI): host, invite, leave, and a direct TCP connection for testing.
    public class CoopPanel : Module
    {
        private static GUIStyle windowStyle;
        public static bool IsOpen { get; private set; }

        private static Rect rect = new Rect(40, 40, 420, 10);
        private static bool showDirect;
        private static string address = "127.0.0.1";
        private static Vector2 scroll;

        // What we changed to free the cursor and block the game, restored on close.
        private static bool savedKitchen, savedLocked, savedVisible, savedInputLocked;
        private static EventSystem disabledEvents;

        public static void Open() { if (!IsOpen) SetOpen(true); }
        public static void Close() { if (IsOpen) SetOpen(false); }
        public static void Toggle() => SetOpen(!IsOpen);

        internal static bool KeyPressed(string keyName)
        {
            var kb = Keyboard.current;
            if (kb == null || !Enum.TryParse(keyName, true, out Key key) || key == Key.None) return false;
            try { return kb[key].wasPressedThisFrame; }
            catch (ArgumentException) { return false; }   // a Key value this keyboard layout has no control for
        }

        public override void Update()
        {
            if (KeyPressed(Plugin.PanelKey.Value)) Toggle();
            if (!IsOpen) return;
            // Something in the game may re-lock the cursor while we're open (a window closing, a stand unlocking).
            if (savedKitchen && Cursor.lockState != CursorLockMode.None) FreeCursor();
            if (EventSystem.current != null && EventSystem.current.enabled && EventSystem.current != disabledEvents)
            {
                if (disabledEvents != null) disabledEvents.enabled = true;
                disabledEvents = EventSystem.current;
                disabledEvents.enabled = false;
            }
        }

        private static void SetOpen(bool open)
        {
            IsOpen = open;
            var input = Game.KitchenServices?.KitchenInput;
            if (open)
            {
                savedKitchen = Player.Me != null && input != null;
                if (savedKitchen)
                {
                    savedLocked = input.CursorLocked;
                    savedVisible = input.CursorVisible;
                    savedInputLocked = input.IsLocked;
                    input.IsLocked = true;   // stops hover, clicks and the pause menu
                    FreeCursor();
                }
                // Clicks on the IMGUI window must not also press the game's uGUI buttons underneath.
                disabledEvents = EventSystem.current;
                if (disabledEvents != null && disabledEvents.enabled) disabledEvents.enabled = false;
                else disabledEvents = null;
            }
            else
            {
                // The input service outlives the kitchen: undo the lock even if the kitchen is gone.
                if (savedKitchen && input != null)
                {
                    input.IsLocked = savedInputLocked;
                    if (Player.Me != null) input.SetCursor(savedLocked, savedVisible);
                }
                savedKitchen = false;
                if (disabledEvents != null) disabledEvents.enabled = true;
                disabledEvents = null;
            }
        }

        private static void FreeCursor()
        {
            // SetCursor also clears PlayerMovementEnabled, so the player stops walking and looking around.
            Game.KitchenServices?.KitchenInput?.SetCursor(false, true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public override void OnGUI()
        {
            if (!IsOpen) return;
            // IMGUI's default window is see-through; over the busy menu art it was unreadable.
            if (windowStyle == null)
            {
                var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.1f, 0.1f, 0.12f, 0.97f)); bg.Apply();
                windowStyle = new GUIStyle(GUI.skin.window) { fontSize = 15, fontStyle = FontStyle.Bold };
                windowStyle.normal.background = windowStyle.onNormal.background = bg;
                windowStyle.padding = new RectOffset(12, 12, 26, 12);
            }
            rect = GUILayout.Window(0x52434F50, rect, Draw, "Relay Co-op", windowStyle, GUILayout.Width(440));
        }

        private static void Draw(int id)
        {
            GUILayout.Label($"Status: {(string.IsNullOrEmpty(Session.Status) ? "not in a session" : Session.Status)}");
            if (Session.Active)
            {
                GUILayout.Label($"Role: {Session.Role}   Transport: {Session.Transport?.Name ?? "-"}   You are P{Session.LocalSlot + 1}");
                scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(110));
                foreach (var p in Session.Players.Values)
                {
                    string ping = p.IsLocal ? "you" : p.PingMs >= 0 ? $"{p.PingMs} ms" : "...";
                    GUILayout.Label($"P{p.Slot + 1}  {p.Name}   {p.State}   {ping}");
                }
                GUILayout.EndScrollView();
            }

            if (!string.IsNullOrEmpty(Lobby.LastError)) GUILayout.Label($"<color=#ff8080>{Lobby.LastError}</color>");
            if (Session.IsHost && !Session.WorldReady && !string.IsNullOrEmpty(Snapshot.RefuseReason)) GUILayout.Label($"<color=#ffd080>Can't share this kitchen yet: {Snapshot.RefuseReason}</color>");
            bool busy = Lobby.Busy;
            if (busy) GUILayout.Label(Lobby.BusyText);

            GUI.enabled = !busy;
            if (!Session.Active)
            {
                if (GUILayout.Button("Host online (Steam)")) Lobby.HostOnline();
                GUILayout.Label("Friends join from Steam: right-click you in the friend list and pick Join game, or accept your invite.");
            }
            else
            {
                if (Session.IsHost && GUILayout.Button("Invite friends")) Lobby.InviteFriends();
                if (GUILayout.Button("Leave")) Session.Leave("left");
            }

            showDirect = GUILayout.Toggle(showDirect, " Testing: direct connection");
            if (showDirect)
            {
                GUILayout.Label($"Plain TCP on port {Plugin.TcpPort.Value}, for two copies on one PC or a LAN.");
                if (!Session.Active && GUILayout.Button("Host direct")) Lobby.HostDirect();
                GUILayout.BeginHorizontal();
                address = GUILayout.TextField(address, GUILayout.Width(220));
                if (!Session.Active && GUILayout.Button("Join direct")) Lobby.JoinDirect(address.Trim());
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;

            GUILayout.Space(6);
            if (GUILayout.Button($"Close ({Plugin.PanelKey.Value})")) Close();
            GUI.DragWindow();
        }
    }
}
