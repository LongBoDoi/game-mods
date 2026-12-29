#pragma warning disable CS0618 // GetRecipeTemplate and pinnedRecipeTemplates match on Recipe.Id
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CS.GUI.ScreenUI;
using CS.GUI.TV;
using HarmonyLib;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    internal static class ProgressMsg
    {
        public const Msg State = (Msg)160;      // any -> all, reliable: changed records [kind][id][value] to the end (host -> joiner: all of them)
        public const Msg PerkUse = (Msg)161;    // client -> host, reliable: order perk (0 reroll, 1 reset time, 2 time enhancer), order globalId (-1 none)
        public const Msg Slow = (Msg)162;       // client -> host, reliable: slow motion on/off
        public const Msg Setting = (Msg)163;    // any -> all, reliable: computer setting toggle clicked (0 custom menu, 1 relax mode)
        public const Msg TvView = (Msg)164;     // any -> all, reliable: TV key, mode (0 grid, 1 order, 2 pinned template), globalId / recipe id
        public const Msg Decoration = (Msg)165; // any -> all, reliable: decoration id installed
    }

    // The restaurant's progression is one shared state: skills, perks (owned, used today), skill/perk points, pinned recipe
    // templates, bought/unlocked decorations and the computer settings. Anyone may change it from any menu; every game
    // polls it and sends what changed, so every mutation path is covered without patching each one. Host-only values
    // (perk points from level-ups, the applied settings) are taken only from the host.
    // Order perks and slow motion change the host's orders and clock, so a client asks the host to run them.
    // The TV is one physical screen: what it shows is shared. Installing a decoration is replayed everywhere.
    public class Progression : Module
    {
        internal enum K : byte
        {
            SkillPoints, PerkPoints, ResetCounts, Skill, PerkUnlock, PerkUsed, PerkBought, Pin, DecoBought, DecoUnlocked, CustomMenu, RelaxMode,
        }

        private static Dictionary<long, int> last = new Dictionary<long, int>();
        private static readonly Queue<Action> hostLater = new Queue<Action>();
        private static readonly HashSet<int> slowSlots = new HashSet<int>();
        private static int tick;

        private static readonly AccessTools.FieldRef<SkillSystem, List<int>> boughtPerks = AccessTools.FieldRefAccess<SkillSystem, List<int>>("boughtPerks");
        private static readonly AccessTools.FieldRef<DecorationManager, List<int>> decoBought = AccessTools.FieldRefAccess<DecorationManager, List<int>>("BoughtDecorations");
        private static readonly AccessTools.FieldRef<DecorationManager, List<int>> decoUnlocked = AccessTools.FieldRefAccess<DecorationManager, List<int>>("UnlockedDecorations");
        private static readonly MethodInfo resetUsage = AccessTools.Method(typeof(OncePerDayPerk), "ResetUsage");
        private static readonly MethodInfo tvMode = AccessTools.PropertyGetter(typeof(TVUI), "CurrentMode");
        internal static readonly MethodInfo TryMenu = AccessTools.Method(typeof(ScreenGUIGameSettings), "TryChangeCustomMenuState");
        internal static readonly MethodInfo TryRelax = AccessTools.Method(typeof(ScreenGUIGameSettings), "TryChangeRelaxModeState");
        internal static readonly MethodInfo ChangeMenu = AccessTools.Method(typeof(ScreenGUIGameSettings), "ChangeCustomMenuState");
        internal static readonly MethodInfo ChangeRelax = AccessTools.Method(typeof(ScreenGUIGameSettings), "ChangeRelaxModeState");

        internal static bool Live => Session.WorldReady && GameFlow.SharedWorld;
        private static RecipesManager RM => TemporalSingleton<RecipesManager>.Me;

        public override void Init()
        {
            Session.On(ProgressMsg.State, OnState);
            Session.On(ProgressMsg.PerkUse, OnPerkUse);
            Session.On(ProgressMsg.Slow, OnSlow);
            Session.On(ProgressMsg.Setting, OnSetting);
            Session.On(ProgressMsg.TvView, OnTv);
            Session.On(ProgressMsg.Decoration, OnDecoration);
            Session.NetTick += () => Guard.Run("Progression.Poll", Poll);
            // The loaded kitchen (the host's save, or the snapshot) is the starting point: only later changes are news.
            Session.WorldEntered += () => Guard.Run("Progression.Baseline", () => { last = Build(); tick = 0; });
            Session.WorldExited += () => { hostLater.Clear(); Guard.Run("Progression.SlowExit", EndSlow); };
            Session.PlayerReady += p => Guard.Run("Progression.SendFull", () => SendFull(p));
            Session.PlayerLeft += p => Guard.Run("Progression.SlowLeft", () => { if (slowSlots.Remove(p.Slot)) ApplySlow(); });
            Session.Ended += _ => { hostLater.Clear(); slowSlots.Clear(); };
        }

        public override void Update()
        {
            // Run outside the handler's echo guard, so the order changes they cause are broadcast.
            while (hostLater.Count > 0) Guard.Run("Progression.HostRequest", hostLater.Dequeue());
        }

        // ------------------------------------------------------------------ shared state

        private static long Key(K k, int id) => ((long)k << 32) | (uint)id;

        private static Dictionary<long, int> Build()
        {
            var d = new Dictionary<long, int>();
            var ss = TemporalSingleton<SkillSystem>.Me;
            if (ss != null)
            {
                d[Key(K.SkillPoints, 0)] = ss.SkillPoints;
                d[Key(K.PerkPoints, 0)] = ss.PerkPoints;
                d[Key(K.ResetCounts, 0)] = ss.ResetCount;
                foreach (var s in ss.GetAllSkills()) d[Key(K.Skill, s.ID)] = s.UpgradeLevel;
                foreach (var p in ss.GetAllPerks())
                {
                    if (p is BasicSkill) continue;
                    d[Key(K.PerkUnlock, p.ID)] = p.IsUnlock ? 1 : 0;
                    if (p is OncePerDayPerk o) d[Key(K.PerkUsed, p.ID)] = o.WasUsed ? 1 : 0;
                }
                var bought = boughtPerks(ss);
                if (bought != null) foreach (int id in bought) d[Key(K.PerkBought, id)] = 1;
            }
            var rm = RM;
            if (rm?.pinnedRecipeTemplates != null) foreach (int id in rm.pinnedRecipeTemplates) d[Key(K.Pin, id)] = 1;
            var dm = DecorationManager.Me;
            if (dm != null)
            {
                foreach (int id in decoBought(dm) ?? new List<int>()) d[Key(K.DecoBought, id)] = 1;
                foreach (int id in decoUnlocked(dm) ?? new List<int>()) d[Key(K.DecoUnlocked, id)] = 1;
            }
            var cgs = Game.CurrentClassicGameService;
            if (cgs?.MenuService != null) d[Key(K.CustomMenu, 0)] = cgs.MenuService.IsMenuEnabled ? 2 : 1;
            if (cgs?.StandardTime != null) d[Key(K.RelaxMode, 0)] = cgs.StandardTime.IsRecipeTimeConstrained == false ? 2 : 1;
            return d;
        }

        // What this game has now, for the self-check.
        internal static int Read(K k, int id) => Build().TryGetValue(Key(k, id), out int v) ? v : 0;

        private static bool HostOnly(K k) => k == K.PerkPoints || k == K.CustomMenu || k == K.RelaxMode;

        private static void Poll()
        {
            if (!Live || ++tick % 10 != 0) return;
            var cur = Build();
            var w = Wire.Begin(ProgressMsg.State);
            int n = 0;
            foreach (long k in cur.Keys.Concat(last.Keys).Distinct().OrderBy(x => x))
            {
                cur.TryGetValue(k, out int v);
                last.TryGetValue(k, out int old);
                var kind = (K)(k >> 32);
                if (v == old || (Session.IsClient && HostOnly(kind))) continue;
                w.Byte((byte)kind).Int((int)k).Int(v);
                n++;
            }
            last = cur;
            if (n > 0) Session.SendAll(w);
        }

        // PerkPoints aren't in the save, so a joiner needs this; the TV is shown as the host sees it.
        private static void SendFull(Peer p)
        {
            if (!Session.IsHost || !Live) return;
            var w = Wire.Begin(ProgressMsg.State);
            foreach (var kv in Build().OrderBy(x => x.Key)) w.Byte((byte)(kv.Key >> 32)).Int((int)kv.Key).Int(kv.Value);
            Session.SendTo(p.Slot, w);
            foreach (var tv in TVUI.GetTVs())
                if (tv != null && tvMode != null && (TVUIMode)tvMode.Invoke(tv, null) == TVUIMode.RecipeInfo && tv.recipeInfo?.Recipe != null)
                    Session.SendTo(p.Slot, TvWriter(tv, tv.recipeInfo.Recipe));
        }

        private static bool Valid(K k, int id, int v, bool fromHost)
        {
            bool flag = v == 0 || v == 1;
            switch (k)
            {
                case K.SkillPoints: return v >= 0 && v <= 100000;
                case K.PerkPoints: return fromHost && v >= 0 && v <= 1000;
                case K.ResetCounts: return v >= 0 && v <= 100000;
                case K.Skill: return v >= 0 && v <= BasicSkillMax && SkillSystem.TryGetSkillStatic<BasicSkill>(id, out _);
                case K.PerkUnlock: return flag && SkillSystem.TryGetPerkStatic<BasicPerk>(id, out _);
                case K.PerkUsed: return flag && SkillSystem.TryGetPerkStatic<OncePerDayPerk>(id, out _);
                case K.PerkBought: return flag && (id == SkillSystem.SKILL_POINTS_PERK_ID || SkillSystem.TryGetPerkStatic<BasicPerk>(id, out _));
                case K.Pin: return flag && RM?.GetRecipeTemplate(id) != null;
                case K.DecoBought:
                case K.DecoUnlocked: return flag && DecorationManager.Me != null && DecorationManager.Me.GetByID(id) != null;
                case K.CustomMenu:
                case K.RelaxMode: return fromHost && GameFlow.ClientWorld && (v == 1 || v == 2);
                default: return false;
            }
        }

        private const int BasicSkillMax = SkillSystem.MAX_UPGRADE_LVL;

        private static void OnState(Reader r)
        {
            bool fromHost = r.Origin == 0, refresh = false;
            // The host returns what it took to the sender: when two players change one value at once, everyone ends with the host's.
            var echo = Session.IsHost && !fromHost ? Wire.Begin(ProgressMsg.State) : null;
            int echoed = 0;
            while (!r.AtEnd)
            {
                var k = (K)r.Byte(); int id = r.Int(), v = r.Int();
                // These land in the host's save: refuse what an honest peer never sends.
                if (!Valid(k, id, v, fromHost)) { if (!HostOnly(k)) Log.Warn($"Bad progression record from P{r.Origin + 1} ignored: {k} {id} {v}"); continue; }
                long key = Key(k, id);
                if (echo != null) { echo.Byte((byte)k).Int(id).Int(v); echoed++; }
                // Already this game's last word (its own value coming back): a newer local change not yet sent must survive.
                if (last.TryGetValue(key, out int seen) && seen == v) continue;
                Guard.Run("Progression.Apply " + k, () => Apply(k, id, v));
                last[key] = v;   // echo guard: the next poll sees no change
                refresh |= k != K.CustomMenu && k != K.RelaxMode;
            }
            if (echoed > 0) Session.SendTo(r.Origin, echo);
            var sg = ScreenGUI.Me;
            if (refresh && sg != null && !sg.Locked) sg.RefreshOpened();   // computer tabs show the new skills, perks, pins, decorations
        }

        private static void Apply(K k, int id, int v)
        {
            var ss = TemporalSingleton<SkillSystem>.Me;
            bool on = v == 1;
            switch (k)
            {
                case K.SkillPoints: ss.SkillPoints = v; break;
                case K.PerkPoints: ss.PerkPoints = v; break;
                case K.ResetCounts: ss.SetResetCounts(v); break;
                case K.Skill:
                    // The setter fires OnLevelUpgrade (phase lengths and other skill effects); ForceSetUpgrade doesn't.
                    if (SkillSystem.TryGetSkillStatic<BasicSkill>(id, out var skill) && skill.UpgradeLevel != v) skill.UpgradeLevel = v;
                    break;
                case K.PerkUnlock:
                    if (SkillSystem.TryGetPerkStatic<BasicPerk>(id, out var perk) && perk.IsUnlock != on) perk.ForceSetUnlock(on);
                    break;
                case K.PerkUsed:
                    if (!SkillSystem.TryGetPerkStatic<OncePerDayPerk>(id, out var o) || o.WasUsed == on) break;
                    if (on) o.ForceSetWasUSed(true);   // OnPerkUsed greys out the TV and tablet buttons
                    else
                    {
                        // A new day on the host (DayEnd also raises DayStarted on clients; resetting twice is harmless). ResetUsage fires OnPerkReset for the buttons.
                        if (o.IsUnlock) resetUsage?.Invoke(o, null);
                        o.WasUsed = false;
                    }
                    break;
                case K.PerkBought:
                    if (on) { if (!ss.IsPerkBought(id)) ss.SaveBoughtPerkID(id); }
                    else ss.RemovePerk(id);
                    break;
                case K.Pin:
                {
                    var rm = RM;
                    var t = rm.GetRecipeTemplate(id);
                    if (on) TVUI.CreateRecipeTemplate(t);
                    else if (rm.pinnedRecipeTemplates.Remove(id)) TVUI.RemoveOrder(t);
                    break;
                }
                case K.DecoBought:
                case K.DecoUnlocked:
                {
                    // Direct list change: the buyer's cash already went to the host as a stat change.
                    var list = k == K.DecoBought ? decoBought(DecorationManager.Me) : decoUnlocked(DecorationManager.Me);
                    if (on && !list.Contains(id)) list.Add(id);
                    else if (!on) list.Remove(id);
                    break;
                }
                case K.CustomMenu:
                {
                    var ms = Game.CurrentClassicGameService.MenuService;
                    if (ms.IsMenuEnabled == (v == 2)) break;
                    // The game's own day-end step: applies it and clears the "changes tomorrow" mark.
                    var gs = FindSettings();
                    if (gs != null && ChangeMenu != null) ChangeMenu.Invoke(gs, null); else ms.ChangeMenuState(v == 2);
                    break;
                }
                case K.RelaxMode:
                {
                    var st = Game.CurrentClassicGameService.StandardTime;
                    if ((st.IsRecipeTimeConstrained == false) == (v == 2)) break;
                    var gs = FindSettings();
                    if (gs != null && ChangeRelax != null) ChangeRelax.Invoke(gs, null); else st.SetIsRecipeTimeConstrained(v != 2);
                    st.OnRecipeTimeConstrainChanged();   // TV order icons show or hide their timers
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ order perks from a client

        // Returns false when the client's call must not run here: the host runs it on its orders instead.
        internal static bool ClientPerk(byte kind, OncePerDayPerk perk, Recipe rec)
        {
            if (!GameFlow.ClientWorld || !Session.WorldReady || GameFlow.Applying > 0 || Session.ApplyingRemote) return true;
            if (perk.IsUnlock && !perk.WasUsed) Session.SendToHost(Wire.Begin(ProgressMsg.PerkUse).Byte(kind).Int(rec?.globalId ?? -1));
            return false;
        }

        private static void OnPerkUse(Reader r)
        {
            if (!Session.IsHost) return;
            byte kind = r.Byte(); int gid = r.Int();
            hostLater.Enqueue(() =>
            {
                var rec = GameFlow.Find(gid);
                // Execute only checks IsUnlock: the restaurant has one use a day, whoever clicks.
                bool Ok(OncePerDayPerk p) => p != null && p.IsUnlock && !p.WasUsed;
                switch (kind)
                {
                    case 0 when SkillSystem.TryGetPerkStatic<RerollPerk>(out var rp) && Ok(rp) && rec != null: rp.Execute(rec); break;
                    case 1 when SkillSystem.TryGetPerkStatic<ResetDishTimePerk>(out var dp) && Ok(dp) && rec != null: dp.Execute(rec); break;
                    case 2 when SkillSystem.TryGetPerkStatic<TimeEnhancerPerk>(out var tp) && Ok(tp): tp.Execute(); break;
                    default: Log.Info($"Order perk {kind} from P{r.Origin + 1} refused (used, locked, or order {gid} gone)"); break;
                }
            });
        }

        // ------------------------------------------------------------------ slow motion

        // The kitchen runs at one speed for everyone: it is slow while anyone is in slow motion.
        internal static void LocalSlow(bool enter)
        {
            if (!Live) return;
            if (Session.IsHost) SetSlow(0, enter);
            else Session.SendToHost(Wire.Begin(ProgressMsg.Slow).Bool(enter));
        }

        private static void OnSlow(Reader r)
        {
            if (!Session.IsHost) return;
            bool enter = r.Bool();
            if (enter && !SkillSystem.IsPerkUnlocked<SlowMotion>()) return;
            SetSlow(r.Origin, enter);
        }

        private static void SetSlow(int slot, bool on)
        {
            if (on) slowSlots.Add(slot); else slowSlots.Remove(slot);
            ApplySlow();
        }

        // Session end clears the set before PlayerLeft fires: a client's slow motion must not leave the host's kitchen slow.
        private static void EndSlow()
        {
            bool remote = slowSlots.Any(s => s != 0), self = slowSlots.Contains(0);
            slowSlots.Clear();
            if (remote && !self && Session.IsHost) ApplySlow();
        }

        private static void ApplySlow()
        {
            var stands = Game.KitchenServices?.Stands;
            if (stands == null) return;
            // The clock carries the host's speed to the clients.
            if (slowSlots.Count > 0) stands.SetTimeMultiplier(PerksConstants.Me.SlowMotionMultipler);
            else stands.ResetTimeMultiplier();
        }

        // ------------------------------------------------------------------ computer settings

        internal static ScreenGUIGameSettings FindSettings() =>
            UnityEngine.Object.FindObjectsByType<ScreenGUIGameSettings>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();

        // The "changes tomorrow" mark is shared; only the host's day end applies it, and its poll sends the result.
        internal static void LocalSetting(byte which)
        {
            if (Live && !Session.ApplyingRemote) Session.SendAll(Wire.Begin(ProgressMsg.Setting).Byte(which));
        }

        private static void OnSetting(Reader r)
        {
            byte which = r.Byte();
            var gs = FindSettings();
            var m = which == 0 ? TryMenu : TryRelax;
            if (gs != null && m != null && which <= 1) m.Invoke(gs, null);
        }

        // ------------------------------------------------------------------ TV screen

        internal static TVUIMode TvMode(TVUI tv) => tvMode != null ? (TVUIMode)tvMode.Invoke(tv, null) : TVUIMode.Off;

        private static Writer TvWriter(TVUI tv, Recipe rec)
        {
            byte mode = 0; int id = 0;
            if (rec != null)
            {
                if (RM != null && RM.currentRecipes.Contains(rec)) { mode = 1; id = rec.globalId; }
                else { mode = 2; id = rec.Id; }
            }
            return Wire.Begin(ProgressMsg.TvView).Int(SceneKeys.Id(tv)).Byte(mode).Int(id);
        }

        // The cursor, hover and perk highlight stay each player's own; what the screen shows is shared.
        internal static void LocalTv(TVUI tv, Recipe rec)
        {
            if (Live && !Session.ApplyingRemote && tv != null) Session.SendAll(TvWriter(tv, rec));
        }

        private static void OnTv(Reader r)
        {
            int key = r.Int(); byte mode = r.Byte(); int id = r.Int();
            var tv = SceneKeys.Find<TVUI>(key);
            var rm = RM;
            if (tv == null || rm == null) { Log.Warn($"TV {key} to show is unknown here"); return; }
            if (mode == 0) tv.ShowGrid();
            else if (mode == 1) { var rec = GameFlow.Find(id); if (rec != null) tv.ShowRecipeInfo(rec); }
            else if (mode == 2 && rm.pinnedRecipeTemplates.Contains(id)) tv.ShowRecipeInfo(rm.GetRecipeTemplate(id));
        }

        // ------------------------------------------------------------------ decorations

        internal static void LocalInstall(KitchenDecoration deco, int id)
        {
            if (Live && !Session.ApplyingRemote && deco != null && deco.GetIDs().Contains(id))
                Session.SendAll(Wire.Begin(ProgressMsg.Decoration).Int(id));
        }

        internal static KitchenDecoration DecorationWith(int id) =>
            DecorationManager.Me?.GetAllDecorations().FirstOrDefault(d => d != null && d.GetIDs().Contains(id));

        private static void OnDecoration(Reader r)
        {
            int id = r.Int();
            var deco = DecorationWith(id);
            if (deco == null) { Log.Warn($"Decoration {id} to install is unknown here"); return; }
            // The game's own install (a short fade here too); an event decoration may already have put it up.
            if (deco.CurrentID != id) deco.Install(id);
        }
    }

    // ---------------------------------------------------------------------- patches

    // A client's Reroll / Reset dish time / Time enhancer act on the host's orders and timers: the host runs them.
    [HarmonyPatch]
    internal static class Prog_ClientOrderPerks
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(RerollPerk), nameof(RerollPerk.Execute));
            yield return AccessTools.Method(typeof(ResetDishTimePerk), nameof(ResetDishTimePerk.Execute));
            yield return AccessTools.Method(typeof(TimeEnhancerPerk), nameof(TimeEnhancerPerk.Execute));
        }
        static bool Prefix(OncePerDayPerk __instance, object[] __args)
        {
            try
            {
                byte kind = __instance is RerollPerk ? (byte)0 : __instance is ResetDishTimePerk ? (byte)1 : (byte)2;
                return Progression.ClientPerk(kind, __instance, __args.Length > 0 ? __args[0] as Recipe : null);
            }
            catch (Exception e) { Guard.Report("Prog_ClientOrderPerks", e); return true; }
        }
    }

    // A client's own speed change is dropped (Flow_ClientTimeSpeed); the host slows the shared kitchen instead.
    [HarmonyPatch(typeof(SlowMotionStrategy), nameof(SlowMotionStrategy.ExecuteContext))]
    internal static class Prog_SlowMotion
    {
        static void Postfix(SlowMotionStrategy __instance)
        {
            try { if (SkillSystem.IsPerkUnlocked<SlowMotion>()) Progression.LocalSlow(__instance.IsEnterStrategy()); }
            catch (Exception e) { Guard.Report("Prog_SlowMotion", e); }
        }
    }

    [HarmonyPatch]
    internal static class Prog_TvView
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(TVUI), nameof(TVUI.ShowGrid));
            yield return AccessTools.Method(typeof(TVUI), nameof(TVUI.ShowRecipeInfo));
        }
        static void Postfix(TVUI __instance, object[] __args)
        {
            try { Progression.LocalTv(__instance, __args.Length > 0 ? __args[0] as Recipe : null); }
            catch (Exception e) { Guard.Report("Prog_TvView", e); }
        }
    }

    [HarmonyPatch]
    internal static class Prog_SettingToggle
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return Progression.TryMenu;
            yield return Progression.TryRelax;
        }
        static void Postfix(MethodBase __originalMethod)
        {
            try { Progression.LocalSetting(__originalMethod.Name.Contains("Relax") ? (byte)1 : (byte)0); }
            catch (Exception e) { Guard.Report("Prog_SettingToggle", e); }
        }
    }

    [HarmonyPatch]
    internal static class Prog_DecorationInstall
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(KitchenSceneDecoration), nameof(KitchenSceneDecoration.Install));
            yield return AccessTools.Method(typeof(KitchenSpecialDecorationManager), nameof(KitchenSpecialDecorationManager.Install));
        }
        static void Postfix(KitchenDecoration __instance, int __0)
        {
            try { Progression.LocalInstall(__instance, __0); }
            catch (Exception e) { Guard.Report("Prog_DecorationInstall", e); }
        }
    }
}
