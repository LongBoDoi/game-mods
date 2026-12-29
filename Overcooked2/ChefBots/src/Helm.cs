using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Floors a chef steers from a terminal (story 5-1 to 6-4): each is a carrying floor (Pieces) with no clock. It is
    /// known where it can be left against another floor; the planner drives it to the place where some job no bot can
    /// do now becomes one a bot can, and a bot takes the controls with its empty hands, drives it there and lets go.
    /// </summary>
    internal sealed partial class Nav
    {
        private static readonly FieldInfo SchemeF = AccessTools.Field(typeof(ServerPilotMovement), "m_controlScheme");
        private const int MaxPoses = 400;

        // FindDecks: a floor that follows a driven body (FollowPilotMoved) and parents chefs; its unit is what holds the
        // body and all that follows it (counters, a terminal)
        private void PilotDecks(List<Deck> found, int floors)
        {
            var byPilot = new Dictionary<PilotMovement, Deck>();
            foreach (FollowPilotMoved f in Object.FindObjectsOfType<FollowPilotMoved>())
            {
                ObjectContainer box = f.GetComponent<ObjectContainer>();
                ServerPilotMovement pilot = f.Target != null ? f.Target.GetComponent<ServerPilotMovement>() : null;
                if (box == null || pilot == null) continue;   // a cannon's aim, or a cart: nothing a chef stands on
                Deck d;
                if (!byPilot.TryGetValue(f.Target, out d))
                {
                    Transform unit = f.transform.parent;
                    while (unit != null && !f.Target.transform.IsChildOf(unit)) unit = unit.parent;
                    if (unit == null) continue;
                    d = new Deck { Ride = box.transform, Unit = unit, Name = unit.name, Pilot = pilot };
                    byPilot[f.Target] = d;
                }
                foreach (Collider c in box.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && (floors & (1 << c.gameObject.layer)) != 0) d.Floors.Add(c);
            }
            foreach (Deck d in byPilot.Values) if (d.Floors.Count > 0) found.Insert(0, d);   // chefs are on it from the start: first in line for cells
        }

        // where it can stop: on the kitchen's tile steps from where it started (the game snaps it to them), over
        // nothing but water or void, reached a step at a time from there; kept where its edge then meets an open cell
        private void Poses(Deck d)
        {
            d.Poses = new List<Vector3>();
            d.Meets = new List<int[]>();
            d.Slide = Slid(d);
            var body = new List<int>();
            for (int j = 0; j < d.Hd; j++)
                for (int i = 0; i < d.Wd; i++)
                {
                    int c = (d.Row0 + j) * W + i;
                    if ((Flags[c] & Deadly) == 0) body.Add(c);
                }
            Vector3 tu = ax, tv = az;
            tu.y = 0f;
            tv.y = 0f;
            var seen = new HashSet<int> { Pack(0, 0) };
            var todo = new Queue<int>();
            todo.Enqueue(Pack(0, 0));
            var meet = new List<int>();
            var said = new System.Text.StringBuilder();
            while (todo.Count > 0)
            {
                int key = todo.Dequeue(), ti = key / 256 - 128, tj = key % 256 - 128;
                Vector3 t = ti * tu + tj * tv;
                if (key != Pack(0, 0) && (!Afloat(d, body, t) || (d.Slide == null && !Vacant(d, t)))) continue;
                d.Lanes.Add(key);
                meet.Clear();
                foreach (int r in d.Rim)
                {
                    int b = r >> 2, dir = r & 3;
                    if (!Walkable(b) || Shaded(d, b, t)) continue;
                    Vector3 w = dir == 0 ? d.CU : dir == 1 ? -d.CU : dir == 2 ? d.CV : -d.CV;
                    w.y = 0f;
                    int c = WorldIndex(Built(d, b) + t + w.normalized * Cell);
                    if (c < 0 || !Walkable(c) || Mathf.Abs(floorY[c] - floorY[b]) > 0.45f) continue;
                    meet.Add(b);
                    meet.Add(c);
                }
                if (meet.Count > 0)
                {
                    d.Poses.Add(t);
                    d.Meets.Add(meet.ToArray());
                    if (d.Poses.Count <= 12) said.Append(" " + t.ToString("F1") + "×" + meet.Count / 2);
                }
                else if (d.Slide == null) d.Afloats.Add(t);
                for (int n = 0; n < 4 && seen.Count < MaxPoses; n++)
                {
                    int next = Pack(ti + DX[n], tj + DZ[n]);
                    if (seen.Add(next)) todo.Enqueue(next);
                }
            }
            if (d.Slide != null) { Strips(d); said.Append(", trượt dưới quầy, còn " + string.Join(" ", d.Poses.ConvertAll(t => t.ToString("F1")).ToArray())); }
            if (Brain.Trace) Plugin.Log.LogInfo("sàn lái " + d.Name + ": " + d.Poses.Count + " chỗ cập (lệch × chỗ nối):" + said);
        }

        private static int Pack(int i, int j) { return (i + 128) * 256 + j + 128; }

        private bool Walkable(int c) { return (Flags[c] & Walk) != 0 && (Flags[c] & (Deadly | Portal)) == 0; }

        // a piece's cell where it stood at the start
        private Vector3 Built(Deck d, int c) { return d.O + (d.U0 + c % W) * d.CU + (d.V0 + c / W - d.Row0) * d.CV; }

        // moved by t, all of it is over the kitchen's water or void (no floor, counter or wall of the kitchen's in the way)
        private bool Afloat(Deck d, List<int> body, Vector3 t)
        {
            if (d.Slide != null) return Room(d, t);
            for (int i = 0; i < body.Count; i++)
            {
                int w = WorldIndex(Built(d, body[i]) + t);
                if (w < 0 || (Flags[w] & Deadly) == 0) return false;
            }
            return true;
        }

        // no wall there: the water goes on behind them, half its places lay out there, and no floor ever got to one
        private static bool Vacant(Deck d, Vector3 t)
        {
            foreach (Collider f in d.Floors)
            {
                Vector3 at = f.bounds.center - (d.Ride.position - d.BuildPos) + t, half = f.bounds.extents - new Vector3(0.15f, 0f, 0.15f);   // a place counts from where it lay at first (as in Room); it may graze what it lies beside
                at.y = f.bounds.max.y + 0.5f;
                half.y = 0.4f;
                if (half.x <= 0f || half.z <= 0f) continue;
                foreach (Collider c in Physics.OverlapBox(at, half, Quaternion.identity, Bit("Walls"), QueryTriggerInteraction.Ignore))
                    if (c.GetComponentInParent<ServerPilotMovement>() == null) return false;   // not a rail of its own
            }
            return true;
        }

        private int Tile(Vector3 t) { return Pack(Mathf.RoundToInt(Vector3.Dot(t, ax) / ax.sqrMagnitude), Mathf.RoundToInt(Vector3.Dot(t, az) / az.sqrMagnitude)); }

        private readonly Dictionary<int, int> course = new Dictionary<int, int>();   // per tile the next one on the way to where a floor is driven

        /// <summary>Which way a steered floor goes now to get to a place, and the metres left: tile by tile. Zero just before it turns: let go, the game pulls it on to its tile, else it hangs on the corner.</summary>
        internal Vector3 Course(int k, Vector3 aim, out float left)
        {
            if (Mate(k) >= 0) return Wend(k, aim, out left);
            Deck d = decks[k];
            Vector3 e = Off(k, aim), at = aim - e;
            left = e.magnitude;
            int here = Tile(at), goal = Tile(aim);
            if (here == goal || !d.Lanes.Contains(here) || Straight(d, at, aim)) return e;
            course.Clear();
            course[goal] = goal;
            var todo = new Queue<int>();
            todo.Enqueue(goal);
            while (todo.Count > 0 && !course.ContainsKey(here))
            {
                int cur = todo.Dequeue();
                for (int n = 0; n < 4; n++)
                {
                    int next = Pack(cur / 256 - 128 + DX[n], cur % 256 - 128 + DZ[n]);
                    if (!d.Lanes.Contains(next) || course.ContainsKey(next)) continue;
                    course[next] = cur;
                    todo.Enqueue(next);
                }
            }
            if (!course.ContainsKey(here)) return e;
            Vector3 way = Lane(course[here]) - Lane(here), side = Lane(here) - at;
            way.y = side.y = 0f;
            float on = Vector3.Dot(side, way) / way.magnitude;
            side -= way.normalized * on;
            left = side.magnitude + on;
            for (int t = here; t != goal; t = course[t]) left += way.magnitude;
            return side.magnitude > 0.45f ? side : side.magnitude > 0.05f ? Vector3.zero : way;
        }

        // all the way there it lies only on tiles it can be at: over open water it goes straight
        private bool Straight(Deck d, Vector3 from, Vector3 to)
        {
            float u = Vector3.Dot(from, ax) / ax.sqrMagnitude, v = Vector3.Dot(from, az) / az.sqrMagnitude, du = Vector3.Dot(to, ax) / ax.sqrMagnitude - u, dv = Vector3.Dot(to, az) / az.sqrMagnitude - v;
            int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(du), Mathf.Abs(dv)) * 4f) + 1;
            for (int s = 0; s <= n; s++)
            {
                float x = u + du * s / n, z = v + dv * s / n;
                for (int i = Mathf.FloorToInt(x + 0.04f); i <= Mathf.CeilToInt(x - 0.04f); i++)
                    for (int j = Mathf.FloorToInt(z + 0.04f); j <= Mathf.CeilToInt(z - 0.04f); j++)
                        if (!Goes(d, Pack(i, j), Tile(to))) return false;
            }
            return true;
        }

        private Vector3 Lane(int tile) { return (tile / 256 - 128) * ax + (tile % 256 - 128) * az; }

        // --- what joins what ------------------------------------------------------------------------------------

        private int[] region, root;
        private int regions;
        private float regionsAt = -9f;
        private readonly List<int> spread = new List<int>();

        /// <summary>Labels the open cells each floor's own walking joins (no links), at most twice a second.</summary>
        internal void Regions()
        {
            if (region != null) Lay(-1, -1);
            if (region != null && Time.time - regionsAt < 0.5f) return;
            regionsAt = Time.time;
            if (region == null) region = new int[Flags.Length];
            for (int i = 0; i < region.Length; i++) region[i] = -1;
            regions = 0;
            for (int s = 0; s < region.Length; s++)
            {
                if (region[s] >= 0 || !Open(s)) continue;
                region[s] = regions;
                spread.Clear();
                spread.Add(s);
                for (int q = 0; q < spread.Count; q++)
                {
                    int cur = spread[q], x0 = cur % W, z0 = cur / W;
                    for (int d = 0; d < 8; d++)   // Fill's steps
                    {
                        int nx = x0 + DX[d], nz = z0 + DZ[d];
                        if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                        int n = nz * W + nx;
                        if (region[n] >= 0 || Cost[n] < 0f || !Step(cur, n)) continue;
                        if (d >= 4 && (Cost[z0 * W + nx] < 0f || Cost[nz * W + x0] < 0f || Drop(cur, z0 * W + nx) || Drop(cur, nz * W + x0)) && !Fits(cur, n, z0 * W + nx, nz * W + x0)) continue;
                        region[n] = regions;
                        spread.Add(n);
                    }
                }
                regions++;
            }
            Numbers();
            if (root == null || root.Length < regions) root = new int[regions + 16];
        }

        /// <summary>The floors joined as they would be with steered floor k left at its pose p (the other links as they
        /// are now); p &lt; 0: as they are now. The pose for two floors side by side: the other one there as well; not <paramref name="meet"/>: and nobody steps across.</summary>
        internal void Suppose(int k, int p, bool meet = true)
        {
            Lay(k, p);
            SupK = k;
            SupP = p;
            SupOff = p >= 0 && (!meet || Off(k, decks[k].Poses[p]).magnitude >= 0.3f);
            SupM = p >= 0 && p == Beside(k) ? Mate(k) : -1;
            SupMOff = SupM >= 0 && (!meet || !There(SupM));
            for (int i = 0; i < regions; i++) root[i] = i;
            for (int i = 0; i < linked.Count; i++)
            {
                int a = linked[i], on = LayerOf(a);
                if (p >= 0 && (on == k || (on >= 0 && on == SupM))) continue;
                for (int l = linkHead[a]; l >= 0; l = linkNext[l]) if (p < 0 || (LayerOf(linkTo[l]) != k && (SupM < 0 || LayerOf(linkTo[l]) != SupM))) Join(a, linkTo[l]);
            }
            if (p < 0 || !meet) return;
            int[] m = decks[k].Meets[p];
            for (int i = 0; i + 1 < m.Length; i += 2) if ((decks[k].Slide != null || Open(m[i])) && Open(m[i + 1])) Join(m[i], m[i + 1]);
        }

        /// <summary>What the last Suppose was: the floor, its pose (-1: as things are now), and whether it lies elsewhere now.</summary>
        internal int SupK, SupP = -1;
        internal bool SupOff;
        internal int SupM = -1;   // and the floor supposed beside it, with whether that one lies elsewhere now
        internal bool SupMOff;

        /// <summary>One of a station's spots is on a floor that lies beside it now, and one of the two is supposed elsewhere.</summary>
        internal bool Goes(Station s, int c)
        {
            int on = LayerOf(c);
            if (on == s.Deck) return false;
            return (SupOff && (on == SupK || (Mate(SupK) >= 0 && s.Deck == SupK && on >= 0))) || (SupMOff && (on == SupM || (s.Deck == SupM && on >= 0)));
        }

        /// <summary>Where a steered floor can lie with nothing to walk off to, nearest its start first.</summary>
        internal List<Vector3> Afloats(int k) { return decks[k].Afloats; }

        /// <summary>One of those becomes a pose: stations ashore are used from there, over the floor's edge.</summary>
        internal void Moor(int k, Vector3 t)
        {
            decks[k].Afloats.Remove(t);
            decks[k].Poses.Add(t);
            decks[k].Meets.Add(new int[0]);
        }

        internal bool AtQuay(int k, int p) { return p >= 0 && (decks[k].Slide != null || decks[k].Meets[p].Length == 0); }

        /// <summary>A steered floor nobody steps off anywhere: all ashore is used over its edge.</summary>
        internal bool Afar(int k) { return Steerable(k) && decks[k].Meets.TrueForAll(m => m.Length == 0); }

        /// <summary>Some steered floor has such a pose.</summary>
        internal bool Moors { get { return decks != null && decks.Exists(d => d.Slide != null || (d.Meets != null && d.Meets.Exists(m => m.Length == 0))); } }

        /// <summary>The spots beside a box ashore on the steered floors that are left alone.</summary>
        internal void Moored(Bounds b, List<int> into)
        {
            for (int k = 0; decks != null && k < decks.Count; k++) if (decks[k].Pilot != null && !Steering(k)) Beside(b, 0.9f, into, k);
        }

        /// <summary>When a chef was last seen at any floor's controls.</summary>
        internal float SteeredAt
        {
            get
            {
                float at = -9f;
                for (int k = 0; decks != null && k < decks.Count; k++) at = Mathf.Max(at, decks[k].SteeredAt);
                return at;
            }
        }

        /// <summary>Under the last Suppose: marks every region joined to cell a's.</summary>
        internal void MarkJoined(int a, bool[] into)
        {
            if (a < 0 || a >= region.Length || region[a] < 0) return;
            int r0 = Find(region[a]);
            for (int r = 0; r < regions && r < into.Length; r++) if (Find(r) == r0) into[r] = true;
        }

        internal int RegionCount { get { return regions; } }

        internal int RegionOf(int c) { return region != null && c >= 0 && c < region.Length ? region[c] : -1; }

        private void Join(int a, int b) { if (region[a] >= 0 && region[b] >= 0) root[Find(region[a])] = Find(region[b]); }

        private int Find(int r)
        {
            while (root[r] != r) { root[r] = root[root[r]]; r = root[r]; }
            return r;
        }

        /// <summary>Under the last Suppose: cell a and cell c are on joined floors.</summary>
        internal bool Joins(int a, int c)
        {
            return a >= 0 && c >= 0 && a < region.Length && c < region.Length && region[a] >= 0 && region[c] >= 0 && Find(region[a]) == Find(region[c]);
        }

        /// <summary>Per cell the floor it is on, those that meet now as one; -1: closed. What was one floor at an earlier look (<paramref name="was"/>, or null)
        /// still is: a parade that waited for a door and goes through it as we look is gone in a moment.</summary>
        internal int[] Floors(int[] was)
        {
            regionsAt = -9f;
            Regions();
            Suppose(0, -1);
            foreach (int a in linked)
                for (int l = linkHead[a]; l >= 0 && LayerOf(a) >= 0; l = linkNext[l]) if (linkFrom[l] == 0f && LayerOf(linkTo[l]) < 0) docks[linkTo[l]] = Pos(a);
            var open = new Dictionary<int, int>();   // by floor then: a cell of it that is open now. shortcut: a way that fell away for good still counts, look at it afresh when a kitchen with buttons has one
            int o;
            for (int i = 0; was != null && i < was.Length; i++)
                if (was[i] >= 0 && region[i] >= 0) { if (open.TryGetValue(was[i], out o)) Join(i, o); else open[was[i]] = i; }
            var on = new int[region.Length];
            for (int i = 0; i < on.Length; i++)
                on[i] = region[i] >= 0 ? Find(region[i]) : was != null && was[i] >= 0 && open.TryGetValue(was[i], out o) ? Find(region[o]) : -1;
            return on;
        }

        private readonly Dictionary<int, Vector3> docks = new Dictionary<int, Vector3>();   // cells of the kitchen's where a carrying floor has lain against them, and where its own cell was

        /// <summary>Where each carrying floor lies, by the part that moves.</summary>
        internal Matrix4x4[] Places() { return decks == null ? new Matrix4x4[0] : decks.ConvertAll(d => d.Unit != null ? d.Unit.localToWorldMatrix : Matrix4x4.identity).ToArray(); }

        /// <summary>As Floors, once the carrying floors lie at these places: each meets the kitchen where one has met it from there.</summary>
        // shortcut: two of them that meet each other are taken as apart, join those too when a kitchen's rooms open into one another
        internal int[] Floors(Matrix4x4[] at)
        {
            Regions();
            for (int i = 0; i < regions; i++) root[i] = i;
            for (int k = 0; k < at.Length; k++)
            {
                if (decks[k].Unit == null) continue;
                Matrix4x4 back = decks[k].Unit.localToWorldMatrix * at[k].inverse;   // from where it will lie to where it does now
                foreach (KeyValuePair<int, Vector3> d in docks)
                {
                    Vector3 p = back.MultiplyPoint3x4(d.Value);
                    int own = CellOn(k, p), c = Open(d.Key) ? d.Key : Around(d.Key, Pos(d.Key), null);
                    if (own >= 0) own = Around(own, p, null);   // the nearest open one: its door may be shut where it is now
                    if (own >= 0 && c >= 0) Join(own, c);
                }
            }
            int[] floor = System.Array.ConvertAll(region, r => r < 0 ? -1 : Find(r));
            Suppose(0, -1);
            return floor;
        }

        internal bool Joins(int a, List<int> cells)
        {
            for (int i = 0; i < cells.Count; i++) if (Joins(a, cells[i])) return true;
            return false;
        }

        // --- the steered floors ------------------------------------------------------------------------------------

        internal int DeckCount { get { return decks != null ? decks.Count : 0; } }

        internal string DeckName(int k) { return decks[k].Name; }

        /// <summary>A floor a chef steers, with places to leave it.</summary>
        internal bool Steerable(int k) { return decks[k].Pilot != null && decks[k].Ride != null && decks[k].Poses != null && decks[k].Poses.Count > 0; }

        /// <summary>A chef (any) is at its controls now.</summary>
        internal bool Steering(int k)
        {
            bool on = Steered(decks[k].Pilot);
            if (on) decks[k].SteeredAt = Time.time;
            return on;
        }

        /// <summary>Left alone a while: where it meets the floors around it is known again.</summary>
        internal bool Settled(int k) { return !Steering(k) && Time.time - decks[k].SteeredAt > 2f; }

        /// <summary>This bot's pad drives it now.</summary>
        internal bool SteeredBy(int k, BotPad pad) { return k >= 0 && SteeredBy(decks[k].Pilot, pad); }

        // a floor at its terminal, or a big pot a chef has hold of: the game moves both the same way
        internal static bool Steered(ServerPilotMovement p) { return p != null && SchemeF != null && SchemeF.GetValue(p) != null; }

        internal static bool SteeredBy(ServerPilotMovement p, BotPad pad)
        {
            PlayerControls.ControlSchemeData s = p != null && SchemeF != null ? SchemeF.GetValue(p) as PlayerControls.ControlSchemeData : null;
            return s != null && s.m_moveX == pad.MoveX;
        }

        internal int PoseCount(int k) { return decks[k].Poses.Count; }

        internal Vector3 PoseAt(int k, int p) { return decks[k].Poses[p]; }

        /// <summary>The pose it is at now, or -1.</summary>
        internal int PoseNow(int k)
        {
            if (There(k)) return Beside(k);
            for (int p = 0; p < decks[k].Poses.Count; p++) if (Off(k, decks[k].Poses[p]).magnitude < 0.3f) return p;
            return -1;
        }

        /// <summary>How far (world, flat) the floor still has to go to be at a pose.</summary>
        internal Vector3 Off(int k, Vector3 aim)
        {
            Deck d = decks[k];
            if (d.Ride == null) return Vector3.zero;
            Vector3 e = aim - (d.Ride.position - d.BuildPos);
            e.y = 0f;
            return e;
        }

        /// <summary>The steered floor a terminal drives, or -1.</summary>
        internal int Helm(Terminal t)
        {
            if (decks == null || t == null || t.m_pilotableObject == null) return -1;
            ServerPilotMovement p = t.m_pilotableObject.GetComponent<ServerPilotMovement>();
            for (int k = 0; k < decks.Count; k++) if (p != null && decks[k].Pilot == p) return k;
            return -1;
        }

        /// <summary>A chef here stands where two floors meet.</summary>
        internal bool AtLink(Vector3 p)
        {
            int c = Index(p);
            return linkHead != null && c >= 0 && linkHead[c] >= 0;
        }
    }

    internal static partial class Brain
    {
        private static readonly List<Job> s_stuck = new List<Job>(), s_wait = new List<Job>(), s_doing = new List<Job>();
        private static readonly HashSet<Job> s_solved = new HashSet<Job>();
        private static readonly List<Station> s_bridge = new List<Station>();
        private static readonly List<Station> s_helms = new List<Station>();
        private static readonly List<int> s_helmDeck = new List<int>();
        private static Nav s_helmsOf;
        private static float s_helmSaid;
        private static bool[] s_far;
        private static int s_farAt = -1;

        // a steered floor goes where the work waits for it: the place that joins floors so that a job no bot can do now
        // becomes one some bot can, unless that cuts off a job a bot is on that is worth about as much
        private static void Pilot()
        {
            if (s_helmsOf != Nav) Helms();
            if (s_helms.Count == 0) return;
            if (Time.time > s_quaysAt && s_quaysGen != Kitchen.StationsGen) Quays();
            Meeting();
            Stuck();
            Vector3 jet;
            Job fire = s_jobs.Find(j => j.Act == Act.Spray && j.To == null);
            if (fire != null && Team.Bots.Exists(b => FireAfar(b, fire))) s_stuck.Add(fire);   // to the extinguisher first, then beside what burns
            Passage();
            if (s_stuck.Count == 0) return;   // no work waits for a floor to be elsewhere
            Nav.Regions();
            bool say = Trace && Time.time >= s_helmSaid;
            if (say) s_helmSaid = Time.time + 5f;
            s_now.Clear();
            foreach (Bot b in Team.Bots) s_now[b] = Now(b);
            for (int k = 0; k < Nav.DeckCount; k++)
            {
                if (!Nav.Steerable(k) || !Nav.Settled(k)) continue;   // at the controls, or just left: its links are still forming
                int now = Nav.PoseNow(k), best = -1;
                if (Uneven(k) || Aside(k)) continue;
                float shared = Shared(k, now);
                Nav.Suppose(k, now);   // where it is, as the places are judged: else a link not yet formed sends it to the next tile
                s_wait.Clear();
                foreach (Job j in s_stuck)
                {
                    bool any = false;
                    foreach (Bot b in Team.Bots) if (Does(b, j)) { any = true; break; }
                    if (!any && (!Nav.Slides(k) || Mathf.Max(j.Wait, j.Due) < 3f)) s_wait.Add(j);   // not before that pot is nearly done, there is work here till then. The rest are held up by more than where the floors are
                }
                if (s_wait.Count == 0) continue;
                s_doing.Clear();   // the bots' jobs the floors as they are let them do: a move must not cut them off
                foreach (KeyValuePair<Bot, Job> b in s_now) if (b.Value != null && b.Value.Act != Act.Pilot && Does(b.Key, b.Value)) s_doing.Add(b.Value);
                Relays(k, now);
                if (s_wait.Count == 0) continue;   // every waiting carry goes through the floor's counters
                if (fire != null && Team.Bots.Exists(b => b.Field != null && Nav.LayerOf(b.Field.Start) == k && Kitchen.Held(b.Chef) == fire.Item.Go && b.SprayAt(fire, out jet))) continue;   // it lies beside what burns: not off before that is out
                float bestGain = 0f, bestNeed = 0f, bestLoss = 0f;
                Job bestJob = null;
                List<Thing> hot = s_things.FindAll(v => v.On != null && !v.Ruined && Spoils(v) < 20f && Team.Bots.Exists(b => b.Reach(v.On) < float.MaxValue));   // done, and lifted off from here
                for (int p = 0; p < Nav.PoseCount(k); p++)
                {
                    if (p == now) continue;
                    Nav.Suppose(k, p);
                    float need = 0f, loss = shared;
                    Job needJob = null;
                    float sail = Nav.Sail(k, p) / 4f;
                    foreach (Job j in s_wait)
                        if (Urge(j, sail) > need)
                            foreach (Bot b in Team.Bots) if (Does(b, j)) { need = Urge(j, sail); needJob = j; break; }
                    if (need <= 0f || Unmet(k, p, need)) continue;
                    foreach (KeyValuePair<Bot, Job> b in s_now)
                        if (b.Value != null && b.Value.Prio > loss && s_doing.Contains(b.Value) && !Does(b.Key, b.Value)) loss = b.Value.Prio;
                    foreach (Thing v in hot)   // it would burn before the floor is back, and the fire runs along the shore: it comes off first (Cool), before a dish is served too when even the shortest trip takes longer
                        if (loss < 1000f && Spoils(v) < 2f * sail + 8f && !Team.Bots.Exists(b => b.Field != null && Joined(b.Field.Start, v.On))) loss = Mathf.Max(loss, Spoils(v) < 2f * sail + 4f ? 1000f : 780f);
                    int more = s_wait.FindAll(j => j != needJob && Team.Bots.Exists(b => Does(b, j))).Count;
                    if (need > loss + 100f) loss = Left(k, loss);
                    float gain = need - loss - Nav.Off(k, Nav.PoseAt(k, p)).magnitude + 40f * Mathf.Min(more, Team.Bots.Count - 1);   // of places as good the one with work for more of the crew, then the nearest: it sailed 37 times in 150 s, mostly for one job each
                    if (need > loss + 100f && gain > bestGain) { bestGain = gain; bestNeed = need; bestLoss = loss; best = p; bestJob = needJob; }
                }
                if (say) Plugin.Log.LogInfo("sàn lái " + Nav.DeckName(k) + ": ở chỗ " + now + ", " + s_wait.Count + " việc chờ sàn (" + s_wait[0] + ")"
                    + (best >= 0 ? ", tới chỗ " + best + " được " + Mathf.RoundToInt(bestNeed) + " mất " + Mathf.RoundToInt(bestLoss) : ", không chỗ nào gỡ được"));
                if (best < 0) continue;
                // the driver: one with empty hands that does the waiting job once the floor is there (any other may be
                // left on the wrong side of the floor), the nearest
                Nav.Suppose(k, best);
                Station helm = null;
                Bot by = null;
                bool byDoes = false;
                float soon = float.MaxValue;
                for (int i = 0; i < s_helms.Count; i++)
                {
                    if (s_helmDeck[i] != k) continue;
                    foreach (Bot b in Team.Bots)
                    {
                        float r = b.Reach(s_helms[i]);
                        if (r == float.MaxValue || Kitchen.Held(b.Chef) != null) continue;
                        bool does = Does(b, bestJob);
                        if ((does && !byDoes) || (does == byDoes && r < soon)) { soon = r; helm = s_helms[i]; by = b; byDoes = does; }
                    }
                }
                if (helm == null) continue;   // no bot can get to its controls now
                Vector3 aim = Nav.PoseAt(k, best);
                float drive = Nav.Sail(k, best) / 4f + 1f;   // PilotMovement.MoveSpeed, then taking and leaving the controls
                Add(new Job { Act = Act.Pilot, To = helm, Aim = aim, Only = byDoes ? by : null, Prio = bestNeed - 12f * drive, Why = "lái " + Nav.DeckName(k) + " tới " + aim.ToString("F1") });
            }
            foreach (Thing v in s_things)   // done, and nobody can take it from here to where it goes: off the heat all the same
                if (v.On != null && !v.Ruined && (v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && s_stuck.Exists(j => j.Item != null && j.Item.Go == v.Go) && Late(v)
                    && !s_jobs.Exists(j => j.Item != null && j.Item.Go == v.Go && Doable(j))) Cool(v);
        }

        // what a floor so many seconds away waits for: a pot that burns before a second trip goes before a dish. Two were served first, and the fire took the round
        private static float Urge(Job j, float sail)
        {
            float left = j.Act == Act.Carry && j.Item != null && !j.Item.Ruined ? Spoils(j.Item) : float.MaxValue;
            return left < 9f && left > sail + 2f ? Mathf.Max(j.Prio, 1000f) : j.Prio;
        }

        /// <summary>No bot gets to what burns from where it is, and a steered floor can take this one there with the extinguisher while another steers. Else it is handed over (SendOver).</summary>
        internal static bool FireAfar(Bot by, Job fire)
        {
            Vector3 jet;
            if (s_helmsOf != Nav) Helms();
            if (s_helms.Count == 0 || by.Field == null || Team.Bots.Exists(b => b.SprayAt(fire, out jet)) || !Team.Bots.Exists(b => b != by && s_helms.Exists(h => b.Reach(h) < float.MaxValue))) return false;
            bool can = false;
            Nav.Regions();
            for (int k = 0; k < Nav.DeckCount; k++)
                for (int p = 0; !can && Nav.Steerable(k) && Team.Bots.Exists(b => b != by && s_helms.Exists(h => s_helmDeck[s_helms.IndexOf(h)] == k && b.Reach(h) < float.MaxValue)) && p < Nav.PoseCount(k); p++)   // another steers this very floor: whoever has the extinguisher can't
                {
                    Nav.Suppose(k, p);
                    int at = Nav.Then(by.Field.Start);
                    can = Kitchen.Stations.Exists(s => s.Fire && Joined(at, s));
                }
            Nav.Suppose(0, -1);
            return can;
        }

        // what is fetched on a guess leaves two counters of a steered floor free: with all five full a cooked pot found no place aboard and burnt ashore
        private static bool Scarce(int deck)
        {
            return deck >= 0 && s_helms.Count > 0 && Nav.Steerable(deck) && Kitchen.Stations.FindAll(s => s.Kind == Spot.Counter && s.Deck == deck && s.Free && !s_slots.Contains(s)).Count <= 2;
        }

        // the steered floor the whole crew sails on and never leaves, or -1
        private static int Crew()
        {
            int k = s_helms.Count > 0 && Team.Bots[0].Field != null ? Nav.LayerOf(Team.Bots[0].Field.Start) : -1;
            return k >= 0 && Nav.Afar(k) && Team.Bots.TrueForAll(b => b.Field != null && Nav.LayerOf(b.Field.Start) == k) && Kitchen.Humans.TrueForAll(h => Nav.LayerOf(Nav.NearestOpen(h.transform.position)) == k) ? k : -1;
        }

        private static void Stuck()
        {
            s_stuck.Clear();
            foreach (Job j in s_jobs) if (j.Act != Act.Spray && !Doable(j)) s_stuck.Add(j);
        }

        // a carry that no one place of floor k makes a bot's (one island to the other, the floor's halves walled apart):
        // through a free counter on the floor, a leg on each side; once the item is there the planner plans the rest
        private static void Relays(int k, int now)
        {
            s_solved.Clear();
            for (int p = 0; p < Nav.PoseCount(k); p++)
            {
                if (p == now) continue;
                Nav.Suppose(k, p);
                foreach (Job j in s_wait)
                    if (!s_solved.Contains(j))
                        foreach (Bot b in Team.Bots) if (Does(b, j)) { s_solved.Add(j); break; }
            }
            for (int i = s_wait.Count - 1; i >= 0; i--)
            {
                Job j = s_wait[i];
                if (j.Act != Act.Carry || s_solved.Contains(j) || (j.Prio < 400f && Scarce(k))) continue;
                Vector3 at = j.Item != null ? j.Item.Pos : j.From != null ? j.From.Pos : j.To.Pos;
                s_bridge.Clear();
                foreach (Station c in Kitchen.Stations)
                    if (c.Kind == Spot.Counter && (c.Deck == k || Nav.Slides(k)) && c.Free && !c.Shut && c.Stand.Count > 0 && !s_slots.Contains(c)) s_bridge.Add(c);
                s_bridge.Sort(delegate (Station x, Station y) { return Flat(x.Pos, at).CompareTo(Flat(y.Pos, at)); });
                Station best = null;
                foreach (Station c in s_bridge)   // the nearest that works
                    if (Anywhere(k, now, new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = c, Only = j.Only })
                        && Anywhere(k, now, new Job { Act = Act.Carry, Item = j.Item, From = c, To = j.To })) { best = c; break; }
                if (best == null) continue;
                s_slots.Add(best);
                var leg = new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = best, Prio = j.Prio - 10f, Wait = j.Wait, Why = "qua sàn: " + j.Why };
                Add(leg);
                s_wait.RemoveAt(i);
                Nav.Suppose(k, now);
                bool can = false;
                foreach (Bot b in Team.Bots) if (Does(b, leg)) { can = true; break; }
                if (!can) s_wait.Add(leg);   // its own leg waits for the floor too
            }
        }

        // some bot does it with floor k at one of its places, or where it is now
        private static bool Anywhere(int k, int now, Job j)
        {
            for (int p = -1; p < Nav.PoseCount(k); p++)
            {
                if (p >= 0 && p == now) continue;   // -1 is where it is now
                Nav.Suppose(k, p < 0 ? now : p);
                foreach (Bot b in Team.Bots) if (Does(b, j)) return true;
            }
            return false;
        }

        // the terminals that drive a floor chefs stand on, as stations to walk to (their spots: beside them, on their own floor)
        private static void Helms()
        {
            s_helmsOf = Nav;
            s_quaysAt = Time.time + 1f;   // once it is known what slides by
            s_quaysGen = -1;
            s_quays.Clear();
            s_decks.Clear();
            s_whoAt = 0f;
            s_helms.Clear();
            s_helmDeck.Clear();
            foreach (Terminal t in UnityEngine.Object.FindObjectsOfType<Terminal>())
            {
                int k = Nav.Helm(t);
                if (k < 0) continue;   // it aims a cannon, or drives nothing a chef stands on
                var s = new Station { Kind = Spot.Other, Go = t.gameObject, Target = t.gameObject, Pos = t.transform.position, Deck = Nav.DeckOf(t.transform) };
                Nav.Beside(Footprint(t.gameObject), 0.9f, s.Stand, s.Deck);
                if (Trace) Plugin.Log.LogInfo("bàn lái " + t.name + " ở " + s.Pos.ToString("F1") + " cho " + Nav.DeckName(k) + ": " + s.Stand.Count + " chỗ đứng");
                if (s.Stand.Count == 0) continue;
                s_helms.Add(s);
                s_helmDeck.Add(k);
            }
        }

        // a station no bot reaches now, that one would with a steered floor left at one of its places: its work is
        // planned (and waits for the floor), not left out as out of reach
        private static bool Afar(Station s)
        {
            if (s.Block != null) return Aboard(s);
            if (s_helmsOf != Nav) Helms();
            if (s_helms.Count == 0) return false;
            if (s_farAt != Time.frameCount)
            {
                s_farAt = Time.frameCount;
                s_farOver.Clear();
                Nav.Regions();
                if (s_far == null || s_far.Length < Nav.RegionCount) s_far = new bool[Nav.RegionCount + 16];
                for (int i = 0; i < s_far.Length; i++) s_far[i] = false;
                for (int k = 0; k < Nav.DeckCount; k++)
                {
                    if (!Nav.Steerable(k) || (Nav.Steering(k) && !Nav.Slides(k))) continue;
                    for (int p = 0; p < Nav.PoseCount(k); p++)
                    {
                        Nav.Suppose(k, p);
                        foreach (Bot b in Team.Bots) if (b.Field != null) Nav.MarkJoined(Nav.Then(b.Field.Start), s_far);
                    }
                }
                Nav.Suppose(0, -1);
            }
            for (int i = 0; i < s.Stand.Count; i++)
            {
                int r = Nav.RegionOf(s.Stand[i]);
                if (r >= 0 && r < s_far.Length && s_far[r]) return true;
            }
            bool over;
            if (s_farOver.TryGetValue(s, out over)) return over;
            for (int k = 0; k < Nav.DeckCount && !over; k++)
            {
                if (!Nav.Steerable(k) || (Nav.Steering(k) && !Nav.Slides(k))) continue;   // work under a frame of floor is there again in a moment
                for (int p = 0; p < Nav.PoseCount(k) && !over; p++)
                {
                    if (Quayside(s, k, p).Cells.Count == 0) continue;
                    Nav.Suppose(k, p);
                    over = Team.Bots.Exists(b => b.Field != null && Nav.Joins(Nav.Then(b.Field.Start), Quayside(s, k, p).Cells));
                }
            }
            Nav.Suppose(0, -1);
            return s_farOver[s] = over;
        }

        private static readonly Dictionary<Station, bool> s_farOver = new Dictionary<Station, bool>();   // as of this frame

        // ---- quays no chef can step on: what stands there, or slides past, is used over a steered floor's edge (beach 2-2) ----
        private sealed class Quay
        {
            internal readonly List<int> Cells = new List<int>();   // the floor's cells it is used from
            internal float From = float.MaxValue, Till;            // Time.time: when the station is first beside one; worked out again at
        }

        private static readonly Dictionary<Station, Dictionary<int, Quay>> s_quays = new Dictionary<Station, Dictionary<int, Quay>>();
        private static float s_quaysAt;
        private static int s_quaysGen = -1;

        // a station ashore, with steered floor k left at its pose p
        private static Quay Quayside(Station s, int k, int p)
        {
            Dictionary<int, Quay> at;
            Quay q;
            if (!s_quays.TryGetValue(s, out at)) s_quays[s] = at = new Dictionary<int, Quay>();
            if (at.TryGetValue(k * 1000 + p, out q) && Time.time < q.Till) return q;
            at[k * 1000 + p] = q = s.Deck < 0 && s.Go != null ? Quayside(s, Footprint(s.Go), k, Nav.PoseAt(k, p), p) : new Quay();
            q.Till = Time.time + (s.Stops.Count > 0 ? 1f : 10f);
            return q;
        }

        private static Quay Quayside(Station s, Bounds b, int k, Vector3 t, int pose = -1)
        {
            var q = new Quay();
            if (s.OnGrid) b.Encapsulate(new Bounds(s.Go.transform.position, new Vector3(1.2f, 0f, 1.2f)));   // it fills its tile: a sink's two parts have no solid shape of their own
            Vector3 off = b.center - s.Go.transform.position - Nav.Off(k, t);   // the station comes to the floor instead
            for (int i = 0; i < Mathf.Max(1, s.Stops.Count); i++)
            {
                b.center = (s.Stops.Count > 0 ? s.Stops[i].Pos : s.Go.transform.position) + off;
                Nav.Beside(b, 0.9f, q.Cells, k, 0f, pose);
                if (q.Cells.Count > 0 && q.From == float.MaxValue) q.From = s.Stops.Count > 0 ? s.Stops[i].From : 0f;
            }
            return q;
        }

        private static void Quays()
        {
            s_quaysGen = Kitchen.StationsGen;
            s_quays.Clear();
            Nav.Regions();
            for (int k = 0; k < Nav.DeckCount; k++)
                foreach (Station s in Kitchen.Stations)
                {
                    if (s.Deck >= 0 || Nav.Afloats(k).Count == 0 || (Ferried && s.Kind == Spot.Counter && s.Item == null) || Elsewhere(s) || Berthed(s, k)) continue;   // nobody stands on it as a rule: a bare counter is nothing to lie there for
                    Bounds b = Footprint(s.Go);
                    Vector3 way = s.Stops.Count > 1 ? (s.Stops[1].Pos - s.Stops[0].Pos).normalized : Vector3.zero;   // what slides comes by itself
                    int at = Nav.Afloats(k).FindIndex(t => Mathf.Abs(Vector3.Dot(t, way)) < 0.1f && Quayside(s, b, k, t).Cells.Count > 0);
                    if (at < 0) continue;
                    if (Trace) Plugin.Log.LogInfo("sàn lái " + Nav.DeckName(k) + ": đỗ ở " + Nav.Afloats(k)[at].ToString("F1") + " cho " + s + " trên bờ");
                    Nav.Moor(k, Nav.Afloats(k)[at]);
                    s_farOver.Clear();
                }
        }

        // a bot gets to it without steered floor k, or with it left at one of its poses. The spots it lends where it lies now don't count: the sink a raft lay beside
        // at the start got no pose, and no plate was washed all round (story 5-3)
        private static bool Berthed(Station s, int k)
        {
            if (Team.Bots.Exists(b => b.Field != null && s.Stand.Exists(c => Nav.LayerOf(c) != k && b.Field.Time[c] < float.MaxValue))) return true;
            for (int p = 0; p < Nav.PoseCount(k); p++)
            {
                if (p == Nav.Beside(k)) continue;   // that one moves about
                Nav.Suppose(k, p);
                if (Team.Bots.Exists(b => b.Field != null && Joined(b.Field.Start, s))) return true;
            }
            return false;
        }

        // metres, as Away, and the wait for one that is away: of two crates on carts that take turns, the one here now, not the one nearer as the crow flies;
        // to what slides past all the time, the seconds until a bot can use it
        private static float Soon(Station s, Vector3 near)
        {
            if (s.Stops.Count <= 20) return Away(s.Pos, near) + 12f * Round(s);
            float secs = float.MaxValue;
            foreach (Bot b in Team.Bots) secs = Mathf.Min(secs, b.Reach(s));
            for (int k = 0; k < Nav.DeckCount && s_helms.Count > 0; k++)
                for (int p = 0; Nav.Steerable(k) && p < Nav.PoseCount(k); p++)
                    if (Nav.AtQuay(k, p) && Quayside(s, k, p).Cells.Count > 0) secs = Mathf.Min(secs, Mathf.Max(4.5f, Quayside(s, k, p).From - Time.time));   // the drive, and its spots known again
            return secs < float.MaxValue ? secs * 6f : 500f + Away(s.Pos, near);
        }

        // under the floors the last Nav.Suppose set, or in the layout supposed (Shift.cs): this bot could get to the job's pick-up and to its station
        private static bool Does(Bot b, Job j) { return b.Field != null && Does(b, j, Nav.Then(b.Field.Start)); }

        private static bool Does(Bot b, Job j, int at)
        {
            if ((j.Only != null && j.Only != b) || b.Chef == null) return false;
            if (j.Act == Act.Spray && j.To == null)   // a fire: with the extinguisher in hand beside what burns, before that to where it is
                return Kitchen.Held(b.Chef) == j.Item.Go ? Kitchen.Stations.Exists(s => s.Fire && Joined(at, s)) : j.Item.On != null && Joined(at, j.Item.On);
            if (j.To == null) return false;
            if (j.Act == Act.Carry && (j.Item == null || Kitchen.Held(b.Chef) != j.Item.Go))
            {
                Station from = j.From != null ? j.From : j.Item != null ? j.Item.On : null;
                if (from != null) { if (!Joined(at, from)) return false; }
                else if (j.Item == null || !j.Item.Loose || !Joined(at, Nav.Index(j.Item.Pos))) return false;
            }
            return Joined(at, j.To);
        }

        private static bool Joined(int a, Station s)
        {
            if (s_supposed != null) return s_supposed.Joins(a, s);
            foreach (int c in s.Stand) if (Nav.Joins(a, c) && !Nav.Goes(s, c)) return true;   // the spots the floor lends it where it lies now go off with it
            return (Nav.SupP >= 0 && (Nav.SupOff || Nav.AtQuay(Nav.SupK, Nav.SupP)) && Nav.Joins(a, Quayside(s, Nav.SupK, Nav.SupP).Cells))   // where it lies now its spots are known (Across)
                || (Nav.SupMOff && Nav.Joins(a, Quayside(s, Nav.SupM, Nav.Beside(Nav.SupM)).Cells));
        }

        private static bool Joined(int a, int c)
        {
            return s_supposed == null ? Nav.Joins(a, c) : a >= 0 && c >= 0 && s_supposed.Floor[a] >= 0 && s_supposed.Floor[a] == s_supposed.Floor[c];
        }

        /// <summary>A big pot whose burner is out is pushed to a lit one: of two pots each takes the one the other is farther from.</summary>
        private static void Shove(Station s, float prio, string why)
        {
            ServerPilotMovement pot = Kitchen.Pusher(s);
            if (pot == null || Nav.Steered(pot)) return;
            Vector3 at = pot.transform.position;
            CookingRegion to = null;
            float best = float.MaxValue;
            foreach (CookingRegion f in Kitchen.Burners)
            {
                if (f.m_StationType != s.Pot.GetRequiredStationType()) continue;
                Vector3 goal = f.transform.position;
                if (Flat(goal, at) < 0.6f) return;   // it stands there already
                float other = float.MaxValue;
                foreach (Station o in Kitchen.Stations) if (o != s && o.Pot != null) other = Mathf.Min(other, Flat(goal, o.Go.transform.position));
                float score = Flat(goal, at) - (other < float.MaxValue ? other : 0f);
                if (other < 1.8f || score >= best || !s.Stand.Exists(c => Lane(c, goal - at))) continue;   // a pot stands there, or a chef can't go along beside it
                best = score;
                to = f;
            }
            if (to != null) Add(new Job { Act = Act.Pilot, To = s, Aim = to.transform.position, Prio = prio, Why = "đẩy nồi " + why });
        }

        /// <summary>A chef that has hold of a big pot from this cell goes that way with it, beside it, on open floor.</summary>
        internal static bool Lane(int c, Vector3 way)
        {
            way.y = 0f;
            return Nav.Clear(Nav.Pos(c), Nav.Pos(c) + way);
        }
    }

    internal sealed partial class Bot
    {
        private ServerPilotMovement pushed;   // the big pot it goes to push or has hold of; null: a floor's controls
        private Block hauled;                 // or the block of stations whose controls they are
        private bool driving, leaving;
        internal bool Steers { get { return driving; } }
        private int driveDeck;
        private float driveAt, driveBest, driveBestAt, helmWait = -1f;

        /// <summary>Walk to the terminal, and with empty hands (the game's rule) take the floor's controls.</summary>
        private void Pilot()
        {
            Station s = Job.To;
            Terminal t = s.Go != null ? s.Go.GetComponent<Terminal>() : null;
            int k = t != null ? Nav.Helm(t) : -1;
            pushed = Kitchen.Pusher(s);
            hauled = Brain.BlockAt(s);
            if (pushed != null)
            {
                if (Kitchen.Held(Chef) != null || Nav.Steered(pushed) || Flat(Job.Aim, pushed.transform.position) < 0.6f) { Done(); return; }
                foreach (int c in s.Stand) if (!Brain.Lane(c, Job.Aim - pushed.transform.position)) badStand[c] = Time.time + 1f;
            }
            else if (hauled != null) { if (Kitchen.Held(Chef) != null || Nav.Steered(hauled.Pilot) || hauled.LiesAt(Job.Aim)) { Done(); return; } }
            else if (k < 0 || Kitchen.Held(Chef) != null || Nav.Steering(k) || Nav.Off(k, Job.Aim).magnitude < 0.3f) { Done(); return; }
            if (pushed == null && Reach(s) < 1.5f) Calls(k);   // off what goes under: they come while it walks there
            if (!Approach(s, s.Go, s.Go.transform.position, true)) { helmWait = -1f; return; }
            Pad.Steer(Vector3.zero);
            ServerInteractable si = s.Go.GetComponentInParent<ServerInteractable>();
            if (si == null || !si.CanInteract(Chef.gameObject) || (pushed == null && (Calls(k) || Crossing()))   // the game says not now, or a chef is over the floor's edge, or where it goes under
                || (hauled != null && Team.Bots.Exists(b => (b.letGo && b.toss != null && b.toss.Land != null && b.toss.Land.Block == hauled) || b.flights.Exists(f => f.Land != null && f.Land.Block == hauled))))   // or a throw to the block is in the air: it fell 3 m off its board
            {
                if (helmWait < 0f) helmWait = Time.time;
                else if (Time.time - helmWait > 3f) { Brain.Ban(Job, this, 5f); Done(); }
                return;
            }
            helmWait = -1f;
            if (hauled != null && !hauled.SetOff(Job.Aim)) { Done(); return; }
            // the pick-up button works it only where the terminal says so, and only when it would not take an item in reach instead
            ClientInteractable ci = Chef.CurrentInteractionObjects.m_interactable;
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (pushed == null && ci != null && ci.UsePlacementButton && (scanned == null || !Kitchen.WouldPickUp(Chef, scanned))) Pad.Pickup.Tap();
            else Pad.Use.Tap();
            driving = true;
            leaving = false;
            driveDeck = k;
            driveAt = driveBestAt = Time.time;
            driveBest = float.MaxValue;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": cầm lái " + (pushed != null ? "nồi to" : hauled != null ? "khối" : Nav.DeckName(k)) + " tới " + Job.Aim.ToString("F1"));
        }

        // at the controls: the stick drives the floor; at the place let go (the game snaps it to the tile) and press to leave
        private void Drive()
        {
            if (pushed != null || hauled != null ? !Nav.SteeredBy(pushed ?? hauled.Pilot, Pad) : !Nav.SteeredBy(driveDeck, Pad))
            {
                if (!leaving && Time.time - driveAt < 0.7f) return;   // the press is on its way to the terminal
                driving = false;
                Pad.ReleaseAll();
                if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + (leaving ? ": rời bàn lái" : ": không cầm được lái") + " ở " + Chef.transform.position.ToString("F1"));
                if (leaving || Job == null) Done(); else Fail();   // the press missed, or a dash knocked it off the controls
                return;
            }
            if (leaving)
            {
                if (Time.time - driveAt > 0.5f) { Pad.Pickup.Tap(); driveAt = Time.time; }   // the last press went unseen
                return;
            }
            if (pushed == null && Time.time - driveAt < 0.5f && Crossing()) { driveBestAt = Time.time; return; }   // sent aboard in the same moment the controls were taken: it went off from under his foot
            float left = 0f, near = pushed != null ? 0.4f : hauled != null ? 0.3f : 0.15f;   // a pot stops short of a counter behind its place; let go, the game pulls it on to its tile
            Vector3 e = Vector3.zero;
            if (Job != null && hauled != null) left = hauled.Way(out e);
            else if (Job != null) e = pushed != null ? Job.Aim - pushed.transform.position : Nav.Course(driveDeck, Job.Aim, out left);
            e.y = 0f;
            if (pushed != null) left = e.magnitude;
            bool met = pushed == null && hauled == null && Nav.Mate(driveDeck) >= 0, other = met && Nav.Steering(Nav.Mate(driveDeck));   // another floor on the water, which is about to get out of the way
            if (met) near = 0.3f;   // let go within 8 cm of its tile, the game keeps the row ahead of it taken till it is driven again: the other one lay before an empty row for 14 s
            if (left < driveBest - 0.1f || (other && e == Vector3.zero && Time.time - driveAt < 10f)) { driveBest = left; driveBestAt = Time.time; }
            if (pushed != null && Job != null) MakeRoom(Job.To.Pos, Job.To.Pos + e);
            if (left > near && Time.time - driveBestAt < (pushed != null || hauled != null || other ? 3f : 1f))
            {
                Pad.MoveX.Amount = e.normalized.x;   // the floor reads the raw stick: x, and z as minus its y
                Pad.MoveY.Amount = -e.normalized.z;
                return;
            }
            if (left > near && Job != null) Brain.Ban(Job, this, met ? 2f : 10f);   // held up short of the place: not again for a while
            Pad.MoveX.Amount = 0f;
            Pad.MoveY.Amount = 0f;
            leaving = true;
            driveAt = Time.time;
            Pad.Pickup.Tap();
        }

        // bots that work where the pot goes step aside; where a throw goes only those that have nothing to do for a second (idle): one stood there for 23 s, and each throw past it was given up
        private void MakeRoom(Vector3 from, Vector3 to, bool idle = false)
        {
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null || !OnLine(b.Chef.transform.position, from, to, 1.6f) || (idle && b.Job != null && b.Idle(b.Job) <= 1f)) continue;
                if (Time.time >= b.shooUntil) b.parkAt = 0f;
                b.shooFrom = from;
                b.shooTo = to;
                b.shooUntil = Time.time + 0.5f;
            }
        }

        // another chef walking on a cell where two floors meet, or there in 0.3 s: it may be half over the edge
        private bool Crossing()
        {
            foreach (PlayerControls h in Kitchen.Humans) if (Stepping(h)) return true;
            foreach (Bot b in Team.Bots) if (b != this && b.Chef != null && Stepping(b.Chef)) return true;
            return false;
        }

        private static bool Stepping(PlayerControls c)
        {
            Rigidbody rb = c.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic || rb.velocity.sqrMagnitude < 0.25f) return false;
            for (float s = 0f; s < 0.35f; s += 0.06f) if (Nav.AtLink(c.transform.position + rb.velocity * s)) return true;
            return false;
        }
    }
}
