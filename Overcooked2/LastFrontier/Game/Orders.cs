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
        internal static readonly FieldInfo ActiveField = AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders");
        private static readonly FieldInfo MaxField = AccessTools.Field(typeof(ServerOrderControllerBase), "m_maxOrdersAllowed");
        private static readonly FieldInfo RoundField = AccessTools.Field(typeof(ServerOrderControllerBase), "m_roundData");

        // Host: the customer of each live order (order id -> customer id), and the one being seated right now.
        private static readonly Dictionary<uint, string> s_customers = new Dictionary<uint, string>();
        private static readonly Dictionary<uint, string> s_dishes = new Dictionary<uint, string>();   // order id -> dish id
        internal static string Seating = "";

        private static ServerKitchenFlowControllerBase s_flow;
        private static bool s_warned;
        internal static int Tip;

        public static void Init()
        {
            s_flow = null;
            Tip = 0;
            s_customers.Clear();
            s_dishes.Clear();
            Seating = "";
            World w = Frontier.W;
            if (w != null && w.seated != null) w.seated.Clear();   // order ids start over with the scene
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
                bool want = Serving;
                if (MaxField != null && w != null) MaxField.SetValue(orders, TutorialSalad ? 1 : Customers.MaxOrders(w));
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
                if (w == null) return false;
                // One order list for the level: the restaurant while it is open, the festival kitchen while the festival is on
                // (the restaurant is closed then: Core's Restaurant.SetOpen and Sim).
                return w.restaurantOpen || Festival.Open(w);
            }
        }

        /// <summary>Host: the first-day tutorial asks for a tomato salad. Until its cook step is done, one order is out at a
        /// time and it is that salad (whatever the menu boards say); the day's menu takes over once it is served.</summary>
        internal const string TutorialDish = "tomato_salad";
        internal static bool TutorialSalad { get { return UI.Tutorial.BeforeFirstServe; } }

        internal static ServerOrderControllerBase Controller()
        {
            if (s_flow == null) s_flow = UnityEngine.Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
            if (s_flow == null) return null;
            ServerTeamMonitor monitor = s_flow.GetMonitorForTeam(TeamID.One);
            return monitor != null ? monitor.OrdersController : null;
        }

        /// <summary>Host, before the game seats an order: picks the customer, and a dish from the menu boards.</summary>
        internal static RecipeList.Entry Seat(ServerOrderControllerBase orders, RecipeList.Entry entry)
        {
            World w = Frontier.W;
            RoundData round = RoundField != null ? RoundField.GetValue(orders) as RoundData : null;
            RecipeList.Entry[] all = round != null && round.m_recipes != null ? round.m_recipes.m_recipes : null;
            if (all == null)
            {
                if (!s_warned)
                {
                    s_warned = true;
                    Plugin.Log.LogWarning("Last Frontier: không đọc được danh sách món của màn chơi; thực đơn không lọc được đơn hàng.");
                }
                return entry;
            }
            bool festival = Festival.Open(w);   // the festival kitchen cooks only its own dishes
            var ids = new List<string>();
            var byId = new Dictionary<string, RecipeList.Entry>();
            foreach (RecipeList.Entry e in all)
            {
                DishDef d = e != null && e.m_order != null ? Defs.DishByRecipe(e.m_order.name) : null;
                if (d == null || byId.ContainsKey(d.id)) continue;
                byId[d.id] = e;
                if (Menu.On(w, d.id) && (!festival || Array.IndexOf(Defs.FestivalDishes, d.id) >= 0)) ids.Add(d.id);
            }
            if (festival && ids.Count == 0)   // none of them on the menu boards: any festival dish, never one the festival can't cook
                foreach (string d in Defs.FestivalDishes) if (byId.ContainsKey(d)) ids.Add(d);
            if (!festival && TutorialSalad && byId.ContainsKey(TutorialDish))
            {
                Seating = Customers.Pick(w);
                return byId[TutorialDish];
            }
            // Festival grounds: every customer is a guest. At home, catering tickets come first while too few are out.
            if (festival) Seating = "guest";
            else
            {
                string cater = CateringDish(byId);
                if (cater != "")
                {
                    Seating = "caterer";
                    return byId[cater];
                }
                Seating = Customers.Pick(w);
            }
            string pick = Customers.Choose(w, Seating, ids);
            return pick != "" ? byId[pick] : entry;
        }

        // A catering dish still short of plates (open tickets counted), "" when none or enough tickets are out.
        private static string CateringDish(Dictionary<string, RecipeList.Entry> inRound)
        {
            World w = Frontier.W;
            if (!Caterings.Running(w)) return "";
            var open = new Dictionary<string, int>();
            int total = 0;
            foreach (var pair in s_dishes)
                if (s_customers.ContainsKey(pair.Key) && s_customers[pair.Key] == "caterer")
                {
                    int n;
                    open.TryGetValue(pair.Value, out n);
                    open[pair.Value] = n + 1;
                    total++;
                }
            if (total >= Defs.CateringOpen) return "";
            foreach (Part p in w.catering.parts)
            {
                int n;
                open.TryGetValue(p.dish, out n);
                if (inRound.ContainsKey(p.dish) && Caterings.Left(w, p.dish, n) > 0) return p.dish;
            }
            return "";
        }

        internal static void Seated(ServerOrderData order)
        {
            World w = Frontier.W;
            string who = Seating;
            Seating = "";
            if (order == null || w == null || who == "") return;
            s_customers[order.ID.m_id] = who;
            if (w.seated != null) w.seated[order.ID.m_id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = who;   // the ticket badges
            DishDef d = order.RecipeListEntry != null && order.RecipeListEntry.m_order != null ? Defs.DishByRecipe(order.RecipeListEntry.m_order.name) : null;
            if (d != null) s_dishes[order.ID.m_id] = d.id;
            FeedLog.Push(w, "customer", "", d != null ? d.id : "", who, 0);
            FrontierSync.Commit();
        }

        /// <summary>Host: the customer of a live order, kept ("" if unknown).</summary>
        internal static string CustomerOf(OrderID id)
        {
            string c;
            return s_customers.TryGetValue(id.m_id, out c) ? c : "";
        }

        /// <summary>Host: the customer of a live order, removed with it ("" if unknown).</summary>
        internal static string Leave(OrderID id)
        {
            string c;
            s_dishes.Remove(id.m_id);
            World w = Frontier.W;
            if (w != null && w.seated != null) w.seated.Remove(id.m_id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!s_customers.TryGetValue(id.m_id, out c)) return "";
            s_customers.Remove(id.m_id);
            return c;
        }

        /// <summary>Host: customers of the live orders (the probe reads them).</summary>
        internal static string Seated()
        {
            var parts = new List<string>();
            foreach (var kv in s_customers) parts.Add(kv.Key + "=" + kv.Value);
            return string.Join(",", parts.ToArray());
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

        private static void Postfix(OrderID _orderID, RecipeList.Entry _entry, float _timePropRemainingPercentage)
        {
            if (!Frontier.Active) return;
            try
            {
                World w = Frontier.W;
                if (!FrontierSync.IsHost || w == null) return;
                string recipe = _entry != null && _entry.m_order != null ? _entry.m_order.name : "";
                Restaurant.Paid(w, recipe, Orders.Tip, "", Orders.Leave(_orderID), _timePropRemainingPercentage);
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
                // The ticket stays on the bar and its timer restarts; caterers and festival guests wait for it.
                string who = Orders.CustomerOf(_orderID);
                if (who != "caterer" && who != "guest") who = Orders.Leave(_orderID);
                Restaurant.Expired(w, Orders.RecipeOf(__instance, _teamID, _orderID), who);
                FrontierSync.Commit();
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Expired", e);
            }
        }
    }

    /// <summary>Host: each new order gets a customer and a dish from the menu boards (during service only).</summary>
    [HarmonyPatch(typeof(ServerOrderControllerBase), "AddNewOrder", new Type[] { typeof(RecipeList.Entry) })]
    internal static class OrdersSeatPatch
    {
        private static void Prefix(ServerOrderControllerBase __instance, ref RecipeList.Entry _entry)
        {
            Orders.Seating = "";
            if (!Frontier.Active) return;
            try
            {
                if (FrontierSync.IsHost && Frontier.W != null && Orders.Serving) _entry = Orders.Seat(__instance, _entry);
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Seat", e);
            }
        }

        private static void Postfix(ServerOrderData __result)
        {
            if (!Frontier.Active) return;
            try
            {
                Orders.Seated(__result);
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Seated", e);
            }
        }
    }

    /// <summary>Host: how long the customer being seated waits (the lifetime travels to clients with the order).</summary>
    [HarmonyPatch(typeof(ServerFixedTimeOrderController), "GetNextOrderLifetime")]
    internal static class OrdersPatiencePatch
    {
        private static void Postfix(ref float __result)
        {
            if (!Frontier.Active || Orders.Seating == "") return;
            try
            {
                __result *= (float)Customers.Patience(Frontier.W, Orders.Seating);
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Patience", e);
            }
        }
    }

    /// <summary>Host: customers come sooner with a broader menu, a better name and more tables.</summary>
    [HarmonyPatch(typeof(ServerFixedTimeOrderController), "GetNextTimeBetweenOrders")]
    internal static class OrdersDemandPatch
    {
        private static void Postfix(ref float __result)
        {
            if (!Frontier.Active || Frontier.W == null) return;
            try
            {
                __result *= (float)Customers.Interval(Frontier.W);
            }
            catch (Exception e)
            {
                Plugin.Fail("Orders.Demand", e);
            }
        }
    }
}
