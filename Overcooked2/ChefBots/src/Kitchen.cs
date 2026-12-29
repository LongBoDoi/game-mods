using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using OrderController;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace ChefBots
{
    internal enum Spot { Counter, Crate, Board, Cooker, Mixer, Pass, Return, Sink, Rack, Bin, Other, Conveyor, Switch, Blade }   // Blade: a slot of a guillotine, a machine that chops at the press of a button

    /// <summary>A place a chef works at: what it is, where to stand, and (each tick) what sits on it.</summary>
    internal sealed class Station
    {
        internal Spot Kind;
        internal GameObject Go;
        internal GameObject Target;               // what the chef's scan returns for it
        internal ServerAttachStation Attach;
        internal GridManager Grid;
        internal GridIndex Cell;
        internal bool OnGrid;
        internal Vector3 Pos;
        internal CookingStationType CookType = CookingStationType.Invalid;
        internal ServerHeatedStation Heat;        // a fire that burns down: a campfire or barbecue (the bellows), or a furnace that heats ovens from afar (coal)
        internal ServerCookingHandler Pot;        // the big pot on a floor burner, station and pot in one: no chef lifts it, food and plates come to it
        internal ServerWashingStation Sink;
        internal PickupItemSpawner Crate;
        internal AssembledDefinitionNode Gives;  // crate: what it gives, chopped when it chops
        internal bool GivesChop;
        internal bool GivesBase;                  // chopped, it is a base that is filled, then cooked whole (pizza dough)
        internal ServerFlammable Flammable;
        internal readonly List<int> Stand = new List<int>();
        internal int Over, Overs;                 // how many of them, the last ones, are on other floors that lie beside it for now; and how often those changed
        internal readonly List<int> Quay = new List<int>();      // the cells that lie there, the ones it can't be used from too
        internal int Clock = -1;                  // the game's timed animation that moves it (Nav's clock), or -1
        internal int Moved;                       // counts its moves: a bot heading there looks at its spots again
        internal Vector3 At;                      // its own spot when last followed
        internal bool Going;                      // it had moved since the look before
        internal int Deck = -1;                   // the floor that carries it and its stand spots (Nav's piece), or -1
        internal Reel Reel;                       // the animation that moves it, read ahead, or null
        internal Block Block;                     // the steered block it stands on, or null
        internal readonly List<Stop> Stops = new List<Stop>();   // where it will be (Brain.Foresee); empty: not known, or it stands
        internal readonly List<Stop> Read = new List<Stop>();    // the same as read so far: up to step ReadTo of the Reel's reading ReadGen
        internal int ReadTo, ReadGen;
        internal float StoodAt;                   // when its spots were last worked out
        internal readonly HashSet<Station> With = new HashSet<Station>();   // what a chef has had in reach along with it (Along.cs)
        internal ServerConveyorStation Belt;      // a belt cell: it hands what is on it to Next, Speed cells a second
        internal float Speed = 1f;
        internal Station Next, Alt;               // Alt: the other way it has gone (a turntable)
        internal bool Lost;                       // what it hands on is gone (a bin, a portal)
        internal Interactable Lit;                // a button: lit while it can be pressed
        internal readonly List<Station> Moves = new List<Station>();   // the belts a button turns
        internal float PressedAt = -99f;
        internal float LedAt = -99f;              // a belt: when it last had a Next
        internal GameObject Machine;              // a guillotine's slot: the guillotine, which chops what lies in all its slots at one blow,
        internal Station Button;                  // and the button that sets it off
        internal float Passed = -99f;             // a bot last handed something over it, to one on the other side,
        internal Bot Giver;                       // and which
        internal int Presses;                     // by bots, since something moved (Shift)
        internal Backpack Pack;                   // a backpack: it gives food as a crate does, from the back of the chef who wears it

        /// <summary>The chef who wears this backpack; null while it lies on the floor.</summary>
        internal PlayerControls Wearer { get { return Pack != null ? Go.GetComponentInParent<PlayerControls>() : null; } }

        // per tick
        internal GameObject Item;
        internal GameObject Pile;     // Item is a clean pile the counter never took up: a press takes from the pile itself
        internal bool Fire;
        internal PlayerControls BusyBy;           // a chef working it (chop, wash) or a player who just turned to it
        internal bool Shut;                       // a player stands in front of every spot it has, or no chef gets to it any more (set by the planner)
        internal bool Turning;                    // a turntable mid-turn: nothing comes on or goes off it

        internal bool Free { get { return Item == null && !Fire; } }

        // read ahead, it never stands still, and no chef rides on it: what is laid there is out of reach before long
        internal bool Drifts { get { return Deck < 0 && Stops.Count > 0 && !Stops.Exists(p => p.To - p.From > 2f); } }
        internal bool Chops { get { return Kind == Spot.Board || Kind == Spot.Blade; } }

        public override string ToString() { return Kind + ":" + (Go != null ? Go.name : "?"); }
    }

    internal enum Kind { Plate, CleanStack, DirtyStack, Vessel, Bowl, Raw, Food, Extinguisher, Bellows, Ladle, Can, Other }

    /// <summary>Something a chef can carry, as it is this tick.</summary>
    internal sealed class Thing
    {
        internal GameObject Go;
        internal Kind Kind;
        internal Station On;
        internal PlayerControls Holder;
        internal Bot HeldBy;                      // Holder when it is a bot
        internal bool Loose;
        internal bool Flying;                     // thrown: still supply, nobody fetches it till it lands
        internal AssembledDefinitionNode Node;    // simplified
        internal AssembledDefinitionNode ChopsInto;
        internal float Cut;                       // how far it is chopped: once begun, the game lets nobody lift it off its board till it is done
        internal ServerCookingHandler Cook;
        internal ServerMixingHandler Mix;
        internal ServerIngredientContainer Box;
        internal PreparationContainer Prep;       // a base that cooks whole: its own ingredient is one of its parts, though not in its box
        internal Plate Plate;
        internal ServerPlate ServerPlate;
        internal float Progress;                  // cooking progress in units of its time (1 = done, 2 = burnt)
        internal float Mixed;                     // the same for mixing
        internal float Time = 10f;
        internal bool Ruined;
        internal bool Cold;                       // full, but its stove or mixer is off: it burned as the pot got its food, and runs only once the pot is set down anew
        internal int Count;                       // contents
        internal bool Stacked;                    // the top plate of a clean stack: a press on its station (On) plates onto it
        internal float OnSince;                   // on a belt: when it came onto that cell

        internal bool HeldByHuman { get { return Holder != null && HeldBy == null; } }
        internal Vector3 Pos { get { return Go.transform.position; } }

        public override string ToString() { return Go != null ? Go.name : "?"; }
    }

    internal sealed class Ticket
    {
        internal int Index;
        internal OrderID Id;
        internal OrderDefinitionNode Def;
        internal AssembledDefinitionNode Simple;
        internal float Remaining, Lifetime;
    }

    /// <summary>
    /// The kitchen as the bots see it: stations, carried things and tickets, read from the host's own state
    /// a few times a second. Every rule question (may this go on that plate, would this press place it) goes to
    /// the game's own functions, so other mods' rule changes apply to the bots too.
    /// </summary>
    internal static partial class Kitchen
    {
        internal static readonly List<Station> Stations = new List<Station>();
        internal static readonly List<Thing> Things = new List<Thing>();
        internal static readonly List<Ticket> Tickets = new List<Ticket>();
        internal static readonly List<Vector3> Fires = new List<Vector3>();
        internal static readonly List<PlayerControls> Humans = new List<PlayerControls>();
        internal static readonly List<Station> Packs = new List<Station>();   // the backpacks. No stations: they go about with their chefs, and nothing is put on them
        internal static ServerKitchenFlowControllerBase Flow;
        internal static ServerOrderControllerBase Orders;
        internal static TeamMonitor.TeamScoreStats Score;
        internal static float RoundLeft = float.MaxValue;
        internal static int CleanPlates;           // empty plates free to use, stacks included

        private static readonly Dictionary<GameObject, Station> s_byItem = new Dictionary<GameObject, Station>();
        private static readonly Dictionary<GameObject, PlayerControls> s_held = new Dictionary<GameObject, PlayerControls>();
        private static readonly Dictionary<int, AssembledDefinitionNode> s_orderCache = new Dictionary<int, AssembledDefinitionNode>();
        private static readonly Dictionary<int, AssembledDefinitionNode> s_prefabCache = new Dictionary<int, AssembledDefinitionNode>();
        private static float s_stationsAt = -100f;
        private static readonly Dictionary<PlayerControls, KeyValuePair<GameObject, float>> s_facing = new Dictionary<PlayerControls, KeyValuePair<GameObject, float>>();

        /// <summary>Counts station scans: the planner works out where to stand again after each.</summary>
        internal static int StationsGen;

        /// <summary>Where a station came from or got to a moment ago, and until when what is round there is looked at again.</summary>
        internal static readonly List<KeyValuePair<Vector3, float>> Stirred = new List<KeyValuePair<Vector3, float>>();

        private static readonly FieldInfo ActiveF = AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders");
        private static readonly FieldInfo TimeLimitF = AccessTools.Field(typeof(ServerRoundTimer), "m_timeLimit");
        private static readonly FieldInfo SinkPlatesF = AccessTools.Field(typeof(ServerWashingStation), "m_plateCount");
        private static readonly FieldInfo SpeedF = AccessTools.Field(typeof(ServerCookingStation), "m_cookingSpeed");
        private static readonly FieldInfo LitF = AccessTools.Field(typeof(ServerCookingStation), "m_isTurnedOn");
        private static readonly MethodInfo CanCookM = AccessTools.Method(typeof(ServerCookingStation), "CanCook");
        private static readonly FieldInfo MixerOnF = AccessTools.Field(typeof(ServerMixingStation), "m_bMixerOn");
        private static readonly FieldInfo HeatF = AccessTools.Field(typeof(ServerHeatedStation), "m_heatValue");

        internal static void Reset()
        {
            Stations.Clear();
            Things.Clear();
            Tickets.Clear();
            Fires.Clear();
            Humans.Clear();
            s_byItem.Clear();
            s_held.Clear();
            s_orderCache.Clear();
            s_prefabCache.Clear();
            s_facing.Clear();
            Packs.Clear();
            Stirred.Clear();
            s_tray = null;
            s_onTray.Clear();
            Reel.Reset();
            Flow = null;
            Orders = null;
            Score = null;
            s_stationsAt = -100f;
        }

        /// <summary>The round is on and this machine runs it.</summary>
        internal static bool Live()
        {
            if (Flow == null) Flow = UnityEngine.Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
            return Flow != null && Flow.InRound;
        }

        /// <summary>Stations change rarely (counters that slide in or out): looked at again every few seconds.</summary>
        internal static bool StationsStale() { return UnityEngine.Time.time - s_stationsAt > 5f; }

        internal static void Refresh()
        {
            ReadHumans();   // first: Nav.Fit asks where they are
            if (StationsStale()) ScanStations();
            ReadStations();
            ReadThings();
            ReadOrders();
        }

        // --- stations ---------------------------------------------------------------------------------------

        private static void ScanStations()
        {
            s_stationsAt = UnityEngine.Time.time;
            StationsGen++;
            var old = new Dictionary<GameObject, Station>();
            foreach (Station s in Stations) if (s.Go != null) old[s.Go] = s;
            Stations.Clear();
            var racks = new HashSet<GameObject>();
            foreach (ServerWashingStation w in Synced<ServerWashingStation>())
            {
                WashingStation sink = w.GetComponent<WashingStation>();
                if (sink != null && sink.m_dryingStation != null) racks.Add(sink.m_dryingStation.gameObject);
            }
            var done = new HashSet<GameObject>();
            foreach (ServerAttachStation a in Synced<ServerAttachStation>())
            {
                GameObject go = a.gameObject;
                if (!done.Add(go)) continue;
                Transform up = go.transform.parent;
                if (up != null && up.GetComponentInParent<ServerCarryableItem>() != null) continue;   // a tray's slot
                if (go.GetComponent<ServerCarryableItem>() != null) continue;
                Station known;
                if (old.TryGetValue(go, out known)) { Place(known); Stations.Add(known); }   // the same object: jobs point at it
                else Stations.Add(Make(go, a, racks));
            }
            foreach (ServerCookableContainer pot in Synced<ServerCookableContainer>())   // by its container: an empty pot's cooking script is off
            {
                GameObject go = pot.gameObject;
                if (go.GetComponent<ServerCarryableItem>() != null) continue;
                Station s;
                if (old.TryGetValue(go, out s)) Place(s); else s = Make(go, null, racks);
                Stations.Add(s);
            }
            foreach (ServerInteractable lever in Synced<ServerInteractable>())   // a button nothing can be laid on
            {
                GameObject go = lever.gameObject;
                if ((go.GetComponent<ToggleSwitchCosmeticDecisions>() == null && go.GetComponent<SwitchCosmeticDecisions>() == null) || !done.Add(go)) continue;
                Station s;
                if (old.TryGetValue(go, out s)) Place(s); else s = Make(go, null, racks);
                Stations.Add(s);
            }
            foreach (ServerHeatedStation fire in Synced<ServerHeatedStation>())   // a furnace: coal goes in, nothing is laid on it
            {
                GameObject go = fire.gameObject;
                if (!done.Add(go)) continue;
                Station s;
                if (old.TryGetValue(go, out s)) Place(s); else s = Make(go, null, racks);
                Stations.Add(s);
            }
            if (Brain.Nav != null) Brain.Nav.Fit(Stations);
            Wire();
            foreach (ServerBackpack b in Synced<ServerBackpack>())
            {
                GameObject go = b.gameObject;
                if (Packs.Exists(p => p.Go == go)) continue;
                var pack = new Station { Kind = Spot.Crate, Go = go, Target = go, Pack = go.GetComponent<Backpack>(), Crate = go.GetComponent<PickupItemSpawner>(), Going = true };   // Going: a bot turns to where it is this moment
                Packs.Add(pack);
                ReadCrate(pack);
                if (Brain.Trace) Plugin.Log.LogInfo("ba lô " + go.name + " ở " + go.transform.position.ToString("F1") + ", cho " + Brain.Name(pack.Gives) + (pack.GivesChop ? " (thái)" : ""));
            }
        }

        /// <summary>All that gives food: the crates (among the stations), then the backpacks.</summary>
        internal static IEnumerable<Station> Larder
        {
            get
            {
                foreach (Station s in Stations) yield return s;
                foreach (Station p in Packs) yield return p;
            }
        }

        /// <summary>The backpack on this chef's back, or null.</summary>
        internal static Station PackOf(PlayerControls chef)
        {
            foreach (Station p in Packs) if (p.Wearer == chef) return p;
            return null;
        }

        private static void ReadCrate(Station s)
        {
            GameObject prefab = s.Crate != null ? s.Crate.m_itemPrefab : null;
            s.GivesChop = prefab != null && prefab.GetComponent<WorkableItem>() != null && prefab.GetComponent<WorkableItem>().GetNextPrefab() != null;
            s.GivesBase = s.GivesChop && BakesWhole(prefab.GetComponent<WorkableItem>().GetNextPrefab());
            s.Gives = PrefabNode(prefab);
        }

        private static Station Make(GameObject go, ServerAttachStation attach, HashSet<GameObject> racks)
        {
            var s = new Station { Go = go, Attach = attach, At = go.transform.position, Pot = attach == null ? go.GetComponent<ServerCookingHandler>() : null };
            s.Flammable = go.GetComponent<ServerFlammable>();
            s.Heat = go.GetComponent<ServerHeatedStation>();
            Place(s);
            s.Clock = Brain.Nav != null ? Brain.Nav.ClockOf(go.transform) : -1;
            s.Deck = Brain.Nav != null ? Brain.Nav.DeckOf(go.transform) : -1;
            CookingStation cook;
            if (s.Pot != null) s.Kind = Spot.Cooker;
            else if (go.GetComponent<PlateStation>() != null) s.Kind = Spot.Pass;
            else if ((s.Sink = go.GetComponent<ServerWashingStation>()) != null || go.GetComponent<WashingStation>() != null) s.Kind = Spot.Sink;
            else if (go.GetComponent<PlateReturnStation>() != null) s.Kind = racks.Contains(go) ? Spot.Rack : Spot.Return;
            else if (go.GetComponent<RubbishBin>() != null) s.Kind = Spot.Bin;
            else if (go.GetComponent<ConveyorStation>() != null) { s.Kind = Spot.Conveyor; s.Belt = go.GetComponent<ServerConveyorStation>(); s.Speed = Mathf.Max(0.05f, go.GetComponent<ConveyorStation>().m_conveySpeed); }
            else if (go.GetComponent<SwitchStation>() != null || go.GetComponent<ToggleSwitchCosmeticDecisions>() != null || go.GetComponent<SwitchCosmeticDecisions>() != null) { s.Kind = Spot.Switch; s.Lit = go.GetComponent<Interactable>(); }
            else if (go.GetComponent<Workstation>() != null) s.Kind = Spot.Board;
            else if ((cook = go.GetComponent<CookingStation>()) != null) { s.Kind = Spot.Cooker; s.CookType = cook.m_stationType; }
            else if (go.GetComponent<MixingStation>() != null) s.Kind = Spot.Mixer;
            else if ((s.Crate = go.GetComponent<PickupItemSpawner>()) != null) s.Kind = Spot.Crate;
            else if (go.GetComponent<HeatedStation>() != null || go.GetComponent<PlacementItemSpawner>() != null
                  || go.GetComponent<AttachItemSpawner>() != null || go.GetComponentInParent<AutoWorkstation>() != null) s.Kind = Spot.Other;
            else s.Kind = Brain.Nav != null && Brain.Nav.Clears(s.Deck) ? Spot.Other : Spot.Counter;   // what is put there goes under
            return s;
        }

        // where it is: stations on moving floors move
        private static void Place(Station s)
        {
            GameObject go = s.Go;
            s.Target = go;
            s.Pos = go.transform.position;
            s.OnGrid = false;
            if (s.Pot != null) { Vector3 mid = go.GetComponent<Collider>().bounds.center; s.Pos.x = mid.x; s.Pos.z = mid.z; return; }   // its own spot is a corner
            StaticGridLocation g = go.GetComponent<StaticGridLocation>();
            if (g == null) g = go.GetComponentInParent<StaticGridLocation>();
            if (g != null && g.AccessGridManager != null)
            {
                s.OnGrid = true;
                s.Grid = g.AccessGridManager;
                s.Cell = g.GridIndex;
                s.Target = g.gameObject;
                s.Pos = s.Grid.GetPosFromGridLocation(s.Cell);
                if (s.Moved > 0 && Mathf.Abs(s.Pos.y - go.transform.position.y) > 0.9f) { s.Pos = go.transform.position; s.OnGrid = false; }   // sunk, or lifted off its tile
            }
        }

        // a station that moves (a piece on the game's clock, a table that turns by itself, a row that slides past): where it is now, not at the last scan
        private static void Follow(Station s)
        {
            Vector3 was = s.Pos, at = s.Go.transform.position;
            bool grid = s.OnGrid;
            s.Going = (at - s.At).sqrMagnitude > 1e-3f;
            s.At = at;
            if (s.Going && s.Reel == null && s.Deck < 0) s.Reel = Reel.Of(s.Go.transform, true);
            Place(s);
            if (s.Deck >= 0)   // its stand spots are its floor's own cells: they move with it
            {
                // a floor with no grid of its own goes off the kitchen's
                if (s.OnGrid && (Brain.Flat(s.Pos, at) > 0.3f || Mathf.Abs(s.Pos.y - at.y) > 0.3f) && Brain.Nav.DeckOf(s.Grid.transform) != s.Deck) { s.Pos = at; s.OnGrid = false; }
                return;
            }
            // a grid spot goes from tile to tile, and lags behind while the cell ahead is taken: then the station's own position
            if (s.OnGrid && (s.Going || Brain.Flat(s.Pos, at) > 0.7f)) { s.Pos = at; s.OnGrid = false; }
            if (Brain.Flat(was, s.Pos) < 0.2f && Mathf.Abs(was.y - s.Pos.y) < 0.2f && grid == s.OnGrid) { s.Pos = was; return; }   // a slow one counts once it has gone that far
            s.Moved++;
            s.StoodAt = 0f;
            float till = UnityEngine.Time.time + 1.5f;   // until the cells there have been probed again
            Stirred.Add(new KeyValuePair<Vector3, float>(was, till));
            Stirred.Add(new KeyValuePair<Vector3, float>(s.Pos, till));
        }

        /// <summary>The floor burners that are lit now.</summary>
        internal static readonly List<CookingRegion> Burners = new List<CookingRegion>();

        private static void ReadStations()
        {
            s_byItem.Clear();
            Burners.Clear();
            foreach (ServerCookingRegion r in Synced<ServerCookingRegion>())
            {
                CookingRegion fire = r.GetComponent<CookingRegion>();
                if (fire.enabled && fire.m_TriggerArea != null) Burners.Add(fire);
            }
            for (int i = Stations.Count - 1; i >= 0; i--)
            {
                Station s = Stations[i];
                if (s.Go == null || (s.Attach != null ? !s.Attach.isActiveAndEnabled : s.Pot == null && s.Heat == null && s.Kind != Spot.Switch)) { Stations.RemoveAt(i); continue; }
                if (s.Clock >= 0 || s.Deck >= 0 || s.Pot != null || s.Going || s.At != s.Go.transform.position) Follow(s);   // most have no clock that tells: seen as they go
                if (s.Pot != null)
                {
                    s.CookType = CookingStationType.Invalid;   // it cooks only on a floor burner, while that is lit
                    foreach (CookingRegion fire in Burners) if (Brain.Flat(fire.m_TriggerArea.bounds.center, s.Pos) < 0.7f) s.CookType = s.Pot.GetRequiredStationType();
                }
                s.Item = s.Pot != null ? s.Go : s.Attach != null ? s.Attach.InspectItem() : null;
                s.Pile = null;
                s.Fire = s.Flammable != null && s.Flammable.OnFire();
                s.BusyBy = null;
                if (s.Item != null) s_byItem[s.Item] = s;
                if (s.Belt != null) ReadBelt(s);
                if (s.Kind == Spot.Crate) ReadCrate(s);
            }
            Packs.RemoveAll(p => p.Go == null);
            foreach (Station p in Packs) { ReadCrate(p); p.Pos = p.Go.transform.position; }
            // a counter takes up, at the start, only what has its middle inside the counter's own box (ServerAttachStation.AttachInitialObjects):
            // a pile of 6 glasses is too high for that, and its counter reads as empty
            foreach (ServerCleanPlateStack pile in Synced<ServerCleanPlateStack>())
            {
                Station under = pile.GetSize() > 0 ? Stations.Find(s => s.Item == null && Brain.Flat(s.Pos, pile.transform.position) < 0.4f) : null;
                if (under != null) under.Item = under.Pile = pile.gameObject;
            }
            // a chef working a board or sink, or (a human) standing at a station, keeps it
            var chefs = new List<PlayerControls>(Humans);
            for (int i = 0; i < Team.Bots.Count; i++) if (Team.Bots[i].Chef != null) chefs.Add(Team.Bots[i].Chef);
            foreach (PlayerControls c in chefs)
            {
                ClientInteractable work = c.GetCurrentlyInteracting();
                GameObject at = work != null ? work.gameObject : null;
                if (at == null && !Team.IsBot(c.gameObject) && c.CurrentInteractionObjects != null) at = Facing(c, c.CurrentInteractionObjects.m_TheOriginalHandlePickup);
                if (at == null) continue;
                Station s = StationOf(at);
                if (s != null && s.BusyBy == null) s.BusyBy = c;
            }
        }

        // what a player turned to in the last two seconds is about to be pressed; a player idling at a station keeps nothing
        private static GameObject Facing(PlayerControls c, GameObject at)
        {
            KeyValuePair<GameObject, float> was;
            if (!s_facing.TryGetValue(c, out was) || was.Key != at) s_facing[c] = was = new KeyValuePair<GameObject, float>(at, Time.time);
            return Time.time - was.Value < 2f ? at : null;
        }

        /// <summary>A water gun, and plates it washes; it puts fires out like any extinguisher.</summary>
        internal static bool CanWash(Thing gun, Thing dirty)
        {
            return gun.Go.GetComponent<WaterGunSpray>() != null && dirty.Go.GetComponent<ServerWashable>() != null;
        }

        /// <summary>A sink gives back its own rack's kind of dish, and OC2DIYLevel lets nothing else in: no glasses in one for plates.</summary>
        internal static bool Washes(Station sink, Thing dirty)
        {
            WashingStation w = sink.Go.GetComponent<WashingStation>();
            GameObject rack = w != null && w.m_dryingStation != null ? w.m_dryingStation.m_stackPrefab : null;
            if (rack == null) return true;
            PlateStackBase clean = rack.GetComponent<PlateStackBase>(), used = dirty.Go.GetComponent<PlateStackBase>();
            return clean.GetPlatingStep() == used.GetPlatingStep() && OfTrays(clean) == OfTrays(used);
        }

        // trays have the plates' plating step: only their prefab tells them apart
        private static bool OfTrays(PlateStackBase stack)
        {
            DirtyPlateStack dirty = stack as DirtyPlateStack;
            if (dirty != null && dirty.m_washedPrefab != null) stack = dirty.m_washedPrefab.GetComponent<PlateStackBase>();
            return stack != null && stack.m_platePrefab != null && stack.m_platePrefab.GetComponent<Tray>() != null;
        }

        /// <summary>The clean plates stacked on a station (the return, a rack): a press there takes the top one.</summary>
        internal static ServerCleanPlateStack CleanStackOn(Station s)
        {
            return s.Item != null ? s.Item.GetComponent<ServerCleanPlateStack>() : null;
        }

        /// <summary>The plate a press on the stack lifts, and what is put on the stack goes onto.</summary>
        internal static GameObject TopPlate(ServerPlateStackBase s)
        {
            ServerStack st = s != null ? s.GetComponent<ServerStack>() : null;
            return st != null ? st.InspectTopOfStack() : null;
        }

        internal static Station StationOf(GameObject go)
        {
            if (go == null) return null;
            for (int i = 0; i < Stations.Count; i++)
            {
                Station s = Stations[i];
                if (s.Go == go || s.Target == go || go.transform.IsChildOf(s.Go.transform)) return s;
            }
            return null;
        }

        /// <summary>Sink: plates waiting to be washed.</summary>
        internal static int SinkPlates(Station s)
        {
            if (s.Sink == null || SinkPlatesF == null) return 0;
            return (int)SinkPlatesF.GetValue(s.Sink);
        }

        // --- chefs and things -----------------------------------------------------------------------------

        // from the game's own list of what it syncs: FindObjectsOfType goes through every script in memory, some 20 ms each time in a big kitchen
        private static IEnumerable<T> Synced<T>() where T : MonoBehaviour
        {
            FastList<EntitySerialisationEntry> all = EntitySerialisationRegistry.m_EntitiesList;
            for (int i = 0; i < all.Count; i++)
            {
                FastList<ServerSynchroniser> parts = all._items[i].m_ServerSynchronisedComponents;
                for (int k = 0; k < parts.Count; k++)
                {
                    T part = parts._items[k] as T;
                    if (part != null && part.isActiveAndEnabled) yield return part;
                }
            }
        }

        private static void ReadHumans()
        {
            Humans.Clear();
            for (int i = 0; i < PlayerIDProvider.s_AllProviders.Count; i++)
            {
                PlayerControls c = PlayerIDProvider.s_AllProviders._items[i].GetComponent<PlayerControls>();
                if (c != null && c.isActiveAndEnabled && c.CompareTag("Player") && !Team.IsBot(c.gameObject)) Humans.Add(c);   // untagged: a chef SlotPicker keeps hidden
            }
        }

        private static void ReadThings()
        {
            Things.Clear();
            s_held.Clear();
            for (int i = 0; i < Humans.Count; i++) Hold(Humans[i]);
            for (int i = 0; i < Team.Bots.Count; i++) if (Team.Bots[i].Chef != null) Hold(Team.Bots[i].Chef);
            CleanPlates = 0;
            foreach (ServerCarryableItem c in Synced<ServerCarryableItem>())
            {
                GameObject go = c.gameObject;
                Kind kind = KindOf(go);
                Station on = null;
                bool pile = false;
                if (kind == Kind.Plate && go.transform.parent != null && go.transform.parent.GetComponentInParent<ServerPlateStackBase>() != null)
                {
                    // of a stack only a clean stack's top plate: what is put on the stack goes on it (ServerCleanPlateStack.HandlePlacement)
                    ServerCleanPlateStack stack = go.transform.parent.GetComponentInParent<ServerCleanPlateStack>();
                    if (stack == null || TopPlate(stack) != go || s_held.ContainsKey(stack.gameObject) || Stations.Exists(s => s.Pile == stack.gameObject)) continue;   // too high for its counter: lifted from there (FetchPlate)
                    pile = !s_byItem.TryGetValue(stack.gameObject, out on);   // on the floor: its top plate lies there like any other
                    if (pile) CleanPlates += stack.GetSize() - 1;
                }
                var t = new Thing { Go = go, Kind = kind, Stacked = on != null };
                PlayerControls holder;
                if (t.Stacked) t.On = on;
                else if (s_held.TryGetValue(go, out holder)) { t.Holder = holder; t.HeldBy = Team.Of(holder.gameObject); }
                else if (s_byItem.TryGetValue(go, out on)) t.On = on;
                else
                {
                    ServerThrowableItem flying = go.GetComponent<ServerThrowableItem>();
                    if (flying != null && flying.IsFlying()) t.Flying = true;
                    else if (!pile && go.transform.parent != null && go.transform.parent.GetComponentInParent<ServerCarryableItem>() != null) continue;   // inside something
                    else
                    {
                        t.Loose = true;
                        // on a counter that never took it up (too low for that at the start): lifted from there, and nothing else goes there
                        Station under = Stations.Find(s => s.Kind == Spot.Counter && s.Item == null && Brain.Flat(s.Pos, go.transform.position) < 0.4f && Mathf.Abs(s.Pos.y - go.transform.position.y) < 1.3f);
                        if (under != null) under.Item = under.Pile = go;
                    }
                }
                if (t.On != null && t.On.Kind == Spot.Conveyor) Since(t);
                Read(t);
                if (t.ServerPlate != null && t.ServerPlate.IsReserved()) continue;    // being served
                if (t.On != null && t.On.Kind == Spot.Pass) continue;
                if (kind == Kind.Plate && t.Count == 0 && !t.Stacked) CleanPlates++;   // a stack's plates are counted below
                Things.Add(t);
            }
            for (int i = 0; i < Stations.Count; i++)
            {
                ServerCleanPlateStack st = CleanStackOn(Stations[i]);
                if (st != null) CleanPlates += st.GetSize();
                if (Stations[i].Pot == null) continue;
                var pot = new Thing { Go = Stations[i].Go, Kind = Kind.Vessel, On = Stations[i] };
                Read(pot);
                Things.Add(pot);
            }
            Fires.Clear();
            foreach (ServerFlammable f in ServerFlammable.GetAllOnFire())
            {
                if (f == null) continue;
                FireHazard h = f.GetComponent<FireHazard>();
                if (h != null && h.m_lifetime > 0f) continue;   // the level's own fire that burns out by itself (what it spreads to counts)
                Fires.Add(f.transform.position);
            }
        }

        private static void Hold(PlayerControls chef)
        {
            ServerPlayerAttachmentCarrier carrier = chef.GetComponent<ServerPlayerAttachmentCarrier>();
            GameObject item = carrier != null ? carrier.InspectCarriedItem() : null;
            if (item != null) s_held[item] = chef;
        }

        internal static GameObject Held(PlayerControls chef)
        {
            ServerPlayerAttachmentCarrier carrier = chef != null ? chef.GetComponent<ServerPlayerAttachmentCarrier>() : null;
            return carrier != null ? carrier.InspectCarriedItem() : null;
        }

        internal static Thing ThingOf(GameObject go)
        {
            if (go == null) return null;
            for (int i = 0; i < Things.Count; i++) if (Things[i].Go == go) return Things[i];
            return null;
        }

        internal static Kind KindOf(GameObject go)
        {
            if (go.GetComponent<CleanPlateStack>() != null) return Kind.CleanStack;
            if (go.GetComponent<DirtyPlateStack>() != null) return Kind.DirtyStack;
            if (go.GetComponent<Plate>() != null) return Kind.Plate;
            if ((go.GetComponent<CookableContainer>() != null || BakesWhole(go)) && go.GetComponent<ServerCookingHandler>() != null) return Kind.Vessel;   // a pizza base cooks whole, like a pot
            if (go.GetComponent<MixableContainer>() != null && go.GetComponent<ServerMixingHandler>() != null) return Kind.Bowl;
            if (go.GetComponent<WorkableItem>() != null) return Kind.Raw;
            if (go.GetComponent<IngredientPropertiesComponent>() != null || go.GetComponent<ItemPropertiesComponent>() != null
                || go.GetComponent<PreparationContainer>() != null) return Kind.Food;   // a bun: food that holds other food
            if (go.GetComponent<FireExtinguishSpray>() != null) return Kind.Extinguisher;   // a water gun too
            if (go.GetComponent<BellowsSpray>() != null) return Kind.Bellows;
            if (go.GetComponent<IngredientSpray>() != null) return Kind.Can;   // whipped cream: it never runs out
            if (go.GetComponent<LadleContainer>() != null) return Kind.Ladle;
            return Kind.Other;
        }

        /// <summary>A dish on the board or the menu is this base, filled, then cooked whole (a pizza). Where there is none, what comes of
        /// chopping dough is food like any other: a part for a pot (noodles).</summary>
        // shortcut: on a menu with both, every base is a pizza's and those pots never get their dough, tell them apart by ticket once a kitchen has both
        private static bool BakesWhole(GameObject go)
        {
            CookablePreparationContainer prep = go.GetComponent<CookablePreparationContainer>();
            if (prep == null || prep.m_ingredientOrderNode == null || Menu.All.Count == 0) return prep != null;   // a menu that can't be read: as if a pizza were on it
            var own = new IngredientAssembledNode(prep.m_ingredientOrderNode);
            int step = go.GetComponent<CookingHandler>().m_cookingType.m_uID;
            Predicate<AssembledDefinitionNode> whole = p =>
            {
                CookedCompositeAssembledNode c = p as CookedCompositeAssembledNode;
                return c != null && c.m_cookingStep != null && c.m_cookingStep.m_uID == step && Array.Exists(c.m_composition, x => Same(x, own));
            };
            return Tickets.Exists(t => Array.Exists(Parts(t.Simple), whole)) || Menu.All.Exists(d => Array.Exists(Parts(Recipe(d)), whole));
        }

        private static void Read(Thing t)
        {
            GameObject go = t.Go;
            t.Box = go.GetComponent<ServerIngredientContainer>();
            t.Count = t.Box != null ? t.Box.GetContentsCount() : 0;
            switch (t.Kind)
            {
                case Kind.Plate:
                    t.Plate = go.GetComponent<Plate>();
                    if (t.Plate is Tray) s_tray = (Tray)t.Plate;
                    t.ServerPlate = go.GetComponent<ServerPlate>();
                    t.Node = t.ServerPlate != null && t.Count > 0 ? Simple(t.ServerPlate.GetOrderComposition()) : null;
                    break;
                case Kind.Vessel:
                case Kind.Bowl:
                    t.Cook = go.GetComponent<ServerCookingHandler>();   // a mixing bowl that bakes has both
                    t.Mix = go.GetComponent<ServerMixingHandler>();
                    t.Prep = go.GetComponent<CookablePreparationContainer>();
                    if (t.Prep != null) t.Count++;   // its own dough: a bare base is no empty pot (Tidy would bake it), and its baking is read
                    if (t.Cook != null)
                    {
                        t.Time = Mathf.Max(0.1f, t.Cook.AccessCookingTime);
                        t.Progress = t.Count > 0 ? t.Cook.GetCookingProgress() / t.Time : 0f;
                        ServerCookingStation fire = t.On != null ? t.On.Go.GetComponent<ServerCookingStation>() : null;
                        if (fire != null) t.Time /= Mathf.Max(0.05f, (float)SpeedF.GetValue(fire));   // a campfire burnt low cooks at a tenth of its speed
                        t.Cold = fire != null && t.Count > 0 && !(bool)LitF.GetValue(fire) && fire.StationType == t.Cook.GetRequiredStationType()
                            && (bool)CanCookM.Invoke(fire, new object[] { go.GetComponent<IOrderDefinition>().GetOrderComposition() });
                    }
                    if (t.Mix != null) t.Mixed = t.Count > 0 ? t.Mix.GetMixingProgress() / Mathf.Max(0.1f, t.Mix.AccessMixingTime) : 0f;
                    ServerMixingStation mixer = t.Mix != null && t.On != null ? t.On.Go.GetComponent<ServerMixingStation>() : null;
                    if (mixer != null) t.Cold = t.Count > 0 && t.Mixed < 1f && !t.On.Fire && !(bool)MixerOnF.GetValue(mixer);
                    t.Ruined = t.Count > 0 && ((t.Cook != null && t.Cook.IsBurning()) || (t.Mix != null && t.Mix.IsOverMixed()));
                    t.Node = t.Count > 0 ? NodeOf(go) : null;
                    break;
                case Kind.Raw:
                    t.Node = NodeOf(go);
                    WorkableItem w = go.GetComponent<WorkableItem>();
                    t.ChopsInto = w != null ? PrefabNode(w.GetNextPrefab()) : null;
                    ServerWorkableItem cut = go.GetComponent<ServerWorkableItem>();
                    t.Cut = cut != null ? cut.GetProgress() : 0f;
                    break;
                case Kind.Food:
                    t.Node = NodeOf(go);
                    break;
                case Kind.Can:
                    t.Node = PrefabNode(go.GetComponent<IngredientSpray>().m_OrderPrefab);
                    break;
            }
        }

        /// <summary>This cooker cooks this pot: its own kind, or one the level lets on it too (a griddle pan on a hob), by the game's own test.</summary>
        internal static bool Heats(Station s, Thing v)
        {
            if (s.Kind != Spot.Cooker || v.Cook == null) return false;
            if (s.CookType == v.Cook.GetRequiredStationType()) return true;
            CookingStation c = s.Go.GetComponent<CookingStation>();
            return c != null && c.m_attachRestrictions && c.CanAddItem(v.Go, null);
        }

        internal static float HeatOf(Station s)
        {
            return s != null && s.Heat != null ? (float)HeatF.GetValue(s.Heat) : 0f;
        }

        /// <summary>The heat that cooks the pot on this fire to the end at the fire's middle speed or better (0: no such fire). Middle
        /// starts at 0.33 (HeatedStation.GetHeat), and the heat goes down by 1 / m_dissipationRate a second.</summary>
        internal static float HeatFor(Thing v)
        {
            HeatedCookingStation fire = v.On != null && v.On.Heat != null ? v.On.Go.GetComponent<HeatedCookingStation>() : null;
            if (fire == null || v.Cook == null || v.Progress >= 1f) return 0f;
            float lasts = v.On.Heat.GetComponent<HeatedStation>().m_dissipationRate;
            return 0.33f + (lasts > 0f ? (1f - v.Progress) * v.Cook.AccessCookingTime / (Mathf.Max(0.05f, fire.m_cookingSpeedModerate) * lasts) : 0f);
        }

        // --- orders ---------------------------------------------------------------------------------------

        private static void ReadOrders()
        {
            Tickets.Clear();
            Orders = null;
            Score = null;
            RoundLeft = float.MaxValue;
            if (Flow == null) return;
            ServerTeamMonitor team = Flow.GetMonitorForTeam(TeamID.One);
            if (team == null) return;
            Orders = team.OrdersController;
            Score = team.Score;
            IServerRoundTimer timer = Flow.RoundTimer;
            if (timer is ServerModifiableRoundTimer) RoundLeft = timer.TimeElapsed;   // counts down there
            else if (timer is ServerRoundTimer && TimeLimitF != null) RoundLeft = (float)TimeLimitF.GetValue(timer) - timer.TimeElapsed;
            var active = Orders != null && ActiveF != null ? ActiveF.GetValue(Orders) as List<ServerOrderData> : null;
            if (active == null) return;
            for (int i = 0; i < active.Count; i++)
            {
                ServerOrderData o = active[i];
                OrderDefinitionNode def = o.RecipeListEntry != null ? o.RecipeListEntry.m_order : null;
                if (def == null) continue;
                Tickets.Add(new Ticket { Index = i, Id = o.ID, Def = def, Simple = Recipe(def), Remaining = o.Remaining, Lifetime = o.Lifetime });
            }
        }

        /// <summary>An order's dish, simplified.</summary>
        internal static AssembledDefinitionNode Recipe(OrderDefinitionNode def)
        {
            AssembledDefinitionNode simple;
            if (!s_orderCache.TryGetValue(def.m_uID, out simple)) s_orderCache[def.m_uID] = simple = def.Simpilfy();
            return simple;
        }

        /// <summary>A ticket wants exactly what is on this plate now (the game's own check at the pass).</summary>
        internal static bool Serves(GameObject go)
        {
            ServerPlate p = go != null ? go.GetComponent<ServerPlate>() : null;
            if (p == null || Orders == null) return false;
            OrderID id;
            float frac;
            return Orders.FindBestOrderForRecipe(p.GetOrderComposition(), p.GetPlatingStep(), out id, out frac);
        }

        /// <summary>The ticket a plate would be served for right now, or null (the game's own pick: least time left).</summary>
        internal static Ticket WouldServe(Thing plate)
        {
            if (Orders == null || plate.ServerPlate == null || plate.Count == 0) return null;
            OrderID id;
            float frac;
            if (!Orders.FindBestOrderForRecipe(plate.ServerPlate.GetOrderComposition(), plate.ServerPlate.GetPlatingStep(), out id, out frac)) return null;
            for (int i = 0; i < Tickets.Count; i++) if (Tickets[i].Id == id) return Tickets[i];
            return null;
        }

        // --- recipe helpers -------------------------------------------------------------------------------

        internal static AssembledDefinitionNode NodeOf(GameObject go)
        {
            IOrderDefinition d = go != null ? go.GetComponent<IOrderDefinition>() : null;
            if (d == null) return null;
            try { return Simple(d.GetOrderComposition()); }
            catch (Exception) { return null; }
        }

        internal static AssembledDefinitionNode Simple(AssembledDefinitionNode n)
        {
            if (n == null) return null;
            AssembledDefinitionNode s = n.Simpilfy();
            return s == null || s is NullAssembledNode ? null : s;
        }

        /// <summary>What a prefab becomes once chopped (as far as the chain goes), else what it is.</summary>
        internal static AssembledDefinitionNode PrefabNode(GameObject prefab)
        {
            if (prefab == null) return null;
            AssembledDefinitionNode n;
            int key = prefab.GetInstanceID();
            if (s_prefabCache.TryGetValue(key, out n)) return n;
            GameObject p = prefab;
            for (int hop = 0; hop < 4; hop++)
            {
                WorkableItem w = p.GetComponent<WorkableItem>();
                if (w == null || w.GetNextPrefab() == null) break;
                p = w.GetNextPrefab();
            }
            IngredientPropertiesComponent ing = p.GetComponent<IngredientPropertiesComponent>();
            ItemPropertiesComponent item = p.GetComponent<ItemPropertiesComponent>();
            PreparationContainer prep = p.GetComponent<PreparationContainer>();   // a bun, a tortilla
            n = ing != null ? Simple(ing.GetOrderComposition()) : item != null ? Simple(item.GetOrderComposition())
                : prep != null && prep.m_ingredientOrderNode != null ? new IngredientAssembledNode(prep.m_ingredientOrderNode) : null;
            s_prefabCache[key] = n;
            return n;
        }

        internal static bool Same(AssembledDefinitionNode a, AssembledDefinitionNode b)
        {
            return a != null && b != null && AssembledDefinitionNode.MatchingAlreadySimple(a, b);
        }

        /// <summary>Top-level parts of a simplified node: a plain composite's elements, else the node.</summary>
        internal static AssembledDefinitionNode[] Parts(AssembledDefinitionNode n)
        {
            if (n == null) return new AssembledDefinitionNode[0];
            if (n.GetType() == typeof(CompositeAssembledNode)) return ((CompositeAssembledNode)n).m_composition;
            return new AssembledDefinitionNode[] { n };
        }

        /// <summary>The wanted parts not covered by what is there (each part of 'have' covers one wanted part).</summary>
        internal static List<AssembledDefinitionNode> Missing(AssembledDefinitionNode[] want, AssembledDefinitionNode[] have)
        {
            var need = new List<AssembledDefinitionNode>(want);
            if (have == null) return need;
            for (int j = 0; j < have.Length; j++)
            {
                AssembledDefinitionNode h = Simple(have[j]);
                for (int i = 0; i < need.Count; i++)
                    if (Same(h, Simple(need[i]))) { need.RemoveAt(i); break; }
            }
            return need;
        }

        /// <summary>What a container holds, each part simplified.</summary>
        internal static AssembledDefinitionNode[] Contents(Thing t)
        {
            if (t.Box == null || t.Count == 0) return new AssembledDefinitionNode[0];
            var all = new List<AssembledDefinitionNode>();
            foreach (AssembledDefinitionNode raw in t.Box.GetContents())
            {
                AssembledDefinitionNode n = raw != null ? raw.Simpilfy() : null;
                if (n != null && n.GetType() == typeof(CompositeAssembledNode)) all.AddRange(((CompositeAssembledNode)n).m_composition);   // a bun and what is in it
                else all.Add(n);
            }
            if (t.Prep != null && t.Prep.m_ingredientOrderNode != null) all.Add(new IngredientAssembledNode(t.Prep.m_ingredientOrderNode));   // the game adds it in GetAsOrderComposite
            return all.ToArray();
        }

        private static bool Processed(AssembledDefinitionNode n)
        {
            return n is CookedCompositeAssembledNode || n is MixedCompositeAssembledNode;
        }

        private static AssembledDefinitionNode[] Slots(AssembledDefinitionNode want)
        {
            CompositeAssembledNode c = want as CompositeAssembledNode;
            if (c == null) return new AssembledDefinitionNode[] { want };
            int opt = c.m_optional != null ? c.m_optional.Length : 0;
            var all = new AssembledDefinitionNode[c.m_composition.Length + opt];
            c.m_composition.CopyTo(all, 0);
            if (opt > 0) c.m_optional.CopyTo(all, c.m_composition.Length);
            return all;
        }

        /// <summary>Nothing in 'have' rules 'want' out: it can still get there by adding things (both simplified).</summary>
        internal static bool CanBecome(AssembledDefinitionNode have, AssembledDefinitionNode want, bool onPlate)
        {
            if (have == null) return true;
            if (AssembledDefinitionNode.MatchingAlreadySimple(have, want)) return true;
            if (!(want is CompositeAssembledNode) || (Processed(have) && !onPlate)) return false;   // on a plate a lone cooked part is just a part
            if (onPlate && Processed(want)) return false;
            return Fits(Parts(have), Slots(want), onPlate);
        }

        internal static bool Fits(AssembledDefinitionNode[] parts, AssembledDefinitionNode[] slots, bool onPlate)
        {
            var used = new bool[slots.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int hit = -1;
                for (int j = 0; j < slots.Length && hit < 0; j++)
                    if (!used[j] && AssembledDefinitionNode.MatchingAlreadySimple(parts[i], slots[j])) hit = j;
                for (int j = 0; j < slots.Length && hit < 0; j++)
                    if (!used[j] && slots[j] is CompositeAssembledNode && CanBecome(parts[i], slots[j], onPlate)) hit = j;
                if (hit < 0) return false;
                used[hit] = true;
            }
            return true;
        }

        /// <summary>A vessel or bowl whose raw contents fit the cooked or mixed part, and that makes that kind of part.</summary>
        internal static bool CanMake(Thing v, AssembledDefinitionNode part)
        {
            if (v.Ruined || !Does(v, part)) return false;
            if (v.Prep != null && v.Progress >= 1f) return false;   // a baked base takes nothing more (ServerCookablePreparationContainer.CanAddIngredient)
            AssembledDefinitionNode[] have = Contents(v), slots = Slots(part);
            if (Fits(have, slots, false)) return true;
            // a tin that mixes its own batter holds the batter's parts
            return v.Mix != null && slots.Length == 1 && slots[0] is MixedCompositeAssembledNode && Fits(have, Slots(slots[0]), false);
        }

        /// <summary>The vessel or bowl does the part's step: it cooks that way, or it mixes.</summary>
        internal static bool Does(Thing v, AssembledDefinitionNode part)
        {
            CookedCompositeAssembledNode cooked = part as CookedCompositeAssembledNode;
            if (cooked == null) return part is MixedCompositeAssembledNode && v.Mix != null;
            return v.Cook != null && cooked.m_cookingStep != null && v.Cook.AccessCookingType != null && v.Cook.AccessCookingType.m_uID == cooked.m_cookingStep.m_uID;
        }

        /// <summary>Does the pot or bowl let in all that the cooked or mixed part is made of, and has it room for it? A level can give each its own list and size.</summary>
        internal static bool LetsIn(Thing v, AssembledDefinitionNode part)
        {
            MixableContainer bowl = v.Go.GetComponent<MixableContainer>();
            CookableContainer pot = v.Go.GetComponent<CookableContainer>();
            AssembledDefinitionNode[] slots = Slots(part);
            if (bowl != null && slots.Length == 1 && slots[0] is MixedCompositeAssembledNode) slots = Slots(part = slots[0]);   // it mixes its own batter
            CompositeAssembledNode all = part as CompositeAssembledNode;   // what is optional in it bots leave out
            IngredientContainer room = v.Go.GetComponent<IngredientContainer>();
            if ((bowl != null || pot != null) && room != null && all != null && all.m_composition.Length > room.m_capacity) return false;
            foreach (AssembledDefinitionNode n in slots)
            {
                if (bowl != null) { if (bowl.m_ApprovedIngredients != null && !Array.Exists(bowl.m_ApprovedIngredients, a => a != null && AssembledDefinitionNode.Matching(n, a))) return false; }
                else if (pot != null && pot.m_approvedContentsList != null && pot.m_approvedContentsList.GetPrefabForNode(n) == null) return false;
            }
            return true;
        }

        /// <summary>Would the plate take this item now (the game's own test, third-party rule patches included)?</summary>
        internal static bool PlateTakes(Thing plate, GameObject item)
        {
            if (plate == null || plate.Plate == null || plate.Box == null || item == null) return false;
            if (plate.ServerPlate != null && plate.ServerPlate.IsReserved()) return false;
            IngredientSpray can = item.GetComponent<IngredientSpray>();
            if (can != null) item = can.m_OrderPrefab;   // the game's test for a jet is on what it sprays (ServerIngredientSpray)
            try
            {
                ServerTray tray = plate.ServerPlate as ServerTray;   // it looks at the one place on it that would take the item (ServerTray.CanPlaceOnPlate)
                IIngredientContents with = tray != null ? tray.GetIngredientContents(item, new PlacementContext(), false) : new ServerPlate.IngredientContainerAdapter(plate.Box);
                return with != null && plate.Plate.CanPlaceOnPlate(item, with);
            }
            catch (Exception) { return false; }
        }

        /// <summary>Would the plate take a part that isn't made yet: is the plate with it a known plating?</summary>
        internal static bool PlateTakes(Thing plate, AssembledDefinitionNode part)
        {
            if (plate == null || plate.Plate == null || part == null) return false;
            if (plate.Plate is Tray) return OnTray(part, -1);
            AssembledDefinitionNode[] have = Contents(plate);
            var with = new AssembledDefinitionNode[have.Length + 1];
            have.CopyTo(with, 0);
            with[have.Length] = part;
            try { return GameUtils.GetOrderPlatingPrefab(plate.Plate.GetOrderComposition(with), plate.Plate.m_platingStep) != null; }
            catch (Exception) { return false; }
        }

        internal static bool PlateFor(Thing plate, Ticket t) { return PlateFor(plate.Plate, t); }

        internal static bool StackFor(ServerCleanPlateStack stack, Ticket t)
        {
            GameObject top = TopPlate(stack);
            return top != null && PlateFor(top.GetComponent<Plate>(), t);
        }

        private static Tray s_tray;   // one of the level's trays; served and gone, it still says what fits on them
        private static readonly Dictionary<OrderDefinitionNode, bool?> s_onTray = new Dictionary<OrderDefinitionNode, bool?>();   // dish -> on a tray (true), a plate (false) or either (null)

        // the dish is served on this kind of plate (a tray has the plates' plating step)
        private static bool PlateFor(Plate plate, Ticket t)
        {
            if (plate == null || plate.m_platingStep != t.Def.m_platingStep) return false;
            if ((object)s_tray == null) return true;
            bool? on;
            if (!s_onTray.TryGetValue(t.Def, out on)) s_onTray[t.Def] = on = ForTray(Parts(t.Simple));
            return on == null || on == plate is Tray;
        }

        // a tray has places for burgers, sides and drinks and takes nothing else. What needs two of them goes on no plate: a bun lets no side onto its plate
        private static bool? ForTray(AssembledDefinitionNode[] parts)
        {
            if (!Array.TrueForAll(parts, p => OnTray(p, -1))) return false;
            for (int i = 0; i < s_tray.m_slots.Length; i++) if (Array.TrueForAll(parts, p => OnTray(p, i))) return null;
            return true;
        }

        private static readonly List<int> s_places = new List<int>();
        private static bool OnTray(AssembledDefinitionNode part, int place)
        {
            s_tray.GetIngredientContents(part, new PlacementContext(), s_places);
            return place < 0 ? s_places.Count > 0 : s_places.Contains(place);
        }

        // --- the game's own press checks ---------------------------------------------------------------------

        /// <summary>The chef's scan picks this station or item as it stands now: it moved and turned after its own scan of this frame, and a press goes to what the next one picks.</summary>
        internal static bool Targets(PlayerControls chef, GameObject target)
        {
            chef.UpdateNearbyObjects();
            PlayerControls.InteractionObjects io = chef.CurrentInteractionObjects;
            return Is(io != null ? io.m_TheOriginalHandlePickup : null, target);
        }

        private static bool Is(GameObject a, GameObject b)
        {
            return a != null && b != null && (a == b || a.transform.IsChildOf(b.transform) || b.transform.IsChildOf(a.transform));
        }

        private static readonly FieldInfo MaskF = AccessTools.Field(typeof(PlayerControls), "m_interactMask"), GridF = AccessTools.Field(typeof(PlayerControls), "m_bGridSelection");
        private static readonly Collider[] s_scan = new Collider[64];
        private static Transform s_eye;

        /// <summary>A chef at this spot, turned to the station, would have it as target: the game's own scan (PlayerControls.FindNearbyObjects).</summary>
        internal static bool Aims(PlayerControls chef, Vector3 from, Station s)
        {
            if (s_eye == null) s_eye = new GameObject("ChefBots.Eye").transform;
            s_eye.position = from;
            s_eye.rotation = Quaternion.LookRotation(new Vector3(s.Pos.x - from.x, 0f, s.Pos.z - from.z));
            Vector3 ahead = InteractWithItemHelper.GetCollidersInArc(1f, Mathf.PI, s_eye, s_scan, (LayerMask)MaskF.GetValue(chef), (bool)GridF.GetValue(chef));
            return Is(InteractWithItemHelper.ScanForObject(s_scan, ahead, o => PlayerControlsHelper.GetControllingPlacementHandler_Client(o) != null), s.Target);
        }

        internal static bool InteractableIs(PlayerControls chef, GameObject target)
        {
            PlayerControls.InteractionObjects io = chef.CurrentInteractionObjects;
            ClientInteractable i = io != null ? io.m_interactable : null;
            return Is(i != null ? i.gameObject : null, target);
        }

        /// <summary>What moves this big pot when a chef pushes it, or null: it stands fixed.</summary>
        internal static ServerPilotMovement Pusher(Station s)
        {
            PushableObject p = s.Pot != null && s.Go != null ? s.Go.GetComponentInParent<PushableObject>() : null;
            return p != null ? p.GetComponent<ServerPilotMovement>() : null;
        }

        /// <summary>Use pressed now takes hold of the big pot beside the chef, whatever Pickup would target (the game looks for the two apart).</summary>
        internal static bool Pushes(PlayerControls chef)
        {
            PlayerControls.InteractionObjects io = chef.CurrentInteractionObjects;
            return io != null && io.m_interactable != null && io.m_interactable.GetComponentInParent<PushableObject>() != null;
        }

        private static readonly MethodInfo CanCombineM = AccessTools.Method(typeof(ServerPlacementContainer), "CanCombine");

        /// <summary>A press at this pot with this plate in hand puts the plate's food into the pot: the game tries that first, and
        /// only when the pot refuses does the pot's food go onto the plate (ServerPlacementContainer.HandlePlacement).</summary>
        internal static bool PoursInto(Thing plate, Thing pot)
        {
            ServerPlacementContainer box = pot.Go.GetComponent<ServerPlacementContainer>();
            try { return box != null && (bool)CanCombineM.Invoke(box, new object[] { plate.Go, new PlacementContext(PlacementContext.Source.Player) }); }
            catch (Exception) { return true; }
        }

        internal static bool WouldPlace(PlayerControls chef, GameObject target)
        {
            ServerPlayerAttachmentCarrier carrier = chef.GetComponent<ServerPlayerAttachmentCarrier>();
            if (carrier == null || target == null || carrier.InspectCarriedItem() == null) return false;
            IHandlePlacement h = PlayerControlsHelper.GetControllingPlacementHandler_Server(target);
            if (h == null) return false;   // the game would drop the item
            Vector3 f = chef.transform.forward;
            try { return h.CanHandlePlacement(carrier, new Vector2(f.x, f.z).normalized, new PlacementContext(PlacementContext.Source.Player)); }
            catch (Exception) { return false; }
        }

        internal static bool WouldPickUp(PlayerControls chef, GameObject target)
        {
            ServerPlayerAttachmentCarrier carrier = chef.GetComponent<ServerPlayerAttachmentCarrier>();
            if (carrier == null || target == null || carrier.InspectCarriedItem() != null) return false;
            IHandlePickup h = PlayerControlsHelper.GetControllingPickupHandler_Server(target);
            try { return h != null && h.CanHandlePickup(carrier); }
            catch (Exception) { return false; }
        }
    }
}
