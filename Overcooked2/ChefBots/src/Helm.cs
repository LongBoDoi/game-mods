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
                    d = new Deck { Ride = box.transform, Unit = unit, Name = unit.name, Pilot = pilot, BuildPos = box.transform.position };
                    byPilot[f.Target] = d;
                }
                foreach (Collider c in box.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && (floors & (1 << c.gameObject.layer)) != 0) d.Floors.Add(c);
            }
            foreach (Deck d in byPilot.Values) if (d.Floors.Count > 0) found.Add(d);
        }

        // where it can stop: on the kitchen's tile steps from where it started (the game snaps it to them), over
        // nothing but water or void, reached a step at a time from there; kept where its edge then meets an open cell
        // shortcut: only the kitchen's floor counts as a place to meet, not another steered floor, until a level needs two to dock
        private void Poses(Deck d)
        {
            d.Poses = new List<Vector3>();
            d.Meets = new List<int[]>();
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
                if (key != Pack(0, 0) && !Afloat(d, body, t)) continue;
                meet.Clear();
                foreach (int r in d.Rim)
                {
                    int b = r >> 2, dir = r & 3;
                    if (!Walkable(b)) continue;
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
                for (int n = 0; n < 4 && seen.Count < MaxPoses; n++)
                {
                    int next = Pack(ti + DX[n], tj + DZ[n]);
                    if (seen.Add(next)) todo.Enqueue(next);
                }
            }
            if (Brain.Trace) Plugin.Log.LogInfo("sàn lái " + d.Name + ": " + d.Poses.Count + " chỗ cập (lệch × chỗ nối):" + said);
        }

        private static int Pack(int i, int j) { return (i + 128) * 256 + j + 128; }

        private bool Walkable(int c) { return (Flags[c] & Walk) != 0 && (Flags[c] & (Deadly | Portal)) == 0; }

        // a piece's cell where it stood at the start
        private Vector3 Built(Deck d, int c) { return d.O + (d.U0 + c % W) * d.CU + (d.V0 + c / W - d.Row0) * d.CV; }

        // moved by t, all of it is over the kitchen's water or void (no floor, counter or wall of the kitchen's in the way)
        private bool Afloat(Deck d, List<int> body, Vector3 t)
        {
            for (int i = 0; i < body.Count; i++)
            {
                int w = WorldIndex(Built(d, body[i]) + t);
                if (w < 0 || (Flags[w] & Deadly) == 0) return false;
            }
            return true;
        }

        // --- what joins what ------------------------------------------------------------------------------------

        private int[] region, root;
        private int regions;
        private float regionsAt = -9f;
        private readonly List<int> spread = new List<int>();

        /// <summary>Labels the open cells each floor's own walking joins (no links), at most twice a second.</summary>
        internal void Regions()
        {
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
                        if (d >= 4 && (Cost[z0 * W + nx] < 0f || Cost[nz * W + x0] < 0f || Drop(cur, z0 * W + nx) || Drop(cur, nz * W + x0))) continue;
                        region[n] = regions;
                        spread.Add(n);
                    }
                }
                regions++;
            }
            if (root == null || root.Length < regions) root = new int[regions + 16];
        }

        /// <summary>The floors joined as they would be with steered floor k left at its pose p (the other links as they
        /// are now); p &lt; 0: as they are now.</summary>
        internal void Suppose(int k, int p)
        {
            for (int i = 0; i < regions; i++) root[i] = i;
            for (int i = 0; i < linked.Count; i++)
            {
                int a = linked[i];
                if (p >= 0 && LayerOf(a) == k) continue;
                for (int l = linkHead[a]; l >= 0; l = linkNext[l]) if (p < 0 || LayerOf(linkTo[l]) != k) Join(a, linkTo[l]);
            }
            if (p < 0) return;
            int[] m = decks[k].Meets[p];
            for (int i = 0; i + 1 < m.Length; i += 2) if (Open(m[i]) && Open(m[i + 1])) Join(m[i], m[i + 1]);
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
            bool on = decks[k].Pilot != null && SchemeF != null && SchemeF.GetValue(decks[k].Pilot) != null;
            if (on) decks[k].SteeredAt = Time.time;
            return on;
        }

        /// <summary>Left alone a while: where it meets the floors around it is known again.</summary>
        internal bool Settled(int k) { return !Steering(k) && Time.time - decks[k].SteeredAt > 2f; }

        /// <summary>This bot's pad drives it now.</summary>
        internal bool SteeredBy(int k, BotPad pad)
        {
            PlayerControls.ControlSchemeData s = decks[k].Pilot != null && SchemeF != null ? SchemeF.GetValue(decks[k].Pilot) as PlayerControls.ControlSchemeData : null;
            return s != null && s.m_moveX == pad.MoveX;
        }

        internal int PoseCount(int k) { return decks[k].Poses.Count; }

        internal Vector3 PoseAt(int k, int p) { return decks[k].Poses[p]; }

        /// <summary>The pose it is at now, or -1.</summary>
        internal int PoseNow(int k)
        {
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
            s_stuck.Clear();
            foreach (Job j in s_jobs)
            {
                if (j.Act == Act.Spray) continue;
                bool can = false;
                foreach (Bot b in Team.Bots) if (b.Cost(j) < float.MaxValue) { can = true; break; }
                if (!can) s_stuck.Add(j);
            }
            if (s_stuck.Count == 0) return;   // no work waits for a floor to be elsewhere
            Nav.Regions();
            bool say = Trace && Time.time >= s_helmSaid;
            if (say) s_helmSaid = Time.time + 5f;
            for (int k = 0; k < Nav.DeckCount; k++)
            {
                if (!Nav.Steerable(k) || !Nav.Settled(k)) continue;   // at the controls, or just left: its links are still forming
                int now = Nav.PoseNow(k), best = -1;
                Nav.Suppose(k, now);   // where it is, as the places are judged: else a link not yet formed sends it to the next tile
                s_wait.Clear();
                foreach (Job j in s_stuck)
                {
                    bool any = false;
                    foreach (Bot b in Team.Bots) if (Does(b, j)) { any = true; break; }
                    if (!any) s_wait.Add(j);   // the rest are held up by more than where the floors are
                }
                if (s_wait.Count == 0) continue;
                s_doing.Clear();   // the bots' jobs the floors as they are let them do: a move must not cut them off
                foreach (Bot b in Team.Bots) if (b.Job != null && b.Job.Act != Act.Pilot && Does(b, b.Job)) s_doing.Add(b.Job);
                Relays(k, now);
                if (s_wait.Count == 0) continue;   // every waiting carry goes through the floor's counters
                float bestGain = 0f, bestNeed = 0f, bestLoss = 0f;
                Job bestJob = null;
                for (int p = 0; p < Nav.PoseCount(k); p++)
                {
                    if (p == now) continue;
                    Nav.Suppose(k, p);
                    float need = 0f, loss = 0f;
                    Job needJob = null;
                    foreach (Job j in s_wait)
                        if (j.Prio > need)
                            foreach (Bot b in Team.Bots) if (Does(b, j)) { need = j.Prio; needJob = j; break; }
                    if (need <= 0f) continue;
                    foreach (Bot b in Team.Bots)
                        if (b.Job != null && b.Job.Prio > loss && s_doing.Contains(b.Job) && !Does(b, b.Job)) loss = b.Job.Prio;
                    float gain = need - loss - Nav.Off(k, Nav.PoseAt(k, p)).magnitude;   // of places as good, the nearest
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
                float drive = Nav.Off(k, aim).magnitude / 4f + 1f;   // PilotMovement.MoveSpeed, then taking and leaving the controls
                Add(new Job { Act = Act.Pilot, To = helm, Aim = aim, Only = byDoes ? by : null, Prio = bestNeed - 12f * drive, Why = "lái " + Nav.DeckName(k) + " tới " + aim.ToString("F1") });
            }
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
                if (j.Act != Act.Carry || s_solved.Contains(j)) continue;
                Vector3 at = j.Item != null ? j.Item.Pos : j.From != null ? j.From.Pos : j.To.Pos;
                s_bridge.Clear();
                foreach (Station c in Kitchen.Stations)
                    if (c.Kind == Spot.Counter && c.Deck == k && c.Free && !c.Shut && c.Stand.Count > 0 && !s_slots.Contains(c)) s_bridge.Add(c);
                s_bridge.Sort(delegate (Station x, Station y) { return Flat(x.Pos, at).CompareTo(Flat(y.Pos, at)); });
                Station best = null;
                foreach (Station c in s_bridge)   // the nearest that works
                    if (Anywhere(k, now, new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = c, Only = j.Only })
                        && Anywhere(k, now, new Job { Act = Act.Carry, Item = j.Item, From = c, To = j.To })) { best = c; break; }
                if (best == null) continue;
                s_slots.Add(best);
                var leg = new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = best, Prio = j.Prio - 10f, Why = "qua sàn: " + j.Why };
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
            if (s_helmsOf != Nav) Helms();
            if (s_helms.Count == 0 || s.Stand.Count == 0) return false;
            if (s_farAt != Time.frameCount)
            {
                s_farAt = Time.frameCount;
                Nav.Regions();
                if (s_far == null || s_far.Length < Nav.RegionCount) s_far = new bool[Nav.RegionCount + 16];
                for (int i = 0; i < s_far.Length; i++) s_far[i] = false;
                for (int k = 0; k < Nav.DeckCount; k++)
                {
                    if (!Nav.Steerable(k) || Nav.Steering(k)) continue;
                    for (int p = 0; p < Nav.PoseCount(k); p++)
                    {
                        Nav.Suppose(k, p);
                        foreach (Bot b in Team.Bots) if (b.Field != null) Nav.MarkJoined(b.Field.Start, s_far);
                    }
                }
            }
            for (int i = 0; i < s.Stand.Count; i++)
            {
                int r = Nav.RegionOf(s.Stand[i]);
                if (r >= 0 && r < s_far.Length && s_far[r]) return true;
            }
            return false;
        }

        // under the floors the last Nav.Suppose set: this bot could get to the job's pick-up and to its station
        private static bool Does(Bot b, Job j)
        {
            if ((j.Only != null && j.Only != b) || b.Field == null || b.Chef == null || j.To == null) return false;
            int at = b.Field.Start;
            if (j.Act == Act.Carry && (j.Item == null || Kitchen.Held(b.Chef) != j.Item.Go))
            {
                Station from = j.From != null ? j.From : j.Item != null ? j.Item.On : null;
                if (from != null) { if (!Nav.Joins(at, from.Stand)) return false; }
                else if (j.Item == null || !j.Item.Loose || !Nav.Joins(at, Nav.Index(j.Item.Pos))) return false;
            }
            return Nav.Joins(at, j.To.Stand);
        }
    }

    internal sealed partial class Bot
    {
        private bool driving, leaving;
        private int driveDeck;
        private float driveAt, driveBest, driveBestAt, helmWait = -1f;

        /// <summary>Walk to the terminal, and with empty hands (the game's rule) take the floor's controls.</summary>
        private void Pilot()
        {
            Station s = Job.To;
            Terminal t = s.Go != null ? s.Go.GetComponent<Terminal>() : null;
            int k = t != null ? Nav.Helm(t) : -1;
            if (k < 0 || Kitchen.Held(Chef) != null || Nav.Steering(k) || Nav.Off(k, Job.Aim).magnitude < 0.3f) { Done(); return; }
            if (!Approach(s, s.Go, s.Go.transform.position, true)) { helmWait = -1f; return; }
            Pad.Steer(Vector3.zero);
            ServerInteractable si = s.Go.GetComponent<ServerInteractable>();
            if (si == null || !si.CanInteract(Chef.gameObject) || Crossing())   // the game says not now, or a chef is over the floor's edge
            {
                if (helmWait < 0f) helmWait = Time.time;
                else if (Time.time - helmWait > 3f) { Brain.Ban(Job, this, 5f); Done(); }
                return;
            }
            helmWait = -1f;
            // the pick-up button works it only where the terminal says so, and only when it would not take an item in reach instead
            ClientInteractable ci = Chef.CurrentInteractionObjects.m_interactable;
            GameObject scanned = Chef.CurrentInteractionObjects.m_TheOriginalHandlePickup;
            if (ci != null && ci.UsePlacementButton && (scanned == null || !Kitchen.WouldPickUp(Chef, scanned))) Pad.Pickup.Tap();
            else Pad.Use.Tap();
            driving = true;
            leaving = false;
            driveDeck = k;
            driveAt = driveBestAt = Time.time;
            driveBest = float.MaxValue;
            if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": cầm lái " + Nav.DeckName(k) + " tới " + Job.Aim.ToString("F1"));
        }

        // at the controls: the stick drives the floor; at the place let go (the game snaps it to the tile) and press to leave
        private void Drive()
        {
            if (!Nav.SteeredBy(driveDeck, Pad))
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
            Vector3 e = Job != null ? Nav.Off(driveDeck, Job.Aim) : Vector3.zero;
            float left = e.magnitude;
            if (left < driveBest - 0.1f) { driveBest = left; driveBestAt = Time.time; }
            if (left > 0.15f && Time.time - driveBestAt < 1f)
            {
                Pad.MoveX.Amount = e.x / left;   // the floor reads the raw stick: x, and z as minus its y
                Pad.MoveY.Amount = -e.z / left;
                return;
            }
            if (left > 0.15f && Job != null) Brain.Ban(Job, this, 10f);   // held up short of the place: not again for a while
            Pad.MoveX.Amount = 0f;
            Pad.MoveY.Amount = 0f;
            leaving = true;
            driveAt = Time.time;
            Pad.Pickup.Tap();
        }

        // another chef walking on a cell where two floors meet: it may be half over the edge
        private bool Crossing()
        {
            foreach (PlayerControls h in Kitchen.Humans) if (Stepping(h)) return true;
            foreach (Bot b in Team.Bots) if (b != this && b.Chef != null && Stepping(b.Chef)) return true;
            return false;
        }

        private static bool Stepping(PlayerControls c)
        {
            Rigidbody rb = c.GetComponent<Rigidbody>();
            return rb != null && !rb.isKinematic && rb.velocity.sqrMagnitude > 0.25f && Nav.AtLink(c.transform.position);
        }
    }
}
