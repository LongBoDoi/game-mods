using System.Collections.Generic;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;

namespace LastFrontier.Game
{
    /// <summary>
    /// The menu board in the dining room: every dish as a picture card (Prompt.Grid), a line per kind of dish, with today's
    /// dishes on a chalkboard strip along the top. Picking a card puts that dish on the menu or takes it off, and the board
    /// stays open on that card, so the whole day's menu is set in one visit.
    /// </summary>
    public static class MenuBoard
    {
        // A line per kind of dish, and that line's card colour; a dish no line names goes on the last.
        private static readonly string[][] Kinds =
        {
            new[] { "tomato_salad", "cucumber_salad", "cucumber_sushi", "mushroom_soup", "onion_soup" },
            new[] { "pancake", "honey_cake", "carrot_cake", "pizza" },
            new[] { "carrot_bun", "steamed_fish", "steamed_prawns", "steamed_meat" },
            new[] { "burger", "cheeseburger" },
        };
        private static readonly Color On = new Color(0.8f, 0.93f, 0.72f, 1f);
        private static readonly Color Off = new Color(0.96f, 0.9f, 0.78f, 1f);
        private static readonly Color Locked = new Color(0.82f, 0.8f, 0.78f, 1f);
        private static readonly Color Added = new Color(0.3f, 0.72f, 0.3f, 1f);
        private static readonly Color Removed = new Color(0.86f, 0.36f, 0.28f, 1f);

        private static int KindOf(string dish)
        {
            for (int k = 0; k < Kinds.Length; k++)
                if (System.Array.IndexOf(Kinds[k], dish) >= 0) return k;
            return Kinds.Length - 1;
        }

        /// <summary>
        /// Opens the board for that seat. <paramref name="focus"/>: the card to start on; <paramref name="toggled"/>: reopened
        /// after a pick (the card pops a + or -); <paramref name="menu"/>: the menu to show in place of the World's (a client's
        /// own pick, before the host's snapshot brings it).
        /// </summary>
        public static void Open(int seat, string who, string focus = null, bool toggled = false, List<string> menu = null)
        {
            World w = Frontier.W;
            if (w == null) return;
            if (menu == null) menu = w.menu ?? new List<string>();
            var cards = new List<Card>();
            var ids = new List<string>();
            for (int k = 0; k < Kinds.Length; k++)
                foreach (DishDef d in Defs.Dishes)
                {
                    if (KindOf(d.id) != k) continue;
                    cards.Add(Make(w, d, k, menu));
                    ids.Add(d.id);
                }

            string[] names =
            {
                Lang.T("Salads and soups", "Salad và súp"), Lang.T("Bakes", "Món nướng"),
                Lang.T("Steamed", "Món hấp"), Lang.T("Burgers", "Bánh kẹp"),
            };
            string title = Labels.I("menu") + " " + Lang.T("Today's menu", "Thực đơn hôm nay");
            // The chalkboard: today's dishes in the order they went on.
            string strip = Lang.T("Today", "Hôm nay") + " ";
            foreach (string id in menu) strip += Labels.I("dish:" + id);
            strip += "  " + Lang.F("{0} dishes", "{0} món", menu.Count);
            Prompt.Grid(seat, title, cards.ToArray(), names, Lang.T("Pick", "Chọn"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || i >= ids.Count || !Frontier.Active || Frontier.W == null) return;
                Pick(seat, who, ids[i], menu);
            }, focus != null ? ids.IndexOf(focus) : -1, toggled, strip);
        }

        private static Card Make(World w, DishDef d, int kind, List<string> menu)
        {
            bool open = Menu.Unlocked(w, d.id), on = menu.Contains(d.id);
            string missing = open ? Menu.Short(w, d.id) : "";
            var card = new Card
            {
                Icon = "dish:" + d.id,
                Row = kind,
                Tint = !open ? Locked : on ? On : Off,
                Stamp = on,
                Price = Labels.I("coin") + d.price,
                // Locked: the padlock; short of a good for one portion: that good, crossed.
                Badge = !open ? Labels.I("lock") : missing != "" ? Labels.I("good:" + missing) + Labels.I("cross") : "",
                Enabled = open,
                Pick = !open ? Lang.T("Locked", "Chưa mở") : on ? Lang.T("Take off the menu", "Bỏ khỏi thực đơn") : Lang.T("Put on the menu", "Đưa vào thực đơn"),
                Pop = on ? "+" : "-",
                PopColour = on ? Added : Removed,
            };

            // The detail panel: name; on, off or what unlocks it; the recipe as pictures; the stock; the price.
            string state = !open ? Labels.I("lock") + " " + Stations.UnlockText(d.unlock)
                : on ? Labels.I("tick") + " " + Lang.T("on today's menu", "có trong thực đơn hôm nay")
                : Lang.T("not on the menu", "chưa có trong thực đơn");
            string recipe = Lang.T("Needs", "Cần") + " ";
            foreach (string g in d.goods) recipe += Labels.I("good:" + g);
            var seen = new List<string>();
            string stock = Labels.I("crate");
            foreach (string g in d.goods)
            {
                if (seen.Contains(g)) continue;
                seen.Add(g);
                stock += " " + Labels.I("good:" + g) + (Stocks.Count(w, "pantry", g) + Stocks.Count(w, "cold", g));
            }
            card.Detail = Stations.DishName(d.id) + "\n" + state + "\n" + recipe + "\n" + stock + "\n" + Labels.I("coin") + " " + d.price;
            if (on && missing != "")
                card.Detail += "\n" + Labels.I("good:" + missing) + Labels.I("cross") + " " + Lang.F("out of {0}: stock up or harvest", "hết {0}: mua thêm hoặc đi thu hoạch", Goods.Name(missing).ToLowerInvariant());
            if (on && menu.Count <= 1)
                card.Detail += "\n" + Lang.T("the menu needs at least one dish", "thực đơn cần ít nhất một món");
            return card;
        }

        /// <summary>Puts the dish on or takes it off, then opens the board again on its card.</summary>
        private static void Pick(int seat, string who, string dish, List<string> shown)
        {
            World w = Frontier.W;
            if (!Menu.Unlocked(w, dish))
            {
                Open(seat, who, dish);
                return;
            }
            bool on = shown.Contains(dish);
            if (on && shown.Count <= 1)
            {
                Toasts.Push(Lang.T("The menu needs at least one dish.", "Thực đơn cần ít nhất một món."));
                Open(seat, who, dish);
                return;
            }
            FrontierSync.Request(new Op { kind = "menu", a = dish, who = who });
            if (FrontierSync.IsHost)
            {
                Open(seat, who, dish, true);
                return;
            }
            // A client's world changes only with the host's next snapshot: show its own pick until then.
            var mine = new List<string>(shown);
            if (on) mine.Remove(dish);
            else mine.Add(dish);
            Open(seat, who, dish, true, mine);
        }
    }
}
