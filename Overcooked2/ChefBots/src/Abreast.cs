using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Two steered floors with their controls aboard, each with its own part of the shore (two rafts in a flooded kitchen): what one crew makes is of use only to the other, so now and then
    /// they lie side by side and it is carried across. Each floor has one more place for that, the last of Helm.cs' places to be made, which stands for both of them being there.
    /// </summary>
    internal sealed partial class Nav
    {
        private sealed class Side { internal int I, J; internal int[] Meet; }   // the first floor lies so many tiles off the second one's place, counted from where each started, and the cells that meet then
        private struct Pick { internal Side By; internal int A, B; internal float Far; }

        private readonly List<Side> sides = new List<Side>();
        private readonly int[] pair = { -1, -1 };
        private readonly Bounds[] box = new Bounds[2];   // where each one started, what the game keeps other floors out of
        private long metAt = -1;                         // where the two lay when the place to meet was last looked for
        private int lead = -1;                           // the one that goes there first: the other keeps out of its way
        private readonly int[] bound = new int[2];       // the tile each was last driven to
        private readonly float[] boundAt = { -9f, -9f }; // and when

        // after the places of each floor are known (Rims): how the two can lie beside each other
        // shortcut: two floors that both have their controls aboard, pair them up when a kitchen has three
        private void Sides()
        {
            var own = new List<int>();
            foreach (Terminal t in Object.FindObjectsOfType<Terminal>()) { int k = Helm(t); if (k >= 0 && DeckOf(t.transform) == k && decks[k].Slide == null && !own.Contains(k)) own.Add(k); }
            if (own.Count != 2) return;
            Deck a = decks[own[0]], b = decks[own[1]];
            for (int n = 0; n < 2; n++)
            {
                box[n] = decks[own[n]].Pilot.GetComponentInChildren<Collider>().bounds;
                box[n].center -= Adrift(own[n]);
            }
            for (int i = -20; i <= 20; i++)
                for (int j = -20; j <= 20; j++)
                {
                    Vector3 off = Lane(Pack(i, j));
                    off.y = 0f;
                    float apart = Water(0, off, Vector3.zero);
                    if (apart < -0.1f || apart > 0.3f) continue;   // one over the other, or water between them
                    var meet = new List<int>();
                    foreach (int r in a.Rim)
                    {
                        int c = r >> 2, dir = r & 3;
                        if (!Walkable(c)) continue;
                        Vector3 w = dir == 0 ? a.CU : dir == 1 ? -a.CU : dir == 2 ? a.CV : -a.CV;
                        w.y = 0f;
                        int o = CellOn(own[1], b.ToWorld.MultiplyPoint3x4(Built(a, c) + off + w.normalized * Cell));
                        if (o < 0 || !Walkable(o) || Mathf.Abs(floorY[o] - floorY[c]) > 0.45f) continue;
                        meet.Add(c);
                        meet.Add(o);
                    }
                    if (meet.Count >= 6) sides.Add(new Side { I = i, J = j, Meet = meet.ToArray() });   // a chef's width of it
                }
            if (sides.Count == 0) return;
            pair[0] = own[0];
            pair[1] = own[1];
            if (Brain.Trace) Plugin.Log.LogInfo("hai sàn lái cập nhau được: " + sides.Count + " cách (lệch ô × chỗ nối): " + string.Join(" ", sides.ConvertAll(s => s.I + "," + s.J + "×" + s.Meet.Length / 2).ToArray()));
        }

        // how far floor k is from where it started
        private Vector3 Adrift(int k) { return decks[k].Ride.position - decks[k].BuildPos; }

        // metres of water between the two, the first or second one so far from its start and the other one there; below zero one is over the other
        private float Water(int n, Vector3 at, Vector3 other)
        {
            Vector3 gap = box[n].center + at - box[1 - n].center - other;
            return Mathf.Max(Mathf.Abs(gap.x) - box[0].extents.x - box[1].extents.x, Mathf.Abs(gap.z) - box[0].extents.z - box[1].extents.z);
        }

        /// <summary>The place of steered floor k that stands for both floors side by side, or -1.</summary>
        internal int Beside(int k) { return k >= 0 && (k == pair[0] || k == pair[1]) ? decks[k].Beside : -1; }

        /// <summary>The floor this one meets there.</summary>
        internal int Mate(int k) { return k == pair[0] ? pair[1] : k == pair[1] ? pair[0] : -1; }

        /// <summary>It lies there.</summary>
        internal bool There(int k) { return Beside(k) >= 0 && Off(k, decks[k].Poses[Beside(k)]).magnitude < 0.3f; }

        /// <summary>It is being driven, and not to there.</summary>
        internal bool Leaves(int k) { return Steering(k) && bound[k == pair[0] ? 0 : 1] != Tile(decks[k].Poses[Beside(k)]); }

        /// <summary>Metres to drive to a place: of both floors the longer way.</summary>
        internal float Sail(int k, int p)
        {
            float own = Off(k, decks[k].Poses[p]).magnitude;
            return p == Beside(k) ? Mathf.Max(own, Off(Mate(k), decks[Mate(k)].Poses[Beside(Mate(k))]).magnitude) : own;
        }

        /// <summary>Where both get to soonest from where they lie, looked for while neither is under way or there. True when that is another place than before.</summary>
        internal bool Meeting()
        {
            if (sides.Count == 0 || Steering(pair[0]) || Steering(pair[1]) || There(pair[0]) || There(pair[1])) return false;
            Deck a = decks[pair[0]], b = decks[pair[1]];
            Vector3 liesA = Adrift(pair[0]), liesB = Adrift(pair[1]);
            bool crewA = Crew(pair[0]) > 0, crewB = Crew(pair[1]) > 0;
            int hereA = Tile(liesA), hereB = Tile(liesB);
            long key = ((long)hereA << 20) + (hereB << 2) + (crewA ? 2 : 0) + (crewB ? 1 : 0);
            if (key == metAt) return false;
            metAt = key;
            var places = new List<Pick>();
            foreach (Side s in sides)
                foreach (int to in b.Lanes)
                {
                    int of = to + s.I * 256 + s.J;
                    if (a.Lanes.Contains(of) && (crewA || of == hereA) && (crewB || to == hereB)) places.Add(new Pick { By = s, A = of, B = to, Far = Far(s, Tiles(hereA, of), Tiles(hereB, to)) });   // else nobody there to bring it
                }
            places.Sort((x, y) => x.Far.CompareTo(y.Far));
            Dictionary<int, int> wayA = Ways(0, hereA, liesB), wayB = Ways(1, hereB, liesA);
            Pick best = new Pick { Far = float.MaxValue };
            foreach (Pick p in places)   // one goes first, past where the other lies now, and that one then past it: with no eye to that they swapped sides, and lay nose to nose for good
            {
                if (p.Far >= best.Far) break;
                bool first = wayA.ContainsKey(p.A) && Ways(1, hereB, Lane(p.A)).ContainsKey(p.B), second = wayB.ContainsKey(p.B) && Ways(0, hereA, Lane(p.B)).ContainsKey(p.A);
                float far = p.Far + (first && second ? 0f : 3f);   // one waits for the other to be past
                if ((!first && !second) || far >= best.Far) continue;
                best = p;
                best.Far = far;
                lead = first && (!second || Tiles(hereA, p.A) > Tiles(hereB, p.B)) ? pair[0] : pair[1];
            }
            if (best.By == null) return false;
            Vector3 atA = Lane(best.A), atB = Lane(best.B);
            if (a.Beside >= 0 && (a.Poses[a.Beside] - atA).sqrMagnitude < 0.01f && (b.Poses[b.Beside] - atB).sqrMagnitude < 0.01f) return false;
            int[] meet = best.By.Meet;
            Put(a, atA, meet);
            var back = (int[])meet.Clone();
            for (int i = 0; i + 1 < back.Length; i += 2) { back[i] = meet[i + 1]; back[i + 1] = meet[i]; }
            Put(b, atB, back);
            if (Brain.Trace) Plugin.Log.LogInfo("hai sàn lái hẹn cập nhau: " + a.Name + " ở " + atA.ToString("F1") + ", " + b.Name + " ở " + atB.ToString("F1") + ", " + meet.Length / 2 + " chỗ nối, " + DeckName(lead) + " đi trước");
            return true;
        }

        // the one place more of a floor, there or somewhere else than last time
        private static void Put(Deck d, Vector3 at, int[] meet)
        {
            if (d.Beside < 0) { d.Beside = d.Poses.Count; d.Poses.Add(at); d.Meets.Add(meet); return; }
            d.Poses[d.Beside] = at;
            d.Meets[d.Beside] = meet;
        }

        /// <summary>How many chefs stand on floor k.</summary>
        internal int Crew(int k) { return Team.Bots.FindAll(b => b.Field != null && LayerOf(b.Field.Start) == k).Count + Kitchen.Humans.FindAll(h => LayerOf(NearestOpen(h.transform.position)) == k).Count; }

        private static int Tiles(int from, int to) { return Mathf.Abs(from / 256 - to / 256) + Mathf.Abs(from % 256 - to % 256); }

        // the longer way counts most; two chefs pass each other where more of the edges meets
        private static float Far(Side s, int da, int db) { return Mathf.Max(da, db) + 0.25f * Mathf.Min(da, db) - 0.15f * Mathf.Min(s.Meet.Length / 2, 6); }

        // tiles to drive for the first or second floor to all it gets to from one, with the other one lying there. Beside that one it ends, and doesn't go along its side: two hulls that touch hold each other fast
        private Dictionary<int, int> Ways(int n, int from, Vector3 other, Dictionary<int, int> back = null, float least = 0.6f)
        {
            var far = new Dictionary<int, int> { { from, 0 } };
            var todo = new Queue<int>();
            todo.Enqueue(from);
            while (todo.Count > 0)
            {
                int cur = todo.Dequeue();
                if (cur != from && Water(n, Lane(cur), other) < least) continue;
                for (int i = 0; i < 4; i++)
                {
                    int next = cur + DX[i] * 256 + DZ[i];
                    if (far.ContainsKey(next) || !decks[pair[n]].Lanes.Contains(next) || Water(n, Lane(next), other) < -0.3f) continue;
                    far[next] = far[cur] + 1;
                    if (back != null) back[next] = cur;
                    todo.Enqueue(next);
                }
            }
            return far;
        }

        /// <summary>The nearest place of floor k from which it no longer shuts the way of the other one, held up by it a moment ago; -1: it isn't, or there is none.</summary>
        internal int Aside(int k)
        {
            int o = Mate(k), n = k == pair[0] ? 0 : 1, best = -1;
            if (o < 0 || Time.time - boundAt[1 - n] > 6f || Steering(o) || Steering(k)) return -1;
            int there = Tile(Adrift(o)), goes = bound[1 - n];
            if (there == goes || Ways(1 - n, there, Adrift(k)).ContainsKey(goes)) return -1;
            Dictionary<int, int> own = Ways(n, Tile(Adrift(k)), Adrift(o));
            for (int p = 0; p < decks[k].Poses.Count; p++)
            {
                int at = Tile(decks[k].Poses[p]);
                if (p != decks[k].Beside && own.ContainsKey(at) && (best < 0 || own[at] < own[Tile(decks[k].Poses[best])]) && Ways(1 - n, there, decks[k].Poses[p]).ContainsKey(goes)) best = p;
            }
            return best;
        }

        // floor d can lie on that tile: with water between it and the other one, but for where it goes
        private bool Goes(Deck d, int tile, int goal)
        {
            if (!d.Lanes.Contains(tile)) return false;
            int k = decks.IndexOf(d), n = k == pair[0] ? 0 : 1;
            return Mate(k) < 0 || Water(n, Lane(tile), Adrift(Mate(k))) >= (tile == goal ? -0.3f : 0.6f);
        }

        // Course for one of the two: round the other one, and while that one lies in the way as near as it gets, which clears the way for that one too
        private Vector3 Wend(int k, Vector3 aim, out float left)
        {
            int n = k == pair[0] ? 0 : 1, o = pair[1 - n], here = Tile(Adrift(k)), goal = Tile(aim), to = here;
            Vector3 e = Off(k, aim), at = aim - e, other = Adrift(o);
            left = e.magnitude;
            bound[n] = goal;
            boundAt[n] = Time.time;
            bool second = lead == o && !There(o) && k >= 0 && Beside(k) >= 0 && (aim - decks[k].Poses[Beside(k)]).sqrMagnitude < 0.01f;
            if (here == goal || !decks[k].Lanes.Contains(here) || (!second && Straight(decks[k], at, aim))) return e;
            Dictionary<int, int> back = null, far = null;
            for (int pass = 0; to == here && pass < (Steering(o) ? 1 : 2); pass++)   // shut in between a wall and the other one, which stays: along its side all the same
            {
                back = new Dictionary<int, int>();
                far = Ways(n, here, other, back, pass == 0 ? 0.6f : -0.3f);
                foreach (int t in far.Keys)
                    if ((t == goal || pass > 0 || Water(n, Lane(t), other) >= 0.6f) && (Tiles(t, goal) < Tiles(to, goal) || (Tiles(t, goal) == Tiles(to, goal) && far[t] < far[to]))) to = t;
            }
            // both under way, each in the other's: one gets out of it first, the first floor unless that one is shut in
            if (!second && Time.time - boundAt[1 - n] < 0.3f && !Ways(1 - n, Tile(other), Lane(to)).ContainsKey(bound[1 - n])
                && (n == 0 || !new List<int>(Ways(0, Tile(other), at).Keys).Exists(t => t != Tile(other) && Water(0, Lane(t), at) >= 0.6f)))
                foreach (int t in far.Keys) if (Water(n, Lane(t), other) >= 0.6f && Ways(1 - n, Tile(other), Lane(t)).ContainsKey(bound[1 - n])) { to = t; break; }
            left = (far[to] + Tiles(to, goal)) * ax.magnitude;
            if (to == here) return Vector3.zero;
            int next = to;
            while (back[next] != here) next = back[next];
            if (second && !Ways(1 - n, Tile(other), Lane(next)).ContainsKey(Tile(decks[o].Poses[Beside(o)]))) return Vector3.zero;   // it would shut the way of the one that goes first
            Vector3 way = Lane(next) - Lane(here), side = Lane(here) - at;
            way.y = side.y = 0f;
            side -= way.normalized * (Vector3.Dot(side, way) / way.magnitude);
            return side.magnitude > 0.45f ? side : side.magnitude > 0.05f ? Vector3.zero : way;
        }
    }

    internal static partial class Brain
    {
        // the place where they meet is another one: what was known of the last one is void
        private static void Meeting()
        {
            if (!Nav.Meeting()) return;
            for (int k = 0; k < Nav.DeckCount; k++)
                foreach (Dictionary<int, Quay> at in s_quays.Values) if (Nav.Beside(k) >= 0) at.Remove(k * 1000 + Nav.Beside(k));
            s_whoAt = 0f;
            s_farAt = -1;
        }

        private static readonly Dictionary<int, float> s_else = new Dictionary<int, float>();   // per floor the best of the work that calls it somewhere else

        // to the other floor only when that one comes too: not while it is off to somewhere else, or has better to do there. One lay there alone and went back again
        private static bool Unmet(int k, int p, float need)
        {
            int o = Nav.Mate(k);
            float most;
            if (o < 0) return false;
            if (p == Nav.Beside(k)) return Nav.Leaves(o) || (s_else.TryGetValue(o, out most) && most > need);
            if (!s_else.TryGetValue(k, out most) || need > most) s_else[k] = need;
            return false;
        }

        // floor k lies beside the other one, or waits for it there: the best of the work that takes both, which it doesn't leave undone. Not for ever: a job nobody takes holds it for 15 s
        private static float Shared(int k, int now)
        {
            float most = 0f;
            s_else.Remove(k);
            if (now < 0 || now != Nav.Beside(k) || Nav.Lain(k) > 15f) return most;
            foreach (Job j in s_jobs)
            {
                if (j.Act != Act.Carry || j.Prio <= most || Mathf.Max(j.Wait, j.Due) > 4f) continue;
                Nav.Suppose(k, now);
                if (!Team.Bots.Exists(b => Does(b, j))) continue;
                Nav.Suppose(k, now, false);
                if (!Team.Bots.Exists(b => Does(b, j))) most = j.Prio;
            }
            Nav.Suppose(k, now);
            return most;
        }

        // two floors that meet don't part while one has two chefs more than the other: he who can goes over first. One was left alone on his with all the mixing, and with none there it lies there for good
        private static bool Uneven(int k)
        {
            int o = Nav.Mate(k), more = o < 0 ? 0 : Nav.Crew(k) - Nav.Crew(o);
            if (Mathf.Abs(more) < 2) return false;
            Bot by = null;
            float soon = float.MaxValue;
            bool meet = false;
            foreach (Bot b in Team.Bots)
            {
                if (b.Field == null || Nav.LayerOf(b.Field.Start) != (more > 0 ? k : o)) continue;
                float secs = b.Reach(Deck(more > 0 ? o : k));
                meet |= secs < float.MaxValue;
                if (secs < soon && Kitchen.Held(b.Chef) == null) { soon = secs; by = b; }
            }
            if (!meet || (Mathf.Min(Nav.Lain(k), Nav.Lain(o)) > 15f && Nav.Crew(k) > 0 && Nav.Crew(o) > 0)) return false;
            if (more > 0 && by != null) Add(new Job { Act = Act.Go, To = Deck(o), Only = by, Prio = 900f, Why = "về sàn kia" });
            return true;
        }

        // floor k lies idle where the other one has to pass: out of its way
        private static bool Aside(int k)
        {
            int p = Nav.Aside(k), i = s_helmDeck.IndexOf(k);
            if (p < 0 || i < 0) return false;
            Vector3 aim = Nav.PoseAt(k, p);
            Add(new Job { Act = Act.Pilot, To = s_helms[i], Aim = aim, Prio = 690f, Why = "tránh đường, lái " + Nav.DeckName(k) + " tới " + aim.ToString("F1") });
            return true;
        }
    }
}
