using System.Collections.Generic;
using LastFrontier.Core;
using UnityEngine;

namespace LastFrontier.UI
{
    /// <summary>
    /// The icons world labels show in place of words: the game's own ingredient and dish pictures, and the
    /// shapes GameArt draws (coin, wood, lock...). A label names one as "good:tomato", "dish:pizza" or "coin".
    /// </summary>
    internal static class Icons
    {
        internal static readonly Color Coin = new Color(0.98f, 0.76f, 0.2f, 1f);

        private static readonly Dictionary<string, Sprite> s_goods = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> s_dishes = new Dictionary<string, Sprite>();
        private static bool s_scanned;

        /// <summary>Goods.Learn: the crate item's own order icon.</summary>
        internal static void LearnGood(string good, Sprite sprite)
        {
            if (sprite != null && good != null) s_goods[good] = sprite;
        }

        /// <summary>Scene change: dish pictures may come from a different round; look again when asked.</summary>
        internal static void Reset()
        {
            s_scanned = false;
        }

        /// <summary>The sprite and tint for <paramref name="key"/>; false when there is none (the caller writes a word).</summary>
        internal static bool Get(string key, out Sprite sprite, out Color colour)
        {
            colour = Color.white;
            sprite = null;
            if (key.StartsWith("good:"))
            {
                string good = key.Substring(5);
                // Stand-ins: wheat is the game's rice, wood has no picture of its own.
                if (good == "wheat") { sprite = GameArt.Shape("wheat"); colour = new Color(0.93f, 0.77f, 0.32f, 1f); }
                else if (good == "wood") { sprite = GameArt.Shape("log"); colour = new Color(0.72f, 0.48f, 0.27f, 1f); }
                // M8 stand-ins drawn as jars and sacks (their game items are other foods restyled).
                else if (good == "jam") { sprite = GameArt.Shape("jar"); colour = new Color(0.78f, 0.2f, 0.42f, 1f); }
                else if (good == "pickles") { sprite = GameArt.Shape("jar"); colour = new Color(0.5f, 0.72f, 0.3f, 1f); }
                else if (good == "dried_mushroom") { sprite = GameArt.Shape("jar"); colour = new Color(0.72f, 0.55f, 0.36f, 1f); }
                else if (good == "salt") { sprite = GameArt.Shape("sack"); colour = new Color(0.95f, 0.95f, 0.97f, 1f); }
                else if (good == "compost") { sprite = GameArt.Shape("sack"); colour = new Color(0.45f, 0.32f, 0.2f, 1f); }
                else if (good == "feed") { sprite = GameArt.Shape("sack"); colour = new Color(0.86f, 0.72f, 0.45f, 1f); }
                else if (s_goods.TryGetValue(good, out sprite) && sprite == null) s_goods.Remove(good);
                return sprite != null;
            }
            if (key.StartsWith("dish:")) return (sprite = Dish(key.Substring(5))) != null;
            if (key.StartsWith("up:")) return Upgrade(key.Substring(3), out sprite, out colour);
            switch (key)
            {
                case "coin": colour = Coin; break;
                case "wood": sprite = GameArt.Shape("log"); colour = new Color(0.72f, 0.48f, 0.27f, 1f); return true;
                case "lock": colour = new Color(0.78f, 0.78f, 0.82f, 1f); break;
                case "tick": colour = new Color(0.45f, 0.9f, 0.35f, 1f); break;
                case "cross": colour = new Color(0.95f, 0.35f, 0.28f, 1f); break;
                case "drop": colour = new Color(0.35f, 0.65f, 1f, 1f); break;
                case "clock": colour = new Color(1f, 0.95f, 0.85f, 1f); break;
                case "rain": colour = new Color(0.62f, 0.78f, 0.98f, 1f); break;
                case "crate": colour = new Color(0.8f, 0.56f, 0.32f, 1f); break;
                case "wheat": colour = new Color(0.93f, 0.77f, 0.32f, 1f); break;
                case "arrow": colour = new Color(1f, 0.95f, 0.85f, 1f); break;
                case "down": colour = new Color(1f, 0.8f, 0.25f, 1f); break;
                case "house": colour = new Color(0.88f, 0.42f, 0.32f, 1f); break;
                case "pine": colour = new Color(0.36f, 0.7f, 0.4f, 1f); break;
                case "flower": colour = new Color(1f, 0.8f, 0.28f, 1f); break;
                case "cloche": colour = new Color(0.85f, 0.88f, 0.92f, 1f); break;
                case "menu": colour = new Color(0.98f, 0.93f, 0.8f, 1f); break;
                case "trophy": colour = new Color(1f, 0.76f, 0.2f, 1f); break;
                case "wave": colour = new Color(0.35f, 0.7f, 0.95f, 1f); break;
                case "heart": colour = new Color(0.95f, 0.4f, 0.45f, 1f); break;
                case "bee": colour = new Color(1f, 0.82f, 0.2f, 1f); break;
                case "map": colour = new Color(0.95f, 0.88f, 0.7f, 1f); break;
                case "sack": colour = new Color(0.86f, 0.72f, 0.45f, 1f); break;
                case "hammer": colour = new Color(0.62f, 0.6f, 0.62f, 1f); break;
                case "pip": sprite = GameArt.Disc; colour = new Color(1f, 0.74f, 0.12f, 1f); return true;
                case "pipoff": sprite = GameArt.Disc; colour = new Color(0.6f, 0.55f, 0.5f, 0.6f); return true;
                case "undo": colour = new Color(0.88f, 0.42f, 0.32f, 1f); break;
                case "cheap": sprite = GameArt.Shape("down"); colour = new Color(0.3f, 0.75f, 0.3f, 1f); return true;
                case "dear": sprite = GameArt.Shape("up"); colour = new Color(0.9f, 0.3f, 0.25f, 1f); return true;
                case "star": sprite = GameArt.Star; colour = new Color(1f, 0.74f, 0.12f, 1f); return true;
            }
            sprite = GameArt.Shape(key);
            return sprite != null;
        }

        /// <summary>The word a label shows when <paramref name="key"/> has no picture.</summary>
        internal static string Word(string key)
        {
            if (key.StartsWith("good:")) return Game.Goods.Name(key.Substring(5));
            if (key.StartsWith("dish:")) return Game.Stations.DishName(key.Substring(5));
            if (key.StartsWith("up:")) return Game.Stations.UpgradeName(key.Substring(3));
            return "";
        }

        /// <summary>The builder's picture for an upgrade ("up:wagon").</summary>
        private static bool Upgrade(string id, out Sprite sprite, out Color colour)
        {
            string shape;
            switch (id)
            {
                case "wagon": shape = "wagon"; colour = new Color(0.72f, 0.48f, 0.27f, 1f); break;
                case "coldbox": shape = "wagon"; colour = new Color(0.55f, 0.8f, 1f, 1f); break;
                case "bed2": shape = "sprout"; colour = new Color(0.45f, 0.78f, 0.35f, 1f); break;
                case "sprinkler": shape = "drop"; colour = new Color(0.35f, 0.65f, 1f, 1f); break;
                case "coldroom": shape = "snow"; colour = new Color(0.55f, 0.8f, 1f, 1f); break;
                case "rod": shape = "fish"; colour = new Color(0.4f, 0.68f, 0.85f, 1f); break;
                case "tables": shape = "table"; colour = new Color(0.8f, 0.56f, 0.32f, 1f); break;
                case "decor": shape = "flower"; colour = new Color(0.95f, 0.5f, 0.65f, 1f); break;
                case "oven": shape = "flame"; colour = new Color(1f, 0.55f, 0.2f, 1f); break;
                case "mill2": shape = "wheat"; colour = new Color(0.93f, 0.77f, 0.32f, 1f); break;
                case "dairy2": shape = "drop"; colour = new Color(0.97f, 0.95f, 0.88f, 1f); break;
                case "preserve2": shape = "jar"; colour = new Color(0.78f, 0.2f, 0.42f, 1f); break;
                case "pigpen": shape = "pig"; colour = new Color(0.98f, 0.66f, 0.7f, 1f); break;
                default: shape = "hammer"; colour = new Color(0.62f, 0.6f, 0.62f, 1f); break;
            }
            sprite = GameArt.Shape(shape);
            return sprite != null;
        }

        private static Sprite Dish(string id)
        {
            Sprite sprite;
            if (s_dishes.TryGetValue(id, out sprite) && sprite != null) return sprite;
            if (s_scanned) return null;
            s_scanned = true;
            // The order pictures of every dish asset loaded with the level (the hub loads all menu dishes).
            foreach (OrderDefinitionNode node in Resources.FindObjectsOfTypeAll<OrderDefinitionNode>())
            {
                DishDef d = node != null ? Defs.DishByRecipe(node.name) : null;
                if (d == null || node.m_orderGuiDescription == null || node.m_orderGuiDescription.Length == 0) continue;
                RecipeWidgetUIController.RecipeTileData tile = node.m_orderGuiDescription[0];
                if (tile == null || tile.m_tileDefinition == null || tile.m_tileDefinition.m_mainPictures == null) continue;
                foreach (Sprite picture in tile.m_tileDefinition.m_mainPictures)
                    if (picture != null) { s_dishes[d.id] = picture; break; }
            }
            return s_dishes.TryGetValue(id, out sprite) ? sprite : null;
        }
    }
}
