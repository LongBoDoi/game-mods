using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// How the kitchen lies while all its moving parts rest: which spots are joined by walking then, and what each button
    /// that moves a part of it (a platform, a bridge, rows of counters, whole rooms) turned it into when it was pressed.
    /// </summary>
    internal sealed class Layout
    {
        internal Vector3[] At;       // where the parts are
        internal int[] Floor;        // per cell: the joined floor it is on, or -1
        internal readonly Dictionary<Station, List<int>> Of = new Dictionary<Station, List<int>>();         // the joined floors a station's spots are on
        internal readonly Dictionary<Station, Layout> After = new Dictionary<Station, Layout>();            // by button; itself: a press does nothing here
        internal readonly HashSet<Station> Guess = new HashSet<Station>();                                  // those of After that nobody has tried yet
        internal readonly HashSet<Station> Told = new HashSet<Station>();                                   // those of After that are foretold by what the button did in other layouts
        internal Matrix4x4[] Places;                                                                        // where the floors that carry chefs are
        internal readonly HashSet<int> Own = new HashSet<int>();                                            // the joined floors with a part of the kitchen's own: who is on another is shut in on what turned away
        private static int s_ids;
        internal readonly int Id = ++s_ids;
        internal bool Rough;         // noted while the animations' read-ahead was out of step: the rides are missing
        internal readonly HashSet<Station> Dark = new HashSet<Station>();                                   // buttons that can't be pressed in it, when last seen
        internal readonly Dictionary<long, Station> Aboard = new Dictionary<long, Station>();               // places to wait at for a ride to another layout
        internal readonly HashSet<long> Belts = new HashSet<long>();                                        // from which floor to which a belt takes things

        internal bool Joins(int cell, Station s)
        {
            List<int> on;
            return cell >= 0 && Floor[cell] >= 0 && Of.TryGetValue(s, out on) && on.Contains(Floor[cell]);
        }
    }

    internal static partial class Brain
    {
        private static readonly List<Station> s_shifters = new List<Station>();     // the buttons that move parts of the kitchen
        private static readonly Dictionary<Station, HashSet<Transform>> s_moves = new Dictionary<Station, HashSet<Transform>>();   // which parts each moves
        private static readonly List<Transform> s_parts2 = new List<Transform>();   // the parts
        private static readonly List<Vector3> s_partMid = new List<Vector3>();   // from each one's pivot to its middle
        private static readonly List<Vector3> s_partAt = new List<Vector3>();
        private static readonly List<Layout> s_layouts = new List<Layout>();
        private static readonly Dictionary<Layout, KeyValuePair<Station, int>> s_ways = new Dictionary<Layout, KeyValuePair<Station, int>>();   // the first button to press to get to a layout, and how many presses
        private static readonly List<Layout> s_todo = new List<Layout>();
        private static readonly List<Layout> s_told = new List<Layout>();           // layouts nobody has seen yet, as foretold from the one it lies in
        private static readonly List<int> s_partOn = new List<int>();               // the carrying floor each part is on, or -1
        // by button: from where to where it takes the floors that carry chefs. It does the same to whichever lies there
        private static readonly Dictionary<Station, List<KeyValuePair<Matrix4x4, Matrix4x4>>> s_takes = new Dictionary<Station, List<KeyValuePair<Matrix4x4, Matrix4x4>>>();
        private static Layout s_layout, s_before;   // as it lies now, or null while something moves; the one before that
        private static Station s_pressed;           // the button that set it moving
        private static Layout s_supposed;           // the layout Does judges by; null: the last Nav.Suppose
        private static Nav s_shiftersOf;
        private static int s_looked;
        private static bool s_placed, s_lacking;
        private static string s_pressFor;   // the job the last press was asked for
        private static readonly Dictionary<string, float> s_pressedFor = new Dictionary<string, float>();
        private static float s_shiftSaid, s_lay, s_worked, s_played, s_humansAt;   // since when it has lain as it does; when a bot last had work; when a player last moved or worked at something; where the players stood

        // parts of the kitchen are on their way, or it isn't known yet how it lies now
        private static bool Turning { get { return s_shiftersOf == Nav && s_shifters.Count > 0 && s_layout == null; } }

        /// <summary>A button that moves a part of the kitchen.</summary>
        internal static bool Shifts(Station s) { return s_shiftersOf == Nav && s_shifters.Contains(s); }

        private static void Shifters()
        {
            s_shiftersOf = Nav;
            s_shifters.Clear();
            s_moves.Clear();
            s_parts2.Clear();
            s_partAt.Clear();
            s_layouts.Clear();
            s_told.Clear();
            s_partOn.Clear();
            s_takes.Clear();
            s_ways.Clear();
            s_pressedFor.Clear();
            s_unseen = 0f;
            s_worked = Time.time;
            s_layout = s_before = null;
            s_looked = Nav.Looked;
            var parts = new HashSet<Transform>();
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Kind != Spot.Switch || s.Moves.Count > 0) continue;   // a belt's button
                var moves = new HashSet<Transform>();
                foreach (GameObject go in Reached(s.Go))
                {
                    if (go.GetComponent<Animator>() == null || go.transform.IsChildOf(s.Go.transform) || go.GetComponentInChildren<PlacementItemSwitcher>(true) != null || go.GetComponentInChildren<Cannon>(true) != null) continue;
                    foreach (Station o in Kitchen.Stations) if (o.Go.transform.IsChildOf(go.transform)) moves.Add(o.Go.transform);
                    foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) if (Nav.Firm(c) && c.GetComponentInParent<ServerCarryableItem>() == null && c.GetComponentInParent<PlayerControls>() == null) moves.Add(c.transform);
                }
                if (moves.Count == 0) continue;
                s_shifters.Add(s);
                ServerInteractable press = s.Go.GetComponent<ServerInteractable>();
                if (press != null) press.RegisterTriggerCallbacks((who, way) => { s.PressedAt = Time.time; Pressed(s); });   // a player's press too, here or online: of several that go dark at once it can't be told afterwards
                s_moves[s] = moves;
                parts.UnionWith(moves);
                if (Trace) Plugin.Log.LogInfo("nút " + s + " ở " + s.Pos.ToString("F1") + " dời " + moves.Count + " phần của bếp");
            }
            s_parts2.AddRange(parts);
            foreach (Transform t in s_parts2) s_partOn.Add(Nav.DeckOf(t));
            s_partMid.Clear();
            foreach (Transform t in s_parts2)   // a gate's leaf turns about its hinge: only its middle goes. No more than 1 m off: what sways a few degrees stays where it is
            {
                Collider c = t.GetComponent<Collider>();
                Vector3 off = c != null && c.bounds.size != Vector3.zero ? c.bounds.center - t.position : Vector3.zero;
                off.y = 0f;
                s_partMid.Add(Quaternion.Inverse(t.rotation) * Vector3.ClampMagnitude(off, 1f));
            }
        }

        // how the kitchen lies: taken down once its parts have come to rest and every cell has been looked at again
        private static void Lie()
        {
            bool moving = s_partAt.Count == 0;
            for (int i = 0; i < s_parts2.Count; i++)
            {
                Vector3 p = s_parts2[i] != null ? s_parts2[i].position + s_parts2[i].rotation * s_partMid[i] : i < s_partAt.Count ? s_partAt[i] : Vector3.zero;   // gone (a stack of plates, used up): nothing of the kitchen moved
                if (s_partAt.Count <= i) s_partAt.Add(p);
                else if (Flat(p, s_partAt[i]) > 0.15f || Mathf.Abs(p.y - s_partAt[i].y) > 0.4f) { s_partAt[i] = p; moving = true; }   // what bobs or sways stays where it is
            }
            if (moving)
            {
                if (s_layout != null)
                {
                    s_before = s_layout;
                    s_pressed = null;
                    foreach (Station b in s_shifters) if (Time.time - b.PressedAt < 3f && (s_pressed == null || b.PressedAt > s_pressed.PressedAt)) s_pressed = b;
                    if (s_pressed != null && s_pressFor != null) s_pressedFor[s_pressFor] = Time.time;
                    foreach (Station b in s_shifters) b.Presses = 0;
                }
                s_layout = null;
                s_looked = Nav.Looked;
                s_placed = false;
                return;
            }
            if (s_layout != null)
            {
                if (s_layout.Rough && !Reel.Lost) { Note(s_layout, Nav.Floors(s_layout.Floor)); Forget(); }
                foreach (Station b in s_shifters)
                {
                    if (b.Presses > 1 && Time.time - b.PressedAt > 3f && (!s_layout.After.ContainsKey(b) || s_layout.Told.Remove(b))) s_layout.After[b] = s_layout;   // one press may have missed it
                    if (s_shifters.Exists(o => o.PressedAt > s_lay)) continue;   // a press may darken all of them while it turns: that says nothing of this layout
                    if (b.Lit != null && !b.Lit.enabled) s_layout.Dark.Add(b); else s_layout.Dark.Remove(b);
                }
                return;
            }
            Layout now = s_layouts.Find(l => { for (int i = 0; i < l.At.Length; i++) if (s_parts2[i] != null && (l.At[i] - s_partAt[i]).sqrMagnitude > 0.16f) return false; return true; });
            if (now == null || Nav.Looked - s_looked >= Nav.Flags.Length)
            {
                if (Nav.Looked - s_looked < Nav.Flags.Length) return;
                if (!s_placed) { s_placed = true; Kitchen.StationsGen++; return; }   // the stations' spots next think, by what the cells are now
                if (now == null) s_layouts.Add(now = new Layout());
                now.At = s_partAt.ToArray();
                now.Places = Nav.Places();
                if (now.Floor == null || !Reel.Lost) Note(now, Nav.Floors(now.Floor));
                bool told = s_before != null && s_pressed != null && s_before.Told.Contains(s_pressed), so = told && Lies(s_before.After[s_pressed], now.Places, now.At);
                Forget();
                s_layout = now;
                s_homes.Clear();   // places in a room that has turned
                bool did = s_before != null && s_pressed != null && Did(s_pressed, s_before, now);
                if (s_before != null && s_pressed != null && s_shifters.FindAll(b => b.PressedAt > s_lay).Count < 2   // of two pressed at once it can't be told which did what
                    && (did || !s_before.After.ContainsKey(s_pressed)))   // nor after a turn that came and went unseen
                {
                    foreach (Station b in s_shifters) if (b == s_pressed || (!s_before.Dark.Contains(b) && Alike(b, s_pressed))) { s_before.After[b] = now; s_before.Guess.Remove(b); }
                    if (did && s_pressed.PressedAt > s_lay) Learn(s_pressed, s_before, now);
                    // a button for each way: the one that was dark before, is lit now and moves the same parts takes them back; its own press will tell
                    if (did) foreach (Station b in s_shifters)
                        if (b != s_pressed && s_before.Dark.Contains(b) && b.Lit != null && b.Lit.enabled && !now.After.ContainsKey(b) && s_moves[b].Overlaps(s_moves[s_pressed])) { now.After[b] = s_before; now.Guess.Add(b); }
                }
                s_before = null;
                s_lay = Time.time;
                s_lacking = Lacking();
                if (Trace) Plugin.Log.LogInfo("bếp nằm kiểu " + s_layouts.IndexOf(now) + "/" + s_layouts.Count + " lúc " + Time.time.ToString("F0") + (s_pressed != null ? " sau nút " + s_pressed.Pos.ToString("F0") : "") + (so ? ", đúng như đoán" : told ? ", khác đã đoán" : "") + (s_lacking ? ", còn trạm không tới được" : ""));
                s_pressed = null;
            }
        }

        // something this button moves lies elsewhere now. If not, that has gone and come back unseen while what else was on its way (a platform that returns by itself) came to rest: learnt as "does nothing", the only way to a bin was lost for 80 s
        private static bool Did(Station button, Layout from, Layout to)
        {
            for (int i = 0; i < s_parts2.Count; i++) if (Off(from.At[i], to.At[i]) && s_moves[button].Contains(s_parts2[i])) return true;
            return false;
        }

        // wired alike, two buttons do the same: what one was seen to do the other does too, where it can be pressed (a button for each way is dark there)
        private static bool Alike(Station a, Station b)
        {
            TriggerOnAnimator[] x = a.Go.GetComponents<TriggerOnAnimator>(), y = b.Go.GetComponents<TriggerOnAnimator>();
            return x.Length > 0 && x.Length == y.Length && s_moves[a].SetEquals(s_moves[b])
                && System.Array.TrueForAll(x, t => System.Array.Exists(y, o => o.m_targetAnimator == t.m_targetAnimator && o.m_triggerToFire == t.m_triggerToFire));
        }

        // one press seen: from where to where it took each floor that carries chefs
        private static void Learn(Station button, Layout from, Layout to)
        {
            List<KeyValuePair<Matrix4x4, Matrix4x4>> takes;
            if (!s_takes.TryGetValue(button, out takes)) s_takes[button] = takes = new List<KeyValuePair<Matrix4x4, Matrix4x4>>();
            for (int k = 0; k < from.Places.Length; k++)
            {
                Matrix4x4 was = from.Places[k];
                takes.RemoveAll(t => Same(t.Key, was));
                takes.Add(new KeyValuePair<Matrix4x4, Matrix4x4>(was, to.Places[k]));
            }
            for (int i = 0; i < from.At.Length; i++) if (s_partOn[i] < 0 && Off(from.At[i], to.At[i])) takes.Clear();   // what else it moves (a row of counters) isn't foretold: then nothing is
        }

        // what each button would turn a layout into where nobody has pressed it yet, once it has been seen what it does to every floor where that lies now
        private static void Foretell(Layout l)
        {
            foreach (Station b in s_takes.Keys)
            {
                Matrix4x4[] at = l.After.ContainsKey(b) ? null : Taken(l, b);
                if (at == null) continue;
                Layout then = s_layouts.Find(o => Lies(o, at, l.At)) ?? s_told.Find(o => Lies(o, at, l.At));
                if (then == null)
                {
                    s_told.Add(then = new Layout { Places = at, At = l.At });   // of At only what is on no such floor is read (Lies)
                    Note(then, Nav.Floors(at));
                }
                l.After[b] = then;
                l.Told.Add(b);
            }
        }

        // where a press takes each carrying floor from where it lies in a layout; null: it hasn't been seen yet what it does there
        private static Matrix4x4[] Taken(Layout l, Station button)
        {
            List<KeyValuePair<Matrix4x4, Matrix4x4>> takes;
            if (!s_takes.TryGetValue(button, out takes) || takes.Count == 0) return null;
            var at = new Matrix4x4[l.Places.Length];
            for (int k = 0; k < at.Length; k++)
            {
                at[k] = Nav.GoesWith(k, s_moves[button]) ? takes.Find(t => Same(t.Key, l.Places[k])).Value : l.Places[k];
                if (at[k].m33 == 0f) return null;   // none found
            }
            return at;
        }

        // foretold anew as it lies now: the doors that are open, the stations' spots
        private static void Forget()
        {
            foreach (Layout l in s_layouts)
            {
                foreach (Station b in l.Told) l.After.Remove(b);
                l.Told.Clear();
            }
            s_told.Clear();
        }

        private static bool Lies(Layout l, Matrix4x4[] places, Vector3[] at)
        {
            for (int k = 0; k < places.Length; k++) if (!Same(l.Places[k], places[k])) return false;
            for (int i = 0; i < at.Length; i++) if (s_partOn[i] < 0 && Off(l.At[i], at[i])) return false;
            return true;
        }

        private static bool Same(Matrix4x4 a, Matrix4x4 b) { return !Off(a.GetColumn(3), b.GetColumn(3)) && !Off(a.GetColumn(0), b.GetColumn(0)); }   // where, and turned which way

        private static bool Off(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude > 0.16f; }

        // which floors hang together as it lies, and which of them the stations are on
        private static void Note(Layout l, int[] floor)
        {
            l.Floor = floor;
            l.Own.Clear();
            for (int c = 0; c < floor.Length && Nav.LayerOf(c) < 0; c++) if (floor[c] >= 0) l.Own.Add(floor[c]);
            l.Rough = Reel.Lost;
            l.Of.Clear();
            l.Aboard.Clear();
            l.Belts.Clear();
            foreach (Station s in Kitchen.Stations)
            {
                var on = new List<int>();
                foreach (int c in s.Stand) if (l.Floor[c] >= 0 && !on.Contains(l.Floor[c])) on.Add(l.Floor[c]);
                if (on.Count > 0) l.Of[s] = on;
            }
            foreach (Station a in Kitchen.Stations)
            {
                List<int> on, off;
                if (a.Kind != Spot.Conveyor || !l.Of.TryGetValue(a, out on)) continue;
                Station b = a.Next;
                for (int i = 0; i < 40 && b != null && b != a && b.Kind == Spot.Conveyor; i++, b = b.Next)
                    if (l.Of.TryGetValue(b, out off)) foreach (int f in on) foreach (int t in off) l.Belts.Add(f * 4096L + t);
            }
        }

        // something the dishes need is out of everybody's reach in every layout seen so far
        private static bool Lacking() { return !All(Reachable); }

        // of every kind of station the dishes need there is one that will do
        private static bool All(System.Predicate<Station> does)
        {
            return !Kitchen.Stations.Exists(s => Needed(s) && !Kitchen.Stations.Exists(o => StandsIn(o, s) && does(o)));
        }

        private static bool Needed(Station s)
        {
            return s.Kind != Spot.Counter && s.Kind != Spot.Other && s.Kind != Spot.Conveyor && s.Kind != Spot.Switch && s.Kind != Spot.Bin && (s.Kind != Spot.Crate || Menu.Has(s.Gives));
        }

        // what s is needed for, o does as well
        private static bool StandsIn(Station o, Station s) { return o.Kind == s.Kind && o.CookType == s.CookType && (s.Kind != Spot.Crate || Kitchen.Same(o.Gives, s.Gives)); }

        // nowhere to use it from as the kitchen lies, nor in another layout, nor where it is taken to next (in the wall, or behind it, for now)
        private static bool Walled(Station s) { return s.Stand.Count == 0 && !Elsewhere(s) && !Afar(s) && !s.Stops.Exists(p => !p.Passes && p.Stand.Count > 0); }

        // a press takes it away from where the chefs who use it stand: a row of counters, a crate
        private static bool Slides(Station s) { return s_shifters.Count > 0 && s.Stand.Count > 0 && Nav.LayerOf(s.Stand[0]) < 0 && s_shifters.Exists(b => s_moves[b].Contains(s.Go.transform)); }

        private static bool s_button;   // some button of theirs is still to be got to

        // out of every bot's reach now, but some bot would get to it in another layout
        private static bool Elsewhere(Station s)
        {
            if (s_shiftersOf != Nav || !s_button) return false;
            System.Predicate<Layout> there = l => l != s_layout && Team.Bots.Exists(b => b.Field != null && l.Joins(Then(l, b), s));
            return s_layouts.Exists(there) || s_told.Exists(there);
        }

        private static bool Later(Station s) { return !Team.Bots.Exists(b => b.Reach(s) < float.MaxValue) && Elsewhere(s); }

        private static readonly Dictionary<Station, int> s_gets = new Dictionary<Station, int>();   // the bots that get to a station in some layout, seen or foretold: a bit each

        // however the buttons lay the kitchen, no bot that gets to one gets to the other: chefs walled off from each other, each with a side of its own of what turns
        private static bool Apart(Station a, Station b)
        {
            int x = Gets(a), y = Gets(b);
            return x != 0 && y != 0 && (x & y) == 0;
        }

        private static int Gets(Station s)
        {
            int who = 0;
            if (s_layouts.Count < 2 || s_gets.TryGetValue(s, out who)) return who;
            for (int i = 0; i < Team.Bots.Count; i++)
            {
                Bot b = Team.Bots[i];
                if (b.Field != null && (s_layouts.Exists(l => l.Joins(Then(l, b), s)) || s_told.Exists(l => l.Joins(Then(l, b), s)))) who |= 1 << i;
            }
            return s_gets[s] = who;
        }

        // the layouts known presses lead to from the one it lies in: each button within some bot's reach when its turn comes
        private static void Ways()
        {
            s_ways.Clear();
            s_todo.Clear();
            s_todo.Add(s_layout);
            s_ways[s_layout] = new KeyValuePair<Station, int>(null, 0);
            for (int i = 0; i < s_todo.Count; i++)
            {
                KeyValuePair<Station, int> way = s_ways[s_todo[i]];
                if (way.Value < 2) Foretell(s_todo[i]);   // shortcut: two presses ahead of what has been seen, more when a kitchen needs three for one job
                foreach (KeyValuePair<Station, Layout> next in s_todo[i].After)
                {
                    if (s_ways.ContainsKey(next.Value) || !Presser(s_todo[i], next.Key)) continue;
                    Station first = way.Key ?? next.Key;
                    if (first != next.Key && !Kitchen.CanPress(first, null) && !s_moves[first].Overlaps(s_moves[next.Key]) && Presser(s_layout, next.Key)) first = next.Key;   // still dark: what moves other parts needn't wait for it
                    s_ways[next.Value] = new KeyValuePair<Station, int>(first, way.Value + 1);
                    s_todo.Add(next.Value);
                }
            }
        }

        private static bool Presser(Layout l, Station button)
        {
            return Team.Bots.Exists(b => b.Field != null && (l == s_layout ? b.Reach(button) < float.MaxValue : l.Joins(Then(l, b), button)));   // as it lies now something may stand in the way
        }

        // work no bot can do as the kitchen lies, but one can as it lay before, has the button pressed that leads there, unless that cuts off a job
        // about as good; and a button nobody has tried yet is tried when something is out of everybody's reach
        private static void Shift()
        {
            if (s_shifters.Count == 0) return;
            s_gets.Clear();   // by where the bots stand now
            Lie();
            foreach (Bot b in Team.Bots) if (b.Field != null && b.Field.Start >= 0 && Nav.LayerOf(b.Field.Start) < 0) b.Firm = b.Field.Start;
            if (s_layout == null || s_shifters.Exists(b => Time.time - b.PressedAt < 1f))   // it is about to change: no press now, but what was to go over a counter still does (the ride is foreseen)
            {
                foreach (Bot b in Team.Bots)   // what a bot waited with stays in its hands till the floors meet: laid down, it went off on a counter the press moves
                    if (b.Job != null && b.Job.Act == Act.Go && b.Job.Item != null && b.Job.Item.Go != null) Add(new Job { Act = Act.Go, Item = b.Job.Item, To = b.Job.To, Only = b, Prio = 40f, Why = b.Job.Why });
                s_wait.Clear();
                if (s_ways.Count == 0) return;
                Stuck();
                s_wait.AddRange(s_stuck);
                Legs();
                return;
            }
            foreach (Bot b in Team.Bots) if (b.Job != null && b.Job.Act != Act.Press && b.Job.Act != Act.Go) b.WorkedAt = s_worked = Time.time;
            float stood = 0f;
            foreach (PlayerControls h in Kitchen.Humans) stood += h.transform.position.x + 3f * h.transform.position.z;
            if (Mathf.Abs(stood - s_humansAt) > 0.1f || Kitchen.Humans.Exists(h => h.GetCurrentlyInteracting() != null)) s_played = Time.time;   // who only stands there, something in hand or not, isn't at work
            s_humansAt = stood;
            if (Time.time - s_worked < 10f && Team.Bots.Exists(b => All(s => b.Reach(s) < float.MaxValue))) return;   // as it lies one chef gets to all there need be: what waits elsewhere is only more of the same
            Ways();
            Stuck();
            s_wait.Clear();
            foreach (Job j in s_stuck)
            {
                float at;
                if (s_pressedFor.TryGetValue(j.Key, out at) && Time.time - at < 15f) continue;   // pressed for, and still not done: not to and fro
                if (!Someone(s_layout, j) && Mathf.Max(j.Wait, j.Due) < 3f) s_wait.Add(j);   // done by the time all lies still. The rest are held up by more than how it lies
            }
            Legs();
            s_open.Clear();   // what is given in this very think, too: it isn't any bot's job yet. For 10 s: a job nobody takes can't hold the press for ever; food on the heat, done or nearly, does
            foreach (Job j in s_jobs)
            {
                if (Time.time - s_worked >= 5f && !Early(j)) continue;   // with nobody at work that long, what is open isn't going to be done either, over a belt or not; what is only too early is
                // a batter for a fryer that goes off, done in a moment or on its way over a belt: it would only have the press taken back. Its leg to the belt can be done however the kitchen lies, what the leg is for can't
                bool batter = j.Item != null && (j.Item.Kind == Kind.Vessel || j.Item.Kind == Kind.Bowl) && j.Item.Count > 0 && j.To != null && Slides(j.To);
                if ((Time.time - s_lay < 10f || Early(j) || (j.Item != null && Spoils(j.Item) < float.MaxValue) || (batter && (j.Wait > 0f || ToBelt(j.Item) || Passing(j.Item)))) && Mathf.Max(j.Wait, j.Due) < 8f
                    && j.Act != Act.Press && j.Act != Act.Go && j.Act != Act.Spray && ((batter && Belts(s_layout, j)) || Team.Bots.Exists(b => !Banned(j, b) && b.Cost(j) < float.MaxValue))) s_open.Add(j);
            }
            foreach (Bot b in Team.Bots)   // a dish about to be full goes to the pass next: pressed 0.2 s before that, the button shut it off for 16 s
            {
                Job j = b.Job;
                Thing there = j != null && j.Act == Act.Carry && j.Item != null && j.To != null && j.To.Item != null ? Kitchen.ThingOf(j.To.Item) : null;
                if (there == null) continue;
                Thing plate = j.Item.Kind == Kind.Plate ? j.Item : there, food = plate == there ? j.Item : there;
                Ticket t = Kitchen.Tickets.Find(x => x.Id.m_id == j.For);
                Station pass = plate.Kind == Kind.Plate && t != null && food.Node != null ? PassFor(plate) : null;
                if (pass == null || !Kitchen.Missing(Kitchen.Parts(t.Simple), Kitchen.Contents(plate)).TrueForAll(p => Kitchen.Same(food.Node, p))) continue;
                var serve = new Job { Act = Act.Carry, Item = plate, From = j.To, To = pass, Prio = 900f + (t.Index == 0 ? 50f : 0f), Why = "giao " + t.Def.name };
                if (Someone(s_layout, serve)) s_open.Add(serve);
            }
            s_more.Clear();   // what only bots at something else get to, while another has had nothing to do for a while: one alone chopped, threw and washed for 40 s with three idle across a drawbridge
            if (Team.Bots.Exists(Jobless)) foreach (Job j in s_jobs)
                if (j.Prio >= 400f && Mathf.Max(j.Wait, j.Due) < 3f && j.Act != Act.Press && j.Act != Act.Go && j.Act != Act.Spray && Team.Bots.Exists(b => (b.Job != null ? b.Job.Key != j.Key : Time.time - b.WorkedAt < 1f) && !Banned(j, b) && b.Cost(j) < float.MaxValue)
                    && !Team.Bots.Exists(b => (b.Job != null ? b.Job.Key == j.Key : Time.time - b.WorkedAt >= 1f) && b.Cost(j) < float.MaxValue)) s_more.Add(j);   // between two jobs a bot is at work: the press was called off for that one think, again and again
            Station best = null;
            Bot by = null;
            Job bestJob = null;
            Layout into = null;
            float bestGain = float.MinValue, bestNeed = 0f;
            foreach (KeyValuePair<Layout, KeyValuePair<Station, int>> w in s_ways)
            {
                Station button = w.Value.Key;
                if (button == null || !Kitchen.CanPress(button, null) || button.Shut) continue;
                Bot sent = Team.Bots.Find(b => b.Job != null && b.Job.Act == Act.Press && b.Job.To == button && b.Reach(button) < float.MaxValue);
                float kept = sent != null ? 120f : 0f;   // an errand under way is called off for better work, not for as good: most of that is done by the time he gets there, and at the button he waits for the others (Strands)
                foreach (Bot p in Team.Bots)
                {
                    if (sent != null && p != sent) continue;   // or two hand the errand to and fro
                    float secs = p.Reach(button);
                    if (secs == float.MaxValue || button.Stand.Count == 0 || Kitchen.Held(p.Chef) != null) continue;   // nor one that is still on its way here
                    float need = 0f, loss = 0f;
                    Job needs = null;
                    s_supposed = w.Key;
                    foreach (Job j in s_wait)
                        if (Worth(j) > need && (Team.Bots.Exists(b => Does(b, j, b == p ? button.Stand[0] : Then(w.Key, b))) || Belts(w.Key, j))) { need = Worth(j); needs = j; }
                    foreach (Job j in s_more)
                        if (Worth(j) - 150f > need && Team.Bots.Exists(b => Jobless(b) && Does(b, j, b == p ? button.Stand[0] : Then(w.Key, b)))) { need = Worth(j) - 150f; needs = j; }
                    loss = Cuts(w.Key, p, button);
                    float gain = need - loss - 12f * secs - 40f * w.Value.Value;
                    if (need > Mathf.Max(0f, loss - kept) + 100f && gain + kept > 0f && gain > bestGain) { bestGain = gain; bestNeed = need; best = button; by = p; bestJob = needs; into = w.Key; }
                }
            }
            if (Trace && Time.time >= s_shiftSaid && s_wait.Count > 0)
            {
                s_shiftSaid = Time.time + 5f;
                Plugin.Log.LogInfo("bếp kiểu " + s_layouts.IndexOf(s_layout) + ": " + s_wait.Count + " việc chờ đổi (" + s_wait[0] + ")" + (best != null ? ", nhấn " + best.Pos.ToString("F0") + " sang kiểu " + s_layouts.IndexOf(into) + " cho " + bestJob : ""));
            }
            if (best != null && s_lacking && bestNeed <= 740f && Tries(640f, true)) { s_pressFor = null; return; }   // what the dishes lack is in no layout seen so far: a new one first, or the known ones are gone through for good
            s_pressFor = bestJob != null ? bestJob.Key : null;
            if (best != null)
            {
                if (s_slots.Add(best)) Add(new Job { Act = Act.Press, To = best, Only = by, Prio = bestNeed, Why = "đổi bếp cho " + bestJob.Why });
                s_supposed = into;   // who does it from where he stands stays there till then: given other work he was off that side a think later, and the press was called off
                System.Predicate<Bot> can = b => b != by && b.Field != null && Does(b, bestJob, Then(into, b)) && (bestJob.Only == b || Kitchen.Held(b.Chef) == null);
                Bot doer = Does(by, bestJob, best.Stand[0]) ? null : Team.Bots.Find(b => b.Job != null && b.Job.Act == Act.Go && can(b)) ?? Team.Bots.Find(can);   // who was sent stays: the errand went to and fro, and who had stood there counted as stranded
                if (doer != null && doer.Job != null && doer.Job.Act != Act.Go && Does(doer, doer.Job, Then(into, doer))) doer = null;   // at work on that side: he is there anyway
                s_supposed = null;
                int at = doer != null ? Then(into, doer) : -1, here = at >= 0 ? s_layout.Floor[at] : -1;
                if (here >= 0) Add(new Job { Act = Act.Go, Item = bestJob.Only != null ? bestJob.Item : null, To = Aboard(into, here, into.Floor[at]), Only = doer, Prio = bestNeed - 20f, Why = AwaitsPress + bestJob.Why });
                return;
            }
            Job rides = s_wait.Count > 0 ? Rides() : null;   // a known press brings it, once who was sent stands there
            float ask = s_lacking ? 640f : 0f;   // only for what no press known brings, and once what it might cut off is done
            foreach (Job j in s_wait) if (j.Prio > ask && j != rides && !Somehow(j)) ask = j.Prio;
            if (Team.Bots.FindAll(Jobless).Count * 2 >= Team.Bots.Count) foreach (Job j in s_more) ask = Mathf.Max(ask, Worth(j) - 150f);   // or while half the crew has nothing to do: what it does is known from then on
            if (Tries(ask, false) || Time.time - Mathf.Max(s_worked, s_played) < 10f || (s_wait.Count == 0 && !s_lacking)) return;   // a player at work needs it as it lies
            foreach (Station b in s_shifters)   // nobody has had work for that long and nothing above gives a press: the one pressed longest ago, rather than stand still for good
                if (Kitchen.CanPress(b, null) && !b.Shut && Presser(s_layout, b) && (best == null || b.PressedAt < best.PressedAt)) best = b;
            if (best != null && s_slots.Add(best)) Add(new Job { Act = Act.Press, To = best, Prio = 640f, Why = "thử nút" });
        }

        // a button nobody has tried yet, where it can't cut off work about as good; true: its turn is now, or in a moment
        private static bool Tries(float ask, bool here)
        {
            Station dark = null;
            foreach (KeyValuePair<Layout, KeyValuePair<Station, int>> w in s_ways)   // the way things lie now comes first
                foreach (Station b in s_shifters)
                {
                    if (here && w.Key != s_layout) return false;
                    if ((w.Key.After.ContainsKey(b) ? !w.Key.Guess.Contains(b) : Taken(w.Key, b) != null) || (w.Key != s_layout && w.Key.Dark.Contains(b)) || !Presser(w.Key, b)) continue;
                    Station press = w.Value.Key ?? b;
                    if (!Kitchen.CanPress(press, null) || press.Shut) { if (dark == null && Time.time - Mathf.Max(s_lay, press.PressedAt) < 3f) dark = press; continue; }   // still dark from the last press: its turn comes
                    if (dark != null && s_moves[dark].Overlaps(s_moves[press])) return true;
                    float risk = Risk(press);
                    Layout next;
                    if (!s_lacking && w.Value.Key != null && s_layout.After.TryGetValue(press, out next) && next != s_layout) risk = Mathf.Max(risk, Cuts(next, null, null));   // a known press on the way to it: what that cuts off is known too. It was pressed, and back again for a dish, three times
                    if (ask <= risk + 100f || !s_slots.Add(press)) continue;
                    Add(new Job { Act = Act.Press, To = press, Prio = 640f, Why = "thử nút" });
                    return true;
                }
            return false;
        }

        // the best work under way or open that nobody can do any more once the kitchen lies like that; by: who presses that button for it
        private static float Cuts(Layout next, Bot by, Station button)
        {
            float loss = 0f;
            s_supposed = next;
            foreach (Bot b in Team.Bots)
                if (b.Job != null && b.Job.Prio > loss && b.Job.Act != Act.Press && b.Job.Act != Act.Go && b.Cost(b.Job) < float.MaxValue && !Does(b, b.Job, b == by ? button.Stand[0] : Then(next, b))) loss = b.Job.Prio;
            foreach (Job j in s_open)
                if (Worth(j) > loss && !Team.Bots.Exists(b => Does(b, j, b == by ? button.Stand[0] : Then(next, b))) && !Belts(next, j)) loss = Worth(j);
            s_supposed = null;
            return loss;
        }

        // a pot about to burn goes before all but finished dishes
        private static float Worth(Job j) { return j.Item != null && !j.Item.Ruined && Spoils(j.Item) < 8f ? j.Prio + 150f : j.Prio; }

        private static bool Waits(Bot b) { return b.Job != null && b.Job.Act == Act.Go && b.Job.To.Stand.Contains(b.Field.Start); }   // stands where it was sent, not on its way there

        // the kitchen's own floor it can walk back to from the piece it stands on, else where it stands
        private static int Shore(Bot b)
        {
            int at = b.Field.Start;
            return at >= 0 && b.Firm >= 0 && s_layout != null && s_layout.Floor[b.Firm] == s_layout.Floor[at] ? b.Firm : at;
        }

        // where a bot is once it lies like that: where it stands, but stepped back in time (Strands) from what would shut it in, or a chef who only fetches something there counts as gone
        private static int Then(Layout l, Bot b)
        {
            int at = b.Field.Start;
            return at < 0 || Waits(b) || l.Own.Contains(l.Floor[at]) ? at : Shore(b);
        }

        /// <summary>Another bot stands where this press would take it off, and its work stays on this side, or it would be shut in: a moment for it to step back.</summary>
        internal static bool Strands(Bot by, Station button)
        {
            Layout next;
            if (s_layout == null || by.Field == null || by.Field.Start < 0 || (s_layout.After.TryGetValue(button, out next) && next == s_layout)) return false;
            bool any = Kitchen.Humans.Exists(h => Drops(next, h, button)) || Team.Bots.Exists(b => b != by && b.Chef != null && Drops(next, b.Chef, button));
            if (any && next != null) { s_vacated = next; s_vacatedTill = Time.time + 0.1f; }
            s_supposed = next;
            foreach (Bot b in Team.Bots)
            {
                if (b == by || b.Field == null || b.Field.Start < 0 || Waits(b)) continue;
                int at = b.Field.Start;
                if (next == null) any |= Shore(b) != at && Nav.GoesWith(Nav.LayerOf(at), s_moves[button]);   // nobody has seen yet where it goes
                else if (Then(next, b) != at) any = true;
                else any |= s_layout.Floor[at] == s_layout.Floor[by.Field.Start] && next.Floor[at] != next.Floor[by.Field.Start] && (b.Job == null || !Does(b, b.Job, at));
            }
            s_supposed = null;
            return any;
        }

        // the press takes the floor from under him: a drawbridge. Not before he is off it: he may stop short of its end, and a dash ends sooner than it looks
        private static bool Drops(Layout next, PlayerControls c, Station button)
        {
            Vector3 at = c.transform.position;
            return Drops(next, at, button) || Drops(next, at + c.Motion.GetVelocityXZ() * 0.2f, button);
        }

        private static bool Drops(Layout next, Vector3 p, Station button)
        {
            if (next == null) return OnIts(p, button);   // nobody has seen yet where it goes
            int at = Nav.NearestOpen(p);   // along its edge the cells are closed
            return at >= 0 && s_layout.Floor[at] >= 0 && next.Floor[at] < 0;
        }

        private static Layout s_vacated;   // how it lies after a press that waits for chefs to be off what it takes away
        private static float s_vacatedTill;

        /// <summary>From here one would step on to what a waiting press is about to take away: he stays off it, or the press waits for one after the other.</summary>
        internal static bool KeepsOff(int from, int to)
        {
            return Time.time < s_vacatedTill && s_layout != null && s_layout.Floor[to] >= 0 && s_vacated.Floor[to] < 0 && (from < 0 || s_vacated.Floor[from] >= 0);
        }

        // on a floor this button moves that takes no chef along
        private static bool OnIts(Vector3 p, Station button)
        {
            RaycastHit hit;
            return Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out hit, 1f, LayerMask.GetMask("Ground", "SlopedGround"), QueryTriggerInteraction.Ignore)
                && s_moves[button].Contains(hit.collider.transform) && Nav.DeckOf(hit.collider.transform) < 0;
        }

        /// <summary>What this press is known to take away is closed at once, not when the looks come round to it: a chef sent over just then fell.</summary>
        internal static void Pressed(Station button)
        {
            Layout next;
            if (!Shifts(button) || s_layout == null) return;
            if (!s_layout.After.TryGetValue(button, out next)) { s_unseen = Time.time + 0.6f; return; }
            for (int c = 0; c < next.Floor.Length; c++) if (s_layout.Floor[c] >= 0 && next.Floor[c] < 0) Nav.Lose(c);
        }

        /// <summary>A button nobody has pressed yet has just been: till it is seen what it takes away every bot stands still, but one that is on it. Who pressed the first lever ran on over the drawbridge, and fell.</summary>
        internal static bool Unseen(Vector3 at) { return Time.time < s_unseen && !s_shifters.Exists(b => Time.time - b.PressedAt < 1f && OnIts(at, b)); }
        private static float s_unseen;

        private static readonly List<Job> s_open = new List<Job>(), s_more = new List<Job>();   // what some bot can do as it lies; of that, what waits for one that is busy

        private static bool Jobless(Bot b) { return (b.Job == null || b.Job.Act == Act.Press || b.Job.Act == Act.Go) && b.Field != null && Time.time - b.WorkedAt > 3f && Kitchen.Held(b.Chef) == null; }

        // the best work under way on what this button moves
        private static float Risk(Station button)
        {
            HashSet<Transform> parts = s_moves[button];
            System.Predicate<Station> goes = s => s != null && s.Go != null && parts.Contains(s.Go.transform);
            System.Predicate<Bot> aboard = b => b.Field.Start >= 0 && Nav.GoesWith(Nav.LayerOf(b.Field.Start), parts);
            float risk = 0f;
            foreach (Job j in s_open) if (j.Prio > risk && (goes(j.To) || goes(j.From ?? (j.Item != null ? j.Item.On : null)) || (j.Only != null && aboard(j.Only)))) risk = j.Prio;
            foreach (Bot b in Team.Bots) if (b.Job != null && b.Job.Act != Act.Press && b.Job.Act != Act.Go && b.Job.Prio > risk && aboard(b)) risk = b.Job.Prio;
            return risk;
        }

        /// <summary>A press has set the floor at this cell going: nobody steps on to it before it lies still. What was read ahead before the press said it stays, and two went down with a drawbridge.</summary>
        internal static bool Goes(int cell)
        {
            int k = Nav.LayerOf(cell);
            return k >= 0 && s_shifters.Exists(b => Time.time - b.PressedAt < 5f && Nav.GoesWith(k, s_moves[b]) && (Time.time - b.PressedAt < 0.5f || Nav.Vel(k, Nav.Pos(cell)).sqrMagnitude > 0.01f));
        }

        /// <summary>A spot that goes off with the next press: no place for an idle chef. Not while one is under way: who waits aboard stays.</summary>
        internal static bool Moved(int cell)
        {
            return cell >= 0 && s_layout != null && s_shifters.Exists(b => Nav.GoesWith(Nav.LayerOf(cell), s_moves[b])) && !s_shifters.Exists(b => Time.time - b.PressedAt < 1f);
        }

        // the job takes this bot off its floor while something on the heat, or on a mixer, that only it gets to would spoil: another goes, or it goes later
        private static bool Deserts(Bot b, Job j, float secs, HashSet<Bot> gone)
        {
            if (s_layout == null || s_shifters.Count == 0 || j.To == null || s_layout.Joins(b.Field.Start, j.To) || b.Passes(j) != null || b.Throws(j)) return false;
            foreach (Thing v in s_things)
            {
                bool cook = OnCooker(v);
                if ((!cook && !OnMixer(v)) || v.Count == 0 || v.Ruined || v == j.Item || (2f - (cook ? v.Progress : v.Mixed)) * (cook ? v.Time : MixTime(v)) > 3f * secs) continue;
                if (b.Reach(v.On) < float.MaxValue && !Team.Bots.Exists(o => o != b && !gone.Contains(o) && o.Chef != null && o.Reach(v.On) < float.MaxValue)) return true;
            }
            gone.Add(b);
            return false;
        }

        private static bool Someone(Layout l, Job j)
        {
            s_supposed = l;
            bool any = Team.Bots.Exists(b => b.Field != null && Does(b, j, Then(l, b)));
            s_supposed = null;
            return any || Belts(l, j);
        }

        // a belt takes it from a bot that gets it to one that gets to its station (Ferry.cs)
        private static bool Belts(Layout l, Job j)
        {
            List<int> to;
            if (l.Belts.Count == 0 || !ByBelt(j) || !l.Of.TryGetValue(j.To, out to)) return false;
            Station from = j.From != null ? j.From : j.Item != null ? j.Item.On : null;
            return Team.Bots.Exists(b => b.Field != null && b.Field.Start >= 0 && (j.Only == null || j.Only == b)
                && ((j.Item != null && j.Item.HeldBy == b) || (from != null && l.Joins(Then(l, b), from)))
                && Team.Bots.Exists(o => o != b && o.Field != null && l.Joins(Then(l, o), j.To) && l.Belts.Contains(l.Floor[Then(l, b)] * 4096L + l.Floor[Then(l, o)])));
        }

        private static bool Somehow(Job j)
        {
            foreach (Layout l in s_ways.Keys) if (Someone(l, j)) return true;
            return false;
        }

        // a carry no one layout makes a bot's: over a free counter, a leg in each; once the item is there the planner plans the rest
        private static void Legs()
        {
            s_wait.Sort((x, y) => x.Prio.CompareTo(y.Prio));   // from the end: the best work gets a counter first
            for (int i = s_wait.Count - 1; i >= 0; i--)
            {
                Job j = s_wait[i];
                if (j.Act != Act.Carry || Somehow(j)) continue;
                Vector3 at = j.Item != null ? j.Item.Pos : j.From != null ? j.From.Pos : j.To.Pos;
                Station kept = null;   // the one it is on its way to
                if (j.Item != null) s_keep.TryGetValue(j.Item.Go, out kept);
                List<Station> over = Kitchen.Stations.FindAll(c => c.Kind == Spot.Counter && c.Free && !c.Shut && c != j.To && (c == kept || !s_slots.Contains(c)));
                over.Sort((x, y) => Flat(x.Pos, at).CompareTo(Flat(y.Pos, at)));
                Station best = over.Find(c => Somehow(new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = c, Only = j.Only }) && Somehow(new Job { Act = Act.Carry, Item = j.Item, From = c, To = j.To }));
                if (best == null) continue;
                s_slots.Add(best);
                var leg = new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = best, Prio = j.Prio - 10f, Wait = j.Wait, Why = "qua quầy: " + j.Why };
                Add(leg);
                leg.For = j.For;   // the plate stays that ticket's (PickPlate)
                s_wait.RemoveAt(i);
                float asked;   // its own leg waits for a press too: not one handed over a counter, nor one pressed for and still not done
                if (s_layout != null && !Someone(s_layout, leg) && !Doable(leg) && !(s_pressedFor.TryGetValue(leg.Key, out asked) && Time.time - asked < 15f)) s_wait.Add(leg);
            }
        }

        // work in another layout, but not from where any bot stands: one goes to stand where the press will take it along, or leave it on the right side
        private const string AwaitsPress = "đứng chờ đổi bếp cho ";

        private static Job Rides()
        {
            Job j = null;
            foreach (Job w in s_wait)
                if ((j == null || w.Prio > j.Prio) && (!Somehow(w) || Team.Bots.Exists(b => b.Job != null && b.Job.Act == Act.Go && b.Job.Why == AwaitsPress + w.Why))) j = w;   // or one stands there for it already: he stays, else he walks off and is sent back
            if (j == null || j.To == null) return null;
            Station from = j.Act != Act.Carry ? null : j.From != null ? j.From : j.Item != null ? j.Item.On : null;
            Station best = null;
            Bot by = null;
            float soon = float.MaxValue;
            foreach (Layout l in s_ways.Keys)
            {
                if (l == s_layout || !l.Of.ContainsKey(j.To)) continue;
                foreach (int f in l.Of[j.To])
                    foreach (Bot b in Team.Bots)
                    {
                        if ((j.Only != null && j.Only != b) || (j.Only == null && Kitchen.Held(b.Chef) != null) || b.Field == null || b.Field.Start < 0) continue;
                        List<int> on;
                        if (j.Only == null && from != null && (!l.Of.TryGetValue(from, out on) || !on.Contains(f))) continue;
                        int here = s_layout.Floor[b.Field.Start];
                        if (here < 0) continue;
                        Station s = Aboard(l, here, f);
                        float r = b.Reach(s);
                        if (r < soon) { soon = r; best = s; by = b; }
                    }
            }
            if (best == null) return null;
            if (!s_open.Exists(o => Worth(o) + 100f >= Worth(j) && by.Cost(o) < float.MaxValue && !Team.Bots.Exists(c => c != by && c.Cost(o) < float.MaxValue)))   // what only he gets to holds the press back (Shift): that first
                Add(new Job { Act = Act.Go, Item = j.Only != null ? j.Item : null, To = best, Only = by, Prio = j.Prio - 20f, Why = AwaitsPress + j.Why });
            return j;
        }

        // the spots on floor here, as it lies now, that will be on floor there in layout l; off the edges, when there are any
        private static Station Aboard(Layout l, int here, int there)
        {
            Station s;
            long key = (l.Id * 4096L + here) * 4096L + there;
            if (s_layout.Aboard.TryGetValue(key, out s)) return s;
            s_layout.Aboard[key] = s = new Station { Kind = Spot.Other };
            for (int c = 0; c < l.Floor.Length; c++) if (s_layout.Floor[c] == here && l.Floor[c] == there) s.Stand.Add(c);
            var both = new HashSet<int>(s.Stand);
            Keep(s.Stand, c => both.Contains(c - 1) && both.Contains(c + 1) && both.Contains(c - Nav.W) && both.Contains(c + Nav.W));
            Keep(s.Stand, c => !StandAll.Contains(c));
            return s;
        }
    }

    internal sealed partial class Bot
    {
        /// <summary>To where a press will take it along, and wait there; it keeps what it holds.</summary>
        private void Board()
        {
            Station s = Job.To;
            if (s.Drifts) { if (Approach(s, s.Target, s.Pos, false, true)) Still(s); return; }   // a counter something comes over on: along with it, facing it
            if (goalsFor != s) { goals.Clear(); goals.AddRange(s.Stand); goalsFor = s; goalCell = -1; }
            if (!goals.Contains(Nav.Index(Chef.transform.position))) { Walk(); return; }
            aboardAt = Time.time;
            Halt();
        }
    }
}
