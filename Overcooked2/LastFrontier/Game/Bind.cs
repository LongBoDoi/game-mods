using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastFrontier.Game
{
    /// <summary>A named point of a Frontier scene: a special station or a Transform-only marker.</summary>
    public sealed class Marker
    {
        public string kind;
        public string id;
        public Transform t;
        /// <summary>The vanilla station the DIY loader made under the stub, or null for Transform-only markers.</summary>
        public GameObject station;
    }

    /// <summary>
    /// Finds the scene's markers by name. The generator names the stub of every special station
    /// "LF|kind|id" (under Design/Counters; the DIY loader instantiates the station as the stub's
    /// child) and puts Transform-only markers with the same grammar under Design/LF_Markers.
    /// </summary>
    public static class Bind
    {
        private const string Prefix = "LF|";
        private const string MarkerGroup = "LF_Markers";

        private static readonly List<Marker> s_all = new List<Marker>();
        private static readonly Dictionary<string, List<Marker>> s_byKind = new Dictionary<string, List<Marker>>();
        private static readonly List<Marker> s_none = new List<Marker>();

        public static List<Marker> All { get { return s_all; } }

        public static Marker Find(string kind, string id)
        {
            List<Marker> list;
            if (kind == null || !s_byKind.TryGetValue(kind, out list)) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return list[i];
            return null;
        }

        /// <summary>The marker in a place (several places have a "travel|homestead" or "intake|cargo"); any place's if that place has none.</summary>
        public static Marker Find(string kind, string id, string place)
        {
            List<Marker> list;
            if (kind == null || !s_byKind.TryGetValue(kind, out list)) return null;
            Marker any = null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id != id) continue;
                if (Where.Of(list[i].t.position) == place) return list[i];
                if (any == null) any = list[i];
            }
            return any;
        }

        /// <summary>Every marker of a kind (shared list: do not change it).</summary>
        public static List<Marker> OfKind(string kind)
        {
            List<Marker> list;
            return kind != null && s_byKind.TryGetValue(kind, out list) ? list : s_none;
        }

        /// <summary>Reads the active scene's markers (replacing the last scene's).</summary>
        internal static void Scan()
        {
            Clear();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    string name = t.name;
                    if (name == null || !name.StartsWith(Prefix, System.StringComparison.Ordinal)) continue;
                    int bar = name.IndexOf('|', Prefix.Length);
                    if (bar < 0) continue;
                    var marker = new Marker
                    {
                        kind = name.Substring(Prefix.Length, bar - Prefix.Length),
                        id = name.Substring(bar + 1),
                        t = t,
                        station = UnderMarkerGroup(t) ? null : StationOf(t)
                    };
                    s_all.Add(marker);
                    List<Marker> list;
                    if (!s_byKind.TryGetValue(marker.kind, out list)) s_byKind[marker.kind] = list = new List<Marker>();
                    list.Add(marker);
                }
            }
            int stations = 0;
            foreach (Marker m in s_all)
            {
                if (m.station != null) stations++;
                else if (!UnderMarkerGroup(m.t)) Plugin.Log.LogWarning("Last Frontier: trạm " + m.kind + "|" + m.id + " không có trạm con.");
            }
            Plugin.Log.LogInfo("Last Frontier: " + s_all.Count + " điểm đánh dấu, " + stations + " trạm trong " + scene.name + ".");
        }

        internal static void Clear()
        {
            s_all.Clear();
            s_byKind.Clear();
        }

        private static bool UnderMarkerGroup(Transform t)
        {
            for (Transform p = t.parent; p != null; p = p.parent)
                if (p.name == MarkerGroup) return true;
            return false;
        }

        // The loader's instance is the stub's only child; prefer the child that carries a station.
        private static GameObject StationOf(Transform stub)
        {
            GameObject first = null;
            for (int i = 0; i < stub.childCount; i++)
            {
                GameObject child = stub.GetChild(i).gameObject;
                if (child.GetComponent<AttachStation>() != null || child.GetComponent<PickupItemSpawner>() != null) return child;
                if (first == null) first = child;
            }
            return first;
        }
    }
}
