using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// What the scripted chefs need to know about the loaded kitchen, gathered once while it
    /// loads: every surface and what kind it is, the serving hatches, the crates, and a route to
    /// each of them. During measured frames the chefs only read these lists; nothing searches the
    /// scene, so the frame time is the game's own.
    /// </summary>
    internal sealed class KitchenIndex
    {
        private static readonly FieldInfo WorkstationItem = AccessTools.Field(typeof(ServerWorkstation), "m_item");

        internal readonly KitchenMap Map;
        internal readonly ServerAttachStation[] Stations;
        internal readonly bool[] Plain;        // a counter with no board, hob, sink, crate or hatch
        internal readonly bool[] PlateReturn;  // where used plates come back
        internal readonly ServerFlammable[] StationFire;
        internal readonly ServerPlateStation[] Hatches;
        internal readonly ServerFlammable[] Flammables;

        // How items on stations were found (logged per kitchen): by the station, by the board,
        // by place. Only "by place" costs a physics query.
        internal int ByStation, ByBoard, ByPlace;

        private readonly Collider[] near = new Collider[16];

        internal KitchenIndex(KitchenMap map, IList<Component> alsoRouteTo)
        {
            Map = map;
            Stations = Object.FindObjectsOfType<ServerAttachStation>();
            Plain = new bool[Stations.Length];
            PlateReturn = new bool[Stations.Length];
            StationFire = new ServerFlammable[Stations.Length];
            for (int i = 0; i < Stations.Length; i++)
            {
                ServerAttachStation s = Stations[i];
                Plain[i] = PlainCounter(s);
                PlateReturn[i] = s.GetComponent<PlateReturnStation>() != null;
                StationFire[i] = s.GetComponent<ServerFlammable>();
                map.Prepare(s.transform.position);
            }
            Hatches = Object.FindObjectsOfType<ServerPlateStation>();
            foreach (ServerPlateStation hatch in Hatches) map.Prepare(hatch.transform.position);
            foreach (Component c in alsoRouteTo) if (c != null) map.Prepare(c.transform.position);
            Flammables = Object.FindObjectsOfType<ServerFlammable>();
        }

        /// <summary>A counter with no board, hob, sink, crate or hatch.</summary>
        internal static bool PlainCounter(ServerAttachStation s)
        {
            return s != null && s.GetComponent<Workstation>() == null && s.GetComponent<CookingStation>() == null
                && s.GetComponent<WashingStation>() == null && s.GetComponent<PlateReturnStation>() == null
                && s.GetComponent<ServerPlateStation>() == null && s.GetComponent<ServerPickupItemSpawner>() == null;
        }

        /// <summary>What lies on <paramref name="station"/>, not held by a chef: asked of the
        /// station, then of its board, and only then looked for by place (a small physics query,
        /// nothing scanned).</summary>
        internal GameObject ItemOn(ServerAttachStation station)
        {
            if (station == null) return null;
            GameObject item = station.InspectItem();
            if (item != null) { ByStation++; return item; }
            ServerWorkstation board = WorkstationItem != null ? station.GetComponent<ServerWorkstation>() : null;
            if (board != null)
            {
                var work = WorkstationItem.GetValue(board) as ServerWorkableItem;
                if (work != null && !IsHeld(work.gameObject)) { ByBoard++; return work.gameObject; }
            }
            Vector3 top = station.transform.position;
            int n = Physics.OverlapSphereNonAlloc(top + Vector3.up * 0.5f, 0.7f, near, ~0, QueryTriggerInteraction.Collide);
            GameObject best = null;
            float bestDistance = 0.7f * 0.7f;
            for (int i = 0; i < n; i++)
            {
                ServerPhysicalAttachment thing = near[i].GetComponentInParent<ServerPhysicalAttachment>();
                if (thing == null || IsHeld(thing.gameObject)) continue;
                Vector3 p = thing.transform.position;
                float d = (p.x - top.x) * (p.x - top.x) + (p.z - top.z) * (p.z - top.z);
                if (d < bestDistance && p.y > top.y - 0.1f && p.y < top.y + 1.5f) { bestDistance = d; best = thing.gameObject; }
            }
            if (best != null) ByPlace++;
            return best;
        }

        internal static bool IsHeld(GameObject item)
        {
            for (Transform t = item.transform.parent; t != null; t = t.parent)
                if (t.GetComponent<PlayerControls>() != null) return true;
            return false;
        }
    }
}
