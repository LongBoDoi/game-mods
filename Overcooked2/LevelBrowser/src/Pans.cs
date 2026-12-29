using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LevelBrowser
{
    /// <summary>OC2DIYLevel lets a plate be emptied into a pan or pot, and the game asks the pan first. So in a level whose
    /// pan holds several things, a chef who came with lettuce on the plate to fetch the fried meat tipped the lettuce into
    /// the pan. When the food in the pan is ready and a dish of the level has it beside what is on the plate, the plate
    /// takes it. The host decides.</summary>
    [HarmonyPatch(typeof(ServerPlacementContainer), "CanCombine")]
    internal static class Pans
    {
        private static readonly MethodInfo CanCombine = AccessTools.Method(typeof(ServerPlacementContainer), "CanCombine");

        private static void Postfix(ServerPlacementContainer __instance, GameObject _placingObject, PlacementContext _context, ref bool __result)
        {
            if (!__result || !Plugin.IsDiySession() || _placingObject.GetComponent<ServerPlate>() == null) return;
            var pan = __instance.GetComponent<ServerCookableContainer>();
            if (pan == null) return;
            var food = pan.GetOrderComposition() as CookedCompositeAssembledNode;
            if (food == null || food.m_composition.Length == 0 || food.m_progress != CookedCompositeOrderNode.CookingProgress.Cooked) return;
            var plate = _placingObject.GetComponent<ServerPlacementContainer>();
            if (plate == null || !(bool)CanCombine.Invoke(plate, new object[] { __instance.gameObject, _context })) return;
            var level = GameUtils.GetLevelConfig() as KitchenLevelConfigBase;
            var both = plate.GetComponent<ServerIngredientContainer>().GetContents().SelectMany(Parts).Concat(new AssembledDefinitionNode[] { food }).ToArray();
            if (level != null && level.GetAllRecipes().Any(dish => Holds(Parts(dish.Convert()).ToList(), both))) __result = false;
        }

        /// <summary>What lies side by side on a plate, in a bun or not.</summary>
        internal static IEnumerable<AssembledDefinitionNode> Parts(AssembledDefinitionNode food)
        {
            if (food.GetType() != typeof(CompositeAssembledNode)) return new[] { food };
            var all = (CompositeAssembledNode)food;
            return all.m_composition.Concat(all.m_optional).SelectMany(Parts);
        }

        internal static bool Holds(List<AssembledDefinitionNode> dish, IEnumerable<AssembledDefinitionNode> food)
        {
            foreach (var piece in food)
            {
                int at = dish.FindIndex(p => AssembledDefinitionNode.Matching(piece, p));
                if (at < 0) return false;
                dish.RemoveAt(at);
            }
            return true;
        }
    }
}
