using System;
using System.Collections.Generic;
using LastFrontier.Core;

namespace LastFrontier.Tests
{
    /// <summary>Which place of the one-world level a point is in.</summary>
    public static class PlacesTests
    {
        public static int Run()
        {
            int fail = 0;
            var all = new List<Area> { Places.Parse("homestead|40x28", 0f, 0f), Places.Parse("greenvale|34x24", -160f, 0f) };
            if (Places.Of(all, 0f, 0f) != "homestead") { fail++; Console.WriteLine("FAIL origin is home"); }
            if (Places.Of(all, -160f + 21f, 0f) != "greenvale") { fail++; Console.WriteLine("FAIL inside the margin"); }  // 20.4 m half width + 2 m
            if (Places.Of(all, -160f + 23f, 0f) != "") { fail++; Console.WriteLine("FAIL past the margin"); }
            if (Places.Of(all, 80f, 0f) != "") { fail++; Console.WriteLine("FAIL between places"); }
            if (Places.Parse("bad", 0f, 0f) != null) { fail++; Console.WriteLine("FAIL bad id parsed"); }
            if (Places.Parse("x|0x5", 0f, 0f) != null) { fail++; Console.WriteLine("FAIL empty size parsed"); }
            Console.WriteLine(fail == 0 ? "PASS 6" : "FAIL " + fail);
            return fail;
        }
    }
}
