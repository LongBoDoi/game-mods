using System.Collections.Generic;
using UnityEngine;

namespace ChefBots
{
    /// <summary>
    /// Bases that are filled, then cooked whole (a pizza base): a pot that comes from chopping its own ingredient.
    /// A dish with no base gets one chopped; the base is filled on a counter (a board is for chopping, and an oven
    /// would bake it half made), then cooked like a full pot.
    /// </summary>
    internal static partial class Brain
    {
        // no base for this part: chop the part of it a crate turns into one (pizza dough); the base then takes the rest
        private static bool MakeBase(AssembledDefinitionNode part, float prio, string why, int depth)
        {
            CompositeAssembledNode c = part as CookedCompositeAssembledNode;
            if (c == null) return false;
            foreach (AssembledDefinitionNode child in c.m_composition)
                foreach (Station s in Kitchen.Larder)
                    if (s.Kind == Spot.Crate && s.GivesBase && Kitchen.Same(s.Gives, child)) { Provide(child, null, prio + 30f, why, depth + 1); return true; }
            return false;
        }

        // the ovens that bake what comes of chopping this (dough); Invalid: no base
        private static CookingStationType Bakes(GameObject raw)
        {
            WorkableItem w = raw != null ? raw.GetComponent<WorkableItem>() : null;
            GameObject next = w != null ? w.GetNextPrefab() : null;
            CookingHandler h = next != null && next.GetComponent<CookablePreparationContainer>() != null ? next.GetComponent<CookingHandler>() : null;
            return h != null ? h.m_stationType : CookingStationType.Invalid;
        }

        // a base with parts to come goes to a counter first, and its parts are made meanwhile
        private static bool FillBase(Thing v, List<AssembledDefinitionNode> children, float prio, string why, int depth)
        {
            if (v.Prep == null || children.Count == 0 || v.On == null || v.On.Kind == Spot.Counter) return false;
            Station to = FreeSlot(Spot.Counter, v.Pos, null, null);
            if (to == null) return false;   // none free: it is filled where it is
            Add(new Job { Act = Act.Carry, Item = v, From = v.On, To = to, Prio = prio + 60f, Why = "đặt đế " + why });
            foreach (AssembledDefinitionNode child in children) Provide(child, null, prio + 30f, why, depth + 1);
            return true;
        }
    }
}
