using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// What moves chefs and floors on its own: wind volumes, whose push is read every frame and added to a cell's
    /// drift like a walkway's, and floors and stations under an animation the game runs on its own clock (a timed
    /// queue, often started by a timer), whose next move the host reads from the game's timers.
    /// </summary>
    internal sealed partial class Nav
    {
        // --- wind -------------------------------------------------------------------------------------------

        private static readonly FieldInfo WindFilterF = AccessTools.Field(typeof(WindVolume), "m_windFilter");
        private readonly List<WindVolume> winds = new List<WindVolume>();
        private readonly List<int> windCells = new List<int>();
        private Vector2[] windNow;   // each volume's push as last read (world x, z)
        private int[] windMask;      // per cell: the volumes a chef standing there is inside; null without wind

        private void Winds()
        {
            if (Brain.Trace && Piece != null)
            {
                int n = 0;
                for (int i = 0; i < Piece.Length; i++) if (Piece[i] >= 0) n++;
                Plugin.Log.LogInfo("sàn theo lịch: " + n + " ô trên mảnh di chuyển");
            }
            foreach (WindVolume w in Object.FindObjectsOfType<WindVolume>())
            {
                if (winds.Count == 31) break;
                if (WindFilterF != null && (((LayerMask)WindFilterF.GetValue(w)).value & (1 << chefLayer)) == 0) continue;   // blows items only
                BoxCollider box = w.GetComponent<BoxCollider>();
                if (box == null) box = w.GetComponentInChildren<BoxCollider>(true);
                if (box == null) continue;
                Bounds b = box.bounds;
                int bit = 1 << winds.Count, n = 0;
                for (int i = 0; i < WH; i++)   // shortcut: a carrying floor's cells feel no wind, until a level blows over one
                {
                    Vector3 p = PosAt(i);
                    // the game blows a chef whose body overlaps the box
                    if (p.x < b.min.x - radius || p.x > b.max.x + radius || p.z < b.min.z - radius || p.z > b.max.z + radius
                        || floorY[i] + height < b.min.y || floorY[i] > b.max.y) continue;
                    if (windMask == null) windMask = new int[Flags.Length];
                    if (windMask[i] == 0) windCells.Add(i);
                    windMask[i] |= bit;
                    n++;
                }
                if (n > 0) winds.Add(w);
            }
            if (winds.Count == 0) return;
            windNow = new Vector2[winds.Count];
            for (int k = 0; k < winds.Count; k++) { Vector3 v = winds[k].GetVelocity(); windNow[k] = new Vector2(v.x, v.z); }
            foreach (int c in windCells) Drift[c] += WindAt(c);
            if (Brain.Trace) Plugin.Log.LogInfo("gió: " + winds.Count + " vùng, " + windCells.Count + " ô");
        }

        private Vector2 WindAt(int c)
        {
            if (windMask == null || windMask[c] == 0) return Vector2.zero;
            Vector2 v = Vector2.zero;
            for (int k = 0, m = windMask[c]; m != 0; k++, m >>= 1) if ((m & 1) != 0) v += windNow[k];
            return v;
        }

        private Vector2 BeltAt(int c)
        {
            KeyValuePair<Travelator, Vector3> b;
            if (!belts.TryGetValue(c, out b) || b.Key == null) return Vector2.zero;
            Vector3 v = b.Key.CalculateVelocityAtPoint(b.Value, null);
            return new Vector2(v.x, v.z);
        }

        // gusts switch on and off with no warning (mine 5-3's carts): read, never predicted
        private void Gusts()
        {
            bool changed = false, flip = false;
            for (int k = 0; k < winds.Count; k++)
            {
                Vector3 v = winds[k] != null ? winds[k].GetVelocity() : Vector3.zero;
                Vector2 now = new Vector2(v.x, v.z);
                if ((now - windNow[k]).sqrMagnitude < 0.01f) continue;
                flip |= (now.sqrMagnitude > 9f) != (windNow[k].sqrMagnitude > 9f);
                windNow[k] = now;
                changed = true;
            }
            if (!changed) return;
            for (int i = 0; i < windCells.Count; i++) Drift[windCells[i]] = WindAt(windCells[i]) + BeltAt(windCells[i]);
            for (int i = 0; i < windCells.Count; i++) Price(windCells[i]);   // a strong one near an edge costs more
            if (flip) Kitchen.StationsGen++;   // stand where it is calm, where a station has such a side
        }

        // --- floors and stations on the game's clock -------------------------------------------------------

        internal static readonly FieldInfo QueueF = AccessTools.Field(typeof(ServerTimedQueue), "m_timedQueue");
        internal static readonly FieldInfo DelayF = AccessTools.Field(typeof(ServerTimedQueue), "m_delayTimer");
        internal static readonly FieldInfo NextF = AccessTools.Field(typeof(ServerTimedQueue), "m_nextIndex");
        internal static readonly FieldInfo TimerF = AccessTools.Field(typeof(ServerTriggerTimer), "m_timer");
        internal static readonly FieldInfo TimerDefF = AccessTools.Field(typeof(ServerTriggerTimer), "m_triggerTimer");

        private sealed class Clock
        {
            internal ServerTimedQueue Queue;
            internal ServerTriggerTimer Starter;   // the timer that starts the queue, if any
            internal Transform Root;               // what its animation moves
            internal Animator Plays;               // the animator that does; null: not there yet
            internal float First;                  // the first event's delay once started
            internal Clock Also;                   // another queue that runs the same animation
            internal int Parent = -1;              // the clock of an animation this one sits inside
            internal Reel Reel;                    // a floor by itself, moved by an animation read ahead (Parent: the queue it was on till then)
            internal Transform Lead;               // the part of it that is read
            internal bool Seen;                    // chefs have walked on it, where:
            internal Vector3 Up, Was;              // Was, StillAt: where it was when it last moved
            internal Quaternion UpTurn;
            internal float StillAt, From = float.MaxValue, Till;   // from when to when it (next) lies there
            internal int ReadAt;                   // the step that was worked out at
            internal readonly Dictionary<int, float> Cells = new Dictionary<int, float>();   // the cells chefs walk on while it lies there, and their heights
        }

        // seconds: a crossing ends this long before the move; a spot to work at stays this long after arriving;
        // a chef still on the piece leaves with this much to spare
        private const float Cross = 2f, Stay = 6f, Spare = 1.2f;

        private readonly List<Clock> clocks = new List<Clock>();
        private readonly Dictionary<Collider, int> pieceFloor = new Dictionary<Collider, int>();
        private float[] clockAt;   // Time.time each clock next moves its pieces (now while it does; MaxValue: not known to)

        /// <summary>Per cell: the clock whose piece its floor has been seen on (kept once seen: the floor may go), or
        /// -1. Null in a kitchen with no such floors.</summary>
        internal sbyte[] Piece;

        private void Clocks()
        {
            if (QueueF == null || DelayF == null || NextF == null) return;
            int floors = floorMask & ~blockMask;
            foreach (ServerTimedQueue sq in Object.FindObjectsOfType<ServerTimedQueue>())   // the host's: bots only plan there
            {
                TimedQueue q = QueueF.GetValue(sq) as TimedQueue;
                Transform root = q != null ? Root(q) : null;
                if (root == null || clocks.Count == 100) continue;
                var clock = new Clock { Queue = sq, Root = root, Plays = root.GetComponent<Animator>() };
                try { clock.First = q.GetQueueLength() > 0f ? q.GetDelay(0) : 0f; }
                catch (System.Exception) { }
                if (TimerF != null && TimerDefF != null && !string.IsNullOrEmpty(q.m_startTrigger))
                    foreach (ServerTriggerTimer st in sq.GetComponents<ServerTriggerTimer>())   // shortcut: a timer on another object that starts it stays unseen until it fires
                    {
                        TriggerTimer t = TimerDefF.GetValue(st) as TriggerTimer;
                        if (t != null && t.m_completeTrigger == q.m_startTrigger) clock.Starter = st;
                    }
                int g = clocks.FindIndex(x => x.Root == root), n = 0;
                if (g >= 0) { clock.Also = clocks[g].Also; clocks[g].Also = clock; continue; }   // queues that take turns on one animation: one clock
                g = clocks.Count;
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                {
                    int was;
                    if (c.isTrigger || (floors & (1 << c.gameObject.layer)) == 0 || c.GetComponentInParent<Travelator>() != null) continue;   // a walkway's push is read live
                    if (Layer(c) >= 0) continue;   // a floor that carries chefs has its own cells (Pieces)
                    if (pieceFloor.TryGetValue(c, out was) && !root.IsChildOf(clocks[was].Root)) continue;   // the nearest animation's piece (Ticks adds the outer ones' moves)
                    pieceFloor[c] = g;
                    n++;
                }
                if (n == 0 && root.GetComponentInChildren<ServerAttachStation>(true) == null) continue;   // moves nothing a chef stands on or works at
                clocks.Add(clock);
            }
            if (clocks.Count == 0) return;
            foreach (Clock c in clocks) c.Parent = c.Root.parent != null ? ClockOf(c.Root.parent) : -1;
            clockAt = new float[clocks.Count];
            if (pieceFloor.Count > 0)
            {
                Piece = new sbyte[Flags.Length];
                for (int i = 0; i < Piece.Length; i++) Piece[i] = -1;
            }
            Ticks();
            if (!Brain.Trace) return;
            var said = new System.Text.StringBuilder();
            for (int g = 0; g < clocks.Count; g++)
            {
                int queues = 0;
                for (Clock c = clocks[g]; c != null; c = c.Also) queues++;
                said.Append(" " + g + "=" + clocks[g].Root.name + (queues > 1 ? " ×" + queues : "") + (clocks[g].Parent >= 0 ? " trong " + clocks[g].Parent : "") + ";");
            }
            Plugin.Log.LogInfo("sàn theo lịch: " + clocks.Count + " đồng hồ," + said + " " + pieceFloor.Count + " mặt sàn");
        }

        // what a queue's events move: the animator it triggers, or the clips' own object
        private static Transform Root(TimedQueue q)
        {
            TriggerQueue tq = q as TriggerQueue;
            // shortcut: a queue that fires and goes on (an object target, no wait for the clip) never says it is moving; only the probes see those, until a level needs them
            if (tq != null) return tq.m_targetType == TriggerQueue.TriggerType.Animator && tq.m_waitForFinished && tq.m_animator != null ? tq.m_animator.transform : null;
            return q is TriggerAnimationQueue ? q.transform : null;
        }

        // the game's own state: an event's clip is playing (its delay ran out, the next not yet loaded), or the delay
        // left, or a starting timer's time plus the first delay
        private void Ticks()
        {
            float now = Time.time;
            for (int g = 0; g < clocks.Count; g++)
            {
                float at = clocks[g].Reel == null || clocks[g].Lead == null ? float.MaxValue : Lies(g);   // MaxValue: waits for a switch or another trigger, seen once it starts
                for (Clock c = clocks[g]; c != null; c = c.Also)   // queues on one animation: the first to move it
                {
                    if (c.Queue == null || (c.Plays != null && !c.Plays.isActiveAndEnabled)) continue;   // switched off it moves nothing, and its queue waits for good for the end of a clip that never plays
                    if ((int)NextF.GetValue(c.Queue) >= 0) at = Mathf.Min(at, now + Mathf.Max(0f, (float)DelayF.GetValue(c.Queue)));
                    else if (c.Starter != null)
                    {
                        float t = (float)TimerF.GetValue(c.Starter);
                        if (t > 0f) at = Mathf.Min(at, now + t + c.First);
                    }
                }
                clockAt[g] = at;
            }
            rising.Clear();
            for (int g = 0; g < clocks.Count; g++) if (clocks[g].From > now && clocks[g].From < now + 8f) rising.Add(g);
            for (int g = 0; g < clocks.Count; g++)   // an animation it sits inside moves its pieces too
                for (int p = clocks[g].Reel != null && clocks[g].Lead != null && clocks[g].Reel.Reads(clocks[g].Lead) ? -1 : clocks[g].Parent; p >= 0; p = clocks[p].Parent) clockAt[g] = Mathf.Min(clockAt[g], clockAt[p]);
        }

        // until when a floor that is read ahead stays where chefs walk on it (now: it isn't there); before any has: when it next moves
        private float Lies(int g)
        {
            Clock c = clocks[g];
            Vector3 p = c.Lead.position;
            if ((p - c.Was).sqrMagnitude > 0.01f) { c.Was = p; c.StillAt = Time.time; }
            int now = Reel.Now;
            if (!c.Reel.Reads(c.Lead)) { c.From = float.MaxValue; c.ReadAt = 0; return c.Parent >= 0 ? float.MaxValue : c.Reel.SetsOff(c.Lead); }
            if (!c.Seen) return c.Reel.SetsOff(c.Lead);
            if (c.ReadAt != now)
            {
                bool there = c.From <= Time.time;
                c.ReadAt = now;
                c.From = c.Till = float.MaxValue;
                for (int n = now; n <= c.Reel.Till; n++)
                {
                    Quaternion q;
                    c.Reel.At(c.Lead, n, out p, out q);
                    bool up = (p - c.Up).sqrMagnitude < 0.09f && Quaternion.Angle(q, c.UpTurn) < 5f;
                    if (up && c.From == float.MaxValue) c.From = n == now ? 0f : n * Reel.Step;
                    else if (!up && c.From < float.MaxValue) { c.Till = n * Reel.Step; break; }
                }
                if (!there && c.From == 0f) foreach (int i in new List<int>(c.Cells.Keys)) Look(i);   // it is back: at once, not as the probes come round
            }
            return c.From <= Time.time ? c.Till : Time.time;
        }

        private readonly List<int> rising = new List<int>();   // the clocks whose floor isn't there now, but will be within 8 s

        // a cell of a floor that lies still is open
        private void Raised(int idx)
        {
            Clock c = clocks[Piece[idx]];
            if (c.Lead == null || Time.time - c.StillAt < 0.3f) return;
            Vector3 p = c.Lead.position;
            if (!c.Seen || (p - c.Up).sqrMagnitude > 0.04f) { c.Seen = true; c.Up = p; c.UpTurn = c.Lead.rotation; c.ReadAt = 0; c.Cells.Clear(); }
            c.Cells[idx] = floorY[idx];
        }

        // no floor there now, but one within 8 s: its clock (the first, where several take turns), or -1
        private int Rising(int c)
        {
            int best = -1;
            if (rising.Count == 0 || (Cost[c] >= 0f && (Piece[c] < 0 || clockAt[Piece[c]] > Time.time))) return best;
            foreach (int g in rising) if (clocks[g].Cells.ContainsKey(c) && (best < 0 || clocks[g].From < clocks[best].From)) best = g;
            return best;
        }

        private bool Rises(int c) { return Rising(c) >= 0; }

        // the height a chef walks at there, by the time it can
        private float Level(int c)
        {
            int g = Rising(c);
            return g >= 0 ? clocks[g].Cells[c] : floorY[c];
        }

        // floors that carry no chefs and that an animation moves (platforms that sink, floes that drift off): once it is known
        // that they will go, each is on a clock of its own
        private List<Collider> loose;
        private float looseAt;

        private void Loose()
        {
            if (Time.time < looseAt) return;
            looseAt = Time.time + 0.25f;
            if (loose == null)
            {
                loose = new List<Collider>();
                foreach (Collider c in Object.FindObjectsOfType<Collider>())
                    if (Ground(c) && Layer(c) < 0 && c.GetComponentInParent<Animator>() != null) loose.Add(c);
            }
            for (int i = loose.Count - 1; i >= 0; i--)
            {
                Transform t = loose[i] != null ? loose[i].transform : null;
                Reel r = t != null ? Reel.Of(t) : null;
                ObjectContainer box = r != null && carried ? t.GetComponentInParent<ObjectContainer>() : null;
                if (box != null && r.Restless(t) && s_drifts.Add(box.transform)) Stale = true;   // a floe
                if (r == null || r.SetsOff(t) <= Time.time + 1f || !r.Goes(loose[i])) continue;   // one that never rests is no piece to get off in time
                Transform by = r.Mover(t);
                int g = clocks.FindIndex(c => c.Reel == r && c.Root == by), queue;
                if (g < 0)
                {
                    if (clocks.Count == 100) return;
                    g = clocks.Count;
                    clocks.Add(new Clock { Reel = r, Root = by, Lead = t, Parent = pieceFloor.TryGetValue(loose[i], out queue) ? queue : -1 });
                    System.Array.Resize(ref clockAt, clocks.Count);
                }
                if (Piece == null)
                {
                    Piece = new sbyte[Flags.Length];
                    for (int k = 0; k < Piece.Length; k++) Piece[k] = -1;
                }
                pieceFloor[loose[i]] = g;   // its cells are marked as they are probed again
                loose.RemoveAt(i);
                if (Brain.Trace) Plugin.Log.LogInfo("sàn " + t.name + " sẽ tự đi: đồng hồ " + g);
            }
        }

        // ---- kill volumes that travel (a cannon's rocks, carts, cars): no hole in the floor, a chef lets them pass ----
        private sealed class Roller { internal RespawnCollider Kill; internal Collider Box; internal Vector3 At, Speed, Half; internal Reel Reel; internal bool Live; }
        private readonly List<Roller> rollers = new List<Roller>();
        private readonly List<Bounds> pits = new List<Bounds>();   // kill volumes that stay where they are
        private float rolledAt;

        /// <summary>Small enough to travel by itself; larger is the water round a floor that travels.</summary>
        internal static bool Rolls(RespawnCollider rc)
        {
            Collider c = rc.GetComponent<Collider>();
            return c != null && c.bounds.size.x < 4f && c.bounds.size.z < 4f && rc.GetComponentInParent<Animator>() != null;
        }

        private void Rollers()
        {
            foreach (RespawnCollider rc in Object.FindObjectsOfType<RespawnCollider>())
                if ((rc.m_respawnFilter.value & (1 << chefLayer)) == 0) continue;
                else if (Rolls(rc)) rollers.Add(new Roller { Kill = rc, Box = rc.GetComponent<Collider>(), At = rc.GetComponent<Collider>().bounds.center });
                else if (rc.GetComponent<Collider>() != null && rc.GetComponentInParent<Animator>() == null) pits.Add(rc.GetComponent<Collider>().bounds);
            if (rollers.Count > 0 && Brain.Trace) Plugin.Log.LogInfo("vật lăn chết người: " + rollers.Count);
        }

        private void Roll()
        {
            float dt = Time.time - rolledAt;
            if (dt < 0.1f) return;
            rolledAt = Time.time;
            foreach (Roller r in rollers)
            {
                if (r.Box == null) continue;
                Vector3 p = r.Box.bounds.center, v = (p - r.At) / dt;
                r.At = p;
                if (v.sqrMagnitude < 400f) r.Speed = v;   // faster: it leapt back to its start
                r.Half = r.Box.bounds.extents;
                r.Reel = Reel.Of(r.Kill.transform);
                if (r.Reel != null && !r.Reel.Reads(r.Kill.transform)) r.Reel = null;
                r.Live = r.Kill.isActiveAndEnabled && (r.Reel != null || r.Speed.sqrMagnitude > 0.1f);
            }
        }

        internal bool Rolling { get { return rollers.Count > 0; } }

        private bool Going(RespawnCollider rc) { return rollers.Exists(r => r.Kill == rc && r.Speed.sqrMagnitude > 0.1f); }

        /// <summary>A kill volume that travels meets a chef here who goes this way (metres a second; zero: stands still), the first 0.3 s in a dash or not, and stands after a time. held: from him to what he holds, before him as he goes.</summary>
        internal bool Struck(Vector3 pos, Vector3 go, Vector3 held, bool dash = false, float within = 0.8f, float moves = 99f)
        {
            if (go != Vector3.zero) held = go.normalized * held.magnitude;
            for (float t = 0f; t < within; t += 0.05f)
                if (Meets(pos + go * (Mathf.Min(t, moves) + (dash ? 0.3f - 0.3f * (1f - Mathf.Min(t / 0.3f, 1f)) * (1f - Mathf.Min(t / 0.3f, 1f)) : 0f)), t, held)) return true;   // a dash is quickest at first
            return false;
        }

        /// <summary>A kill volume that travels is at this spot so many seconds from now, or where what the chef holds is then (zero: nothing in hand).</summary>
        internal bool Meets(Vector3 p, float t, Vector3 held)
        {
            foreach (Roller r in rollers)
            {
                if (!r.Live || r.Box == null) continue;
                Vector3 a = Place(r, t - 0.1f), way = Place(r, t + 0.1f) - a, d = p - a - way * 0.5f, half = r.Half;   // a moment sooner or later than read
                if (way.sqrMagnitude < 9f) half += new Vector3(Mathf.Abs(way.x), 0f, Mathf.Abs(way.z)) * 0.5f;
                else d = p - a;   // it leaps back to its start
                if (Mathf.Abs(d.y) < half.y + 1.5f && (Touch(d, half) || Touch(d + held, half))) return true;
            }
            return false;
        }

        private Vector3 Place(Roller r, float t) { return r.Reel != null ? r.Box.bounds.center - r.Kill.transform.position + r.Reel.Soon(r.Kill.transform, t) : r.At + r.Speed * (t + Time.time - rolledAt); }

        private static bool Touch(Vector3 d, Vector3 half) { return Mathf.Abs(d.x) < half.x + 0.6f && Mathf.Abs(d.z) < half.z + 0.6f; }

        /// <summary>When one next passes this spot, from so many seconds on and within 3 s from now; MaxValue: none does.</summary>
        internal float Hit(Vector3 p, float from, Vector3 held)
        {
            for (float t = from; t < 3f; t += 0.1f) if (Meets(p, t, held)) return t;
            return float.MaxValue;
        }

        /// <summary>In the way of one: the nearest cell out of it, once it is time to go there, or -1.</summary>
        internal int Aside(Field f, Vector3 pos, float speed, Vector3 held)
        {
            float hit = rollers.Count == 0 || f.Start < 0 ? float.MaxValue : Hit(pos, 0f, held);
            if (hit == float.MaxValue) return -1;
            int best = -1;
            for (float far = 4f; best < 0 && far < 99f; far *= 2f)   // near ones first: each look costs
                for (int c = 0; c < f.Time.Length; c++)
                    if (f.Time[c] < far && (best < 0 || f.Time[c] < f.Time[best]) && Hit(Pos(c), f.Time[c] * Cell / speed, (Pos(c) - pos).normalized * held.magnitude) == float.MaxValue) best = c;
            return best >= 0 && hit < f.Time[best] * Cell / speed + 0.5f ? best : -1;
        }

        // every frame, from Belts
        private void Moves()
        {
            Loose();
            if (rollers.Count > 0) Roll();
            if (windNow != null) Gusts();
            if (clockAt != null) Ticks();
            if (decks != null) Decks();
            if (s_stood.Count > 0) Watch();
        }

        private void MarkPiece(int idx, Collider c)
        {
            int g;
            if (c != null && pieceFloor.TryGetValue(c, out g)) Piece[idx] = (sbyte)g;
        }

        // entering cell n this many plain steps from the start: its piece moves before the chef is across
        private bool Late(int n, Field f, float steps)
        {
            int g = Piece[n], up = Rising(n);
            if (up >= 0) return Mathf.Max(steps * Cell / 6f, clocks[up].From - Time.time) + Cross > clocks[up].Till - Time.time;
            if (g < 0 || g == f.Ride) return false;
            float spare = f.Start >= 0 && Piece[f.Start] == g ? Spare : Cross;   // already on it: getting off in time is what counts (as Leave)
            return steps * Cell / 6f + spare > clockAt[g] - Time.time;
        }

        /// <summary>A spot on a piece that moves before a chef walking there now gets its work done; press: he only lifts something off there.</summary>
        internal bool Shaky(int c, Field f, bool press = false)
        {
            if (c >= 0 && Comes(c, f.Time[c] * Cell / 6f, 3f)) return true;
            if (Piece == null || c < 0 || Piece[c] < 0 || Piece[c] == f.Ride) return false;
            return f.Time[c] * Cell / 6f + (press ? Cross + 0.5f : Stay) > clockAt[Piece[c]] - Time.time;
        }

        /// <summary>On a floor the game's clock moves: no place to wait or idle on.</summary>
        internal bool OnPiece(int c) { return Piece != null && c >= 0 && c < Piece.Length && Piece[c] >= 0; }

        /// <summary>Seconds until the clock moves its pieces: 0 while it does, MaxValue when it isn't known to.</summary>
        internal float MovesIn(int clock)
        {
            return clockAt == null || clock < 0 || clock >= clockAt.Length ? float.MaxValue : Mathf.Max(0f, clockAt[clock] - Time.time);
        }

        /// <summary>The clock of the nearest animation that moves this object, or -1.</summary>
        internal int ClockOf(Transform t)
        {
            int best = -1;
            for (int g = 0; g < clocks.Count; g++)
                if (clocks[g].Root != null && t.IsChildOf(clocks[g].Root) && (best < 0 || clocks[g].Root.IsChildOf(clocks[best].Root))) best = g;
            return best;
        }

        /// <summary>The piece a chef here can't walk off (a raft that never docks): its moves are the chef's ride, or -1.</summary>
        internal int Stranded(Vector3 pos)
        {
            if (Piece == null) return -1;
            int here = Index(pos);
            return here < 0 || Piece[here] < 0 || OffPiece(here) >= 0 ? -1 : Piece[here];
        }

        /// <summary>On a piece that moves soon: the cell to head for to get off it in time, or -1 (stay, or nowhere to go).</summary>
        internal int Leave(Vector3 pos, Field f, float speed)
        {
            int here = Index(pos);
            if (here >= 0 && Comes(here, 0f, 0.8f)) return NearestOpen(pos, c => !Comes(c, 0f, 3f) && !Closet(c));
            if (Piece == null) return -1;
            int g = here < 0 ? -1 : Piece[here];
            if (here >= 0 && g < 0 && linkHead != null)   // on a floor that stays, right by one that goes: its edge would take the chef along
                for (int l = linkHead[here]; l >= 0 && g < 0; l = linkNext[l]) g = Piece[linkTo[l]];
            if (g < 0 || g == f.Ride) return -1;
            float left = clockAt[g] - Time.time;
            if (left > 10f) return -1;
            int exit = OffPiece(here);
            if (exit < 0) return -1;
            int steps = 0, first = exit;
            for (int c = exit; prevOf[c] != -1; c = prevOf[c]) { steps++; first = c; }
            if (left > steps * Cell / speed + Spare) return -1;
            return Clear(pos, Pos(exit)) ? exit : first;
        }

        private int[] seenAt, prevOf;
        private int seenGen;
        private readonly List<int> queue = new List<int>();

        // the nearest open cell off every piece, over the pieces' open cells (-1: none), or well on a floor that carries chefs and lies there; prevOf leads back to start
        private int OffPiece(int start)
        {
            if (seenAt == null) { seenAt = new int[Flags.Length]; prevOf = new int[Flags.Length]; }
            seenGen++;
            queue.Clear();
            queue.Add(start);
            seenAt[start] = seenGen;
            prevOf[start] = -1;
            for (int qi = 0; qi < queue.Count && qi < 4000; qi++)
            {
                int cur = queue[qi], x0 = cur % W, z0 = cur / W;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x0 + DX[d], nz = z0 + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                    int n = nz * W + nx;
                    if (seenAt[n] == seenGen || Cost[n] < 0f || (Open(cur) && !Step(cur, n))) continue;   // a start pressed into a counter has no height to step from
                    seenAt[n] = seenGen;
                    prevOf[n] = cur;
                    if (Piece[n] < 0 && (LayerOf(n) < 0 || Within(n))) return n;
                    queue.Add(n);
                }
                for (int l = linkHead != null ? linkHead[cur] : -1; l >= 0; l = linkNext[l])
                {
                    int n = linkTo[l];
                    if (seenAt[n] == seenGen || linkFrom[l] > Time.time || LayerOf(n) < 0 || Cost[n] < 0f || Clears(LayerOf(n))) continue;
                    seenAt[n] = seenGen;
                    prevOf[n] = cur;
                    queue.Add(n);
                }
            }
            return -1;
        }
    }
}
