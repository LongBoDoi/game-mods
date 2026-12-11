using System.Collections.Generic;

namespace LastFrontier.Core
{
    /// <summary>A place of the one-world level: its key and its ground rectangle (world x, z), widened by a margin.</summary>
    public sealed class Area
    {
        public string key;
        public float x0, z0, x1, z1;
    }

    /// <summary>
    /// All places live side by side in one level (levels/build_frontier.py PLACES), so where a chef is comes from its
    /// position alone: nothing about it is stored or synced.
    /// </summary>
    public static class Places
    {
        private const float Tile = 1.2f, Margin = 2f;

        /// <summary>The key of the place holding (x, z), or "" outside every place.</summary>
        public static string Of(IList<Area> all, float x, float z)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Area p = all[i];
                if (x >= p.x0 && x <= p.x1 && z >= p.z0 && z <= p.z1) return p.key;
            }
            return "";
        }

        /// <summary>A place from its marker id "key|WxH" (W, H in tiles) centred on (cx, cz); null if malformed.</summary>
        public static Area Parse(string id, float cx, float cz)
        {
            int bar = id == null ? -1 : id.IndexOf('|');
            if (bar <= 0) return null;
            string[] size = id.Substring(bar + 1).Split('x');
            int w, h;
            if (size.Length != 2 || !int.TryParse(size[0], out w) || !int.TryParse(size[1], out h) || w < 1 || h < 1) return null;
            float hw = w * Tile / 2f + Margin, hh = h * Tile / 2f + Margin;
            return new Area { key = id.Substring(0, bar), x0 = cx - hw, x1 = cx + hw, z0 = cz - hh, z1 = cz + hh };
        }
    }
}
