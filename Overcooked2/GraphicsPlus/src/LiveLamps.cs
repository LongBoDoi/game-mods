using System.Collections.Generic;
using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Live Lamps: the lamps, candles and spotlights a level designer placed are baked into the
    /// level's textures, so they light the walls and floor but nothing that moves; a chef walks
    /// under a lamp and stays dark. Each such lamp gets a real-time twin with the same colour,
    /// strength and reach that lights only what moves: chefs, customers, held and carried items,
    /// pans and plates (their layers). The level itself, already lit by the baked light, is left
    /// alone, so nothing is lit twice.
    /// </summary>
    internal static class LiveLamps
    {
        private static readonly Dictionary<Light, Light> twins = new Dictionary<Light, Light>();
        private static readonly List<Light> gone = new List<Light>();
        private static float nextScan;
        private static int movingLayers = -1;

        internal static void ForceScan() { nextScan = 0f; }

        /// <summary>The layers of things that move. Layer 19 (plates) has no name in the game.</summary>
        private static int MovingLayers
        {
            get
            {
                if (movingLayers != -1) return movingLayers;
                int mask = 1 << 19;
                foreach (string name in new[] { "Players", "Beings", "Attachments", "HeldAttachments", "AttachedBackpack", "PlayersRespawn" })
                {
                    int layer = LayerMask.NameToLayer(name);
                    if (layer >= 0) mask |= 1 << layer;
                }
                movingLayers = mask;
                return mask;
            }
        }

        internal static void Tick(bool on)
        {
            if (!on)
            {
                if (twins.Count > 0) ReleaseAll();
                return;
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1.5f;
                Scan();
            }
            gone.Clear();
            foreach (KeyValuePair<Light, Light> pair in twins)
            {
                Light lamp = pair.Key, twin = pair.Value;
                if (lamp == null || twin == null) { gone.Add(lamp); continue; }
                // Follow the lamp: a level may dim, colour or switch its lamps.
                bool on2 = lamp.isActiveAndEnabled;
                if (twin.enabled != on2) twin.enabled = on2;
                if (twin.color != lamp.color) twin.color = lamp.color;
                if (twin.intensity != lamp.intensity) twin.intensity = lamp.intensity;
                if (twin.range != lamp.range) twin.range = lamp.range;
                if (lamp.type == LightType.Spot && twin.spotAngle != lamp.spotAngle) twin.spotAngle = lamp.spotAngle;
            }
            foreach (Light lamp in gone)
            {
                Light twin;
                if (twins.TryGetValue(lamp, out twin) && twin != null) Object.Destroy(twin.gameObject);
                twins.Remove(lamp);
            }
        }

        private static void Scan()
        {
            foreach (Light light in Object.FindObjectsOfType<Light>())
            {
                if (twins.ContainsKey(light)) continue;
                if (light.type != LightType.Point && light.type != LightType.Spot) continue;
                if (light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked) continue;
                if (light.intensity <= 0f || light.name.StartsWith("GraphicsPlus")) continue;
                var holder = new GameObject("GraphicsPlus live lamp");
                holder.transform.SetParent(light.transform, false);
                Light twin = holder.AddComponent<Light>();
                twin.type = light.type;
                twin.color = light.color;
                twin.intensity = light.intensity;
                twin.range = light.range;
                twin.spotAngle = light.spotAngle;
                twin.cookie = light.cookie;
                twin.shadows = LightShadows.None;
                twin.renderMode = LightRenderMode.Auto;
                twin.cullingMask = light.cullingMask & MovingLayers;
                twins[light] = twin;
            }
        }

        internal static void ReleaseAll()
        {
            foreach (Light twin in twins.Values)
                if (twin != null) Object.Destroy(twin.gameObject);
            twins.Clear();
        }
    }
}
