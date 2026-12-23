using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Team17.Online;

namespace ChefBots
{
    /// <summary>A bot added for one level (SlotPicker's ADD BOT) joins after the level has loaded for fewer players. The
    /// results then count it: the stars are those for everybody in the kitchen. Only where the kitchen and its order pace are
    /// the same for both numbers of players (as in Floating Market); elsewhere the higher scores could be out of reach.</summary>
    [HarmonyPatch]
    internal static class StarsForAllPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ClientCampaignFlowController), "GetStarRating");      // how many stars
            yield return AccessTools.Method(typeof(CoopStarRatingUIController), "SetScoreData", new[] { typeof(object) });         // the scores shown under them
        }

        private static void Prefix(out SceneDirectoryData.PerPlayerCountDirectoryEntry __state)
        {
            __state = null;
            try
            {
                GameSession session = GameUtils.GetGameSession();
                SceneDirectoryData.PerPlayerCountDirectoryEntry loaded = session.LevelSettings.SceneDirectoryVarientEntry;
                int players = ClientUserSystem.m_Users.Count;
                if (Team.CountIn(ClientUserSystem.m_Users) == 0 || players <= loaded.PlayerCount) return;
                SceneDirectoryData.PerPlayerCountDirectoryEntry all = session.Progress.GetSceneDirectory().Scenes[GameUtils.GetLevelID()].GetSceneVarient(players);
                KitchenLevelConfigBase was = loaded.LevelConfig as KitchenLevelConfigBase, now = all != null ? all.LevelConfig as KitchenLevelConfigBase : null;
                if (was == null || now == null || all.SceneName != loaded.SceneName || was.m_timeBetweenOrders != now.m_timeBetweenOrders) return;
                __state = loaded;
                session.LevelSettings.SceneDirectoryVarientEntry = all;
            }
            catch (Exception error) { Plugin.Fail("StarsForAll", error); }
        }

        private static void Finalizer(SceneDirectoryData.PerPlayerCountDirectoryEntry __state)
        {
            if (__state != null) GameUtils.GetGameSession().LevelSettings.SceneDirectoryVarientEntry = __state;
        }
    }
}
