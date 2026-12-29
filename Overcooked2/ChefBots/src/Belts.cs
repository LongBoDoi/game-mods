using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Belts and the buttons that turn them. A belt cell hands its item on to the next spot (the game's own pick)
    /// once it has held it 1/speed seconds, so where and when an item will be is known: a bot waits at the first cell
    /// on its way it gets to in time and takes it as it passes. Where a part only comes on belts no bot reaches, a bot
    /// presses a button that turns one of them on to where bots do.
    /// </summary>
    internal static partial class Kitchen
    {
        internal struct Hop { internal Station At; internal float In, Out; }

        private static readonly FieldInfo AdjacentF = AccessTools.Field(typeof(ServerConveyorStation), "m_adjacentReceiver");
        private static readonly FieldInfo TurnStateF = AccessTools.Field(typeof(ServerTriggerAnimationOnConveyor), "m_state");
        private static readonly Dictionary<object, Station> s_receivers = new Dictionary<object, Station>();
        private static readonly Dictionary<GameObject, ServerTriggerAnimationOnConveyor> s_turners = new Dictionary<GameObject, ServerTriggerAnimationOnConveyor>();
        private static Dictionary<GameObject, KeyValuePair<Station, float>> s_since = new Dictionary<GameObject, KeyValuePair<Station, float>>(),
            s_sinceWas = new Dictionary<GameObject, KeyValuePair<Station, float>>();
        private static int s_sinceFrame = -1;

        // the spot a belt hands its item to: the game's own pick (GetAdjacentReceiver is wrong while a turntable turns)
        private static void ReadBelt(Station s)
        {
            s.Speed = Mathf.Max(0.05f, s.Belt.GetConveySpeed());   // a button may change it
            object rc = AdjacentF != null ? AdjacentF.GetValue(s.Belt) : s.Belt.GetAdjacentReceiver();
            Station n = null;
            if (rc != null && !s_receivers.TryGetValue(rc, out n))
            {
                Component c = rc as Component;
                s_receivers[rc] = n = c != null ? StationOf(c.gameObject) : null;
            }
            if (rc == null && s.OnGrid)   // a pass off the grid (star_2) takes what a belt brings all the same
            {
                n = PassOff(s.Grid.GetPosFromGridLocation(s.Belt.GetNextGridIndex()));
            }
            if (n != null) s.LedAt = Time.time;
            else if (Time.time - s.LedAt < 6f && !Stations.Exists(w => w.Moves.Contains(s))) n = s.Next;   // a lift leads nowhere while it is down for its next load: it is back in a moment, by itself. shortcut: Ride leaves out the wait for it (2 s), count it in where a bot must catch something behind a lift
            if (n != s.Next)
            {
                if (s.Next != null && Brain.Trace) Plugin.Log.LogInfo("băng " + s + " quay: " + s.Next + " -> " + (n != null ? n.ToString() : "-"));
                s.Alt = s.Next;
                s.Next = n;
            }
            s.Lost = rc != null && (n == null || n.Kind == Spot.Bin);
            // a turntable that stops while it turns (ServerTriggerAnimationOnConveyor.AllowConvey): busy till its turn is over
            ServerTriggerAnimationOnConveyor turner;
            if (!s_turners.TryGetValue(s.Go, out turner))
            {
                TriggerAnimationOnConveyor c = s.Go.GetComponent<TriggerAnimationOnConveyor>();
                s_turners[s.Go] = turner = c != null && c.m_stopWhileAnimating ? s.Go.GetComponent<ServerTriggerAnimationOnConveyor>() : null;
            }
            s.Turning = turner != null && TurnStateF != null && (TriggerAnimationOnConveyor.State)TurnStateF.GetValue(turner) != TriggerAnimationOnConveyor.State.Idle;
        }

        // when each belt item came onto its cell, carried over from the read before
        private static void Since(Thing t)
        {
            if (s_sinceFrame != Time.frameCount)
            {
                s_sinceFrame = Time.frameCount;
                Dictionary<GameObject, KeyValuePair<Station, float>> swap = s_sinceWas;
                s_sinceWas = s_since;
                s_since = swap;
                s_since.Clear();
            }
            KeyValuePair<Station, float> was;
            t.OnSince = s_sinceWas.TryGetValue(t.Go, out was) && was.Key == t.On ? was.Value : Time.time;
            s_since[t.Go] = new KeyValuePair<Station, float>(t.On, t.OnSince);
        }

        /// <summary>Where an item on a belt cell goes and when, in seconds from now: each cell holds it 1/speed s
        /// (ServerTabletopConveyenceReceiver.ConveyToMe), up to the last belt cell. A missing or full spot after that
        /// holds it there for good, and so does a queue up to it; a turntable mid-turn holds it till the turn is over
        /// (taken as for good: where it goes then is not known); a bin or a portal takes it.</summary>
        internal static void Ride(Station on, float onFor, List<Hop> route)
        {
            route.Clear();
            Station s = on;
            float t = 0f, stay = Mathf.Max(0.2f, 1f / on.Speed - onFor);
            while (s != null && s.Kind == Spot.Conveyor && route.Count < 40)
            {
                Station n = s.Next;
                bool held = s.Turning || (n == null ? !s.Lost : n.Kind == Spot.Conveyor ? Stays(n) : n.Kind != Spot.Bin && n.Item != null);
                Hop h;
                h.At = s;
                h.In = t;
                h.Out = held ? float.MaxValue : t + stay;
                route.Add(h);
                if (held || n == null || n.Kind != Spot.Conveyor) return;
                for (int k = 0; k < route.Count; k++) if (route[k].At == n) return;   // a loop: once round
                t += stay;
                stay = 1f / n.Speed;
                s = n;
            }
        }

        // a belt cell that takes nothing on: it turns, or its item stays (a cell takes an item only while empty,
        // AttachStation.CanAttachToSelf), up to a full end
        private static bool Stays(Station s)
        {
            for (int k = 0; k < 40 && s != null && s.Kind == Spot.Conveyor; k++)
            {
                if (s.Turning) return true;
                if (s.Item == null) return false;
                Station n = s.Next;
                if (n == null) return !s.Lost;
                if (n.Kind != Spot.Conveyor) return n.Kind != Spot.Bin && n.Item != null;
                s = n;
            }
            return false;
        }

        // what each button turns: the belts its triggers reach, or whose own animator they reach (community levels); and the guillotines it sets off
        private static void Wire()
        {
            s_receivers.Clear();
            s_turners.Clear();
            foreach (Station s in Stations)
            {
                if (s.Kind != Spot.Switch || s.Moves.Count > 0) continue;
                HashSet<GameObject> on = Brain.Reached(s.Go);
                foreach (Station b in Stations)
                {
                    AutoWorkstation m = b.Kind == Spot.Other || b.Kind == Spot.Blade ? b.Go.GetComponentInParent<AutoWorkstation>() : null;
                    if (m != null && on.Contains(m.gameObject)) { b.Kind = Spot.Blade; b.Machine = m.gameObject; b.Button = s; }
                    if (b.Kind != Spot.Conveyor) continue;
                    Animator a = b.Go.GetComponentInParent<Animator>();
                    if (on.Contains(b.Go) || (a != null && on.Contains(a.gameObject) && !Stations.Exists(o => o.Kind != Spot.Conveyor && o.Kind != Spot.Switch && o.Go.transform.IsChildOf(a.transform)))) s.Moves.Add(b);   // a room it moves takes its belts along
                }
                if (Brain.Trace && s.Moves.Count > 0) Plugin.Log.LogInfo("nút " + s + " quay: " + string.Join(", ", s.Moves.ConvertAll(m => m.ToString()).ToArray()));
            }
        }

        // a pass off the grid (star_2) at this spot
        private static Station PassOff(Vector3 at) { return Stations.Find(p => p.Kind == Spot.Pass && !p.OnGrid && Brain.Flat(p.Pos, at) < 0.7f); }

        /// <summary>Where a button's belt goes once turned (Alt): the way it was last seen to go, else the one neighbour that takes things and
        /// doesn't hand them to it; none: a dead end. False: more than one may be it, only a press tells.</summary>
        internal static bool OtherWay(Station b)
        {
            if (b.Alt != null || !b.OnGrid) return b.Alt != null;
            Station way = null;
            for (int k = 0; k < 4; k++)
            {
                GridIndex at = new GridIndex(b.Cell.X + (k == 0 ? 1 : k == 1 ? -1 : 0), b.Cell.Y, b.Cell.Z + (k == 2 ? 1 : k == 3 ? -1 : 0));
                GameObject go = b.Grid.GetGridOccupant(at);
                Station n = go == null ? PassOff(b.Grid.GetPosFromGridLocation(at)) : go.GetComponent<TabletopConveyenceReceiver>() != null ? StationOf(go) : null;
                if (n == null || n == b.Next || n.Next == b) continue;
                if (way != null) return false;
                way = n;
            }
            b.Alt = way;
            return true;
        }

        /// <summary>A button a chef can press now: lit (the game darkens it while what it set off runs), nothing on it, not just pressed.</summary>
        internal static bool CanPress(Station s, PlayerControls chef)
        {
            if (s.Kind != Spot.Switch || s.Lit == null || !s.Lit.enabled || s.Item != null || Time.time - s.PressedAt < 3f) return false;
            ServerInteractable i = chef != null ? s.Go.GetComponent<ServerInteractable>() : null;
            return i == null || i.CanInteract(chef.gameObject);
        }
    }

    internal sealed partial class Bot
    {
        private static readonly List<Kitchen.Hop> s_route = new List<Kitchen.Hop>();

        /// <summary>The first cell on a belt item's way this bot gets to before the item has gone by (at a run, no dash counted on), and the seconds
        /// until it can take it there; null when it gets to none in time.</summary>
        internal Station CatchAt(Thing t, out float secs)
        {
            secs = float.MaxValue;
            if (t.On == null || t.On.Kind != Spot.Conveyor || Field == null) return null;
            Kitchen.Ride(t.On, Time.time - t.OnSince, s_route);
            // the cell it set out for stays its pick until the item has passed it: else a chef in the way flips the guess frame to frame
            Station kept = Job != null && Job.Item != null && Job.Item.Go == t.Go ? goalsFor as Station : null;
            for (int i = 0; i < s_route.Count; i++)
            {
                Kitchen.Hop h = s_route[i];
                float r = h.At.Shut ? float.MaxValue : Reach(h.At);
                if (r < float.MaxValue && (r * 1.3f + 0.3f <= h.Out || h.At == kept)) { secs = Mathf.Max(r, h.In); return h.At; }
            }
            return null;
        }

        // a belt item: wait facing the first cell on its way this bot gets to in time, and take it as it passes there
        private void FromBelt(Thing item)
        {
            Station at = goalsFor as Station;
            float secs;
            if (at == null || phase != Phase.Face || at.Attach.InspectItem() != item.Go) at = CatchAt(item, out secs);   // in place where it is now: take it, whatever the guess says
            if (at == null) { if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": không kịp băng " + Job); Done(); return; }
            if (!Approach(at, at.Target, at.Pos, false, true)) return;
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (at.Attach.InspectItem() != item.Go || !Kitchen.Targets(Chef, at.Target) || Time.time < nextPickup || !Kitchen.WouldPickUp(Chef, scanned)) { Still(at); return; }
            Press(at, false);
            nextPickup = Time.time + Chef.m_pickupDelay + 0.05f;
        }

        /// <summary>A button: walk to it, face it and tap Use (an empty-handed Pickup would take an item in front first).</summary>
        private void Push()
        {
            Station s = Job.To;
            if (Pad.Use.Tapping) { Still(s); return; }   // the game reads the tap over the next frames
            if (s == null || Kitchen.Held(Chef) != null || !Kitchen.CanPress(s, Chef)) { Done(); return; }   // pressed: it went dark
            if (!Approach(s, s.Target, s.Pos, true)) { helmWait = -1f; return; }
            Still(s);
            if (helmWait < 0f) helmWait = Time.time;
            if (Brain.Shifts(s) && Time.time - helmWait < 3f && (Crossing() || Brain.Strands(this, s))) return;   // it would part the floors under another chef's feet, or take one away from its work
            helmWait = -1f;
            s.PressedAt = Time.time;
            s.Presses++;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": nhấn " + s);
            Pad.Use.Tap();
        }
    }

    internal static partial class Brain
    {
        private static readonly Dictionary<GameObject, bool> s_catch = new Dictionary<GameObject, bool>();
        private static readonly List<Kitchen.Hop> s_route = new List<Kitchen.Hop>(), s_way = new List<Kitchen.Hop>();
        private static float s_catchAt = -1f;

        // a belt item rides on to a bin: its jobs come first
        private static float Rides(Thing t)
        {
            return t.On != null && t.On.Kind == Spot.Conveyor ? 60f : 0f;
        }

        /// <summary>A source bots can take: the ticket's (Mine), not going into a bin, and where some bot gets to: on a belt only while one reaches a cell on
        /// its way before it has gone by. What fell under a hob, or landed on a counter nobody walks to, would keep its ticket waiting for ever.</summary>
        private static bool Usable(Thing t)
        {
            if (!Mine(t)) return false;
            if (t.Flying || t.Holder != null) return true;
            if (t.On != null && t.On.Kind != Spot.Conveyor) return t.On.Kind != Spot.Bin && Reachable(t.On);
            if (s_catchAt != s_thought) { s_catchAt = s_thought; s_catch.Clear(); }
            bool ok;
            if (!s_catch.TryGetValue(t.Go, out ok)) s_catch[t.Go] = ok = Team.Bots.Exists(b => b.PickupCost(new Job { Item = t }) < float.MaxValue);
            return ok;
        }

        /// <summary>No crate gives the part and none of it can be caught. While some of it rides where bots reach, the
        /// next one is caught; else a button that turns a belt it rides on, to where bots reach, is pressed. False when
        /// none of it rides the belts.</summary>
        private static bool PressFor(AssembledDefinitionNode part, float prio, string why)
        {
            bool rides = false;
            foreach (Thing t in s_things)
            {
                if (t.On == null || t.On.Kind != Spot.Conveyor || !(Kitchen.Same(t.Node, part) || Kitchen.Same(t.ChopsInto, part))) continue;
                rides = true;
                Kitchen.Ride(t.On, Time.time - t.OnSince, s_route);
                for (int i = 0; i < s_route.Count; i++) if (Reachable(s_route[i].At)) { Why("chờ băng chuyền", part); return true; }
                foreach (Station s in Kitchen.Stations)
                {
                    if (s.Kind != Spot.Switch || s.Shut || !Kitchen.CanPress(s, null) || !Turns(s) || !Leads(s)) continue;
                    if (s_slots.Add(s)) Add(new Job { Act = Act.Press, To = s, Prio = prio + 10f, Why = "nhấn nút cho " + why });
                    return true;
                }
            }
            if (rides) Why("băng chuyền không tới", part);
            return rides;
        }

        // a belt the button turns is on the item's way (s_route)
        private static bool Turns(Station sw)
        {
            for (int i = 0; i < s_route.Count; i++) if (sw.Moves.Contains(s_route[i].At)) return true;
            return false;
        }

        // a press helps only if a belt it turns has gone another way (Alt) that passes where bots reach; one never
        // seen turned is tried, then again only after a while (a press that turned nothing)
        private static bool Leads(Station sw)
        {
            foreach (Station m in sw.Moves)
            {
                if (m.Alt == null) { if (Time.time - sw.PressedAt > 30f) return true; continue; }
                if (m.Alt.Kind != Spot.Bin && Reachable(m.Alt)) return true;
                Kitchen.Ride(m.Alt, 0f, s_way);
                for (int i = 0; i < s_way.Count; i++) if (Reachable(s_way[i].At)) return true;
            }
            return false;
        }
    }
}
