using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Throwing: a carry can end in a throw when the job's station is out of walking reach (across water), or on the
    /// way to a pot, from the first spot the item flies into it from. The spot comes from the game's own throw (force and angle
    /// from the chef, drag from the item, one physics step at a time against the scene's colliders and catch triggers);
    /// the bot aims by holding Use and turning, checks again right before it lets go, then lets go without claiming the
    /// release, so the game throws. Only food goes: never plates, pots, utensils or chefs, whatever a throw-anything mod allows.
    /// Across, another bot can also wait with empty hands where the throw comes by (the game's own catch takes it), or
    /// the bot walks the item to a counter that a bot on the far side reaches too (any item, a plate or pot included).
    /// </summary>
    internal sealed partial class Bot
    {
        private const int Miss = 0, Pot = 1, Top = 2, Floor = 3, Catch = 4, Stage = 5;

        private sealed class Toss
        {
            internal int Cell = -1;     // where the bot stands; -1: no throw
            internal Vector3 To;        // what it aims at
            internal int How;
            internal Station Land;      // the station it ends on or in; null: the floor or a catcher
            internal Bot By;            // Catch: who catches it, standing on Spot
            internal int Spot = -1;
            internal float Secs, Until;
            internal string Why;        // no throw: why not
            internal bool X;            // Pot: comes in at the side of its catch that faces along x, else along z (Mouth)
            internal List<Pick> Missed; // throws that would miss, from the searches before too: the next one goes on from there
        }

        private sealed class Flight
        {
            internal GameObject Item;
            internal ServerThrowableItem Fly;
            internal Station Land;
            internal Bot By;
            internal Vector3 At;
            internal int How, Had;
            internal float Since, Down;
            internal string Name;
        }

        private struct Pick
        {
            internal float Secs;
            internal int Cell, How, Spot;
            internal Vector3 To;
            internal Station Land;
            internal Bot By;
            internal bool X;
        }

        private static readonly FieldInfo AimingF = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_aimingThrow");
        private static readonly List<Vector3> s_path = new List<Vector3>();
        private static readonly List<Pick> s_picks = new List<Pick>();
        private static readonly List<int> s_stand = new List<int>(), s_land = new List<int>();
        private static readonly List<Vector3> s_landAt = new List<Vector3>();
        private static readonly List<Bot> s_takers = new List<Bot>();
        private static readonly List<Pick> s_missed = new List<Pick>();   // the throws of this plan that would miss
        private static int s_freeTops, s_relays;   // free stations a throw could land on, and counters across another bot takes on from: for the trace
        private static readonly List<Vector2> s_arc = new List<Vector2>();
        private static readonly Collider[] s_hits = new Collider[64];
        private static readonly RaycastHit[] s_rays = new RaycastHit[16];
        private static readonly Dictionary<Station, float> s_tops = new Dictionary<Station, float>();
        private static int s_mask, s_layer = -1;
        private static string s_end;   // what the last prediction ended on, for the trace
        private static float s_windAt = -1f;
        private static bool s_windy;
        private static Vector3 s_lift = new Vector3(0f, 0.67f, 0.65f);   // the held item's centre from the chef's feet (right, up, ahead); measured off held items

        private readonly Dictionary<string, Toss> plans = new Dictionary<string, Toss>();
        private readonly List<Flight> flights = new List<Flight>();
        private Toss toss;              // the throw under way
        private GameObject tossItem;
        private string tossName;
        private bool there, letGo;
        private int tossTries, calmTill;   // calmTill, calmAt: after an aim the stick stays centred 2 frames and 0.05 s, so the game's 60 Hz movement steps see it at any frame rate
        private float lookAt;   // on the way to a vessel: when to look again for a throw
        private float aimAt = -1f, letAt, sayAt, offAt = -1f, calmAt, dueAt;   // dueAt: when an aim is given up (a catch: when the catcher should be turned on its spot)
        private bool off;   // the last check found the throw would go elsewhere (the target moved), not just a wait
        private Vector3 tossAt;

        // the item being planned for
        private float fR = 0.15f, fDrag = 2f;
        private bool fSplats;
        private ServerCatchableItem fLive;
        private Vector3 fHalf;   // half its size, in hand or not
        private Collider fBody;   // in hand: its real shape, and how it sits in front of the chef
        private Vector3 fOff;
        private Quaternion fTurn;

        // the catcher Predict watches for (null: none): where it stands, which way it faces, its reach and angle
        private Bot cBy;
        private Vector3 cAt, cFwd;
        private float cReach = 1.8f, cAngle = 120f;

        /// <summary>Seconds this bot needs for the job, or float.MaxValue when it can't get there. A throw counts when
        /// it is the only way there, or the only one for now.</summary>
        internal float Cost(Job j)
        {
            float walk = WalkCost(j);
            Toss t = TossFor(j, walk);
            return t != null ? t.Secs : walk;
        }

        // on foot it would stand at a shut door or an edge, or there till the station comes by: for a pot, which takes a throw, a short wait counts too
        private bool Waits(Job j) { return Idle(j.To, true) > 2f || (j.To.Stops.Count > 0 && Idle(j.To) > (Vessel(j.To) ? 2f : 4f)); }

        /// <summary>This bot's cost for the job is a throw.</summary>
        internal bool Throws(Job j)
        {
            Toss t;
            return plans.TryGetValue(j.Key, out t) && t.Cell >= 0 && t.How != Stage;
        }

        /// <summary>Planner: the bot that must wait to catch this bot's throw for the job, or null.</summary>
        internal Bot Catcher(Job j)
        {
            Toss t;
            return plans.Count > 0 && plans.TryGetValue(j.Key, out t) && Fresh(t) ? t.By : null;
        }

        // a plan still in use: the one under way, or one Cost made lately (a job that turned walkable leaves its old plan behind)
        private bool Fresh(Toss t)
        {
            return t != null && t.Cell >= 0 && (t == toss || Time.time < t.Until + 0.5f);
        }

        // a throw to this bot is being let go or is in the air: it stays put for the catch, whatever the planner has
        private bool Awaited()
        {
            if (Job == null || Job.Act != Act.Catch) return false;
            foreach (Bot b in Team.Bots)
            {
                if (b == this) continue;
                if (b.letGo && b.toss != null && b.toss.By == this) return true;
                foreach (Flight f in b.flights) if (f.By == this && f.Item != null && f.Fly != null && f.Fly.IsFlying()) return true;
            }
            return false;
        }

        // this bot's throw to catcher c: under way, or planned for its job
        private Toss PassTo(Bot c)
        {
            Toss t = toss;
            if (t == null && Job != null) plans.TryGetValue(Job.Key, out t);
            return Fresh(t) && t.By == c ? t : null;
        }

        // the job as it is being planned for this bot
        private bool holding, near;   // near: a pot that comes by here before long: straight into that or not at all
        private float whole, others, stays;  // seconds this one takes on foot, till a bot over there walks the thing all the way, and till anybody does

        // the throw or hand-over that is quicker than the walk, where that is long or there is none
        private Toss TossFor(Job j, float walk)
        {
            if (j.Act != Act.Carry || j.To == null || Field == null || Nav == null || Chef == null || (walk < float.MaxValue && !Waits(j))) return null;
            string key = j.Key;
            Toss t;
            GameObject held = Kitchen.Held(Chef);
            holding = held != null && (j.Item != null ? held == j.Item.Go : j.From != null && held == picked && Job != null && Job.From == j.From);
            near = Vessel(j.To) && Reach(j.To) < float.MaxValue && Idle(j.To, true) <= 2f;
            whole = walk;
            others = holding ? float.MaxValue : Others(j);
            stays = Mathf.Min(walk, others - 3f);   // for less it only went from counter to counter on this side
            // the one under way holds till it lands or is given up, a hand-over yet to start only while its counter stays free, and "no way" only while none is
            if (plans.TryGetValue(key, out t) && ((t == toss && t.Cell >= 0) || (Time.time < t.Until && (t.Cell < 0 ? t.Why == null || !Handable(j) : t.How != Stage || Hands(t.Land, j)))))
            {
                if (t == toss && t.Cell >= 0) t.Secs = (Field.Dist[t.Cell] < float.MaxValue ? Secs(t.Cell) : 0f) + 0.8f;
                return t.Cell >= 0 && t.Secs < walk ? t : null;
            }
            if (plans.Count > 60) plans.Clear();
            t = Plan(j);
            t.Until = Time.time + (t.Cell >= 0 ? 1f : 2f);
            plans[key] = t;
            if (t.Cell < 0 && t.Why != null && Brain.Trace && Time.time > sayAt)
            {
                sayAt = Time.time + 5f;
                Plugin.Log.LogInfo("máy " + (Index + 1) + ": không ném được " + j + " (" + t.Why + ")");
            }
            return t.Cell >= 0 && t.Secs < walk ? t : null;
        }

        // a crate serves both sides: who is cut off from the boards hands its food over to those beside them
        private float Others(Job j)
        {
            Station lies = j.From ?? (j.Item != null ? j.Item.On : null);
            if (lies != null) return lies.Crate != null && !near ? float.MaxValue : Later(lies, j.To);
            int cell = j.Item != null && j.Item.Loose ? Nav.Index(j.Item.Pos) : -1;
            return cell >= 0 && Taker(null, cell, j.To) ? 0f : float.MaxValue;
        }

        // how long a bot over there still waits till it gets to both station s and the job's: 0 when it walks up at once, MaxValue when none ever does,
        // or none in less than so many seconds. One on this side has the same ride before it, and one that comes over for it has to get back.
        // laid: in so many seconds it lies there; below 0: it does already
        private float Later(Station s, Station to, float within = float.MaxValue, float laid = -1f)
        {
            float soon = float.MaxValue, mine = Reach(to);
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null || b.Field == null) continue;
                float secs = b.Reach(to);
                if (secs == float.MaxValue || secs + 3f > mine || (secs += b.Reach(s)) >= within || b.Crosses(s)) continue;
                if (laid >= 0f && s.Drifts && b.Lifts(s, laid) == float.MaxValue) continue;   // in his reach now, but gone by then: a pot went round with it for 42 s
                float got = b.Reach(s) + 0.5f + Flat(s.Pos, to.Pos) / b.Pace, then = b.When(to, got);   // with it in his hands: the pass may have moved to this side by then
                if (then < float.MaxValue) soon = Mathf.Min(soon, Mathf.Max(Mathf.Max(b.Idle(s), b.Idle(to)), then - got));
            }
            return soon;
        }

        // it gets to a station only through a portal or a cannon, or carried across by a floor
        private bool Crosses(Station s)
        {
            Stop at = null;
            if (s.Stops.Count > 0) When(s, out at);
            int c = Closest(at != null ? at.Stand : s.Stand), seams = 0;
            for (int p; c >= 0 && (p = Field.Parent[c]) >= 0; c = p)
                if (Nav.LayerOf(c) != Nav.LayerOf(p)) seams++;
                else if (Mathf.Abs(c % Nav.W - p % Nav.W) > 1 || Mathf.Abs(c / Nav.W - p / Nav.W) > 1) return true;
            return seams > 1 && Idle(s, true) > 2f;
        }

        // the first of these cells it gets to, or -1
        private int Closest(List<int> cells)
        {
            int best = -1;
            foreach (int c in cells) if (Field.Dist[c] < (best < 0 ? float.MaxValue : Field.Dist[best])) best = c;
            return best;
        }

        /// <summary>A vessel on this side: a throw from right where the bot stands, once the food in its hands flies in from
        /// there. Aiming takes as long as putting down (0.2 s), and the rest of the way there and back is saved, so it is never
        /// slower than walking up, whatever comes next; nearer than 2 m that isn't worth a miss. Looked at again on the way.</summary>
        private Toss Here(Job j, GameObject held)
        {
            if (toss != null && toss.How == Pot && toss.Land == j.To) return toss;   // under way
            if (Time.time < lookAt || !Pad.CanDash() || !Vessel(j.To) || !Throwable(held) || Windy() || Nav.Steered(Kitchen.Pusher(j.To))) return null;   // in a dash it would run on while it aims; a big pot being pushed is gone before the food is there
            if (Chef.CurrentInteractionObjects.m_interactable != null || Chef.GetCurrentlyInteracting() != null) return null;   // Use would work that board (its own, until the game has seen the food go)
            lookAt = Time.time + 0.1f;
            Bounds box;
            if (!CatchBox(j.To, out box)) return null;
            Vector3 pos = Chef.transform.position, at;
            float d = Flat(box.center, pos), top, lag;
            if (d < 2f || d > (j.To.Pot != null ? 8.3f : 7.6f)) return null;   // the big pot's catch is two tiles wide
            if (Nav.DriftAt(pos) != Vector3.zero || Lilies.On(Nav.Index(pos)) || Icy(out top, out lag)) return null;   // never stand still there
            Measure(held, true);
            Transform on;
            for (int side = 0; side < 2; side++)
            {
                bool x = Broad(box, pos) == (side == 0);
                Vector3 to = Mouth(box, pos, x), aim = to - pos;
                aim.y = 0f;
                aim.Normalize();
                if (!Cramped(pos, aim) && Predict(Release(pos, aim), aim, j.To, out at, out on) == Pot && !ChefNear(true)) return new Toss { Cell = Nav.Index(pos), To = to, X = x, How = Pot, Land = j.To };
            }
            return null;
        }

        // --- planning -------------------------------------------------------------------------------------------

        private Toss Plan(Job j)
        {
            var t = new Toss();
            GameObject item = holding ? Kitchen.Held(Chef) : j.Item != null ? j.Item.Go : j.From != null && j.From.Crate != null ? j.From.Crate.m_itemPrefab : null;
            if (item == null && (j.From == null || j.From.Crate != null)) { t.Why = "không ném thứ này"; return t; }   // off a stack: which plate isn't known yet, but over a counter it goes like any other
            float pickup = holding ? 0f : PickupCost(j);
            if (pickup == float.MaxValue) return t;
            Vector3 from = holding ? Chef.transform.position : j.From != null ? j.From.Pos : j.Item.Pos;
            s_picks.Clear();
            s_freeTops = s_relays = 0;
            if (near ? others < float.MaxValue : others <= 4f) return t;   // a bot over there walks it all the way
            bool comes = Reach(j.To) < float.MaxValue && Idle(j.To, true) <= 2f;   // here it only waits for it: over a counter or straight there, nothing dearer to work out
            Stages(j, pickup, from);
            Toss was;
            if (!plans.TryGetValue(j.Key, out was) && holding && Job != null && Job.Item == null && Job.To == j.To) plans.TryGetValue(Job.Key, out was);   // just out of its crate: that search goes on
            string why = item == null || !Throwable(item) ? "không ném thứ này" : was != null && was.Cell < 0 && Time.time < was.Until ? was.Why : Windy() ? "có gió" : null;   // shortcut: wind pushes flying items and the prediction leaves it out, no throws on windy levels until it is modelled
            if (why == null)
            {
                Measure(item, holding);
                Arc();
                // where the bot can stand: its own floor, off walkways
                s_stand.Clear();
                for (int i = 0; i < Field.Dist.Length; i++)
                    if (Field.Dist[i] < float.MaxValue && Nav.Open(i) && Nav.Drift[i] == Vector2.zero && Free(i) && ((Nav.Flags[i] & Nav.Ice) == 0 || !NearDeadly(i, 2)) && !Nav.Floe(i)
                        && (holding || !Nav.OnPiece(i) || Nav.MovesIn(Nav.Piece[i]) > Go(i, pickup, from, false) + 3f)
                        && !Nav.Elsewhere(i, Go(i, pickup, from, holding) + 1f) && Nav.Finds(i)) s_stand.Add(i);
                Brain.Keep(s_stand, i => !Lilies.On(i));   // OffPad steps it off a pad mid-aim: from one only where there is no firm floor
                // the job's own station, else a free counter, a patch of floor or a bot where another bot takes it on
                if (Vessel(j.To)) Spots(j.To, Pot, 0f, pickup, from, holding);
                else if (j.To.Kind == Spot.Counter || j.To.Kind == Spot.Board) Spots(j.To, Top, 0f, pickup, from, holding);
                foreach (Station s in Kitchen.Stations)
                {
                    float later = near || s.Kind != Spot.Counter || s == j.To || s.Shut || Reach(s) < float.MaxValue ? float.MaxValue : Later(s, j.To, whole, pickup + 1.5f);
                    if (later >= stays) continue;
                    s_relays++;
                    Spots(s, Top, 0.5f + later + Flat(s.Pos, j.To.Pos) / Pace, pickup, from, holding);
                }
                if (!comes && !fSplats && Kitchen.KindOf(item) == Kind.Raw) FloorSpots(j.To, pickup, from, holding);   // never chopped or cooked food on the floor
                if (!comes) Catchers(j, pickup, from, holding);
            }
            if (s_picks.Count == 0) { t.Why = why ?? "không có chỗ đứng ném tới, " + s_freeTops + " bàn trống nhận được (" + s_relays + " bàn bên kia có máy lấy tiếp)"; return t; }
            s_picks.Sort(delegate (Pick a, Pick b) { return a.Secs.CompareTo(b.Secs); });
            s_missed.Clear();
            List<Pick> before = was != null && was.Missed != null && Time.time < was.Until + 5f ? was.Missed : new List<Pick>();
            int old = before.Count;
            bool cut = why != null;   // places left out: for the limits, or all of them
            for (int i = 0; i < s_picks.Count; i++)
            {
                Pick p = s_picks[i];
                if (p.How != Stage && p.Secs >= whole) continue;   // no quicker than the walk: a plan kept would hold a catcher ready for a throw that never comes
                if (p.How != Stage)   // a hand-off on foot needs no flight
                {
                    if (s_missed.Count >= 10) { cut = true; continue; }
                    int missed = 0;
                    bool beside = false;   // right where one like it missed
                    foreach (Pick m in s_missed)
                        if (m.How == p.How && m.Land == p.Land) { missed++; beside |= Beside(m, p); }
                    foreach (Pick m in before) beside |= Beside(m, p);
                    if (beside) continue;
                    if (missed >= (p.How == Top ? 2 : 4)) { cut = true; continue; }   // that target is out of reach from here: the next ones get a look, its other spots the next time
                    Vector3 feet = Nav.Pos(p.Cell), aim = p.To - feet;
                    aim.y = 0f;
                    if (aim.sqrMagnitude < 0.01f) continue;
                    aim.Normalize();
                    if (Cramped(feet, aim)) { t.Why = "đồ trong tay chạm tường"; continue; }   // no miss: the spot beside it may do
                    s_missed.Add(p);
                    if (p.How == Catch) Watch(p.By, p.To, -aim);   // it will stand there facing this way
                    Vector3 at;
                    Transform on;
                    int how = Predict(Release(feet, aim), aim, p.Land, out at, out on);
                    cBy = null;
                    bool yet = how == Miss && p.Land != null && p.Land.Drifts && s_end.StartsWith("nước");   // over free water, to where it has yet to drift: looked at again before it lets go (Clear)
                    if (!yet && (how != p.How || (how == Floor && !FloorTakes(at, aim, j.To)))) { t.Why = "đường bay vướng: " + Say(how) + " (" + s_end + ") ở " + at.ToString("F1"); before.Add(p); continue; }
                    if (ChefNear(false)) { t.Why = "người chơi gần đường bay"; if (was != null && was.Cell < 0) before.Add(p); continue; }   // only one who stays: who walks past is gone by the next search
                }
                t.Cell = p.Cell;
                t.To = p.To;
                t.X = p.X;
                t.How = p.How;
                t.Land = p.Land;
                t.By = p.By;
                t.Spot = p.Spot;
                t.Secs = p.Secs;
                t.Why = null;
                t.Missed = cut || (old > 0 && p.How != Stage) ? before : null;   // none left to try, and found without the older ones or still over a counter: the next search starts afresh, what was in the way may be gone
                return t;
            }
            if (s_missed.Count > 0) t.Missed = before;   // else all have had a look: from the start again
            else if (t.Why == null && was != null) t.Why = was.Why ?? "đã thử hết chỗ ném";   // with no reason at all TossFor would not look for a counter
            return t;
        }

        private bool Beside(Pick a, Pick b)
        {
            return a.How == b.How && a.Land == b.Land && a.X == b.X && a.By == b.By && Flat(Nav.Pos(a.Cell), Nav.Pos(b.Cell)) < 0.9f;
        }

        // a loop: a lambda in TossFor made garbage at every price
        private bool Handable(Job j, bool any = true)
        {
            if (!near) foreach (Station s in Kitchen.Stations) if (Hands(s, j, any)) return true;
            return false;
        }

        // any: also a counter whose bot gives way to this job (Landing), but only when no other is free
        private bool Hands(Station s, Job j, bool any = true)
        {
            return !near && (s.Kind == Spot.Counter || s.Kind == Spot.Board) && s.Free && !s.Shut && s.Attach != null && s != j.To && !Landing(s, any ? j : null) && Reach(s) < float.MaxValue && Later(s, j.To, whole, Lays(s, j)) < stays
                && (s.Kind == Spot.Board ? OverBoard(s, j) : !any || !Landing(s) || !Handable(j, false));
        }

        // in how many seconds this bot has the job's thing on a counter that drifts
        private float Lays(Station s, Job j)
        {
            if (holding || !s.Drifts) return Reach(s);
            return Mathf.Max(Reach(s), PickupCost(j) + 0.5f + Flat(j.From != null ? j.From.Pos : j.Item.Pos, s.Pos) * 1.3f / Pace);
        }

        // over a board only where the two share no counter, and another board stays free to chop on
        private bool OverBoard(Station board, Job j)
        {
            foreach (Station c in Kitchen.Stations) if (c.Kind == Spot.Counter && c.Stand.Count > 0 && Reach(c) < float.MaxValue && Taker(c, -1, j.To)) return false;
            foreach (Bot b in Team.Bots) if (b != this && b.Job != null && b.Job.To == board) return false;
            return Brain.BoardToSpare();
        }

        /// <summary>Planner: the counter over which this bot hands the job's thing to one on the other side, or null.</summary>
        internal Station Passes(Job j)
        {
            float walk = Reach(j.To);
            Toss t = TossFor(j, walk < float.MaxValue ? WalkCost(j) : walk);
            return t != null && t.How == Stage ? t.Land : null;
        }

        // a counter this bot reaches and a bot over there takes it on from: a hand-off on foot, for anything carried. One that has yet to come round or slide over there only when there is no other
        private void Stages(Job j, float pickup, Vector3 from)
        {
            for (int pass = 0; pass < 2 && s_picks.Count == 0; pass++)
                foreach (Station s in Kitchen.Stations)
                {
                    if (!Hands(s, j) || (Later(s, j.To, whole) > 4f) != (pass == 1)) continue;
                    int cell = Closest(s.Stand);
                    if (cell >= 0) s_picks.Add(new Pick { Secs = Go(cell, pickup, from, holding) + 0.5f + Flat(s.Pos, j.To.Pos) / Pace, Cell = cell, How = Stage, To = s.Pos, Land = s });
                }
        }

        // a bot over there that waits with empty hands on a spot the throw comes by, facing it: the game's own catch takes it.
        // For each stand spot, the catch spot that has the item soonest at the job's station.
        // shortcut: stand spots × catch spots per catcher (about 133 × 100 on rapids 2-1), on a big floor every other of them, a real search if a throw is missed for it
        private void Catchers(Job j, float pickup, Vector3 from, bool holding)
        {
            bool big = s_stand.Count > 200;
            float mine = Reach(j.To);
            foreach (Bot c in Team.Bots)
            {
                if (c == this || c.Chef == null || c.Field == null || !c.Ready || Kitchen.Held(c.Chef) != null) continue;
                float theirs = c.Reach(j.To);
                if (theirs == float.MaxValue || theirs + 3f > mine || c.When(j.To, pickup + 1.5f) == float.MaxValue) continue;   // one on this side waits for the same floor (as in Later)
                if (c.Job != null && c.Job.Act != Act.Catch && (c.Job.Act != Act.Carry || c.Job.Prio > j.Prio)) continue;   // chopping, washing, a fire, or a carry that matters more
                s_land.Clear();
                s_landAt.Clear();
                for (int i = 0; i < c.Field.Dist.Length; i++)   // well off the water (turning to the thrower runs it a step that way) and off station fronts (another bot comes to work there)
                    if (c.Field.Dist[i] < float.MaxValue && (!big || (i % Nav.W % 2 == 0 && i / Nav.W % 2 == 0)) && Nav.Open(i) && Nav.Drift[i] == Vector2.zero && !NearDeadly(i, 4) && !Brain.StandAll.Contains(i) && !Nav.Floe(i) && c.Free(i) && Nav.Finds(i)) { s_land.Add(i); s_landAt.Add(Nav.Pos(i)); }
                foreach (int p in s_stand)
                {
                    if (big && (p % Nav.W + p / Nav.W) % 2 != 0) continue;
                    Vector3 a = Nav.Pos(p);
                    float go = Go(p, pickup, from, holding), best = float.MaxValue;
                    int spot = -1;
                    for (int k = 0; k < s_land.Count; k++)
                    {
                        float dx = s_landAt[k].x - a.x, dz = s_landAt[k].z - a.z, dd = dx * dx + dz * dz;
                        if (dd < 12.25f || dd > 56.25f) continue;   // 3.5-7.5 m: flown 0.1 s by then, and not yet down
                        float secs = Mathf.Max(go, c.Secs(s_land[k]) + 0.5f) + Flat(s_landAt[k], j.To.Pos) / c.Pace;
                        if (secs < best) { best = secs; spot = k; }
                    }
                    if (spot >= 0) s_picks.Add(new Pick { Secs = best + 0.8f, Cell = p, How = Catch, To = s_landAt[spot], Spot = s_land[spot], By = c });
                }
            }
        }

        // how far a station that is read ahead has gone in so many seconds
        private static Vector3 Drift(Station s, float secs) { return s.Reel.Soon(s.Go.transform, secs) - s.Go.transform.position; }

        // stand spots from which the item comes down on station s (Top) or goes through its pot's catch (Pot)
        private void Spots(Station s, int how, float extra, float pickup, Vector3 from, bool holding)
        {
            if (s.Fire || (s.Attach == null && s.Pot == null) || Landing(s)) return;
            Vector3 c;
            Bounds b = new Bounds();
            float top = 0f, lo = 0f, hi = 0f, half = 0f;
            if (how == Top)
            {
                if (!Takes(s) || !TopOf(s, out top)) return;
                s_freeTops++;
                c = Live(s);
            }
            else
            {
                if (!CatchBox(s, out b)) return;
                c = b.center;
                lo = b.min.y - fR;
                hi = b.max.y + fR;
                half = Mathf.Max(b.extents.x, b.extents.z);
            }
            bool drifts = s.Drifts;
            Vector3 now = c;
            foreach (int i in s_stand)
            {
                Vector3 p = Nav.Pos(i);
                if (drifts)   // where it is once the bot has aimed and the thing has flown: planned for now, a pot was 1 to 3 m further off by then, out of reach, four times in a row
                {
                    c = now + Drift(s, Go(i, pickup, from, holding) + 1f);
                    if (how == Pot) b.center = c;
                }
                float d = Flat(p, c);
                if (d > 9f || d < 1f) continue;
                float miss = 0f;
                if (how == Top)
                {
                    float x = LandX(top + fR - p.y);
                    miss = Mathf.Abs(x - d);
                    if (x < 0f || miss > 0.35f) continue;   // a station top is 1.2 m across and holds what lands on it at once (Clear turns down its edge)
                }
                else if (!Passes(d, half, lo - p.y, hi - p.y) || (drifts && !Passes(Flat(p, now + Drift(s, Go(i, pickup, from, holding) + 2f)), half, lo - p.y, hi - p.y))) continue;   // a second later still: the nearest spot is one it is just drifting out of reach of
                float secs = Go(i, pickup, from, holding) + 0.8f + extra + 2f * miss;   // the bot stands up to 0.2 m off the cell's middle too
                if (how == Top) { s_picks.Add(new Pick { Secs = secs, Cell = i, How = Top, To = c, Land = s }); continue; }
                bool broad = Broad(b, p);
                s_picks.Add(new Pick { Secs = secs, Cell = i, How = Pot, To = Mouth(b, p, broad), X = broad, Land = s });
                s_picks.Add(new Pick { Secs = secs + 0.01f, Cell = i, How = Pot, To = Mouth(b, p, !broad), X = !broad, Land = s });   // in a row of pots the first one is behind the next pot
            }
        }

        // floor another bot reaches and this one doesn't: one landing per stand spot, the one nearest the job's station
        private void FloorSpots(Station to, float pickup, Vector3 from, bool holding)
        {
            s_takers.Clear();
            foreach (Bot b in Team.Bots)
                if (b != this && b.Chef != null && b.Field != null && b.Reach(to) < float.MaxValue) s_takers.Add(b);
            s_land.Clear();
            List<Station> serving = Kitchen.Stations.FindAll(s => s.Kind == Spot.Conveyor && Brain.RunsInto(s) != null && Brain.RunsInto(s).Kind == Spot.Pass);
            for (int i = 0; i < Nav.Flags.Length && s_takers.Count > 0; i++)
            {
                if (Field.Dist[i] < float.MaxValue || !Nav.Open(i) || Nav.Drift[i] != Vector2.zero || NearDeadly(i, 3) || Lilies.On(i)) continue;
                if (serving.Exists(s => Flat(s.Pos, Nav.Pos(i)) < 3f)) continue;   // a belt takes up food that a chef's feet push against it, and this one would serve it
                foreach (Bot b in s_takers) if (b.Field.Dist[i] < float.MaxValue) { s_land.Add(i); break; }
            }
            if (s_land.Count == 0) return;
            Vector3 goal = Live(to);
            s_land.Sort((x, y) => Flat(Nav.Pos(x), goal).CompareTo(Flat(Nav.Pos(y), goal)));   // the first one it comes down on is the nearest
            s_landAt.Clear();
            foreach (int l in s_land) s_landAt.Add(Nav.Pos(l));
            foreach (int c in s_stand)
            {
                Vector3 p = Nav.Pos(c);
                int k = s_landAt.FindIndex(q => { float d = Flat(p, q); return d <= 9f && d >= 3f && Mathf.Abs(LandX(q.y + fR - p.y) - d) <= 0.2f; });
                if (k >= 0) s_picks.Add(new Pick { Secs = Go(c, pickup, from, holding) + 1.8f + 0.5f * Flat(s_landAt[k], goal) / Pace, Cell = c, How = Floor, To = s_landAt[k], Spot = s_land[k] });
            }
        }

        // seconds to a stand spot: from here with the item in hand, else by way of the pick-up (as WalkCost prices a carry)
        private float Go(int cell, float pickup, Vector3 from, bool holding)
        {
            float walk = Secs(cell);
            return holding ? walk : pickup + 0.5f + Mathf.Max(Flat(from, Nav.Pos(cell)) * 1.3f / Pace, walk - pickup);
        }

        // another bot fetches it from there (station s, else floor cell) and takes it on to the job's station
        private bool Taker(Station s, int cell, Station to)
        {
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null || b.Field == null || b.Reach(to) == float.MaxValue) continue;
                if (s != null ? b.Reach(s) < float.MaxValue : b.Field.Dist[cell] < float.MaxValue) return true;
            }
            return false;
        }

        private Station passes;   // where its hand-over or throw goes, as of the last think

        // a throw is on its way there, or what another bot brings to that counter; a job worth less than the hand-over j, with nothing in hand yet, gives way (the next think plans it anew)
        private bool Landing(Station s, Job j = null)
        {
            foreach (Bot b in Team.Bots)
            {
                foreach (Flight f in b.flights) if (f.Land == s && (b != this || s.Item == null)) return true;   // its own next part may follow into the same pot
                if (b == this) continue;
                if (s.Kind == Spot.Counter && b.Job != null && b.Job.To == s && (j == null || b.Job.Prio >= j.Prio || Kitchen.Held(b.Chef) != null)) return true;
                if (b.passes == s || (b.toss != null && b.toss.Land == s)) return true;
            }
            return false;
        }

        internal static bool Throwable(GameObject go)
        {
            Kind k = Kitchen.KindOf(go);
            if (k != Kind.Raw && k != Kind.Food) return false;   // never plates, pots, utensils or chefs, even when a mod makes them throwable
            if (go.GetComponent<ThrowableItem>() == null || go.GetComponent<CatchableItem>() == null) return false;
            ServerIngredientContainer box = go.GetComponent<ServerIngredientContainer>();
            return box == null || box.GetContentsCount() == 0;   // a filled bun: the game says no anyway
        }

        private static bool Windy()
        {
            if (Time.time < s_windAt) return s_windy;
            s_windAt = Time.time + 5f;
            s_windy = false;
            foreach (WindVolume w in Object.FindObjectsOfType<WindVolume>()) s_windy |= w.isActiveAndEnabled;
            return s_windy;
        }

        // size and drag of what flies (a crate's item before it exists: a typical one)
        private void Measure(GameObject item, bool live)
        {
            fLive = live ? item.GetComponent<ServerCatchableItem>() : null;
            fBody = null;
            fSplats = item.GetComponent<ServerSplattable>() != null || item.GetComponent<Splattable>() != null;
            fR = 0.15f;
            fDrag = 2f;
            PhysicalAttachment pa = item.GetComponent<PhysicalAttachment>();
            if (pa != null && pa.m_rigidBodyParams != null) fDrag = pa.m_rigidBodyParams.m_drag;
            if (pa != null && pa.m_container != null) fDrag = pa.m_container.drag;
            Collider col = item.GetComponent<Collider>();
            BoxCollider box = col as BoxCollider;
            fHalf = box != null ? Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f : new Vector3(0.35f + fR, 0f, fR);   // else as wide as most foods (Bumps)
            if (!live || col == null || col.bounds.extents.y < 0.01f) return;
            fR = Mathf.Clamp(col.bounds.extents.y, 0.08f, 0.3f);
            if (Kitchen.Held(Chef) != item) return;
            s_lift = Chef.transform.InverseTransformPoint(col.bounds.center);
            Quaternion back = Quaternion.Inverse(Chef.transform.rotation);
            fBody = col;
            fOff = back * (item.transform.position - col.bounds.center);
            fTurn = back * item.transform.rotation;
        }

        private Vector3 Release(Vector3 feet, Vector3 aim)
        {
            return feet + Vector3.up * s_lift.y + aim * s_lift.z + Vector3.Cross(Vector3.up, aim) * s_lift.x;
        }

        // the game lets go of nothing that touches a wall or counter in the chef's hands: its test (IsHeldItemInsideStaticCollision), for a
        // spot the bot isn't at yet: it will stand up to 0.1 m off the cell's middle
        private bool Cramped(Vector3 feet, Vector3 aim)
        {
            Quaternion turn = Quaternion.LookRotation(aim) * (fBody != null ? fTurn : Quaternion.identity);
            BoxCollider box = fBody as BoxCollider;
            Vector3 half = fBody != null ? fBody.bounds.extents : new Vector3(fHalf.x, 0.08f, fHalf.z);   // not in hand yet: thin, so a wall counts and a counter's top doesn't
            if (box != null)   // the game measures along the world's axes, so a box counts for more when it stands askew
            {
                half = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;
                Vector3 x = turn * Vector3.right * half.x, y = turn * Vector3.up * half.y, z = turn * Vector3.forward * half.z;
                half = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            }
            return Physics.CheckBox(Release(feet, aim), half * 0.5f + new Vector3(0.1f, 0f, 0.1f), turn, LayerMask.GetMask("Default", "Ground", "Walls", "Worktops", "PlateStationBlock", "CookingStationBlock"), QueryTriggerInteraction.Ignore);
        }

        // the flight in the throw's own plane: (ahead, up) of the item's centre from the chef's feet, a physics step apart
        private void Arc()
        {
            s_arc.Clear();
            AttachmentThrower th = Chef.GetComponent<AttachmentThrower>();
            if (th == null) return;
            float dt = Time.fixedDeltaTime, k = Mathf.Max(0f, 1f - fDrag * dt);
            Vector2 v = new Vector2(th.m_throwForce, Mathf.Tan(th.m_throwInclination * Mathf.Deg2Rad) * th.m_throwForce);
            Vector2 x = new Vector2(s_lift.z, s_lift.y);
            for (int n = 0; n < 200 && x.y > -3f; n++)
            {
                v.y += Physics.gravity.y * dt;
                v *= k;
                x += v * dt;
                s_arc.Add(x);
            }
        }

        // how far ahead the centre comes down through height h (from the chef's floor), or -1
        private static float LandX(float h)
        {
            for (int i = 1; i < s_arc.Count; i++)
            {
                Vector2 a = s_arc[i - 1], b = s_arc[i];
                if (b.y <= h && a.y > h && b.y < a.y) return Mathf.Lerp(a.x, b.x, (a.y - h) / (a.y - b.y));
            }
            return -1f;
        }

        // the centre passes within half of d ahead at a height between lo and hi
        private static bool Passes(float d, float half, float lo, float hi)
        {
            foreach (Vector2 a in s_arc)
                if (Mathf.Abs(a.x - d) <= half && a.y >= lo && a.y <= hi) return true;
            return false;
        }

        // --- the game's rules for a landing ---------------------------------------------------------------------------

        // what stands there; the big pot is its own station
        private static GameObject PotOn(Station s)
        {
            return s == null ? null : s.Pot != null ? s.Go : s.Attach != null ? s.Attach.InspectItem() : null;
        }

        private static bool Vessel(Station s)
        {
            GameObject pot = PotOn(s);
            return pot != null && pot.GetComponent<ServerIngredientCatcher>() != null;
        }

        private static Vector3 Live(Station s)
        {
            return s.OnGrid && s.Grid != null ? s.Grid.GetPosFromGridLocation(s.Cell) : s.Go.transform.position;   // Pos is a few seconds old on a raft
        }

        // empty, catches what lands on it, and (the game's own test, when the item exists) would hold this item
        private bool Takes(Station s)
        {
            if (s.Attach == null || s.Fire || s.Attach.InspectItem() != null) return false;
            AttachStation a = s.Attach.GetComponent<AttachStation>();
            if (a != null && !a.m_canCatch) return false;
            if (fLive == null) return s.Kind == Spot.Counter || s.Kind == Spot.Board;
            return Catches(s.Attach, fLive);
        }

        private static bool Catches(IHandleCatch st, ServerCatchableItem item)
        {
            try { return st.CanHandleCatch(item, Vector2.up); }
            catch { return false; }   // some catchers' tests assume a flying item
        }

        // the height of a station's top, from above; kept from its own height, which a floor that rises or sinks changes
        private static bool TopOf(Station s, out float top)
        {
            Vector3 c = Live(s);
            if (s_tops.TryGetValue(s, out top)) { top += c.y; return true; }
            if (s_tops.Count > 300) s_tops.Clear();
            top = float.MinValue;
            int n = Physics.RaycastNonAlloc(c + Vector3.up * 3f, Vector3.down, s_rays, 4f, Mask(), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Kitchen.StationOf(s_rays[i].collider.gameObject) == s && s_rays[i].normal.y > 0.7f) top = Mathf.Max(top, s_rays[i].point.y);
            if (top == float.MinValue) return false;
            s_tops[s] = top - c.y;
            return true;
        }

        // the catch triggers of a station and of the pot on it
        private static bool CatchBox(Station s, out Bounds box)
        {
            box = new Bounds();
            bool any = false;
            GameObject pot = PotOn(s);
            for (int k = 0; k < 2; k++)
            {
                GameObject go = k == 0 ? pot : s.Attach != null ? s.Attach.gameObject : null;
                if (go == null || go.GetComponent<ServerAttachmentCatchingProxy>() == null) continue;
                foreach (Collider c in go.GetComponents<Collider>())
                {
                    if (!c.enabled || !c.isTrigger) continue;
                    if (any) box.Encapsulate(c.bounds);
                    else { box = c.bounds; any = true; }
                }
            }
            return any;
        }

        // the middle of a catch's near side: foods are up to 1.3 m wide and a tile 1.2 m, so one coming in at the side is the
        // next pot's first
        private static Vector3 Mouth(Bounds box, Vector3 from, bool x)
        {
            Vector3 d = from - box.center;
            return box.center + (x ? Vector3.right * Mathf.Sign(d.x) * box.extents.x : Vector3.forward * Mathf.Sign(d.z) * box.extents.z);
        }

        // of the two sides a catch shows a chef, the one it stands more in front of: the one along x?
        private static bool Broad(Bounds box, Vector3 from)
        {
            return Mathf.Abs(from.x - box.center.x) > Mathf.Abs(from.z - box.center.z);
        }

        // what a thrown item hits: what the item's layer collides with, less chefs (kept off the path by ChefNear) and held things
        private static int Mask()
        {
            if (s_layer >= 0) return s_mask;
            s_layer = LayerMask.NameToLayer("Attachments");
            if (s_layer < 0) s_layer = 0;
            s_mask = 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(s_layer, l)) s_mask |= 1 << l;
            foreach (string name in new[] { "Players", "PlayersRespawn", "HeldAttachments", "PlayerTriggerZone", "Ignore Raycast", "UI" })
            {
                int l = LayerMask.NameToLayer(name);
                if (l >= 0) s_mask &= ~(1 << l);
            }
            return s_mask;
        }

        /// <summary>The item's flight from its centre p along aim, a physics step at a time as the engine moves it
        /// (gravity, then drag), until it lands or something catches it. want: the station it should end on or in.</summary>
        private int Predict(Vector3 p, Vector3 aim, Station want, out Vector3 at, out Transform on)
        {
            at = p;
            on = null;
            s_path.Clear();
            s_end = "không bay";
            AttachmentThrower th = Chef.GetComponent<AttachmentThrower>();
            if (th == null) return Miss;
            int mask = Mask();
            Vector3 v = aim * th.m_throwForce + Vector3.up * Mathf.Tan(th.m_throwInclination * Mathf.Deg2Rad) * th.m_throwForce;
            float dt = Time.fixedDeltaTime, k = Mathf.Max(0f, 1f - fDrag * dt);
            int inside = 0, near = 0;
            for (int n = 0; n < 200; n++)
            {
                v = (v + Physics.gravity * dt) * k;
                Vector3 step = (v - s_frame) * dt;   // in the frame of a moving target (Rafts.cs)
                float len = step.magnitude;
                if (len < 1e-5f) break;
                RaycastHit hit;
                bool struck = Physics.SphereCast(p, fR, step / len, out hit, len, mask, QueryTriggerInteraction.Ignore);
                p = struck ? p + step / len * hit.distance : p + step;
                s_path.Add(p);
                at = p;
                Quaternion look = Quaternion.LookRotation(aim);
                if (inside == 0 && (Vessel(want) || cBy != null) && (Bumps(p, look, mask, want) || Bumps(p - step * 0.5f, look, mask, want))) { s_end = "sát tường"; return Miss; }
                int caught = Triggers(p, look, want);
                if (caught < 0 && inside == 0) return Miss;   // the first one it touches has it
                inside = caught != 0 ? inside + 1 : 0;
                if (inside >= 2 || (inside > 0 && struck)) { s_end = "nồi"; return Pot; }   // the catch looks once a frame: two steps inside
                near = cBy != null && !struck && InReach(p, v, (n + 1) * dt) ? near + 1 : 0;   // a landing ends the flight before the frame's catch
                if (near >= 2) { s_end = "máy " + (cBy.Index + 1); return Catch; }
                if (!struck) { if (p.y < -5f) break; continue; }
                GameObject go = hit.collider.gameObject;
                on = hit.collider.transform;
                s_end = go.name;
                if (hit.normal.y < 0.7f) return Miss;   // a side hit: it bounces on, nobody can tell where
                Station s = Kitchen.StationOf(go);
                if (s != null) return s == want && want.Attach != null && want.Attach.InspectItem() == null ? Top : Miss;   // on a station with something on it: it lies on that
                Rigidbody rb = hit.collider.attachedRigidbody;
                if ((rb != null && !rb.isKinematic) || go.GetComponentInParent<ServerCarryableItem>() != null) return Miss;   // something loose on the floor
                int cell = Nav.Index(p);
                return Nav.Open(cell) && Mathf.Abs(p.y - fR - Nav.Pos(cell).y) < 0.3f ? Floor : Miss;
            }
            s_end = "không rơi xuống";
            return Miss;
        }

        // a wall or a tall station beside the path: the cast is a ball as thick as the food is high, the food up to 1.3 m wide
        private bool Bumps(Vector3 p, Quaternion look, int mask, Station want)
        {
            Vector3 way, wide = look * Vector3.right * Mathf.Max(0f, fHalf.x - fR);
            float deep;
            int n = fBody != null ? Physics.OverlapSphereNonAlloc(p, 0.8f, s_hits, mask, QueryTriggerInteraction.Ignore)
                                  : Physics.OverlapCapsuleNonAlloc(p - wide, p + wide, fR, s_hits, mask, QueryTriggerInteraction.Ignore);   // not in hand yet: as wide as most foods
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i];
                if (want != null && (c.transform.IsChildOf(want.Go.transform) || (want.Pot != null && want.Go.transform.IsChildOf(c.transform)))) continue;   // the pot it goes into, the big one with the base it is pushed by
                if (fBody == null ? c.bounds.max.y > p.y - fR + 0.1f
                    : Physics.ComputePenetration(fBody, p + look * fOff, look * fTurn, c, c.transform.position, c.transform.rotation, out way, out deep) && deep > 0.02f && way.y < 0.7f) return true;
            }
            return false;
        }

        // the catcher Predict looks out for: standing at 'at' facing fwd, with its own catch distance and angle
        private void Watch(Bot c, Vector3 at, Vector3 fwd)
        {
            cBy = c;
            cAt = at;
            fwd.y = 0f;
            cFwd = fwd.normalized;
            AttachmentCatcher ac = c.Chef.GetComponent<AttachmentCatcher>();
            cReach = ac != null ? ac.m_catchDistance : 1.8f;
            cAngle = ac != null ? ac.m_catchAngleMax : 120f;
        }

        // the watched bot's catch, with a margin (PlayerControls.ScanForCatch: 2 m and 45° each way of its front;
        // ServerAttachmentCatcher.CanHandleCatch: flown 0.1 s, within its catch distance, coming at it)
        private bool InReach(Vector3 p, Vector3 v, float t)
        {
            Vector3 d = p - cAt, flat = new Vector3(d.x, 0f, d.z);
            return t >= 0.15f && d.magnitude <= cReach - 0.25f && flat.sqrMagnitude > 0.01f && Vector3.Angle(cFwd, flat) <= 35f
                && Vector2.Angle(new Vector2(v.x, v.z), new Vector2(-cFwd.x, -cFwd.z)) <= cAngle - 20f;
        }

        // -1: it ends here (water, void) or another catcher takes it; 1: want's pot catches it; 0: neither
        private int Triggers(Vector3 p, Quaternion look, Station want)
        {
            Vector3 wide = look * Vector3.right * 0.35f;
            int n = fBody != null ? Physics.OverlapSphereNonAlloc(p, 0.8f, s_hits, ~0, QueryTriggerInteraction.Collide)
                                  : Physics.OverlapCapsuleNonAlloc(p - wide, p + wide, fR, s_hits, ~0, QueryTriggerInteraction.Collide);
            int res = 0;
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i];
                Vector3 way;
                float deep;
                if (!c.isTrigger || (fBody != null && !Physics.ComputePenetration(fBody, p + look * fOff, look * fTurn, c, c.transform.position, c.transform.rotation, out way, out deep))) continue;
                RespawnCollider rc = c.GetComponent<RespawnCollider>();
                if (rc != null && rc.enabled && (rc.m_respawnFilter.value & (1 << s_layer)) != 0) { s_end = "nước/vực " + c.name; return -1; }
                ServerAttachmentCatchingProxy proxy = c.GetComponent<ServerAttachmentCatchingProxy>();
                if (proxy == null) continue;
                IHandleCatch by = proxy.GetControllingCatchingHandler();
                if (by is ServerIngredientCatcher)   // a big pot catches by itself, also what was meant for another place
                {
                    bool its = want != null && c.gameObject == want.Go;
                    if (fLive == null ? !its : !Catches(by, fLive)) continue;
                    if (!its) { s_end = "bị " + c.name + " bắt"; return -1; }
                    res = 1;
                    continue;
                }
                ServerAttachStation st = by as ServerAttachStation;
                GameObject there = st != null ? st.InspectItem() : null;
                bool stands = there != null;
                if (st != null && !stands && (want == null || st != want.Attach)) there = Coming(st);
                if (there == null) continue;   // chefs are kept off the path; an empty station takes only what lands on it
                bool takes = fLive != null && stands ? Catches(st, fLive) : there.GetComponent<ServerIngredientCatcher>() != null;
                if (want != null && st == want.Attach) { if (takes || fLive == null) res = 1; }
                else if (takes) { s_end = "bị " + st.name + " bắt"; return -1; }
            }
            return res;
        }

        // the pot another bot is about to set down there: it would catch what flies past
        private GameObject Coming(ServerAttachStation st)
        {
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null) continue;
                Station s = b.passes != null ? b.passes : b.Job != null && b.Job.Act == Act.Carry ? b.Job.To : null;
                if (s != null && s.Attach == st && Flat(b.Chef.transform.position, s.Pos) < 2.5f) return Kitchen.Held(b.Chef);
            }
            return null;
        }

        // the floor where it lands holds it: floor all the way it slides on, no water near, and another bot takes it on
        private bool FloorTakes(Vector3 at, Vector3 aim, Station to)
        {
            int cell = Nav.Index(at);
            if (!Nav.Open(cell) || NearDeadly(cell, 2) || !Taker(null, cell, to)) return false;
            for (float d = 0.2f; d <= 1.6f; d += 0.2f)
            {
                int c = Nav.Index(at + aim * d);
                if (!Nav.Open(c) || NearDeadly(c, 1)) return false;   // nothing it could slide into (a bin, a fryer)
            }
            return true;
        }

        private static bool NearDeadly(int cell, int r)
        {
            if (cell < 0) return true;
            int cx = cell % Nav.W, cz = cell / Nav.W, floor = Nav.LayerOf(cell);
            for (int z = cz - r; z <= cz + r; z++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || z < 0 || x >= Nav.W || z >= Nav.H) return true;
                    if ((Nav.Flags[z * Nav.W + x] & Nav.Deadly) != 0 || Nav.Cracks.Contains(z * Nav.W + x) || Nav.LayerOf(z * Nav.W + x) != floor) return true;   // a carrying floor ends where its cells do
                }
            return false;
        }

        // a chef near the path: a player gets a wide berth; a bot could catch it or be knocked (bots move on: checked at the throw)
        private bool ChefNear(bool bots, Bot catcher = null)
        {
            foreach (PlayerControls h in Kitchen.Humans)
                if (NearPath(h, 1.6f) || Snatches(h)) return true;
            foreach (Bot b in Team.Bots)
                if (bots && b != this && b != catcher && b.Chef != null && (NearPath(b.Chef, 1.1f) || Snatches(b.Chef))) return true;
            return false;
        }

        // the game puts what flies past the front of a chef with empty hands into them, one that chops too: within 1.8 m, 45°
        // each way (PlayerControls.ScanForCatch, ServerAttachmentCatcher.CanHandleCatch), once flown 0.1 s
        private static bool Snatches(PlayerControls c)
        {
            if (Kitchen.Held(c) != null) return false;
            Vector3 fwd = c.transform.forward;
            fwd.y = 0f;
            for (int n = 4; n < s_path.Count; n++)
            {
                Vector3 d = s_path[n] - c.transform.position;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                Vector3 v = s_path[n] - s_path[n - 1];
                v.y = 0f;
                if (Vector3.Angle(v, -fwd) > 120f) continue;   // the game: only what comes at it
                if (d.sqrMagnitude < 4f && Vector3.Angle(fwd, d) < 55f) return true;
            }
            return false;
        }

        private static bool NearPath(PlayerControls c, float reach)
        {
            Vector3 p = c.transform.position;
            Rigidbody rb = c.GetComponent<Rigidbody>();
            Vector3 q = rb != null ? p + rb.velocity * 0.5f : p;
            Vector3 u = q - p;   // all the way there: one that runs across the line is at neither end when the food comes by
            u.y = 0f;
            foreach (Vector3 x in s_path)
                if (x.y < p.y + 2.2f && Flat(x, p + u * Mathf.Clamp01(Vector3.Dot(x - p, u) / Mathf.Max(u.sqrMagnitude, 1e-4f))) < reach) return true;
            return false;
        }

        private static string Say(int how)
        {
            return how == Pot ? "vào nồi" : how == Top ? "lên bàn" : how == Floor ? "xuống sàn" : how == Catch ? "bắt" : how == Stage ? "qua bàn" : "trượt";
        }

        // --- throwing -------------------------------------------------------------------------------------------

        /// <summary>Carry's way to the job's station by a throw: walk to the spot, aim, check again, let go.
        /// False when the job goes on foot.</summary>
        private bool Tossing(Job j)
        {
            GameObject held = Kitchen.Held(Chef);
            if (letGo)
            {
                if ((object)held == null || held != tossItem) { Thrown(); return true; }   // (a pot can catch it and destroy it within frames)
                Pad.Steer(Vector3.zero);
                if (Time.time - letAt < 0.3f) return true;
                letGo = false;   // the game didn't take the release (Use was being ignored): once more
                aimAt = -1f;
                if (++tossTries >= 2) Abort(j, "thả tay mà không ném");
                return true;
            }
            bool mine = held != null && ((j.Item != null && held == j.Item.Go) || (j.Item == null && held == picked));
            if (!mine) { if (toss == null) return false; StopToss(); return true; }   // lost it mid-throw: let go of Use first
            float walk = WalkCost(j);
            Toss over = TossFor(j, walk), t = over ?? (walk < float.MaxValue ? Here(j, held) : null);
            if (t != toss)
            {
                StopToss(); toss = t; tossItem = held; tossName = held.name;
                there = t != null && over == null;   // from where it stands
                if (t != null && t.How == Stage && Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": đưa " + tossName + " qua " + t.Land + " ở " + Live(t.Land).ToString("F1") + " cho bên kia");
            }
            if (t == null) return false;
            if (t.How == Stage && Reach(t.Land) == float.MaxValue) { Abort(j, "không còn tới được quầy", true); return true; }   // the bridge to it slid off: one stood there for 85 s with a finished pie
            if (t.How == Stage) { t.Until = 0f; t.Land.Passed = Time.time; t.Land.Giver = this; Put(t.Land); return true; }   // a hand-off on foot: a bot over there takes it on from that counter (planned afresh once it lies there, or this one would fetch it back)
            if (t.How == Catch && t.By.Chef == null) { Abort(j, "mất người bắt"); return true; }
            if (t.How == Catch && t.By.Field.Dist[t.Spot] == float.MaxValue && Flat(t.By.Chef.transform.position, Nav.Pos(t.Spot)) >= 1.3f)   // a raft took the spot away: Catching waits only close by
            {
                Abort(j, "máy " + (t.By.Index + 1) + " không tới được chỗ bắt", true);
                return true;
            }
            Vector3 pos = Chef.transform.position;
            if (!there)
            {
                if (goalsFor != t) { goals.Clear(); goals.Add(t.Cell); goalsFor = t; goalCell = -1; phase = Phase.Walk; }
                if (Field.Dist[t.Cell] == float.MaxValue) { Abort(j, "không tới được chỗ đứng", true); return true; }   // a raft took it away
                if (Nav.Index(pos) != t.Cell && !(Pinned() && Flat(pos, Nav.Pos(t.Cell)) < 0.6f)) { Walk(); return true; }   // what it holds hits a wall before the chef is there
                there = true;
            }
            else if (Flat(pos, Nav.Pos(t.Cell)) > 0.6f)
            {
                if (aimAt >= 0f) { Abort(j, "bị đẩy khỏi chỗ", true); return true; }   // a raft carried it off
                there = false;   // ran on past it: back
                Walk();
                return true;
            }
            if (aimAt < 0f)
            {
                float top, lag;
                Halt();
                if (Icy(out top, out lag) && Chef.Motion.GetVelocityXZ().sqrMagnitude > 1f) return true;   // it would slide on while it aims
                if (Chef.CurrentInteractionObjects.m_interactable != null || Chef.GetCurrentlyInteracting() != null) { Abort(j, "trước mặt có chỗ làm việc"); return true; }
                Pad.Use.Hold(true);
                aimAt = Time.time;
                dueAt = aimAt + (t.How == Catch ? 2f + Mathf.Min(t.By.Secs(t.Spot), 6f) : over != null ? 3f : 0.5f);   // on this side it walks on instead
                return true;
            }
            ClientPlayerControlsImpl_Default impl = Chef.GetComponent<ClientPlayerControlsImpl_Default>();
            if (AimingF == null || impl == null || !(bool)AimingF.GetValue(impl))
            {
                Pad.Steer(Vector3.zero);   // until the game aims, the stick would walk
                if (Time.time - aimAt > 0.5f) Abort(j, "không nhắm được");
                return true;
            }
            Track(t);
            Vector3 aim = Lead(t) - pos;   // a target on a raft moves: aim where it is when the item comes down
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.01f) { Abort(j, "đứng ngay chỗ rơi"); return true; }
            aim.Normalize();
            Pad.Steer(aim);   // aiming: the stick only turns the chef
            Vector3 fwd = Chef.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            off = false;
            string why = Vector3.Angle(fwd, aim) > 0.5f ? "đang quay" : Clear(t, held, pos, fwd);
            if (why == null)
            {
                Pad.Steer(Vector3.zero);
                Pad.Use.Hold(false);   // no claim: the game sees the release and throws
                letGo = true;
                letAt = Time.time;
                return true;
            }
            if (!off) offAt = -1f;
            else if (offAt < 0f) offAt = Time.time;
            if (off && Time.time - offAt > 0.3f) Abort(j, why, true);   // the target moved (a raft): plan again from here and now
            else if (Time.time > dueAt) Abort(j, t.How == Catch && !t.By.there ? "máy " + (t.By.Index + 1) + " chưa tới chỗ bắt" : why, t.How == Catch);   // a catch: another spot or catcher at once
            return true;
        }

        // the throw from here and now, by the game's own tests and a fresh prediction: null when it goes where planned
        private string Clear(Toss t, GameObject item, Vector3 pos, Vector3 fwd)
        {
            ServerThrowableItem st = item.GetComponent<ServerThrowableItem>();
            ServerAttachmentThrower thrower = Chef.GetComponent<ServerAttachmentThrower>();
            if (st == null || thrower == null || !st.CanHandleThrow(thrower, new Vector2(fwd.x, fwd.z))) return "game không cho ném";
            if (PlayerControlsHelper.IsHeldItemInsideStaticCollision(Chef)) { off = true; return "đồ trong tay chạm tường"; }   // waiting doesn't move the wall
            string wait = Motion(t);   // the thrower's own ride never adds to the flight: only the target's motion counts
            if (wait != null) return wait;
            if (t.How == Catch)   // the catcher on its spot with empty hands, turned this way: till then a wait
            {
                Bot c = t.By;
                if (c.Chef.m_bRespawning || c.Job == null || c.Job.Act != Act.Catch || Kitchen.Held(c.Chef) != null) return "chờ người bắt";
                Vector3 back = pos - c.Chef.transform.position;
                back.y = 0f;
                if (Vector3.Angle(c.Chef.transform.forward, back) > 25f) return "chờ máy " + (c.Index + 1) + " quay lại";
                Watch(c, c.Chef.transform.position, c.Chef.transform.forward);
            }
            Measure(item, true);
            Collider col = item.GetComponent<Collider>();
            Vector3 start = col != null && col.bounds.extents.y >= 0.01f ? col.bounds.center : Release(pos, fwd);
            Vector3 at;
            Transform on;
            s_frame = aimVel;
            int how = Predict(start, fwd, t.Land, out at, out on);
            s_frame = Vector3.zero;
            flightSecs = Mathf.Clamp(s_path.Count * Time.fixedDeltaTime, 0.3f, 2f);
            cBy = null;
            off = true;
            if (how != t.How) return Say(how) + " (" + s_end + ") ở " + at.ToString("F1");
            if (how == Floor && !FloorTakes(at, fwd, Job.To)) return "chỗ rơi " + at.ToString("F1") + " không chắc";
            if (how == Top && (!Takes(t.Land) || Landing(t.Land))) return t.Land + " không nhận";   // or another throw goes there: the plan is up to a second old
            if (how == Top && Edge(t.Land, at)) return "sát mép " + t.Land;
            off = false;
            if (ChefNear(true, t.By)) { MakeRoom(pos, at, true); return "có đầu bếp gần đường bay"; }
            if (SlidesBy(start, Nav.LayerOf(Nav.Index(pos)))) return "quầy trôi qua trước mặt";
            tossAt = at + aimVel * flightSecs;   // where it comes down in the world
            return null;
        }

        // what another floor carries goes by right at the food in hand: let go now, it comes down on that
        private static bool SlidesBy(Vector3 food, int own)
        {
            return Nav.Carries && Kitchen.Stations.Exists(s => s.Go != null && s.Deck >= 0 && s.Deck != own && Flat(Live(s), food) < 1.2f
                && (Nav.Vel(s.Deck, food) - (own >= 0 ? Nav.Vel(own, food) : Vector3.zero)).sqrMagnitude > 0.25f);
        }

        private void Thrown()
        {
            Toss t = toss;
            GameObject pot = t != null ? PotOn(t.Land) : null;
            flights.Add(new Flight { Item = tossItem, Fly = tossItem != null ? tossItem.GetComponent<ServerThrowableItem>() : null, Land = t != null ? t.Land : null, At = tossAt,
                How = t != null ? t.How : Miss, Had = Count(pot), Since = Time.time, Name = tossName, By = t != null ? t.By : null });
            if (Brain.Trace)
            {
                string to = t == null ? "?" : t.How == Floor ? "sàn" : t.How == Catch ? "máy " + (t.By.Index + 1) : (t.How == Pot ? "nồi trên " : "") + t.Land;
                Plugin.Log.LogInfo("máy " + (Index + 1) + ": ném " + tossName + " tới " + to + " từ " + Chef.transform.position.ToString("F1") + ", dự đoán rơi ở " + tossAt.ToString("F1")
                    + (aimVel.sqrMagnitude > 0.0025f ? ", đích trôi " + aimVel.magnitude.ToString("F1") + " m/s" : ""));
                if (Job != null) Plugin.Log.LogInfo("máy " + (Index + 1) + ": xong " + Job.Why + " (ném), ước " + guess.ToString("F1") + "s, thật " + (Time.time - givenAt).ToString("F1") + "s");
            }
            Done();
        }

        private void Abort(Job j, string why, bool again = false)
        {
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": thôi ném " + j + " (" + why + ")");
            if (toss != null && toss.Cell >= 0) badStand[toss.Cell] = Time.time + 3f;
            lookAt = Time.time + 1f;
            StopToss();
            if (again && Retry(j)) plans.Remove(j.Key);   // a fresh plan at once, from another spot
            else plans[j.Key] = new Toss { Until = Time.time + 3f, Why = why };   // on foot, or another look in a while
            phase = Phase.Walk;
            goalsFor = null;
        }

        private void StopToss()
        {
            ReleaseUse();   // claimed: an aim given up never throws
            if (aimAt >= 0f) { calmTill = Time.frameCount + 3; calmAt = Time.time + 0.05f; }   // after an aim the game ignores a stick held the same way until a movement step sees it centred
            toss = null;
            tossItem = null;
            there = false;
            letGo = false;
            aimAt = -1f;
            tossTries = 0;
            off = false;
            offAt = -1f;
            aimSampled = -1f;
        }

        /// <summary>The station whose pot a throw in the air goes into, or null.</summary>
        internal static Station Into(GameObject item)
        {
            foreach (Bot b in Team.Bots) foreach (Flight f in b.flights) if (f.Item == item && f.How == Pot) return f.Land;
            return null;
        }

        /// <summary>Planner: stations a throw is aimed at or in the air to are taken; landings go to the trace.</summary>
        internal static void Landings(HashSet<Station> slots)
        {
            foreach (Bot b in Team.Bots)
            {
                Station on = b.passes = b.toss != null ? b.toss.Land : b.Job != null ? b.Passes(b.Job) : null;   // the counter of a hand-over is held from the start, not only once the thing is in hand
                if (on != null) slots.Add(on);
                for (int i = b.flights.Count - 1; i >= 0; i--)
                {
                    Flight f = b.flights[i];
                    bool gone = f.Item == null;   // Unity's null: caught into a pot, splatted, or lost
                    if (!gone && f.Fly != null && f.Fly.IsFlying() && Time.time - f.Since < 5f) { if (f.Land != null) slots.Add(f.Land); continue; }
                    if (!gone && f.Down == 0f) f.Down = Time.time;
                    Thing th = gone ? null : Kitchen.ThingOf(f.Item);
                    if (!gone && (th == null || th.Holder == null) && Time.time - f.Down < 0.5f) continue;   // let it settle (it slides on the floor); a catch is told at once
                    b.flights.RemoveAt(i);
                    if (Brain.Trace) b.Landed(f, gone);
                }
            }
        }

        private void Landed(Flight f, bool gone)
        {
            string where;
            if (gone)
            {
                GameObject pot = PotOn(f.Land);
                where = f.How == Pot && pot != null && Count(pot) > f.Had ? "vào nồi trên " + f.Land : "mất (vỡ, rơi xuống nước hoặc bị bắt)";
            }
            else
            {
                Station on = null;
                foreach (Station s in Kitchen.Stations) if (s.Attach != null && s.Attach.InspectItem() == f.Item) { on = s; break; }
                Thing th = Kitchen.ThingOf(f.Item);
                Vector3 p = f.Item.transform.position;
                where = th != null && th.Holder != null ? "được " + (th.HeldBy != null ? "máy " + (th.HeldBy.Index + 1) : "người chơi") + " bắt"
                    : "rơi ở " + p.ToString("F1") + " trên " + (on != null ? on.ToString() : "sàn") + ", lệch " + Flat(p, f.At).ToString("F2") + " m";
            }
            Plugin.Log.LogInfo("máy " + (Index + 1) + ": " + f.Name + " " + where + " (dự đoán " + Say(f.How) + " ở " + f.At.ToString("F1") + ")");
        }

        // --- catching -------------------------------------------------------------------------------------------

        /// <summary>Act.Catch: wait with empty hands on the spot another bot's throw comes by, facing that bot; the game's own
        /// catch takes the item (bots get no auto-turn: they are under direct control), and the planner takes it on from there.</summary>
        private void Catching()
        {
            if (Kitchen.Held(Chef) != null) { Done(); return; }   // caught it (or something else in hand: no catch)
            Bot by = null;
            Toss t = null;
            bool air = false;
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null) continue;
                t = b.PassTo(this);
                if (t == null) foreach (Flight f in b.flights) air |= f.By == this && f.Item != null && f.Fly != null && f.Fly.IsFlying();
                if (t != null || air) { by = b; break; }
            }
            if (by == null) { Done(); return; }   // the throw is off
            Vector3 pos = Chef.transform.position;
            float gap = t != null ? Flat(pos, Nav.Pos(t.Spot)) : 0f;
            bool stay = t != null && gap < 1.3f && (!Free(t.Spot) || Field.Dist[t.Spot] == float.MaxValue);   // the spot taken or gone (a raft): turn here, the thrower's check predicts from here
            if (t != null && !stay && (there ? gap > 1.2f : Nav.Index(pos) != t.Spot))   // turning runs it a step toward the thrower: no walking back for that
            {
                there = false;
                if (goalsFor != t) { goals.Clear(); goals.Add(t.Spot); goalsFor = t; goalCell = -1; phase = Phase.Walk; }
                Walk();
                return;
            }
            there = true;
            Vector3 d = (t != null ? Nav.Pos(t.Cell) : by.Chef.transform.position) - pos;   // where it throws from, not where it walks meanwhile
            d.y = 0f;
            Pad.Steer(Vector3.Angle(Chef.transform.forward, d) > (air ? 45f : 15f) ? d : Vector3.zero);   // the stick turns it to the thrower, then it stands
        }
    }
}
