using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Plays one chef for the benchmark through a <see cref="ScriptedPad"/>: the game's own pick-up,
    /// chop, plate and serve, so the load is real play. The loop: take an ingredient from a crate,
    /// chop it on the chef's board, put it on a free plate, carry the plate to the serving hatch.
    /// Plates that come back are put out again. Steering follows the routes of a
    /// <see cref="KitchenMap"/>; a chef that makes no progress for 2 s dashes, then is moved on to
    /// its next cell, so a run never stalls.
    ///
    /// Cheap on purpose: everything it looks at comes from the <see cref="KitchenIndex"/> gathered
    /// while the kitchen loaded, routes are already worked out, and a frame of play allocates
    /// nothing, so the frames measured are the game's.
    /// </summary>
    internal sealed class ChefBrain
    {
        /// <summary>What to do on arrival.</summary>
        private enum Then { Press, Chop, PressThenChop, Serve, PressThenTake }

        internal readonly PlayerControls Chef;
        private readonly ScriptedPad pad = new ScriptedPad();
        private readonly KitchenIndex kitchen;
        private readonly ServerPickupItemSpawner crate;
        private readonly ServerAttachStation board;
        internal ServerPickupItemSpawner Crate { get { return crate; } }
        internal ServerAttachStation Board { get { return board; } }
        private readonly ServerPlayerAttachmentCarrier carrier;

        private bool moving;
        private Component target;
        private float[] route;
        private Then then;
        private float stuckFor, lastLeft = float.MaxValue, waitUntil, facingFor;
        private bool chopping, tap;
        private ServerWorkableItem chopped;   // what is being chopped, followed directly
        private float chopProgress, stalled;

        internal int Served { get; private set; }
        internal int Nudges { get; private set; }
        internal string Doing { get; private set; }

        internal ChefBrain(PlayerControls chef, KitchenIndex kitchen, ServerPickupItemSpawner crate, ServerAttachStation board)
        {
            Chef = chef;
            this.kitchen = kitchen;
            this.crate = crate;
            this.board = board;
            carrier = chef.GetComponent<ServerPlayerAttachmentCarrier>();
            // Alone, one player drives both chefs in turn and the game ignores the idle one's
            // stick; the demo has every chef played at once.
            chef.SetDirectlyUnderPlayerControl(true);
            pad.Attach(chef);
            Doing = "start";
        }

        internal void Release() { pad.Release(); }

        /// <summary>One frame of play, on game time.</summary>
        internal void Tick(float dt)
        {
            pad.Pickup.Down = false;
            pad.Dash.Down = false;
            if (tap) { pad.Pickup.Down = true; tap = false; return; }
            if (Time.unscaledTime < waitUntil) { pad.Steer(Chef, Vector3.zero); return; }

            if (chopping)
            {
                if (chopped == null)
                {
                    GameObject onBoard = kitchen.ItemOn(board);
                    chopped = onBoard != null ? onBoard.GetComponent<ServerWorkableItem>() : null;
                }
                if (chopped == null || KitchenIndex.IsHeld(chopped.gameObject) || chopped.HasFinished())
                {
                    pad.Use.Down = false;
                    pad.Steer(Chef, Vector3.zero);
                    chopping = false;
                    bool done = chopped != null && chopped.HasFinished();
                    chopped = null;
                    if (done) { Doing = "take chopped"; GoTo(board, Then.Press); }   // done: pick it up
                    return;                                                          // else think again
                }
                // Judged by the chopping itself: when it stops moving on (the other chef walked
                // through and shoved this one aside, or the chop didn't start), step back into the
                // board and press again; after 4 s, walk back to it from wherever the chef is.
                float progress = chopped.GetProgress();
                if (progress > chopProgress + 0.0001f) { chopProgress = progress; stalled = 0f; }
                else stalled += dt;
                if (stalled > 4f)
                {
                    pad.Use.Down = false;
                    chopping = false;
                    chopped = null;
                    Nudges++;
                    Doing = "chop";
                    GoTo(board, Then.Chop);
                    return;
                }
                if (stalled > 0.6f)
                {
                    Vector3 back = board.transform.position - Chef.transform.position;
                    pad.Steer(Chef, new Vector3(back.x, 0f, back.z));
                    pad.Use.Down = ((int)(stalled * 5f) & 1) == 0;
                }
                else
                {
                    pad.Steer(Chef, Vector3.zero);
                    pad.Use.Down = true;
                }
                return;
            }
            pad.Use.Down = false;

            if (!moving) Decide();
            if (moving) Walk(dt);
        }

        /// <summary>What to do next, from what the chef holds and what lies around.</summary>
        private void Decide()
        {
            GameObject held = carrier != null ? carrier.InspectCarriedItem() : null;
            if (held == null)
            {
                GameObject onBoard = kitchen.ItemOn(board);
                ServerWorkableItem work = onBoard != null ? onBoard.GetComponent<ServerWorkableItem>() : null;
                if (work != null && !work.HasFinished()) { Doing = "chop"; GoTo(board, Then.Chop); return; }
                if (onBoard != null) { Doing = "take chopped"; GoTo(board, Then.Press); return; }
                Doing = "crate";
                GoTo(crate, Then.Press);
                return;
            }
            ServerPlate plate = held.GetComponent<ServerPlate>();
            ServerIngredientContainer contents = held.GetComponent<ServerIngredientContainer>();
            if (plate != null && contents != null && contents.HasContents())
            {
                ServerPlateStation hatch = NearestHatch();
                if (hatch != null) { Doing = "serve"; GoTo(hatch, Then.Serve); return; }
            }
            if (plate != null)
            {
                ServerAttachStation free = FreeCounter();
                if (free != null) { Doing = "put plate out"; GoTo(free, Then.Press); return; }
            }
            ServerWorkableItem raw = held.GetComponent<ServerWorkableItem>();
            if (raw != null && !raw.HasFinished())
            {
                Doing = "to board";
                GoTo(board, Then.PressThenChop);
                return;
            }
            ServerAttachStation platePlace = FreePlate();
            if (platePlace != null) { Doing = "plate it"; GoTo(platePlace, Then.PressThenTake); return; }
            ServerAttachStation counter = FreeCounter();
            if (counter != null) { Doing = "set down"; GoTo(counter, Then.Press); return; }
            // Nothing to do this moment: look again shortly rather than every frame.
            waitUntil = Time.unscaledTime + 0.25f;
        }

        /// <summary>Presses pick-up/put-down once, then waits a moment: the game takes a few frames to
        /// put the item in the chef's hands (or down), and deciding before that would undo it.</summary>
        private void Press()
        {
            tap = true;
            waitUntil = Time.unscaledTime + 0.4f;
        }

        private void GoTo(Component where, Then next)
        {
            target = where;
            then = next;
            route = kitchen.Map.RouteTo(where.transform.position);
            moving = true;
            stuckFor = 0f;
            facingFor = 0f;
            lastLeft = float.MaxValue;
        }

        private void Arrive()
        {
            moving = false;
            switch (then)
            {
                case Then.Press: Press(); break;
                case Then.Chop: StartChopping(); break;
                case Then.PressThenChop: Press(); StartChopping(); break;
                case Then.Serve: Served++; Press(); break;
                case Then.PressThenTake: Press(); GoTo(target, Then.Press); break;
            }
        }

        private void StartChopping()
        {
            chopping = true;
            chopped = null;
            chopProgress = -1f;
            stalled = 0f;
        }

        private void Walk(float dt)
        {
            if (target == null) { moving = false; return; }
            Vector3 here = Chef.transform.position;
            Vector3 goal = target.transform.position;
            Vector2 flat = new Vector2(goal.x - here.x, goal.z - here.z);
            Vector3 next;
            float left;
            if (route == null || !kitchen.Map.Step(route, here, out next, out left))
            {
                next = goal;                                       // no route: straight at it
                left = flat.magnitude / KitchenMap.Cell;
            }
            if (left <= 0f || flat.magnitude < 0.9f)
            {
                // Face the target and act; the game picks what is in front of the chef.
                pad.Steer(Chef, new Vector3(flat.x, 0f, flat.y));
                Vector3 facing = Chef.transform.forward;
                facingFor += dt;
                if (Vector2.Angle(new Vector2(facing.x, facing.z), flat) < 30f || flat.magnitude < 0.6f || facingFor > 1.5f)
                {
                    pad.Steer(Chef, Vector3.zero);
                    Arrive();
                }
                return;
            }
            pad.Steer(Chef, new Vector3(next.x - here.x, 0f, next.z - here.z));

            // Progress is the walking distance left, so a route that bends away from the target
            // (round a counter) still counts as moving.
            if (left < lastLeft - 0.05f) { lastLeft = left; stuckFor = 0f; }
            else stuckFor += dt;
            if (stuckFor > 2f)
            {
                if (stuckFor - dt <= 2f) Nudges++;   // once per time stuck
                if (stuckFor < 2.5f) pad.Dash.Down = true;
                else
                {
                    Chef.transform.position = new Vector3(next.x, here.y, next.z);
                    stuckFor = 0f;
                }
            }
        }

        private ServerPlateStation NearestHatch()
        {
            ServerPlateStation best = null;
            float d = float.MaxValue;
            foreach (ServerPlateStation hatch in kitchen.Hatches)
            {
                if (hatch == null) continue;
                float e = (hatch.transform.position - Chef.transform.position).sqrMagnitude;
                if (e < d) { d = e; best = hatch; }
            }
            return best;
        }

        /// <summary>Where a clean, empty plate waits, nearest first: on a surface, or the stack
        /// of plates that came back.</summary>
        private ServerAttachStation FreePlate()
        {
            ServerAttachStation best = null;
            float d = float.MaxValue;
            ServerAttachStation[] stations = kitchen.Stations;
            for (int i = 0; i < stations.Length; i++)
            {
                ServerAttachStation s = stations[i];
                if (s == null) continue;
                GameObject item = s.InspectItem();
                if (item == null) continue;
                if (!kitchen.PlateReturn[i])
                {
                    if (item.GetComponent<ServerPlate>() == null) continue;
                    ServerIngredientContainer c = item.GetComponent<ServerIngredientContainer>();
                    if (c != null && c.HasContents()) continue;
                }
                float e = (s.transform.position - Chef.transform.position).sqrMagnitude;
                if (e < d) { d = e; best = s; }
            }
            return best;
        }

        /// <summary>An empty plain counter near the chef that isn't burning.</summary>
        private ServerAttachStation FreeCounter()
        {
            ServerAttachStation best = null;
            float d = float.MaxValue;
            ServerAttachStation[] stations = kitchen.Stations;
            for (int i = 0; i < stations.Length; i++)
            {
                ServerAttachStation s = stations[i];
                if (s == null || !kitchen.Plain[i] || s.HasItem()) continue;
                ServerFlammable burning = kitchen.StationFire[i];
                if (burning != null && burning.OnFire()) continue;
                float e = (s.transform.position - Chef.transform.position).sqrMagnitude;
                if (e < d) { d = e; best = s; }
            }
            return best;
        }
    }
}
