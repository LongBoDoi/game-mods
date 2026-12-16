using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.0.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.2.0")]

namespace ChefCam
{
    /// <summary>The views in use (<see cref="Plugin.Current"/>): Off for split screen with the Enabled (follow) switch off.</summary>
    internal enum ViewMode { Off, SplitScreen, Monitors }

    /// <summary>The View setting. It used to have Off too; the Enabled switch took its place.</summary>
    internal enum ScreenLayout { SplitScreen, Monitors }

    /// <summary>How closely the cameras follow their chefs (see Views.Steadiness).</summary>
    internal enum FollowStyle { Calm, Normal, Tight }

    /// <summary>
    /// Chef Cam: in a kitchen, every player on this PC gets their own camera that keeps their chef in
    /// the middle of it, so nobody leaves the screen. Players share the window (split screen) or get
    /// a monitor each; the views on one monitor share its HUD, and every view has its own icons (see <see cref="Views"/> and
    /// <see cref="UiMirror"/>). Online, each PC follows only its own chefs; nothing is sent.
    /// </summary>
    [BepInPlugin(Id, "Chef Cam", "1.0.2")]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(MonitorPicker.ModSettingsId, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefcam";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<ScreenLayout> Mode;
        internal static ConfigEntry<string> PlayerMonitors;
        internal static ConfigEntry<bool> EveryChef;
        internal static ConfigEntry<FollowStyle> Follow;
        /// <summary>How far each player's camera is from their chef, by player on this PC (1 = the kitchen camera's distance).</summary>
        internal static readonly ConfigEntry<float>[] Distance = new ConfigEntry<float>[4];
        internal const float MinDistance = 0.5f, MaxDistance = 2f;

        /// <summary>The distance setting of a player on this PC (0-based); 1 for anyone past the fourth.</summary>
        internal static float DistanceOf(int player)
        {
            ConfigEntry<float> entry = player >= 0 && player < Distance.Length ? Distance[player] : null;
            return entry != null ? Mathf.Clamp(entry.Value, MinDistance, MaxDistance) : 1f;
        }

        /// <summary>The view in use. <see cref="Enabled"/> is whether the cameras follow the chefs: off, Monitors still gives
        /// each player their monitor, while split screen (its parts would all show the same picture) is the game's own camera.
        /// LastFrontier reads <see cref="Enabled"/> and <see cref="Mode"/> by name: players split up only with Enabled on.</summary>
        internal static ViewMode Current
        {
            get { return Mode.Value == ScreenLayout.Monitors ? ViewMode.Monitors : Enabled.Value ? ViewMode.SplitScreen : ViewMode.Off; }
        }

        private void Awake()
        {
            Log = Logger;
            string general = Lang.Key("General", "Chung");
            bool wasOff = SavedModeIsOff();
            Enabled = Config.Bind(general, "Enabled", true, new ConfigDescription(
                Lang.T("On: in a kitchen, each player's camera keeps their chef in the middle. Off: the cameras don't follow the chefs; with Monitors each player still gets their monitor, showing the kitchen as the game frames it at the start, and with Split screen it is the game's shared camera, exactly as without the mod.",
                    "Bật: trong bếp, camera của mỗi người luôn giữ đầu bếp của mình ở giữa. Tắt: camera không bám theo đầu bếp; với Nhiều màn hình mỗi người vẫn có màn hình riêng, hiện bếp như khung hình ban đầu của game, còn với Chia màn hình thì dùng camera chung của game, y như khi chưa cài mod."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("Follow chefs", "Bám theo đầu bếp"), Order = 4 }));
            Mode = Config.Bind(general, "Mode", ScreenLayout.SplitScreen, new ConfigDescription(
                Lang.T("Split screen: the window is split, one part per player on this PC. Monitors: each player on this PC gets a monitor of their own (a full-screen window on it); with more players than monitors, the players on one monitor split it (Windows only; elsewhere this is split screen). Either way each camera keeps its chef in the middle, and with one player on this PC (online) the whole screen follows that chef.",
                    "Chia màn hình: chia cửa sổ game ra, mỗi người chơi chung máy một phần. Nhiều màn hình: mỗi người một màn hình riêng (game mở toàn màn hình trên đó); người nhiều hơn màn hình thì ai chung màn hình sẽ chia nhau (chỉ có trên Windows; máy khác thì như Chia màn hình). Kiểu nào thì mỗi camera cũng giữ đầu bếp của mình ở giữa; máy này chỉ có một người (chơi online) thì cả màn hình bám theo đầu bếp đó."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("View", "Góc nhìn"), Order = 3, ObjToStr = EnumLabel }));
            // A saved Mode = Off (from before the switch) reads as SplitScreen now: carry it over to the switch.
            if (wasOff) Enabled.Value = false;
            PlayerMonitors = Config.Bind(general, "PlayerMonitors", "", new ConfigDescription(
                Lang.T("Monitors view: which monitor each player on this PC gets. Drag a player onto a monitor, or press a player to move them to the next one; players sharing a monitor split it. Monitor 1 is the main one. A monitor no player is on shows the desktop again.",
                    "Dùng cho Nhiều màn hình: mỗi người chơi chung máy dùng màn hình nào. Kéo người chơi thả vào một màn hình, hoặc bấm vào người chơi để chuyển sang màn hình tiếp theo; ai chung màn hình thì chia nhau. Màn hình 1 là màn hình chính. Màn hình nào không có ai dùng sẽ hiện lại màn hình desktop."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("Monitor of each player", "Màn hình của từng người"), Order = 2 }));
            EveryChef = Config.Bind(general, "EveryChef", false, new ConfigDescription(
                Lang.T("A view for every chef on this PC instead of every player, so a player alone with two chefs sees both at once.",
                    "Chia góc nhìn theo từng đầu bếp chứ không theo người chơi, để ai chơi một mình với hai đầu bếp vẫn thấy cả hai cùng lúc."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("A view for each chef", "Mỗi đầu bếp một góc nhìn"), Order = 1 }));

            Follow = Config.Bind(general, "Follow", FollowStyle.Calm, new ConfigDescription(
                Lang.T("How closely each camera follows its chef. Calm: the chef can move about a little before the camera moves, and it glides gently back onto them. Normal: less room and a quicker glide. Tight: the camera stays on the chef at every step (the old way).",
                    "Camera bám theo đầu bếp sát đến đâu. Êm: đầu bếp đi lại một chút thì camera vẫn đứng yên, rồi nhẹ nhàng lướt về theo. Vừa: ít khoảng trống hơn, lướt về nhanh hơn. Bám sát: camera dính theo đầu bếp từng bước (kiểu cũ)."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("Camera follow", "Camera bám theo"), Order = 0, ObjToStr = EnumLabel }));

            string[] distanceNames =
            {
                Lang.T("Camera distance: player 1", "Khoảng cách camera: người chơi 1"),
                Lang.T("Camera distance: player 2", "Khoảng cách camera: người chơi 2"),
                Lang.T("Camera distance: player 3", "Khoảng cách camera: người chơi 3"),
                Lang.T("Camera distance: player 4", "Khoảng cách camera: người chơi 4"),
            };
            string distanceText = Lang.T("How far this player's camera is from their chef. 1 = the kitchen's own distance; smaller is closer (0.5 = half as far), bigger is farther (2 = twice as far, more of the kitchen in view). With A view for each chef, both of the player's chefs use it. Changes show straight away.",
                "Camera của người chơi này cách đầu bếp bao xa. 1 = khoảng cách gốc của bếp; nhỏ hơn là gần hơn (0.5 = gần gấp đôi), lớn hơn là xa hơn (2 = xa gấp đôi, thấy được nhiều bếp hơn). Khi bật Mỗi đầu bếp một góc nhìn, cả hai đầu bếp của người đó dùng chung mục này. Đổi là thấy ngay.");
            for (int i = 0; i < Distance.Length; i++)
                Distance[i] = Config.Bind(general, "Player" + (i + 1) + "Distance", 1f, new ConfigDescription(distanceText,
                    new AcceptableValueRange<float>(MinDistance, MaxDistance),
                    new ConfigurationManagerAttributes { DispName = distanceNames[i], Order = -1 - i }));

            SceneManager.activeSceneChanged += (from, to) => Views.SceneChanged();
            Config.SettingChanged += (sender, e) => Views.Poke();   // settings apply on the next frame, in menus too
            Log.LogInfo("Đã tải Chef Cam: mỗi người chơi một máy quay riêng.");
        }

        // After every plugin's Awake, so MOD Settings is up.
        private void Start()
        {
            MonitorPicker.Register(PlayerMonitors, MonitorPicker.Create);
            foreach (ConfigEntry<float> distance in Distance) MonitorPicker.Register(distance, DistanceSlider.Create);
            Patches.HostUtilities();
        }

        /// <summary>The names MOD Settings shows for the View and Camera follow choices, in the language in use
        /// (asked each time the list is drawn). The config file keeps the plain names.</summary>
        internal static string EnumLabel(object value)
        {
            if (value == null) return "";
            switch (value.ToString())
            {
                case "SplitScreen": return Lang.T("Split screen", "Chia màn hình");
                case "Monitors": return Lang.T("Monitors", "Nhiều màn hình");
                case "Calm": return Lang.T("Calm", "Êm");
                case "Normal": return Lang.T("Normal", "Vừa");
                case "Tight": return Lang.T("Tight", "Bám sát");
                default: return value.ToString();
            }
        }

        /// <summary>The config file says Mode = Off (from before the Enabled switch).</summary>
        private bool SavedModeIsOff()
        {
            try
            {
                if (!File.Exists(Config.ConfigFilePath)) return false;
                foreach (string line in File.ReadAllLines(Config.ConfigFilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim() == "Mode") return line.Substring(eq + 1).Trim() == "Off";
                }
            }
            catch (Exception error) { Logger.LogWarning("Không đọc được cấu hình cũ: " + error.Message); }
            return false;
        }

        // After the game's own LateUpdates have moved the chefs, before anything renders.
        private void LateUpdate()
        {
            try { Views.Tick(); }
            catch (Exception error) { Views.Fail(error); }
            try { Displays.Tick(); }
            catch (Exception error)
            {
                if (!displaysFailed) Log.LogError("Chef Cam không quản lý được các màn hình phụ: " + error);
                displaysFailed = true;
            }
        }

        private bool displaysFailed;

        private void OnDestroy()
        {
            MonitorPicker.Unregister();
            Views.Stop();
        }
    }

    /// <summary>Read by name by MOD Settings (OC2ModSettings) and the Configuration Manager.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
        public Func<object, string> ObjToStr;
    }
}
