using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace UIFixes
{
    /// <summary>Both fixes without the game. Icons: for tiles from small to big and 1 to 6 icons, do the ingredients stay on their own tile, off the cooking bar and
    /// off the next utensil's? Rooms: in made-up kitchens of all sizes, does the HUD hide a station from any place where the camera may be?</summary>
    internal static class Check
    {
        private static int bad;

        private static int Main()
        {
            Icons();
            Orders();
            Rooms();
            Console.WriteLine(bad == 0 ? "ok" : bad + " wrong");
            return bad == 0 ? 0 : 1;
        }

        private static void Wrong(string what)
        {
            if (bad++ < 10) Console.WriteLine(what);
        }

        private static void Icons()
        {
            for (float wide = 0.045f; wide < 0.2f; wide += 0.001f)   // a tile's width in screen heights: Highland Market has 0.05, the game's own kitchens 0.07 to 0.1
                for (float tilt = 0.7f; tilt < 0.95f; tilt += 0.05f)   // its height by its width
                    for (int icons = 1; icons <= 6; icons++)
                        foreach (bool cooks in new[] { true, false })
                        {
                            var tile = new Vector2(wide, wide * tilt);
                            float size = ContentsSign.Size(tile, icons), up = ContentsSign.Up(tile, icons, cooks);
                            float across = size * ContentsSign.Wide(icons) / tile.x, half = size * ContentsSign.Tall(icons) / 2f, icon = size * 0.04f;
                            float bottom = (up - half) / tile.y, top = (up + half) / tile.y;
                            string wrong = across > 0.98f ? "touches the next one" : bottom < (cooks ? -0.351f : -0.501f) ? "too low" : top > 0.701f ? "reaches the tile behind"
                                : size > 1f ? "bigger than the game's" : size < 1f && icon < (icons <= 4 ? 0.55f : 0.4f) * tile.y ? "too small to read" : null;   // a crate's picture is 0.6 of its tile
                            if (wrong != null) Wrong("tile " + wide + " x " + tile.y + ", " + icons + " icons" + (cooks ? " on a cooker: " : ": ") + wrong + " (" + across + " wide, " + bottom + " to " + top + ")");
                        }
        }

        /// <summary>As measured in the game: a soup of three, an order of one picture, a salad of four that nobody cooks.</summary>
        private static void Orders()
        {
            foreach (int[] o in new[] { new[] { 1, 3, 1, 176, 192 }, new[] { 1, 1, 1, 128, 192 }, new[] { 4, 1, 0, 272, 144 } })   // parts, pictures in each, signs under each, width, height
            {
                var parts = new List<RecipeWidgetUIController.RecipeTileData> { new RecipeWidgetUIController.RecipeTileData { m_tileDefinition = new RecipeWidgetTile.TileDefinition() } };
                for (int i = 1; i <= o[0]; i++)
                {
                    parts[0].m_children.Add(i);
                    parts.Add(new RecipeWidgetUIController.RecipeTileData { m_tileDefinition = new RecipeWidgetTile.TileDefinition { m_mainPictures = new Sprite[o[1]].ToList(), m_modifierPictures = new Sprite[o[2]].ToList() } });
                }
                Vector2 size = HudRoom.Order(parts.ToArray());
                if (size != new Vector2(o[3], o[4])) Wrong("an order of " + o[0] + " parts is " + size + ", not " + o[3] + " x " + o[4]);
            }
        }

        private static void Rooms()
        {
            var dice = new System.Random(1);
            int stays = 0, moves = 0, back = 0;
            for (int n = 0; n < 400; n++)
            {
                int wide = dice.Next(6, 21), deep = dice.Next(4, 11);   // tiles
                float away = 1f + Mathf.Max(wide, deep * 1.5f) * (1f + 0.3f * (float)dice.NextDouble());   // the game's cameras take in the kitchen with little to spare
                var room = new Room { Tan = 0.364f, Aspect = 16f / 9f, X = 0.5f, Y = 0.5f, Near = away, Far = away + 1f, Right = Vector3.right, Up = new Vector3(0f, 0.6f, 0.8f), Ahead = new Vector3(0f, -0.8f, 0.6f) };
                room.Hud.Add(new Room.Part { Left = -1f, Right = -0.12f, Edge = 0.64f, Top = true });    // orders, coins and clock as in the game
                room.Hud.Add(new Room.Part { Left = -1f, Right = -0.61f, Edge = -0.7f });
                room.Hud.Add(new Room.Part { Left = 0.61f, Right = 1f, Edge = -0.73f });
                for (int i = 0; i < wide; i++)
                    for (int j = 0; j < deep; j++)
                    {
                        if (i > 0 && i < wide - 1 && j > 0 && j < deep - 1 && dice.Next(8) > 0) continue;   // a ring of counters and some in the middle
                        var corners = new Vector3[8];
                        for (int k = 0; k < 8; k++) corners[k] = new Vector3((i - wide / 2f + (k & 1)) * 1.2f, (k & 2) * 0.45f, (j - deep / 2f + (k >> 2)) * 1.2f);
                        Room.Thing thing = room.See(corners);
                        if (thing.Shown) room.Things.Add(thing);
                    }
                int before = Hidden(room, -room.X, room.X, -room.Y, room.Y, room.Near, 0.002f), hardly = Hidden(room, -room.X, room.X, -room.Y, room.Y, room.Near, -0.002f);
                room.Solve();
                bool same = room.X0 == -room.X && room.X1 == room.X && room.Y0 == -room.Y && room.Y1 == room.Y && room.D == room.Near;
                if (same) stays++; else if (room.D == room.Near) moves++; else back++;
                string kitchen = "kitchen " + n + " of " + wide + " x " + deep + " tiles from " + away + " m: ";
                int after = Hidden(room, room.X0, room.X1, room.Y0, room.Y1, room.D, 0.002f);
                if (same ? before > 0 : hardly == 0) Wrong(kitchen + (same ? "nothing done" : "moved for nothing"));
                if (after > 0) Wrong(kitchen + "hides " + after + " stations, " + room.Missing + " m missing");
                if (!room.Suits(room)) Wrong(kitchen + "the answer isn't good enough for itself");
            }
            Console.WriteLine("kitchens: " + stays + " as they are, " + moves + " with the camera moved, " + back + " from further away");
            if (stays < 20 || moves < 20 || back < 20) Wrong("no fair mix of kitchens");
        }

        /// <summary>From the corners of all the places where the camera may be: how many stations lie under a part of the HUD, or beyond the screen's edge more than before, by
        /// more than this?</summary>
        private static int Hidden(Room room, float x0, float x1, float y0, float y1, float near, float air)
        {
            var hidden = new HashSet<Room.Thing>();
            for (int place = 0; place < 8; place++)
            {
                float x = (place & 1) == 0 ? x0 : x1, y = (place & 2) == 0 ? y0 : y1, d = (place & 4) == 0 ? near : Mathf.Max(near, room.Far);
                foreach (Room.Thing t in room.Things)
                {
                    float left = 9f, right = -9f, low = 9f, high = -9f;
                    foreach (Vector3 c in t.Corners)
                    {
                        float tall = room.Tan * (c.z + d), sx = (c.x - x) / (tall * room.Aspect), sy = (c.y - y) / tall;
                        left = Mathf.Min(left, sx); right = Mathf.Max(right, sx); low = Mathf.Min(low, sy); high = Mathf.Max(high, sy);
                    }
                    if (left < -t.Left - air || right > t.Right + air || low < -t.Bottom - air || high > t.Top + air) hidden.Add(t);
                    foreach (Room.Part p in room.Hud)
                        if (right > p.Left + air && left < p.Right - air && (p.Top ? high > p.Edge + air : low < p.Edge - air)) hidden.Add(t);
                }
            }
            return hidden.Count;
        }
    }
}
