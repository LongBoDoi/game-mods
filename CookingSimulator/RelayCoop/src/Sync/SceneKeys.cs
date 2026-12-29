using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RelayCoop
{
    // Identifies a fixed scene object (stove switch, door, drawer, stand, spawn point) the same way on
    // every machine that loaded the same kitchen. The game's own ids collide (two ovens with id 88,
    // doors sharing ids with spawn points), so the key is the object's place in the hierarchy:
    //     <scene>/<name>[n]/<name>[n]/...#<ComponentType>[k]
    // where [n] is the index among siblings with the same name and [k] the index among components of the
    // same type on that GameObject. Names make it stable when spawned objects (always "...(Clone)",
    // appended at the end of child lists) come and go. Sent over the wire as a 32-bit FNV-1a hash.
    //
    // Not for movables: they move between parents. Use their GlobalId (NetIds) instead, and for a spawn
    // point that belongs to a movable, the movable's GlobalId plus the spawn point's index.
    public static class SceneKeys
    {
        private static readonly Dictionary<Component, int> idOf = new Dictionary<Component, int>();
        private static readonly Dictionary<int, Component> byId = new Dictionary<int, Component>();
        private static readonly HashSet<Type> scanned = new HashSet<Type>();

        public static void Reset() { idOf.Clear(); byId.Clear(); scanned.Clear(); }

        public static int Id(Component c)
        {
            if (c == null) return 0;
            if (idOf.TryGetValue(c, out var id)) return id;
            id = Hash(Path(c));
            idOf[c] = id;
            if (byId.TryGetValue(id, out var other) && other != null && other != c)
                Log.Warn($"Scene key clash: {Path(c)} and {Path(other)}; keeping the first");
            else byId[id] = c;
            return id;
        }

        // Finds the component of type T with this id. Scans every loaded object of type T the first time
        // a type is asked for (and again on a miss, in case objects were enabled or created since).
        public static T Find<T>(int id) where T : Component
        {
            if (id == 0) return null;
            if (byId.TryGetValue(id, out var c) && c != null && c is T t) return t;
            if (!scanned.Contains(typeof(T)) || c == null)
            {
                scanned.Add(typeof(T));
                foreach (var o in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Id(o);
                if (byId.TryGetValue(id, out c) && c is T t2) return t2;
            }
            return null;
        }

        // Hash of the current path, without remembering it as this object's key.
        internal static int PathHash(Component c) => Hash(Path(c));

        public static string Path(Component c)
        {
            var sb = new StringBuilder();
            var parts = new List<string>();
            for (var t = c.transform; t != null; t = t.parent)
            {
                int n = 0;
                if (t.parent != null)
                {
                    for (int i = 0; i < t.parent.childCount; i++)
                    {
                        var s = t.parent.GetChild(i);
                        if (s == t) break;
                        if (s.name == t.name) n++;
                    }
                }
                else
                {
                    foreach (var root in t.gameObject.scene.GetRootGameObjects())
                    {
                        if (root.transform == t) break;
                        if (root.name == t.name) n++;
                    }
                }
                parts.Add(n == 0 ? t.name : $"{t.name}[{n}]");
            }
            parts.Reverse();
            sb.Append(c.gameObject.scene.name).Append('/').Append(string.Join("/", parts));
            var comps = c.GetComponents(c.GetType());
            int k = Array.IndexOf(comps, c);
            sb.Append('#').Append(c.GetType().Name);
            if (k > 0) sb.Append('[').Append(k).Append(']');
            return sb.ToString();
        }

        private static int Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in s) { h ^= ch; h *= 16777619; }
                return h == 0 ? 1 : (int)h;
            }
        }
    }

    // GlobalId authority. The game gives a movable a random id the first time it is read. In a session
    // each player hands out ids from its own range instead, so any player can create an object and tell
    // the others its id without asking the host: slot s uses ((s + 1) << 24) + counter. Ids that came
    // from a save are random and stay as they are.
    [HarmonyLib.HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.GetGlobalId))]
    public static class NetIds
    {
        private static int counter;

        public static int SlotOf(int globalId) => (globalId >> 24) - 1;

        static bool Prefix(SaveLoadManager __instance, ref int __result)
        {
            if (!Session.Active || Session.LocalSlot < 0) return true;
            var used = __instance.globalIds;
            int id;
            do { counter = (counter + 1) & 0xFFFFFF; id = ((Session.LocalSlot + 1) << 24) | counter; }
            while (used != null && used.Contains(id));
            used?.Add(id);
            __result = id;
            return false;
        }
    }
}

namespace RelayCoop
{
    // Keys are only valid for one loaded kitchen.
    internal sealed class SceneKeysReset : Module
    {
        public override void Init()
        {
            Session.WorldEntered += SceneKeys.Reset;
            Session.WorldExited += SceneKeys.Reset;
        }
    }
}
