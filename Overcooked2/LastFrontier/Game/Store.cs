using System.Collections.Generic;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;

namespace LastFrontier.Game
{
    /// <summary>
    /// The homestead's two stores, each a list: the general store sells goods into the pantry or cold room,
    /// the builder sells the upgrades (nothing stands on the map until it is bought).
    /// </summary>
    public static class Store
    {
        /// <summary>Where a bought good is kept: the store with a crate that gives it back (wheat: the seed shed); "" when none does.</summary>
        internal static string Home(string good)
        {
            return Stations.HasCrate("cold", good) ? "cold" : Stations.HasCrate("pantry", good) ? "pantry" : Stations.HasCrate("seed", good) ? "seed" : "";
        }

        /// <summary>One row per good; buying keeps the list open on that row so several can be bought in a row.</summary>
        public static void OpenGoods(int seat, string who, int start)
        {
            World w = Frontier.W;
            if (w == null) return;
            var rows = new List<string>();
            var open = new List<bool>();
            var ids = new List<string>();
            foreach (string good in Defs.ShopGoods)
            {
                string loc = Home(good);
                if (loc == "") continue;
                int price = Market.BuyPrice(w, good), pct = Market.Pct(w, good);
                string cost = price <= 0 ? Lang.T("sold out today", "hôm nay hết hàng")
                    : Lang.F("{0} coins", "{0} xu", price) + (pct <= 95 ? " " + Lang.T("(cheap today)", "(hôm nay rẻ)") : pct >= 105 ? " " + Lang.T("(dear today)", "(hôm nay đắt)") : "");
                ids.Add(good);
                rows.Add(Goods.Name(good) + " — " + cost + " · " + Lang.F("have {0}", "đang có {0}", Stocks.Count(w, loc, good)));
                open.Add(price > 0 && w.coins >= price);
            }
            string title = Lang.F("General store — the team has {0} coins. Bought goods go into storage.",
                "Cửa hàng tạp hóa — cả đội có {0} xu. Hàng mua được cất vào kho.", w.coins);
            Prompt.Choose(seat, title, rows.ToArray(), open.ToArray(), Lang.T("Buy", "Mua"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || i >= ids.Count || !Frontier.Active) return;
                FrontierSync.Request(new Op { kind = "buy", a = ids[i], who = who });
                // The host has bought it already; a client's world only changes with the next snapshot, so its list would lie.
                if (FrontierSync.IsHost) OpenGoods(seat, who, i);
            }, start);
        }

        /// <summary>One row per upgrade; picking one asks once more with what it does before buying it.
        /// On the homestead the layout rows come first: start or finish rearranging, and (while on) put everything back.</summary>
        public static void OpenUpgrades(int seat, string who)
        {
            World w = Frontier.W;
            if (w == null) return;
            int wood = Stocks.Count(w, "yard", "wood");
            var rows = new List<string>();
            var open = new List<bool>();
            var ids = new List<string>();
            int extra = 0;
            bool mode = w.layoutMode;
            if (Rearrange.On)
            {
                rows.Add(mode ? Lang.T("Finish rearranging", "Kết thúc sắp xếp")
                    : w.restaurantOpen ? Lang.T("Rearrange the homestead (close the restaurant first)", "Sắp xếp lại trang trại (đóng cửa nhà hàng trước)")
                    : Lang.T("Rearrange the homestead", "Sắp xếp lại trang trại"));
                open.Add(mode || !w.restaurantOpen);
                extra = 1;
                if (mode)
                {
                    rows.Add(Lang.T("Put everything back", "Đưa mọi thứ về chỗ cũ"));
                    open.Add(true);
                    extra = 2;
                }
            }
            foreach (UpgradeDef d in Defs.Upgrades)
            {
                int price = Upgrades.NextPrice(w, d.id), logs = Upgrades.NextWood(w, d.id);
                ids.Add(d.id);
                if (price <= 0)
                {
                    rows.Add(Stations.UpgradeName(d.id) + " — " + Lang.T("built", "đã xây"));
                    open.Add(false);
                    continue;
                }
                rows.Add(Stations.UpgradeName(d.id) + " — " + Lang.F("{0} coins", "{0} xu", price) + (logs > 0 ? ", " + Lang.F("{0} wood", "{0} gỗ", logs) : ""));
                open.Add(w.coins >= price && wood >= logs);
            }
            string title = Lang.F("Builder — the team has {0} coins and {1} wood on the woodpile.",
                "Thợ xây — cả đội có {0} xu và {1} gỗ trên đống gỗ.", w.coins, wood);
            Prompt.Choose(seat, title, rows.ToArray(), open.ToArray(), Lang.T("Pick", "Chọn"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || !Frontier.Active || Frontier.W == null) return;
                if (i == 0 && extra > 0)
                {
                    FrontierSync.Request(new Op { kind = "layout", n = mode ? 0 : 1, who = who });
                    return;
                }
                if (i == 1 && extra > 1)
                {
                    Prompt.Ask(seat, Lang.T("Put every station back where it first stood?", "Đưa mọi trạm về chỗ ban đầu?"), Lang.T("Yes", "Có"), Lang.T("No", "Không"), delegate(bool ok)
                    {
                        if (ok && Frontier.Active) FrontierSync.Request(new Op { kind = "relayout", who = who });
                    });
                    return;
                }
                i -= extra;
                if (i >= ids.Count) return;
                string id = ids[i];
                World now = Frontier.W;
                int price = Upgrades.NextPrice(now, id), logs = Upgrades.NextWood(now, id);
                if (price <= 0 || now.coins < price || Stocks.Count(now, "yard", "wood") < logs)
                {
                    OpenUpgrades(seat, who);   // bought or spent since the list opened: show it as it is now
                    return;
                }
                string effect = Stations.UpgradeEffect(id, Upgrades.NextValue(now, id));
                string q = logs > 0
                    ? Lang.F("{0}: {1}. Buy it for {2} coins and {3} wood?", "{0}: {1}. Mua với giá {2} xu và {3} gỗ?", Stations.UpgradeName(id), effect, price, logs)
                    : Lang.F("{0}: {1}. Buy it for {2} coins?", "{0}: {1}. Mua với giá {2} xu?", Stations.UpgradeName(id), effect, price);
                Prompt.Ask(seat, q, Lang.T("Yes", "Có"), Lang.T("No", "Không"), delegate(bool ok)
                {
                    if (ok && Frontier.Active) FrontierSync.Request(new Op { kind = "upgrade", a = id, who = who });
                });
            });
        }
    }
}
