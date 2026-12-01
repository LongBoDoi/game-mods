using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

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
    /// MOD Settings and on the F10 panel (<see cref="Panel"/>) and applies at once; F11 switches the
    /// whole mod on and off to compare. Switched off, every value goes back to the game's.
    /// </summary>
    [BepInPlugin(Id, "Graphics Plus", Version)]
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.graphicsplus";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static bool Running;

        private Panel panel;
        private float nextCameraScan;

        private void Awake()
        {
            Log = Logger;
            Settings.Bind(Config);
            panel = new Panel();
            SceneManager.sceneLoaded += SceneLoaded;
            Running = true;
            Log.LogInfo("Đã tải Graphics Plus " + Version + ": "
                + (Settings.Active ? "đang bật" : "đang tắt") + " (F10: bảng cài đặt, F11: bật/tắt).");
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextCameraScan = 0f;
            QualityFx.ForceLightScan();
        }

        private void Update()
        {
            try
            {
                if (Settings.ToggleKey.Value.IsDown())
                {
                    Settings.Enabled.Value = !Settings.Enabled.Value;
                    panel.Flash(Settings.Active ? Lang.T("Graphics Plus on", "Graphics Plus: bật")
                                                : Lang.T("Graphics Plus off (the game's own look)", "Graphics Plus: tắt (hình gốc của game)"));
                }
                if (Settings.PanelKey.Value.IsDown()) panel.Toggle();
                if (Settings.Rename()) RefreshModSettings();
                panel.Tick();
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
                if (Time.unscaledTime >= nextCameraScan)
                {
                    nextCameraScan = Time.unscaledTime + 0.5f;
                    foreach (Camera camera in Camera.allCameras)
                        if (CameraFx.Wants(camera)) camera.gameObject.AddComponent<CameraFx>();
                }
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus: " + error);
            }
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

        private void OnGUI()
        {
            panel.Draw();
        }

        private void OnDestroy()
        {
            Running = false;
            SceneManager.sceneLoaded -= SceneLoaded;
            try
            {
                foreach (CameraFx fx in CameraFx.All.ToArray())
                    if (fx != null) DestroyImmediate(fx);
                ProfileFx.ReleaseAll();
                QualityFx.ReleaseAll();
                panel.Close();
            }
            catch (Exception error)
            {
                Log.LogError("Graphics Plus (unload): " + error);
            }
        }
    }
}
