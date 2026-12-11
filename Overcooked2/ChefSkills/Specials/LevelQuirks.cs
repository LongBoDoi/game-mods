using System;
using System.Collections.Generic;
using ChefSkills.Specials;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChefSkills
{
    /// <summary>
    /// How many skill points each quirk frees on the level being loaded. A quirk whose drawback
    /// depends on the level (Germaphobe needs sinks, Vegetarian raw meat or fish...) can't be
    /// picked where it costs nothing (0 points, see <see cref="Off"/>) and frees 2 where the level
    /// leans on it; the rest keep their catalog value. Every machine scans its own copy of the
    /// level, but online the host's result is the one used everywhere (SkillSync writes it with
    /// each round and the others take it through <see cref="UseHost"/>): a machine checking a build
    /// with other numbers would reset that player's skills.
    /// </summary>
    internal static class LevelQuirks
    {
        internal enum Why
        {
            None, NoSinks, Sinks, NoMeat, MostlyMeat, NothingBurns, FireHazards, DeathHazards, OneStation,
            BoardsAndSinks, ClosedKitchen
        }

        // Sinks this close together are one washing spot (as Tunnel Vision counts them).
        private const float SinkJoin = 1.5f;

        // The walk over the kitchen floor (see ScanHazards): grid step, how far a floor may rise or
        // drop between steps and still be walked on, and when to stop and call the kitchen open.
        private const float WalkStep = 0.4f;
        private const float WalkClimb = 0.45f;
        private const int WalkCells = 40000;

        private static readonly Dictionary<Special, int> s_refund = new Dictionary<Special, int>();
        private static readonly Dictionary<Special, Why> s_why = new Dictionary<Special, Why>();

        /// <summary>The points <paramref name="id"/> frees on this level (its catalog value until a level is scanned).</summary>
        internal static int RefundOf(Special id, int catalog)
        {
            int refund;
            return s_refund.TryGetValue(id, out refund) ? refund : catalog;
        }

        /// <summary>The quirk does nothing on this level, so it can't be picked here.</summary>
        internal static bool Off(Special id)
        {
            int refund;
            return s_refund.TryGetValue(id, out refund) && refund <= 0;
        }

        /// <summary>Why this level changes the quirk's points, in the language in use; null when it doesn't.</summary>
        internal static string Reason(Special id)
        {
            Why why;
            if (!s_why.TryGetValue(id, out why)) return null;
            switch (why)
            {
                case Why.NoSinks: return Lang.T("NO SINKS ON THIS LEVEL", "MÀN NÀY KHÔNG CÓ BỒN RỬA");
                case Why.Sinks: return Lang.T("THIS LEVEL HAS DISHES TO WASH", "MÀN NÀY CÓ ĐĨA PHẢI RỬA");
                case Why.NoMeat: return Lang.T("NO RAW MEAT OR FISH ON THIS LEVEL", "MÀN NÀY KHÔNG CÓ THỊT, CÁ SỐNG");
                case Why.MostlyMeat: return Lang.T("MOST ORDERS NEED MEAT OR FISH", "PHẦN LỚN MÓN CẦN THỊT HAY CÁ");
                case Why.NothingBurns: return Lang.T("NOTHING CAN CATCH FIRE ON THIS LEVEL", "MÀN NÀY KHÔNG CÓ GÌ BẮT LỬA");
                case Why.FireHazards: return Lang.T("THIS LEVEL STARTS FIRES", "MÀN NÀY CÓ LỬA TỰ BÙNG");
                case Why.DeathHazards: return Lang.T("WATER, TRAFFIC OR HOLES ON THIS LEVEL", "MÀN NÀY CÓ NƯỚC, XE HAY HỐ");
                case Why.OneStation: return Lang.T("ONLY ONE BOARD OR SINK ON THIS LEVEL", "MÀN NÀY CHỈ CÓ MỘT THỚT HAY BỒN RỬA");
                case Why.BoardsAndSinks: return Lang.T("BOTH CHOPPING AND WASHING ON THIS LEVEL", "MÀN NÀY CÓ CẢ THÁI LẪN RỬA");
                case Why.ClosedKitchen: return Lang.T("NOBODY CAN FALL OR DIE ON THIS LEVEL", "MÀN NÀY KHÔNG AI RƠI HAY CHẾT ĐƯỢC");
                default: return null;
            }
        }

        /// <summary>
        /// This level's points for every quirk, as the host writes them for the other machines:
        /// "id:points:why.id:points:why..." (see <see cref="UseHost"/>).
        /// </summary>
        internal static string Format()
        {
            var parts = new List<string>();
            foreach (Special id in Enum.GetValues(typeof(Special)))
            {
                SpecialInfo info = SpecialCatalog.Info(id);
                if (info == null || info.Kind != SpecialKind.Quirk) continue;
                Why why;
                s_why.TryGetValue(id, out why);
                parts.Add((int)id + ":" + info.Refund + ":" + (int)why);
            }
            return string.Join(".", parts.ToArray());
        }

        /// <summary>
        /// Online, uses the host's points (from <see cref="Format"/> on the host) instead of this
        /// machine's own scan, so every machine checks every build against the same numbers.
        /// Returns false, keeping this machine's scan, when the text can't be read.
        /// </summary>
        internal static bool UseHost(string table)
        {
            var refund = new Dictionary<Special, int>();
            var why = new Dictionary<Special, Why>();
            if (table == null) return false;
            foreach (string part in table.Split('.'))
            {
                string[] fields = part.Split(':');
                int id, points, reason;
                if (fields.Length != 3 || !int.TryParse(fields[0], out id) || !int.TryParse(fields[1], out points) ||
                    !int.TryParse(fields[2], out reason) || points < 0 || points > 9)
                    return false;
                refund[(Special)id] = points;
                if (reason > 0 && Enum.IsDefined(typeof(Why), reason)) why[(Special)id] = (Why)reason;
            }
            s_refund.Clear();
            s_why.Clear();
            foreach (KeyValuePair<Special, int> pair in refund) s_refund[pair.Key] = pair.Value;
            foreach (KeyValuePair<Special, Why> pair in why) s_why[pair.Key] = pair.Value;
            Plugin.Log.LogInfo("Điểm tật theo chủ phòng: " + table);
            return true;
        }

        /// <summary>Reads the loaded level (call once per level, before any build is checked).</summary>
        internal static void Scan()
        {
            s_refund.Clear();
            s_why.Clear();
            try
            {
                ScanSinksAndBoards();
                ScanMeat();
                ScanFire();
                ScanHazards();
            }
            catch (Exception error)
            {
                // Half a scan could differ between machines: fall back to the catalog everywhere.
                s_refund.Clear();
                s_why.Clear();
                Plugin.Log.LogError("Không đọc được màn để tính điểm tật, dùng điểm mặc định: " + error);
                return;
            }
            var text = new List<string>();
            foreach (KeyValuePair<Special, int> pair in s_refund)
                text.Add(pair.Key + " +" + pair.Value + " (" + s_why[pair.Key] + ")");
            Plugin.Log.LogInfo("Điểm tật của màn này: " + string.Join(", ", text.ToArray()));
        }

        private static void Set(Special id, int refund, Why why)
        {
            s_refund[id] = refund;
            s_why[id] = why;
        }

        private static void ScanSinksAndBoards()
        {
            int boards = Object.FindObjectsOfType<Workstation>().Length;
            var spots = new List<Vector3>();
            foreach (WashingStation sink in Object.FindObjectsOfType<WashingStation>())
            {
                Vector3 at = sink.transform.position;
                if (!spots.Exists(p => (p - at).sqrMagnitude < SinkJoin * SinkJoin)) spots.Add(at);
            }
            // A water gun washes too (dirty stacks where they stand): each is a washing spot.
            int sinks = spots.Count + Object.FindObjectsOfType<WaterGunSpray>().Length;

            if (sinks == 0) Set(Special.Germaphobe, 0, Why.NoSinks);
            else Set(Special.Germaphobe, 2, Why.Sinks);

            // Locked to the first board or sink: free with one station, dear when both jobs exist.
            if (boards > 0 && sinks > 0) Set(Special.TunnelVision, 2, Why.BoardsAndSinks);
            else if (boards + sinks <= 1) Set(Special.TunnelVision, 0, Why.OneStation);
        }

        private static void ScanMeat()
        {
            // The crates decide when there are any: the quirk refuses exactly what IsRawMeat calls
            // raw (a crate of chicken nuggets isn't), which recipe names can't tell apart.
            PickupItemSpawner[] crates = Object.FindObjectsOfType<PickupItemSpawner>();
            bool crate = false;
            foreach (PickupItemSpawner spawner in crates)
                if (CarryingModule.IsRawMeat(spawner.m_itemPrefab)) crate = true;

            int recipes = 0, meaty = 0;
            LevelConfigBase config = GameUtils.GetLevelConfig();
            List<OrderDefinitionNode> list = config != null ? config.GetAllRecipes() : null;
            var seen = new HashSet<OrderDefinitionNode>();
            for (int i = 0; list != null && i < list.Count; i++)
            {
                if (list[i] == null || !seen.Add(list[i])) continue;
                recipes++;
                if (HasMeat(list[i], 0)) meaty++;
            }

            if (crates.Length > 0 ? !crate : meaty == 0) Set(Special.Vegetarian, 0, Why.NoMeat);
            else if (recipes > 0 && meaty * 2 >= recipes) Set(Special.Vegetarian, 2, Why.MostlyMeat);
        }

        /// <summary>Does the recipe need raw meat or fish (optional parts don't count)?</summary>
        private static bool HasMeat(OrderDefinitionNode node, int depth)
        {
            if (node == null || depth > 8) return false;
            if (node is IngredientOrderNode) return CarryingModule.IsMeatName(node.name);
            CompositeOrderNode composite = node as CompositeOrderNode;
            if (composite == null || composite.m_composition == null) return false;
            foreach (OrderDefinitionNode part in composite.m_composition)
                if (HasMeat(part, depth + 1)) return true;
            return false;
        }

        private static void ScanFire()
        {
            // Without the level's fire settings nothing can be set alight (ServerFlammable needs them).
            LevelConfigBase config = GameUtils.GetLevelConfig();
            if (config == null || config.m_hazardInfo == null || config.m_hazardInfo.FireConfigData == null)
            {
                Set(Special.Pyrophobe, 0, Why.NothingBurns);
                return;
            }
            if (Object.FindObjectsOfType<FireHazardSpawner>().Length > 0 ||
                Object.FindObjectsOfType<TriggerIgniteArea>().Length > 0 ||
                Object.FindObjectsOfType<FlamethrowerSpray>().Length > 0)
                Set(Special.Pyrophobe, 2, Why.FireHazards);
        }

        /// <summary>
        /// Fragile only costs where a chef can die. Walks the floor from where the chefs stand, a
        /// step at a time on a grid, going wherever a chef fits: a reachable drop (an edge, a hole,
        /// water below the floor) or a respawn volume (water, traffic) means a chef can die there; a
        /// kitchen closed in by walls and counters means nobody can, and Fragile is off.
        /// </summary>
        private static void ScanHazards()
        {
            PlayerControls[] chefs = Object.FindObjectsOfType<PlayerControls>();
            if (chefs.Length == 0) return;
            GameObject first = chefs[0].gameObject;
            CapsuleCollider body = first.GetComponentInChildren<CapsuleCollider>();
            float radius = body != null ? body.radius * Mathf.Abs(body.transform.lossyScale.x) : 0.4f;
            float height = body != null ? Mathf.Max(body.height * Mathf.Abs(body.transform.lossyScale.y), radius * 2f) : 1.6f;
            int mask = 0;
            for (int layer = 0; layer < 32; layer++)
                if (!Physics.GetIgnoreLayerCollision(first.layer, layer)) mask |= 1 << layer;

            var open = new Queue<Vector3>();
            var seen = new HashSet<long>();
            Vector3 origin = first.transform.position;
            foreach (PlayerControls chef in chefs)
            {
                Vector3 ground;
                if (Ground(chef.transform.position, mask, out ground) && seen.Add(Key(ground, origin))) open.Enqueue(ground);
            }

            string found = null;
            bool hazard = false;
            var steps = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            while (open.Count > 0 && found == null)
            {
                if (seen.Count > WalkCells) { found = "no end to the floor"; break; }
                Vector3 at = open.Dequeue();
                foreach (Collider touched in Physics.OverlapSphere(at + Vector3.up * radius, radius, ~0, QueryTriggerInteraction.Collide))
                {
                    RespawnCollider respawn = touched.GetComponent<RespawnCollider>();
                    if (respawn == null) continue;
                    found = respawn.name + " at " + at;
                    hazard = respawn.name != "KillPlane" && respawn.GetComponentInParent<LevelBounds>() == null;
                    break;
                }
                for (int d = 0; d < steps.Length && found == null; d++)
                {
                    Vector3 next = at + steps[d] * WalkStep;
                    if (!seen.Add(Key(next, origin)) || Blocked(next, radius, height, mask)) continue;
                    Vector3 ground;
                    if (!Ground(next, mask, out ground)) found = "a drop at " + next;
                    else open.Enqueue(ground);
                }
            }
            Plugin.Log.LogInfo("Fragile: đi được " + seen.Count + " ô sàn, " + (found ?? "không chỗ nào rơi hay chết được"));
            if (found == null) Set(Special.Fragile, 0, Why.ClosedKitchen);
            else if (hazard) Set(Special.Fragile, 2, Why.DeathHazards);
        }

        /// <summary>The floor under <paramref name="at"/>, within a step's climb or drop.</summary>
        private static bool Ground(Vector3 at, int mask, out Vector3 ground)
        {
            RaycastHit hit;
            ground = at;
            if (!Physics.Raycast(at + Vector3.up * WalkClimb, Vector3.down, out hit, WalkClimb * 2f, mask, QueryTriggerInteraction.Ignore))
                return false;
            ground = hit.point;
            return true;
        }

        /// <summary>Something solid (a wall, a counter) where a chef standing at <paramref name="at"/> would be; chefs don't count.</summary>
        private static bool Blocked(Vector3 at, float radius, float height, int mask)
        {
            Vector3 bottom = at + Vector3.up * (radius + WalkClimb);
            Vector3 top = at + Vector3.up * Mathf.Max(height - radius, radius + WalkClimb);
            foreach (Collider hit in Physics.OverlapCapsule(bottom, top, radius * 0.9f, mask, QueryTriggerInteraction.Ignore))
                if (hit.GetComponentInParent<PlayerControls>() == null) return true;
            return false;
        }

        private static long Key(Vector3 at, Vector3 origin)
        {
            long x = Mathf.RoundToInt((at.x - origin.x) / WalkStep) + 100000;
            long z = Mathf.RoundToInt((at.z - origin.z) / WalkStep) + 100000;
            return x * 1000000L + z;
        }
    }
}
