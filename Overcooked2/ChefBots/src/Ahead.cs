using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Work ahead, below every real ticket's: the parts of a dish that waits for a pot or bowl are chopped and
    /// fetched to a counter by the mixer or hob, and the parts of the likeliest next orders (the game's own pick)
    /// are made and wait by the pass, never plated or served. Both leave a few counters free, and a guessed order
    /// never takes the last empty pot of a kind.
    /// </summary>
    internal static partial class Brain
    {
        private const uint AheadId = 0xFFFFFF00u;   // a guessed order's ticket id: AheadId + its place on the menu
        private static bool s_ahead;                // planning work ahead: what is made waits on a counter by s_near
        private static Vector3 s_near;
        private static int s_room;                  // counters ahead work may still fill this tick

        private sealed class Staging { internal uint Id; internal AssembledDefinitionNode Part; internal float Prio; internal string Why; internal int Depth; }
        private static readonly List<Staging> s_stages = new List<Staging>();
        private static readonly HashSet<uint> s_staged = new HashSet<uint>();

        private static void Ahead()
        {
            Menu.Read();
            s_ahead = true;
            s_behind = 0f;
            s_room = FreeCounters(NoHall, PassPos(NoHall)) - 3;
            try
            {
                foreach (Staging st in s_stages)
                {
                    s_ticket = st.Id;
                    s_in = HallOf(st.Id);
                    s_across = s_in == NoHall;
                    if (s_halls.Count > 0) s_room = FreeCounters(s_in, PassPos()) - 3;   // a hall's own
                    Stage(st.Part, st.Prio, st.Why, st.Depth);
                }
                // likely next orders, while the board has room for them (when full, the next comes only with a delivery)
                if (Kitchen.Tickets.Count < Menu.Max)
                    for (int k = 0; k < Menu.Next.Count; k++)
                    {
                        OrderDefinitionNode def = Menu.Next[k];
                        s_ticket = AheadId + (uint)Mathf.Max(0, Menu.All.IndexOf(def));
                        if (!Enter(s_ticket, Kitchen.Recipe(def))) continue;
                        if (s_halls.Count > 0) s_room = FreeCounters(s_in, PassPos()) - 3;
                        s_near = PassPos();
                        foreach (AssembledDefinitionNode part in Kitchen.Parts(Kitchen.Recipe(def))) Provide(part, null, 200f - 40f * k, "đoán " + def.name, 0);
                    }
            }
            finally
            {
                s_ahead = false;
                Leave();
                s_stages.Clear();
                s_staged.Clear();
            }
        }

        /// <summary>No pot or bowl is free for this part yet: its own parts are made now and wait by its station for the
        /// first one that frees. Planned after every live ticket (they get the boards and counters first), for the first two.</summary>
        private static void Stage(AssembledDefinitionNode part, float prio, string why, int depth)
        {
            CompositeAssembledNode c = part as CompositeAssembledNode;
            if (c == null) return;
            Thing pot = Kitchen.Things.Find(v => (v.Kind == Kind.Vessel || v.Kind == Kind.Bowl) && Kitchen.Does(v, part) && Kitchen.LetsIn(v, part));
            if (pot == null) return;   // no pot for it anywhere: its parts would fill the counters for good
            if (!s_ahead)
            {
                if (s_staged.Count >= 2 && !s_staged.Contains(s_ticket)) return;
                s_staged.Add(s_ticket);
                s_stages.Add(new Staging { Id = s_ticket, Part = part, Prio = prio - 250f, Why = "trước " + why, Depth = depth });
                return;
            }
            Vector3 was = s_near;
            Station at = part is MixedCompositeAssembledNode ? Nearest(Spot.Mixer, PassPos(), null) : InTurn(part) ?? Nearest(Spot.Cooker, Ferried && pot.On != null ? pot.On.Pos : PassPos(), null, pot);   // rooms with steered floors between them: by the pots, not in the room of the pass
            s_near = at != null ? at.Pos : PassPos();
            foreach (AssembledDefinitionNode p in c.m_composition) Provide(p, null, prio, why, depth + 1);
            s_near = was;
        }

        // big pots stay where they are: the tickets without one get them in turn, as the dishes before theirs are taken out, and what is made for one waits by that pot,
        // or it crosses the kitchen twice. shortcut: in the order of the tickets, by the seconds each still cooks once a later one is often out first
        private static Station InTurn(AssembledDefinitionNode part)
        {
            List<Thing> pots = Kitchen.Things.FindAll(v => v.On != null && v.On.Pot != null && Kitchen.Does(v, part) && Kitchen.LetsIn(v, part) && Inside(v, s_in) && Reachable(v.On));
            if (pots.Count == 0) return null;
            pots.Sort((a, b) => InLine(a.Go).CompareTo(InLine(b.Go)));
            int n = s_stages.FindAll(x => Kitchen.Does(pots[0], x.Part)).FindIndex(x => x.Id == s_ticket);
            return pots[n < 0 ? pots.Count - 1 : Mathf.Min(n, pots.Count - 1)].On;   // a guessed order comes last
        }

        // the place in line of the ticket whose dish is in this pot; -1: nobody's
        private static int InLine(GameObject pot)
        {
            uint id;
            return s_potNow.TryGetValue(pot, out id) ? s_order.FindIndex(t => t.Id.m_id == id) : -1;
        }

        // made ahead (or from a crate, when item is null): it waits on a counter by where it goes, out of a bot's hands and off a board
        private static void Park(Thing item, Station crate, AssembledDefinitionNode part, float prio, string why)
        {
            if (item != null && (item.Kind == Kind.Vessel || item.Kind == Kind.Bowl) && Rides(item) > 0f && RunsInto(item.On) != null && RunsInto(item.On).Kind == Spot.Bin) { ToPass(item, CarryPrio(item, prio), why); return; }   // no plate down for it yet: off the belt before the bin takes it
            if (item != null && (item.Kind == Kind.Vessel || item.Kind == Kind.Bowl || (item.On != null && item.On.Kind == Spot.Counter))) { Why("có sẵn, chờ chỗ cho", part); return; }
            if (item != null) Room(true);
            Station to;
            if (item == null || !s_keep.TryGetValue(item.Go, out to) || to.Kind != Spot.Counter)
                to = FreeCounters(s_in, PassPos()) > 1 ? FreeSlot(Spot.Counter, s_ahead ? s_near : PassPos(), null, null, item != null ? item.HeldBy : null) : null;
            // out of a crate that goes off with the next press, and no bot gets it to that counter: one on the crate's side, from where the belt takes it over once its plate is down
            Station pass = item == null && to != null && s_layout != null && Slides(crate) ? Nearest(Spot.Pass, crate.Pos, null) : null;
            if (pass != null && Belts(s_layout, new Job { Act = Act.Carry, From = crate, To = pass }) && !Doable(new Job { Act = Act.Carry, From = crate, To = to }))
            {
                s_slots.Remove(to);
                to = FreeCounters(s_in, crate.Pos) > 3 ? FreeSlot(Spot.Counter, crate.Pos, null, null, Team.Bots.Find(b => b.Reach(crate) < float.MaxValue)) : null;
            }
            if (to != null) Add(new Job { Act = Act.Carry, Item = item, From = item != null ? item.On : crate, To = to, Prio = prio, Why = (item == null ? "lấy " : "") + why });
        }

        // ahead work counts a counter for each part it has under way: a new one starts only while enough stay free
        // for pots coming off the heat and plates
        private static bool Room(bool begun)
        {
            return !s_ahead || s_room-- > 0 || begun;
        }

        // on this side of a kitchen in two parts (story 4-5): those over the wall are no place for the plate that comes over the belt. Nor one that drifts by, gone with what
        // is laid on it: counted, food fetched ahead filled all five that stay, and a full pan had nowhere to go for 30 s
        private static int FreeCounters(int hall, Vector3 near)
        {
            Station at = At(near);
            List<Bot> here = at != null ? Team.Bots.FindAll(b => b.Reach(at) < float.MaxValue) : Team.Bots;
            int n = 0;
            foreach (Station s in Kitchen.Stations)
                if (s.Kind == Spot.Counter && s.Free && !s.Shut && !s.Drifts && s.Stand.Count > 0 && !s_slots.Contains(s) && (here.Count == 0 ? Reachable(s) : here.Exists(b => b.Reach(s) < float.MaxValue)) && Inside(s, hall)) n++;
            return n;
        }

        // another empty pot (bowl) of this kind nobody has claimed, as good for this part
        private static bool Spare(Thing v, AssembledDefinitionNode part)
        {
            foreach (Thing t in s_things)
                if (t != v && t.Kind == v.Kind && (Kitchen.LetsIn(t, part) || !Kitchen.LetsIn(v, part)) && Inside(t, s_in) && t.Count == 0 && !t.HeldByHuman && !s_used.Contains(t.Go) && (t.Mix == null) == (v.Mix == null)
                    && (t.Cook == null ? v.Cook == null : v.Cook != null && t.Cook.GetRequiredStationType() == v.Cook.GetRequiredStationType())) return true;
            return false;
        }

        private static bool HasJob(GameObject go)
        {
            return s_jobs.Exists(j => j.Item != null && j.Item.Go == go && Doable(j));
        }

        // some bot can get there: not with a pot or board in the other half of a kitchen that is apart just now
        private static bool Doable(Job j)
        {
            return Team.Bots.Exists(b => b.Cost(j) < float.MaxValue);
        }
    }

    /// <summary>
    /// The round's menu as the game deals it (on the host): what can come, and the likeliest next orders by the
    /// game's own rule, read from the order controller.
    /// </summary>
    internal static class Menu
    {
        internal static readonly List<OrderDefinitionNode> All = new List<OrderDefinitionNode>();    // this round's (phase's) dishes
        internal static readonly List<OrderDefinitionNode> Next = new List<OrderDefinitionNode>();   // the likeliest next two orders, in turn
        internal static float Odds;     // the chance the first of them is next
        internal static int Max = 5;    // tickets at most

        private static readonly FieldInfo DataF = AccessTools.Field(typeof(ServerOrderControllerBase), "m_roundData");
        private static readonly FieldInfo InstF = AccessTools.Field(typeof(ServerOrderControllerBase), "m_roundInstanceData");
        private static readonly FieldInfo MaxF = AccessTools.Field(typeof(ServerOrderControllerBase), "m_maxOrdersAllowed");
        private static ServerOrderControllerBase s_orders;
        private static uint s_seen;

        static Menu()
        {
            float p;
            // RoundData.GetWeight for counts {1,0} gives 0.5 and 1.5; for {1,1,0}, 1/3, 1/3 and 4/3
            if (Likeliest(new[] { 1, 0 }, out p) != 1 || Mathf.Abs(p - 0.75f) > 1e-4f || Likeliest(new[] { 1, 1, 0 }, out p) != 2 || Mathf.Abs(p - 2f / 3f) > 1e-4f)
                Plugin.Log.LogError("Menu.Likeliest does not match the game's order weights");
        }

        internal static void Read()
        {
            ServerOrderControllerBase orders = Kitchen.Orders;
            if (orders != s_orders) { s_orders = orders; s_seen = 0; }
            if (Brain.Trace) Seen();
            All.Clear();
            Next.Clear();
            Odds = 0f;
            if (orders == null || DataF == null || InstF == null || MaxF == null) return;
            try
            {
                object data = DataF.GetValue(orders), inst = InstF.GetValue(orders);
                Max = (int)MaxF.GetValue(orders);
                DynamicRoundData dyn = data as DynamicRoundData;
                RecipeList.Entry[] menu = (dyn != null ? dyn.Phases[(int)Get(inst, "CurrentPhase")].Recipes : ((RoundData)data).m_recipes).m_recipes;
                foreach (RecipeList.Entry e in menu) if (e != null && e.m_order != null) All.Add(e.m_order);
                int n = (int)Get(inst, "RecipeCount");
                int[] freq = Get(inst, "CumulativeFrequencies") as int[];   // none in a BossRoundData's first phase (its InitialiseRound sets none)
                if (freq != null) freq = (int[])freq.Clone();
                // ScriptedRoundData deals its fixed orders first, BossRoundData its list in turn (GetNextRecipe)
                ScriptedRoundData scripted = data as ScriptedRoundData;
                RecipeList.Entry[] dealt = scripted != null ? scripted.m_manualOrder : data is BossRoundData ? menu : null;
                for (int k = 0; k < 2; k++, n++)
                {
                    RecipeList.Entry e;
                    float p = 1f;
                    if (dealt != null && n < dealt.Length) e = dealt[n];
                    else if (data is BossRoundData || freq == null) break;
                    else { int i = Likeliest(freq, out p); freq[i]++; e = menu[i]; }
                    if (e == null || e.m_order == null) break;
                    if (k == 0) Odds = p;
                    Next.Add(e.m_order);
                }
            }
            catch (Exception) { All.Clear(); Next.Clear(); }   // a round of another kind (a custom level): no guessing
        }

        internal static object Get(object o, string field)
        {
            return AccessTools.Field(o.GetType(), field).GetValue(o);
        }

        // RoundData.GetWeight: a dish weighs what it is behind its share of the orders so far, max((total + 2) / dishes - its own, 0)
        private static int Likeliest(int[] freq, out float p)
        {
            int total = 0, best = 0;
            foreach (int f in freq) total += f;
            float top = -1f, sum = 0f;
            for (int i = 0; i < freq.Length; i++)
            {
                float w = Mathf.Max((total + 2f) / freq.Length - freq[i], 0f);
                sum += w;
                if (w > top) { top = w; best = i; }
            }
            p = sum > 0f ? top / sum : 0f;
            return best;
        }

        /// <summary>A dish on the board or the menu has this in it.</summary>
        internal static bool Has(AssembledDefinitionNode n)
        {
            if (n == null) return false;
            foreach (Ticket t in Kitchen.Tickets) if (In(t.Simple, n)) return true;
            foreach (OrderDefinitionNode d in All) if (In(Kitchen.Recipe(d), n)) return true;
            return false;
        }

        private static bool In(AssembledDefinitionNode dish, AssembledDefinitionNode n)
        {
            if (Kitchen.Same(dish, n)) return true;
            CompositeAssembledNode c = dish as CompositeAssembledNode;
            if (c == null) return false;
            foreach (AssembledDefinitionNode p in c.m_composition) if (In(p, n)) return true;
            if (c.m_optional != null) foreach (AssembledDefinitionNode p in c.m_optional) if (In(p, n)) return true;
            return false;
        }

        // trace: each new order against the guess made before it came
        private static void Seen()
        {
            int k = 0;
            foreach (Ticket t in Kitchen.Tickets)
            {
                if (t.Id.m_id <= s_seen) continue;
                s_seen = t.Id.m_id;
                Plugin.Log.LogInfo("đơn mới " + t.Def.name + ", đoán " + (k < Next.Count ? Next[k].name + (k == 0 ? " " + Mathf.RoundToInt(Odds * 100f) + "%" : "") : "-"));
                k++;
            }
        }
    }
}
