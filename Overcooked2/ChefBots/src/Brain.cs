using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    internal enum Act { Carry, Chop, Wash, Spray, Catch, Pilot, Press, Fire, Drop, Go }

    /// <summary>One thing for one bot to do: carry an item (or a crate's next item) to a station, work a station, or fight a fire.</summary>
    internal sealed class Job
    {
        internal Act Act;
        internal Thing Item;        // what to carry; null = whatever the crate (From) gives
        internal Station From;      // where to pick it up; null when it is held or on the floor
        internal Station To;        // where to put it, or where to work
        internal Station Stash;     // Spray, or a pot about to burn: where to put down what the bot holds first
        internal Bot Only;          // the item is in this bot's hands
        internal Vector3 Aim;       // Pilot: where the floor goes (its offset from where it started); To is its terminal. Or the burner the big pot To is pushed to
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
            s_stood.Clear();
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
            s_stood.Clear();   // stations with the old grid's cells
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
            Reel.Run();
            Nav.Belts();
            if (Nav.Stale && !Team.Bots.Exists(b => b.Steers))   // one at a floor's controls lets go first
            {
                for (int i = 0; i < Team.Bots.Count; i++) Team.Bots[i].Stop();
                LevelLoaded();
                return;
            }
            Nav.Roll(Turning ? 300 : 150);
            if (Time.time >= s_next)
            {
                s_next = Time.time + 0.2f;
                s_thought = Time.time;
                try { Think(); }
                catch (Exception error) { Plugin.Fail("Think", error); }
            }
            for (int i = 0; i < Team.Bots.Count; i++)
            {
                try { Team.Bots[i].Tick(); Team.Bots[i].Dodge(); }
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
            Reel.Refresh();
            Blocks();
            StandCells();
            Packs();
            Across();
            Foresee();
            Nav.Taken();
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
            if (s_shiftersOf != Nav) Shifters();   // before Shut asks for them: the last kitchen's buttons have cells this one hasn't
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
            s_rounds.Clear();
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
                if (to == null || !to.Free || to.Shut || (s_along && to.Kind == Spot.Counter && !b.Throws(j) && b.Reach(to) >= Near)) continue;   // a counter that has gone off with its floor: another one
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
            Coal();
            Boards();
            Handovers();
            Pots();
            Rescue();
            Wash();
            Ferry();
            Along();
            Unjam();
            Tidy();
            Pilot();
            Haul();
            Shift();
            Posts();
            Assign();
        }

        // a player standing in front of every spot of a station shuts it for now: what is on it is out of reach, so plan without it
        private static void Shut()
        {
            int gone = 0;
            for (int k = 0; s_helms.Count > 0 && k < Nav.DeckCount; k++) if (Nav.Steering(k)) s_lost.Clear();   // under way: who gets where is known again once it lies
            if (Kitchen.Humans.Count > 0) { Nav.Regions(); Nav.Suppose(0, -1); }   // for Gone
            s_button = s_shifters.Exists(b => !Gone(b, Nav.Sunk(b.Deck) ? 5f : 15f));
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
                if (Lost(s) && !Afar(s) && !Elsewhere(s)) { s.Shut = true; gone++; }   // out of the game: nothing is planned on it
            }
            if (gone != s_gone) { s_gone = gone; s_homes.Clear(); }   // a dish's place may have gone with it
            s_things.Clear();
            foreach (Thing t in Kitchen.Things)
            {
                if (t.On == null || (!t.On.Shut && (!Lost(t.On) || Afar(t.On) || (t.Kind == Kind.DirtyStack && Elsewhere(t.On))))) s_things.Add(t);   // no other plates come for those behind a gate: worth a press
                if (t.On != null && t.Kind == Kind.Vessel) s_stood[t.Go] = t.On;
            }
        }

        private static readonly Dictionary<GameObject, Station> s_stood = new Dictionary<GameObject, Station>();   // where each pot stands, or was lifted from

        private static readonly Dictionary<GameObject, float> s_lost = new Dictionary<GameObject, float>();   // since when no chef gets there; by the object: stations are made anew when the cells are laid out again
        private static int s_gone;

        // the way there is gone (a bridge that went) and no floor is known to come: a basket left there is out of the game, another one cooks
        private static bool Lost(Station s)
        {
            if ((s.Kind == Spot.Conveyor && !Ends(s)) || s.Stops.Count > 0) { s_lost.Remove(s.Go); return false; }
            bool rides = s.Deck >= 0 || s.Clock >= 0;   // rafts stay away for up to 30 s, 15 of them read ahead
            // shortcut: one that goes round through a kill volume and stays away over 20 s is given up each time, remember that it came back when such a kitchen shows up
            return Gone(s, rides && !Nav.Sunk(s.Deck) ? 15f : 5f) && !(rides && (Nav.MovesIn(s.Clock) < float.MaxValue || Afar(s) || Elsewhere(s)));
        }

        // no chef gets there, nor will by a floor that is read to come, for so long
        private static bool Gone(Station s, float secs)
        {
            float since;
            if (Team.Bots.Exists(b => b.Reach(s) < float.MaxValue) || Kitchen.Humans.Exists(h => Nav.Joins(Nav.NearestOpen(h.transform.position), s.Stand))) { s_lost.Remove(s.Go); return false; }
            if (!s_lost.TryGetValue(s.Go, out since)) s_lost[s.Go] = since = Time.time;
            return Time.time - since > secs;
        }

        /// <summary>Every station's stand cells: where an idle bot shouldn't wait.</summary>
        internal static readonly HashSet<int> StandAll = new HashSet<int>();

        private static void StandCells()
        {
            bool all = s_stationsGen != Kitchen.StationsGen;
            List<KeyValuePair<Vector3, float>> stirred = Kitchen.Stirred;
            if (!all && stirred.Count == 0) return;
            s_stationsGen = Kitchen.StationsGen;
            s_at.Clear();
            StandAll.Clear();
            foreach (Station s in Kitchen.Stations)
            {
                // else only what moved, and now and then what is beside a place something moved from or to
                if (!all && s.StoodAt > 0f && (Time.time < s.StoodAt + 0.4f || !stirred.Exists(p => Flat(p.Key, s.Pos) < 2.5f))) { StandAll.UnionWith(s.Stand); continue; }
                s.StoodAt = Time.time;
                s.Stand.Clear();
                s.Over = 0;
                s.Quay.Clear();
                if (s.Block != null) Berthed(s, Vector3.zero, s.Stand);
                else if (s.OnGrid) Sides(s, s.Cell, s.Stand);
                if (s.Kind == Spot.Pass && s.OnGrid && s.Stand.Count == 0)
                {
                    // a community script gives a pass every tile its box touches, those before it too, and the game finds nothing for a chef on one of them: the
                    // spots past them. No counter stops him there: he must still have it as target half a metre on, as far as he runs while he turns
                    Nav.Beside(Footprint(s.Go), 2.1f, s.Stand, s.Deck);
                    s.Stand.RemoveAll(c => { Vector3 p = Nav.Pos(c), at = p + (s.Pos - p) * (0.5f / Flat(s.Pos, p)); return !Kitchen.Aims(Team.Bots[0].Chef, p, s) || !Kitchen.Aims(Team.Bots[0].Chef, at, s); });
                }
                if (s.Stand.Count == 0 && s.Block == null) Nav.Beside(s.Pot != null ? new Bounds(s.Pos, new Vector3(2.6f, 0f, 2.6f)) : Footprint(s.Go), 0.9f, s.Stand, s.Deck);   // off the grid, or wider than a tile (the big pot: two each way)
                if (s.Pot != null)   // the game gives a chef the counter beside it when that one's own spot is nearer to what it looks at: the pot's is in a corner
                {
                    Vector3 own = s.Go.transform.position;
                    s.Stand.RemoveAll(c => { Vector3 p = Nav.Pos(c), at = p + (own - p) * (0.5f / Flat(own, p)); return Kitchen.Stations.Exists(o => o.OnGrid && Flat(o.Pos, p) < 1.9f && Flat(o.Pos, at) < Flat(own, at)); });
                }
                else if (!s.OnGrid) Keep(s.Stand, c => Kitchen.Aims(Team.Bots[0].Chef, Nav.Pos(c), s));   // behind a pass that stands free, what is beside it is nearer
                Good(s.Stand, s.Pos, s.Go.transform.position.y);
                StandAll.UnionWith(s.Stand);
            }
            stirred.RemoveAll(p => p.Value < Time.time);
            if (all) Nav.Closets();
        }

        // and its spots on other floors that lie beside it for now: a raft at the quay, a lift at a ledge
        private static readonly List<int> s_over = new List<int>();

        private static void Across()
        {
            if (!Nav.Carries) return;
            bool moors = Nav.Moors;
            foreach (Station s in Kitchen.Stations)
            {
                s_over.Clear();
                if (s.OnGrid) Sides(s, s.Cell, s_over, true);
                else if (moors && s.Deck < 0) Nav.Moored(Footprint(s.Go), s_over);
                bool same = s_over.Count == s.Quay.Count;
                for (int i = 0; same && i < s_over.Count; i++) same = s.Quay[i] == s_over[i];
                if (same) continue;
                s.Quay.Clear();
                s.Quay.AddRange(s_over);
                if (s.Kind != Spot.Switch) s_over.RemoveAll(c => !Kitchen.Aims(Team.Bots[0].Chef, Nav.Pos(c), s));   // over a rail, past a corner: by the game's own scan
                if (Trace && s.Overs == 0 && s_over.Count > 0) Plugin.Log.LogInfo("trạm " + s + " ở " + s.Pos.ToString("F1") + ": thêm " + s_over.Count + " chỗ đứng trên sàn cạnh nó lúc " + Time.time.ToString("F0"));
                s.Stand.RemoveRange(s.Stand.Count - s.Over, s.Over);
                s.Stand.AddRange(s_over);
                s.Over = s_over.Count;
                s.Overs++;
                StandAll.UnionWith(s_over);
            }
        }

        // the open cells of the free tiles round a tile
        private static void Sides(Station s, GridIndex tile, List<int> into, bool over = false, float then = 0f)
        {
            var near = new List<int>();
            for (int k = 0; k < 4; k++)
            {
                GridIndex n = new GridIndex(tile.X + (k == 0 ? 1 : k == 1 ? -1 : 0), tile.Y, tile.Z + (k == 2 ? 1 : k == 3 ? -1 : 0));
                GameObject occ = s.Grid.GetGridOccupant(n);
                if (then == 0f && occ != null && !occ.CompareTag("Hazard") && !occ.CompareTag("Travelator") && !occ.CompareTag("MovingPlatform")) continue;
                near.Clear();
                if (over) Nav.Over(s.Grid.GetPosFromGridLocation(n), s.Deck, near); else Nav.Near(s.Grid.GetPosFromGridLocation(n), 0f, 0.45f, near, s.Deck, then);
                into.AddRange(near);
            }
        }

        private static void Good(List<int> cells, Vector3 at, float own)
        {
            cells.RemoveAll(c => { float y = Nav.Pos(c).y; return Mathf.Min(Mathf.Abs(y - at.y), Mathf.Abs(y - own)) > 0.9f; });   // sunk under the floor's edge, or lifted away
            Keep(cells, c => Nav.Drift[c].sqrMagnitude <= 9f);   // nobody stands still on a fast walkway: its other sides, when it has any
            Keep(cells, c => !Lilies.On(c));   // nor on a lily pad, which sinks under a chef who stays
            Keep(cells, c => Mathf.Abs(Nav.Pos(c).y - at.y) < 0.65f);   // nor below the edge of the floor it stands on: the game finds nothing up there
        }

        // the good cells only, when there are any
        internal static void Keep(List<int> cells, Predicate<int> good)
        {
            if (cells.Exists(good)) cells.RemoveAll(c => !good(c));
        }

        // the station's own solid shape, without what (in a cannon: who) sits on it
        internal static Bounds Footprint(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled || c.GetComponentInParent<ServerCarryableItem>() != null || c.GetComponentInParent<PlayerControls>() != null) continue;
                if (any) b.Encapsulate(c.bounds); else { b = c.bounds; any = true; }
            }
            if (!any && go.GetComponent<AttachStation>() != null) b.size = new Vector3(1.2f, 0f, 1.2f);   // half a sink: what is solid belongs to both halves, so its tile. As a point no raft found a place beside it, and no plate was washed (story 5-3)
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
                if (!Doable(put)) SendOver(put, "đưa bình chữa cháy sang");
            }
        }

        // what the jet is for lies on the other side: a bot there gets the extinguisher or water gun over a counter. shortcut: for each stack of plates anew; let two gather first
        // where it travels longer than it washes
        private static void SendOver(Job put, string why)
        {
            Vector3 at;
            Bot there = Team.Bots.Find(b => b.SprayAt(put, out at));
            Station to = null;   // the one it is on its way to already, or two counters take turns
            if (there != null && (!s_keep.TryGetValue(put.Item.Go, out to) || there.Reach(to) == float.MaxValue))
                to = FreeSlot(Spot.Counter, there.Chef.transform.position, null, null, there) ?? FreeSlot(Spot.Board, there.Chef.transform.position, null, null, there);
            if (to != null && there.Reach(to) < float.MaxValue) s_jobs.Add(new Job { Act = Act.Carry, Item = put.Item, From = put.Item.On, To = to, Prio = put.Prio, Why = why });
        }

        private static Job Rinse(Thing gun, Thing dirty)
        {
            return new Job { Act = Act.Spray, Item = gun, From = gun.On, To = dirty.On, Only = gun.HeldBy, Prio = WashWorth(), Why = "rửa đĩa bằng súng nước" };
        }

        // an extinguisher in this hall, or for dirty plates a water gun: the one a bot holds, if any. here: only one that some bot gets to them with
        private static Thing Sprayer(int hall, Thing dirty, bool here = false)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Extinguisher || t.HeldByHuman || s_used.Contains(t.Go) || !Inside(t, hall) || (dirty != null && (!Kitchen.CanWash(t, dirty) || (here && !Doable(Rinse(t, dirty)))))) continue;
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
                Station pass = PassFor(p);
                if (pass == null) continue;
                var job = new Job { Act = Act.Carry, Item = p, From = p.On, To = pass, Prio = 900f + (t.Index == 0 ? 50f : 0f), Why = "giao " + t.Def.name };
                if (t.Index == 0) lead = s_along && !p.HeldByHuman && !Team.Bots.Exists(b => b.Cost(job) < 15f) ? 30f : Eta(job);   // no bot, free or not, gets it there before floors meet again
                if (!p.HeldByHuman) done.Add(new KeyValuePair<Job, Ticket>(job, t));
            }
            foreach (KeyValuePair<Job, Ticket> jt in done)   // ServeNow asks whether the leftmost ticket has a plate: once all are known
                if (ServeNow(jt.Value, jt.Key, lead)) Add(jt.Key);
                else if (Passing(jt.Key.Item) || (s_along && !Team.Bots.Exists(b => b.Cost(jt.Key) < float.MaxValue))) ToPass(jt.Key.Item, 900f, "đón món " + jt.Value.Def.name);   // on a belt, or across a gap that closes only now and then: to the pass's side already
                else if (s_shifters.Count > 0 && !Doable(jt.Key)) { jt.Key.Prio = 500f; Add(jt.Key); }   // a press or two away: on, till a chef could serve it from there
        }

        // of several passes the one a bot has the dish at soonest: where floors part and meet, the nearest as last measured may be one that nobody gets it to
        private static Station PassFor(Thing p)
        {
            Station best = null;
            float least = float.MaxValue;
            int side = Side(p.Pos);
            foreach (Station s in Kitchen.Stations)
            {
                if (!s_along || s.Kind != Spot.Pass || s.Fire || s.Shut || !Inside(s, side)) continue;
                var job = new Job { Act = Act.Carry, Item = p, From = p.On, To = s };
                foreach (Bot b in Team.Bots)
                {
                    float secs = p.HeldBy == null || p.HeldBy == b ? b.Cost(job) : float.MaxValue;
                    if (secs < least) { least = secs; best = s; }
                }
            }
            return best ?? Nearest(Spot.Pass, p.Pos, null);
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
            return !p.HeldByHuman && s_plateWas.TryGetValue(t.Id.m_id, out was) && was == PlateKey(p) && Kitchen.CanBecome(p.Node, t.Simple, true)
                && (p.HeldBy == null || CanStash(p.HeldBy)) && Kitchen.RoundLeft > 15f && !(t.Index == 0 && LeadStuck());
        }

        private static bool ServeNow(Ticket t, Job job, float lead)
        {
            if (t.Index == 0 || s_row) return true;   // in a row a dish that waits holds up a board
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
            if (lead < 0f && ((Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Id.m_id == s_leadOut) || (waited > NoLeadWait && LeadStuck()))) return true;   // a leftmost ticket stuck with no plate holds up no other
            if (lead < 0f && Kitchen.Tickets.Count > 0 && Kitchen.Tickets[0].Id.m_id == s_leadId && Time.time - s_leadPlateAt > 1f && !PlatesComing(false)) return true;   // every plate where it is made has food on it: the leftmost ticket gets one only once a dish goes out. Clean ones in another hall don't help it (four chefs stood still for 20 s)
            if (lead >= 0f && s_along && Team.Bots.Exists(b => b.Cost(job) < Near && b.Closes(job.To) < lead)) return true;   // floors part before the leftmost dish gets to the pass: this one would wait for the next meeting
            if (lead >= 8f && s_along && s_served.Count > (lead >= 30f ? 1 : 2) && Kitchen.Tickets.Count - s_served.Count < Team.Bots.Count) return true;   // it went off with its counter, and the chefs run out of orders to make: the combo is worth less than the wait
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
            Thing item = big ? s_things.Find(t => t.Kind == Kind.Ladle && t.Count == 0 && !t.HeldByHuman && !s_used.Contains(t.Go) && Inside(t, HallAt(v.On.Pos)) && Doable(new Job { Act = Act.Carry, Item = t, From = t.On, To = v.On })) : v;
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

        private static uint s_leadOut;   // the leftmost ticket, while no plate can bring it to the pass

        private static void Plan(Ticket t, int rank)
        {
            if (s_served.Contains(t)) return;
            Adopt(t);
            bool lost = Unservable(t);
            if (t.Index == 0) s_leadOut = lost ? t.Id.m_id : 0;
            string no = lost ? "không đĩa nào tới được quầy cho " : !Enter(t.Id.m_id, t.Simple) ? "chỉ khu không có máy làm được " : null;
            if (no != null) { if (Trace) s_why.Append(" | " + no + t.Def.name); if (t.Index == 0) { LeadWork(t, s_jobs.Count); s_leadPlateAt = Time.time; } return; }   // rafts apart (Rafts.cs), or a hall without bots (Halls.cs); a stuck leftmost ticket lets later dishes go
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
            s_plateAt = plate == null ? CleanStack(t, s_along ? PlateNear(t) : s_home) : plate.On;
            if (t.Index == 0 && (plate != null || s_plateAt != null || t.Id.m_id != s_leadId || Kitchen.Things.Exists(p => p.Kind == Kind.Plate && (p.HeldByHuman || (p.On != null && (p.On.Shut || p.On.BusyBy != null) && !Lost(p.On)))
                && Inside(p, s_in) && Kitchen.PlateFor(p, t) && Kitchen.CanBecome(p.Node, t.Simple, true)))) s_leadPlateAt = Time.time;   // one in a player's hands, or that a player stands before, too
            AssembledDefinitionNode[] want = Kitchen.Parts(t.Simple);
            List<AssembledDefinitionNode> missing = plate != null ? Kitchen.Missing(want, Kitchen.Contents(plate)) : new List<AssembledDefinitionNode>(want);
            Settle(plate, missing);
            s_farPot = null;
            s_farDue = 0f;
            Station lies = !Belted() ? null : plate != null ? plate.On : s_plateAt;
            s_fillsHere = lies != null && missing.Count > 0 && missing.TrueForAll(p =>
            {
                Thing r = Ready(p, plate);
                return r != null && r.Kind == Kind.Vessel && (r.HeldBy != null ? r.HeldBy.Reach(lies) < float.MaxValue   // or it would be laid down as soon as it is in hand
                    : r.On != null && r.On.Kind != Spot.Conveyor && Team.Bots.Exists(b => b.Reach(r.On) < float.MaxValue && b.Reach(lies) < float.MaxValue));
            }) ? lies : null;
            foreach (AssembledDefinitionNode part in missing) Provide(part, plate, prio, t.Def.name, 0);
            // done in another hall's pot: the plate goes over for it once it has the rest (Ferry.Over)
            int hall = plate != null ? HallAt(plate.Holder != null ? plate.Holder.transform.position : plate.Pos) : s_plateAt != null ? HallAt(s_plateAt.Pos) : NoHall;
            int over = s_parts.FindAll(k => k.Key == s_ticket && k.Value.Kind == Kind.Vessel && !Inside(k.Value, hall) && missing.Exists(p => Kitchen.Same(k.Value.Node, p))).Count;
            bool round = Collect(t, plate, prio, s_pots.Count + over == missing.FindAll(p => !Saucy(p)).Count, over > 0);   // a sauce comes last (Dip)
            if (!round) foreach (KeyValuePair<Thing, float> p in s_pots) if (Late(p.Key)) Cool(p.Key);   // no plate can come: off the heat before it burns
            if (round || (plate != null && s_dipNow.ContainsKey(plate.Go))) { }   // a plate that gets its sauce now has nothing to wait for
            else if (s_farPot != null && plate != null && (plate.On != null || plate.HeldBy != null) && Parted(s_farPot, plate))
            {
                Station spot = FreeSlot(Spot.Counter, s_farPot.Pos, null, null, plate.HeldBy);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate.Stacked ? null : plate, From = plate.On, To = spot, Due = s_farDue, Prio = Mathf.Max(780f, prio + 120f), Why = "mang đĩa sang nồi " + t.Def.name });   // not offered before it must go (Early): from then on the pot stands still for it
            }
            else if (s_row && plate != null)   // to its place in this room, from another one over the belt (Ferry)
            {
                if (s_place != null && !plate.HeldByHuman && (plate.On == null || Stranded(plate))) Add(new Job { Act = Act.Carry, Item = plate, From = plate.On, To = s_place, Prio = prio + 30f, Why = "đưa đĩa sang " + t.Def.name });
            }
            else if (plate != null && plate.On != null && plate.On.Kind == Spot.Counter && plate.On.Deck < 0 && Crew() >= 0 && !Scarce(Crew()))
            {
                // the whole crew sails on one floor: the dish is made aboard, where every stop adds to it. Each plate on a shore of its own had them sail to and fro
                Station spot = FreeSlot(Spot.Counter, plate.Pos, plate, null);
                if (spot != null && spot.Deck >= 0) Add(new Job { Act = Act.Carry, Item = plate, From = plate.On, To = spot, Prio = prio + 25f, Why = "đĩa lên sàn " + t.Def.name });
                else s_slots.Remove(spot);
            }
            else if (plate != null && plate.HeldBy != null)
            {
                Station spot;   // the counter it already goes to (FreeSlot would hold a second one for nothing)
                if (!s_keep.TryGetValue(plate.Go, out spot) || (spot.Kind != Spot.Counter && spot.Kind != Spot.Conveyor && spot.Kind != Spot.Board)) spot = FreeSlot(Spot.Counter, PlateNear(t), null, null, plate.HeldBy);   // not a bin a plate nobody wanted was going to; a belt sends it over (Ferry.cs)
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio + 30f, Why = "đặt đĩa " + t.Def.name });
            }
            else if (plate != null && plate.Loose)
            {
                Station spot = FreeSlot(Spot.Counter, plate.Pos, plate, null);
                if (spot != null) Add(new Job { Act = Act.Carry, Item = plate, To = spot, Prio = prio, Why = "nhặt đĩa" });
            }
            else if (plate != null && (Rides(plate) > 0f || Stranded(plate)))
            {
                if ((Passing(plate) || !Team.Bots.Exists(b => b.Job != null && b.Job.Act == Act.Carry && b.Job.To == plate.On)) && !ToPass(plate, prio + 20f, "đưa đĩa sang " + t.Def.name)   // no counter free, or food on its way to it: at its belt's end it is filled there
                    && !Passing(plate) && Stranded(plate) && !Kitchen.Stations.Exists(s => s.Lost))   // still on the far side: it goes over to its food, which holds one of those counters itself. Not where a belt ends in a bin: nobody would catch it
                {
                    Thing pot = s_parts.Find(k => k.Key == s_ticket && k.Value.Kind == Kind.Vessel && k.Value.On != null && missing.Exists(p => Kitchen.Same(k.Value.Node, p))).Value;
                    if (pot != null) Add(new Job { Act = Act.Carry, Item = plate, From = plate.On, To = pot.On, Prio = prio + 20f, Why = "đưa đĩa sang nồi " + t.Def.name });
                }
            }
            // a part that is (or soon is) done waits on its board, and blocks it, until the plate comes
            else if (plate == null && s_wantsPlate) FetchPlate(t, prio + 30f);
            // a dish under way keeps its place: planned last, it lost its plate to the tickets ahead, and running out only restarts its clock
            bool underWay = s_begun || (plate != null && plate.Count > 0);
            s_eta[t.Id.m_id] = underWay ? 0f : s_need + 3f;   // and the plate to the pass
            if (t.Index == 0) LeadWork(t, jobs);
        }

        private static Station s_farPot;   // the big pot the planned ticket's dish is done in, or cooks in, when its plate can't be brought there by one bot
        private static float s_farDue;     // seconds until the plate is wanted there
        private static Station s_fillsHere;   // where its plate lies, when all that lacks lies done beside it: filled there, the dish goes over the belt in one ride

        // no bot gets both to the pot and to the plate
        private static bool Parted(Station pot, Thing plate)
        {
            return !Team.Bots.Exists(b => b.Reach(pot) < float.MaxValue && (plate.HeldBy != null ? plate.HeldBy == b : b.Reach(plate.On) < float.MaxValue));
        }

        private static Thing PickPlate(Ticket t)
        {
            Thing best = null;
            float bestScore = float.MinValue, counter = -1f;
            Vector3 near = PlateNear(t);
            GameObject was;
            s_plateWas.TryGetValue(t.Id.m_id, out was);
            bool cooks = Nav.Apart && Cooks(t);
            Thing own = s_row ? PlateOf(t.Id.m_id, t.Simple) : null;   // on the belt or in another room too: it comes to where the dish is made on
            if (own != null && !s_used.Contains(own.Go) && Kitchen.PlateFor(own, t) && (own.Count == 0 ? !own.HeldByHuman : own.Node != null && Kitchen.CanBecome(own.Node, t.Simple, true)))
            {
                s_used.Add(own.Go);
                s_plateNow[t.Id.m_id] = PlateKey(own);
                return own;
            }
            Station made = At(near), rack = s_shifters.Count > 0 && made != null ? CleanStack(t, near) : null;
            bool racked = rack != null && Team.Bots.Exists(b => b.Reach(made) < float.MaxValue && b.Reach(rack) < float.MaxValue);
            foreach (Thing p in s_things)
            {
                // a part-made dish in a player's hands stays the ticket's plate: bots make the rest and wait for it
                if (p.Kind != Kind.Plate || (p.HeldByHuman && p.Count == 0) || s_used.Contains(p.Go) || !Kitchen.PlateFor(p, t) || GoesBy(p, PlateKey(p) == was) || Adrift(p, cooks) || !Inside(p, s_in)) continue;
                Spot? lies = p.On != null ? p.On.Kind : (Spot?)null;
                if (lies == Spot.Bin || (p.Count == 0 && lies != Spot.Conveyor && !Usable(p))) continue;   // a half-made one may lie on a floor that comes back
                if (p.Count == 0 && p.On != null && Idles(p, t)) continue;
                if (p.Stacked)
                {
                    // plated where it lies, the trip to a counter is saved: not while it is lifted for another ticket, or a counter
                    // nearer where the plate waits is free (where FetchPlate would take it)
                    if (counter < 0f) counter = FreeCounterNear(near);
                    if (s_fetched.ContainsKey(p.On) || (p.Count == 0 && Away(p.On.Pos, near) + 12f * Round(p.On) > counter + 1f)) continue;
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
                score -= 2f * (Away(p.Pos, near) + (p.Count == 0 ? 12f * Round(p.On) : 0f));
                Job way = p.HeldBy != null ? p.HeldBy.Job : null;   // in a bot's hands: it stays with the ticket it was picked up for
                if (way != null && way.For != 0 && way.For != t.Id.m_id && p.Count == 0) continue;
                if (way != null && way.For == t.Id.m_id) score += 120f;
                else if (PlateKey(p) == was) score += s_along && p.Count > 0 ? 300f : 60f;   // a wait for a floor counts for up to 180: two started plates, one on each side, took turns
                // empty, and no bot gets both to it and to the pot, which can't be lifted or is on another floor: one beside the pot goes first, or two tickets keep each other's plates
                if (p.Count == 0 && p.On != null && made != null && (made.Pot != null || s_shifters.Count > 0 || (s_along && p.On.Deck != made.Deck)) && Parted(made, p))
                {
                    if (racked) continue;
                    score -= 100f;
                }
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best != null) { s_used.Add(best.Go); s_plateNow[t.Id.m_id] = PlateKey(best); }
            return best;
        }

        private static bool Cooked(Thing v) { return v.Kind == Kind.Vessel && v.Mix == null && v.Progress >= 1f && !v.Ruined && v.Node != null; }

        private static bool Wants(Ticket t, Thing pot) { return System.Array.Exists(Kitchen.Parts(t.Simple), n => Kitchen.Same(pot.Node, n)); }

        // none of this ticket's done pots gets to this plate, but one of another ticket's does: that one takes it
        private static bool Idles(Thing plate, Ticket t)
        {
            bool own = false, other = false;
            foreach (Thing v in s_things)
            {
                Station on = v.On;
                if (!Cooked(v) || (on == null && (v.HeldBy == null || !s_stood.TryGetValue(v.Go, out on)))) continue;   // in a bot's hands it counts on, or that one loses its plate and puts it down again
                bool mine = Wants(t, v);
                if (!mine && !s_order.Exists(o => o != t && !s_served.Contains(o) && Wants(o, v))) continue;
                bool comes = !Parted(on, plate) || Doable(new Job { Act = Act.Carry, Item = v, From = v.On, To = plate.On });
                if (mine && comes) return false;
                own |= mine;
                other |= !mine && comes;
            }
            return own && other;
        }

        // a stack's plates are all alike: a ticket keeps the stack's top, whichever plate that is
        private static GameObject PlateKey(Thing p)
        {
            return p.Stacked ? p.On.Go : p.Go;
        }

        // the pass is on this oven's side of a portal or cannon ride, the mixers are on the other: poured over there, the dish would ride back with its bowl, and over once more on its plate
        private static bool BakesByPass(Vector3 oven) { return Nav.Across(oven, PassPos()) < 0f && Nav.Across(oven, s_home) >= 0f; }

        // a plate waits by the pan or pot its ticket claimed, which comes to it and goes back (a bowl goes on to its mixer: only by one that BakesByPass), or by one that is done, else by the pass
        private static Vector3 PlateNear(Ticket t)
        {
            foreach (KeyValuePair<GameObject, uint> k in s_potWas)
            {
                if (k.Value != t.Id.m_id || k.Key == null) continue;
                Thing v = Kitchen.ThingOf(k.Key);
                if (v != null && v.Kind == Kind.Vessel && v.Prep == null && v.On != null && (v.Mix == null || (v.Progress > 0f && BakesByPass(v.On.Pos)))) return v.On.Pos;
                if (s_along && v != null && v.Kind == Kind.Bowl && v.On != null && v.On.Kind == Spot.Mixer && System.Array.Exists(Kitchen.Parts(t.Simple), n => n is MixedCompositeAssembledNode)) return v.On.Pos;   // a drink goes from its mixer straight into the glass
            }
            Station stood;   // lifted, it still asks for the same plate, or it is put down again for want of one
            foreach (Thing v in s_things) if (Cooked(v) && (v.On != null || v.HeldBy != null) && !s_used.Contains(v.Go) && Wants(t, v) && s_stood.TryGetValue(v.Go, out stood)) return stood.Pos;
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

        // the counter there doesn't count: a pot was lifted off it, and put back it needs it again
        private static float FreeCounterNear(Vector3 near)
        {
            float best = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && Reachable(s) && Inside(s, s_in) && Flat(s.Pos, near) > 0.1f) best = Mathf.Min(best, Away(s.Pos, near) + (Lilies.On(s.Stand[0]) ? 100f : 0f));
            return best;
        }

        // a plate off a clean stack (the stack itself stays: a press takes its top plate)
        private static void FetchPlate(Ticket t, float prio)
        {
            Vector3 near = s_fillsHere != null ? s_fillsHere.Pos : Strait() ? PassPos(NoHall) : PlateNear(t);   // on the far shore the dish would have to come back
            Station from = CleanStack(t, near);
            if (from == null) { s_plateShort = Mathf.Max(s_plateShort, prio); return; }   // nothing clean to fetch: washing is worth this much
            Thing top = Kitchen.ThingOf(Kitchen.TopPlate(Kitchen.CleanStackOn(from)));
            Station spot = s_row ? s_place : FreeSlot(Spot.Counter, near, top, null) ?? (BoardToSpare() ? FreeSlot(Spot.Board, near, null, null) : null);   // what lies on the counters may wait for this plate
            if (spot == null) return;
            int n;
            s_fetched.TryGetValue(from, out n);
            s_fetched[from] = n + 1;
            bool far = s_farPot != null && top != null && Parted(s_farPot, top);   // off the stack as off a counter (Plan)
            Add(new Job { Act = Act.Carry, From = from, To = spot, Due = far ? s_farDue : 0f, Prio = far ? Mathf.Max(780f, prio) : prio, Why = "lấy đĩa " + t.Def.name });
        }

        // a board for a plate, while another stays free to chop on
        internal static bool BoardToSpare()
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
                if (stack == null || stack.GetSize() == 0 || !Kitchen.StackFor(stack, t) || s.Fire || s.Shut || Walled(s)) continue;
                bool over = !Inside(s, s_in);
                if (over && ((s_behind > 45f && !s_row) || Doomed(t) || !Reachable(s) || !Joins(HallAt(s.Pos), s_in)
                    || s_things.Exists(p => p.Kind == Kind.Plate && p.Count == 0 && Passing(p) && !s_used.Contains(p.Go) && Leads(p.On, s_in) && Kitchen.PlateFor(p, t)))) continue;   // one already rides here
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                // a ticket planned on the stack keeps a plate there; one with food on it would go too (a press lifts the top)
                int lifts;
                s_fetched.TryGetValue(s, out lifts);
                Thing top = Kitchen.ThingOf(Kitchen.TopPlate(stack));
                bool kept = top != null && s_used.Contains(top.Go);
                if ((kept && top.Count > 0) || stack.GetSize() - lifts - (kept ? 1 : 0) <= (over && s_behind > 0f && s_plateNow.Count + s_fetched.Count == 0 && !s_served.Contains(s_order[0]) ? 1 : 0)) continue;   // the last one stays for the first order while that has none
                float d = Away(s.Pos, near) + 12f * Round(s) + (over ? 1000f : 0f);
                if (d < best) { best = d; from = s; }
            }
            return from;
        }

        // seconds till a bot gets to what goes round by itself, the walk left out: none for what stays, or is within reach now
        private static readonly Dictionary<Station, float> s_rounds = new Dictionary<Station, float>();

        private static float Round(Station s)
        {
            float wait;
            if (s == null || s.Stops.Count == 0) return 0f;
            if (s_rounds.TryGetValue(s, out wait)) return wait;
            wait = Reel.Far * Reel.Step;
            foreach (Bot b in Team.Bots) if (b.Reach(s) < float.MaxValue) wait = Mathf.Min(wait, b.Idle(s));
            return s_rounds[s] = wait;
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
            if (s_ahead || pot.Prep != null || (s_refused.Contains(pot.Go) && (pot.On == null || pot.On.Pot == null))) return false;
            if (plate != null && (!Kitchen.PlateTakes(plate, part) || (plate.Count > 0 && Kitchen.PoursInto(plate, pot)))) return false;
            if (pot.On == null) return PlateGoes(pot, plate);   // in a hand: put down here (Tidy)
            if (pot.On.Kind == Spot.Conveyor || (pot.Mix != null && pot.On.Kind == Spot.Cooker)) return false;
            if (pot.On.Kind == Spot.Counter && plate != null && plate.On != null && !PlateGoes(pot, plate)) return false;   // off the heat: its food goes on the waiting plate now, and the pot back to a burner
            foreach (Bot b in Team.Bots)
                if (b.Reach(pot.On) < float.MaxValue && (plate != null && plate.HeldBy != null ? plate.HeldBy == b : s_plateAt != null ? b.Reach(s_plateAt) < float.MaxValue : plate == null || !plate.Loose || b.PickupCost(new Job { Item = plate }) < float.MaxValue)) return true;
            return PlateGoes(pot, plate);
        }

        // where buttons move the floors, nobody walks to both, and the pass is on the pot's side only: the plate goes over (Shift.Legs), or the pot
        // would cross, its dish back, and the empty pot after it
        private static bool PlateGoes(Thing pot, Thing plate)
        {
            bool held = plate != null && plate.HeldBy != null, home = false;
            Station pass = (s_shifters.Count > 0 || Ferried || Meets) && !s_ahead && (held || s_plateAt != null) && (pot.On != null || pot.HeldBy != null) ? At(PassPos()) : null;
            if (pass == null) return false;
            if ((Ferried || Meets) && pot.On != null) return Homeward(pot.On, pass);
            foreach (Bot b in Team.Bots)
            {
                bool atPass = b.Reach(pass) < float.MaxValue, atPot = pot.HeldBy != null ? b.Field.Start >= 0 && pot.HeldBy.Field.Dist[b.Field.Start] < float.MaxValue : b.Reach(pot.On) < float.MaxValue;
                if ((atPass || atPot) && (held ? plate.HeldBy == b : b.Reach(s_plateAt) < float.MaxValue)) return false;
                home |= atPass && atPot;
            }
            return home;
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

        // seconds till a plate from there is at a pot: at best, but for a floor it has to get on to or off on the way. That may dock a moment later than read ahead, and all who wait for it cross at once
        private static float Arrives(Thing plate, Station from, Thing pot)
        {
            if (PlateGoes(pot, plate)) return float.MaxValue;   // a press away: cooled in time
            bool held = plate != null && plate.HeldBy != null;
            if (!held && from == null) return 0f;
            float soon = float.MaxValue, late = (held ? Nav.LayerOf(plate.HeldBy.Field.Start) : from.Deck) != pot.On.Deck ? 3f : 0f;
            if (held) return plate.HeldBy.Reach(pot.On) + late;
            foreach (Bot b in Team.Bots) soon = Mathf.Min(soon, b.Reach(from) + (Kitchen.Held(b.Chef) != null ? 3f : 0f));
            return soon + Away(from.Pos, pot.Pos) / 6f + late;
        }

        private static bool Takes(Thing into, Station dest, Thing item)
        {
            return dest != null && (into.Kind == Kind.Plate ? Kitchen.PlateTakes(into, item.Go) : into.Count > 0 || into.Mix != null || !OnCooker(into) || !Brief(dest, into));   // not into a pot whose hob leaves before that can cook
        }

        // a full pot that no bot gets onto a free hob: an empty one beside it that no better order has claimed makes way
        private static bool MakeWay(Thing v, float prio, string why)
        {
            Bot one = null;
            Thing off = s_things.Find(o => o.Kind == Kind.Vessel && o.Count == 0 && o.On != null && o.On.Pot == null && !s_used.Contains(o.Go) && Inside(o, s_in)
                && Kitchen.Heats(o.On, v) && !Brief(o.On, v) && !Team.Bots.Exists(b => b.Job != null && b.Job.To == o.On)
                && (one = Team.Bots.Find(b => b.Reach(o.On) < Near && (v.HeldBy != null ? v.HeldBy == b : v.On != null && b.Reach(v.On) < Near))) != null);
            bool bowl = off != null && off.Mix != null;   // one that bakes, still empty in the oven
            Station by = off == null ? null : (bowl ? FreeSlot(Spot.Mixer, off.Pos, null, null) : null) ?? FreeSlot(Spot.Counter, off.Pos, off, null, one) ?? (bowl && BoardToSpare() ? FreeSlot(Spot.Board, off.Pos, null, null) : null);
            if (by == null) return false;
            var way = new Job { Act = Act.Carry, Item = off, From = off.On, To = by, Prio = prio, Why = "nhường bếp " + why };
            if (!Doable(way)) { s_slots.Remove(by); return false; }   // counters are left on the far side only: nobody takes it there
            s_used.Add(off.Go);
            Add(way);
            return true;
        }

        /// <summary>The next step toward one missing part of a container (a plate, pot or bowl), from its most advanced source.</summary>
        private static void Provide(AssembledDefinitionNode part, Thing into, float prio, string why, int depth)
        {
            if (depth > 3) return;
            Station dest = into != null && into.On != null && !into.Loose && into.HeldBy == null && !into.HeldByHuman && !Stranded(into) ? into.On : null;
            bool processed = part is CookedCompositeAssembledNode || part is MixedCompositeAssembledNode;
            if (depth == 0 && !processed) s_wantsPlate = true;

            Thing ready = Ready(part, into);
            if (ready != null && ready.Kind == Kind.Can && (into == null || into.Kind != Kind.Plate || !Takes(into, dest, ready))) ready = null;   // it goes only onto a plate that stands and takes it now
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
            // on a floor that has moved off: made anew on this side
            if (ready != null && !processed && dest != null && CutOff(ready, dest))
            {
                Thing cut = Choppable(part, dest);
                if ((cut != null && !CutOff(cut, dest)) || OnThisSide(part, dest)) ready = null;
            }
            if (ready != null)
            {
                if (ready.Kind != Kind.Can || Team.Bots.Exists(b => b.Reach(dest) < float.MaxValue)) s_used.Add(ready.Go);   // the one can is for all: a plate behind a wall for now doesn't keep it from the others
                s_parts.Add(new KeyValuePair<uint, Thing>(s_ticket, ready));
                bool pot = ready.Kind == Kind.Vessel || ready.Kind == Kind.Bowl;
                if (depth == 0) s_begun = true;
                Need(depth, 1f);
                if (ready.HeldByHuman) { if (depth == 0) s_wantsPlate = true; Why("người chơi cầm", part); return; }
                bool abroad = depth == 0 && pot && dest == null && Abroad(ready, into);
                if (depth == 0 && pot && !abroad && Comes(ready, part, into)) { s_potNow[ready.Go] = s_ticket; if (ready.On != null) s_pots.Add(new KeyValuePair<Thing, float>(ready, 0f)); return; }
                if (depth == 0 && pot && ready.On != null && ready.On.Pot != null) { s_potNow[ready.Go] = s_ticket; s_farPot = ready.On; }
                if (depth == 0 && pot && !s_ahead && ready.Mix != null && ready.On != null && ready.On.Kind == Spot.Cooker) s_potNow[ready.Go] = s_ticket;   // baked in its bowl: PlateNear still finds it
                if (depth == 0) s_wantsPlate = true;
                if (Takes(into, dest, ready)) Add(new Job { Act = Act.Carry, Item = ready, From = ready.On, To = dest, Prio = CarryPrio(ready, prio), Why = why });
                else if (pot && Late(ready)) Cool(ready);
                else if (abroad) Add(new Job { Act = Act.Carry, Item = ready, From = ready.On, To = At(PassPos(NoHall)), Prio = CarryPrio(ready, prio), Why = "đưa nồi sang " + why });   // Along finds it a ride
                else if ((s_ahead || Rides(ready) > 0f || (s_shifters.Count > 0 && !pot && ready.HeldBy != null)) && dest == null) Park(ready, null, part, prio, why);   // off the belt before it is gone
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
                if (!Idle(v)) s_used.Add(v.Go);
                if (depth == 0 && v.Count > 0) s_begun = true;
                if (v.HeldByHuman) return;
                List<AssembledDefinitionNode> children = Kitchen.Missing(Slots(v, part), Kitchen.Contents(v));
                // a baking bowl takes nothing more on the heat: back to a mixer (one that has started to bake, Maker never picks)
                if (children.Count > 0 && v.Mix != null && v.Cook != null && v.On != null && v.On.Kind == Spot.Cooker)
                {
                    Station to = FreeSlot(Spot.Mixer, v.Pos, null, null);
                    if (to != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = to, Prio = prio + 60f, Why = "nhấc nồi khỏi bếp " + why });
                    else Why("chưa có máy trộn trống cho", part);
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
                if (!hot && !mixing && v.On != null && v.On.Pot != null && (depth > 0 || into != null || PlatesComing())) Shove(v.On, prio + headStart + 70f, why);   // full or not: the parts follow it
                if (children.Count == 0)
                {
                    bool late = Late(v);
                    if (!hot)
                    {
                        // cooked with no plate to go on and none to come (all in use, none to wash), it would only burn
                        if (!mixing && depth == 0 && into == null && !PlatesComing()) Why("chưa có đĩa cho", part);
                        else
                        {
                            Station heat = v.Cold ? v.On : mixing ? FreeSlot(Spot.Mixer, v.Pos, null, null) : FreeSlot(Spot.Cooker, v.Pos, v, null, v.HeldBy ?? Team.Bots.Find(b => v.On != null && b.Reach(v.On) < Near));   // not one across a gap while one is free on the pot's side
                            bool brief = heat != null && Brief(heat, v);
                            if (!mixing && !v.Cold && (heat == null || brief || !Doable(new Job { Act = Act.Carry, Item = v, From = v.On, To = heat })) && MakeWay(v, prio + headStart + 70f, why)) { if (heat != null) s_slots.Remove(heat); }
                            else if (brief) { Why("bếp sắp đi mất, chưa nấu", part); s_slots.Remove(heat); }
                            // a batter about to over-mix goes straight to a free oven, as urgent as a take-off (not via a counter)
                            else if (heat != null) { Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = heat, Prio = late ? 780f : prio + headStart + 70f, Why = (mixing ? "trộn " : "nấu ") + why }); late = false; }
                            else Why(mixing ? "không có máy trộn trống cho" : "không có bếp trống cho", part);
                        }
                    }
                    else { Stoke(v, prio, why); Soon(v, part, into, dest, mixing, prio, why, depth); }
                    if (late) Cool(v);   // its next station is busy: off the heat before it burns, off the mixer before it over-mixes
                    return;
                }
                AssembledDefinitionNode feeds = Late(v) ? Feeds(v, children) : null;
                if (feeds == null && Late(v)) Cool(v);   // parts still to come: off the heat before it burns
                else if (feeds == null && Hurry(v)) prio = Mathf.Max(prio, 750f);   // the big pot stays on: its next part sets the cooking back
                if (v.Loose || v.HeldBy != null || (v.On != null && v.On.Kind == Spot.Conveyor && s_halls.Count > 0))   // just back from the other hall
                {
                    // a bowl mixed enough already waits for the rest on a counter: on the mixer it would over-mix
                    // a base with parts to come never goes in the oven, and a pot that is done would burn on the heat
                    Station spot = v.Prep != null || (!mixing && v.Progress >= 1f) ? null : !mixing ? FreeSlot(Spot.Cooker, v.Pos, v, null, v.HeldBy) : v.Mixed < 1f ? FreeSlot(Spot.Mixer, v.Pos, null, null, v.HeldBy) : null;
                    if (spot != null && v.Count > 0 && Brief(spot, v)) { s_slots.Remove(spot); spot = null; }   // it would have to come off again at once
                    if (spot == null) spot = Kept(v) ?? FreeSlot(Spot.Counter, v.Pos, v, null, v.HeldBy);
                    if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = prio + 40f, Why = "đặt nồi " + why });
                }
                // an emptied bowl left on a side with no mixer goes back first: filled there, it would cross once more
                if (mixing && v.Count == 0 && v.On != null && v.On.Kind != Spot.Mixer)
                {
                    Station to = Overseas(v.On, children) || ((s_along || s_shifters.Count > 0)
                        && !Team.Bots.Exists(b => b.Reach(v.On) < float.MaxValue && Kitchen.Stations.Exists(m => m.Kind == Spot.Mixer && b.Reach(m) < float.MaxValue)))
                        ? FreeSlot(Spot.Mixer, v.Pos, null, null) : v.On.Chops ? Unload(v, Team.Bots.Find(b => b.Here(v.On))) : null;   // on a board it keeps its own parts from being chopped
                    if (to != null) { Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = to, Prio = prio + 40f, Why = "đặt nồi " + why }); return; }
                }
                s_behind -= headStart;   // a batter adds its own mixing to the baking
                foreach (AssembledDefinitionNode child in children) Provide(child, v, (child == feeds ? Mathf.Max(prio, 750f) : prio) + headStart + 30f, why, depth + 1);
                if (!mixing && hot) Kindle(v, prio + headStart + 30f, why);
                s_behind += headStart;
                return;
            }

            Vector3 goal = dest != null ? dest.Pos : s_ahead ? s_near : s_home;   // where it goes in the end: the board on the way there
            Thing raw = Choppable(part, dest);
            if (raw != null && dest != null && CutOff(raw, dest) && OnThisSide(part, dest)) raw = null;
            if (raw != null)
            {
                s_used.Add(raw.Go);
                Need(depth, 2f);
                if (raw.HeldByHuman) return;
                if (!Room(raw.HeldBy != null || (raw.On != null && raw.On.Chops))) return;
                if (raw.On != null && raw.On.Chops)
                {
                    if (depth == 0) s_begun = true;
                    if (raw.On.Fire || (raw.On.BusyBy != null && !Team.IsBot(raw.On.BusyBy.gameObject))) return;   // nobody chops on a burning board; or a player chops it
                    s_slots.Add(raw.On);
                    if (raw.On.Button != null) Strike(raw, prio + 40f, "thái " + why);
                    else Add(new Job { Act = Act.Chop, Item = raw, To = raw.On, Prio = prio + 40f, Why = "thái " + why });
                    return;
                }
                Station board = BoardFor(raw, null, goal);
                if (board != null) Add(new Job { Act = Act.Carry, Item = raw, From = raw.On, To = board, Prio = prio + 20f + Rides(raw), Why = "mang đi thái " + why });
                else { s_boardShort = Mathf.Max(s_boardShort, prio + 20f); if (Rides(raw) > 0f) Park(raw, null, part, prio, why); }
                return;
            }

            Station crate = CrateFor(part, goal);
            if (crate == null) { if (!PressFor(part, prio, why) && !Dip(part, into, prio, why)) Why("không có thùng cho", part); return; }
            Need(depth, crate.GivesChop ? 5f : 3f);
            if (!Room(false)) return;
            if (s_row && s_place == null) { Why("chưa có chỗ cho đĩa, chưa lấy", part); return; }
            Ask(crate, prio);
            if (crate.GivesChop)
            {
                Station board = BoardFor(null, crate, goal);
                if (board != null) Add(new Job { Act = Act.Carry, From = crate, To = board, Prio = prio, Why = "lấy để thái " + why });
                else s_boardShort = Mathf.Max(s_boardShort, prio);
                return;
            }
            if (dest == null) { if (s_ahead || (Slides(crate) && !Later(crate) && FreeCounters(s_in, PassPos()) > 3)) Park(null, crate, part, s_ahead ? prio : prio - 60f, why); else Why("chưa có chỗ đặt", part); return; }   // a crate that goes with the next press: while it is here
            if (into.Kind != Kind.Plate && !Takes(into, dest, null)) { Why("bếp sắp đi mất, chưa nấu", part); return; }
            // the game's own test on the crate's item, else its plating table (a bun has no test before it exists)
            if (into.Kind == Kind.Plate && !Kitchen.PlateTakes(into, crate.Crate.m_itemPrefab) && !Kitchen.PlateTakes(into, part)) { Why("đĩa không nhận", part); return; }
            Add(new Job { Act = Act.Carry, From = crate, To = dest, Prio = prio + 10f, Why = "lấy " + why });
        }

        // neither a mixer nor a crate of what goes in is on foot from there: each part would take a portal or cannon ride of its own
        private static bool Overseas(Station s, List<AssembledDefinitionNode> parts)
        {
            return !Kitchen.Stations.Exists(o => (o.Kind == Spot.Mixer || (o.Kind == Spot.Crate && parts.Exists(p => Kitchen.Same(o.Gives, p)))) && Nav.Across(s.Pos, o.Pos) < 0f);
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

        // the missing part that gets into a pot before it burns: each one put in halves what is cooked or mixed so far
        private static AssembledDefinitionNode Feeds(Thing v, List<AssembledDefinitionNode> missing)
        {
            float left = (OnCooker(v) ? (2f - v.Progress) * v.Time : (2f - v.Mixed) * MixTime(v)) - 1f;
            return missing.Find(n =>
            {
                Thing t = Ready(n, v);
                if (t == null || t.HeldByHuman) return false;
                var way = new Job { Act = Act.Carry, Item = t, From = t.On, To = v.On, Prio = 700f };
                return t.Flying || Team.Bots.Exists(b => (t.HeldBy == null || t.HeldBy == b) && b.Cost(way) + (b.Job != null && b.Job.Key == way.Key ? 0f : 3f) < left);   // not on its way yet: with time to spare, or neither the part nor the one who lifts the pot is there in time
            });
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
                if (t.Kind != Kind.Food && t.Kind != Kind.Raw && t.Kind != Kind.Vessel && t.Kind != Kind.Bowl && t.Kind != Kind.Can) continue;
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

        // this ticket's own pot of last tick is empty on a hob no bot gets to as far as is read: gone down with its floor
        private static bool PotGone(AssembledDefinitionNode part)
        {
            foreach (KeyValuePair<GameObject, uint> k in s_potWas)
            {
                Thing v = k.Value == s_ticket && k.Key != null ? Kitchen.ThingOf(k.Key) : null;
                if (v != null && v.Count == 0 && v.On != null && !Reachable(v.On) && Kitchen.CanMake(v, part)) return true;
            }
            return false;
        }

        private static Thing Maker(AssembledDefinitionNode part)
        {
            Thing best = null, shut = null;
            float bestCount = float.MinValue, shutCount = float.MinValue;
            bool gone = PotGone(part);
            foreach (Thing t in s_things)
            {
                if ((t.Kind != Kind.Vessel && t.Kind != Kind.Bowl) || s_used.Contains(t.Go) || !Inside(t, s_in) || ((t.On == null || t.On.Kind == Spot.Bin) && !Usable(t))) continue;   // in a bin it is emptied, and comes back somewhere else
                if (s_ticket >= AheadId && s_in != NoHall && HallAt(HomeOf(t)) != s_in) continue;   // a guessed order lets another hall's pot go home (Pots)
                if (t.HeldByHuman && t.Count == (t.Prep != null ? 1 : 0)) continue;   // an empty one (a bare base) in a player's hands is the player's (as PickPlate)
                uint owner;
                if (s_potWas.TryGetValue(t.Go, out owner) && owner != s_ticket && (owner < AheadId || s_ticket >= AheadId)
                    && !(gone && owner > s_ticket && t.Count == 0 && t.HeldBy == null && t.On != null && Reachable(t.On))) continue;   // another ticket's pot last tick: recipes nest, and claims would swap (a guessed order's is free to real ones; and a later one's empty pot to a ticket whose own is gone, never the other way round)
                if (!Kitchen.CanMake(t, part)) continue;
                // a tin that has started to bake takes nothing more: only a part its contents already make may claim it
                if (t.Mix != null && t.Progress > 0f && Kitchen.Missing(Slots(t, part), Kitchen.Contents(t)).Count > 0) continue;
                // one that has it all in stays the pot, wherever it is carried: from the far side of a ride the ticket began another, and its bot took it back
                bool all = t.Count > 0 && Kitchen.Missing(Slots(t, part), Kitchen.Contents(t)).Count == 0;
                float count = t.Count * 100f - Mathf.Min(Away(t.Pos, s_home), all ? 40f : 999f) - (t.Count == 0 && t.On != null && Hides(t.On) ? 10f : 0f)
                    - (t.Count == 0 && t.Mix != null && t.On != null && t.On.Kind == Spot.Cooker && !Kitchen.Stations.Exists(m => m.Kind == Spot.Mixer && m.Free) ? 500f : 0f) - (t.Count > 0 || t.On == null || Reachable(t.On) ? 0f : 1000f) + ((t.Prep != null || t.HeldBy != null || t.Count > 0) && s_potWas.ContainsKey(t.Go) ? 50f : 0f);   // bare bases are all alike: a ticket keeps its own; so it does a filled pot and one in a bot's hands: the like of it that a bot carries past is nearer for a moment
                if (count <= bestCount) continue;
                if (Kitchen.LetsIn(t, part)) { bestCount = count; best = t; }
                else if (count > shutCount) { shutCount = count; shut = t; }
            }
            // a pot whose list lacks the part is no pot for it, as long as the level has one that takes it
            if (best == null && shut != null && !s_things.Exists(t => (t.Kind == Kind.Vessel || t.Kind == Kind.Bowl) && Inside(t, s_in) && Kitchen.Does(t, part) && Kitchen.LetsIn(t, part))) best = shut;
            if (best != null && s_ticket >= AheadId && best.Count == 0 && !Spare(best, part)) best = null;   // a guessed order leaves the last empty pot of a kind to the real ones
            if (best != null && !Idle(best)) s_potNow[best.Go] = s_ticket;
            return best;
        }

        // no bot gets to it at the end of what is read ahead: about when what is begun in it now is done
        private static bool Hides(Station s)
        {
            Stop end = s.Stops.FindLast(p => !p.Passes);
            return end != null && !Team.Bots.Exists(b => b.Gets(end));
        }

        private static Thing Choppable(AssembledDefinitionNode part, Station dest = null)
        {
            Thing best = null;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Raw || s_used.Contains(t.Go) || !Kitchen.Same(t.ChopsInto, part) || !Usable(t)) continue;
                if (dest != null && best != null && CutOff(best, dest) != CutOff(t, dest)) { if (CutOff(best, dest)) best = t; continue; }
                if (best == null || Rank(t) > Rank(best) || (t.On != null && t.On.Chops)) best = t;
            }
            return best;
        }

        // one press chops all that lies in the guillotines on that button. Anything but raw food in one jams it: that goes first (Boards).
        // shortcut: no waiting for a bot that brings more (it gained nothing in an offline trial), wait if presses ever hold up the dishes
        private static void Strike(Thing raw, float prio, string why)
        {
            Station slot = raw.On;
            if (Jams(slot)) { s_boardShort = Mathf.Max(s_boardShort, prio); s_shortIn.Add(HallAt(slot.Pos)); }
            else if (!slot.Button.Shut && Kitchen.CanPress(slot.Button, null) && s_slots.Add(slot.Button)) Add(new Job { Act = Act.Chop, Item = raw, To = slot.Button, Prio = prio, Why = why });
        }

        private static bool Jams(Station slot) { return Kitchen.Things.Exists(t => t.On != null && t.On.Machine == slot.Machine && t.Kind != Kind.Raw); }

        private static Station CrateFor(AssembledDefinitionNode part, Vector3 near)
        {
            Station best = null, covered = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Larder)
            {
                if (s.Kind != Spot.Crate || s.Fire || Walled(s) || !Kitchen.Same(s.Gives, part) || !(Inside(s, s_in) || Lacks(s_in, part) > 0f)) continue;
                if (s.Item != null) { if (covered == null && Reachable(s)) covered = s; continue; }   // something sits on it: the press would take that instead
                float d = Soon(s, near) + (Reachable(s) ? 0f : 1000f);   // one behind the big pot only when there is no other
                if (d < bestD) { bestD = d; best = s; }
            }
            if (covered != null && (best == null || !Reachable(best)) && Uncover(covered)) return null;   // one on a floor nobody gets to is no better than none
            return best;
        }

        // what fell with its floor, or out of a chef's hands, comes to lie on the nearest free place, a crate too: off the only crate of a part in reach.
        // True: a bot can do that now
        private static bool Uncover(Station crate)
        {
            Thing t = Kitchen.ThingOf(crate.Item);
            if (t == null) return false;
            if (s_jobs.Exists(j => j.Item != null && j.Item.Go == t.Go)) return HasJob(t.Go);
            Station to = (t.Kind == Kind.Vessel && t.Count == 0 ? FreeSlot(Spot.Cooker, crate.Pos, t, null) : null) ?? FreeSlot(Spot.Counter, crate.Pos, null, null, Team.Bots.Find(b => b.Reach(crate) < Near));
            var off = new Job { Act = Act.Carry, Item = t, From = crate, To = to, Prio = 640f, Why = "dọn thùng" };
            if ((to == null || !Doable(off)) && (t.Kind == Kind.Food || t.Kind == Kind.Raw))   // no room on this side: the part under it is worth more
            {
                if (to != null) s_slots.Remove(to);
                off.To = Nearest(Spot.Bin, crate.Pos, null) ?? to;
            }
            if (off.To == null) return false;
            Add(off);
            return Doable(off);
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
                if (b.Ready) soon = Mathf.Min(soon, b.Fetch(v.On) + (Kitchen.Held(b.Chef) != null ? 3f : 0f));   // full hands: a put-down first
            return left < soon + more + 7f;
        }

        // seconds till what is done in a pot burns, or over-mixes in a bowl; no end of them while it isn't done
        internal static float Spoils(Thing v)
        {
            bool cook = OnCooker(v);
            if (!cook && !OnMixer(v)) return float.MaxValue;
            float done = cook ? v.Progress : v.Mixed, time = cook ? v.Time : MixTime(v), burns = (2f - done) * time;
            float gone = v.Count > 0 && !Minded(v.On) ? Leaves(v.On, burns) : float.MaxValue;   // gone with its hob is as bad as burnt
            if (done >= 1f) return Mathf.Min(burns, gone);
            if (Sinks(v.On)) return gone < (1f - done) * time + 3.5f ? gone + 2.5f : float.MaxValue;   // the last to lift it off gets there 2.5 s before (Fetch): Hurry sends him two seconds sooner
            return gone < (1f - done) * time + 1f && !Minded(v.On, gone) ? gone + (burns - 4f > Reel.Far * Reel.Step ? 6f : 4f) : float.MaxValue;   // not done before it goes, or with nobody there in time: off at the last moment, to cook on when it is back; a bit later still where its return can't be known yet
        }

        // a bot stays on this hob's floor: it takes the pot off in its own time. So does one whose job brings it there before that floor goes, in so many seconds (gone): each time one stepped
        // over for food from a crate, all that cooked came off, and who was about to leave with food turned round for it. Not while one is lifting it: that job would come and go with what the others do next
        private static bool Minded(Station heat, float gone = 0f)
        {
            return s_along && heat.Stops.Count == 0 && !Team.Bots.Exists(b => b.Job != null && b.Job.From == heat)
                && Team.Bots.Exists(b => b.Field != null && b.Field.Start >= 0 && (b.Job == null || b.Job.To == null || b.Job.To.Deck == heat.Deck)
                    && (Nav.LayerOf(b.Field.Start) == heat.Deck || (b.Job != null && b.Job.To != null && b.Reach(b.Job.To) + 1f < gone && b.Cost(b.Job) + 1f < gone)));   // Reach first: with no way there, Cost would ask for this again
        }

        // its hob goes off with its floor in a moment, till after it would burn
        private static bool Brief(Station heat, Thing v)
        {
            bool mix = heat.Kind == Spot.Mixer;
            float done = mix ? v.Mixed : v.Progress, time = mix ? MixTime(v) : v.Time, least = mix ? 3f : 8f;
            // shortcut: that it goes down is read 2 s less far ahead than Reel.Far looks, and what takes longer and is begun before that comes off undone: look further where that costs dishes
            if (Sinks(heat)) least = Mathf.Max(least, (1f - done) * time + 3.5f);   // nobody is there for as long as it is down: only what is done, and off it, before (as Spoils)
            float gone = Leaves(heat, (2f - done) * time);
            return Reel.Unread(heat.Go.transform) || (gone < least && !Minded(heat, gone));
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
                if (v.On == null ? Inside(v, home) && (goes == null || (goes.Kind != Spot.Cooker && !(v.HeldBy.Job.Why ?? "").StartsWith(ByCounter))) : rides ? home == NoHall : v.On.Kind == Spot.Cooker && Inside(v.On, home)) continue;   // just emptied, in a bot's hands at home: Tidy; a belt that carries pots round is no hall's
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
            foreach (Bot b in Team.Bots) { float r = b.Fetch(v.On); if (r < soon) { soon = r; by = b; } }
            Station spot = FreeSlot(Spot.Counter, v.Pos, v, null, by);
            if (spot != null && s_along && v.Progress < 1f && by != null && by.Stands(spot) > 4f) { s_slots.Remove(spot); spot = null; }   // a batter has yet to bake: not off to a floor away from its oven and the rest of its parts
            if (Spoils(v) < soon + 3f && !Gets(by, spot))   // at the last moment a board, or into a bot's hands: it doesn't burn there. A counter on a floor that has yet to come is none: two baskets burnt beside a bot with free hands
            {
                if (spot != null) s_slots.Remove(spot);
                spot = BoardToSpare() ? FreeSlot(Spot.Board, v.Pos, null, null, by) : null;
                if (!Gets(by, spot)) { if (spot != null) s_slots.Remove(spot); spot = v.On; }
            }
            if (spot != null) Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = spot, Prio = 780f, Why = "nhấc nồi khỏi bếp" });
        }

        private static bool Gets(Bot by, Station s) { return s != null && (by == null || by.Reach(s) < Near); }

        // what no ticket wants on a board keeps every chop off it: onto a counter; so does a part that waits there for its plate or pot
        private static void Boards()
        {
            foreach (Job j in s_jobs)
                if (j.Act == Act.Carry && j.To != null && j.To.Chops && !Doable(j) && Team.Bots.Exists(b => (j.Item != null && j.Item.HeldBy == b) || b.PickupCost(j) < float.MaxValue)) { s_boardShort = Mathf.Max(s_boardShort, j.Prio); s_shortIn.Add(HallAt(j.To.Pos)); }   // what no bot can take isn't short of a board
            foreach (Station s in Kitchen.Stations)
            {
                if (!s.Chops || s.Item == null || s.Shut) continue;
                Thing t = Kitchen.ThingOf(s.Item);
                bool claimed = t != null && s_used.Contains(t.Go);
                if (t == null || (claimed && (HasJob(t.Go) || (s.Button != null && t.Kind == Kind.Raw) || Time.time - s.Passed < 5f)) || (claimed && Dished(t) && FreeBoards() >= Team.Bots.Count)) continue;   // handed over it: the one on that side takes it on
                // the last free counter stays free, unless a chop waits here for a board and nobody here has anything else to do, nor to hand over that counter: a half-filled pot on the only board stays there till the end
                int hall = HallAt(s.Pos);
                int spare = s_boardShort > 0f && (s_shortIn.Contains(hall) || s_shortIn.Contains(NoHall)) && !Team.Bots.Exists(b => (hall == NoHall || b.Reach(s) < float.MaxValue) && b.Job != null && (b.Job.Item == null || b.Job.Item.Go != t.Go))
                    && !s_jobs.Exists(j => Team.Bots.Exists(b => b.Passes(j) != null)) ? 0 : 1;
                Station mixer = claimed ? null : Unload(t, Team.Bots.Find(b => b.Here(s)));
                if (mixer == null && (claimed || s_boardShort == 0f) && FreeCounters(hall, s.Pos) <= spare) continue;
                bool cut = t.Cut > 0f;
                Station to = mixer ?? (!cut ? FreeSlot(Spot.Counter, s.Pos, null, null, claimed ? Cook(t, s) : null) : s.Fire ? null : s);
                if (to != null && to.Deck != s.Deck && s_boardShort == 0f) { s_slots.Remove(to); continue; }   // no chop waits for it: not into a bot's hands till that floor comes
                if (to != null) Add(new Job { Act = cut ? Act.Chop : Act.Carry, Item = t, From = s, To = to, Prio = Mathf.Max(claimed ? 150f : 25f, s_boardShort - 20f), Why = "dọn thớt" });   // as urgent as the chop that waits for a board
            }
        }

        // who gets both to this board and to a pot the dish on it waits for: off a board two rooms share it isn't put down in the one without that pot
        private static Bot Cook(Thing dish, Station board)
        {
            foreach (KeyValuePair<uint, GameObject> p in s_plateNow)
            {
                if (p.Value != dish.Go) continue;
                foreach (KeyValuePair<GameObject, uint> k in s_potNow)
                {
                    Thing pot = k.Value == p.Key ? Kitchen.ThingOf(k.Key) : null;
                    Bot by = pot == null || pot.On == null ? null : Team.Bots.Find(b => b.Reach(board) < float.MaxValue && b.Reach(pot.On) < float.MaxValue);
                    if (by != null) return by;
                }
            }
            return null;
        }

        // a carry no bot can do while something lies on every counter where two could hand it on: what lies on one goes to another counter or a board
        private static void Handovers()
        {
            Job stuck = null;
            foreach (Job j in s_jobs)
            {
                if (j.Act != Act.Carry || j.To == null || Doable(j)) continue;
                if (!s_jobs.Exists(o => o.To == j.To && Doable(o))) s_slots.Remove(j.To);   // nobody takes anything there now: a place for what is cleared or put away
                if ((stuck == null || j.Prio > stuck.Prio) && Team.Bots.Exists(b => b.Reach(j.To) < float.MaxValue) && Team.Bots.Exists(b => (j.Item != null && j.Item.HeldBy == b) || b.PickupCost(j) < float.MaxValue)) stuck = j;   // an end no bot gets to: no counter between helps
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
            Bot over = full.Stops.Count > 0 ? Team.Bots.Find(b => b.Reach(full) < float.MaxValue && b.Reach(stuck.To) < float.MaxValue) : null;   // off a float it goes to the far side: this side would only hand it over again
            Station to = (lies.Kind == Kind.DirtyStack ? Nearest(Spot.Sink, full.Pos, null, lies) : stove) ?? FreeSlot(Spot.Counter, full.Pos, null, null, over) ?? FreeSlot(Spot.Board, full.Pos, null, stuck.To, over);   // not the board the stuck food is for: it would have to make way there again
            if (to != null && over != null && over.Reach(to) == float.MaxValue) { s_slots.Remove(to); return; }   // no room over there: it rides on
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
            for (int pass = 0; pass < 2; pass++)   // a water gun first washes what a bot gets to with it from where it is, then it goes over to the rest
                foreach (Thing d in s_things)
                {
                    if (d.Kind != Kind.DirtyStack || d.HeldByHuman || s_used.Contains(d.Go)) continue;
                    Station sink = Nearest(Spot.Sink, d.Pos, null, d);
                    Thing gun = sink == null && d.On != null ? Sprayer(HallAt(d.Pos), d, pass == 0) : null;   // no sink: washed where they lie
                    if (sink == null && gun == null) continue;
                    s_used.Add(d.Go);
                    if (sink != null) { Add(new Job { Act = Act.Carry, Item = d, From = d.On, To = sink, Prio = WashWorth(), Why = "đem đĩa bẩn" }); continue; }
                    s_used.Add(gun.Go);
                    Job put = Rinse(gun, d);
                    s_jobs.Add(put);
                    if (pass == 1) SendOver(put, "đưa súng nước sang");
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
                        else if (t.Count == 0 && EachBowlAMixer() && !s_things.Exists(o => o.Kind == Kind.Bowl && o.Count > 0 && !o.Ruined && o.Mixed < 1f && (o.On == null || o.On.Kind != Spot.Mixer))) to = FreeSlot(Spot.Mixer, t.Pos, null, null, b);   // else an empty bowl waits on a counter: on a mixer it never mixes, and blocks it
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
                        if (Menu.Has(t.Node) || Menu.Has(t.ChopsInto) || Burns(t.Node) || Burns(t.ChopsInto)) break;   // made ahead, or a dish still to come uses it, or a fire: a counter
                        to = Nearest(Spot.Bin, t.Pos, null);
                        why = "bỏ đồ thừa";
                        break;
                }
                if (to != null && b.Reach(to) == float.MaxValue) to = null;   // a cooker or bin cut off (stairs gone): a counter on this side
                if (to == null) to = Lay(b, t);
                if (t.Kind == Kind.Bowl && t.Count == 0 && (to == null || b.Reach(to) >= Near))   // no place for it on this floor: back on a mixer, or it stays in his hands till floors meet, and goes off with him
                {
                    Station mixer = FreeSlot(Spot.Mixer, t.Pos, null, null, b);
                    if (mixer != null && b.Reach(mixer) < Near) to = mixer;
                }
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
            Station still = Dished(t) && (to == null || to.Reel != null) && FreeBoards() > Team.Bots.Count + 1 ? StillBoard(b, t) : null;
            if (still == null) still = Stay(b, t, to);
            if (still == null) return to ?? Bump(b);
            if (to != null) s_slots.Remove(to);
            s_slots.Add(still);
            s_jobs.RemoveAll(j => j.To == still);
            return still;
        }

        // an empty pot or an extinguisher is as good here as there: rather on a board of its own floor than on a counter this bot gets back from only when floors meet again
        // shortcut: with no board free here it goes over all the same; on to the floor itself once Drop does that where the floor carries chefs
        private static Station Stay(Bot b, Thing t, Station to)
        {
            if (!s_along || t.Count > 0 || (t.Kind != Kind.Vessel && t.Kind != Kind.Bowl && t.Kind != Kind.Extinguisher) || (to != null && b.Stands(to) < 4f)) return null;
            return Unload(t, b) ?? (BoardToSpare() ? Handy(Spot.Board, t, b) : null);
        }

        // where floors part, an empty bowl goes back on a free mixer at hand, unless a batter waits for one: on a board it keeps every chop off
        private static Station Unload(Thing t, Bot b)
        {
            if (!s_along || b == null || t.Mix == null || t.Count > 0 || s_things.Exists(o => o.Mix != null && o.Count > 0 && !o.Ruined && o.Mixed < 1f && (o.On == null || o.On.Kind != Spot.Mixer))) return null;
            return Handy(Spot.Mixer, t, b);
        }

        // a free station of a kind this bot gets to, and back from, without standing at an edge
        private static Station Handy(Spot kind, Thing t, Bot b)
        {
            Station s = FreeSlot(kind, t.Pos, null, null, b);
            if (s == null || (b.Reach(s) < Near && b.Stands(s) < 4f)) return s;
            s_slots.Remove(s);
            return null;
        }

        // a finished dish where parts move by themselves: on a counter that goes off with it, it holds up every dish behind it
        private static bool Dished(Thing t) { return s_along && t.Kind == Kind.Plate && t.Count > 0; }

        // promised ones too: no more than one a bot is chopped on at a time
        private static int FreeBoards()
        {
            int n = 0;
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Board && s.Free && !s.Shut) n++;
            return n;
        }

        // the board that stays, on the way to the pass
        private static Station StillBoard(Bot b, Thing t)
        {
            Station keep, best = null;
            s_keep.TryGetValue(t.Go, out keep);
            Vector3 pass = PassPos(NoHall);
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Board || !s.Free || s.Shut || s.Reel != null || s.Deck >= 0 || (s != keep && s_keep.ContainsValue(s)) || b.Reach(s) >= Near) continue;
                float d = s == keep ? -1f : Away(s.Pos, t.Pos) + Away(s.Pos, pass);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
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
            Station door;
            if (s_row && s_doors.TryGetValue(hall, out door)) return door.Pos;
            foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Pass && Inside(s, hall)) return s.Pos;
            return Team.Bots.Count > 0 && Team.Bots[0].Chef != null ? Team.Bots[0].Chef.transform.position : Vector3.zero;
        }

        /// <summary>The nearest free station of a kind that a bot can reach and no other job was promised; cookers must fit the vessel.
        /// <paramref name="by"/>: the bot that takes it there, when known; one it reaches comes first.</summary>
        // a free counter this bot walks to, to put down what it holds first
        private static bool CanStash(Bot b)
        {
            Station keep;
            if (s_keep.TryGetValue(Kitchen.Held(b.Chef), out keep) && keep.Kind == Spot.Counter) return Nav.OnFoot(b.Chef.transform.position, keep);   // on its way to one: promised, to itself; but not over a ride
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && s.Stand.Count > 0 && !s_slots.Contains(s) && (s.BusyBy == null || Team.IsBot(s.BusyBy.gameObject))
                    && Reachable(s) && b.Reach(s) < float.MaxValue && Nav.OnFoot(b.Chef.transform.position, s)) return true;
            return false;
        }

        private static Station FreeSlot(Spot kind, Vector3 near, Thing vessel, Station not, Bot by = null, Vector3? on = null)
        {
            int side = Side(near), there = HallAt(near);
            bool chops = kind == Spot.Board || kind == Spot.Blade;
            if (chops && s_in != NoHall && Kitchen.Stations.Exists(b => b.Kind == kind && Inside(b, there))) side = there;   // food from another hall is chopped there: a pot catches it from the air, a board doesn't
            Station best = null;
            float bestD = float.MaxValue;
            Thing dish = !s_along || kind != Spot.Counter ? null : vessel ?? (by != null ? Kitchen.ThingOf(Kitchen.Held(by.Chef)) : null);
            if (dish != null && ((dish.Kind != Kind.Plate && dish.Kind != Kind.Vessel && dish.Kind != Kind.Bowl) || (dish.Count == 0 && dish.Kind != Kind.Plate))) dish = null;
            Station pass = dish == null ? null : At(PassPos(NoHall));
            int crew = dish != null && dish.Kind == Kind.Plate ? Crew() : -1;
            if (crew >= 0 && Scarce(crew)) crew = -1;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || !s.Free || s.Shut || s == not || (s.Stand.Count == 0 && (kind == Spot.Counter || chops ? !Afar(s) : Walled(s)))) continue;
                bool kept = KeptFor(s, near);   // the thing asked for is already on its way there
                if (s_slots.Contains(s) && !kept) continue;
                if (s.BusyBy != null && !Team.IsBot(s.BusyBy.gameObject)) continue;
                if (kind == Spot.Cooker && (vessel == null || !Kitchen.Heats(s, vessel))) continue;
                if (!Reachable(s) || !Inside(s, side)) continue;   // what is put there would never be fetched
                float d = kept ? -1f : Away(s.Pos, near) + (on != null ? Away(s.Pos, on.Value) : 0f) + (s.Stand.Count > 0 && Lilies.On(s.Stand[0]) ? 100f : 0f) + (kind != Spot.Counter ? 0f : s.Block != null ? 100f : Slides(s) || s.Drifts ? 20f : 0f) + (kind == Spot.Blade && Jams(s) ? 10f : 0f) + (s.Stand.Count == 0 ? 12f * Round(s) : 0f) + ((by != null && (by.Reach(s) >= Near || (s_along && kind == Spot.Mixer && by.Stands(s) > 4f))) || (kind == Spot.Cooker && !Inside(s, there)) ? 1000f : 0f)
                    + (crew >= 0 ? s.Deck == crew ? 0f : 100f : dish == null || CooksBy(dish, s) ? 0f : dish.Count > 0 && Leaves(s, 0f) < 12f ? 40f : pass != null && s.Clock != pass.Clock && s.Stand.Count > 0 && Nav.OnPiece(s.Stand[0]) ? 10f : 0f)   // a dish, an empty plate too, waits where the floor stays, up to 10 m further: gone with it, its ticket would wait as long
                    + (kind == Spot.Cooker && vessel.Count > 0 && s.Stops.Count > 0 && !Fetched(s, vessel) ? 40f : 0f);   // a dish doesn't go off with a floor that leaves the pass's. A stove over the wall: only when none here is free, or the pot is lost to its hall. So too what is reached only from a lily pad (Stand has other spots first): under water most of the time
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != null) s_slots.Add(best);
            else if (kind == Spot.Counter) s_noRoom = true;
            else if (chops) s_shortIn.Add(side);
            return best;
        }

        // not done yet, and a hob for it stands on this counter's floor: it waits here, to cook on. On the pass's floor it rode off, and was back on the heat 27 s later
        // shortcut: done but with parts still to come it counts as a dish, tell the two apart once one rides off like that
        private static bool CooksBy(Thing pot, Station s)
        {
            return pot.Kind == Kind.Vessel && pot.Progress < 1f && s.Stops.Count == 0 && Kitchen.Stations.Exists(h => h.Deck == s.Deck && Kitchen.Heats(h, pot));
        }

        // on this hob, which goes round, a bot that reaches the pass gets to the pot between done and burnt
        private static bool Fetched(Station s, Thing v)
        {
            float done = Time.time + 1f + Mathf.Max(0f, 1f - v.Progress) * v.Time, burnt = Time.time + (2f - v.Progress) * v.Time - 2f;
            Station pass = At(PassPos(NoHall));
            return Team.Bots.Exists(b => (pass == null || b.Reach(pass) < float.MaxValue) && s.Stops.Exists(p => p.To > done && p.From < burnt && b.Gets(p)));
        }

        // a spot something is being carried to, asked for from where that thing is
        private static bool KeptFor(Station s, Vector3 near)
        {
            foreach (KeyValuePair<GameObject, Station> k in s_keep)
                if (k.Value == s && k.Key != null && k.Key.transform.position == near) return true;
            return false;
        }

        private static Station Nearest(Spot kind, Vector3 near, Station not, Thing what = null)   // what: the plates to wash there, or the pot to heat
        {
            int side = Side(near);
            Station best = null;
            float bestD = float.MaxValue;
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != kind || s.Fire || s == not || (what != null && !(kind == Spot.Cooker ? Kitchen.Heats(s, what) : Kitchen.Washes(s, what)))) continue;
                bool far = !Reachable(s);
                if (far ? kind != Spot.Pass || !Kitchen.Stations.Exists(b => b.Next == s || b.Moves.Exists(m => Flat(m.Pos, s.Pos) < 2.5f)) : !Inside(s, side)) continue;   // a bin behind a walkway no bot crosses: a job there would never be taken. A pass may have a belt, or get one when a button turns the one beside it (Ferry)
                float d = Soon(s, near) + (s.Shut ? 50f : 0f) + (far ? 500f : 0f);   // another one while a player blocks this
                if (d >= 999f) continue;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static bool Reachable(Station s)
        {
            foreach (Bot b in Team.Bots)
                if (b.Reach(s) < float.MaxValue) return true;
            return Afar(s) || Elsewhere(s);   // or one a bot reaches once a steered floor is moved (Helm.cs), or a button pressed (Shift.cs)
        }

        // metres to walk from one place to another. A station on another floor is the long way round, by stairs that may be gone: one on this floor first
        private static float Away(Vector3 a, Vector3 b)
        {
            float route = Mathf.Max(Nav.Across(a, b), Nav.Across(b, a));   // only portals lead there: the route, both ways (some go one way)
            if (route >= 0f) return Mathf.Min(route, 999f);   // nothing leads there now: the last choice, not none
            Station s = At(a), t = At(b);
            float later = s_layouts.Count > 1 && ((s != null && Later(s)) || (t != null && Later(t))) ? 60f : 0f;   // after a button's press only
            if (s != null && t != null && (route = Nav.Between(s, t)) < float.MaxValue) return route + later + 6f * Nav.Onward(s, t, Time.time);
            if (s != null && t != null && Apart(s, t)) later = 500f;   // the last choice: nothing carried on foot ever gets from one to the other
            return Flat(a, b) + (Nav.LevelOf(a.y) != Nav.LevelOf(b.y) ? 30f : 0f) + later;
        }

        // the station at a place (what lies on one lies at its middle), or null
        private static readonly Dictionary<Vector3, Station> s_at = new Dictionary<Vector3, Station>();

        private static Station At(Vector3 p)
        {
            Station at;
            if (s_at.TryGetValue(p, out at)) return at;
            if (s_at.Count > 2000) s_at.Clear();
            float best = 0.7f;
            foreach (Station s in Kitchen.Stations) { float d = Flat(s.Pos, p); if (d < best && !Walled(s)) { best = d; at = s; } }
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
            if (Trace && job.To != null && job.Act != Act.Chop && !job.To.Chops && job.To.Kind != Spot.Conveyor && !Inside(job.To, s_in)) Plugin.Log.LogError("việc ra khỏi khu bếp của đơn: " + job);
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

        // a dish to serve that every other bot with free hands would have to ride over for (portal, cannon): that takes longer than putting things down
        private static bool Alone(Bot b, Job j)
        {
            if (j.Act != Act.Carry || j.To == null || j.To.Kind != Spot.Pass || j.From == null || !Nav.OnFoot(b.Chef.transform.position, j.From) || !Nav.OnFoot(b.Chef.transform.position, j.To)) return false;
            List<Bot> far = Team.Bots.FindAll(o => o.Chef != null && !Nav.OnFoot(o.Chef.transform.position, j.To));
            return far.Count > 0 && !Team.Bots.Exists(o => o != b && o.Chef != null && Kitchen.Held(o.Chef) == null && !far.Contains(o));
        }

        // in which part of the ground (Nav.Docked) a bot is, or the nearest one
        private static int PartOf(Bot b, int[] part)
        {
            int best = -1;
            for (int c = 0; c < part.Length; c++) if (part[c] >= 0 && b.Field.Dist[c] < (best < 0 ? float.MaxValue : b.Field.Dist[best])) best = c;
            return best < 0 ? -1 : part[best];
        }

        // a floor is about to come down on the ground and part it, and this job takes the bot to a part where as many are as on its own, which has work of its own: all four were once on the
        // one with no stove, and nothing was cooked till that floor drove off. shortcut: nobody is sent to a part without a bot, do so when a run shows one left empty
        private static bool Crowds(Bot b, Job j, int[] part, int own, Dictionary<Bot, int> at)
        {
            if (own < 0 || Nav.LayerOf(b.Field.Start) >= 0 || j.To == null || j.To.Kind == Spot.Pass) return false;   // a dish goes out all the same
            int to = own;
            foreach (Station s in new Station[] { j.From ?? (j.Item != null ? j.Item.On : null), b.Throws(j) || b.Passes(j) != null ? null : j.To })
            {
                if (s == null || s.Stand.Count == 0) continue;
                int spot = s.Stand[0];   // where it would stand: some are used from both sides
                foreach (int c in s.Stand) if (b.Field.Dist[c] < b.Field.Dist[spot]) spot = c;
                if (part[spot] != own) to = part[spot];
            }
            if (to != own && to >= 0 && Team.Bots.FindAll(o => o != b && at[o] == to).Count >= Team.Bots.FindAll(o => o != b && at[o] == own).Count
                && Kitchen.Stations.Exists(s => s.Kind != Spot.Counter && s.Kind != Spot.Bin && s.Stand.Exists(c => part[c] == own) && !s.Stand.Exists(c => part[c] == to))) return true;
            at[b] = to;
            return false;
        }

        private static void Assign()
        {
            var pairs = new List<KeyValuePair<float, KeyValuePair<Bot, Job>>>();
            var stands = new List<KeyValuePair<float, KeyValuePair<Bot, Job>>>();   // a bot would mostly stand at an edge: handed out last. Match, which wants the most bots busy, took that for work, and sent the one beside a done pot elsewhere for it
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
                    if ((j.Act == Act.Wash || j.Act == Act.Chop) && (b.Job == null || b.Job.Key != j.Key) && Team.Bots.Exists(o => o != b && o.Fills(j.To))) continue;   // he who brought it stands there and is free in a moment: given away now, another walked over for it
                    if (b.Job != null && b.Job.Act == Act.Catch && j.Prio < b.Job.Prio) continue;   // waiting for a throw that matters more: its thrower's pair gives the catch again, else the bot is let go below
                    float extra = 0f;
                    if (held != null && (j.Item == null || j.Item.Go != held))
                    {
                        if ((j.Act != Act.Spray || j.To != null) && j.Act != Act.Fire && !Burns(j) && !Alone(b, j) && (wash == null || j.Act != Act.Carry || j.Prio < wash.Prio + 200f)) continue;   // hands full: only a fire, a chef waiting in a cannon, a pot about to burn, or a dish nobody else is near is worth putting things down for, and the gun for much better work
                        if (j.Act != Act.Fire && !CanStash(b)) continue;   // no free counter it walks to: a bot with free hands goes
                        extra = 3f;
                    }
                    float secs = b.Cost(j);
                    if (secs == float.MaxValue || Strays(b, j, secs) || Theirs(b, j)) continue;
                    Station lies = j.From ?? (j.Item != null ? j.Item.On : null);
                    if (held == null && lies != null && lies.Giver == b && Time.time - lies.Passed < 5f && Team.Bots.Exists(o => o != b && o.Chef != null && o.Cost(j) < float.MaxValue)) continue;   // it has just handed that to the others
                    bool between = extra > 0f && s_along && b.Job != null && Burns(j) && (b.Job.Key == j.Key || (b.Job.Item != null && b.Job.Item.Go == held && b.Cost(b.Job) > secs + 6f));   // what it holds waits for a floor: the pot in between
                    float score = j.Prio - Price(secs + extra, mates) + (b.Job != null && b.Job.Key == j.Key ? (b.Rode == j.Key ? 400f : b.Tangled ? 0f : 60f) : 0f) + (between ? 250f : 0f);   // a ride takes two bots' time: not turned back for a few points more
                    float slack = b.Slack(j, secs);
                    if (slack > 0f && slack < 5f) score += 90f;   // now, or not for a while: what can be done at any time waits
                    if (Nav.Carries && b.Mans(j)) score += 300f;
                    if (extra > 0f && Nav.Carries && Team.Bots.Exists(o => o != b && o.Ready && Kitchen.Held(o.Chef) == null && !Banned(j, o) && o.Cost(j) <= secs + extra))   // one with free hands gets there as soon. Match gave it to this one, who went back to put its thing down, and the floors had parted
                    {
                        stands.Add(new KeyValuePair<float, KeyValuePair<Bot, Job>>(score, new KeyValuePair<Bot, Job>(b, j)));
                        continue;
                    }
                    if ((held == null || extra > 0f) && b.Idle(j) > (b.Job != null && b.Job.Key == j.Key ? 6f : 4f) && secs > b.Idle(j) - 1f)   // it would mostly stand at an edge till floors meet: only when it has nothing to do meanwhile
                    {
                        if (held == null && Rests(j)) continue;
                        if (j.Only == null && j.To != null && j.To.Stops.Count > 0 && Team.Bots.Exists(o => o != b && o.Chef != null && o.Cost(j) + 4f < secs)) continue;   // nor does it fetch back what it has just handed to them
                        stands.Add(new KeyValuePair<float, KeyValuePair<Bot, Job>>(score, new KeyValuePair<Bot, Job>(b, j)));
                        continue;
                    }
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
                        float idle = secs < float.MaxValue ? b.Idle(j) : 0f;
                        line.Append(" | " + j + " " + (Banned(j, b) ? "cấm" : secs == float.MaxValue ? "∞" : secs.ToString("F1") + "s" + (b.Throws(j) ? " ném" : "") + (idle > 0.5f ? " đợi " + idle.ToString("F1") : "")));
                    }
                    Plugin.Log.LogInfo(line.ToString());
                }
                if (s_why.Length > 0) Plugin.Log.LogInfo("chưa làm:" + s_why);
            }
            Comparison<KeyValuePair<float, KeyValuePair<Bot, Job>>> best = (x, y) => y.Key.CompareTo(x.Key);
            pairs.Sort(best);
            stands.Sort(best);
            var busy = new HashSet<Bot>();
            var given = new HashSet<Job>();
            var into = new HashSet<Station>();
            var gone = new HashSet<Bot>();
            List<KeyValuePair<Bot, Job>> plan = Match(pairs);
            foreach (var p in pairs) plan.Add(p.Value);   // then best first: a thrower whose catcher Match kept busy takes its next job
            foreach (var p in stands) plan.Add(p.Value);
            int[] parts = Team.Bots.Count > 1 ? Nav.Docked(8f) : null;
            var part = new Dictionary<Bot, int>();
            if (parts != null) foreach (Bot b in Team.Bots) part[b] = PartOf(b, parts);
            var at = new Dictionary<Bot, int>(part);   // where each will be
            foreach (var p in plan)
            {
                Bot b = p.Key;
                Job j = p.Value;
                if (busy.Contains(b) || given.Contains(j) || Deserts(b, j, b.Cost(j), gone) || Minds(b, j) || (parts != null && Crowds(b, j, parts, part[b], at))) continue;   // taken as the catcher of an earlier throw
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
                    j.Stash = FreeSlot(Spot.Counter, held.transform.position, null, null, b, Nav.Carries && Burns(j) ? (Vector3?)j.From.Pos : null);   // on the way to the pot, not back on the floor it comes from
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
                b.Give(floor ? new Job { Act = Act.Drop, Item = Kitchen.ThingOf(held), Only = b, Why = "đặt xuống sàn" } : Board(b) ?? Post(b));
            }
        }
    }
}
