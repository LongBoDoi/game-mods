using System;
using System.Globalization;
using UnityEngine;

namespace RelayCoop
{
    // Joins the windows on this PC into one co-op session.
    //
    // Player 1: while other windows are open, Player 1's host session also listens on a loopback-only TCP
    // port (added next to Steam/LAN by MultiTransport) and publishes it in host.txt. Not in a session yet?
    // Player 1 hosts one for them (Local.AutoHost), unless Player 1 left it on purpose from the panel.
    // Guests: join whatever port host.txt names, and again whenever that session ends.
    internal static class LocalLink
    {
        public enum GuestState { WaitingForHost, Joining, WaitingForKitchen, Playing }

        public static GuestState State { get; private set; }

        private static TcpTransport loopback;
        private static string published;
        private static float nextHost, nextJoin;
        private static bool userLeft, warnedClient;
        private static string joinedPort;
        private static int failures;
        private static float readySince = -1f;

        /// <summary>Player 1 left the session from the co-op menu: don't host again until another window opens.</summary>
        public static void UserLeft() { if (Launcher.HasGuests) userLeft = true; }
        public static bool HostingSuppressed => userLeft;
        public static void HostForGuests() { userLeft = false; if (!Session.Active) HostLocal(); }

        private static ITransport autoSession;   // the session we hosted for the windows (not one Player 1 started)

        private static void HostLocal()
        {
            Log.Info("Local co-op: hosting for the other windows on this PC");
            var local = new TcpTransport(loopbackOnly: true);
            if (Session.Host(local)) { loopback = local; autoSession = Session.Transport; }
        }

        public static void GuestAdded() { userLeft = false; warnedClient = false; }

        public static void Update()
        {
            if (LocalCoop.IsGuest) GuestUpdate();
            else HostUpdate();
        }

        // ------------------------------------------------------------------ Player 1

        private static void HostUpdate()
        {
            if (!Launcher.HasGuests)
            {
                Publish("");
                // Playing alone again: end the session only we started (a co-op session keeps the clock running in menus).
                if (autoSession != null && Session.IsHost && Session.Transport == autoSession) Session.Leave("the other windows closed");
                autoSession = null;
                return;
            }

            if (Session.IsHost && Session.Transport is MultiTransport multi)
            {
                if (loopback == null || !multi.Has(loopback))
                {
                    loopback = null;
                    var t = new TcpTransport(loopbackOnly: true);
                    if (multi.AddHost(t, out string err)) loopback = t;
                    else if (Time.realtimeSinceStartup >= nextHost)
                    {
                        nextHost = Time.realtimeSinceStartup + 10f;
                        Log.Warn($"Local co-op: could not listen for the other windows: {err}");
                    }
                }
                Publish(loopback != null ? loopback.Port.ToString(CultureInfo.InvariantCulture) : "");
                return;
            }

            Publish("");
            if (Session.IsClient)
            {
                if (!warnedClient) { warnedClient = true; Overlay.Toast("The other windows can't join a friend's session: host instead to play with them."); }
                return;
            }
            warnedClient = false;
            if (Session.Active || userLeft || !LocalCoop.AutoHost.Value || Lobby.BusyText.Length > 0) return;
            if (Time.realtimeSinceStartup < nextHost) return;
            nextHost = Time.realtimeSinceStartup + 5f;
            HostLocal();
        }

        private static void Publish(string port)
        {
            if (port == published) return;
            published = port;
            LocalCoop.Write("host.txt", port);
            if (port.Length > 0) Log.Info($"Local co-op: the other windows join on 127.0.0.1:{port}");
        }

        // ------------------------------------------------------------------ guests

        private static void GuestUpdate()
        {
            if (Session.IsClient && Session.LocalSlot >= 0)
            {
                failures = 0;
                State = Snapshot.InCoopWorld && GameManager.DuringGame ? GuestState.Playing : GuestState.WaitingForKitchen;
            }
            if (Time.realtimeSinceStartup < nextJoin) return;
            nextJoin = Time.realtimeSinceStartup + 1f;

            string port = (LocalCoop.Read("host.txt") ?? "").Trim();
            if (Session.Active)
            {
                // Player 1 started a new session (on a new port) without the old one telling us.
                if (Session.IsClient && joinedPort != null && port != joinedPort && port.Length > 0) Session.Leave("Player 1 is hosting again");
                return;
            }
            if (port.Length == 0 || !int.TryParse(port, out _)) { State = GuestState.WaitingForHost; return; }
            // The host's kitchen arrives right after joining, and loading it needs a fully started game.
            if (AutoStart.MenuUp() || GameManager.DuringGame) { if (readySince < 0f) readySince = Time.realtimeSinceStartup; }
            else readySince = -1f;
            if (readySince < 0f || Time.realtimeSinceStartup - readySince < 1f) { State = GuestState.Joining; return; }

            State = GuestState.Joining;
            joinedPort = port;
            failures++;
            // A refused join (a full kitchen) must not retry every second forever.
            nextJoin = Time.realtimeSinceStartup + Mathf.Min(30f, 2f * failures);
            Log.Info($"Local co-op: joining Player 1 on 127.0.0.1:{port}");
            Session.Join(new TcpTransport(), "127.0.0.1:" + port);
        }
    }
}
