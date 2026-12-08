using System;
using System.Collections.Generic;

namespace LastFrontier.Core
{
    public static class Stocks
    {
        private static Stock Find(World w, string loc, string good)
        {
            if (w == null || w.stock == null) return null;
            for (int i = 0; i < w.stock.Count; i++)
            {
                var s = w.stock[i];
                if (s != null && s.loc == loc && s.good == good) return s;
            }
            return null;
        }

        public static int Count(World w, string loc, string good)
        {
            var s = Find(w, loc, good);
            if (s == null || s.lots == null) return 0;
            int n = 0;
            for (int i = 0; i < s.lots.Count; i++)
                if (s.lots[i] != null && s.lots[i].qty > 0) n += s.lots[i].qty;
            return n;
        }

        public static bool Withdraw(World w, string loc, string good, out Lot lot)
        {
            lot = null;
            var s = Find(w, loc, good);
            if (s == null || s.lots == null) return false;
            int oldest = -1;
            for (int i = 0; i < s.lots.Count; i++)
            {
                var l = s.lots[i];
                if (l == null || l.qty <= 0) continue;
                if (oldest < 0 || l.born < s.lots[oldest].born) oldest = i;
            }
            if (oldest < 0) return false;
            var src = s.lots[oldest];
            lot = new Lot { qty = 1, born = src.born, quality = src.quality, rare = src.rare };
            if (--src.qty <= 0) s.lots.RemoveAt(oldest);
            return true;
        }

        public static void Deposit(World w, string loc, string good, Lot lot)
        {
            if (w == null || string.IsNullOrEmpty(loc) || string.IsNullOrEmpty(good)) return;
            if (w.stock == null) w.stock = new List<Stock>();
            int qty = lot == null ? 1 : lot.qty;
            if (qty <= 0) return;
            double born = lot == null ? w.minutes : lot.born;
            int quality = lot == null ? 1 : Math.Max(1, Math.Min(3, lot.quality));
            bool rare = lot != null && lot.rare;

            var s = Find(w, loc, good);
            if (s == null)
            {
                s = new Stock { loc = loc, good = good };
                w.stock.Add(s);
            }
            if (s.lots == null) s.lots = new List<Lot>();
            int at = s.lots.Count;
            for (int i = 0; i < s.lots.Count; i++)
            {
                var l = s.lots[i];
                if (l == null) continue;
                if (l.born == born && l.quality == quality && l.rare == rare)
                {
                    l.qty += qty;
                    return;
                }
                if (l.born > born && at == s.lots.Count) at = i;
            }
            // Copy: the caller's lot may still be referenced by the live item table.
            s.lots.Insert(at, new Lot { qty = qty, born = born, quality = quality, rare = rare });
        }

        public static int Total(World w, string loc)
        {
            if (w == null || w.stock == null) return 0;
            int n = 0;
            for (int i = 0; i < w.stock.Count; i++)
                if (w.stock[i] != null && w.stock[i].loc == loc) n += Count(w, loc, w.stock[i].good);
            return n;
        }

        public static string Stage(World w, string good, Lot lot, string loc)
        {
            var g = Defs.Good(good);
            if (w == null || lot == null || g == null || g.shelfMinutes <= 0) return "Fresh";
            double life = g.shelfMinutes / Defs.LocSpoilFactor(loc);
            double r = (w.minutes - lot.born) / life;
            if (r < 0.5) return "Fresh";
            if (r < 0.8) return "Aging";
            if (r < 1.0) return "Stale";
            return "Spoiled";
        }
    }

    public static class Farm
    {
        private static Plot Find(World w, string plotId)
        {
            if (w == null || w.plots == null) return null;
            for (int i = 0; i < w.plots.Count; i++)
                if (w.plots[i] != null && w.plots[i].id == plotId) return w.plots[i];
            return null;
        }

        public static Plot Get(World w, string plotId)
        {
            var p = Find(w, plotId);
            if (p != null || w == null) return p;
            if (w.plots == null) w.plots = new List<Plot>();
            p = new Plot { id = plotId ?? "" };
            w.plots.Add(p);
            return p;
        }

        public static bool CanPlant(World w, string plotId, string good)
        {
            if (w == null || string.IsNullOrEmpty(plotId) || Defs.Crop(good) == null) return false;
            var p = Find(w, plotId);
            return p == null || string.IsNullOrEmpty(p.crop);
        }

        public static bool Plant(World w, string plotId, string good, Lot seed, string who)
        {
            if (!CanPlant(w, plotId, good)) return false;
            var p = Get(w, plotId);
            p.crop = good;
            p.planted = w.minutes;
            p.growth = 0;
            p.yieldLeft = 0;
            p.quality = 1;
            Sim.Stat(w, "planted", 1);
            return true;
        }

        public static bool Ripe(World w, string plotId)
        {
            var p = Find(w, plotId);
            return p != null && !string.IsNullOrEmpty(p.crop) && p.growth >= 1 && p.yieldLeft > 0;
        }

        public static bool TakeYield(World w, string plotId, string who, out Lot lot)
        {
            lot = null;
            if (!Ripe(w, plotId)) return false;
            var p = Find(w, plotId);
            lot = new Lot { qty = 1, born = w.minutes, quality = Math.Max(1, Math.Min(3, p.quality)) };
            p.yieldLeft--;
            if (w.today != null) w.today.harvested++;
            Sim.Stat(w, "harvested", 1);
            if (p.yieldLeft <= 0)
            {
                var c = Defs.Crop(p.crop);
                string family = c != null ? c.family : "";
                p.fertility = Math.Max(0, p.fertility - (family == p.lastFamily
                    ? Defs.SameFamilyFertilityLoss : Defs.OtherFamilyFertilityLoss));
                p.lastFamily = family;
                p.crop = "";
                p.planted = 0;
                p.growth = 0;
                p.yieldLeft = 0;
                p.quality = 1;
            }
            return true;
        }

        public static int Stage(World w, string plotId)
        {
            var p = Find(w, plotId);
            if (p == null || string.IsNullOrEmpty(p.crop)) return 0;
            if (p.growth >= 1) return 4;
            return Math.Max(1, Math.Min(3, 1 + (int)(p.growth * 3)));
        }
    }

    public static class Nodes
    {
        private static Node Find(World w, string nodeId)
        {
            if (w == null || w.nodes == null) return null;
            for (int i = 0; i < w.nodes.Count; i++)
                if (w.nodes[i] != null && w.nodes[i].id == nodeId) return w.nodes[i];
            return null;
        }

        public static Node Get(World w, string nodeId, string kind, string good, bool rareNode)
        {
            if (w == null) return null;
            var n = Find(w, nodeId);
            if (n == null)
            {
                if (w.nodes == null) w.nodes = new List<Node>();
                n = new Node { id = nodeId ?? "", left = kind == "forage" ? Defs.ForageRefill(good) : 0 };
                w.nodes.Add(n);
            }
            // The scene markers are the truth for what a node is; the state only keeps its counters.
            n.kind = kind ?? "";
            n.good = good ?? "";
            n.rareNode = rareNode;
            return n;
        }

        public static bool Available(World w, string nodeId)
        {
            var n = Find(w, nodeId);
            if (n == null) return false;
            if (n.kind == "fish") return n.biteUntil > 0 && w.minutes < n.biteUntil;
            return n.left > 0;
        }

        public static bool Take(World w, string nodeId, string who, out Lot lot)
        {
            lot = null;
            if (!Available(w, nodeId)) return false;
            var n = Find(w, nodeId);
            bool rare;
            if (n.kind == "fish")
            {
                rare = n.rareBite;
                n.biteUntil = 0;
                n.rareBite = false;
                n.nextBite = 0;   // Sim.Tick schedules the next bite (it knows the clock rate)
                Sim.Stat(w, "fished", 1);
            }
            else
            {
                n.left--;
                if (n.regrowAt <= 0) n.regrowAt = w.minutes + Defs.ForageRegrowMinutes(n.good);
                rare = n.rareNode && Sim.Roll(w) < Defs.RareForageChance;
                Sim.Stat(w, "foraged", 1);
            }
            lot = new Lot { qty = 1, born = w.minutes, quality = rare ? 3 : 1, rare = rare };
            if (w.today != null) w.today.harvested++;
            if (rare)
            {
                Sim.Stat(w, "rare", 1);
                string d = Defs.RareDiscovery(n.good);
                if (d != "") Discoveries.Add(w, d, who);
            }
            return true;
        }

        public static void Missed(World w, string nodeId)
        {
            var n = Find(w, nodeId);
            if (n == null || n.kind != "fish") return;
            n.biteUntil = 0;
            n.rareBite = false;
            if (n.nextBite <= w.minutes) n.nextBite = 0;
            Sim.Stat(w, "fish_away", 1);
            FeedLog.Push(w, "fish_away", "", n.good, n.id, 1);
        }
    }

    public static class Market
    {
        public static int SellPrice(World w, string good, Lot lot)
        {
            var g = Defs.Good(good);
            if (g == null) return 1;
            if (lot == null) lot = new Lot { born = w != null ? w.minutes : 0 };
            double p = g.price * Defs.QualityFactor(lot.quality) * Defs.FreshFactor(Stocks.Stage(w, good, lot, "world"));
            if (lot.rare) p *= Defs.RareSellFactor;
            return Math.Max(1, (int)Math.Round(p, MidpointRounding.AwayFromZero));
        }

        public static int Sell(World w, string good, Lot lot, string who)
        {
            if (w == null) return 0;
            int price = SellPrice(w, good, lot);
            w.coins += price;
            if (w.today != null)
            {
                w.today.income += price;
                w.today.sold++;
            }
            Sim.Stat(w, "sold", 1);
            FeedLog.Push(w, "sold", who, good, "", price);
            return price;
        }
    }

    public static class Restaurant
    {
        public static int Paid(World w, string recipeName, int tip, string who)
        {
            if (w == null) return 0;
            var d = Defs.DishByRecipe(recipeName);
            int total = (d != null ? d.price : Defs.UnknownDishPrice) + Math.Max(0, tip);
            w.coins += total;
            w.reputation = Math.Min(Defs.ReputationMax, w.reputation + Defs.ServedReputationGain);
            if (w.today != null)
            {
                w.today.income += total;
                w.today.served++;
            }
            Sim.Stat(w, "served", 1);
            FeedLog.Push(w, "served", who, d != null ? d.id : (recipeName ?? ""), recipeName ?? "", total);
            return total;
        }

        public static void Expired(World w, string recipeName)
        {
            if (w == null) return;
            w.reputation = Math.Max(0, w.reputation - Defs.ExpiredReputationLoss);
            if (w.today != null) w.today.lost++;
            Sim.Stat(w, "expired", 1);
            var d = Defs.DishByRecipe(recipeName);
            FeedLog.Push(w, "expired", "", d != null ? d.id : (recipeName ?? ""), recipeName ?? "", 0);
        }

        public static void SetOpen(World w, bool open, string who)
        {
            if (w == null || w.restaurantOpen == open) return;
            w.restaurantOpen = open;
            FeedLog.Push(w, open ? "open" : "closed", who, "", "", 0);
        }
    }

    public static class Travel
    {
        public static bool CanGo(World w, string sceneKey)
        {
            return w != null && Array.IndexOf(Defs.Scenes, sceneKey) >= 0 && sceneKey != w.scene;
        }

        public static void Arrive(World w, string sceneKey)
        {
            if (w == null || string.IsNullOrEmpty(sceneKey) || w.scene == sceneKey) return;
            w.scene = sceneKey;
            FeedLog.Push(w, "arrived", "", sceneKey, "", 0);
        }
    }

    public static class Discoveries
    {
        public static bool Add(World w, string id, string who)
        {
            if (w == null || string.IsNullOrEmpty(id)) return false;
            if (w.discoveries == null) w.discoveries = new List<string>();
            if (w.discoveries.Contains(id)) return false;
            w.discoveries.Add(id);
            FeedLog.Push(w, "discovered", who, id, "", 0);
            return true;
        }
    }

    public static class FeedLog
    {
        public static void Push(World w, string kind, string who, string a, string b, int n)
        {
            if (w == null) return;
            if (w.feed == null) w.feed = new List<Feed>();
            w.feed.Add(new Feed { seq = ++w.feedSeq, kind = kind ?? "", who = who ?? "", a = a ?? "", b = b ?? "", n = n, at = w.minutes });
            while (w.feed.Count > Defs.FeedCap) w.feed.RemoveAt(0);
        }
    }
}
