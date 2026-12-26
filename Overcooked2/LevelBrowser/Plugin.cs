using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using OC2DIYLevel;
using OC2DIYLevel.Extension;
using LevelEditorStub;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LevelBrowser
{
    // The name MOD Settings and Mod Updater show players, the same in both languages like the
    // other mods' names (it was Vietnamese only).
    [BepInPlugin(Id, "Level Browser", "1.2.8")]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("dev.gua.overcooked.diylevel", "0.10.0")]
    // Loads after the search tool so SearchBar can find its type.
    [BepInDependency("dev.qingyu.overcooked.diylevelsearch", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.levelbrowser";
        internal const string DiyId = "dev.gua.overcooked.diylevel";
        internal static ManualLogSource Log;
        internal static bool Enabled;
        internal static bool SelectingRandom;
        internal static readonly RandomRotation Rotation = new RandomRotation(new System.Random());
        internal static readonly MethodInfo SelectLevel = AccessTools.Method(typeof(DIYLevelEntryUI), "OnLevelSelected", new[] { typeof(string) });
        private Harmony harmony;
        private ConfigEntry<KeyboardShortcut> exitKey;
        private ConfigEntry<KeyboardShortcut> skipKey;
        internal static ConfigEntry<bool> LevelGrid;
        private GameObject resultsHintRoot;
        private Text resultsHint;
        private bool resultsHintFailed;
        internal static StarRatingUIController Results;
        internal static bool ResultsInputReady;

        private void Awake()
        {
            Log = Logger;
            exitKey = Config.Bind(Lang.Key("General", "Chung"), "ExitResultsKey", new KeyboardShortcut(KeyCode.F7),
                new ConfigDescription(Lang.T("Return to the main menu from the results screen during random play.",
                    "Về menu chính từ bảng kết quả khi đang chơi ngẫu nhiên."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("Main menu key (results screen)", "Phím về menu chính (bảng kết quả)"), Order = -1 }));
            skipKey = Config.Bind(Lang.Key("General", "Chung"), "SkipKey", new KeyboardShortcut(KeyCode.F8),
                new ConfigDescription(Lang.T("Skip the current level and load another random one at once. Host only; needs at least 2 valid levels.",
                    "Bỏ màn đang chơi, vào ngay một màn ngẫu nhiên khác. Chỉ chủ phòng dùng được; cần ít nhất 2 màn chơi được."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("Skip level key", "Phím bỏ qua màn"), Order = 0 }));
            LevelGrid = Config.Bind(Lang.Key("General", "Chung"), "LevelGrid", true,
                new ConfigDescription(Lang.T("Show a More Levels set's levels as a grid of pictures. Off: the pack's plain list.",
                    "Hiện các màn trong Thêm màn chơi thành lưới có ảnh. Tắt thì hiện danh sách chữ như bình thường."), null,
                    new ConfigurationManagerAttributes { DispName = Lang.T("Level grid with pictures", "Lưới màn chơi có ảnh"), Order = 1 }));
            Thumbnails.Host = this;
            harmony = new Harmony(Id);
            try
            {
                if (SelectLevel == null) throw new MissingMethodException("DIYLevelEntryUI.OnLevelSelected(string)");
                harmony.PatchAll(typeof(Plugin).Assembly);
                try { SearchBar.Apply(harmony); }
                catch (Exception error) { Log.LogWarning("Không chỉnh được thanh tìm kiếm của OC2DIYLevelSearchTool: " + error.Message); }
                SceneManager.sceneLoaded += SceneLoaded;
                Log.LogInfo("Đã tải Level Browser. More Levels → Chơi ngẫu nhiên — tất cả màn. " + skipKey.Value + " bỏ qua màn; Continue chuyển màn; Restart chơi lại; " + exitKey.Value + " về menu chính ở bảng kết quả.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                Log.LogError("Không thể bật Level Browser: " + error);
            }
        }

        internal static bool IsDiySession()
        {
            var session = GameUtils.GetGameSession();
            return session != null && session.DLC == 15;
        }

        internal static bool CanControl()
        {
            // Custom Arcade has its own matchmaking / rotation; this mod serves More Levels.
            return IsDiySession() && ServerGameSetup.Mode == GameMode.Campaign &&
                !OC2DIYLevel.CustomArcade.SteamLobbyManager.isHosting && AnalyticsPublicizer.IsServer();
        }

        internal static void Reset()
        {
            Enabled = false;
            Results = null;
            ResultsInputReady = false;
            Rotation.ClearPending();
            SkipLevel.Reset();
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            Thumbnails.Abort();
            Buns.Forget();
            Results = null;
            ResultsInputReady = false;
            Rotation.ClearPending();
            if (scene.name == "StartScreen" || scene.name == "Lobbies") Reset();
        }

        /// <summary>Random play over every set, or over <paramref name="only"/> when given.</summary>
        internal static void StartRandom(LevelSetInfoSO only)
        {
            if (!AnalyticsPublicizer.IsServer()) return;
            try
            {
                var scenes = new List<string>();
                if (DIYLevelAssetBundleManager.levelSetInfos == null) return;
                foreach (var set in DIYLevelAssetBundleManager.levelSetInfos)
                {
                    if (set.Value == null || set.Value.levelInfos == null || only != null && set.Value != only) continue;
                    foreach (var level in set.Value.levelInfos)
                    {
                        if (level == null || string.IsNullOrEmpty(level.sceneName)) continue;
                        // The Last Frontier's scenes are a campaign hub and its regions, not kitchens for one round.
                        if (level.sceneName.StartsWith("s_lf_", StringComparison.OrdinalIgnoreCase)) continue;
                        // Match the loader's lower-case asset bundle lookup; omit missing bundles.
                        if (File.Exists(Path.Combine(set.Key, level.sceneName.ToLowerInvariant())))
                            scenes.Add(level.sceneName);
                        else Log.LogWarning("Bỏ qua màn thiếu asset bundle: " + level.sceneName);
                    }
                }
                Rotation.SetLevels(scenes);
                string next = Rotation.Next(new object(), null);
                if (next == null)
                {
                    Log.LogWarning("Không có màn DIY hợp lệ để chọn ngẫu nhiên.");
                    return;
                }
                SelectingRandom = true;
                // Use the pack's own save-slot picker, preserving scores and local/online setup.
                SelectLevel.Invoke(null, new object[] { next });
                Enabled = true;
                Log.LogInfo("Bắt đầu lượt ngẫu nhiên" + (only != null ? " trong bộ " + only.levelSetName : "") + ": " + Rotation.Count + " màn; màn đầu: " + next);
            }
            catch (Exception error)
            {
                Reset();
                Log.LogError("Không bắt đầu được màn ngẫu nhiên: " + error);
            }
            finally { SelectingRandom = false; }
        }

        private static bool ShowResults()
        {
            return Enabled && Results != null && Results.gameObject.activeInHierarchy && CanControl();
        }

        private void Update()
        {
            if (Enabled && CanControl() && skipKey.Value.IsDown()) SkipLevel.TrySkip(Time.realtimeSinceStartup);
            if (ShowResults() && ResultsInputReady && Results.AllowedToSkip() && exitKey.Value.IsDown()) ExitResults();
            ShowResultsHint();
        }

        private static void ExitResults()
        {
            Reset();
            GameUtils.QuitLevel();
        }

        /// <summary>The exit key hint on the results screen. A screen-wide uGUI canvas rather than
        /// OnGUI, so Chef Cam copies it onto every monitor that shows a player.</summary>
        private void ShowResultsHint()
        {
            if (resultsHintFailed) return;
            try
            {
                bool show = ShowResults();
                if (resultsHint == null)
                {
                    if (!show) return;
                    resultsHint = MakeResultsHint();
                }
                if (resultsHintRoot.activeSelf != show) resultsHintRoot.SetActive(show);
                if (!show) return;
                string words = Lang.F("{0} — Main menu", "{0} — Về menu chính", exitKey.Value);
                if (resultsHint.text != words) resultsHint.text = words;
                Color color = ResultsInputReady ? Color.white : Color.gray;
                if (resultsHint.color != color) resultsHint.color = color;
            }
            catch (Exception error)
            {
                resultsHintFailed = true;
                Log.LogError("Không hiện được gợi ý phím ở bảng kết quả: " + error);
            }
        }

        /// <summary>Top right of a 1920x1080 layout, where the OnGUI hint used to be.</summary>
        private Text MakeResultsHint()
        {
            resultsHintRoot = new GameObject("LevelBrowser results hint");
            DontDestroyOnLoad(resultsHintRoot);
            Canvas canvas = resultsHintRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.targetDisplay = 0;
            canvas.sortingOrder = 30000;   // above the results panel, as OnGUI was
            CanvasScaler scaler = resultsHintRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var label = new GameObject("Hint", typeof(RectTransform));
            label.transform.SetParent(resultsHintRoot.transform, false);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-20f, -18f);
            rect.sizeDelta = new Vector2(550f, 36f);
            Text text = label.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 22;
            text.alignment = TextAnchor.MiddleRight;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (harmony != null) harmony.UnpatchSelf();
            if (resultsHintRoot != null) Destroy(resultsHintRoot);
            Thumbnails.Abort();
            Reset();
        }
    }

    /// <summary>Read by name by MOD Settings and the Configuration Manager: the name a setting is
    /// shown by (TiengViet rewords it after a language switch), and its place in the list.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public int? Order;
    }
}
