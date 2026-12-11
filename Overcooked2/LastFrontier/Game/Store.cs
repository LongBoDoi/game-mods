using System.Collections.Generic;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// The homestead's two stores, each a grid of picture cards (Prompt.Grid): the general store sells goods into the
    /// pantry or cold room, the builder sells the upgrades (nothing stands on the map until it is bought).
    /// </summary>
    public static class Store
    {
        private const int GoodsPerLine = 4;

        // The builder's lines: each upgrade's kind, and that line's card colour.
        private static readonly string[][] Kinds =
        {
            new[] { "bed2", "sprinkler", "pigpen" },
            new[] { "tables", "decor", "oven" },
            new[] { "wagon", "coldbox", "rod" },
            new[] { "coldroom", "mill2", "dairy2", "preserve2" },
        };
        private static readonly Color[] KindTints =
        {
            new Color(0.95f, 0.85f, 0.8f, 1f),    // the homestead's own row (rearranging)
            new Color(0.84f, 0.93f, 0.76f, 1f),
            new Color(0.98f, 0.86f, 0.72f, 1f),
            new Color(0.8f, 0.89f, 0.97f, 1f),
            new Color(0.9f, 0.84f, 0.95f, 1f),
        };

        /// <summary>Where a bought good is kept: the store with a crate that gives it back (wheat: the seed shed); "" when none does.</summary>
        internal static string Home(string good)
        {
            return Stations.HasCrate("cold", good) ? "cold" : Stations.HasCrate("pantry", good) ? "pantry" : Stations.HasCrate("seed", good) ? "seed" : "";
        }

        /// <summary>The line an upgrade goes on; one no line names goes with the workshop.</summary>
        private static int KindOf(string id)
        {
            for (int k = 0; k < Kinds.Length; k++)
                if (System.Array.IndexOf(Kinds[k], id) >= 0) return k;
            return Kinds.Length - 1;
        }

        private static string Cost(int price, int logs)
        {
            return Labels.I("coin") + price + (logs > 0 ? "  " + Labels.I("wood") + logs : "");
        }

        /// <summary>A card per good, four to a line; buying keeps the grid open on that card so several can be bought in a row.</summary>
        public static void OpenGoods(int seat, string who, int start, bool bought = false)
        {
            World w = Frontier.W;
            if (w == null) return;
            var cards = new List<Card>();
            var ids = new List<string>();
            foreach (string good in Defs.ShopGoods)
            {
                string loc = Home(good);
                if (loc == "") continue;
                int price = Market.BuyPrice(w, good), pct = Market.Pct(w, good), have = Stocks.Count(w, loc, good);
                // A green down / red up arrow for today's market.
                string trend = pct <= 95 ? Labels.I("cheap") : pct >= 105 ? Labels.I("dear") : "";
                string day = pct <= 95 ? Lang.T("cheap today", "hôm nay rẻ") : pct >= 105 ? Lang.T("dear today", "hôm nay đắt") : "";
                var card = new Card
                {
                    Icon = "good:" + good,
                    Row = cards.Count / GoodsPerLine,
                    Price = price <= 0 ? Labels.I("cross") : Labels.I("coin") + price + trend,
                    Badge = "×" + have,
                    Enabled = price > 0 && w.coins >= price,
                };
                card.Detail = Goods.Name(good)
                    + "\n" + (price <= 0 ? Lang.T("sold out today", "hôm nay hết hàng") : Labels.I("coin") + " " + price + trend + (day != "" ? "  " + day : ""))
                    + "\n" + Labels.I("crate") + " ×" + have;
                cards.Add(card);
                ids.Add(good);
            }
            string title = Labels.I("crate") + " " + Lang.T("General store", "Cửa hàng tạp hóa") + "      " + Labels.I("coin") + " " + w.coins;
            Prompt.Grid(seat, title, cards.ToArray(), null, Lang.T("Buy", "Mua"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || i >= ids.Count || !Frontier.Active || Frontier.W == null) return;
                int before = Frontier.W.coins;
                FrontierSync.Request(new Op { kind = "buy", a = ids[i], who = who });
                // The host has bought it already; a client's world only changes with the next snapshot, so its grid would lie.
                if (FrontierSync.IsHost) OpenGoods(seat, who, i, Frontier.W != null && Frontier.W.coins < before);
            }, start, bought);
        }

        /// <summary>
        /// The builder: a line per kind of upgrade, each card with its price (✓ when built, ●○ for its levels); picking one
        /// asks once more, then comes back here. On the homestead a first line starts or ends rearranging (and puts it all back).
        /// </summary>
        public static void OpenUpgrades(int seat, string who, string focus = null, bool bought = false)
        {
            World w = Frontier.W;
            if (w == null) return;
            int wood = Stocks.Count(w, "yard", "wood");
            var cards = new List<Card>();
            var ids = new List<string>();   // an upgrade id, or "layout" / "relayout"
            bool mode = w.layoutMode;
            if (Rearrange.On)
            {
                cards.Add(new Card
                {
                    Icon = mode ? "tick" : "house",
                    Row = 0,
                    Tint = KindTints[0],
                    Badge = !mode && w.restaurantOpen ? Labels.I("lock") : "",
                    Enabled = mode || !w.restaurantOpen,
                    Detail = (mode ? Lang.T("Finish rearranging", "Kết thúc sắp xếp") : Lang.T("Rearrange the homestead", "Sắp xếp lại trang trại"))
                        + (!mode && w.restaurantOpen ? "\n" + Labels.I("lock") + " " + Lang.T("restaurant open", "nhà hàng đang mở") : ""),
                });
                ids.Add("layout");
                if (mode)
                {
                    cards.Add(new Card { Icon = "undo", Row = 0, Tint = KindTints[0], Detail = Lang.T("Put everything back", "Đưa mọi thứ về chỗ cũ") });
                    ids.Add("relayout");
                }
            }
            for (int k = 0; k < Kinds.Length; k++)
                foreach (UpgradeDef d in Defs.Upgrades)
                {
                    if (KindOf(d.id) != k) continue;
                    string id = d.id;
                    int price = Upgrades.NextPrice(w, id), logs = Upgrades.NextWood(w, id), level = Upgrades.Level(w, id);
                    bool built = price <= 0;
                    // Levels as pips when there is more than one; a tick once the last is built.
                    string pips = "";
                    if (d.prices.Length > 1)
                        for (int p = 0; p < d.prices.Length; p++) pips += Labels.I(p < level ? "pip" : "pipoff");
                    var card = new Card
                    {
                        Icon = "up:" + id,
                        Row = k + 1,
                        Tint = KindTints[k + 1],
                        Price = built ? Labels.I("tick") : Labels.I("coin") + price + (logs > 0 ? " " + Labels.I("wood") + logs : ""),
                        Badge = built ? "" : pips,
                        Enabled = !built && w.coins >= price && wood >= logs,
                    };
                    string state = built ? Labels.I("tick") + " " + Lang.T("built", "đã xây")
                        : Cost(price, logs) + (w.coins < price ? "\n" + Labels.I("lock") + " " + Lang.T("not enough coins", "chưa đủ xu")
                            : wood < logs ? "\n" + Labels.I("lock") + " " + Lang.T("not enough wood", "chưa đủ gỗ") : "");
                    card.Detail = Stations.UpgradeName(id) + (pips != "" ? "\n" + pips : "")
                        + "\n" + Stations.UpgradeEffect(id, built ? d.values[d.values.Length - 1] : Upgrades.NextValue(w, id)) + "\n" + state;
                    cards.Add(card);
                    ids.Add(id);
                }
            string[] names =
            {
                Lang.T("Homestead", "Trang trại"), Lang.T("Farm", "Nông trại"), Lang.T("Restaurant", "Nhà hàng"),
                Lang.T("Wagon", "Xe hàng"), Lang.T("Workshop", "Xưởng"),
            };
            string title = Labels.I("hammer") + " " + Lang.T("Builder", "Thợ xây") + "      " + Labels.I("coin") + " " + w.coins + "      " + Labels.I("wood") + " " + wood;
            Prompt.Grid(seat, title, cards.ToArray(), names, Lang.T("Pick", "Chọn"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || i >= ids.Count || !Frontier.Active || Frontier.W == null) return;
                if (ids[i] == "layout")
                    FrontierSync.Request(new Op { kind = "layout", n = mode ? 0 : 1, who = who });
                else if (ids[i] == "relayout")
                    Prompt.Ask(seat, Lang.T("Put every station back where it first stood?", "Đưa mọi trạm về chỗ ban đầu?"), Lang.T("Yes", "Có"), Lang.T("No", "Không"), delegate(bool ok)
                    {
                        if (ok && Frontier.Active) FrontierSync.Request(new Op { kind = "relayout", who = who });
                    });
                else Confirm(seat, who, ids[i]);
            }, focus != null ? ids.IndexOf(focus) : -1, bought);
        }

        /// <summary>Asks once more with what the upgrade does and its price, buys it, and goes back to the builder on that card.</summary>
        internal static void Confirm(int seat, string who, string id)
        {
            World now = Frontier.W;
            if (now == null) return;
            int price = Upgrades.NextPrice(now, id), logs = Upgrades.NextWood(now, id);
            if (price <= 0 || now.coins < price || Stocks.Count(now, "yard", "wood") < logs)
            {
                OpenUpgrades(seat, who, id);   // bought or spent since the grid opened: show it as it is now
                return;
            }
            string effect = Stations.UpgradeEffect(id, Upgrades.NextValue(now, id));
            // Picture and name, what it does, then the price: one line each (the buttons ask the question).
            string q = Labels.I("up:" + id) + " " + Stations.UpgradeName(id) + "\n" + effect + "\n" + Cost(price, logs);
            Prompt.Ask(seat, q, Lang.T("Buy", "Mua"), Lang.T("No", "Không"), delegate(bool ok)
            {
                if (!Frontier.Active || Frontier.W == null) return;
                int before = Frontier.W.coins;
                if (ok) FrontierSync.Request(new Op { kind = "upgrade", a = id, who = who });
                // As the general store: only the host's world has changed already.
                if (!ok || FrontierSync.IsHost) OpenUpgrades(seat, who, id, ok && Frontier.W != null && Frontier.W.coins < before);
            });
        }
    }
}
