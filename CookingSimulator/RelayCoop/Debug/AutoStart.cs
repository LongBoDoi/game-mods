using System;
using CS.GUI;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Command-line automation for testing two copies on one PC:
    //   -relaycoop-host direct|steam        host as soon as the main menu is up
    //   -relaycoop-panel                    open the co-op menu once the main menu is up
    //   -relaycoop-settings                 open Settings > Co-op once the main menu is up
    //   -relaycoop-host steamsocket         host over Steam without a lobby (nobody can join; checks the relay works)
    //   -relaycoop-join direct:<addr>|steam:<lobby id>   join once at the main menu (retries while the host starts)
    //   -relaycoop-sandbox                  (not with -join) then start a Sandbox in BaseKitchen
    //   -relaycoop-load <save name>         (not with -join) then load this save, e.g. quicksave
    //   -relaycoop-tcpport <n>              TCP port for this copy only (not saved to the config)
    //   -relaycoop-windowed [WxH]           keep this copy in a window (default 960x540) so two copies fit on one screen
    public class AutoStart : Module
    {
        private string host, join, load;
        private bool sandbox, hosted, sandboxStarted, welcomed, panel, settings;
        private int winW, winH;
        private int joinTries;
        private float menuSince = -1f, nextTry;

        public override void Init()
        {
            var args = Environment.GetCommandLineArgs();
            host = Arg(args, "-relaycoop-host");
            join = Arg(args, "-relaycoop-join");
            load = join == null ? Arg(args, "-relaycoop-load") : null;
            sandbox = (load != null || Array.IndexOf(args, "-relaycoop-sandbox") >= 0) && join == null;
            var port = Arg(args, "-relaycoop-tcpport");
            if (port != null && int.TryParse(port, out int p) && p > 0 && p < 65536)
            {
                // Both copies share one config file; don't write this copy's port into it.
                Plugin.Cfg.SaveOnConfigSet = false;
                Plugin.TcpPort.Value = p;
                Log.Info($"AutoStart: TCP port {p} for this copy (config saving off for this run)");
            }
            panel = Array.IndexOf(args, "-relaycoop-panel") >= 0;
            settings = Array.IndexOf(args, "-relaycoop-settings") >= 0;
            var win = Arg(args, "-relaycoop-windowed");
            if (win != null)
            {
                var wh = win.Split('x');
                if (wh.Length != 2 || !int.TryParse(wh[0], out winW) || !int.TryParse(wh[1], out winH)) { winW = 960; winH = 540; }
            }
            if (host != null || join != null || sandbox)
                Log.Info($"AutoStart: host={host ?? "-"} join={join ?? "-"} sandbox={sandbox}; waiting for the main menu");
        }

        private static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            if (i < 0) return null;
            return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
        }

        private static System.Collections.IEnumerator LogRelay()
        {
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSecondsRealtime(4f);
                var avail = Steamworks.SteamNetworkingUtils.GetRelayNetworkStatus(out Steamworks.SteamRelayNetworkStatus_t st);
                Log.Info($"AutoStart: Steam relay {avail} ({st.m_debugMsg}); session {Session.Role}, {Session.Status}");
                if (avail == Steamworks.ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_Current) yield break;
            }
        }

        private static System.Collections.IEnumerator ShowSettings()
        {
            GUIMenu.Me.OpenSettings();
            yield return new WaitForSecondsRealtime(1f);
            var tab = Array.Find(UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>(), b => b.name == "Co-op");
            Log.Info("AutoStart: Settings > Co-op tab " + (tab != null ? "found" : "MISSING"));
            tab?.onClick.Invoke();
        }

        internal static bool MenuUp()
        {
            var gm = Singleton<GameManager>.Me;
            var menu = GUIMenu.Me;
            return Initialization.GameInitializer.Initialized && gm != null && gm.IsMenu && !GameManager.DuringGame
                   && menu != null; // the main menu panel can sit hidden under a news popup; the game can still start a mode
        }

        public override void Update()
        {
            // The game applies its own video settings at startup and on scene loads; keep re-applying the test window.
            if (winW > 0 && !WindowLayout.HasTarget && (Screen.fullScreenMode != FullScreenMode.Windowed || Screen.width != winW))
                Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
            if (host == null && join == null && !sandbox && !panel && !settings) return;
            if (Session.IsClient && Session.LocalSlot >= 0) welcomed = true;
            if (!MenuUp()) { menuSince = -1f; return; }
            if (menuSince < 0f) menuSince = Time.unscaledTime;
            if (Time.unscaledTime - menuSince < 1f) return;   // let the menu settle (music, Steam setup, next-frame callbacks)

            if (panel) { panel = false; if (!CoopMenu.IsOpen) CoopMenu.Toggle(); }
            if (settings) { settings = false; Plugin.Instance.StartCoroutine(ShowSettings()); }

            if (host != null && !hosted)
            {
                hosted = true;
                if (host.Equals("steam", StringComparison.OrdinalIgnoreCase)) { Log.Info("AutoStart: hosting online (Steam)"); Lobby.HostOnline(); }
                else if (host.Equals("steamsocket", StringComparison.OrdinalIgnoreCase))
                {
                    Log.Info("AutoStart: hosting over Steam without a lobby");
                    Session.Host(new SteamTransport());
                    Plugin.Instance.StartCoroutine(LogRelay());
                }
                else { Log.Info($"AutoStart: hosting direct on TCP port {Plugin.TcpPort.Value}"); Lobby.HostDirect(); }
                return;
            }

            if (sandbox && !sandboxStarted && (host == null || Session.IsHost))
            {
                sandboxStarted = true;
                if (load != null)
                {
                    Log.Info($"AutoStart: loading the save {load}");
                    Singleton<GameManager>.Me.LoadGame(System.IO.Path.Combine(Game.Saves.SavePath, load), false);
                    return;
                }
                Log.Info("AutoStart: starting Sandbox in BaseKitchen");
                Singleton<GameManager>.Me.StartBaseSandbox("BaseKitchen");
                return;
            }

            if (join != null && !welcomed && !Session.Active && Time.unscaledTime >= nextTry && joinTries < 12)
            {
                joinTries++;
                nextTry = Time.unscaledTime + 5f;
                if (join.StartsWith("steam:", StringComparison.OrdinalIgnoreCase) && ulong.TryParse(join.Substring(6), out ulong lobby))
                {
                    Log.Info($"AutoStart: joining Steam lobby {lobby} (try {joinTries})");
                    Lobby.Join(lobby);
                }
                else
                {
                    string addr = join.StartsWith("direct:", StringComparison.OrdinalIgnoreCase) ? join.Substring(7) : join;
                    if (addr.Length == 0) addr = "127.0.0.1";
                    Log.Info($"AutoStart: joining direct {addr} (try {joinTries})");
                    Lobby.JoinDirect(addr);
                }
            }
        }
    }
}
