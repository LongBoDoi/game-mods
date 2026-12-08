using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using LastFrontier.Net;
using OrderController;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Host: the game's order generator runs only in the hub while the restaurant is open, and every
    /// delivery and expiry goes into the campaign (coins, reputation, ledger).
    /// </summary>
    public static class Orders
    {
        private static readonly FieldInfo AutoField = AccessTools.Field(typeof(ServerOrderControllerBase), "m_autoProgress");
        private static readonly FieldInfo ActiveField = AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders");

        private static ServerKitchenFlowControllerBase s_flow;
        private static bool s_warned;
        internal static int Tip;

        public static void Init()
        {
            s_flow = null;
            Tip = 0;
            if ((AutoField == null || ActiveField == null) && !s_warned)
            {
                s_warned = true;
                Plugin.Log.LogWarning("Last Frontier: không tìm thấy trường đơn hàng của game (m_autoProgress / m_activeOrders).");
            }
        }

        /// <summary>Host: generator on in the hub while open, off otherwise. Cheap; safe to call often.</summary>
        public static void Apply()
        {
            if (!Frontier.Active || !FrontierSync.IsHost) return;
            try
            {
                ServerOrderControllerBase orders = Controller();
                if (orders == null) return;
                World w = Frontier.W;
                bool want = w != null && w.restaurantOpen && Frontier.SceneKey == "homestead";
                if (AutoField != null)
                {
                    object current = AutoField.GetValue(orders);
                    if (current is bool && (bool)current == want) return;
                    Plugin.Log.LogInfo("Last Frontier: " + (want ? "bật" : "tắt") + " đơn hàng tự động.");
                }
                orders.SetAutoProgress(want);
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Apply", e);
            }
        }

        /// <summary>Host: true while expiries count (outside service an order left on the bar would re-expire forever).</summary>
        internal static bool Serving
        {
            get
            {
                World w = Frontier.W;
                return w != null && w.restaurantOpen && Frontier.SceneKey == "homestead";
            }
        }

        private static ServerOrderControllerBase Controller()
        {
            if (s_flow == null) s_flow = UnityEngine.Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
            if (s_flow == null) return null;
            ServerTeamMonitor monitor = s_flow.GetMonitorForTeam(TeamID.One);
            return monitor != null ? monitor.OrdersController : null;
        }

        /// <summary>The recipe node name of a live order, "" if unknown.</summary>
        internal static string RecipeOf(ServerKitchenFlowControllerBase flow, TeamID team, OrderID id)
        {
            if (flow == null || ActiveField == null) return "";
            ServerTeamMonitor monitor = flow.GetMonitorForTeam(team);
            ServerOrderControllerBase orders = monitor != null ? monitor.OrdersController : null;
            var active = orders != null ? ActiveField.GetValue(orders) as List<ServerOrderData> : null;
            if (active == null) return "";
            foreach (ServerOrderData order in active)
                if (order != null && order.ID.m_id == id.m_id)
                    return order.RecipeListEntry != null && order.RecipeListEntry.m_order != null ? order.RecipeListEntry.m_order.name : "";
            return "";
        }
    }

    /// <summary>Host: the generator tops up to 2 orders as soon as the round runs, before Orders.Apply can switch it
    /// off. Outside service (closed, or not in the hub) its own AddNewOrder() is skipped. Void, two callers.</summary>
    [HarmonyPatch(typeof(ServerOrderControllerBase), "AddNewOrder", new Type[0])]
    internal static class OrdersGeneratorPatch
    {
        private static bool Prefix()
        {
            try
            {
                return !Frontier.Active || Orders.Serving;
            }
            catch (Exception e)
            {
                Plugin.Fail("OrdersGeneratorPatch", e);
                return true;
            }
        }
    }

    /// <summary>Host: a dish was served; the campaign is paid the dish price plus the game's tip.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnSuccessfulDelivery")]
    internal static class OrdersPaidPatch
    {
        private static void Prefix()
        {
            if (!Frontier.Active) return;
            Orders.Tip = 0;
        }

        private static void Postfix(RecipeList.Entry _entry)
        {
            if (!Frontier.Active) return;
            try
            {
                World w = Frontier.W;
                if (!FrontierSync.IsHost || w == null) return;
                string recipe = _entry != null && _entry.m_order != null ? _entry.m_order.name : "";
                Restaurant.Paid(w, recipe, Orders.Tip, "");
                FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Paid", e);
            }
        }
    }

    /// <summary>Host: the tip the game sends with a delivery (after other mods changed it).</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "SendDeliverySuccess")]
    internal static class OrdersTipPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(int _tip)
        {
            if (!Frontier.Active) return;
            // The wire carries 6 bits.
            Orders.Tip = Mathf.Clamp(_tip, 0, 63);
        }
    }

    /// <summary>Host: an order ran out during service; the customer left.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnOrderExpired")]
    internal static class OrdersExpiredPatch
    {
        private static void Prefix(ServerKitchenFlowControllerBase __instance, TeamID _teamID, OrderID _orderID)
        {
            if (!Frontier.Active) return;
            try
            {
                World w = Frontier.W;
                if (!FrontierSync.IsHost || w == null || !Orders.Serving) return;
                Restaurant.Expired(w, Orders.RecipeOf(__instance, _teamID, _orderID));
                FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Expired", e);
            }
        }
    }
}
