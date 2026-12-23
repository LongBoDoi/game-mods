using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.GUI;
using CS.GUI.ScreenUI;
using CS.GUI.TV;
using HarmonyLib;
using Recipes;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    internal static class ServingMsg
    {
        public const Msg Result = (Msg)120;     // any -> all, reliable: recipe id, stars, refunded, income, tip, fame
        public const Msg DayEnding = (Msg)121;  // host -> all, reliable: settle any open serving result before the day closes
        public const Msg PlateLock = (Msg)122;  // any -> all, reliable: plate GlobalId, slot, locked
    }

    // Serving at the checkout in a shared kitchen.
    //   - the result window stays the server's (it holds their refund choice); everyone else gets a line about it
    //   - a refund reaches the host's "no refunds" quest and milestone
    //   - the day's end settles open result windows first, so their pay lands in that day
    //   - a plate waiting at a player's checkout can't be grabbed by anyone else
    public class Serving : Module
    {
        private static readonly AccessTools.FieldRef<GUIFinalWindow, RecipeScoreData> historyRef = AccessTools.FieldRefAccess<GUIFinalWindow, RecipeScoreData>("recipeHistory");
        private static readonly AccessTools.FieldRef<GUIFinalWindow, bool> decidedRef = AccessTools.FieldRefAccess<GUIFinalWindow, bool>("decidedAboutRefunding");
        private static readonly AccessTools.FieldRef<GUIFinalWindow, bool> refundRef = AccessTools.FieldRefAccess<GUIFinalWindow, bool>("wantsToRefund");
        private static readonly AccessTools.FieldRef<TabletGUI, bool> analyzerRef = AccessTools.FieldRefAccess<TabletGUI, bool>("DishAnalyzerPerkIsActive");

        private static readonly Dictionary<int, int> locked = new Dictionary<int, int>();   // plate GlobalId -> slot serving it
        private static Container myPlate;
        private static int myPlateId;
        private static bool settle;
        internal static int ClientRefunds, DayEndings;   // for the self-check

        private static bool Live => Session.WorldReady && GameFlow.SharedWorld;

        public override void Init()
        {
            Session.On(ServingMsg.Result, OnResult);
            Session.On(ServingMsg.DayEnding, _ => { if (GameFlow.ClientWorld) { DayEndings++; settle = true; } });
            Session.On(ServingMsg.PlateLock, OnPlateLock);
            Session.PlayerLeft += p => { foreach (var id in locked.Where(kv => kv.Value == p.Slot).Select(kv => kv.Key).ToList()) locked.Remove(id); };
            Session.PlayerReady += p =>
            {
                foreach (var kv in locked) Session.SendTo(p.Slot, Wire.Begin(ServingMsg.PlateLock).Int(kv.Key).Byte((byte)kv.Value).Bool(true));
                if (myPlateId != 0) Session.SendTo(p.Slot, Wire.Begin(ServingMsg.PlateLock).Int(myPlateId).Byte((byte)Session.LocalSlot).Bool(true));
            };
            Session.WorldExited += Reset;
            Session.Ended += _ => Reset();
        }

        private static void Reset() { locked.Clear(); myPlate = null; myPlateId = 0; settle = false; }

        public override void Update()
        {
            // Outside the handler, so a client's pay still goes to the host (Flow_ClientStats skips remote applies).
            if (settle) { settle = false; Guard.Run("Serving.Settle", Settle); }
            if (myPlateId != 0 && myPlate == null) LockPlate(null);   // served (or binned): gone everywhere
        }

        // ------------------------------------------------------------------ result

        internal static void SendResult(RecipeScoreData d, bool refund)
        {
            if (!Live || d == null) return;
            float income = refund ? 0f : Mathf.RoundToInt(d.dishIncome * (SkillSystem.TryGetSkillStatic<BetterCashGrantsFromRecipes>(out var skill) ? skill.GetMultipler() : 1f));
            Session.SendAll(Wire.Begin(ServingMsg.Result).Int(d.ID).Int(d.stars).Bool(refund).Float(income).Float(refund ? 0f : d.Tip).Int(d.fameDelta));
        }

        internal static void LocalOk(GUIFinalWindow w)
        {
            if (Live && w.IsActive && decidedRef(w) && historyRef(w) != null) SendResult(historyRef(w), refundRef(w));
        }

        private static void OnResult(Reader r)
        {
            int id = r.Int(), stars = r.Int(); bool refund = r.Bool(); float income = r.Float(), tip = r.Float(); int fame = r.Int();
            var rec = TemporalSingleton<RecipesManager>.Me?.GetRecipeTemplate(id);
            string dish = rec != null ? Localization.GetId(rec) : "a dish";
            bool money = !Singleton<GameManager>.Me.GameStateHasAllFlags(GameState.Sandbox);
            string how = refund ? "refunded" : money ? $"+{income + tip:0} (tip {tip:0})" : "";
            CoopToast.Show($"{Session.NameOf(r.Origin)} served {dish}: {stars / 2f:0.#} stars, fame {(fame >= 0 ? "+" : "")}{fame}. {how}", 6f);
            if (!Session.IsHost || !refund || r.Origin == Session.LocalSlot) return;
            // The host runs the quests and keeps the save: the refund happened in the client's window, not here.
            ClientRefunds++;
            GUIKitchen.Me?.finalWindow?.OnRefund?.Invoke();
            PlayerStats.Me?.AchieveMilestone(PlayerStats.Milestones.Refund);
        }

        // ------------------------------------------------------------------ day end

        internal static void HostDayEnding()
        {
            if (!Session.IsHost || !Live) return;
            Session.SendAll(Wire.Begin(ServingMsg.DayEnding));
            settle = true;
        }

        // What the player would do: keep the money (unless they already chose), then OK.
        private static void Settle()
        {
            var w = GUIKitchen.Me?.finalWindow;
            if (w == null || !w.IsActive || historyRef(w) == null) return;
            if (!decidedRef(w)) w.DontRefund();
            Log.Info("Day is ending: closing the open serving result");
            w.OK();
        }

        // ------------------------------------------------------------------ orders on the tablet

        // An order another player's plate is already riding out with (or one that just ended) can't be picked twice.
        internal static bool MayServe(Recipe r) => !Live || r == null || (!r.duringCheckout && GameFlow.Find(r.globalId) != null);

        internal static bool AnalyzerOpen(TabletGUI t) => analyzerRef(t);

        // ------------------------------------------------------------------ plate lock

        internal static void LockPlate(Container c)
        {
            if (myPlateId != 0 && Live) Session.SendAll(Wire.Begin(ServingMsg.PlateLock).Int(myPlateId).Byte((byte)Session.LocalSlot).Bool(false));
            myPlate = c; myPlateId = c != null ? c.GlobalId : 0;
            if (myPlateId != 0 && Live) Session.SendAll(Wire.Begin(ServingMsg.PlateLock).Int(myPlateId).Byte((byte)Session.LocalSlot).Bool(true));
            if (!Live) { myPlate = null; myPlateId = 0; }
        }

        internal static void CheckoutLeft(CheckoutStand s)
        {
            // Still at the stand (it backed out of a sub-screen), or the plate is on its way out: keep it locked.
            if (myPlateId == 0 || s.isActive || (myPlate != null && myPlate.containerInCheckout)) return;
            LockPlate(null);
        }

        private static void OnPlateLock(Reader r)
        {
            int id = r.Int(), slot = r.Byte(); bool on = r.Bool();
            if (Session.IsHost) slot = r.Origin;   // the host's table goes to joiners: a client locks only for itself
            if (on) locked[id] = slot; else locked.Remove(id);
        }

        // The plate itself, or anything on it.
        internal static int LockedBy(IMovable m)
        {
            if (!Live || m == null || locked.Count == 0) return -1;
            var t = m.gameObject.transform;
            foreach (var kv in locked)
            {
                if (kv.Value == Session.LocalSlot) continue;
                var plate = Movables.Find(kv.Key);
                if (plate is Component c && c != null && t.IsChildOf(c.transform)) return kv.Value;
            }
            return -1;
        }
    }

    // ---------------------------------------------------------------------- patches

    [HarmonyPatch(typeof(GUIFinalWindow), nameof(GUIFinalWindow.OK))]
    internal static class Serve_ResultOk
    {
        static void Prefix(GUIFinalWindow __instance)
        {
            try { Serving.LocalOk(__instance); }
            catch (Exception e) { Guard.Report("Serve_ResultOk", e); }
        }
    }

    // Vanilla cancels with the TV's red cross without EndRecipe, so Flow_OrderEnded never sees it.
    [HarmonyPatch(typeof(TVUIOrderIcon), nameof(TVUIOrderIcon.CancelRecipe))]
    internal static class Serve_OrderCancelled
    {
        static void Postfix(TVUIOrderIcon __instance)
        {
            try { GameFlow.LocalOrderEnded(__instance.GetRecipe(), failed: false, scored: false, score: null); }
            catch (Exception e) { Guard.Report("Serve_OrderCancelled", e); }
        }
    }

    // The host's state decides (ServeSkipAllowed): a client's contest flag is stale either way.
    [HarmonyPatch]
    internal static class Serve_ClientSkipServe
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(TVUIDaySkipping), "SkipServePhase");
        static bool Prefix()
        {
            try
            {
                if (!GameFlow.ClientWorld || !Session.WorldReady) return true;
                GameFlow.RequestSkip(DayTimeType.Serve);
                return false;
            }
            catch (Exception e) { Guard.Report("Serve_ClientSkipServe", e); return true; }
        }
    }

    [HarmonyPatch(typeof(StandardDayFlowManager), nameof(StandardDayFlowManager.EndDay))]
    internal static class Serve_DayEnding
    {
        static void Prefix(StandardDayFlowManager __instance)
        {
            try { if (!__instance.DuringNextDayCoroutine && !Game.AssetBundles.IsLoadingAnyAssetBundle) Serving.HostDayEnding(); }
            catch (Exception e) { Guard.Report("Serve_DayEnding", e); }
        }
    }

    [HarmonyPatch(typeof(TabletGUI), nameof(TabletGUI.ChooseRecipe))]
    internal static class Serve_ChooseOrder
    {
        static bool Prefix(TabletGUI __instance, Recipe r)
        {
            try
            {
                if (Serving.MayServe(r) || Serving.AnalyzerOpen(__instance)) return true;
                CoopToast.Show("Someone else is already serving that order.", 4f);
                __instance.Back();
                return false;
            }
            catch (Exception e) { Guard.Report("Serve_ChooseOrder", e); return true; }
        }
    }

    [HarmonyPatch]
    internal static class Serve_PlateDown
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(CheckoutStand), "AddNewPlate");
        static void Postfix(Container activeContainer)
        {
            try { Serving.LockPlate(activeContainer); }
            catch (Exception e) { Guard.Report("Serve_PlateDown", e); }
        }
    }

    [HarmonyPatch(typeof(CheckoutStand), nameof(CheckoutStand.ExitCheckout))]
    internal static class Serve_CheckoutLeft
    {
        static void Postfix(CheckoutStand __instance)
        {
            try { Serving.CheckoutLeft(__instance); }
            catch (Exception e) { Guard.Report("Serve_CheckoutLeft", e); }
        }
    }

    // Same rule as MovPickPatch: only a plain click into the hand is refused.
    [HarmonyPatch]
    internal static class Serve_PlatePick
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(ActionsManager), nameof(ActionsManager.Pick),
            new[] { typeof(IMovable), typeof(OnMoveEndCallback), typeof(SpawnPoint), typeof(bool), typeof(bool) });

        static bool Prefix(IMovable movable, OnMoveEndCallback onPickEnd, SpawnPoint customWhere, ref bool __result)
        {
            if (!Session.Active || onPickEnd != null || customWhere != null) return true;
            try
            {
                int slot = Serving.LockedBy(movable);
                if (slot < 0) return true;
                CoopToast.Show($"{Session.NameOf(slot)} is serving that plate.", 3f);
                __result = false;
                return false;
            }
            catch (Exception e) { Guard.Report("Serve_PlatePick", e); return true; }
        }
    }
}
