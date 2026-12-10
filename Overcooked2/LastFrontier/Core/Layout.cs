using System.Collections.Generic;

namespace LastFrontier.Core
{
    /// <summary>A movable unit at its default spot. size 2 = a sink or pass; offs != null = a group (dc,dr pairs, 0,0 = the anchor), which never turns.</summary>
    public sealed class Unit
    {
        public string key = "";
        public int c, r, q;
        public int size = 1;
        public int[] offs;
    }

    /// <summary>The generator's layout grid: '.' placeable, ',' walk only, '1'-'4' spawns, ' ' neither.</summary>
    public sealed class Board
    {
        public int W, H;
        public string[] rows;

        public static Board Parse(string text)
        {
            var lines = new List<string>((text ?? "").Replace("\r", "").Split('\n'));
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            var b = new Board { rows = lines.ToArray(), H = lines.Count };
            foreach (var l in lines) if (l.Length > b.W) b.W = l.Length;
            return b;
        }

        /// <summary>' ' off the map.</summary>
        public char At(int c, int r)
        {
            return r >= 0 && r < H && c >= 0 && c < rows[r].Length ? rows[r][c] : ' ';
        }
    }

    /// <summary>Homestead rearranging: where units stand (World.layout) and which moves keep the kitchen playable.</summary>
    public static class Layout
    {
        // q0 north (+Z, row - 1), q1 east (+X), q2 south, q3 west
        private static readonly int[] DC = { 0, 1, 0, -1 };
        private static readonly int[] DR = { -1, 0, 1, 0 };

        public static int Dc(int q) { return DC[q & 3]; }
        public static int Dr(int q) { return DR[q & 3]; }

        public static List<int[]> Tiles(Unit u, int c, int r, int q)
        {
            var t = new List<int[]>();
            if (u.offs != null)
                for (int i = 0; i + 1 < u.offs.Length; i += 2) t.Add(new[] { c + u.offs[i], r + u.offs[i + 1] });
            else
            {
                t.Add(new[] { c, r });
                if (u.size == 2) t.Add(new[] { c + Dc(q + 1), r + Dr(q + 1) });
            }
            return t;
        }

        /// <summary>The saved spot, or the default.</summary>
        public static Place Where(World w, Unit u)
        {
            foreach (var p in w.layout) if (p != null && p.unit == u.key) return p;
            return new Place { unit = u.key, c = u.c, r = u.r, q = u.q };
        }

        /// <summary>null = the move is fine; else unknown | bounds | floor | taken | reach.</summary>
        public static string Check(World w, Board b, List<Unit> units, string key, int c, int r, int q)
        {
            var u = Find(units, key);
            if (u == null) return "unknown";
            return Fit(w, b, units, u, c, r, q) ?? Reach(w, b, units, u, c, r, q);
        }

        /// <summary>Moves the unit standing at (fc,fr); false if it is no longer there or the spot fails Check.</summary>
        public static bool Move(World w, Board b, List<Unit> units, string key, int fc, int fr, int c, int r, int q)
        {
            var u = Find(units, key);
            if (u == null) return false;
            q = u.offs != null ? u.q : q & 3;   // groups never turn
            var p = Where(w, u);
            if (p.c != fc || p.r != fr || Check(w, b, units, key, c, r, q) != null) return false;
            w.layout.RemoveAll(x => x != null && x.unit == key);
            if (c != u.c || r != u.r || q != u.q) w.layout.Add(new Place { unit = key, c = c, r = r, q = q });
            return true;
        }

        public static void Reset(World w)
        {
            w.layout.Clear();
        }

        /// <summary>Drops entries for unknown units, duplicates and bad spots; everything if the result fails the reach check. Returns entries dropped.</summary>
        public static int Sanitize(World w, Board b, List<Unit> units)
        {
            int before = w.layout.Count;
            // A dropped entry puts its unit back on its default spot, which may now overlap another entry: repeat until stable.
            for (bool again = true; again; )
            {
                again = false;
                for (int i = 0; i < w.layout.Count && !again; i++)
                {
                    var p = w.layout[i];
                    var u = p == null ? null : Find(units, p.unit);
                    if (u != null && Where(w, u) == p && Fit(w, b, units, u, p.c, p.r, p.q) == null) continue;
                    w.layout.RemoveAt(i);
                    again = true;
                }
            }
            if (Reach(w, b, units, null, 0, 0, 0) != null) w.layout.Clear();
            return before - w.layout.Count;
        }

        /// <summary>false when turning it on while the restaurant is open.</summary>
        public static bool SetMode(World w, bool on, string who)
        {
            if (w == null || (on && w.restaurantOpen)) return false;
            if (w.layoutMode == on) return true;
            w.layoutMode = on;
            FeedLog.Push(w, "layout", who, "", "", on ? 1 : 0);
            return true;
        }

        private static Unit Find(List<Unit> units, string key)
        {
            foreach (var u in units) if (u.key == key) return u;
            return null;
        }

        private static bool In(Board b, int c, int r)
        {
            return c >= 0 && r >= 0 && c < b.W && r < b.H;
        }

        private static bool Walk(char ch)
        {
            return ch == '.' || ch == ',' || (ch >= '1' && ch <= '4');
        }

        // Every new tile on '.' and off the other units' current tiles (the unit's own old tiles are free).
        private static string Fit(World w, Board b, List<Unit> units, Unit u, int c, int r, int q)
        {
            var mine = Tiles(u, c, r, q);
            foreach (var t in mine)
            {
                if (!In(b, t[0], t[1])) return "bounds";
                if (b.At(t[0], t[1]) != '.') return "floor";
            }
            foreach (var o in units)
            {
                if (o == u) continue;
                var p = Where(w, o);
                foreach (var t in Tiles(o, p.c, p.r, p.q))
                    foreach (var m in mine)
                        if (t[0] == m[0] && t[1] == m[1]) return "taken";
            }
            return null;
        }

        // check_reach (build_level.py) without belts or portals, with `moved` at (mc,mr,mq): chef 1 walks to every
        // other chef and every free walkable tile, and to a side of every unit (a pair's long side, a group's anchor).
        private static string Reach(World w, Board b, List<Unit> units, Unit moved, int mc, int mr, int mq)
        {
            var at = new Place[units.Count];
            var covered = new bool[b.W, b.H];
            for (int i = 0; i < units.Count; i++)
            {
                at[i] = units[i] == moved ? new Place { c = mc, r = mr, q = mq } : Where(w, units[i]);
                foreach (var t in Tiles(units[i], at[i].c, at[i].r, at[i].q))
                    if (In(b, t[0], t[1])) covered[t[0], t[1]] = true;
            }
            var seen = new bool[b.W, b.H];
            var stack = new Stack<int[]>();
            for (int r = 0; r < b.H; r++)
                for (int c = 0; c < b.W; c++)
                    if (b.At(c, r) == '1') stack.Push(new[] { c, r });
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                int c = p[0], r = p[1];
                if (!In(b, c, r) || seen[c, r] || covered[c, r] || !Walk(b.At(c, r))) continue;
                seen[c, r] = true;
                for (int d = 0; d < 4; d++) stack.Push(new[] { c + Dc(d), r + Dr(d) });
            }
            for (int r = 0; r < b.H; r++)
                for (int c = 0; c < b.W; c++)
                    if (Walk(b.At(c, r)) && !covered[c, r] && !seen[c, r]) return "reach";   // spawns 2-4 included
            for (int i = 0; i < units.Count; i++)
            {
                var p = at[i];
                bool ok = false;
                if (units[i].size == 2 && units[i].offs == null)
                {
                    foreach (var t in Tiles(units[i], p.c, p.r, p.q))
                        ok |= Seen(b, seen, t[0] + Dc(p.q), t[1] + Dr(p.q)) || Seen(b, seen, t[0] + Dc(p.q + 2), t[1] + Dr(p.q + 2));
                }
                else
                    for (int d = 0; d < 4; d++) ok |= Seen(b, seen, p.c + Dc(d), p.r + Dr(d));
                if (!ok) return "reach";
            }
            return null;
        }

        private static bool Seen(Board b, bool[,] seen, int c, int r)
        {
            return In(b, c, r) && seen[c, r];
        }
    }
}
