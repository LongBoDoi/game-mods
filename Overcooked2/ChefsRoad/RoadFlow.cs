using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// The host's Chef's Road state machine. Each machine runs a Road screen at two points (the level
    /// intro, before the skill screen, and the results); on the host <see cref="BeginIntro"/> and
    /// <see cref="BeginResults"/> open a context and put up its first prompt, every decision the
    /// players agree on comes back through <see cref="Decide"/>, and each step ends in a Commit.
    /// <list type="bullet">
    /// <item>Prompts come from a short queue first (results, rewards, story cards, skill picks), then
    /// from the state: the chapter opening card, the boss intro and PreLevel when the chosen kitchen is
    /// this scene, else the map.</item>
    /// <item>A context ends with <c>ctxDone</c>: the intro when the level is set up, the results when the
    /// next kitchen is chosen (the vanilla results then continue and <see cref="RoadNextScene"/> loads it).
    /// A kitchen chosen at the intro that isn't this scene is loaded at once (<see cref="Redirect"/>).</item>
    /// <item>Prompt options and args, per kind: Map: node ids. Card: [Leave], args [CardKind, chapter
    /// (the new tier for RoadPlusStart)]. Results: [Leave] (Session.last has the numbers). PreLevel/Pantry:
    /// RoadFarm's codes with Leave, args [node]. Rest: [RestHeal, RestSeed], args [node]. Event: choice
    /// numbers 0/1 it can afford, args [event, node]. RelicPick: relics (+ SkillInstead). RelicReplace:
    /// the held relic to drop, or Leave to keep them, args [new relic]. SkillPick: specials, voter = the
    /// chef, args [chef index, tier]. Redirect: no options, args [node].</item>
    /// <item>During a level Session.last holds the level's node, target and the live Reputation change
    /// (boss rules via <see cref="AddRep"/>), so every machine's HUD can show it.</item>
    /// </list>
    /// </summary>
    internal static class RoadFlow
    {
        /// <summary>Reputation changes from boss rules during the level being played (host).</summary>
        internal static int LevelRepDelta;

        /// <summary>A boss rule ended the level as a loss whatever the score (the Gauntlet).</summary>
        internal static bool ForceLoss;

        // run.betNode below this = a bet armed for the next level played, its twist = BetArmed - betNode.
        private const int BetArmed = -100;
        private const int BookChoices = 8;
        private const float RedirectDelay = 0.5f;

        private static readonly List<RoadPrompt> s_queue = new List<RoadPrompt>();
        // Owed choices set aside this context because their chef left; saved, offered again in the next one.
        private static readonly List<RoadPrompt> s_skipped = new List<RoadPrompt>();
        private static int s_absentSeq = -1;
        private static readonly System.Random s_rng = new System.Random();
        private static int s_bossIntroSerial = -1;
        private static bool s_inited;
        private static MethodInfo s_loadByIndex;

        private static RoadSave Save
        {
            get { return RoadSync.Save; }
        }

        private static RoadSession Session
        {
            get { return RoadSync.Session; }
        }

        /// <summary>From Plugin.Awake, after RoadSync.Init: decisions come here.</summary>
        internal static void Init()
        {
            if (s_inited) return;
            s_inited = true;
            RoadSync.Decided += Decide;
        }

        // ---- contexts ---------------------------------------------------------------------------

        /// <summary>Host, from the Road intro screen: opens the intro context of <paramref name="scene"/>.</summary>
        internal static void BeginIntro(string scene)
        {
            if (!RoadMode.IsHost) return;
            RoadModeKind mode = RoadMode.Configured;
            if (mode == RoadModeKind.Off) return;
            try
            {
                RoadSession s = Session;
                NewContext(CtxKind.Intro, scene);
                LevelRepDelta = 0;
                ForceLoss = false;
                if (mode == RoadModeKind.Heat)
                {
                    ConfigureHeat(scene);
                    RoadSync.Commit(false);
                    return;
                }
                RoadRun run = Save.run;
                // A restart of the level being played keeps its setup: nothing is chosen or paid again.
                if (s.level.active && s.level.node >= 0 && s.level.node == run.pendingNode && s.level.scene == scene)
                {
                    s.level.serial = s.ctxSerial;
                    s.last = LiveResult(s.level);
                    EndContext();
                    RoadSync.Commit(false);
                    return;
                }
                s.level = new RoadLevel();
                s.last = new RoadResult();
                RoadFarm.ResetPending();
                RoadUnlocks.EnsureAll(Save);
                if (!EnsureRun())
                {
                    Plugin.Log.LogWarning("Con đường đầu bếp: không có bản đồ, màn này chơi như bình thường.");
                    EndContext();
                    RoadSync.Commit(false);
                    return;
                }
                Show();
                RoadSync.Commit(false);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.BeginIntro", error);
                Abandon();
            }
        }

        /// <summary>Host, from the results wrapper: the level was played to the end with this score and tips.</summary>
        internal static void BeginResults(int score, int tips)
        {
            if (!RoadMode.IsHost) return;
            RoadModeKind mode = RoadMode.Configured;
            if (mode == RoadModeKind.Off) return;
            try
            {
                RoadSession s = Session;
                RoadLevel level = s.level;
                NewContext(CtxKind.Results, SceneManager.GetActiveScene().name);
                if (mode == RoadModeKind.Heat)
                {
                    s.last = new RoadResult { serial = s.ctxSerial, node = -1, score = score, tips = tips, target = 0, win = true };
                    SetPrompt(Simple(PromptKind.Results));
                    RoadSync.Commit(false);
                    return;
                }
                RoadNode node = level.active ? RoadMap.Node(Save.run, level.node) : null;
                if (node == null || !RoadMap.Playable(node))
                {
                    // No Road level was set up here (the intro gave up): nothing to count.
                    EndContext();
                    RoadSync.Commit(false);
                    return;
                }
                s.last = Settle(node, level, score, tips);
                Show();
                RoadSync.Commit(true);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.BeginResults", error);
                Abandon();
            }
        }

        private static void NewContext(CtxKind kind, string scene)
        {
            RoadSession s = Session;
            s.ctxKind = (int)kind;
            s.ctxSerial++;
            s.ctxScene = scene ?? "";
            s.ctxDone = false;
            s.redirecting = false;
            s_queue.Clear();
            s_skipped.Clear();
            // Choices owed from before (a quit, a crash, an absent chef) come first; Heat levels never show Road's.
            if (RoadMode.Configured == RoadModeKind.Road) s_queue.AddRange(Save.run.pendingPrompts);
        }

        /// <summary>Ends the context: the screens close. The results' level is over, so it stops counting.</summary>
        private static void EndContext()
        {
            RoadSession s = Session;
            s.ctxDone = true;
            if (s.ctxKind == (int)CtxKind.Results) s.level.active = false;
            // Stores the owed choices still queued before they leave memory.
            SetPrompt(new RoadPrompt { kind = (int)PromptKind.None });
            s_queue.Clear();
        }

        // Something threw: close the screens so the game goes on (vanilla level for an intro).
        // Also called by RoadScreen.Abort on the host, so the clients' screens don't wait on a closed one.
        internal static void Abandon()
        {
            if (!RoadMode.IsHost) return;
            try
            {
                if (Session.ctxKind == (int)CtxKind.Intro) Session.level = new RoadLevel();
                RoadPrompt current = Session.prompt;
                if (Owed(current) && !s_queue.Contains(current)) s_queue.Insert(0, current);
                EndContext();
                RoadSync.Commit(false);
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Abandon", error);
            }
        }

        // ---- prompts ----------------------------------------------------------------------------

        private static void SetPrompt(RoadPrompt prompt)
        {
            RoadSession s = Session;
            prompt.seq = (s.prompt != null ? s.prompt.seq : 0) + 1;
            if (prompt.voter == null) prompt.voter = "";
            s.prompt = prompt;
            StoreOwed();
        }

        // A reward the team is owed until it is answered (results, cards and shops are not).
        private static bool Owed(RoadPrompt prompt)
        {
            return prompt != null && (prompt.kind == (int)PromptKind.SkillPick || prompt.kind == (int)PromptKind.RelicPick ||
                                      prompt.kind == (int)PromptKind.RelicReplace);
        }

        // Save.run.pendingPrompts = the owed prompt on screen, the queue and the set-aside ones, so a quit keeps them.
        private static void StoreOwed()
        {
            if (RoadMode.Configured != RoadModeKind.Road) return;
            List<RoadPrompt> owed = Save.run.pendingPrompts;
            owed.Clear();
            if (Owed(Session.prompt)) owed.Add(Session.prompt);
            foreach (RoadPrompt prompt in s_queue)
                if (Owed(prompt)) owed.Add(prompt);
            owed.AddRange(s_skipped);
        }

        /// <summary>
        /// Host, twice a second from RoadSync.Tick: the prompt on screen is one chef's and that chef left,
        /// so nobody can answer it. It is set aside (still owed, offered again later) and the next one shown.
        /// </summary>
        internal static void SkipAbsentVoter()
        {
            RoadSession s = Session;
            RoadPrompt prompt = s.prompt;
            if (!RoadMode.IsHost || s.ctxDone || s.redirecting || prompt == null || string.IsNullOrEmpty(prompt.voter) ||
                RoadPlayers.All().Count == 0 || RoadPlayers.Find(prompt.voter) != null)
            {
                s_absentSeq = -1;
                return;
            }
            // The user list is rebuilt during loads: only a voter missing on two ticks in a row has left.
            if (s_absentSeq != prompt.seq)
            {
                s_absentSeq = prompt.seq;
                return;
            }
            s_absentSeq = -1;
            Plugin.Log.LogInfo("Con đường đầu bếp: bỏ qua lượt chọn của " + RoadPlayers.NameOf(prompt.voter) + " (không còn trong phòng).");
            if (Owed(prompt)) s_skipped.Add(prompt);
            Show();
            RoadSync.Commit(true);
        }

        private static RoadPrompt Simple(PromptKind kind, params int[] args)
        {
            var prompt = new RoadPrompt { kind = (int)kind };
            prompt.options.Add(RoadIds.Leave);
            prompt.args.AddRange(args);
            return prompt;
        }

        private static RoadPrompt Card(CardKind card, int chapter)
        {
            return Simple(PromptKind.Card, (int)card, chapter);
        }

        /// <summary>The next prompt: the queue first, then what the state calls for.</summary>
        private static void Show()
        {
            RoadSession s = Session;
            while (s_queue.Count > 0)
            {
                RoadPrompt next = s_queue[0];
                s_queue.RemoveAt(0);
                // A chef who left can't answer their own prompt; skipping it beats waiting forever.
                if (!string.IsNullOrEmpty(next.voter) && RoadPlayers.Find(next.voter) == null)
                {
                    Plugin.Log.LogInfo("Con đường đầu bếp: bỏ qua lượt chọn của " + RoadPlayers.NameOf(next.voter) + " (không còn trong phòng).");
                    if (Owed(next)) s_skipped.Add(next);
                    continue;
                }
                if (next.kind == (int)PromptKind.SkillPick)
                {
                    // Rolled now, not when queued: an earlier pick may have unlocked one of the old offers.
                    ChefProfile chef = RoadUnlocks.Find(Save, next.voter);
                    int tier = next.args.Count > 1 ? next.args[1] : 0;
                    List<int> offer = chef != null ? RoadUnlocks.Offer(chef, Math.Max(1, next.options.Count), tier) : new List<int>();
                    if (offer.Count == 0) continue;
                    next.options.Clear();
                    next.options.AddRange(offer);
                }
                SetPrompt(next);
                return;
            }
            if (RoadMode.Configured != RoadModeKind.Road)
            {
                EndContext();
                return;
            }
            RoadRun run = Save.run;
            if (!run.openingShown)
            {
                SetPrompt(Card(CardKind.ChapterOpen, run.chapter));
                return;
            }
            if (s.ctxKind == (int)CtxKind.Intro)
            {
                RoadNode pending = RoadMap.Node(run, run.pendingNode);
                if (RoadMap.Playable(pending) && RoadMap.SceneFor(pending) == s.ctxScene)
                {
                    if (pending.type == (int)NodeType.Boss && s_bossIntroSerial != s.ctxSerial)
                        SetPrompt(Card(CardKind.BossIntro, run.chapter));
                    else
                        SetPrompt(PreLevelPrompt(pending));
                    return;
                }
            }
            List<int> reachable = RoadMap.Reachable(run);
            if (reachable.Count == 0)
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: bản đồ không còn ô nào đi tiếp được (chương " + run.chapter + ").");
                EndContext();
                return;
            }
            var map = new RoadPrompt { kind = (int)PromptKind.Map };
            map.options.AddRange(reachable);
            if (RoadFarm.PantryOptions(false).Count > 1) map.options.Add(RoadIds.VisitFarm);
            SetPrompt(map);
        }

        private static int OnionsGrowing(RoadProfile profile)
        {
            int count = 0;
            foreach (int seed in profile.seeds)
                if (seed == (int)Crop.GoldenOnion) count++;
            foreach (Plot plot in profile.plots)
                if (plot.crop == (int)Crop.GoldenOnion) count++;
            return count;
        }

        private static RoadPrompt PreLevelPrompt(RoadNode node)
        {
            var prompt = new RoadPrompt { kind = (int)PromptKind.PreLevel };
            FillPreLevel(prompt, node);
            return prompt;
        }

        // args = [node, then each taken option code once per item]: the pending choice lives only on
        // the host, so this is how every machine's cards show what is taken.
        private static void FillPreLevel(RoadPrompt prompt, RoadNode node)
        {
            prompt.options = WithLeave(RoadFarm.PreLevelOptions(node));
            prompt.args.Clear();
            prompt.args.Add(node.id);
            foreach (int option in prompt.options)
                for (int n = RoadFarm.Taken(option); n > 0; n--) prompt.args.Add(option);
        }

        // nodeId -1 = the farm visited from the map (RoadIds.VisitFarm): no shop, and leaving completes nothing.
        private static RoadPrompt PantryPrompt(int nodeId)
        {
            var prompt = new RoadPrompt { kind = (int)PromptKind.Pantry };
            prompt.options = PantryOptions(nodeId);
            prompt.args.Add(nodeId);
            return prompt;
        }

        private static List<int> PantryOptions(int nodeId)
        {
            return WithLeave(RoadFarm.PantryOptions(nodeId >= 0));
        }

        private static List<int> WithLeave(List<int> options)
        {
            var list = options != null ? new List<int>(options) : new List<int>();
            if (!list.Contains(RoadIds.Leave)) list.Insert(0, RoadIds.Leave);
            return list;
        }

        private static RoadPrompt EventPrompt(RoadNode node)
        {
            var prompt = new RoadPrompt { kind = (int)PromptKind.Event };
            for (int choice = 0; choice < 2; choice++)
                if (RoadStory.EventChoiceAllowed(Save, node.eventId, choice)) prompt.options.Add(choice);
            if (prompt.options.Count == 0) prompt.options.Add(1);
            prompt.args.Add(node.eventId);
            prompt.args.Add(node.id);
            return prompt;
        }

        private static RoadPrompt SkillPickPrompt(ChefProfile chef, List<int> offer, int tier)
        {
            var prompt = new RoadPrompt { kind = (int)PromptKind.SkillPick, voter = chef.key };
            prompt.options.AddRange(offer);
            prompt.args.Add(RoadUnlocks.IndexOf(Save, chef.key));
            prompt.args.Add(tier);
            return prompt;
        }

        /// <summary>Queues one skill pick per chef in the session (each chef answers their own).</summary>
        private static void QueueSkillPicks(List<RoadPrompt> into, int tier)
        {
            foreach (RoadVoter voter in RoadPlayers.All())
            {
                ChefProfile chef = RoadUnlocks.Ensure(Save, voter.Key, voter.Name);
                List<int> offer = RoadUnlocks.Offer(chef, RoadTuning.SkillChoices, tier);
                if (offer.Count > 0) into.Add(SkillPickPrompt(chef, offer, tier));
            }
        }

        private static void QueueFront(List<RoadPrompt> prompts)
        {
            s_queue.InsertRange(0, prompts);
        }

        // ---- decisions --------------------------------------------------------------------------

        /// <summary>Host: the current prompt was decided (RoadSync.Decided): apply it, put up the next prompt, Commit.</summary>
        internal static void Decide(int option, string voter)
        {
            if (!RoadMode.IsHost) return;
            RoadSession s = Session;
            RoadPrompt prompt = s.prompt;
            if (prompt == null || prompt.options == null || !prompt.options.Contains(option) || s.ctxDone) return;
            if (!string.IsNullOrEmpty(prompt.voter) && voter != prompt.voter) return;
            bool persist = false;
            try
            {
                switch ((PromptKind)prompt.kind)
                {
                    case PromptKind.Card:
                        if (prompt.args.Count > 0 && prompt.args[0] == (int)CardKind.ChapterOpen) Save.run.openingShown = true;
                        if (prompt.args.Count > 0 && prompt.args[0] == (int)CardKind.BossIntro) s_bossIntroSerial = s.ctxSerial;
                        Show();
                        break;
                    case PromptKind.Results:
                        Show();
                        break;
                    case PromptKind.Map:
                        persist = OnMap(option);
                        break;
                    case PromptKind.PreLevel:
                        persist = OnPreLevel(prompt, option);
                        break;
                    case PromptKind.Pantry:
                        persist = OnPantry(prompt, option);
                        break;
                    case PromptKind.Rest:
                        OnRest(prompt, option);
                        persist = true;
                        break;
                    case PromptKind.Event:
                        OnEvent(prompt, option);
                        persist = true;
                        break;
                    case PromptKind.RelicPick:
                        OnRelicPick(option);
                        persist = true;
                        break;
                    case PromptKind.RelicReplace:
                        OnRelicReplace(prompt, option);
                        persist = true;
                        break;
                    case PromptKind.SkillPick:
                        OnSkillPick(prompt, option);
                        persist = true;
                        break;
                    default:
                        return;
                }
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.Decide", error);
                Abandon();
                return;
            }
            // Redirect committed already; its load follows.
            if (!s.redirecting) RoadSync.Commit(persist);
        }

        private static bool OnMap(int id)
        {
            RoadSession s = Session;
            RoadRun run = Save.run;
            if (id == RoadIds.VisitFarm)
            {
                SetPrompt(PantryPrompt(-1));
                return false;
            }
            RoadNode node = RoadMap.Node(run, id);
            if (node == null)
            {
                Show();
                return false;
            }
            switch ((NodeType)node.type)
            {
                case NodeType.Market:
                    SetPrompt(PantryPrompt(node.id));
                    return false;
                case NodeType.Rest:
                {
                    var rest = new RoadPrompt { kind = (int)PromptKind.Rest };
                    rest.options.Add(RoadIds.RestHeal);
                    rest.options.Add(RoadIds.RestSeed);
                    rest.args.Add(node.id);
                    SetPrompt(rest);
                    return false;
                }
                case NodeType.Event:
                    if (node.eventId < 0)
                    {
                        List<int> events = RoadStory.EventsOfChapter(run.chapter);
                        node.eventId = events.Count > 0 ? events[s_rng.Next(events.Count)] : 0;
                    }
                    SetPrompt(EventPrompt(node));
                    return false;
            }
            run.pendingNode = node.id;
            if (s.ctxKind == (int)CtxKind.Results)
            {
                EndContext();
                return true;
            }
            if (RoadMap.SceneFor(node) == s.ctxScene)
            {
                Show();
                return true;
            }
            if (!Redirect(node))
            {
                // Can't load it from here: play this kitchen as usual; the next one is still routed to the choice.
                Session.level = new RoadLevel();
                EndContext();
            }
            return true;
        }

        private static bool OnPreLevel(RoadPrompt prompt, int option)
        {
            RoadNode node = prompt.args.Count > 0 ? RoadMap.Node(Save.run, prompt.args[0]) : null;
            if (node == null)
            {
                Show();
                return false;
            }
            if (option == RoadIds.Leave)
            {
                ConfigureLevel(node);
                return true;
            }
            RoadFarm.ApplyPreLevel(option);
            // Same prompt, so cursors stay where they are.
            FillPreLevel(prompt, node);
            return false;
        }

        private static bool OnPantry(RoadPrompt prompt, int option)
        {
            int nodeId = prompt.args.Count > 0 ? prompt.args[0] : -1;
            if (option == RoadIds.Leave)
            {
                RoadNode node = RoadMap.Node(Save.run, nodeId);
                if (node != null) Complete(node);
                Show();
                return true;
            }
            if (!RoadFarm.ApplyPantry(option))
            {
                prompt.options = PantryOptions(nodeId);
                return false;
            }
            if (RoadFarm.PendingBookChef >= 0)
            {
                int index = RoadFarm.PendingBookChef, tier = RoadFarm.PendingBookTier;
                ChefProfile chef = index < Save.profile.chefs.Count ? Save.profile.chefs[index] : null;
                List<int> offer = chef != null ? RoadUnlocks.Offer(chef, BookChoices, tier) : new List<int>();
                if (offer.Count == 0)
                {
                    // Nothing left to learn: the coins go back.
                    Save.profile.coins += Math.Max(0, RoadFarm.Price(option));
                    prompt.options = PantryOptions(nodeId);
                    return true;
                }
                QueueFront(new List<RoadPrompt> { SkillPickPrompt(chef, offer, tier), PantryPrompt(nodeId) });
                Show();
                return true;
            }
            prompt.options = PantryOptions(nodeId);
            return true;
        }

        private static void OnRest(RoadPrompt prompt, int option)
        {
            if (option == RoadIds.RestHeal)
            {
                ChangeRep(Save, RoadTuning.RestHeal, 0);
            }
            else
            {
                int crop = RoadTables.CommonSeeds[s_rng.Next(RoadTables.CommonSeeds.Length)];
                PlantFree(Save.profile, (Crop)crop);
            }
            RoadNode node = prompt.args.Count > 0 ? RoadMap.Node(Save.run, prompt.args[0]) : null;
            if (node != null) Complete(node);
            Show();
        }

        private static void OnEvent(RoadPrompt prompt, int choice)
        {
            int id = prompt.args.Count > 0 ? prompt.args[0] : -1;
            var outcome = new RoadResult();
            RoadStory.ApplyEvent(Save, id, choice, outcome);
            if (id >= 0 && id < 31) Save.run.eventsSeen |= 1 << id;
            Plugin.Log.LogInfo("Con đường đầu bếp: sự kiện " + id + " chọn " + choice + ": xu " + outcome.coins + ", danh tiếng " + outcome.repDelta);
            RoadNode node = prompt.args.Count > 1 ? RoadMap.Node(Save.run, prompt.args[1]) : null;
            if (node != null) Complete(node);
            Show();
        }

        private static void OnRelicPick(int option)
        {
            RoadRun run = Save.run;
            if (option == RoadIds.SkillInstead)
            {
                var picks = new List<RoadPrompt>();
                QueueSkillPicks(picks, 0);
                QueueFront(picks);
            }
            else if (run.relics.Count < RoadTuning.MaxRelics)
            {
                if (!run.relics.Contains(option)) run.relics.Add(option);
            }
            else
            {
                var replace = new RoadPrompt { kind = (int)PromptKind.RelicReplace };
                replace.options.AddRange(run.relics);
                replace.options.Add(RoadIds.Leave);
                replace.args.Add(option);
                QueueFront(new List<RoadPrompt> { replace });
            }
            Show();
        }

        private static void OnRelicReplace(RoadPrompt prompt, int option)
        {
            RoadRun run = Save.run;
            int fresh = prompt.args.Count > 0 ? prompt.args[0] : 0;
            int at = run.relics.IndexOf(option);
            if (option != RoadIds.Leave && at >= 0 && fresh > 0 && !run.relics.Contains(fresh)) run.relics[at] = fresh;
            Show();
        }

        private static void OnSkillPick(RoadPrompt prompt, int option)
        {
            ChefProfile chef = RoadUnlocks.Find(Save, prompt.voter);
            RoadUnlocks.Unlock(chef, option);
            Show();
        }

        private static void Complete(RoadNode node)
        {
            node.done = true;
            Save.run.position = node.id;
        }

        // ---- levels -----------------------------------------------------------------------------

        private static void ConfigureHeat(string scene)
        {
            RoadSession s = Session;
            var level = new RoadLevel { active = true, heat = RoadMode.ConfigHeat, target = 0, node = -1, scene = scene ?? "", serial = s.ctxSerial };
            level.twists.AddRange(RoadMode.ConfigTwists());
            if (level.twists.Contains((int)Twist.ShortStock)) level.stock = RoadTuning.ShortStockBase;
            s.level = level;
            s.last = LiveResult(level);
            EndContext();
        }

        /// <summary>PreLevel done: the chosen node becomes the level every machine plays.</summary>
        private static void ConfigureLevel(RoadNode node)
        {
            RoadSession s = Session;
            RoadRun run = Save.run;
            var level = new RoadLevel { active = true, heat = node.heat, boss = node.boss, node = node.id, scene = s.ctxScene, serial = s.ctxSerial };
            level.twists.AddRange(node.twists);
            List<int> used = RoadFarm.PendingConsumables ?? new List<int>();
            if ((used.Contains((int)Consumable.ExtraCrew) || run.removedTwistNode == node.id) && level.twists.Count > 0) level.twists.RemoveAt(0);
            run.removedTwistNode = -1;
            if (used.Contains((int)Consumable.SharpKnives) || run.sharpKnives > 0) level.twists.Remove((int)Twist.DullKnives);
            run.sharpKnives = 0;
            // A bet is added after Extra crew, so it can't be thrown away. It stays armed until a level is
            // counted, so a level quit or crashed out of hands it on to the next one, twist and all.
            if (run.betCoins > 0 && run.betNode < BetArmed)
            {
                int twist = BetArmed - run.betNode;
                if (!level.twists.Contains(twist)) level.twists.Add(twist);
            }
            level.target = Target(level.heat, level.twists, s.ctxScene);
            if (RoadFarm.PendingPremium != null) level.premium.AddRange(RoadFarm.PendingPremium);
            if (level.twists.Contains((int)Twist.ShortStock))
                level.stock = (node.boss == (int)Boss.Famine ? RoadTuning.FamineStock : RoadTuning.ShortStockBase) +
                              Math.Max(0, RoadFarm.PendingSupplies) * RoadTuning.SuppliesStep;
            foreach (int boost in RoadFarm.PendingBoosts)
                if (!level.boosts.Contains(boost)) level.boosts.Add(boost);
            foreach (int boost in new List<int>(run.boosts))
                if (boost == (int)Crop.Herbs || boost == (int)Crop.Mushrooms)
                {
                    if (!level.boosts.Contains(boost)) level.boosts.Add(boost);
                    run.boosts.Remove(boost);
                }
            RoadFarm.ConsumePending();
            s.level = level;
            s.last = LiveResult(level);
            LevelRepDelta = 0;
            ForceLoss = false;
            Plugin.Log.LogInfo("Con đường đầu bếp: màn " + level.scene + " Độ nóng " + level.heat + ", biến cố [" +
                string.Join(",", level.twists.ConvertAll(delegate(int t) { return ((Twist)t).ToString(); }).ToArray()) + "], mục tiêu " + level.target);
            EndContext();
        }

        private static RoadResult LiveResult(RoadLevel level)
        {
            return new RoadResult { serial = level.serial, node = level.node, target = level.target };
        }

        /// <summary>
        /// The level's target: its three-star score (the top star outside New Game+) x (1 + 0.04 Heat)
        /// x the twists' factor. 0 (no target) when the kitchen has no star scores.
        /// </summary>
        internal static int Target(int heat, IList<int> twists, string scene)
        {
            SceneDirectoryData.PerPlayerCountDirectoryEntry variant = null;
            try
            {
                GameSession session = GameUtils.GetGameSession();
                if (session != null && session.LevelSettings != null) variant = session.LevelSettings.SceneDirectoryVarientEntry;
            }
            catch (Exception)
            {
                variant = null;
            }
            // A level loaded by name keeps the last level's settings: look the scene up instead.
            if (variant == null || variant.SceneName != scene) variant = RoadMap.VariantOf(scene);
            int top = variant != null ? variant.ThreeStarScore : 0;
            if (top <= 0)
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: màn " + scene + " không có điểm sao, không đặt mục tiêu.");
                return 0;
            }
            return Mathf.RoundToInt(top * (1f + RoadTuning.TargetPerHeat * heat) * RoadTuning.TwistFactor(twists));
        }

        /// <summary>Counts a finished Road level: Reputation, coins, bet, farm, stats, node, rewards and chapter end.</summary>
        private static RoadResult Settle(RoadNode node, RoadLevel level, int score, int tips)
        {
            RoadSession s = Session;
            RoadProfile profile = Save.profile;
            RoadRun run = Save.run;
            bool boss = node.type == (int)NodeType.Boss, elite = node.type == (int)NodeType.Elite;
            var r = new RoadResult { serial = s.ctxSerial, node = node.id, score = score, tips = tips, target = level.target };
            r.win = !ForceLoss && score >= level.target;
            float ratio = level.target > 0 ? score / (float)level.target : (r.win ? 1f : 0f);

            int rep = LevelRepDelta;
            if (!r.win && !level.boosts.Contains((int)Crop.Mushrooms)) rep -= boss ? RoadTuning.BossLossRep : RoadTuning.LossRep;
            if (r.win && ratio >= RoadTuning.WinBonusRatio) rep += RoadTuning.WinBonusRep;
            r.repDelta = ChangeRep(Save, rep, 0);

            float coins = tips * RoadTuning.CoinShare + (r.win ? RoadTuning.NodeCoins[node.type] : 0);
            if (elite) coins *= RoadTuning.EliteCoinFactor;
            coins *= 1f + RoadTuning.RoadPlusCoinStep * profile.roadPlus;
            int earned = Mathf.RoundToInt(coins);
            if (run.betCoins > 0 && run.betNode < BetArmed && level.twists.Contains(BetArmed - run.betNode))
            {
                earned += r.win ? run.betCoins : -Math.Min(run.betCoins, profile.coins + earned);
                run.betNode = -1;
                run.betCoins = 0;
            }
            profile.coins = Math.Max(0, profile.coins + earned);
            r.coins = earned;

            RoadFarm.OnService(r.win, ratio, level.heat, r);
            Record(level, score, r.win);
            if (r.win) Complete(node);
            run.pendingNode = -1;
            LevelRepDelta = 0;
            ForceLoss = false;

            // Ahead of choices owed from before.
            s_queue.Insert(0, Simple(PromptKind.Results));
            if (r.win && node.type == (int)NodeType.Kitchen && s_rng.NextDouble() < RoadTuning.KitchenSeedChance)
            {
                int crop = RoadTables.CommonSeeds[s_rng.Next(RoadTables.CommonSeeds.Length)];
                profile.seeds.Add(crop);
                r.seedsGained.Add(crop);
            }
            if (r.win && elite) QueueRelicPick();
            if (r.win && boss) ClearChapter(r);
            else if (run.reputation <= 0) LoseChapter(r);
            Plugin.Log.LogInfo("Con đường đầu bếp: kết quả " + score + "/" + level.target + (r.win ? " thắng" : " thua") +
                ", danh tiếng " + r.repDelta + " (còn " + run.reputation + "), xu " + r.coins);
            return r;
        }

        private static void QueueRelicPick()
        {
            RoadRun run = Save.run;
            int count = RoadTuning.RelicChoices;
            if (run.boosts.Remove((int)Crop.Peppers)) count += RoadTuning.PeppersRelicChoices;
            var pick = new RoadPrompt { kind = (int)PromptKind.RelicPick };
            List<int> offer = RoadRelics.Offer(count) ?? new List<int>();
            foreach (int relic in offer)
                if (relic > 0 && !run.relics.Contains(relic) && !pick.options.Contains(relic)) pick.options.Add(relic);
            bool learnable = false;
            foreach (RoadVoter voter in RoadPlayers.All())
                if (RoadUnlocks.Locked(RoadUnlocks.Find(Save, voter.Key), 0).Count > 0) learnable = true;
            if (learnable && (pick.options.Count == 0 || s_rng.NextDouble() < RoadTuning.EliteSkillChance)) pick.options.Add(RoadIds.SkillInstead);
            if (pick.options.Count > 0) s_queue.Add(pick);
        }

        private static void ClearChapter(RoadResult r)
        {
            RoadProfile profile = Save.profile;
            RoadRun run = Save.run;
            int chapter = run.chapter;
            r.chapterCleared = true;
            profile.stats.bossesBeaten++;
            profile.chaptersCleared = Math.Max(profile.chaptersCleared, chapter);
            QueueSkillPicks(s_queue, 0);
            foreach (Crop crop in new[] { Crop.Truffle, Crop.GoldenOnion })
            {
                // Golden onions only while one could still raise the Reputation cap.
                if (crop == Crop.GoldenOnion && profile.goldenOnions + OnionsGrowing(profile) >= RoadTuning.MaxGoldenOnions) continue;
                profile.seeds.Add((int)crop);
                r.seedsGained.Add((int)crop);
            }
            s_queue.Add(Card(CardKind.ChapterCleared, chapter));
            if (chapter < RoadTables.Chapters)
            {
                StartChapter(chapter + 1);
                return;
            }
            if (profile.roadPlus == 0) s_queue.Add(Card(CardKind.StoryEnd, chapter));
            else profile.bestRoadPlus = Math.Max(profile.bestRoadPlus, profile.roadPlus);
            profile.roadPlus = Math.Min(profile.roadPlus + 1, RoadTuning.MaxRoadPlus);
            profile.chaptersCleared = 0;
            s_queue.Add(Card(CardKind.RoadPlusStart, profile.roadPlus));
            QueueSkillPicks(s_queue, 0);
            StartChapter(1);
        }

        private static void LoseChapter(RoadResult r)
        {
            RoadRun run = Save.run;
            r.chapterLost = true;
            s_queue.Add(Card(CardKind.ChapterLost, run.chapter));
            if (!RoadMap.NewChapter(Save, run.chapter, NewSeed()))
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: không tạo lại được bản đồ chương " + run.chapter + ".");
                foreach (RoadNode node in run.nodes) node.done = false;
                run.position = -1;
                run.pendingNode = -1;
            }
            run.reputation = StartRep();
            run.relics.Clear();
            run.openingShown = true;
            run.betNode = -1;
            run.betCoins = 0;
        }

        /// <summary>Starts a chapter on a new map: full Reputation, no relics, its opening card next.</summary>
        private static bool StartChapter(int chapter)
        {
            RoadRun run = Save.run;
            if (!RoadMap.NewChapter(Save, chapter, NewSeed())) return false;
            run.reputation = StartRep();
            run.relics.Clear();
            run.openingShown = false;
            run.eventsSeen = 0;
            run.removedTwistNode = -1;
            run.betNode = -1;
            run.betCoins = 0;
            Plugin.Log.LogInfo("Con đường đầu bếp: bắt đầu chương " + chapter + " (Con đường+" + Save.profile.roadPlus + ").");
            return true;
        }

        // A run exists with a map: the first intro starts chapter 1; a map lost to a bad directory is rebuilt.
        private static bool EnsureRun()
        {
            RoadRun run = Save.run;
            if (run.chapter >= 1 && run.nodes.Count > 0) return true;
            return StartChapter(Math.Max(1, run.chapter));
        }

        private static int NewSeed()
        {
            return s_rng.Next(1, int.MaxValue);
        }

        private static void Record(RoadLevel level, int score, bool win)
        {
            RoadStats stats = Save.profile.stats;
            stats.played++;
            if (win) stats.won++;
            BestScore best = stats.best.Find(delegate(BestScore b) { return b != null && b.scene == level.scene && b.heat == level.heat; });
            if (best == null) stats.best.Add(new BestScore { scene = level.scene, heat = level.heat, score = score });
            else if (score > best.score) best.score = score;
        }

        // ---- Reputation and helpers (also used by RoadStory and boss rules) ----------------------

        /// <summary>The Reputation cap: 5, plus 1 per Golden onion used.</summary>
        internal static int RepCap(RoadSave save)
        {
            return RoadTuning.RepCap + Math.Min(save.profile.goldenOnions, RoadTuning.MaxGoldenOnions);
        }

        /// <summary>A chapter's starting Reputation (Insurance adds to it, even above the cap).</summary>
        internal static int StartRep()
        {
            return RoadTuning.StartRep + Math.Max(0, Save.profile.upgrades[(int)Upgrade.Insurance]);
        }

        /// <summary>
        /// Changes the run's Reputation and returns the change made: gains stop at the cap (never
        /// lowering a start above it), losses never go below <paramref name="floor"/> (or 0).
        /// </summary>
        internal static int ChangeRep(RoadSave save, int delta, int floor)
        {
            RoadRun run = save.run;
            int before = run.reputation;
            if (delta > 0) run.reputation = Math.Max(before, Math.Min(RepCap(save), before + delta));
            else if (delta < 0) run.reputation = Math.Max(0, Math.Max(Math.Min(before, floor), before + delta));
            return run.reputation - before;
        }

        /// <summary>Host, from boss rules during a level: a Reputation change counted at the results (no loss under a Mushrooms boost).</summary>
        internal static void AddRep(int delta)
        {
            if (!RoadMode.IsHost || delta == 0) return;
            RoadSession s = Session;
            if (delta < 0 && s.level.boosts.Contains((int)Crop.Mushrooms)) return;
            LevelRepDelta += delta;
            s.last.repDelta = LevelRepDelta;
            RoadSync.Commit(false);
        }

        /// <summary>An event bet: the next level played gets <paramref name="twist"/>; win it for +coins, lose it for -coins.</summary>
        internal static void ArmBet(RoadSave save, int twist, int coins)
        {
            if (twist <= 0 || coins <= 0) return;
            save.run.betNode = BetArmed - twist;
            save.run.betCoins = coins;
        }

        /// <summary>The twist of a bet still waiting for its level (0 = none): for screens that show it.</summary>
        internal static int ArmedBetTwist(RoadRun run)
        {
            return run != null && run.betCoins > 0 && run.betNode < BetArmed ? BetArmed - run.betNode : 0;
        }

        /// <summary>Gives the team one random relic it doesn't hold. False when it holds the most already, or none is left.</summary>
        internal static bool GrantRelic(RoadSave save)
        {
            RoadRun run = save.run;
            if (run.relics.Count >= RoadTuning.MaxRelics) return false;
            List<int> offer = RoadRelics.Offer(RoadTuning.RelicChoices);
            if (offer == null) return false;
            foreach (int relic in offer)
                if (relic > 0 && !run.relics.Contains(relic))
                {
                    run.relics.Add(relic);
                    return true;
                }
            return false;
        }

        internal static void AddProduce(RoadProfile profile, Crop crop, Quality quality, int count)
        {
            Produce stack = profile.produce.Find(delegate(Produce p) { return p.crop == (int)crop && p.quality == (int)quality; });
            if (stack == null) profile.produce.Add(new Produce { crop = (int)crop, quality = (int)quality, count = count });
            else stack.count += count;
        }

        /// <summary>Plants a free seed in the first empty plot, or keeps it as a seed when the farm is full.</summary>
        internal static void PlantFree(RoadProfile profile, Crop crop)
        {
            Plot plot = profile.plots.Find(delegate(Plot p) { return p.crop == 0; });
            if (plot == null)
            {
                profile.seeds.Add((int)crop);
                return;
            }
            plot.crop = (int)crop;
            plot.services = 0;
            plot.quality = 0;
        }

        // ---- routing ----------------------------------------------------------------------------

        /// <summary>The scene of the kitchen chosen next (GetNextScene), or null. Reads only: safe to call again and again.</summary>
        internal static string PendingScene()
        {
            if (!RoadMode.IsHost || RoadMode.Configured != RoadModeKind.Road || !RoadMode.Available()) return null;
            RoadRun run = Save.run;
            RoadNode node = RoadMap.Node(run, run.pendingNode);
            return RoadMap.Playable(node) ? RoadMap.SceneFor(node) : null;
        }

        /// <summary>The story save must not record this level (it is a Road level).</summary>
        internal static bool GuardStorySave()
        {
            // The scene check: a Road level quit mid-way stays "active" until the next intro, and story
            // cutscene nodes have no intro.
            return RoadMode.IsRoadLevel && RoadMode.HostMode == RoadModeKind.Road && RoadMode.Available() &&
                   RoadMode.Level.scene == RoadScreen.CurrentScene();
        }

        private static MethodInfo LoadByIndex
        {
            get
            {
                if (s_loadByIndex == null)
                {
                    Type messenger = AccessTools.TypeByName("ServerMessenger");
                    if (messenger != null)
                        s_loadByIndex = AccessTools.Method(messenger, "LoadLevel",
                            new[] { typeof(uint), typeof(uint), typeof(GameState), typeof(GameState) });
                }
                return s_loadByIndex;
            }
        }

        /// <summary>
        /// Host, at the intro: loads <paramref name="node"/>'s kitchen instead of this one. The screens are
        /// told first (redirecting, a Redirect prompt, Commit); the load follows half a second later the way
        /// the pause menu's Restart does it (StopSynchronisation, then ServerMessenger.LoadLevel by
        /// directory index, which every client follows with the right level settings). False when it can't.
        /// </summary>
        internal static bool Redirect(RoadNode node)
        {
            int index = RoadMap.IndexFor(node);
            if (index < 0 || LoadByIndex == null)
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: không tải được bếp của ô " + (node != null ? node.id : -1) + ".");
                return false;
            }
            RoadSession s = Session;
            s.redirecting = true;
            var prompt = new RoadPrompt { kind = (int)PromptKind.Redirect };
            prompt.args.Add(node.id);
            SetPrompt(prompt);
            RoadSync.Commit(true);
            RedirectRunner.Begin(index, Time.unscaledTime + RedirectDelay);
            Plugin.Log.LogInfo("Con đường đầu bếp: chuyển sang bếp " + RoadMap.SceneFor(node));
            return true;
        }

        private static void LoadNow(int index)
        {
            RoadSession s = Session;
            if (!s.redirecting) return;
            if (!RoadMode.IsHost)
            {
                // No longer the host: let the waiting intro go on (the new host's state decides the rest).
                s.redirecting = false;
                return;
            }
            try
            {
                MultiplayerController multiplayer = GameUtils.RequireManager<MultiplayerController>();
                if (multiplayer != null) multiplayer.StopSynchronisation();
                LoadByIndex.Invoke(null, new object[] { (uint)index, (uint)RoadMap.Players, GameState.LoadKitchen, GameState.RunKitchen });
            }
            catch (Exception error)
            {
                // A half torn-down level can't be resumed safely; at least let the screens close.
                Plugin.Log.LogError("Con đường đầu bếp: chuyển bếp thất bại: " + error);
                s.redirecting = false;
                s.level = new RoadLevel();
                EndContext();
                RoadSync.Commit(false);
            }
        }

        // Waits in unscaled time (the intro pause stops scaled time), then loads; gone with the scene.
        private sealed class RedirectRunner : MonoBehaviour
        {
            private int m_index;
            private float m_at;

            internal static void Begin(int index, float at)
            {
                var runner = new GameObject("ChefSkills.RoadRedirect").AddComponent<RedirectRunner>();
                runner.m_index = index;
                runner.m_at = at;
            }

            private void Update()
            {
                if (Time.unscaledTime < m_at) return;
                enabled = false;
                Destroy(gameObject);
                LoadNow(m_index);
            }
        }
    }

    /// <summary>After the results, the game loads the kitchen chosen on the Road map instead of the world map.</summary>
    [HarmonyPatch(typeof(ServerCampaignFlowController), "GetNextScene")]
    internal static class RoadNextScene
    {
        // Last, after the DIY pack and RandomLevel. The game may ask more than once: answer the same, change nothing.
        [HarmonyPostfix, HarmonyPriority(Priority.Last), HarmonyAfter("dev.gua.overcooked.diylevel")]
        private static void Postfix(bool ___m_LevelRestartRequested, ref GameState o_loadState, ref GameState o_loadEndState,
            ref bool o_useLoadingScreen, ref string __result)
        {
            try
            {
                if (___m_LevelRestartRequested || !SpecialNet.IsServer) return;
                string next = RoadFlow.PendingScene();
                if (string.IsNullOrEmpty(next)) return;
                __result = next;
                o_loadState = GameState.LoadKitchen;
                o_loadEndState = GameState.RunKitchen;
                o_useLoadingScreen = true;
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.NextScene", error);
            }
        }
    }

    /// <summary>A Road level doesn't give stars or unlocks in the story save.</summary>
    [HarmonyPatch(typeof(GameProgress), "RecordLevelProgress")]
    internal static class RoadStoryProgressGuard
    {
        [HarmonyPrefix]
        private static bool Prefix(ref GameProgress.UnlockData[] _unlocks)
        {
            try
            {
                if (!RoadFlow.GuardStorySave()) return true;
                _unlocks = new GameProgress.UnlockData[0];
                return false;
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.StoryProgressGuard", error);
                return true;
            }
        }
    }

    /// <summary>A Road level doesn't write high scores to the story save.</summary>
    [HarmonyPatch(typeof(GameProgress), "RecordLevelScore")]
    internal static class RoadStoryScoreGuard
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                return !RoadFlow.GuardStorySave();
            }
            catch (Exception error)
            {
                SpecialRuntime.Fail("Road.StoryScoreGuard", error);
                return true;
            }
        }
    }
}
