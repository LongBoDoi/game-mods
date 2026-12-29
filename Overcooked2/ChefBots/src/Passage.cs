using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Steered floors (Helm.cs), for work that no one place of a floor makes a bot's: a carry goes from counter to counter, each leg with some floor at one of its
    /// places, and a chef goes aboard and waits there to be taken to the work.
    /// </summary>
    internal static partial class Brain
    {
        private struct Berth { internal int K, P; internal float Secs; }   // floor K left at its pose P (-1: all as it lies now), and the seconds till it is there

        private static readonly List<Berth> s_berths = new List<Berth>();
        private static readonly Dictionary<Station, int[]> s_who = new Dictionary<Station, int[]>();
        private static readonly List<Station> s_decks = new List<Station>();   // per floor: its spots off the edge, to go to
        private static readonly Dictionary<Station, float> s_left = new Dictionary<Station, float>();   // seconds from a counter to the goal, over others
        private static float s_whoAt;
        private const int Leg = 4;                                 // seconds to lift something, walk and lay it down
        private const int Riders = 8, Chefs = (1 << Riders) - 1;    // from this bit on: whoever stands on floor 0, 1, ...

        // steered floors with their controls ashore: chefs in one room bring them for those in another
        private static bool Ferried { get { return s_helmsOf == Nav && s_helms.Exists(h => h.Deck < 0) && !s_helmDeck.Exists(k => Nav.Slides(k)); } }

        // two steered floors that lie side by side now and then: from a counter on the one to one on the other
        private static bool Meets { get { return Nav.DeckCount > 0 && s_helms.Exists(h => Nav.Beside(h.Deck) >= 0); } }

        // some bot gets from the pot to the pass with a floor at some place, so the plate goes to the pot. As the floors lie at the moment, plate and pan took turns: every drive undid the plan it was for
        private static bool Homeward(Station pot, Station pass)
        {
            Nav.Regions();
            Berths();
            if (Drives(Who(pot), Who(pass), Chefs) < float.MaxValue) return true;
            if (!Meets) return false;
            int a = 0, b = 0;   // a floor with its controls aboard takes its crew from the one to the other
            foreach (int w in Who(pot)) a |= w;
            foreach (int w in Who(pass)) b |= w;
            return (a & b) != 0;
        }

        // jobs no bot can do (s_stuck), and no floor at any one place would let one do
        private static void Passage()
        {
            if (s_stuck.Count == 0 || !(Ferried || Meets)) return;
            Nav.Regions();
            Berths();
            s_stuck.Sort((x, y) => y.Prio.CompareTo(x.Prio));   // the best work gets a counter first
            foreach (Job j in s_stuck.ToArray())
            {
                Station lies = j.Act != Act.Carry ? j.To : j.From ?? (j.Item != null ? j.Item.On : null);
                Bot by = j.Only ?? (j.Item != null ? j.Item.HeldBy : null);
                if (j.To == null || (lies == null && (by == null || j.Item == null))) continue;   // on the floor: he who lives there puts it on a counter
                int[] from = lies != null ? Who(lies) : null, to = Who(j.To);
                Job leg;
                if (Drives(from, to, by != null ? 1 << by.Index : Chefs) < float.MaxValue) leg = Holds(j, from, to);   // one place does it (Pilot)
                else leg = (j.Act == Act.Carry ? ByCounters(j, lies, from, to, by) : null) ?? Embark(j, from, to, by);
                if (leg == null) continue;
                s_jobs.Add(leg);
                if (leg.Act == Act.Carry) s_stuck.Remove(j);
                if (!Doable(leg)) s_stuck.Add(leg);
            }
        }

        // the steered floors at rest, each at each of its places. Looked at again now and then: a bot seldom goes from floor to floor
        private static void Berths()
        {
            if (Time.time < s_whoAt) return;
            s_whoAt = Time.time + 0.4f;
            s_who.Clear();
            s_berths.Clear();
            s_berths.Add(new Berth { P = -1 });
            for (int k = 0; k < Nav.DeckCount; k++)
                for (int p = 0; Nav.Steerable(k) && !Nav.Steering(k) && p < Nav.PoseCount(k); p++) s_berths.Add(new Berth { K = k, P = p, Secs = Nav.Sail(k, p) / 4f + 4f });
        }

        // per berth the chefs that get to a station, a bit each
        private static int[] Who(Station s)
        {
            int[] who;
            if (s_who.TryGetValue(s, out who)) return who;
            s_who[s] = who = new int[s_berths.Count];
            for (int n = 0; n < who.Length; n++)
            {
                Nav.Suppose(s_berths[n].K, s_berths[n].P);
                foreach (Bot b in Team.Bots) if (b.Field != null && b.Chef != null && Joined(b.Field.Start, s)) who[n] |= 1 << b.Index;
                for (int k = 0; k < Nav.DeckCount; k++) if (Nav.Steerable(k) && Deck(k).Stand.Count > 0 && Joined(Deck(k).Stand[0], s)) who[n] |= 1 << (Riders + k);
            }
            return who;
        }

        // seconds till floors lie so that one of these chefs gets to both; MaxValue: they never do. from null: it is in his hands
        private static float Drives(int[] from, int[] to, int of)
        {
            float least = float.MaxValue;
            for (int n = 0; n < to.Length; n++) if ((to[n] & of & (from != null ? from[n] : ~0)) != 0) least = Mathf.Min(least, s_berths[n].Secs);
            return least;
        }

        // the first leg of the way over free counters that takes the least time; once the item is there the planner plans the rest
        private static Job ByCounters(Job j, Station lies, int[] from, int[] to, Bot by)
        {
            int of = by != null ? 1 << by.Index : Chefs;
            Station kept = null, best = null;
            if (j.Item != null) s_keep.TryGetValue(j.Item.Go, out kept);
            List<Station> over = Kitchen.Stations.FindAll(c => c.Kind == Spot.Counter && c.Free && !c.Shut && c != lies && c != j.To && (c == kept || !s_slots.Contains(c)));
            if (!Meets && over.Exists(c => c.Deck >= 0 && Nav.Steerable(c.Deck) && Drives(from, Who(c), of) < float.MaxValue && Drives(Who(c), to, Chefs) < float.MaxValue)) return null;   // over one on the floor (Relays)
            s_left.Clear();
            s_left[j.To] = 0f;
            for (int hop = 0; hop < 3; hop++)   // shortcut: three counters at most, more when a kitchen needs them
            {
                var near = new List<Station>(s_left.Keys);
                foreach (Station c in over)
                    foreach (Station d in near)
                    {
                        float secs = d == c ? float.MaxValue : Drives(Who(c), Who(d), Chefs), was;
                        if (secs < float.MaxValue && (!s_left.TryGetValue(c, out was) || s_left[d] + secs + Leg < was)) s_left[c] = s_left[d] + secs + Leg;
                    }
            }
            float least = float.MaxValue;
            foreach (Station c in over)
            {
                float left, secs = s_left.TryGetValue(c, out left) ? Drives(from, Who(c), of) : float.MaxValue;
                if (secs == float.MaxValue && by != null && s_left.ContainsKey(c) && by.Cost(new Job { Act = Act.Carry, Item = j.Item, To = c, Only = by, Prio = j.Prio }) < float.MaxValue) secs = 1f;   // he throws it there: else he lays it down here, and takes it up again to throw it
                if (secs == float.MaxValue) continue;
                secs += left + 0.2f * Flat(c.Pos, j.Item != null ? j.Item.Pos : lies.Pos) - (c == kept ? 3f : 0f);
                if (secs < least) { least = secs; best = c; }
            }
            if (best == null) return null;
            s_slots.Add(best);
            return new Job { Act = Act.Carry, Item = j.Item, From = j.From, To = best, Only = j.Only, Prio = j.Prio - 10f, Wait = j.Wait, For = j.For, Why = "qua quầy: " + j.Why };   // the plate stays that ticket's (PickPlate)
        }

        // with a floor somewhere whoever stands on it would do it, but nobody does: one that gets on to it goes and waits there, while another can drive it
        private static Job Embark(Job j, int[] from, int[] to, Bot only)
        {
            for (int k = 0; k < Nav.DeckCount; k++)
            {
                if (!Nav.Steerable(k) || Drives(from, to, 1 << (Riders + k)) == float.MaxValue) continue;
                Bot by = null;
                float soon = float.MaxValue;
                foreach (Bot b in Team.Bots)
                {
                    if ((only != null ? b != only : Kitchen.Held(b.Chef) != null) || b.Field == null || !Helmed(k, b)) continue;
                    float secs = Drives(null, Who(Deck(k)), 1 << b.Index) + (b.Job != null && b.Job.To == Deck(k) ? 0f : 2f);   // the one sent already
                    if (secs < soon) { soon = secs; by = b; }
                }
                if (by != null && soon < float.MaxValue) return Aboard(j, by, k);
            }
            return null;
        }

        // the one who does it once the floor is there stands on that floor: he stays, else he walks off and is sent back
        private static Job Holds(Job j, int[] from, int[] to)
        {
            Bot by = Team.Bots.Find(b => b.Field != null && Drives(from, to, 1 << b.Index) < float.MaxValue && (j.Only == b || (j.Only == null && Kitchen.Held(b.Chef) == null)));
            int k = by != null ? Nav.LayerOf(by.Field.Start) : -1;
            return k < 0 || !Nav.Steerable(k) || !Helmed(k, by) || Team.Bots.Exists(b => b.Field != null && Nav.LayerOf(b.Field.Start) != k && Drives(from, to, 1 << b.Index) < float.MaxValue) ? null : Aboard(j, by, k);
        }

        private static Job Aboard(Job j, Bot by, int k)
        {
            return new Job { Act = Act.Go, Item = j.Only == by ? j.Item : null, To = Deck(k), Only = by, Prio = j.Prio - 20f, Why = "lên sàn lái cho " + j.Why };
        }

        private static readonly Dictionary<Bot, Job> s_now = new Dictionary<Bot, Job>();

        // its job, or the best open one, which it gets in this very think: it had just laid the dirty plates in the sink when the floor went off under it
        private static Job Now(Bot b)
        {
            Job best = b.Job;
            if (best == null && Ferried) foreach (Job j in s_jobs) if ((best == null || j.Prio > best.Prio) && b.Cost(j) < float.MaxValue) best = j;
            return best;
        }

        // a chef but this one gets to controls of floor k that aren't on board
        private static bool Helmed(int k, Bot but)
        {
            for (int i = 0; i < s_helms.Count; i++) if (s_helmDeck[i] == k && s_helms[i].Deck != k && Drives(null, Who(s_helms[i]), Chefs & ~(1 << but.Index)) < float.MaxValue) return true;
            return false;
        }

        private static Station Deck(int k)
        {
            while (s_decks.Count <= k)
            {
                var s = new Station { Kind = Spot.Other, Deck = s_decks.Count };
                Nav.Inner(s.Deck, s.Stand);
                Keep(s.Stand, c => !StandAll.Contains(c));
                s_decks.Add(s);
            }
            return s_decks[k];
        }
    }
}
