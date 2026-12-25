using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    internal enum Act { Carry, Chop, Wash, Spray, Catch, Pilot, Press, Fire, Drop }

    /// <summary>One thing for one bot to do: carry an item (or a crate's next item) to a station, work a station, or fight a fire.</summary>
    internal sealed class Job
    {
        internal Act Act;
        internal Thing Item;        // what to carry; null = whatever the crate (From) gives
        internal Station From;      // where to pick it up; null when it is held or on the floor
        internal Station To;        // where to put it, or where to work
        internal Station Stash;     // Spray, or a pot about to burn: where to put down what the bot holds first
        internal Bot Only;          // the item is in this bot's hands
        internal Vector3 Aim;       // Pilot: where the floor goes (its offset from where it started); To is its terminal
        internal float Prio;
        internal string Why;
        internal float Wait;        // seconds until the pot it fetches is done: the bot goes ahead, to be there when it is
        internal float Due;         // a plate on its way round the pots (Collect): seconds until it is wanted at To
        internal uint For;          // the ticket it is for, or 0

        internal string Key
        {
            get
            {
                return Act + ":" + (Item != null && Item.Go != null ? Item.Go.GetInstanceID() : From != null ? From.Go.GetInstanceID() : 0)
                    + ">" + (To != null && To.Go != null ? To.Go.GetInstanceID() : 0);
            }
        }

        public override string ToString()
        {
            return Act + " " + (Item != null ? Item.ToString() : From != null ? From.ToString() : "-") + " -> " + (To != null ? To.ToString() : "-") + " (" + Why + ", " + Mathf.RoundToInt(Prio) + ")";
        }
    }

    /// <summary>
    /// The planner, a few times a second on the host: reads the kitchen, turns every ticket into the next steps
    /// that move it forward (oldest ticket first, the most advanced source for each missing part), adds serving,
    /// washing, fire and tidying, and hands the best-scoring jobs to the bots (worth minus travel, plus sticking
    /// with what a bot already does). Each item and free station is promised to one job only, so bots don't
    /// make the same part twice, and items in a player's hands count as the player's work.
    /// </summary>
    internal static partial class Brain
    {
        internal static Nav Nav;
        private static float s_next, s_navAt = -1f, s_thought;
        private static int s_stationsGen = -1;
        private static readonly List<Job> s_jobs = new List<Job>();
        private static readonly List<Thing> s_things = new List<Thing>();   // what bots can reach this tick
        private static readonly System.Text.StringBuilder s_why = new System.Text.StringBuilder();   // trace: parts left without a job
        private static readonly HashSet<GameObject> s_used = new HashSet<GameObject>();
        private static readonly List<KeyValuePair<uint, Thing>> s_parts = new List<KeyValuePair<uint, Thing>>();   // the parts that lie ready, with their ticket
        private static readonly List<Staging> s_potless = new List<Staging>();   // parts of tickets with no pot free for them
        private static readonly HashSet<Station> s_slots = new HashSet<Station>();
        private static readonly Dictionary<string, float> s_banned = new Dictionary<string, float>();
        private static readonly HashSet<Ticket> s_served = new HashSet<Ticket>();
        // each ticket's plate last tick and this tick, so bots keep bringing parts to the same plate
        private static Dictionary<uint, GameObject> s_plateWas = new Dictionary<uint, GameObject>(), s_plateNow = new Dictionary<uint, GameObject>();
        // and each pot's or bowl's ticket: a pot stays with its ticket while that ticket still wants it
        private static Dictionary<GameObject, uint> s_potWas = new Dictionary<GameObject, uint>(), s_potNow = new Dictionary<GameObject, uint>();
        private static uint s_ticket;   // the ticket being planned
        private static float s_behind;  // the points of Prio it is behind the first one planned, less the head start it has got
        // the free spot a bot carries something to: nobody else is sent there, and the thing's next plan keeps it (Add)
        private static readonly Dictionary<GameObject, Station> s_keep = new Dictionary<GameObject, Station>();
        private static bool s_started;
        private static float s_dumpAt;

        internal static readonly bool Trace = Environment.GetEnvironmentVariable("CHEFBOTS_TRACE") == "1";

        internal static void Reset()
        {
            Nav = null;
            s_jobs.Clear();
            s_used.Clear();
            s_slots.Clear();
            s_banned.Clear();
            s_homes.Clear();
            s_hallOf.Clear();
            s_joined = false;
            s_potAt.Clear();
            s_refused.Clear();
            s_served.Clear();
            s_next = 0f;
            s_navAt = -1f;
            s_stationsGen = -1;
            s_started = false;
            Kitchen.Reset();
        }

        internal static void LevelLoaded()
        {
            Nav = null;
            s_started = false;
            Kitchen.Reset();
        }

        /// <summary>Called every frame.</summary>
        internal static void Update()
        {
            if (Team.Bots.Count == 0) return;
            if (!Kitchen.Live())
            {
                for (int i = 0; i < Team.Bots.Count; i++) Team.Bots[i].Stop();
                return;
            }
            if (Nav == null)
            {
                if (Time.time < s_navAt) return;
                s_navAt = Time.time + 1f;
                Nav = Nav.Build(Team.Bots[0].Chef);
                if (Nav == null) return;
                for (int i = 0; i < Team.Bots.Count; i++) Team.Bots[i].Field = Nav.NewField();
                Plugin.Log.LogInfo("Bếp " + Nav.W + "×" + Nav.H + " ô, " + Team.Bots.Count + " đầu bếp máy bắt đầu.");
            }
            Nav.Belts();
            Nav.Roll(150);
            if (Time.time >= s_next)
            {
                s_next = Time.time + 0.2f;
                s_thought = Time.time;
                try { Think(); }
                catch (Exception error) { Plugin.Fail("Think", error); }
            }
            for (int i = 0; i < Team.Bots.Count; i++)
            {
                try { Team.Bots[i].Tick(); }
                catch (Exception error) { Plugin.Fail("Tick", error); Team.Bots[i].Stop(); }
            }
        }

        /// <summary>A bot's job just ended: plan again next frame, not up to 0.2 s later (no more than every 0.05 s if jobs keep ending).</summary>
        internal static void Poke()
        {
            s_next = Mathf.Min(s_next, s_thought + 0.05f);
        }

        /// <summary>A job that failed twice is left alone for a while by that bot: another may get it done.</summary>
        internal static void Ban(Job job, Bot bot, float seconds)
        {
            s_banned[job.Key + "#" + bot.Index] = Time.time + seconds;
            if (Trace) Plugin.Log.LogInfo("máy " + (bot.Index + 1) + ": bỏ qua " + job);
        }

        private static bool Banned(Job job, Bot bot)
        {
            float until;
            return s_banned.TryGetValue(job.Key + "#" + bot.Index, out until) && until > Time.time;
        }

        // --- the tick ---------------------------------------------------------------------------------------

        private static void Think()
        {
            Kitchen.Refresh();
            if (s_stationsGen != Kitchen.StationsGen) StandCells();
            Nav.Transport();   // portals turn and move: their rides are read again before the routes
            Nav.Remeasure();
            if (!s_started)
            {
                s_started = true;
                if (Trace)
                {
                    foreach (Station s in Kitchen.Stations)
                        Plugin.Log.LogInfo("trạm " + s + " ở " + s.Pos.ToString("F1") + (s.OnGrid ? " ô " + s.Cell.X + "," + s.Cell.Z : " ngoài lưới") + ": " + s.Stand.Count + " chỗ đứng"
                            + (s.Next != null ? " -> " + s.Next : "") + (s.Kind == Spot.Crate ? ", cho " + Name(s.Gives) + (s.GivesChop ? " (thái)" : "") + (s.Item != null ? ", trên có " + s.Item.name : "") : ""));
                    int belts = 0;
                    float fast = 0f;
                    foreach (Vector2 v in Nav.Drift) if (v != Vector2.zero) { belts++; fast = Mathf.Max(fast, v.magnitude); }
                    if (belts > 0) Plugin.Log.LogInfo("băng chuyền: " + belts + " ô, nhanh nhất " + fast.ToString("F1") + " m/s");
                    foreach (Bot b in Team.Bots)
                    {
                        b.Sense();
                        int here = Nav.Index(b.Chef.transform.position), reach = 0;
                        for (int i = 0; i < b.Field.Dist.Length; i++) if (b.Field.Dist[i] < float.MaxValue) reach++;
                        Plugin.Log.LogInfo("máy " + (b.Index + 1) + " ở " + b.Chef.transform.position.ToString("F1") + ": ô " + here + (Nav.Open(here) ? " trống" : " bị chặn") + ", tới được " + reach + " ô");
                    }
                }
            }
            for (int i = 0; i < Team.Bots.Count; i++) Team.Bots[i].Sense();
            Shut();
            Halls();
            s_why.Length = 0;
            s_jobs.Clear();
            s_used.Clear();
            s_parts.Clear();
            s_noRoom = false;
            s_slots.Clear();
            s_keep.Clear();
            s_fetched.Clear();
            s_plateShort = 0f;
            s_boardShort = 0f;
            s_shortIn.Clear();
            s_potless.Clear();
            foreach (Bot b in Team.Bots)
            {
                Job j = b.Job;
                GameObject held = j != null && b.Chef != null ? Kitchen.Held(b.Chef) : null;
                if (held == null) continue;   // Unity calls a destroyed item (a fall took it) equal to null
                Station to = j.Act == Act.Carry && (j.Item != null ? held == j.Item.Go : j.Stash == null && j.To != null && (j.To.Kind == Spot.Counter || b.Throws(j))) ? j.To : j.Stash;   // what it holds goes there, or first there; a plate just off its stack, or food out of a crate, to the counter it was fetched for, not to one beside the stack, or to the board it is about to be thrown onto (its own throw holds that one)
                if (to == null || !to.Free || to.Shut) continue;
                s_keep[held] = to;
                s_slots.Add(to);
            }
            Bot.Landings(s_slots);
            s_served.Clear();
            Dictionary<uint, GameObject> swap = s_plateWas;
            s_plateWas = s_plateNow;
            s_plateNow = swap;
            s_plateNow.Clear();
            Dictionary<GameObject, uint> pots = s_potWas;
            s_potWas = s_potNow;
            s_potNow = pots;
            s_potNow.Clear();
            Fires();
            Guns();
            Serve();
            Ruined();
            List<Ticket> order = Order();
            for (int i = 0; i < order.Count; i++) Plan(order[i], i);
            Leave();
            Sauces();
            Ahead();
            s_ticket = 0;
            Empty();
            Boards();
            Handovers();
            Pots();
            Rescue();
            Wash();
            Ferry();
            Unjam();
            Tidy();
            Pilot();
            Assign();
        }

        // a player standing in front of every spot of a station shuts it for now: what is on it is out of reach, so plan without it
        private static void Shut()
        {
            foreach (Station s in Kitchen.Stations)
            {
                s.Shut = s.Stand.Count > 0 && Kitchen.Humans.Count > 0;
                for (int i = 0; i < s.Stand.Count && s.Shut; i++)
                {
                    Vector3 p = Nav.Pos(s.Stand[i]);
                    bool taken = false;
                    foreach (PlayerControls h in Kitchen.Humans) if (Flat(h.transform.position, p) < 0.75f) { taken = true; break; }
                    s.Shut = taken;
                }
            }
            s_things.Clear();
            foreach (Thing t in Kitchen.Things) if (t.On == null || !t.On.Shut) s_things.Add(t);
        }

        /// <summary>Every station's stand cells: where an idle bot shouldn't wait.</summary>
        internal static readonly HashSet<int> StandAll = new HashSet<int>();

        private static void StandCells()
        {
            s_stationsGen = Kitchen.StationsGen;
            s_at.Clear();
            StandAll.Clear();
            var near = new List<int>();
            foreach (Station s in Kitchen.Stations)
            {
                s.Stand.Clear();
                if (s.OnGrid)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        GridIndex n = new GridIndex(s.Cell.X + (k == 0 ? 1 : k == 1 ? -1 : 0), s.Cell.Y, s.Cell.Z + (k == 2 ? 1 : k == 3 ? -1 : 0));
                        GameObject occ = s.Grid.GetGridOccupant(n);
                        if (occ != null && !occ.CompareTag("Hazard") && !occ.CompareTag("Travelator") && !occ.CompareTag("MovingPlatform")) continue;
                        near.Clear();
                        Nav.Near(s.Grid.GetPosFromGridLocation(n), 0f, 0.45f, near, s.Deck);
                        s.Stand.AddRange(near);
                    }
                }
                if (s.Stand.Count == 0) Nav.Beside(s.Pot != null ? new Bounds(s.Pos, new Vector3(2.6f, 0f, 2.6f)) : Footprint(s.Go), 0.9f, s.Stand, s.Deck);   // off the grid, or wider than a tile (the big pot: two each way)
                if (s.Pot != null)   // the game gives a chef the counter beside it when that one's own spot is nearer to what it looks at: the pot's is in a corner
                {
                    Vector3 own = s.Go.transform.position;
                    s.Stand.RemoveAll(c => { Vector3 p = Nav.Pos(c), at = p + (own - p) * (0.5f / Flat(own, p)); return Kitchen.Stations.Exists(o => o.OnGrid && Flat(o.Pos, p) < 1.9f && Flat(o.Pos, at) < Flat(own, at)); });
                }
                else if (!s.OnGrid) Keep(s.Stand, c => Kitchen.Aims(Team.Bots[0].Chef, Nav.Pos(c), s));   // behind a pass that stands free, what is beside it is nearer
                Keep(s.Stand, c => Nav.Drift[c].sqrMagnitude <= 9f);   // nobody stands still on a fast walkway: its other sides, when it has any
                Keep(s.Stand, c => !Lilies.On(c));   // nor on a lily pad, which sinks under a chef who stays
                Keep(s.Stand, c => Mathf.Abs(Nav.Pos(c).y - s.Pos.y) < 0.65f);   // nor below the edge of the floor it stands on: the game finds nothing up there
                StandAll.UnionWith(s.Stand);
            }
        }

        // the good cells only, when there are any
        private static void Keep(List<int> cells, Predicate<int> good)
        {
            if (cells.Exists(good)) cells.RemoveAll(c => !good(c));
        }

        // the station's own solid shape, without what sits on it
        internal static Bounds Footprint(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled || c.GetComponentInParent<ServerCarryableItem>() != null) continue;
                if (any) b.Encapsulate(c.bounds); else { b = c.bounds; any = true; }
            }
            return b;
        }

        // --- fire -------------------------------------------------------------------------------------------

        private static void Fires()
        {
            var burning = new HashSet<int>();   // each hall has its own extinguisher (one hall: the whole kitchen)
            foreach (Vector3 f in Kitchen.Fires) burning.Add(HallAt(f));
            foreach (int hall in burning)
            {
                Thing best = Sprayer(hall, null);
                if (best == null) continue;
                s_used.Add(best.Go);
                var put = new Job { Act = Act.Spray, Item = best, From = best.On, Only = best.HeldBy, Prio = 1000f, Why = "lửa" };
                s_jobs.Add(put);
                if (Doable(put)) continue;
                // it burns on the other side: a bot there gets it over a counter
                Vector3 at;
                Bot there = Team.Bots.Find(b => b.SprayAt(put, out at));
                Station to = there != null ? FreeSlot(Spot.Counter, there.Chef.transform.position, null, null, there) ?? FreeSlot(Spot.Board, there.Chef.transform.position, null, null, there) : null;
                if (to != null && there.Reach(to) < float.MaxValue) s_jobs.Add(new Job { Act = Act.Carry, Item = best, From = best.On, To = to, Prio = 1000f, Why = "đưa bình chữa cháy sang" });
            }
        }

        // an extinguisher in this hall, or for dirty plates a water gun: the one a bot holds, if any
        private static Thing Sprayer(int hall, Thing dirty)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Extinguisher || t.HeldByHuman || s_used.Contains(t.Go) || !Inside(t, hall) || (dirty != null && !Kitchen.CanWash(t, dirty))) continue;
                if (best == null || t.HeldBy != null) best = t;
            }
            return best;
        }

        // --- serving ----------------------------------------------------------------------------------------

        /// <summary>Finished plates go out: the leftmost ticket keeps the combo; others wait unless the combo is worth nothing, their
        /// bot can't put them down, or waiting for the leftmost one would let a ticket run out or miss the bell.</summary>
        private static void Serve()
        {
            var done = new List<KeyValuePair<Job, Ticket>>();
            float lead = -1f;   // seconds until the leftmost ticket's plate can be at the pass; -1: it has none yet
            foreach (Thing p in s_things)
            {
                if (p.Kind != Kind.Plate || p.Count == 0 || p.Node == null) continue;
                Ticket t = Match(p);
                if (t == null) continue;
                s_served.Add(t);
                s_used.Add(p.Go);
                Station pass = Nearest(Spot.Pass, p.Pos, null);
                if (pass == null) continue;
                var job = new Job { Act = Act.Carry, Item = p, From = p.On, To = pass, Prio = 900f + (t.Index == 0 ? 50f : 0f), Why = "giao " + t.Def.name };
                if (t.Index == 0) lead = Eta(job);
                if (!p.HeldByHuman) done.Add(new KeyValuePair<Job, Ticket>(job, t));
            }
            foreach (KeyValuePair<Job, Ticket> jt in done)   // ServeNow asks whether the leftmost ticket has a plate: once all are known
                if (ServeNow(jt.Value, jt.Key, lead)) Add(jt.Key);
        }

        // seconds until a bot free to carry it has it at the pass (a guess past 15 s is no better than 15)
        private static float Eta(Job j)
        {
            float best = 15f;
            foreach (Bot b in Team.Bots)
            {
                if (!b.Ready || Banned(j, b)) continue;
                GameObject held = Kitchen.Held(b.Chef);
                if (held == null || held == j.Item.Go) best = Mathf.Min(best, b.Cost(j));
            }
            return best;
        }

        /// <summary>The ticket this plate is for: of the ones it matches and no other plate serves, the one with the
        /// least time left (the game's own choice once the others are served).</summary>
        private static Ticket Match(Thing p)
        {
            Ticket best = null;
            foreach (Ticket t in Kitchen.Tickets)
            {
                if (s_served.Contains(t) || !Kitchen.PlateFor(p, t)) continue;
                if (AssembledDefinitionNode.MatchingAlreadySimple(p.Node, t.Simple)) { if (best == null || t.Remaining < best.Remaining) best = t; }
                else if (best == null && Begun(p, t)) return null;
            }
            return best;
        }

        // half of this dish, on the plate begun for it: no dish for a ticket further right, which goes out after this one anyway, and this one
        // would start over. Not when it is stuck, its bot can't put it down, or it is too late for another part (fried in 10 s)
        private static bool Begun(Thing p, Ticket t)
        {
            GameObject was;
            return !p.HeldByHuman && s_plateWas.TryGetValue(t.Id.m_id, out was) && was == p.Go && Kitchen.CanBecome(p.Node, t.Simple, true)
                && (p.HeldBy == null || CanStash(p.HeldBy)) && Kitchen.RoundLeft > 15f && !(t.Index == 0 && LeadStuck());
        }

        private static bool ServeNow(Ticket t, Job job, float lead)
        {
            if (t.Index == 0) return true;
            // nowhere to put it down meanwhile: after a moment it goes out, or its bot never has its hands free for the leftmost plate
            float waited = Waited(job);
            Station keep;   // the pass: on its way out already
            if (waited > 4f && job.Item.HeldBy != null && (!s_keep.TryGetValue(job.Item.Go, out keep) || keep.Kind == Spot.Pass) && !CanStash(job.Item.HeldBy)) return true;
            TeamMonitor.TeamScoreStats score = Kitchen.Score;
            if (score == null || score.TotalMultiplier == 0) return true;
            if (Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Remaining < 8f && !s_served.Contains(Kitchen.Tickets[0])) return true;
            // out of order resets the combo (ServerKitchenFlowControllerBase.OnSuccessfulDelivery): only when going after the
            // leftmost plate would miss the bell or let this ticket run out (how long an unmade leftmost plate takes is unknown)
            float after = Mathf.Max(lead, 0f) + Eta(job) + 4f;
            if (lead < 0f && waited > NoLeadWait && LeadStuck()) return true;   // a leftmost ticket stuck with no plate holds up no other
            return Kitchen.RoundLeft < after || t.Remaining < (lead >= 0f ? after : 12f);
        }

        // --- burnt and over-mixed ---------------------------------------------------------------------------

        private static void Ruined()
        {
            foreach (Thing v in s_things) if (v.Ruined && !v.HeldByHuman && !s_used.Contains(v.Go)) Dump(v, 820f, "đổ đồ cháy");
        }

        // what is in it goes in the bin. The big pot itself can't: the spoon takes its food out, and Tidy empties that in the bin
        private static void Dump(Thing v, float prio, string why)
        {
            bool big = v.On != null && v.On.Pot != null;
            Thing item = big ? s_things.Find(t => t.Kind == Kind.Ladle && t.Count == 0 && !t.HeldByHuman && !s_used.Contains(t.Go) && Inside(t, HallAt(v.On.Pos))) : v;
            Station to = big ? v.On : Nearest(Spot.Bin, v.Pos, null);
            if (item == null || to == null) return;
            s_used.Add(v.Go);
            s_used.Add(item.Go);
            Add(new Job { Act = Act.Carry, Item = item, From = item.On, To = to, Prio = prio, Why = why });
        }

        // a ticket waits for a pot while one of its kind holds what no ticket has claimed (a stray throw, a player's, an order
        // that ran out): that goes in the bin
        private static void Empty()
        {
            foreach (Staging w in s_potless)
                foreach (Thing v in s_things)
                {
                    if ((v.Kind != Kind.Vessel && v.Kind != Kind.Bowl) || v.Count == 0 || v.Prep != null || v.HeldByHuman || s_used.Contains(v.Go) || s_potWas.ContainsKey(v.Go)
                        || !Kitchen.Does(v, w.Part) || !Kitchen.LetsIn(v, w.Part) || !Inside(v, HallOf(w.Id))) continue;
                    Dump(v, w.Prio, "đổ nồi không đơn nào cần");
                    break;
                }
        }

        // --- tickets ----------------------------------------------------------------------------------------

        private static void Plan(Ticket t, int rank)
        {
            if (s_served.Contains(t)) return;
            Adopt(t);
            string no = Unservable(t) ? "không đĩa nào tới được quầy cho " : !Enter(t.Id.m_id, t.Simple) ? "chỉ khu không có máy làm được " : null;
            if (no != null) { if (Trace) s_why.Append(" | " + no + t.Def.name); if (t.Index == 0) LeadWork(t, s_jobs.Count); return; }   // rafts apart (Rafts.cs), or a hall without bots (Halls.cs); a stuck leftmost ticket lets later dishes go
            int jobs = s_jobs.Count;
            s_ticket = t.Id.m_id;
            s_home = Home(t);
            s_behind = Doomed(t) ? 0f : 45f * rank;   // no head start for what can't be ready before the bell
            float prio = 600f - 45f * rank;
            if (t.Remaining < 20f && !Doomed(t)) prio += 40f;
            s_wantsPlate = s_begun = false;
            s_need = 0f;
            s_pots.Clear();
            Thing plate = PickPlate(t);
            s_plateAt = plate == null ? CleanStack(t, s_home) : plate.On;
            AssembledDefinitionNode[] want = Kitchen.Parts(t.Simple);
            List<AssembledDefinitionNode> missing = plate != null ? Kitchen.Missing(want, Kitchen.Contents(plate)) : new List<AssembledDefinitionNode>(want);
            foreach (AssembledDefinitionNode part in missing) Provide(part, plate, prio, t.Def.name, 0);
            // done in another hall's pot: the plate goes over for it once it has the rest (Ferry.Over)
            int hall = plate != null ? HallAt(plate.Holder != null ? plate.Holder.transform.position : plate.Pos) : s_plateAt != null ? HallAt(s_plateAt.Pos) : NoHall;
            int over = s_parts.FindAll(k => k.Key == s_ticket && k.Value.Kind == Kind.Vessel && !Inside(k.Value, hall) && missing.Exists(p => Kitchen.Same(k.Value.Node, p))).Count;
            bool round = Collect(t, plate, prio, s_pots.Count + over == missing.FindAll(p => !Saucy(p)).Count, over > 0);   // a sauce comes last (Dip)
            if (!round) foreach (KeyValuePair<Thing, float> p in s_pots) if (Late(p.Key)) Cool(p.Key);   // no plate can come: off the heat before it burns
            if (round || (plate != null && s_dipNow.ContainsKey(plate.Go))) { }   // a plate that gets its sauce now has nothing to wait for
            else if (plate != null && plate.HeldBy != null)
            {
                Station spot;   // the counter it already goes to (FreeSlot would hold a second one for nothing)
                if (!s_keep.TryGetValue(plate.Go, out spot) || (spot.Kind != Spot.Counter && spot.Kind != Spot.Conveyor && spot.Kind != Spot.Board)) spot = FreeSlot(Spot.Counter, PlateNear(t), null, null, plate.HeldBy);   // not a bin a plate nobody wanted was going to; a belt sends it over (Ferry.cs)
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio + 30f, Why = "đặt đĩa " + t.Def.name });
            }
            else if (plate != null && plate.Loose)
            {
                Station spot = FreeSlot(Spot.Counter, plate.Pos, null, null);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio, Why = "nhặt đĩa" });
            }
            else if (plate != null && (Rides(plate) > 0f || Stranded(plate)))
            {
                if (Passing(plate) || !Team.Bots.Exists(b => b.Job != null && b.Job.Act == Act.Carry && b.Job.To == plate.On)) ToPass(plate, prio + 20f, "đưa đĩa sang " + t.Def.name);   // no counter free, or food on its way to it: at its belt's end it is filled there
            }
            // a part that is (or soon is) done waits on its board, and blocks it, until the plate comes
            else if (plate == null && s_wantsPlate) FetchPlate(t, prio + 30f);
            // a dish under way keeps its place: planned last, it lost its plate to the tickets ahead, and running out only restarts its clock
            bool underWay = s_begun || (plate != null && plate.Count > 0);
            s_eta[t.Id.m_id] = underWay ? 0f : s_need + 3f;   // and the plate to the pass
            if (t.Index == 0) LeadWork(t, jobs);
        }

        private static Thing PickPlate(Ticket t)
        {
            Thing best = null;
            float bestScore = float.MinValue, counter = -1f;
            Vector3 near = PlateNear(t);
            GameObject was;
            s_plateWas.TryGetValue(t.Id.m_id, out was);
            bool cooks = Nav.Apart && Cooks(t);
            foreach (Thing p in s_things)
            {
                // a part-made dish in a player's hands stays the ticket's plate: bots make the rest and wait for it
                if (p.Kind != Kind.Plate || (p.HeldByHuman && p.Count == 0) || s_used.Contains(p.Go) || !Kitchen.PlateFor(p, t) || GoesBy(p, PlateKey(p) == was) || Adrift(p, cooks) || !Inside(p, s_in)) continue;
                Spot? lies = p.On != null ? p.On.Kind : (Spot?)null;
                if (lies == Spot.Bin || (p.Count == 0 && lies != Spot.Conveyor && !Usable(p))) continue;   // a half-made one may lie on a floor that comes back
                if (p.Stacked)
                {
                    // plated where it lies, the trip to a counter is saved: not while it is lifted for another ticket, or a counter
                    // nearer where the plate waits is free (where FetchPlate would take it)
                    if (counter < 0f) counter = FreeCounterNear(near);
                    if (s_fetched.ContainsKey(p.On) || (p.Count == 0 && Away(p.On.Pos, near) > counter + 1f)) continue;
                }
                float score;
                if (p.Count > 0)
                {
                    if (p.Node == null || !Kitchen.CanBecome(p.Node, t.Simple, true)) continue;
                    score = 100f + 10f * p.Count;
                }
                else score = 50f;
                if (p.Loose) score -= 30f;
                if (p.On != null && p.On.Kind != Spot.Counter) score -= 10f;
                score -= 2f * Away(p.Pos, near);
                Job way = p.HeldBy != null ? p.HeldBy.Job : null;   // in a bot's hands: it stays with the ticket it was picked up for
                if (way != null && way.For != 0 && way.For != t.Id.m_id && p.Count == 0) continue;
                if (way != null && way.For == t.Id.m_id) score += 120f;
                else if (PlateKey(p) == was) score += 60f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best != null) { s_used.Add(best.Go); s_plateNow[t.Id.m_id] = PlateKey(best); }
            return best;
        }

        // a stack's plates are all alike: a ticket keeps the stack's top, whichever plate that is
        private static GameObject PlateKey(Thing p)
        {
            return p.Stacked ? p.On.Go : p.Go;
        }

        // a plate waits by the pan or pot its ticket claimed, which comes to it and goes back (a bowl goes on to its mixer), else by the pass
        // shortcut: only a pot still cooking (Maker's claim) counts, a done one waiting for its plate does not; upgrade by keeping each ticket's pot
        private static Vector3 PlateNear(Ticket t)
        {
            foreach (KeyValuePair<GameObject, uint> k in s_potWas)
            {
                if (k.Value != t.Id.m_id || k.Key == null) continue;
                Thing v = Kitchen.ThingOf(k.Key);
                if (v != null && v.Kind == Kind.Vessel && v.Mix == null && v.Prep == null && v.On != null) return v.On.Pos;
            }
            return s_home;
        }

        private static Vector3 s_home;   // where the ticket being planned is made
        private static readonly Dictionary<uint, Vector3> s_homes = new Dictionary<uint, Vector3>();

        /// <summary>Where a ticket is made: the pot of its own (a board, for a dish that needs none) with the shortest ways to the crates
        /// and pots of all its parts. Its pots, crates and plate are the ones nearest to that place. A dish of one uncooked part is made by the pass:
        /// the part goes there anyway, and the plate needn't come to it. Chosen once a ticket.</summary>
        private static Vector3 Home(Ticket t)
        {
            Vector3 home;
            if (s_homes.TryGetValue(t.Id.m_id, out home)) return home;
            if (s_homes.Count > 200) s_homes.Clear();
            var needs = new List<List<Vector3>>();
            var pots = new List<Vector3>();
            foreach (AssembledDefinitionNode part in Kitchen.Parts(t.Simple)) Needs(part, needs, pots);
            if (pots.Count == 0 && needs.Count > 1) foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Board && s.Stand.Count > 0 && Inside(s, s_in)) pots.Add(s.Pos);
            home = PassPos();
            float best = float.MaxValue;
            foreach (Vector3 p in pots)
            {
                float sum = 0f;
                foreach (List<Vector3> n in needs)
                {
                    float d = float.MaxValue;
                    foreach (Vector3 q in n) d = Mathf.Min(d, Away(p, q));
                    sum += d;
                }
                if (sum < best) { best = sum; home = p; }
            }
            return s_homes[t.Id.m_id] = home;
        }

        // for each pot and crate a part needs, where the ones that will do stand
        private static void Needs(AssembledDefinitionNode part, List<List<Vector3>> needs, List<Vector3> pots)
        {
            var at = new List<Vector3>();
            CompositeAssembledNode c = part as CompositeAssembledNode;
            if (c != null)
            {
                foreach (Thing v in s_things) if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && v.On != null && Kitchen.Does(v, part) && Kitchen.LetsIn(v, part) && Inside(v, s_in)) at.Add(v.On.Pos);
                pots.AddRange(at);
                foreach (AssembledDefinitionNode child in c.m_composition) Needs(child, needs, pots);
            }
            else foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Crate && Kitchen.Same(s.Gives, part) && Inside(s, s_in)) at.Add(s.Pos);
            if (at.Count > 0) needs.Add(at);
        }

        private static float FreeCounterNear(Vector3 near)
        {
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && Reachable(s) && Inside(s, s_in)) best = Mathf.Min(best, Away(s.Pos, near) + (Lilies.On(s.Stand[0]) ? 100f : 0f));
            return best;
        }

        // a plate off a clean stack (the stack itself stays: a press takes its top plate)
        private static void FetchPlate(Ticket t, float prio)
        {
            Vector3 near = PlateNear(t);
            Station from = CleanStack(t, near);
            if (from == null) { s_plateShort = Mathf.Max(s_plateShort, prio); return; }   // nothing clean to fetch: washing is worth this much
            Station spot = FreeSlot(Spot.Counter, near, null, null) ?? (BoardToSpare() ? FreeSlot(Spot.Board, near, null, null) : null);   // what lies on the counters may wait for this plate
            if (spot == null) return;
            int n;
            s_fetched.TryGetValue(from, out n);
            s_fetched[from] = n + 1;
            Add(new Job { Act = Act.Carry, From = from, To = spot, Prio = prio, Why = "lấy đĩa " + t.Def.name });
        }

        // a board for a plate, while another stays free to chop on
        private static bool BoardToSpare()
        {
            return Kitchen.Stations.FindAll(s => s.Kind == Spot.Board && s.Free && !s.Shut && Inside(s, s_in)).Count > 1;
        }

        // the clean stack nearest a place that still has a plate for this ticket; another hall's when its own has none and a belt brings it (Ferry),
        // for the first two in line: sent sooner, it would be missing over there
        private static Station CleanStack(Ticket t, Vector3 near)
        {
            Station from = null;
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                ServerCleanPlateStack stack = Kitchen.CleanStackOn(s);
                if (stack == null || stack.GetSize() == 0 || !Kitchen.StackFor(stack, t) || s.Fire || s.Shut || s.Stand.Count == 0) continue;
                bool over = !Inside(s, s_in);
                if (over && (s_behind > 45f || Doomed(t) || !Reachable(s) || !Joins(HallAt(s.Pos), s_in)
                    || s_things.Exists(p => p.Kind == Kind.Plate && p.Count == 0 && Passing(p) && !s_used.Contains(p.Go) && Leads(p.On, s_in) && Kitchen.PlateFor(p, t)))) continue;   // one already rides here
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                // a ticket planned on the stack keeps a plate there; one with food on it would go too (a press lifts the top)
                int lifts;
                s_fetched.TryGetValue(s, out lifts);
                Thing top = Kitchen.ThingOf(Kitchen.TopPlate(stack));
                bool kept = top != null && s_used.Contains(top.Go);
                if ((kept && top.Count > 0) || stack.GetSize() - lifts - (kept ? 1 : 0) <= (over && s_behind > 0f && s_plateNow.Count + s_fetched.Count == 0 && !s_served.Contains(s_order[0]) ? 1 : 0)) continue;   // the last one stays for the first order while that has none
                float d = Away(s.Pos, near) + (over ? 1000f : 0f);
                if (d < best) { best = d; from = s; }
            }
            return from;
        }

        // the ticket's parts that lie in pots, done or still cooking (seconds left): their pots stay on the heat, and the plate comes round
        private static readonly List<KeyValuePair<Thing, float>> s_pots = new List<KeyValuePair<Thing, float>>();

        private static Station s_plateAt;   // where the plate of the ticket being planned is, or the clean stack it can come from
        private static readonly HashSet<GameObject> s_refused = new HashSet<GameObject>();

        /// <summary>A plate in hand got nothing out of this pot: from now on the pot is carried to the plate.</summary>
        internal static void Refused(GameObject pot)
        {
            if (s_refused.Add(pot) && Trace) Plugin.Log.LogInfo("đĩa trên tay không lấy được món từ " + pot.name + ": bưng nồi tới đĩa");
        }

        /// <summary>The plate can go to this pot for its food, else the pot is carried to the plate: where no bot walks to both (a
        /// kitchen in halves), a pizza's base, a bowl in an oven (left there empty, it would block it), and a pot that would take
        /// in what is on the plate (the game tries that first).</summary>
        private static bool Comes(Thing pot, AssembledDefinitionNode part, Thing plate)
        {
            if (s_ahead || pot.On == null || pot.On.Kind == Spot.Conveyor || pot.Prep != null || (pot.Mix != null && pot.On.Kind == Spot.Cooker) || (s_refused.Contains(pot.Go) && pot.On.Pot == null)) return false;
            if (plate != null && (!Kitchen.PlateTakes(plate, part) || (plate.Count > 0 && Kitchen.PoursInto(plate, pot)))) return false;
            foreach (Bot b in Team.Bots)
                if (b.Reach(pot.On) < float.MaxValue && (plate != null && plate.HeldBy != null ? plate.HeldBy == b : s_plateAt != null ? b.Reach(s_plateAt) < float.MaxValue : plate == null || !plate.Loose || b.PickupCost(new Job { Item = plate }) < float.MaxValue)) return true;
            return false;
        }

        /// <summary>The plate in hand from pot to pot, and on to the pass: a press on a pot that is done puts its food on the plate
        /// and leaves the pot on the heat. Once every part still missing lies in a pot (<paramref name="all"/>), as late as the last
        /// one is done; before that only for a pot about to burn. <paramref name="more"/>: the rest is done in another hall.</summary>
        private static bool Collect(Ticket t, Thing plate, float prio, bool all, bool more)
        {
            if (s_pots.Count == 0 || (plate != null && (plate.HeldByHuman || Stranded(plate)))) return false;
            Station from = s_plateAt;
            if (plate == null && from == null) { s_plateShort = Mathf.Max(s_plateShort, prio + 30f); return false; }
            var pots = new List<KeyValuePair<Thing, float>>(s_pots);
            Predicate<KeyValuePair<Thing, float>> late = p => Hurry(p.Key, from != null ? Away(from.Pos, p.Key.Pos) / 6f : 0f);
            bool hurry = pots.Exists(late);
            // filled in part it is put down again: on a counter, or on a board
            int near = from != null ? HallAt(from.Pos) : NoHall;
            if ((!all || more) && (plate == null || plate.Stacked) && !Kitchen.Stations.Exists(s => s.Kind == Spot.Counter && s.Free && !s.Shut && Inside(s, near)) && !BoardToSpare()) return false;
            if (!all) pots = pots.FindAll(late);
            if (pots.Count == 0) return false;
            // the nearest that is done first, the one done last at the end
            Vector3 at = from != null ? from.Pos : plate.Pos;
            Station first = null;
            float due = 0f, way = 0f;
            while (pots.Count > 0)
            {
                int k = 0;
                for (int i = 1; i < pots.Count; i++)
                    if (Mathf.Max(pots[i].Value - way, Away(at, pots[i].Key.Pos) / 6f) < Mathf.Max(pots[k].Value - way, Away(at, pots[k].Key.Pos) / 6f)) k = i;
                Station s = pots[k].Key.On;
                if (first == null) { first = s; due = pots[k].Value; }
                else { way += Away(at, s.Pos) / 6f + 0.4f; due = Mathf.Max(due, pots[k].Value - way); }
                at = s.Pos;
                pots.RemoveAt(k);
            }
            bool stack = plate == null || plate.Stacked;
            var job = new Job { Act = Act.Carry, Item = stack ? null : plate, From = from, To = first, Due = due, Prio = hurry ? Mathf.Max(780f, prio + 120f) : prio + 120f, Why = "gom " + t.Def.name };
            if (plate != null && plate.HeldBy != null && due > plate.HeldBy.Cost(job) + 2.5f) return false;   // a long wait: put down meanwhile
            if (plate == null) { int n; s_fetched.TryGetValue(from, out n); s_fetched[from] = n + 1; }
            Add(job);
            if (hurry) foreach (KeyValuePair<Thing, float> p in s_pots) if (Spoils(p.Key) < Arrives(plate, from, p.Key)) Cool(p.Key);   // the plate comes too late for it
            return true;
        }

        // seconds till a plate from there is at a pot, at best
        private static float Arrives(Thing plate, Station from, Thing pot)
        {
            if (plate != null && plate.HeldBy != null) return plate.HeldBy.Reach(pot.On);
            if (from == null) return 0f;
            float soon = float.MaxValue;
            foreach (Bot b in Team.Bots) soon = Mathf.Min(soon, b.Reach(from) + (Kitchen.Held(b.Chef) != null ? 3f : 0f));
            return soon + Away(from.Pos, pot.Pos) / 6f;
        }

        private static bool Takes(Thing into, Station dest, Thing item)
        {
            return dest != null && (into.Kind != Kind.Plate || Kitchen.PlateTakes(into, item.Go));
        }

        /// <summary>The next step toward one missing part of a container (a plate, pot or bowl), from its most advanced source.</summary>
        private static void Provide(AssembledDefinitionNode part, Thing into, float prio, string why, int depth)
        {
            if (depth > 3) return;
            Station dest = into != null && into.On != null && !into.Loose && into.HeldBy == null && !into.HeldByHuman && !Stranded(into) ? into.On : null;
            bool processed = part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode;
            if (depth == 0 && !processed) s_wantsPlate = true;

            Thing ready = Ready(part, into);
            // one a bot holds goes to another ticket while this one has no place for it yet, or none the bot can get to on foot or by a throw (cut
            // off): else the two tickets swap theirs every tick, and the bot puts it down and picks it up for ever. Cut off, a crate's food comes anew; on its way to a belt it isn't
            if (ready != null && ready.HeldBy != null)
            {
                bool takes = Takes(into, dest, ready);
                if (!takes || (!(ToBelt(ready) && Leads(ready.HeldBy.Job.To, HallAt(dest.Pos))) && ready.HeldBy.Reach(dest) == float.MaxValue && ready.HeldBy.Cost(new Job { Act = Act.Carry, Item = ready, To = dest, Prio = CarryPrio(ready, prio) }) == float.MaxValue))
                {
                    Thing other = Ready(part, into, ready);
                    if (other != null || (takes && !processed && CrateFor(part, dest.Pos) != null)) ready = other;
                }
            }
            if (ready != null)
            {
                s_used.Add(ready.Go);
                s_parts.Add(new KeyValuePair<uint, Thing>(s_ticket, ready));
                bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
                if (depth == 0) s_begun = true;
                Need(depth, 1f);
                if (ready.HeldByHuman) { if (depth == 0) s_wantsPlate = true; Why("người chơi cầm", part); return; }
                if (depth == 0 && pot && Comes(ready, part, into)) { s_potNow[ready.Go] = s_ticket; s_pots.Add(new KeyValuePair<Thing, float>(ready, 0f)); return; }
                if (depth == 0) s_wantsPlate = true;
                if (Takes(into, dest, ready)) Add(new Job { Act = Act.Carry, Item = ready, From = ready.On, To = dest, Prio = CarryPrio(ready, prio), Why = why });
                else if (pot && Late(ready)) Cool(ready);
                else if ((s_ahead || Rides(ready) > 0f) && dest == null) Park(ready, null, part, prio, why);   // off the belt before it is gone
                else Why("có sẵn, chờ chỗ cho", part);
                return;
            }

            if (processed)
            {
                Thing v = Maker(part);
                if (v == null)
                {
                    Why("không có nồi cho", part);
                    Need(depth, Stages(part) * 10f);   // the game's default cooking and mixing time
                    if (MakeBase(part, prio, why, depth)) return;
                    if (!s_ahead) s_potless.Add(new Staging { Id = s_ticket, Part = part, Prio = prio });
                    Stage(part, prio, why, depth);
                    return;
                }
                s_used.Add(v.Go);
                if (depth == 0 && v.Count > 0) s_begun = true;
                if (v.HeldByHuman) return;
                List<AssembledDefinitionNode> children = Kitchen.Missing(Slots(v, part), Kitchen.Contents(v));
                // a baking bowl takes nothing more on the heat: back to a mixer (one that has started to bake, Maker never picks)
                if (children.Count > 0 && v.Mix != null && v.Cook != null && v.On != null && v.On.Kind == Spot.Cooker)
                {
                    Station to = FreeSlot(Spot.Mixer, v.Pos, null, null);
                    if (to != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = to, Prio = prio + 60f, Why = "nhấc nồi khỏi bếp " + why });
                    return;
                }
                // a bowl that bakes is mixed only once everything is in: a part-filled one may already read as mixed
                bool mixing = part is MixedCompositeAssembledNode || (SelfMix(v, part) && (children.Count > 0 || !v.Mix.IsMixed()));
                bool hot = mixing ? OnMixer(v) : OnCooker(v);
                float left = Left(v, part, mixing);
                Need(depth, left + (children.Count > 0 ? 3f : 0f));
                // what cooks longest is started first, as if its ticket were further left: all wait for it once it is the leftmost one. The more
                // bots (other halls' too), the sooner that is; one or two start no more than they can fetch in time (tuned with probe/sim)
                float headStart = Mathf.Min(s_behind, 3f * Mathf.Max(0, Team.Bots.Count - 2) * left);
                if (FillBase(v, children, prio, why, depth)) return;
                if (children.Count == 0)
                {
                    bool late = Late(v);
                    if (!hot)
                    {
                        // cooked with no plate to go on and none to come (all in use, none to wash), it would only burn
                        if (!mixing && depth == 0 && into == null && !PlatesComing()) Why("chưa có đĩa cho", part);
                        else
                        {
                            Station heat = v.Cold ? v.On : mixing ? FreeSlot(Spot.Mixer, v.Pos, null, null) : FreeSlot(Spot.Cooker, v.Pos, v, null);
                            // a batter about to over-mix goes straight to a free oven, as urgent as a take-off (not via a counter)
                            if (heat != null) { Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = heat, Prio = late ? 780f : prio + headStart + 70f, Why = (mixing ? "trộn " : "nấu ") + why }); late = false; }
                        }
                    }
                    else { Stoke(v, prio, why); Soon(v, part, into, dest, mixing, prio, why, depth); }
                    if (late) Cool(v);   // its next station is busy: off the heat before it burns, off the mixer before it over-mixes
                    return;
                }
                if (Late(v)) Cool(v);   // parts still to come: off the heat before it burns
                else if (Hurry(v)) prio = Mathf.Max(prio, 750f);   // the big pot stays on: its next part sets the cooking back
                if (v.Loose || v.HeldBy != null || (v.On != null && v.On.Kind == Spot.Conveyor && s_halls.Count > 0))   // just back from the other hall
                {
                    // a bowl mixed enough already waits for the rest on a counter: on the mixer it would over-mix
                    // a base with parts to come never goes in the oven, and a pot that is done would burn on the heat
                    Station spot = v.Prep != null || (!mixing && v.Progress >= 1f) ? null : !mixing ? FreeSlot(Spot.Cooker, v.Pos, v, null, v.HeldBy) : v.Mixed < 1f ? FreeSlot(Spot.Mixer, v.Pos, null, null, v.HeldBy) : null;
                    if (spot == null) spot = Kept(v) ?? FreeSlot(Spot.Counter, v.Pos, null, null, v.HeldBy);
                    if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = prio + 40f, Why = "đặt nồi " + why });
                }
                s_behind -= headStart;   // a batter adds its own mixing to the baking
                foreach (AssembledDefinitionNode child in children) Provide(child, v, prio + headStart + 30f, why, depth + 1);
                s_behind += headStart;
                return;
            }

            Vector3 goal = dest != null ? dest.Pos : s_ahead ? s_near : s_home;   // where it goes in the end: the board on the way there
            Thing raw = Choppable(part);
            if (raw != null)
            {
                s_used.Add(raw.Go);
                Need(depth, 2f);
                if (raw.HeldByHuman) return;
                if (!Room(raw.HeldBy != null || (raw.On != null && raw.On.Kind == Spot.Board))) return;
                if (raw.On != null && raw.On.Kind == Spot.Board)
                {
                    if (depth == 0) s_begun = true;
                    if (raw.On.Fire || (raw.On.BusyBy != null && !Team.IsBot(raw.On.BusyBy.gameObject))) return;   // nobody chops on a burning board; or a player chops it
                    s_slots.Add(raw.On);
                    Add(new Job { Act = Act.Chop, Item = raw, To = raw.On, Prio = prio + 40f, Why = "thái " + why });
                    return;
                }
                Station board = FreeSlot(Spot.Board, raw.Pos, null, null, null, goal);
                if (board != null) Add(new Job { Act = Act.Carry, Item = raw, From = raw.On, To = board, Prio = prio + 20f + Rides(raw), Why = "mang đi thái " + why });
                else { s_boardShort = Mathf.Max(s_boardShort, prio + 20f); if (Rides(raw) > 0f) Park(raw, null, part, prio, why); }
                return;
            }

            Station crate = CrateFor(part, goal);
            if (crate == null) { if (!PressFor(part, prio, why) && !Dip(part, into, prio, why)) Why("không có thùng cho", part); return; }
            Need(depth, crate.GivesChop ? 5f : 3f);
            if (!Room(false)) return;
            if (crate.GivesChop)
            {
                Station board = FreeSlot(Spot.Board, crate.Pos, null, null, null, goal);
                if (board != null) Add(new Job { Act = Act.Carry, From = crate, To = board, Prio = prio, Why = "lấy để thái " + why });
                else s_boardShort = Mathf.Max(s_boardShort, prio);
                return;
            }
            if (dest == null) { if (s_ahead) Park(null, crate, part, prio, why); else Why("chưa có chỗ đặt", part); return; }
            // the game's own test on the crate's item, else its plating table (a bun has no test before it exists)
            if (into.Kind == Kind.Plate && !Kitchen.PlateTakes(into, crate.Crate.m_itemPrefab) && !Kitchen.PlateTakes(into, part)) { Why("đĩa không nhận", part); return; }
            Add(new Job { Act = Act.Carry, From = crate, To = dest, Prio = prio + 10f, Why = "lấy " + why });
        }

        private static void Why(string what, AssembledDefinitionNode part)
        {
            if (Trace) s_why.Append(" | " + what + " " + Name(part));
        }

        internal static string Name(AssembledDefinitionNode n)
        {
            IngredientAssembledNode ing = n as IngredientAssembledNode;
            if (ing != null) return ing.m_ingriedientOrderNode != null ? ing.m_ingriedientOrderNode.name : "?";
            CompositeAssembledNode c = n as CompositeAssembledNode;
            if (c == null) return n != null ? n.GetType().Name : "-";
            var s = new System.Text.StringBuilder(n is CookedCompositeAssembledNode ? "nấu(" : n is MixedCompositeAssembledNode ? "trộn(" : "(");
            for (int i = 0; i < c.m_composition.Length; i++) s.Append((i > 0 ? "," : "") + Name(c.m_composition[i]));
            if (c.m_optional != null) for (int i = 0; i < c.m_optional.Length; i++) s.Append(",?" + Name(c.m_optional[i]));
            return s.Append(")").ToString();
        }

        /// <summary>Parts a vessel still takes: a pot that mixes its own batter takes the batter's parts.</summary>
        private static AssembledDefinitionNode[] Slots(Thing v, AssembledDefinitionNode part)
        {
            CompositeAssembledNode c = part as CompositeAssembledNode;
            AssembledDefinitionNode[] slots = c != null ? c.m_composition : new AssembledDefinitionNode[] { part };
            if (SelfMix(v, part)) return ((MixedCompositeAssembledNode)slots[0]).m_composition;
            return slots;
        }

        private static bool SelfMix(Thing v, AssembledDefinitionNode part)
        {
            CompositeAssembledNode c = part as CookedCompositeAssembledNode;
            // a bowl that bakes holds the batter's parts, never batter
            return v.Mix != null && c != null && c.m_composition.Length == 1 && c.m_composition[0] is MixedCompositeAssembledNode;
        }

        private static Thing Ready(AssembledDefinitionNode part, Thing into, Thing not = null)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t == not || t.Node == null || s_used.Contains(t.Go) || t.Ruined) continue;
                if (t.Kind != Kind.Food && t.Kind != Kind.Raw && t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) continue;
                bool pot = t.Kind == Kind.Vessel || t.Kind == Kind.Bowl;
                if (pot != (part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode)) continue;   // a raw pot reads as its contents
                if (!Kitchen.Same(t.Node, part) || !Usable(t)) continue;
                Station to = t.Flying ? Bot.Into(t.Go) : null;   // thrown into a pot: that one's, or it would get another as well
                if (to != null) { if (into != null && into.On == to) return t; continue; }
                if (best == null || Rank(t, into) > Rank(best, into)) best = t;
            }
            return best;
        }

        // a ready part's carry to where it goes: pots before food, sooner when about to burn
        private static float CarryPrio(Thing ready, float prio)
        {
            bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
            return prio + (pot ? 120f : 80f) + (pot && (ready.Progress > 1.3f || Hurry(ready)) ? 100f : 0f) + Rides(ready);
        }

        // held by a bot first, then on a station, then loose; before that, what a bot can walk all the way (the one that holds the plate or pot
        // it goes to): in a kitchen in halves the thing on the shared counter is for the other half, and one from this half would only be handed over after it
        private static int Rank(Thing t, Thing into = null)
        {
            if (t.HeldByHuman) return 6;
            Station to = into != null ? into.On : null;
            bool walks = into != null && into.HeldBy != null ? t.On == null || into.HeldBy.Reach(t.On) < float.MaxValue : to == null || (t.HeldBy != null ? t.HeldBy.Reach(to) < float.MaxValue : t.On != null && Team.Bots.Exists(b => b.Reach(t.On) < float.MaxValue && b.Reach(to) < float.MaxValue));
            return (walks ? 3 : 0) + (t.HeldBy != null ? 2 : t.On != null ? 1 : 0);
        }

        private static Thing Maker(AssembledDefinitionNode part)
        {
            Thing best = null, shut = null;
            float bestCount = float.MinValue, shutCount = float.MinValue;
            foreach (Thing t in s_things)
            {
                if ((t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) || s_used.Contains(t.Go) || !Inside(t, s_in)) continue;
                if (s_ticket >= AheadId && s_in != NoHall && HallAt(HomeOf(t)) != s_in) continue;   // a guessed order lets another hall's pot go home (Pots)
                if (t.HeldByHuman && t.Count == (t.Prep != null ? 1 : 0)) continue;   // an empty one (a bare base) in a player's hands is the player's (as PickPlate)
                uint owner;
                if (s_potWas.TryGetValue(t.Go, out owner) && owner != s_ticket && (owner < AheadId || s_ticket >= AheadId)) continue;   // another ticket's pot last tick: recipes nest, and claims would swap (a guessed order's is free to real ones)
                if (!Kitchen.CanMake(t, part)) continue;
                // a tin that has started to bake takes nothing more: only a part its contents already make may claim it
                if (t.Mix != null && t.Progress > 0f && Kitchen.Missing(Slots(t, part), Kitchen.Contents(t)).Count > 0) continue;
                float count = t.Count * 100f - Away(t.Pos, s_home) - (t.Count > 0 || t.On == null || Reachable(t.On) ? 0f : 1000f) + ((t.Prep != null || t.HeldBy != null || t.Count > 0) && s_potWas.ContainsKey(t.Go) ? 50f : 0f);   // bare bases are all alike: a ticket keeps its own; so it does a filled pot and one in a bot's hands: the like of it that a bot carries past is nearer for a moment
                if (count <= bestCount) continue;
                if (Kitchen.LetsIn(t, part)) { bestCount = count; best = t; }
                else if (count > shutCount) { shutCount = count; shut = t; }
            }
            // a pot whose list lacks the part is no pot for it, as long as the level has one that takes it
            if (best == null && shut != null && !s_things.Exists(t => (t.Kind == Kind.Vessel || t.Kind == Kind.Bowl) && Inside(t, s_in) && Kitchen.Does(t, part) && Kitchen.LetsIn(t, part))) best = shut;
            if (best != null && s_ticket >= AheadId && best.Count == 0 && !Spare(best, part)) best = null;   // a guessed order leaves the last empty pot of a kind to the real ones
            if (best != null) s_potNow[best.Go] = s_ticket;
            return best;
        }

        private static Thing Choppable(AssembledDefinitionNode part)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Raw || s_used.Contains(t.Go) || !Kitchen.Same(t.ChopsInto, part) || !Usable(t)) continue;
                if (best == null || Rank(t) > Rank(best) || (t.On != null && t.On.Kind == Spot.Board)) best = t;
            }
            return best;
        }

        private static Station CrateFor(AssembledDefinitionNode part, Vector3 near)
        {
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Crate || s.Fire || s.Stand.Count == 0 || !Kitchen.Same(s.Gives, part) || !(Inside(s, s_in) || Lacks(s_in, part) > 0f)) continue;
                if (s.Item != null) continue;   // something sits on it: the press would take that instead
                float d = Away(s.Pos, near) + (Reachable(s) ? 0f : 1000f);   // one behind the big pot only when there is no other
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static bool OnCooker(Thing v)
        {
            return v.On != null && !v.Cold && Kitchen.Heats(v.On, v);
        }

        private static bool OnMixer(Thing v)
        {
            return v.On != null && !v.Cold && v.Mix != null && v.On.Kind == Spot.Mixer;
        }

        /// <summary>Done, still on the heat (or the mixer), and the last moment to take it off has come: the nearest free
        /// bot only just gets there before it burns (over-mixes). Taken off any sooner, it may wait on a counter for nothing.</summary>
        private static bool Late(Thing v)
        {
            return Hurry(v) && v.On.Pot == null;   // the big pot stays on its burner
        }

        // a pot burns at twice its cooking time, a bowl over-mixes at twice its mixing time (ServerCookingHandler.IsBurning,
        // ServerMixingHandler.IsOverMixed): once done, it is fetched while the nearest free bot still gets there in time
        // (a set point past done is too late where the kitchen's halves are a walkway ride apart)
        private static bool Hurry(Thing v, float more = 0f)   // more: seconds the one who comes needs on top (for a plate)
        {
            float left = Spoils(v), soon = float.MaxValue;
            if (left == float.MaxValue) return false;
            foreach (Bot b in Team.Bots)   // one on its way to it: still, or the nearer it comes the less it hurries, and it turns back
                if (b.Job != null && b.Job.Act == Act.Carry && ((b.Job.Item != null && b.Job.Item.Go == v.Go) || (b.Job.To != null && b.Job.To.Item == v.Go && b.Job.Why.StartsWith("gom")))) return true;
            foreach (Bot b in Team.Bots)
                if (b.Ready) soon = Mathf.Min(soon, b.Reach(v.On) + (Kitchen.Held(b.Chef) != null ? 3f : 0f));   // full hands: a put-down first
            return left < soon + more + 7f;
        }

        // seconds till what is done in a pot burns, or over-mixes in a bowl; no end of them while it isn't done
        private static float Spoils(Thing v)
        {
            bool cook = OnCooker(v);
            float done = cook ? v.Progress : OnMixer(v) ? v.Mixed : 0f;
            return done < 1f ? float.MaxValue : (2f - done) * (cook ? v.Time : MixTime(v));
        }

        // Hurry counts a bot with full hands as one that can come (after a put-down), so such a bot may take the job
        private static bool Burns(Job j)
        {
            return j.Act == Act.Carry && j.Item != null && j.From != null && (j.Item.Kind == Kind.Vessel || j.Item.Kind == Kind.Bowl) && !j.Item.Ruined && Hurry(j.Item);   // burnt already: no hurry
        }

        private static float MixTime(Thing v)
        {
            return v.Mix != null ? Mathf.Max(0.1f, v.Mix.AccessMixingTime) : 10f;
        }

        // an empty pot goes back to a burner: from the counter it was cooled on, it takes up room there, and from the hall its food took it to, its own counts on it (Lacks)
        private static void Pots()
        {
            foreach (Thing v in s_things)
            {
                if (v.Kind != Kind.Vessel || v.Mix != null || v.Count > 0 || v.HeldByHuman || v.Loose || s_used.Contains(v.Go) || HasJob(v.Go)) continue;
                int home = HallAt(HomeOf(v));
                bool rides = v.On != null && v.On.Kind == Spot.Conveyor;
                Station goes = v.HeldBy != null && v.HeldBy.Job != null ? v.HeldBy.Job.To : null;
                if (v.On == null ? Inside(v, home) && (goes == null || goes.Kind != Spot.Cooker) : rides ? home == NoHall : v.On.Kind == Spot.Cooker && Inside(v.On, home)) continue;   // just emptied, in a bot's hands at home: Tidy; a belt that carries pots round is no hall's
                Vector3 at = v.On == null && Inside(v, home) ? v.Pos : HomeOf(v);   // in a bot's hands at home: the burner kept for it
                Station to = FreeSlot(Spot.Cooker, at, v, null);
                // as long as every other pot off the heat that belongs there, or cooks there, finds one too (one with a job has its place)
                if (to != null && s_things.FindAll(o => o != v && Kitchen.Heats(to, o) && (o.On == null || o.On.Kind != Spot.Cooker) && Inside(o, home) && (s_used.Contains(o.Go) || HallAt(HomeOf(o)) == home) && !HasJob(o.Go)).Count
                    > Kitchen.Stations.FindAll(s => s.Kind == Spot.Cooker && s.Free && !s_slots.Contains(s) && Inside(s, home) && Kitchen.Heats(s, v)).Count) { s_slots.Remove(to); to = null; }
                if (to == null && rides && Inside(v, home)) to = FreeSlot(Spot.Counter, at, null, null);   // off the belt all the same: it is in the way of all that comes after it
                if (to == null) continue;
                float prio = rides ? 500f : v.On != null && FreeCounters(HallAt(v.Pos), v.Pos) == 0 ? 400f : 30f;
                foreach (Staging w in s_potless) if (HallOf(w.Id) == home && Kitchen.Does(v, w.Part) && Kitchen.LetsIn(v, w.Part)) prio = Mathf.Max(prio, w.Prio);
                var job = new Job { Act = Act.Carry, Item = v, From = v.On, To = to, Prio = prio, Why = "cất nồi" };
                if (home == NoHall && !Doable(job)) { s_slots.Remove(to); continue; }   // by belt only to its own hall: elsewhere nobody would take it off
                Add(job);
            }
        }

        // a cooked pot nobody can take yet comes off the heat before it burns, onto a counter on the side of the bot nearest it
        private static void Cool(Thing v)
        {
            Bot by = null;
            float soon = float.MaxValue;
            foreach (Bot b in Team.Bots) { float r = b.Reach(v.On); if (r < soon) { soon = r; by = b; } }
            Station spot = FreeSlot(Spot.Counter, v.Pos, null, null, by);
            if (spot == null && Spoils(v) < soon + 3f) spot = (BoardToSpare() ? FreeSlot(Spot.Board, v.Pos, null, null, by) : null) ?? v.On;   // at the last moment a board, or into a bot's hands: it doesn't burn there
            if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = 780f, Why = "nhấc nồi khỏi bếp" });
        }

        // what no ticket wants on a board keeps every chop off it: onto a counter; so does a part that waits there for its plate or pot
        private static void Boards()
        {
            foreach (Job j in s_jobs) if (j.Act == Act.Carry && j.To != null && j.To.Kind == Spot.Board && !Doable(j)) { s_boardShort = Mathf.Max(s_boardShort, j.Prio); s_shortIn.Add(HallAt(j.To.Pos)); }
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Board || s.Item == null || s.Shut) continue;
                Thing t = Kitchen.ThingOf(s.Item);
                bool claimed = t != null && s_used.Contains(t.Go);
                if (t == null || (claimed && HasJob(t.Go))) continue;
                // the last free counter stays free, unless a chop waits here for a board and nobody here has anything else to do, nor to hand over that counter: a half-filled pot on the only board stays there till the end
                int hall = HallAt(s.Pos);
                int spare = s_boardShort > 0f && (s_shortIn.Contains(hall) || s_shortIn.Contains(NoHall)) && !Team.Bots.Exists(b => (hall == NoHall || b.Reach(s) < float.MaxValue) && b.Job != null && (b.Job.Item == null || b.Job.Item.Go != t.Go))
                    && !s_jobs.Exists(j => Team.Bots.Exists(b => b.Passes(j) != null)) ? 0 : 1;
                if ((claimed || s_boardShort == 0f) && FreeCounters(hall, s.Pos) <= spare) continue;
                bool cut = t.Cut > 0f;
                Station to = !cut ? FreeSlot(Spot.Counter, s.Pos, null, null) : s.Fire ? null : s;
                if (to != null) Add(new Job { Act = cut ? Act.Chop : Act.Carry, Item = t, From = s, To = to, Prio = Mathf.Max(claimed ? 150f : 25f, s_boardShort - 20f), Why = "dọn thớt" });   // as urgent as the chop that waits for a board
            }
        }

        // a carry no bot can do while something lies on every counter where two could hand it on: what lies on one goes to another counter or a board
        private static void Handovers()
        {
            Job stuck = null;
            foreach (Job j in s_jobs)
            {
                if (j.Act != Act.Carry || j.To == null || Doable(j)) continue;
                s_slots.Remove(j.To);   // nobody takes anything there now: a place for what is cleared or put away
                if (stuck == null || j.Prio > stuck.Prio) stuck = j;
            }
            if (stuck == null) return;
            Station from = stuck.Item != null ? stuck.Item.On : stuck.From, full = null;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Counter || s.Shut || s == from || s == stuck.To || !Team.Bots.Exists(b => b.Reach(s) < float.MaxValue && b.Reach(stuck.To) < float.MaxValue)
                    || !Team.Bots.Exists(b => b.Reach(s) < float.MaxValue && (from != null ? b.Reach(from) < float.MaxValue : b == stuck.Item.HeldBy || b.PickupCost(stuck) < float.MaxValue))) continue;   // held, or on the floor
                if (s.Free) return;
                Thing t = Kitchen.ThingOf(s.Item);
                if (full == null && t != null && !HasJob(t.Go) && !s_jobs.Exists(j => j.To == s)) full = s;
            }
            if (full == null) return;
            Thing lies = Kitchen.ThingOf(full.Item);
            // a pan goes to a free burner: from a board its order would only hand it back over this counter. Not so a bowl: they'd gather on the mixers of one side (-10 %)
            Station stove = lies.Kind == Kind.Vessel && lies.Count == 0 && lies.Mix == null ? FreeSlot(Spot.Cooker, full.Pos, lies, null) : null;
            if (stove != null && !Doable(new Job { Act = Act.Carry, Item = lies, From = full, To = stove })) { s_slots.Remove(stove); stove = null; }   // in a third part, or on a raft that is away
            Station to = (lies.Kind == Kind.DirtyStack ? Nearest(Spot.Sink, full.Pos, null, lies) : stove) ?? FreeSlot(Spot.Counter, full.Pos, null, null) ?? FreeSlot(Spot.Board, full.Pos, null, stuck.To);   // not the board the stuck food is for: it would have to make way there again
            if (to == null) return;
            s_used.Add(lies.Go);   // not Wash's too: it would have a dirty plate put straight back here
            Add(new Job { Act = Act.Carry, Item = lies, From = full, To = to, Prio = Mathf.Max(stuck.Prio - 20f, to.Kind == Spot.Sink ? WashWorth() : 0f), Why = "dọn quầy chung" });
        }

        private static void Rescue()
        {
            foreach (Thing v in s_things)
                if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && !v.Ruined && !s_used.Contains(v.Go) && !v.HeldByHuman && Late(v))
                {
                    s_used.Add(v.Go);
                    Cool(v);
                }
        }

        // --- plates back ------------------------------------------------------------------------------------

        // a ticket that waits for a plate, with none clean to fetch, makes washing worth what that plate is
        private static float WashWorth()
        {
            int clean = Kitchen.CleanPlates;
            return Mathf.Max(clean == 0 ? 520f : clean <= 1 ? 300f : 120f, s_plateShort - 20f);
        }

        private static void Wash()
        {
            int clean = Kitchen.CleanPlates;
            foreach (Thing d in s_things)
            {
                if (d.Kind != Kind.DirtyStack || d.HeldByHuman || s_used.Contains(d.Go)) continue;
                Station sink = Nearest(Spot.Sink, d.Pos, null, d);
                Thing gun = sink == null && d.On != null ? Sprayer(HallAt(d.Pos), d) : null;   // no sink: washed where they lie
                if (sink == null && gun == null) continue;
                s_used.Add(d.Go);
                if (gun != null) s_used.Add(gun.Go);
                float prio = WashWorth();
                if (sink != null) Add(new Job { Act = Act.Carry, Item = d, From = d.On, To = sink, Prio = prio, Why = "đem đĩa bẩn" });
                else s_jobs.Add(new Job { Act = Act.Spray, Item = gun, From = gun.On, To = d.On, Only = gun.HeldBy, Prio = prio, Why = "rửa đĩa bằng súng nước" });
            }
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Sink || s.Fire || Kitchen.SinkPlates(s) == 0) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                s_slots.Add(s);
                Add(new Job { Act = Act.Wash, To = s, Prio = Mathf.Max(clean == 0 ? 540f : clean <= 1 ? 320f : 110f, s_plateShort), Why = "rửa đĩa" });
            }
        }

        private static GameObject s_spill;
        private static float s_jam;
        private static bool s_noRoom;   // something asked for a counter in this think and got none

        // parts on every counter by the pass and no job for any bot: with no place for a plate nothing would move again (story 4-5). The least
        // urgent part there goes in the bin. shortcut: only when the whole team stands still; upgrade for halls that jam one by one
        private static void Unjam()
        {
            Station pass = At(PassPos(NoHall));
            bool goes = s_spill != null && Team.Bots.Exists(b => b.Job != null && b.Job.Item != null && b.Job.Item.Go == s_spill);   // on its way to the bin
            if (pass == null || (!goes && (!s_noRoom || Team.Bots.Exists(b => b.Job != null) || FreeCounters(NoHall, pass.Pos) > 0))) { s_jam = Time.time; return; }
            if (Time.time - s_jam < 3f) return;
            List<Bot> here = Team.Bots.FindAll(b => b.Reach(pass) < float.MaxValue);
            Predicate<Thing> lies = p => (p.Kind == Kind.Food || p.Kind == Kind.Raw) && p.On != null && p.On.Kind == Spot.Counter && here.Exists(b => b.Reach(p.On) < float.MaxValue);
            s_parts.Sort((x, y) => x.Key.CompareTo(y.Key));
            Thing t = goes ? Kitchen.ThingOf(s_spill) : s_things.Find(p => !s_used.Contains(p.Go) && lies(p)) ?? s_parts.FindLast(k => lies(k.Value)).Value;   // what no order asks for first, then the last order's
            Station bin = Kitchen.Stations.Find(s => s.Kind == Spot.Bin && !s.Fire && here.Exists(b => b.Reach(s) < float.MaxValue));
            if (t == null || bin == null) return;
            s_spill = t.Go;
            if (!HasJob(s_spill)) Add(new Job { Act = Act.Carry, Item = t, From = t.On, To = bin, Prio = 100f, Why = "dọn chỗ, quầy đầy" });
        }

        // --- what bots hold with nothing to do with it --------------------------------------------------------

        private static void Tidy()
        {
            foreach (Bot b in Team.Bots)
            {
                GameObject held = Kitchen.Held(b.Chef);
                if (held == null) continue;
                bool has = false;
                foreach (Job j in s_jobs) if (j.Item != null && j.Item.Go == held && !Banned(j, b) && b.Cost(j) < float.MaxValue) { has = true; break; }
                if (has) continue;
                Thing t = Kitchen.ThingOf(held);
                if (t == null) continue;
                Station to = null;
                string why = "cất";
                if (s_used.Contains(held) && t.Kind != Kind.Vessel && !t.Ruined)
                {
                    to = Lay(b, t);
                    if (to != null) Add(new Job { Act = Act.Carry, Item = t, To = to, Prio = 30f, Why = "đặt xuống" });
                    continue;
                }
                switch (t.Kind)
                {
                    case Kind.Vessel:
                    case Kind.Bowl:
                        if (t.Ruined) to = Nearest(Spot.Bin, t.Pos, null);
                        else if (t.Count == 0 && t.Mix == null) to = FreeSlot(Spot.Cooker, t.Pos, t, null, b);
                        else if (t.Count == 0 && EachBowlAMixer()) to = FreeSlot(Spot.Mixer, t.Pos, null, null, b);   // else an empty bowl waits on a counter: on a mixer it never mixes, and blocks it
                        break;
                    case Kind.DirtyStack:
                        to = Nearest(Spot.Sink, t.Pos, null, t);
                        break;
                    case Kind.Ladle:
                        if (t.Count > 0) to = Nearest(Spot.Bin, t.Pos, null);
                        break;
                    case Kind.Plate:
                        to = t.Count > 0 && t.Node != null && !AnyTicketTakes(t) ? Nearest(Spot.Bin, t.Pos, null) : Kept(t) ?? FreeSlot(Spot.Counter, PassPos(HallAt(t.Pos)), null, null, b);
                        break;
                    case Kind.Food:
                    case Kind.Raw:
                        if (Menu.Has(t.Node) || Menu.Has(t.ChopsInto)) break;   // made ahead, or a dish still to come uses it: a counter
                        to = Nearest(Spot.Bin, t.Pos, null);
                        why = "bỏ đồ thừa";
                        break;
                }
                if (to != null && b.Reach(to) == float.MaxValue) to = null;   // a cooker or bin cut off (stairs gone): a counter on this side
                if (to == null) to = Lay(b, t);
                if (to != null) Add(new Job { Act = Act.Carry, Item = t, To = to, Prio = 30f, Why = why });
            }
        }

        // the board it is already on its way to (what is lifted off a shared counter would go straight back there), by the rule of Boards
        private static Station Kept(Thing t)
        {
            Station to;
            return s_keep.TryGetValue(t.Go, out to) && to.Kind == Spot.Board && FreeCounters(HallAt(to.Pos), to.Pos) <= 1 ? to : null;
        }

        // where a bot lays down what it holds: there, on a free counter, else what Bump gives, also when the only free ones are over the
        // wall (it stood there for good)
        private static Station Lay(Bot b, Thing t)
        {
            Station to = Kept(t);
            if (to != null) return to;
            to = FreeSlot(Spot.Counter, t.Pos, null, null, b);
            if (to != null && b.Cost(new Job { Act = Act.Carry, Item = t, To = to }) == float.MaxValue) { s_slots.Remove(to); to = null; }
            return to ?? Bump(b);
        }

        // every counter is full or promised: a counter or board that is still empty, from the least urgent job it is meant for. Without it
        // a bot stood for minutes with a dish whose turn had not come, its hands full
        private static Station Bump(Bot b)
        {
            Station best = null;
            Job meant = null;
            foreach (Station s in Kitchen.Stations)
            {
                if ((s.Kind != Spot.Counter && s.Kind != Spot.Board) || !s.Free || s.Shut || s_keep.ContainsValue(s) || b.Reach(s) == float.MaxValue) continue;
                Job j = s_jobs.Find(x => x.To == s);
                if (best == null || (meant != null && (j == null || j.Prio < meant.Prio))) { best = s; meant = j; }
            }
            if (best != null) { s_slots.Add(best); s_jobs.Remove(meant); }
            return best;
        }

        private static bool EachBowlAMixer()
        {
            int n = 0;
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Mixer) n++;
            foreach (Thing t in Kitchen.Things) if (t.Mix != null) n--;
            return n >= 0;
        }

        private static bool AnyTicketTakes(Thing plate)
        {
            foreach (Ticket t in Kitchen.Tickets)
                if (Kitchen.PlateFor(plate, t) && Kitchen.CanBecome(plate.Node, t.Simple, true)) return true;
            return false;
        }

        // --- places -----------------------------------------------------------------------------------------

        private static Vector3 PassPos() { return PassPos(s_in); }

        private static Vector3 PassPos(int hall)
        {
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Pass && Inside(s, hall)) return s.Pos;
            return Team.Bots.Count > 0 && Team.Bots[0].Chef != null ? Team.Bots[0].Chef.transform.position : Vector3.zero;
        }

        /// <summary>The nearest free station of a kind that a bot can reach and no other job was promised; cookers must fit the vessel.
        /// <paramref name="by"/>: the bot that takes it there, when known; one it reaches comes first.</summary>
        // a free counter this bot walks to, to put down what it holds first
        private static bool CanStash(Bot b)
        {
            Station keep;
            if (s_keep.TryGetValue(Kitchen.Held(b.Chef), out keep) && keep.Kind == Spot.Counter) return true;   // on its way to one: promised, to itself
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && (s.BusyBy == null || Team.IsBot(s.BusyBy.gameObject))
                    && Reachable(s) && b.Reach(s) < float.MaxValue) return true;
            return false;
        }

        private static Station FreeSlot(Spot kind, Vector3 near, Thing vessel, Station not, Bot by = null, Vector3? on = null)
        {
            int side = Side(near), there = HallAt(near);
            if (kind == Spot.Board && s_in != NoHall && Kitchen.Stations.Exists(b => b.Kind == kind && Inside(b, there))) side = there;   // food from another hall is chopped there: a pot catches it from the air, a board doesn't
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || !s.Free || s.Shut || s == not || s.Stand.Count == 0) continue;
                bool kept = KeptFor(s, near);   // the thing asked for is already on its way there
                if (s_slots.Contains(s) && !kept) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                if (kind == Spot.Cooker && (vessel == null || !Kitchen.Heats(s, vessel))) continue;
                if (!Reachable(s) || !Inside(s, side)) continue;   // what is put there would never be fetched
                float d = kept ? -1f : Away(s.Pos, near) + (on != null ? Away(s.Pos, on.Value) : 0f) + (Lilies.On(s.Stand[0]) ? 100f : 0f) + ((by != null && by.Reach(s) == float.MaxValue) || (kind == Spot.Cooker && !Inside(s, there)) ? 1000f : 0f);   // a stove over the wall: only when none here is free, or the pot is lost to its hall. So too what is reached only from a lily pad (Stand has other spots first): under water most of the time
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != null) s_slots.Add(best);
            else if (kind == Spot.Counter) s_noRoom = true;
            else if (kind == Spot.Board) s_shortIn.Add(side);
            return best;
        }

        // a spot something is being carried to, asked for from where that thing is
        private static bool KeptFor(Station s, Vector3 near)
        {
            foreach (KeyValuePair<GameObject, Station> k in s_keep)
                if (k.Value == s && k.Key != null && k.Key.transform.position == near) return true;
            return false;
        }

        private static Station Nearest(Spot kind, Vector3 near, Station not, Thing dirty = null)
        {
            int side = Side(near);
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || s.Fire || s == not || (dirty != null && !Kitchen.Washes(s, dirty))) continue;
                bool far = s.Stand.Count == 0 || !Reachable(s);
                if (far ? kind != Spot.Pass || !Kitchen.Stations.Exists(b => b.Next == s) : !Inside(s, side)) continue;   // a bin behind a walkway no bot crosses: a job there would never be taken. A pass may have a belt (Ferry)
                float d = Away(s.Pos, near) + (s.Shut ? 50f : 0f) + (far ? 500f : 0f);   // another one while a player blocks this
                if (d >= 999f) continue;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static bool Reachable(Station s)
        {
            foreach (Bot b in Team.Bots)
                if (b.Reach(s) < float.MaxValue) return true;
            return Afar(s);   // or one a bot reaches once a steered floor is moved (Helm.cs)
        }

        // metres to walk from one place to another. A station on another floor is the long way round, by stairs that may be gone: one on this floor first
        private static float Away(Vector3 a, Vector3 b)
        {
            float route = Mathf.Max(Nav.Across(a, b), Nav.Across(b, a));   // only portals lead there: the route, both ways (some go one way)
            if (route >= 0f) return Mathf.Min(route, 999f);   // nothing leads there now: the last choice, not none
            Station s = At(a), t = At(b);
            if (s != null && t != null && (route = Nav.Between(s, t)) < float.MaxValue) return route;
            return Flat(a, b) + (Nav.LevelOf(a.y) != Nav.LevelOf(b.y) ? 30f : 0f);
        }

        // the station at a place (what lies on one lies at its middle), or null
        private static readonly Dictionary<Vector3, Station> s_at = new Dictionary<Vector3, Station>();

        private static Station At(Vector3 p)
        {
            Station at;
            if (s_at.TryGetValue(p, out at)) return at;
            if (s_at.Count > 2000) s_at.Clear();
            float best = 0.7f;
            foreach (Station s in Kitchen.Stations) { float d = Flat(s.Pos, p); if (d < best && s.Stand.Count > 0) { best = d; at = s; } }
            return s_at[p] = at;
        }

        internal static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static void Add(Job job)
        {
            if (job.Item != null && (job.Item.Flying || (job.Item.On != null && job.Item.On.Pot != null))) return;   // thrown: it lands first; the big pot: no chef lifts it
            Station from = job.From != null ? job.From : job.Item != null ? job.Item.On : null;
            if (from != null && from.BusyBy != null && !Team.IsBot(from.BusyBy.gameObject)) { if (Trace) s_why.Append(" | người chơi đứng ở " + from); return; }   // never snatch from in front of a player
            if (job.Item != null && job.Item.HeldBy != null) job.Only = job.Item.HeldBy;
            // carried to a free spot: the one it was already going to, or each plan's nearest turns the bot to and fro
            Station keep;
            if (job.Act == Act.Carry && job.Item != null && job.To != null && job.To.Free && s_keep.TryGetValue(job.Item.Go, out keep) && keep.Kind == job.To.Kind && Inside(keep, s_in) == Inside(job.To, s_in)) job.To = keep;
            job.For = s_ticket;
            if (Trace && job.To != null && job.To.Kind != Spot.Board && job.To.Kind != Spot.Conveyor && !Inside(job.To, s_in)) Plugin.Log.LogError("việc ra khỏi khu bếp của đơn: " + job);
            s_jobs.Add(job);
        }

        // --- who does what ----------------------------------------------------------------------------------

        // what a job's seconds cost in points of Prio, where a place in the order of tickets is worth 45; tuned with probe/sim. The fewer
        // bots share a hall, the less it is (or more pots burn); it is less where parts share counters, and least where rides join the kitchen's parts (the first ticket waits
        // for the far side). Past 5 s a second costs less: the first ticket's only job, a long way off, still comes before the last one's
        private static float Price(float secs, int mates)
        {
            return 25f * (Nav.InParts ? 1 : Mathf.Min(mates, 3)) * Mathf.Min(secs, 5f) + 12f * Mathf.Max(0f, secs - 5f);
        }

        private static void Assign()
        {
            var pairs = new List<KeyValuePair<float, KeyValuePair<Bot, Job>>>();
            var early = new HashSet<Job>();
            foreach (Job j in s_jobs) if (Early(j)) early.Add(j);
            foreach (Bot b in Team.Bots) if (b.Gun != null && b.Job != null && b.Job.Act != Act.Fire) early.UnionWith(s_jobs.FindAll(j => j.Key == b.Job.Key));   // who sits in a cannon isn't Ready, but its job is taken: up to four rode for one stack of plates
            foreach (Bot b in Team.Bots)
            {
                if (!b.Ready) continue;
                GameObject held = Kitchen.Held(b.Chef);
                int mates = Team.Bots.FindAll(o => o.Chef != null && o.Field.Start >= 0 && b.Field.Dist[o.Field.Start] < float.MaxValue).Count;   // it can walk to
                if (s_halls.Count == 0 && mates < Team.Bots.Count) mates = 2;
                Job wash = held != null ? s_jobs.Find(j => j.Act == Act.Spray && j.To != null && j.Item.Go == held) : null;   // with the gun: what is washed stays washed
                foreach (Job j in s_jobs)
                {
                    if ((j.Only != null && j.Only != b) || Banned(j, b) || early.Contains(j)) continue;
                    if (b.Job != null && b.Job.Act == Act.Catch && j.Prio < b.Job.Prio) continue;   // waiting for a throw that matters more: its thrower's pair gives the catch again, else the bot is let go below
                    float extra = 0f;
                    if (held != null && (j.Item == null || j.Item.Go != held))
                    {
                        if ((j.Act != Act.Spray || j.To != null) && j.Act != Act.Fire && !Burns(j) && (wash == null || j.Act != Act.Carry || j.Prio < wash.Prio + 200f)) continue;   // hands full: only a fire, a chef waiting in a cannon, or a pot about to burn is worth putting things down for, and the gun for much better work
                        if (j.Act != Act.Fire && !CanStash(b)) continue;   // no free counter it walks to: a bot with free hands goes
                        extra = 3f;
                    }
                    float secs = b.Cost(j);
                    if (secs == float.MaxValue) continue;
                    float score = j.Prio - Price(secs + extra, mates) + (b.Job != null && b.Job.Key == j.Key ? (b.Rode == j.Key ? 400f : 60f) : 0f);   // a ride takes two bots' time: not turned back for a few points more
                    pairs.Add(new KeyValuePair<float, KeyValuePair<Bot, Job>>(score, new KeyValuePair<Bot, Job>(b, j)));
                }
            }
            if (Trace && Time.time >= s_dumpAt)
            {
                s_dumpAt = Time.time + 5f;
                foreach (Bot b in Team.Bots)
                {
                    GameObject held = Kitchen.Held(b.Chef);
                    var line = new System.Text.StringBuilder("máy " + (b.Index + 1) + (b.Ready ? "" : " (bận)") + " cầm " + (held != null ? held.name : "-") + ":");
                    foreach (Job j in s_jobs)
                    {
                        if (j.Only != null && j.Only != b) continue;
                        float secs = b.Cost(j);
                        line.Append(" | " + j + " " + (Banned(j, b) ? "cấm" : secs == float.MaxValue ? "∞" : secs.ToString("F1") + "s" + (b.Throws(j) ? " ném" : "")));
                    }
                    Plugin.Log.LogInfo(line.ToString());
                }
                if (s_why.Length > 0) Plugin.Log.LogInfo("chưa làm:" + s_why);
            }
            pairs.Sort(delegate (KeyValuePair<float, KeyValuePair<Bot, Job>> x, KeyValuePair<float, KeyValuePair<Bot, Job>> y) { return y.Key.CompareTo(x.Key); });
            var busy = new HashSet<Bot>();
            var given = new HashSet<Job>();
            var into = new HashSet<Station>();
            List<KeyValuePair<Bot, Job>> plan = Match(pairs);
            foreach (var p in pairs) plan.Add(p.Value);   // then best first: a thrower whose catcher Match kept busy takes its next job
            foreach (var p in plan)
            {
                Bot b = p.Key;
                Job j = p.Value;
                if (busy.Contains(b) || given.Contains(j)) continue;   // taken as the catcher of an earlier throw
                Bot c = b.Catcher(j);   // a throw to another bot: that one waits to catch it, or (taken by a better job) the throw waits
                if (c != null && (busy.Contains(c) || !c.Ready || Kitchen.Held(c.Chef) != null)) continue;
                Station on = b.Passes(j) ?? (j.Act == Act.Carry && j.To != null && j.To.Kind == Spot.Counter && j.To.Free ? j.To : null);
                if (on != null && !into.Add(on)) continue;   // a free counter goes to the first: also one a hand-over needs
                busy.Add(b);
                if (c != null)
                {
                    busy.Add(c);
                    c.Give(new Job { Act = Act.Catch, Item = j.Item, From = j.From, Only = c, Prio = j.Prio, Why = "bắt cho máy " + (b.Index + 1) });
                }
                GameObject held = Kitchen.Held(b.Chef);
                if (held != null && (j.Item == null || held != j.Item.Go) && j.Stash == null)
                {
                    j.Stash = FreeSlot(Spot.Counter, held.transform.position, null, null, b);
                    if (j.Stash != null && b.Reach(j.Stash) == float.MaxValue) j.Stash = null;   // across a gap (FreeSlot only ranks those last)
                    if (j.Stash == null && j.Act != Act.Fire) continue;   // nowhere to put it down: the bot keeps its job (a gunner finds a spare counter itself)
                }
                b.Give(j);
                given.Add(j);
            }
            foreach (Bot b in Team.Bots)
            {
                GameObject held = Kitchen.Held(b.Chef);
                if (held == null || busy.Contains(b)) b.FullAt = Time.time;
                if (!b.Ready || busy.Contains(b)) continue;
                // no place for what it holds for 3 s, and work waits for free hands: both halves full, it stood there till the end, and the pots burnt. Only off the
                // spots beside stations: with one in any of the four tiles around, also behind it, the game lays nothing down. Tried 6 s of every 10, by all bots at the same time: then the jam rule has its turn
                float full = Time.time - b.FullAt;
                bool floor = full > 3f && Time.time % 10f < 6f && !StandAll.Contains(b.Field.Start) && s_jobs.Exists(j => j.Only == null && !Early(j, b) && (j.Item == null || j.Item.Go != held)
                    && !Team.Bots.Exists(o => o != b && o.Job != null && o.Job.Key == j.Key) && !Banned(j, b) && b.Cost(j) < float.MaxValue);
                b.Give(floor ? new Job { Act = Act.Drop, Item = Kitchen.ThingOf(held), Only = b, Why = "đặt xuống sàn" } : null);
            }
        }
    }
}
