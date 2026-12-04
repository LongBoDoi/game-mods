using System;
using System.Collections.Generic;
using System.Globalization;
using Team17.Online;

using ChefSkills;

namespace ChefsRoad
{
    /// <summary>
    /// Chapter maps, built from the story session's own scene directory
    /// (<c>GameUtils.GetGameSession().Progress.GetSceneDirectory().Scenes</c>: the array index is the
    /// level index that saves and <c>ServerMessenger.LoadLevel(uint, ...)</c> use).
    /// <para>A kitchen is eligible when its entry is in world 1..6, has score boundaries, is not hidden,
    /// and has a variant with a scene for this player count whose level config is a campaign kitchen.
    /// Story cutscenes use <c>StoryLevelConfig</c> and the end-of-world boss fights
    /// <c>BossCampaignLevelConfig</c> (both run their own outro flow), Horde uses <c>HordeLevelConfig</c>:
    /// only <c>CampaignLevelConfigBase</c> kitchens that are not <c>BossCampaignLevelConfig</c> pass.</para>
    /// <para>A map has 5 columns: four of 2-3 nodes whose links branch and join, then the boss alone.
    /// Everything comes from the seed (System.Random), so the same seed gives the same map.</para>
    /// </summary>
    internal static class RoadMap
    {
        private const int BossColumn = 4;
        private const float ExtraLinkChance = 0.35f;
        private const float EventChance = 0.3f;
        private const int MaxEventNodes = 2;

        /// <summary>Players in the session (the variant a scene is picked for); 1 at least.</summary>
        internal static int Players
        {
            get
            {
                try
                {
                    FastList<User> users = ClientUserSystem.m_Users;
                    return users != null && users.Count > 0 ? users.Count : 1;
                }
                catch (Exception)
                {
                    return 1;
                }
            }
        }

        private static SceneDirectoryData.SceneDirectoryEntry[] Scenes()
        {
            try
            {
                GameSession session = GameUtils.GetGameSession();
                if (session == null || session.Progress == null) return null;
                SceneDirectoryData directory = session.Progress.GetSceneDirectory();
                return directory != null ? directory.Scenes : null;
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: không đọc được danh sách màn: " + error.Message);
                return null;
            }
        }

        /// <summary>The variant of directory entry <paramref name="index"/> for this player count, or null.</summary>
        internal static SceneDirectoryData.PerPlayerCountDirectoryEntry VariantAt(int index)
        {
            SceneDirectoryData.SceneDirectoryEntry[] scenes = Scenes();
            if (scenes == null || index < 0 || index >= scenes.Length || scenes[index] == null) return null;
            try
            {
                return scenes[index].GetSceneVarient(Players);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The directory variant whose scene is <paramref name="scene"/> for this player count, or null.</summary>
        internal static SceneDirectoryData.PerPlayerCountDirectoryEntry VariantOf(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return null;
            SceneDirectoryData.SceneDirectoryEntry[] scenes = Scenes();
            if (scenes == null) return null;
            for (int i = 0; i < scenes.Length; i++)
            {
                SceneDirectoryData.PerPlayerCountDirectoryEntry variant = VariantAt(i);
                if (variant != null && variant.SceneName == scene) return variant;
            }
            return null;
        }

        private static bool Eligible(SceneDirectoryData.SceneDirectoryEntry entry, int world, out SceneDirectoryData.PerPlayerCountDirectoryEntry variant)
        {
            variant = null;
            if (entry == null || (int)entry.World != world || !entry.HasScoreBoundaries || entry.IsHidden) return false;
            try
            {
                variant = entry.GetSceneVarient(Players);
            }
            catch (Exception)
            {
                return false;
            }
            if (variant == null || string.IsNullOrEmpty(variant.SceneName)) return false;
            LevelConfigBase config = variant.LevelConfig;
            // A directory whose configs aren't loaded can't be checked; score boundaries are the best sign then.
            if (config == null) return true;
            return config is CampaignLevelConfigBase && !(config is BossCampaignLevelConfig);
        }

        /// <summary>Directory indices of the eligible kitchens of a world (1..6), in directory order.</summary>
        internal static List<int> Kitchens(int world)
        {
            var list = new List<int>();
            SceneDirectoryData.SceneDirectoryEntry[] scenes = Scenes();
            if (scenes == null) return list;
            for (int i = 0; i < scenes.Length; i++)
            {
                SceneDirectoryData.PerPlayerCountDirectoryEntry variant;
                if (Eligible(scenes[i], world, out variant)) list.Add(i);
            }
            return list;
        }

        private static bool HasFire(int index)
        {
            SceneDirectoryData.PerPlayerCountDirectoryEntry variant = VariantAt(index);
            LevelConfigBase config = variant != null ? variant.LevelConfig : null;
            return config != null && config.m_hazardInfo != null && config.m_hazardInfo.FireConfigData != null;
        }

        /// <summary>
        /// The boss kitchen of a world: its last eligible kitchen (the Inferno's chapter takes the last
        /// one with fire settings, so its grease fires can start). -1 when the world has none.
        /// </summary>
        internal static int BossKitchen(int world)
        {
            List<int> kitchens = Kitchens(world);
            if (kitchens.Count == 0) return -1;
            if (world >= 1 && world < RoadTables.BossOfChapter.Length && RoadTables.BossOfChapter[world] == Boss.Inferno)
                for (int i = kitchens.Count - 1; i >= 0; i--)
                    if (HasFire(kitchens[i])) return kitchens[i];
            return kitchens[kitchens.Count - 1];
        }

        /// <summary>The scene to load for a node: its kitchen's variant for this player count; null when none.</summary>
        internal static string SceneFor(RoadNode node)
        {
            if (node == null) return null;
            SceneDirectoryData.PerPlayerCountDirectoryEntry variant = VariantAt(node.sceneIndex);
            return variant != null && !string.IsNullOrEmpty(variant.SceneName) ? variant.SceneName : null;
        }

        /// <summary>The directory index to load a node by; -1 when the node has no valid kitchen.</summary>
        internal static int IndexFor(RoadNode node)
        {
            return SceneFor(node) != null ? node.sceneIndex : -1;
        }

        internal static RoadNode Node(RoadRun run, int id)
        {
            if (run == null || run.nodes == null) return null;
            for (int i = 0; i < run.nodes.Count; i++)
                if (run.nodes[i] != null && run.nodes[i].id == id) return run.nodes[i];
            return null;
        }

        internal static bool Playable(RoadNode node)
        {
            return node != null && (node.type == (int)NodeType.Kitchen || node.type == (int)NodeType.Elite || node.type == (int)NodeType.Boss);
        }

        /// <summary>Node ids that can be chosen now: the first column at the chapter start, else the links of the last node done.</summary>
        internal static List<int> Reachable(RoadRun run)
        {
            var ids = new List<int>();
            if (run == null || run.nodes == null) return ids;
            if (run.position < 0)
            {
                foreach (RoadNode node in run.nodes)
                    if (node.column == 0 && !node.done) ids.Add(node.id);
                return ids;
            }
            RoadNode at = Node(run, run.position);
            if (at == null) return ids;
            foreach (int id in at.next)
            {
                RoadNode node = Node(run, id);
                if (node != null && !node.done && !ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        /// <summary>
        /// Builds chapter <paramref name="chapter"/>'s map into <c>save.run</c> (nodes, chapter, seed,
        /// position, pending node). False, with the run left untouched, when the chapter's world has no
        /// eligible kitchen (not a story session, or another directory).
        /// </summary>
        internal static bool NewChapter(RoadSave save, int chapter, int seed)
        {
            if (save == null) return false;
            chapter = Math.Max(1, Math.Min(RoadTables.Chapters, chapter));
            int world = chapter;
            List<int> kitchens = Kitchens(world);
            int boss = BossKitchen(world);
            if (kitchens.Count == 0 || boss < 0)
            {
                Plugin.Log.LogWarning("Con đường đầu bếp: thế giới " + world + " không có bếp nào dùng được (đây có phải phiên cốt truyện không?).");
                return false;
            }
            var rng = new Random(seed);
            int roadPlus = save.profile.roadPlus;

            // Rows per column before the boss: 2-3 each, at most MapMaxNodes - 1 in all.
            var rows = new int[BossColumn];
            int total = 0;
            for (int c = 0; c < BossColumn; c++)
            {
                rows[c] = rng.Next(RoadTuning.MapMinRows, RoadTuning.MapMaxRows + 1);
                total += rows[c];
            }
            while (total > RoadTuning.MapMaxNodes - 1)
            {
                int c = rng.Next(BossColumn);
                if (rows[c] <= RoadTuning.MapMinRows) continue;
                rows[c]--;
                total--;
            }

            var nodes = new List<RoadNode>();
            var columns = new List<RoadNode>[BossColumn + 1];
            int id = 0;
            for (int c = 0; c <= BossColumn; c++)
            {
                columns[c] = new List<RoadNode>();
                int count = c == BossColumn ? 1 : rows[c];
                for (int r = 0; r < count; r++)
                {
                    var node = new RoadNode { id = id++, column = c, row = r, type = (int)NodeType.Kitchen };
                    columns[c].Add(node);
                    nodes.Add(node);
                }
            }
            columns[BossColumn][0].type = (int)NodeType.Boss;
            AssignTypes(columns, rng);
            for (int c = 0; c < BossColumn; c++) Link(columns[c], columns[c + 1], rng);

            // Kitchens: no repeat in the chapter while the world has enough, never the boss kitchen when avoidable.
            var bag = new List<int>();
            foreach (RoadNode node in nodes)
            {
                if (node.type == (int)NodeType.Boss)
                {
                    node.sceneIndex = boss;
                    node.boss = (int)RoadTables.BossOfChapter[chapter];
                }
                else if (Playable(node))
                {
                    if (bag.Count == 0)
                    {
                        bag.AddRange(kitchens);
                        if (bag.Count > 1) bag.Remove(boss);
                    }
                    int pick = rng.Next(bag.Count);
                    node.sceneIndex = bag[pick];
                    bag.RemoveAt(pick);
                }
                if (node.sceneIndex >= 0) node.label = LabelOf(node.sceneIndex);
                node.heat = Playable(node) ? RoadTuning.HeatFor(chapter, (NodeType)node.type, roadPlus) : 0;
                node.twists = TwistsFor(node, chapter, roadPlus, rng);
            }
            AssignEvents(nodes, chapter, save.run.eventsSeen, rng);

            save.run.chapter = chapter;
            save.run.seed = seed;
            save.run.nodes = nodes;
            save.run.position = -1;
            save.run.pendingNode = -1;
            return true;
        }

        // Column 0 is all kitchens (the chapter starts with a level); the boss column is set already.
        // Before the boss: at least one Market, one Elite and one Rest; the Rest sits right before the boss.
        private static void AssignTypes(List<RoadNode>[] columns, Random rng)
        {
            Pick(columns[3], rng).type = (int)NodeType.Rest;
            Pick(Free(columns[rng.Next(1, 3)]), rng).type = (int)NodeType.Market;
            var spots = new List<RoadNode>();
            for (int c = 1; c < BossColumn; c++) spots.AddRange(Free(columns[c]));
            Pick(spots, rng).type = (int)NodeType.Elite;
            int events = 0;
            for (int c = 1; c < BossColumn; c++)
                foreach (RoadNode node in Free(columns[c]))
                    if (events < MaxEventNodes && rng.NextDouble() < EventChance)
                    {
                        node.type = (int)NodeType.Event;
                        events++;
                    }
            if (events == 0)
            {
                var left = new List<RoadNode>();
                for (int c = 1; c < BossColumn; c++) left.AddRange(Free(columns[c]));
                if (left.Count > 1) Pick(left, rng).type = (int)NodeType.Event;
            }
        }

        // Nodes still plain kitchens (the ones a special type may take).
        private static List<RoadNode> Free(List<RoadNode> column)
        {
            return column.FindAll(delegate(RoadNode n) { return n.type == (int)NodeType.Kitchen; });
        }

        private static RoadNode Pick(List<RoadNode> list, Random rng)
        {
            return list[rng.Next(list.Count)];
        }

        // Each node links to the node at its relative height in the next column, every node of the next
        // column gets at least one link in, and a few extra links to a neighbour make branches; extra
        // links never cross an existing one, so the drawn map stays readable.
        private static void Link(List<RoadNode> from, List<RoadNode> to, Random rng)
        {
            int n = from.Count, m = to.Count;
            for (int i = 0; i < n; i++)
            {
                int j = n == 1 ? -1 : (int)Math.Round(i * (m - 1) / (double)(n - 1), MidpointRounding.AwayFromZero);
                if (j < 0)
                {
                    foreach (RoadNode target in to) AddLink(from[i], target);
                    continue;
                }
                AddLink(from[i], to[j]);
            }
            for (int j = 0; j < m; j++)
            {
                bool linked = false;
                foreach (RoadNode node in from)
                    if (node.next.Contains(to[j].id)) linked = true;
                if (linked) continue;
                int i = m == 1 ? 0 : (int)Math.Round(j * (n - 1) / (double)(m - 1), MidpointRounding.AwayFromZero);
                AddLink(from[i], to[j]);
            }
            if (m == 1 || n == 1) return;
            for (int i = 0; i < n; i++)
            {
                if (rng.NextDouble() >= ExtraLinkChance) continue;
                int j = (int)Math.Round(i * (m - 1) / (double)(n - 1), MidpointRounding.AwayFromZero) + (rng.Next(2) == 0 ? -1 : 1);
                if (j < 0 || j >= m || Crosses(from, to, i, j)) continue;
                AddLink(from[i], to[j]);
            }
        }

        private static void AddLink(RoadNode from, RoadNode to)
        {
            if (!from.next.Contains(to.id)) from.next.Add(to.id);
        }

        private static bool Crosses(List<RoadNode> from, List<RoadNode> to, int i, int j)
        {
            for (int a = 0; a < from.Count; a++)
                for (int b = 0; b < to.Count; b++)
                    if (from[a].next.Contains(to[b].id) && ((a < i && b > j) || (a > i && b < j))) return true;
            return false;
        }

        private static List<int> TwistsFor(RoadNode node, int chapter, int roadPlus, Random rng)
        {
            var twists = new List<int>();
            if (node.type == (int)NodeType.Boss)
            {
                int boss = node.boss;
                if (boss > 0 && boss < RoadTables.BossTwists.Length) twists.AddRange(RoadTables.BossTwists[boss]);
                return twists;
            }
            int count = node.type == (int)NodeType.Kitchen ? RoadTuning.KitchenTwists :
                node.type == (int)NodeType.Elite ? RoadTuning.EliteTwists : 0;
            if (count == 0) return twists;
            List<int> pool = RoadTables.TwistPool(chapter, roadPlus);
            // A grease fire needs the kitchen's fire settings.
            if (!HasFire(node.sceneIndex)) pool.Remove((int)Twist.GreaseFire);
            while (twists.Count < count && pool.Count > 0)
            {
                int pick = rng.Next(pool.Count);
                twists.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return twists;
        }

        // Event cards not seen in this chapter first; when all are seen, any of the chapter's again.
        private static void AssignEvents(List<RoadNode> nodes, int chapter, int seen, Random rng)
        {
            List<int> all = RoadStory.EventsOfChapter(chapter);
            var fresh = all.FindAll(delegate(int e) { return e < 31 && (seen & (1 << e)) == 0; });
            foreach (RoadNode node in nodes)
            {
                if (node.type != (int)NodeType.Event) continue;
                if (fresh.Count == 0) fresh.AddRange(all);
                if (fresh.Count == 0) break;
                int pick = rng.Next(fresh.Count);
                node.eventId = fresh[pick];
                fresh.RemoveAt(pick);
            }
        }

        private static string LabelOf(int index)
        {
            SceneDirectoryData.SceneDirectoryEntry[] scenes = Scenes();
            if (scenes != null && index >= 0 && index < scenes.Length && scenes[index] != null && !string.IsNullOrEmpty(scenes[index].Label))
                return scenes[index].Label;
            return index.ToString(CultureInfo.InvariantCulture);
        }
    }
}
