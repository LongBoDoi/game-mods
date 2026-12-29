// The kitchen: the level from kitchen.py's file, its stations and what lies on them, and the game's rules for presses, heat and orders.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ChefBots
{
    internal enum Spot { Counter, Crate, Board, Cooker, Mixer, Pass, Return, Sink, Rack, Bin, Other, Conveyor, Switch, Blade }
    internal enum Kind { Plate, CleanStack, DirtyStack, Vessel, Bowl, Raw, Food, Extinguisher, Bellows, Ladle, Can, Other }

    internal sealed class Station
    {
        internal Spot Kind;
        internal readonly GameObject Go = new GameObject();
        internal readonly GridManager Grid = new GridManager();
        internal GridIndex Cell;                               // column and row on the map; of a pass, its first tile
        internal CookingStationType CookType;
        internal bool Coals;   // a barbecue, which cooks slowly unless somebody pumps
        internal AssembledDefinitionNode Gives;                // a crate's food, once chopped
        internal PickupItemSpawner Crate;
        internal string Plating;                               // what comes back here: "plate" or "glass"
        internal Thing Item;
        internal PlayerControls BusyBy;
        internal ServerCookingHandler Pot;                     // the big pot that stays on its burner: none here
        internal Station Next;                                 // where a belt leads: none here
        internal readonly List<Station> Moves = new List<Station>();   // the belts a button turns: none here
        internal bool OnGrid = true, GivesChop, GivesBase, Fire, Shut, Lost;
        internal int Deck = -1, Clock = -1;
        internal Block Block;
        internal float StoodAt, Passed = -99f;
        internal Bot Giver;
        internal readonly List<int> Stand = new List<int>();   // the cells it is used from: the planner finds them
        internal readonly List<int> Quay = new List<int>();    // and those on a floor beside its own: none here
        internal readonly List<Stop> Stops = new List<Stop>(); // where it goes: nowhere
        internal readonly object Reel = null;
        internal int Over, Overs;
        internal Vector3 Pos { get { return Go.transform.position; } set { Go.transform.position = value; } }
        internal bool Free { get { return Item == null && !Fire; } }
        internal readonly GameObject Machine = null;           // no guillotines here
        internal readonly Station Button = null;
        internal bool Chops { get { return Kind == Spot.Board; } }
        internal readonly bool Drifts = false;                 // no counters that go round here
        public override string ToString() { return Go.name; }
    }

    /// <summary>A food, a pot or a plate. One that is nowhere (Loose) is gone: on a plate, in a pot, served or binned.</summary>
    internal sealed class Thing : GameObject
    {
        internal Kind Kind;
        internal Station On;
        internal Bot HeldBy;
        internal AssembledDefinitionNode ChopsInto;            // a food: what it is, or will be once it is chopped
        internal readonly List<AssembledDefinitionNode> In = new List<AssembledDefinitionNode>();   // the foods in a pot or on a plate
        internal AssembledDefinitionNode Node;                 // Compose() when the planner last looked
        internal HashSet<string> Lets;                         // the foods a pot takes, by key,
        internal int Most;                                     // and how many
        internal ServerCookingHandler Cook;
        internal ServerMixingHandler Mix;
        internal float Progress, Mixed, Time, Cut;             // cooked and mixed: done at 1, burnt at 2; seconds it cooks; seconds chopped
        internal string Plating;                               // "plate" or "glass"
        internal bool Stacked;                                 // the top plate of a pile: food can go on it where it lies
        internal int Pile = 1;                                 // the plates in the pile, this one too
        internal bool HeldByHuman, Flying;
        internal PreparationContainer Prep;

        internal GameObject Go { get { return this; } }
        internal Thing Box { get { return this; } }
        internal List<AssembledDefinitionNode> GetContents() { return In; }
        internal int Count { get { return In.Count; } }
        internal Vector3 Pos { get { return transform.position; } }
        internal bool Loose { get { return On == null && HeldBy == null; } }
        internal PlayerControls Holder { get { return HeldBy != null ? HeldBy.Chef : null; } }
        internal bool Ruined { get { return Progress > 2f || Mixed > 2f; } }
        internal bool Cold { get { return false; } }           // no fires here
        internal bool Busy { get { return On != null && (On.Kind == Spot.Cooker ? Progress < 1f : On.Kind == Spot.Mixer && Mixed < 1f); } }

        internal void Empty() { In.Clear(); Progress = Mixed = 0f; }
        internal void Add(AssembledDefinitionNode food)
        {
            In.Add(food);
            Progress = Mathf.Min(Progress, 1f) * 0.5f;         // the game halves both
            Mixed = Mathf.Min(Mixed, 1f) * 0.5f;
        }

        /// <summary>What the game reads it as: a food itself, what lies on a plate or raw in a pot, or what the pot has made of it.</summary>
        internal AssembledDefinitionNode Compose()
        {
            if (In.Count == 0) return Kind == Kind.Food ? ChopsInto : null;
            List<AssembledDefinitionNode> parts = Mixed < 1f ? In : new List<AssembledDefinitionNode> { Kitchen.Make("mix", In) };
            return Kitchen.Make(Progress < 1f ? "plate" : Cook.AccessCookingType.m_uID, parts);
        }

        /// <summary>What goes from here into that plate or pot: a food, what a pot has made, a bowl's batter into a pot, or nothing (null).</summary>
        internal AssembledDefinitionNode GivesTo(Thing into)
        {
            bool done = Cook != null && into.Kind == Kind.Plate ? Progress >= 1f : Mixed >= 1f;
            return Kind == Kind.Food || (done && !Ruined) ? Compose() : null;
        }

        internal bool Takes(AssembledDefinitionNode food)
        {
            if (Kind == Kind.Plate) return Kitchen.PlateTakes(this, food);
            bool baking = Mix != null && On.Kind == Spot.Cooker;   // nothing goes into a bowl in the oven
            return Lets != null && Lets.Contains(food.Key) && In.Count < Most && !Ruined && !baking;
        }
    }

    class Ticket { internal int Index; internal OrderID Id; internal OrderDefinitionNode Def; internal AssembledDefinitionNode Simple; internal float Remaining; }

    internal static partial class Kitchen   // the other part, the rules for food, run.sh cuts out of the mod's own Kitchen.cs
    {
        internal const float Frame = 1f / 55f;      // seconds: the frames of the game in the traces
        private const float OrderLife = 300f;       // seconds
        private const int Board = 8;                // orders on the board

        internal static readonly List<Station> Stations = new List<Station>();
        internal static List<Station> Larder { get { return Stations; } }   // no backpacks here
        internal static readonly List<Thing> Things = new List<Thing>();
        internal static readonly List<Ticket> Tickets = new List<Ticket>();
        internal static readonly List<Vector3> Fires = new List<Vector3>();
        internal static readonly List<PlayerControls> Humans = new List<PlayerControls>();
        internal static readonly ServerKitchenFlowControllerBase Flow = new ServerKitchenFlowControllerBase();
        internal static readonly ServerOrderControllerBase Orders = new ServerOrderControllerBase();
        internal static readonly List<OrderDefinitionNode> Dishes = new List<OrderDefinitionNode>();
        internal static TeamMonitor.TeamScoreStats Score;
        internal static float RoundLeft;
        internal static int CleanPlates, StationsGen;
        internal static readonly List<KeyValuePair<Vector3, float>> Stirred = new List<KeyValuePair<Vector3, float>>();   // nothing moves here
        internal static bool Trace;

        private static readonly List<string> Rows = new List<string>(), Zones = new List<string>();
        private static readonly Dictionary<char, string> Crates = new Dictionary<char, string>();
        private static readonly Dictionary<string, string[]> Takes = new Dictionary<string, string[]>();   // "3pan": what the pans of zone 3 take
        private static readonly Dictionary<char, string> Pots = new Dictionary<char, string>
            { { 'H', "pot" }, { 'P', "pan" }, { 'G', "steam" }, { 'Y', "grill" }, { 'F', "fry" }, { 'M', "mix" }, { 'L', "blend" }, { 'J', "griddle" }, { 'D', "roast" } };
        // the foods that are not chopped: their items in the game have no WorkableItem
        private static readonly HashSet<string> Whole = new HashSet<string> { "Rice", "Noodles", "Pasta", "Seaweed", "Egg", "Flour", "Milk", "Beans" };
        private static readonly List<KeyValuePair<float, Station>> Returning = Flow.m_plateReturnController.m_platesToReturn;
        private static List<OrderDefinitionNode> s_menu;   // what is ordered this round, and what of it still comes before anything comes again
        private static readonly List<OrderDefinitionNode> Deck = new List<OrderDefinitionNode>();
        private static Random s_dealer;
        private static uint s_orders;

        internal static int Width { get { return Rows[0].Length; } }
        internal static int Height { get { return Rows.Count; } }
        internal static bool Floor(int c, int r) { return c >= 0 && r >= 0 && c < Width && r < Height && ".1234".IndexOf(Rows[r][c]) >= 0; }
        internal static Vector3 Tile(int c, int r) { return new Vector3((c - Width / 2) * 1.2f, 0f, (Height / 2 - r) * 1.2f); }
        internal static void Log(string line) { if (Trace) Console.WriteLine("{0,7:F2}  {1}", Time.time, line); }

        // --- the level --------------------------------------------------------------------------------------

        internal static void Load(string path)
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string kind = line.Split(' ')[0], rest = line.Substring(kind.Length + 1);
                string[] f = rest.Split(new[] { ' ' }, kind == "takes" ? 4 : 5);
                if (kind == "row") Rows.Add(rest);
                else if (kind == "zone") Zones.Add(rest);
                else if (kind == "crate") Crates[f[0][0]] = f[1];
                else if (kind == "takes") Takes[f[0] + f[1]] = f;
                else Dishes.Add(new OrderDefinitionNode
                    { name = f[0], Zone = f[1], Score = int.Parse(f[2]), m_platingStep = f[3] == "1" ? "glass" : "plate", Simple = Parse(f[4]) });
            }
            RecipeList.Entry[] all = Dishes.Select(d => new RecipeList.Entry { m_order = d }).ToArray();
            Orders.m_roundData = new RoundData { m_recipes = new RecipeList { m_recipes = all } };
            Orders.m_roundInstanceData = new RoundInstance();
            Orders.m_maxOrdersAllowed = Board;
        }

        // "(pan (mix Flour Egg))"
        private static AssembledDefinitionNode Parse(string food)
        {
            return Parse(new Queue<string>(food.Replace("(", "( ").Replace(")", " )").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)));
        }

        private static AssembledDefinitionNode Parse(Queue<string> words)
        {
            string word = words.Dequeue();
            if (word != "(") return new IngredientAssembledNode(new OrderDefinitionNode { name = word });
            string step = words.Dequeue();
            var parts = new List<AssembledDefinitionNode>();
            while (words.Peek() != ")") parts.Add(Parse(words));
            words.Dequeue();
            return Make(step, parts);
        }

        /// <summary>A food of these parts. One part alone on a plate is just that part; the game does not ask which machine mixed them.</summary>
        internal static AssembledDefinitionNode Make(string step, List<AssembledDefinitionNode> parts)
        {
            if (step == "plate" && parts.Count == 1) return parts[0];
            if (step == "blend") step = "mix";
            CompositeAssembledNode food = step == "plate" ? new CompositeAssembledNode() : step == "mix" ? new MixedCompositeAssembledNode()
                : (CompositeAssembledNode)new CookedCompositeAssembledNode { m_cookingStep = new CookingStepData { m_uID = step } };
            food.m_composition = parts.ToArray();
            food.Key = step + "(" + string.Join("+", parts.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal)) + ")";
            return food;
        }

        /// <summary>A new round: every station with what it starts with, the chefs, and the first orders of this menu.</summary>
        internal static void Open(int bots, int seed, List<OrderDefinitionNode> menu)
        {
            Stations.Clear(); Things.Clear(); Tickets.Clear(); Returning.Clear(); Deck.Clear(); Team.Bots.Clear();
            Score = new TeamMonitor.TeamScoreStats();
            s_menu = menu;
            s_dealer = new Random(seed);
            for (int i = 0; i < bots; i++) Team.Bots.Add(new Bot(i));
            for (int r = Height - 1; r >= 0; r--)   // from the last to the first, as the game listed them: it decides between equally good ones
                for (int c = Width - 1; c >= 0; c--)
                    if (Rows[r][c] >= '1' && Rows[r][c] < '1' + bots) Team.Bots[Rows[r][c] - '1'].At = Tile(c, r);
                    else if (!Floor(c, r) && " Kxn".IndexOf(Rows[r][c]) < 0) Stations.Add(Build(c, r));   // K: a corner; x, n: the second tile of a pass
            Deal();
        }

        private static Station Build(int c, int r)
        {
            char ch = Rows[r][c];
            var s = new Station { Cell = new GridIndex(c, 0, r), Pos = Tile(c, r) };
            Thing item = null;
            string name;   // of a crate's food or a pot
            if (Crates.TryGetValue(ch, out name))
            {
                s.Kind = Spot.Crate;
                s.Gives = Parse(name);
                s.GivesChop = !Whole.Contains(name);
                s.Crate = new PickupItemSpawner { m_itemPrefab = NewFood(s) };
            }
            else if (Pots.TryGetValue(ch, out name))
            {
                item = NewPot(name, Zones[r][c]);
                s.Kind = item.Mix != null ? Spot.Mixer : Spot.Cooker;
                if (item.Mix == null) s.CookType = item.Cook.Heat;
                s.Coals = ch == 'Y';
            }
            else switch (ch)
            {
                case 'C': case 'Z': break;
                case 'B': s.Kind = Spot.Board; break;
                case 'T': s.Kind = Spot.Bin; break;
                case 'O': s.Kind = Spot.Cooker; s.CookType = CookingStationType.Oven; break;
                case 'E': item = new Thing { name = "extinguisher", Kind = Kind.Extinguisher }; break;
                case 'Q': item = NewPlate("plate", 9); break;
                case 'q': item = NewPlate("glass", 5); break;
                case '*': item = NewPlate("plate", 1); item.Stacked = false; break;   // a plate by itself
                case 'R': s.Kind = Spot.Return; s.Plating = "plate"; break;
                case 'r': s.Kind = Spot.Return; s.Plating = "glass"; break;
                case 'X': case 'N':   // two tiles wide, the second one to the east or south: the planner finds its cells by its shape
                    bool east = c + 1 < Width && Rows[r][c + 1] == char.ToLower(ch);
                    s.Kind = Spot.Pass;
                    s.OnGrid = false;
                    s.Pos = (s.Pos + (east ? Tile(c + 1, r) : Tile(c, r + 1))) * 0.5f;
                    s.Go.colliders = new[] { new Collider { bounds = new Bounds(s.Pos, new Vector3(east ? 2.4f : 1.2f, 1f, east ? 1.2f : 2.4f)) } };
                    break;
                default: throw new Exception("no station is known for '" + ch + "' in column " + c + ", row " + r);
            }
            s.Go.name = (name ?? s.Kind.ToString()) + "(" + c + "," + r + ")";
            if (item != null) { Things.Add(item); Put(item, s); }
            return s;
        }

        private static Thing NewPot(string step, char zone)
        {
            string[] takes;
            if (!Takes.TryGetValue(zone + step, out takes)) throw new Exception("no dish of zone " + zone + " needs its " + step);
            var pot = new Thing { name = step, Kind = step == "blend" ? Kind.Bowl : Kind.Vessel, Most = int.Parse(takes[2]) };
            pot.Lets = new HashSet<string>(takes[3].Split(';').Select(f => Parse(f).Key));
            if (step == "mix" || step == "blend") pot.Mix = new ServerMixingHandler { Bowl = pot };
            if (step == "blend") return pot;
            if (step == "mix") step = "bake";   // its batter goes into the oven in the same bowl
            CookingStationType heat = step == "bake" || step == "roast" ? CookingStationType.Oven : step == "fry" ? CookingStationType.Fryer : CookingStationType.Stove;
            pot.Cook = new ServerCookingHandler { AccessCookingType = new CookingStepData { m_uID = step }, Heat = heat };
            pot.Time = heat == CookingStationType.Stove || step == "roast" ? 12f : 10f;
            return pot;
        }

        private static Thing NewFood(Station crate)
        {
            return new Thing { name = crate.Gives.Key, Kind = crate.GivesChop ? Kind.Raw : Kind.Food, ChopsInto = crate.Gives };
        }

        private static Thing NewPlate(string plating, int pile)
        {
            return new Thing { name = plating, Kind = Kind.Plate, Plating = plating, Stacked = true, Pile = pile };
        }

        // --- presses ----------------------------------------------------------------------------------------

        private static void Leave(Thing t)
        {
            if (t.On != null) t.On.Item = null;
            if (t.HeldBy != null) t.HeldBy.Hand = null;
            t.On = null;
            t.HeldBy = null;
        }

        private static void Put(Thing t, Station s) { Leave(t); t.On = s; s.Item = t; t.transform = s.Go.transform; }
        private static void Destroy(Thing t) { Leave(t); Things.Remove(t); }

        /// <summary>A press with empty hands: what the bot then holds, or null.</summary>
        internal static Thing Take(Bot bot, Station s)
        {
            Thing t = s.Item;
            if (t == null && s.Kind != Spot.Crate) return null;
            if (t == null) Things.Add(t = NewFood(s));
            Leave(t);
            if (t.Stacked)   // off a pile: the rest stays there
            {
                int i = Things.IndexOf(t);
                Things.RemoveAt(i);
                Things.Add(t);
                if (t.Pile > 1) { Things.Insert(i, NewPlate(t.Plating, t.Pile - 1)); Put(Things[i], s); }
                t.Stacked = false;
                t.Pile = 1;
            }
            t.HeldBy = bot;
            t.transform = bot.Chef.transform;
            return bot.Hand = t;
        }

        /// <summary>A press with something in hand; false: the game refuses it.</summary>
        internal static bool Place(Bot bot, Station s)
        {
            Thing held = bot.Hand, there = s.Item;
            if (s.Kind == Spot.Pass) return Serve(held, s);
            if (s.Kind == Spot.Bin)
            {
                if (held.Kind != Kind.Plate && held.Lets == null) { Destroy(held); return true; }
                bool full = held.Count > 0;
                held.Empty();   // plates and pots stay in hand
                return full;
            }
            if (there == null)
            {
                bool cooks = held.Cook != null && held.Cook.Heat == s.CookType && (held.Mix == null || held.Mixed >= 1f);
                bool fits = s.Kind == Spot.Cooker ? cooks : s.Kind == Spot.Mixer ? held.Mix != null : s.Kind != Spot.Return;
                if (fits) Put(held, s);
                return fits;
            }
            // a plate in hand takes the food there (ServerPlacementContainer.HandlePlacement); else what is in hand goes into what is there
            bool scoop = held.Kind == Kind.Plate && there.Kind != Kind.Plate;
            Thing from = scoop ? there : held, into = scoop ? held : there;
            AssembledDefinitionNode food = from.GivesTo(into);
            if (food == null || !into.Takes(food)) return false;
            into.Add(food);
            if (from.Kind != Kind.Food) { from.Empty(); return true; }
            Destroy(from);
            if (scoop) Put(held, s);   // the plate slides under it (AttachStation.CanPlaceUnder)
            return true;
        }

        /// <summary>The order the game gives this dish to: of those for it, the one with the least time left.</summary>
        internal static Ticket OrderFor(Thing plate)
        {
            AssembledDefinitionNode dish = plate.Compose();
            return Tickets.Where(t => PlateFor(plate, t) && Same(dish, t.Simple)).OrderBy(t => t.Remaining).FirstOrDefault();
        }

        private static bool Serve(Thing plate, Station pass)
        {
            Ticket t = OrderFor(plate);
            if (t == null) return false;
            // the tip is by the time left, times the combo; the leftmost order raises the combo, any other ends it
            float left = t.Remaining / OrderLife;
            Score.Score += t.Def.Score + (left > 0.66f ? 8 : left > 0.33f ? 5 : 3) * Math.Max(Score.TotalMultiplier, 1);
            Score.TotalMultiplier = t == Tickets[0] ? Math.Min(4, Score.TotalMultiplier + 1) : 0;
            Score.Dishes++;
            Log("SERVED " + t.Def.name + ", order " + (Tickets.IndexOf(t) + 1) + ": score " + Score.Score + ", combo x" + Score.TotalMultiplier);
            Tickets.Remove(t);
            Destroy(plate);
            // back to the nearest return of its kind; of two as near the first on the map, as build_market.py pairs them
            Func<Station, double> far = s => Math.Pow(s.Cell.X - pass.Cell.X, 2) + Math.Pow(s.Cell.Z - pass.Cell.Z, 2);
            Station back = Stations.Where(s => s.Plating == plate.Plating).OrderByDescending(far).Last();
            Returning.Add(new KeyValuePair<float, Station>(Time.time + (Team.Bots.Count <= 2 ? 7f : 6f), back));
            Deal();
            return true;
        }

        private static void Deal()
        {
            while (Tickets.Count < Math.Min(Board, s_menu.Count))
            {
                if (Deck.Count == 0) Deck.AddRange(s_menu);
                OrderDefinitionNode dish = Deck[s_dealer.Next(Deck.Count)];
                Deck.Remove(dish);
                Tickets.Add(new Ticket { Id = new OrderID { m_id = ++s_orders }, Def = dish, Simple = dish.Simple, Remaining = OrderLife });
            }
        }

        /// <summary>One frame of what goes on by itself: the heat, the plates on their way back, the orders' clocks.</summary>
        internal static void Tick()
        {
            foreach (Station s in Stations)
            {
                Thing pot = s.Item;
                if (pot == null || pot.Count == 0) continue;
                bool was = pot.Ruined;
                if (s.Kind == Spot.Cooker) pot.Progress += Frame / pot.Time * (s.Coals ? 0.33f : 1f);   // the bots don't use bellows
                if (s.Kind == Spot.Mixer) pot.Mixed += Frame / pot.Mix.AccessMixingTime;
                if (pot.Ruined && !was) { Score.Burnt++; Log("BURNT " + pot + " on " + s); }
            }
            for (int i = Returning.Count - 1; i >= 0; i--)
            {
                Station s = Returning[i].Value;
                if (Returning[i].Key > Time.time) continue;
                Returning.RemoveAt(i);
                if (s.Item != null) { s.Item.Pile++; continue; }
                Things.Add(NewPlate(s.Plating, 1));
                Put(Things.Last(), s);
            }
            foreach (Ticket t in Tickets)
            {
                t.Remaining -= Frame;
                if (t.Remaining > 0f) continue;
                t.Remaining = OrderLife;   // it stays on the board
                Score.Score -= 30;
                Score.TotalMultiplier = 0;
                Score.Expired++;
            }
        }

        // --- what the planner asks --------------------------------------------------------------------------

        internal static void Refresh()
        {
            CleanPlates = Things.Where(t => t.Kind == Kind.Plate && (t.Stacked || t.Count == 0)).Sum(t => t.Pile);
            foreach (Thing t in Things) t.Node = t.Compose();
            for (int i = 0; i < Tickets.Count; i++) Tickets[i].Index = i;
        }

        internal static void Reset() { }
        internal static bool Live() { return true; }
        internal static bool CanPress(Station s, PlayerControls chef) { return false; }
        internal static GameObject Held(PlayerControls chef) { return Team.Bots.Find(b => b.Chef == chef).Hand; }
        internal static Thing ThingOf(GameObject go) { return (Thing)go; }
        internal static GameObject TopPlate(ServerCleanPlateStack pile) { return pile.Top; }
        internal static bool CanWash(Thing gun, Thing dirty) { return false; }   // no water guns here
        internal static bool Washes(Station sink, Thing dirty) { return true; }
        internal static bool Aims(PlayerControls chef, Vector3 from, Station s) { return true; }
        internal static ServerCleanPlateStack CleanStackOn(Station s)
        {
            return s.Item != null && s.Item.Stacked ? new ServerCleanPlateStack { Top = s.Item } : null;
        }
        internal static int SinkPlates(Station s) { return 0; }
        internal static bool Heats(Station s, Thing v) { return s.Kind == Spot.Cooker && v.Cook != null && v.Cook.Heat == s.CookType; }
        internal static float HeatFor(Thing v) { return 0f; }   // no fire here burns down
        internal static AssembledDefinitionNode Recipe(OrderDefinitionNode dish) { return dish.Simple; }
        private static AssembledDefinitionNode Simple(AssembledDefinitionNode n) { return n; }
        internal static bool PlateFor(Thing plate, Ticket t) { return plate.Plating == t.Def.m_platingStep; }
        internal static bool StackFor(ServerCleanPlateStack pile, Ticket t) { return PlateFor(pile.Top, t); }
        internal static bool PlateTakes(Thing plate, GameObject item) { return PlateTakes(plate, ((Thing)item).Compose()); }

        // the parts of a dish in any order, as with PlatePartialPlating in the player's game
        internal static bool PlateTakes(Thing plate, AssembledDefinitionNode part)
        {
            if (part == null) return false;
            AssembledDefinitionNode with = Make("plate", new List<AssembledDefinitionNode>(plate.In) { part });
            return Dishes.Exists(d => d.m_platingStep == plate.Plating && CanBecome(with, d.Simple, true));
        }

        /// <summary>A press at this pot with this plate in hand puts the plate's food into the pot: the game tries that first.</summary>
        internal static bool PoursInto(Thing plate, Thing pot) { return plate.In.TrueForAll(n => LetsIn(pot, n)); }

        internal static bool LetsIn(Thing pot, AssembledDefinitionNode part)
        {
            AssembledDefinitionNode[] parts = Slots(part);
            if (pot.Mix != null && parts.Length == 1 && parts[0] is MixedCompositeAssembledNode) parts = Slots(parts[0]);   // it mixes its own batter
            return Array.TrueForAll(parts, n => pot.Lets.Contains(n.Key));
        }
    }
}
