using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("3.2.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.2.2.0")]

namespace ModUpdater
{
    /// <summary>
    /// Mod Updater: keeps this repo's Overcooked! 2 mods on the newest GitHub release, and installs
    /// or removes them from its page in MOD Settings, so nobody has to run the installer again.
    ///
    /// Updates install while the game starts, before any mod loads: ModUpdater.Preloader.dll (in
    /// BepInEx\patchers) runs ModUpdater.ps1, which downloads a newer Overcooked2 release from
    /// GitHub into a temporary folder, installs it with the release's own installer and deletes the
    /// download. So the new versions run in that same launch. The mods chosen with Install and
    /// Uninstall are installed or removed at the same moment, the next time the game starts. Restart
    /// closes the game and the helper starts it again through Steam. On the main menu a note says
    /// what was installed, or shows what the new version changed (see <see cref="UpdateDialog"/>).
    ///
    /// Its page in MOD Settings (OC2ModSettings, if installed) shows the status and holds the
    /// update-at-launch switch, the Check and Restart buttons, and a row per mod of the collection
    /// with Install and Uninstall (see <see cref="Catalog"/>).
    /// </summary>
    [BepInPlugin(Id, "Mod Updater", Version)]
    // Loads after TiengViet when it is installed, so the language it sets applies from the start.
    [BepInDependency("com.manhl.overcooked2.tiengviet", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(SettingsBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("Overcooked2.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.manhl.overcooked2.modupdater";
        public const string Version = "3.2.2";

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

            // What the launch step did just now; read before a new check overwrites it.
            Updater.Report last = updater.Read();
            if (last.State == "applied" || last.State == "changed")
                Log.LogInfo("Lần trước: " + Texts.Outcome(last).Replace("\n", " "));
            else if (last.State == "error" && last.Latest != "")
                Log.LogWarning("Lần cập nhật trước không xong: " + Texts.Describe(last));
            dialog.ShowOutcomeOnce(last);

            if (!File.Exists(script))
                Log.LogError("Thiếu ModUpdater.ps1 cạnh ModUpdater.dll; hãy cài lại bằng Install.cmd.");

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
                Refresh(false);
                dialog.Poll(updater.Read());
            }
            catch (Exception error) { Log.LogWarning("Không đọc được trạng thái cập nhật: " + error.Message); }
        }

        // --- What the buttons and dialogs ask ------------------------------------------------------

        /// <summary>A check found a newer release; it installs at the next launch.</summary>
        internal bool UpdateAvailable { get { return updater.Read().State == "available"; } }

        /// <summary>Something is installed or removed the next time the game starts.</summary>
        internal bool Pending { get { return UpdateAvailable || queue.Any; } }

        internal ModQueue Queue { get { return queue; } }

        /// <summary>The Check button: ask GitHub now and show the result in a dialog.</summary>
        internal void CheckNow()
        {
            dialog.CheckRequested();
            updater.Check();
        }

        /// <summary>The Restart button in MOD Settings.</summary>
        internal void AskRestart()
        {
            dialog.AskRestart();
        }

        /// <summary>Restart: quit; the helper starts the game again through Steam, and the launch
        /// step installs what is pending.</summary>
        internal void RestartNow()
        {
            Log.LogInfo("Khởi động lại game để cài các thay đổi.");
            if (updater.Restart()) Application.Quit();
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

        /// <summary>A mod row's button: queue the install or the removal for the next launch,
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
                    Log.LogInfo(mod.Name + ": sẽ gỡ khi mở game lần sau.");
                    break;
                default:
                    queue.Set(mod.Key, ModQueue.Install);
                    Log.LogInfo(mod.Name + ": sẽ cài khi mở game lần sau.");
                    break;
            }
            ModsChanged();
        }

        internal ConfigEntry<string> ModRow(Catalog.Mod mod) { return modRows[mod.Key]; }

        private void ModsChanged()
        {
            Refresh(true);
            if (settings != null)
            {
                settings.UpdateModButtons();
                settings.Refresh();
            }
        }

        // --- Texts ------------------------------------------------------------------------------

        /// <summary>Puts the settings' names and descriptions in the language in use. True when
        /// they changed since last time.</summary>
        private bool NameSettings()
        {
            string language = Lang.Code;
            if (language == namedIn) return false;
            namedIn = language;
            checkNames.DispName = Lang.T("Update when the game starts", "Cập nhật khi mở game");
            checkNames.Description = Lang.T(
                "Each time the game starts, ask GitHub for a new version and install it before the mods load. Takes effect the next time the game starts.",
                "Mỗi lần mở game sẽ xem GitHub có bản mới không và cài luôn trước khi mod chạy. Đổi mục này thì từ lần mở game sau mới có tác dụng.");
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
                    "Cài và Gỡ bỏ chỉ có tác dụng sau khi mở lại game.");
            }
            return true;
        }

        private void Refresh(bool force)
        {
            Updater.Report report = updater.Read();
            string text = Texts.Describe(report);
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
