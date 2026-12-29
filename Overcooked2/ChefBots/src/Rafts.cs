using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Rafts: throws between floors that move, and dishes on floors the water keeps apart.
    /// The game sets a thrown item's velocity outright (ServerAttachmentThrower.CalculateThrowVelocity), so the
    /// thrower's own ride never adds to the flight: only the target's motion counts. It is sampled while the bot aims,
    /// the flight is predicted in the target's frame, and the aim is led by the same amount. A target whose floor
    /// starts, stops or is about to move is waited out (its flight can't be told then).
    /// A plate is carried, never thrown: one that no bot walks to the pass, or to a pot the dish cooks in, serves nothing.
    /// </summary>
    internal sealed partial class Bot
    {
        private Vector3 aimWas, aimVel;   // the target at the last sample, and its velocity (flat)
        private float aimSampled = -1f, flightSecs = 0.7f;
        private int aimSamples;
        private bool aimSteady;
        private static Vector3 s_frame;   // Predict works the flight out relative to this

        // the throw's target as it is now: a catcher, the cell a floor landing comes down on, a pot's catch, a station
        private Vector3 Target(Toss t)
        {
            if (t.How == Catch) return t.By.Chef.transform.position;
            if (t.How == Floor) return t.Spot >= 0 ? Nav.Pos(t.Spot) : t.To;
            Bounds box;
            if (t.How == Pot && CatchBox(t.Land, out box)) return Mouth(box, Chef.transform.position, t.X);
            return Live(t.Land);
        }

        // a sample every 0.1 s while aiming: steady once two velocities agree (no floor starting or stopping)
        private void Track(Toss t)
        {
            Vector3 p = Target(t);
            if (aimSampled < 0f) { aimSampled = Time.time; aimWas = p; aimVel = Vector3.zero; aimSamples = 0; aimSteady = false; return; }
            float dt = Time.time - aimSampled;
            if (dt < 0.1f) return;
            Vector3 v = (p - aimWas) / dt;
            v.y = 0f;
            aimSteady = aimSamples > 0 && (v - aimVel).magnitude < 0.12f;
            aimVel = v;
            aimWas = p;
            aimSampled = Time.time;
            aimSamples++;
        }

        // where it is when the item comes down, by the last predicted flight
        private Vector3 Lead(Toss t)
        {
            return Target(t) + aimVel * flightSecs;
        }

        // null when the target's motion over the flight is known: moving steadily, or still and staying so
        private string Motion(Toss t)
        {
            if (t.Land != null && (Nav.Steered(Kitchen.Pusher(t.Land)) || (t.Land.Block != null && (t.Land.Block.Away || Team.Bots.Exists(b => b.driving && b.hauled == t.Land.Block))))) return "chờ đứng yên";   // a chef pushes the big pot, or steers the block it is on: where it stops nobody knows
            if (t.Land != null && t.Land.Stops.Count > 0)
            {
                Vector3 p, here = t.Land.Go.transform.position;
                Quaternion q;
                if (t.Land.Reel.At(t.Land.Go.transform, Mathf.CeilToInt((Time.time + flightSecs + 0.1f) / Reel.Step), out p, out q) && Flat(p, here + aimVel * flightSecs) > 0.3f) return "chờ đứng yên";   // it turns, stops or sets off under the flight
            }
            if (t.Land != null && t.Land.Clock < 0 && t.Land.Deck < 0 && Time.time > aimSampled && aimVel.sqrMagnitude < 0.0025f && Flat(Target(t), aimWas) < 0.02f) { aimVel = Vector3.zero; return null; }   // nothing moves it (a button's animation has no clock): no need to watch it stand still
            if (aimSamples < 2 || !aimSteady) return "chờ đứng yên";
            if (aimVel.sqrMagnitude > 0.0025f) return null;
            aimVel = Vector3.zero;
            int clock = t.How == Catch ? Nav.ClockOf(t.By.Chef.transform) : t.How == Floor ? Nav.ClockAt(t.Spot) : t.Land.Clock;
            int deck = t.How == Catch ? Nav.LayerOf(Nav.Index(t.By.Chef.transform.position)) : t.How == Floor ? Nav.LayerOf(t.Spot) : t.Land.Deck;
            Vector3 by;
            return (clock >= 0 && deck < 0 && Nav.MovesIn(clock) < flightSecs + 0.3f) || !Nav.Sails(deck, Target(t), out by, flightSecs + 0.1f) || by.sqrMagnitude > 0.09f ? "chờ đứng yên" : null;   // it would start moving under the flight; a carrying floor: as read ahead (its queue may wait for good for the end of a clip that never plays, and says now all the while)
        }

        private string retryKey;
        private int retries;

        // a throw given up again and again (a raft keeps taking the target off): the third time a pause instead, so what
        // is in hand goes down (Tidy) and other work runs meanwhile
        private bool Retry(Job j)
        {
            string key = j.Key;
            if (key != retryKey) { retryKey = key; retries = 0; }
            if (++retries < 3) return true;
            retries = 0;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": ném hỏng 3 lần liền, nghỉ 3s rồi tính lại " + j);
            return false;
        }

        // a landing near a station's edge slides off, or bounces on what stands next to it
        private static bool Edge(Station s, Vector3 at)
        {
            Vector3 d = Quaternion.Inverse(s.Go.transform.rotation) * (at - Live(s));
            return Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) > 0.4f;
        }
    }

    internal sealed partial class Nav
    {
        private bool linkedOnce, neverSaid;
        private int[] moved;   // per floor: 1 its clock has been seen moving, 2 it has stopped since

        /// <summary>Floors here carry chefs (rafts) and none has yet met another so that a chef could step across: what
        /// lies on one side stays there for now. Never where a chef steers a floor: the bots drive it to meet (Helm.cs).
        /// Read by the planner each tick (a link too short to see is too short to cross).</summary>
        internal bool Apart
        {
            get
            {
                if (links > 0) linkedOnce = true;
                return decks != null && !linkedOnce && !decks.Exists(d => d.Pilot != null);
            }
        }

        /// <summary>Apart, and every floor's clock has made a whole move (started, then stopped) with no link: these floors
        /// never meet (rapids 4-2). Lorries that first meet 14 s in do so before their first move ends.</summary>
        internal bool NeverMeet
        {
            get
            {
                if (!Apart) return false;
                if (moved == null) moved = new int[decks.Count];
                bool all = true;
                for (int k = 0; k < decks.Count; k++)
                {
                    if (MovesIn(decks[k].Clock) == 0f) moved[k] = 1;
                    else if (moved[k] == 1) moved[k] = 2;
                    all &= moved[k] == 2;
                }
                // shortcut: floors that first meet only after a later move of their clock count as never meeting until they do; wait out the queue's whole cycle when a level does that
                if (all && !neverSaid && Brain.Trace) { neverSaid = true; Plugin.Log.LogInfo("sàn chở người: đã đi hết một lượt mà chưa nối lần nào, bỏ món không đĩa nào tới được quầy, lúc " + Time.time.ToString("F0")); }
                return all;
            }
        }

        /// <summary>The clock that moves a cell's floor (a raft's, or a piece's), or -1.</summary>
        internal int ClockAt(int cell)
        {
            if (cell < 0 || cell >= Flags.Length) return -1;
            int k = LayerOf(cell);
            if (k >= 0) return decks[k].Clock;
            return Piece != null && cell < Piece.Length && Piece[cell] >= 0 ? Piece[cell] : -1;
        }
    }

    internal static partial class Brain
    {
        /// <summary>With floors apart, a plate no bot walks to the pass, or (a dish that cooks) to a pot, serves nothing.</summary>
        private static bool Adrift(Thing plate, bool cooks)
        {
            if (!Nav.Apart || plate.HeldByHuman || s_shifters.Count > 0) return false;   // parts that buttons move: over a counter that both sides get to in turn (Shift.cs)
            bool served = false, cooked = true;
            if (cooks) foreach (Thing v in s_things) if (v.Kind == Kind.Vessel) { cooked = false; break; }   // no pots at all: it cooks some other way
            foreach (Bot b in Team.Bots)
            {
                if (b.Chef == null || b.Field == null || !Walks(b, plate)) continue;
                if (!served) foreach (Station s in Kitchen.Stations) if (s.Kind == Spot.Pass && b.Reach(s) < float.MaxValue) { served = true; break; }
                if (!cooked) foreach (Thing v in s_things) if (v.Kind == Kind.Vessel && Walks(b, v)) { cooked = true; break; }
                if (served && cooked) return false;
            }
            return !cooked || !Handed(plate, Spot.Pass);
        }

        // the bot gets to it on foot: in its hands, on a station it reaches, or loose where it walks
        private static bool Walks(Bot b, Thing x)
        {
            if (x.HeldBy != null) return x.HeldBy == b;
            if (x.Holder != null) return false;
            if (x.On != null) return b.Reach(x.On) < float.MaxValue;
            int c = Nav.Index(x.Pos);
            return c >= 0 && b.Field.Dist[c] < float.MaxValue;
        }

        private static bool Cooks(Ticket t)
        {
            foreach (AssembledDefinitionNode n in Kitchen.Parts(t.Simple)) if (n is CookedCompositeAssembledNode) return true;
            return false;
        }

        /// <summary>Every plate there is for this ticket is on the wrong side of floors that never meet: planned, its parts
        /// would only cook and burn. No plate at all (all dirty) says nothing.</summary>
        private static bool Unservable(Ticket t)
        {
            if (!Nav.NeverMeet) return false;
            bool cooks = Cooks(t), any = false;
            foreach (Thing p in s_things)
            {
                if (p.Kind != Kind.Plate || !Kitchen.PlateFor(p, t)) continue;
                if (!Adrift(p, cooks)) return false;
                any = true;
            }
            return any;
        }
    }
}
