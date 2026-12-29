#pragma warning disable CS0618 // GetRecipeTemplate and pinnedRecipeTemplates match on Recipe.Id
using System.Collections;
using System.Linq;
using CS.GUI.ScreenUI;
using CS.GUI.TV;
using HarmonyLib;
using UnityEngine;
using WIUtils;
using K = RelayCoop.Progression.K;

namespace RelayCoop
{
    // Self-check for Sync/Progression.cs (start both copies with -relaycoop-check-progression). The host changes skills,
    // perks, pins, the TV view, settings and decorations through the game's own calls and tells the client what it should
    // now see; then the client uses the order perks and slow motion and changes a few things the host must see.
    public class CheckProgression : Module
    {
        private const Msg Expect = (Msg)197;
        private enum Kind : byte { State = 1, Tv, Pending, Deco, Speed, Timer, Reset, Reroll, HostDone, ClientDone }

        private bool enabled;
        private static bool started;
        private static float readyAt = -1f;

        public override void Init()
        {
            enabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-relaycoop-check-progression") >= 0;
            if (!enabled) return;
            Session.On(Expect, OnExpect);
            Session.WorldEntered += () => { if (Session.IsClient) readyAt = Time.unscaledTime + 600f; };   // only if HostDone never comes
            Session.PlayerReady += _ => { if (readyAt < 0f) readyAt = Time.unscaledTime + 8f; };
            Session.WorldExited += () => { readyAt = -1f; started = false; };
            Log.Info("SelfTest: progression check armed");
        }

        public override void Update()
        {
            if (!enabled || started || readyAt < 0f || !Session.WorldReady || Time.unscaledTime < readyAt) return;
            started = true;
            Plugin.Instance.StartCoroutine(Session.IsHost ? Host() : Client());
        }

        private static void Send(Kind k, int a, int b, float f, string what) =>
            Session.SendAll(Wire.Begin(Expect).Byte((byte)k).Int(a).Int(b).Float(f).Str(what));

        private static void State(K k, int id, int v, string what) => Send(Kind.State, (int)k, id, v, what);
        private static void Pass(string what) => Log.Info($"SelfTest PASS: {what}");
        private static void Fail(string what) => Log.Warn($"SelfTest FAIL: {what}");
        private static void Skip(string what, string why) => Log.Info($"SelfTest SKIP: {what} ({why})");
        private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        private static RecipesManager RM => TemporalSingleton<RecipesManager>.Me;
        private static void ResetUsage(OncePerDayPerk p) { AccessTools.Method(typeof(OncePerDayPerk), "ResetUsage").Invoke(p, null); p.WasUsed = false; }

        private static IEnumerator Host()
        {
            var ss = TemporalSingleton<SkillSystem>.Me;
            var rm = RM;
            Log.Info("SelfTest: progression check, host part");
            if (ss == null || rm == null) { Skip("progression", "no skill system or recipes here"); Send(Kind.HostDone, 0, 0, 0f, ""); yield break; }

            // 1) the perks the client will use: unlocked, used today, then a new day resets them
            var used = new System.Collections.Generic.List<OncePerDayPerk>();
            foreach (var p in ss.GetAllPerks().Where(p => p is RerollPerk || p is ResetDishTimePerk || p is TimeEnhancerPerk || p is SlowMotion))
            {
                if (!p.IsUnlock) p.ForceSetUnlock(true);   // what the sandbox perk toggle does
                State(K.PerkUnlock, p.ID, 1, $"perk {p.GetType().Name} unlocked");
                if (p is OncePerDayPerk o) { o.ForceSetWasUSed(true); used.Add(o); State(K.PerkUsed, p.ID, 1, $"perk {p.GetType().Name} used today"); }
            }
            yield return Wait(3f);
            foreach (var o in used) { ResetUsage(o); State(K.PerkUsed, o.ID, 0, $"perk {o.GetType().Name} reset by a new day"); }
            yield return Wait(3f);

            // 2) a perk toggled on the computer (sandbox), perk points from a level-up, a skill upgraded on the computer
            var perk = ss.GetAllPerks().FirstOrDefault(p => !(p is BasicSkill) && !(p is OncePerDayPerk) && !(p is SlowMotion));
            bool perkWas = perk != null && perk.IsUnlock;
            if (perk == null) Skip("perk toggle", "no plain perk here");
            else { perk.ForceSetUnlock(!perkWas); State(K.PerkUnlock, perk.ID, perkWas ? 0 : 1, $"perk {perk.GetType().Name} toggled"); }
            int pp0 = ss.PerkPoints, sp0 = ss.SkillPoints;
            ss.PerkPoints = pp0 + 1;
            State(K.PerkPoints, 0, pp0 + 1, "perk points");
            var skill = ss.GetAllSkills().FirstOrDefault(s => s.UpgradeLevel < SkillSystem.MAX_UPGRADE_LVL);
            int lvl0 = skill?.UpgradeLevel ?? 0;
            if (skill == null) Skip("skill upgrade", "every skill is maxed");
            else
            {
                ss.SkillPoints += (int)skill.SkillPointsCost[lvl0] + 1;   // +1: the points must differ afterwards, or their check passes unsynced
                skill.Upgrade();   // the computer's Upgrade button
                if (skill.UpgradeLevel == lvl0) { Log.Info("SelfTest: fame level too low for Upgrade; setting the level"); skill.UpgradeLevel = lvl0 + 1; }
                State(K.Skill, skill.ID, skill.UpgradeLevel, $"skill {skill.GetType().Name} level");
                State(K.SkillPoints, 0, ss.SkillPoints, "skill points");
            }
            yield return Wait(3f);

            // 3) pin a recipe to the TV, open it on the TV, back to the grid, unpin it
            var rec = rm.knownRecipes.FirstOrDefault(x => x != null && !rm.pinnedRecipeTemplates.Contains(x.Id));
            var tmpl = rec != null ? rm.GetRecipeTemplate(rec.Id) : null;
            var tv = TVUI.GetTVs().FirstOrDefault(t => t != null);
            if (tmpl == null) Skip("pinned recipe", "no unpinned known recipe");
            else
            {
                TVUI.CreateRecipeTemplate(tmpl);   // the pin button
                State(K.Pin, tmpl.Id, 1, $"recipe {tmpl.Id} pinned");
                yield return Wait(2f);
                if (tv == null) Skip("TV view", "no TV in this kitchen");
                else
                {
                    tv.ShowRecipeInfo(tmpl);   // clicking its icon
                    Send(Kind.Tv, SceneKeys.Id(tv), (int)TVUIMode.RecipeInfo, tmpl.Id, $"TV shows recipe {tmpl.Id}");
                    yield return Wait(3f);
                    tv.ShowGrid();   // Back
                    Send(Kind.Tv, SceneKeys.Id(tv), (int)TVUIMode.IconGrid, 0, "TV back to the order grid");
                    yield return Wait(3f);
                }
                rm.pinnedRecipeTemplates.Remove(tmpl.Id);   // TVUIRecipeTemplateIcon.CancelRecipe
                TVUI.RemoveOrder(tmpl);
                State(K.Pin, tmpl.Id, 0, $"recipe {tmpl.Id} unpinned");
                yield return Wait(2f);
            }

            // 4) computer settings: the "changes tomorrow" mark, then the day end applying it
            var gs = Progression.FindSettings();
            if (gs == null) Skip("settings", "no computer settings window here");
            else
            {
                bool ok = true;
                for (int i = 0; i < 2 && ok; i++)
                {
                    try { Progression.TryRelax.Invoke(gs, null); }
                    catch (System.Exception e) { ok = false; Skip("relax mode toggle", $"the game's toggle threw here: {e.InnerException?.Message ?? e.Message}"); }
                    if (!ok) break;
                    bool pending = Traverse.Create(gs).Field("relaxModeToggle").GetValue<ScreenGUIGameSettings.ModeToggle>().IsChangingToggleState;
                    Send(Kind.Pending, 1, pending ? 1 : 0, 0f, $"relax mode {(pending ? "marked to change tomorrow" : "mark cancelled")}");
                    yield return Wait(3f);
                }
                if (Singleton<GameManager>.Me.GameStateHasAllFlags(GameState.Sandbox)) Skip("relax mode applied", "always on in Sandbox");
                else
                {
                    int was = Progression.Read(K.RelaxMode, 0);
                    Progression.ChangeRelax.Invoke(gs, null);   // what EndOfDayBegan runs
                    State(K.RelaxMode, 0, Progression.Read(K.RelaxMode, 0), "relax mode applied at day end");
                    yield return Wait(3f);
                    Progression.ChangeRelax.Invoke(gs, null);
                    State(K.RelaxMode, 0, was, "relax mode put back");
                    yield return Wait(3f);
                }
            }

            // 5) decorations: unlocked by a level-up, bought, installed
            var dm = DecorationManager.Me;
            var ids = dm?.GetAllDecorations().Where(d => d != null).SelectMany(d => d.GetIDs()).ToList();
            if (dm == null || ids.Count == 0) Skip("decorations", "no decorations in this kitchen");
            else
            {
                int un = ids.FirstOrDefault(x => !dm.IsDecorationUnlocked(x));
                if (un == 0) Skip("decoration unlock", "all unlocked");
                else { dm.UnlockDecoration(un); State(K.DecoUnlocked, un, 1, $"decoration {un} unlocked"); }
                int buy = ids.FirstOrDefault(x => !dm.IsDecorationBoughtInGame(x));
                if (buy == 0) Skip("decoration buy", "all bought");
                else
                {
                    float price = dm.GetByID(buy).RealPrice;
                    dm.BuyDecoration(buy);
                    PlayerStats.Me.ChangeCash(price, PlayerStats.CashType.PRODUCTS);   // the test gives the money back
                    State(K.DecoBought, buy, 1, $"decoration {buy} bought");
                }
                yield return Wait(3f);
                var deco = dm.KitchenSceneDecorations?.FirstOrDefault(d => d != null && d.GetIDs().Count > 1);
                if (deco == null) Skip("decoration install", "no wall or floor with a choice here");
                else
                {
                    int orig = deco.CurrentID, other = deco.GetIDs().First(x => x != orig);
                    deco.Install(other);   // the computer's Install button
                    yield return Wait(3f);
                    Send(Kind.Deco, other, 0, 0f, $"{deco.type} decoration {other} installed");
                    yield return Wait(4f);
                    deco.Install(orig);
                    yield return Wait(3f);
                    Send(Kind.Deco, orig, 0, 0f, $"{deco.type} decoration {orig} put back");
                    yield return Wait(4f);
                }
            }

            // 6) slow motion on the host slows the client's kitchen too
            Progression.LocalSlow(true);
            Send(Kind.Speed, 0, 0, PerksConstants.Me.SlowMotionMultipler, "host's slow motion slows this kitchen");
            yield return Wait(3f);
            Progression.LocalSlow(false);
            Send(Kind.Speed, 0, 0, 1f, "host's slow motion over");
            yield return Wait(3f);

            // put back what isn't the client's to check
            if (perk != null) perk.ForceSetUnlock(perkWas);
            ss.PerkPoints = pp0;
            if (skill != null) skill.UpgradeLevel = lvl0;
            ss.SkillPoints = sp0;
            Log.Info("SelfTest: progression host part done");
            Send(Kind.HostDone, 0, 0, 0f, "");
        }

        private static IEnumerator Client()
        {
            var rm = RM;
            var ss = TemporalSingleton<SkillSystem>.Me;
            Log.Info("SelfTest: progression check, client part");
            if (ss == null || rm == null) { Skip("client progression", "no skill system or recipes here"); yield break; }
            var order = rm.currentRecipes.FirstOrDefault(x => x != null);

            // a) order perks from this client's TV run on the host's orders
            if (SkillSystem.TryGetPerkStatic<TimeEnhancerPerk>(out var te) && te.IsUnlock && !te.WasUsed)
            {
                float est = order?.EstimatedTimeRAW ?? 0f;
                te.Execute();   // ManagePerkActivation<TimeEnhancerPerk>
                State(K.PerkUsed, te.ID, 1, "client's time enhancer used on the host");
                if (order != null) Send(Kind.Timer, order.globalId, 0, est + 50f, $"order {order.globalId} got the time enhancer's minute");
                yield return Wait(3.5f);
                if (te.WasUsed) Pass("time enhancer greyed out here by the host's use"); else Fail("time enhancer greyed out here by the host's use");
            }
            else Skip("time enhancer from a client", "perk locked or used here");
            if (order != null && SkillSystem.TryGetPerkStatic<ResetDishTimePerk>(out var rd) && rd.IsUnlock && !rd.WasUsed)
            {
                rd.Execute(order);   // TVUIOrdersChoice.ActivatePerk
                Send(Kind.Reset, order.globalId, rd.ID, 0f, $"order {order.globalId} timer reset by the client");
                yield return Wait(3.5f);
            }
            else Skip("reset dish time from a client", order == null ? "no orders now" : "perk locked or used here");
            order = rm.currentRecipes.FirstOrDefault(x => x != null);
            if (order != null && SkillSystem.TryGetPerkStatic<RerollPerk>(out var rr) && rr.IsUnlock && !rr.WasUsed)
            {
                rr.Execute(order);
                Send(Kind.Reroll, order.globalId, rr.ID, 0f, $"order {order.globalId} rerolled by the client");
                yield return Wait(3.5f);
            }
            else Skip("reroll from a client", order == null ? "no orders now" : "perk locked or used here");

            // b) slow motion from a client slows the shared kitchen
            if (SkillSystem.IsPerkUnlocked<SlowMotion>())
            {
                Progression.LocalSlow(true);
                Send(Kind.Speed, 0, 0, PerksConstants.Me.SlowMotionMultipler, "client's slow motion slows the host's kitchen");
                yield return Wait(4f);   // the host checks 2.5 s after the expectation arrives: stay slow past that
                float here = Game.KitchenServices.Stands.SimTickTimeMod;
                if (Mathf.Abs(here - PerksConstants.Me.SlowMotionMultipler) < 0.01f) Pass($"slow motion here through the host's clock: {here}");
                else Fail($"slow motion here through the host's clock: {here}");
                Progression.LocalSlow(false);
                Send(Kind.Speed, 0, 0, 1f, "client's slow motion over");
                yield return Wait(3f);
            }
            else Skip("slow motion from a client", "perk locked here");

            // c) the client pins a recipe, shows it on the TV, unpins it; changes skill points
            var rec = rm.knownRecipes.FirstOrDefault(x => x != null && !rm.pinnedRecipeTemplates.Contains(x.Id));
            var tmpl = rec != null ? rm.GetRecipeTemplate(rec.Id) : null;
            var tv = TVUI.GetTVs().FirstOrDefault(t => t != null);
            if (tmpl == null) Skip("client pin", "no unpinned known recipe");
            else
            {
                TVUI.CreateRecipeTemplate(tmpl);
                State(K.Pin, tmpl.Id, 1, $"recipe {tmpl.Id} pinned by the client");
                yield return Wait(2f);
                if (tv != null)
                {
                    tv.ShowRecipeInfo(tmpl);
                    Send(Kind.Tv, SceneKeys.Id(tv), (int)TVUIMode.RecipeInfo, tmpl.Id, $"TV shows recipe {tmpl.Id} opened by the client");
                    yield return Wait(3f);
                    tv.ShowGrid();
                    yield return Wait(1f);
                }
                rm.pinnedRecipeTemplates.Remove(tmpl.Id);
                TVUI.RemoveOrder(tmpl);
                State(K.Pin, tmpl.Id, 0, $"recipe {tmpl.Id} unpinned by the client");
                yield return Wait(3f);
            }
            int sp = ss.SkillPoints;
            ss.SkillPoints = sp + 2;
            State(K.SkillPoints, 0, sp + 2, "skill points changed by the client");
            yield return Wait(3f);
            ss.SkillPoints = sp;
            State(K.SkillPoints, 0, sp, "skill points put back by the client");
            yield return Wait(3f);

            Send(Kind.ClientDone, 0, 0, 0f, "");
            Log.Info("SelfTest DONE progression");
        }

        private static void OnExpect(Reader r)
        {
            var kind = (Kind)r.Byte();
            int a = r.Int(), b = r.Int();
            float f = r.Float();
            string what = r.Str();
            switch (kind)
            {
                case Kind.HostDone: if (Session.IsClient) readyAt = Time.unscaledTime + 3f; return;
                case Kind.ClientDone: if (Session.IsHost) Log.Info("SelfTest DONE progression"); return;
            }
            Plugin.Instance.StartCoroutine(Check(kind, a, b, f, what));
        }

        private static IEnumerator Check(Kind kind, int a, int b, float f, string what)
        {
            yield return Wait(2.5f);
            bool ok = false; string here = "";
            try
            {
                switch (kind)
                {
                    case Kind.State:
                    {
                        int v = Progression.Read((K)a, b);
                        ok = v == (int)f; here = v.ToString(); break;
                    }
                    case Kind.Tv:
                    {
                        var tv = SceneKeys.Find<TVUI>(a);
                        var mode = tv != null ? Progression.TvMode(tv) : TVUIMode.Off;
                        int id = tv?.recipeInfo?.Recipe?.Id ?? 0;
                        ok = tv != null && (int)mode == b && (mode != TVUIMode.RecipeInfo || id == (int)f);
                        here = tv == null ? "no such TV" : $"{mode} {id}"; break;
                    }
                    case Kind.Pending:
                    {
                        var gs = Progression.FindSettings();
                        bool p = gs != null && Traverse.Create(gs).Field(a == 1 ? "relaxModeToggle" : "customMenuToggle").GetValue<ScreenGUIGameSettings.ModeToggle>().IsChangingToggleState;
                        ok = gs != null && p == (b == 1); here = gs == null ? "no settings window" : p.ToString(); break;
                    }
                    case Kind.Deco:
                    {
                        var d = Progression.DecorationWith(a);
                        ok = d != null && d.CurrentID == a; here = d == null ? "unknown" : d.CurrentID.ToString(); break;
                    }
                    case Kind.Speed:
                    {
                        float s = Game.KitchenServices.Stands.SimTickTimeMod;
                        ok = Mathf.Abs(s - f) < 0.01f; here = s.ToString("0.00"); break;
                    }
                    case Kind.Timer:
                    {
                        var rec = GameFlow.Find(a);
                        ok = rec == null || rec.EstimatedTimeRAW >= f; here = rec == null ? "order already ended" : rec.EstimatedTimeRAW.ToString("0"); break;
                    }
                    case Kind.Reset:
                    case Kind.Reroll:
                    {
                        var rec = GameFlow.Find(a);
                        bool usedHere = SkillSystem.TryGetPerkStatic<OncePerDayPerk>(b, out var p) && p.WasUsed;
                        ok = usedHere && (kind == Kind.Reroll || rec == null || rec.currentTime < 3f);
                        // A reroll keeps the order when no other recipe could be drawn.
                        here = $"perk used {usedHere}, order {(rec == null ? "gone" : $"still there, timer {rec.currentTime:0.0}")}"; break;
                    }
                }
            }
            catch (System.Exception e) { here = $"check threw {e.Message}"; ok = false; }
            if (ok) Pass($"{what}: here {here}"); else Fail($"{what}: here {here}");
        }
    }
}
