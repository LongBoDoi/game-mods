using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// A block of stations a chef steers from a terminal and no chef rides on (story 6-4: two of four crates each, only some of them beside the
    /// kitchen's floor at a time). The game moves it over the tile grid, off taken tiles. Where it can lie is found a tile at a time; the planner
    /// has it steered to where the most of what the open orders ask of its stations can be had, and bots go there ahead of it.
    /// </summary>
    internal sealed class Block
    {
        /// <summary>A place it gets to from where it lies.</summary>
        internal sealed class Berth
        {
            internal GridIndex Tile;
            internal Vector3 At;
            internal Berth Before;   // a tile nearer to where it lies
            internal int Steps;
            internal readonly Dictionary<Station, int> Gives = new Dictionary<Station, int>();   // what some bot could use there, and which, a bit each

            /// <summary>One of its belts takes a thing from one of these bots to one of those there.</summary>
            internal bool Takes(int from, int to)
            {
                foreach (KeyValuePair<Station, int> a in Gives)
                {
                    int who = 0;
                    Station s = (a.Value & from) != 0 ? a.Key : null;
                    for (int i = 0; s != null && s.Kind == Spot.Conveyor && i < 40; i++, s = s.Next) if (Gives.TryGetValue(s, out who) && (who & to) != 0) return true;
                }
                return false;
            }
        }

        private static readonly FieldInfo GridF = AccessTools.Field(typeof(ServerPilotMovement), "m_gridManager"),
            BodyF = AccessTools.Field(typeof(ServerPilotMovement), "m_collider"), SizeF = AccessTools.Field(typeof(ServerPilotMovement), "m_extents");
        private const float Speed = 4f;   // PilotMovement.MoveSpeed
        private static readonly int[] DX = { 1, -1, 0, 0 }, DZ = { 0, 0, 1, -1 };
        private static readonly Collider[] s_hits = new Collider[128];

        internal readonly ServerPilotMovement Pilot;
        internal readonly bool Bare;                                // stations and no floor
        internal readonly List<Station> Helms = new List<Station>();
        internal readonly List<Berth> Berths = new List<Berth>();   // the nearest first, the first one where it lies
        internal bool Away;                                         // at the controls, or not yet still again: nothing on it can be used
        internal bool Ours;                                         // a bot has put it where it lies, not a player
        internal float LiesSince;
        private readonly List<Transform> parts = new List<Transform>();
        private readonly GridManager grid;
        private readonly Collider body;
        private readonly Dictionary<int, bool> clear = new Dictionary<int, bool>();
        private readonly Dictionary<Station, Stop[]> coming = new Dictionary<Station, Stop[]>();
        private Vector3 was;
        private float stirredAt = -9f, exploredAt = -9f;

        internal Block(ServerPilotMovement pilot, PilotMovement of)
        {
            Pilot = pilot;
            was = pilot.transform.position;
            grid = GridF.GetValue(pilot) as GridManager;
            body = BodyF.GetValue(pilot) as Collider;
            parts.Add(pilot.transform);
            foreach (FollowPilotMoved f in Object.FindObjectsOfType<FollowPilotMoved>()) if (f.Target == of) parts.Add(f.transform);
            Bare = grid != null && body != null && Kitchen.Stations.Exists(Carries)
                && !parts.Exists(p => System.Array.Exists(p.GetComponentsInChildren<Collider>(), Trodden));   // shortcut: one with room for a chef, but too little to be a deck, is left alone, steer it as well when it carries what is needed
        }

        // a floor with an open cell on it: stations may cover all of it (the island in the pool, city_h9)
        private static bool Trodden(Collider c)
        {
            if (!Nav.Ground(c)) return false;
            Bounds b = c.bounds;
            var open = new List<int>();
            Brain.Nav.Near(new Vector3(b.center.x, b.max.y, b.center.z), 0f, b.extents.magnitude, open);
            return open.Exists(i => { Vector3 p = Brain.Nav.Pos(i) - b.center; return Mathf.Abs(p.x) < b.extents.x - 0.3f && Mathf.Abs(p.z) < b.extents.z - 0.3f; });
        }

        internal bool Carries(Station s) { return s.Go != null && Part(s.Go.transform); }

        private bool Part(Transform t) { return parts.Exists(p => t.IsChildOf(p)); }

        /// <summary>Each think: whether it lies still.</summary>
        internal void Look()
        {
            Vector3 at = Pilot.transform.position;
            if (Nav.Steered(Pilot) || Brain.Flat(at, was) > 0.02f) stirredAt = Time.time;
            was = at;
            bool away = Time.time - stirredAt < 0.3f;
            if (away && !Away && Time.time - heldSince > 1f) path = null;   // a player has the controls: a bot's press set it off that long ago and missed
            if (Away && !away) { LiesSince = Time.time; Ours = path != null; exploredAt = -9f; path = null; coming.Clear(); }
            Away = away;
        }

        // --- where it can go ------------------------------------------------------------------------------------

        private static int Key(GridIndex t) { return (t.X + 500) * 1000 + t.Z + 500; }

        /// <summary>The places it gets to a tile at a time, and what is had there. Looked for again now and then: another block goes out of the way, a bot gets elsewhere.</summary>
        internal void Explore()
        {
            if (Away || Time.time - exploredAt < 2f) return;
            exploredAt = Time.time;
            Berths.Clear();
            GridIndex here = grid.GetGridLocationFromPos(Pilot.transform.position);
            var seen = new HashSet<int> { Key(here) };
            Berths.Add(new Berth { Tile = here, At = grid.GetPosFromGridLocation(here) });
            for (int q = 0; q < Berths.Count && Berths.Count < 400; q++)
                for (int d = 0; d < 4; d++)
                {
                    Berth b = Berths[q];
                    GridIndex t = new GridIndex(b.Tile.X + DX[d], b.Tile.Y, b.Tile.Z + DZ[d]);
                    if (seen.Add(Key(t)) && Fits(t)) Berths.Add(new Berth { Tile = t, At = grid.GetPosFromGridLocation(t), Before = b, Steps = b.Steps + 1 });
                }
            if (!Helms.Exists(h => Team.Bots.Exists(b => b.Reach(h) < float.MaxValue))) return;   // no bot gets to its controls
            var cells = new List<int>();
            foreach (Station s in Kitchen.Stations)
                if (s.Block == this)
                    foreach (Berth b in Berths)
                    {
                        cells.Clear();
                        Brain.Berthed(s, b.At - Pilot.transform.position, cells);
                        int who = 0;
                        foreach (Bot o in Team.Bots) if (o.Field != null && cells.Exists(c => o.Field.Dist[c] < float.MaxValue)) who |= 1 << o.Index;
                        if (who != 0) b.Gives[s] = who;
                    }
        }

        // no taken tile under it there, as the game asks (ServerPilotMovement.GridBoxCast), nothing its body would run into, nor the kitchen's floor
        private bool Fits(GridIndex t)
        {
            Point3 half = grid.GetGridHalfSize();
            if (Mathf.Abs(t.X) > half.X || Mathf.Abs(t.Z) > half.Z) return false;
            Vector3 mid = grid.GetPosFromGridLocation(t) + body.bounds.center - Pilot.transform.position, size = (Vector3)SizeF.GetValue(Pilot);
            GridIndex lo = grid.GetGridLocationFromPos(mid - size), hi = grid.GetGridLocationFromPos(mid + size);
            for (int x = lo.X; x <= hi.X; x++)
                for (int y = lo.Y; y <= hi.Y; y++)
                    for (int z = lo.Z; z <= hi.Z; z++)
                    {
                        GameObject on = grid.GetGridOccupant(new GridIndex(x, y, z));
                        if (on != null && on != Pilot.gameObject) return false;
                    }
            bool ok;
            if (!clear.TryGetValue(Key(t), out ok)) clear[Key(t)] = ok = Clear(mid, body.bounds.extents + new Vector3(-0.1f, 0.3f, -0.1f));
            return ok;
        }

        // nothing stands there for good: other blocks hold their tiles
        private bool Clear(Vector3 mid, Vector3 half)
        {
            int n = Physics.OverlapBoxNonAlloc(mid, half, s_hits);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i];
                if (c.isTrigger || Part(c.transform) || c.GetComponentInParent<FollowPilotMoved>() != null || c.GetComponentInParent<ServerPilotMovement>() != null
                    || c.GetComponentInParent<PlayerControls>() != null || c.GetComponentInParent<ServerCarryableItem>() != null) continue;
                if (Nav.Ground(c) || !Physics.GetIgnoreLayerCollision(body.gameObject.layer, c.gameObject.layer)) return false;
            }
            return true;
        }

        // --- under way ----------------------------------------------------------------------------------------------

        private List<Vector3> path;   // from where it set off or turned last, by where it turns, to
        private Berth goal;
        private Vector3 heldAt;
        private float heldSince, easeTill;

        internal bool LiesAt(Vector3 aim) { return Brain.Flat(Pilot.transform.position, aim) < 0.3f; }

        /// <summary>A bot takes the controls. False: there is no way there.</summary>
        internal bool SetOff(Vector3 aim)
        {
            exploredAt = -9f;
            Explore();
            coming.Clear();
            path = null;
            goal = Berths.Find(b => Brain.Flat(b.At, aim) < 0.3f);
            if (goal == null || goal.Steps == 0) return false;
            path = new List<Vector3>();
            for (Berth b = goal; b != null; b = b.Before)
                if (path.Count > 1 && Vector3.Angle(path[0] - path[1], b.At - path[0]) < 1f) path[0] = b.At; else path.Insert(0, b.At);
            var off = new List<Vector3>();
            for (int i = 0; i + 1 < path.Count; i++) off.Add(Aside(path[i], path[i + 1]));
            for (int i = 0; i + 1 < path.Count; i++) { path[i] += off[i]; path[i + 1] += off[i]; }
            heldSince = Time.time;
            easeTill = 0f;
            return true;
        }

        // its body is a little wider than its tiles: it goes a little off them past what it would be caught on (the kitchen's corner), within what the game's tile test allows (0.12 m)
        private Vector3 Aside(Vector3 a, Vector3 b)
        {
            Vector3 way = (b - a) * 0.5f, side = new Vector3(way.z, 0f, -way.x).normalized * 0.07f;
            Vector3 mid = a + way + body.bounds.center - Pilot.transform.position, half = body.bounds.extents - new Vector3(0.005f, 0.01f, 0.005f);
            if (way.x != 0f) half.x += Mathf.Abs(way.x) - 0.1f; else half.z += Mathf.Abs(way.z) - 0.1f;
            return Clear(mid, half) ? Vector3.zero : Clear(mid + side, half) ? side : Clear(mid - side, half) ? -side : Vector3.zero;
        }

        // the metres it still has to go
        private float Left()
        {
            if (path == null) return 0f;
            Vector3 leg = path[1] - path[0];
            float left = leg.magnitude - Vector3.Dot(Pilot.transform.position - path[0], leg.normalized);
            for (int i = 1; i + 1 < path.Count; i++) left += Brain.Flat(path[i], path[i + 1]);
            return left;
        }

        /// <summary>The metres it still has to go, and the way now, as long (zero: let go of the stick).</summary>
        internal float Way(out Vector3 way)
        {
            way = Vector3.zero;
            if (path == null) return 0f;
            Vector3 at = Pilot.transform.position;
            if (Brain.Flat(at, heldAt) > 0.03f) { heldAt = at; heldSince = Time.time; }
            Vector3 leg = (path[1] - path[0]).normalized;
            if (path.Count > 2 && Vector3.Dot(path[1] - at, leg) < 0.05f) { path.RemoveAt(0); leg = (path[1] - path[0]).normalized; }
            float left = Left();
            if (Time.time - heldSince > 0.2f)   // stopped short of a taken tile past the turn: let go for a moment, and the game draws it on to its own
            {
                easeTill = Time.time + 0.3f;
                heldSince = easeTill;
            }
            if (Time.time < easeTill) return left;
            way = path[1] - leg * Mathf.Max(0f, Vector3.Dot(path[1] - at, leg) - 0.4f) - at;   // to a little ahead on its line: it slides off what it touches
            way.y = 0f;
            way = way.normalized * left;
            return left;
        }

        /// <summary>With a bot at the controls: from when a station of it can be used where it goes, so others go ahead and wait there.</summary>
        internal void Foresee(Station s)
        {
            if (!Away || path == null) return;
            Stop[] two;
            if (!coming.TryGetValue(s, out two))
            {
                Vector3 off = goal.At - Pilot.transform.position;
                coming[s] = two = new Stop[] { new Stop { Of = s, From = Time.time, Pos = s.Pos, Passes = true },
                    new Stop { Of = s, Pos = s.Pos + off, Till = float.MaxValue, To = float.MaxValue, Spots = new List<int>(), SpotsAt = float.MaxValue, SpotsTill = float.MaxValue } };
                Brain.Berthed(s, off, two[1].Spots);
            }
            two[0].Till = two[0].To = two[1].From = Time.time + Left() / Speed + 0.5f;   // and it is let go of, and still
            s.Stops.AddRange(two);
        }
    }

    internal static partial class Brain
    {
        private static readonly List<Block> s_blocks = new List<Block>();
        private struct Want { internal Station Of; internal float Prio; internal int Who; }   // Who: one of these bots has to get to it, a bit each

        private static readonly List<Want> s_asks = new List<Want>();   // what this think wants of stations on blocks, and its worth
        private struct Ride { internal float Prio; internal int From, To; }   // a carry nobody can do, but a belt between these bots and those would: the island in the pool (city_h9) joins its two shores where it lies between them

        private static readonly List<Ride> s_rides = new List<Ride>();
        private static Nav s_blocksOf;
        private static int s_blocksGen;
        private static float s_blockSaid;

        // the blocks and their terminals; before the stations' stand cells and next places are worked out
        private static void Blocks()
        {
            if (s_blocksOf != Nav)
            {
                s_blocksOf = Nav;
                s_blocksGen = -1;
                s_blocks.Clear();
                foreach (Terminal t in UnityEngine.Object.FindObjectsOfType<Terminal>())
                {
                    ServerPilotMovement p = t.m_pilotableObject != null ? t.m_pilotableObject.GetComponent<ServerPilotMovement>() : null;
                    if (p == null || t.m_pilotableObject is PilotRotation || Nav.Helm(t) >= 0) continue;   // it aims a cannon, or drives a floor chefs ride on (Helm.cs)
                    Block b = s_blocks.Find(x => x.Pilot == p) ?? new Block(p, t.m_pilotableObject);
                    if (!b.Bare) continue;
                    if (!s_blocks.Contains(b)) s_blocks.Add(b);
                    var s = new Station { Kind = Spot.Other, Go = t.gameObject, Target = t.gameObject, Pos = t.transform.position };
                    Nav.Beside(Footprint(t.gameObject), 0.9f, s.Stand);
                    b.Helms.Add(s);
                    if (Trace) Plugin.Log.LogInfo("bàn lái " + t.name + " ở " + s.Pos.ToString("F1") + " cho khối ở " + p.transform.position.ToString("F1") + ": " + s.Stand.Count + " chỗ đứng");
                }
            }
            if (s_blocks.Count == 0) return;
            if (s_blocksGen != Kitchen.StationsGen) foreach (Station s in Kitchen.Stations) s.Block = s_blocks.Find(b => b.Carries(s));
            s_blocksGen = Kitchen.StationsGen;
            s_asks.Clear();
            foreach (Block b in s_blocks) b.Look();
        }

        internal static Block BlockAt(Station helm) { return s_blocks.Find(b => b.Helms.Contains(helm)); }

        /// <summary>Where a station on a block is used from once it has come that far: straight before one of its sides.</summary>
        internal static void Berthed(Station s, Vector3 off, List<int> into)
        {
            Bounds b = Footprint(s.Go);
            b.center += off;
            Nav.Beside(b, 0.9f, into);
            into.RemoveAll(c => { Vector3 p = Nav.Pos(c) - b.center; return Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 0.45f; });
            Good(into, s.Go.transform.position + off, s.Go.transform.position.y);
        }

        // on a block, and some bot can have it where that can be steered to: its work is planned, and waits for the block
        private static bool Aboard(Station s)
        {
            s.Block.Explore();
            return s.Block.Berths.Exists(b => b.Gives.ContainsKey(s));
        }

        private static void Ask(Station s, float prio, int who = -1) { if (s.Block != null) s_asks.Add(new Want { Of = s, Prio = prio, Who = who }); }

        // the bots that get to a station: with its block at that place, or (null) wherever that can be steered to
        private static int Getters(Station s, Block.Berth at)
        {
            int who = 0, there;
            if (s.Block == null) { foreach (Bot b in Team.Bots) if (b.Reach(s) < float.MaxValue) who |= 1 << b.Index; }
            else foreach (Block.Berth p in s.Block.Berths) if ((at == null || p == at) && p.Gives.TryGetValue(s, out there)) who |= there;
            return who;
        }

        // what is carried all the way: no throw helps it on
        private static bool OnlyCarried(Job j) { return j.Act == Act.Carry && j.To != null && (j.Item != null ? !Bot.Throwable(j.Item.Go) : j.From != null && j.From.Kind != Spot.Crate); }

        // it lies on a block, and whoever takes it from there never gets on to where it goes (washed plates on the rack, dirty ones a belt brought over): on to a counter ashore first
        private static void Unload(Job j, Station from, int gets)
        {
            Ask(from, j.Prio);
            Bot by = null;
            for (int any = 0; any < 2 && by == null && (any == 0 || j.Item == null || !Passing(j.Item)); any++)   // by who gets to where it goes, if one can. While it rides over nobody else: its sender took it back three times
                foreach (Bot b in Team.Bots) if ((any == 1 || (gets & 1 << b.Index) != 0) && b.PickFor(j) < (by != null ? by.PickFor(j) : float.MaxValue)) by = b;
            Station spot = by != null ? FreeSlot(Spot.Counter, from.Pos, j.Item, null, by) : null;
            if (spot == null) return;
            if (spot.Block != null || by.Reach(spot) == float.MaxValue) { s_slots.Remove(spot); return; }
            var leg = new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = spot, Prio = j.Prio - 10f, Why = "khỏi khối: " + j.Why };
            Add(leg);
            leg.For = j.For;
        }

        // a block goes to where the most of what is asked of its stations is had, unless what is still wanted of it here is worth as much
        private static void Haul()
        {
            if (s_blocks.Count == 0) return;
            s_rides.Clear();
            foreach (Job j in s_jobs.ToArray())
            {
                if (Mathf.Max(j.Wait, j.Due) > 3f) continue;   // that pot isn't nearly done: there is time for other work till then (as in Pilot)
                Station from = j.Item != null && Passing(j.Item) ? Lands(j.Item) : j.From ?? (j.Item != null ? j.Item.On : null);
                int has = -1, gets = -1;   // what can't be thrown takes one bot who gets both to where it lies and to where it goes: with the dirty plates ashore on one side, the sink within reach of the other held the block there for 70 s
                if (OnlyCarried(j))
                {
                    gets = Getters(j.To, null);
                    if (from != null && from.Block != null && !from.Block.Berths.Exists(p => (Getters(from, p) & Getters(j.To, j.To.Block == from.Block ? p : null)) != 0)) { Unload(j, from, gets); continue; }
                    has = j.Item != null && j.Item.HeldBy != null ? 1 << j.Item.HeldBy.Index : from != null ? Getters(from, null) : -1;
                }
                if (ByBelt(j) && !Doable(j) && (gets == -1 || (has & gets) == 0))
                {
                    var r = new Ride { Prio = j.Prio };
                    foreach (Bot b in Team.Bots)
                    {
                        if (j.Item != null && j.Item.HeldBy != null ? j.Item.HeldBy == b : (j.Only == null || j.Only == b) && b.PickFor(j) < float.MaxValue) r.From |= 1 << b.Index;
                        if (b.Reach(j.To) < float.MaxValue) r.To |= 1 << b.Index;
                    }
                    if (gets != -1) r.To = gets;   // on a block: wherever that is steered to, once it is over
                    if (r.From != 0 && r.To != 0) s_rides.Add(r);
                }
                if (from != null && from.Kind != Spot.Crate) Ask(from, j.Prio, gets);   // for a crate the part has asked (Provide), whether there was a board for it or not
                if (j.To != null && j.To != from && (j.To.Kind != Spot.Conveyor || Ends(j.To) || (j.Item != null && j.Item.Kind == Kind.Plate && j.Item.HeldBy != null))) Ask(j.To, j.Prio, has);   // a belt cell on the way is half of a ride, counted already; a plate in hand has no other job
            }
            bool say = Trace && Time.time >= s_blockSaid;
            if (say) s_blockSaid = Time.time + 5f;
            foreach (Block b in s_blocks)
            {
                if (b.Away) continue;
                b.Explore();
                float here = Asked(b, b.Berths[0]), most = 0f;
                Block.Berth to = null;
                foreach (Block.Berth p in b.Berths)
                {
                    float gain = Asked(b, p) - here - 12f * (1.5f + 0.3f * p.Steps);   // to take and to leave the controls, and 0.3 s a tile
                    if (gain > most) { most = gain; to = p; }
                }
                if (say) Plugin.Log.LogInfo("khối ở " + b.Berths[0].At.ToString("F1") + ": " + b.Berths.Count + " chỗ, ở đây được " + Mathf.RoundToInt(here)
                    + (to != null ? ", ở " + to.At.ToString("F1") + " (" + to.Steps + " ô) hơn " + Mathf.RoundToInt(most) : ""));
                if (most < (here > 0f ? 100f : 1f) || ((here > 0f || !b.Ours) && Time.time - b.LiesSince < 5f)) continue;   // it has only just come for what is wanted here, or for what a player wants
                Station helm = null;
                float soon = float.MaxValue;
                foreach (Station h in b.Helms)
                    foreach (Bot o in Team.Bots)
                        if (o.Reach(h) < soon && Kitchen.Held(o.Chef) == null) { soon = o.Reach(h); helm = h; }
                if (helm != null) Add(new Job { Act = Act.Pilot, To = helm, Aim = to.At, Prio = Mathf.Min(700f, most), Why = "lái khối tới " + to.At.ToString("F1") });
            }
        }

        private static float Asked(Block b, Block.Berth at)
        {
            float worth = 0f;
            int who;
            foreach (Want a in s_asks) if (a.Of.Block == b && at.Gives.TryGetValue(a.Of, out who) && (who & a.Who) != 0) worth += a.Prio;
            foreach (Ride r in s_rides) if (at.Takes(r.From, r.To)) worth += r.Prio;
            return worth;
        }
    }
}
