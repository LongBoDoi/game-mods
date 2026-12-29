using UnityEngine;

namespace GraphicsPlus
{
    /// <summary>
    /// Where the kitchen is: the box around every counter and station (each is an
    /// <see cref="AttachStation"/>), from the floor to a chef's height. Found again every two
    /// seconds, since some kitchens move. Empty outside kitchens (menus, the world map).
    /// </summary>
    internal static class Kitchen
    {
        private static Bounds bounds;

        /// <summary>The kitchen floor's height: where its counters and stations stand.</summary>
        internal static float FloorY;
        private static bool found;
        private static float nextScan;

        /// <summary>Counters and stations a kitchen has at least; fewer is not a kitchen.</summary>
        private const int MinStations = 4;

        internal static void ForceScan() { nextScan = 0f; found = false; }

        internal static bool TryGet(out Bounds box)
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2f;
                Scan();
            }
            box = bounds;
            return found;
        }

        private static void Scan()
        {
            int count = 0;
            float floor = float.MaxValue;
            Bounds box = new Bounds();
            foreach (AttachStation station in Object.FindObjectsOfType<AttachStation>())
            {
                Vector3 p = station.transform.position;
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) continue;
                if (p.y < floor) floor = p.y;
                if (count == 0) box = new Bounds(p, Vector3.zero);
                else box.Encapsulate(p);
                count++;
            }
            found = count >= MinStations;
            if (!found) return;
            FloorY = floor;
            // Counter tops sit about a metre up; chefs stand on the floor below them.
            box.Encapsulate(new Vector3(box.min.x - 0.6f, box.min.y - 0.2f, box.min.z - 0.6f));
            box.Encapsulate(new Vector3(box.max.x + 0.6f, box.max.y + 1.4f, box.max.z + 0.6f));
            bounds = box;
        }

        /// <summary>The nearest and furthest the kitchen is from <paramref name="camera"/>, along
        /// its view (the depth the depth of field works in).</summary>
        internal static bool Depths(Camera camera, out float near, out float far)
        {
            near = far = 0f;
            Bounds box;
            if (!TryGet(out box)) return false;
            Transform t = camera.transform;
            Vector3 from = t.position, forward = t.forward;
            if (float.IsNaN(from.x) || float.IsNaN(from.y) || float.IsNaN(from.z)) return false;
            near = float.MaxValue;
            far = float.MinValue;
            Vector3 min = box.min, max = box.max;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                float depth = Vector3.Dot(corner - from, forward);
                if (depth < near) near = depth;
                if (depth > far) far = depth;
            }
            near = Mathf.Max(near, camera.nearClipPlane + 0.5f);
            return far > near;
        }
    }
}
