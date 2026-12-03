using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("3.0.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.0.1.0")]

namespace ModUpdater
{
    /// <summary>
    /// Mod Updater: keeps this repo's Overcooked! 2 mods on the newest GitHub release, and installs
    /// or removes them from its page in MOD Settings, so nobody has to run the installer again.
    ///
    /// At launch it starts ModUpdater.ps1 hidden in the background. That helper asks GitHub for the
    /// newest Overcooked2 release and downloads it if it is newer than what was installed. Then a
    /// dialog on the main menu asks what to do with it (see <see cref="UpdateDialog"/>). Nothing is
    /// loaded into the running game: Update, Install and Uninstall are carried out by the helper
    /// after the game closes, and take effect the next time it starts. Restart closes the game
    /// and the helper starts it again through Steam once the files are in place.
    ///
    /// Its page in MOD Settings (OC2ModSettings, if installed) shows the status and holds the
    /// startup-check switch, the Check, Update and Restart buttons, and a row per mod of the
    /// collection with Install and Uninstall (see <see cref="Catalog"/>).
    /// </summary>
    [BepInPlugin(Id, "Mod Updater", Version)]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(SettingsBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.modupdater";
        public const string Version = "3.0.1";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> CheckOnStart;
        internal static ConfigEntry<string> Status;

        private Updater updater;
        private ModQueue queue;
        private SettingsBridge settings;
        private UpdateDialog dialog;
        private float nextPoll;
        private string shownState;

        // MOD Settings reads these names each time it rebuilds its list, so they are kept and
        // rewritten when the language changes (see NameSettings).
        private readonly ConfigurationManagerAttributes checkNames = new ConfigurationManagerAttributes { Order = 20 };
        private readonly ConfigurationManagerAttributes statusNames =
            new ConfigurationManagerAttributes { Order = 30, ReadOnly = true, HideDefaultButton = true };
        private readonly Dictionary<string, ConfigurationManagerAttributes> modNames =
            new Dictionary<string, ConfigurationManagerAttributes>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ConfigEntry<string>> modRows =
            new Dictionary<string, ConfigEntry<string>>(StringComparer.OrdinalIgnoreCase);
        private string namedIn;

        internal Updater Updater { get { return updater; } }

        private void Awake()
        {
            Log = Logger;
            // The mods are listed by name, A to Z, whatever order the catalog keeps them in.
            var byName = new List<Catalog.Mod>(Catalog.Mods);
            byName.Sort(delegate (Catalog.Mod a, Catalog.Mod b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name); });
            for (int i = 0; i < byName.Count; i++)
                modNames[byName[i].Key] = new ConfigurationManagerAttributes
                {
                    Order = 100 - i, ReadOnly = true, HideDefaultButton = true, CategoryOrder = -1,
                };
            NameSettings();
            CheckOnStart = Config.Bind("General", "CheckOnStart", true, new ConfigDescription(
                checkNames.Description, null, checkNames));
            Status = Config.Bind("General", "Status", "", new ConfigDescription(
                statusNames.Description, null, statusNames));
            foreach (Catalog.Mod mod in Catalog.Mods)
            {
                ConfigurationManagerAttributes names = modNames[mod.Key];
                modRows[mod.Key] = Config.Bind("Mods", mod.Key, "", new ConfigDescription(names.Description, null, names));
            }
            // Status and the mod rows change while the game runs; only real settings belong on disk.
            // MOD Settings saves the file itself whenever a setting is changed there.
            Config.Save();
            Config.SaveOnConfigSet = false;

            string gameDir = Paths.GameRootPath.TrimEnd('\\', '/');
            string script = Path.Combine(Path.GetDirectoryName(Info.Location), "ModUpdater.ps1");
            updater = new Updater(gameDir, script, Path.Combine(Paths.CachePath, "ModUpdater"));
            queue = new ModQueue(updater.ChangesFile);
            dialog = new UpdateDialog(this, updater);

            // What the helper did after the game last closed; read before a new check overwrites it.
            Updater.Report last = updater.Read();
            if (last.State == "applied" || last.State == "changed")
                Log.LogInfo("Lần trước: " + Texts.Outcome(last).Replace("\n", " "));
            else if (last.State == "error" && last.Latest != "")
                Log.LogWarning("Lần cập nhật trước không xong: " + Texts.Describe(last));
            dialog.ShowOutcomeOnce(last);

            if (!File.Exists(script))
                Log.LogError("Thiếu ModUpdater.ps1 cạnh ModUpdater.dll; hãy cài lại bằng Install.cmd.");
            else if (CheckOnStart.Value)
                updater.Start(false);

            settings = new SettingsBridge(this, updater);
            settings.Connect();
            Refresh(true);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            try
            {
                if (NameSettings() && settings != null)
                {
                    settings.Relabel();
                    settings.Refresh();
                }
                else if (settings != null && settings.UpdateModButtons())
                    settings.Refresh();
                // Something waits for the game to close: make sure a helper is there to do it.
                if (Pending) updater.EnsureWaiting();
                Refresh(false);
                dialog.Poll(updater.Read());
            }
            catch (Exception error) { Log.LogWarning("Không đọc được trạng thái cập nhật: " + error.Message); }
        }

        // --- What the buttons and dialogs ask ------------------------------------------------------

        /// <summary>A newer release is downloaded and the player has not chosen Update yet.</summary>
        internal bool UpdateReady(Updater.Report report)
        {
            return report.State == "ready" && !updater.InstallRequested && Directory.Exists(updater.StagedDir);
        }

        /// <summary>Something is installed or removed when the game closes.</summary>
        internal bool Pending { get { return updater.InstallRequested || queue.Any; } }

        internal ModQueue Queue { get { return queue; } }

        /// <summary>The Check button: ask GitHub now and show the result in a dialog.</summary>
        internal void CheckNow()
        {
            dialog.CheckRequested();
            updater.Start(false);
        }

        /// <summary>Update, in the dialog or in MOD Settings: install the downloaded release when the
        /// game closes, and offer to restart now.</summary>
        internal void ChooseUpdate()
        {
            if (!UpdateReady(updater.Read())) return;
            Log.LogInfo("Cập nhật: bản " + updater.Read().Latest + " được cài khi tắt game.");
            updater.RequestInstall();
            Refresh(true);
            dialog.AskRestart();
        }

        /// <summary>The Restart button in MOD Settings.</summary>
        internal void AskRestart()
        {
            dialog.AskRestart();
        }

        /// <summary>Restart: the helper installs what is pending once the game has closed, then
        /// starts it again through Steam.</summary>
        internal void RestartNow()
        {
            Log.LogInfo("Khởi động lại game để cài các thay đổi.");
            updater.RequestRestart();
            Application.Quit();
        }

        /// <summary>What a mod row's button does now.</summary>
        internal enum ModAction { Install, Uninstall, Cancel }

        internal ModAction ActionFor(Catalog.Mod mod)
        {
            if (queue.For(mod.Key) != null) return ModAction.Cancel;
            return Catalog.Installed(mod) ? ModAction.Uninstall : ModAction.Install;
        }

        internal bool CanPress(Catalog.Mod mod)
        {
            if (!updater.ScriptFound) return false;
            return ActionFor(mod) != ModAction.Install || !Catalog.Blocked(mod);
        }

        /// <summary>A mod row's button: queue the install or the removal for when the game closes,
        /// or take back the choice already queued.</summary>
        internal void Press(Catalog.Mod mod)
        {
            if (!CanPress(mod)) return;
            switch (ActionFor(mod))
            {
                case ModAction.Cancel:
                    queue.Set(mod.Key, null);
                    Log.LogInfo(mod.Name + ": bỏ lựa chọn.");
                    break;
                case ModAction.Uninstall:
                    queue.Set(mod.Key, ModQueue.Remove);
                    Log.LogInfo(mod.Name + ": sẽ gỡ khi tắt game.");
                    break;
                default:
                    queue.Set(mod.Key, ModQueue.Install);
                    Log.LogInfo(mod.Name + ": sẽ cài khi tắt game.");
                    break;
            }
            ModsChanged();
        }

        internal ConfigEntry<string> ModRow(Catalog.Mod mod) { return modRows[mod.Key]; }

        private void ModsChanged()
        {
            if (Pending) updater.EnsureWaiting();
            Refresh(true);
            if (settings != null)
            {
                settings.UpdateModButtons();
                settings.Refresh();
            }
        }

        // --- Texts ------------------------------------------------------------------------------

        private string Describe(Updater.Report report)
        {
            if (updater.InstallRequested && report.State == "ready")
                return Lang.F("Version {0} installs when the game restarts",
                    "Bản {0} được cài khi khởi động lại game", report.Latest);
            return Texts.Describe(report);
        }

        /// <summary>Puts the settings' names and descriptions in the language in use. True when
        /// they changed since last time.</summary>
        private bool NameSettings()
        {
            string language = Lang.Code;
            if (language == namedIn) return false;
            namedIn = language;
            checkNames.DispName = Lang.T("Check when the game starts", "Kiểm tra khi mở game");
            checkNames.Description = Lang.T(
                "Ask GitHub for a new version each time the game starts. When there is one, a dialog on the main menu asks whether to update.",
                "Hỏi GitHub xem có bản mới mỗi lần mở game. Nếu có, một hộp thoại ở menu chính sẽ hỏi bạn có muốn cập nhật không.");
            statusNames.DispName = Lang.T("Status", "Trạng thái");
            checkNames.Category = statusNames.Category = Lang.T("General", "Chung");
            statusNames.Description = Lang.T("Update status. View only.", "Tình trạng cập nhật. Chỉ để xem.");
            foreach (Catalog.Mod mod in Catalog.Mods)
            {
                ConfigurationManagerAttributes names = modNames[mod.Key];
                names.DispName = mod.Name;
                names.Category = Lang.T("Mods", "Mod");
                names.Description = Lang.T(mod.En, mod.Vi) + " " + Lang.T(
                    "Install and Uninstall take effect when the game restarts.",
                    "Cài đặt và Gỡ cài đặt có hiệu lực khi khởi động lại game.");
            }
            return true;
        }

        private void Refresh(bool force)
        {
            Updater.Report report = updater.Read();
            string text = Describe(report);
            if (force || text != Status.Value || report.State != shownState)
            {
                if (report.State != shownState && report.State != "")
                    Log.LogInfo("Cập nhật: " + text);
                shownState = report.State;
                Status.Value = text;
            }
            foreach (Catalog.Mod mod in Catalog.Mods)
            {
                string row = Texts.ModState(mod, queue.For(mod.Key));
                if (modRows[mod.Key].Value != row) modRows[mod.Key].Value = row;
            }
        }

        private void OnDestroy()
        {
            if (settings != null) settings.Dispose();
        }
    }

    /// <summary>Read by MOD Settings (and BepInEx ConfigurationManager) by its type name.</summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public string Description;
        public string Category;
        public int? Order;
        public int? CategoryOrder;
        public bool? ReadOnly;
        public bool? HideDefaultButton;
    }
}
