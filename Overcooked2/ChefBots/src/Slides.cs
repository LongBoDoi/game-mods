using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// A steered floor that slides under the kitchen's own stations (a frame of floor round a still island, the stations in a ring round both): what of it is open, and which
    /// stations are used from it, goes by where it lies. Each place it can be left at has open parts of its own, and before it goes the chefs on what goes under are called ashore.
    /// </summary>
    // shortcut: what stands over it is looked at once, look again when such a kitchen moves its counters as well
    internal sealed partial class Nav
    {
        private sealed class Slide
        {
            internal bool[] Bars;       // per cell of the kitchen's: its own stations or walls leave no room for a chef there
            internal readonly List<int[]> Parts = new List<int[]>();   // per pose: which open part of the floor each of its cells is in there, or -1
            internal int Most, First;   // parts at most, and the first one's number among the regions
            internal int[] Now;         // its cells' regions as it lies now
            internal readonly Dictionary<int, int> Shore = new Dictionary<int, int>();   // by those: a cell of another floor one steps on to from there
        }

        /// <summary>This steered floor slides under the kitchen's own stations.</summary>
        internal bool Slides(int k) { return decks[k].Slide != null; }

        // a whole station's worth of it lies under what stands in the kitchen; a raft beside a quay only touches that
        private Slide Slid(Deck d)
        {
            int n = 0, was = probing, one = -1;
            probing = -1;
            for (int c = d.Row0 * W; c < (d.Row0 + d.Hd) * W; c++)
            {
                if (!Walkable(c)) continue;
                one = c;
                if (Blocked(Built(d, c) + Vector3.up * (floorY[c] - d.O.y), 0.05f)) n++;
            }
            Slide s = n < 9 ? null : new Slide { Bars = new bool[WH], Now = new int[d.Hd * W] };
            for (int g = 0; s != null && g < WH; g++)
            {
                Vector3 p = PosAt(g);
                p.y = floorY[one];
                s.Bars[g] = Blocked(p, radius * 0.9f);
            }
            probing = was;
            return s;
        }

        // moved by t, one of the kitchen's stations stands over this cell of it, or it is off the kitchen's cells
        private bool Shaded(Deck d, int c, Vector3 t)
        {
            int g = d.Slide == null ? 0 : WorldIndex(Built(d, c) + t);
            return d.Slide != null && (g < 0 || d.Slide.Bars[g]);
        }

        // so now
        private bool Shaded(int c)
        {
            int k = decks == null || c < WH ? -1 : LayerOf(c), g = k < 0 || decks[k].Slide == null ? -2 : WorldIndex(PosAt(c));
            return g == -1 || (g >= 0 && decks[k].Slide.Bars[g]);
        }

        // the body a chef drives has room there: nothing solid but what it lies in from the start
        private bool Room(Deck d, Vector3 t)
        {
            Collider body = d.Pilot.GetComponentInChildren<Collider>();
            if (body == null) return false;
            int solid = 0;
            for (int l = 0; l < 32; l++) if (!Physics.GetIgnoreLayerCollision(body.gameObject.layer, l)) solid |= 1 << l;
            Vector3 home = body.bounds.center - (d.Ride.position - d.BuildPos), half = body.bounds.extents - Vector3.one * 0.15f;   // as the game takes it
            Collider[] start = Physics.OverlapBox(home, half, Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
            return System.Array.TrueForAll(Physics.OverlapBox(home + t, half, Quaternion.identity, solid, QueryTriggerInteraction.Ignore),
                c => c.transform.IsChildOf(d.Pilot.transform) || d.Floors.Contains(c) || System.Array.IndexOf(start, c) >= 0);
        }

        // only the places that meet more of the firm floor than any other does: in a corner two sides of a frame are open at once. And what is open of it in each
        private void Strips(Deck d)
        {
            List<HashSet<int>> met = d.Meets.ConvertAll(m => { var at = new HashSet<int>(); for (int i = 1; i < m.Length; i += 2) at.Add(m[i]); return at; });
            for (int p = met.Count - 1; p >= 0; p--)
            {
                if (!met.Exists(o => met[p].IsProperSubsetOf(o))) continue;
                met.RemoveAt(p);
                d.Poses.RemoveAt(p);
                d.Meets.RemoveAt(p);
            }
            int first = d.Row0 * W;
            foreach (Vector3 t in d.Poses)
            {
                var part = new int[d.Hd * W];
                int n = 0;
                for (int i = 0; i < part.Length; i++) part[i] = Walkable(first + i) && !Shaded(d, first + i, t) ? -2 : -1;   // -2: open, in no part yet
                for (int s = 0; s < part.Length; s++)
                {
                    if (part[s] != -2) continue;
                    part[s] = n;
                    spread.Clear();
                    spread.Add(s);
                    for (int q = 0; q < spread.Count; q++)
                        for (int dir = 0; dir < 4; dir++)
                        {
                            int to = spread[q] + DX[dir] + DZ[dir] * W;   // the cells round a floor's own are no floor
                            if (to < 0 || to >= part.Length || part[to] != -2 || !Step(first + spread[q], first + to)) continue;
                            part[to] = n;
                            spread.Add(to);
                        }
                    n++;
                }
                d.Slide.Parts.Add(part);
                d.Slide.Most = Mathf.Max(d.Slide.Most, n);
            }
        }

        // Regions: numbers for those parts, and where one steps off the floor as it lies now
        private void Numbers()
        {
            for (int k = 0; decks != null && k < decks.Count; k++)
            {
                Slide s = decks[k].Slide;
                if (s == null) continue;
                System.Array.Copy(region, decks[k].Row0 * W, s.Now, 0, s.Now.Length);
                s.First = regions;
                regions += s.Most;
                s.Shore.Clear();
                foreach (int a in linked)
                    for (int l = LayerOf(a) == k && region[a] >= 0 ? linkHead[a] : -1; l >= 0; l = linkNext[l]) if (LayerOf(linkTo[l]) != k) s.Shore[region[a]] = linkTo[l];
            }
        }

        private int laid = -1;   // the floor whose cells are labelled as at one of its poses

        // floor k's cells labelled as at its pose p; none: all as they are now
        private void Lay(int k, int p)
        {
            if (laid >= 0) System.Array.Copy(decks[laid].Slide.Now, 0, region, decks[laid].Row0 * W, decks[laid].Slide.Now.Length);
            laid = p >= 0 && decks[k].Slide != null ? k : -1;
            if (laid < 0) return;
            Slide s = decks[k].Slide;
            for (int i = 0; i < s.Now.Length; i++) region[decks[k].Row0 * W + i] = s.Parts[p][i] < 0 ? -1 : s.First + s.Parts[p][i];
        }

        /// <summary>Where a chef at this cell is under the last Suppose: there still, gone along with the floor that slides, unless that took him under something; then he has stepped ashore before.</summary>
        internal int Then(int c)
        {
            int k = decks == null || c < WH || SupP < 0 ? -1 : LayerOf(c), to;
            if (k < 0 || k != SupK || !Under(k, decks[k].Poses[SupP], Pos(c))) return c;
            return decks[k].Slide.Shore.TryGetValue(decks[k].Slide.Now[c - decks[k].Row0 * W], out to) ? to : -1;
        }

        /// <summary>A chef here goes along with floor k when it is driven to that place, and the kitchen's stations are in his way there: they would push him off it.</summary>
        internal bool Under(int k, Vector3 aim, Vector3 p)
        {
            if (decks[k].Slide == null) return false;
            int c = Index(p);
            if (c < 0 || (Flags[c] & Deadly) != 0) c = NearestOpen(p);   // on its very brink
            if (c < 0 || LayerOf(c) != k) return false;
            Vector3 off = Off(k, aim);
            for (float s = Cell; s < off.magnitude + Cell; s += Cell)
            {
                int g = WorldIndex(p + off.normalized * Mathf.Min(s, off.magnitude));
                if (g < 0 || decks[k].Slide.Bars[g]) return true;
            }
            return false;
        }

        /// <summary>Seconds since it was last steered.</summary>
        internal float Lain(int k) { return Time.time - decks[k].SteeredAt; }
    }

    internal static partial class Brain
    {
        // what is open here, in no bot's hands yet, and nobody could do with the floor where it is supposed is lost as well: it went for the next part while the pot in reach came done, and back.
        // Not for ever: a job nobody takes holds it for 10 s
        private static float Left(int k, float loss)
        {
            if (!Nav.Slides(k) || Nav.Lain(k) > 12f) return loss;
            foreach (Job j in s_jobs)
                if (j.Prio > loss && j.Act != Act.Pilot && Mathf.Max(j.Wait, j.Due) < 6f && !s_stuck.Contains(j) && !Team.Bots.Exists(b => Does(b, j))) loss = j.Prio;
            return loss;
        }
    }

    internal sealed partial class Bot
    {
        private int goes = -1;      // a floor that slides under the counters is about to be driven off,
        private Vector3 goesTo;     // to there; as of
        private float goesTill;
        private static readonly object Off = new object();   // goalsFor: called ashore

        // about to drive it: the chefs on what goes under are called off it. True while one is there still
        private bool Calls(int k)
        {
            if (k < 0) return false;   // a block of stations: nobody rides on it
            bool any = Kitchen.Humans.Exists(h => Nav.Under(k, Job.Aim, h.transform.position));
            foreach (Bot b in Team.Bots)
            {
                if (b == this || b.Chef == null || !Nav.Slides(k)) continue;
                bool under = Nav.Under(k, Job.Aim, b.Chef.transform.position);
                any |= under;
                if (under && b.Job != null && b.Job.Item != null && b.Job.To != null && b.Job.To.Kind == Spot.Pass && Kitchen.Held(b.Chef) == b.Job.Item.Go && b.Cost(b.Job) < 2f) continue;   // a dish that is nearly out goes first: the drive waits for it
                b.goes = k;
                b.goesTo = Job.Aim;
                b.goesTill = Time.time + 0.3f;
            }
            return any;
        }

        // called: ashore, and not on to it again till it has gone
        private bool Called()
        {
            if (goes < 0) return false;
            if (Time.time > goesTill || Field == null)
            {
                goes = -1;
                if (goalsFor == Off) Reset();
                return false;
            }
            if (Nav.Under(goes, goesTo, Chef.transform.position))
            {
                if (goalsFor != Off)
                {
                    if (Brain.Trace) Plugin.Log.LogInfo("máy " + (Index + 1) + ": lên bờ cho sàn trượt đi, ở " + Chef.transform.position.ToString("F1"));
                    Reset();
                    float near = float.MaxValue;
                    for (int c = 0; c < Field.Dist.Length && Nav.LayerOf(c) < 0; c++) if (Field.Dist[c] < float.MaxValue && !NearDeadly(c, 1)) { near = Mathf.Min(near, Field.Dist[c]); goals.Add(c); }
                    goals.RemoveAll(c => Field.Dist[c] > near + 8f);   // some, for more than one chef
                    goalsFor = Off;
                }
                if (goals.Count == 0) return false;
                Walk();
                return true;
            }
            for (int i = pathAt; phase == Phase.Walk && goals.Count > 0 && i < Mathf.Min(path.Count, pathAt + 6); i++)
                if (Nav.Under(goes, goesTo, Nav.Pos(path[i]))) { Halt(); return true; }
            return false;
        }
    }
}
