using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CS.DailyQuests;
using CS.GUI;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Self-check for Sync/DayEnd.cs (start both copies with -relaycoop-check-dayend). The host does each thing through
    // the game's own code, then tells the client what it should now see; the client checks its own world and logs
    // "SelfTest PASS/FAIL/SKIP". The client checks its own blocks (events, quest ticks) and has the host check its counters.
    public class CheckDayend : Module
    {
        private const Msg Expect = (Msg)196;
        private enum Kind : byte { Quests = 1, History = 2, Intercom = 3, Fame = 4, Promoted = 5, DayStartArm = 6, DayStart = 7, Summary = 8, Bankrupt = 9, Counters = 10, Done = 11 }

        private bool enabled;
        private static bool started, selfDone, peerDone, logged, dayStarted;
        private static float readyAt = -1f;

        public override void Init()
        {
            enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-relaycoop-check-dayend") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldEntered += () => { if (Session.IsClient) readyAt = Time.unscaledTime + 10f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; };
            Log.Info("SelfTest: dayend check armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Session.IsHost ? Host() : Client());
        }

        private static void Send(Kind k, Action<Writer> extra = null)
        {
            var w = Wire.Begin(Expect).Byte((byte)k);
            extra?.Invoke(w);
            Session.SendAll(w);
        }

        private static void Report(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");

        private static IEnumerator Check(Func<(bool ok, string what)> check, float wait = 2f)
        {
            yield return new WaitForSecondsRealtime(wait);
            (bool ok, string what) res;
            try { res = check(); } catch (Exception e) { res = (false, $"check threw {e.Message}"); }
            Report(res.ok, res.what);
        }

        private static void Finish(bool self)
        {
            if (self) { selfDone = true; Send(Kind.Done); } else peerDone = true;
            if (selfDone && peerDone && !logged) { logged = true; Log.Info("SelfTest DONE dayend"); }
        }

        // ------------------------------------------------------------------ host

        private static IEnumerator Host()
        {
            Log.Info("SelfTest: dayend host starts");
            var ps = PlayerStats.Me;
            var rm = TemporalSingleton<RecipesManager>.Me;
            var em = Singleton<EventsManager>.Me;

            // 1) daily quests: start one more and tick it, as the day's quests and a finished dish do
            var dq = Game.CurrentClassicGameService?.DailyQuests;
            var pool = (dq as DailyQuestsManager)?.QuestsForFameLevelCumulative(5);
            var extra = pool?.FirstOrDefault(q => dq.CurrentQuestsRead.All(c => c?.DailyQuestData?.ID != q.ID));
            if (extra == null) Skip("daily quests mirrored", "no quest system or no spare quest here");
            else
            {
                dq.StartQuest(extra);
                var added = dq.CurrentQuestsRead.LastOrDefault(q => q?.DailyQuestData?.ID == extra.ID);
                if (added != null) added.Completed = true;
                yield return new WaitForSecondsRealtime(1.5f);
                string sig = DayEnd.LocalQuestSig();
                Send(Kind.Quests, w => w.Str(sig));
                yield return new WaitForSecondsRealtime(4f);
            }

            // 2) restaurant history: an order starts and fails, as the order timer does
            var recipe = rm?.knownRecipes?.FirstOrDefault(x => x != null);
            if (recipe == null) Skip("dish history mirrored", "no known recipe here");
            else
            {
                var inst = rm.StartRecipe(recipe, -1f, shouldNotify: true);
                yield return new WaitForSecondsRealtime(2f);
                if (inst != null && rm.currentRecipes.Contains(inst)) rm.EndRecipeWithFailure(inst, instant: true);
                yield return new WaitForSecondsRealtime(1f);
                var h = ps.recipesHistory.LastOrDefault();
                if (h == null) Skip("dish history mirrored", "the failed order left no history here");
                else
                {
                    Send(Kind.History, w => w.Int(ps.recipesHistory.Count).Int(h.dayNum).Bool(h.failed).Int(h.stars).Float(h.time));
                    yield return new WaitForSecondsRealtime(3f);
                }
            }

            // 3) an intercom message, the way the day's events make one
            if (em == null) Skip("intercom mirrored", "no events manager");
            else
            {
                em.CreateIntercomCustomEvent("EVENT_FAME_EXAM_TOMORROW", Intercom.Speaker.Manager, Intercom.Attitude.Positive);
                yield return new WaitForSecondsRealtime(1f);
                Send(Kind.Intercom, w => w.Str("EVENT_FAME_EXAM_TOMORROW"));
                yield return new WaitForSecondsRealtime(3f);
            }

            // 4) fame stars: lose one (day-end star loss), then win it back (juror exam) with no serving result open
            int level = ps.fameLevel;
            if (FameLevelAnimation.Me == null) Skip("fame star animation", "no star animation in this kitchen");
            else if (level <= 0) Skip("fame star animation", "no star to lose here, and winning a new one unlocks a Steam achievement");
            else
            {
                ps.ChangeFameLevel(global::Constants.Me.GetFameLevelInfo(level - 1));
                yield return new WaitForSecondsRealtime(1f);
                Send(Kind.Fame, w => w.Int(level - 1).Bool(false));
                yield return new WaitForSecondsRealtime(8f);
                var fw = GUIKitchen.Me != null ? GUIKitchen.Me.finalWindow : null;
                bool windowOpen = fw != null && fw.IsActive;
                ps.ChangeFameLevel(global::Constants.Me.GetFameLevelInfo(level));
                if (windowOpen) Skip("host shows a star won at once", "a serving result is open here");
                else Report(FameLevelAnimation.Me.gameObject.activeSelf && (fw == null || fw.OnFinalWindowClosing == null),
                    $"host shows a star won with no serving result open at once: animation {(FameLevelAnimation.Me.gameObject.activeSelf ? "showing" : "not showing")}");
                yield return new WaitForSecondsRealtime(1f);
                Send(Kind.Fame, w => w.Int(level).Bool(true));
                yield return new WaitForSecondsRealtime(8f);
            }

            // 5) the custom menu's promoted products, as picking the day's menu sets them
            var groups = DayEnd.PromotedGroups();
            if (groups == null || groups.Count == 0 || groups[0] == null) Skip("promoted products mirrored", "no custom menu here");
            else
            {
                bool was = groups[0].IsPromoted;
                groups[0].SetPromotedProductBonus(!was);
                yield return new WaitForSecondsRealtime(1f);
                string sig = DayEnd.PromotedSig();
                Send(Kind.Promoted, w => w.Str(sig));
                yield return new WaitForSecondsRealtime(3f);
                groups[0].SetPromotedProductBonus(was);
            }

            // 6) a new day starts (what the HandleNewDay patch sends)
            Send(Kind.DayStartArm);
            yield return new WaitForSecondsRealtime(1f);
            GameFlow.HostDayStarted();
            Send(Kind.DayStart);
            yield return new WaitForSecondsRealtime(3f);

            // 7) the end-of-day windows (what the day summary patch sends), for the last day or a made-up one
            var day = ps.LastDay ?? new PlayerStats.DayHistory
            {
                dayNum = 9000 + ps.DayNum, dailyCash = new Dictionary<PlayerStats.CashType, float>(), dailyExp = new Dictionary<PlayerStats.ExperienceType, int>(),
            };
            GameFlow.HostDaySummary(day, ps.LastDay != null ? ps.SecondToLastDay : ps.LastDay, 0);
            Send(Kind.Summary, w => w.Int(day.dayNum).Bool(em != null && em.ContestDay));
            yield return new WaitForSecondsRealtime(10f);

            // 8) bankruptcy last: it locks the client's input (sent as the ExecuteBankrupt patch does, without its Steam achievement)
            DayEnd.HostBankrupt();
            Send(Kind.Bankrupt);
            yield return new WaitForSecondsRealtime(4f);
            Log.Info("SelfTest: dayend host done");
            Finish(self: true);
        }

        // ------------------------------------------------------------------ client

        private static IEnumerator Client()
        {
            Log.Info("SelfTest: dayend client starts");
            var em = Singleton<EventsManager>.Me;
            // a) this game's own events stay put: the host's events are the ones that run
            if (em == null) Skip("client's own events don't run", "no events manager");
            else
            {
                em.CreateIntercomCustomEvent("EVENT_FAME_EXAM_TOMORROW", Intercom.Speaker.Manager, Intercom.Attitude.Positive);
                var ev = em._currentOngoingEvents.LastOrDefault();
                yield return new WaitForSecondsRealtime(2f);
                Report(ev != null && em._currentOngoingEvents.Contains(ev) && !ev.isCompleted, "client's own events don't run");
                if (ev != null) em._currentOngoingEvents.Remove(ev);
            }

            // b) plates and bottles broken and metres walked here count in the host's day (what MovablePhysics.Break and walking add)
            Send(Kind.Counters);
            yield return new WaitForSecondsRealtime(0.5f);
            var ps = PlayerStats.Me;
            ps.dailyBrokenPlates += 1f;
            ps.dailyBrokenBottles += 1f;
            ps.ChangeDistance(5f);
            yield return new WaitForSecondsRealtime(4f);
            Log.Info("SelfTest: dayend client done");
            Finish(self: true);
        }

        // ------------------------------------------------------------------ checks

        private static float hostPlates, hostBottles, hostDistance;

        private static void OnExpect(Reader r)
        {
            var kind = (Kind)r.Byte();
            var ps = PlayerStats.Me;
            switch (kind)
            {
                case Kind.Quests: { string sig = r.Str(); Plugin.Instance.StartCoroutine(Quests(sig)); break; }
                case Kind.History:
                {
                    int count = r.Int(), dayNum = r.Int(); bool failed = r.Bool(); int stars = r.Int(); float time = r.Float();
                    Plugin.Instance.StartCoroutine(Check(() =>
                    {
                        var h = ps.recipesHistory.LastOrDefault();
                        return (ps.recipesHistory.Count == count && h != null && h.dayNum == dayNum && h.failed == failed && h.stars == stars && Mathf.Abs(h.time - time) < 0.01f,
                            $"host's failed order is in this history: {ps.recipesHistory.Count} dishes here, {count} there; last here {(h == null ? "none" : $"day {h.dayNum} failed {h.failed} stars {h.stars}")}");
                    }));
                    break;
                }
                case Kind.Intercom: { string id = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (DayEnd.LastIntercom == id, $"host's intercom message {id} shows here: last here '{DayEnd.LastIntercom}'"))); break; }
                case Kind.Fame:
                {
                    int level = r.Int(); bool up = r.Bool();
                    Plugin.Instance.StartCoroutine(Check(() =>
                    {
                        bool shown = FameLevelAnimation.Me != null && FameLevelAnimation.Me.gameObject.activeSelf;
                        var fw = GUIKitchen.Me != null ? GUIKitchen.Me.finalWindow : null;
                        bool waits = up && fw != null && fw.IsActive && fw.OnFinalWindowClosing != null;
                        return (ps.fameLevel == level && (shown || waits), $"star {(up ? "won" : "lost")} on the host animates here: level {ps.fameLevel} (host {level}), animation {(shown ? "showing" : waits ? "after the result window" : "not showing")}");
                    }, 1f));
                    break;
                }
                case Kind.Promoted: { string sig = r.Str(); Plugin.Instance.StartCoroutine(Check(() =>
                    (DayEnd.PromotedSig() == sig, $"promoted products match the host's: {sig} there, {DayEnd.PromotedSig() ?? "none"} here"))); break; }
                case Kind.DayStartArm:
                    dayStarted = false;
                    if (Game.CurrentGameService?.DayFlow is DayFlowManager df) { df.DayStarted -= OnDayStarted; df.DayStarted += OnDayStarted; }
                    break;
                case Kind.DayStart: Plugin.Instance.StartCoroutine(Check(() => (dayStarted, $"a new day on the host starts this game's day too (perk resets): {dayStarted}"))); break;
                case Kind.Summary: { int dayNum = r.Int(); bool contest = r.Bool(); Plugin.Instance.StartCoroutine(Summary(dayNum, contest)); break; }
                case Kind.Bankrupt: Plugin.Instance.StartCoroutine(Bankrupt()); break;
                case Kind.Counters:
                    hostPlates = ps.dailyBrokenPlates; hostBottles = ps.dailyBrokenBottles; hostDistance = ps.DailyDistance;
                    Plugin.Instance.StartCoroutine(Check(() =>
                        (ps.dailyBrokenPlates >= hostPlates + 1f && ps.dailyBrokenBottles >= hostBottles + 1f && ps.DailyDistance >= hostDistance + 5f,
                         $"client's broken plate, bottle and 5 m walked count here: plates +{ps.dailyBrokenPlates - hostPlates}, bottles +{ps.dailyBrokenBottles - hostBottles}, distance +{ps.DailyDistance - hostDistance:0.0} m"), 4f));
                    break;
                case Kind.Done: Finish(self: false); break;
            }
        }

        private static void OnDayStarted() => dayStarted = true;

        private static IEnumerator Quests(string sig)
        {
            yield return Check(() => (DayEnd.LocalQuestSig() == sig, $"daily quests match the host's: {sig} there, {DayEnd.LocalQuestSig() ?? "none"} here"));
            var open = Game.CurrentClassicGameService?.DailyQuests?.CurrentQuestsRead.FirstOrDefault(q => q != null && !q.Completed);
            if (open == null) { Skip("client can't tick a quest itself", "every quest is done"); yield break; }
            open.Completed = true;
            Report(!open.Completed, $"client can't tick a quest itself: {open.DailyQuestData?.ID} {(open.Completed ? "ticked" : "still open")}");
        }

        private static IEnumerator Summary(int dayNum, bool contest)
        {
            var gk = GUIKitchen.Me;
            var ps = PlayerStats.Me;
            yield return Check(() => (ps.dayHistory.Any(d => d != null && d.dayNum == dayNum) && gk != null && (gk.daySummary.IsActive || gk.contestSummary.IsActive),
                $"host's day {dayNum} summary opens here: in history {ps.dayHistory.Any(d => d != null && d.dayNum == dayNum)}, day window {gk != null && gk.daySummary.IsActive}, contest window {gk != null && gk.contestSummary.IsActive}"));
            if (gk == null) yield break;
            if (contest || !gk.daySummary.IsActive) { Skip("client's XP summary after the day summary", "a contest result or no day window here"); yield break; }
            gk.daySummary.Accept();
            yield return new WaitForSecondsRealtime(2f);
            var windows = HarmonyLib.Traverse.Create(gk.experienceController).Field("windowsInAppearingOrder").GetValue<List<GUIGenericWindow>>();
            bool showing = windows != null && windows.Any(w => w != null && w.IsActive);
            Report(!gk.experienceController.Ended && showing, $"client's XP summary follows the day summary: showing {showing}, ended {gk.experienceController.Ended}");
            foreach (var w in windows ?? new List<GUIGenericWindow>()) if (w != null && w.IsActive) w.CloseWindow();
            yield return new WaitForSecondsRealtime(3f);
            foreach (var w in windows ?? new List<GUIGenericWindow>()) if (w != null && w.IsActive) w.CloseWindow();   // a window the flow opened next
            yield return new WaitForSecondsRealtime(2f);
            Report(gk.experienceController.Ended, $"client's XP flow ends without perk, skill or recipe picks: ended {gk.experienceController.Ended}");
        }

        private static IEnumerator Bankrupt()
        {
            yield return Check(() =>
            {
                bool shown = BankruptAnimation.Me != null && BankruptAnimation.Me.gameObject.activeSelf;
                bool locked = Game.KitchenServices.KitchenInput.IsLocked;
                return (shown && locked, $"host's bankruptcy shows here: animation {shown}, input locked {locked}");
            });
            // back to playing, for whatever runs after the check
            Game.KitchenServices.KitchenInput.IsLocked = false;
            if (BankruptAnimation.Me != null) BankruptAnimation.Me.Hide();
        }
    }
}
