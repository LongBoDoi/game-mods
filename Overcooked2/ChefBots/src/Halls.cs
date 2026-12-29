using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Halls: a kitchen walled into parts no chef crosses between, each with a pass of its own (the community level ChongLou
    /// has three). A plate or pot is carried, never thrown, so a dish is planned in one hall with a bot: one that has all of it, else one
    /// that can cook it, and the food it lacks is thrown over or rides a belt. A dish only halls without bots have all of is left to
    /// the players there; one no hall can cook is planned across them, as in any kitchen. With one pass, a way between the passes, or a counter two parts can reach (things change hands
    /// over it), there are no halls and nothing here applies.
    /// </summary>
    internal static partial class Brain
    {
        private const int NoHall = -1;
        private static readonly List<int> s_halls = new List<int>();   // each hall's floor (Nav.RegionOf)
        private static readonly Dictionary<uint, Station> s_hallOf = new Dictionary<uint, Station>();   // each ticket's hall, by its pass: floors get new numbers
        private static readonly Dictionary<GameObject, Vector3> s_potAt = new Dictionary<GameObject, Vector3>();   // where each pot and bowl first stood: a belt may take it to another hall, its hall still cooks with it
        private static int s_in = NoHall;   // the hall of the ticket being planned
        private static bool s_joined;       // chefs could once walk from pass to pass in this level (lily pads that sink, a door): no halls here
        private static bool s_across;         // that ticket is planned across halls

        private static void Halls()
        {
            s_halls.Clear();
            Leave();
            if (s_joined || !Nav.Fixed || Kitchen.Stations.FindAll(s => s.Kind == Spot.Pass && s.Stand.Count > 0).Count < 2) return;   // portals, rafts, stairs that come and go: what is apart now can still be crossed
            foreach (Thing v in Kitchen.Things)
                if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && v.Prep == null && v.On != null && !s_potAt.ContainsKey(v.Go)) s_potAt[v.Go] = v.On.Pos;   // a base is no equipment
            Nav.Regions();
            var floors = new List<int>();
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Pass)
                    foreach (int c in s.Stand) { int r = Nav.RegionOf(c); if (r >= 0 && !floors.Contains(r)) floors.Add(r); }
            s_joined = floors.Count == 1 && Kitchen.Stations.FindAll(s => s.Kind == Spot.Pass && Inside(s, floors[0])).Count > 1;
            s_halls.AddRange(floors.FindAll(h => Manned(h) || !Shares(h, floors)));   // not the ground behind the walls: it touches the stations in them too
            if (s_halls.Count < 2 || !s_halls.Exists(Manned) || s_halls.Exists(h => Shares(h, s_halls))) s_halls.Clear();
        }

        private static bool Manned(int hall)
        {
            return Bots(hall) > 0 || Kitchen.Humans.Exists(h => Nav.RegionOf(Nav.NearestOpen(h.transform.position)) == hall);
        }

        // it and another of these reach the same station
        private static bool Shares(int hall, List<int> floors)
        {
            return Kitchen.Stations.Exists(s => Inside(s, hall) && floors.Exists(o => o != hall && Inside(s, o)));
        }

        private static void Leave()
        {
            s_in = NoHall;
            s_across = false;
        }

        /// <summary>Chooses the hall a ticket is planned in, once: of those that can cook it, the one that lacks the least of its food, then
        /// the one with the fewest tickets a bot. False: only the players can make it.</summary>
        private static bool Enter(uint id, AssembledDefinitionNode dish)
        {
            Leave();
            if (s_halls.Count == 0) return true;
            int was = HallOf(id);
            bool players = false;
            float least = float.MaxValue;
            foreach (int h in s_halls)
            {
                if (!Plates(h)) continue;
                int bots = Bots(h);
                if (h == was && bots > 0) { s_in = h; return true; }
                float lacks = 0f;
                foreach (AssembledDefinitionNode part in Kitchen.Parts(dish)) lacks += Lacks(h, part);
                if (bots == 0) { players |= lacks == 0f; continue; }
                float load = 100f * lacks + (1f + Kitchen.Tickets.FindAll(t => HallOf(t.Id.m_id) == h).Count) / bots;
                if (load < least) { least = load; s_in = h; }
            }
            if (players && least >= 100f) { s_in = NoHall; return false; }
            s_across = s_in == NoHall;
            if (s_across) return true;
            s_hallOf[id] = Kitchen.Stations.Find(s => s.Kind == Spot.Pass && Inside(s, s_in));
            s_homes.Remove(id);
            return true;
        }

        // an order that was guessed goes on in the hall where it was made ahead, and the next guess of that dish chooses anew
        private static void Adopt(Ticket t)
        {
            Station pass;
            uint guess = AheadId + (uint)Menu.All.IndexOf(t.Def);
            if (s_hallOf.ContainsKey(t.Id.m_id) || !s_hallOf.TryGetValue(guess, out pass)) return;
            s_hallOf[t.Id.m_id] = pass;
            s_hallOf.Remove(guess);
        }

        private static int Bots(int hall) { return Team.Bots.FindAll(b => b.Chef != null && Nav.RegionOf(b.Field.Start) == hall).Count; }

        // clean plates, or where they come back: from a sink, or in a kitchen without one straight from the diners
        private static bool Plates(int hall)
        {
            Spot back = Kitchen.Stations.Exists(s => s.Kind == Spot.Rack) ? Spot.Rack : Spot.Return;
            return Kitchen.Things.Exists(p => p.Kind == Kind.Plate && Inside(p, hall)) || Kitchen.Stations.Exists(s => s.Kind == back && Inside(s, hall));
        }

        // how many crates for a part are only in other halls; no end of them when this one has no pot, fire or board for it
        private static float Lacks(int hall, AssembledDefinitionNode part)
        {
            CompositeAssembledNode c = part as CompositeAssembledNode;
            if (c != null)
            {
                float n = 0f;
                foreach (AssembledDefinitionNode p in c.m_composition) n += Lacks(hall, p);
                return Kitchen.Things.Exists(v => s_potAt.ContainsKey(v.Go) && HallAt(s_potAt[v.Go]) == hall && Kitchen.Does(v, part) && Kitchen.LetsIn(v, part) && Cooks(hall, part, k => Kitchen.Heats(k, v)))
                    || Kitchen.Stations.Exists(s => s.GivesBase && Inside(s, hall) && Array.Exists(c.m_composition, p => Kitchen.Same(s.Gives, p)) && Cooks(hall, part, k => k.CookType == CookingStationType.Oven)) ? n : float.PositiveInfinity;
            }
            List<Station> crates = Kitchen.Stations.FindAll(s => s.Kind == Spot.Crate && Kitchen.Same(s.Gives, part));
            if (crates.Count == 0) return 0f;   // a sauce, or off a belt: looked for when it is planned
            if (crates.TrueForAll(s => s.GivesChop) && !Kitchen.Stations.Exists(b => b.Kind == Spot.Board && Inside(b, hall))) return float.PositiveInfinity;
            return crates.Exists(s => Inside(s, hall)) ? 0f : 1f;
        }

        // food for the ticket being planned: in its hall, or in any when that one hasn't got it
        private static bool Mine(Thing t)
        {
            return Inside(t, s_in) || ((t.Kind == Kind.Raw || t.Kind == Kind.Food) && Lacks(s_in, t.Kind == Kind.Raw ? t.ChopsInto : t.Node) > 0f);
        }

        private static bool Cooks(int hall, AssembledDefinitionNode part, Predicate<Station> on)
        {
            return !(part is CookedCompositeAssembledNode) || Kitchen.Stations.Exists(k => k.Kind == Spot.Cooker && Inside(k, hall) && on(k));
        }

        private static Vector3 HomeOf(Thing pot)
        {
            Vector3 at;
            return s_potAt.TryGetValue(pot.Go, out at) ? at : pot.Pos;
        }

        /// <summary>The hall a ticket was given (Enter), or NoHall.</summary>
        private static int HallOf(uint id)
        {
            Station pass;
            return s_halls.Count > 0 && s_hallOf.TryGetValue(id, out pass) ? HallAt(pass.Pos) : NoHall;
        }

        private static int HallAt(Vector3 p)
        {
            if (s_halls.Count == 0) return NoHall;
            Station s = At(p);
            if (s != null) foreach (int c in s.Stand) if (s_halls.Contains(Nav.RegionOf(c))) return Nav.RegionOf(c);
            return Nav.RegionOf(Nav.NearestOpen(p, c => s_halls.Contains(Nav.RegionOf(c))));   // food in the air is nearest to the top of a pot on the floor, which is in no hall
        }

        // where to look for a place: in the hall of the ticket being planned, else (nothing planned: a clean-up) in the one near is in
        private static int Side(Vector3 near)
        {
            return s_in != NoHall || s_across ? s_in : HallAt(near);
        }

        private static bool Inside(Station s, int hall)
        {
            return hall == NoHall || s.Stand.Exists(c => Nav.RegionOf(c) == hall);
        }

        private static bool Inside(Thing t, int hall)
        {
            // a plate on its way over is already there: in the hands of a bot that brings it for a ticket of that hall, or on a belt that leads there
            if (t.Kind == Kind.Plate && hall != NoHall && (t.On != null ? t.On.Kind == Spot.Conveyor && Leads(t.On, hall) : t.HeldBy != null && t.HeldBy.Job != null && HallOf(t.HeldBy.Job.For) == hall)) return true;
            return hall == NoHall || (t.On != null ? Inside(t.On, hall) : HallAt(t.Holder != null ? t.Holder.transform.position : t.Pos) == hall);
        }
    }
}
