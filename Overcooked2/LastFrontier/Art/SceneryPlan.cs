using System;
using System.Collections.Generic;

namespace LastFrontier.Art
{
    /// <summary>A ground or water rectangle in metres (type grass, dirt, sand, wood, stone or water).</summary>
    public sealed class Patch
    {
        public string type;
        public float x0, z0, x1, z1;

        public bool Has(float x, float z)
        {
            return x >= x0 - 0.001f && x <= x1 + 0.001f && z >= z0 - 0.001f && z <= z1 + 0.001f;
        }
    }

    /// <summary>A stretch of one map side where water or a road carries on past the edge. from..to run along the side
    /// (x for North and South, z for East and West).</summary>
    public sealed class Strip
    {
        public int side;
        public string type;
        public float from, to;
    }

    /// <summary>A point on the map in metres (a road sign).</summary>
    public sealed class Spot
    {
        public float x, z;
    }

    /// <summary>
    /// What lies around a map, decided from its ground and water rectangles alone (no Unity types: tested under mono).
    /// North is +z (layout row 0), east is +x.
    /// </summary>
    public static class SceneryPlan
    {
        public const float Tile = 1.2f;
        public const int North = 0, East = 1, South = 2, West = 3;

        /// <summary>How far the scenery reaches past a side: the camera sees least past the south (its near) side.</summary>
        public static float Reach(int side)
        {
            return side == South ? 40f : 55f;
        }

        public static bool Bounds(List<Patch> areas, out float x0, out float z0, out float x1, out float z1)
        {
            x0 = z0 = float.MaxValue;
            x1 = z1 = float.MinValue;
            if (areas == null || areas.Count == 0) return false;
            foreach (Patch a in areas)
            {
                x0 = Math.Min(x0, a.x0); z0 = Math.Min(z0, a.z0);
                x1 = Math.Max(x1, a.x1); z1 = Math.Max(z1, a.z1);
            }
            return true;
        }

        /// <summary>Water within 2 tiles of a side carries on as water; dirt within 3 tiles carries on as a road, but only
        /// where a road sign stands within 3 tiles of that side (its nearest) and 2 tiles of the road (paths that merely run near the
        /// border stay inside). Water first; one strip per run of tiles along each side.</summary>
        public static List<Strip> Edges(List<Patch> areas, List<Spot> signs)
        {
            var strips = new List<Strip>();
            float x0, z0, x1, z1;
            if (!Bounds(areas, out x0, out z0, out x1, out z1)) return strips;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side == North || side == South;
                float a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1;
                int n = Math.Max(1, (int)Math.Round((a1 - a0) / Tile));
                float step = (a1 - a0) / n;
                Strip run = null;
                for (int i = 0; i < n; i++)
                {
                    float u = a0 + (i + 0.5f) * step;
                    string type = Sample(areas, side, u, x0, z0, x1, z1, "water", 2) ? "water"
                        : Sample(areas, side, u, x0, z0, x1, z1, "dirt", 3) ? "road" : null;
                    if (run != null && run.type == type) { run.to = a0 + (i + 1) * step; continue; }
                    run = null;
                    if (type == null) continue;
                    run = new Strip { side = side, type = type, from = a0 + i * step, to = a0 + (i + 1) * step };
                    strips.Add(run);
                }
            }
            strips.RemoveAll(s => s.type == "road" && !Signed(s, signs, x0, z0, x1, z1));
            return strips;
        }

        private static bool Signed(Strip s, List<Spot> signs, float x0, float z0, float x1, float z1)
        {
            if (signs == null) return false;
            foreach (Spot p in signs)
            {
                float depth, along;
                switch (s.side)
                {
                    case North: depth = z1 - p.z; along = p.x; break;
                    case South: depth = p.z - z0; along = p.x; break;
                    case East: depth = x1 - p.x; along = p.z; break;
                    default: depth = p.x - x0; along = p.z; break;
                }
                // A sign belongs to the side it stands nearest (a sign by a corner is not a road out of both sides).
                float nearest = Math.Min(Math.Min(z1 - p.z, p.z - z0), Math.Min(x1 - p.x, p.x - x0));
                if (depth > nearest + 0.001f) continue;
                if (depth >= 0f && depth <= 3f * Tile && along >= s.from - 2f * Tile && along <= s.to + 2f * Tile) return true;
            }
            return false;
        }

        /// <summary>Any `type` rectangle at depths 0.5, 1.5... (tiles) inside the side at position u along it.</summary>
        private static bool Sample(List<Patch> areas, int side, float u, float x0, float z0, float x1, float z1, string type, int tiles)
        {
            for (int k = 0; k < tiles; k++)
            {
                float depth = (k + 0.5f) * Tile, x, z;
                switch (side)
                {
                    case North: x = u; z = z1 - depth; break;
                    case South: x = u; z = z0 + depth; break;
                    case East: x = x1 - depth; z = u; break;
                    default: x = x0 + depth; z = u; break;
                }
                foreach (Patch a in areas)
                    if (a.type == type && a.Has(x, z)) return true;
            }
            return false;
        }

        /// <summary>The surround's look, from the scene name; any other scene gets "default".</summary>
        public static string Theme(string sceneName)
        {
            string key = sceneName ?? "";
            if (key.StartsWith("s_lf_", StringComparison.Ordinal)) key = key.Substring(5);
            switch (key)
            {
                case "homestead":
                case "greenvale":
                case "meadow":
                case "coast":
                case "festival":
                    return key;
                default:
                    return "default";
            }
        }

        /// <summary>Distance from the rectangle (0 inside).</summary>
        public static float Outside(float x0, float z0, float x1, float z1, float x, float z)
        {
            float dx = Math.Max(Math.Max(x0 - x, 0f), x - x1), dz = Math.Max(Math.Max(z0 - z, 0f), z - z1);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
