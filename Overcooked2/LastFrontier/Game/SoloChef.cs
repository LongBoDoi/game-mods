using System;
using System.Collections.Generic;
using HarmonyLib;

namespace LastFrontier.Game
{
    /// <summary>
    /// A player alone in the Frontier world gets one chef, not the game's two with a switch button. The game hands a lone
    /// user a second chef (Entity2ID) in CampaignKitchenLoaderManager.AssignChefEntities; with none handed out, every
    /// machine removes the spare chef the way it removes the chefs of empty seats in a smaller team.
    /// </summary>
    [HarmonyPatch(typeof(CampaignKitchenLoaderManager), "AssignChefEntities")]
    internal static class SoloChef
    {
        private static void Postfix(CampaignKitchenLoaderManager __instance, FastList<Team17.Online.User> users)
        {
            try
            {
                if (users == null || users.Count != 1) return;
                if (!Frontier.Active && __instance.gameObject.scene.name != Frontier.WorldScene) return;
                users._items[0].Entity2ID = 0u;
            }
            catch (Exception e)
            {
                Plugin.Fail("SoloChef", e);
            }
        }
    }
}
