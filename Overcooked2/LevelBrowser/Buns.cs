using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Entry = OrderToPrefabLookup.ContentPrefabLookup;

namespace LevelBrowser
{
    /// <summary>In a DIY level every bun takes and shows what the level's dishes put into it. Fly (tianxin) has the bun crates
    /// of two DLCs, which count as the same food but each take only their own DLC's fillings: a Hawaiian burger in the
    /// Carnival bun refused the pineapple and the second patty. Autumn Feast (pear) gives its buns a list of its own, which
    /// lacks the chicken of its meal deals. Fillings that no dish and no list has together still don't mix. The host's
    /// buns decide.</summary>
    [HarmonyPatch(typeof(ClientPreparationContainer), "StartSynchronising")]
    internal static class Buns
    {
        private static readonly FieldInfo Entries = AccessTools.Field(typeof(OrderToPrefabLookup), "m_lookupArray");
        private static readonly FieldInfo Shown = AccessTools.Field(typeof(BurgerBunCosmeticDecisions), "m_prefabLookup");
        private static readonly MethodInfo Known = AccessTools.Method(typeof(GameUtils), "GetAllOrderNodes");
        private static readonly Dictionary<int, Entry[][]> burgers = new Dictionary<int, Entry[][]>();
        private static readonly Dictionary<OrderToPrefabLookup, OrderToPrefabLookup> filled = new Dictionary<OrderToPrefabLookup, OrderToPrefabLookup>();

        // Only this bun gets the longer lists: the game's own assets, shared with every other level, stay as they are.
        private static void Postfix(ClientPreparationContainer __instance)
        {
            var bun = __instance.GetComponent<PreparationContainer>();
            if (bun == null || bun.m_containerRestrictions == null || bun.m_ingredientOrderNode == null || !Plugin.IsDiySession()) return;
            var look = __instance.GetComponentInChildren<BurgerBunCosmeticDecisions>(true);
            if (look == null) return;
            Entry[][] made;
            if (!burgers.TryGetValue(bun.m_ingredientOrderNode.m_uID, out made)) burgers[bun.m_ingredientOrderNode.m_uID] = made = Burgers(bun.m_ingredientOrderNode).ToArray();
            if (made.Length == 0) return;
            bun.m_containerRestrictions = Fill(bun.m_containerRestrictions, made);
            var own = (OrderToPrefabLookup)Shown.GetValue(look);
            if (own != null) Shown.SetValue(look, Fill(own, made));
            var room = bun.GetComponent<IngredientContainer>();
            room.m_capacity = Mathf.Max(room.m_capacity, made.Max(b => b.Sum(e => e.m_amountAllowed)));
        }

        internal static void Forget() { burgers.Clear(); filled.Clear(); }   // the next level has other dishes

        /// <summary>The fillings of each burger that is a dish of the level or lies on the tray in one, with its models.</summary>
        private static IEnumerable<Entry[]> Burgers(OrderDefinitionNode bun)
        {
            var level = GameUtils.GetLevelConfig() as KitchenLevelConfigBase;
            var known = Known.Invoke(null, null) as OrderDefinitionNode[];
            if (level == null || known == null) yield break;
            var menu = level.GetAllRecipes().Select(d => Pans.Parts(d.Convert()).ToArray()).ToArray();
            foreach (var burger in known.OfType<CompositeOrderNode>().Where(k => k.GetType() == typeof(CompositeOrderNode) && k.m_optional.Length == 0 && k.m_composition.Any(p => Same(p, bun))))
            {
                var model = burger.m_platingPrefab != null ? burger.m_platingPrefab.GetComponentInChildren<BurgerBunCosmeticDecisions>(true) : null;
                if (model == null || !menu.Any(d => Pans.Holds(d.ToList(), Pans.Parts(burger.Convert())))) continue;
                Entry[] models = Read((OrderToPrefabLookup)Shown.GetValue(model));
                var fillings = new List<Entry>();
                foreach (var part in burger.m_composition.Where(p => !Same(p, bun)))
                {
                    Entry had = Find(fillings, part), drawn = Find(models, part);
                    if (had != null) had.m_amountAllowed++;
                    else fillings.Add(new Entry { m_content = part, m_prefab = drawn != null ? drawn.m_prefab : null, m_amountAllowed = 1 });
                }
                yield return fillings.ToArray();
            }
        }

        private static OrderToPrefabLookup Fill(OrderToPrefabLookup own, Entry[][] made)
        {
            OrderToPrefabLookup done;
            if (filled.TryGetValue(own, out done)) return done;
            Entry[] mine = Read(own);
            bool lacks = made.Any(b => b.Any(e =>
            {
                Entry had = Find(mine, e.m_content);
                return had == null || had.m_amountAllowed < e.m_amountAllowed || had.m_prefab == null && e.m_prefab != null || b.Any(o => o != e && !Together(mine, e.m_content, o.m_content));
            }));
            if (!lacks) return filled[own] = own;
            Entry[][] lists = new[] { mine }.Concat(made).ToArray();
            var all = new List<Entry>();
            foreach (Entry e in lists.SelectMany(l => l))
            {
                Entry had = Find(all, e.m_content);
                if (had == null) all.Add(new Entry { m_content = e.m_content, m_prefab = e.m_prefab, m_amountAllowed = e.m_amountAllowed });
                else
                {
                    had.m_amountAllowed = Mathf.Max(had.m_amountAllowed, e.m_amountAllowed);
                    if (had.m_prefab == null) had.m_prefab = e.m_prefab;
                }
            }
            foreach (Entry a in all)
                a.m_restrictedContent = all.Where(b => b != a && !lists.Any(l => Together(l, a.m_content, b.m_content))).Select(b => b.m_content).ToArray();
            done = ScriptableObject.CreateInstance<OrderToPrefabLookup>();
            done.name = own.name + " (all dishes)";
            Entries.SetValue(done, all.ToArray());
            return filled[done] = filled[own] = done;
        }

        private static Entry[] Read(OrderToPrefabLookup lookup) { return lookup != null ? (Entry[])Entries.GetValue(lookup) : new Entry[0]; }

        private static bool Same(OrderDefinitionNode a, OrderDefinitionNode b) { return AssembledDefinitionNode.Matching(a, b); }

        private static Entry Find(IEnumerable<Entry> list, OrderDefinitionNode food) { return list.FirstOrDefault(e => Same(e.m_content, food)); }

        private static bool Together(Entry[] list, OrderDefinitionNode a, OrderDefinitionNode b)
        {
            Entry x = Find(list, a), y = Find(list, b);
            return x != null && y != null && !Bars(x, b) && !Bars(y, a);
        }

        private static bool Bars(Entry e, OrderDefinitionNode other) { return e.m_restrictedContent != null && e.m_restrictedContent.Any(r => Same(r, other)); }
    }
}
