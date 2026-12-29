using System;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using Team17.Online;
using Team17.Online.Multiplayer.Connection;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.2.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.4.0")]

namespace RelayNet
{
    /// <summary>
    /// RelayNet: sends Overcooked! 2's online traffic over Steam Datagram Relay, Valve's modern
    /// relay network, instead of the legacy Steam P2P API the game was built on. That legacy API
    /// connects players directly when it can, and when it can't (common between countries and
    /// behind home routers) it falls back to Valve's old relay servers, which often take a long
    /// way round. Steam Datagram Relay routes over Valve's own backbone, picked by measured ping.
    ///
    /// Only players who both run RelayNet switch, each pair on its own; with anyone else the game
    /// keeps its old path, so mixed lobbies still work. See Relay for how the switch keeps the
    /// game's messages in order, and SteamMessages for how the interface is reached.
    ///
    /// An overlay (F9) shows each connection: which path it is on, the relay's ping and data
    /// centre, and the round trip the game itself measures, which is what you feel in play.
    ///
    /// Two opt-in settings go further (docs/LATENCY_PROPOSAL.md): DirectConnection lets Steam try a
    /// direct path beside the relay (see DirectConnection), and PredictActions shows a client's
    /// own pick-ups and put-downs before the host answers (see Prediction).
    /// </summary>
    [BepInPlugin(Id, "Relay Net", Version)]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.relaynet";
        public const string Version = "1.2.4";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> ShowStats;
        internal static ConfigEntry<KeyboardShortcut> StatsKey;
        internal static ConfigEntry<bool> Direct;
        internal static ConfigEntry<bool> PredictActions;
        internal static ConfigEntry<bool> SmoothStops;

        private static readonly FieldInfo RemoteUserField = AccessTools.Field(typeof(LatencyMeasure), "m_RemoteUserId");
        private static readonly FieldInfo ReliableField = AccessTools.Field(typeof(LatencyMeasure), "m_bReliable");
        private static readonly FieldInfo AverageField = AccessTools.Field(typeof(LatencyMeasure), "m_fAverageOneWayLatency");

        // Game RTT this much above the relay ping is time spent waiting for frames, not network.
        // Two PCs at 60 fps with V-Sync off already show about 17-20 ms, so the hint starts above that.
        private const float FrameGapHint = 30f;

        private Harmony _harmony;
        private GUIStyle _style;
        private readonly StringBuilder _text = new StringBuilder();
        private int _frames, _fps;
        private float _fpsSince;

        private void Awake()
        {
            Log = Logger;
            // MOD Settings shows each setting by its DispName, and TiengViet asks Lang.Reword for
            // it after a language switch; without one it would show the raw key (DirectConnection).
            string general = Lang.Key("General", "Chung");
            Enabled = Config.Bind(general, "Enabled", true, Describe(
                Lang.T("RelayNet on", "Bật RelayNet"),
                Lang.T("Send online traffic over Steam's relay network (Steam Datagram Relay) to players who also run RelayNet. Takes effect from the next online session.",
                    "Chơi online qua máy chủ relay của Steam (Steam Datagram Relay) với những ai cũng cài RelayNet. Có tác dụng từ lần chơi online sau."), 0));
            ShowStats = Config.Bind(general, "ShowStats", true, Describe(
                Lang.T("Show connection overlay", "Hiện bảng kết nối"),
                Lang.T("Show the connection overlay (path, relay ping, the game's measured round trip) during online play.",
                    "Khi chơi online, hiện bảng kết nối: đang đi đường nào, ping relay và độ trễ game đo được."), -3));
            StatsKey = Config.Bind(general, "StatsKey", new KeyboardShortcut(KeyCode.F9), Describe(
                Lang.T("Connection overlay key", "Phím hiện bảng kết nối"),
                Lang.T("Shows or hides the connection overlay.", "Hiện/ẩn bảng kết nối."), -4));
            Direct = Config.Bind(general, "DirectConnection", false, Describe(
                Lang.T("Direct connection", "Kết nối trực tiếp"),
                Lang.T("Let Steam try a direct connection to the other player beside the relay, and use it when it is faster (can save 5-20 ms with nearby countries). Shows each player's IP address to the other, so it is off by default. Both players should turn it on. Takes effect from the next online session.",
                    "Cho Steam thử nối thẳng tới người chơi kia ngoài đường relay, nhanh hơn thì dùng (có thể bớt 5-20 ms khi chơi với nước gần). Hai bên sẽ thấy địa chỉ IP của nhau nên mặc định tắt. Cả hai người nên cùng bật. Có tác dụng từ lần chơi online sau."), -1));
            PredictActions = Config.Bind(general, "PredictActions", false, Describe(
                Lang.T("Predict my actions", "Đoán trước thao tác"),
                Lang.T("When you are not the host, show your own pick-ups and put-downs at once instead of after the round trip to the host. Only the picture changes: the host still decides, and an action it refuses snaps back. Only you need it.",
                    "Khi bạn là khách, nhặt và đặt đồ hiện ra ngay chứ không phải chờ chủ phòng phản hồi. Chỉ là hình ảnh: chủ phòng vẫn quyết định, thao tác bị từ chối sẽ bật về như cũ. Chỉ mình bạn cần bật."), -2));
            SmoothStops = Config.Bind(general, "SmoothStops", true, Describe(
                Lang.T("Smooth stops", "Dừng mượt"),
                Lang.T("When you are not the host, your chef stays where you stop it instead of jumping back to where the host had it a moment earlier (the game's own correction), so the next button press uses the station in front of you. Only you need it.",
                    "Khi bạn là khách, đầu bếp đứng đúng chỗ bạn dừng chứ không bị giật lùi về chỗ chủ phòng thấy lúc trước (game gốc tự kéo về như vậy), nên lần bấm nút sau dùng đúng chỗ ngay trước mặt. Chỉ mình bạn cần bật."), -2));

            _harmony = new Harmony(Id);
            try
            {
                Type t = typeof(SteamOnlineMultiplayerSessionTransportCoordinator);
                _harmony.Patch(AccessTools.Method(t, "Open"), postfix: new HarmonyMethod(typeof(Plugin), "AfterOpen"));
                _harmony.Patch(AccessTools.Method(t, "Close"), prefix: new HarmonyMethod(typeof(Plugin), "BeforeClose"));
                _harmony.Patch(AccessTools.Method(t, "CloseConnection"), prefix: new HarmonyMethod(typeof(Plugin), "BeforeCloseConnection"));
                _harmony.Patch(AccessTools.Method(t, "SendData"), prefix: new HarmonyMethod(typeof(Plugin), "BeforeSendData"));
                _harmony.Patch(AccessTools.Method(t, "SendVoipData"), prefix: new HarmonyMethod(typeof(Plugin), "BeforeSendVoipData"));
                _harmony.Patch(AccessTools.Method(t, "Update"), postfix: new HarmonyMethod(typeof(Plugin), "AfterUpdate"));
                _harmony.Patch(AccessTools.Method(t, "OnDataEvent"), prefix: new HarmonyMethod(typeof(Plugin), "BeforeOnDataEvent"));
                _harmony.Patch(AccessTools.Method(typeof(LatencyMeasure), "OnLatencyReceived"), postfix: new HarmonyMethod(typeof(Plugin), "AfterLatencyReceived"));
                try { Prediction.Patch(_harmony); }
                catch (Exception error) { Log.LogWarning("PredictActions không dùng được với bản game này: " + error.Message); }
                try { RelayNet.SmoothStops.Patch(_harmony); }
                catch (Exception error) { Log.LogWarning("SmoothStops không dùng được với bản game này: " + error.Message); }
                try { PatchLateReceive(_harmony); }
                catch (Exception error) { Log.LogWarning("Không đọc relay lần hai mỗi khung hình được với bản game này: " + error.Message); }
                try { HostTweaks.Patch(_harmony); }
                catch (Exception error) { Log.LogWarning("HostTweaks không dùng được với bản game này: " + error.Message); }
                Log.LogInfo("Đã tải RelayNet " + Version + ": chơi online qua mạng relay của Steam.");
            }
            catch (Exception error)
            {
                _harmony.UnpatchSelf();
                _harmony = null;
                Log.LogError("Không thể bật RelayNet: " + error);
            }
        }

        /// <summary>
        /// The game handles received messages as they are read and sends every reply in
        /// MultiplayerController.LateUpdate. The relay is read in the transport's Update, so a
        /// message that lands while the rest of Update runs would wait a whole frame. Reading the
        /// relay again just before LateUpdate sends gets it answered in the same frame.
        /// </summary>
        private static void PatchLateReceive(Harmony harmony)
        {
            MethodInfo late = AccessTools.Method(typeof(MultiplayerController), "LateUpdate");
            if (late == null) throw new MissingMethodException("MultiplayerController.LateUpdate");
            harmony.Patch(late, prefix: new HarmonyMethod(typeof(Plugin), "BeforeLateUpdate"));
        }

        private static ConfigDescription Describe(string name, string description, int order)
        {
            return new ConfigDescription(description, null, new ConfigurationManagerAttributes { DispName = name, Order = order });
        }

        private void Update()
        {
            if (_harmony == null) return;
            try
            {
                SelfTest.Tick();
                Prediction.Tick();
                CountFrames();
                if (StatsKey.Value.IsDown()) ShowStats.Value = !ShowStats.Value;
            }
            catch (Exception error)
            {
                Log.LogError("RelayNet: " + error);
            }
        }

        /// <summary>This PC's frame rate for the overlay, over half-second windows. Each side reads
        /// the network once a frame, so a low or V-Sync-capped frame rate adds to every round trip.</summary>
        private void CountFrames()
        {
            _frames++;
            float now = Time.realtimeSinceStartup, elapsed = now - _fpsSince;
            if (elapsed < 0.5f) return;
            _fps = Mathf.RoundToInt(_frames / elapsed);
            _frames = 0;
            _fpsSince = now;
        }

        private void OnDestroy()
        {
            try { Relay.End(); } catch (Exception) { }
            try { Prediction.Clear(); } catch (Exception) { }
            if (_harmony != null) _harmony.UnpatchSelf();
        }

        // ---- overlay -----------------------------------------------------------------------------

        private void OnGUI()
        {
            if (_harmony == null || !ShowStats.Value || !Relay.SessionOpen) return;
            _text.Length = 0;
            if (Relay.RelayOn) _text.Append(Lang.T("RelayNet", "RelayNet"));
            else _text.Append(Enabled.Value ? Lang.T("RelayNet — relay unavailable", "RelayNet — không dùng được relay")
                : Lang.T("RelayNet — off", "RelayNet — đang tắt"));
            if (_fps > 0) _text.Append(" · ").Append(Lang.F("this PC {0} fps", "máy này {0} fps", _fps));
            if (Relay.RelayOn && Direct.Value)
                _text.Append('\n').Append(DirectConnection.On ? Lang.T("Direct connection: on here", "Kết nối trực tiếp: đã bật ở máy này")
                    : DirectConnection.Failed ? Lang.T("Direct connection: could not turn on (see the log)", "Kết nối trực tiếp: không bật được (xem log)")
                    : Lang.T("Direct connection: from the next online session", "Kết nối trực tiếp: bật từ lần online sau"));
            int rows = 0;
            bool frameGap = false;
            foreach (Peer p in Relay.Peers)
            {
                if (!p.GameTalks && !p.HeardFrom) continue;
                _text.Append('\n').Append(Relay.Name(p.Id)).Append(": ").Append(Relay.Describe(p, true));
                rows++;
                // The game's round trip includes each side's wait for its next frame; Steam's ping doesn't.
                // Unreliable first: a resent reliable Pong would count packet loss as frame time.
                float rtt = p.GameRttUnreliable >= 0f ? p.GameRttUnreliable : p.GameRttReliable;
                if (p.Upgraded && p.RelayPing >= 0 && rtt >= 0f && rtt - p.RelayPing > FrameGapHint) frameGap = true;
            }
            if (rows == 0) _text.Append('\n').Append(Lang.T("waiting for players…", "đang chờ người chơi…"));
            if (frameGap)
                _text.Append('\n').Append(Lang.T("Game RTT well above relay ping is frame timing: turn V-Sync off if it is on, or raise the fps (both players).",
                    "Game đo cao hơn hẳn ping relay là do khung hình: tắt V-Sync nếu đang bật, hoặc tăng fps (cả hai người)."));
            if (PredictActions.Value && Prediction.Predicted > 0)
                _text.Append('\n').Append(Lang.F("predicted: {0} confirmed, {1} undone", "đoán trước: {0} đúng, {1} bị trả lại",
                    Prediction.Confirmed, Prediction.Undone));

            float scale = Mathf.Max(1f, Screen.height / 1080f);
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box);
                _style.alignment = TextAnchor.UpperLeft;
                _style.wordWrap = false;
                _style.normal.textColor = Color.white;
            }
            _style.fontSize = Mathf.RoundToInt(14 * scale);
            _style.padding = new RectOffset(Mathf.RoundToInt(8 * scale), Mathf.RoundToInt(8 * scale), Mathf.RoundToInt(6 * scale), Mathf.RoundToInt(6 * scale));
            GUIContent content = new GUIContent(_text.ToString());
            Vector2 size = _style.CalcSize(content);
            Rect rect = new Rect(Screen.width - size.x - 10 * scale, 10 * scale, size.x, size.y);
            GUI.Box(rect, content, _style);
        }

        // ---- patches -----------------------------------------------------------------------------

        private static void AfterOpen(SteamOnlineMultiplayerSessionTransportCoordinator __instance, bool __result)
        {
            if (!__result) return;
            try { Relay.Begin(__instance); }
            catch (Exception error) { Log.LogError("RelayNet (Open): " + error); }
        }

        private static void BeforeClose()
        {
            try { Relay.End(); }
            catch (Exception error) { Log.LogError("RelayNet (Close): " + error); }
        }

        private static void BeforeCloseConnection(CSteamID steamId)
        {
            try { Relay.Drop(steamId.m_SteamID); }
            catch (Exception error) { Log.LogError("RelayNet (CloseConnection): " + error); }
        }

        private static bool BeforeSendData(CSteamID toSteamId, byte[] data, int dataSize, bool sendReliably, ref bool __result)
        {
            try
            {
                bool result;
                if (!toSteamId.IsValid() || toSteamId.IsLobby() || data == null) return true;
                if (!Relay.TrySend(toSteamId, data, dataSize, sendReliably, false, out result)) return true;
                __result = result;
                return false;
            }
            catch (Exception error)
            {
                Log.LogError("RelayNet (SendData): " + error);
                return true;
            }
        }

        private static bool BeforeSendVoipData(CSteamID toSteamId, byte[] data, int dataSize, ref bool __result)
        {
            try
            {
                bool result;
                if (!toSteamId.IsValid() || toSteamId.IsLobby() || data == null) return true;
                if (!Relay.TrySend(toSteamId, data, dataSize, false, true, out result)) return true;
                __result = result;
                return false;
            }
            catch (Exception error)
            {
                Log.LogError("RelayNet (SendVoipData): " + error);
                return true;
            }
        }

        private static void AfterUpdate(SteamOnlineMultiplayerSessionTransportCoordinator __instance, byte[] receiveBuffer)
        {
            try { Relay.Pump(__instance, receiveBuffer); }
            catch (Exception error) { Log.LogError("RelayNet (Update): " + error); }
        }

        private static void BeforeLateUpdate()
        {
            try { Relay.ReceiveNow(); }
            catch (Exception error) { Log.LogError("RelayNet (LateUpdate): " + error); }
        }

        private static bool BeforeOnDataEvent(CSteamID fromSteamId, byte[] data, int dataSizeInBytes)
        {
            try { return !Relay.TakeMarker(fromSteamId, data, dataSizeInBytes); }
            catch (Exception) { return true; }
        }

        private static void AfterLatencyReceived(LatencyMeasure __instance)
        {
            try
            {
                SteamOnlineMultiplayerSessionUserId user = RemoteUserField.GetValue(__instance) as SteamOnlineMultiplayerSessionUserId;
                if (user == null) return;
                Relay.NoteLatency(user.m_steamId.m_SteamID, (bool)ReliableField.GetValue(__instance), (float)AverageField.GetValue(__instance));
            }
            catch (Exception) { }
        }
    }

    /// <summary>Read by name by MOD Settings and the Configuration Manager: the name a setting is
    /// shown by, and its place in the list.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
    }
}
