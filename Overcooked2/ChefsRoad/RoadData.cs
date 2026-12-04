using System;
using System.Collections.Generic;

// The fields are set by JsonUtility and by the flow files, which the compiler can't see.
#pragma warning disable 0649

using ChefSkills;

namespace ChefsRoad
{
    // JsonUtility data: public fields only, no properties, no dictionaries. Enums are stored as ints
    // so an unknown number from a newer save survives a round trip. Never rename a field: it is
    // the file's and the snapshot's key.

    /// <summary>The whole save file (BepInEx/config/chefskills.road.json), owned by the host's PC.</summary>
    [Serializable]
    internal class RoadSave
    {
        public int version = 1;
        public RoadProfile profile = new RoadProfile();
        public RoadRun run = new RoadRun();
    }

    /// <summary>What is kept forever: coins, farm, upgrades, unlocks, badges, stats.</summary>
    [Serializable]
    internal class RoadProfile
    {
        public int coins;
        public List<int> seeds = new List<int>();            // one entry per seed, value = (int)Crop
        public List<Produce> produce = new List<Produce>();  // stacks by crop+quality, count>0
        public List<Plot> plots = new List<Plot>();          // starts with RoadTuning.StartPlots empty plots
        public int[] upgrades = new int[RoadTables.UpgradeCount]; // level per Upgrade
        public List<int> consumables = new List<int>();      // one entry per owned consumable
        public int chaptersCleared;                           // highest chapter cleared in the current Road+ tier
        public int roadPlus;                                  // current Road+ tier (0 = story)
        public int bestRoadPlus;                              // highest Road+ cleared (badge)
        public int goldenOnions;                              // Reputation cap bonus used (max 2)
        public List<ChefProfile> chefs = new List<ChefProfile>();
        public RoadStats stats = new RoadStats();
    }

    [Serializable]
    internal class Produce
    {
        public int crop;
        public int quality;
        public int count;
    }

    /// <summary>A farm plot: crop 0 = empty; services = how many it has grown; quality = points so far.</summary>
    [Serializable]
    internal class Plot
    {
        public int crop;
        public int services;
        public int quality;
    }

    /// <summary>One chef (player), keyed by their voter key (RoadPlayers), with their own unlocked specials.</summary>
    [Serializable]
    internal class ChefProfile
    {
        public string key;
        public string name;
        public List<int> unlocked = new List<int>();
    }

    [Serializable]
    internal class RoadStats
    {
        public int played;
        public int won;
        public int bossesBeaten;
        public List<BestScore> best = new List<BestScore>();
    }

    [Serializable]
    internal class BestScore
    {
        public string scene;
        public int heat;
        public int score;
    }

    /// <summary>The current chapter: its map, position, Reputation and relics. Lost with the chapter.</summary>
    [Serializable]
    internal class RoadRun
    {
        public int chapter;          // 1..6, 0 = no run yet (first intro starts chapter 1)
        public int seed;
        public List<RoadNode> nodes = new List<RoadNode>();
        public int position = -1;    // id of the last completed node; -1 = chapter start
        public int reputation;
        public List<int> relics = new List<int>();     // Special ints, max RoadTuning.MaxRelics
        public List<int> boosts = new List<int>();     // Crop ints armed for the next level (Herbs, Peppers, Mushrooms)
        public int pendingNode = -1;                   // kitchen/elite/boss node chosen to play next (-1 none)
        public int removedTwistNode = -1;              // Extra crew used: node id whose first twist is removed
        public int sharpKnives;                        // 1 = next level ignores DullKnives
        public int betNode = -1;                       // event bet on the next level...
        public int betCoins;                           // ...and its stake
        public int eventsSeen;                         // bit mask per chapter, events don't repeat
        public bool openingShown;                      // chapter opening card shown
        public List<RoadPrompt> pendingPrompts = new List<RoadPrompt>(); // reward choices still owed (SkillPick, RelicPick, RelicReplace)
    }

    [Serializable]
    internal class RoadNode
    {
        public int id;
        public int column;
        public int row;
        public int type;                               // NodeType
        public int sceneIndex = -1;                    // scene directory index
        public string label;                           // "1-3" style label
        public int heat;
        public List<int> twists = new List<int>();
        public int boss;                               // Boss
        public List<int> next = new List<int>();       // ids in column+1
        public bool done;
        public int eventId = -1;
    }

    // ---- session (not saved; host-owned, part of the snapshot) ----

    [Serializable]
    internal class RoadPrompt
    {
        public int seq;              // increases on every new prompt (host)
        public int kind;             // PromptKind
        public string voter = "";    // "" = every required voter must confirm the same option; else only this voter key decides
        public List<int> options = new List<int>();
        public List<int> args = new List<int>();     // kind-specific (CardKind, event id, relic to replace with, chef index...)
    }

    /// <summary>The level being played now: what every machine's in-level patches read.</summary>
    [Serializable]
    internal class RoadLevel
    {
        public bool active;                          // false = vanilla knobs
        public int heat;
        public List<int> twists = new List<int>();
        public int boss;
        public int target;                           // score to hit (0 = none/Heat-only mode)
        public int node = -1;
        public string scene = "";
        public List<int> premium = new List<int>();  // Crop*10+Quality entries brought (each converts some orders)
        public int stock;                            // Short stock: items per crate at start (0 = off)
        public List<int> boosts = new List<int>();   // Crop ints active this level (Herbs, Mushrooms)
        public int serial;                           // = ctxSerial of the intro that configured it
    }

    [Serializable]
    internal class RoadResult
    {
        public int serial;
        public int node = -1;
        public int score;
        public int target;
        public int tips;
        public bool win;
        public int repDelta;
        public int coins;
        public bool chapterLost;
        public bool chapterCleared;
        public List<int> harvested = new List<int>(); // Crop*10+Quality per harvested crop
        public List<int> seedsGained = new List<int>();
    }

    [Serializable]
    internal class RoadSession
    {
        public int mode;                 // RoadModeKind the host runs
        public int ctxKind;
        public int ctxSerial;
        public string ctxScene = "";
        public bool ctxDone;
        public bool redirecting;         // host is loading another kitchen; intro screens wait for the scene to unload
        public RoadPrompt prompt = new RoadPrompt();
        public RoadLevel level = new RoadLevel();
        public RoadResult last = new RoadResult();
    }

    /// <summary>What the host sends: the save and the session, stamped with a revision.</summary>
    [Serializable]
    internal class RoadSnapshot
    {
        public int protocol = 1;
        public int rev;
        public RoadSave save;
        public RoadSession session;
    }

    /// <summary>Repairs what JsonUtility (or a hand edit) can leave missing, so readers never meet a null.</summary>
    internal static class RoadDataFix
    {
        internal static RoadSave Save(RoadSave save)
        {
            if (save == null) save = new RoadSave();
            if (save.profile == null) save.profile = new RoadProfile();
            if (save.run == null) save.run = new RoadRun();
            RoadProfile p = save.profile;
            if (p.seeds == null) p.seeds = new List<int>();
            if (p.produce == null) p.produce = new List<Produce>();
            p.produce.RemoveAll(delegate(Produce x) { return x == null || x.count <= 0; });
            if (p.plots == null) p.plots = new List<Plot>();
            p.plots.RemoveAll(delegate(Plot x) { return x == null; });
            if (p.upgrades == null) p.upgrades = new int[RoadTables.UpgradeCount];
            if (p.upgrades.Length < RoadTables.UpgradeCount)
            {
                var grown = new int[RoadTables.UpgradeCount];
                Array.Copy(p.upgrades, grown, p.upgrades.Length);
                p.upgrades = grown;
            }
            if (p.consumables == null) p.consumables = new List<int>();
            if (p.chefs == null) p.chefs = new List<ChefProfile>();
            p.chefs.RemoveAll(delegate(ChefProfile x) { return x == null || string.IsNullOrEmpty(x.key); });
            foreach (ChefProfile chef in p.chefs)
                if (chef.unlocked == null) chef.unlocked = new List<int>();
            if (p.stats == null) p.stats = new RoadStats();
            if (p.stats.best == null) p.stats.best = new List<BestScore>();
            // Plots owned: the starting ones plus one per Seed shelf level.
            int plots = Math.Min(RoadTuning.MaxPlots, RoadTuning.StartPlots + Math.Max(0, p.upgrades[(int)Upgrade.SeedShelf]));
            while (p.plots.Count < plots) p.plots.Add(new Plot());

            RoadRun r = save.run;
            if (r.nodes == null) r.nodes = new List<RoadNode>();
            r.nodes.RemoveAll(delegate(RoadNode x) { return x == null; });
            foreach (RoadNode node in r.nodes)
            {
                if (node.twists == null) node.twists = new List<int>();
                if (node.next == null) node.next = new List<int>();
            }
            if (r.relics == null) r.relics = new List<int>();
            if (r.boosts == null) r.boosts = new List<int>();
            if (r.pendingPrompts == null) r.pendingPrompts = new List<RoadPrompt>();
            r.pendingPrompts.RemoveAll(delegate(RoadPrompt x) { return x == null || x.options == null || x.options.Count == 0; });
            foreach (RoadPrompt prompt in r.pendingPrompts)
            {
                if (prompt.voter == null) prompt.voter = "";
                if (prompt.args == null) prompt.args = new List<int>();
            }
            return save;
        }

        internal static RoadSession Session(RoadSession session)
        {
            if (session == null) session = new RoadSession();
            if (session.ctxScene == null) session.ctxScene = "";
            if (session.prompt == null) session.prompt = new RoadPrompt();
            if (session.prompt.voter == null) session.prompt.voter = "";
            if (session.prompt.options == null) session.prompt.options = new List<int>();
            if (session.prompt.args == null) session.prompt.args = new List<int>();
            if (session.level == null) session.level = new RoadLevel();
            if (session.level.twists == null) session.level.twists = new List<int>();
            if (session.level.premium == null) session.level.premium = new List<int>();
            if (session.level.boosts == null) session.level.boosts = new List<int>();
            if (session.level.scene == null) session.level.scene = "";
            if (session.last == null) session.last = new RoadResult();
            if (session.last.harvested == null) session.last.harvested = new List<int>();
            if (session.last.seedsGained == null) session.last.seedsGained = new List<int>();
            return session;
        }
    }
}
