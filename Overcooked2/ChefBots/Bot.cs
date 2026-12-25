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
        private float waitSince = -1f, shooUntil;
        private Vector3 shooFrom, shooTo;
        private float bestLeft = float.MaxValue, stuckFor, gained;   // Stuck: route steps still to go last frame, walking time and route seconds gained this window

        private bool checking, placing, fleeing;
        private int goalsMoved;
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
            Nav.StampStuck(Field);
            Lilies.Stamp(Field);
            Field.Ride = Nav.Stranded(Chef.transform.position);
            Nav.Fill(Field, Chef.transform.position);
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
                    return Reach(j.To);
                case Act.Spray:
                    Vector3 aim;
                    if (!SprayAt(j, out aim)) return float.MaxValue;
                    secs = holding ? 0f : PickupCost(j);
                    if (secs == float.MaxValue) return secs;
                    return secs + Flat(j.Item.Pos, aim) / Pace;
            }
            if (holding) return Reach(j.To);
            secs = PickupCost(j);
            // no way on to where it goes (stairs that vanish): not now, or the bot fetches it and puts it down again.
            // A pot on the heat or a bowl on a mixer still comes off before it burns or over-mixes: Tidy puts it down on this side
            if (secs == float.MaxValue || j.To == null
                || (Reach(j.To) == float.MaxValue && (j.Item == null || j.Item.On == null || (j.Item.On.Kind != Spot.Cooker && j.Item.On.Kind != Spot.Mixer)))) return float.MaxValue;
            Station at = j.From != null ? j.From : j.Item.On;
            Vector3 from = at != null ? at.Pos : j.Item.Pos;
            float across = Nav.Across(from, j.To.Pos);   // through portals: the route, not the straight line
            if ((across < 0f || across == float.MaxValue) && at != null) across = Nav.Between(at, j.To, true);
            float leg = (across >= 0f && across < float.MaxValue ? across : Flat(from, j.To.Pos) * 1.3f) / Pace, to = Reach(j.To);
            if (to != float.MaxValue) leg = Mathf.Max(leg, to - secs);   // a route there from here is no longer than one by the pick-up
            return Mathf.Max(secs, j.Wait) + 0.5f + leg;   // sent ahead to a pot: not before it is done
        }

        internal float PickupCost(Job j)
        {
            float wait;
            if (j.Item != null && j.Item.On != null && j.Item.On.Kind == Spot.Conveyor) return CatchAt(j.Item, out wait) != null ? wait : float.MaxValue;
            if (j.From != null) return Reach(j.From);
            if (j.Item == null || j.Item.Holder != null) return float.MaxValue;
            if (j.Item.On != null) return Reach(j.Item.On);
            if (!j.Item.Loose) return float.MaxValue;
            s_cells.Clear();
            Nav.Near(j.Item.Pos, 0.3f, 0.9f, s_cells);
            return Secs(s_cells);
        }

        internal float Reach(Station s)
        {
            if (s == null) return float.MaxValue;
            float secs = Secs(s.Stand);
            // on a piece the game's clock moves: not when it moves before the bot is there and done
            return s.Clock >= 0 && s.Deck < 0 && s.Clock != Field.Ride && Nav.MovesIn(s.Clock) < secs * 1.3f + 3f ? float.MaxValue : secs;   // a carrying floor's own cells say when it is reachable
        }

        // the walk to the spot Walk heads for (the cheapest route; a free spot first), in seconds
        private float Secs(List<int> cells)
        {
            int best = -1, taken = -1;
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                if (Field.Dist[c] == float.MaxValue || Nav.Shaky(c, Field)) continue;
                if (Crowded(c)) { if (taken < 0 || Field.Dist[c] < Field.Dist[taken]) taken = c; }
                else if (best < 0 || Field.Dist[c] < Field.Dist[best]) best = c;
            }
            if (best >= 0) return Field.Time[best] * Nav.Cell / Pace;
            return taken >= 0 ? Field.Time[taken] * Nav.Cell / Pace + 3f : float.MaxValue;   // wait for the spot
        }

        // kitchen chefs run at 6 m/s; ChefSkills can change it
        private float Speed { get { return Mathf.Max(1f, Chef.Movement.RunSpeed); } }

        // what a way takes, dashes, starts and turns included (see Dash)
        private float Pace { get { return 1.3f * Speed; } }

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
            if (Job == null || Time.time < shooUntil) { Park(); return; }
            switch (Job.Act)
            {
                case Act.Carry: Carry(); break;
                case Act.Chop:
                case Act.Wash: Work(); break;
                case Act.Spray: Spray(); break;
                case Act.Catch: Catching(); break;
                case Act.Pilot: Pilot(); break;
                case Act.Press: Push(); break;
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
                if (c < 0 || !Nav.Open(c) || Nav.Drift[c] != Vector2.zero || Nav.OnPiece(c) || Lilies.On(c)) break;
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
            if (from == null && item != null && item.On != null) from = item.On;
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
            Press(from, false);
            nextPickup = Time.time + Chef.m_pickupDelay + 0.05f;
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
            if (!Approach(to, to.Target, to.Pos)) return;
            // a ticket served meanwhile by another plate: this one would go out as a failed dish and break the combo
            if (to.Kind == Spot.Pass && !Kitchen.Serves(Kitchen.Held(Chef))) { Done(); return; }
            Thing pot = to.Item != null && Kitchen.KindOf(Kitchen.Held(Chef)) == Kind.Plate ? Kitchen.ThingOf(to.Item) : null;
            // the plate is here for the pot's food, which only comes once it is done; and never out from under a player who just turned to it
            if (pot != null && (NotDone(pot) || (to.BusyBy != null && !Team.IsBot(to.BusyBy.gameObject)))) { Still(to); return; }
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (!Kitchen.WouldPlace(Chef, scanned != null ? scanned : to.Target))
            {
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
            if (changed)
            {
                checking = false;
                fails = 0;
                if (belt && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": bắt trên băng " + (held != null ? held.name : "-"));
                if (placing && (Job == null || checkAt != Job.Stash))   // what it held is out of the way: on with the job
                {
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
            if (!SprayAt(j, out aim)) { Done(); return; }
            float best = Flat(aim, pos);
            int here = Nav.Index(pos);
            if (best > 2.4f || (j.To != null && here >= 0 && Shielded(here, j.To)) || !Pad.Use.Held && (here < 0 || !Nav.Open(here)))
            {
                ReleaseUse();
                if (goalsFor == null || !(goalsFor is Vector3) || Flat((Vector3)goalsFor, aim) > 0.5f)
                {
                    goals.Clear();
                    Nav.Near(aim, 1.0f, 2.2f, goals);
                    goalsFor = aim;
                    goalCell = -1;
                }
                if (j.To != null) goals.RemoveAll(c => Shielded(c, j.To));
                if (!goals.Contains(here)) { Walk(); return; }
            }
            if (!Pad.Use.Held || ext.GetComponent<ServerSprayingUtensil>().IsSpraying()) lastWorking = Time.time;
            Pad.Use.Hold(Time.time - lastWorking < 0.6f);    // spraying: the stick only turns the chef. A press the game missed: let go, and press again
            // a fire is swept: a jet ends at the first thing in its way, and the pot on a burning stove stops it a hand short of the fire
            Pad.Steer(Quaternion.Euler(0f, j.To == null ? 20f * Mathf.Sin(Time.time * 4f) : 0f, 0f) * (aim - pos));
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
                return j.To.Item != null && Kitchen.KindOf(j.To.Item) == Kind.DirtyStack && Secs(s_cells) < float.MaxValue;
            }
            float best = float.MaxValue;
            foreach (Vector3 f in Kitchen.Fires)
            {
                s_cells.Clear();
                Nav.Near(f, 1.0f, 2.2f, s_cells);
                if (Secs(s_cells) == float.MaxValue) continue;
                float d = Flat(f, Chef.transform.position);
                if (d < best) { best = d; fire = f; }
            }
            return best < float.MaxValue;
        }

        /// <summary>On a floor the game's clock moves (or drops) soon: off it first, with what it holds; then the job again.</summary>
        private bool Evacuate()
        {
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

        /// <summary>No job, or giving way for a moment (Stuck): stay out of a player's way, and off the spots in front of stations, where others need to stand.</summary>
        private void Park()
        {
            Vector3 pos = Chef.transform.position;
            int here = Nav.Index(pos);
            PlayerControls near = null;
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, pos) < 1.5f) { near = h; break; }
            bool shooed = Time.time < shooUntil;
            bool inWay = near != null || shooed || Brain.StandAll.Contains(here) || Nav.DriftAt(pos) != Vector3.zero || Nav.OnPiece(here)   // a walkway carries an idle chef off
                || (here >= 0 && (Nav.Flags[here] & Nav.Portal) != 0);   // nor stand in a portal's mouth (a push sends it off)
            if (!inWay && goals.Count == 0) { if (!Glide(Vector3.zero, 0f)) Pad.Steer(Vector3.zero); return; }
            if (inWay && Time.time > parkAt)
            {
                parkAt = Job != null ? shooUntil : Time.time + 0.6f;
                goals.Clear();
                for (int far = 0; far < 2 && goals.Count == 0; far++)   // nothing close: look further
                {
                    s_cells.Clear();
                    if (near != null) Nav.Near(near.transform.position, 2.2f + 1.5f * far, 3.2f + 3f * far, s_cells);
                    else Nav.Near(pos, far == 0 ? 0.5f : 2.5f, far == 0 ? 2.5f : 6f, s_cells);
                    foreach (int c in s_cells)
                        if ((Job != null || !Brain.StandAll.Contains(c)) && !Crowded(c) && Nav.Drift[c] == Vector2.zero && !Nav.OnPiece(c) && !Lilies.On(c) && (!shooed || !OnLine(Nav.Pos(c), shooFrom, shooTo, 1.2f))) goals.Add(c);
                }
                goalsFor = this;   // the spot it heads for stays while it is still one of these (Walk)
            }
            if (goals.Count == 0 || goals.Contains(here)) { goals.Clear(); Pad.Steer(-Nav.DriftAt(pos)); return; }   // on a walkway: lean against it
            Walk();
        }

        // --- getting there --------------------------------------------------------------------------------------

        /// <summary>Walk to a stand cell of the station, turn to it, and say yes once the chef's scan picks it.</summary>
        private bool Approach(Station s, GameObject target, Vector3 face, bool use = false, bool wait = false)
        {
            if (goalsFor != s || goalsMoved != s.Moved)   // or it moved (a piece on the game's clock)
            {
                goals.Clear();
                goals.AddRange(s.Stand);
                goalsFor = s;
                goalsMoved = s.Moved;
                goalCell = -1;
                phase = Phase.Walk;
            }
            int here = Nav.Index(Chef.transform.position);
            float bad;
            bool inGoal = goals.Contains(here) && !(badStand.TryGetValue(here, out bad) && bad > Time.time);   // a spot that failed: try another
            if (phase == Phase.Walk)
            {
                if (!inGoal && !(Pinned() && Kitchen.Held(Chef) != null && goalCell >= 0 && Flat(Nav.Pos(goalCell), Chef.transform.position) < 0.6f)) { Walk(); return false; }
                phase = Phase.Face;
                phaseAt = Time.time;
            }
            // pressed against the counter a chef is 0.6 m from a stand cell a row further back: still there
            if (!inGoal && (goalCell < 0 || Flat(Nav.Pos(goalCell), Chef.transform.position) > 0.75f)) { phase = Phase.Walk; return false; }
            // the game's scan takes what has its own spot nearest: the big pot's is in one corner, and from the others a counter beside the chef wins
            Vector3 d = (s.Pot != null ? s.Go.transform.position : face) - Chef.transform.position;
            d.y = 0f;
            bool facing = Vector3.Angle(Chef.transform.forward, d) < 60f;
            if (facing && !Passing(d) && (Kitchen.Targets(Chef, target) || (use && Kitchen.InteractableIs(Chef, s.Go))) && !(use && Kitchen.Pushes(Chef))) return true;   // Pushes last: Targets has the game search again
            if (wait && Vector3.Angle(Chef.transform.forward, d) < 15f) return true;   // an empty belt cell is no scan target: face it and wait
            Vector3 drift = Nav.DriftAt(Chef.transform.position);
            Pad.Steer(Crab(d, drift));   // turn; the counter stops the chef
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
            if (!Pad.Steering || Flat(pos, movedTo) > 0.03f) { movedTo = pos; movedAt = Time.time; }
            return Time.time - movedAt > 0.15f;
        }

        // sliding along the counters past the station in the middle of d: the game reads a press a frame later, at the next one
        private bool Passing(Vector3 d)
        {
            Vector3 v = Chef.Motion.GetVelocityXZ() * (Time.deltaTime + Time.fixedDeltaTime);
            bool x = Mathf.Abs(d.x) < Mathf.Abs(d.z);   // the way along the counter
            float now = x ? d.x : d.z, then = now - (x ? v.x : v.z);
            return Mathf.Abs(then) > 0.5f && Mathf.Abs(then) > Mathf.Abs(now);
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
            if (goalCell < 0) { Pad.Steer(Vector3.zero); return; }   // can't get there from here
            if (waiting && Flat(Nav.Pos(goalCell), pos) < 1.3f && Nav.DriftAt(pos) == Vector3.zero && !Nav.OnPiece(Nav.Index(pos)))   // never stand still on a walkway, or a moving floor
            {
                if (!Glide(Vector3.zero, 0f)) Pad.Steer(Vector3.zero);
                stuckFor = 0f;
                Vector3 spot = Nav.Pos(goalCell);
                foreach (Bot b in Team.Bots)   // an idle bot on the spot steps aside
                    if (b != this && b.Job == null && b.Chef != null && Flat(b.Chef.transform.position, spot) < 0.6f) { b.shooFrom = b.shooTo = spot; b.shooUntil = Time.time + 1f; }
                if (waitSince < 0f) waitSince = Time.time;
                if (Time.time - waitSince > 5f && Job != null) { Brain.Ban(Job, this, 3f); Done(); }   // still taken: do something else a while
                return;
            }
            waitSince = -1f;
            // on to or off a carrying floor only while the two still meet: the route is up to a think old
            for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 3); i++)
                if (Nav.Parted(i > 0 ? path[i - 1] : Nav.Index(pos), path[i])) { Pad.Steer(Vector3.zero); stuckFor = 0f; fresh = true; return; }
            Vector3 carrot = Nav.Pos(goalCell);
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
                // at least the next cell: the nearest is often beside or behind the chef, and aiming there swings it to and fro
                int far = Mathf.Min(pathAt + 1, lim - 1), look = Nav.DriftAt(pos).sqrMagnitude > 9f ? 3 : 10;   // a fast walkway's turn: follow the path close
                for (int i = far + 1; i < Mathf.Min(lim, pathAt + look); i++)
                    if (Nav.Clear(pos, Nav.Pos(path[i])) && !ChefOnLine(pos, Nav.Pos(path[i])) && !Sinks(pos, Nav.Pos(path[i]), Speed)) far = i;
                carrot = Nav.Pos(path[far]);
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
            if (next >= 0 && (Nav.Flags[next] & Nav.Deadly) != 0 && (Nav.Flags[Mathf.Max(0, Nav.Index(pos))] & Nav.Deadly) == 0
                && drift == Vector3.zero)   // never stand still on a walkway
            {
                Pad.Steer(Vector3.zero);   // the floor ahead went away since the route was made (stairs that vanish, a platform that left)
                fresh = true;
                return;
            }
            int at = Nav.Index(pos);
            if (PadAhead(next, at, dir)) { if (!Glide(Vector3.zero, 0f)) Pad.Steer(Vector3.zero); stuckFor = 0f; return; }   // a pad ahead goes down: wait on firm floor till it is back up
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
            return !(badStand.TryGetValue(cell, out bad) && bad > Time.time) && !Crowded(cell) && !Nav.Shaky(cell, Field);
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
                if (b == this || b.Job == null || b.phase != Phase.Walk || b.Chef == null || !HeadOn(b.Chef, pos, dir)) continue;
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
                else Nav.Stuck(path[i]);
            Sense();
            if (stuckCount >= 5 && Job != null) { Brain.Ban(Job, this, 3f); Done(); }
            else if (ahead != null)   // there may be no way round it: off its line till it is past
            {
                Aside(ahead);
                foreach (Bot b in Team.Bots) if (b.Chef == ahead) b.stuckFor = b.gained = 0f;   // its way opens only now: a whole second to get through, or it turns back as well
            }
        }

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
        private static bool HeadOn(PlayerControls c, Vector3 pos, Vector3 dir)
        {
            Vector3 to = c.transform.position - pos;
            to.y = 0f;
            return to.magnitude < 2.3f && Vector3.Dot(to.normalized, dir.normalized) > 0.3f && Vector3.Dot(to, c.Motion.GetVelocityXZ()) < 0f;
        }

        /// <summary>A dash whenever the game allows the next one and 1.2 m of the way are left. It is three times a run for 0.3 s,
        /// the stick turns it like a run (round in under 1 m), and a counter only stops it: on plain floor it follows the route.</summary>
        private void Dash(Vector3 pos, Vector3 dir)
        {
            float left = (path.Count - pathAt) * Nav.Cell;
            if (Job == null || Time.time < nextDash || left < 1.2f || dir.magnitude < 1.2f || Nav.Seam(path, pathAt, 10) || !Pad.CanDash() || PadsShut(Speed) || PadsShut(3f * Speed)) return;   // a dash over a floor's edge overshoots it, one into a near bend swings wide, one at a lily pad that is down can't stop
            float turn = Vector3.Angle(Chef.transform.forward, dir);
            bool calm = Nav.Calm(path, pathAt, 10);
            if (!calm)   // by a drop, on stairs or walkways: only straight on, and well short of the way's end
            {
                if (dir.magnitude < 3.2f || path.Count - pathAt < 10 || turn > 8f) return;
                if (Nav.DriftAt(pos) != Vector3.zero || Nav.DriftAt(pos + dir.normalized * 3f) != Vector3.zero) return;   // with a walkway's push a dash overshoots
                Vector3 land = pos + Chef.transform.forward * 4f;   // about where a dash ends
                if (!Nav.Clear(pos, land, true) || Sinks(pos, land, 3f * Speed) || Mathf.Abs(Nav.Pos(Nav.Index(land)).y - Nav.Pos(Nav.Index(pos)).y) > 0.3f) return;   // over a drop or down stairs it flies off
            }
            else if (turn > 45f || (left < 3.6f && !(goalsFor is Station))) return;   // no counter to stop it: not past the spot it heads for
            Vector3 end = pos + dir.normalized * Mathf.Min(left, 3.7f);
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
