using System;
using System.Collections.Generic;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using Team17.Online.Multiplayer.Messaging;

namespace LastFrontier.Game
{
    /// <summary>
    /// The map board (GDD 4.3): every place, found or not, with what it gives, its route's state today,
    /// its rare finds and the weather; picking an open place asks the host to take the whole team there.
    /// </summary>
    public static class Map
    {
        // The order places appear on the map, nearest first.
        private static readonly string[] Places = { "homestead", "greenvale", "meadow", "coast", "festival" };

        public static void Open(int seat, string who, PlayerControls chef)
        {
            string here = Where.OfChef(chef);
            uint id = EntitySerialisationRegistry.GetId(chef.gameObject);
            World w = Frontier.W;
            if (w == null) return;
            var rows = new List<string>();
            var open = new List<bool>();
            var keys = new List<string>();
            foreach (string key in Places)
            {
                if (Array.IndexOf(Defs.Scenes, key) < 0) continue;
                keys.Add(key);
                rows.Add(Row(w, key, here));
                open.Add(Travel.CanGo(w, here, key));
            }
            string title = Lang.F("Map — now {0}, next {1}", "Bản đồ — trời: {0}, sắp tới: {1}",
                Hud.WeatherWord(w.weather), Hud.WeatherWord(Sim.Forecast(w)));
            Prompt.Choose(seat, title, rows.ToArray(), open.ToArray(), Lang.T("Travel", "Lên đường"), Lang.T("Back", "Quay lại"), delegate(int i)
            {
                if (i < 0 || i >= keys.Count || !Frontier.Active) return;
                if (Split.Allowed ? Journey.Holding(chef) : Journey.Chefs().Exists(Journey.Holding))
                {
                    Toasts.Push(Lang.T("Put everything down first. Goods travel in the wagon.", "Đặt hết đồ xuống trước đã. Muốn mang hàng thì chất lên xe."));
                    return;
                }
                FrontierSync.Request(new Op { kind = "travel", a = keys[i], n = (int)id, who = who });
            });
        }

        // Name and state on the first line, what it gives and its route on the second.
        private static string Row(World w, string key, string here)
        {
            string name = Stations.SceneName(key);
            name = name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
            string state = here == key ? Lang.T("you are here", "đang ở đây")
                : Travel.Locked(w, key) ? Stations.LockedShort(w, key) : Lang.T("open", "đi được");
            return name + " — " + state + "\n" + Details(w, key) + Finds(w, key);
        }

        private static string Details(World w, string key)
        {
            switch (key)
            {
                case "homestead":
                    return Lang.T("Restaurant, farm, animals, workshop and market", "Nhà hàng, nông trại, vật nuôi, xưởng và chợ");
                case "greenvale":
                {
                    string route;
                    double at = Hazards.FloodAt(w);
                    if (Hazards.Flooded(w)) route = at > 0 ? Lang.F("bridge flooded until {0}", "cầu ngập đến {0}", Stations.ClockText(at)) : Lang.T("bridge flooded", "cầu đang ngập");
                    else route = at > 0 ? Lang.F("rain at {0} floods the bridge", "mưa lúc {0}, cầu sẽ ngập", Stations.ClockText(at)) : Lang.T("bridge dry", "cầu khô ráo");
                    return Lang.T("Mushrooms, berries, wood, fish", "Nấm, quả mọng, gỗ, cá") + " · " + route;
                }
                case "meadow":
                    return Lang.T("Honey, berries, wood", "Mật ong, quả mọng, gỗ") + " · " + Lang.T("hives swarm after each take", "lấy mật xong là ong nổi giận");
                case "coast":
                {
                    string at = Stations.ClockText(Hazards.TideAt(w));
                    string tide = Hazards.HighTide(w) ? Lang.F("high tide until {0}", "nước lớn đến {0}", at) : Lang.F("tide comes in at {0}", "nước lên lúc {0}", at);
                    return Lang.T("Prawns at low tide, seaweed, salt, fish", "Tôm lúc nước ròng, rong biển, muối, cá") + " · " + tide;
                }
                case "festival":
                    return Festival.Today(w)
                        ? Lang.F("guests {0}-{1}, {2} of {3} dishes", "khách {0}-{1}, {2}/{3} món", Stations.ClockText(Defs.FestivalOpenHour * 60),
                            Stations.ClockText(Defs.FestivalCloseHour * 60), w.festivalServed, w.festivalTarget)
                        : Lang.T("The Grand Culinary Festival", "Đại hội ẩm thực");
                default:
                    return "";
            }
        }

        // The place's rare finds: found ones by name, the rest as "?".
        private static string Finds(World w, string key)
        {
            string[] finds;
            switch (key)
            {
                case "greenvale": finds = new[] { "golden_morel", "silver_trout", Defs.TrailDiscovery }; break;
                case "meadow": finds = new[] { "golden_comb" }; break;
                case "coast": finds = new[] { "king_prawn", Defs.WreckDiscovery }; break;
                default: return "";
            }
            var parts = new List<string>();
            foreach (string f in finds) parts.Add(Defs.Found(w, f) ? FindName(f) : "?");
            return " · " + Lang.T("finds", "phát hiện") + ": " + string.Join(", ", parts.ToArray());
        }

        internal static string FindName(string id)
        {
            switch (id)
            {
                case "golden_morel": return Lang.T("golden morel", "nấm bụng dê vàng");
                case "silver_trout": return Lang.T("silver trout", "cá hồi bạc");
                case "golden_comb": return Lang.T("golden honeycomb", "tổ mật vàng");
                case "king_prawn": return Lang.T("king prawn", "tôm hoàng đế");
                case "old_trail": return Lang.T("old trail", "đường mòn cũ");
                case "shipwreck": return Lang.T("shipwreck", "xác tàu");
                default: return id;
            }
        }
    }
}
