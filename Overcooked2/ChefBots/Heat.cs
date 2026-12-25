using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Fires that burn down: a campfire loses its heat in a minute, a barbecue in 20 seconds; then they cook at a tenth or a third of their speed.
    /// Each press of Pickup at one with the bellows in hand adds heat, and they stay in hand (ServerHeatedStation.HandlePlacement).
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
            if (bellows == null || heat >= Mathf.Min(need, best < 0f ? 0.9f : 0.45f)) return;
            s_used.Add(bellows.Go);
            Add(new Job { Act = Act.Carry, Item = bellows, From = bellows.On, To = v.On, Prio = prio + 60f, Why = "bơm lửa " + why });
        }
    }
}
