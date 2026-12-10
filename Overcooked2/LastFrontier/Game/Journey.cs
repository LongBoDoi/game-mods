using System;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastFrontier.Game
{
    /// <summary>
    /// Host: the whole team travels to another Frontier scene. Saves first, then tears the kitchen
    /// down and loads through the DIY level loader, as RandomLevel's skip does (clients follow the
    /// game's own load message). Travel.Arrive runs in the new scene when the campaign starts there.
    /// </summary>
    public static class Journey
    {
        private const string LoaderType = "OC2DIYLevel.DIYLevelAssetBundleManager";
        private const string EntryType = "OC2DIYLevel.DIYLevelEntryUI";

        private static MethodInfo s_load;
        private static FieldInfo s_selected;
        private static bool s_resolved;
        // The scene a load was started from: locked until it is replaced, and never retried.
        private static string s_leaving;

        internal static void Reset() { s_leaving = null; }

        public static bool Go(string sceneKey)
        {
            try
            {
                World w = Frontier.W;
                if (!FrontierSync.IsHost || !Frontier.Active || w == null || !Travel.CanGo(w, sceneKey)) return false;
                string current = SceneManager.GetActiveScene().name;
                if (s_leaving != null && s_leaving == current) return false;
                s_leaving = null;

                Resolve();
                if (s_load == null)
                {
                    Plugin.Log.LogError("Last Frontier: không tìm thấy " + LoaderType + ".LoadLevelServer; không thể lên đường.");
                    FeedLog.Push(w, "no_loader", "", "", "", 0);
                    FrontierSync.Commit();
                    return false;
                }
                MultiplayerController multiplayer = GameUtils.RequireManager<MultiplayerController>();
                if (multiplayer == null) return false;

                if (!Frontier.Save()) Plugin.Log.LogWarning("Last Frontier: không lưu được trước khi lên đường; vẫn đi tiếp.");
                string scene = "s_lf_" + sceneKey;
                s_leaving = current;
                try
                {
                    if (s_selected != null) s_selected.SetValue(null, scene);
                    // Same teardown as RandomLevel's skip: no results routine, the round scores nothing.
                    multiplayer.StopSynchronisation();
                    s_load.Invoke(null, new object[] { scene });
                    Plugin.Log.LogInfo("Last Frontier: cả đội lên đường tới " + scene + ".");
                    return true;
                }
                catch (Exception e)
                {
                    // A partial teardown is not safe to repeat, so this scene stays locked.
                    Exception cause = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    Plugin.Log.LogError("Last Frontier: không tải được " + scene + ": " + cause);
                    FeedLog.Push(w, "travel_failed", "", "", "", 0);
                    FrontierSync.Commit();
                    return false;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Journey.Go", e);
                return false;
            }
        }

        private static void Resolve()
        {
            if (s_resolved) return;
            s_resolved = true;
            Type loader = AccessTools.TypeByName(LoaderType);
            if (loader != null) s_load = AccessTools.Method(loader, "LoadLevelServer", new Type[] { typeof(string) });
            Type entry = AccessTools.TypeByName(EntryType);
            if (entry != null) s_selected = AccessTools.Field(entry, "selectedLevel");
            if (s_load == null || !s_load.IsStatic) s_load = null;
            if (s_selected != null && (!s_selected.IsStatic || s_selected.FieldType != typeof(string))) s_selected = null;
        }
    }
}
