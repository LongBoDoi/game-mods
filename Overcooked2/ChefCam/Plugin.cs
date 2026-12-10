using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace ChefCam
{
    internal enum ViewMode { Off, SplitScreen, Monitors }

    /// <summary>
    /// Chef Cam: in a kitchen, every player on this PC gets their own camera that keeps their chef in
    /// the middle of it, so nobody leaves the screen. Players share the window (split screen) or get
    /// a monitor each; the views on one monitor share its HUD, and every view has its own icons (see <see cref="Views"/> and
    /// <see cref="UiMirror"/>). Online, each PC follows only its own chefs; nothing is sent.
    /// </summary>
    [BepInPlugin(Id, "Chef Cam", "1.0.0")]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.chefcam";

        internal static ManualLogSource Log;
        internal static ConfigEntry<ViewMode> Mode;
        internal static ConfigEntry<string> PlayerMonitors;
        internal static ConfigEntry<bool> EveryChef;

        private void Awake()
        {
            Log = Logger;
            string general = Lang.Key("General", "Chung");
            Mode = Config.Bind(general, "Mode", ViewMode.SplitScreen, new ConfigDescription(
                Lang.T("Off: the game's shared camera. SplitScreen: the window is split, one part per player on this PC. Monitors: each player on this PC gets a monitor of their own (a full-screen window on it); with more players than monitors, the players on one monitor split it (Windows only; elsewhere this is SplitScreen). Either way each camera keeps its chef in the middle, and with one player on this PC (online) the whole screen follows that chef.",
                    "Tắt: máy quay chung của game. SplitScreen: chia cửa sổ, mỗi người chơi trên máy này một phần. Monitors: mỗi người chơi trên máy này một màn hình riêng (một cửa sổ toàn màn hình trên đó); nhiều người hơn số màn hình thì những người cùng một màn hình chia nó ra (chỉ trên Windows; nơi khác thì như SplitScreen). Cách nào thì mỗi máy quay cũng giữ đầu bếp của mình ở giữa, và khi máy này chỉ có một người chơi (chơi online) thì cả màn hình đi theo đầu bếp đó."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("View", "Góc nhìn"), Order = 3 }));
            PlayerMonitors = Config.Bind(general, "PlayerMonitors", "", new ConfigDescription(
                Lang.T("Monitors mode: the monitor of player 1, 2, 3 and 4 on this PC, e.g. 2,1 (monitor 1 is the main one; the others follow the order Windows gives them). Empty: player 1 on monitor 1, player 2 on monitor 2 and so on, starting again from monitor 1 when there are more players than monitors. A monitor that has been opened stays black until the game closes.",
                    "Chế độ Monitors: màn hình của người chơi 1, 2, 3 và 4 trên máy này, ví dụ 2,1 (màn hình 1 là màn hình chính; các màn khác theo thứ tự Windows đặt). Để trống: người 1 ở màn hình 1, người 2 ở màn hình 2, v.v., quay lại màn hình 1 khi nhiều người hơn số màn hình. Màn hình đã mở sẽ đen cho đến khi tắt game."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("Monitor of each player", "Màn hình của từng người"), Order = 2 }));
            EveryChef = Config.Bind(general, "EveryChef", false, new ConfigDescription(
                Lang.T("A view for every chef on this PC instead of every player, so a player alone with two chefs sees both at once.",
                    "Mỗi đầu bếp trên máy này một góc nhìn thay vì mỗi người chơi, để người chơi một mình với hai đầu bếp thấy cả hai cùng lúc."),
                null, new ConfigurationManagerAttributes { DispName = Lang.T("A view for each chef", "Mỗi đầu bếp một góc nhìn"), Order = 1 }));

            SceneManager.activeSceneChanged += (from, to) => Views.SceneChanged();
            Log.LogInfo("Đã tải Chef Cam: mỗi người chơi một máy quay riêng.");
        }

        // After the game's own LateUpdates have moved the chefs, before anything renders.
        private void LateUpdate()
        {
            try { Views.Tick(); }
            catch (Exception error) { Views.Fail(error); }
        }

        private void OnDestroy()
        {
            Views.Stop();
        }
    }

    /// <summary>Read by name by MOD Settings (OC2ModSettings) and the Configuration Manager.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
    }
}
