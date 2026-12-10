using System;
using System.Collections.Generic;
using LastFrontier.Art;

namespace LastFrontier.Tests
{
    public static class SceneryPlanTests
    {
        private static int pass, fail;

        public static int Run()
        {
            pass = fail = 0;
            Section("Bounds", BoundsTests);
            Section("Edges", EdgesTests);
            Section("Theme, Reach, Outside", MiscTests);
            Console.WriteLine("SceneryPlanTests: " + pass + " pass, " + fail + " fail");
            return fail;
        }

        private static void Section(string name, Action body)
        {
            try { body(); }
            catch (Exception e) { Bad(name + " threw " + e); }
        }

        private static void Bad(string what)
        {
            fail++;
            Console.WriteLine("FAIL " + what);
        }

        private static void Check(bool ok, string what)
        {
            if (ok) pass++; else Bad(what);
        }

        private static void Eq(object want, object got, string what)
        {
            Check(Equals(want, got), what + ": want " + want + ", got " + got);
        }

        private static bool Near(float a, float b)
        {
            return Math.Abs(a - b) < 0.01f;
        }

        // Map 10x10 tiles: x 0..12, z 0..12. Water column at x 4.8..6.0 runs the full height; a road row at z 4.8..6.0
        // (4 tiles from the south edge, 5 from the north) runs the full width.
        private static List<Patch> Map()
        {
            return new List<Patch>
            {
                new Patch { type = "grass", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 12f },
                new Patch { type = "water", x0 = 4.8f, z0 = 0f, x1 = 6f, z1 = 12f },
                new Patch { type = "dirt", x0 = 0f, z0 = 4.8f, x1 = 12f, z1 = 6f },
            };
        }

        // Road signs one tile in from the west and east edges, beside the road row.
        private static List<Spot> Signs()
        {
            return new List<Spot> { new Spot { x = 1.8f, z = 4.2f }, new Spot { x = 10.2f, z = 4.2f } };
        }

        private static string Str(List<Strip> e)
        {
            var parts = new List<string>();
            foreach (Strip s in e) parts.Add(s.side + ":" + s.type + ":" + s.from + ".." + s.to);
            return string.Join(" ", parts.ToArray());
        }

        private static void BoundsTests()
        {
            float x0, z0, x1, z1;
            Check(SceneryPlan.Bounds(Map(), out x0, out z0, out x1, out z1), "bounds found");
            Eq(0f, x0, "x0");
            Eq(12f, x1, "x1");
            Eq(0f, z0, "z0");
            Eq(12f, z1, "z1");
            Check(!SceneryPlan.Bounds(new List<Patch>(), out x0, out z0, out x1, out z1), "no areas, no bounds");
        }

        private static void EdgesTests()
        {
            var e = SceneryPlan.Edges(Map(), Signs());
            string all = Str(e);
            Check(e.Exists(s => s.side == SceneryPlan.North && s.type == "water" && Near(s.from, 4.8f) && Near(s.to, 6f)), "stream north: " + all);
            Check(e.Exists(s => s.side == SceneryPlan.South && s.type == "water" && Near(s.from, 4.8f) && Near(s.to, 6f)), "stream south: " + all);
            Check(e.Exists(s => s.side == SceneryPlan.West && s.type == "road" && Near(s.from, 4.8f) && Near(s.to, 6f)), "road west: " + all);
            Check(e.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "road east: " + all);
            Eq(4, e.Count, "nothing else continues: " + all);

            // Dirt reaching an edge is only a road out when a road sign stands by it.
            var bare = SceneryPlan.Edges(Map(), new List<Spot>());
            Check(!bare.Exists(s => s.type == "road"), "no sign, no road: " + Str(bare));
            Eq(2, bare.Count, "the stream still leaves: " + Str(bare));
            var westOnly = SceneryPlan.Edges(Map(), new List<Spot> { new Spot { x = 1.8f, z = 4.2f } });
            Check(westOnly.Exists(s => s.side == SceneryPlan.West && s.type == "road"), "west sign, west road: " + Str(westOnly));
            Check(!westOnly.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "no east sign, no east road: " + Str(westOnly));
            // A sign far along the side from the road does not count.
            var farSign = SceneryPlan.Edges(Map(), new List<Spot> { new Spot { x = 1.8f, z = 10.8f } });
            Check(!farSign.Exists(s => s.type == "road"), "sign 4 tiles from the road: " + Str(farSign));

            // A sign near a corner counts for its nearest side only: a road along the south edge, 2 tiles in, with a sign
            // 1 tile from the east edge must not also become a road out of the south side.
            var corner = new List<Patch>
            {
                new Patch { type = "grass", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 12f },
                new Patch { type = "dirt", x0 = 0f, z0 = 2.4f, x1 = 12f, z1 = 3.6f },
            };
            var c = SceneryPlan.Edges(corner, new List<Spot> { new Spot { x = 10.8f, z = 3f } });
            Check(c.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "corner sign: east road: " + Str(c));
            Check(!c.Exists(s => s.side == SceneryPlan.South), "corner sign: no south road: " + Str(c));

            // Water 2.5 tiles in from the east edge does not continue; dirt within 3 tiles does.
            var deep = new List<Patch>
            {
                new Patch { type = "grass", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 7.2f },
                new Patch { type = "water", x0 = 6f, z0 = 2.4f, x1 = 9f, z1 = 4.8f },
                new Patch { type = "dirt", x0 = 8.4f, z0 = 4.8f, x1 = 9.6f, z1 = 6f },
            };
            var d = SceneryPlan.Edges(deep, new List<Spot> { new Spot { x = 10.8f, z = 4.2f } });
            Check(!d.Exists(s => s.type == "water"), "water deeper than 2 tiles stays: " + Str(d));
            Check(d.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "dirt within 3 tiles continues: " + Str(d));

            // Water wins over dirt on the same stretch.
            var both = new List<Patch>
            {
                new Patch { type = "dirt", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 7.2f },
                new Patch { type = "water", x0 = 0f, z0 = 6f, x1 = 12f, z1 = 7.2f },
            };
            var b = SceneryPlan.Edges(both, new List<Spot> { new Spot { x = 6f, z = 6.6f } });
            Check(b.Exists(s => s.side == SceneryPlan.North && s.type == "water" && Near(s.from, 0f) && Near(s.to, 12f)), "water first: " + Str(b));
            Check(!b.Exists(s => s.side == SceneryPlan.North && s.type == "road"), "no road under water: " + Str(b));

            Eq(0, SceneryPlan.Edges(new List<Patch>(), Signs()).Count, "no areas, no strips");
        }

        private static void MiscTests()
        {
            Eq("homestead", SceneryPlan.Theme("s_lf_homestead"), "homestead");
            Eq("greenvale", SceneryPlan.Theme("s_lf_greenvale"), "greenvale");
            Eq("meadow", SceneryPlan.Theme("s_lf_meadow"), "meadow");
            Eq("coast", SceneryPlan.Theme("s_lf_coast"), "coast");
            Eq("festival", SceneryPlan.Theme("s_lf_festival"), "festival");
            Eq("default", SceneryPlan.Theme("s_lf_tundra"), "unknown scene");
            Eq("default", SceneryPlan.Theme(null), "no scene");
            Eq(40f, SceneryPlan.Reach(SceneryPlan.South), "south reach");
            Eq(55f, SceneryPlan.Reach(SceneryPlan.North), "north reach");
            Eq(55f, SceneryPlan.Reach(SceneryPlan.East), "east reach");
            Eq(0f, SceneryPlan.Outside(0f, 0f, 12f, 7.2f, 3f, 3f), "inside is 0");
            Check(Near(SceneryPlan.Outside(0f, 0f, 12f, 7.2f, 15f, 3f), 3f), "3 m east");
            Check(Near(SceneryPlan.Outside(0f, 0f, 12f, 7.2f, 15f, 11.2f), 5f), "corner: 3 east and 4 north is 5");
        }
    }
}
