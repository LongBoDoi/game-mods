using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Fires that burn down: a campfire loses its heat in a minute, a barbecue in 20 seconds; then they cook at a tenth or a third of their speed.
    /// Each press of Pickup at one with the bellows in hand adds heat, and they stay in hand (ServerHeatedStation.HandlePlacement). Chopped wood
    /// from a crate does too, and is used up. A furnace heats a kitchen's ovens from afar, and takes coal by the bucket.
    /// </summary>
    internal static partial class Brain
    {
        /// <summary>A full pot on a fire that will burn low before it is done: the bellows go there, and stay till there is heat enough.</summary>
        private static void Stoke(Thing v, float prio, string why)
        {
            float heat = Kitchen.HeatOf(v.On), need = Kitchen.HeatFor(v);
            if (need <= 0f) return;
            Thing bellows = null;
            float best = float.MaxValue;
            foreach (Thing t in s_things)
            {
                if (t.Kind != Kind.Bellows || t.HeldByHuman || s_used.Contains(t.Go) || !Inside(t, s_in)) continue;
                float d = t.HeldBy != null && t.HeldBy.Reach(v.On) < float.MaxValue ? -1f : Away(t.Pos, v.On.Pos);
                if (d < best) { best = d; bellows = t; }
            }
            // a trip starts once the fire is nearly down (one press more is as good later); in the hands of a bot that walks there, they give all it takes
            if (bellows == null) { Kindle(v, prio + 60f, why); return; }
            if (heat >= Mathf.Min(need, best < 0f ? 0.9f : 0.45f)) return;
            s_used.Add(bellows.Go);
            Add(new Job { Act = Act.Carry, Item = bellows, From = bellows.On, To = v.On, Prio = prio + 60f, Why = "bơm lửa " + why });
        }

        /// <summary>Wood for the fire under a pot, by the steps a pot's own food takes: from the crate, over a board. It is on its way while the
        /// food still is, for a fire starts cold.</summary>
        private static void Kindle(Thing v, float prio, string why)
        {
            Station crate = Kitchen.HeatOf(v.On) < Mathf.Min(Kitchen.HeatFor(v), 0.5f) ? FuelCrate() : null;
            if (crate != null) Provide(crate.Gives, v, prio, "củi " + why, 1);
        }

        private static Station FuelCrate()
        {
            foreach (Station s in Kitchen.Larder) if (s.Kind == Spot.Crate && Burns(s.Gives)) return s;
            return null;
        }

        /// <summary>Ovens bake at a third of their speed while their furnace is cold; a bucket of coal makes that full speed for 20 seconds and two thirds for as
        /// long again. The bucket is filled at the coal and emptied into the fire, in hand both times: filled ahead, once there is food to bake, and emptied
        /// when that is half mixed or the fire has burnt down.</summary>
        private static void Coal()
        {
            foreach (Station fire in Kitchen.Stations)
            {
                if (fire.Heat == null || fire.Kind == Spot.Cooker) continue;   // what stands on its own fire: Stoke
                List<Thing> food = s_things.FindAll(v => v.Count > 0 && v.Progress < 1f && !v.Ruined && Kitchen.Stations.Exists(c => Kitchen.Heats(c, v) && HeatedBy(c, fire)));
                Station coal = food.Count == 0 ? null : Kitchen.Stations.Find(s => s.Kind == Spot.Other && s.Go.GetComponent<PlacementItemSpawner>() != null && Burns(Kitchen.NodeOf(s.Go)));
                if (coal == null) continue;
                float heat = Kitchen.HeatOf(fire), prio = heat > 0.4f ? 300f : food.Exists(OnCooker) ? 720f : 640f;
                bool pour = heat < 0.7f && food.Exists(v => v.Mix == null || v.Mixed > 0.5f);   // full speed goes down to 0.66 (HeatedStation.GetHeat)
                foreach (Thing t in s_things)
                {
                    if (t.Kind != Kind.Other || t.HeldByHuman || s_used.Contains(t.Go) || t.Go.GetComponent<ContainerHeatTransferBehaviour>() == null || (t.Count > 0 && !pour)) continue;
                    s_used.Add(t.Go);
                    Add(new Job { Act = Act.Carry, Item = t, From = t.On, To = t.Count > 0 ? fire : coal, Prio = prio, Why = t.Count > 0 ? "đổ than vào lò" : "lấy than" });
                    if (t.Count > 0) pour = false;   // one bucket fills it
                }
            }
        }

        private static bool HeatedBy(Station oven, Station fire)
        {
            HeatedCookingStation c = oven.Go.GetComponent<HeatedCookingStation>();
            return c != null && c.m_heatSource != null && c.m_heatSource.gameObject == fire.Go;
        }

        // the game's own test on what is put on a fire (ItemHeatTransferBehaviour)
        private static bool Burns(AssembledDefinitionNode n)
        {
            ItemAssembledNode i = n as ItemAssembledNode;
            return i != null && i.m_itemOrderNode.m_heatValue > 0f;
        }
    }
}
