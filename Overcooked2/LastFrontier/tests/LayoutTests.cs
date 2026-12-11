using System;
using System.Collections.Generic;
using LastFrontier.Core;

namespace LastFrontier.Tests
{
    public static class LayoutTests
    {
        private static int pass, fail;

        // e sits in a corner whose only side is (0,1); s is a pair (2,0)-(3,0) served from row 1; g is a 2x2 group.
        private static readonly string BoardA =
            ". ... ,\n" +
            ".......\n" +
            "1.....2\n" +
            ".......\n" +
            ".......\n";

        // (3,2) is the only way from chef 1 to chef 2.
        private static readonly string BoardB =
            "1.. ..2\r\n" +
            "... ...\r\n" +
            ".......\r\n";

        private static List<Unit> UnitsA()
        {
            return new List<Unit>
            {
                new Unit { key = "e", c = 0, r = 0 },
                new Unit { key = "a", c = 1, r = 3 },
                new Unit { key = "s", c = 2, r = 0, size = 2 },
                new Unit { key = "g", c = 5, r = 3, offs = new[] { 0, 0, 1, 0, 0, 1, 1, 1 } },
            };
        }

        private static List<Unit> UnitsB()
        {
            return new List<Unit> { new Unit { key = "b", c = 0, r = 1 } };
        }

        public static int Run()
        {
            pass = fail = 0;
            Section("Board and Tiles", TilesTests);
            Section("Check", CheckTests);
            Section("Move", MoveTests);
            Section("Sanitize", SanitizeTests);
            Section("SetMode and Arrive", ModeTests);
            Section("Json and v7 migration", JsonTests);
            Console.WriteLine(fail == 0 ? "PASS " + pass : "FAIL " + fail + " of " + (pass + fail));
            return fail;
        }

        private static void Section(string name, Action body)
        {
            int before = fail;
            try { body(); }
            catch (Exception e) { Bad(name + " threw " + e); }
            Console.WriteLine((fail == before ? "  ok   " : "  FAIL ") + name);
        }

        private static void Bad(string msg) { fail++; Console.WriteLine("FAIL " + msg); }

        private static void Check(bool ok, string what)
        {
            if (ok) pass++; else Bad(what);
        }

        private static void Eq(object want, object got, string what)
        {
            Check(Equals(want, got), what + ": want " + want + ", got " + got);
        }

        private static string Str(List<int[]> tiles)
        {
            var s = new List<string>();
            foreach (var t in tiles) s.Add(t[0] + "," + t[1]);
            return string.Join(" ", s.ToArray());
        }

        private static void TilesTests()
        {
            var a = Board.Parse(BoardA);
            Check(a.W == 7 && a.H == 5, "board A is 7x5");
            Eq(' ', a.At(1, 0), "void");
            Eq(' ', a.At(-1, 0), "off the map");
            Eq('2', a.At(6, 2), "spawn");
            var b = Board.Parse(BoardB);
            Check(b.W == 7 && b.H == 3 && b.At(6, 0) == '2', "CRLF board");

            var single = new Unit { key = "x" };
            for (int q = 0; q < 4; q++) Eq("2,2", Str(Layout.Tiles(single, 2, 2, q)), "single q" + q);
            var pair = new Unit { key = "p", size = 2 };
            Eq("2,2 3,2", Str(Layout.Tiles(pair, 2, 2, 0)), "pair q0 runs east");
            Eq("2,2 2,3", Str(Layout.Tiles(pair, 2, 2, 1)), "pair q1 runs south");
            Eq("2,2 1,2", Str(Layout.Tiles(pair, 2, 2, 2)), "pair q2 runs west");
            Eq("2,2 2,1", Str(Layout.Tiles(pair, 2, 2, 3)), "pair q3 runs north");
            Eq("2,2 3,2", Str(Layout.Tiles(pair, 2, 2, 4)), "q wraps");
            Eq("1,1 2,1 1,2 2,2", Str(Layout.Tiles(UnitsA()[3], 1, 1, 3)), "group ignores q");
        }

        private static void CheckTests()
        {
            var w = new World();
            var b = Board.Parse(BoardA);
            var u = UnitsA();
            Eq(null, Layout.Check(w, b, u, "a", 1, 3, 0), "own spot is fine");
            Eq(null, Layout.Check(w, b, u, "a", 2, 3, 1), "free floor");
            Eq("unknown", Layout.Check(w, b, u, "zz", 2, 3, 0), "unknown key");
            Eq("bounds", Layout.Check(w, b, u, "a", 7, 1, 0), "east of the map");
            Eq("bounds", Layout.Check(w, b, u, "a", 0, -1, 0), "north of the map");
            Eq("bounds", Layout.Check(w, b, u, "s", 6, 1, 0), "pair half off the map");
            Eq("floor", Layout.Check(w, b, u, "a", 1, 0, 0), "void");
            Eq("floor", Layout.Check(w, b, u, "a", 6, 0, 0), "walk-only tile");
            Eq("floor", Layout.Check(w, b, u, "a", 0, 2, 0), "spawn");
            Eq("taken", Layout.Check(w, b, u, "a", 3, 0, 0), "pair's second tile");
            Eq("taken", Layout.Check(w, b, u, "g", 0, 3, 0), "group onto a single");
            Eq(null, Layout.Check(w, b, u, "g", 4, 2, 0), "group over its own old tile");
            Eq(null, Layout.Check(w, b, u, "s", 3, 0, 0), "pair shifted one tile over its own old tile");
            Eq(null, Layout.Check(w, b, u, "s", 4, 0, 1), "pair turned, served from the east");
            Eq("reach", Layout.Check(w, b, u, "a", 0, 1, 0), "corner unit left with no reachable side");
            Eq("reach", Layout.Check(w, b, u, "g", 2, 1, 0), "pair with its long side covered (a free short end is not enough)");

            var bb = Board.Parse(BoardB);
            Eq(null, Layout.Check(w, bb, UnitsB(), "b", 1, 2, 0), "beside the corridor");
            Eq("reach", Layout.Check(w, bb, UnitsB(), "b", 3, 2, 0), "1-wide corridor sealed");
        }

        private static void MoveTests()
        {
            var w = new World();
            var b = Board.Parse(BoardA);
            var u = UnitsA();
            Check(!Layout.Move(w, b, u, "a", 0, 0, 2, 3, 0), "stale from-tile refused");
            Check(!Layout.Move(w, b, u, "a", 1, 3, 1, 0, 0), "bad target refused");
            Eq(0, w.layout.Count, "nothing saved");
            Check(Layout.Move(w, b, u, "a", 1, 3, 2, 3, 1), "moved");
            Check(w.layout.Count == 1 && Layout.Where(w, u[1]).c == 2 && Layout.Where(w, u[1]).q == 1, "saved");
            Check(!Layout.Move(w, b, u, "a", 1, 3, 3, 3, 0), "old from-tile is stale now");
            Check(Layout.Move(w, b, u, "a", 2, 3, 3, 3, 5), "moved again");
            Check(w.layout.Count == 1 && Layout.Where(w, u[1]).c == 3 && Layout.Where(w, u[1]).q == 1, "one entry, q wrapped");
            Check(Layout.Move(w, b, u, "a", 3, 3, 1, 3, 0), "moved back");
            Eq(0, w.layout.Count, "back on the default spot removes the entry");
            Check(Layout.Move(w, b, u, "g", 5, 3, 4, 2, 2), "group moved");
            Eq(0, Layout.Where(w, u[3]).q, "group keeps its turn");
            Layout.Reset(w);
            Eq(0, w.layout.Count, "reset");
        }

        private static void SanitizeTests()
        {
            var w = new World();
            var b = Board.Parse(BoardA);
            var u = UnitsA();
            w.layout.Add(new Place { unit = "zz", c = 2, r = 3 });
            w.layout.Add(new Place { unit = "a", c = 1, r = 0 });
            w.layout.Add(null);
            w.layout.Add(new Place { unit = "s", c = 3, r = 0 });
            w.layout.Add(new Place { unit = "s", c = 2, r = 4 });
            Eq(4, Layout.Sanitize(w, b, u), "dropped unknown, void, null, duplicate");
            Check(w.layout.Count == 1 && w.layout[0].unit == "s" && w.layout[0].c == 3, "valid entry kept");

            // g's entry is valid only while a is off its default tile: dropping a's bad entry makes g overlap a.
            w.layout.Clear();
            w.layout.Add(new Place { unit = "a", c = 9, r = 9 });
            w.layout.Add(new Place { unit = "g", c = 1, r = 3 });
            Eq(2, Layout.Sanitize(w, b, u), "an overlap made by a drop is dropped too");

            var wb = new World();
            wb.layout.Add(new Place { unit = "b", c = 3, r = 2 });
            Eq(1, Layout.Sanitize(wb, Board.Parse(BoardB), UnitsB()), "sealed board clears everything");
            Eq(0, wb.layout.Count, "empty");
        }

        private static void ModeTests()
        {
            var w = new World();
            w.restaurantOpen = true;
            Check(!Layout.SetMode(w, true, "a") && !w.layoutMode, "refused while open");
            w.restaurantOpen = false;
            Check(Layout.SetMode(w, true, "a") && w.layoutMode, "on");
            Check(Layout.SetMode(w, true, "a"), "on again");
            Check(Layout.SetMode(w, false, "a") && !w.layoutMode, "off");
            int n = 0;
            foreach (var f in w.feed) if (f.kind == "layout") n++;
            Eq(2, n, "one feed line per change");

            w.layoutMode = true;
            Travel.Arrive(w, "a", "greenvale");
            Check(!w.layoutMode, "travel ends rearranging");
        }

        private static void JsonTests()
        {
            var w = new World();
            w.layout.Add(new Place { unit = "Kitchen Counter (3)", c = 3, r = 13, q = 2 });
            w.layoutMode = true;
            var back = Json.Read<World>(Json.Write(w));
            Check(back.layout.Count == 1 && back.layout[0].unit == "Kitchen Counter (3)" && back.layout[0].c == 3
                && back.layout[0].r == 13 && back.layout[0].q == 2 && back.layoutMode, "round trip keeps layout");
            Eq(8, back.version, "version 8");

            var old = Json.Read<World>("{\"version\":7,\"coins\":5,\"scene\":\"greenvale\",\"restaurantOpen\":true}");
            Check(old.layout != null && old.layout.Count == 0, "v7 save loads an empty layout");
            Check(!old.layoutMode, "v7 save is not rearranging");
            Check(old.coins == 5 && old.restaurantOpen, "v7 fields kept, its old scene ignored");
            var nodes = Json.Read<World>("{\"version\":8,\"scene\":\"greenvale\",\"nodes\":[{\"id\":\"greenvale.mushroom.03\",\"kind\":\"forage\"}]}");
            Check(nodes.nodes.Count == 1 && nodes.nodes[0].id == "greenvale.mushroom.03", "an old save keeps its node states");
            Check(Json.Read<World>("{\"version\":7,\"layout\":null}").layout != null, "null layout keeps the empty default");
        }
    }
}
