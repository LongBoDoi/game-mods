using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Kitchens whose parts move by themselves (lorries, rafts, rows that slide): what no bot gets to its place now rides there on a counter that has
    /// been beside that place before, and bots with nothing to do get aboard the floor that goes to where the work waits.
    /// </summary>
    internal static partial class Brain
    {
        private static readonly HashSet<int> s_reaches = new HashSet<int>();                       // the sets of stations one chef has had in reach at a time
        private static readonly Dictionary<Station, int> s_hops = new Dictionary<Station, int>();   // how many rides it is from a station to the goal
        private static readonly List<Station> s_line = new List<Station>();
        private static Nav s_alongOf;
        private static bool s_along;

        private static void Along()
        {
            s_along = s_shifters.Count == 0 && Kitchen.Stations.Exists(s => s.Block == null && (s.Moved > 0 || s.Deck >= 0 || s.Reel != null));
            if (!s_along) return;
            if (s_alongOf != Nav) { s_alongOf = Nav; s_reaches.Clear(); s_lie = null; }
            foreach (Bot b in Team.Bots)
            {
                s_line.Clear();
                int key = 17;
                foreach (Station s in Kitchen.Stations) if (s.Go != null && b.Here(s)) { s_line.Add(s); key = key * 31 + s.Go.GetInstanceID(); }
                if (key != b.Line) { b.Line = key; b.LineAt = Time.time; }
                else if (Time.time - b.LineAt > 1f && s_reaches.Add(key)) foreach (Station s in s_line) s.With.UnionWith(s_line);   // while parts move, cells not looked at again yet join what never meets
            }
            Stuck();
            foreach (Job j in s_jobs)   // a bot would only stand with it in its hands till the floors meet; one that is putting it down for that goes on
            {
                float most = j.Item != null && Team.Bots.Exists(b => b.Job != null && b.Job.Item != null && b.Job.Item.Go == j.Item.Go && b.Job.Why.StartsWith(ByCounter)) ? 1f : 4f;
                if (j.Act == Act.Carry && j.To != null && j.Wait <= 0f && !s_stuck.Contains(j) && !Team.Bots.Exists(b => b.Cost(j) < float.MaxValue && (b.Idle(j) <= most || b.Passes(j) != null))) s_stuck.Add(j);
            }
            foreach (Job j in s_stuck)
            {
                Station lies = j.Item != null ? j.Item.On : j.From, best = null;
                if (j.Act != Act.Carry || j.To == null || (j.Item == null && lies == null)) continue;
                Hops(j.To, false, j.Item);
                int left = int.MaxValue, n;
                if (lies != null && s_hops.TryGetValue(lies, out n))   // 1: they come together again, it waits there; but not done on a hob, where it burns before that
                    left = lies.Drifts && j.Item != null && j.Item.Kind == Kind.Vessel && OnCooker(j.Item) && j.Item.Progress >= 1f && !Fetched(lies, j.Item) ? n + 1 : n;
                else if (j.Item == null) foreach (Station c in lies.With) if (s_hops.TryGetValue(c, out n)) left = Mathf.Min(left, Mathf.Max(2, n + 1));   // in a crate or a clean stack it waits as well as on the counter beside it
                Vector3 at = j.Item != null ? j.Item.Pos : lies.Pos;
                float bestD = float.MaxValue;
                foreach (KeyValuePair<Station, int> h in s_hops)
                {
                    Station c = h.Key;
                    bool kept = KeptFor(c, at);   // it is on its way there already: with that one left out, every other plan had none, and the bot went to and fro
                    if (h.Value >= left || c.Kind != Spot.Counter || !c.Free || c.Shut || c.Stand.Count == 0 || (s_slots.Contains(c) && !kept) || (j.Prio < 400f && !kept && Scarce(c.Deck))) continue;
                    float d = 100f * h.Value + (kept ? -1f : Flat(c.Pos, at));
                    if (d >= bestD) continue;
                    var ride = new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = c, Only = j.Only };
                    if (!Doable(ride) || (c.Drifts && h.Value == 1 && (d += Voyage(ride, j.To)) >= bestD)) continue;
                    bestD = d;
                    best = c;
                }
                if (best == null) continue;
                s_slots.Add(best);
                Add(new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = best, Prio = j.Prio - 10f, Wait = j.Wait, Why = ByCounter + j.Why });
                s_jobs.Remove(j);
            }
        }

        internal const string ByCounter = "đi cùng quầy: ";

        // seconds till one who gets to the goal lifts it off a counter that drifts; where it is in his reach for a moment only, rather the next one. MaxValue: not yet. When he gets
        // to it isn't in sight, but this side still does for long: laid there later it is over there no later, and till then the counter is free (of 15 sent off like that one got there)
        private static float Voyage(Job ride, Station goal)
        {
            float laid = float.MaxValue, soon = float.MaxValue;
            bool over = false, later = false;
            foreach (Bot b in Team.Bots) laid = Mathf.Min(laid, b.Cost(ride));
            foreach (Bot b in Team.Bots)
            {
                if (b.Chef == null || b.Field == null) continue;
                if (b.Reach(goal) == float.MaxValue) { later |= b.When(ride.To, laid + 10f) < float.MaxValue; continue; }
                over = true;
                soon = Mathf.Min(soon, Mathf.Min(b.When(ride.To, laid + 6f), b.Lifts(ride.To, laid) + 15f));
            }
            return !over ? 0f : soon < float.MaxValue ? soon : later ? float.MaxValue : 30f;
        }

        // the counter drifting by on which a bot over there is about to lay something: both sides reach it for a second or two, then it is gone for a whole round. Who has nothing
        // to do stands ready there: two of them stood still 4 and 8 m away while a pot went by, and it came back 42 s later
        private static Station Awaits(Bot b)
        {
            foreach (Bot o in Team.Bots)
            {
                if (o.Job == null || o.Job.Act != Act.Carry || o.Field == null || o.Field.Dist[b.Field.Start] < float.MaxValue) continue;
                Station on = o.Passes(o.Job) ?? o.Job.To;
                if (on != null && on.Drifts && on.Kind == Spot.Counter && b.Reach(on) < float.MaxValue && !Team.Bots.Exists(c => c != b && c.Job != null && c.Job.Act == Act.Go && c.Job.To == on)) return on;
            }
            return null;
        }

        // it lies on a counter that comes to where it goes: into a bot's hands for the last seconds only
        private static bool Rests(Job j)
        {
            Station lies = j.From ?? (j.Item != null ? j.Item.On : null);
            return s_along && lies != null && lies.Kind == Spot.Counter && j.To != null && lies.With.Contains(j.To);
        }

        // to a station, or to whichever of its kind where one does as well as another
        private static void Hops(Station goal, bool belts = false, Thing dirty = null)
        {
            s_hops.Clear();
            s_line.Clear();
            foreach (Station s in Kitchen.Stations)
            {
                if (s != goal && (s.Kind != goal.Kind || (s.Kind != Spot.Sink && s.Kind != Spot.Pass && s.Kind != Spot.Bin) || (dirty != null && s.Kind == Spot.Sink && !Kitchen.Washes(s, dirty)))) continue;
                s_hops[s] = 0;
                s_line.Add(s);
            }
            for (int i = 0; i < s_line.Count; i++)
                foreach (Station s in s_line[i].With)
                    if (s.Kind == Spot.Counter || s_hops[s_line[i]] == 0 || belts)   // only a counter hands it on, or a belt
                        if (!s_hops.ContainsKey(s)) { s_hops[s] = s_hops[s_line[i]] + 1; if (s.Kind == Spot.Counter || (belts && s.Kind == Spot.Conveyor)) s_line.Add(s); }
        }

        // from chef to chef it gets to a station of that kind, over counters and belts that one has had in reach along with it
        private static bool Handed(Thing t, Spot kind)
        {
            Station at = t.On ?? (t.HeldBy != null ? Kitchen.Stations.Find(s => s.Kind == Spot.Counter && t.HeldBy.Reach(s) < float.MaxValue) : null);
            Station goal = Kitchen.Stations.Find(s => s.Kind == kind);
            if (at == null || goal == null) return false;
            Hops(goal, true);
            return s_hops.ContainsKey(at);
        }

        // nothing to do here: aboard the floor that has been where the best work waits, unless this bot alone looks after a pot on the heat
        private static Job Board(Bot b)
        {
            if (!s_along || b.Field == null || b.Field.Start < 0) return null;
            Station comes = Kitchen.Held(b.Chef) == null ? Awaits(b) : null;
            if (comes != null) return new Job { Act = Act.Go, To = comes, Only = b, Prio = 1f, Why = "đón ở quầy trôi" };
            s_stuck.Sort((x, y) => y.Prio.CompareTo(x.Prio));
            foreach (Job j in s_stuck)
            {
                Station from = j.Act == Act.Carry ? j.Item != null ? j.Item.On : j.From : null;
                if (j.To == null || (j.Only != null && j.Only != b)) continue;
                Station by = Kitchen.Stations.Find(s => s.Deck >= 0 && b.Reach(s) < float.MaxValue && s.With.Contains(j.To) && (from == null || s.With.Contains(from)));
                if (by == null || (b.Reach(j.To) < float.MaxValue && (from == null || b.Reach(from) < float.MaxValue))) continue;   // both ends are on this side: aboard he gets no nearer
                int own = Nav.LayerOf(b.Field.Start);
                if (own == by.Deck || (Nav.Mate(own) == by.Deck && Nav.Crew(own) <= Nav.Crew(by.Deck))) return null;   // aboard already, or his own raft would have too few
                foreach (Thing v in s_things)
                    if (OnCooker(v) && v.Count > 0 && !v.Ruined && v.On.Deck != by.Deck && Tends(b, v, 0f) && !Tended(v, b)) return null;
                if (b.Job != null && b.Job.Act == Act.Go && b.Job.To.Deck == by.Deck) return b.Job;   // on its way there: a new place each think would be a new job, which forgets how long it has been stuck
                var aboard = new Station { Kind = Spot.Other, Pos = by.Pos, Deck = by.Deck };
                Nav.Inner(by.Deck, aboard.Stand);
                Keep(aboard.Stand, c => !StandAll.Contains(c));
                return aboard.Stand.Count == 0 ? null : new Job { Act = Act.Go, To = aboard, Only = b, Prio = 1f, Why = "lên sàn cho " + j.Why };
            }
            return null;
        }

        private static int[] s_lie;     // per cell the room it will be in once the counters that slide next have come to rest; null: none slides soon
        private static float s_rests;   // and when that is
        private static float s_ownAt;   // when that was looked at
        private static readonly Dictionary<int, List<Station>> s_own = new Dictionary<int, List<Station>>();   // per room: the stations that are used from there only, then
        private static readonly Dictionary<Bot, int> s_posts = new Dictionary<Bot, int>();                    // the bots such a room needs, and the first cell of it each gets to

        // what each room will have of its own
        private static void Rooms(float then)
        {
            s_rests = then;
            s_ownAt = Time.time;
            s_lie = Nav.Rooms(then);
            s_own.Clear();
            foreach (Station s in Kitchen.Stations)
            {
                if (!Needed(s) || s.Kind == Spot.Sink || s.Kind == Spot.Rack || s.Kind == Spot.Return) continue;   // clean plates last a while
                int only = -1;
                foreach (Station o in Kitchen.Stations)
                {
                    if (!StandsIn(o, s)) continue;
                    Stop at = o.Stops.Find(p => p.From <= then && p.To > then);
                    foreach (int c in at != null ? at.Stand : o.Stand)
                        if (s_lie[c] >= 0 && Team.Bots.Exists(b => b.Field.Dist[c] < float.MaxValue)) only = only == -1 || only == s_lie[c] ? s_lie[c] : -2;   // not from a corner nobody gets into
                }
                if (only < 0) continue;
                List<Station> own;
                if (!s_own.TryGetValue(only, out own)) s_own[only] = own = new List<Station>();
                own.Add(s);
            }
            if (Trace && s_own.Count > 1)
                foreach (KeyValuePair<int, List<Station>> r in s_own) Plugin.Log.LogInfo("phòng " + r.Key + " bị chắn trong " + (then - Time.time).ToString("F0") + " s, chỉ ở đó có " + string.Join(", ", r.Value.ConvertAll(s => s + " " + s.Pos.ToString("F0")).ToArray()));
        }

        // counters are about to shut rooms off from each other for a while: by then each that has stations of its own has as many chefs in it as it has of those, up to its share.
        // All four stood on one side for half a minute, and no crate was in reach
        private static void Posts()
        {
            s_posts.Clear();
            float then = s_along && !Nav.Carries ? Nav.Rests() : 0f;   // shortcut: only where no floor carries chefs, for those join rooms too (Mans and Board see to them): count their meetings in once such a kitchen is left empty on one side
            if (then == 0f) { s_lie = null; return; }
            if (s_lie == null || (s_own.Count < 2 && (then - Time.time < 6f || Time.time - s_ownAt > 1f)) || Mathf.Abs(then - s_rests) > 1f) Rooms(then);   // as it looks at first: later on one that slides past a doorway seems to shut it
            if (s_own.Count < 2) return;
            foreach (KeyValuePair<int, List<Station>> r in s_own)
            {
                int lacks = Mathf.Clamp((Team.Bots.Count + Kitchen.Humans.Count) / s_own.Count, 1, r.Value.Count);
                foreach (PlayerControls h in Kitchen.Humans) if (InRoom(Nav.Index(h.transform.position), r.Key)) lacks--;
                foreach (Bot b in Team.Bots) if (b.Chef != null && !Sends(b) && InRoom(b.EndCell(b.Job), r.Key)) lacks--;   // with what it holds it goes on to where that goes
                for (; lacks > 0; lacks--)
                {
                    Bot by = null;
                    int first = -1;
                    foreach (Bot b in Team.Bots)
                        if (Sends(b) && !s_posts.ContainsKey(b))
                            for (int c = 0; c < s_lie.Length; c++)
                                if (s_lie[c] == r.Key && b.Field.Dist[c] < (by == null ? float.MaxValue : by.Field.Dist[first])) { by = b; first = c; }
                    if (by == null) break;
                    s_posts[by] = first;
                }
            }
        }

        private static bool InRoom(int cell, int room) { return cell >= 0 && s_lie[cell] == room; }

        private static bool Sends(Bot b) { return b.Ready && b.Field.Start >= 0 && Kitchen.Held(b.Chef) == null; }

        // the room that needs it would be shut before it is back from this job; what burns now comes off all the same
        private static bool Strays(Bot b, Job j, float secs)
        {
            int post;
            return s_posts.TryGetValue(b, out post) && !Burns(j) && b.Strays(j, secs, post, s_lie);
        }

        // off its hob at the last moment and down over here (WalkCost) only when nobody on the side it goes to gets there in time: idle ones over here took a done pan that
        // a chef over there was 2 s from, and it was back with him 31 s later
        private static bool Theirs(Bot b, Job j)
        {
            if (!Burns(j) || j.To == null || b.Reach(j.To) < float.MaxValue) return false;
            float left = Spoils(j.Item) - 1f;
            return Team.Bots.Exists(o => o != b && o.Ready && (o.Job == null || o.Job.Prio < j.Prio || o.Job.Key == j.Key) && o.Reach(j.To) < float.MaxValue
                && o.Fetch(j.From) + (Kitchen.Held(o.Chef) != null ? 3f : 0f) < left && (Kitchen.Held(o.Chef) == null || CanStash(o)));
        }

        // two shores, and only counters that drift by go from one to the other: no chef gets over, so dishes are put together where the pass is
        private static bool Strait()
        {
            Station pass = s_along && !Nav.Carries && Kitchen.Stations.Exists(s => s.Drifts && s.Kind == Spot.Counter) ? At(PassPos(NoHall)) : null;
            return pass != null && Team.Bots.Exists(b => b.Reach(pass) < float.MaxValue) && Team.Bots.Exists(b => b.Field != null && b.Field.Start >= 0 && b.Reach(pass) == float.MaxValue);
        }

        // done on the shore without the pass, and no plate there for it: over with the next counter. Kept till a plate lay ready over there it missed that one, and the next came 26 s later
        private static bool Abroad(Thing pot, Thing plate)
        {
            if (s_ahead || (pot.On == null && pot.HeldBy == null) || !Strait()) return false;
            Station pass = At(PassPos(NoHall));
            return !Team.Bots.Exists(b => (pot.HeldBy != null ? pot.HeldBy == b : b.Reach(pot.On) < float.MaxValue)
                && (b.Reach(pass) < float.MaxValue || (plate != null && (plate.HeldBy != null ? plate.HeldBy == b : plate.On != null && b.Reach(plate.On) < float.MaxValue))));
        }

        // nothing to do: into the room that needs it, before that is shut
        private static Job Post(Bot b)
        {
            int post;
            if (!s_posts.TryGetValue(b, out post) || Nav.ShutAt(b.Field, post) == float.MaxValue) return null;   // it is there already, or no counter comes over the way
            Station to = null;
            foreach (Station s in s_own[s_lie[post]]) if (s.Stops.Count == 0 && b.Reach(s) < (to == null ? float.MaxValue : b.Reach(to))) to = s;
            return to == null || b.Idle(to) > 1f ? null : new Job { Act = Act.Go, To = to, Only = b, Prio = 1f, Why = "vào phòng sắp bị chắn" };   // nor to stand before a doorway that is still shut
        }

        // it would leave its floor, where food cooks that burns before a chef gets on to that floor again, and no other bot stays that sees to it
        private static bool Minds(Bot b, Job j)
        {
            if (!s_along || Team.Bots.Count < 2 || Kitchen.Held(b.Chef) != null || Burns(j) || b.Stays(j)) return false;   // what burns now comes off: a pot and a pan on two floors held each other's job back till both were burnt
            return s_things.Exists(v => (OnCooker(v) || OnMixer(v)) && v.Count > 0 && !v.Ruined && v != j.Item && Tends(b, v, 0f) && Misses(b, j, v) && !Tended(v, b));
        }

        // it isn't back from this job before that food burns
        private static bool Misses(Bot b, Job j, Thing v) { return (v.On == j.To ? b.Cost(j) - 2f : Nav.Back(b.Field, Time.time + b.Cost(j)) - Time.time) > Till(v, 2f) - 4f; }

        // seconds until food on the heat, or on a mixer, is done (1) or burnt (2)
        private static float Till(Thing v, float part) { return OnCooker(v) ? (part - v.Progress) * v.Time : (part - v.Mixed) * MixTime(v); }

        // from where this bot is it still gets to that food once it is done: one on another floor gets to it now, and not any more when the floors have parted
        private static bool Tends(Bot b, Thing v, float spare) { return b.Reach(v.On) < Till(v, 2f) - spare && b.Closes(v.On) > Till(v, 1f); }

        // another bot that stays where it is does, or one that is back in time: who went only for a moment didn't count, so all jobs over there were taken back from the others, and with these
        // idle handed out again, five times a second till the way was shut
        private static bool Tended(Thing v, Bot but)
        {
            return Team.Bots.Exists(o => o != but && o.Chef != null && (o.Job == null || o.Stays(o.Job) || (Nav.LayerOf(o.Field.Start) == v.On.Deck && !Misses(o, o.Job, v))) && Tends(o, v, 3f));
        }

        // read to go up or down from where a chef stands level with it, and the floor before it with it: everybody is off there seconds before
        private static bool Sinks(Station s)
        {
            if (s.Stops.Count == 0 || s.Stand.Count == 0 || !Nav.OnPiece(s.Stand[0])) return false;
            float y = s.Stops[0].Pos.y;
            return s.Stops.Exists(p => Mathf.Abs(p.Pos.y - y) > 0.9f) && Team.Bots.Exists(b => b.Chef != null && Mathf.Abs(b.Chef.transform.position.y - y) < 0.9f);
        }

        // seconds until a station read ahead is out of reach of all bots that reach the pass; MaxValue: not as far as is known, it is back before what cooks
        // on it burns (in so many seconds), or they don't get there at all
        private static float Leaves(Station s, float burns)
        {
            Station pass = s == null ? null : Kitchen.Stations.Find(p => p.Kind == Spot.Pass && p.Deck == s.Deck) ?? At(PassPos(NoHall));   // one on its own floor first
            if (pass != null && s.Deck != pass.Deck)   // two floors, now beside each other
            {
                if (Nav.Clears(s.Deck) || Nav.Clears(pass.Deck)) return float.MaxValue;   // under with all that lies on it
                float again, end = Nav.Parts(s.Deck, pass.Deck, out again);
                if (end == float.MaxValue && again == float.MaxValue) end = Nav.Parts(Nav.Any, s.Deck, out again);   // they never meet: till when a chef gets on to the station's floor at all
                return end == float.MaxValue || again < Time.time + burns - 4f ? float.MaxValue : end - Time.time - 0.6f;
            }
            if (s == null || s.Stops.Count == 0) return float.MaxValue;
            Stop here = s.Stops[0];
            if (Sinks(s))   // whoever reaches the pass, and till the last moment: its spots are given up seconds before (Shaky), and then it seemed to stay
                return s.Stops.Exists(p => p != here && p.From < Time.time + burns - 4f && Mathf.Abs(p.Pos.y - here.Pos.y) < 0.3f) ? float.MaxValue : here.To - Time.time - 0.6f;
            float till = 0f;
            foreach (Bot b in Team.Bots)
            {
                if (pass != null && b.Reach(pass) == float.MaxValue) continue;
                float end = 0f;   // of its time in reach; one it comes back into before the food burns counts on
                foreach (Stop p in s.Stops)
                    if ((end == 0f || p.From < end + 0.5f || p.From < Time.time + burns - 4f) && b.Gets(p)) end = p == s.Stops[s.Stops.Count - 1] ? float.MaxValue : p.To;
                till = Mathf.Max(till, end);
            }
            return till == 0f || till == float.MaxValue ? float.MaxValue : till - Time.time - 0.6f;   // the press itself, as in When
        }

        // no bot brings it there as things stand: on foot, by a throw or over a counter. What one holds, only that one can; where parts move by
        // themselves, a way that opens much later is none
        private static bool CutOff(Thing t, Station dest)
        {
            if (t.HeldByHuman || t.Flying || (t.HeldBy != null && t.Kind != Kind.Raw && !s_along)) return false;   // raw food in hand as on its board, or it is lifted and laid back without end
            var way = new Job { Act = Act.Carry, Item = t, From = t.On, To = dest, Prio = 700f };
            return !Team.Bots.Exists(b => b.Cost(way) < (s_along ? 8f : float.MaxValue));
        }

        // seconds within which a place counts as here: any, but where parts move by themselves, or a bot waits for the next docking
        internal static float Near { get { return s_along ? 5f : float.MaxValue; } }

        // one bot walks from a crate of it, over a free board, to dest
        private static bool OnThisSide(AssembledDefinitionNode part, Station dest)
        {
            Station c = CrateFor(part, dest.Pos);
            return c != null && Nav.Onward(c, dest, Time.time + 2f) < 5f && Team.Bots.Exists(b => b.Reach(c) < Near && b.Reach(dest) < Near   // and back again: a floor is stepped down from, not up to
                && (!c.GivesChop || Kitchen.Stations.Exists(s => s.Chops && s.Free && !s.Shut && b.Reach(s) < Near)));
        }

        // the board for a piece of food (or for what a crate gives): the one on the way to its goal, but one on this side while no bot gets there. For dough
        // one on the ovens' side: a topped base can't be thrown over
        private static Station BoardFor(Thing raw, Station crate, Vector3 goal)
        {
            Vector3 from = raw != null ? raw.Pos : crate.Pos;
            CookingStationType oven = Bakes(raw != null ? raw.Go : crate.Crate.m_itemPrefab);
            Bot baker = oven == CookingStationType.Invalid ? null : Team.Bots.Find(b => Kitchen.Stations.Exists(s => s.Kind == Spot.Cooker && s.CookType == oven && b.Reach(s) < Near));
            Spot kind = Kitchen.Stations.Exists(s => s.Kind == Spot.Board) ? Spot.Board : Spot.Blade;   // shortcut: guillotines only where there are no boards, both by distance once a kitchen has both
            Station board = FreeSlot(kind, from, null, null, baker, goal);
            var way = new Job { Act = Act.Carry, Item = raw, From = raw != null ? raw.On : crate, To = board };
            if (board == null || Doable(way)) return board;
            Station here = FreeSlot(kind, from, null, board);
            bool can = here != null && Doable(new Job { Act = Act.Carry, Item = raw, From = way.From, To = here });
            if (here != null) s_slots.Remove(can ? board : here);
            if (!can && !s_keep.ContainsValue(board) && !Somehow(way)) s_slots.Remove(board);   // nobody gets it there, nor would after a press: the next chop may have that board
            return can ? here : board;
        }
    }

    internal sealed partial class Bot
    {
        internal int Line;       // the stations it has in reach, as one number,
        internal float LineAt;   // and since when

        /// <summary>The job doesn't take this bot off the floor it is on.</summary>
        internal bool Stays(Job j)
        {
            Station from = j.From ?? (j.Item != null ? j.Item.On : null);
            if (Field == null || Field.Start < 0) return true;
            if (from != null && !Nav.Stays(Field, Closest(from.Stand))) return false;   // what it throws or hands over it has to fetch first
            return Nav.Stays(Field, EndCell(j));
        }

        /// <summary>Seconds it would only stand to put something down at a station: on the way there, and there till it can be back on the floor it is on now.</summary>
        internal float Stands(Station s)
        {
            Stop at = null;
            float secs = s.Stops.Count > 0 ? When(s, out at) : Reach(s);
            return secs == float.MaxValue ? secs : Idle(s) + Nav.Homeward(Field, Closest(at != null ? at.Stand : s.Stand), Time.time + secs + 2f);   // 2 s: put it down, and back to the edge
        }

        /// <summary>The cell the job leaves this bot on; -1: none it gets to.</summary>
        internal int EndCell(Job j)
        {
            Station to = j == null ? null : Passes(j) ?? j.To;
            Toss t;
            if (to == null) return Field.Start;
            if (plans.TryGetValue(j.Key, out t) && Fresh(t) && t.How != Stage) return t.Cell;   // a throw: from where it is let go
            Stop at = null;
            if (to.Stops.Count > 0) When(to, out at);
            return Closest(at != null ? at.Stand : to.Stand);
        }

        /// <summary>The job takes it out of a room (post: a cell of that), and counters come over the way before it is back.</summary>
        internal bool Strays(Job j, float secs, int post, int[] lie)
        {
            Station from = j.From ?? (j.Item != null ? j.Item.On : null);
            int end = EndCell(j), start = from != null ? Closest(from.Stand) : end;
            bool back = end < 0 || lie[end] < 0 || lie[end] == lie[post];
            if (back && (start < 0 || lie[start] < 0 || lie[start] == lie[post])) return false;   // on the way in the route itself keeps clear of the counters
            float shut = Mathf.Min(Nav.ShutAt(Field, post), Mathf.Min(Nav.ShutAt(Field, start), Nav.ShutAt(Field, end)));
            return Time.time + secs + (back ? 0f : Flat(Nav.Pos(end), Nav.Pos(post)) / 6f) + 1f > shut;
        }
    }
}
