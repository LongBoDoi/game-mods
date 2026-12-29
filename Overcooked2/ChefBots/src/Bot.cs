using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// One bot chef: carries out the planner's job frame by frame with the chef's own controls. It walks a
    /// route around counters, other chefs and drops, turns to face the station, and presses only once the chef's
    /// own scan picks the station and the game's own check says the press will work; then it watches for the
    /// result and tries elsewhere (or gives the job up for a while) when nothing happened.
    /// </summary>
    internal sealed partial class Bot
    {
        internal readonly PlayerControls Chef;
        internal readonly BotPad Pad;
        internal readonly int Index;
        internal Job Job;
        internal Nav.Field Field;
        internal int Firm = -1;   // where it last stood on the kitchen's own floor, not on one that carries it
        private float aboardAt = -9f;   // when it last waited for a press to take it along (Board)

        private enum Phase { Walk, Face }
        private Phase phase;
        private float phaseAt, nextPickup, nextDash, parkAt, dashTill;
        private Vector3 dashWay;
        private int fails, stuckCount, yielded;

        private object goalsFor;
        private readonly List<int> goals = new List<int>();
        private readonly List<int> path = new List<int>();
        private int pathAt, goalCell = -1;
        private bool fresh, waiting;
        private float waitSince = -1f, shooUntil, clearAt, heldAt = -9f;   // clearAt: with no job, when it next looks who comes its way; heldAt: when it last stood still for a chef on the brink
        private Vector3 shooFrom, shooTo;
        private Bot passer;   // gives way to this one: goes to the refuge, stays there till it is by
        private Bot met;      // the last one it met head-on, how often in a row, and when
        private int again;
        private float metAt = -9f;
        private int refuge = -1;
        private float gap;
        private float bestLeft = float.MaxValue, stuckFor, gained;   // Stuck: route steps still to go last frame, walking time and route seconds gained this window

        private bool checking, placing, fleeing;
        private int goalsMoved;
        private Vector3 goalsAt;
        private float checkUntil;
        private GameObject sigHeld, sigOn, picked;
        private int sigHeldCount, sigOnCount;
        private float sigHeat;
        private Station checkAt;

        private float lastWorking, givenAt, guess;
        private readonly Dictionary<int, float> blocked = new Dictionary<int, float>();
        private readonly Dictionary<int, float> badStand = new Dictionary<int, float>();
        private static readonly List<int> s_cells = new List<int>();

        internal Bot(PlayerControls chef, int index)
        {
            Chef = chef;
            Index = index;
            Pad = new BotPad(chef);
        }

        /// <summary>The planner may hand out a new job (not in the middle of checking a press, nor while the game reads a tap: a bot that turned away then pressed nothing).</summary>
        internal bool Ready { get { return Chef != null && !checking && !Pad.Use.Tapping && !letGo && !driving && !Chef.m_bRespawning && !Awaited() && gun == null && Nav.Holding(Chef) == null; } }   // gun is set in Tick, after a think that may already see the chef seated

        private static Nav Nav { get { return Brain.Nav; } }

        // --- planner side -------------------------------------------------------------------------------------

        /// <summary>Walking costs from here, with a wide berth around players and a narrow one around other bots.</summary>
        internal void Sense()
        {
            if (Field == null || Nav == null || Chef == null) return;
            if (toss == null && Job != null && Job.Act == Act.Carry && Job.Item != null && Job.Item.Go == null) Done();   // it went down with its chef: while that one comes back nothing else ends the job
            Nav.ClearStamps(Field);
            foreach (PlayerControls h in Kitchen.Humans)
            {
                Vector3 p = h.transform.position;
                Nav.Stamp(Field, p, 1.4f, 40f);
                Rigidbody rb = h.GetComponent<Rigidbody>();
                if (rb != null) Nav.Stamp(Field, p + rb.velocity * 0.6f, 1.2f, 25f);
            }
            foreach (Bot b in Team.Bots)
                if (b != this && b.Chef != null) Nav.Stamp(Field, b.Chef.transform.position, 0.9f, 8f);
            float now = Time.time;
            foreach (KeyValuePair<int, float> c in blocked)
                if (c.Value > now)
                {
                    if (Field.Extra[c.Key] == 0f) Field.Stamped.Add(c.Key);
                    Field.Extra[c.Key] += 60f;
                }
            Dictionary<int, float> tight;
            GameObject held = Kitchen.Held(Chef);
            if (held != null && s_tightOf == Nav && s_tight.TryGetValue(held.name, out tight))
                foreach (KeyValuePair<int, float> c in tight)
                    if (c.Value > now)
                    {
                        if (Field.Extra[c.Key] == 0f) Field.Stamped.Add(c.Key);
                        Field.Extra[c.Key] = float.PositiveInfinity;
                    }
            Nav.StampStuck(Field);
            Lilies.Stamp(Field);
            Field.Ride = Nav.Stranded(Chef.transform.position);
            Nav.Fill(Field, Chef.transform.position);
            when.Clear();
            fresh = true;
        }

        /// <summary>Seconds this bot needs for the job on foot, or float.MaxValue when it can't walk there (Cost adds throws).</summary>
        private float WalkCost(Job j)
        {
            if (Field == null || Nav == null) return float.MaxValue;
            GameObject held = Kitchen.Held(Chef);
            bool holding = held != null && j.Item != null && j.Item.Go == held;
            float secs;
            switch (j.Act)
            {
                case Act.Fire:   // a gunner that has to ride to the button would need one of its own
                    return Nav.OnFoot(Chef.transform.position, j.To) && (held == null || Brain.Spare(this) != null) ? Reach(j.To) : float.MaxValue;
                case Act.Chop:
                case Act.Wash:
                case Act.Pilot:   // the drive itself is priced in the job's worth: the same for every bot
                case Act.Press:
                case Act.Go:
                    return Reach(j.To);
                case Act.Spray:
                    Vector3 aim;
                    if (!SprayAt(j, out aim)) return j.To == null && Brain.FireAfar(this, j) ? holding ? 0f : PickupCost(j) : float.MaxValue;   // a floor takes it there (Pilot)
                    secs = holding ? 0f : PickupCost(j);
                    if (secs == float.MaxValue) return secs;
                    return Mathf.Max(secs + Flat(j.Item.Pos, aim) / Pace, Secs(s_jet));   // nor sooner than floors meet on the way there
            }
            if (holding) return Reach(j.To);
            secs = PickupCost(j);
            // no way on to where it goes (stairs that vanish): not now, or the bot fetches it and puts it down again.
            // A pot on the heat or a bowl on a mixer still comes off before it burns or over-mixes: Tidy puts it down on this side
            if (secs == float.MaxValue || j.To == null
                || (Reach(j.To) == float.MaxValue && (j.Item == null || j.Item.On == null || (j.Item.On.Kind != Spot.Cooker && j.Item.On.Kind != Spot.Mixer) || Brain.Spoils(j.Item) > secs + 3f))) return float.MaxValue;   // only then: who can bring it there takes it sooner
            Station at = j.From != null ? j.From : j.Item.On;
            Vector3 from = at != null ? at.Pos : j.Item.Pos;
            float across = Nav.Across(from, j.To.Pos);   // through portals: the route, not the straight line
            if ((across < 0f || across == float.MaxValue) && at != null) across = Nav.Between(at, j.To, at.Pack == null);   // no ways kept from a place that moves
            float walk = (across >= 0f && across < float.MaxValue ? across : Flat(from, j.To.Pos) * 1.3f) / Pace, to = Reach(j.To), leg = to != float.MaxValue ? Mathf.Max(walk, to - secs) : walk;   // a route there from here is no longer than one by the pick-up
            secs = Mathf.Max(secs, j.Wait) + 0.5f;   // sent ahead to a pot: not before it is done
            secs += at != null ? Mathf.Max(leg, walk + Nav.Onward(at, j.To, Time.time + secs)) : leg;   // floors that meet now may have parted by the time he comes back with it
            return to != float.MaxValue && j.To.Stops.Count > 0 ? When(j.To, secs) : secs;   // here now, but gone before he comes with it
        }

        internal float PickupCost(Job j)
        {
            float wait;
            if (j.Item != null && j.Item.On != null && j.Item.On.Kind == Spot.Conveyor) return CatchAt(j.Item, out wait) != null ? wait : float.MaxValue;
            if (j.From != null) return Fetch(j.From);
            if (j.Item == null || j.Item.Holder != null) return float.MaxValue;
            if (j.Item.On != null) return Fetch(j.Item.On);
            if (!j.Item.Loose) return float.MaxValue;
            Station top = Kitchen.Stations.Find(s => s.Pile == j.Item.Go);
            if (top != null) return Reach(top);
            s_cells.Clear();
            Nav.Near(j.Item.Pos, 0.3f, 0.9f, s_cells);
            float walk = Secs(s_cells);
            return walk < float.MaxValue && Nav.Dives(j.Item.Pos, walk + 1f) ? float.MaxValue : walk;   // on a lift: only with time to get off it again
        }

        /// <summary>Seconds until this bot can lift something off a station: only a press, so on a floor that goes till shortly before it does.</summary>
        internal float Fetch(Station s)
        {
            float secs = Reach(s);
            return secs < float.MaxValue || s == null || s.Pack != null || s.Stand.Count == 0 || !Nav.OnPiece(s.Stand[0]) ? secs : Secs(s.Stand, true);
        }

        internal float Reach(Station s)
        {
            if (s == null) return float.MaxValue;
            if (s.Pack != null && (s.Wearer == Chef || (s.Wearer == null && Kitchen.PackOf(Chef) != null))) return float.MaxValue;   // nobody gets at the one on his own back, nor puts on a second
            Stop at;
            if (s.Stops.Count > 0) return When(s, out at);
            float secs = Secs(s.Stand);
            // on a piece the game's clock moves: not when it moves before the bot is there and done
            return s.Clock >= 0 && s.Deck < 0 && s.Clock != Field.Ride && (s.Reel == null || !s.Reel.Reads(s.Go.transform)) && Nav.MovesIn(s.Clock) < secs * 1.3f + 3f ? float.MaxValue : secs;   // a carrying floor's own cells say when it is reachable, and what is read ahead when it goes
        }

        // the walk to the spot Walk heads for (the cheapest route; a free spot first), in seconds
        private float Secs(List<int> cells, bool press = false)
        {
            int best = -1, taken = -1;
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                if (Field.Dist[c] == float.MaxValue || Nav.Shaky(c, Field, press)) continue;
                if (Crowded(c)) { if (taken < 0 || Field.Dist[c] < Field.Dist[taken]) taken = c; }
                else if (best < 0 || Field.Dist[c] < Field.Dist[best]) best = c;
            }
            return best >= 0 ? Secs(best) : taken >= 0 ? Secs(taken) + 3f : float.MaxValue;   // wait for the spot
        }

        // a route in seconds: dashes shorten the walking, not the waits on the way
        private float Secs(int cell) { return (Field.Time[cell] - Field.Wait[cell]) * Nav.Cell / Pace + Field.Wait[cell] * Nav.Cell / 6f; }

        // kitchen chefs run at 6 m/s; ChefSkills can change it
        private float Speed { get { return Mathf.Max(1f, Chef.Movement.RunSpeed); } }

        // what a way takes, dashes, starts and turns included (see Dash)
        private float Pace { get { return 1.3f * Speed; } }
        internal float WorkedAt;   // when Shift last saw it at work

        // another chef stands there (a player's spot is never taken; bots just wait their turn). A player gets the
        // berth bots give each other: a wider one takes every spot at a crate from a player who stands off a cell's middle
        private bool Crowded(int cell)
        {
            Vector3 p = Nav.Pos(cell);
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, p) < 0.6f) return true;
            foreach (Bot b in Team.Bots)   // but one that only waits there for another spot gives way: two that wait for each other's would stand for good
                if (b != this && b.Chef != null && b.waitSince < 0f && Flat(b.Chef.transform.position, p) < 0.6f) return true;
            return false;
        }

        internal void Give(Job j)
        {
            if (j == null)
            {
                if (Job != null)
                {
                    if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": hết việc");
                    Job = null;
                    Reset();
                }
                return;
            }
            GameObject held = Kitchen.Held(Chef);
            // on its way to pick something up, a new place to take it is no new walk
            bool same = Job != null && Job.Act == j.Act && (Job.To == j.To || (j.Act == Act.Carry && held == null && Job.From == j.From))
                && (Job.Item == null || j.Item == null || Job.Item.Go == j.Item.Go || (j.Item.Go == held && held != null));
            if (!same && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": " + j);
            if (!same && Brain.Trace) { givenAt = Time.time; guess = Cost(j); }
            Job = j;
            if (!same) Reset();
        }

        internal void Stop()
        {
            ReleaseUse();
            Pad.ReleaseAll();
            Job = null;
            checking = false;
            driving = false;
            Reset();
            plans.Clear();   // cells and stations of a kitchen that may be laid out anew
            blocked.Clear();
            badStand.Clear();
        }

        private void Reset()
        {
            Rode = null;
            ReleaseUse();
            phase = Phase.Walk;
            goalsFor = null;
            goals.Clear();
            path.Clear();
            goalCell = -1;
            fails = 0;
            stuckCount = 0;
            bestLeft = float.MaxValue;
            stuckFor = 0f;
            waitSince = -1f;
            riding = false;
            shooUntil = 0f;
            refuge = -1;
            StopToss();
            hop = null;
        }

        private void Done()
        {
            Job = null;
            Reset();
            Pad.Steer(Vector3.zero);
            Brain.Poke();
        }

        private void Fail()
        {
            fails++;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không được (" + fails + ") " + Job);
            int here = Nav.Index(Chef.transform.position);
            if (here >= 0) badStand[here] = Time.time + 3f;
            if (fails >= 2 && Job != null)
            {
                Brain.Ban(Job, this, 4f);
                Done();
                return;
            }
            phase = Phase.Walk;
            goalsFor = null;
        }

        // --- every frame --------------------------------------------------------------------------------------

        internal void Tick()
        {
            if (Chef == null || Nav == null) return;
            if (!Pad.Installed()) Pad.Install();   // a respawn or a level script can swap the scheme
            if (driving) { Drive(); return; }      // at a floor's controls the game holds the chef (its controls are off)
            if (!Chef.m_bRespawning && Cannoned()) return;
            if (!Chef.enabled && Chef.GetComponentInParent<PushableObject>() != null)   // a press by the big pot took hold of it: let go, or the bot stands there for good
            {
                ReleaseUse();
                Pad.Steer(Vector3.zero);
                checking = false;
                if (Time.time < nextPickup) return;
                nextPickup = Time.time + 0.5f;
                Pad.Pickup.Tap();
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": lỡ tay nắm nồi to, buông ra");
                return;
            }
            if (Chef.m_bRespawning || !Chef.enabled || !Pad.Live())
            {
                if (!Chef.enabled && !transit) { transit = true; transitFrom = Chef.transform.position; }   // a portal: the game moves the chef
                ReleaseUse();
                Pad.ReleaseAll();
                checking = false;
                phase = Phase.Walk;
                return;
            }
            if (transit) Arrived();
            if (Time.frameCount < calmTill || Time.time < calmAt) { Pad.Steer(Vector3.zero); return; }   // see StopToss
            if (checking) { Check(); return; }
            if (Time.time < dashTill) { Pad.Steer(dashWay); return; }   // a dash beside a drop: straight on to where it was seen to end, whatever job comes up
            if (Evacuate()) return;
            if (OffPad()) return;
            if (Lends()) return;
            if (Job == null || Time.time < shooUntil) { Park(); return; }
            switch (Job.Act)
            {
                case Act.Carry: Carry(); break;
                case Act.Chop:
                case Act.Wash: if (Job.To.Kind == Spot.Switch) Push(); else Work(); break;   // a guillotine is worked by its button
                case Act.Spray: Spray(); break;
                case Act.Catch: Catching(); break;
                case Act.Pilot: Pilot(); break;
                case Act.Press: Push(); break;
                case Act.Go: Board(); break;
                case Act.Fire: Fire(); break;
                case Act.Drop: Drop(); break;
            }
        }

        internal float FullAt;   // planner: when it last had free hands or a job

        /// <summary>What it holds goes on the floor, as a player does it: the pick-up button with nothing ahead that would take it.</summary>
        private void Drop()
        {
            if (Kitchen.Held(Chef) == null) { Done(); return; }
            Vector3 way = Chef.transform.forward;
            if (Chef.CurrentInteractionObjects.m_iHandlePlacement == null && Clearance(way) > 1f) { Press(null, true); return; }
            float most = 0f;
            for (int k = 0; k < 8; k++)   // turn to where the most floor is; what lies ahead already counts for more, or two like it take turns
            {
                Vector3 d = Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward;
                float m = 2f + Clearance(d) + Vector3.Dot(d, Chef.transform.forward);
                if (m > most) { most = m; way = d; }
            }
            Pad.Steer(way);
        }

        // metres of still floor ahead
        private float Clearance(Vector3 way)
        {
            float m = 0f;
            for (; m < 3f; m += Nav.Cell)
            {
                int c = Nav.Index(Chef.transform.position + way * (m + Nav.Cell));
                if (c < 0 || !Nav.Open(c) || Nav.Drift[c] != Vector2.zero || Nav.OnPiece(c) || Lilies.On(c) || Nav.Cracks.Contains(c)) break;
            }
            return m;
        }

        private void Carry()
        {
            Job j = Job;
            if (Tossing(j)) return;
            GameObject held = Kitchen.Held(Chef);
            if (held == null)
            {
                if (j.Item != null && j.Item.Go == null) { Done(); return; }   // chopped, poured or served meanwhile
                PickUp(j.From, j.Item);
                return;
            }
            bool mine = (j.Item != null && held == j.Item.Go) || (j.Item == null && held == picked);
            if (!mine)   // a pot about to burn: what's in hand goes down first; else the planner deals with it
            {
                if (j.Stash == null) Pad.Steer(Vector3.zero);
                else if (Reach(j.Stash) == float.MaxValue) Done();   // its floor moved off: standing there, the pot burns
                else Put(j.Stash);
                return;
            }
            if (j.To == j.From) Done();   // a pot lifted off the heat (Brain.Cool): Tidy finds the place where it is least in the way
            else Put(j.To);
        }

        private void PickUp(Station from, Thing item)
        {
            if (item != null && item.On != null && item.On.Kind == Spot.Conveyor) { FromBelt(item); return; }
            if (from == null && item != null) from = item.On ?? Kitchen.Stations.Find(s => s.Pile == item.Go);
            GameObject target;
            if (from != null)
            {
                target = from.Pile != null ? from.Pile : from.Target;
                if (!Approach(from, target, from.Pos)) return;
            }
            else if (item != null && item.Loose && item.Go != null)
            {
                if (!ApproachLoose(item.Go)) return;
                target = item.Go;
            }
            else { Done(); return; }
            if (Time.time < nextPickup) return;   // the game ignores pick-ups this soon after the last
            if (Job != null && Job.Wait > 0f && item != null && NotDone(item)) { Still(from); return; }   // sent ahead: a press now lifts it half done
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (!Kitchen.WouldPickUp(Chef, scanned != null ? scanned : target)) { Fail(); return; }
            if (from != null && Against(from)) return;
            Press(from, false);
            nextPickup = Time.time + Chef.m_pickupDelay + 0.05f;
        }

        private float backedAt = -9f;

        // right against a station on a floor higher than his own (a lorry's side), what he takes comes to lie on its edge and lifts him off his feet, and the game has him drop it at
        // once, on to whatever is there: two of three so, none from a hand's breadth off. Some steps back then, and at it again: it is in reach before he touches it
        private bool Against(Station s)
        {
            Vector3 pos = Chef.transform.position;
            if (Time.time - backedAt < 1.5f || !s.Stand.Exists(c => Nav.Pos(c).y > pos.y + 0.25f)) return false;
            Vector3 way = pos - Brain.Footprint(s.Go).ClosestPoint(pos);
            way.y = 0f;
            float gap = way.magnitude;
            way = way.normalized;
            if (gap < 0.1f || gap > 0.62f || !Nav.Clear(pos + way * 0.4f, pos + way * 1.2f) || Nav.Hit(pos + way, 0f, Vector3.zero) < float.MaxValue) return false;
            backedAt = Time.time;
            dashWay = way;   // Tick keeps the stick there till then
            dashTill = Time.time + 0.2f;
            Pad.Steer(way);
            return true;
        }

        // the game's own word on the pot a bot was sent ahead for
        private static bool NotDone(Thing t)
        {
            if (t.On == null) return false;
            if (t.On.Kind == Spot.Cooker && t.Cook != null) return !t.Cook.IsCooked();
            if (t.On.Kind == Spot.Mixer && t.Mix != null) return !t.Mix.IsMixed();
            return false;
        }

        private void Put(Station to)
        {
            if (to == null || !Brain.SauceOk(to, Kitchen.Held(Chef))) { Done(); return; }
            if (to.Item != null && Kitchen.KindOf(Kitchen.Held(Chef)) == Kind.Can) { Dose(to, Kitchen.Held(Chef)); return; }
            if (!Approach(to, to.Target, to.Pos)) { helmWait = -1f; return; }
            // a ticket served meanwhile by another plate: this one would go out as a failed dish and break the combo
            if (to.Kind == Spot.Pass && !Kitchen.Serves(Kitchen.Held(Chef))) { Done(); return; }
            Thing pot = to.Item != null && Kitchen.KindOf(Kitchen.Held(Chef)) == Kind.Plate ? Kitchen.ThingOf(to.Item) : null;
            // the plate is here for the pot's food, which only comes once it is done; and never out from under a player who just turned to it
            if (pot != null && (NotDone(pot) || (to.BusyBy != null && !Team.IsBot(to.BusyBy.gameObject)))) { Still(to); return; }
            // the press is read a frame later: in a dash the chef may face the pass by then, and an unfinished plate breaks the combo
            if (to.Kind != Spot.Pass && Chef.IsDashing() && Kitchen.KindOf(Kitchen.Held(Chef)) == Kind.Plate && !Kitchen.Serves(Kitchen.Held(Chef)) && Kitchen.Stations.Exists(s => s.Kind == Spot.Pass && Flat(s.Pos, Chef.transform.position) < 2.5f)) { Still(to); return; }
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            bool goes = Kitchen.WouldPlace(Chef, scanned != null ? scanned : to.Target);
            // sent over by a belt, and something rides by just there: a plate takes the food out of a pot put down on it. In a moment it has gone on
            if (to.Kind == Spot.Conveyor && Job.Why.StartsWith("qua băng") && (!goes || to.Attach.InspectItem() != null))
            {
                if (helmWait < 0f) helmWait = Time.time;
                if (Time.time - helmWait < 2f) { Still(to); return; }
                goes = false;
            }
            helmWait = -1f;
            if (!goes)
            {
                if (to.Button != null && !Kitchen.CanPress(to.Button, null)) { Still(to); return; }   // the guillotine is at work: it takes nothing till it is done
                if (pot != null && to.Kind != Spot.Counter) Brain.Refused(pot.Go);
                Fail();
                return;
            }
            Press(to, true);
        }

        private void Press(Station at, bool place)
        {
            Still(at);
            sigHeld = Kitchen.Held(Chef);
            sigHeldCount = Count(sigHeld);
            checkAt = at;
            sigOn = at != null && at.Attach != null ? at.Attach.InspectItem() : null;   // a sauce dispenser has none
            sigOnCount = Count(sigOn);
            sigHeat = Kitchen.HeatOf(at);
            placing = place;
            checking = true;
            checkUntil = Time.time + 0.7f;
            Pad.Pickup.Tap();
        }

        // stay put at a station: on a walkway lean into the station and against the push, or it carries the chef off; a dash still running does too
        private void Still(Station at)
        {
            Vector3 drift = Nav.DriftAt(Chef.transform.position);
            if (at == null || (drift == Vector3.zero && !Chef.IsDashing())) { Pad.Steer(Vector3.zero); return; }
            Pad.Steer(Crab(at.Pos - Chef.transform.position, drift));
        }

        // the stick direction whose run, with a walkway's push, goes straight along d (a chef always runs at full speed)
        private Vector3 Crab(Vector3 d, Vector3 drift)
        {
            d.y = 0f;
            if (drift == Vector3.zero || d.sqrMagnitude < 1e-6f) return d;
            d.Normalize();
            float b = Vector3.Dot(d, drift);
            float disc = b * b - drift.sqrMagnitude + Speed * Speed;
            if (disc < 0f)
            {
                // a push faster than a run (a gust): the run whose way comes nearest to d, the least carried off per metre gained
                Vector3 u = drift.normalized, p = d - u * Vector3.Dot(d, u);
                if (p.sqrMagnitude < 1e-6f) p = new Vector3(-u.z, 0f, u.x);
                return p.normalized * Mathf.Sqrt(drift.sqrMagnitude - Speed * Speed) - u * Speed;
            }
            float k = b + Mathf.Sqrt(disc);
            return d * k - drift;
        }

        private static int Count(GameObject go)
        {
            if (go == null) return -1;
            ServerIngredientContainer box = go.GetComponent<ServerIngredientContainer>();
            if (box != null)
            {
                int n = 0;   // what is inside a bun too: a sauce goes into the bun on the plate, and the plate's own count stays
                foreach (AssembledDefinitionNode a in box.GetContents()) { CompositeAssembledNode c = a as CompositeAssembledNode; n += c != null && c.m_composition != null ? 1 + c.m_composition.Length : 1; }
                return n;
            }
            ServerPlateStackBase stack = go.GetComponent<ServerPlateStackBase>();
            return stack != null ? 100 + stack.GetSize() : 0;
        }

        private void Check()
        {
            Still(checkAt);
            GameObject held = Kitchen.Held(Chef);
            GameObject on = checkAt != null && checkAt.Attach != null ? checkAt.Attach.InspectItem() : null;
            bool belt = !placing && checkAt != null && checkAt.Kind == Spot.Conveyor;   // the belt moves things on by itself: only the hands tell
            bool changed = held != sigHeld || Kitchen.HeatOf(checkAt) > sigHeat + 0.05f   // the bellows did their work
                || (!belt && (Count(held) != sigHeldCount || on != sigOn || Count(on) != sigOnCount));
            if (checkAt != null && checkAt.Pack != null && checkAt.Wearer == Chef)   // the backpack is on, the hands are as empty as before: the others fetch from it now
            {
                checking = false;
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": đeo " + checkAt);
                Done();
                return;
            }
            if (changed)
            {
                checking = false;
                fails = 0;
                if (belt && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": bắt trên băng " + (held != null ? held.name : "-"));
                if (placing && (Job == null || checkAt != Job.Stash))   // what it held is out of the way: on with the job
                {
                    if (Job != null && Job.Why != null && Job.Why.StartsWith(Brain.ByCounter)) { checkAt.Passed = Time.time; checkAt.Giver = this; }   // it rides on from here: not fetched back at once
                    if (Brain.Trace && Job != null && Job.Act == Act.Carry) Plugin.Log.LogInfo("máy " + (Index + 1) + ": xong " + Job.Why + ", ước " + guess.ToString("F1") + "s, thật " + (Time.time - givenAt).ToString("F1") + "s");
                    Done();
                    return;
                }
                picked = held;
                phase = Phase.Walk;
                goalsFor = null;
                return;
            }
            if (Time.time > checkUntil)
            {
                checking = false;
                if (!belt) { Fail(); return; }
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": lỡ băng " + Job);
                Done();   // it rides on: caught further down, or by another bot (no ban)
            }
        }

        /// <summary>Chop at a board or wash at a sink: hold Use while the work goes on.</summary>
        private void Work()
        {
            Station s = Job.To;
            if (Kitchen.Held(Chef) != null) { Pad.Steer(Vector3.zero); return; }
            bool finished;
            if (Job.Act == Act.Chop)
            {
                GameObject item = s.Attach.InspectItem();
                ServerWorkableItem w = item != null ? item.GetComponent<ServerWorkableItem>() : null;
                finished = w == null || w.HasFinished();
            }
            else finished = Kitchen.SinkPlates(s) == 0;
            if (finished) { Done(); return; }
            if (!Approach(s, s.Target, s.Pos, true)) { Pad.Use.Hold(false); return; }
            Still(s);
            if (Chef.GetCurrentlyInteracting() != null) { lastWorking = Time.time; Pad.Use.Hold(true); return; }
            // not working yet (or it stopped): press again, with a release in between
            if (Pad.Use.Held && Time.time - lastWorking > 0.6f) { Pad.Use.Hold(false); lastWorking = Time.time; }
            else if (!Pad.Use.Held) Pad.Use.Hold(true);
        }

        private void Spray()
        {
            Job j = Job;
            GameObject ext = j.Item != null ? j.Item.Go : null;
            if (ext == null) { Done(); return; }
            GameObject held = Kitchen.Held(Chef);
            if (held != null && held != ext)
            {
                if (j.Stash == null) { Pad.Steer(Vector3.zero); return; }
                if (Reach(j.Stash) == float.MaxValue) { Done(); return; }   // its floor moved off: a bot with free hands goes instead
                Put(j.Stash);
                return;
            }
            if (held == null) { PickUp(j.Item.On, j.Item); return; }
            Vector3 pos = Chef.transform.position;
            Vector3 aim;
            if (!SprayAt(j, out aim))
            {
                if (j.To == null && Brain.FireAfar(this, j)) { ReleaseUse(); Pad.Steer(Vector3.zero); } else Done();   // with it in hand till the floor lies beside the fire
                return;
            }
            float best = Flat(aim, pos);
            int here = Nav.Index(pos);
            bool past = Nav.Carries && Mathf.Abs(aim.y - pos.y) > 0.6f;   // the game counts the height too: from a floor that has gone up or down the jet goes past
            if (best > 2.4f || past || (j.To != null && here >= 0 && Shielded(here, j.To)) || !Pad.Use.Held && (here < 0 || !Nav.Open(here)))
            {
                ReleaseUse();
                if (goalsFor == null || !(goalsFor is Vector3) || Flat((Vector3)goalsFor, aim) > 0.5f)
                {
                    goalsFor = aim;
                    goalCell = -1;
                }
                goals.Clear();
                goals.AddRange(s_jet);   // anew each time: floors rise and sink meanwhile
                if (!goals.Contains(here)) { Walk(); return; }
            }
            Jet(ext);
            // a fire is swept: a jet ends at the first thing in its way, and the pot on a burning stove stops it a hand short of the fire
            Pad.Steer(Quaternion.Euler(0f, j.To == null ? 20f * Mathf.Sin(Time.time * 4f) : 0f, 0f) * (aim - pos));
        }

        private static readonly List<int> s_jet = new List<int>();   // the cells what SprayAt found is sprayed from

        // spraying: the stick only turns the chef. A press the game missed: let go, and press again
        private void Jet(GameObject can)
        {
            if (!Pad.Use.Held || can.GetComponent<ServerSprayingUtensil>().IsSpraying()) lastWorking = Time.time;
            Pad.Use.Hold(Time.time - lastWorking < 0.6f);
        }

        /// <summary>From a can onto the plate that stands there. The game gives it to every plate in the jet that takes it, to each once (ServerIngredientSpray).</summary>
        private void Dose(Station to, GameObject can)
        {
            Thing plate = Kitchen.Things.Find(t => t.Kind == Kind.Plate && t.On == to);
            if (!Kitchen.PlateTakes(plate, can))   // it has it now, or it is gone
            {
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": xịt xong " + to);
                Done();
                return;
            }
            // not from where the jet goes on to another mug. shortcut: with one behind it on every side (two rows back to back) it waits till that one is gone; when a level needs more, spare only mugs whose ticket wants no cream
            foreach (int c in to.Stand) if (Spills(can, plate, Nav.Pos(c), to.Pos - Nav.Pos(c))) badStand[c] = Time.time + 1f;
            if (!Approach(to, to.Target, to.Pos)) { ReleaseUse(); return; }
            if (Time.time - phaseAt > 2f) { Fail(); return; }   // a chef with a plate stays in the jet's way
            Vector3 way = to.Pos - Chef.transform.position;
            way.y = 0f;
            bool aims = Vector3.Angle(Chef.transform.forward, way) < 10f;
            if (aims) Still(to); else Pad.Steer(way);
            if (aims && !Spills(can, plate, Chef.transform.position, way)) Jet(can); else ReleaseUse();
        }

        // the jet goes on behind the plate it is for: another that takes the cream would get it too, one in a chef's hands as well
        private static bool Spills(GameObject can, Thing plate, Vector3 from, Vector3 way)
        {
            return Kitchen.Things.Exists(t => t != plate && t.Kind == Kind.Plate && t.Go != null && OnLine(t.Pos, from, from + way.normalized * 2.2f) && Kitchen.PlateTakes(t, can));
        }

        /// <summary>What to spray: the dirty plates on the job's station, or the nearest fire this bot can get within reach of.</summary>
        internal bool SprayAt(Job j, out Vector3 fire)
        {
            fire = Vector3.zero;
            if (j.To != null)
            {
                fire = j.To.Pos;
                s_cells.Clear();
                Nav.Near(fire, 1.0f, 2.2f, s_cells);
                s_cells.RemoveAll(c => Shielded(c, j.To));
                s_jet.Clear();
                s_jet.AddRange(s_cells);
                return j.To.Item != null && Kitchen.KindOf(j.To.Item) == Kind.DirtyStack && Secs(s_cells) < float.MaxValue;
            }
            float best = float.MaxValue;
            foreach (Vector3 f in Kitchen.Fires)
            {
                s_cells.Clear();
                Nav.Near(f, 1.0f, 2.2f, s_cells);
                s_cells.RemoveAll(c => Mathf.Abs(Nav.Pos(c).y - f.y) > 1.5f);   // on a floor that sank: no jet gets down there
                float secs = Secs(s_cells);
                if (secs == float.MaxValue) { Nav.Around(f, 1.0f, 2.2f, s_cells); secs = Secs(s_cells); }   // from the floor that lies beside it
                if (secs == float.MaxValue) continue;
                float d = Flat(f, Chef.transform.position) + (secs < Brain.Near ? 0f : 100f);   // one it gets to now, before one on a floor that has yet to come
                if (d < best) { best = d; fire = f; s_jet.Clear(); s_jet.AddRange(s_cells); }
            }
            return best < float.MaxValue;
        }

        /// <summary>On a floor the game's clock moves (or drops) soon: off it first, with what it holds; then the job again.</summary>
        private bool Evacuate()
        {
            if (Called()) return true;
            int off = Field != null ? Nav.Ashore(Field, Speed, !fleeing && Job != null && phase == Phase.Walk ? goalCell : -1) : -1;
            if (off < 0 && Field != null) off = Nav.Aside(Field, Chef.transform.position, Speed, Before);
            if (off >= 0)
            {
                if (!fleeing && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": rời sàn sắp chìm ở " + Chef.transform.position.ToString("F1"));
                fleeing = true;
                ReleaseUse();
                if (goalsFor != this || !goals.Contains(off)) { goals.Clear(); goals.Add(off); goalsFor = this; goalCell = -1; }
                Walk();
                return true;
            }
            int aim = Field != null ? Nav.Leave(Chef.transform.position, Field, Speed) : -1;
            if (aim < 0)
            {
                if (fleeing) { fleeing = false; Reset(); }
                return false;
            }
            if (!fleeing && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": rời sàn sắp di chuyển ở " + Chef.transform.position.ToString("F1"));
            fleeing = true;
            ReleaseUse();
            Pad.Steer(Crab(Nav.Pos(aim) - Chef.transform.position, Nav.DriftAt(Chef.transform.position)));
            return true;
        }

        private float lendTill;

        /// <summary>Another chef comes for what is in the backpack this one wears: it turns its back to him and stands still, a moment at a time.
        /// (Where it chops or washes it does both anyway.)</summary>
        private bool Lends()
        {
            Station mine = Kitchen.PackOf(Chef);
            if (mine == null || phase != Phase.Walk || toss != null || hop != null || Time.time < shooUntil || (Job != null && Job.Act != Act.Carry)) return false;
            Vector3 pos = Chef.transform.position;
            int here = Nav.Index(pos);
            if (Nav.DriftAt(pos) != Vector3.zero || Nav.OnPiece(here)) return false;
            PlayerControls to = null;
            float near = 0.4f;   // seconds from it
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null || !b.Fetches(mine) || (Index < b.Index && Fetches(Kitchen.PackOf(b.Chef)))) continue;   // each wants what the other one wears: the first takes first
                float secs = b.Reach(mine);
                if (secs < near) { near = secs; to = b.Chef; }
            }
            foreach (PlayerControls h in Kitchen.Humans)   // a player goes behind it himself
                if (Kitchen.Held(h) == null && Flat(h.transform.position, pos) < 2f && Vector3.Angle(h.transform.forward, pos - h.transform.position) < 40f
                    && Vector3.Angle(Chef.transform.forward, pos - h.transform.position) < mine.Pack.m_pickupAngle * 0.5f) to = h;
            if (to == null) return false;
            if (Time.time > lendTill + 1f) lendTill = Time.time + 2.5f;
            if (Time.time > lendTill) return false;   // he doesn't get at it: a second of its own work first
            Vector3 away = pos - to.transform.position;
            away.y = 0f;
            if (Vector3.Angle(Chef.transform.forward, away) > mine.Pack.m_pickupAngle * 0.25f && !NearDeadly(here, 3)) Pad.Steer(away); else Halt();   // a chef who turns runs half a metre: not beside a drop
            return true;
        }

        // on its way to what is in this backpack
        private bool Fetches(Station pack) { return pack != null && Job != null && Job.From == pack && Kitchen.Held(Chef) == null; }

        /// <summary>No job, or giving way for a moment (Stuck): stay out of a player's way, and off the spots in front of stations, where others need to stand.</summary>
        private void Park()
        {
            Vector3 pos = Chef.transform.position;
            int here = Nav.Index(pos);
            if (refuge >= 0)
            {
                if (Time.time < shooUntil && passer.Going && passer.Gap(Nav.Pos(refuge)) < gap)
                {
                    if (Flat(Nav.Pos(refuge), pos) < 0.2f) { Halt(); return; }
                    if (goalsFor != this || goals.Count != 1 || goals[0] != refuge) { goals.Clear(); goals.Add(refuge); goalsFor = this; goalCell = -1; }
                    Walk();
                    return;
                }
                refuge = -1;
                shooUntil = 0f;
                goalsFor = null;
                return;
            }
            if (Job == null && Time.time > clearAt)   // one at work comes by here: out of its way before it is up against this one, and shoves it along
            {
                clearAt = Time.time + 0.2f;
                int aside;
                Bot by = Team.Bots.Find(b => b != this && b.Job != null && b.Going && Time.time > b.shooUntil && Flat(b.Chef.transform.position, pos) < 4f && b.Gap(pos) < 1f);
                if (by != null && Refuge(by, out aside) < float.MaxValue) { Yield(by, aside); return; }
            }
            PlayerControls near = null;
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, pos) < 1.5f) { near = h; break; }
            bool shooed = Time.time < shooUntil;
            bool leaves = (Brain.Moved(here) && Time.time - aboardAt > 5f) || (here >= 0 && Brain.KeepsOff(-1, here));   // the plan may do without its waiting for a think; or a press waits for him to be off what it takes away
            bool inWay = near != null || shooed || Brain.StandAll.Contains(here) || Nav.DriftAt(pos) != Vector3.zero || Nav.OnPiece(here) || leaves || Nav.Closet(here)   // a walkway carries an idle chef off
                || (here >= 0 && (Nav.Flags[here] & Nav.Portal) != 0);   // nor stand in a portal's mouth (a push sends it off)
            if (!inWay && goals.Count == 0) { Halt(); return; }
            if (inWay && Time.time > parkAt)
            {
                parkAt = Job != null ? shooUntil : Time.time + 0.6f;
                goals.Clear();
                bool aboard = Job == null && leaves;
                for (int far = 0; far < 2 && goals.Count == 0; far++)   // nothing close: look further
                {
                    s_cells.Clear();
                    if (aboard) ToShore(pos, 8f + 4f * far, far == 0 ? 5f : 0f);
                    else if (near != null) Nav.Near(near.transform.position, 2.2f + 1.5f * far, 3.2f + 3f * far, s_cells);
                    else Nav.Near(pos, far == 0 ? 0.5f : 2.5f, far == 0 ? 2.5f : 6f, s_cells);
                    foreach (int c in s_cells)
                        if ((Job != null || !Brain.StandAll.Contains(c)) && !Crowded(c) && Nav.Drift[c] == Vector2.zero && !Nav.OnPiece(c) && !Brain.Moved(c) && !Brain.KeepsOff(-1, c) && !Nav.Closet(c) && !Lilies.On(c) && (!shooed || !OnLine(Nav.Pos(c), shooFrom, shooTo, 1.2f))) goals.Add(c);
                }
                goalsFor = this;   // the spot it heads for stays while it is still one of these (Walk)
            }
            if (goals.Count == 0 || goals.Contains(here)) { goals.Clear(); Halt(); return; }
            Walk();
        }

        // off a floor the next press moves: it would shut him in, away from the work. The kitchen's own cells lie in other rows than that floor's; so many steps in from its edge, or he stands in the doorway
        private void ToShore(Vector3 pos, float reach, float steps)
        {
            Nav.Near(pos, 0f, reach, s_cells, -1);
            float edge = float.MaxValue;
            foreach (int c in s_cells) edge = Mathf.Min(edge, Field.Dist[c]);
            s_cells.RemoveAll(c => Field.Dist[c] == float.MaxValue || Field.Dist[c] < edge + steps);
        }

        // --- getting there --------------------------------------------------------------------------------------

        /// <summary>Walk to a stand cell of the station, turn to it, and say yes once the chef's scan picks it.</summary>
        private bool Approach(Station s, GameObject target, Vector3 face, bool use = false, bool wait = false)
        {
            Stop at = null;
            if (s.Stops.Count > 0) When(s, out at);
            bool coming = at != null && at.From > Time.time;   // not there yet: wait where it will be
            if (goalsFor != s || goalsMoved != (coming ? -1 : s.Moved + s.Overs) || (coming && Flat(goalsAt, at.Pos) > 0.3f))   // or it moved (a piece on the game's clock)
            {
                goals.Clear();
                goals.AddRange(coming ? at.Stand : s.Stand);
                goalsFor = s;
                goalsMoved = coming ? -1 : s.Moved + s.Overs;
                if (coming) goalsAt = at.Pos;
                goalCell = -1;
                phase = Phase.Walk;
            }
            int here = Nav.Index(Chef.transform.position);
            float bad;
            bool inGoal = goals.Contains(here) && !(badStand.TryGetValue(here, out bad) && bad > Time.time);   // a spot that failed: try another
            if (phase == Phase.Walk)
            {
                bool still = Pinned();
                float off = Kitchen.Held(Chef) != null && goalCell >= 0 ? Flat(Nav.Pos(goalCell), Chef.transform.position) : float.MaxValue;
                // what he holds may keep him out of the cell: near it he stands still, or is turned to the station and has it in the game's scan already
                if (!inGoal && !(still && off < 0.6f) && !(off < 0.75f && !goals.Contains(here) && Vector3.Angle(Chef.transform.forward, face - Chef.transform.position) < 60f && Kitchen.Targets(Chef, target))) { Walk(); return false; }
                if (coming && !Kitchen.Targets(Chef, target)) { Halt(); return false; }   // the look-ahead is a quarter of a second rough
                phase = Phase.Face;
                phaseAt = Time.time;
            }
            // pressed against the counter a chef is 0.6 m from a stand cell a row further back: still there
            if (!inGoal && (goalCell < 0 || Flat(Nav.Pos(goalCell), Chef.transform.position) > 0.75f)) { phase = Phase.Walk; return false; }
            // the game's scan takes what has its own spot nearest: the big pot's is in one corner, and from the others a counter beside the chef wins
            Vector3 d = (s.Pot != null || s.Going ? s.Go.transform.position : face) - Chef.transform.position;
            d.y = 0f;
            bool facing = Vector3.Angle(Chef.transform.forward, d) < 60f;
            if (facing && !Passing(d) && (use && s.Pot != null ? Kitchen.InteractableIs(Chef, s.Go) : (Kitchen.Targets(Chef, target) || (use && Kitchen.InteractableIs(Chef, s.Go))) && !(use && Kitchen.Pushes(Chef)))) return true;   // Pushes last: Targets has the game search again
            if (wait && Vector3.Angle(Chef.transform.forward, d) < 15f) return true;   // an empty belt cell is no scan target: face it and wait
            Vector3 drift = Nav.DriftAt(Chef.transform.position);
            if (facing && !wait && drift == Vector3.zero && Time.time - phaseAt > 0.4f && Kitchen.Held(Chef) != null && Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup == null && !Brink(d)) d = Slant(d);
            // a gap before the station, or a chef who has yet to turn the backpack on his back this way: once he faces it he waits for the scan
            bool brink = facing && (s.Wearer != null ? !Kitchen.WouldPickUp(Chef, s.Go) : drift == Vector3.zero && Brink(d));
            Pad.Steer(brink ? Vector3.zero : Crab(d, drift));   // turn; the counter stops the chef
            if (!wait && Time.time - phaseAt > 1.2f)
            {
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không nhắm được " + s + " (nhắm " + (Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup != null ? Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup.name : "-") + ")");
                if (here >= 0) badStand[here] = Time.time + 3f;
                if (goalCell >= 0) badStand[goalCell] = Time.time + 3f;
                phase = Phase.Walk;
                goalCell = -1;
                fails++;
                if (fails >= 4 && Job != null) { Brain.Ban(Job, this, 4f); Done(); }
            }
            return false;
        }

        // it pushes and stands still: what a chef holds hits a wall half a metre before its body would. That close to its place it is there
        private Vector3 movedTo;
        private float movedAt;
        private bool Pinned()
        {
            Vector3 pos = Chef.transform.position;
            if (!Pad.Steering || Flat(pos, movedTo) > 0.2f) { movedTo = pos; movedAt = Time.time; }   // a pan thrown back by the wall shakes him up to 0.14 m
            return Time.time - movedAt > 0.3f;
        }

        // sliding along the counters past the station in the middle of d: the game reads a press a frame later, at the next one
        private bool Passing(Vector3 d)
        {
            Vector3 v = Chef.Motion.GetVelocityXZ() * (Time.deltaTime + Time.fixedDeltaTime);
            bool x = Mathf.Abs(d.x) < Mathf.Abs(d.z);   // the way along the counter
            float now = x ? d.x : d.z, then = now - (x ? v.x : v.z);
            return Mathf.Abs(then) > 0.5f && Mathf.Abs(then) > Mathf.Abs(now);
        }

        private bool Brink(Vector3 d)
        {
            int over = Nav.Index(Chef.transform.position + d.normalized * 0.4f);
            return over >= 0 && (Nav.Flags[over] & Nav.Deadly) != 0;
        }

        // straight on, a plate in hand meets a wall level with the station's front and keeps the chef a metre off it, a hair beyond the game's scan; turned 50 degrees
        // aside its corner leads, and he gets 9 cm nearer. Aside is to the station's middle; about there, on to the side he is turned to
        private Vector3 Slant(Vector3 d)
        {
            Vector3 f = Chef.transform.forward;
            bool x = Mathf.Abs(d.x) < Mathf.Abs(d.z);   // the way along the counter
            float along = x ? d.x : d.z, side = 1.2f * Mathf.Sign(Mathf.Abs(along) > 0.5f ? along : x ? f.x : f.z);
            return x ? new Vector3(side, 0f, Mathf.Sign(d.z)) : new Vector3(Mathf.Sign(d.x), 0f, side);
        }

        private bool ApproachLoose(GameObject item)
        {
            Vector3 at = item.transform.position;
            if (!(goalsFor is GameObject) || (GameObject)goalsFor != item || Time.time > parkAt)
            {
                parkAt = Time.time + 0.5f;   // it may roll
                goals.Clear();
                Nav.Near(at, 0.3f, 0.9f, goals);
                goalsFor = item;
            }
            int here = Nav.Index(Chef.transform.position);
            if (Nav.Dives(at, 0.5f)) { Halt(); return false; }
            float bad;
            // turning to the item runs the chef at it too: in a cell inside the ring (the item keeps the chef's body
            // out of it, not its cell) it finishes turning instead of walking back out
            if ((badStand.TryGetValue(here, out bad) && bad > Time.time) || (!goals.Contains(here) && (here < 0 || Flat(at, Nav.Pos(here)) >= 0.3f))) { phase = Phase.Walk; Walk(); return false; }
            Vector3 d = at - Chef.transform.position;
            d.y = 0f;
            if (Vector3.Angle(Chef.transform.forward, d) < 25f)
            {
                Pad.Steer(Vector3.zero);
                ServerPlateStackBase pile = item.GetComponentInParent<ServerPlateStackBase>();   // any plate of it hands out the top one
                if (Kitchen.Targets(Chef, pile != null ? pile.gameObject : item)) return true;
                if (phase != Phase.Face) { phase = Phase.Face; phaseAt = Time.time; }
                else if (Time.time - phaseAt > 1.2f) Fail();   // from here the chef's scan picks something else
                return false;
            }
            Pad.Steer(d);
            return false;
        }

        private void Walk()
        {
            Vector3 pos = Chef.transform.position;
            if (hop != null) { Hop(pos); return; }
            if (fresh || goalCell < 0 || !goals.Contains(goalCell))
            {
                fresh = false;
                int before = goalCell;
                goalCell = -1;
                float best = float.MaxValue;
                foreach (int c in goals)
                {
                    if (!Free(c)) continue;
                    float d = Field.Dist[c];
                    if (d < best) { best = d; goalCell = c; }
                }
                // the spot it heads for stays unless another is clearly nearer: near-equal spots swap as the chef moves
                if (goalCell >= 0 && before >= 0 && before != goalCell && goals.Contains(before) && Free(before) && Field.Dist[before] < best + 2f) goalCell = before;
                waiting = false;
                if (goalCell < 0)   // every spot taken: go close and wait for one
                {
                    foreach (int c in goals)
                    {
                        float d = Field.Dist[c];
                        if (d < best) { best = d; goalCell = c; }
                    }
                    waiting = goalCell >= 0;
                }
                if (goalCell != before) { bestLeft = float.MaxValue; stuckFor = 0f; }
                Nav.Path(Field, goalCell, path);
                pathAt = 0;
                bestLeft = float.MaxValue;   // a new route counts its time to go afresh: going another way is no step back
            }
            if (goalCell < 0) { Halt(); return; }   // can't get there from here
            if (Brain.Unseen(pos) && !fleeing && Nav.DriftAt(pos) == Vector3.zero) { Halt(); stuckFor = 0f; return; }
            if (waiting && !fleeing && Flat(Nav.Pos(goalCell), pos) < 1.3f && Nav.DriftAt(pos) == Vector3.zero && !Nav.OnPiece(Nav.Index(pos)))   // never stand still on a walkway, or a moving floor
            {
                Halt();
                stuckFor = 0f;
                Vector3 spot = Nav.Pos(goalCell);
                foreach (Bot b in Team.Bots)   // an idle bot on the spot steps aside
                    if (b != this && b.Job == null && b.Chef != null && Flat(b.Chef.transform.position, spot) < 0.6f) { b.shooFrom = b.shooTo = spot; b.shooUntil = Time.time + 1f; }
                if (waitSince < 0f) waitSince = Time.time;
                if (Time.time - waitSince > 5f && Job != null) { Brain.Ban(Job, this, 3f); Done(); }   // still taken: do something else a while
                return;
            }
            waitSince = -1f;
            // on to or off a carrying floor only while the two still meet: the route is up to a think old. Not past a ride: its two ends never meet
            int end = path.Count, own = Nav.Index(pos);
            if (!Nav.Open(own)) own = Field.Start;   // on a raft's rim, past its last cells, he is over the water by the cells: he stood there for good, as if his floor had left him
            for (int i = pathAt; i < Mathf.Min(Nav.RideAt(Field, path, pathAt), pathAt + 6); i++)
            {
                int last = i > 0 ? path[i - 1] : own;
                bool over = Nav.LayerOf(last) != Nav.LayerOf(path[i]);
                if (!Nav.Parted(last, path[i]) && !(over && Brain.Goes(path[i])) && !Brain.KeepsOff(last, path[i]))
                {
                    if (over) { if (Opposed(own, last, path[i])) return; break; }   // these two meet: over there first
                    continue;
                }
                // first up to right behind the edge, if no chef is in the way: what only slides past is gone again before one from further off is over there. On ice he would not stop in time
                int wait = i - 1;
                while (wait >= pathAt && NearDeadly(path[wait], 1)) wait--;
                float near = Kitchen.Held(Chef) != null && Nav.Pos(path[i]).y > pos.y + 0.45f ? 0.7f : 0.2f;   // what he holds meets the side of a floor that is up half a metre before: he pushed on there, passed for stuck and lost the job
                if (wait >= pathAt && (Nav.Flags[path[wait]] & Nav.Ice) == 0 && Flat(Nav.Pos(path[wait]), pos) > near && !ChefOnLine(pos, Nav.Pos(path[wait]))) { end = wait + 1; break; }
                // not on the edge: there it stands half off the floor, and two with full hands push each other over
                int back = own >= 0 && NearDeadly(own, 1) ? Nav.NearestOpen(pos, c => Nav.LayerOf(c) == Nav.LayerOf(own) && !NearDeadly(c, 1)) : -1;
                Vector3 edge = Nav.Pos(last);
                if (back >= 0) Pad.Steer((Nav.Pos(back) - pos).normalized);
                else if (Flat(edge, pos) > 0.3f && Nav.Docks(last, path[i], pos) && Nav.Clear(pos, edge)) Pad.Steer((edge - pos).normalized);   // nor where that floor comes to lie: it shoves him along, off the ground's end
                else Halt();
                stuckFor = 0f;
                fresh = true;
                return;
            }
            Vector3 carrot = Nav.Pos(goalCell);
            int onto = goalCell;
            if (path.Count > 0)
            {
                // the path cell nearest the chef, then the farthest one ahead in a straight clear line
                int nearest = pathAt, lim = Nav.RideAt(Field, path, pathAt);   // never aim or look past a portal ride
                float nd = float.MaxValue;
                for (int i = pathAt; i < Mathf.Min(lim, pathAt + 8); i++)
                {
                    float d = Flat(Nav.Pos(path[i]), pos);
                    if (d < nd) { nd = d; nearest = i; }
                }
                pathAt = nearest;
                if (Board(pos, lim)) return;
                lim = Mathf.Min(lim, end);
                // at least the next cell: the nearest is often beside or behind the chef, and aiming there swings it to and fro
                int far = Mathf.Min(pathAt + 1, lim - 1), look = Nav.DriftAt(pos).sqrMagnitude > 9f ? 3 : 10;   // a fast walkway's turn: follow the path close
                for (int i = far + 1; i < Mathf.Min(lim, pathAt + look); i++)
                    if (Nav.Clear(pos, Nav.Pos(path[i])) && !ChefOnLine(pos, Nav.Pos(path[i])) && !Sinks(pos, Nav.Pos(path[i]), Speed)) far = i;
                carrot = Nav.Pos(path[far]);
                onto = path[far];
            }
            Vector3 dir = carrot - pos;
            dir.y = 0f;
            if (dir.magnitude < 0.05f) dir = Nav.Pos(goalCell) - pos;
            Vector3 drift = Nav.DriftAt(pos);
            // a fast walkway going this way carries the chef round its turns and to the way off: running there overshoots them
            // (once riding it rides a little further off the line, or near one angle it flips between riding and running)
            // (never against a face it is pressed to: the zero stick would hold it there). Where the route runs straight on
            // along it, the chef runs with it, twice as fast as riding, and back to riding a few cells before the bend
            riding = drift.sqrMagnitude > 9f && Vector3.Angle(dir, drift) < (riding ? 45f : 30f) && Nav.Open(Nav.Index(pos + drift.normalized * Nav.Cell))
                && (Nav.Flags[Mathf.Max(0, Nav.Index(pos))] & Nav.Belt) != 0;   // a wind has no turns to carry it round: run with it
            Vector3 run = riding ? dir.normalized : Ease(dir);
            int next = Nav.Index(pos + run * Mathf.Min(0.7f, dir.magnitude));   // no further than the route's own next cell, the way the chef really goes
            int under = Mathf.Max(0, Nav.Index(pos));
            bool gone = next >= 0 && (Nav.Flags[next] & Nav.Deadly) != 0;
            if ((Nav.Flags[under] & Nav.Ice) != 0)   // it takes more than a metre to stop there
                for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 4); i++) gone |= Nav.LayerOf(path[i]) == Nav.LayerOf(under) && (Nav.Flags[path[i]] & Nav.Deadly) != 0;
            if (gone && (Nav.Flags[under] & Nav.Deadly) == 0
                && drift == Vector3.zero   // never stand still on a walkway
                && Nav.LayerOf(onto) == Nav.LayerOf(under))   // over the seam of two floors lies a strip that is in neither's cells; Parted has just looked whether they still meet
            {
                Halt();   // the floor ahead went away since the route was made (stairs that vanish, a platform that left)
                fresh = true;
                return;
            }
            PlayerControls brink = drift == Vector3.zero && !fleeing && (Nav.Flags[under] & Nav.Deadly) == 0 && Flat(Nav.Pos(goalCell), pos) > 0.75f ? OnBrink(pos, run, dir.magnitude) : null;
            if (brink != null)
            {
                Bot b = Team.Bots.Find(o => o.Chef == brink);
                if (Time.time - heldAt > 1f && b != null && (b.Job == null || (b.Going && HeadOn(b.Chef, pos, dir))) && (b.refuge < 0 || b.passer != this)) { stuckFor = 1f; gained = 0f; }   // who gives way is settled now, not after a second
                heldAt = Time.time;
                Halt();
                Stuck(pos, dir, false);
                return;
            }
            int at = Nav.Index(pos);
            if (PadAhead(next, at, dir)) { Halt(); stuckFor = 0f; return; }   // a pad ahead goes down: wait on firm floor till it is back up
            if (Nav.Shut(path, pathAt)) { Halt(); stuckFor = 0f; return; }   // a counter in the way leaves in a moment
            bool ride = riding && !Straight(drift);
            // on ice: slow down for the route's end, and for a bend (the carrot short of it)
            bool ice = Glide(run, Flat(carrot, pos) + (Flat(carrot, Nav.Pos(goalCell)) < 0.05f ? 0f : 0.6f));
            // running with it goes along its push: Crab towards a carrot a cell or two ahead doubled each flip between grid rows into a shaking heading
            if (!ice) Pad.Steer(ride ? Vector3.zero : riding ? drift : Crab(run, drift));   // on a walkway, aim upstream of the target so the push and the run add up to the way there
            Stuck(pos, dir, ride);
            if (!ice) Dash(pos, dir);   // a dash on ice slides on far past where it lands
        }

        // another chef in the way of a straight walk from a to b: the route bends round it, a straight line would bump it
        private bool ChefOnLine(Vector3 a, Vector3 b)
        {
            foreach (PlayerControls h in Kitchen.Humans)
                if (OnLine(h.transform.position, a, b)) return true;
            foreach (Bot o in Team.Bots)
                if (o != this && o.Chef != null && OnLine(o.Chef.transform.position, a, b)) return true;
            return false;
        }

        // a jet ends at the first thing that stands on a station in its way
        private static bool Shielded(int cell, Station to)
        {
            return Kitchen.Stations.Exists(s => s != to && s.Item != null && OnLine(s.Pos, Nav.Pos(cell), to.Pos, 0.5f));
        }

        private static bool OnLine(Vector3 p, Vector3 a, Vector3 b, float within = 0.8f)   // two chefs' bodies
        {
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z), ap = new Vector2(p.x - a.x, p.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (ap - ab * t).magnitude < within;
        }

        private bool Free(int cell)
        {
            float bad;
            // from pad to pad: not on to one that goes under as it comes, or right after. From firm floor it waits for that at the edge (PadAhead)
            return !(badStand.TryGetValue(cell, out bad) && bad > Time.time) && !Crowded(cell) && !(onPad != null && Lilies.Down(cell, Secs(cell) + 0.6f)) && !Nav.Shaky(cell, Field, Job != null && (Job.Act == Act.Carry || Job.Act == Act.Spray) && Kitchen.Held(Chef) == null);   // empty hands: he comes to lift something (Fetch)
        }

        // The game turns a chef's run to the stick at once, so any flicker in the aim (a new route, the next cell
        // coming into sight) shows as a shake. Small changes ease in over a few frames; sharp ones (a reversal) don't.
        private Vector3 walkDir;
        private int walkFrame = -10;
        private bool riding;
        private Vector3 Ease(Vector3 dir)
        {
            dir.y = 0f;
            dir.Normalize();
            if (Time.frameCount - walkFrame <= 2 && Vector3.Angle(walkDir, dir) < 100f)
                dir = Vector3.Slerp(walkDir, dir, 1f - Mathf.Exp(-Time.deltaTime / 0.06f));
            walkDir = dir;
            walkFrame = Time.frameCount;
            return dir;
        }

        // the route runs on with the walkway's push for 5 more cells (2 m): run with it, and ride only the last of a stretch
        private bool Straight(Vector3 drift)
        {
            if (pathAt + 5 > path.Count) return false;
            Vector2 w = new Vector2(drift.x, drift.z);
            for (int i = pathAt; i < pathAt + 5; i++)
            {
                Vector2 v = Nav.Drift[path[i]];
                if (v.sqrMagnitude <= 9f || Vector2.Dot(v, w) < 0.94f * v.magnitude * w.magnitude) return false;
            }
            return true;
        }

        // Progress is the route's own walking time to the goal (walkways' push included) coming down, not the straight line: a
        // ride round a walkway loop goes away from the goal for a while, and calling that stuck stamped the walkway for everyone.
        // Under 40% of the time spent walking, over a second, is stuck: pinned, or carried back. A ride goes at the walkway's
        // speed, under half the run with it that route times count, so half its time is judged.
        private void Stuck(Vector3 pos, Vector3 dir, bool ride)
        {
            float left = Flat(Nav.Pos(goalCell), pos) / Nav.Cell;   // plain steps still to go
            if (pathAt < path.Count)   // the chef just set off from the route's start counts from there, not from its next cell
                left = Field.Time[goalCell] - (pathAt == 0 && Flat(Nav.Pos(Field.Start), pos) < Flat(Nav.Pos(path[0]), pos) ? 0f : Field.Time[path[pathAt]]);
            if (bestLeft == float.MaxValue) { if (stuckFor == 0f) gained = 0f; }
            else gained += (bestLeft - left) * Nav.Cell / Speed;
            bestLeft = left;
            stuckFor += ride ? 0.5f * Time.deltaTime : Time.deltaTime;
            if (stuckFor < 1f) return;
            bool slow = gained < 0.4f * stuckFor;
            stuckFor = 0f;
            gained = 0f;
            if (!slow) { yielded = 0; return; }
            // head-on in a narrow way: a player goes first, then the lower number, which keeps going a while
            PlayerControls ahead = Kitchen.Humans.Find(h => HeadOn(h, pos, dir));
            foreach (Bot b in Team.Bots)
            {
                bool stands = b.waitSince >= 0f || (b.hop != null && b.hop.Gun != null);   // for its spot to be free, or its turn in a cannon
                bool idle = b.Job == null && b.Chef != null && !b.Chef.m_bRespawning && Gap(b.refuge >= 0 ? Nav.Pos(b.refuge) : b.Chef.transform.position) < 1.3f;   // one that stands clear of its way, or is off to where it will (Refuge): something else holds this one up
                if (b == this || !(b.Going || idle) || !HeadOn(b.Chef, pos, dir, stands || idle || Time.time - b.heldAt < 0.1f)) continue;
                if (Settle(b, stands)) return;
                if (!b.Going) continue;   // round it
                if (b.Index > Index && ++yielded < 4) return;
                ahead = b.Chef;
            }
            yielded = 0;
            // something in the way the grid doesn't know about (a chef, a dropped pot): route around it a while
            stuckCount++;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": kẹt ở " + pos.ToString("F1") + " băng " + Nav.DriftAt(pos).ToString("F1"));
            // a chef in the way moves on and Sense prices chefs for all bots already (shared, those piled up stucks): only this bot avoids it
            bool chef = ahead != null;
            foreach (PlayerControls h in Kitchen.Humans) chef |= Flat(h.transform.position, pos) < 1.5f;
            foreach (Bot b in Team.Bots) chef |= b != this && b.Chef != null && Flat(b.Chef.transform.position, pos) < 1.5f;
            for (int i = pathAt; i < Mathf.Min(Nav.RideAt(Field, path, pathAt), pathAt + 3); i++)   // not past a portal ride: its landing prices every ride there
                if (chef) blocked[path[i]] = Time.time + 2.5f;
                else
                {
                    Nav.Stuck(path[i]);
                    if (stuckCount >= 2 && !Kitchen.Humans.Exists(h => Flat(h.transform.position, pos) < 2.3f) && !Team.Bots.Exists(b => b != this && b.Chef != null && Flat(b.Chef.transform.position, pos) < 2.3f)) Tight(path[i]);   // two with full hands touch at up to 2.1 m
                }
            Sense();
            if (stuckCount >= 5 && Job != null) { Brain.Ban(Job, this, 3f); Done(); }
            else if (ahead != null)   // there may be no way round it: off its line till it is past
            {
                Aside(ahead);
                foreach (Bot b in Team.Bots) if (b.Chef == ahead) b.stuckFor = b.gained = 0f;   // its way opens only now: a whole second to get through, or it turns back as well
            }
        }

        // by what is held: cells it doesn't get round with it (a sack of flour in a bend sticks out further than a chef), till when
        private static readonly Dictionary<string, Dictionary<int, float>> s_tight = new Dictionary<string, Dictionary<int, float>>();
        private static Nav s_tightOf;
        private void Tight(int cell)
        {
            GameObject held = Kitchen.Held(Chef);
            if (held == null) return;
            if (s_tightOf != Nav) { s_tightOf = Nav; s_tight.Clear(); }
            Dictionary<int, float> cells;
            if (!s_tight.TryGetValue(held.name, out cells)) s_tight[held.name] = cells = new Dictionary<int, float>();
            cells[cell] = Time.time + 60f;
        }

        // on its way somewhere: for a job, or with none out of others' way
        private bool Going { get { return Chef != null && phase == Phase.Walk && goals.Count > 0; } }

        // how near this bot still comes to a place
        private float Gap(Vector3 p)
        {
            float d = Flat(Chef.transform.position, p);
            for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 25); i++) d = Mathf.Min(d, Flat(Nav.Pos(path[i]), p));
            return d;
        }

        // the nearest spot where this chef lets the other by, on its own side of it, and the way there; float.MaxValue: none
        private float Refuge(Bot by, out int cell)
        {
            cell = -1;
            float best = float.MaxValue;
            Vector3 pos = Chef.transform.position, his = by.Chef.transform.position;
            if (Field == null) return best;
            int here = Nav.Index(pos);
            bool moving = Nav.OnPiece(here);
            float room = met == by && by.met == this && Time.time - metAt < 3f ? 1.6f : 0.9f;   // the second time these two meet: there was no getting past him
            List<int> way = new List<int>();
            s_cells.Clear();
            Nav.Near(pos, 0f, 8f, s_cells);
            foreach (int c in s_cells)
            {
                if (Field.Dist[c] >= best || Nav.LayerOf(c) != Nav.LayerOf(here) || Crowded(c) || Nav.Drift[c] != Vector2.zero || (Nav.OnPiece(c) && !moving) || Nav.Closet(c) || Lilies.On(c) || by.Gap(Nav.Pos(c)) < 1.3f) continue;   // nor on another floor: back over the gap with the other at his heels, one shoves the other off its edge
                Nav.Path(Field, c, way);
                if (way.Exists(w => !Nav.Open(w) || Flat(Nav.Pos(w), his) < Mathf.Min(room, Flat(pos, his) - 0.1f))) continue;   // beyond it, or through a door still shut
                best = Field.Dist[c];
                cell = c;
            }
            return best;
        }

        private void Yield(Bot to, int cell)
        {
            if (Job != null)   // one without a job only makes way
            {
                again = to.again = met == to && to.met == this && Time.time - metAt < 3f ? again + 1 : 0;
                met = to;
                to.met = this;
                metAt = to.metAt = Time.time;
                if (again >= 4) { Brain.Ban(Job, this, 3f); Done(); return; }   // its way leads through where the other works, which it shoved off its spot each time it came back
            }
            passer = to;
            refuge = cell;
            gap = to.Gap(Nav.Pos(cell)) + 0.3f;
            shooUntil = Time.time + 6f;
            stuckFor = gained = to.stuckFor = to.gained = 0f;   // its way opens only now
            to.refuge = -1;
            to.shooUntil = 0f;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": nhường máy " + (to.Index + 1) + " ở " + Chef.transform.position.ToString("F1") + ", lùi về " + Nav.Pos(cell).ToString("F1"));
        }

        // one of two that meet head-on goes aside: who has no job, else who has the shorter way off the other's route
        private bool Settle(Bot b, bool stands)
        {
            int mine, its;
            float back = Refuge(b, out mine), other = b.Refuge(this, out its);
            bool me = (Job == null) == (b.Job == null) ? back < other || (back == other && b.Index < Index) : Job == null || its < 0;
            if (mine >= 0 && !stands && me) { Yield(b, mine); return true; }
            if (its < 0) return false;
            if (stands) b.hop = null;
            b.Yield(this, its);
            return true;
        }

        // another comes over the same water the other way: up against each other neither gets across before the floors part again, and one is shoved in. One goes aside at once
        private bool Opposed(int own, int last, int onto)
        {
            if (own < 0 || (Nav.Flags[own] & Nav.Deadly) != 0 || Nav.Water(last, onto) < 0.2f) return false;   // over it already, or no water there
            foreach (Bot b in Team.Bots) if (b != this && b.StepsOver(Nav.LayerOf(onto), Nav.LayerOf(last), Nav.Pos(onto))) return Settle(b, false) && (refuge >= 0 || goalCell < 0);   // < 0: it has just given its job up (Yield)
            return false;
        }

        // its route goes from one floor to another, near there, within its next steps, and they meet now
        private bool StepsOver(int from, int onto, Vector3 near)
        {
            if (!Going || refuge >= 0) return false;
            int last = Nav.Index(Chef.transform.position);
            if (last < 0 || (Nav.Flags[last] & Nav.Deadly) != 0) return false;
            for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 6); last = path[i++])
                if (Nav.LayerOf(last) == from && Nav.LayerOf(path[i]) == onto) return Flat(Nav.Pos(last), near) < 0.7f && !Nav.Parted(last, path[i]);
            return false;
        }

        // the chef right ahead whom a run on shoves over the edge behind him (a standing one is pushed along at 3 to 4 m/s), or who stops this one over the water between two floors
        private PlayerControls OnBrink(Vector3 pos, Vector3 way, float reach)
        {
            foreach (PlayerControls h in Kitchen.Humans) if (Brinks(h, pos, way, reach)) return h;
            foreach (Bot b in Team.Bots) if (b != this && b.Chef != null && Brinks(b.Chef, pos, way, reach)) return b.Chef;
            return null;
        }

        private bool Brinks(PlayerControls c, Vector3 pos, Vector3 way, float reach)
        {
            Vector3 at = c.transform.position, to = at - pos;
            if (c.m_bRespawning || Mathf.Abs(to.y) > 1f || to.sqrMagnitude > 9f) return false;
            to.y = 0f;
            float far = Vector3.Dot(to, way);
            if (far <= 0f || (to - way * far).magnitude > 0.7f || Vector3.Dot(c.Motion.GetVelocityXZ(), way) > 1f) return false;   // beside it, or off that way himself
            far -= 1f + (Kitchen.Held(Chef) != null ? 0.55f : 0f) + (Kitchen.Held(c) != null && Vector3.Dot(c.transform.forward, way) < 0f ? 0.55f : 0f);   // till they touch: what they hold is solid too
            if (far > 0f) return far < reach && Void(pos + way * far);
            Vector3 next = at + way * Nav.Cell;
            return Void(next) || (Nav.Open(Nav.Index(next)) && Void(next + way * Nav.Cell));   // a counter behind him holds him
        }

        private static bool Void(Vector3 p)
        {
            int c = Nav.Index(p);
            return c >= 0 && (Nav.Flags[c] & Nav.Deadly) != 0;
        }

        /// <summary>It has just put something in there: free in a moment, and right before it.</summary>
        internal bool Fills(Station s) { return checking && placing && checkAt == s; }

        /// <summary>It has just met the same bot head-on for the second time running: each may be nearer to the other's work (Assign).</summary>
        internal bool Tangled { get { return again > 0 && Time.time - metAt < 0.3f; } }

        // off the line of a chef who comes this way, for a second
        private void Aside(PlayerControls chef)
        {
            Vector3 pos = Chef.transform.position;
            shooFrom = chef.transform.position;
            shooTo = pos + (pos - shooFrom).normalized * 3f;
            shooUntil = Time.time + 1f;
            parkAt = 0f;
        }

        // a chef right ahead that runs at this one; what they carry is solid too: two with full hands touch at up to 2.1 m
        private static bool HeadOn(PlayerControls c, Vector3 pos, Vector3 dir, bool stands = false)
        {
            Vector3 to = c.transform.position - pos;
            to.y = 0f;
            return to.magnitude < 2.3f && Vector3.Dot(to.normalized, dir.normalized) > 0.3f && (stands || Vector3.Dot(to, c.Motion.GetVelocityXZ()) < 0f);
        }

        /// <summary>A dash whenever the game allows the next one and 1.2 m of the way are left. It is three times a run for 0.3 s,
        /// the stick turns it like a run (round in under 1 m), and a counter only stops it: on plain floor it follows the route.</summary>
        private void Dash(Vector3 pos, Vector3 dir)
        {
            float left = (path.Count - pathAt) * Nav.Cell;
            if (Job == null || Time.time < nextDash || left < 1.2f || dir.magnitude < 1.2f || Nav.Seam(path, pathAt, 10) || !Pad.CanDash() || PadsShut(Speed) || PadsShut(3f * Speed) || (Nav.Rolling && (Nav.Struck(pos, dir.normalized * Speed, Before, true) || Crosses()))) return;   // a dash over a floor's edge overshoots it, one into a near bend swings wide, one at a lily pad that is down can't stop
            float turn = Vector3.Angle(Chef.transform.forward, dir);
            bool calm = Nav.Calm(path, pathAt, 10), ice = false;
            if (!calm)   // by a drop, on stairs or walkways: only straight on, and well short of the way's end
            {
                if (dir.magnitude < 3.2f || path.Count - pathAt < 10 || turn > 8f) return;
                if (Nav.DriftAt(pos) != Vector3.zero || Nav.DriftAt(pos + dir.normalized * 3f) != Vector3.zero) return;   // with a walkway's push a dash overshoots
                Vector3 land = pos + Chef.transform.forward * 4f;   // about where a dash ends
                if (!Nav.Clear(pos, land, true) || Sinks(pos, land, 3f * Speed) || Mathf.Abs(Nav.Pos(Nav.Index(land)).y - Nav.Pos(Nav.Index(pos)).y) > 0.3f) return;   // over a drop or down stairs it flies off
                int own = Nav.LayerOf(Mathf.Max(0, Nav.Index(pos)));
                for (float s = Nav.Cell; s < (ice ? 8f : 4f); s += Nav.Cell)   // on ice it slides on, 5.5 to 7.7 m in all, and can't be stopped: the same floor that far ahead, or something solid
                {
                    int c = Nav.Index(pos + Chef.transform.forward * s);
                    if (c < 0 || (Nav.Flags[c] & Nav.Deadly) != 0 || Nav.LayerOf(c) != own) return;
                    if (!Nav.Open(c)) break;
                    ice |= (Nav.Flags[c] & Nav.Ice) != 0;
                }
            }
            else if (turn > 45f || (left < 3.6f && !(goalsFor is Station))) return;   // no counter to stop it: not past the spot it heads for
            Vector3 end = pos + dir.normalized * Mathf.Min(left, ice ? 7.7f : 3.7f);
            foreach (PlayerControls h in Kitchen.Humans) if (InDash(h, pos, end, 2f, 2f)) return;
            foreach (Bot b in Team.Bots) if (b != this && b.Chef != null && InDash(b.Chef, pos, end, 1f, 1.2f)) return;
            nextDash = Time.time + 0.1f;   // until the game has taken the press (CanDash)
            if (!calm) { dashWay = Chef.transform.forward; dashTill = Time.time + 0.3f; }
            Pad.Dash.Tap();
        }

        // a chef right here, or one that comes by the way of a dash while it lasts (0.3 s): straight on from a to b, or round the route's bends
        private bool InDash(PlayerControls c, Vector3 a, Vector3 b, float here, float beside)
        {
            Rigidbody rb = c.GetComponent<Rigidbody>();
            Vector3 p = c.transform.position, step = rb != null ? rb.velocity * 0.1f : Vector3.zero;
            if (Flat(p, a) < here) return true;
            for (int k = 0; k < 4; k++, p += step)
            {
                if (OnLine(p, a, b, beside)) return true;
                for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 10); i++) if (Flat(p, Nav.Pos(path[i])) < beside) return true;
            }
            return false;
        }

        /// <summary>After the tick: a kill volume that travels across his way goes first; in its way already, he steps aside.</summary>
        internal void Dodge()
        {
            if (Chef == null || Nav == null || !Nav.Rolling || driving || Chef.m_bRespawning || !Chef.enabled || Chef.IsDashing()) return;
            Vector3 pos = Chef.transform.position, way = Pad.Way;
            bool goes = way != Vector3.zero && Nav.Clear(pos, pos + way);   // up against a counter he washes or chops at he stays where he is
            Vector3 held = Before;
            if (goes && Nav.Hit(pos + way * 0.35f * Speed, 0f, way.normalized * held.magnitude) < float.MaxValue && Crosses() && Nav.Hit(pos, 0f, held) == float.MaxValue) { stuckFor = 0f; Pad.Steer(Vector3.zero); return; }
            if (!Nav.Struck(pos, goes ? way * Speed : Vector3.zero, held)) return;
            if (goes && (fleeing ? goalsFor == this : Going) && path.Count > 0 && !Crosses() && !Crosses(0.15f)) return;   // only straight on: his route turns off in time. Sent back from the stairs beside its way he ran on ahead of it till it had him
            stuckFor = 0f;
            if (goes && !Nav.Struck(pos, Vector3.zero, held)) { Pad.Steer(Vector3.zero); return; }
            way = way == Vector3.zero ? Vector3.right : way.normalized;
            for (int k = 0; k < 16; k++)   // to where he is out of its way half a second on, else wherever he keeps ahead of it
            {
                Vector3 to = Quaternion.Euler(0f, 45f * (k % 2 == 0 ? k % 8 / 2 : -(k % 8 + 1) / 2), 0f) * way;
                if (k < 8 ? Nav.Struck(pos, to * Speed, held, false, 2f, 0.5f) || !Nav.Clear(pos, pos + to * 2.5f) : Nav.Struck(pos, to * Speed, held) || !Nav.Clear(pos, pos + to)) continue;
                Pad.Steer(to);
                return;
            }
        }

        // from him to what he holds: that goes under as he does, and takes him along
        private Vector3 Before { get { return Kitchen.Held(Chef) != null ? Chef.transform.forward * 0.7f : Vector3.zero; } }

        // on along his route, then standing at its end, he meets a kill volume that travels; late: so many seconds behind
        private bool Crosses(float late = 0f)
        {
            Vector3 at = Chef.transform.position, held = Before;
            float t = 0f;
            for (int i = pathAt; i < path.Count && t < 2.5f; i++)
            {
                Vector3 step = Nav.Pos(path[i]) - at;
                if (step.magnitude > 0.1f) held = step.normalized * held.magnitude;
                t += step.magnitude / Speed;
                at += step;
                if (Nav.Meets(at, t + late, held)) return true;
            }
            for (; t < 2.5f && path.Count > 0; t += 0.1f) if (Nav.Meets(at, t + late, held)) return true;
            return false;
        }

        /// <summary>Let go of Use. A release the game sees throws what the chef holds, so the bot claims it.</summary>
        private void ReleaseUse()
        {
            if (!Pad.Use.Held) return;
            Pad.Use.Hold(false);
            Pad.Use.ClaimReleaseEvent();   // only Use's release: the game's ClearEvents would also ignore Use until a release nobody claims
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
