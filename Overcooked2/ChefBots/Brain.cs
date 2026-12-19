using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    internal enum Act { Carry, Chop, Wash, Spray }

    /// <summary>One thing for one bot to do: carry an item (or a crate's next item) to a station, work a station, or fight a fire.</summary>
    internal sealed class Job
    {
        internal Act Act;
        internal Thing Item;        // what to carry; null = whatever the crate (From) gives
        internal Station From;      // where to pick it up; null when it is held or on the floor
        internal Station To;        // where to put it, or where to work
        internal Station Stash;     // Spray: where to put down what the bot holds first
        internal Bot Only;          // the item is in this bot's hands
        internal float Prio;
        internal string Why;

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
    internal static class Brain
    {
        internal static Nav Nav;
        private static float s_next, s_navAt = -1f;
        private static int s_stationsGen = -1;
        private static readonly List<Job> s_jobs = new List<Job>();
        private static readonly List<Thing> s_things = new List<Thing>();   // what bots can reach this tick
        private static readonly System.Text.StringBuilder s_why = new System.Text.StringBuilder();   // trace: parts left without a job
        private static readonly HashSet<GameObject> s_used = new HashSet<GameObject>();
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
                try { Think(); }
                catch (Exception error) { Plugin.Fail("Think", error); }
            }
            for (int i = 0; i < Team.Bots.Count; i++)
            {
                try { Team.Bots[i].Tick(); }
                catch (Exception error) { Plugin.Fail("Tick", error); Team.Bots[i].Stop(); }
            }
        }

        /// <summary>A job that failed twice is left alone for a while.</summary>
        internal static void Ban(Job job, float seconds)
        {
            s_banned[job.Key] = Time.time + seconds;
            if (Trace) Plugin.Log.LogInfo("bỏ qua " + job);
        }

        private static bool Banned(Job job)
        {
            float until;
            return s_banned.TryGetValue(job.Key, out until) && until > Time.time;
        }

        // --- the tick ---------------------------------------------------------------------------------------

        private static void Think()
        {
            Kitchen.Refresh();
            if (s_stationsGen != Kitchen.StationsGen) StandCells();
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
            foreach (Bot b in Team.Bots)
            {
                Job j = b.Job;
                if (j == null || j.Act != Act.Carry || j.Item == null || j.To == null || !j.To.Free || j.To.Shut || b.Chef == null) continue;
                GameObject held = Kitchen.Held(b.Chef);
                if (held == null || held != j.Item.Go) continue;   // Unity calls a destroyed item (a fall took it) equal to null
                s_keep[j.Item.Go] = j.To;
                s_slots.Add(j.To);
            }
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
            Serve();
            Ruined();
            for (int i = 0; i < Kitchen.Tickets.Count; i++) Plan(Kitchen.Tickets[i]);
            Boards();
            Rescue();
            Wash();
            Tidy();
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
                        Nav.Near(s.Grid.GetPosFromGridLocation(n), 0f, 0.45f, near);
                        s.Stand.AddRange(near);
                    }
                }
                if (s.Stand.Count == 0) Nav.Beside(Footprint(s.Go), 0.9f, s.Stand);   // off the grid, or wider than a tile
                // nobody stands still on a fast walkway: its other sides, when it has any
                List<int> calm = s.Stand.FindAll(delegate(int c) { return Nav.Drift[c].sqrMagnitude <= 9f; });
                if (calm.Count > 0 && calm.Count < s.Stand.Count) { s.Stand.Clear(); s.Stand.AddRange(calm); }
                StandAll.UnionWith(s.Stand);
            }
        }

        // the station's own solid shape, without what sits on it
        private static Bounds Footprint(GameObject go)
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
        /// worth nothing, their ticket (or the leftmost one) is about to run out, or the round is.</summary>
        private static void Serve()
        {
            var done = new List<KeyValuePair<Thing, Ticket>>();
            foreach (Thing p in s_things)
            {
                if (p.Kind != Kind.Plate || p.Count == 0 || p.Node == null) continue;
                Ticket t = Match(p);
                if (t == null) continue;
                s_served.Add(t);
                s_used.Add(p.Go);
                done.Add(new KeyValuePair<Thing, Ticket>(p, t));
            }
            foreach (KeyValuePair<Thing, Ticket> pt in done)   // ServeNow asks whether the leftmost ticket has a plate: once all are known
            {
                Thing p = pt.Key;
                Ticket t = pt.Value;
                if (p.HeldByHuman || !ServeNow(t)) continue;
                Station pass = Nearest(Spot.Pass, p.Pos, null);
                if (pass == null) continue;
                Add(new Job { Act = Act.Carry, Item = p, From = p.On, To = pass, Prio = 900f + (t.Index == 0 ? 50f : 0f), Why = "giao " + t.Def.name });
            }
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

        private static bool ServeNow(Ticket t)
        {
            if (t.Index == 0) return true;
            TeamMonitor.TeamScoreStats score = Kitchen.Score;
            if (score == null || score.TotalMultiplier == 0) return true;
            if (t.Remaining < 12f || Kitchen.RoundLeft < 25f) return true;
            return Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Remaining < 8f && !s_served.Contains(Kitchen.Tickets[0]);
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

        // --- tickets ----------------------------------------------------------------------------------------

        private static void Plan(Ticket t)
        {
            if (s_served.Contains(t)) return;
            s_ticket = t.Id.m_id;
            float prio = 600f - 45f * t.Index;
            if (t.Remaining < 20f) prio += 40f;
            Thing plate = PickPlate(t);
            AssembledDefinitionNode[] want = Kitchen.Parts(t.Simple);
            List<AssembledDefinitionNode> missing = plate != null ? Kitchen.Missing(want, Kitchen.Contents(plate)) : new List<AssembledDefinitionNode>(want);
            if (plate == null) FetchPlate(t, prio - 120f);
            else if (plate.HeldBy != null)
            {
                Station spot;   // the counter it already goes to (FreeSlot would hold a second one for nothing)
                if (!s_keep.TryGetValue(plate.Go, out spot) || spot.Kind != Spot.Counter) spot = FreeSlot(Spot.Counter, PassPos(), null, null);   // not a bin a plate nobody wanted was going to
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio + 30f, Why = "đặt đĩa " + t.Def.name });
            }
            else if (plate.Loose)
            {
                Station spot = FreeSlot(Spot.Counter, plate.Pos, null, null);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio, Why = "nhặt đĩa" });
            }
            foreach (AssembledDefinitionNode part in missing) Provide(part, plate, prio, t.Def.name, 0);
        }

        private static Thing PickPlate(Ticket t)
        {
            Thing best = null;
            float bestScore = float.MinValue;
            Vector3 pass = PassPos();
            GameObject was;
            s_plateWas.TryGetValue(t.Id.m_id, out was);
            foreach (Thing p in s_things)
            {
                // a part-made dish in a player's hands stays the ticket's plate: bots make the rest and wait for it
                if (p.Kind != Kind.Plate || (p.HeldByHuman && p.Count == 0) || s_used.Contains(p.Go) || !Kitchen.PlateFor(p, t)) continue;
                float score;
                if (p.Count > 0)
                {
                    if (p.Node == null || !Kitchen.CanBecome(p.Node, t.Simple, true)) continue;
                    score = 100f + 10f * p.Count;
                }
                else score = 50f;
                if (p.Loose) score -= 30f;
                if (p.On != null && p.On.Kind != Spot.Counter) score -= 10f;
                score -= 2f * Flat(p.Pos, pass);
                if (p.Go == was) score += 60f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best != null) { s_used.Add(best.Go); s_plateNow[t.Id.m_id] = best.Go; }
            return best;
        }

        // a plate off a clean stack (the stack itself stays: a press takes its top plate)
        private static void FetchPlate(Ticket t, float prio)
        {
            Vector3 pass = PassPos();
            Station from = null;
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                ServerCleanPlateStack stack = Kitchen.CleanStackOn(s);
                if (stack == null || stack.GetSize() == 0 || stack.GetPlatingStep() != t.Def.m_platingStep || s.Fire || s.Shut || s.Stand.Count == 0) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                float d = Away(s.Pos, pass);
                if (d < best) { best = d; from = s; }
            }
            if (from == null) return;
            Station spot = FreeSlot(Spot.Counter, pass, null, null);
            if (spot != null) Add(new Job { Act = Act.Carry, From = from, To = spot, Prio = prio, Why = "lấy đĩa " + t.Def.name });
        }

        /// <summary>The next step toward one missing part of a container (a plate, pot or bowl), from its most advanced source.</summary>
        private static void Provide(AssembledDefinitionNode part, Thing into, float prio, string why, int depth)
        {
            if (depth > 3) return;
            Station dest = into != null && into.On != null && !into.Loose && into.HeldBy == null && !into.HeldByHuman ? into.On : null;

            Thing ready = Ready(part);
            if (ready != null)
            {
                s_used.Add(ready.Go);
                if (ready.HeldByHuman) { Why("người chơi cầm", part); return; }
                bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
                bool takes = dest != null && (into.Kind != Kind.Plate || Kitchen.PlateTakes(into, ready.Go));
                if (takes)
                {
                    float urgent = pot && (ready.Progress > 1.3f || Hurry(ready)) ? 100f : 0f;
                    Add(new Job { Act = Act.Carry, Item = ready, From = ready.On, To = dest, Prio = prio + (pot ? 120f : 80f) + urgent, Why = why });
                }
                else if (pot && Late(ready, 1.45f)) Cool(ready);
                else Why("có sẵn, chờ chỗ cho", part);
                return;
            }

            if (part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode)
            {
                Thing v = Maker(part);
                if (v == null) { Why("không có nồi cho", part); return; }
                s_used.Add(v.Go);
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
                if (children.Count == 0)
                {
                    if (!hot)
                    {
                        Station heat = mixing ? FreeSlot(Spot.Mixer, v.Pos, null, null) : FreeSlot(Spot.Cooker, v.Pos, v, null);
                        if (heat != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = heat, Prio = prio + 70f, Why = (mixing ? "trộn " : "nấu ") + why });
                    }
                    if (Late(v, 1.35f)) Cool(v);   // its next station is busy: off the mixer before it over-mixes
                    return;
                }
                if (Late(v, 1.35f)) Cool(v);   // parts still to come: off the heat before it burns
                if (v.Loose || v.HeldBy != null)
                {
                    // a bowl mixed enough already waits for the rest on a counter: on the mixer it would over-mix
                    Station spot = !mixing ? FreeSlot(Spot.Cooker, v.Pos, v, null) : v.Mixed < 1f ? FreeSlot(Spot.Mixer, v.Pos, null, null) : null;
                    if (spot == null) spot = FreeSlot(Spot.Counter, v.Pos, null, null);
                    if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = prio + 40f, Why = "đặt nồi " + why });
                }
                foreach (AssembledDefinitionNode child in children) Provide(child, v, prio + 30f, why, depth + 1);
                return;
            }

            Thing raw = Choppable(part);
            if (raw != null)
            {
                s_used.Add(raw.Go);
                if (raw.HeldByHuman) return;
                if (raw.On != null && raw.On.Kind == Spot.Board)
                {
                    if (raw.On.BusyBy != null && !Team.IsBot(raw.On.BusyBy.gameObject)) return;   // a player chops it
                    s_slots.Add(raw.On);
                    Add(new Job { Act = Act.Chop, Item = raw, To = raw.On, Prio = prio + 40f, Why = "thái " + why });
                    return;
                }
                Station board = FreeSlot(Spot.Board, raw.Pos, null, null);
                if (board != null) Add(new Job { Act = Act.Carry, Item = raw, From = raw.On, To = board, Prio = prio + 20f, Why = "mang đi thái " + why });
                return;
            }

            Station crate = CrateFor(part, dest != null ? dest.Pos : PassPos());
            if (crate == null) { Why("không có thùng cho", part); return; }
            if (crate.GivesChop)
            {
                Station board = FreeSlot(Spot.Board, crate.Pos, null, null);
                if (board != null) Add(new Job { Act = Act.Carry, From = crate, To = board, Prio = prio, Why = "lấy để thái " + why });
                return;
            }
            if (dest == null) { Why("chưa có chỗ đặt", part); return; }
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

        private static Thing Ready(AssembledDefinitionNode part)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Node == null || s_used.Contains(t.Go) || t.Ruined) continue;
                if (t.Kind != Kind.Food && t.Kind != Kind.Raw && t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) continue;
                bool pot = t.Kind == Kind.Vessel || t.Kind == Kind.Bowl;
                if (pot != (part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode)) continue;   // a raw pot reads as its contents
                if (!Kitchen.Same(t.Node, part)) continue;
                if (best == null || Better(t, best)) best = t;
            }
            return best;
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
            Thing best = null;
            int bestCount = -1;
            foreach (Thing t in s_things)
            {
                if ((t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) || s_used.Contains(t.Go)) continue;
                if (t.HeldByHuman && t.Count == 0) continue;   // an empty one in a player's hands is the player's (as PickPlate)
                uint owner;
                if (s_potWas.TryGetValue(t.Go, out owner) && owner != s_ticket) continue;   // another ticket's pot last tick: recipes nest, and claims would swap
                if (!Kitchen.CanMake(t, part)) continue;
                // a tin that has started to bake takes nothing more: only a part its contents already make may claim it
                if (t.Mix != null && t.Progress > 0f && Kitchen.Missing(Slots(t, part), Kitchen.Contents(t)).Count > 0) continue;
                int count = t.Count * 10 + Rank(t);
                if (count > bestCount) { bestCount = count; best = t; }
            }
            if (best != null) s_potNow[best.Go] = s_ticket;
            return best;
        }

        private static Thing Choppable(AssembledDefinitionNode part)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Raw || s_used.Contains(t.Go) || !Kitchen.Same(t.ChopsInto, part)) continue;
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

        /// <summary>Done and still on the heat (or the mixer) past this many times its cooking (mixing) time, or with
        /// the nearest free bot only just in time.</summary>
        private static bool Late(Thing v, float past)
        {
            return (OnCooker(v) && (v.Progress > past || Hurry(v))) || (OnMixer(v) && v.Mixed > past);
        }

        // a pot burns at twice its cooking time: once cooked, it is fetched while the nearest free bot still gets there
        // in time (a set point past cooked is too late where the kitchen's halves are a walkway ride apart)
        private static bool Hurry(Thing v)
        {
            if (!OnCooker(v) || v.Progress < 1f) return false;
            float soon = float.MaxValue;
            foreach (Bot b in Team.Bots)
                if (b.Ready && Kitchen.Held(b.Chef) == null) soon = Mathf.Min(soon, b.Reach(v.On));
            return (2f - v.Progress) * v.Time < soon + 5f;
        }

        // a cooked pot nobody can take yet comes off the heat before it burns
        private static void Cool(Thing v)
        {
            Station spot = FreeSlot(Spot.Counter, v.Pos, null, null);
            if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = 780f, Why = "nhấc nồi khỏi bếp" });
        }

        // what no ticket wants on a board keeps every chop off it: onto a counter
        private static void Boards()
        {
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Board || s.Item == null || s.Shut) continue;
                Thing t = Kitchen.ThingOf(s.Item);
                if (t == null || s_used.Contains(t.Go)) continue;
                Station to = FreeSlot(Spot.Counter, s.Pos, null, null);
                if (to != null) Add(new Job { Act = Act.Carry, Item = t, From = s, To = to, Prio = 25f, Why = "dọn thớt" });
            }
        }

        private static void Rescue()
        {
            foreach (Thing v in s_things)
                if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && !v.Ruined && !s_used.Contains(v.Go) && !v.HeldByHuman && Late(v, 1.35f))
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
                Add(new Job { Act = Act.Carry, Item = d, From = d.On, To = sink, Prio = clean == 0 ? 520f : clean <= 1 ? 300f : 120f, Why = "đem đĩa bẩn" });
            }
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Sink || s.Fire || Kitchen.SinkPlates(s) == 0) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                s_slots.Add(s);
                Add(new Job { Act = Act.Wash, To = s, Prio = clean == 0 ? 540f : clean <= 1 ? 320f : 110f, Why = "rửa đĩa" });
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
                foreach (Job j in s_jobs) if (j.Item != null && j.Item.Go == held && b.Cost(j) < float.MaxValue) { has = true; break; }
                if (has) continue;
                Thing t = Kitchen.ThingOf(held);
                if (t == null) continue;
                Station to = null;
                string why = "cất";
                if (s_used.Contains(held) && t.Kind != Kind.Vessel && !t.Ruined)
                {
                    to = FreeSlot(Spot.Counter, t.Pos, null, null);
                    if (to != null) Add(new Job { Act = Act.Carry, Item = t, To = to, Prio = 30f, Why = "đặt xuống" });
                    continue;
                }
                switch (t.Kind)
                {
                    case Kind.Vessel:
                    case Kind.Bowl:
                        if (t.Ruined) to = Nearest(Spot.Bin, t.Pos, null);
                        else if (t.Count == 0 && t.Mix == null) to = FreeSlot(Spot.Cooker, t.Pos, t, null);   // an empty bowl waits on a counter: on a mixer it never mixes, and blocks it
                        break;
                    case Kind.DirtyStack:
                        to = Nearest(Spot.Sink, t.Pos, null);
                        break;
                    case Kind.Plate:
                        to = t.Count > 0 && t.Node != null && !AnyTicketTakes(t) ? Nearest(Spot.Bin, t.Pos, null) : FreeSlot(Spot.Counter, PassPos(), null, null);
                        break;
                    case Kind.Food:
                    case Kind.Raw:
                        to = Nearest(Spot.Bin, t.Pos, null);
                        why = "bỏ đồ thừa";
                        break;
                }
                if (to != null && b.Reach(to) == float.MaxValue) to = null;   // a cooker or bin cut off (stairs gone): a counter on this side
                if (to == null) to = FreeSlot(Spot.Counter, t.Pos, null, null);
                if (to != null) Add(new Job { Act = Act.Carry, Item = t, To = to, Prio = 30f, Why = why });
            }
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

        /// <summary>The nearest free station of a kind that a bot can reach and no other job was promised; cookers must fit the vessel.</summary>
        private static Station FreeSlot(Spot kind, Vector3 near, Thing vessel, Station not)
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
                float d = kept ? -1f : Away(s.Pos, near);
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
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static bool Reachable(Station s)
        {
            foreach (Bot b in Team.Bots)
                if (b.Reach(s) < float.MaxValue) return true;
            return false;
        }

        // a station on another floor is the long way round, by stairs that may be gone: one on this floor first
        private static float Away(Vector3 a, Vector3 b)
        {
            return Flat(a, b) + (Nav.LevelOf(a.y) != Nav.LevelOf(b.y) ? 30f : 0f);
        }

        internal static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static void Add(Job job)
        {
            if (Banned(job)) { if (Trace) s_why.Append(" | cấm " + job); return; }
            Station from = job.From != null ? job.From : job.Item != null ? job.Item.On : null;
            if (from != null && from.BusyBy != null && !Team.IsBot(from.BusyBy.gameObject)) { if (Trace) s_why.Append(" | người chơi đứng ở " + from); return; }   // never snatch from in front of a player
            if (job.Item != null && job.Item.HeldBy != null) job.Only = job.Item.HeldBy;
            // carried to a free spot: the one it was already going to, or each plan's nearest turns the bot to and fro
            Station keep;
            if (job.Act == Act.Carry && job.Item != null && job.To != null && job.To.Free && s_keep.TryGetValue(job.Item.Go, out keep) && keep.Kind == job.To.Kind) job.To = keep;
            s_jobs.Add(job);
        }

        // --- who does what ----------------------------------------------------------------------------------

        private static void Assign()
        {
            var pairs = new List<KeyValuePair<float, KeyValuePair<Bot, Job>>>();
            foreach (Bot b in Team.Bots)
            {
                if (!b.Ready) continue;
                GameObject held = Kitchen.Held(b.Chef);
                foreach (Job j in s_jobs)
                {
                    if (j.Only != null && j.Only != b) continue;
                    float extra = 0f;
                    if (held != null && (j.Item == null || j.Item.Go != held))
                    {
                        if (j.Act != Act.Spray) continue;          // hands full: only a fire is worth putting things down for
                        extra = 3f;
                    }
                    float secs = b.Cost(j);
                    if (secs == float.MaxValue) continue;
                    float score = j.Prio - 12f * (secs + extra) + (b.Job != null && b.Job.Key == j.Key ? 60f : 0f);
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
                        line.Append(" | " + j + " " + (secs == float.MaxValue ? "∞" : secs.ToString("F1") + "s"));
                    }
                    Plugin.Log.LogInfo(line.ToString());
                }
                if (s_why.Length > 0) Plugin.Log.LogInfo("chưa làm:" + s_why);
            }
            pairs.Sort(delegate (KeyValuePair<float, KeyValuePair<Bot, Job>> x, KeyValuePair<float, KeyValuePair<Bot, Job>> y) { return y.Key.CompareTo(x.Key); });
            var busy = new HashSet<Bot>();
            var taken = new HashSet<Job>();
            foreach (var p in pairs)
            {
                Bot b = p.Value.Key;
                Job j = p.Value.Value;
                if (busy.Contains(b) || taken.Contains(j)) continue;
                busy.Add(b);
                taken.Add(j);
                GameObject held = Kitchen.Held(b.Chef);
                if (j.Act == Act.Spray && held != null && held != j.Item.Go && j.Stash == null)
                    j.Stash = FreeSlot(Spot.Counter, b.Chef.transform.position, null, null);
                b.Give(j);
            }
            foreach (Bot b in Team.Bots) if (b.Ready && !busy.Contains(b)) b.Give(null);
        }
    }
}
