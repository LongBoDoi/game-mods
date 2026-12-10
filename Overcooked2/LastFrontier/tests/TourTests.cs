using System;
using System.Collections.Generic;
using LastFrontier.Core;

namespace LastFrontier.Tests
{
    /// <summary>The guided first day walked through with the real actions, one step at a time.</summary>
    public static class TourTests
    {
        private static int pass, fail;

        public static int Run()
        {
            pass = fail = 0;
            Section("steps", Steps);
            Section("walk", Walk);
            Section("veteran", Veteran);
            Console.WriteLine(fail == 0 ? "PASS " + pass : "FAIL " + fail + " of " + (pass + fail));
            return fail;
        }

        private static void Steps()
        {
            var seen = new HashSet<string>();
            foreach (string s in Tour.Steps) Check(seen.Add(s), "step " + s + " listed once");
            Eq("welcome", Tour.Steps[0], "first step");
            Eq("finish", Tour.Steps[Tour.Steps.Length - 1], "last step");
            Eq("wild", Tour.Where("pack"), "pack is played away");
            Check(!Tour.Wild("festival") && Tour.Wild("greenvale"), "festival is not wild");
        }

        private static void Walk()
        {
            World w = Sim.New("tour", 7);
            Check(Tour.Fresh(w), "a new campaign is fresh");
            Dictionary<string, int> b = Tour.Base(w);
            foreach (string s in Tour.Steps) Check(!Tour.Done(s, w, b) || s == "unload" || s == "home", s + " not done on a new campaign");
            Check(Tour.Done("unload", w, b), "unload: an empty wagon has nothing to unload");
            Check(Tour.Done("home", w, b), "home: a new campaign starts at home");

            Lot lot;
            Check(Stocks.Withdraw(w, "seed", "lettuce", out lot), "take a seed");
            Check(Tour.Done("seed", w, b) && !Tour.Done("plant", w, b), "seed done, plant not yet");
            Check(Farm.Plant(w, "homestead.01", "lettuce", lot, ""), "plant it");
            Check(Tour.Done("plant", w, b), "plant done");
            Check(Tour.Done("plant", w, Tour.Base(w)), "plant stays done while a crop is in the ground");

            Restaurant.SetOpen(w, true, "");
            Check(Tour.Done("open", w, b), "open done");

            Check(Stocks.Withdraw(w, "pantry", "tomato", out lot), "take a tomato");
            Market.Sell(w, "tomato", lot, "");
            Check(Tour.Done("sell", w, b) && !Tour.Done("buy", w, b), "sell done, buy not");

            Travel.Arrive(w, "greenvale");
            Check(Tour.Done("travel", w, b) && !Tour.Done("home", w, b), "travel done, home not");
            Dictionary<string, int> trip = Tour.Base(w);
            Stocks.Deposit(w, "cargo", "wood", new Lot { qty = 1 });
            Check(!Tour.Done("pack", w, trip), "one wood is not enough");
            Stocks.Deposit(w, "cargo", "wood", new Lot { qty = 1 });
            Check(Tour.Done("pack", w, trip), "pack done with two wood");

            Travel.Arrive(w, "homestead");
            Check(Tour.Done("home", w, trip), "home done");
            Dictionary<string, int> back = Tour.Base(w);
            Check(!Tour.Done("unload", w, back), "unload waits while the wagon is full");
            Check(Stocks.Withdraw(w, "cargo", "wood", out lot), "unload a wood");
            Check(Tour.Done("unload", w, back), "unload done");
            Check(!Tour.Done("woodpile", w, back), "woodpile not done yet");
            Stocks.Deposit(w, "yard", "wood", lot);
            Check(Stocks.Withdraw(w, "cargo", "wood", out lot), "unload the other wood");
            Stocks.Deposit(w, "yard", "wood", lot);
            Check(Tour.Done("woodpile", w, back), "woodpile done");
        }

        private static void Veteran()
        {
            World w = Sim.New("old", 3);
            Sim.Stat(w, "served", 4);
            Check(!Tour.Fresh(w), "a played campaign is not fresh");
            w = Sim.New("old2", 3);
            w.minutes += 1440;
            Check(!Tour.Fresh(w), "day 2 is not fresh");

            // A tour restarted late: a fish counts as foraging, and with every upgrade bought the upgrade step is done.
            w = Sim.New("late", 5);
            Dictionary<string, int> b = Tour.Base(w);
            Sim.Stat(w, "fished", 1);
            Check(Tour.Done("forage", w, b), "a fish ends the forage step");
            Check(!Tour.Done("upgrade", w, b), "upgrade waits while something can be bought");
            foreach (UpgradeDef d in Defs.Upgrades) w.upgrades[d.id] = d.prices.Length;
            Check(Tour.Done("upgrade", w, b), "nothing left to buy ends the upgrade step");
        }

        private static void Section(string name, Action body)
        {
            int before = fail;
            try { body(); }
            catch (Exception e) { Bad(name + " threw " + e); }
            Console.WriteLine((fail == before ? "  ok   " : "  FAIL ") + name);
        }

        private static void Bad(string msg)
        {
            fail++;
            Console.WriteLine("FAIL " + msg);
        }

        private static void Check(bool ok, string what)
        {
            if (ok) pass++;
            else Bad(what);
        }

        private static void Eq(object want, object got, string what)
        {
            Check(Equals(want, got), what + ": want " + want + ", got " + got);
        }
    }
}
