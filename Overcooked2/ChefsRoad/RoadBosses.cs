using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using ChefSkills.Specials;
using HarmonyLib;
using OrderController;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The six boss rules (ROAD_AND_FARM_PROPOSAL.md §4.5) and the Grease fire twist, run by the
    /// host from SpecialRuntime.Tick on the round's own clock (it only runs while the round does):
    /// <list type="bullet">
    /// <item>The Rush: every 60 s new orders come x0.9 as often (OrderGapFactor, read by RoadKnobs),
    /// and the order already on its way comes sooner by the same step.</item>
    /// <item>The Inferno: a random stove catches fire every 30 s; once something has been burning
    /// for 10 s without a break, the team loses 1 Reputation (once per fire, until every fire is out).</item>
    /// <item>The Blind Critic: every third order is a critic order: x3 score if served (RoadPremium's
    /// delivery patch), -1 Reputation the first time it expires. Critic cards are marked on every bar.</item>
    /// <item>The Famine: finite crates with a low start and a refill per dish (RoadStock).</item>
    /// <item>The Split: duties swap every 45 s of the host's round clock (SplitSwapped, read by RoadKnobs).</item>
    /// <item>The Gauntlet: a new random twist every 60 s, up to 4 (ExtraTwists, read by RoadKnobs on
    /// every machine), and 50% of the target by half time or the level is lost at once (RoadFlow.ForceLoss,
    /// and the round timer is run out).</item>
    /// </list>
    /// Sync, host to every machine through SpecialNet:
    /// <list type="bullet">
    /// <item>Topic 60000 State: A = boss, B = seconds to the next boss event (-1 none), C = Rush's
    /// order-gap factor, D = halfway check (Halfway* below), E = seconds to the halfway check (-1 none),
    /// F = the Split's duties swapped (1) or not (0), I = the Gauntlet's twists, one per byte, Text = live critic orders "shortId:3,...". Sent on every
    /// change and again every 5 s, so a machine that started its level later catches up.</item>
    /// </list>
    /// Topics 60001-60099 are free for later boss messages.
    /// </summary>
    internal sealed class RoadBosses : ISpecialModule
    {
        private const ushort TopicState = 60000;
        private const float CheckSeconds = 0.5f, ResendSeconds = 5f;

        internal const int HalfwayNone = 0, HalfwayPending = 1, HalfwayPassed = 2, HalfwayFailed = 3;

        private static readonly FieldInfo RoundTimerField = AccessTools.Field(typeof(ServerRoundTimer), "m_roundTimer");
        private static readonly MethodInfo CanCatchFire = AccessTools.Method(typeof(ServerFlammable), "CanCatchFire");
        private static readonly Color CriticColour = new Color(0.62f, 0.3f, 0.95f, 1f);
        private static readonly Color TagInk = new Color(1f, 1f, 1f, 1f);

        // Twists the Gauntlet can add while the round runs. Not Silent pass (the target was set without
        // it) nor One-trick (loadouts are fixed once the skill screen closes).
        private static readonly int[] GauntletPool =
        {
            (int)Twist.RushHour, (int)Twist.ShortFuse, (int)Twist.CrowdedBoard, (int)Twist.SlowDishes, (int)Twist.HotPans,
            (int)Twist.HarshCritic, (int)Twist.NoSecondPlates, (int)Twist.DullKnives, (int)Twist.TiredLegs,
            (int)Twist.SplitDuties, (int)Twist.BlindTickets, (int)Twist.GreaseFire, (int)Twist.ShortStock,
        };

        /// <summary>Twists the Gauntlet added during this level (every machine, from the host).</summary>
        internal static readonly List<int> ExtraTwists = new List<int>();

        // Every machine: as the host last sent it.
        private static float s_rushFactor = 1f;
        private static float s_eventAt = -1f, s_halfwayAt = -1f;
        private static int s_halfway;
        private static bool s_splitSwapped;
        private static readonly Dictionary<int, int> s_criticShown = new Dictionary<int, int>();
        private static readonly RoadMarks s_marks = new RoadMarks("ChefSkillsCritic", CriticColour, TagInk,
            factor => Lang.F("CRITIC  x{0}", "PHÊ BÌNH  x{0}", factor));

        // Host.
        private static ServerKitchenFlowControllerBase s_flow;
        private static ServerPlateStation s_pass;
        private static bool s_armed, s_dirty;
        private static float s_nextCheck, s_nextSend, s_modTotal;
        private static int s_rushSteps, s_added, s_ordersSeen, s_halfwayHost;
        private static float s_nextFire = -1f, s_fireSince = -1f, s_nextEvent = -1f, s_eventIn = -1f, s_halfwayIn = -1f;
        private static bool s_fireCharged;
        private static readonly List<int> s_twists = new List<int>();
        private static readonly Dictionary<uint, int> s_critics = new Dictionary<uint, int>();

        public void Register()
        {
            SpecialRuntime.LevelStarted += Reset;
            SpecialRuntime.LevelEnded += Reset;
            SpecialRuntime.Tick += OnTick;
            SpecialRuntime.Frame += OnFrame;
            SpecialNet.Register(TopicState, OnState);
        }

        private static void Reset()
        {
            ExtraTwists.Clear();
            s_rushFactor = 1f;
            s_eventAt = s_halfwayAt = -1f;
            s_halfway = HalfwayNone;
            s_splitSwapped = false;
            s_criticShown.Clear();
            s_marks.Clear();
            s_flow = null;
            s_pass = null;
            s_armed = s_dirty = false;
            s_nextCheck = s_nextSend = s_modTotal = 0f;
            s_rushSteps = s_added = s_ordersSeen = 0;
            s_halfwayHost = HalfwayNone;
            s_nextFire = s_fireSince = s_nextEvent = s_eventIn = s_halfwayIn = -1f;
            s_fireCharged = false;
            s_twists.Clear();
            s_critics.Clear();
        }

        // --- what the HUD and the knobs read (every machine) ---------------------------------------

        /// <summary>Rush: new orders' gap x this (1 for any other level).</summary>
        internal static float OrderGapFactor()
        {
            return RoadMode.LevelActive && RoadMode.Level.boss == (int)Boss.Rush ? s_rushFactor : 1f;
        }

        /// <summary>Rush's order-gap factor now, for the HUD (1 = none yet).</summary>
        internal static float RushFactor
        {
            get { return OrderGapFactor(); }
        }

        /// <summary>Seconds to the boss's next event (Rush step, Inferno fire, Gauntlet twist, Split swap); -1 none.</summary>
        internal static float NextEventIn
        {
            get
            {
                if (!RoadMode.LevelActive) return -1f;
                return s_eventAt < 0f ? -1f : Mathf.Max(0f, s_eventAt - SpecialRuntime.Now);
            }
        }

        /// <summary>The Split: duties are swapped now (every machine, from the host's round clock).</summary>
        internal static bool SplitSwapped
        {
            get { return s_splitSwapped; }
        }

        /// <summary>Critic orders on the bar now.</summary>
        internal static int CriticCount
        {
            get { return s_criticShown.Count; }
        }

        /// <summary>The Gauntlet's halfway check: HalfwayNone, HalfwayPending, HalfwayPassed or HalfwayFailed.</summary>
        internal static int HalfwayCheck
        {
            get { return RoadMode.LevelActive ? s_halfway : HalfwayNone; }
        }

        /// <summary>Seconds to the Gauntlet's halfway check; -1 when there is none or it is done.</summary>
        internal static float HalfwayIn
        {
            get { return s_halfwayAt < 0f || HalfwayCheck != HalfwayPending ? -1f : Mathf.Max(0f, s_halfwayAt - SpecialRuntime.Now); }
        }

        /// <summary>A critic order (host: by full ID; elsewhere by the low 8 bits the bar knows).</summary>
        internal static bool IsCritic(uint orderId)
        {
            if (SpecialNet.IsServer) return s_critics.ContainsKey(orderId);
            return s_criticShown.ContainsKey((int)(orderId & 0xFF));
        }

        // --- host ------------------------------------------------------------------------------------

        /// <summary>Host: a served order's critic factor (1 if not a critic order); it stops being one.</summary>
        internal static int TakeCritic(uint orderId)
        {
            if (!s_critics.Remove(orderId)) return 1;
            Send();
            return Mathf.RoundToInt(RoadTuning.CriticScore);
        }

        /// <summary>Host: The Blind Critic makes every third order a critic order.</summary>
        internal static void OrderAdded(TeamID team, OrderID orderId)
        {
            if (!SpecialNet.IsServer || !RoadMode.LevelActive || RoadMode.Level.boss != (int)Boss.BlindCritic) return;
            if (OrdersModule.AddingDecoy || OrdersModule.IsDecoy(OrdersModule.Idx(team), orderId.m_id)) return;
            s_ordersSeen++;
            if (RoadTuning.CriticEvery <= 0 || s_ordersSeen % RoadTuning.CriticEvery != 0) return;
            s_critics[orderId.m_id] = Mathf.RoundToInt(RoadTuning.CriticScore);
            SpecialFx.TextAllAt(PassPoint(), Lang.Both("A CRITIC ORDERED!", "NHÀ PHÊ BÌNH ĐÃ GỌI MÓN!"), Special.BountyHunter);
            Send();
        }

        /// <summary>Host: a critic order ran out: the critic leaves and the team loses Reputation.</summary>
        internal static void OrderExpired(OrderID orderId)
        {
            if (!SpecialNet.IsServer || !RoadMode.LevelActive || !s_critics.Remove(orderId.m_id)) return;
            RoadFlow.AddRep(-RoadTuning.CriticRepLoss);
            SpecialFx.TextAllAt(PassPoint(), Lang.BothF("THE CRITIC LEFT! REPUTATION -{0}", "NHÀ PHÊ BÌNH BỎ ĐI! DANH TIẾNG -{0}",
                RoadTuning.CriticRepLoss.ToString(CultureInfo.InvariantCulture)), Special.GlassCannon);
            Send();
        }

        private static void OnTick(float dt)
        {
            if (!SpecialNet.IsServer || !RoadMode.LevelActive) return;
            float now = SpecialRuntime.Now;
            if (now < s_nextCheck) return;
            s_nextCheck = now + CheckSeconds;
            try
            {
                ServerTick(now);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.Bosses", e);
            }
        }

        private static void ServerTick(float now)
        {
            RoadLevel level = RoadMode.Level;
            var boss = (Boss)level.boss;
            bool fires = boss == Boss.Inferno || RoadKnobs.Has(Twist.GreaseFire);
            if (boss == Boss.None && !fires) return;
            if (s_flow == null) s_flow = Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
            if (!s_armed)
            {
                s_armed = true;
                s_dirty = true;
                s_halfwayHost = boss == Boss.Gauntlet && level.target > 0 ? HalfwayPending : HalfwayNone;
            }
            float total;
            float elapsed = Clock(out total);
            float next = -1f;

            switch (boss)
            {
                case Boss.Rush:
                {
                    int steps = (int)(elapsed / RoadTuning.RushEvery);
                    if (steps > s_rushSteps)
                    {
                        float step = Mathf.Pow(RoadTuning.RushFactor, steps - s_rushSteps);
                        s_rushSteps = steps;
                        ScaleOrderTimer(step);
                        s_dirty = true;
                        SpecialFx.TextAllAt(PassPoint(), Lang.Both("RUSH! ORDERS COME FASTER", "GIỜ CAO ĐIỂM! ĐƠN ĐẾN NHANH HƠN"), Special.Sprinter);
                    }
                    next = (s_rushSteps + 1) * RoadTuning.RushEvery;
                    break;
                }
                case Boss.Split:
                    if (RoadTuning.SplitSwapEvery > 0f)
                    {
                        int swaps = (int)(elapsed / RoadTuning.SplitSwapEvery);
                        bool swapped = (swaps & 1) == 1;
                        if (swapped != s_splitSwapped)
                        {
                            s_splitSwapped = swapped;
                            s_dirty = true;
                        }
                        next = (swaps + 1) * RoadTuning.SplitSwapEvery;
                    }
                    break;
                case Boss.BlindCritic:
                    if (RoadPremium.DropGone(s_critics)) s_dirty = true;
                    break;
                case Boss.Gauntlet:
                    while (s_added < RoadTuning.GauntletMaxTwists && elapsed >= (s_added + 1) * RoadTuning.GauntletEvery)
                        AddTwist();
                    if (s_added < RoadTuning.GauntletMaxTwists) next = (s_added + 1) * RoadTuning.GauntletEvery;
                    Halfway(level, elapsed, total);
                    break;
            }

            if (fires)
            {
                bool inferno = boss == Boss.Inferno;
                if (s_nextFire < 0f) s_nextFire = elapsed + FireGap(inferno);
                if (elapsed >= s_nextFire)
                {
                    Ignite();
                    s_nextFire = elapsed + FireGap(inferno);
                    s_dirty = true;
                }
                if (inferno)
                {
                    next = s_nextFire;
                    WatchFires(elapsed);
                }
            }

            // A new event time is a change; the countdown to it runs on each machine's own clock.
            if (!Mathf.Approximately(next, s_nextEvent)) s_dirty = true;
            s_nextEvent = next;
            s_eventIn = next < 0f ? -1f : Mathf.Max(0f, next - elapsed);
            s_halfwayIn = s_halfwayHost == HalfwayPending && total > 0f ? Mathf.Max(0f, total * RoadTuning.GauntletHalfway - elapsed) : -1f;
            if (s_dirty || now >= s_nextSend) Send();
        }

        /// <summary>Seconds of the round played (its own clock: stands still before the start and while paused); total 0 = unknown.</summary>
        private static float Clock(out float total)
        {
            total = 0f;
            ServerRoundTimer timer = s_flow != null ? s_flow.RoundTimer as ServerRoundTimer : null;
            if (timer == null || RoundTimerField == null || OrdersModule.TimerLimit == null) return SpecialRuntime.LevelTime;
            float clock = (float)RoundTimerField.GetValue(timer);
            if (timer is ServerModifiableRoundTimer)
            {
                // Counts down from a start this level sets: the highest value seen is the round's length.
                if (clock > s_modTotal) s_modTotal = clock;
                total = s_modTotal;
                return Mathf.Max(0f, total - clock);
            }
            total = (float)OrdersModule.TimerLimit.GetValue(timer);
            return clock;
        }

        /// <summary>Runs the round's clock out, so the level ends the game's own way (outro, results).</summary>
        private static bool EndRound()
        {
            ServerRoundTimer timer = s_flow != null ? s_flow.RoundTimer as ServerRoundTimer : null;
            if (timer == null || RoundTimerField == null) return false;
            if (timer is ServerModifiableRoundTimer)
            {
                RoundTimerField.SetValue(timer, 0f);
                return true;
            }
            if (OrdersModule.TimerLimit == null) return false;
            float limit = (float)OrdersModule.TimerLimit.GetValue(timer);
            if (limit <= 0f) return false;
            RoundTimerField.SetValue(timer, limit);
            return true;
        }

        private static void ScaleOrderTimer(float factor)
        {
            if (OrdersModule.ServerTimerUntilOrder == null || !OrdersModule.ServerFlowReady()) return;
            ServerOrderControllerBase controller = OrdersModule.ServerController(TeamID.One);
            if (controller == null) return;
            float timer = (float)OrdersModule.ServerTimerUntilOrder.GetValue(controller);
            if (timer > 0f) OrdersModule.ServerTimerUntilOrder.SetValue(controller, timer * factor);
        }

        private static float FireGap(bool inferno)
        {
            return inferno ? RoadTuning.InfernoFireEvery : Random.Range(RoadTuning.GreaseFireMin, RoadTuning.GreaseFireMax);
        }

        /// <summary>Sets a random stove alight: one that can burn, isn't burning and holds no Fire Marshal's pot.</summary>
        private static void Ignite()
        {
            var stoves = new List<ServerFlammable>();
            foreach (ServerCookingStation cooker in Object.FindObjectsOfType<ServerCookingStation>())
            {
                ServerFlammable flammable = cooker.GetComponent<ServerFlammable>();
                if (flammable == null || flammable.OnFire()) continue;
                // Ignite does nothing without the level's fire settings (private CanCatchFire).
                if (CanCatchFire != null && !(bool)CanCatchFire.Invoke(flammable, null)) continue;
                if (CookingModule.AnyMarshal && CookingModule.IsProtectedCooker(flammable)) continue;
                stoves.Add(flammable);
            }
            if (stoves.Count == 0) return;
            ServerFlammable stove = stoves[Random.Range(0, stoves.Count)];
            stove.Ignite();
            SpecialFx.TextAllAt(stove.transform.position + Vector3.up * 1.5f, Lang.Both("GREASE FIRE!", "CHÁY DẦU MỠ!"), Special.FireBlast);
        }

        /// <summary>The Inferno: something burning 10 s in a row costs Reputation once, until every fire is out.</summary>
        private static void WatchFires(float elapsed)
        {
            ServerFlammable burning = null;
            foreach (ServerFlammable fire in ServerFlammable.GetAllOnFire())
            {
                if (fire == null) continue;
                burning = fire;
                break;
            }
            if (burning == null)
            {
                s_fireSince = -1f;
                s_fireCharged = false;
                return;
            }
            if (s_fireSince < 0f) s_fireSince = elapsed;
            if (s_fireCharged || elapsed - s_fireSince < RoadTuning.InfernoBurnLimit) return;
            s_fireCharged = true;
            RoadFlow.AddRep(-RoadTuning.InfernoRepLoss);
            SpecialFx.TextAllAt(burning.transform.position + Vector3.up * 1.5f, Lang.BothF("FIRE TOO LONG! REPUTATION -{0}",
                "CHÁY QUÁ LÂU! DANH TIẾNG -{0}", RoadTuning.InfernoRepLoss.ToString(CultureInfo.InvariantCulture)), Special.GlassCannon);
        }

        private static void AddTwist()
        {
            s_added++;
            var pool = new List<int>();
            foreach (int twist in GauntletPool)
                if (!RoadKnobs.Has((Twist)twist)) pool.Add(twist);
            if (pool.Count == 0) return;
            s_twists.Add(pool[Random.Range(0, pool.Count)]);
            s_dirty = true;
            // The HUD names it (each machine in its own language); this only says one came.
            SpecialFx.TextAllAt(PassPoint(), Lang.Both("NEW TWIST!", "BIẾN CỐ MỚI!"), Special.GlassCannon);
        }

        private static void Halfway(RoadLevel level, float elapsed, float total)
        {
            if (s_halfwayHost != HalfwayPending || total <= 0f || elapsed < total * RoadTuning.GauntletHalfway) return;
            ServerTeamMonitor monitor = s_flow != null ? s_flow.GetMonitorForTeam(TeamID.One) : null;
            if (monitor == null) return;
            s_dirty = true;
            if (monitor.Score.GetTotalScore() >= Mathf.RoundToInt(level.target * RoadTuning.GauntletHalfway))
            {
                s_halfwayHost = HalfwayPassed;
                SpecialFx.TextAllAt(PassPoint(), Lang.Both("HALFWAY: ON TARGET!", "NỬA CHẶNG: ĐÚNG TIẾN ĐỘ!"), Special.SecondChance);
                return;
            }
            s_halfwayHost = HalfwayFailed;
            RoadFlow.ForceLoss = true;
            SpecialFx.TextAllAt(PassPoint(), Lang.Both("HALFWAY: BEHIND! LEVEL LOST", "NỬA CHẶNG: CHẬM TIẾN ĐỘ! THUA MÀN"), Special.GlassCannon);
            if (!EndRound()) Plugin.Log.LogWarning("Thử thách cuối: không tìm thấy đồng hồ của màn, màn đã thua nhưng vẫn chơi tiếp.");
        }

        private static Vector3 PassPoint()
        {
            if (s_pass == null) s_pass = Object.FindObjectOfType<ServerPlateStation>();
            return s_pass != null ? s_pass.transform.position + Vector3.up * 2.3f : Vector3.up * 2f;
        }

        private static void Send()
        {
            s_dirty = false;
            s_nextSend = SpecialRuntime.Now + ResendSeconds;
            int packed = 0;
            for (int i = 0; i < s_twists.Count && i < 4; i++) packed |= (s_twists[i] & 0xFF) << (8 * i);
            var critics = new StringBuilder();
            foreach (KeyValuePair<uint, int> pair in s_critics)
            {
                if (critics.Length > 0) critics.Append(',');
                critics.Append((pair.Key & 0xFF).ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(pair.Value.ToString(CultureInfo.InvariantCulture));
            }
            SpecialNet.SendToAll(new SpecialMessage
            {
                Topic = TopicState, A = RoadMode.Level.boss, B = s_eventIn,
                C = Mathf.Pow(RoadTuning.RushFactor, s_rushSteps), D = s_halfwayHost, E = s_halfwayIn,
                F = s_splitSwapped ? 1f : 0f,
                I = packed, Text = critics.ToString(),
            });
        }

        // --- every machine ------------------------------------------------------------------------------

        private static void OnState(SpecialMessage message)
        {
            float now = SpecialRuntime.Now;
            s_rushFactor = message.C > 0f ? message.C : 1f;
            s_eventAt = message.B < 0f ? -1f : now + message.B;
            s_halfway = Mathf.RoundToInt(message.D);
            s_halfwayAt = message.E < 0f ? -1f : now + message.E;
            s_splitSwapped = message.F > 0.5f;
            ExtraTwists.Clear();
            for (int i = 0; i < 4; i++)
            {
                int twist = (message.I >> (8 * i)) & 0xFF;
                if (twist > 0 && twist < RoadTables.TwistCount) ExtraTwists.Add(twist);
            }
            RoadMarks.Parse(message.Text, s_criticShown);
        }

        private static void OnFrame()
        {
            if (!SpecialRuntime.InLevel) return;
            try
            {
                s_marks.Update(s_criticShown, SpecialHud.GameMenuOpen());
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.CriticMarks", e);
            }
        }
    }

    // === Harmony patches (host) ======================================================================

    /// <summary>The Blind Critic counts orders as they come in.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnOrderAdded")]
    internal static class RoadCriticAddedPatch
    {
        private static void Postfix(TeamID _teamID, OrderID _orderID)
        {
            try
            {
                RoadBosses.OrderAdded(_teamID, _orderID);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.CriticAdded", e);
            }
        }
    }

    /// <summary>A critic order that runs out costs Reputation (once: it is an ordinary order after that).</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "SendOrderExpired")]
    internal static class RoadCriticExpiredPatch
    {
        private static void Prefix(OrderID _orderID)
        {
            try
            {
                RoadBosses.OrderExpired(_orderID);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.CriticExpired", e);
            }
        }
    }
}
