using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Halls: a kitchen walled into parts no chef crosses between, each with a pass of its own (the community level ChongLou
    /// has three). A plate or pot is carried, never thrown, so a dish is planned in one hall with a bot: one that has all of it, else one
    /// that can cook it, and the food it lacks is thrown over or rides a belt. A dish only halls without bots have all of is left to
    /// the players there; one no hall can cook is planned across them, as in any kitchen. With one pass (but for rooms in a row on a belt's way to it: Line), a way between the passes, or a counter two parts can reach (things change hands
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
        private static bool s_row;           // the halls are rooms in a row on a belt's way to the only pass, the farthest from it first (Line)
        private static readonly Dictionary<int, Station> s_doors = new Dictionary<int, Station>();   // in a row: each room's belt cell nearest the pass
        private static Station s_place;       // in a row: the place kept for the plate of the ticket being planned (Settle)

        private static void Halls()
        {
            s_halls.Clear();
            Leave();
            bool row = Line();
            if (row && !s_row && Trace) Plugin.Log.LogInfo("phòng thành hàng tới quầy, xa quầy trước, băng cuối mỗi phòng: " + string.Join(", ", s_halls.ConvertAll(h => s_doors[h].Pos.ToString("F1")).ToArray()));
            s_row = row;
            if (!s_row && (s_joined || !Nav.Fixed || s_shifters.Count > 0 || Kitchen.Stations.FindAll(s => s.Kind == Spot.Pass && s.Stand.Count > 0).Count < 2)) return;   // portals, rafts, stairs that come and go: what is apart now can still be crossed
            foreach (Thing v in Kitchen.Things)
                if ((v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && v.Prep == null && v.On != null && !s_potAt.ContainsKey(v.Go)) s_potAt[v.Go] = v.On.Pos;   // a base is no equipment
            if (s_row) return;
            Nav.Regions();
            var floors = new List<int>();
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Pass)
                    foreach (int c in s.Stand) { int r = Nav.RegionOf(c); if (r >= 0 && !floors.Contains(r)) floors.Add(r); }
            s_joined = floors.Count == 1 && Kitchen.Stations.FindAll(s => s.Kind == Spot.Pass && Inside(s, floors[0])).Count > 1;
            s_halls.AddRange(floors.FindAll(h => Manned(h) || !Shares(h, floors)));   // not the ground behind the walls: it touches the stations in them too
            if (s_halls.Count < 2 || !s_halls.Exists(Manned) || s_halls.Exists(h => Shares(h, s_halls))) s_halls.Clear();
        }

        // --- rooms in a row -----------------------------------------------------------------------------------

        // chefs in rooms that share nothing, and one pass none of them gets to: a belt that goes by every room ends there, once a button has turned it.
        // The dish goes down the row, and each room puts on its plate what is made there (EnterRoom).
        // shortcut: a part that takes two rooms (a batter mixed in one, baked in another) isn't made, let the bowl or its food ride too when a menu needs it;
        // a room with only a player in it gets no plate from the bots, send it one when they are to play such a kitchen together
        private static bool Line()
        {
            s_doors.Clear();
            List<Station> passes = Kitchen.Stations.FindAll(s => s.Kind == Spot.Pass);
            if (passes.Count != 1 || !Belted() || Nav.InParts || Nav.HasGuns || s_shifters.Count > 0 || Reachable(passes[0])) return false;
            Station end = null;   // the belt's last cell before the pass, whichever way it lies now
            foreach (Station s in Kitchen.Stations)
            {
                if (s.Next == passes[0]) end = s;
                foreach (Station b in s.Moves) if (Flat(b.Pos, passes[0].Pos) < 2.5f) end = b;
            }
            Nav.Regions();
            var rooms = new List<int>();
            foreach (Bot b in Team.Bots) if (b.Chef != null) rooms.Add(Nav.RegionOf(b.Field.Start));
            foreach (PlayerControls h in Kitchen.Humans) rooms.Add(Nav.RegionOf(Nav.NearestOpen(h.transform.position)));
            foreach (int room in rooms)
            {
                if (room < 0 || s_halls.Contains(room)) continue;
                foreach (Station b in Kitchen.Stations)
                    if (b.Kind == Spot.Conveyor && Inside(b, room) && Steps(b, end) < (s_doors.ContainsKey(room) ? Steps(s_doors[room], end) : 99)) s_doors[room] = b;
                if (!s_doors.ContainsKey(room)) { s_halls.Clear(); return false; }   // a chef no belt takes on
                s_halls.Add(room);
            }
            s_halls.Sort((x, y) => Steps(s_doors[y], end).CompareTo(Steps(s_doors[x], end)));
            if (s_halls.Count > 1 && !s_halls.Exists(h => Shares(h, s_halls))) return true;
            s_halls.Clear();
            return false;
        }

        // cells from one belt to another; 99: it doesn't go there
        private static int Steps(Station b, Station end)
        {
            int n = 0;
            for (; n < 99 && b != null && b != end; n++) b = b.Next;
            return b != null ? n : 99;
        }

        // the room where the ticket's dish is made on now: the farthest up the row that makes a part its plate still lacks. False: no room makes one of
        // them, or only a player is there
        private static bool EnterRoom(uint id, AssembledDefinitionNode dish)
        {
            int room = RoomOf(dish, PlateOf(id, dish));
            if (room == NoHall) return false;
            s_in = room;
            if (HallOf(id) != s_in) s_homes.Remove(id);
            s_hallOf[id] = s_doors[s_in];
            return Bots(s_in) > 0;
        }

        private static int RoomOf(AssembledDefinitionNode dish, Thing plate)
        {
            List<AssembledDefinitionNode> missing = Kitchen.Missing(Kitchen.Parts(dish), plate != null ? Kitchen.Contents(plate) : new AssembledDefinitionNode[0]);
            if (missing.Count == 0 || missing.Exists(p => !s_halls.Exists(h => Lacks(h, p) == 0f))) return NoHall;
            return s_halls.Find(h => missing.Exists(p => Lacks(h, p) == 0f));
        }

        // the plate the ticket had last tick, wherever it is now, else one no ticket has with food on it that this one can use
        private static Thing PlateOf(uint id, AssembledDefinitionNode dish)
        {
            GameObject was;
            s_plateWas.TryGetValue(id, out was);
            return s_things.Find(p => p.Kind == Kind.Plate && (p.Count > 0 || !p.Stacked) && PlateKey(p) == was)
                ?? s_things.Find(p => p.Kind == Kind.Plate && p.Count > 0 && p.Node != null && !s_used.Contains(p.Go) && !s_plateWas.ContainsValue(PlateKey(p)) && Kitchen.CanBecome(p.Node, dish, true));
        }

        // the order tickets are planned in: first those whose plate rides, is in a bot's hands or lies where it gets its next part, then those whose plate waits in
        // another room, then the ones without. What is ready goes on a plate that is there, and a plate under way keeps its place before anything is begun
        private static int Waits(Ticket t)
        {
            Thing p = PlateOf(t.Id.m_id, t.Simple);
            return t.Index + (p == null ? 200 : p.On == null || Rides(p) > 0f || Inside(p.On, RoomOf(t.Simple, p)) ? 0 : 100);
        }

        // in a row: what the ticket still gets in this room, and a place there for its plate before its parts take the boards: such rooms may have no counter.
        // It is where the plate lies, under a part that is ready for it (a press puts the plate there), or a free one. None, or no plate to be had:
        // nothing is begun for the ticket (Provide)
        private static void Settle(Thing plate, List<AssembledDefinitionNode> missing)
        {
            s_place = null;
            if (!s_row) return;
            missing.RemoveAll(p => Lacks(s_in, p) > 0f);   // the rooms further on put on the rest
            if (plate == null && s_plateAt == null) return;
            if (plate != null && plate.On != null && !Stranded(plate)) { s_place = plate.On; return; }
            Thing part = null;
            bool under = missing.Exists(p => (part = Ready(p, plate)) != null && part.On != null && (part.On.Kind == Spot.Counter || part.On.Kind == Spot.Board) && Inside(part.On, s_in));
            s_place = under ? part.On : FreeSlot(Spot.Counter, PassPos(), null, null) ?? FreeSlot(Spot.Board, PassPos(), null, null);
        }

        // a ticket that waits for a place claims no empty pot: one that has a place needs it, or it goes back on its burner off the very board it waits for
        private static bool Idle(Thing pot) { return s_row && s_place == null && pot.Count == 0; }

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
            if (s_row) return EnterRoom(id, dish);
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
            if (crates.TrueForAll(s => s.GivesChop) && !Kitchen.Stations.Exists(b => b.Chops && Inside(b, hall))) return float.PositiveInfinity;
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
