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
    internal sealed class Bot
    {
        internal readonly PlayerControls Chef;
        internal readonly BotPad Pad;
        internal readonly int Index;
        internal Job Job;
        internal Nav.Field Field;

        private enum Phase { Walk, Face }
        private Phase phase;
        private float phaseAt, nextPickup, nextDash, parkAt;
        private int fails, stuckCount, yielded;

        private object goalsFor;
        private readonly List<int> goals = new List<int>();
        private readonly List<int> path = new List<int>();
        private int pathAt, goalCell = -1;
        private bool fresh, waiting;
        private float waitSince = -1f, shooUntil;
        private Vector3 shooFrom;
        private float bestLeft = float.MaxValue, stuckFor;

        private bool checking, placing;
        private float checkUntil;
        private GameObject sigHeld, sigOn, picked;
        private int sigHeldCount, sigOnCount;
        private Station checkAt;

        private float lastWorking;
        private readonly Dictionary<int, float> blocked = new Dictionary<int, float>();
        private readonly Dictionary<int, float> badStand = new Dictionary<int, float>();
        private static readonly List<int> s_cells = new List<int>();

        internal Bot(PlayerControls chef, int index)
        {
            Chef = chef;
            Index = index;
            Pad = new BotPad(chef);
        }

        /// <summary>The planner may hand out a new job (not in the middle of checking a press).</summary>
        internal bool Ready { get { return Chef != null && !checking && !Chef.m_bRespawning; } }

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
            Nav.Fill(Field, Chef.transform.position);
            fresh = true;
        }

        /// <summary>Seconds this bot needs for the job, or float.MaxValue when it can't get there.</summary>
        internal float Cost(Job j)
        {
            if (Field == null || Nav == null) return float.MaxValue;
            GameObject held = Kitchen.Held(Chef);
            bool holding = held != null && j.Item != null && j.Item.Go == held;
            float secs;
            switch (j.Act)
            {
                case Act.Chop:
                case Act.Wash:
                    return Reach(j.To);
                case Act.Spray:
                    Vector3 fire;
                    if (!SprayableFire(out fire)) return float.MaxValue;
                    secs = holding ? 0f : PickupCost(j);
                    if (secs == float.MaxValue) return secs;
                    return secs + Flat(j.Item.Pos, Chef.transform.position) / Speed;
            }
            if (holding) return Reach(j.To);
            secs = PickupCost(j);
            // no way on to where it goes (stairs that vanish): not now, or the bot fetches it and puts it down again.
            // A pot on the heat or a bowl on a mixer still comes off before it burns or over-mixes: Tidy puts it down on this side
            if (secs == float.MaxValue || j.To == null
                || (Reach(j.To) == float.MaxValue && (j.Item == null || j.Item.On == null || (j.Item.On.Kind != Spot.Cooker && j.Item.On.Kind != Spot.Mixer)))) return float.MaxValue;
            Vector3 from = j.From != null ? j.From.Pos : j.Item.Pos;
            return secs + 0.5f + Flat(from, j.To.Pos) * 1.3f / Speed;
        }

        private float PickupCost(Job j)
        {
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
            return s == null ? float.MaxValue : Secs(s.Stand);
        }

        private float Secs(List<int> cells)
        {
            float best = float.MaxValue, taken = float.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i];
                float d = Field.Dist[c];
                if (Crowded(c)) { if (d < taken) taken = d; continue; }
                if (d < best) best = d;
            }
            if (best == float.MaxValue && taken != float.MaxValue) return taken * Nav.Cell / Speed + 3f;   // wait for the spot
            return best == float.MaxValue ? best : best * Nav.Cell / Speed;
        }

        // kitchen chefs run at 6 m/s; ChefSkills can change it
        private float Speed { get { return Mathf.Max(1f, Chef.Movement.RunSpeed); } }

        // another chef stands there (a player's spot is never taken; bots just wait their turn). A player gets the
        // berth bots give each other: a wider one takes every spot at a crate from a player who stands off a cell's middle
        private bool Crowded(int cell)
        {
            Vector3 p = Nav.Pos(cell);
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, p) < 0.6f) return true;
            foreach (Bot b in Team.Bots)
                if (b != this && b.Chef != null && Flat(b.Chef.transform.position, p) < 0.6f) return true;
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
            Job = j;
            if (!same) Reset();
        }

        internal void Stop()
        {
            ReleaseUse();
            Pad.ReleaseAll();
            Job = null;
            checking = false;
            Reset();
        }

        private void Reset()
        {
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
        }

        private void Done()
        {
            Job = null;
            Reset();
            Pad.Steer(Vector3.zero);
        }

        private void Fail()
        {
            fails++;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không được (" + fails + ") " + Job);
            int here = Nav.Index(Chef.transform.position);
            if (here >= 0) badStand[here] = Time.time + 3f;
            if (fails >= 2 && Job != null)
            {
                Brain.Ban(Job, 4f);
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
            if (Chef.m_bRespawning || !Chef.enabled || !Pad.Live())
            {
                ReleaseUse();
                Pad.ReleaseAll();
                checking = false;
                phase = Phase.Walk;
                return;
            }
            if (checking) { Check(); return; }
            if (Job == null) { Park(); return; }
            switch (Job.Act)
            {
                case Act.Carry: Carry(); break;
                case Act.Chop:
                case Act.Wash: Work(); break;
                case Act.Spray: Spray(); break;
            }
        }

        private void Carry()
        {
            Job j = Job;
            GameObject held = Kitchen.Held(Chef);
            if (held == null)
            {
                if (j.Item != null && j.Item.Go == null) { Done(); return; }   // chopped, poured or served meanwhile
                PickUp(j.From, j.Item);
                return;
            }
            bool mine = (j.Item != null && held == j.Item.Go) || (j.Item == null && held == picked);
            if (!mine) { Pad.Steer(Vector3.zero); return; }   // the planner deals with what's in hand
            Put(j.To);
        }

        private void PickUp(Station from, Thing item)
        {
            if (from == null && item != null && item.On != null) from = item.On;
            GameObject target;
            if (from != null)
            {
                if (!Approach(from, from.Target, from.Pos)) return;
                target = from.Target;
            }
            else if (item != null && item.Loose && item.Go != null)
            {
                if (!ApproachLoose(item.Go)) return;
                target = item.Go;
            }
            else { Done(); return; }
            if (Time.time < nextPickup) return;   // the game ignores pick-ups this soon after the last
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (!Kitchen.WouldPickUp(Chef, scanned != null ? scanned : target)) { Fail(); return; }
            Press(from, false);
            nextPickup = Time.time + Chef.m_pickupDelay + 0.05f;
        }

        private void Put(Station to)
        {
            if (to == null) { Done(); return; }
            if (!Approach(to, to.Target, to.Pos)) return;
            // a ticket served meanwhile by another plate: this one would go out as a failed dish and break the combo
            if (to.Kind == Spot.Pass && !Kitchen.Serves(Kitchen.Held(Chef))) { Done(); return; }
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (!Kitchen.WouldPlace(Chef, scanned != null ? scanned : to.Target)) { Fail(); return; }
            Press(to, true);
        }

        private void Press(Station at, bool place)
        {
            Still(at);
            sigHeld = Kitchen.Held(Chef);
            sigHeldCount = Count(sigHeld);
            checkAt = at;
            sigOn = at != null ? at.Attach.InspectItem() : null;
            sigOnCount = Count(sigOn);
            placing = place;
            checking = true;
            checkUntil = Time.time + 0.7f;
            Pad.Pickup.Tap();
        }

        // stay put at a station: on a walkway lean into the station and against the push, or it carries the chef off
        private void Still(Station at)
        {
            Vector3 drift = Nav.DriftAt(Chef.transform.position);
            if (drift == Vector3.zero || at == null) { Pad.Steer(Vector3.zero); return; }
            Pad.Steer(Crab(at.Pos - Chef.transform.position, drift));
        }

        // the stick direction whose run, with a walkway's push, goes straight along d (a chef always runs at full speed)
        private Vector3 Crab(Vector3 d, Vector3 drift)
        {
            d.y = 0f;
            if (drift == Vector3.zero || d.sqrMagnitude < 1e-6f) return d;
            d.Normalize();
            float b = Vector3.Dot(d, drift);
            float k = b + Mathf.Sqrt(Mathf.Max(0f, b * b - drift.sqrMagnitude + Speed * Speed));
            return d * k - drift;
        }

        private static int Count(GameObject go)
        {
            if (go == null) return -1;
            ServerIngredientContainer box = go.GetComponent<ServerIngredientContainer>();
            if (box != null) return box.GetContentsCount();
            ServerPlateStackBase stack = go.GetComponent<ServerPlateStackBase>();
            return stack != null ? 100 + stack.GetSize() : 0;
        }

        private void Check()
        {
            Still(checkAt);
            GameObject held = Kitchen.Held(Chef);
            GameObject on = checkAt != null && checkAt.Attach != null ? checkAt.Attach.InspectItem() : null;
            bool changed = held != sigHeld || Count(held) != sigHeldCount || on != sigOn || Count(on) != sigOnCount;
            if (changed)
            {
                checking = false;
                fails = 0;
                if (placing) { Done(); return; }
                picked = held;
                phase = Phase.Walk;
                goalsFor = null;
                return;
            }
            if (Time.time > checkUntil)
            {
                checking = false;
                Fail();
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
                Put(j.Stash);
                return;
            }
            if (held == null) { PickUp(j.Item.On, j.Item); return; }
            Vector3 pos = Chef.transform.position;
            Vector3 fire;
            if (!SprayableFire(out fire)) { Done(); return; }
            float best = Flat(fire, pos);
            int here = Nav.Index(pos);
            if (best > 2.4f || !Pad.Use.Held && (here < 0 || !Nav.Open(here)))
            {
                ReleaseUse();
                if (goalsFor == null || !(goalsFor is Vector3) || Flat((Vector3)goalsFor, fire) > 0.5f)
                {
                    goals.Clear();
                    Nav.Near(fire, 1.0f, 2.2f, goals);
                    goalsFor = fire;
                    goalCell = -1;
                }
                if (!goals.Contains(here)) { Walk(); return; }
            }
            Pad.Use.Hold(true);    // spraying: the stick only turns the chef
            Pad.Steer(fire - pos);
        }

        /// <summary>The nearest fire this bot can get within spraying reach of.</summary>
        private bool SprayableFire(out Vector3 fire)
        {
            fire = Vector3.zero;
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

        /// <summary>No job: stay out of a player's way, and off the spots in front of stations, where others need to stand.</summary>
        private void Park()
        {
            Vector3 pos = Chef.transform.position;
            int here = Nav.Index(pos);
            PlayerControls near = null;
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, pos) < 1.5f) { near = h; break; }
            bool shooed = Time.time < shooUntil;
            bool inWay = near != null || shooed || Brain.StandAll.Contains(here) || Nav.DriftAt(pos) != Vector3.zero;   // a walkway carries an idle chef off
            if (!inWay && goals.Count == 0) { Pad.Steer(Vector3.zero); return; }
            if (inWay && Time.time > parkAt)
            {
                parkAt = Time.time + 0.6f;
                goals.Clear();
                for (int far = 0; far < 2 && goals.Count == 0; far++)   // nothing close: look further
                {
                    s_cells.Clear();
                    if (near != null) Nav.Near(near.transform.position, 2.2f + 1.5f * far, 3.2f + 3f * far, s_cells);
                    else Nav.Near(pos, far == 0 ? 0.5f : 2.5f, far == 0 ? 2.5f : 6f, s_cells);
                    foreach (int c in s_cells)
                        if (!Brain.StandAll.Contains(c) && !Crowded(c) && Nav.Drift[c] == Vector2.zero && (!shooed || Flat(Nav.Pos(c), shooFrom) > 1.2f)) goals.Add(c);
                }
                goalsFor = this;   // the spot it heads for stays while it is still one of these (Walk)
            }
            if (goals.Count == 0 || goals.Contains(here)) { goals.Clear(); Pad.Steer(-Nav.DriftAt(pos)); return; }   // on a walkway: lean against it
            Walk();
        }

        // --- getting there --------------------------------------------------------------------------------------

        /// <summary>Walk to a stand cell of the station, turn to it, and say yes once the chef's scan picks it.</summary>
        private bool Approach(Station s, GameObject target, Vector3 face, bool use = false)
        {
            if (goalsFor != s)
            {
                goals.Clear();
                goals.AddRange(s.Stand);
                goalsFor = s;
                goalCell = -1;
                phase = Phase.Walk;
            }
            int here = Nav.Index(Chef.transform.position);
            float bad;
            bool inGoal = goals.Contains(here) && !(badStand.TryGetValue(here, out bad) && bad > Time.time);   // a spot that failed: try another
            if (phase == Phase.Walk)
            {
                if (!inGoal) { Walk(); return false; }
                phase = Phase.Face;
                phaseAt = Time.time;
            }
            // pressed against the counter a chef is 0.6 m from a stand cell a row further back: still there
            if (!inGoal && (goalCell < 0 || Flat(Nav.Pos(goalCell), Chef.transform.position) > 0.75f)) { phase = Phase.Walk; return false; }
            Vector3 d = face - Chef.transform.position;
            d.y = 0f;
            bool facing = Vector3.Angle(Chef.transform.forward, d) < 60f;
            if (facing && (Kitchen.Targets(Chef, target) || (use && Kitchen.InteractableIs(Chef, s.Go)))) return true;
            Vector3 drift = Nav.DriftAt(Chef.transform.position);
            Pad.Steer(Crab(d, drift));   // turn; the counter stops the chef
            if (Time.time - phaseAt > 1.2f)
            {
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không nhắm được " + s + " (nhắm " + (Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup != null ? Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup.name : "-") + ")");
                if (here >= 0) badStand[here] = Time.time + 3f;
                phase = Phase.Walk;
                goalCell = -1;
                fails++;
                if (fails >= 4 && Job != null) { Brain.Ban(Job, 4f); Done(); }
            }
            return false;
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
                if (Kitchen.Targets(Chef, item)) return true;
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
            }
            if (goalCell < 0) { Pad.Steer(Vector3.zero); return; }   // can't get there from here
            if (waiting && Flat(Nav.Pos(goalCell), pos) < 1.3f && Nav.DriftAt(pos) == Vector3.zero)   // never stand still on a walkway
            {
                Pad.Steer(Vector3.zero);
                stuckFor = 0f;
                Vector3 spot = Nav.Pos(goalCell);
                foreach (Bot b in Team.Bots)   // an idle bot on the spot steps aside
                    if (b != this && b.Job == null && b.Chef != null && Flat(b.Chef.transform.position, spot) < 0.6f) { b.shooFrom = spot; b.shooUntil = Time.time + 1f; }
                if (waitSince < 0f) waitSince = Time.time;
                else if (Time.time - waitSince > 5f && Job != null) { Brain.Ban(Job, 3f); Done(); }   // still taken: do something else a while
                return;
            }
            waitSince = -1f;
            Vector3 carrot = Nav.Pos(goalCell);
            if (path.Count > 0)
            {
                // the path cell nearest the chef, then the farthest one ahead in a straight clear line
                int nearest = pathAt;
                float nd = float.MaxValue;
                for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 8); i++)
                {
                    float d = Flat(Nav.Pos(path[i]), pos);
                    if (d < nd) { nd = d; nearest = i; }
                }
                pathAt = nearest;
                // at least the next cell: the nearest is often beside or behind the chef, and aiming there swings it to and fro
                int far = Mathf.Min(pathAt + 1, path.Count - 1), look = Nav.DriftAt(pos).sqrMagnitude > 9f ? 3 : 10;   // a fast walkway's turn: follow the path close
                for (int i = far + 1; i < Mathf.Min(path.Count, pathAt + look); i++)
                    if (Nav.Clear(pos, Nav.Pos(path[i])) && !ChefOnLine(pos, Nav.Pos(path[i]))) far = i;
                carrot = Nav.Pos(path[far]);
            }
            Vector3 dir = carrot - pos;
            dir.y = 0f;
            if (dir.magnitude < 0.05f) dir = Nav.Pos(goalCell) - pos;
            Vector3 drift = Nav.DriftAt(pos);
            // a fast walkway going this way carries the chef, round its turns too: running on it overshoots them
            // (once riding it rides a little further off the line, or near one angle it flips between riding and running)
            // (never against a face it is pressed to: the zero stick would hold it there)
            riding = drift.sqrMagnitude > 9f && Vector3.Angle(dir, drift) < (riding ? 45f : 30f) && Nav.Open(Nav.Index(pos + drift.normalized * Nav.Cell));
            Vector3 run = riding ? dir.normalized : Ease(dir);
            int next = Nav.Index(pos + run * Mathf.Min(0.7f, dir.magnitude));   // no further than the route's own next cell, the way the chef really goes
            if (next >= 0 && (Nav.Flags[next] & Nav.Deadly) != 0 && (Nav.Flags[Mathf.Max(0, Nav.Index(pos))] & Nav.Deadly) == 0
                && drift == Vector3.zero)   // never stand still on a walkway
            {
                Pad.Steer(Vector3.zero);   // the floor ahead went away since the route was made (stairs that vanish, a platform that left)
                fresh = true;
                return;
            }
            Pad.Steer(riding ? Vector3.zero : Crab(run, drift));   // on a walkway, aim upstream of the target so the push and the run add up to the way there
            Stuck(pos, dir);
            Dash(pos, dir);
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

        private static bool OnLine(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 ab = new Vector2(b.x - a.x, b.z - a.z), ap = new Vector2(p.x - a.x, p.z - a.z);
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (ap - ab * t).magnitude < 0.8f;   // two chefs' bodies
        }

        private bool Free(int cell)
        {
            float bad;
            return !(badStand.TryGetValue(cell, out bad) && bad > Time.time) && !Crowded(cell);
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

        private void Stuck(Vector3 pos, Vector3 dir)
        {
            float left = Flat(Nav.Pos(goalCell), pos) + Mathf.Max(0, path.Count - pathAt) * Nav.Cell * 0.5f;
            if (left < bestLeft - 0.2f) { bestLeft = left; stuckFor = 0f; yielded = 0; return; }
            stuckFor += Time.deltaTime;
            if (stuckFor < 0.9f) return;
            stuckFor = 0f;
            bestLeft = left;
            // head-on with a walking bot in a narrow way: the higher number turns back, this one keeps going a while
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Index < Index || b.Job == null || b.phase != Phase.Walk || b.Chef == null) continue;
                Vector3 to = b.Chef.transform.position - pos;
                to.y = 0f;
                if (to.magnitude < 1.4f && Vector3.Dot(to.normalized, dir.normalized) > 0.3f && ++yielded < 4) return;
            }
            yielded = 0;
            // something in the way the grid doesn't know about (a chef, a dropped pot): route around it a while
            stuckCount++;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": kẹt ở " + pos.ToString("F1") + " băng " + Nav.DriftAt(pos).ToString("F1"));
            for (int i = pathAt; i < Mathf.Min(path.Count, pathAt + 3); i++) blocked[path[i]] = Time.time + 2.5f;
            Sense();
            if (stuckCount >= 5 && Job != null) { Brain.Ban(Job, 3f); Done(); }
        }

        private void Dash(Vector3 pos, Vector3 dir)
        {
            if (Time.time < nextDash || dir.magnitude < 3.2f || path.Count - pathAt < 10) return;
            if (Vector3.Angle(Chef.transform.forward, dir) > 8f || !Pad.CanDash()) return;
            Vector3 ahead = pos + dir.normalized * 3f;
            if (Nav.DriftAt(pos) != Vector3.zero || Nav.DriftAt(ahead) != Vector3.zero) return;   // with a walkway's push a dash overshoots
            Vector3 land = pos + Chef.transform.forward * 4f;   // about where a dash ends
            if (!Nav.Clear(pos, land, true) || Mathf.Abs(Nav.Pos(Nav.Index(land)).y - Nav.Pos(Nav.Index(pos)).y) > 0.3f) return;   // over a drop or down stairs it flies off
            foreach (PlayerControls h in Kitchen.Humans)
                if (Flat(h.transform.position, ahead) < 2.5f || Flat(h.transform.position, pos) < 2f) return;
            foreach (Bot b in Team.Bots)
                if (b != this && b.Chef != null && Flat(b.Chef.transform.position, ahead) < 2f) return;
            nextDash = Time.time + 1.5f;
            Pad.Dash.Tap();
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
