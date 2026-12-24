using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using OrderController;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace ChefBots
{
    internal enum Spot { Counter, Crate, Board, Cooker, Mixer, Pass, Return, Sink, Rack, Bin, Other, Conveyor, Switch }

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
        internal ServerWashingStation Sink;
        internal PickupItemSpawner Crate;
        internal AssembledDefinitionNode Gives;  // crate: what it gives, chopped when it chops
        internal bool GivesChop;
        internal bool GivesBase;                  // chopped, it is a base that is filled, then cooked whole (pizza dough)
        internal ServerFlammable Flammable;
        internal readonly List<int> Stand = new List<int>();
        internal int Clock = -1;                  // the game's timed animation that moves it (Nav's clock), or -1
        internal int Moved;                       // counts its moves: a bot heading there looks at its spots again
        internal int Deck = -1;                   // the floor that carries it and its stand spots (Nav's piece), or -1
        internal ServerConveyorStation Belt;      // a belt cell: it hands what is on it to Next, Speed cells a second
        internal float Speed = 1f;
        internal Station Next, Alt;               // Alt: the other way it has gone (a turntable)
        internal bool Lost;                       // what it hands on is gone (a bin, a portal)
        internal Interactable Lit;                // a button: lit while it can be pressed
        internal readonly List<Station> Moves = new List<Station>();   // the belts a button turns
        internal float PressedAt = -99f;

        // per tick
        internal GameObject Item;
        internal GameObject Pile;     // Item is a clean pile the counter never took up: a press takes from the pile itself
        internal bool Fire;
        internal PlayerControls BusyBy;           // a chef working it (chop, wash) or a player who just turned to it
        internal bool Shut;                       // a player stands in front of every spot it has (set by the planner)
        internal bool Turning;                    // a turntable mid-turn: nothing comes on or goes off it

        internal bool Free { get { return Item == null && !Fire; } }

        public override string ToString() { return Kind + ":" + (Go != null ? Go.name : "?"); }
    }

    internal enum Kind { Plate, CleanStack, DirtyStack, Vessel, Bowl, Raw, Food, Extinguisher, Other }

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

        private static readonly FieldInfo ActiveF = AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders");
        private static readonly FieldInfo TimeLimitF = AccessTools.Field(typeof(ServerRoundTimer), "m_timeLimit");
        private static readonly FieldInfo SinkPlatesF = AccessTools.Field(typeof(ServerWashingStation), "m_plateCount");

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
            if (StationsStale()) ScanStations();
            ReadHumans();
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
            Wire();
        }

        private static Station Make(GameObject go, ServerAttachStation attach, HashSet<GameObject> racks)
        {
            var s = new Station { Go = go, Attach = attach };
            s.Flammable = go.GetComponent<ServerFlammable>();
            Place(s);
            s.Clock = Brain.Nav != null ? Brain.Nav.ClockOf(go.transform) : -1;
            s.Deck = Brain.Nav != null ? Brain.Nav.DeckOf(go.transform) : -1;
            CookingStation cook;
            if (go.GetComponent<PlateStation>() != null) s.Kind = Spot.Pass;
            else if ((s.Sink = go.GetComponent<ServerWashingStation>()) != null || go.GetComponent<WashingStation>() != null) s.Kind = Spot.Sink;
            else if (go.GetComponent<PlateReturnStation>() != null) s.Kind = racks.Contains(go) ? Spot.Rack : Spot.Return;
            else if (go.GetComponent<RubbishBin>() != null) s.Kind = Spot.Bin;
            else if (go.GetComponent<ConveyorStation>() != null) { s.Kind = Spot.Conveyor; s.Belt = go.GetComponent<ServerConveyorStation>(); s.Speed = Mathf.Max(0.05f, go.GetComponent<ConveyorStation>().m_conveySpeed); }
            else if (go.GetComponent<SwitchStation>() != null) { s.Kind = Spot.Switch; s.Lit = go.GetComponent<Interactable>(); }
            else if (go.GetComponent<Workstation>() != null) s.Kind = Spot.Board;
            else if ((cook = go.GetComponent<CookingStation>()) != null) { s.Kind = Spot.Cooker; s.CookType = cook.m_stationType; }
            else if (go.GetComponent<MixingStation>() != null) s.Kind = Spot.Mixer;
            else if ((s.Crate = go.GetComponent<PickupItemSpawner>()) != null) s.Kind = Spot.Crate;
            else if (go.GetComponent<HeatedStation>() != null || go.GetComponent<PlacementItemSpawner>() != null
                  || go.GetComponent<AttachItemSpawner>() != null || go.GetComponentInParent<AutoWorkstation>() != null) s.Kind = Spot.Other;
            else s.Kind = Spot.Counter;
            return s;
        }

        // where it is: stations on moving floors move
        private static void Place(Station s)
        {
            GameObject go = s.Go;
            s.Target = go;
            s.Pos = go.transform.position;
            s.OnGrid = false;
            StaticGridLocation g = go.GetComponent<StaticGridLocation>();
            if (g == null) g = go.GetComponentInParent<StaticGridLocation>();
            if (g != null && g.AccessGridManager != null)
            {
                s.OnGrid = true;
                s.Grid = g.AccessGridManager;
                s.Cell = g.GridIndex;
                s.Target = g.gameObject;
                s.Pos = s.Grid.GetPosFromGridLocation(s.Cell);
            }
        }

        // a station on a piece the game's clock moves: where it is now, not at the last scan
        private static void Follow(Station s)
        {
            Vector3 was = s.Pos;
            Place(s);
            if (s.Deck >= 0) return;   // its stand spots are its floor's own cells: they move with it
            // a grid spot lags behind while the cell ahead is taken: then the station's own position
            if (s.OnGrid && Brain.Flat(s.Pos, s.Go.transform.position) > 0.7f) { s.Pos = s.Go.transform.position; s.OnGrid = false; }
            if (Brain.Flat(was, s.Pos) < 0.2f) { s.Pos = was; return; }   // a slow one counts once it has gone that far
            s.Moved++;
            StationsGen++;
        }

        private static void ReadStations()
        {
            s_byItem.Clear();
            for (int i = Stations.Count - 1; i >= 0; i--)
            {
                Station s = Stations[i];
                if (s.Go == null || s.Attach == null || !s.Attach.isActiveAndEnabled) { Stations.RemoveAt(i); continue; }
                if (s.Clock >= 0 || s.Deck >= 0) Follow(s);   // a steered floor's counters move with no clock
                s.Item = s.Attach.InspectItem();
                s.Pile = null;
                s.Fire = s.Flammable != null && s.Flammable.OnFire();
                s.BusyBy = null;
                if (s.Item != null) s_byItem[s.Item] = s;
                if (s.Belt != null) ReadBelt(s);
                if (s.Kind == Spot.Crate)
                {
                    GameObject prefab = s.Crate != null ? s.Crate.m_itemPrefab : null;
                    s.GivesChop = prefab != null && prefab.GetComponent<WorkableItem>() != null && prefab.GetComponent<WorkableItem>().GetNextPrefab() != null;
                    s.GivesBase = s.GivesChop && prefab.GetComponent<WorkableItem>().GetNextPrefab().GetComponent<CookablePreparationContainer>() != null;
                    s.Gives = PrefabNode(prefab);
                }
            }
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
                if (kind == Kind.Plate && go.transform.parent != null && go.transform.parent.GetComponentInParent<ServerPlateStackBase>() != null)
                {
                    // of a stack only a clean stack's top plate: what is put on the stack goes on it (ServerCleanPlateStack.HandlePlacement)
                    ServerCleanPlateStack stack = go.transform.parent.GetComponentInParent<ServerCleanPlateStack>();
                    if (stack == null || TopPlate(stack) != go || !s_byItem.TryGetValue(stack.gameObject, out on)) continue;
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
                    else if (go.transform.parent != null && go.transform.parent.GetComponentInParent<ServerCarryableItem>() != null) continue;   // inside something
                    else t.Loose = true;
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
            if ((go.GetComponent<CookableContainer>() != null || go.GetComponent<CookablePreparationContainer>() != null) && go.GetComponent<ServerCookingHandler>() != null) return Kind.Vessel;   // a pizza base cooks whole, like a pot
            if (go.GetComponent<MixableContainer>() != null && go.GetComponent<ServerMixingHandler>() != null) return Kind.Bowl;
            if (go.GetComponent<WorkableItem>() != null) return Kind.Raw;
            if (go.GetComponent<IngredientPropertiesComponent>() != null || go.GetComponent<ItemPropertiesComponent>() != null
                || go.GetComponent<PreparationContainer>() != null) return Kind.Food;   // a bun: food that holds other food
            if (go.GetComponent<FireExtinguishSpray>() != null && go.GetComponent<WaterGunSpray>() == null) return Kind.Extinguisher;
            return Kind.Other;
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
                    }
                    if (t.Mix != null) t.Mixed = t.Count > 0 ? t.Mix.GetMixingProgress() / Mathf.Max(0.1f, t.Mix.AccessMixingTime) : 0f;
                    t.Ruined = t.Count > 0 && ((t.Cook != null && t.Cook.IsBurning()) || (t.Mix != null && t.Mix.IsOverMixed()));
                    t.Node = t.Count > 0 ? NodeOf(go) : null;
                    break;
                case Kind.Raw:
                    t.Node = NodeOf(go);
                    WorkableItem w = go.GetComponent<WorkableItem>();
                    t.ChopsInto = w != null ? PrefabNode(w.GetNextPrefab()) : null;
                    break;
                case Kind.Food:
                    t.Node = NodeOf(go);
                    break;
            }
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

        /// <summary>Does the pot or bowl let in all that the cooked or mixed part is made of? A level can give each its own list.</summary>
        internal static bool LetsIn(Thing v, AssembledDefinitionNode part)
        {
            MixableContainer bowl = v.Go.GetComponent<MixableContainer>();
            CookableContainer pot = v.Go.GetComponent<CookableContainer>();
            AssembledDefinitionNode[] slots = Slots(part);
            if (bowl != null && slots.Length == 1 && slots[0] is MixedCompositeAssembledNode) slots = Slots(slots[0]);   // it mixes its own batter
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
            try { return plate.Plate.CanPlaceOnPlate(item, new ServerPlate.IngredientContainerAdapter(plate.Box)); }
            catch (Exception) { return false; }
        }

        /// <summary>Would the plate take a part that isn't made yet: is the plate with it a known plating?</summary>
        internal static bool PlateTakes(Thing plate, AssembledDefinitionNode part)
        {
            if (plate == null || plate.Plate == null || part == null) return false;
            AssembledDefinitionNode[] have = Contents(plate);
            var with = new AssembledDefinitionNode[have.Length + 1];
            have.CopyTo(with, 0);
            with[have.Length] = part;
            try { return GameUtils.GetOrderPlatingPrefab(plate.Plate.GetOrderComposition(with), plate.Plate.m_platingStep) != null; }
            catch (Exception) { return false; }
        }

        internal static bool PlateFor(Thing plate, Ticket t)
        {
            return plate.Plate != null && plate.Plate.m_platingStep == t.Def.m_platingStep;
        }

        // --- the game's own press checks ---------------------------------------------------------------------

        /// <summary>The chef's scan picks this station or item this frame.</summary>
        internal static bool Targets(PlayerControls chef, GameObject target)
        {
            PlayerControls.InteractionObjects io = chef.CurrentInteractionObjects;
            GameObject t = io != null ? io.m_TheOriginalHandlePickup : null;
            if (t == null || target == null) return false;
            return t == target || t.transform.IsChildOf(target.transform) || target.transform.IsChildOf(t.transform);
        }

        internal static bool InteractableIs(PlayerControls chef, GameObject target)
        {
            PlayerControls.InteractionObjects io = chef.CurrentInteractionObjects;
            ClientInteractable i = io != null ? io.m_interactable : null;
            if (i == null || target == null) return false;
            GameObject g = i.gameObject;
            return g == target || g.transform.IsChildOf(target.transform) || target.transform.IsChildOf(g.transform);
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
