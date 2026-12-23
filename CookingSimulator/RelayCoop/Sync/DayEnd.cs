using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.DailyQuests;
using CS.GUI;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using WIUtils;
using QuestSave = CS.DailyQuests.DailyQuestsManager.DailyQuestsManagerSave.QuestSave;

namespace RelayCoop
{
    internal static class DayEndMsg
    {
        public const Msg Counters = (Msg)128;   // client -> host, reliable: broken plates, broken bottles, metres walked since the last send
        public const Msg Quests = (Msg)129;     // host -> all, reliable on change: n, then quest id, done
        public const Msg Intercom = (Msg)130;   // host -> all, reliable: speaker, attitude, text id, n, n objects
        public const Msg Bankrupt = (Msg)131;   // host -> all, reliable: no payload
        public const Msg Promoted = (Msg)132;   // host -> all, reliable on change: n, then the custom menu's promoted flags
    }

    // The restaurant's day, owned by the host: end-of-day windows, daily quests, intercom, fame stars, bankruptcy and
    // the promoted-products bonus are mirrored to clients; a client's breakage and walking count in the host's day.
    // Random and planned events run only in the host's game; their results already arrive as stats, orders and recipes.
    public class DayEnd : Module
    {
        internal static int ApplyingQuests;
        internal static string LastIntercom = "";   // for the self-check

        private static int tick;
        private static string sentQuests, sentPromoted;
        private static float sentPlates, sentBottles, sentDistance;
        private static List<float> contestScores;
        private static bool summaryShowing;
        private static readonly Queue<IntercomCommunicate> intercomQueue = new Queue<IntercomCommunicate>();
        private static readonly MethodInfo onDayStarted = AccessTools.Method(typeof(DayFlowManager), "OnDayStarted");

        public override void Init()
        {
            Session.On(DayEndMsg.Counters, OnCounters);
            Session.On(DayEndMsg.Quests, OnQuests);
            Session.On(DayEndMsg.Intercom, OnIntercom);
            Session.On(DayEndMsg.Bankrupt, OnBankrupt);
            Session.On(DayEndMsg.Promoted, OnPromoted);
            Session.NetTick += () => Guard.Run("DayEnd.Tick", Tick);
            Session.PlayerReady += _ => { sentQuests = null; sentPromoted = null; };
            Session.WorldEntered += () => Guard.Run("DayEnd.WorldEntered", () =>
            {
                tick = 0; sentQuests = null; sentPromoted = null; intercomQueue.Clear();
                // The snapshot holds the host's own counters: only what this game adds from now on is sent.
                var ps = PlayerStats.Me;
                if (ps != null) { sentPlates = ps.dailyBrokenPlates; sentBottles = ps.dailyBrokenBottles; sentDistance = ps.DailyDistance; }
            });
            Session.WorldExited += () => intercomQueue.Clear();
        }

        public override void Update()
        {
            // Held while a serving result is open, as the game's own intercom events wait for it.
            var gk = GUIKitchen.Me;
            while (intercomQueue.Count > 0 && gk != null && gk.intercom != null && (gk.finalWindow == null || !gk.finalWindow.IsActive))
                gk.intercom.ShowCommunicate(intercomQueue.Dequeue());
        }

        private static void Tick()
        {
            ++tick;
            if (Session.IsHost && tick % 10 == 0) { SendQuests(); SendPromoted(); }
            if (GameFlow.ClientWorld && tick % 20 == 0) SendCounters();
        }

        // ------------------------------------------------------------------ daily counters (client -> host)

        private static void SendCounters()
        {
            var ps = PlayerStats.Me;
            if (ps == null) return;
            float Delta(float now, ref float sent) { float d = now >= sent ? now - sent : now; sent = now; return d; }   // below = reset since
            float plates = Delta(ps.dailyBrokenPlates, ref sentPlates), bottles = Delta(ps.dailyBrokenBottles, ref sentBottles);
            float dist = Delta(ps.DailyDistance, ref sentDistance);
            if (plates > 0f || bottles > 0f || dist > 0f)
                Session.SendToHost(Wire.Begin(DayEndMsg.Counters).Float(plates).Float(bottles).Float(dist));
        }

        private static void OnCounters(Reader r)
        {
            if (!Session.IsHost) return;
            float plates = r.Float(), bottles = r.Float(), dist = r.Float();
            var ps = PlayerStats.Me;
            // These land in the host's save: a second of play breaks a few plates and walks a few metres, no more.
            bool Ok(float v, float max) => !float.IsNaN(v) && v >= 0f && v <= max;
            if (ps == null || !Ok(plates, 50f) || !Ok(bottles, 50f) || !Ok(dist, 500f)) { Log.Warn($"Bad day counters from a client ignored: {plates} {bottles} {dist}"); return; }
            ps.dailyBrokenPlates += plates;
            ps.dailyBrokenBottles += bottles;
            ps.ChangeDistance(dist);   // the team's distance walked
        }

        // ------------------------------------------------------------------ daily quests (host -> all)

        private static IDailyQuestsService Quests => Game.CurrentClassicGameService?.DailyQuests;

        internal static string QuestSig(IEnumerable<(string id, bool done)> qs) =>
            string.Join("|", qs.OrderBy(q => q.id, StringComparer.Ordinal).Select(q => q.id + (q.done ? "+" : "-")));

        internal static string LocalQuestSig()
        {
            var dq = Quests;
            return dq == null ? null : QuestSig(dq.CurrentQuestsRead.Where(q => q?.DailyQuestData != null).Select(q => (q.DailyQuestData.ID, q.Completed)));
        }

        private static void SendQuests()
        {
            var dq = Quests;
            string sig = LocalQuestSig();
            if (dq == null || sig == sentQuests) return;
            sentQuests = sig;
            var list = dq.CurrentQuestsRead.Where(q => q?.DailyQuestData != null).Take(50).ToList();
            var w = Wire.Begin(DayEndMsg.Quests).Byte((byte)list.Count);
            foreach (var q in list) w.Str(q.DailyQuestData.ID).Bool(q.Completed);
            Session.SendAll(w);
        }

        private static void OnQuests(Reader r)
        {
            int n = r.Byte();
            var list = new List<QuestSave>();
            for (int i = 0; i < n; i++) list.Add(new QuestSave { ID = r.Str(), done = r.Bool() });
            var dq = Quests;
            if (!GameFlow.ClientWorld || dq == null || LocalQuestSig() == QuestSig(list.Select(q => (q.ID, q.done)))) return;
            ApplyingQuests++;
            try
            {
                // The save's own rebuild (DailyQuestsManagerSave.AfterLoad), which redraws the quest panel.
                dq.ClearLastQuests();
                dq.ClearCurrentQuests();
                dq.ClearQuests(saveLast: false);
                dq.LoadQuests(list);
            }
            finally { ApplyingQuests--; }
        }

        // ------------------------------------------------------------------ intercom (host -> all)

        internal static void HostIntercom(IntercomeNotify n)
        {
            if (!Session.IsHost || !Session.WorldReady || n == null || string.IsNullOrEmpty(n.S_notificationID)) return;
            var objs = n.S_objects ?? new string[0];
            var w = Wire.Begin(DayEndMsg.Intercom).Byte((byte)n.F_speaker).Byte((byte)n.F_attitude).Str(n.S_notificationID).Byte((byte)Math.Min(objs.Length, 32));
            for (int i = 0; i < Math.Min(objs.Length, 32); i++) w.Str(objs[i]);
            Session.SendAll(w);
        }

        private static void OnIntercom(Reader r)
        {
            var speaker = (Intercom.Speaker)r.Byte(); var attitude = (Intercom.Attitude)r.Byte(); string id = r.Str();
            var objs = new string[r.Byte()];
            for (int i = 0; i < objs.Length; i++) objs[i] = r.Str();
            if (!GameFlow.ClientWorld) return;
            LastIntercom = id;
            // shortcut: some objects are already localized in the host's language (recipe names); fine while both play one language.
            intercomQueue.Enqueue(new IntercomCommunicate(speaker, attitude, new IntercomAdvancedString(id, objs)));
        }

        // ------------------------------------------------------------------ bankruptcy (host -> all)

        internal static void HostBankrupt()
        {
            if (Session.IsHost && Session.WorldReady) Session.SendAll(Wire.Begin(DayEndMsg.Bankrupt));
        }

        private static void OnBankrupt(Reader r)
        {
            if (!GameFlow.ClientWorld) return;
            // ExecuteBankrupt without its platform achievement: that is the host's.
            if (BankruptAnimation.Me != null) BankruptAnimation.Me.Appear();
            Game.KitchenServices.KitchenInput.IsLocked = true;
        }

        // ------------------------------------------------------------------ promoted products (host -> all)

        internal static IReadOnlyList<CS.GUI.RecipeMenu.RecipeMenuPromotedProduct> PromotedGroups()
        {
            var view = GUIKitchen.Me != null && GUIKitchen.Me.BasicCustomMenu != null ? GUIKitchen.Me.BasicCustomMenu.GUIRecipeMenuCreationView : null;
            return view != null ? view.PromotedProductsInfoGroups : null;
        }

        internal static string PromotedSig() => PromotedGroups() is IReadOnlyList<CS.GUI.RecipeMenu.RecipeMenuPromotedProduct> g
            ? string.Concat(g.Select(x => x != null && x.IsPromoted ? "1" : "0")) : null;

        // IsPromoted is GUI state set while the host picks the day's menu; scoring a dish reads it in every game.
        private static void SendPromoted()
        {
            string sig = PromotedSig();
            if (sig == null || sig == sentPromoted) return;
            sentPromoted = sig;
            var w = Wire.Begin(DayEndMsg.Promoted).Byte((byte)Math.Min(sig.Length, 16));
            for (int i = 0; i < Math.Min(sig.Length, 16); i++) w.Bool(sig[i] == '1');
            Session.SendAll(w);
        }

        private static void OnPromoted(Reader r)
        {
            int n = r.Byte();
            var flags = new bool[n];
            for (int i = 0; i < n; i++) flags[i] = r.Bool();
            var g = PromotedGroups();
            if (!GameFlow.ClientWorld || g == null) return;
            for (int i = 0; i < Math.Min(n, g.Count); i++)
                if (g[i] != null && g[i].IsPromoted != flags[i]) g[i].SetPromotedProductBonus(flags[i]);
        }

        // ------------------------------------------------------------------ end-of-day windows (host -> all, FlowMsg.DaySummary)

        internal static void KeepContestScores(List<float> scores)
        {
            if (Session.IsHost) contestScores = scores;
        }

        internal static void HostSummary(PlayerStats.DayHistory day, PlayerStats.DayHistory prev, int position)
        {
            var em = Singleton<EventsManager>.Me;
            bool contest = em != null && em.ContestDay;
            var scores = contest && contestScores != null ? contestScores : new List<float>();
            var w = Wire.Begin(FlowMsg.DaySummary)
                .Str(JsonConvert.SerializeObject(day, SaveUtility.JsonSerializerSettings))
                .Str(prev == null ? "" : JsonConvert.SerializeObject(prev, SaveUtility.JsonSerializerSettings))
                .Int(position).Bool(contest).Int(em != null ? em.LastContestID : 0).Byte((byte)Math.Min(scores.Count, 16));
            for (int i = 0; i < Math.Min(scores.Count, 16); i++) w.Float(scores[i]);
            Session.SendAll(w);
            contestScores = null;
        }

        internal static void OnSummary(Reader r)
        {
            string dayJson = r.Str(), prevJson = r.Str();
            int position = r.Int(); bool contest = r.Bool(); int contestId = r.Int();
            var scores = new List<float>();
            for (int i = 0, n = r.Byte(); i < n; i++) scores.Add(r.Float());
            if (!GameFlow.ClientWorld) return;
            var day = JsonConvert.DeserializeObject<PlayerStats.DayHistory>(dayJson, NetSaveBinder.JsonSettings);
            var prev = prevJson.Length > 0 ? JsonConvert.DeserializeObject<PlayerStats.DayHistory>(prevJson, NetSaveBinder.JsonSettings) : null;
            var ps = PlayerStats.Me;
            if (day == null || ps == null) return;
            day.dailyCash = day.dailyCash ?? new Dictionary<PlayerStats.CashType, float>();
            day.dailyExp = day.dailyExp ?? new Dictionary<PlayerStats.ExperienceType, int>();
            // Before the windows: the day summary reads SecondToLastDay, the XP summary the last day.
            if (!ps.dayHistory.Any(d => d != null && d.dayNum == day.dayNum)) ps.dayHistory.Add(day);
            var em = Singleton<EventsManager>.Me;
            if (em != null) { em.ContestDay = contest; em.LastContestID = contestId; }
            if (summaryShowing) { Log.Info($"Day {day.dayNum} summary: the previous one is still open; only its history is kept"); return; }
            Plugin.Instance.StartCoroutine(ShowSummary(day, prev, position, contest, scores));
        }

        // The host's NextDayCoroutine windows, in its order. The host doesn't wait for clients: time runs on (Flow_NoPause).
        private static IEnumerator ShowSummary(PlayerStats.DayHistory day, PlayerStats.DayHistory prev, int position, bool contest, List<float> scores)
        {
            summaryShowing = true;
            try
            {
                var gk = GUIKitchen.Me;
                if (gk == null) yield break;
                if (contest && gk.contestSummary != null && scores.Count >= 4)   // PrepareContestSummary reads results[0..3]
                {
                    gk.contestSummary.PrepareContestSummary(position, scores, day, prev);
                    gk.contestSummary.OpenWindow();
                    while (GameFlow.ClientWorld && gk != null && !gk.contestSummary.Accepted && gk.contestSummary.IsActive) yield return null;
                }
                if (!GameFlow.ClientWorld || gk == null || gk.daySummary == null) yield break;
                gk.daySummary.OpenWindow(day, prev, position);
                while (GameFlow.ClientWorld && gk != null && !gk.daySummary.Accepted && gk.daySummary.IsActive) yield return null;
                if (!GameFlow.ClientWorld || gk == null || gk.experienceController == null) yield break;
                gk.experienceController.ShowFlow();
                while (GameFlow.ClientWorld && gk != null && !gk.experienceController.Ended) yield return null;
            }
            finally { summaryShowing = false; }
        }

        // ------------------------------------------------------------------ day start (client)

        // DayStarted subscribers (once-per-day perk resets) run in the host's HandleNewDay only.
        internal static void ClientDayStarted()
        {
            if (!GameFlow.ClientWorld) return;
            // Events never run here (DayEnd_ClientNoEvents): drop yesterday's as EventsManager.NextDay does, so IsJurorDay doesn't stick.
            var em = Singleton<EventsManager>.Me;
            if (em != null) em._currentOngoingEvents.Clear();
            if (Game.CurrentGameService?.DayFlow is StandardDayFlowManager df)
                Guard.Run("DayEnd.DayStarted", () => onDayStarted?.Invoke(df, null));
        }

        // ------------------------------------------------------------------ fame stars

        // Client: the host's new star level arrived with its stats; show the star animation the host saw.
        // Host: a star won from a client's dish would wait for the host's own next serving result.
        internal static void FameLevelChanged(PlayerStats ps, int prev, bool notify)
        {
            int now = ps.fameLevel;
            if (now == prev) return;
            var fw = GUIKitchen.Me != null ? GUIKitchen.Me.finalWindow : null;
            bool up = now > prev;
            if (GameFlow.ClientWorld && GameFlow.ApplyingStats > 0 && FameLevelAnimation.Me != null)
            {
                if (up && fw != null && fw.IsActive) fw.OnFinalWindowClosing = (Action)Delegate.Combine(fw.OnFinalWindowClosing, (Action)(() => FameLevelAnimation.Me?.Appear(prev, true)));
                else FameLevelAnimation.Me.Appear(prev, up);
            }
            else if (Session.IsHost && Session.WorldReady && notify && up && fw != null && !fw.IsActive && fw.OnFinalWindowClosing != null)
            {
                var a = fw.OnFinalWindowClosing;
                fw.OnFinalWindowClosing = null;
                a();
            }
        }

        // The star's reward, XP and career end are the host's; a client only shows the ending screen.
        internal static void ClientCheckWin()
        {
            var ps = PlayerStats.Me;
            var gm = Singleton<GameManager>.Me;
            if (ps == null || gm == null || gm.GameState.HasFlag(GameState.Sandbox)) return;
            if (ps.fameLevel != global::Constants.Me.fameInfos.Last().level || ps.CheckMilestone(PlayerStats.Milestones.FifthStarEarned)) return;
            ps.AchieveMilestone(PlayerStats.Milestones.FifthStarEarned);
            if (GameEndAnimation.Me != null) GameEndAnimation.Me.OpenWindow();
        }
    }

    // ---------------------------------------------------------------------- patches

    // A client's events would run a second time (cash, fame, XP forwarded to the host, intercom only it sees).
    [HarmonyPatch(typeof(EventsManager), "UpdateEvents")]
    internal static class DayEnd_ClientNoEvents
    {
        static bool Prefix()
        {
            try { return !GameFlow.ClientWorld; }
            catch (Exception e) { Guard.Report("DayEnd_ClientNoEvents", e); return true; }
        }
    }

    [HarmonyPatch(typeof(IntercomeNotify), nameof(IntercomeNotify.EndAction))]
    internal static class DayEnd_Intercom
    {
        static void Postfix(IntercomeNotify __instance)
        {
            try { DayEnd.HostIntercom(__instance); }
            catch (Exception e) { Guard.Report("DayEnd_Intercom", e); }
        }
    }

    // Quest ticks are the host's: a client's own counters (its breakage, its dishes) must not tick its copy.
    [HarmonyPatch]
    internal static class DayEnd_ClientQuestTicks
    {
        // InverseCompletionDailyQuest (no refunds, no repairs...) overrides the setter without calling the base one.
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.PropertySetter(typeof(BaseDailyQuest), nameof(BaseDailyQuest.Completed));
            yield return AccessTools.PropertySetter(typeof(InverseCompletionDailyQuest), nameof(InverseCompletionDailyQuest.Completed));
        }
        static bool Prefix()
        {
            try { return !(GameFlow.ClientWorld && Session.WorldReady && DayEnd.ApplyingQuests == 0); }
            catch (Exception e) { Guard.Report("DayEnd_ClientQuestTicks", e); return true; }
        }
    }

    [HarmonyPatch(typeof(BankruptManager), nameof(BankruptManager.ExecuteBankrupt))]
    internal static class DayEnd_Bankrupt
    {
        static void Postfix()
        {
            try { DayEnd.HostBankrupt(); }
            catch (Exception e) { Guard.Report("DayEnd_Bankrupt", e); }
        }
    }

    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.ChangeFameLevel))]
    internal static class DayEnd_FameLevel
    {
        static void Prefix(PlayerStats __instance, out int __state)
        {
            __state = 0;
            try { __state = __instance.fameLevel; }
            catch (Exception e) { Guard.Report("DayEnd_FameLevel", e); }
        }
        static void Postfix(PlayerStats __instance, bool notify, int __state)
        {
            try { DayEnd.FameLevelChanged(__instance, __state, notify); }
            catch (Exception e) { Guard.Report("DayEnd_FameLevel", e); }
        }
    }

    // The star animation closing on a client: no second reward statue, XP or saved career end.
    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.CheckFameLevelMilestones))]
    internal static class DayEnd_ClientNoMilestones
    {
        static bool Prefix()
        {
            try
            {
                if (!GameFlow.ClientWorld) return true;
                DayEnd.ClientCheckWin();
                return false;
            }
            catch (Exception e) { Guard.Report("DayEnd_ClientNoMilestones", e); return !GameFlow.ClientWorld; }
        }
    }

    // GetContestScore draws random rivals and spawns the trophy: the host's draw is the one clients see.
    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.GetContestScore))]
    internal static class DayEnd_ContestScore
    {
        static void Postfix(List<float> __result)
        {
            try { DayEnd.KeepContestScores(__result); }
            catch (Exception e) { Guard.Report("DayEnd_ContestScore", e); }
        }
    }

    // Perks, skills and the forced recipe unlock are picked in the host's day end; a client's XP flow only shows the summary.
    [HarmonyPatch]
    internal static class DayEnd_ClientNoPicks
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.PropertyGetter(typeof(GuiPerksScreen), "CanBeShown");
            yield return AccessTools.PropertyGetter(typeof(GuiSkillScreen), "CanBeShown");
            // ShouldShowWindow is small enough for Mono to inline; it returns this one, whose try/catch keeps it out of line.
            yield return AccessTools.Method(typeof(UnlockRecipeAtEndDayManager), "ShouldForceToUnlock");
        }
        static void Postfix(ref bool __result)
        {
            try { if (GameFlow.ClientWorld) __result = false; }
            catch (Exception e) { Guard.Report("DayEnd_ClientNoPicks", e); }
        }
    }
}
