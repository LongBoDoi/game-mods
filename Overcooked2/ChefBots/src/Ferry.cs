using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Belts as a way across. A carry no bot can do on foot or by a throw (a kitchen walled into halves) is put on a
    /// belt cell whose ride passes, in time, a cell that a bot who gets to the carry's station reaches; once it rides,
    /// that bot catches it like any belt item (Belts.cs). A belt that goes the other way, or the long way round, is
    /// turned by its button first, once nothing rides it. A plate riding a belt is caught onto a counter by the pass,
    /// and a plate on the far side of such a kitchen goes over before a dish is made on it.
    /// </summary>
    internal static partial class Brain
    {
        private static readonly List<Job> s_ferryJobs = new List<Job>();
        private static readonly List<Kitchen.Hop> s_ferryRide = new List<Kitchen.Hop>();
        private static readonly HashSet<Station> s_through = new HashSet<Station>(), s_ferryWays = new HashSet<Station>(), s_turning = new HashSet<Station>(), s_pressing = new HashSet<Station>();
        private static readonly List<Dictionary<Station, float>> s_ferryReach = new List<Dictionary<Station, float>>();
        private static readonly Dictionary<GameObject, bool> s_stranded = new Dictionary<GameObject, bool>();
        private static readonly List<bool> s_lostWas = new List<bool>();
        private static float[] s_pick = new float[0];
        private static bool[] s_toOk = new bool[0];
        private static float s_beltedAt = -1f, s_strandedAt = -1f, s_ferrySaid;
        private static bool s_belted;

        private const float TurnSecs = 2f;   // shortcut: a turntable's turn taken as 2 s, read the animation's length if a slow one misleads the choice
        private const float SlowRide = 20f;  // a ride this long is worth a button never pressed yet

        private static bool Belted()
        {
            if (s_beltedAt != s_thought)
            {
                s_beltedAt = s_thought;
                s_belted = false;
                foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Conveyor) { s_belted = true; break; }
            }
            return s_belted;
        }

        private static void Ferry()
        {
            if (!Belted()) return;
            CatchPlates();
            CatchPots();
            s_ferryJobs.Clear();
            foreach (Job j in s_jobs)
            {
                Job over = !ByBelt(j) || Doable(j) ? null : Over(j);
                if (over != null) s_ferryJobs.Add(over);
            }
            if (s_ferryJobs.Count == 0) return;
            int n = Team.Bots.Count;
            while (s_ferryReach.Count < n) s_ferryReach.Add(new Dictionary<Station, float>());
            foreach (Dictionary<Station, float> d in s_ferryReach) d.Clear();
            if (s_pick.Length < n) { s_pick = new float[n]; s_toOk = new bool[n]; }
            // what rides now, or is on its way onto a belt: a turn would send it the wrong way
            s_through.Clear();
            s_turning.Clear();
            s_pressing.Clear();
            foreach (Thing t in Kitchen.Things) if (Rides(t) > 0f) Through(t.On, Time.time - t.OnSince);
            foreach (Bot b in Team.Bots) if (b.Job != null && b.Job.Act == Act.Carry && b.Job.To != null && b.Job.To.Kind == Spot.Conveyor) Through(b.Job.To, 0f);
            s_ferryJobs.Sort(delegate (Job x, Job y) { return y.Prio.CompareTo(x.Prio); });
            bool turns = false;   // a turntable mid-turn: a ride through it reads as held till it is over
            foreach (Station s in Kitchen.Stations) if (s.Turning || (s.Moves.Count > 0 && Time.time - s.PressedAt < 3f)) { turns = true; break; }   // it starts a moment after the press; one the game lost can be repeated after 3 s (CanPress)
            bool say = Trace && Time.time >= s_ferrySaid;
            if (say) s_ferrySaid = Time.time + 5f;
            foreach (Job j in s_ferryJobs)
            {
                Thing item = j.Item;
                ServerCleanPlateStack stack = item == null && j.From != null ? Kitchen.CleanStackOn(j.From) : null;
                if (stack != null) item = Kitchen.ThingOf(Kitchen.TopPlate(stack));   // off a stack: its top plate, so the leg keeps its belt cell once lifted
                var leg = new Job { Act = Act.Carry, Item = item, From = j.From, Only = j.Only, Wait = j.Wait };
                for (int i = 0; i < n; i++)
                {
                    Bot b = Team.Bots[i];
                    s_toOk[i] = ReachOf(i, j.To) < float.MaxValue;
                    s_pick[i] = j.Only != null && j.Only != b ? float.MaxValue : item != null && item.HeldBy == b ? -1f : b.PickFor(leg);
                }
                if (j.To.Block != null && OnlyCarried(j))   // the block goes there once it is over; who has it and gets there himself needs no belt
                {
                    int has = 0, gets = Getters(j.To, null);
                    for (int i = 0; i < n; i++) if (s_pick[i] < float.MaxValue) has |= 1 << Team.Bots[i].Index;
                    for (int i = 0; i < n; i++) s_toOk[i] = (has & gets) == 0 && (gets & 1 << Team.Bots[i].Index) != 0;
                }
                if (j.To.Kind == Spot.Bin) { SideBin(j); continue; }   // any bin does: one on its own side, not a ride
                Station keep;
                if (item == null || !s_keep.TryGetValue(item.Go, out keep) || keep.Kind != Spot.Conveyor) keep = null;
                s_ferryWays.Clear();
                float now;
                Station a = Launch(j, keep, true, out now);
                Station press = null;
                float turned = float.MaxValue;
                foreach (Station sw in Kitchen.Stations)
                {
                    if (sw.Kind != Spot.Switch || sw.Shut || sw.Moves.Count == 0 || (s_slots.Contains(sw) && !s_pressing.Contains(sw)) || !Kitchen.CanPress(sw, null)) continue;
                    float secs = Turned(sw, j);
                    if (secs < turned) { turned = secs; press = sw; }
                }
                if (press != null && turned + 10f < now)   // turned first, the item is over much sooner: no slow ride meanwhile
                {
                    bool busy = !s_pressing.Contains(press) && Busy(press);
                    if (!busy && s_pressing.Add(press))
                    {
                        s_slots.Add(press);
                        foreach (Station m in press.Moves) s_turning.Add(m);
                        Add(new Job { Act = Act.Press, To = press, Prio = j.Prio - 5f, Why = "nhấn nút cho qua băng: " + j.Why });
                    }
                    if (say) Plugin.Log.LogInfo("qua băng: " + j + (busy ? ", chờ băng trống để nhấn " : ", nhấn ") + press + " (" + Secs(turned) + " thay vì " + Secs(now) + ")");
                    continue;
                }
                if (a == null) { if (say) Plugin.Log.LogInfo("qua băng: không có băng nào chở " + j); continue; }
                if (turns && now > SlowRide) continue;   // the long way round only once the turn shows where the short one goes
                s_slots.Add(a);
                Through(a, 0f);
                leg.To = a;
                leg.Prio = j.Prio - 10f;
                leg.Why = "qua băng: " + j.Why;
                Add(leg);
                leg.For = j.For;   // the plate stays that ticket's (PickPlate)
                if (say) Plugin.Log.LogInfo("qua băng: " + j + " đặt lên " + a + ", bắt sau " + Secs(now));
            }
        }

        // a carry worth a ride on a belt
        private static bool ByBelt(Job j)
        {
            if (j.Act != Act.Carry || j.To == null || (j.To.Kind == Spot.Conveyor && !Ends(j.To))) return false;
            if (j.Item != null && (j.Item.Flying || j.Item.HeldByHuman || Passing(j.Item))) return false;   // riding already: caught as a belt item
            // a free counter over there is only a parking spot: worth the ride for a plate (the dishes are made by the pass), an extinguisher or water gun that is wanted there (SendOver), or a base baked over there
            return j.To.Kind != Spot.Counter || !j.To.Free || (j.Item != null ? j.Item.Kind == Kind.Plate || j.Item.Kind == Kind.Extinguisher || OvenOver(j.Item) : j.From != null && Kitchen.CleanStackOn(j.From) != null);
        }

        // the job itself, but between halls a pot (no pizza) stays by its stove: its plate goes over to it, once it has all that can be
        // cooked in its own hall (null till then). Where no belt takes the plate there, or no counter is free for it, the pot goes
        private static Job Over(Job j)
        {
            ServerCleanPlateStack stack = Kitchen.CleanStackOn(j.To);
            Thing plate = j.Item != null && j.Item.Kind == Kind.Vessel && j.Item.Prep == null && j.To.Item != null ? Kitchen.ThingOf(stack != null ? Kitchen.TopPlate(stack) : j.To.Item) : null;
            if (plate == null || plate.Kind != Kind.Plate || s_halls.Count == 0) return j;
            int here = HallAt(plate.Pos), there = HallAt(j.Item.Pos);
            if (here == there || !Joins(here, there)) return j;
            if (ToBelt(j.Item)) return j;   // lifted for the ride: the counter it stood on is free only now
            // it goes over to another pot of its dish, or that pot comes to it
            if (s_ferryJobs.Exists(x => x.Item == plate) || s_jobs.Exists(x => x != j && x.To == j.To && x.Item != null && x.Item.Kind == Kind.Vessel && (Passing(x.Item) || Inside(x.Item, here) || ToBelt(x.Item)))) return null;
            Ticket t = Kitchen.Tickets.Find(x => x.Id.m_id == j.For);
            if (t == null || !Kitchen.Missing(Kitchen.Parts(t.Simple), Kitchen.Contents(plate)).TrueForAll(p => Saucy(p) || Lacks(here, p) == float.PositiveInfinity || s_jobs.Exists(x => x.To == j.To && x.Item != null && Inside(x.Item, there) && Kitchen.Same(x.Item.Node, p))))
                return stack != null && !Kitchen.Stations.Exists(s => s.Kind == Spot.Counter && s.Free && !s.Shut) ? j : null;   // half a dish off a stack needs a counter (Collect)
            Station spot = FreeSlot(Spot.Counter, j.Item.Pos, null, null);
            return spot != null ? new Job { Act = Act.Carry, Item = plate, From = j.To, To = spot, Prio = j.Prio, Why = j.Why, For = j.For } : j;
        }

        private static bool ToBelt(Thing t)
        {
            return t.HeldBy != null && t.HeldBy.Job != null && t.HeldBy.Job.To != null && t.HeldBy.Job.To.Kind == Spot.Conveyor;
        }

        // a belt takes things from one hall to another
        private static bool Joins(int from, int to)
        {
            return Kitchen.Stations.Exists(a => a.Kind == Spot.Conveyor && Inside(a, from) && Leads(a, to));
        }

        // whatever lies on it just now
        private static bool Leads(Station belt, int hall)
        {
            for (int i = 0; i < 40 && belt != null && belt.Kind == Spot.Conveyor; i++, belt = belt.Next) if (Inside(belt, hall)) return true;
            return false;
        }

        // a base with no oven in its own hall
        private static bool OvenOver(Thing v)
        {
            int here = HallAt(v.Pos);
            return v.Prep != null && !Kitchen.Stations.Exists(k => k.Kind == Spot.Cooker && Kitchen.Heats(k, v) && Inside(k, here));
        }

        private static string Secs(float s)
        {
            return s == float.MaxValue ? "∞" : s.ToString("F0") + "s";
        }

        private static float ReachOf(int bot, Station s)
        {
            float r;
            if (!s_ferryReach[bot].TryGetValue(s, out r)) s_ferryReach[bot][s] = r = s.Shut ? float.MaxValue : Team.Bots[bot].Reach(s);
            return r;
        }

        // the cells an item on this belt cell passes before it is taken off or lost
        private static void Through(Station on, float onFor)
        {
            Kitchen.Ride(on, onFor, s_ferryRide);
            for (int i = 0; i < s_ferryRide.Count; i++) s_through.Add(s_ferryRide[i].At);
        }

        // the nearest bin a bot that gets the item reaches (s_pick): the job goes there instead
        private static void SideBin(Job j)
        {
            Vector3 at = j.Item != null ? j.Item.Pos : j.From != null ? j.From.Pos : j.To.Pos;
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Bin || s.Fire || s.Stand.Count == 0 || Flat(s.Pos, at) >= bestD) continue;
                for (int i = 0; i < Team.Bots.Count; i++)
                    if (s_pick[i] < float.MaxValue && ReachOf(i, s) < float.MaxValue) { best = s; bestD = Flat(s.Pos, at); break; }
            }
            if (best != null) j.To = best;
        }

        private static bool Busy(Station sw)
        {
            foreach (Station m in sw.Moves) if (m.Turning || s_through.Contains(m)) return true;
            return false;
        }

        /// <summary>The belt cell to put the job's item on: a bot gets it there (s_pick), and its ride ends at the job's station or passes a cell
        /// that a bot who reaches that station (s_toOk) gets to in time. best: seconds until it is caught there. collect:
        /// the belts of every ride a carrier could start go in s_ferryWays.</summary>
        private static Station Launch(Job j, Station keep, bool collect, out float best)
        {
            best = float.MaxValue;
            Station pick = null;
            Vector3 from = j.Item != null ? j.Item.Pos : j.From != null ? j.From.Pos : Vector3.zero;
            foreach (Station a in Kitchen.Stations)
            {
                if (a.Kind != Spot.Conveyor || a.Stand.Count == 0 || a.Turning || s_turning.Contains(a)) continue;
                if (a != keep && (!a.Free || s_slots.Contains(a))) continue;
                Station end = RunsInto(a);
                bool blocks = end != null && end.Kind == Spot.Pass && end != j.To && !Reachable(end);   // what nobody catches in time blocks the belt for good
                if (blocks && !(s_row && collect)) continue;   // in a row it is the way once a button has turned it back from the pass
                bool gone = end != null && end.Kind == Spot.Bin;   // missed there it is lost, and nobody sets out for it before it rides (Bot.CatchAt)
                float c1 = float.MaxValue;
                for (int i = 0; i < Team.Bots.Count; i++)
                {
                    if (s_pick[i] == float.MaxValue) continue;
                    float r = ReachOf(i, a);
                    if (r == float.MaxValue) continue;
                    c1 = Mathf.Min(c1, s_pick[i] < 0f ? r : s_pick[i] + 0.5f + Mathf.Max(Flat(from, a.Pos) * 1.3f / 6f, r - s_pick[i]));   // as Bot.WalkCost
                }
                if (c1 == float.MaxValue) continue;
                c1 = Mathf.Max(c1, j.Wait);   // a pot sent for ahead: not before it is done
                Kitchen.Ride(a, 0f, s_ferryRide);
                for (int h = 0; h < s_ferryRide.Count; h++)
                {
                    Kitchen.Hop hop = s_ferryRide[h];
                    if (collect) s_ferryWays.Add(hop.At);
                    if (blocks) continue;
                    if (s_turning.Contains(hop.At)) break;   // about to turn: where it goes then is not known
                    float at = float.MaxValue;
                    for (int i = 0; i < Team.Bots.Count; i++)
                    {
                        if (!s_toOk[i]) continue;
                        float r = ReachOf(i, hop.At);
                        float late = gone ? 0.4f + (Kitchen.Held(Team.Bots[i].Chef) != null ? 3f : 0f) : -c1;   // from where he is now: two thinks and a put-down late
                        if (r < float.MaxValue && r * 1.3f + 0.3f + late <= hop.Out
                            && (!gone || Mathf.Max(r, c1 + hop.In) + (j.To.Kind == Spot.Pass || j.To.Item != null ? 3f : 0.5f) < Nav.Swept(hop.At.Stand, Team.Bots[i].Field))) at = Mathf.Min(at, Mathf.Max(r, c1 + hop.In));   // still there when it comes, and to do something with it
                    }
                    if (hop.At.Next == j.To && hop.Out < float.MaxValue) at = Mathf.Min(at, c1 + hop.Out);   // it runs into the oven itself
                    if (at == float.MaxValue) continue;
                    if (a == keep) { best = at; return a; }   // the cell a bot already takes it to
                    if (at < best) { best = at; pick = a; }
                    break;   // caught at the first cell a bot gets to
                }
            }
            return pick;
        }

        // what a belt's ride ends in; null: at the belt's own end
        internal static Station RunsInto(Station belt)
        {
            for (int i = 0; i < 40 && belt != null && belt.Kind == Spot.Conveyor; i++) belt = belt.Next;
            return belt;
        }

        // seconds until the item would be caught across with this button pressed first (a bot walks to it, the belt
        // turns); MaxValue when the press would not help.
        // shortcut: a press is taken to swap each belt it turns between the two ways it was last seen going, upgrade for turntables with three ways or more
        private static float Turned(Station sw, Job j)
        {
            bool on = false, known = true;
            foreach (Station m in sw.Moves)
            {
                if (s_ferryWays.Contains(m)) on = true;
                if (!Kitchen.OtherWay(m)) known = false;
            }
            if (!on) return float.MaxValue;   // it turns no belt on a ride the item could start
            float press = float.MaxValue;
            for (int i = 0; i < Team.Bots.Count; i++) press = Mathf.Min(press, ReachOf(i, sw));
            if (press == float.MaxValue) return press;
            press += TurnSecs;
            if (!known) return Time.time - sw.PressedAt > 30f ? Mathf.Max(press, SlowRide - 10f) : float.MaxValue;   // never seen turned: tried, now and then, when the ride is slow
            s_lostWas.Clear();
            foreach (Station m in sw.Moves)
            {
                s_lostWas.Add(m.Lost);
                Station was = m.Next;
                m.Next = m.Alt;
                m.Alt = was;
                m.Lost = m.Next != null && m.Next.Kind == Spot.Bin;
            }
            bool pressing = s_pressing.Contains(sw);   // its turn is the one being weighed: not a turn whose way is unknown
            if (pressing) foreach (Station m in sw.Moves) s_turning.Remove(m);
            float secs;
            Launch(j, null, false, out secs);
            for (int i = 0; i < sw.Moves.Count; i++)
            {
                Station m = sw.Moves[i];
                Station was = m.Next;
                m.Next = m.Alt;
                m.Alt = was;
                m.Lost = s_lostWas[i];
                if (pressing) s_turning.Add(m);
            }
            return secs == float.MaxValue ? secs : Mathf.Max(secs, press + 2f);
        }

        // a plate riding a belt (sent over, or put there by a player) is caught onto a counter by the pass, where a
        // ticket takes it: no ticket plans on a plate going by
        private static void CatchPlates()
        {
            foreach (Thing p in s_things)
            {
                if (p.Kind != Kind.Plate || Rides(p) == 0f || p.HeldByHuman || s_used.Contains(p.Go) || !Usable(p)) continue;
                s_used.Add(p.Go);
                ToPass(p, 560f + Rides(p), "đón đĩa trên băng");
            }
        }

        // a ticket's pot on its way into a bin, and no bot can do its next job: sent over empty, or its hob is taken or went off with a press. Off
        // the belt on the side it rides to, before its parts are thrown after it into the bin
        private static void CatchPots()
        {
            foreach (Thing v in s_things)
            {
                if ((v.Kind != Kind.Vessel && v.Kind != Kind.Bowl) || Rides(v) == 0f || !s_used.Contains(v.Go) || HasJob(v.Go)) continue;
                Station end = RunsInto(v.On);
                if (end == null || end.Kind != Spot.Bin) continue;
                float prio = 560f + Rides(v);
                foreach (Job j in s_jobs) if (j.To == v.On) prio = Mathf.Max(prio, j.Prio + 100f);   // first the pot, then what goes in it
                ToPass(v, prio, "đón nồi trên băng", Lands(v));
            }
        }

        // a plate goes to a free counter by the pass that a bot there gets to: one only the far side reaches is nearer the pass at
        // times, and would leave it stranded or let its sender take it back. From a belt it is caught on the side it rides to
        private static bool ToPass(Thing p, float prio, string why, Station near = null)   // near: there, not by the pass. False: no counter for it
        {
            bool rides = Passing(p);
            Station pass = near ?? Nearest(Spot.Pass, rides ? Lands(p).Pos : p.Pos, null);
            if (pass != null && !Reachable(pass)) pass = null;   // only a belt goes there
            if (pass == null && Rides(p) == 0f) return true;   // in hand, or on a counter: nothing to catch
            Bot by = null;
            float soon = float.MaxValue, secs = 0f;
            foreach (Bot b in Team.Bots) if ((pass == null || b.Reach(pass) < float.MaxValue) && (!rides || b.CatchAt(p, out secs) != null) && secs < soon) { soon = secs; by = b; }
            Station to = by != null ? FreeSlot(Spot.Counter, (pass ?? p.On).Pos, p, null, by) : null;
            if (to != null && (by.Reach(to) == float.MaxValue || (to.Block != null && !rides && (p.On == null || p.On.Block != to.Block)))) { s_slots.Remove(to); s_noRoom = true; }   // nor one on a block for a plate from ashore: steered to where that shore gets to it, it was no longer the pick, and went to and fro
            else if (to != null) { Add(new Job { Act = Act.Carry, Item = p, From = p.On, To = to, Prio = prio, Why = why }); return true; }
            return false;
        }

        // a belt's end: what comes there stays till it is taken off
        private static bool Ends(Station belt)
        {
            return belt.Next == null && !belt.Lost && !belt.Turning;
        }

        private static bool Passing(Thing t)
        {
            return Rides(t) > 0f && !Ends(t.On);
        }

        // a plate on a belt is no ticket's, but on its way to the belt's end a dish stays its ticket's, and so does an empty one sent to its pot
        private static bool GoesBy(Thing p, bool own)
        {
            return Passing(p) && ((p.Count == 0 && !own) || !Ends(Lands(p)));
        }

        // the last cell of a belt item's ride
        private static Station Lands(Thing t)
        {
            Kitchen.Ride(t.On, Time.time - t.OnSince, s_way);
            return s_way[s_way.Count - 1].At;
        }

        /// <summary>A plate going by on a belt, or on a station that no bot who gets to it can take to the pass, in a kitchen
        /// with belts: it goes to the pass side first (Plan), and nothing is put on it till then (Provide).</summary>
        private static bool Stranded(Thing p)
        {
            // a raft or moving floor cuts its plate off only till it comes back
            if (p == null || p.Kind != Kind.Plate || p.On == null || p.Loose || p.On.Deck >= 0 || p.On.Clock >= 0 || !Belted()) return false;
            if (Passing(p)) return true;
            if (s_row) return !Inside(p.On, s_in);
            if (p.On == s_fillsHere) return false;
            if (s_strandedAt != s_thought) { s_strandedAt = s_thought; s_stranded.Clear(); }
            bool far;
            if (s_stranded.TryGetValue(p.Go, out far)) return far;
            Station pass = Nearest(Spot.Pass, p.Pos, null);
            bool any = false, near = false;
            if (pass != null)
                foreach (Bot b in Team.Bots)
                {
                    if (b.Reach(pass) == float.MaxValue) continue;
                    any = true;
                    if (b.Reach(p.On) < float.MaxValue) { near = true; break; }
                }
            s_stranded[p.Go] = far = any && !near;
            return far;
        }
    }

    internal sealed partial class Bot
    {
        /// <summary>Seconds until this bot has the job's item in hand (a belt item: caught), or float.MaxValue.</summary>
        internal float PickFor(Job j)
        {
            return Field == null || Nav == null ? float.MaxValue : PickupCost(j);
        }
    }
}
