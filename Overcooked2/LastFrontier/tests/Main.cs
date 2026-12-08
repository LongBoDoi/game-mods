using System;
using System.Collections.Generic;
using System.Reflection;

namespace LastFrontier.Tests
{
    // Runs every static class in this namespace that has "public static int Run()"; Run returns its failure count.
    public static class TestMain
    {
        public static int Main()
        {
            var types = new List<Type>();
            foreach (var t in typeof(TestMain).Assembly.GetTypes())
                if (t.Namespace == "LastFrontier.Tests" && t.IsAbstract && t.IsSealed && t != typeof(TestMain)
                    && t.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null) != null)
                    types.Add(t);
            types.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            if (types.Count == 0) { Console.WriteLine("FAIL no test classes found"); return 1; }

            int failed = 0;
            foreach (var t in types)
            {
                var run = t.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (run.ReturnType != typeof(int)) { Console.WriteLine("FAIL " + t.Name + ".Run must return int"); failed++; continue; }
                Console.WriteLine("== " + t.Name);
                try
                {
                    int f = (int)run.Invoke(null, null);
                    if (f != 0) { Console.WriteLine("FAIL " + t.Name + ": " + f + " failure(s)"); failed++; }
                }
                catch (TargetInvocationException e)
                {
                    Console.WriteLine("FAIL " + t.Name + " threw " + e.InnerException);
                    failed++;
                }
            }
            Console.WriteLine(failed == 0 ? "ALL PASS (" + types.Count + " test classes)" : "FAILED (" + failed + " of " + types.Count + " test classes)");
            return failed == 0 ? 0 : 1;
        }
    }
}
