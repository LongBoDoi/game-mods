using UnityEngine;

namespace LastFrontier.Art
{
    /// <summary>The one source of colour for every procedural mesh (sRGB, used as-is: the game renders in gamma space).</summary>
    public static class Palette
    {
        public static readonly Color32 Grass = new Color32(141, 191, 90, 255);
        public static readonly Color32 GrassLight = new Color32(164, 206, 104, 255);
        public static readonly Color32 GrassDark = new Color32(94, 154, 69, 255);
        public static readonly Color32 Moss = new Color32(76, 127, 58, 255);
        public static readonly Color32 Dirt = new Color32(201, 160, 106, 255);
        public static readonly Color32 DirtDark = new Color32(170, 128, 82, 255);
        public static readonly Color32 Soil = new Color32(122, 82, 54, 255);
        public static readonly Color32 SoilWet = new Color32(92, 61, 41, 255);
        public static readonly Color32 Wood = new Color32(201, 142, 87, 255);
        public static readonly Color32 WoodLight = new Color32(222, 178, 120, 255);
        public static readonly Color32 WoodDark = new Color32(138, 90, 54, 255);
        public static readonly Color32 Bark = new Color32(107, 74, 51, 255);
        public static readonly Color32 Leaf = new Color32(111, 175, 63, 255);
        public static readonly Color32 LeafLight = new Color32(150, 200, 84, 255);
        public static readonly Color32 LeafDark = new Color32(78, 138, 53, 255);
        public static readonly Color32 Pine = new Color32(63, 122, 74, 255);
        public static readonly Color32 PineLight = new Color32(92, 152, 90, 255);
        public static readonly Color32 Stone = new Color32(169, 169, 160, 255);
        public static readonly Color32 StoneDark = new Color32(119, 118, 111, 255);
        public static readonly Color32 Water = new Color32(79, 163, 199, 255);
        public static readonly Color32 WaterDeep = new Color32(47, 126, 166, 255);
        public static readonly Color32 Foam = new Color32(200, 232, 238, 255);
        public static readonly Color32 Glass = new Color32(170, 214, 230, 255);
        public static readonly Color32 Sand = new Color32(226, 206, 150, 255);
        public static readonly Color32 Pig = new Color32(240, 170, 170, 255);
        public static readonly Color32 Wheat = new Color32(231, 195, 90, 255);
        public static readonly Color32 Hay = new Color32(216, 180, 92, 255);
        public static readonly Color32 Tomato = new Color32(216, 69, 43, 255);
        public static readonly Color32 Lettuce = new Color32(140, 203, 78, 255);
        public static readonly Color32 Carrot = new Color32(238, 138, 42, 255);
        public static readonly Color32 Potato = new Color32(196, 154, 92, 255);
        public static readonly Color32 Onion = new Color32(232, 214, 160, 255);
        public static readonly Color32 Berry = new Color32(74, 87, 168, 255);
        public static readonly Color32 BerryUnripe = new Color32(170, 196, 98, 255);
        public static readonly Color32 MushroomCap = new Color32(184, 107, 62, 255);
        public static readonly Color32 Toadstool = new Color32(208, 74, 58, 255);
        public static readonly Color32 Stem = new Color32(242, 232, 213, 255);
        public static readonly Color32 Barn = new Color32(184, 71, 58, 255);
        public static readonly Color32 Awning = new Color32(217, 83, 79, 255);
        public static readonly Color32 Canvas = new Color32(244, 235, 217, 255);
        public static readonly Color32 Cream = new Color32(241, 227, 198, 255);
        public static readonly Color32 Shingle = new Color32(125, 78, 58, 255);
        public static readonly Color32 ShingleDark = new Color32(98, 60, 46, 255);
        public static readonly Color32 Slate = new Color32(91, 101, 119, 255);
        public static readonly Color32 Iron = new Color32(74, 74, 80, 255);
        public static readonly Color32 Rope = new Color32(201, 178, 122, 255);
        public static readonly Color32 Gold = new Color32(233, 185, 73, 255);
        public static readonly Color32 Glow = new Color32(255, 226, 154, 255);
        public static readonly Color32 FlowerRed = new Color32(224, 82, 74, 255);
        public static readonly Color32 FlowerYellow = new Color32(242, 201, 76, 255);
        public static readonly Color32 FlowerWhite = new Color32(247, 243, 234, 255);
        public static readonly Color32 FlowerPink = new Color32(236, 143, 176, 255);
        public static readonly Color32 FlowerBlue = new Color32(110, 143, 224, 255);
        public static readonly Color32 Magenta = new Color32(255, 0, 255, 255);

        public static readonly Color32[] Flowers = { FlowerRed, FlowerYellow, FlowerWhite, FlowerPink, FlowerBlue };

        /// <summary>Multiplies the value (k &lt; 1 darker, k &gt; 1 lighter); alpha kept.</summary>
        public static Color32 Shade(Color32 c, float k)
        {
            return new Color32(B(c.r * k), B(c.g * k), B(c.b * k), c.a);
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return Color32.Lerp(a, b, Mathf.Clamp01(t));
        }

        /// <summary>Seeded value jitter of ±amount (0.04 = ±4%).</summary>
        public static Color32 Vary(Color32 c, System.Random r, float amount)
        {
            return Shade(c, 1f + ((float)r.NextDouble() * 2f - 1f) * amount);
        }

        private static byte B(float v)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
        }
    }
}
