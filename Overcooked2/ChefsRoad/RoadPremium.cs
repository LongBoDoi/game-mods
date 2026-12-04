using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChefSkills.Specials;
using HarmonyLib;
using OrderController;
using UnityEngine;
using Object = UnityEngine.Object;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Premium orders (ROAD_AND_FARM_PROPOSAL.md §5.5): each produce the team brought into the
    /// level (<c>RoadLevel.premium</c>, Crop*10+Quality) turns up to RoadTuning.PremiumOrdersEach
    /// of the level's matching orders premium: Tomatoes an order with tomato in it, Rice one with
    /// rice, Saffron any order. A premium order scores x2 base and tip (Gold produce and Saffron x3)
    /// and wears a gold mark on every machine's order bar, drawn with the bounty's card marks.
    /// <para>The host picks premium orders as they come in and keeps them by full order ID. Every
    /// machine knows orders by their low 8 bits, so it sends those with the factor:</para>
    /// <list type="bullet">
    /// <item>Topic 60100 Premium (host to all): Text = "shortId:factor,..." (the whole set, possibly
    /// empty), on every change and again every 5 s for a machine that started its level later.</item>
    /// </list>
    /// Topics 60101-60199 are free for later premium messages.
    /// <para>This file also holds the one score patch for Road deliveries (premium and The Blind
    /// Critic's critic orders), so the two bonuses read the same delivery tip.</para>
    /// </summary>
    internal sealed class RoadPremium : ISpecialModule
    {
        private const ushort TopicPremium = 60100;
        private const float CheckSeconds = 0.5f, ResendSeconds = 5f;
        private const int MaxTipShown = 63; // the tip pop-up is 6 bits on the wire (as Orders.AdjustDelivery)
        private static readonly Color Gold = new Color(1f, 0.78f, 0.16f, 1f);
        private static readonly Color TagInk = new Color(0.22f, 0.12f, 0.02f, 1f);

        // Host: full order ID -> score factor; what each brought produce can still convert.
        private static readonly Dictionary<uint, int> s_orders = new Dictionary<uint, int>();
        private static readonly List<int> s_brought = new List<int>();
        private static readonly List<int> s_left = new List<int>();
        private static bool s_armed;
        private static float s_nextCheck, s_nextSend;

        // Every machine: short order ID -> factor, as the host last sent it.
        private static readonly Dictionary<int, int> s_shown = new Dictionary<int, int>();
        private static readonly RoadMarks s_marks = new RoadMarks("ChefSkillsPremium", Gold, TagInk,
            factor => Lang.F("PREMIUM  x{0}", "CAO CẤP  x{0}", factor));

        // Host, one delivery: the team's tips and the recipe's base score just before the game adds them.
        private static bool s_delivery;
        private static int s_tipsBefore, s_baseScore;

        public void Register()
        {
            SpecialRuntime.LevelStarted += Reset;
            SpecialRuntime.LevelEnded += Reset;
            SpecialRuntime.Tick += OnTick;
            SpecialRuntime.Frame += OnFrame;
            SpecialNet.Register(TopicPremium, OnPremium);
        }

        private static void Reset()
        {
            s_orders.Clear();
            s_brought.Clear();
            s_left.Clear();
            s_armed = false;
            s_nextCheck = s_nextSend = 0f;
            s_shown.Clear();
            s_marks.Clear();
            s_delivery = false;
        }

        /// <summary>The score factor of a premium order (1 = not premium); Saffron and Gold produce x3, else x2.</summary>
        internal static int FactorOf(int produce)
        {
            if (RoadIds.CropOf(produce) == Crop.Saffron) return Mathf.RoundToInt(RoadTuning.SaffronPremiumFactor);
            int q = Mathf.Clamp((int)RoadIds.QualityOf(produce), 0, RoadTuning.PremiumFactor.Length - 1);
            return Mathf.RoundToInt(RoadTuning.PremiumFactor[q]);
        }

        /// <summary>Can this produce turn this recipe premium? (Also what the pre-level screen can ask.)</summary>
        internal static bool Matches(Crop crop, OrderDefinitionNode order)
        {
            if (order == null) return false;
            switch (crop)
            {
                case Crop.Saffron: return true;
                case Crop.Tomatoes: return HasPart(order, "tomato", 0);
                case Crop.Rice: return HasPart(order, "rice", 0);
                default: return false;
            }
        }

        // The recipe or any part of it is named after the ingredient (Soup_Tomato, Rice_Cooked...).
        private static bool HasPart(OrderDefinitionNode node, string word, int depth)
        {
            if (node == null || depth > 8) return false;
            if (!string.IsNullOrEmpty(node.name) && node.name.ToLowerInvariant().IndexOf(word, StringComparison.Ordinal) >= 0)
                return true;
            CompositeOrderNode composite = node as CompositeOrderNode;
            if (composite == null || composite.m_composition == null) return false;
            foreach (OrderDefinitionNode part in composite.m_composition)
                if (HasPart(part, word, depth + 1)) return true;
            return false;
        }

        // --- host ---------------------------------------------------------------------------------

        private static void Arm()
        {
            if (s_armed) return;
            s_armed = true;
            List<int> premium = RoadMode.Level.premium;
            if (premium == null) return;
            foreach (int produce in premium)
            {
                if (Array.IndexOf(RoadTables.PremiumCrops, (int)RoadIds.CropOf(produce)) < 0) continue;
                s_brought.Add(produce);
                s_left.Add(RoadTuning.PremiumOrdersEach);
            }
        }

        /// <summary>Host: a new order; the first brought produce with conversions left that fits it makes it premium.</summary>
        internal static void OrderAdded(TeamID team, OrderID orderId)
        {
            if (!SpecialNet.IsServer || !RoadMode.LevelActive || OrdersModule.AddingDecoy) return;
            Arm();
            if (s_brought.Count == 0 || OrdersModule.IsDecoy(OrdersModule.Idx(team), orderId.m_id)) return;
            if (!OrdersModule.ServerFlowReady()) return;
            ServerOrderControllerBase controller = OrdersModule.ServerController(team);
            RecipeList.Entry entry = controller != null ? controller.GetRecipe(orderId) : null;
            if (entry == null) return;
            for (int i = 0; i < s_brought.Count; i++)
            {
                if (s_left[i] <= 0 || !Matches(RoadIds.CropOf(s_brought[i]), entry.m_order)) continue;
                s_left[i]--;
                s_orders[orderId.m_id] = FactorOf(s_brought[i]);
                Send();
                return;
            }
        }

        /// <summary>Host: the order's premium factor (1 if none); it stops being premium.</summary>
        internal static int Take(uint orderId)
        {
            int factor;
            if (!s_orders.TryGetValue(orderId, out factor)) return 1;
            s_orders.Remove(orderId);
            Send();
            return factor;
        }

        private static void OnTick(float dt)
        {
            if (!SpecialNet.IsServer || !RoadMode.LevelActive) return;
            float now = SpecialRuntime.Now;
            if (now < s_nextCheck) return;
            s_nextCheck = now + CheckSeconds;
            try
            {
                Arm();
                if (s_brought.Count == 0) return;
                // Orders taken off the bar some other way (Reroll, a phase change) stop being premium.
                bool changed = DropGone(s_orders);
                if (changed || now >= s_nextSend) Send();
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.PremiumTick", e);
            }
        }

        /// <summary>Host: removes IDs that are no longer on team one's bar; true if any went.</summary>
        internal static bool DropGone<T>(Dictionary<uint, T> orders)
        {
            if (orders.Count == 0 || !OrdersModule.ServerFlowReady()) return false;
            List<ServerOrderData> live = OrdersModule.ServerOrders(OrdersModule.ServerController(TeamID.One));
            if (live == null) return false;
            var gone = new List<uint>();
            foreach (uint id in orders.Keys)
            {
                bool alive = false;
                for (int i = 0; i < live.Count && !alive; i++)
                    if (live[i].ID.m_id == id) alive = true;
                if (!alive) gone.Add(id);
            }
            foreach (uint id in gone) orders.Remove(id);
            return gone.Count > 0;
        }

        private static void Send()
        {
            s_nextSend = SpecialRuntime.Now + ResendSeconds;
            var text = new StringBuilder();
            foreach (KeyValuePair<uint, int> pair in s_orders)
            {
                if (text.Length > 0) text.Append(',');
                text.Append((pair.Key & 0xFF).ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(pair.Value.ToString(CultureInfo.InvariantCulture));
            }
            SpecialNet.SendToAll(new SpecialMessage { Topic = TopicPremium, Text = text.ToString() });
        }

        // --- the delivery's score (host) --------------------------------------------------------------

        internal static void BeforeDelivery(ServerKitchenFlowControllerBase flow, RecipeList.Entry entry, ServerPlateStation station)
        {
            s_delivery = false;
            if (!RoadMode.LevelActive || flow == null) return;
            ServerTeamMonitor monitor = flow.GetMonitorForTeam(station != null ? station.GetTeamID() : TeamID.One);
            if (monitor == null) return;
            s_delivery = true;
            s_tipsBefore = monitor.Score.TotalTipsScore;
            s_baseScore = entry != null ? entry.m_scoreForMeal : 0;
        }

        /// <summary>
        /// Host, inside SendDeliverySuccess after the specials (OrdersTipPatch): a premium or critic
        /// order adds (factor - 1) x its base score and x the tip it actually got (specials included).
        /// Two bonuses on one order add up (x2 premium + x3 critic = x4).
        /// </summary>
        internal static void ScoreDelivery(ServerKitchenFlowControllerBase flow, TeamID teamId, ServerPlateStation station,
            OrderID orderId, ref int tip)
        {
            if (!s_delivery) return;
            s_delivery = false;
            if (!RoadMode.LevelActive) return;
            int premium = Take(orderId.m_id);
            int critic = RoadBosses.TakeCritic(orderId.m_id);
            // A Close Enough hand-in was some other dish: the order goes, its bonus with it.
            if (OrdersModule.CtxCloseEnough) return;
            int extra = (premium - 1) + (critic - 1);
            if (extra <= 0) return;
            ServerTeamMonitor monitor = flow.GetMonitorForTeam(teamId);
            if (monitor == null) return;
            TeamMonitor.TeamScoreStats score = monitor.Score;
            int tips = Mathf.Max(0, score.TotalTipsScore - s_tipsBefore);
            int extraTip = tips * extra;
            score.TotalBaseScore += s_baseScore * extra;
            score.TotalTipsScore += extraTip;
            tip = Mathf.Clamp(tip + extraTip, 0, MaxTipShown);

            Vector3 at = (station != null ? station.transform.position : Vector3.zero) + Vector3.up * 2.8f;
            if (premium > 1)
                SpecialFx.TextAllAt(at, Lang.BothF("PREMIUM! x{0}", "MÓN CAO CẤP! x{0}", premium.ToString(CultureInfo.InvariantCulture)),
                    Special.BountyHunter);
            if (critic > 1)
                SpecialFx.TextAllAt(at + Vector3.up * (premium > 1 ? 0.55f : 0f),
                    Lang.BothF("CRITIC PLEASED! x{0}", "NHÀ PHÊ BÌNH HÀI LÒNG! x{0}", critic.ToString(CultureInfo.InvariantCulture)),
                    Special.BountyHunter);
            SpecialFx.BurstAll(at - Vector3.up * 1.1f, Special.BountyHunter);
        }

        // --- every machine ------------------------------------------------------------------------------

        private static void OnPremium(SpecialMessage message)
        {
            RoadMarks.Parse(message.Text, s_shown);
        }

        private static void OnFrame()
        {
            if (!SpecialRuntime.InLevel) return;
            try
            {
                s_marks.Update(s_shown, SpecialHud.GameMenuOpen());
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.PremiumMarks", e);
            }
        }
    }

    /// <summary>
    /// Marks on team one's order bar for a set of orders (premium, critic), each machine drawing
    /// its own with the bounty's card marks: rebuilt when a card's widget changes, dropped when
    /// its order leaves the set.
    /// </summary>
    // NEEDS: OrdersModule.CardMark, MakeMark, PlaceMark, DestroyMark, BountyWidget made internal in Orders.cs (signatures unchanged): premium and critic card marks.
    internal sealed class RoadMarks
    {
        private readonly string m_name;
        private readonly Color m_colour, m_ink;
        private readonly Func<int, string> m_tag;
        private readonly Dictionary<int, OrdersModule.CardMark> m_marks = new Dictionary<int, OrdersModule.CardMark>();
        private readonly List<int> m_gone = new List<int>();

        internal RoadMarks(string name, Color colour, Color ink, Func<int, string> tag)
        {
            m_name = name;
            m_colour = colour;
            m_ink = ink;
            m_tag = tag;
        }

        /// <summary>Marks the cards of <paramref name="shown"/> (short order ID -> number on the tag).</summary>
        internal void Update(Dictionary<int, int> shown, bool menu)
        {
            m_gone.Clear();
            foreach (int id in m_marks.Keys)
                if (!shown.ContainsKey(id)) m_gone.Add(id);
            foreach (int id in m_gone) Remove(id);
            foreach (KeyValuePair<int, int> pair in shown)
            {
                Component widget = OrdersModule.BountyWidget(TeamID.One, pair.Key);
                OrdersModule.CardMark mark;
                if (m_marks.TryGetValue(pair.Key, out mark) && (widget == null || mark.Widget != widget || mark.Front == null))
                {
                    Remove(pair.Key);
                    mark = null;
                }
                if (widget == null) continue;
                if (mark == null)
                {
                    mark = OrdersModule.MakeMark(widget, m_name, m_colour, true, m_tag(pair.Value), m_ink);
                    if (mark == null) continue; // its tiles aren't built yet: next frame
                    m_marks[pair.Key] = mark;
                }
                OrdersModule.PlaceMark(mark, menu);
            }
        }

        internal void Clear()
        {
            foreach (OrdersModule.CardMark mark in m_marks.Values) OrdersModule.DestroyMark(mark);
            m_marks.Clear();
        }

        private void Remove(int id)
        {
            OrdersModule.CardMark mark;
            if (m_marks.TryGetValue(id, out mark)) OrdersModule.DestroyMark(mark);
            m_marks.Remove(id);
        }

        /// <summary>Reads "shortId:number,..." (an empty text is an empty set) into <paramref name="into"/>.</summary>
        internal static void Parse(string text, Dictionary<int, int> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(text)) return;
            foreach (string part in text.Split(','))
            {
                string[] fields = part.Split(':');
                int id, value;
                if (fields.Length != 2 ||
                    !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) ||
                    !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    continue;
                into[id & 0xFF] = value;
            }
        }
    }

    // === Harmony patches (host) ======================================================================

    /// <summary>Premium orders are chosen as orders come in.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnOrderAdded")]
    internal static class RoadPremiumAddedPatch
    {
        private static void Postfix(TeamID _teamID, OrderID _orderID)
        {
            try
            {
                RoadPremium.OrderAdded(_teamID, _orderID);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.PremiumAdded", e);
            }
        }
    }

    /// <summary>Notes the team's tips and the recipe's base score before the game adds this delivery's.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnSuccessfulDelivery")]
    internal static class RoadDeliveryBeforePatch
    {
        private static void Prefix(ServerKitchenFlowControllerBase __instance, RecipeList.Entry _entry, ServerPlateStation _plateStation)
        {
            try
            {
                RoadPremium.BeforeDelivery(__instance, _entry, _plateStation);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.DeliveryBefore", e);
            }
        }
    }

    /// <summary>Premium and critic orders score more; Low priority, so it runs after OrdersTipPatch's specials.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "SendDeliverySuccess")]
    internal static class RoadDeliveryScorePatch
    {
        [HarmonyPriority(Priority.Low)]
        private static void Prefix(ServerKitchenFlowControllerBase __instance, TeamID _teamID, ServerPlateStation _plateStation,
            OrderID _orderID, ref int _tip)
        {
            try
            {
                RoadPremium.ScoreDelivery(__instance, _teamID, _plateStation, _orderID, ref _tip);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.DeliveryScore", e);
            }
        }
    }
}
