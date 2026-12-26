using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RelayCoop
{
    // Online co-op for Cooking Simulator over Steam Datagram Relay.
    //
    // The game assumes one player everywhere (Player.Me), so every peer runs its own player and
    // its own interactions locally, and the mod sends the *results*: where each object ends up,
    // switch/door states, cooking stats, orders and money. The host owns the world: it sends a
    // full save to a joining player, runs orders/clock/money, and relays every message between
    // clients (star topology).
    //
    //   Net/Wire.cs          message ids, Writer/Reader
    //   Net/Transport.cs     ITransport: SteamTransport (SteamNetworkingSockets P2P over the relay)
    //                        and TcpTransport (localhost/LAN, for testing two copies on one PC)
    //   Net/Session.cs       host/client roles, handshake, routing, big-message chunking, world epochs
    //   Net/Lobby.cs         Steam lobby, invites, join requests
    //   Sync/*.cs            what gets replicated (ids, snapshot, players, movables, appliances, game flow)
    //   UI/*.cs              co-op menu (from the game's main and pause menu buttons), F9 stats overlay
    //   Local/*.cs           local co-op: a window (a copy of the game) per extra player on this PC, joined over loopback
    [BepInPlugin(Guid, "Relay Co-op", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.manhl.cookingsim.relaycoop";
        public const string Version = "1.4.2";

        internal static Plugin Instance;
        internal static ConfigFile Cfg;
        internal static Harmony Harmony;

        internal static ConfigEntry<int> MaxPlayers;
        internal static ConfigEntry<string> PanelKey;
        internal static ConfigEntry<string> StatsKey;
        internal static ConfigEntry<bool> ShowStats;
        internal static ConfigEntry<int> TcpPort;

        private void Awake()
        {
            Instance = this;
            Cfg = Config;
            Log.Source = Logger;
            LocalCoop.ReadArgs();
            // Every window on this PC reads the same config file; only Player 1's writes it.
            if (LocalCoop.IsGuest) Config.SaveOnConfigSet = false;

            MaxPlayers = Config.Bind("Session", "MaxPlayers", 4,
                new ConfigDescription("Most players in one kitchen, host included.", new AcceptableValueRange<int>(2, 4)));
            PanelKey = Config.Bind("Keys", "CoopPanel", "F8",
                "Opens the co-op menu (host, invite, leave, players on this PC). A key name from Unity's Input System, e.g. F8.");
            StatsKey = Config.Bind("Keys", "Stats", "F9", "Shows or hides the connection overlay.");
            ShowStats = Config.Bind("Display", "ShowStats", true, "Show the connection overlay while in a session.");
            TcpPort = Config.Bind("Testing", "TcpPort", 27641,
                "Port for the direct (TCP) connection used to test two copies of the game on one PC or a LAN. " +
                "Online play goes through Steam and does not use it.");

            LocalCoop.Bind(Config);

            // A host that alt-tabs must keep simulating the kitchen for everybody else.
            Application.runInBackground = true;

            Harmony = new Harmony(Guid);
            // Before the game reads its settings, saves and PlayerPrefs.
            LocalCoop.Install(Harmony);
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { Harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { Log.Error($"Patch {type.Name} failed, that part of co-op is off: {e}"); }
            }

            var go = new GameObject("RelayCoop");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<Runner>();
            Log.Info($"Relay Co-op {Version} loaded.");
        }
    }

    // Drives the session and the modules every frame. Survives scene loads.
    internal class Runner : MonoBehaviour
    {
        private void Start() => Modules.Init();
        private void Update()
        {
            Application.runInBackground = true;
            Guard.Run("Session.Update", Session.Update);
            Modules.Update();
        }
        private void LateUpdate() => Modules.LateUpdate();
        private void OnGUI() => Modules.OnGUI();
        private void OnApplicationQuit()
        {
            Guard.Run("Session.Shutdown", () => Session.Leave("game closed"));
            Guard.Run("Local.Shutdown", Launcher.Shutdown);
            Guard.Run("Local.Flush", GuestIsolation.Flush);
        }
    }

    internal static class Log
    {
        internal static ManualLogSource Source;
        public static void Info(string s) => Source?.LogInfo(s);
        public static void Warn(string s) => Source?.LogWarning(s);
        public static void Error(string s) => Source?.LogError(s);
        public static void Debug(string s) => Source?.LogDebug(s);
    }

    internal static class Guard
    {
        // Runs mod code that must never break the game: an exception is logged (once per place
        // per second at most) and swallowed.
        private static readonly System.Collections.Generic.Dictionary<string, float> lastLog = new();
        public static void Run(string where, Action a)
        {
            try { a(); }
            catch (Exception e) { Report(where, e); }
        }
        public static void Report(string where, Exception e)
        {
            float now = Time.realtimeSinceStartup;
            if (lastLog.TryGetValue(where, out var t) && now - t < 1f) return;
            lastLog[where] = now;
            Log.Error($"{where}: {e}");
        }
    }
}
