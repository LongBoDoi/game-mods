// The bots' bodies, in place of the mod's Nav.cs and Bot.cs: the ways over the floor, and how a chef walks, dashes, waits and presses.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChefBots
{
    internal sealed class Field { internal float[] Dist; internal int Start; }   // steps to every cell from where a bot is

    /// <summary>The floor in cells of 0.4 m, three by three to a tile, and the shortest ways over it.</summary>
    internal sealed class Nav
    {
        internal const float Cell = 0.4f;
        private static Nav s_nav;                               // the floor is the same every round
        internal readonly int W = Kitchen.Width * 3, H = Kitchen.Height * 3;
        internal readonly Vector2[] Drift;                      // walkways: none
        internal bool HasGuns, Apart, InParts, Stale, Carries, Moors, Fixed = true;   // in one piece, and nothing moves
        internal readonly int DeckCount = 0;
        private readonly Vector3 corner = Kitchen.Tile(0, Kitchen.Height - 1);
        private readonly bool[] open;                           // where a chef can be
        private readonly KeyValuePair<int, float>[][] steps;    // from each open cell to those round it, with the length
        private readonly float[][] rows;

        private Nav()
        {
            Drift = new Vector2[W * H];
            rows = new float[W * H][];
            // a chef has some width: a tile's outer cells are open only where the tile beside them is floor too
            Func<int, int, bool> floor = (x, z) => x >= 0 && z >= 0 && Kitchen.Floor(x / 3, Kitchen.Height - 1 - z / 3);
            open = Enumerable.Range(0, W * H).Select(i => Enumerable.Range(0, 9).All(k => floor(i % W + k % 3 - 1, i / W + k / 3 - 1))).ToArray();
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, W, -W, W, -W, W, -W };
            steps = Enumerable.Range(0, W * H).Select(i => !open[i] ? null : Enumerable.Range(0, 8)
                .Where(k => open[i + dx[k] + dz[k]] && open[i + dx[k]] && open[i + dz[k]])   // no corner is cut
                .Select(k => new KeyValuePair<int, float>(i + dx[k] + dz[k], k < 4 ? 1f : 1.41421f)).ToArray()).ToArray();
        }

        internal static Nav Build(PlayerControls chef) { return s_nav ?? (s_nav = new Nav()); }
        internal Field NewField() { return new Field(); }
        internal void Belts() { }
        internal void Roll(int cells) { }
        internal void Transport() { }
        internal void Remeasure() { }
        internal void Taken() { }
        internal void Closets() { }
        internal int LayerOf(int c) { return -1; }
        internal float MovesIn(int clock) { return float.MaxValue; }
        internal bool OnFoot(Vector3 p, Station s) { return true; }   // as in a kitchen without portals and cannons
        internal void Over(Vector3 p, int layer, List<int> into) { }
        internal void Moored(Bounds b, List<int> into) { }
        internal float Across(Vector3 a, Vector3 b) { return -1f; }
        internal bool Sunk(int deck) { return false; }
        internal bool OnPiece(int c) { return false; }
        internal int LevelOf(float y) { return 0; }
        internal void Regions() { }
        internal bool Steering(int k) { return false; }
        internal void Suppose(int k, int p) { }
        internal bool Joins(int a, List<int> cells) { return true; }
        internal int RegionOf(int c) { return Open(c) ? Array.FindIndex(Row(c), d => d < float.MaxValue) : -1; }   // a floor by its first cell
        internal int NearestOpen(Vector3 p, Predicate<int> of = null) { return Cells.Where(c => of == null || of(c)).OrderBy(c => (Pos(c) - p).sqrMagnitude).First(); }

        internal bool Open(int c) { return c >= 0 && open[c]; }
        internal Vector3 Pos(int c) { return new Vector3(corner.x + (c % W - 1) * Cell, 0f, corner.z + (c / W - 1) * Cell); }
        internal int Index(Vector3 p)
        {
            int x = (int)Math.Round((p.x - corner.x) / Cell) + 1, z = (int)Math.Round((p.z - corner.z) / Cell) + 1;
            return x < 0 || z < 0 || x >= W || z >= H ? -1 : z * W + x;
        }

        private IEnumerable<int> Cells { get { return Enumerable.Range(0, open.Length).Where(Open); } }

        /// <summary>The open cell a chef is in, or the nearest one.</summary>
        internal int Here(Vector3 p) { return Open(Index(p)) ? Index(p) : Cells.OrderBy(c => (Pos(c) - p).sqrMagnitude).First(); }

        internal void Near(Vector3 p, float lo, float hi, List<int> into, int deck = -1, float then = 0f)
        {
            into.AddRange(Cells.Where(c => Brain.Flat(Pos(c), p) >= lo && Brain.Flat(Pos(c), p) <= hi));
        }

        /// <summary>The cells in front of a shape's sides, not round its corners.</summary>
        internal void Beside(Bounds b, float reach, List<int> into, int deck)
        {
            foreach (int c in Cells)
            {
                Vector3 p = Pos(c);
                float dx = Mathf.Max(b.min.x - p.x, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.z, p.z - b.max.z), d = Mathf.Max(dx, dz);
                if ((dx <= 0f || dz <= 0f) && d > 0.1f && d <= reach) into.Add(c);
            }
        }

        /// <summary>The steps from a cell to every other one; float.MaxValue: no way there.</summary>
        internal float[] Row(int from)
        {
            if (rows[from] != null) return rows[from];
            float[] d = rows[from] = Enumerable.Repeat(float.MaxValue, W * H).ToArray();
            d[from] = 0f;
            var queue = new Queue<int>(new[] { from });
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                foreach (KeyValuePair<int, float> n in steps[c]) if (d[c] + n.Value < d[n.Key]) { d[n.Key] = d[c] + n.Value; queue.Enqueue(n.Key); }
            }
            return d;
        }

        /// <summary>Metres from one station to another.</summary>
        internal float Onward(Station a, Station b, float at) { return 0f; }
        internal int[] Docked(float within) { return null; }

        internal float Between(Station a, Station b)
        {
            float d = float.MaxValue;
            foreach (int from in a.Stand) foreach (int to in b.Stand) d = Mathf.Min(d, Row(from)[to]);
            return d < float.MaxValue ? d * Cell : d;
        }

        /// <summary>The points to walk to on the way to a cell, each the farthest of the next ten cells in plain sight. None: no way there.</summary>
        internal List<Vector3> Way(Vector3 at, int goal)
        {
            var way = new List<Vector3>();
            var cells = new List<int>();
            float[] left = Row(goal);
            int cell = Here(at);
            while (cell != goal && left[cell] < float.MaxValue)
            {
                float best = float.MaxValue;
                foreach (KeyValuePair<int, float> n in steps[cell]) if (left[n.Key] + n.Value < best - 1e-4f) { best = left[n.Key] + n.Value; cell = n.Key; }
                cells.Add(cell);
            }
            for (int i = 0; i < cells.Count; i++)
            {
                for (int j = Math.Min(i + 9, cells.Count - 1); j > i; j--) if (Clear(at, Pos(cells[j]))) i = j;
                way.Add(at = Pos(cells[i]));
            }
            return way;
        }

        private bool Clear(Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, (int)((b - a).magnitude / 0.1f));
            return Enumerable.Range(1, n).All(i => Open(Index(a + (b - a) * ((float)i / n))));
        }
    }

    internal sealed class Bot
    {
        private const float Speed = 6f;             // m/s on foot
        private const float Pace = 1.3f * Speed;    // m/s over a whole way, dashes and turns included: what a bot reckons with (Bot.cs),
        private const float Handling = 0.5f;        // and the s it adds for picking up and putting down
        private const float DashSpeed = 12f, DashTime = 0.3f;   // a dash adds this much, fading out in this time
        private const float DashGap = 0.72f;        // s from one dash to the next
        private const float DashMin = 1.2f;         // m of straight way a dash needs
        private const float Turn = 0.1f;            // s on a new way before a dash: the chef turns first
        private const float Face = 0.06f;           // s to turn to a station
        private const float PressTime = 0.06f;      // s from a press to its effect
        private const float PickupGap = 0.55f;      // s from one pick-up to the next: the game ignores one sooner
        private const float ChopTime = 1.4f;        // s to chop one food

        internal readonly PlayerControls Chef = new PlayerControls();
        internal readonly int Index;
        internal Job Job;
        internal Field Field;
        internal Thing Hand;
        internal float FullAt;
        internal object Gun;                        // no cannons here
        internal string Rode;
        private Thing picked;                       // what it picked up last: a job from a crate or pile doesn't name its item
        private Station goalFor, pressed;           // the station it goes to, and the one it is pressing at
        private int goal = -1, wayAt;               // the cell it goes to, and how far it is on the way there
        private List<Vector3> way = new List<Vector3>();
        private bool fresh, waiting;                // the planner thought since the goal was chosen; every cell of the station is taken
        private float faceAt, pressAt, wayFrom, nextPickup, nextDash, dashAt = -9f, jobAt, walked, waitSince = -1f;

        internal Bot(int index) { Index = index; Chef.gameObject.name = "bot" + (index + 1); }
        internal Vector3 At { get { return Chef.transform.position; } set { Chef.transform.position = value; } }
        private static Nav Nav { get { return Brain.Nav; } }
        private static float Now { get { return Time.time; } }

        // --- what the planner asks --------------------------------------------------------------------------

        internal bool Ready { get { return pressed == null; } }
        internal void Sense() { Field.Start = Nav.Here(At); Field.Dist = Nav.Row(Field.Start); fresh = true; }
        internal void Stop() { }
        internal bool Throws(Job j) { return false; }
        internal Bot Catcher(Job j) { return null; }
        internal float Idle(Job j) { return 0f; }
        internal float Idle(Station s) { return 0f; }
        internal float Slack(Job j, float secs) { return float.MaxValue; }
        internal bool Mans(Job j) { return false; }
        internal bool Tangled { get { return false; } }
        internal bool Steers { get { return false; } }
        internal float Stands(Station s) { return 0f; }
        internal float Closes(Station s) { return float.MaxValue; }
        internal bool Here(Station s) { return Reach(s) < float.MaxValue; }
        internal bool Fills(Station s) { return false; }
        internal bool Gets(Stop p) { return true; }
        internal void Dodge() { }
        internal bool SprayAt(Job j, out Vector3 fire) { fire = Vector3.zero; return false; }
        internal static void Landings(HashSet<Station> into) { }
        internal static Station Into(GameObject item) { return null; }

        internal Station Passes(Job j) { return null; }   // no hand-overs here

        /// <summary>Seconds this bot needs for the job, or float.MaxValue when it can't do it.</summary>
        internal float Cost(Job j)
        {
            float to = Reach(j.To), pickup = PickupCost(j);
            if (j.Act == Act.Chop || (Hand != null && j.Item == Hand)) return to;
            if (pickup == float.MaxValue || to == float.MaxValue) return float.MaxValue;
            return Mathf.Max(pickup, j.Wait) + Handling + Mathf.Max(Nav.Between(Source(j), j.To) / Pace, to - pickup);
        }

        internal float PickupCost(Job j) { return Reach(Source(j)); }
        internal float Fetch(Station s) { return Reach(s); }

        internal float Reach(Station s)
        {
            if (s == null) return float.MaxValue;
            float[] d = Field.Dist;
            int free = Nearest(s.Stand, d, true), any = Nearest(s.Stand, d, false);
            if (any < 0) return float.MaxValue;
            return free >= 0 ? d[free] * Nav.Cell / Pace : d[any] * Nav.Cell / Pace + 3f;   // 3 s till another bot leaves
        }

        internal void Give(Job j)
        {
            bool same = Job == j || (Job != null && j != null && Job.Act == j.Act && (Job.To == j.To || (j.Act == Act.Carry && Hand == null && Job.From == j.From))
                && (Job.Item == null || j.Item == null || Job.Item == j.Item || j.Item == Hand));
            if (!same)
            {
                if (Job != null && Hand == null && walked > 0.05f) { Kitchen.Score.Dropped++; Report("dropped "); }   // it walked for nothing
                Reset();
                jobAt = Now;
                walked = 0f;
            }
            Job = j;
        }

        // --- the job, frame by frame ------------------------------------------------------------------------

        internal void Tick()
        {
            if (pressed != null) { if (Now >= pressAt) Press(); }
            else if (Job == null) Idle();
            else if (Job.Act == Act.Chop) Chop();
            else if (Hand == null) Fetch();
            else Bring();
        }

        private static Station Source(Job j) { return j.From ?? (j.Item != null ? j.Item.On : null); }

        private void Chop()
        {
            Thing raw = Job.To.Item;
            if (raw == null || raw.Kind != Kind.Raw) { Done(); return; }
            if (!Approach(Job.To) || (raw.Cut += Kitchen.Frame) < ChopTime) return;
            raw.Cut = 0f;
            raw.Kind = Kind.Food;
            Done();
        }

        private void Fetch()
        {
            Station from = Source(Job);
            if (from == null || (Job.Item != null && Job.Item.Loose)) { Done(); return; }   // gone meanwhile
            if (!Approach(from) || Now < nextPickup || (Job.Wait > 0f && Job.Item != null && Job.Item.Busy)) return;   // Wait: it stands by a pot
            if (from.Item == null ? from.Kind != Spot.Crate : from.Item.Cut > 0f) { Done(); return; }   // taken, or another bot chops it
            nextPickup = Now + PickupGap;
            PressAt(from);
        }

        private void Bring()
        {
            if (Hand == Job.Item && Job.To == Job.From) { Done(); return; }   // a pot lifted off the heat
            Station to = Hand == (Job.Item ?? picked) ? Job.To : Job.Stash;   // something else in hand is put down first
            if (to == null || !Approach(to)) return;
            if (to.Kind == Spot.Pass && Kitchen.OrderFor(Hand) == null) Done();
            else if (Hand.Kind != Kind.Plate || to.Item == null || !to.Item.Busy) PressAt(to);   // a plate waits by a pot that is not done
        }

        private void PressAt(Station s) { pressed = s; pressAt = Now + PressTime; }

        private void Press()
        {
            Station s = pressed;
            pressed = null;
            bool last = Hand != null && Hand == (Job.Item ?? picked);   // the job ends with this press
            if (Hand == null) last = (picked = Kitchen.Take(this, s)) == null;
            else if (!Kitchen.Place(this, s))
            {
                last = true;
                Kitchen.Score.Wrong++;
                Report("REFUSED at " + s + ": ");
                Brain.Ban(Job, this, 4f);
            }
            if (last) Done(); else Reset();
        }

        private void Done() { Report(""); Job = null; Reset(); Brain.Poke(); }
        private void Reset() { goalFor = null; goal = -1; faceAt = waitSince = -1f; }
        private void Report(string what) { Kitchen.Log(string.Format("{0}  {1,4:F1} s {2,5:F1} m  {3}{4}", Chef.gameObject, Now - jobAt, walked, what, Job)); }

        // --- walking ----------------------------------------------------------------------------------------

        private bool Crowded(int cell) { return Team.Bots.Exists(b => b != this && b.Job != null && b.waitSince < 0f && Brain.Flat(b.At, Nav.Pos(cell)) < 0.6f); }   // an idle or waiting one steps aside

        // of those there is a way to
        private int Nearest(List<int> cells, float[] steps, bool free)
        {
            int best = -1;
            foreach (int c in cells) if (steps[c] < (best < 0 ? float.MaxValue : steps[best]) && !(free && Crowded(c))) best = c;
            return best;
        }

        /// <summary>To a free cell of the station; true once the bot stands there and has turned to it.</summary>
        private bool Approach(Station s)
        {
            int here = Nav.Here(At);
            if (goalFor != s) { Reset(); goalFor = s; }
            if (s.Stand.Contains(here) && !Crowded(here))
            {
                if (faceAt < 0f) faceAt = Now;
                return Now - faceAt >= Face;
            }
            faceAt = -1f;
            if (goal < 0 || fresh)
            {
                fresh = false;
                float[] steps = Nav.Row(here);
                int best = Nearest(s.Stand, steps, true);
                waiting = best < 0;
                if (waiting) best = Nearest(s.Stand, steps, false);
                else if (goal >= 0 && !Crowded(goal) && steps[goal] < steps[best] + 2f) best = goal;   // no turning round for two steps
                if (best != goal) { Head(best); wayFrom = Now; }
            }
            if (!waiting || Brain.Flat(Nav.Pos(goal), At) >= 1.3f) { waitSince = -1f; Move(); return false; }   // it waits for its turn a little way off
            if (waitSince < 0f) waitSince = Now;
            if (Now - waitSince > 5f) { Brain.Ban(Job, this, 3f); Done(); }   // still taken: something else for a while (Bot.Walk)
            return false;
        }

        // nothing to do: off the cells the stations are used from
        private void Idle()
        {
            int here = Nav.Here(At);
            if (!Brain.StandAll.Contains(here)) return;
            var near = new List<int>();
            Nav.Near(At, 0.5f, 4f, near);
            near.RemoveAll(Brain.StandAll.Contains);
            int best = Nearest(near, Nav.Row(here), true);
            if (best < 0) return;
            if (best != goal) Head(best);
            Move();
        }

        private void Head(int cell) { goal = cell; way = Nav.Way(At, cell); wayAt = 0; }

        private void Move()
        {
            if (wayAt == way.Count) return;
            Vector3 ahead = way[wayAt] - At, dir = ahead * (1f / ahead.magnitude);
            bool clear = !Team.Bots.Exists(b => b != this && Brain.Flat(b.At, At + dir * 3f) < 2f);
            if (clear && Now >= nextDash && Now >= wayFrom + Turn && ahead.magnitude >= DashMin) { nextDash = Now + DashGap; dashAt = Now; }
            float v = Speed, dash = DashTime - (Now - dashAt);
            if (dash > 0f) v += DashSpeed * 0.5f * (1f - (float)Math.Cos(Math.PI * dash / DashTime));
            foreach (Bot b in Team.Bots)   // pushing past another one
            {
                Vector3 to = b.At - At;
                float m = to.magnitude;
                if (m > 0.01f && m < 0.8f && (to.x * dir.x + to.z * dir.z) / m > 0.5f) v *= 0.4f;
            }
            for (float step = v * Kitchen.Frame; step > 0f && wayAt < way.Count;)
            {
                Vector3 d = way[wayAt] - At;
                float m = d.magnitude;
                walked += Mathf.Min(m, step);
                if (m <= step) At = way[wayAt++]; else At += d * (step / m);
                step -= m;
            }
        }
    }
}
