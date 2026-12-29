using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.0.11.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.11.0")]

namespace GraphicsPlus
{
    /// <summary>
    /// Graphics Plus: better image quality for Overcooked! 2, from what the game's engine (Unity
    /// 2017.4, built-in forward renderer) and the game's own files already have.
    ///
    /// - Supersampling and MSAA/TAA/FXAA for the 3D scene (<see cref="CameraFx"/>).
    /// - Ambient occlusion, bloom, colour adjustments and the vignette, through the post-processing
    ///   profiles every kitchen camera already carries (<see cref="ProfileFx"/>).
    /// - Shadows, texture filtering, detail distance and per-pixel lights (<see cref="QualityFx"/>).
    ///
    /// Purely local: nothing is sent online, and other players don't need it. Every setting is in
    /// the game's own menus: Settings → Game Settings (<see cref="SettingsScreen"/>) and a Graphics
    /// screen in the pause menu inside a level (<see cref="PauseScreen"/>), and in MOD Settings.
    /// Changes apply at once. Switched off, every value goes back to the game's.
    /// </summary>
    [BepInPlugin(Id, "Graphics Plus", Version)]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.manhl.overcooked2.chefskills", BepInDependency.DependencyFlags.SoftDependency)]   // the benchmark skips its skill screen
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.graphicsplus";
        public const string Version = "1.0.11";

        internal static ManualLogSource Log;
        internal static bool Running;

        private Harmony harmony;
        private float nextCameraScan;
        /// <summary>The cameras before the last frame was drawn, and a buffer for this frame's.</summary>
        private static Camera[] seen = new Camera[0], now = new Camera[0];

        private void Awake()
        {
            Log = Logger;
            Settings.Bind(Config);
            harmony = new Harmony(Id);
            try
            {
                harmony.Patch(AccessTools.Method(typeof(T17ScrollView), "SingleTimeInitialize"),
                    prefix: new HarmonyMethod(typeof(SettingsScreen), "Prefix"));
                foreach (string method in new[] { "LoadLevel", "LoadLevelAsync" })
                    harmony.Patch(AccessTools.Method(typeof(AssetBundles.AssetBundleManager), method),
                        prefix: new HarmonyMethod(typeof(Plugin), "BeforeLoadLevel"));
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus can't add its rows to the game's Settings: " + error);
            }
            try
            {
                ShaderPack.Load();
                ShaderPack.Patch(harmony);
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus can't load its shaders: " + error);
            }
            try
            {
                Presets.Init(Config);
                Presets.Patch(harmony);
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus can't follow the game's Quality option: " + error);
            }
            try
            {
                BenchmarkRun.RecoverIfNeeded(Config);
                BenchmarkRun.Patch(harmony);
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus benchmark: " + error);
            }
            SceneManager.sceneLoaded += SceneLoaded;
            Canvas.willRenderCanvases += BeforeRender;
            Running = true;
            Log.LogInfo("Đã tải Graphics Plus " + Version + ": "
                + (Settings.Active ? "đang bật" : "đang tắt") + " (Cài đặt → Game Settings → Đồ họa nâng cao, và nút Đồ họa trong menu tạm dừng).");
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextCameraScan = 0f;
            QualityFx.ForceLightScan();
            KitchenLights.ForceScan();
            Kitchen.ForceScan();
            RichMaterials.ForceScan();
            LiveLamps.ForceScan();
            LightShafts.ForceSearch();
            try
            {
                MenuRows.EnsurePausePool();
                if (scene.name == "InGameMenu") PauseScreen.Setup();
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus (menus): " + error);
            }
        }

        private void Update()
        {
            try
            {
                if (Settings.Rename())
                {
                    RefreshModSettings();
                    MenuRows.SyncAll();
                }
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus: " + error);
            }
        }

        private void LateUpdate()
        {
            try
            {
                QualityFx.Tick(Settings.Active);
                LightShafts.Tick(Settings.Active);
                bool lights = Settings.Active && Settings.KitchenLights.Value;
                bool haze = Settings.Active && Settings.HeatHaze.Value && ShaderPack.HeatHaze != null;
                KitchenLights.Tick(lights || haze, lights);
                RichMaterials.Tick(Settings.Active && Settings.RichMaterials.Value);
                LiveLamps.Tick(Settings.Active && Settings.LiveLamps.Value);
                if (Time.unscaledTime >= nextCameraScan)
                {
                    nextCameraScan = Time.unscaledTime + 0.5f;
                    ScanCameras();
                }
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus: " + error);
            }
        }

        private static void ScanCameras()
        {
            foreach (Camera camera in Camera.allCameras)
                if (CameraFx.Wants(camera)) camera.gameObject.AddComponent<CameraFx>();
        }

        /// <summary>Runs after every LateUpdate and before any camera renders. When the cameras
        /// changed (some levels and mods make cameras in a LateUpdate, sometimes as many as were just
        /// destroyed), they get their effects before their first frame instead of up to half a
        /// second later.</summary>
        private static void BeforeRender()
        {
            try
            {
                int count = Camera.allCamerasCount;
                if (now.Length != count) now = new Camera[count];
                Camera.GetAllCameras(now);
                // Compared by who they are, not how many: the same number can be new cameras.
                bool changed = now.Length != seen.Length;
                for (int i = 0; i < now.Length && !changed; i++) changed = !ReferenceEquals(now[i], seen[i]);
                Camera[] last = seen;
                seen = now;
                now = last;
                if (changed) ScanCameras();
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus: " + error);
            }
        }

        /// <summary>Every scene change goes through here. A level replacing the current scenes
        /// would destroy the pause menu's rows with them, so they are taken back out first.</summary>
        private static void BeforeLoadLevel(bool isAdditive)
        {
            if (isAdditive) return;
            try { MenuRows.Rescue(); }
            catch (Exception error) { Log.LogError("Graphics Plus (level change): " + error); }
        }

        /// <summary>MOD Settings (OC2ModSettings) copies the names when it builds its list; after a
        /// language change, ask it to build the list again. Reached by name, so it is optional.</summary>
        private static void RefreshModSettings()
        {
            try
            {
                PluginInfo info;
                if (!Chainloader.PluginInfos.TryGetValue("com.ch3ngyz.plugin.overcooked2.modsettings", out info) || info.Instance == null) return;
                MethodInfo refresh = info.Instance.GetType().GetMethod("RefreshV1", BindingFlags.Instance | BindingFlags.Public);
                if (refresh != null && refresh.GetParameters().Length == 0) refresh.Invoke(info.Instance, null);
            }
            catch (Exception error)
            {
                Log.LogWarning("MOD Settings không làm mới được: " + error.Message);
            }
        }

        private void OnDestroy()
        {
            Running = false;
            SceneManager.sceneLoaded -= SceneLoaded;
            Canvas.willRenderCanvases -= BeforeRender;
            try
            {
                foreach (CameraFx fx in CameraFx.All.ToArray())
                    if (fx != null) DestroyImmediate(fx);
                Presets.Release();
                KitchenLights.ReleaseAll();
                RichMaterials.ReleaseAll();
                LiveLamps.ReleaseAll();
                LightShafts.ReleaseAll();
                ProfileFx.ReleaseAll();
                QualityFx.ReleaseAll();
                if (harmony != null) harmony.UnpatchSelf();
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus (unload): " + error);
            }
        }
    }
}
