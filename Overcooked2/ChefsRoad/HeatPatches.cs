using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ChefSkills.Specials;
using HarmonyLib;
using OrderController;
using UnityEngine;
using Object = UnityEngine.Object;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Heat and the twists inside a level (ROAD_AND_FARM_PROPOSAL.md §3.1, §4.4; hook choices in
    /// map-hooks.md §2-4). The patches below are host-only by construction (server components,
    /// the host's score paths) except Split duties' CanInteract pair, which runs everywhere.
    /// This module keeps the knobs that are fields rather than calls in step, twice a second:
    /// <list type="bullet">
    /// <item>Host: the order controller's open-order limit (raised, never lowered) and the plate
    /// return time (the level's own time x RoadKnobs.PlateReturn, set outside any delivery so
    /// ServePatch's save/restore keeps working on top of it).</item>
    /// <item>Every machine: the order bar's table count, widened up front to the most extra orders
    /// any level can reach, so a card the host adds always finds a table.</item>
    /// </list>
    /// </summary>
    internal sealed class HeatModule : ISpecialModule
    {
        private const float ApplySeconds = 0.5f;
        internal const float BlockedTextSeconds = 3f;
        internal static readonly Color TextColour = new Color(1f, 0.45f, 0.2f);

        private static readonly FieldInfo PlateControllerField =
            AccessTools.Field(typeof(ServerKitchenFlowControllerBase), "m_plateReturnController");
        private static readonly FieldInfo PlateConfigField =
            AccessTools.Field(typeof(PlateReturnController), "m_plateReturnControllerDesc");
        private static readonly FieldInfo GuiMaxField = AccessTools.Field(typeof(RecipeFlowGUI), "m_maxOrdersAllowed");
        private static readonly FieldInfo GuiTablesField = AccessTools.Field(typeof(RecipeFlowGUI), "m_occupiedTables");

        private static float s_nextApply;
        private static ServerKitchenFlowControllerBase s_serverFlow;
        private static ClientKitchenFlowControllerBase s_clientFlow;
        private static ServerOrderControllerBase s_orders;
        private static int s_ordersBase;
        private static PlateReturnController s_plates;
        private static float s_platesBase;
        private static RecipeFlowGUI s_gui;
        private static int s_expiryTarget;
        private static readonly Dictionary<uint, float> s_textAt = new Dictionary<uint, float>();

        /// <summary>The frame each local chef last pressed use (the sink refusal only speaks right after one).</summary>
        internal static readonly Dictionary<GameObject, int> UsePressedAt = new Dictionary<GameObject, int>();

        /// <summary>Host: the score an expired order's Heat cost is a share of (Heat mode has no target: the 3-star score at this Heat).</summary>
        internal static int ExpiryTarget
        {
            get { return s_expiryTarget; }
        }

        public void Register()
        {
            SpecialRuntime.LevelStarted += OnLevelStarted;
            SpecialRuntime.LevelEnded += Reset;
            SpecialRuntime.Tick += OnTick;
        }

        private static void Reset()
        {
            // s_orders / s_plates / s_gui stay: a base read twice from the same object would compound.
            s_nextApply = 0f;
            s_serverFlow = null;
            s_clientFlow = null;
            s_expiryTarget = 0;
            s_textAt.Clear();
            UsePressedAt.Clear();
        }

        private static void OnLevelStarted()
        {
            Reset();
            try
            {
                s_expiryTarget = Target();
                Apply();
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatStart", e);
            }
        }

        private static void OnTick(float dt)
        {
            if (SpecialRuntime.Now < s_nextApply) return;
            s_nextApply = SpecialRuntime.Now + ApplySeconds;
            try
            {
                // A late snapshot (client) or a target set after LevelStarted still gets picked up.
                if (s_expiryTarget <= 0) s_expiryTarget = Target();
                Apply();
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatApply", e);
            }
        }

        private static void Apply()
        {
            if (!RoadMode.LevelActive) return;
            if (SpecialNet.IsServer)
            {
                if (s_serverFlow == null) s_serverFlow = Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
                if (s_serverFlow != null)
                {
                    ApplyOrderLimit();
                    ApplyPlateReturn();
                }
            }
            if (s_clientFlow == null) s_clientFlow = Object.FindObjectOfType<ClientKitchenFlowControllerBase>();
            if (s_clientFlow != null) WidenOrderBar();
        }

        private static void ApplyOrderLimit()
        {
            ServerTeamMonitor monitor = s_serverFlow.GetMonitorForTeam(TeamID.One);
            ServerOrderControllerBase orders = monitor != null ? monitor.OrdersController : null;
            if (orders == null || OrdersModule.ServerMaxOrders == null) return;
            if (orders != s_orders)
            {
                s_orders = orders;
                s_ordersBase = OrdersModule.ServerMax(orders);
            }
            int wanted = s_ordersBase + RoadKnobs.ExtraOrders();
            if (OrdersModule.ServerMax(orders) < wanted) OrdersModule.ServerMaxOrders.SetValue(orders, wanted);
        }

        private static void ApplyPlateReturn()
        {
            if (PlateControllerField == null || PlateConfigField == null) return;
            var plates = PlateControllerField.GetValue(s_serverFlow) as PlateReturnController;
            if (plates == null) return;
            var config = (PlateReturnController.PlateReturnControllerConfig)PlateConfigField.GetValue(plates);
            if (plates != s_plates)
            {
                s_plates = plates;
                s_platesBase = config.m_plateReturnTime;
            }
            float wanted = s_platesBase * RoadKnobs.PlateReturn();
            if (Mathf.Abs(config.m_plateReturnTime - wanted) < 0.001f) return;
            config.m_plateReturnTime = wanted;
            PlateConfigField.SetValue(plates, config);
        }

        private static void WidenOrderBar()
        {
            if (GuiMaxField == null || GuiTablesField == null || OrdersModule.ClientGui == null) return;
            ClientTeamMonitor monitor = s_clientFlow.GetMonitorForTeam(TeamID.One);
            ClientOrderControllerBase controller = monitor != null ? monitor.OrdersController : null;
            var gui = controller != null ? OrdersModule.ClientGui.GetValue(controller) as RecipeFlowGUI : null;
            if (gui == null || gui == s_gui) return;
            var tables = GuiTablesField.GetValue(gui) as bool[];
            if (tables == null) return;
            s_gui = gui;
            int wanted = (int)GuiMaxField.GetValue(gui) + RoadKnobs.MaxExtraOrders;
            if (tables.Length >= wanted) return;
            // ClaimUnoccupiedTable walks the array's length; the cards already out keep their tables.
            var wider = new bool[wanted];
            Array.Copy(tables, wider, tables.Length);
            GuiTablesField.SetValue(gui, wider);
            GuiMaxField.SetValue(gui, wanted);
        }

        private static int Target()
        {
            RoadLevel level = RoadMode.Level;
            if (!level.active) return 0;
            if (level.target > 0) return level.target;
            try
            {
                GameSession session = GameUtils.GetGameSession();
                if (session == null || session.LevelSettings == null || session.LevelSettings.SceneDirectoryVarientEntry == null) return 0;
                int stars = session.LevelSettings.SceneDirectoryVarientEntry.ThreeStarScore;
                return Mathf.RoundToInt(Mathf.Max(0, stars) * (1f + RoadTuning.TargetPerHeat * Mathf.Clamp(level.heat, 0, RoadTuning.MaxHeat)));
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>At most one "not your job" per chef every few seconds.</summary>
        internal static bool TextDue(ChefState chef)
        {
            float last;
            if (s_textAt.TryGetValue(chef.Id, out last) && SpecialRuntime.Now - last < BlockedTextSeconds) return false;
            s_textAt[chef.Id] = SpecialRuntime.Now;
            return true;
        }

        /// <summary>Host: the team's score can lose this many points without going below 0 (16-bit, unsigned on the wire).</summary>
        internal static int Affordable(TeamMonitor.TeamScoreStats score, int points)
        {
            return Mathf.Clamp(points, 0, Mathf.Max(0, score.GetTotalScore()));
        }
    }

    /// <summary>Heat, Rush hour, The Rush: new orders come sooner (never more often than every 6 s).</summary>
    [HarmonyPatch(typeof(ServerFixedTimeOrderController), "GetNextTimeBetweenOrders")]
    internal static class HeatOrderGapPatch
    {
        private static void Postfix(ref float __result)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                float factor = RoadKnobs.OrderGap();
                if (factor >= 1f) return;
                __result = Mathf.Max(Mathf.Min(RoadTuning.MinOrderGap, __result), __result * factor);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatOrderGap", e);
            }
        }
    }

    /// <summary>Heat, Short fuse: orders live less long (never under 25 s). A decoy keeps its own life.</summary>
    [HarmonyPatch(typeof(ServerFixedTimeOrderController), "GetNextOrderLifetime")]
    internal static class HeatLifetimePatch
    {
        private static void Postfix(ref float __result)
        {
            try
            {
                if (!RoadMode.LevelActive || OrdersModule.LifetimeOverride > 0f) return;
                float factor = RoadKnobs.Lifetime();
                if (factor >= 1f) return;
                __result = Mathf.Max(Mathf.Min(RoadTuning.MinLifetime, __result), __result * factor);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatLifetime", e);
            }
        }
    }

    /// <summary>Heat, Hot pans, Cast-iron pans: the time from cooked to burnt, for every pot (owner or not).</summary>
    [HarmonyPatch(typeof(ServerCookingHandler), "Cook")]
    internal static class HeatBurnPatch
    {
        private static void Prefix(ServerCookingHandler __instance, ref float _cookingDeltatTime)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                _cookingDeltatTime = HeatBurn.Scale(_cookingDeltatTime, __instance.GetCookingProgress(), __instance.AccessCookingTime);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatBurn", e);
            }
        }
    }

    /// <summary>The same for mixing bowls: the time from mixed to over-mixed.</summary>
    [HarmonyPatch(typeof(ServerMixingHandler), "Mix")]
    internal static class HeatOverMixPatch
    {
        private static void Prefix(ServerMixingHandler __instance, ref float _deltaTime)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                _deltaTime = HeatBurn.Scale(_deltaTime, __instance.GetMixingProgress(), __instance.AccessMixingTime);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatOverMix", e);
            }
        }
    }

    internal static class HeatBurn
    {
        /// <summary>The frame's progress, with the part past "done" (up to burnt at 2x) sped up by BurnSpeed.</summary>
        internal static float Scale(float delta, float progress, float doneAt)
        {
            if (delta <= 0f || doneAt <= 0f || progress >= 2f * doneAt) return delta;
            float speed = RoadKnobs.BurnSpeed();
            if (Mathf.Approximately(speed, 1f)) return delta;
            float cooking = Mathf.Clamp(doneAt - progress, 0f, delta);
            return cooking + (delta - cooking) * speed;
        }
    }

    /// <summary>
    /// Heat: an expired order costs 2% of the target per Heat more; Harsh critic doubles the cost.
    /// Low priority: after Second Chance had its say, and an order it forgave costs nothing here either.
    /// </summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "SendOrderExpired")]
    internal static class HeatExpiryPatch
    {
        [HarmonyPriority(Priority.Low)]
        private static void Prefix(ServerKitchenFlowControllerBase __instance, TeamID _teamID, OrderID _orderID)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                ServerTeamMonitor monitor = __instance.GetMonitorForTeam(_teamID);
                if (monitor == null || monitor.Score == null) return;
                TeamMonitor.TeamScoreStats score = monitor.Score;
                if (OrdersModule.ExpiryActive && score.TotalTimeExpireDeductions == OrdersModule.ExpiryDeductions) return;
                int extra = HeatModule.Affordable(score, RoadKnobs.ExpiryExtra(HeatModule.ExpiryTarget));
                if (extra > 0) score.TotalTimeExpireDeductions += extra;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatExpiry", e);
            }
        }
    }

    /// <summary>Silent pass: no tips at all. Herbs boost: tips +5%. Before every tip special multiplies it.</summary>
    [HarmonyPatch(typeof(KitchenFlowControllerBase), "CalculateTip")]
    internal static class HeatTipPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                float factor = RoadKnobs.TipFactor();
                if (!Mathf.Approximately(factor, 1f)) __result = Mathf.Max(0, Mathf.RoundToInt(__result * factor));
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatTip", e);
            }
        }
    }

    /// <summary>No second plates: a wrong dish at the pass costs points (the score goes out with the failed delivery).</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "SendDeliveryFailed")]
    internal static class HeatWrongDishPatch
    {
        private static void Prefix(ServerKitchenFlowControllerBase __instance, TeamID _teamID, ServerPlateStation _plateStation)
        {
            try
            {
                if (!RoadMode.LevelActive) return;
                int penalty = RoadKnobs.WrongDishPenalty();
                if (penalty <= 0) return;
                ServerTeamMonitor monitor = __instance.GetMonitorForTeam(_teamID);
                if (monitor == null || monitor.Score == null) return;
                penalty = HeatModule.Affordable(monitor.Score, penalty);
                if (penalty <= 0) return;
                monitor.Score.TotalTimeExpireDeductions += penalty;
                if (_plateStation != null)
                    SpecialFx.TextAllAt(_plateStation.transform.position + Vector3.up * 1.7f,
                        Lang.BothF("WRONG DISH  -{0}", "SAI MÓN  -{0}", penalty.ToString(CultureInfo.InvariantCulture)), Special.ComboKeeper);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatWrongDish", e);
            }
        }
    }

    /// <summary>Split duties: the barred chef can't use sinks (host, for authority).</summary>
    [HarmonyPatch(typeof(ServerInteractable), "CanInteract")]
    internal static class HeatServerSinkPatch
    {
        private static void Postfix(ServerInteractable __instance, GameObject _interacter, ref bool __result)
        {
            if (!__result || !RoadMode.LevelActive || _interacter == null) return;
            try
            {
                if (RoadKnobs.BlockSinks(_interacter) && __instance.GetComponent<WashingStation>() != null) __result = false;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatServerSink", e);
            }
        }
    }

    /// <summary>The same on the player's own machine, so the chef doesn't even start (and says why).</summary>
    [HarmonyPatch(typeof(ClientInteractable), "CanInteract")]
    internal static class HeatClientSinkPatch
    {
        private static void Postfix(ClientInteractable __instance, GameObject _interacter, ref bool __result)
        {
            if (!__result || !RoadMode.LevelActive || _interacter == null) return;
            try
            {
                if (!RoadKnobs.BlockSinks(_interacter) || __instance.GetComponent<WashingStation>() == null) return;
                __result = false;
                // This runs in every frame's nearby scan: speak only on the scan right after a use press.
                int pressed;
                if (!HeatModule.UsePressedAt.TryGetValue(_interacter, out pressed) || Time.frameCount - pressed > 1) return;
                ChefState chef = SpecialRuntime.StateOf(_interacter);
                if (chef != null && chef.Local && chef.Chef != null && HeatModule.TextDue(chef))
                    SpecialFx.Text(chef.Chef, Lang.T("NOT YOUR JOB", "KHÔNG PHẢI VIỆC CỦA BẠN"), HeatModule.TextColour);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatClientSink", e);
            }
        }
    }

    /// <summary>A local chef's use press (Update_Interact runs after this frame's scan, so the next scan sees it).</summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "Update_Interact")]
    internal static class HeatUsePressPatch
    {
        private static readonly FieldInfo ControlsField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_controls");

        private static void Prefix(ClientPlayerControlsImpl_Default __instance, bool justPressed)
        {
            if (!justPressed || !RoadMode.LevelActive || ControlsField == null) return;
            try
            {
                // The scan asks CanInteract with PlayerControls' own GameObject.
                var controls = ControlsField.GetValue(__instance) as PlayerControls;
                if (controls != null) HeatModule.UsePressedAt[controls.gameObject] = Time.frameCount;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatUsePress", e);
            }
        }
    }

    /// <summary>
    /// Split duties: the barred chef can't hand a dish in at the pass. Host only (placement is the
    /// host's), so the word goes to every machine. First, so no other placement patch acts on a
    /// placement that won't happen.
    /// </summary>
    [HarmonyPatch(typeof(PlayerControlsHelper), "PlaceHeldItem_Server")]
    internal static class HeatPassPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(PlayerControls _control, GameObject _target)
        {
            try
            {
                if (_control == null || _target == null || !RoadMode.LevelActive) return true;
                if (_target.GetComponentInParent<ServerPlateStation>() == null || !RoadKnobs.BlockPass(_control.gameObject)) return true;
                ChefState chef = SpecialRuntime.StateOf(_control.gameObject);
                if (chef != null && chef.Chef != null && HeatModule.TextDue(chef))
                    SpecialFx.TextAll(chef.Chef, Lang.Both("NOT YOUR JOB", "KHÔNG PHẢI VIỆC CỦA BẠN"), HeatModule.TextColour);
                return false;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.HeatPass", e);
                return true;
            }
        }
    }
}
