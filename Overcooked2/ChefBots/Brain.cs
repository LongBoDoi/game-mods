using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    internal enum Act { Carry, Chop, Wash, Spray, Catch, Pilot, Press, Fire }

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
        private static readonly List<KeyValuePair<AssembledDefinitionNode, float>> s_potless = new List<KeyValuePair<AssembledDefinitionNode, float>>();   // parts of tickets with no pot free for them, and their Prio
        private static readonly HashSet<Station> s_slots = new HashSet<Station>();
        private static readonly Dictionary<string, float> s_banned = new Dictionary<string, float>();
        private static readonly HashSet<Ticket> s_served = new HashSet<Ticket>();
        // each ticket's plate last tick and this tick, so bots keep bringing parts to the same plate
        private static Dictionary<uint, GameObject> s_plateWas = new Dictionary<uint, GameObject>(), s_plateNow = new Dictionary<uint, GameObject>();
        // and each pot's or bowl's ticket: a pot stays with its ticket while that ticket still wants it
        private static Dictionary<GameObject, uint> s_potWas = new Dictionary<GameObject, uint>(), s_potNow = new Dictionary<GameObject, uint>();
        private static uint s_ticket;   // the ticket being planned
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
                            + (s.Kind == Spot.Crate ? ", cho " + Name(s.Gives) + (s.GivesChop ? " (thái)" : "") + (s.Item != null ? ", trên có " + s.Item.name : "") : ""));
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
            s_why.Length = 0;
            s_jobs.Clear();
            s_used.Clear();
            s_slots.Clear();
            s_keep.Clear();
            s_fetched.Clear();
            s_plateShort = 0f;
            s_boardShort = 0f;
            s_potless.Clear();
            foreach (Bot b in Team.Bots)
            {
                Job j = b.Job;
                GameObject held = j != null && b.Chef != null ? Kitchen.Held(b.Chef) : null;
                if (held == null) continue;   // Unity calls a destroyed item (a fall took it) equal to null
                Station to = j.Act == Act.Carry && j.Item != null && held == j.Item.Go ? j.To : j.Stash;   // what it holds goes there, or first there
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
            Sauces();
            Ahead();
            s_ticket = 0;
            Empty();
            Boards();
            Rescue();
            Wash();
            Ferry();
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
                if (s.Stand.Count == 0) Nav.Beside(Footprint(s.Go), 0.9f, s.Stand, s.Deck);   // off the grid, or wider than a tile
                // nobody stands still on a fast walkway: its other sides, when it has any
                List<int> calm = s.Stand.FindAll(delegate(int c) { return Nav.Drift[c].sqrMagnitude <= 9f; });
                if (calm.Count > 0 && calm.Count < s.Stand.Count) { s.Stand.Clear(); s.Stand.AddRange(calm); }
                List<int> firm = s.Stand.FindAll(delegate(int c) { return !Lilies.On(c); });   // nor on a lily pad, which sinks under a chef who stays
                if (firm.Count > 0 && firm.Count < s.Stand.Count) { s.Stand.Clear(); s.Stand.AddRange(firm); }
                StandAll.UnionWith(s.Stand);
            }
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
            if (Kitchen.Fires.Count == 0) return;
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Extinguisher || t.HeldByHuman) continue;
                if (best == null || t.HeldBy != null) best = t;
            }
            if (best == null) return;
            s_used.Add(best.Go);
            var job = new Job { Act = Act.Spray, Item = best, From = best.On, Prio = 1000f, Why = "lửa" };
            if (best.HeldBy != null) job.Only = best.HeldBy;
            s_jobs.Add(job);
        }

        // --- serving ----------------------------------------------------------------------------------------

        /// <summary>Finished plates go out: the leftmost ticket keeps the combo; others wait unless the combo is
        /// worth nothing, or waiting for the leftmost one would let a ticket run out or miss the bell.</summary>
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
                if (!AssembledDefinitionNode.MatchingAlreadySimple(p.Node, t.Simple)) continue;
                if (best == null || t.Remaining < best.Remaining) best = t;
            }
            return best;
        }

        private static bool ServeNow(Ticket t, Job job, float lead)
        {
            if (t.Index == 0) return true;
            TeamMonitor.TeamScoreStats score = Kitchen.Score;
            if (score == null || score.TotalMultiplier == 0) return true;
            if (Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Remaining < 8f && !s_served.Contains(Kitchen.Tickets[0])) return true;
            // out of order resets the combo (ServerKitchenFlowControllerBase.OnSuccessfulDelivery): only when going after the
            // leftmost plate would miss the bell or let this ticket run out (how long an unmade leftmost plate takes is unknown)
            float after = Mathf.Max(lead, 0f) + Eta(job) + 4f;
            if (lead < 0f && Waited(job) > NoLeadWait && LeadStuck()) return true;   // a leftmost ticket stuck with no plate holds up no other
            return Kitchen.RoundLeft < after || t.Remaining < (lead >= 0f ? after : 12f);
        }

        // --- burnt and over-mixed ---------------------------------------------------------------------------

        private static void Ruined()
        {
            Station bin = null;
            foreach (Thing v in s_things)
            {
                if (!v.Ruined || v.HeldByHuman || s_used.Contains(v.Go)) continue;
                if (bin == null) bin = Nearest(Spot.Bin, v.Pos, null);
                if (bin == null) return;
                s_used.Add(v.Go);
                Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = bin, Prio = 820f, Why = "đổ đồ cháy" });
            }
        }

        // a ticket waits for a pot while one of its kind holds what no ticket has claimed (a stray throw, a player's, an order
        // that ran out): that goes in the bin
        private static void Empty()
        {
            foreach (KeyValuePair<AssembledDefinitionNode, float> w in s_potless)
                foreach (Thing v in s_things)
                {
                    if ((v.Kind != Kind.Vessel && v.Kind != Kind.Bowl) || v.Count == 0 || v.Prep != null || v.HeldByHuman || s_used.Contains(v.Go) || s_potWas.ContainsKey(v.Go)
                        || !Kitchen.Does(v, w.Key) || !Kitchen.LetsIn(v, w.Key)) continue;
                    Station bin = Nearest(Spot.Bin, v.Pos, null);
                    if (bin == null) return;
                    s_used.Add(v.Go);
                    Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = bin, Prio = w.Value, Why = "đổ nồi không đơn nào cần" });
                    break;
                }
        }

        // --- tickets ----------------------------------------------------------------------------------------

        private static void Plan(Ticket t, int rank)
        {
            if (s_served.Contains(t)) return;
            if (Unservable(t)) { if (Trace) s_why.Append(" | không đĩa nào tới được quầy cho " + t.Def.name); if (t.Index == 0) LeadWork(t, s_jobs.Count); return; }   // rafts apart (Rafts.cs); a stuck leftmost ticket lets later dishes go
            int jobs = s_jobs.Count;
            s_ticket = t.Id.m_id;
            s_home = Home(t);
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
            bool round = Collect(t, plate, prio, s_pots.Count == missing.FindAll(p => !Saucy(p)).Count);   // a sauce comes last (Dip)
            if (!round) foreach (KeyValuePair<Thing, float> p in s_pots) if (Late(p.Key)) Cool(p.Key);   // no plate can come: off the heat before it burns
            if (round) { }
            else if (plate != null && plate.HeldBy != null)
            {
                Station spot;   // the counter it already goes to (FreeSlot would hold a second one for nothing)
                if (!s_keep.TryGetValue(plate.Go, out spot) || (spot.Kind != Spot.Counter && spot.Kind != Spot.Conveyor)) spot = FreeSlot(Spot.Counter, PlateNear(t), null, null, plate.HeldBy);   // not a bin a plate nobody wanted was going to; a belt sends it over (Ferry.cs)
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio + 30f, Why = "đặt đĩa " + t.Def.name });
            }
            else if (plate != null && plate.Loose)
            {
                Station spot = FreeSlot(Spot.Counter, plate.Pos, null, null);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio, Why = "nhặt đĩa" });
            }
            else if (Stranded(plate))
            {
                Station spot = PassSide(plate, null);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio + 20f, Why = "đưa đĩa sang " + t.Def.name });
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
                if (p.Kind != Kind.Plate || (p.HeldByHuman && p.Count == 0) || s_used.Contains(p.Go) || !Kitchen.PlateFor(p, t) || Rides(p) > 0f || Adrift(p, cooks)) continue;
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
        /// and pots of all its parts. Its pots, crates and plate are the ones nearest to that place. Chosen once a ticket.</summary>
        private static Vector3 Home(Ticket t)
        {
            Vector3 home;
            if (s_homes.TryGetValue(t.Id.m_id, out home)) return home;
            if (s_homes.Count > 200) s_homes.Clear();
            var needs = new List<List<Vector3>>();
            var pots = new List<Vector3>();
            foreach (AssembledDefinitionNode part in Kitchen.Parts(t.Simple)) Needs(part, needs, pots);
            if (pots.Count == 0) foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Board && s.Stand.Count > 0) pots.Add(s.Pos);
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
                foreach (Thing v in s_things) if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && v.On != null && Kitchen.Does(v, part) && Kitchen.LetsIn(v, part)) at.Add(v.On.Pos);
                pots.AddRange(at);
                foreach (AssembledDefinitionNode child in c.m_composition) Needs(child, needs, pots);
            }
            else foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Crate && Kitchen.Same(s.Gives, part)) at.Add(s.Pos);
            if (at.Count > 0) needs.Add(at);
        }

        private static float FreeCounterNear(Vector3 near)
        {
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && Reachable(s)) best = Mathf.Min(best, Away(s.Pos, near));
            return best;
        }

        // a plate off a clean stack (the stack itself stays: a press takes its top plate)
        private static void FetchPlate(Ticket t, float prio)
        {
            Vector3 near = PlateNear(t);
            Station from = CleanStack(t, near);
            if (from == null) { s_plateShort = Mathf.Max(s_plateShort, prio); return; }   // nothing clean to fetch: washing is worth this much
            Station spot = FreeSlot(Spot.Counter, near, null, null);
            if (spot == null) return;
            int n;
            s_fetched.TryGetValue(from, out n);
            s_fetched[from] = n + 1;
            Add(new Job { Act = Act.Carry, From = from, To = spot, Prio = prio, Why = "lấy đĩa " + t.Def.name });
        }

        // the clean stack nearest a place that still has a plate for this ticket
        private static Station CleanStack(Ticket t, Vector3 near)
        {
            Station from = null;
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                ServerCleanPlateStack stack = Kitchen.CleanStackOn(s);
                if (stack == null || stack.GetSize() == 0 || stack.GetPlatingStep() != t.Def.m_platingStep || s.Fire || s.Shut || s.Stand.Count == 0) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                // a ticket planned on the stack keeps a plate there; one with food on it would go too (a press lifts the top)
                int lifts;
                s_fetched.TryGetValue(s, out lifts);
                Thing top = Kitchen.ThingOf(Kitchen.TopPlate(stack));
                bool kept = top != null && s_used.Contains(top.Go);
                if ((kept && top.Count > 0) || stack.GetSize() - lifts - (kept ? 1 : 0) <= 0) continue;
                float d = Away(s.Pos, near);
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
            if (s_ahead || pot.On == null || pot.On.Kind == Spot.Conveyor || pot.Prep != null || (pot.Mix != null && pot.On.Kind == Spot.Cooker) || s_refused.Contains(pot.Go)) return false;
            if (plate != null && (!Kitchen.PlateTakes(plate, part) || (plate.Count > 0 && Kitchen.PoursInto(plate, pot)))) return false;
            foreach (Bot b in Team.Bots)
                if (b.Reach(pot.On) < float.MaxValue && (plate != null && plate.HeldBy != null ? plate.HeldBy == b : s_plateAt == null || b.Reach(s_plateAt) < float.MaxValue)) return true;
            return false;
        }

        /// <summary>The plate in hand from pot to pot, and on to the pass: a press on a pot that is done puts its food on the plate
        /// and leaves the pot on the heat. Once every part still missing lies in a pot (<paramref name="all"/>), as late as the last
        /// one is done; before that only for a pot about to burn.</summary>
        private static bool Collect(Ticket t, Thing plate, float prio, bool all)
        {
            if (s_pots.Count == 0 || (plate != null && (plate.HeldByHuman || plate.Loose || Stranded(plate)))) return false;
            Station from = s_plateAt;
            if (plate == null && from == null) { s_plateShort = Mathf.Max(s_plateShort, prio + 30f); return false; }
            var pots = new List<KeyValuePair<Thing, float>>(s_pots);
            Predicate<KeyValuePair<Thing, float>> late = p => Hurry(p.Key, from != null ? Away(from.Pos, p.Key.Pos) / 6f : 0f);
            bool hurry = pots.Exists(late);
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
            return true;
        }

        /// <summary>The next step toward one missing part of a container (a plate, pot or bowl), from its most advanced source.</summary>
        private static void Provide(AssembledDefinitionNode part, Thing into, float prio, string why, int depth)
        {
            if (depth > 3) return;
            Station dest = into != null && into.On != null && !into.Loose && into.HeldBy == null && !into.HeldByHuman && !Stranded(into) ? into.On : null;
            bool processed = part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode;
            if (depth == 0 && !processed) s_wantsPlate = true;

            Thing ready = Ready(part);
            // one a bot holds goes to another ticket while this one has no place for it yet, or none the bot can get to on foot or by a throw (cut
            // off): else the two tickets swap theirs every tick, and the bot puts it down and picks it up for ever
            if (ready != null && ready.HeldBy != null && (dest == null || (ready.HeldBy.Reach(dest) == float.MaxValue
                && ready.HeldBy.Cost(new Job { Act = Act.Carry, Item = ready, To = dest, Prio = CarryPrio(ready, prio) }) == float.MaxValue))) { Thing other = Ready(part, ready); if (other != null) ready = other; }
            if (ready != null)
            {
                s_used.Add(ready.Go);
                bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
                if (depth == 0) s_begun = true;
                Need(depth, 1f);
                if (ready.HeldByHuman) { if (depth == 0) s_wantsPlate = true; Why("người chơi cầm", part); return; }
                if (depth == 0 && pot && Comes(ready, part, into)) { s_potNow[ready.Go] = s_ticket; s_pots.Add(new KeyValuePair<Thing, float>(ready, 0f)); return; }
                if (depth == 0) s_wantsPlate = true;
                bool takes = dest != null && (into.Kind != Kind.Plate || Kitchen.PlateTakes(into, ready.Go));
                if (takes) Add(new Job { Act = Act.Carry, Item = ready, From = ready.On, To = dest, Prio = CarryPrio(ready, prio), Why = why });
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
                    if (!s_ahead) s_potless.Add(new KeyValuePair<AssembledDefinitionNode, float>(part, prio));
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
                Need(depth, Left(v, part, mixing) + (children.Count > 0 ? 3f : 0f));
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
                            Station heat = mixing ? FreeSlot(Spot.Mixer, v.Pos, null, null) : FreeSlot(Spot.Cooker, v.Pos, v, null);
                            // a batter about to over-mix goes straight to a free oven, as urgent as a take-off (not via a counter)
                            if (heat != null) { Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = heat, Prio = late ? 780f : prio + 70f, Why = (mixing ? "trộn " : "nấu ") + why }); late = false; }
                        }
                    }
                    else Soon(v, part, into, dest, mixing, prio, why, depth);
                    if (late) Cool(v);   // its next station is busy: off the heat before it burns, off the mixer before it over-mixes
                    return;
                }
                if (Late(v)) Cool(v);   // parts still to come: off the heat before it burns
                if (v.Loose || v.HeldBy != null)
                {
                    // a bowl mixed enough already waits for the rest on a counter: on the mixer it would over-mix
                    // a base with parts to come never goes in the oven, and a pot that is done would burn on the heat
                    Station spot = v.Prep != null || (!mixing && v.Progress >= 1f) ? null : !mixing ? FreeSlot(Spot.Cooker, v.Pos, v, null, v.HeldBy) : v.Mixed < 1f ? FreeSlot(Spot.Mixer, v.Pos, null, null, v.HeldBy) : null;
                    if (spot == null) spot = FreeSlot(Spot.Counter, v.Pos, null, null, v.HeldBy);
                    if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = prio + 40f, Why = "đặt nồi " + why });
                }
                foreach (AssembledDefinitionNode child in children) Provide(child, v, prio + 30f, why, depth + 1);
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
                    if (raw.On.BusyBy != null && !Team.IsBot(raw.On.BusyBy.gameObject)) return;   // a player chops it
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

        private static Thing Ready(AssembledDefinitionNode part, Thing not = null)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t == not || t.Node == null || s_used.Contains(t.Go) || t.Ruined) continue;
                if (t.Kind != Kind.Food && t.Kind != Kind.Raw && t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) continue;
                bool pot = t.Kind == Kind.Vessel || t.Kind == Kind.Bowl;
                if (pot != (part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode)) continue;   // a raw pot reads as its contents
                if (!Kitchen.Same(t.Node, part) || !Usable(t)) continue;
                if (best == null || Better(t, best)) best = t;
            }
            return best;
        }

        // a ready part's carry to where it goes: pots before food, sooner when about to burn
        private static float CarryPrio(Thing ready, float prio)
        {
            bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
            return prio + (pot ? 120f : 80f) + (pot && (ready.Progress > 1.3f || Hurry(ready)) ? 100f : 0f) + Rides(ready);
        }

        // held by a bot first, then on a station, then loose
        private static bool Better(Thing a, Thing b)
        {
            return Rank(a) > Rank(b);
        }

        private static int Rank(Thing t)
        {
            if (t.HeldByHuman) return 3;
            if (t.HeldBy != null) return 2;
            return t.On != null ? 1 : 0;
        }

        private static Thing Maker(AssembledDefinitionNode part)
        {
            Thing best = null, shut = null;
            float bestCount = float.MinValue, shutCount = float.MinValue;
            foreach (Thing t in s_things)
            {
                if ((t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) || s_used.Contains(t.Go)) continue;
                if (t.HeldByHuman && t.Count == (t.Prep != null ? 1 : 0)) continue;   // an empty one (a bare base) in a player's hands is the player's (as PickPlate)
                uint owner;
                if (s_potWas.TryGetValue(t.Go, out owner) && owner != s_ticket && (owner < AheadId || s_ticket >= AheadId)) continue;   // another ticket's pot last tick: recipes nest, and claims would swap (a guessed order's is free to real ones)
                if (!Kitchen.CanMake(t, part)) continue;
                // a tin that has started to bake takes nothing more: only a part its contents already make may claim it
                if (t.Mix != null && t.Progress > 0f && Kitchen.Missing(Slots(t, part), Kitchen.Contents(t)).Count > 0) continue;
                float count = t.Count * 100f - Away(t.Pos, s_home);
                if (count <= bestCount) continue;
                if (Kitchen.LetsIn(t, part)) { bestCount = count; best = t; }
                else if (count > shutCount) { shutCount = count; shut = t; }
            }
            // a pot whose list lacks the part is no pot for it, as long as the level has one that takes it
            if (best == null && shut != null && !s_things.Exists(t => (t.Kind == Kind.Vessel || t.Kind == Kind.Bowl) && Kitchen.Does(t, part) && Kitchen.LetsIn(t, part))) best = shut;
            if (best != null && s_ticket >= AheadId && best.Count == 0 && !Spare(best)) best = null;   // a guessed order leaves the last empty pot of a kind to the real ones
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
                if (s.Kind != Spot.Crate || s.Fire || s.Stand.Count == 0 || !Kitchen.Same(s.Gives, part)) continue;
                if (s.Item != null) continue;   // something sits on it: the press would take that instead
                float d = Away(s.Pos, near);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static bool OnCooker(Thing v)
        {
            return v.On != null && v.Cook != null && v.On.Kind == Spot.Cooker && v.On.CookType == v.Cook.GetRequiredStationType();
        }

        private static bool OnMixer(Thing v)
        {
            return v.On != null && v.Mix != null && v.On.Kind == Spot.Mixer;
        }

        /// <summary>Done, still on the heat (or the mixer), and the last moment to take it off has come: the nearest free
        /// bot only just gets there before it burns (over-mixes). Taken off any sooner, it may wait on a counter for nothing.</summary>
        private static bool Late(Thing v)
        {
            return Hurry(v);
        }

        // a pot burns at twice its cooking time, a bowl over-mixes at twice its mixing time (ServerCookingHandler.IsBurning,
        // ServerMixingHandler.IsOverMixed): once done, it is fetched while the nearest free bot still gets there in time
        // (a set point past done is too late where the kitchen's halves are a walkway ride apart)
        private static bool Hurry(Thing v, float more = 0f)   // more: seconds the one who comes needs on top (for a plate)
        {
            bool cook = OnCooker(v);
            float done = cook ? v.Progress : OnMixer(v) ? v.Mixed : 0f;
            if (done < 1f) return false;
            float soon = float.MaxValue;
            foreach (Bot b in Team.Bots)   // one on its way to it: still, or the nearer it comes the less it hurries, and it turns back
                if (b.Job != null && b.Job.Act == Act.Carry && ((b.Job.Item != null && b.Job.Item.Go == v.Go) || (b.Job.To != null && b.Job.To.Item == v.Go && b.Job.Why.StartsWith("gom")))) return true;
            foreach (Bot b in Team.Bots)
                if (b.Ready) soon = Mathf.Min(soon, b.Reach(v.On) + (Kitchen.Held(b.Chef) != null ? 3f : 0f));   // full hands: a put-down first
            return (2f - done) * (cook ? v.Time : MixTime(v)) < soon + more + 7f;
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

        // a cooked pot nobody can take yet comes off the heat before it burns, onto a counter on the side of the bot nearest it
        private static void Cool(Thing v)
        {
            Bot by = null;
            float soon = float.MaxValue;
            foreach (Bot b in Team.Bots) { float r = b.Reach(v.On); if (r < soon) { soon = r; by = b; } }
            Station spot = FreeSlot(Spot.Counter, v.Pos, null, null, by);
            if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = 780f, Why = "nhấc nồi khỏi bếp" });
        }

        // what no ticket wants on a board keeps every chop off it: onto a counter; so does a part that waits there for its plate or pot
        private static void Boards()
        {
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Board || s.Item == null || s.Shut) continue;
                Thing t = Kitchen.ThingOf(s.Item);
                bool claimed = t != null && s_used.Contains(t.Go);
                if (t == null || (claimed && (HasJob(t.Go) || FreeCounters() <= 1))) continue;
                Station to = FreeSlot(Spot.Counter, s.Pos, null, null);
                if (to != null) Add(new Job { Act = Act.Carry, Item = t, From = s, To = to, Prio = Mathf.Max(claimed ? 150f : 25f, s_boardShort - 20f), Why = "dọn thớt" });   // as urgent as the chop that waits for a board
            }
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

        private static void Wash()
        {
            int clean = Kitchen.CleanPlates;
            foreach (Thing d in s_things)
            {
                if (d.Kind != Kind.DirtyStack || d.HeldByHuman || s_used.Contains(d.Go)) continue;
                Station sink = Nearest(Spot.Sink, d.Pos, null);
                if (sink == null) break;
                s_used.Add(d.Go);
                // a ticket that waits for a plate, with none clean to fetch, makes washing worth what that plate is
                Add(new Job { Act = Act.Carry, Item = d, From = d.On, To = sink, Prio = Mathf.Max(clean == 0 ? 520f : clean <= 1 ? 300f : 120f, s_plateShort - 20f), Why = "đem đĩa bẩn" });
            }
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Sink || s.Fire || Kitchen.SinkPlates(s) == 0) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                s_slots.Add(s);
                Add(new Job { Act = Act.Wash, To = s, Prio = Mathf.Max(clean == 0 ? 540f : clean <= 1 ? 320f : 110f, s_plateShort), Why = "rửa đĩa" });
            }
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
                    to = FreeSlot(Spot.Counter, t.Pos, null, null, b) ?? Bump(b);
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
                        to = Nearest(Spot.Sink, t.Pos, null);
                        break;
                    case Kind.Plate:
                        to = t.Count > 0 && t.Node != null && !AnyTicketTakes(t) ? Nearest(Spot.Bin, t.Pos, null) : FreeSlot(Spot.Counter, PassPos(), null, null, b);
                        break;
                    case Kind.Food:
                    case Kind.Raw:
                        if (Menu.Has(t.Node) || Menu.Has(t.ChopsInto)) break;   // made ahead, or a dish still to come uses it: a counter
                        to = Nearest(Spot.Bin, t.Pos, null);
                        why = "bỏ đồ thừa";
                        break;
                }
                if (to != null && b.Reach(to) == float.MaxValue) to = null;   // a cooker or bin cut off (stairs gone): a counter on this side
                if (to == null) to = FreeSlot(Spot.Counter, t.Pos, null, null, b) ?? Bump(b);
                if (to != null) Add(new Job { Act = Act.Carry, Item = t, To = to, Prio = 30f, Why = why });
            }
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

        private static Vector3 PassPos()
        {
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Pass) return s.Pos;
            return Team.Bots.Count > 0 && Team.Bots[0].Chef != null ? Team.Bots[0].Chef.transform.position : Vector3.zero;
        }

        /// <summary>The nearest free station of a kind that a bot can reach and no other job was promised; cookers must fit the vessel.
        /// <paramref name="by"/>: the bot that takes it there, when known; one it reaches comes first.</summary>
        // a free counter this bot walks to, to put down what it holds first
        private static bool CanStash(Bot b)
        {
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && (s.BusyBy == null || Team.IsBot(s.BusyBy.gameObject))
                    && Reachable(s) && b.Reach(s) < float.MaxValue) return true;
            return false;
        }

        private static Station FreeSlot(Spot kind, Vector3 near, Thing vessel, Station not, Bot by = null, Vector3? on = null)
        {
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || !s.Free || s.Shut || s == not || s.Stand.Count == 0) continue;
                bool kept = KeptFor(s, near);   // the thing asked for is already on its way there
                if (s_slots.Contains(s) && !kept) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                if (kind == Spot.Cooker && (vessel == null || vessel.Cook == null || s.CookType != vessel.Cook.GetRequiredStationType())) continue;
                if (!Reachable(s)) continue;   // what is put there would never be fetched
                float d = kept ? -1f : Away(s.Pos, near) + (on != null ? Away(s.Pos, on.Value) : 0f) + (by != null && by.Reach(s) == float.MaxValue ? 1000f : 0f);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != null) s_slots.Add(best);
            return best;
        }

        // a spot something is being carried to, asked for from where that thing is
        private static bool KeptFor(Station s, Vector3 near)
        {
            foreach (KeyValuePair<GameObject, Station> k in s_keep)
                if (k.Value == s && k.Key != null && k.Key.transform.position == near) return true;
            return false;
        }

        private static Station Nearest(Spot kind, Vector3 near, Station not)
        {
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || s.Fire || s == not || s.Stand.Count == 0) continue;
                if (!Reachable(s)) continue;   // a bin behind a walkway no bot crosses: a job there would never be taken
                float d = Away(s.Pos, near) + (s.Shut ? 50f : 0f);   // another one while a player blocks this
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
            if (job.Item != null && job.Item.Flying) return;   // thrown: it lands first
            Station from = job.From != null ? job.From : job.Item != null ? job.Item.On : null;
            if (from != null && from.BusyBy != null && !Team.IsBot(from.BusyBy.gameObject)) { if (Trace) s_why.Append(" | người chơi đứng ở " + from); return; }   // never snatch from in front of a player
            if (job.Item != null && job.Item.HeldBy != null) job.Only = job.Item.HeldBy;
            // carried to a free spot: the one it was already going to, or each plan's nearest turns the bot to and fro
            Station keep;
            if (job.Act == Act.Carry && job.Item != null && job.To != null && job.To.Free && s_keep.TryGetValue(job.Item.Go, out keep) && keep.Kind == job.To.Kind) job.To = keep;
            job.For = s_ticket;
            s_jobs.Add(job);
        }

        // --- who does what ----------------------------------------------------------------------------------

        // what a job's seconds cost in points of Prio, where a place in the order of tickets is worth 45; tuned with probe/sim. 50 is too much
        // for one bot alone (more pots burn) and where rides join the kitchen's parts (the first ticket waits for the far side). Past 5 s a
        // second costs less: the first ticket's only job, a long way off, still comes before the last one's
        private static float Price(float secs)
        {
            return (Team.Bots.Count > 1 && !Nav.InParts ? 50f : 25f) * Mathf.Min(secs, 5f) + 12f * Mathf.Max(0f, secs - 5f);
        }

        private static void Assign()
        {
            var pairs = new List<KeyValuePair<float, KeyValuePair<Bot, Job>>>();
            var early = new HashSet<Job>();
            foreach (Job j in s_jobs) if (Early(j)) early.Add(j);
            foreach (Bot b in Team.Bots)
            {
                if (!b.Ready) continue;
                GameObject held = Kitchen.Held(b.Chef);
                foreach (Job j in s_jobs)
                {
                    if ((j.Only != null && j.Only != b) || Banned(j, b) || early.Contains(j)) continue;
                    if (b.Job != null && b.Job.Act == Act.Catch && j.Prio < b.Job.Prio) continue;   // waiting for a throw that matters more: its thrower's pair gives the catch again, else the bot is let go below
                    float extra = 0f;
                    if (held != null && (j.Item == null || j.Item.Go != held))
                    {
                        if (j.Act != Act.Spray && j.Act != Act.Fire && !Burns(j)) continue;   // hands full: only a fire, a chef waiting in a cannon, or a pot about to burn is worth putting things down for
                        if (j.Act != Act.Fire && !CanStash(b)) continue;   // no free counter it walks to: a bot with free hands goes
                        extra = 3f;
                    }
                    float secs = b.Cost(j);
                    if (secs == float.MaxValue) continue;
                    float score = j.Prio - Price(secs + extra) + (b.Job != null && b.Job.Key == j.Key ? 60f : 0f);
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
            List<KeyValuePair<Bot, Job>> plan = Match(pairs);
            foreach (var p in pairs) plan.Add(p.Value);   // then best first: a thrower whose catcher Match kept busy takes its next job
            foreach (var p in plan)
            {
                Bot b = p.Key;
                Job j = p.Value;
                if (busy.Contains(b) || given.Contains(j)) continue;   // taken as the catcher of an earlier throw
                Bot c = b.Catcher(j);   // a throw to another bot: that one waits to catch it, or (taken by a better job) the throw waits
                if (c != null && (busy.Contains(c) || !c.Ready || Kitchen.Held(c.Chef) != null)) continue;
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
            foreach (Bot b in Team.Bots) if (b.Ready && !busy.Contains(b)) b.Give(null);
        }
    }
}
