using System.Collections.Generic;
using LastFrontier.Core;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// The places of the one-world level, read from its markers: LF|place|key|WxH at each place's centre and
    /// LF|spawn|key.N (N = 1-4) where a chef arriving there stands.
    /// </summary>
    internal static class Where
    {
        private static readonly List<Area> s_areas = new List<Area>();
        private static readonly Dictionary<string, Vector3> s_centre = new Dictionary<string, Vector3>();
        private static readonly Dictionary<string, Vector3> s_spawn = new Dictionary<string, Vector3>();

        /// <summary>Every place's ground rectangle (with its margin).</summary>
        internal static List<Area> Areas { get { return s_areas; } }

        internal static void Scan(List<Marker> all)
        {
            s_areas.Clear();
            s_centre.Clear();
            s_spawn.Clear();
            foreach (Marker m in all)
            {
                if (m.kind == "spawn") s_spawn[m.id] = m.t.position;
                if (m.kind != "place") continue;
                Area a = Places.Parse(m.id, m.t.position.x, m.t.position.z);
                if (a == null) { Plugin.Log.LogWarning("Last Frontier: bad place marker " + m.id); continue; }
                s_areas.Add(a);
                s_centre[a.key] = m.t.position;
            }
        }

        /// <summary>The place holding a point, or "" outside every place.</summary>
        internal static string Of(Vector3 p) { return Places.Of(s_areas, p.x, p.z); }

        internal static string OfChef(PlayerControls c) { return c == null ? "" : Of(c.transform.position); }

        /// <summary>Where chef slot 1-4 stands on arriving at a place (the place's centre if it has no such spawn).</summary>
        internal static Vector3 Spawn(string place, int slot)
        {
            Vector3 p;
            if (s_spawn.TryGetValue(place + "." + Mathf.Clamp(slot, 1, 4), out p)) return p;
            return Centre(place);
        }

        internal static Vector3 Centre(string place)
        {
            Vector3 p;
            return s_centre.TryGetValue(place ?? "", out p) ? p : Vector3.zero;
        }
    }
}
