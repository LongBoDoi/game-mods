using System;
using System.Collections.Generic;
using System.Reflection;
using ChefSkills.Specials;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Finite crates (ROAD_AND_FARM_PROPOSAL.md §5.7): the Short stock twist and The Famine.
    /// While RoadKnobs.Has(ShortStock) (the Famine's fixed twist, or one the Gauntlet added), every
    /// ingredient crate starts with <c>RoadLevel.stock</c> items (0 = the default: 5 at the Famine,
    /// 10 otherwise), and an empty crate refuses pickups. Every dish served puts 2 back: in a random
    /// crate at the Famine (its rule), in the emptiest one otherwise (a plain twist must stay winnable).
    /// <para>The host counts (HandlePickup postfix) and refuses (ServerPickupItemSpawner.CanHandlePickup
    /// prefix). Every machine refuses too from the synced counts (ClientPickupItemSpawner.CanHandlePickup,
    /// asked in each frame's nearby scan), and shows "OUT!" over the crate when one of its own chefs
    /// presses pick up, empty-handed, with nothing to pick up but an empty crate the scan refused.</para>
    /// Sync, host to every machine through SpecialNet (crates by network entity ID, the same everywhere):
    /// <list type="bullet">
    /// <item>Topic 60200 Stock: Chef = the crate's entity ID, I = items left. One message per crate that
    /// changed, and every crate again every 5 s for a machine that started its level later.</item>
    /// </list>
    /// Topics 60201-60299 are free for later stock messages.
    /// </summary>
    internal sealed class RoadStock : ISpecialModule
    {
        private const ushort TopicStock = 60200;
        private const float ResendSeconds = 5f, OutTextSeconds = 1.5f;
        private static readonly Color OutColour = new Color(1f, 0.45f, 0.2f, 1f);

        // Every machine: items left per crate (the host's own, or as it last sent them).
        private static readonly Dictionary<uint, int> s_stock = new Dictionary<uint, int>();
        private static readonly Dictionary<int, uint> s_idOf = new Dictionary<int, uint>();
        private static readonly Dictionary<uint, float> s_outAt = new Dictionary<uint, float>();
        // Every machine: per carrier, the frame and the nearest empty crate its last scan refused.
        private static readonly Dictionary<GameObject, KeyValuePair<int, GameObject>> s_refused = new Dictionary<GameObject, KeyValuePair<int, GameObject>>();

        // Host.
        private static readonly Dictionary<uint, ServerPickupItemSpawner> s_crates = new Dictionary<uint, ServerPickupItemSpawner>();
        private static bool s_started;
        private static float s_nextSend;

        public void Register()
        {
            SpecialRuntime.LevelStarted += Reset;
            SpecialRuntime.LevelEnded += Reset;
            SpecialRuntime.Tick += OnTick;
            SpecialNet.Register(TopicStock, OnStock);
        }

        private static void Reset()
        {
            s_stock.Clear();
            s_idOf.Clear();
            s_outAt.Clear();
            s_crates.Clear();
            s_started = false;
            s_nextSend = 0f;
            s_refused.Clear();
        }

        /// <summary>Crates are finite in the level being played.</summary>
        internal static bool Active
        {
            get { return RoadMode.LevelActive && RoadKnobs.Has(Twist.ShortStock); }
        }

        /// <summary>Items left in this crate; false when it isn't counted (not finite, not known yet).</summary>
        internal static bool Left(GameObject crate, out int left)
        {
            left = 0;
            return crate != null && s_stock.Count > 0 && s_stock.TryGetValue(IdOf(crate), out left);
        }

        private static uint IdOf(GameObject crate)
        {
            int key = crate.GetInstanceID();
            uint id;
            if (!s_idOf.TryGetValue(key, out id))
            {
                id = SkillManager.EntityId(crate);
                // Not cached until the registry knows it (a crate can be asked before its entity is set up).
                if (id != 0) s_idOf[key] = id;
            }
            return id;
        }

        private static int StartStock()
        {
            RoadLevel level = RoadMode.Level;
            if (level.stock > 0) return level.stock;
            return level.boss == (int)Boss.Famine ? RoadTuning.FamineStock : RoadTuning.ShortStockBase;
        }

        // --- host ------------------------------------------------------------------------------------

        private static void OnTick(float dt)
        {
            if (!SpecialNet.IsServer || !Active) return;
            try
            {
                if (!s_started)
                {
                    // Also mid-level, when the Gauntlet brings Short stock in.
                    s_started = true;
                    int start = StartStock();
                    foreach (ServerPickupItemSpawner crate in Object.FindObjectsOfType<ServerPickupItemSpawner>())
                    {
                        uint id = IdOf(crate.gameObject);
                        if (id == 0 || s_crates.ContainsKey(id)) continue;
                        s_crates[id] = crate;
                        s_stock[id] = start;
                    }
                    s_nextSend = 0f;
                }
                if (SpecialRuntime.Now < s_nextSend) return;
                s_nextSend = SpecialRuntime.Now + ResendSeconds;
                foreach (KeyValuePair<uint, int> pair in s_stock) Send(pair.Key, pair.Value);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockTick", e);
            }
        }

        /// <summary>Host: an item left this crate.</summary>
        internal static void Taken(ServerPickupItemSpawner crate)
        {
            if (!SpecialNet.IsServer || !Active || crate == null) return;
            uint id = IdOf(crate.gameObject);
            int left;
            if (id == 0 || !s_stock.TryGetValue(id, out left)) return;
            s_stock[id] = Mathf.Max(0, left - 1);
            Send(id, s_stock[id]);
        }

        /// <summary>Host: a dish was served: 2 items back, in a random crate (Famine) or the emptiest one.</summary>
        internal static void Served()
        {
            if (!SpecialNet.IsServer || !Active || s_stock.Count == 0) return;
            var ids = new List<uint>(s_stock.Keys);
            uint pick;
            if (RoadMode.Level.boss == (int)Boss.Famine)
                pick = ids[Random.Range(0, ids.Count)];
            else
            {
                int lowest = int.MaxValue;
                var emptiest = new List<uint>();
                foreach (uint id in ids)
                {
                    int left = s_stock[id];
                    if (left < lowest)
                    {
                        lowest = left;
                        emptiest.Clear();
                    }
                    if (left == lowest) emptiest.Add(id);
                }
                pick = emptiest[Random.Range(0, emptiest.Count)];
            }
            s_stock[pick] += RoadTuning.FamineRefill;
            Send(pick, s_stock[pick]);
            ServerPickupItemSpawner crate;
            if (s_crates.TryGetValue(pick, out crate) && crate != null)
                SpecialFx.TextAllAt(crate.transform.position + Vector3.up * 1.6f,
                    Lang.BothF("+{0} STOCK", "+{0} HÀNG", RoadTuning.FamineRefill.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    Special.Quartermaster);
        }

        private static void Send(uint id, int left)
        {
            SpecialNet.SendToAll(new SpecialMessage { Topic = TopicStock, Chef = id, I = left });
        }

        // --- every machine ------------------------------------------------------------------------------

        private static void OnStock(SpecialMessage message)
        {
            if (message.Chef != 0) s_stock[message.Chef] = Mathf.Max(0, message.I);
        }

        /// <summary>Every machine: the nearby scan refused this empty crate to this carrier (keeps the nearest per frame).</summary>
        internal static void Refused(ICarrier carrier, GameObject crate)
        {
            var at = carrier as Component;
            if (at == null) return;
            // By the chef: the scan and Update_Carry hold different ICarrier objects (client and, on the host, server carrier).
            GameObject chef = at.gameObject;
            KeyValuePair<int, GameObject> last;
            if (s_refused.TryGetValue(chef, out last) && last.Key == Time.frameCount && last.Value != null
                && (last.Value.transform.position - at.transform.position).sqrMagnitude
                   <= (crate.transform.position - at.transform.position).sqrMagnitude) return;
            s_refused[chef] = new KeyValuePair<int, GameObject>(Time.frameCount, crate);
        }

        /// <summary>Every machine: a chef pressed pick up with empty hands and nothing to pick up; OUT! if an empty crate was why.</summary>
        internal static void PressedEmpty(GameObject chef)
        {
            KeyValuePair<int, GameObject> last;
            if (chef != null && s_refused.TryGetValue(chef, out last) && last.Value != null && Time.frameCount - last.Key <= 1) ShowOut(last.Value);
        }

        private static void ShowOut(GameObject crate)
        {
            uint id = IdOf(crate);
            float until;
            if (s_outAt.TryGetValue(id, out until) && Time.unscaledTime < until) return;
            s_outAt[id] = Time.unscaledTime + OutTextSeconds;
            SpecialFx.Text(crate.transform.position + Vector3.up * 1.6f, Lang.T("OUT!", "HẾT HÀNG!"), OutColour);
        }
    }

    // === Harmony patches =============================================================================

    /// <summary>Host: an empty crate gives nothing (before HandlePickup, so its postfixes never see a pickup).</summary>
    [HarmonyPatch(typeof(ServerPickupItemSpawner), "CanHandlePickup")]
    internal static class RoadStockServerCanPatch
    {
        private static bool Prefix(ServerPickupItemSpawner __instance, ref bool __result)
        {
            try
            {
                int left;
                if (!RoadStock.Active || !RoadStock.Left(__instance.gameObject, out left) || left > 0) return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockServerCan", e);
                return true;
            }
        }
    }

    /// <summary>Every machine: an empty crate isn't offered (the scan remembers it for OUT!).</summary>
    [HarmonyPatch(typeof(ClientPickupItemSpawner), "CanHandlePickup")]
    internal static class RoadStockClientCanPatch
    {
        private static bool Prefix(ClientPickupItemSpawner __instance, ICarrier _carrier, ref bool __result)
        {
            try
            {
                int left;
                if (!RoadStock.Active || !RoadStock.Left(__instance.gameObject, out left) || left > 0) return true;
                RoadStock.Refused(_carrier, __instance.gameObject);
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockClientCan", e);
                return true;
            }
        }
    }

    /// <summary>Host: counts the item out of the crate.</summary>
    [HarmonyPatch(typeof(ServerPickupItemSpawner), "HandlePickup")]
    internal static class RoadStockTakenPatch
    {
        private static void Postfix(ServerPickupItemSpawner __instance)
        {
            try
            {
                RoadStock.Taken(__instance);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockTaken", e);
            }
        }
    }

    /// <summary>Host: each dish served refills a crate.</summary>
    [HarmonyPatch(typeof(ServerKitchenFlowControllerBase), "OnSuccessfulDelivery")]
    internal static class RoadStockServedPatch
    {
        private static void Postfix()
        {
            try
            {
                RoadStock.Served();
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockServed", e);
            }
        }
    }

    /// <summary>
    /// Every machine: a local chef's pick-up press. The scan that runs just before (UpdateNearbyObjects)
    /// already dropped the empty crate, so the press finds nothing; OUT! if that crate was the reason.
    /// </summary>
    [HarmonyPatch(typeof(ClientPlayerControlsImpl_Default), "Update_Carry")]
    internal static class RoadStockCarryPatch
    {
        private static readonly FieldInfo ControlsField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_controls");
        private static readonly FieldInfo CarrierField = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_iCarrier");

        private static void Prefix(ClientPlayerControlsImpl_Default __instance)
        {
            if (!RoadStock.Active || ControlsField == null || CarrierField == null) return;
            try
            {
                var controls = ControlsField.GetValue(__instance) as PlayerControls;
                var carrier = CarrierField.GetValue(__instance) as ICarrier;
                if (controls == null || carrier == null || carrier.InspectCarriedItem() != null) return;
                if (controls.CurrentInteractionObjects.m_iHandlePickup != null) return;
                // HasUnclaimedPressEvent, not JustPressed: JustPressed claims the press and the game's own Update_Carry would lose it.
                if (controls.ControlScheme.m_pickupButton.HasUnclaimedPressEvent()) RoadStock.PressedEmpty(controls.gameObject);
            }
            catch (Exception e)
            {
                SpecialRuntime.Fail("Road.StockCarry", e);
            }
        }
    }
}
