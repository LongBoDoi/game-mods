using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.GUI;
using CS.GUI.TV;
using HarmonyLib;
using Newtonsoft.Json;
using Recipes;
using Recipes.Scoring;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    internal static class FlowMsg
    {
        public const Msg OrderStart = (Msg)110;     // any -> all, reliable: recipe id, RecipeSave json
        public const Msg OrderEnd = (Msg)111;       // any -> all, reliable: globalId, failed, RecipeHistory json ("" = none)
        public const Msg OrderCheckout = (Msg)112;  // any -> all, reliable: globalId (a plate is on its way out)
        public const Msg Clock = (Msg)113;          // host -> all, unreliable 2/s: day time, phase, speed, order timers
        public const Msg Stats = (Msg)114;          // host -> all, reliable on change: cash, fame, levels, CP, day
        public const Msg StatDelta = (Msg)115;      // client -> host, reliable: kind, value, type
        public const Msg SkipPhase = (Msg)116;      // client -> host, reliable: phase the client wants to skip
        public const Msg DaySummary = (Msg)117;     // host -> all, reliable: DayHistory json (this day, previous), contest result (DayEnd.cs)
        public const Msg DayStart = (Msg)118;       // host -> all, reliable: a new day began
        public const Msg Recipe = (Msg)119;         // any -> all, reliable: 0 unlocked / 1 upgraded, recipe id
    }

    // Shared restaurant flow. The host runs orders, the clock, money and the day cycle; clients only mirror them.
    //   - no world pause in a session (menus open, time keeps running)
    //   - orders: whoever starts or ends one tells everyone, keyed by Recipe.globalId
    //   - serving on a client: the client scores its own plate, then tells the host the result
    //   - money/fame/CP changes on a client go to the host; the host sends absolute stats back
    public class GameFlow : Module
    {
        private enum Stat : byte { Cash, Fame, CookingPoints, Experience, FameLevel }

        internal static int Applying;       // applying a remote order/time change: don't echo it
        internal static int ApplyingStats;  // applying host stats or a client's stat change
        internal static int Upgrading;      // inside a recipe upgrade: its own unlock is not sent, its order swap is

        private static readonly List<Recipe> pendingStarts = new List<Recipe>();
        private static readonly Queue<Action> hostLater = new Queue<Action>();
        private static readonly Dictionary<int, int> riding = new Dictionary<int, int>();   // order globalId -> slot whose plate carries it
        private static int tick;
        private static bool statsDirty = true;
        private static float sCash; private static int sFame, sLevel, sExp, sExpLevel, sCp, sDay;

        private static readonly MethodInfo pausedSetter = AccessTools.PropertySetter(typeof(GameManager), nameof(GameManager.Paused));
        private static readonly MethodInfo dayGetter = AccessTools.PropertyGetter(typeof(StandardTimeManager), "Day");
        private static readonly MethodInfo daySetter = AccessTools.PropertySetter(typeof(StandardTimeManager), "Day");
        private static readonly MethodInfo updateEvents = AccessTools.Method(typeof(TimeManager), "UpdateEvents", new[] { typeof(TimeSpan) });
        private static readonly MethodInfo endOfDayPose = AccessTools.Method(typeof(DayFlowManager), "ProcessPlayerMovableAtEndOfDay");
        private static readonly AccessTools.FieldRef<PlayerStats, int> dayNumRef = AccessTools.FieldRefAccess<PlayerStats, int>("dayNum");

        // A client playing the host's kitchen: host-only systems are off here.
        internal static bool ClientWorld => Session.IsClient && Snapshot.InCoopWorld;
        // In the shared kitchen (a client's own game during a session is not): time never stops here.
        internal static bool SharedWorld => ClientWorld || (Session.IsHost && Session.WorldReady);
        private static bool Live => Session.WorldReady && SharedWorld;
        private static RecipesManager RM => TemporalSingleton<RecipesManager>.Me;

        public override void Init()
        {
            Session.On(FlowMsg.OrderStart, OnOrderStart);
            Session.On(FlowMsg.OrderEnd, OnOrderEnd);
            Session.On(FlowMsg.OrderCheckout, OnOrderCheckout);
            Session.On(FlowMsg.Clock, OnClock);
            Session.On(FlowMsg.Stats, OnStats);
            Session.On(FlowMsg.StatDelta, OnStatDelta);
            Session.On(FlowMsg.SkipPhase, OnSkipPhase);
            Session.On(FlowMsg.DaySummary, OnDaySummary);
            Session.On(FlowMsg.DayStart, OnDayStart);
            Session.On(FlowMsg.Recipe, OnRecipe);
            Session.NetTick += () => Guard.Run("GameFlow.Tick", Tick);
            Session.PlayerReady += _ => statsDirty = true;
            Session.WorldEntered += () => { pendingStarts.Clear(); riding.Clear(); statsDirty = true; tick = 0; };
            Session.PlayerLeft += p => Guard.Run("GameFlow.PlayerLeft", () => FreeRides(p.Slot));
            Session.Ended += _ =>
            {
                pendingStarts.Clear(); hostLater.Clear();
                if (!GameManager.Paused || Time.timeScale == 0f) return;
                // A window opened during the session is still up: freeze time as single player does, unless this kitchen is going away.
                var gm = Singleton<GameManager>.Me;
                if (GameManager.DuringGame && !Snapshot.InCoopWorld && gm != null) gm.PauseTime();
                else SetPaused(false);
            };
        }

        public override void Update()
        {
            // Client requests that make the host broadcast run here, outside the handler's echo guard.
            while (hostLater.Count > 0) Guard.Run("GameFlow.HostRequest", hostLater.Dequeue());
        }

        public override void LateUpdate()
        {
            if (pendingStarts.Count == 0) return;
            // Sent a frame late so modifiers applied right after StartRecipe (critic, events) are included.
            var rm = RM;
            foreach (var r in pendingStarts)
            {
                if (!Live || rm == null || r == null || !rm.currentRecipes.Contains(r)) continue;
                var save = new RecipeSave().Set(r);
#pragma warning disable CS0618 // StartRecipe(int) and GetRecipeTemplate match on Id
                Session.SendAll(Wire.Begin(FlowMsg.OrderStart).Int(r.Id)
                    .Str(JsonConvert.SerializeObject(save, SaveUtility.JsonSerializerSettings)));
#pragma warning restore CS0618
            }
            pendingStarts.Clear();
        }

        internal static void SetPaused(bool paused)
        {
            if (GameManager.Paused != paused) pausedSetter?.Invoke(null, new object[] { paused });
        }

        // ------------------------------------------------------------------ host -> clients

        private static void Tick()
        {
            if (!Session.IsHost) return;
            SendStatsIfChanged();
            if (++tick % 10 == 0) SendClock();
        }

        private static void SendStatsIfChanged()
        {
            var ps = PlayerStats.Me;
            int day = dayNumRef(ps);
            if (!statsDirty && ps.Cash == sCash && ps.fame == sFame && ps.fameLevel == sLevel && ps.experience == sExp
                && ps.expLevel == sExpLevel && ps.cookingPoints == sCp && day == sDay) return;
            statsDirty = false;
            sCash = ps.Cash; sFame = ps.fame; sLevel = ps.fameLevel; sExp = ps.experience; sExpLevel = ps.expLevel; sCp = ps.cookingPoints; sDay = day;
            Session.SendAll(Wire.Begin(FlowMsg.Stats).Float(sCash).Int(sFame).Int(sLevel).Int(sExp).Int(sExpLevel).Int(sCp).Int(sDay));
        }

        private static void SendClock()
        {
            var st = Game.CurrentClassicGameService?.StandardTime;
            var rm = RM;
            if (st == null || rm == null || dayGetter == null) return;
            var day = (DateTime)dayGetter.Invoke(st, null);
            var w = Wire.Begin(FlowMsg.Clock).Long(day.TimeOfDay.Ticks).Byte((byte)st.currentDayTime).Bool(st.timeRunning)
                .Float(Game.KitchenServices.Stands.SimTickTimeMod).Float(rm.ServeTime);
            int n = Math.Min(rm.currentRecipes.Count, 50);
            w.Byte((byte)n);
            for (int i = 0; i < n; i++)
            {
                var r = rm.currentRecipes[i];
                w.Int(r.globalId).Float(r.currentTime).Float(r.EstimatedTimeRAW).Byte((byte)r.timeStage);
            }
            Session.SendAll(w, reliable: false);
        }

        private static void OnClock(Reader r)
        {
            if (!ClientWorld) return;
            long ticks = r.Long(); var phase = (DayTimeType)r.Byte(); bool running = r.Bool();
            float speed = r.Float(), serveTime = r.Float();
            var gm = Singleton<GameManager>.Me;
            var st = Game.CurrentClassicGameService?.StandardTime;
            var rm = RM;
            if (gm == null || st == null || rm == null) return;

            Applying++;
            try
            {
                if (Game.KitchenServices.Stands.SimTickTimeMod != speed) Game.KitchenServices.Stands.SetTimeMultiplier(speed);
                rm.LoadServeTime(serveTime);
                if (!gm.GameStateHasAllFlags(GameState.Sandbox) && daySetter != null && updateEvents != null)
                {
                    var ts = new TimeSpan(ticks);
                    daySetter.Invoke(st, new object[] { DateTime.Today.Add(ts) });
                    st.currentDayTime = phase;
                    st.timeRunning = running;
                    updateEvents.Invoke(st, new object[] { ts });   // clock UI, microwaves and other minute listeners
                    TVUI.ToggleOptionToSkipTime();
                }
                int n = r.Byte();
                for (int i = 0; i < n; i++)
                {
                    int gid = r.Int(); float cur = r.Float(), est = r.Float(); var stage = (RecipeTimeStage)r.Byte();
                    var rec = Find(gid);
                    if (rec == null) continue;
                    rec.currentTime = cur;
                    rec.EstimatedTimeRAW = est;
                    if (rec.timeStage == stage) continue;
                    rec.timeStage = stage;
                    if (stage == RecipeTimeStage.NEAR_END) Notify(NotificationType.NearEndOrder, rec);
                    else if (stage == RecipeTimeStage.OVERTIME) Notify(NotificationType.OvertimeOrder, rec);
                }
            }
            finally { Applying--; }
        }

        private static void OnStats(Reader r)
        {
            if (!ClientWorld) return;
            float cash = r.Float(); int fame = r.Int(), level = r.Int(), exp = r.Int(), expLevel = r.Int(), cp = r.Int(), day = r.Int();
            var ps = PlayerStats.Me;
            ApplyingStats++;
            try
            {
                float old = ps.Cash;
                if (old != cash)
                {
                    ps.ForceSetCash(cash);
                    if (GUIKitchen.Me != null && GUIKitchen.Me.money != null) GUIKitchen.Me.money.Change(old, cash);
                }
                ps.fame = fame;
                if (ps.fameLevel != level) ps.ChangeFameLevel(global::Constants.Me.GetFameLevelInfo(level), notify: false);
                ps.experience = exp;
                ps.expLevel = expLevel;
                if (ps.cookingPoints != cp) ps.AddCookingPoints(cp - ps.cookingPoints);   // fires CookingPointsChanged for the UI
                dayNumRef(ps) = day;
            }
            finally { ApplyingStats--; }
        }

        // ------------------------------------------------------------------ orders

        internal static Recipe Find(int globalId) => RM?.currentRecipes.FirstOrDefault(x => x != null && x.globalId == globalId);

        private static void Notify(NotificationType type, Recipe r)
        {
            if (GUIKitchen.Me != null && GUIKitchen.Me.notifications != null) GUIKitchen.Me.notifications.Notify(type, r);
        }

        // A recipe bought or upgraded in one game is bought everywhere, with the ingredients it unlocks in the shop and fridges.
        // shortcut: ingredients unlocked without a recipe (Cooking School, DLC modes) are not sent; patch ProductsManager.UnlockProduct if co-op goes there.
        internal static void LocalRecipe(byte kind, Recipe r)
        {
            if (Applying > 0 || Upgrading > 0 || !Live || r == null || Session.ApplyingRemote) return;
#pragma warning disable CS0618 // GetRecipeTemplate matches on Id
            Session.SendAll(Wire.Begin(FlowMsg.Recipe).Byte(kind).Int(r.Id));
#pragma warning restore CS0618
        }

        private static void OnRecipe(Reader r)
        {
            byte kind = r.Byte();
            int id = r.Int();
            var rm = RM;
            var rec = rm?.GetRecipeTemplate(id);
            if (rec == null) { Log.Warn($"Recipe {id} to unlock is unknown here"); return; }
            if (kind == 1 && Session.IsHost)
            {
                // The host owns orders: its replay ends and restarts the open ones for everyone (clients keep theirs).
                hostLater.Enqueue(() =>
                {
                    Upgrading++;
                    try { RM?.UpgradeRecipe(rec, payCP: false, notifyProducts: true, notifyRecipe: false); }
                    finally { Upgrading--; }
                });
                return;
            }
            Applying++;
            try
            {
                if (kind == 0) rm.UnlockRecipe(rec, payCP: false, notifyProducts: true);
                else rm.UpgradeRecipe(rec, payCP: false, notifyProducts: true, notifyRecipe: false);
            }
            finally { Applying--; }
        }

        internal static void LocalOrderStarted(Recipe r)
        {
            if (r != null && Live && Applying == 0) pendingStarts.Add(r);
        }

        internal static void LocalOrderEnded(Recipe recipe, bool failed, bool scored, RecipeScoreData score)
        {
            if (recipe == null || !Live || Applying > 0) return;
            string hist = "";
            // Every game keeps the restaurant's history (computer stats, quests), failed orders included, as EndRecipe does.
            // An upgrade's swap is not a served dish.
            if (Upgrading == 0 && scored && score != null)
                hist = JsonConvert.SerializeObject(score.GetRecipeHistory(), SaveUtility.JsonSerializerSettings);
            Session.SendAll(Wire.Begin(FlowMsg.OrderEnd).Int(recipe.globalId).Bool(failed).Str(hist));
        }

        private static void OnOrderStart(Reader r)
        {
            int id = r.Int();
            var save = JsonConvert.DeserializeObject<RecipeSave>(r.Str(), NetSaveBinder.JsonSettings);
            var rm = RM;
            if (rm == null || save == null || Find(save.globalId) != null) return;
            Applying++;
            try
            {
                var inst = rm.StartRecipe(id, -1f, shouldNotify: true);
                if (inst == null) { Log.Warn($"Order for unknown recipe {id} ignored"); return; }
                inst.ApplySavePack(save);   // the starter's globalId, timer and modifiers
            }
            finally { Applying--; }
        }

        private static void OnOrderEnd(Reader r)
        {
            int gid = r.Int(); bool failed = r.Bool(); string hist = r.Str();
            var rm = RM;
            var rec = Find(gid);
            if (rm == null || rec == null) return;   // already ended here: an order ends once
            Applying++;
            try
            {
                if (failed) Notify(NotificationType.CancelledOrder, rec);
                rm.currentRecipes.Remove(rec);
                TVUI.RemoveOrder(rec);
                GUINotificationsPanel.Me?.CheckForOvertime(rec);
                rec.timeStage = RecipeTimeStage.ENDED;
                riding.Remove(gid);
                if (hist.Length > 0) RecordServe(rec, hist);
            }
            finally { Applying--; }
        }

        // Only the game that ended the order added it to its history; the host also runs the quests for a client's dish.
        private static void RecordServe(Recipe rec, string json)
        {
            var h = JsonConvert.DeserializeObject<RecipeHistory>(json, NetSaveBinder.JsonSettings);
            if (h == null) return;
            PlayerStats.Me.recipesHistory.Add(h);
            if (SkillSystem.TryGetSkillStatic<BetterFameOnStrike>(out var strike)) strike.ReportEndRecipe(h.stars);
            if (!Session.IsHost || h.failed) return;
            var d = new RecipeScoreData(rec)
            {
                stars = h.stars, dayNum = h.dayNum, fameDelta = h.fameDelta, expDelta = h.expDelta, time = h.time,
                dishIncome = h.dishIncome, profit = h.profit, finalScore = h.finalScore, serveTime = h.serveTime,
                QualityScore = h.QualityScore, QuantityPenalty = h.QuantityPenalty, realizationScore = h.realizationScore,
                failed = h.failed, refundNeeded = h.refundNeeded, scoredByCritic = h.scoredByCritic, scoredByJuror = h.scoredByJuror,
                dishComponentsScores = Components(h),   // the perfect-taste/technical/temperature quests read these
                Tip = h.tip,
            };
            Guard.Run("RecipeEvents.EndTrueRecipe", () => RecipeEvents.EndTrueRecipe(d));
            Guard.Run("RecipeEvents.EndRecipe", () => RecipeEvents.EndRecipe(d));
        }

        internal static List<ComponentDetailedScore> Components(RecipeHistory h) =>
            (h.dishComponentsScores ?? new List<ComponentScoreData>()).Where(c => c != null)
                .Select(c => { var s = new ComponentDetailedScore(); s.SetBasicData(c); return s; }).ToList();

        internal static void LocalCheckoutStarted(Recipe r)
        {
            if (r != null && Live) Session.SendAll(Wire.Begin(FlowMsg.OrderCheckout).Int(r.globalId));
        }

        private static void OnOrderCheckout(Reader r)
        {
            // The host's timer must not fail an order whose plate is riding the dumbwaiter; nobody else may pick it on the tablet.
            int gid = r.Int();
            var rec = Find(gid);
            if (rec == null) return;
            rec.duringCheckout = true;
            riding[gid] = r.Origin;
        }

        // A player who left mid-ride never ends the order: let it be served or time out again.
        private static void FreeRides(int slot)
        {
            foreach (var kv in riding.Where(kv => kv.Value == slot).ToList())
            {
                riding.Remove(kv.Key);
                var rec = Find(kv.Key);
                if (rec != null) rec.duringCheckout = false;
            }
        }

        // ------------------------------------------------------------------ client -> host requests

        internal static void ForwardStat(string method, object[] args)
        {
            var w = Wire.Begin(FlowMsg.StatDelta);
            switch (method)
            {
                case nameof(PlayerStats.ChangeCash): w.Byte((byte)Stat.Cash).Float((float)args[0]).Int((int)(PlayerStats.CashType)args[1]); break;
                case nameof(PlayerStats.ChangeFame): w.Byte((byte)Stat.Fame).Float((int)args[0]).Int(0); break;
                case nameof(PlayerStats.AddCookingPoints): w.Byte((byte)Stat.CookingPoints).Float((int)args[0]).Int(0); break;
                case nameof(PlayerStats.AddExperience): w.Byte((byte)Stat.Experience).Float((int)args[0]).Int((int)(PlayerStats.ExperienceType)args[1]); break;
                case nameof(PlayerStats.ChangeFameLevel):
                    if (!(args[0] is FameInfo fi)) return;
                    w.Byte((byte)Stat.FameLevel).Float(fi.level).Int(0); break;
                default: return;
            }
            Session.SendToHost(w);
        }

        private static void OnStatDelta(Reader r)
        {
            if (!Session.IsHost) return;
            var kind = (Stat)r.Byte(); float value = r.Float(); int type = r.Int();
            var ps = PlayerStats.Me;
            // These land in the host's real save: refuse what an honest client never sends.
            bool ok = !float.IsNaN(value) && Math.Abs(value) <= 1e9f && kind switch
            {
                Stat.Cash => Enum.IsDefined(typeof(PlayerStats.CashType), type),
                Stat.Experience => Enum.IsDefined(typeof(PlayerStats.ExperienceType), type),
                Stat.FameLevel => global::Constants.Me.GetFameLevelInfo((int)value) != null,
                _ => true,
            };
            if (!ok || ps == null) { Log.Warn($"Bad stat change from a client ignored: {kind} {value} {type}"); return; }
            ApplyingStats++;
            try
            {
                switch (kind)
                {
                    case Stat.Cash: ps.ChangeCash(value, (PlayerStats.CashType)type); break;
                    case Stat.Fame: ps.ChangeFame((int)value); break;
                    case Stat.CookingPoints: ps.AddCookingPoints((int)value); break;
                    case Stat.Experience: ps.AddExperience((int)value, (PlayerStats.ExperienceType)type); break;
                    case Stat.FameLevel: ps.ChangeFameLevel(global::Constants.Me.GetFameLevelInfo((int)value), notify: false); break;
                }
            }
            finally { ApplyingStats--; }
        }

        internal static void RequestSkip(DayTimeType phase)
        {
            if (Live) Session.SendToHost(Wire.Begin(FlowMsg.SkipPhase).Byte((byte)phase));
        }

        private static void OnSkipPhase(Reader r)
        {
            if (!Session.IsHost) return;
            var phase = (DayTimeType)r.Byte();
            hostLater.Enqueue(() =>
            {
                var st = Game.CurrentClassicGameService?.StandardTime;
                var rm = RM;
                if (st == null || rm == null || st.GetCurrentDayTime != phase) return;
                if (phase == DayTimeType.Serve && !ServeSkipAllowed()) { Log.Info("A client's skip of service refused (critic, contest day or too early)"); return; }
                // Same as the TV's skip buttons (TVUIDaySkipping): skipping service fails the open orders.
                if (phase == DayTimeType.Serve)
                {
                    Singleton<EventsManager>.Me.DaySkipped = true;
                    foreach (var rec in rm.currentRecipes.ToList()) rm.EndRecipeWithFailure(rec, instant: true);
                }
                st.SkipToNextDayPhase();
            });
        }

        // The TV's own rule (TVUIDaySkipping.AllConditionsAreMet), on the host's state: a client's contest flag is stale.
        internal static bool ServeSkipAllowed()
        {
            var c = global::Constants.Me;
            float minHour = c.GetDayTypeTimeHour(DayTimeType.Clean) - c.GetDayTypeTimeDurationInHours(DayTimeType.Serve) / 2f;
            return !Singleton<EventsManager>.Me.ContestDay && Game.CurrentClassicGameService.Time.Hour >= minHour
                && !RM.currentRecipes.Any(x => x?.recipeModifiers?.RecipeType == OrderType.Critic);
        }

        // ------------------------------------------------------------------ day cycle

        internal static void HostDaySummary(PlayerStats.DayHistory day, PlayerStats.DayHistory prev, int position)
        {
            if (!Session.IsHost || !Session.WorldReady || day == null) return;
            // The summary windows read experience, levels and fame: they go out first on the same reliable channel.
            statsDirty = true;
            SendStatsIfChanged();
            DayEnd.HostSummary(day, prev, position);
        }

        private static void OnDaySummary(Reader r) => DayEnd.OnSummary(r);

        internal static void HostDayStarted()
        {
            if (Session.IsHost && Session.WorldReady) Session.SendAll(Wire.Begin(FlowMsg.DayStart));
        }

        private static void OnDayStart(Reader r)
        {
            if (!ClientWorld) return;
            // The host's day-end puts its own player back at the start; do the same here, a step aside.
            if (Player.Me != null && Stand.LockedStand == null && endOfDayPose != null && Game.CurrentGameService?.DayFlow is DayFlowManager df)
            {
                endOfDayPose.Invoke(df, null);
                Snapshot.OffsetLocalPlayer();
            }
            DayEnd.ClientDayStarted();
            CoopToast.Show("A new day begins.", 4f);
        }
    }

    // ---------------------------------------------------------------------- patches: no world freeze

    // Menus, the kitchen computer, the serving summary and photo mode all stop time in single player.
    // In a session they still open (and still block local clicks through GameManager.Paused) but time runs on.
    [HarmonyPatch]
    internal static class Flow_NoPause
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.PauseTime));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.UnpauseTime));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.PauseTimeScale));
            yield return AccessTools.Method(typeof(GameManager), nameof(GameManager.UnPauseTimeScale));
        }
        static bool Prefix(MethodBase __originalMethod)
        {
            try
            {
                if (!GameFlow.SharedWorld) return true;
                switch (__originalMethod.Name)
                {
                    case nameof(GameManager.PauseTime): GameFlow.SetPaused(true); break;
                    // timeScale 0 here is a vanilla pause from before the shared world; vanilla also resumes the audio it paused.
                    case nameof(GameManager.UnpauseTime): if (Time.timeScale == 0f) return true; GameFlow.SetPaused(false); break;
                    case nameof(GameManager.UnPauseTimeScale): if (Time.timeScale == 0f) return true; break;
                }
                return false;
            }
            catch (Exception e) { Guard.Report("Flow_NoPause", e); return true; }
        }
    }

    // Setting a kitchen timer sets Time.timeScale = 0 directly.
    [HarmonyPatch]
    internal static class Flow_KitchenTimerNoPause
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(KitchenTimer), "StartSetting");
        static void Postfix()
        {
            if (GameFlow.SharedWorld && Time.timeScale == 0f) Time.timeScale = 1f;
        }
    }

    // The sim speed (slow-motion perk, cooking-school speed) is the host's; clients get it with the clock.
    [HarmonyPatch]
    internal static class Flow_ClientTimeSpeed
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(StandsService), nameof(StandsService.SetTimeMultiplier));
            yield return AccessTools.Method(typeof(StandsService), nameof(StandsService.ResetTimeMultiplier));
            yield return AccessTools.Method(typeof(StandsService), nameof(StandsService.StopTime));
            yield return AccessTools.Method(typeof(StandsService), nameof(StandsService.StartTime));
        }
        static bool Prefix() => !(GameFlow.ClientWorld && Session.WorldReady && GameFlow.Applying == 0);
    }

    // ---------------------------------------------------------------------- patches: host-only flow

    // Order generation, order timers and failures run on the host only. Cooking (SimTick) is untouched.
    [HarmonyPatch]
    internal static class Flow_ClientNoOrderLoop
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(RecipesManager), "Update");
        static bool Prefix() => !GameFlow.ClientWorld;
    }

    // The day clock (and through it day end, phase events, random events, quests) runs on the host only.
    [HarmonyPatch(typeof(StandardTimeManager), nameof(StandardTimeManager.UpdateDayTime))]
    internal static class Flow_ClientNoClock
    {
        static bool Prefix() => !GameFlow.ClientWorld;
    }

    [HarmonyPatch(typeof(StandardDayFlowManager), nameof(StandardDayFlowManager.EndDay))]
    internal static class Flow_ClientNoDayEnd
    {
        static bool Prefix() => !GameFlow.ClientWorld;
    }

    [HarmonyPatch(typeof(RecipesManager), nameof(RecipesManager.EndRecipeWithFailure))]
    internal static class Flow_ClientNoOrderFail
    {
        static bool Prefix() => !GameFlow.ClientWorld || GameFlow.Applying > 0;
    }

    // The TV's skip buttons on a client ask the host.
    [HarmonyPatch(typeof(StandardTimeManager), nameof(StandardTimeManager.SkipToNextDayPhase))]
    internal static class Flow_ClientSkipPhase
    {
        static bool Prefix(StandardTimeManager __instance)
        {
            try
            {
                if (!GameFlow.ClientWorld || GameFlow.Applying > 0) return true;
                GameFlow.RequestSkip(__instance.GetCurrentDayTime);
                return false;
            }
            catch (Exception e) { Guard.Report("Flow_ClientSkipPhase", e); return false; }
        }
    }

    // Money, fame, cooking points and experience belong to the host; a client's change is sent there.
    [HarmonyPatch]
    internal static class Flow_ClientStats
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerStats), nameof(PlayerStats.ChangeCash));
            yield return AccessTools.Method(typeof(PlayerStats), nameof(PlayerStats.ChangeFame));
            yield return AccessTools.Method(typeof(PlayerStats), nameof(PlayerStats.AddCookingPoints));
            yield return AccessTools.Method(typeof(PlayerStats), nameof(PlayerStats.AddExperience));
            yield return AccessTools.Method(typeof(PlayerStats), nameof(PlayerStats.ChangeFameLevel));
        }
        static bool Prefix(MethodBase __originalMethod, object[] __args)
        {
            if (!GameFlow.ClientWorld || GameFlow.ApplyingStats > 0) return true;
            try { if (Session.WorldReady && !Session.ApplyingRemote) GameFlow.ForwardStat(__originalMethod.Name, __args); }
            catch (Exception e) { Guard.Report("Flow_ClientStats", e); }
            return false;
        }
    }

    // ---------------------------------------------------------------------- patches: recipes

    [HarmonyPatch(typeof(RecipesManager), nameof(RecipesManager.UnlockRecipe), new[] { typeof(Recipe), typeof(bool), typeof(bool), typeof(bool) })]
    internal static class Flow_RecipeUnlocked
    {
        static void Postfix(Recipe r, bool __result)
        {
            if (__result) Guard.Run("Flow_RecipeUnlocked", () => GameFlow.LocalRecipe(0, r));
        }
    }

    // An upgrade unlocks the new recipe itself: the others get one "upgraded" message, not that unlock.
    // It also ends and restarts the recipe's open orders. Only the host does that (and sends both); a client keeps them
    // out of the way meanwhile, so it neither pays them nor makes copies with its own ids.
    [HarmonyPatch(typeof(RecipesManager), nameof(RecipesManager.UpgradeRecipe))]
    internal static class Flow_RecipeUpgraded
    {
        static void Prefix(RecipesManager __instance, Recipe r, out (bool send, List<Recipe> kept) __state)
        {
            __state = (GameFlow.Applying == 0 && GameFlow.Upgrading == 0, null);
            GameFlow.Upgrading++;
            try
            {
                if (!GameFlow.ClientWorld || !Session.WorldReady || r == null) return;
#pragma warning disable CS0618 // UpgradeRecipe matches open orders on Id
                __state.kept = __instance.currentRecipes.Where(x => x != null && x.Id == r.Id).ToList();
#pragma warning restore CS0618
                foreach (var x in __state.kept) __instance.currentRecipes.Remove(x);
            }
            catch (Exception e) { Guard.Report("Flow_RecipeUpgraded", e); }
        }
        static void Finalizer(RecipesManager __instance, Recipe r, Recipe __result, (bool send, List<Recipe> kept) __state)
        {
            GameFlow.Upgrading--;
            if (__state.kept != null) __instance.currentRecipes.AddRange(__state.kept);
            if (__state.send && __result != null) Guard.Run("Flow_RecipeUpgraded", () => GameFlow.LocalRecipe(1, r));
        }
    }

    // ---------------------------------------------------------------------- patches: order events

    [HarmonyPatch]
    internal static class Flow_OrderStarted
    {
        static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(RecipesManager), nameof(RecipesManager.StartRecipe), new[] { typeof(Recipe), typeof(float), typeof(bool) });
        static void Postfix(Recipe __result)
        {
            try { GameFlow.LocalOrderStarted(__result); }
            catch (Exception e) { Guard.Report("Flow_OrderStarted", e); }
        }
    }

    [HarmonyPatch(typeof(RecipesManager), nameof(RecipesManager.EndRecipe))]
    internal static class Flow_OrderEnded
    {
        // An upgrade's swap ends the old order with no plate, and scoring no plate throws: the order was already off this
        // game's list, so nobody else heard it ended and the replacement never started. In a session it ends unscored.
        static void Prefix(Container container, bool failed, ref bool ignoreScoresAndDiscard)
        {
            if (GameFlow.Upgrading > 0 && container == null && !failed && GameFlow.SharedWorld) ignoreScoresAndDiscard = true;
        }

        static void Postfix(Recipe recipe, bool failed, bool ignoreScoresAndDiscard, bool discard, bool removeFromCurrent, RecipeScoreData __result)
        {
            try { if (removeFromCurrent) GameFlow.LocalOrderEnded(recipe, failed, !ignoreScoresAndDiscard && !discard, __result); }
            catch (Exception e) { Guard.Report("Flow_OrderEnded", e); }
        }
    }

    [HarmonyPatch(typeof(CheckoutTranporter), nameof(CheckoutTranporter.StartTransport))]
    internal static class Flow_CheckoutStarted
    {
        static void Postfix(Recipe r)
        {
            try { GameFlow.LocalCheckoutStarted(r); }
            catch (Exception e) { Guard.Report("Flow_CheckoutStarted", e); }
        }
    }

    [HarmonyPatch(typeof(GUIDaySummary), nameof(GUIDaySummary.OpenWindow),
        new[] { typeof(PlayerStats.DayHistory), typeof(PlayerStats.DayHistory), typeof(int) })]
    internal static class Flow_DaySummary
    {
        static void Postfix(PlayerStats.DayHistory thisDay, PlayerStats.DayHistory previousDay, int contestPosition)
        {
            try { GameFlow.HostDaySummary(thisDay, previousDay, contestPosition); }
            catch (Exception e) { Guard.Report("Flow_DaySummary", e); }
        }
    }

    // Where the day really starts: the custom menu can hold StartDay's HandleNewDay back until it is picked.
    [HarmonyPatch(typeof(StandardDayFlowManager), "HandleNewDay")]
    internal static class Flow_DayStarted
    {
        static void Postfix()
        {
            try { GameFlow.HostDayStarted(); }
            catch (Exception e) { Guard.Report("Flow_DayStarted", e); }
        }
    }
}
