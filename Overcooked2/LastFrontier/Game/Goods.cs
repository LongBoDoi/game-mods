using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LastFrontier.Core;
using Team17.Online.Multiplayer.Messaging;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// Goods and the game's items. An item's identity is the order node of its raw form: a raw
    /// ingredient that is chopped first (tomato) is known by the node of the prefab it chops into,
    /// one that is used as it is (rice, egg) by its own node, an item without a node (wood) by the
    /// name of the prefab it chops into. A chopped tomato is therefore not a good. The table is learned
    /// from the scene's crates; a short built-in table covers the moment before the crates are bound.
    /// The host also keeps each live item's lot (freshness, quality) by entity ID.
    /// </summary>
    public static class Goods
    {
        private static readonly FieldInfo NodeField = AccessTools.Field(typeof(IngredientPropertiesComponent), "m_ingredientOrderNode");

        private static readonly Dictionary<string, string> s_byKey = new Dictionary<string, string>();
        private static readonly Dictionary<string, GameObject> s_spawner = new Dictionary<string, GameObject>();
        private static readonly Dictionary<uint, Held> s_meta = new Dictionary<uint, Held>();

        // Node or prefab names of the M1 goods (map-food.md), by how the raw item is identified.
        private static readonly Dictionary<string, string> s_fallback = new Dictionary<string, string>
        {
            { "n:Rice", "wheat" }, { "n:Egg", "egg" }, { "n:DLC11_Milk", "milk" }, { "n:Flour", "flour" },
            { "w:Tomato", "tomato" }, { "w:Lettuce", "lettuce" }, { "w:Carrot", "carrot" }, { "w:Potato", "potato" },
            { "w:Onion", "onion" }, { "w:Mushroom", "mushroom" }, { "w:Blueberry", "berries" }, { "w:UncookedFish", "fish" },
            { "w:Cheese", "cheese" }, { "w:Honeycomb", "honey" }, { "wp:DLC05_ChoppedWood", "wood" }
        };

        private sealed class Held
        {
            internal GameObject item;
            internal Lot lot;
        }

        /// <summary>Good id of a live item, "" if it is not a good.</summary>
        public static string Of(GameObject item)
        {
            if (item == null) return "";
            string id, name;
            string key = KeyOf(item, out name);
            if (key == null) return "";
            if (s_byKey.TryGetValue(key, out id)) return id;
            if (name != null && s_fallback.TryGetValue(name, out id)) return id;
            return "";
        }

        /// <summary>Host: spawns a good through a bound crate of that good (the crate is the spawner). Null if none.</summary>
        public static GameObject Spawn(string good, Vector3 pos)
        {
            if (string.IsNullOrEmpty(good)) return null;
            GameObject spawner;
            if (!s_spawner.TryGetValue(good, out spawner) || spawner == null) return null;
            PickupItemSpawner crate = spawner.GetComponent<PickupItemSpawner>();
            if (crate == null || crate.m_itemPrefab == null) return null;
            return NetworkUtils.ServerSpawnPrefab(spawner, crate.m_itemPrefab, pos, Turned);
        }

        // Host-made goods spawn turned half round; a crate pickup spawns unturned. The spawn message carries only the spawner,
        // position and rotation, so this is how every machine tells harvested wheat (sheaf) from seed wheat (pouch).
        private static readonly Quaternion Turned = Quaternion.Euler(0f, 180f, 0f);

        internal static bool HostMade(Quaternion spawned)
        {
            return Quaternion.Angle(spawned, Quaternion.identity) > 90f;
        }

        /// <summary>Host: remembers the lot of a live item.</summary>
        public static void Meta(GameObject item, Lot lot)
        {
            uint id = EntityOf(item);
            if (id == 0 || lot == null) return;
            s_meta[id] = new Held { item = item, lot = lot };
        }

        /// <summary>Host: the item's lot, or a fresh one born now (one unit).</summary>
        public static Lot MetaOf(GameObject item)
        {
            Held held;
            uint id = EntityOf(item);
            // Entity IDs are reused once an item is gone, so the entry must still be this object.
            if (id != 0 && s_meta.TryGetValue(id, out held) && held.item == item && held.lot != null) return held.lot;
            World w = Frontier.W;
            return new Lot { qty = 1, born = w != null ? w.minutes : 0, quality = 1 };
        }

        /// <summary>Learns the goods of the scene's crates ("crate|loc.good") after Bind.</summary>
        internal static void Learn()
        {
            s_byKey.Clear();
            s_spawner.Clear();
            foreach (Marker m in Bind.OfKind("crate"))
            {
                if (m.station == null) continue;
                int dot = m.id.LastIndexOf('.');
                string good = dot >= 0 ? m.id.Substring(dot + 1) : m.id;
                PickupItemSpawner crate = m.station.GetComponentInChildren<PickupItemSpawner>(true);
                if (crate == null || crate.m_itemPrefab == null)
                {
                    Plugin.Log.LogWarning("Last Frontier: thùng " + m.id + " không có món để phát.");
                    continue;
                }
                string name;
                string key = KeyOf(crate.m_itemPrefab, out name);
                if (key != null) s_byKey[key] = good;
                // Host-made goods (harvest, works) spawn through a crate; a seed crate would draw them as pouches.
                if (!s_spawner.ContainsKey(good) || !m.id.StartsWith("seed.", StringComparison.Ordinal)) s_spawner[good] = crate.gameObject;
                IngredientOrderNode node = NodeOf(crate.m_itemPrefab);
                WorkableItem work = crate.m_itemPrefab.GetComponent<WorkableItem>();
                if ((node == null || node.m_iconSprite == null) && work != null && work.m_nextPrefab != null) node = NodeOf(work.m_nextPrefab);
                if (node != null) UI.Icons.LearnGood(good, node.m_iconSprite);
            }
            Plugin.Log.LogInfo("Last Frontier: biết " + s_byKey.Count + " loại hàng từ " + s_spawner.Count + " thùng.");
        }

        /// <summary>Scene left: forget crates and lots (entity IDs do not survive a load).</summary>
        internal static void Reset()
        {
            s_byKey.Clear();
            s_spawner.Clear();
            s_meta.Clear();
            UI.Icons.Reset();
        }

        /// <summary>Localised display name of a good.</summary>
        public static string Name(string good)
        {
            switch (good)
            {
                case "tomato": return UI.Lang.T("Tomato", "Cà chua");
                case "lettuce": return UI.Lang.T("Lettuce", "Xà lách");
                case "carrot": return UI.Lang.T("Carrot", "Cà rốt");
                case "potato": return UI.Lang.T("Potato", "Khoai tây");
                case "onion": return UI.Lang.T("Onion", "Hành tây");
                case "wheat": return UI.Lang.T("Wheat", "Lúa mì");
                case "egg": return UI.Lang.T("Egg", "Trứng");
                case "milk": return UI.Lang.T("Milk", "Sữa");
                case "mushroom": return UI.Lang.T("Mushroom", "Nấm");
                case "berries": return UI.Lang.T("Berries", "Quả mọng");
                case "fish": return UI.Lang.T("Fish", "Cá");
                case "flour": return UI.Lang.T("Flour", "Bột mì");
                case "cheese": return UI.Lang.T("Cheese", "Phô mai");
                case "dough": return UI.Lang.T("Dough", "Bột nhào");
                case "wood": return UI.Lang.T("Wood", "Gỗ");
                case "honey": return UI.Lang.T("Honey", "Mật ong");
                case "cucumber": return UI.Lang.T("Cucumber", "Dưa leo");
                case "meat": return UI.Lang.T("Meat", "Thịt");
                case "bun": return UI.Lang.T("Bun", "Bánh mì tròn");
                case "prawn": return UI.Lang.T("Prawn", "Tôm");
                case "seaweed": return UI.Lang.T("Seaweed", "Rong biển");
                case "salt": return UI.Lang.T("Salt", "Muối");
                case "rice": return UI.Lang.T("Rice", "Gạo");
                case "jam": return UI.Lang.T("Jam", "Mứt");
                case "pickles": return UI.Lang.T("Pickles", "Dưa muối");
                case "dried_mushroom": return UI.Lang.T("Dried mushrooms", "Nấm khô");
                case "compost": return UI.Lang.T("Compost", "Phân ủ");
                case "feed": return UI.Lang.T("Feed", "Thức ăn gia súc");
                default: return good ?? "";
            }
        }

        // "w:<uID>" for an item that chops into a node, "n:<uID>" for an item with its own node,
        // "wp:<prefab>" / "p:<name>" without nodes. name = the same with node or prefab names, for the fallback.
        private static string KeyOf(GameObject item, out string name)
        {
            name = null;
            WorkableItem work = item.GetComponent<WorkableItem>();
            if (work != null && work.m_nextPrefab != null)
            {
                IngredientOrderNode next = NodeOf(work.m_nextPrefab);
                if (next != null)
                {
                    name = "w:" + next.name;
                    return "w:" + next.m_uID.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                name = "wp:" + BaseName(work.m_nextPrefab.name);
                return name;
            }
            IngredientOrderNode node = NodeOf(item);
            if (node != null)
            {
                name = "n:" + node.name;
                return "n:" + node.m_uID.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            name = "p:" + BaseName(item.name);
            return name;
        }

        private static IngredientOrderNode NodeOf(GameObject go)
        {
            if (NodeField == null) return null;
            IngredientPropertiesComponent props = go.GetComponent<IngredientPropertiesComponent>();
            return props != null ? NodeField.GetValue(props) as IngredientOrderNode : null;
        }

        private static string BaseName(string name)
        {
            if (name == null) return "";
            int clone = name.IndexOf("(Clone)", StringComparison.Ordinal);
            return (clone >= 0 ? name.Substring(0, clone) : name).Trim();
        }

        internal static uint EntityOf(GameObject go)
        {
            if (go == null) return 0;
            uint id = EntitySerialisationRegistry.GetId(go);
            return id == EntitySerialisationRegistry.kInvalidEntityID ? 0 : id;
        }
    }

    /// <summary>Every machine: stand-in items spawned in a Frontier scene get their look (wheat sheaf, jar, sack; seed pouch from a seed crate).</summary>
    [HarmonyPatch(typeof(SpawnableEntityCollection), "SpawnEntity")]
    internal static class WheatRestylePatch
    {
        private static void Postfix(SpawnableEntityCollection __instance, GameObject __result)
        {
            try
            {
                if (__result == null || !Frontier.Active) return;
                Art.Crops.Restyle(__result, Art.Crops.LookOf(Goods.Of(__result), Stations.FromSeedCrate(__instance, __result.transform.rotation)));
            }
            catch (Exception e)
            {
                Plugin.Fail("Goods.WheatRestyle", e);
            }
        }
    }
}
