using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace ModUpdater
{
    /// <summary>
    /// Puts the buttons on this mod's page in MOD Settings (OC2ModSettings by CH3NGYZ). MOD Settings
    /// lists every plugin's config on its own, so the CheckOnStart switch, the Status line and the
    /// mod rows need nothing extra; only the buttons go through its public API, which is reached by
    /// name so this mod still loads without it.
    ///   Status row: Check, Update and Restart. They close the page, so the dialog that answers
    ///   them can be seen.
    ///   Each mod's row: one button that says what it does now - Install, Uninstall, or Cancel for
    ///   a choice already made. It queues the change (or takes it back) and leaves the page open;
    ///   the row says what happens on restart. Labels are copied when a button is registered, so
    ///   a row's button is registered again (same id) whenever its state changes.
    /// </summary>
    internal sealed class SettingsBridge : IDisposable
    {
        internal const string Guid = "com.ch3ngyz.plugin.overcooked2.modsettings";

        // The buttons grey out on their own: MOD Settings asks CanExecute while the page is open.
        private readonly Plugin plugin;
        private readonly Updater updater;
        private readonly List<IDisposable> leases = new List<IDisposable>();
        private readonly Dictionary<string, IDisposable> modLeases = new Dictionary<string, IDisposable>();
        private readonly Dictionary<string, Plugin.ModAction> labelled = new Dictionary<string, Plugin.ModAction>();
        private object host;
        private MethodInfo registerAction;
        private MethodInfo refresh;

        internal SettingsBridge(Plugin plugin, Updater updater)
        {
            this.plugin = plugin;
            this.updater = updater;
        }

        /// <summary>After a reload the reloaded mods have new config objects; have MOD Settings
        /// list those instead of the old ones.</summary>
        internal void Refresh()
        {
            if (host == null || refresh == null) return;
            try { refresh.Invoke(host, null); }
            catch (Exception error) { Plugin.Log.LogWarning("MOD Settings không làm mới được: " + error.Message); }
        }

        internal void Connect()
        {
            try
            {
                PluginInfo info;
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out info) || info.Instance == null) return;
                object instance = info.Instance;
                Type type = instance.GetType();
                MethodInfo apiVersion = type.GetMethod("GetApiVersionV1", BindingFlags.Instance | BindingFlags.Public);
                MethodInfo status = type.GetMethod("GetStatusV1", BindingFlags.Instance | BindingFlags.Public);
                registerAction = type.GetMethod("RegisterActionV1", BindingFlags.Instance | BindingFlags.Public);
                refresh = type.GetMethod("RefreshV1", BindingFlags.Instance | BindingFlags.Public);
                if (apiVersion == null || status == null || registerAction == null) return;
                if ((int)apiVersion.Invoke(instance, null) != 1 || (string)status.Invoke(instance, null) != "ready") return;
                host = instance;
                RegisterButtons();
            }
            catch (Exception error)
            {
                host = null;
                Plugin.Log.LogWarning("Không thêm được nút vào MOD Settings: " + error.Message);
            }
        }

        /// <summary>The buttons' words are copied when they are registered; register them again
        /// in the language now in use (same ids, so they replace the old ones).</summary>
        internal void Relabel()
        {
            if (host == null) return;
            try
            {
                foreach (IDisposable lease in leases)
                {
                    try { lease.Dispose(); } catch { }
                }
                leases.Clear();
                RegisterButtons();
            }
            catch (Exception error) { Plugin.Log.LogWarning("Không đổi được chữ trên nút MOD Settings: " + error.Message); }
        }

        private void RegisterButtons()
        {
            Register("check", Lang.T("Check", "Kiểm tra"),
                Lang.T("Ask GitHub now whether there is a new version. A dialog shows what it finds.",
                    "Hỏi GitHub ngay xem có bản mới không. Kết quả hiện trong một hộp thoại."), 3,
                Plugin.Status, plugin.CheckNow,
                delegate { return updater.ScriptFound && !updater.Busy; }, true);
            Register("update", Lang.T("Update", "Cập nhật"),
                Lang.T("Install the downloaded version. It takes effect when the game restarts.",
                    "Cài bản vừa tải. Bản mới có hiệu lực khi khởi động lại game."), 2,
                Plugin.Status, plugin.ChooseUpdate,
                delegate { return plugin.UpdateReady(updater.Read()) && StagedRelease.SafeNow(); }, true);
            Register("restart", Lang.T("Restart", "Khởi động lại"),
                Lang.T("Close the game, install the update and the mods you chose, and start the game again. Only on the main menu, when not in an online room.",
                    "Tắt game, cài bản cập nhật và các mod bạn chọn, rồi mở lại game. Chỉ dùng được ở menu chính, khi không ở trong phòng trực tuyến."), 1,
                Plugin.Status, plugin.AskRestart,
                delegate { return updater.ScriptFound && plugin.Pending && StagedRelease.SafeNow(); }, true);

            foreach (Catalog.Mod mod in Catalog.Mods) RegisterMod(mod);
        }

        /// <summary>The mod's row button, labelled for what pressing it does now.</summary>
        private void RegisterMod(Catalog.Mod each)
        {
            Catalog.Mod mod = each;
            string label, description;
            Plugin.ModAction action = plugin.ActionFor(mod);
            switch (action)
            {
                case Plugin.ModAction.Uninstall:
                    label = Lang.T("Uninstall", "Gỡ cài đặt");
                    description = Lang.F("Remove {0} when the game restarts.", "Gỡ {0} khi khởi động lại game.", mod.Name);
                    break;
                case Plugin.ModAction.Cancel:
                    label = Lang.T("Cancel", "Hủy");
                    description = Lang.F("Take back the choice: {0} stays as it is.", "Bỏ lựa chọn: {0} giữ nguyên như hiện tại.", mod.Name);
                    break;
                default:
                    label = Lang.T("Install", "Cài đặt");
                    description = Lang.F("Install {0} when the game restarts.", "Cài {0} khi khởi động lại game.", mod.Name);
                    break;
            }
            string id = "mod-" + mod.Key;
            IDisposable old;
            if (modLeases.TryGetValue(id, out old))
            {
                try { old.Dispose(); } catch { }
                modLeases.Remove(id);
            }
            IDisposable lease = Register(id, label, description, 1, plugin.ModRow(mod), delegate { plugin.Press(mod); },
                delegate { return plugin.CanPress(mod); }, false);
            if (lease != null) modLeases[id] = lease;
            labelled[mod.Key] = action;
        }

        /// <summary>Re-registers the buttons of the rows whose state changed. True when any did.</summary>
        internal bool UpdateModButtons()
        {
            if (host == null) return false;
            bool changed = false;
            try
            {
                foreach (Catalog.Mod mod in Catalog.Mods)
                {
                    Plugin.ModAction was;
                    if (labelled.TryGetValue(mod.Key, out was) && was == plugin.ActionFor(mod)) continue;
                    RegisterMod(mod);
                    changed = true;
                }
            }
            catch (Exception error) { Plugin.Log.LogWarning("Không cập nhật được nút trong MOD Settings: " + error.Message); }
            return changed;
        }

        private IDisposable Register(string id, string name, string description, int order, ConfigEntryBase entry,
            Action execute, Func<bool> canExecute, bool closePage)
        {
            var descriptor = new Dictionary<string, object>();
            descriptor["Version"] = 1;
            descriptor["DisplayName"] = name;
            descriptor["Description"] = description;
            descriptor["Order"] = order;
            descriptor["Entry"] = entry;
            descriptor["ClosePage"] = closePage;
            descriptor["Execute"] = execute;
            descriptor["CanExecute"] = canExecute;
            var lease = registerAction.Invoke(host, new object[] { Plugin.Id, id, descriptor }) as IDisposable;
            if (lease != null && !id.StartsWith("mod-", StringComparison.Ordinal)) leases.Add(lease);
            return lease;
        }

        public void Dispose()
        {
            foreach (IDisposable lease in leases)
            {
                try { lease.Dispose(); } catch { }
            }
            leases.Clear();
            foreach (IDisposable lease in modLeases.Values)
            {
                try { lease.Dispose(); } catch { }
            }
            modLeases.Clear();
            labelled.Clear();
            host = null;
        }
    }
}
