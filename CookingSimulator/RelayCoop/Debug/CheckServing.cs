#pragma warning disable CS0618 // Recipe.Id is what UpgradeRecipe and the order messages match on
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CS.GUI.TV;
using Newtonsoft.Json;
using Recipes;
using Recipes.Scoring;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Self-check for the serving sync (start both copies with -relaycoop-check-serving). The host goes first: it starts,
    // cancels, rides out and upgrades orders and locks a plate, then tells the client what it should see. The client then
    // refunds, cancels and upgrades from its side and tells the host. Side effects on the host's save: one recipe
    // upgraded per side and today's "no refunds" quest failed.
    public class CheckServing : Module
    {
        private const Msg Expect = (Msg)195;
        private enum Kind : byte { There = 1, Gone = 2, Riding = 3, Plate = 4, Upgraded = 5, DayEnding = 6, ForClient = 7, HostDone = 8, Refunded = 9, ClientUpgraded = 10, ClientDone = 11 }

        private bool enabled;
        private static bool started;
        private static float readyAt = -1f;
        private static int clientCancel, clientUpgrade;

        private static RecipesManager RM => TemporalSingleton<RecipesManager>.Me;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-serving") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; };
            Log.Info("CheckServing: armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Session.IsHost ? RunHost() : RunClient());
        }

        private static void Send(Kind k, int a, int b = 0, string what = "") => Session.SendAll(Wire.Begin(Expect).Byte((byte)k).Int(a).Int(b).Str(what));
        private static void Pass(bool ok, string what) { if (ok) Log.Info($"SelfTest PASS: {what}"); else Log.Warn($"SelfTest FAIL: {what}"); }
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");

        private static Recipe Start(Recipe template)
        {
            var r = template != null ? RM?.StartRecipe(template, -1f, shouldNotify: false) : null;
            if (r != null) Log.Info($"CheckServing: started order {r.globalId} ({template.name})");
            return r;
        }

        // The TV's red cross, as a click does it.
        private static bool CancelWithX(Recipe r)
        {
            var icon = Object.FindObjectsByType<TVUIOrderIcon>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(i => i.GetRecipe() == r);
            if (icon == null) return false;
            icon.CancelRecipe();
            return true;
        }

        private static List<Recipe> Upgradable(RecipesManager rm) => rm.knownRecipes
            .Where(x => x != null && x.UpgradeID != -1 && rm.GetRecipeTemplate(x.UpgradeID) is Recipe u && !rm.knownRecipes.Contains(u)).ToList();

        // ------------------------------------------------------------------ host

        private static IEnumerator RunHost()
        {
            var rm = RM;
            Log.Info("CheckServing: host starts");

            // Rules the host applies to what clients send.
            var em = Singleton<EventsManager>.Me;
            bool contest = em.ContestDay;
            em.ContestDay = true;
            bool allowed = GameFlow.ServeSkipAllowed();
            em.ContestDay = contest;
            Pass(!allowed, "host refuses a client's serve skip on a contest day");

            var h = new RecipeHistory { dishComponentsScores = new List<ComponentScoreData> { new ComponentScoreData { tasteScoreWeight = 1f, finalTasteScore = 0.5f } } };
            var back = JsonConvert.DeserializeObject<RecipeHistory>(JsonConvert.SerializeObject(h, SaveUtility.JsonSerializerSettings), NetSaveBinder.JsonSettings);
            var comps = GameFlow.Components(back);
            Pass(comps.Count == 1 && comps[0].ComponentBasicData.finalTasteScore == 0.5f,
                $"a client's dish keeps its component scores for the perfect-dish quests ({comps.Count} component)");
            Skip("overtime notification removed when another player ends the order", "needs an order past its time; the notification panel is not readable from here");
            Skip("client scoring uses host skills, perks and menu promotions", "belongs to the perk/skill and menu sync");

            var template = rm?.knownRecipes?.FirstOrDefault(x => x != null && x.UpgradeID == -1) ?? rm?.knownRecipes?.FirstOrDefault(x => x != null);
            if (template == null) { Skip("order checks", "no known recipe in this kitchen"); Send(Kind.HostDone, 0); yield break; }

            // 1) the red cross on the host's TV ends the order everywhere
            var a = Start(template);
            yield return new WaitForSecondsRealtime(2f);
            if (a != null) Send(Kind.There, a.globalId, 0, "host's order before its red cross");   // else "gone" passes for an order that never arrived
            if (a != null && CancelWithX(a)) { Send(Kind.Gone, a.globalId, 0, "order cancelled with the host's red cross"); yield return new WaitForSecondsRealtime(2f); }
            else Skip("host's red cross", "no TV icon for the order in this kitchen");

            // 2) a plate riding out on the host: the client's tablet won't offer that order
            var b = Start(template);
            yield return new WaitForSecondsRealtime(2f);
            if (b != null)
            {
                b.duringCheckout = true;   // as CheckoutTranporter.StartTransport does
                GameFlow.LocalCheckoutStarted(b);
                Send(Kind.Riding, b.globalId);
                yield return new WaitForSecondsRealtime(3f);
                b.duringCheckout = false;
                rm.currentRecipes.Remove(b); TVUI.RemoveOrder(b);
                GameFlow.LocalOrderEnded(b, failed: false, scored: false, score: null);
            }

            // 3) a plate on the host's checkout can't be grabbed on the client
            var plate = Object.FindObjectsByType<Container>(FindObjectsSortMode.None).FirstOrDefault(c => c.GlobalId != 0 && ReferenceEquals(Movables.Find(c.GlobalId), c));
            if (plate == null) Skip("checkout plate lock", "no shared container here");
            else
            {
                Serving.LockPlate(plate);
                Send(Kind.Plate, plate.GlobalId, 1, plate.name);
                yield return new WaitForSecondsRealtime(3f);
                Serving.LockPlate(null);
                Send(Kind.Plate, plate.GlobalId, 0, plate.name);
                yield return new WaitForSecondsRealtime(3f);
            }

            // 4) an order for the client's red cross
            var c1 = Start(template);
            // 5) upgrades with an open order: the host's, then one for the client
            var up = Upgradable(rm);
            Recipe mine = up.Count > 0 ? Start(up[0]) : null, theirs = up.Count > 1 ? Start(up[1]) : null;
            yield return new WaitForSecondsRealtime(2f);
            if (c1 != null) Send(Kind.ForClient, c1.globalId, 0);
            if (mine == null) Skip("host upgrades a recipe with an open order", "no upgradable recipe known here");
            else
            {
                int old = mine.globalId, upId = up[0].UpgradeID;
                bool threw = false;
                // The game's own swap scores the old order with no plate, which throws in some builds (single player too).
                try { rm.UpgradeRecipe(up[0], payCP: false, notifyProducts: true, notifyRecipe: false); }
                catch (System.Exception e) { threw = true; Skip("host upgrades a recipe with an open order", $"the game's UpgradeRecipe threw: {e.GetType().Name}"); }
                var repl = rm.currentRecipes.Where(x => x != null && x.Id == upId).ToList();
                if (!threw) Pass(repl.Count == 1 && GameFlow.Find(old) == null, $"host's upgrade swapped its open order ({repl.Count} replacement)");
                yield return new WaitForSecondsRealtime(1f);
                if (!threw && repl.Count == 1) Send(Kind.Upgraded, old, repl[0].globalId, $"{upId}");
            }
            if (theirs != null) Send(Kind.ForClient, theirs.globalId, 1, $"{up[1].Id}");
            else Skip("client upgrades a recipe with an open order", "fewer than two upgradable recipes known here");
            yield return new WaitForSecondsRealtime(2f);

            // 6) the day's end settles open result windows on every copy
            Serving.HostDayEnding();
            Send(Kind.DayEnding, 0);
            yield return new WaitForSecondsRealtime(3f);
            Send(Kind.HostDone, 0);
        }

        // ------------------------------------------------------------------ client

        private static IEnumerator RunClient()
        {
            var rm = RM;
            Log.Info("CheckServing: client starts");

            // 1) a refund in the client's result window reaches the host's quests
            Serving.SendResult(new RecipeScoreData { ID = rm?.knownRecipes?.FirstOrDefault()?.Id ?? 0, stars = 3, fameDelta = -2 }, refund: true);
            Send(Kind.Refunded, 0);
            yield return new WaitForSecondsRealtime(1f);

            // 2) the client's red cross ends the order on the host
            var c = GameFlow.Find(clientCancel);
            if (c == null) Skip("client's red cross", "no order from the host");
            else if (CancelWithX(c)) Send(Kind.Gone, clientCancel, 0, "order cancelled with the client's red cross");
            else Skip("client's red cross", "no TV icon for the order in this kitchen");
            yield return new WaitForSecondsRealtime(1f);

            // 3) the client upgrades a recipe with an open order: the host swaps it once, for everyone
            var o = GameFlow.Find(clientUpgrade);
            var tmpl = o != null ? rm.GetRecipeTemplate(o.Id) : null;
            if (tmpl == null) Skip("client upgrades a recipe with an open order", "no order from the host");
            else
            {
                int upId = tmpl.UpgradeID;
                rm.UpgradeRecipe(tmpl, payCP: false, notifyProducts: true, notifyRecipe: false);
                Pass(GameFlow.Find(clientUpgrade) != null, "client's own upgrade keeps the open order until the host swaps it");
                Send(Kind.ClientUpgraded, clientUpgrade, upId);
                yield return new WaitForSecondsRealtime(4f);
                var repl = rm.currentRecipes.Where(x => x != null && x.Id == upId).ToList();
                Pass(GameFlow.Find(clientUpgrade) == null && repl.Count == 1, $"client sees the host's single replacement order ({repl.Count})");
            }
            yield return new WaitForSecondsRealtime(4f);
            Send(Kind.ClientDone, 0);
            Log.Info("SelfTest DONE serving");
        }

        // ------------------------------------------------------------------ checks

        private static void OnExpect(Reader r)
        {
            var kind = (Kind)r.Byte();
            int a = r.Int(), b = r.Int();
            string what = r.Str();
            switch (kind)
            {
                case Kind.There: Pass(GameFlow.Find(a) != null, $"{what}: there here"); break;
                case Kind.Gone: Later(() => (GameFlow.Find(a) == null, $"{what}: gone here")); break;
                case Kind.Riding: Later(() =>
                {
                    var rec = GameFlow.Find(a);
                    return (rec != null && rec.duringCheckout && !Serving.MayServe(rec), $"order riding out on P{r.Origin + 1} can't be served here ({(rec == null ? "missing" : "riding " + rec.duringCheckout)})");
                }); break;
                case Kind.Plate: Later(() =>
                {
                    var m = Movables.Find(a);
                    int by = Serving.LockedBy(m);
                    return (m != null && (by >= 0) == (b == 1), $"{what} {(b == 1 ? "locked" : "free again")} here (locked by {(by < 0 ? "nobody" : "P" + (by + 1))})");
                }); break;
                case Kind.Upgraded: Later(() =>
                {
                    int upId = int.Parse(what);
                    var repl = RM.currentRecipes.Where(x => x != null && x.Id == upId).ToList();
                    return (GameFlow.Find(a) == null && GameFlow.Find(b) != null && repl.Count == 1, $"host's upgrade swapped the order here with the host's id ({repl.Count} replacement)");
                }, 3f); break;
                case Kind.DayEnding: Later(() => (Serving.DayEndings > 0, $"day-end settle reached this copy ({Serving.DayEndings})")); break;
                case Kind.ForClient: if (b == 0) clientCancel = a; else clientUpgrade = a; break;
                case Kind.HostDone: if (Session.IsClient && !started) readyAt = Time.unscaledTime + 2f; break;
                case Kind.Refunded: if (Session.IsHost) Later(() => (Serving.ClientRefunds > 0, $"client's refund reached the host's quests ({Serving.ClientRefunds})")); break;
                case Kind.ClientUpgraded: if (Session.IsHost) Later(() =>
                {
                    var repl = RM.currentRecipes.Where(x => x != null && x.Id == b).ToList();
                    return (GameFlow.Find(a) == null && repl.Count == 1, $"client's upgrade swapped the order once on the host ({repl.Count} replacement)");
                }, 3f); break;
                case Kind.ClientDone: if (Session.IsHost) Plugin.Instance.StartCoroutine(Done()); break;
            }
        }

        private static IEnumerator Done()
        {
            yield return new WaitForSecondsRealtime(5f);
            Log.Info("SelfTest DONE serving");
        }

        private static void Later(System.Func<(bool ok, string what)> check, float wait = 2f) => Plugin.Instance.StartCoroutine(Check(check, wait));

        private static IEnumerator Check(System.Func<(bool ok, string what)> check, float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            (bool ok, string what) res = (false, "check threw");
            try { res = check(); } catch (System.Exception e) { res = (false, $"check threw {e.Message}"); }
            Pass(res.ok, res.what);
        }
    }
}
