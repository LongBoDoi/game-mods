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
            // Out of the store the lot ages at the world rate: carry its age over as world minutes.
            lot = new Lot { qty = 1, born = w.minutes - (w.minutes - src.born) * Factor(w, loc), quality = src.quality, rare = src.rare };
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
            double f = Factor(w, loc);
            if (f > 0) born = w.minutes - (w.minutes - born) / f;   // world age to this store's rate, so the stage is kept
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

        /// <summary>Where a festival kitchen crate draws this good from: the wagon first, then the stock sent from home.</summary>
        public static string FestivalLoc(World w, string good)
        {
            if (Count(w, "cargo", good) > 0) return "cargo";
            if (Count(w, "pantry", good) > 0) return "pantry";
            if (Count(w, "cold", good) > 0) return "cold";
            return "cargo";
        }

        /// <summary>How fast goods age in a location, against the open world's 1 (0: they keep).</summary>
        public static double Factor(World w, string loc)
        {
            double factor = Defs.LocSpoilFactor(loc);
            if (loc == "cold" && Upgrades.Level(w, "coldroom") > 0) factor *= Defs.ColdRoomUpgradeFactor;
            if (loc == "cargo" && Upgrades.Level(w, "coldbox") > 0) factor *= Defs.ColdBoxFactor;
            return factor;
        }

        public static string Stage(World w, string good, Lot lot, string loc)
        {
            var g = Defs.Good(good);
            if (w == null || lot == null || g == null || g.shelfMinutes <= 0) return "Fresh";
            double life = g.shelfMinutes / Factor(w, loc);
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

        /// <summary>The second bed stays shut until its upgrade is bought (a crop already there can still be harvested).</summary>
        public static bool Locked(World w, string plotId)
        {
            return Array.IndexOf(Defs.Bed2Plots, plotId) >= 0 && Upgrades.Level(w, "bed2") == 0;
        }

        /// <summary>Fills the plot's water; false when it was already full or the plot is shut.</summary>
        public static bool Water(World w, string plotId, string who)
        {
            if (w == null || string.IsNullOrEmpty(plotId) || Locked(w, plotId)) return false;
            var p = Get(w, plotId);
            if (p.water >= 1) return false;
            p.water = 1;
            Sim.Stat(w, "watered", 1);
            return true;
        }

        /// <summary>A sack of compost can go on this plot (open and tired; a growing crop does not matter).</summary>
        public static bool CanFertilize(World w, string plotId)
        {
            if (w == null || string.IsNullOrEmpty(plotId) || Locked(w, plotId)) return false;
            var p = Find(w, plotId);
            return p == null || p.fertility < 1;
        }

        public static bool Fertilize(World w, string plotId, string who)
        {
            if (!CanFertilize(w, plotId)) return false;
            var p = Get(w, plotId);
            p.fertility = Math.Min(1, p.fertility + Defs.CompostFertility);
            Sim.Stat(w, "composted", 1);
            FeedLog.Push(w, "composted", who, "", plotId, 1);
            return true;
        }

        public static bool Dry(Plot p)
        {
            return p != null && p.water < Defs.DryBelow;
        }

        public static bool CanPlant(World w, string plotId, string good)
        {
            if (w == null || string.IsNullOrEmpty(plotId) || Defs.Crop(good) == null || Locked(w, plotId)) return false;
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
                n = new Node { id = nodeId ?? "", left = kind == "forage" ? Defs.ForageRefill(w, good) : 0 };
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
            if (n.good == "prawn" && Hazards.HighTide(w)) return false;   // the tide pools are under water
            if (Hazards.Swarming(w, n)) return false;                     // nobody reaches into an angry hive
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
                if (n.regrowAt <= 0) n.regrowAt = w.minutes + Defs.ForageRegrowMinutes(w, n.good);
                if (n.good == "honey") n.angryUntil = w.minutes + Defs.BeeAngryMinutes;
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
        /// <summary>Today's price of a good in % of its list price (100 before the first dawn).</summary>
        public static int Pct(World w, string good)
        {
            int pct;
            return w != null && w.prices != null && good != null && w.prices.TryGetValue(good, out pct) ? pct : 100;
        }

        public static void RollPrices(World w)
        {
            if (w.prices == null) w.prices = new Dictionary<string, int>();
            var ids = new List<string>(Defs.Goods.Keys);
            ids.Sort(StringComparer.Ordinal);   // a fixed draw order keeps a reloaded save on the same prices
            foreach (string id in ids)
                w.prices[id] = 100 - Defs.PriceSwingPct + (int)(Sim.Roll(w) * (2 * Defs.PriceSwingPct + 1));
        }

        public static int SellPrice(World w, string good, Lot lot)
        {
            var g = Defs.Good(good);
            if (g == null) return 1;
            if (lot == null) lot = new Lot { born = w != null ? w.minutes : 0 };
            double p = g.price * Pct(w, good) / 100.0 * Defs.QualityFactor(lot.quality) * Defs.FreshFactor(Stocks.Stage(w, good, lot, "world"));
            if (Events.Short(w, good)) p *= Defs.ShortageSellFactor;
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

        /// <summary>Shop price of one fresh unit today; 0 when the shop does not sell it.</summary>
        public static int BuyPrice(World w, string good)
        {
            var g = Defs.Good(good);
            if (g == null || Array.IndexOf(Defs.ShopGoods, good) < 0 || Events.Short(w, good)) return 0;
            return (int)Math.Ceiling(g.price * Pct(w, good) / 100.0 * Defs.BuyFactor - 1e-9);
        }

        public static bool Buy(World w, string good, string who, out Lot lot)
        {
            lot = null;
            int price = BuyPrice(w, good);
            if (w == null || price <= 0 || w.coins < price) return false;
            w.coins -= price;
            if (w.today != null) w.today.expense += price;
            Sim.Stat(w, "bought", 1);
            FeedLog.Push(w, "bought", who, good, "", price);
            lot = new Lot { born = w.minutes };
            return true;
        }
    }

    public static class Restaurant
    {
        public static int Paid(World w, string recipeName, int tip, string who)
        {
            return Paid(w, recipeName, tip, who, "", 0);
        }

        /// <summary>A dish was served to a customer of this kind ("" = unknown) with this share of the wait left.</summary>
        public static int Paid(World w, string recipeName, int tip, string who, string customer, double left)
        {
            if (w == null) return 0;
            var d = Defs.DishByRecipe(recipeName);
            var c = Defs.Customer(customer);
            bool quick = left >= Defs.QuickLeft;
            int price = d != null ? d.price : Defs.UnknownDishPrice;
            // The traveler pays extra only for quick service; the critic always pays double.
            if (c != null && (c.id != "traveler" || quick)) price = (int)Math.Round(price * c.pay);
            bool cater = c != null && c.id == "caterer";
            int total = price + (cater ? 0 : Math.Max(0, tip));   // a catering plate pays its price; the rest comes with the last plate
            w.coins += total;
            int rep = c != null ? c.repGain : Defs.ServedReputationGain;
            if (c != null && c.id == "critic" && Menu.Count(w) >= Defs.CriticVarietyMenu) rep += Defs.CriticVarietyBonus;
            if (c != null && c.id == "critic" && d != null && d.id == Events.CriticDish(w)) rep += Defs.CriticSignatureRep;
            if (quick && (c == null || c.id != "caterer")) rep += Defs.QuickRepBonus;   // catering plates are not table service
            Customers.Rep(w, rep);
            if (w.today != null)
            {
                w.today.income += total;
                w.today.served++;
            }
            Sim.Stat(w, "served", 1);
            if (d != null) Sim.Stat(w, "dish." + d.id, 1);
            FeedLog.Push(w, "served", who, d != null ? d.id : (recipeName ?? ""), c != null ? c.id : "", total);
            if (c != null && c.id == "caterer" && d != null) Caterings.Served(w, d.id, who, total);
            if (c != null && c.id == "guest") Festival.Served(w);
            return total;
        }

        public static void Expired(World w, string recipeName)
        {
            Expired(w, recipeName, "");
        }

        public static void Expired(World w, string recipeName, string customer)
        {
            if (w == null) return;
            var c = Defs.Customer(customer);
            Customers.Rep(w, -(c != null ? c.repLoss : Defs.ExpiredReputationLoss));
            if (w.today != null) w.today.lost++;
            Sim.Stat(w, "expired", 1);
            var d = Defs.DishByRecipe(recipeName);
            FeedLog.Push(w, "expired", "", d != null ? d.id : (recipeName ?? ""), c != null ? c.id : "", 0);
        }

        public static void SetOpen(World w, bool open, string who)
        {
            if (w == null || w.restaurantOpen == open) return;
            if (open && Festival.Open(w)) return;   // one order list: the festival's guests take it
            w.restaurantOpen = open;
            FeedLog.Push(w, open ? "open" : "closed", who, "", "", 0);
        }
    }

    /// <summary>The menu boards: which dishes customers may order.</summary>
    public static class Menu
    {
        public static bool On(World w, string dish)
        {
            return w != null && w.menu != null && dish != null && w.menu.Contains(dish);
        }

        public static int Count(World w)
        {
            return w != null && w.menu != null ? w.menu.Count : 0;
        }

        public static bool Unlocked(World w, string dish)
        {
            var d = Defs.Dish(dish);
            if (d != null && d.unlock.StartsWith("chapter:", StringComparison.Ordinal))
                return w != null && w.chapter >= int.Parse(d.unlock.Substring(8), System.Globalization.CultureInfo.InvariantCulture);
            return d != null && (d.unlock == "" || Upgrades.Level(w, d.unlock) > 0
                || (w != null && w.discoveries != null && w.discoveries.Contains(d.unlock)));
        }

        /// <summary>Puts a dish on the menu or takes it off; the last dish stays, a locked one cannot go on.</summary>
        public static bool Toggle(World w, string dish, string who)
        {
            if (w == null || Defs.Dish(dish) == null) return false;
            if (w.menu == null) w.menu = new List<string>();
            bool on = w.menu.Contains(dish);
            if (on && w.menu.Count <= 1) return false;
            if (!on && !Unlocked(w, dish)) return false;
            if (on) w.menu.Remove(dish);
            else w.menu.Add(dish);
            FeedLog.Push(w, "menu", who, dish, "", on ? 0 : 1);
            return true;
        }

        /// <summary>The first good the pantry and cold room together lack for one portion, "" when one can be cooked.</summary>
        public static string Short(World w, string dish)
        {
            var d = Defs.Dish(dish);
            if (w == null || d == null) return "";
            foreach (string g in d.goods)
            {
                int need = 0;
                foreach (string h in d.goods) if (h == g) need++;
                if (Stocks.Count(w, "pantry", g) + Stocks.Count(w, "cold", g) < need) return g;
            }
            return "";
        }
    }

    /// <summary>Who comes to eat: regulars and travelers, and now and then a food critic once the place is known.</summary>
    public static class Customers
    {
        public static string Pick(World w)
        {
            if (w == null) return "regular";
            int day = Sim.Day(w);
            // An announced critic comes with the day's first order; otherwise now and then once the place is known.
            if (w.criticDay != day && (Events.Active(w, "critic") || (w.reputation >= Defs.CriticReputation && Sim.Roll(w) < Defs.CriticChance)))
            {
                w.criticDay = day;
                return "critic";
            }
            return Sim.Roll(w) < Defs.TravelerShare ? "traveler" : "regular";
        }

        /// <summary>The dish this customer orders from the menu dishes offered (by id); "" when none.</summary>
        public static string Choose(World w, string customer, IList<string> offered)
        {
            if (w == null || offered == null || offered.Count == 0) return "";
            string signature = customer == "critic" ? Events.CriticDish(w) : "";
            if (signature != "" && offered.Contains(signature)) return signature;   // the dish the critic came for
            if (customer == "regular" && Sim.Roll(w) < Defs.FavouriteChance)
            {
                string best = "";
                int most = 0;
                foreach (string id in offered)
                {
                    int n;
                    if (w.stats != null && w.stats.TryGetValue("dish." + id, out n) && n > most)
                    {
                        most = n;
                        best = id;
                    }
                }
                if (best != "") return best;
            }
            int i = (int)(Sim.Roll(w) * offered.Count);
            return offered[Math.Min(i, offered.Count - 1)];
        }

        /// <summary>Order lifetime factor for this customer (decor makes everyone wait longer).</summary>
        public static double Patience(World w, string customer)
        {
            var c = Defs.Customer(customer);
            return (c != null ? c.patience : 1.0) * (Upgrades.Level(w, "decor") > 0 ? Defs.DecorPatience : 1.0);
        }

        /// <summary>Time-between-orders factor: a broader menu, a better name and more tables bring customers sooner.</summary>
        public static double Interval(World w)
        {
            if (w == null) return 1;
            if (Festival.Open(w)) return Defs.FestivalInterval;
            double f = 1.5 - 0.12 * (Menu.Count(w) - 1) - 0.5 * w.reputation / Defs.ReputationMax - 0.15 * Upgrades.Level(w, "tables");
            return Math.Max(0.5, Math.Min(1.6, f));
        }

        /// <summary>Orders open at once.</summary>
        public static int MaxOrders(World w)
        {
            if (Festival.Open(w)) return 5;
            int v = Upgrades.Level(w, "tables") > 0 ? Defs.Upgrade("tables").values[Upgrades.Level(w, "tables") - 1] : Defs.BaseOrders;
            return Math.Min(5, v);
        }

        internal static void Rep(World w, int delta)
        {
            int before = w.reputation;
            w.reputation = Math.Max(0, Math.Min(Defs.ReputationMax, w.reputation + delta));
            if (w.today != null) w.today.rep += w.reputation - before;
        }
    }

    /// <summary>Merchant contracts: an offer each dawn; once accepted, goods go on the contract board until it is filled.</summary>
    public static class Contracts
    {
        /// <summary>A fresh offer when there is no accepted contract (an unaccepted offer is replaced).</summary>
        public static void Offer(World w)
        {
            if (w == null || (w.contract != null && w.contract.accepted)) return;
            int i = Math.Min((int)(Sim.Roll(w) * Defs.Contracts.Count), Defs.Contracts.Count - 1);
            // Pickles need salt, and salt only comes from the coast: no pickles order before its road opens.
            if (Defs.Contracts[i].good == "pickles" && w.chapter < Defs.CoastChapter) i = (i + 1) % Defs.Contracts.Count;
            var d = Defs.Contracts[i];
            int qty = d.min + Math.Min((int)(Sim.Roll(w) * (d.max - d.min + 1)), d.max - d.min);
            var g = Defs.Good(d.good);
            w.contract = new Contract { good = d.good, qty = qty, reward = (int)Math.Ceiling(qty * g.price * Defs.ContractPayFactor) };
        }

        public static bool Accept(World w, string who)
        {
            if (w == null || w.contract == null || w.contract.accepted) return false;
            w.contract.accepted = true;
            w.contract.due = Sim.Day(w) + Defs.ContractDays;
            FeedLog.Push(w, "contract", who, w.contract.good, "accepted", w.contract.qty);
            return true;
        }

        public static bool Wants(World w, string good)
        {
            return w != null && w.contract != null && w.contract.accepted && w.contract.good == good && w.contract.done < w.contract.qty;
        }

        /// <summary>One unit delivered; a filled contract pays and leaves.</summary>
        public static bool Deliver(World w, string good, string who)
        {
            if (!Wants(w, good)) return false;
            var c = w.contract;
            c.done++;
            if (c.done < c.qty) return true;
            w.coins += c.reward;
            if (w.today != null) w.today.income += c.reward;
            Customers.Rep(w, Defs.ContractRepGain);
            Sim.Stat(w, "contracts", 1);
            FeedLog.Push(w, "contract", who, c.good, "done", c.reward);
            w.contract = null;
            return true;
        }

        /// <summary>At dawn: an accepted contract past its day fails; then a new offer if none is running.</summary>
        internal static void Dawn(World w)
        {
            var c = w.contract;
            if (c != null && c.accepted && Sim.Day(w) > c.due)
            {
                Customers.Rep(w, -Defs.ContractRepLoss);
                FeedLog.Push(w, "contract", "", c.good, "failed", c.qty - c.done);
                w.contract = null;
            }
            Offer(w);
        }
    }

    public static class Travel
    {
        /// <summary>A chef in place <paramref name="from"/> may set out for <paramref name="to"/>.</summary>
        public static bool CanGo(World w, string from, string to)
        {
            return w != null && Array.IndexOf(Defs.Scenes, to) >= 0 && to != from && !Locked(w, to);
        }

        /// <summary>Sunridge Meadow stays off the map until the team finds the old trail sign in Greenvale.</summary>
        public static bool Locked(World w, string sceneKey)
        {
            if (sceneKey == "festival") return !Festival.Today(w);   // the grounds open on the festival's day only
            if (sceneKey == "coast") return w == null || w.chapter < Defs.CoastChapter;
            return sceneKey == "meadow" && (w == null || w.discoveries == null || !w.discoveries.Contains(Defs.TrailDiscovery));
        }

        /// <summary>A chef (or, with who "", the whole team) reached a place.</summary>
        public static void Arrive(World w, string who, string to)
        {
            if (w == null) return;
            w.layoutMode = false;   // a trip ends rearranging
            if (string.IsNullOrEmpty(to)) return;
            FeedLog.Push(w, "arrived", who ?? "", to, "", 0);
        }
    }

    /// <summary>Route hazards: rain or a storm floods Greenvale's log bridge until the weather turns.</summary>
    public static class Hazards
    {
        public static bool Flooded(World w)
        {
            return w != null && (w.weather == "rain" || w.weather == "storm");
        }

        /// <summary>When the bridge next changes: flooded = when it clears, dry with rain forecast = when it floods; -1 = no change coming.</summary>
        public static double FloodAt(World w)
        {
            if (w == null) return -1;
            string next = Sim.Forecast(w);
            bool wetNext = next == "rain" || next == "storm";
            return Flooded(w) != wetNext ? w.weatherUntil : -1;
        }

        /// <summary>The coast's high tide: 02:00-05:00 and 14:00-17:00 every day (the tide tables never change).</summary>
        public static bool HighTide(World w)
        {
            return w != null && TidePhase(w.minutes) < Defs.TideHighMinutes;
        }

        /// <summary>When the tide next turns (high to low or low to high).</summary>
        public static double TideAt(World w)
        {
            if (w == null) return -1;
            double phase = TidePhase(w.minutes);
            return w.minutes + (phase < Defs.TideHighMinutes ? Defs.TideHighMinutes - phase : Defs.TidePeriod - phase);
        }

        private static double TidePhase(double minutes)
        {
            double p = (minutes - Defs.TideHighFrom) % Defs.TidePeriod;
            return p < 0 ? p + Defs.TidePeriod : p;
        }

        /// <summary>A beehive whose swarm is out (honey was just taken from it).</summary>
        public static bool Swarming(World w, Node n)
        {
            return w != null && n != null && n.good == "honey" && n.angryUntil > w.minutes;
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
            Customers.Rep(w, Defs.DiscoveryReputation);
            FeedLog.Push(w, "discovered", who, id, "", 0);
            return true;
        }
    }

    public static class Works
    {
        public static Work Get(World w, string id)
        {
            if (w == null || Defs.Work(id) == null) return null;
            if (w.works == null) w.works = new List<Work>();
            for (int i = 0; i < w.works.Count; i++)
                if (w.works[i] != null && w.works[i].id == id) return w.works[i];
            var k = new Work { id = id };
            w.works.Add(k);
            return k;
        }

        /// <summary>The building is there and running (the pig pen must be bought first).</summary>
        public static bool Open(World w, WorkDef d)
        {
            return d != null && (d.needs == "" || Upgrades.Level(w, d.needs) > 0);
        }

        private static bool Upgraded(World w, WorkDef d)
        {
            return d.upgrade != "" && Upgrades.Level(w, d.upgrade) > 0;
        }

        public static int InCap(World w, WorkDef d)
        {
            return d.inCap + (Upgraded(w, d) ? Defs.WorkUpgradeIn : 0);
        }

        public static int OutCap(World w, WorkDef d)
        {
            return d.outCap + (Upgraded(w, d) ? Defs.WorkUpgradeOut : 0);
        }

        public static double Minutes(World w, WorkDef d)
        {
            return d.minutes * (Upgraded(w, d) ? Defs.WorkUpgradeMinutes : 1);
        }

        public static bool Accepts(World w, string id, string good)
        {
            var d = Defs.Work(id);
            if (d == null || Defs.Good(good) == null || !Open(w, d)) return false;
            var k = Get(w, id);
            if (d.second != "" && good == d.second) return k.second < d.secondCap;
            if (good == "compost" && d.id == "compost") return false;   // a finished sack does not go back in
            if (d.accepts != null && Array.IndexOf(d.accepts, good) < 0) return false;
            return k.input < InCap(w, d);
        }

        public static bool Load(World w, string id, string good, string who)
        {
            if (!Accepts(w, id, good)) return false;
            var d = Defs.Work(id);
            var k = Get(w, id);
            if (d.second != "" && good == d.second) k.second++;
            else k.input++;
            Sim.Stat(w, "loaded", 1);
            return true;
        }

        public static bool Ready(World w, string id)
        {
            var d = Defs.Work(id);
            var k = d != null && w != null ? Get(w, id) : null;
            return k != null && d.output != "" && k.output > 0;
        }

        public static bool Take(World w, string id, string who, out Lot lot)
        {
            lot = null;
            if (!Ready(w, id)) return false;
            Get(w, id).output--;
            lot = new Lot { qty = 1, born = w.minutes };
            return true;
        }

        /// <summary>Compost onto the bin, as sacks waiting to be carried to the plots (by-products may pass its cap).</summary>
        internal static void AddCompost(World w, int n)
        {
            if (n <= 0) return;
            Work bin = Get(w, "compost");
            if (bin != null) bin.output += n;
        }

        internal static void Step(World w, double dt)
        {
            if (w.works == null) return;
            bool wet = w.weather == "rain" || w.weather == "storm";
            for (int i = 0; i < w.works.Count; i++)
            {
                var k = w.works[i];
                var d = k != null ? Defs.Work(k.id) : null;
                if (d == null) continue;
                if (d.animal) Animals.Care(w, k, d, dt, wet);
                if (Events.Broken(w, d.id)) continue;   // stands still, the unit in progress kept, until repaired
                if (d.dryOnly && wet) continue;         // the drying rack waits for a dry sky, keeping its progress
                int outCap = OutCap(w, d);
                if (!Open(w, d) || k.input < d.perOut || (d.second != "" && k.second < 1) || k.output >= outCap)
                {
                    k.progress = 0;   // stopped (nothing to work on, or nowhere to put it): no half-made unit is kept
                    continue;
                }
                k.progress += dt * (d.animal ? Animals.Speed(k) : 1) / Minutes(w, d);
                while (k.progress >= 1 - 1e-9 && k.input >= d.perOut && (d.second == "" || k.second >= 1) && k.output < outCap)
                {
                    k.progress = Math.Max(0, k.progress - 1);
                    k.input -= d.perOut;
                    if (d.second != "") k.second--;
                    k.output++;
                    if (d.animal) k.mess++;
                    if (w.today != null) w.today.made++;
                    Sim.Stat(w, "made." + d.id, 1);
                    if (d.byproduct == "compost") AddCompost(w, 1);
                    else if (d.byproduct == "feed") Stocks.Deposit(w, "feed", "feed", new Lot { qty = 1, born = w.minutes });
                }
            }
        }
    }

    /// <summary>Animal care (GDD 6.4): feed, water and a clean pen keep them healthy; a poorly animal only works slower.</summary>
    public static class Animals
    {
        public static bool Hungry(Work k, WorkDef d)
        {
            return k.input < d.perOut;
        }

        public static bool Thirsty(Work k)
        {
            return k.water < Defs.ThirstyBelow;
        }

        public static bool Dirty(Work k)
        {
            return k.mess >= Defs.MessDirty;
        }

        public static int Unmet(Work k, WorkDef d)
        {
            return (Hungry(k, d) ? 1 : 0) + (Thirsty(k) ? 1 : 0) + (Dirty(k) ? 1 : 0);
        }

        /// <summary>Work speed: half at worst, full when healthy.</summary>
        public static double Speed(Work k)
        {
            return 0.5 + 0.5 * Math.Max(0, Math.Min(1, k.health));
        }

        internal static void Care(World w, Work k, WorkDef d, double dt, bool wet)
        {
            if (!Works.Open(w, d)) return;   // no pig yet
            k.water = wet ? 1 : Math.Max(0, k.water - dt / Defs.ThirstMinutes);
            int unmet = Unmet(k, d);
            k.health = unmet == 0
                ? Math.Min(1, k.health + dt / Defs.HealthUpMinutes)
                : Math.Max(0, k.health - dt * unmet / Defs.HealthDownMinutes);
        }

        /// <summary>Fills the trough and mucks out the pen (the muck goes onto the compost). False when nothing needed doing.</summary>
        public static bool Tend(World w, string id, string who)
        {
            var d = Defs.Work(id);
            if (w == null || d == null || !d.animal || !Works.Open(w, d)) return false;
            var k = Works.Get(w, id);
            if (k.water >= 1 && k.mess == 0) return false;
            int muck = k.mess;
            k.water = 1;
            k.mess = 0;
            Works.AddCompost(w, (muck + 1) / 2);
            Sim.Stat(w, "tended", 1);
            FeedLog.Push(w, "tended", who, id, "", muck);
            return true;
        }
    }

    public static class Upgrades
    {
        public static int Level(World w, string id)
        {
            int n;
            return w != null && w.upgrades != null && id != null && w.upgrades.TryGetValue(id, out n) ? n : 0;
        }

        public static int Tiers(World w)
        {
            int n = 0;
            if (w != null && w.upgrades != null)
                foreach (int v in w.upgrades.Values) n += Math.Max(0, v);
            return n;
        }

        /// <summary>Price of the next tier; 0 when the upgrade is unknown or fully bought.</summary>
        public static int NextPrice(World w, string id)
        {
            var d = Defs.Upgrade(id);
            int lvl = Level(w, id);
            return d == null || lvl >= d.prices.Length ? 0 : d.prices[lvl];
        }

        public static int NextValue(World w, string id)
        {
            var d = Defs.Upgrade(id);
            int lvl = Level(w, id);
            return d == null || lvl >= d.values.Length ? 0 : d.values[lvl];
        }

        /// <summary>Wood the next tier takes from the woodpile.</summary>
        public static int NextWood(World w, string id)
        {
            var d = Defs.Upgrade(id);
            int lvl = Level(w, id);
            return d == null || d.wood == null || lvl >= d.wood.Length ? 0 : d.wood[lvl];
        }

        public static bool Buy(World w, string id, string who)
        {
            int price = NextPrice(w, id);
            int wood = NextWood(w, id);
            if (w == null || price <= 0 || w.coins < price || Stocks.Count(w, "yard", "wood") < wood) return false;
            for (int i = 0; i < wood; i++)
            {
                Lot used;
                Stocks.Withdraw(w, "yard", "wood", out used);
            }
            int value = NextValue(w, id);
            int lvl = Level(w, id) + 1;
            if (w.upgrades == null) w.upgrades = new Dictionary<string, int>();
            w.upgrades[id] = lvl;
            w.coins -= price;
            if (w.today != null) w.today.expense += price;
            if (id == "wagon") w.cargoCap = Math.Max(w.cargoCap, value);
            Sim.Stat(w, "upgraded", 1);
            FeedLog.Push(w, "upgraded", who, id, lvl.ToString(System.Globalization.CultureInfo.InvariantCulture), price);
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
