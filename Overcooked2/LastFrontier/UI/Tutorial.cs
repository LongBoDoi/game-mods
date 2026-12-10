using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using LastFrontier.Core;
using LastFrontier.Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LastFrontier.UI
{
    /// <summary>
    /// The tutorial. A new campaign gets a guided first day: a step card on the right edge (what to do, the button
    /// to press, a progress bar where there is something to count), a bouncing marker over each station to use, and
    /// an arrow at the screen edge while that station is off screen. A step ends only when the team really does it
    /// (Core/Tour.cs reads the synced World, so it works on every machine). The goals board opens the guide book:
    /// one page per topic, each with "show me", which puts the markers on the places and pans the camera there.
    /// When a chapter opens a new part of the game, its page is shown the same way. Local to each machine; progress
    /// is kept per campaign (one line each) in lastfrontier/tutorial.txt.
    /// </summary>
    public static class Tutorial
    {
        private const float Width = 470f, Top = 140f, MenuReach = 1.7f, LookSeconds = 25f, FinishSeconds = 20f;
        private const float FlashSeconds = 1.6f, PinHeight = 1.5f, FarMetres = 12f, EdgeMargin = 64f;
        private const int MaxPins = 3;
        private static readonly Color Gold = new Color(1f, 0.8f, 0.25f, 1f);
        private static readonly Color Green = new Color(0.38f, 0.74f, 0.34f, 1f);
        private static readonly Color Blue = new Color(0.33f, 0.6f, 0.9f, 1f);

        private enum Act { None, Use, PickUp }

        private static readonly string[] Topics = { "restaurant", "stock", "farm", "market", "workshop", "trips", "upgrades", "deals", "days" };

        // Progress (saved): the campaign, the step (-1 = no tour running), the chapter last seen.
        private static string s_id = "";
        private static int s_step = -1;
        private static int s_chapter;
        // The running step: its counters at the start, when it started, and a done mark from the game side.
        private static Dictionary<string, int> s_base;
        private static float s_stepStart, s_flashUntil;
        private static bool s_marked, s_panPending;
        private static string s_look = "";
        private static float s_lookStart, s_lookUntil;

        // What the card shows now (built every 0.25 s by Refresh).
        private static bool s_has;
        private static string s_head = "", s_title = "", s_body = "", s_verb = "", s_count = "", s_key = "";
        private static Act s_act;
        private static float s_progress = -1f;
        private static Color s_colour = Green;
        private static int s_seat;
        private static readonly List<Marker> s_pins = new List<Marker>();
        private static readonly Transform[] s_pinAt = new Transform[MaxPins];
        private static readonly object[] s_pinKey = { new object(), new object(), new object() };

        // The card.
        private static Canvas s_canvas;
        private static RectTransform s_card, s_actionRow, s_bar, s_fill, s_edge;
        private static CanvasGroup s_group;
        private static Image s_stripe, s_fillImage, s_edgeImage;
        private static Text s_headText, s_titleText, s_bodyText, s_countText, s_footText;
        private static string s_built = "", s_actionBuilt = "";
        private static float s_shownAt;

        internal static bool Touring { get { return s_step >= 0 && s_step < Tour.Steps.Length; } }

        private static string FilePath
        {
            get { return Path.Combine(Path.Combine(Paths.ConfigPath, "lastfrontier"), "tutorial.txt"); }
        }

        // ---------------------------------------------------------------- progress

        /// <summary>Every 0.25 s while the campaign runs here (host or client, after the first snapshot).</summary>
        internal static void Refresh(World w)
        {
            if (w == null || string.IsNullOrEmpty(w.id)) return;
            if (w.id != s_id) Load(w);
            if (w.chapter > s_chapter)
            {
                s_chapter = w.chapter;
                Save();
                string topic = w.chapter == 2 ? "workshop" : w.chapter >= 3 && w.chapter <= 5 ? "deals" : "";
                if (topic != "") Look(topic, false);   // the chapter card already pans the camera
            }
            s_seat = FirstSeat();
            if (Touring) Advance(w);
            Compose(w);
        }

        private static void Load(World w)
        {
            s_id = w.id;
            s_step = -1;
            s_chapter = w.chapter;
            s_base = null;
            s_look = "";
            string[] parts = null;
            try
            {
                foreach (string line in Lines())
                {
                    string[] p = line.Split(' ');
                    if (p.Length >= 3 && p[0] == w.id) parts = p;
                }
            }
            catch (Exception e)
            {
                Plugin.Fail("Tutorial.Load", e);
                return;   // unreadable now: keep the tour off this session rather than write over the progress
            }
            if (parts != null)
            {
                int.TryParse(parts[1], out s_step);
                int.TryParse(parts[2], out s_chapter);
                if (s_step >= Tour.Steps.Length) s_step = -1;
                return;
            }
            // A campaign played before the tutorial existed (or on another PC) is left alone: the guide book still has it all.
            if (Tour.Fresh(w))
            {
                s_step = 0;
                Results.Notice(Lang.T("Tutorial", "Hướng dẫn"), Green, "house", Lang.T("Welcome to the Homestead!", "Chào mừng đến Trang trại!"),
                    Lang.T("Follow the card on the right: the arrow shows where to go, and each step ends when you have done it.",
                        "Làm theo thẻ bên phải: mũi tên chỉ chỗ cần đến, và mỗi bước xong khi bạn làm được việc đó."));
            }
            Save();
        }

        private static void Save()
        {
            try
            {
                // One line per campaign: joining a friend's campaign must not lose this PC's own.
                var lines = new List<string>();
                foreach (string line in Lines())
                    if (line.Split(' ')[0] != s_id) lines.Add(line);
                lines.Add(s_id + " " + s_step + " " + s_chapter);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception e)
            {
                Plugin.Fail("Tutorial.Save", e);
            }
        }

        private static List<string> Lines()
        {
            var lines = new List<string>();
            if (File.Exists(FilePath))
                foreach (string line in File.ReadAllLines(FilePath))
                    if (line.Trim() != "") lines.Add(line.Trim());
            return lines;
        }

        private static void Advance(World w)
        {
            string step = Tour.Steps[s_step];
            float now = Time.unscaledTime;
            if (s_base == null)
            {
                s_base = Tour.Base(w);
                s_stepStart = now;
                s_marked = false;
                s_panPending = true;
            }
            bool done = s_marked || Tour.Done(step, w, s_base)
                || (step == "menu" && ChefNear("menu", MenuReach))
                || (step == "finish" && now - s_stepStart > FinishSeconds);
            if (done) Next();
        }

        /// <summary>The running step is done: the next one comes in (or the tour ends with a card).</summary>
        internal static void Next()
        {
            if (!Touring) return;
            Ui.PlaySound(GameOneShotAudioTag.UISelect);
            s_flashUntil = Time.unscaledTime + FlashSeconds;
            s_step++;
            s_base = null;
            if (s_step >= Tour.Steps.Length)
            {
                s_step = -1;
                Results.Notice(Lang.T("Tutorial", "Hướng dẫn"), Green, "trophy", Lang.T("Tutorial complete!", "Hoàn thành hướng dẫn!"),
                    Lang.T("Use the goals board any time to read the guide again.", "Bấm Dùng ở bảng mục tiêu bất cứ lúc nào để xem lại hướng dẫn."));
            }
            Save();
        }

        /// <summary>A chef pressed Use at a station (Stations.Ask): the welcome step waits for the goals board.</summary>
        internal static void Used(string kind)
        {
            if (Touring && kind == "goals" && Tour.Steps[s_step] == "welcome") s_marked = true;
        }

        internal static void Skip()
        {
            if (!Touring) return;
            s_step = -1;
            s_base = null;
            Save();
        }

        internal static void Restart()
        {
            s_step = 0;
            s_base = null;
            s_flashUntil = 0f;
            Save();
        }

        /// <summary>Points the markers at a guide topic's places for a while; <paramref name="pan"/> also pans the camera there.</summary>
        internal static void Look(string topic, bool pan)
        {
            s_look = topic;
            s_lookStart = Time.unscaledTime;
            s_lookUntil = s_lookStart + LookSeconds;
            if (!pan) return;
            List<Marker> pins = TopicPins(topic);
            if (pins.Count > 0) Cutscene.Look(pins[0].t);
        }

        internal static void Reset()
        {
            s_base = null;
            s_look = "";
            s_has = false;
            s_pins.Clear();
        }

        /// <summary>For the probe: "step=id i/n look=topic title=...".</summary>
        internal static string State()
        {
            return "step=" + (Touring ? Tour.Steps[s_step] : "none") + " " + (s_step + 1) + "/" + Tour.Steps.Length
                + " look=" + (s_look == "" ? "none" : s_look) + " shown=" + s_has + " title=" + s_title;
        }

        // ---------------------------------------------------------------- what the card says

        private static void Compose(World w)
        {
            s_pins.Clear();
            s_progress = -1f;
            s_count = "";
            s_act = Act.None;
            s_verb = "";
            float now = Time.unscaledTime;
            if (s_look != "" && now > s_lookUntil) s_look = "";
            if (s_look != "")
            {
                s_has = true;
                s_colour = Blue;
                s_head = Lang.T("GUIDE", "SỔ TAY");
                s_title = TopicTitle(s_look);
                s_body = TopicText(s_look);
                s_verb = Lang.T("LOOK", "XEM");
                s_pins.AddRange(TopicPins(s_look));
                s_progress = 1f - (now - s_lookStart) / LookSeconds;
                s_key = "look:" + s_look;
                return;
            }
            if (!Touring)
            {
                s_has = false;
                return;
            }
            s_has = true;
            string step = Tour.Steps[s_step];
            s_colour = now < s_flashUntil ? Gold : Green;
            s_head = now < s_flashUntil
                ? Lang.F("WELL DONE! STEP {0} OF {1}", "GIỎI LẮM! BƯỚC {0}/{1}", s_step + 1, Tour.Steps.Length)
                : Lang.F("TUTORIAL · STEP {0} OF {1}", "HƯỚNG DẪN · BƯỚC {0}/{1}", s_step + 1, Tour.Steps.Length);
            s_key = "step:" + step;
            string where = Tour.Where(step);
            if (where == "homestead" && w.scene != "homestead")
            {
                s_title = Lang.T("Head home", "Về nhà");
                s_body = Lang.T("The next step is at the Homestead. Press USE at the road sign home: the whole team travels.",
                    "Bước tiếp theo ở Trang trại. Bấm DÙNG ở biển chỉ đường về nhà: cả đội cùng đi.");
                Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                Pin("travel", "homestead");
                s_key += ":away";
                return;
            }
            if (where == "wild" && !Tour.Wild(w.scene))
            {
                s_title = Lang.T("Back to Greenvale", "Quay lại rừng Greenvale");
                s_body = Lang.T("This step is out in the wild. Press USE at the road sign to Greenvale.",
                    "Bước này ở ngoài hoang dã. Bấm DÙNG ở biển chỉ đường tới rừng Greenvale.");
                Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                Pin("travel", "greenvale");
                s_key += ":home";
                return;
            }
            Step(w, step);
            if (s_panPending && s_pins.Count > 0) LookIfFar(s_pins[0]);
            s_panPending = false;
        }

        private static void Step(World w, string step)
        {
            switch (step)
            {
                case "welcome":
                    s_title = Lang.T("Your goals", "Mục tiêu của bạn");
                    s_body = Lang.T("Walk to the goals board beside the restaurant sign and press USE. It shows this chapter's goals and opens this guide again whenever you need it.",
                        "Đi tới bảng mục tiêu cạnh biển nhà hàng và bấm DÙNG. Bảng cho xem mục tiêu của chương này và mở lại hướng dẫn này bất cứ lúc nào.");
                    Say(Act.Use, Lang.T("USE", "DÙNG"));
                    Pin("goals", "board");
                    break;
                case "menu":
                    s_title = Lang.T("Today's menu", "Thực đơn hôm nay");
                    s_body = Lang.T("These boards are the menu: customers only order dishes that are on. USE turns a dish on or off. Walk up to a board to see if its dish is on, or which ingredient has run out.",
                        "Những tấm bảng này là thực đơn: khách chỉ gọi món đang bật. DÙNG để bật hoặc tắt một món. Đi lại gần bảng để xem món đó có đang bán không, hoặc đã hết nguyên liệu nào.");
                    s_verb = Lang.T("WALK HERE", "ĐI TỚI ĐÂY");
                    foreach (string dish in w.menu) Pin("menu", dish);
                    break;
                case "seed":
                    s_title = Lang.T("Take a seed", "Lấy hạt giống");
                    s_body = Lang.T("The seed shed holds your seed stock: the number over a crate is how many you have. Pick up a lettuce seed, it grows fastest.",
                        "Kho hạt giống giữ số hạt bạn có: con số trên thùng là số lượng còn lại. Nhặt một hạt xà lách, nó lớn nhanh nhất.");
                    Say(Act.PickUp, Lang.T("TAKE", "LẤY"));
                    if (Stocks.Count(w, "seed", "lettuce") > 0) Pin("crate", "seed.lettuce");
                    else foreach (Marker m in Bind.OfKind("crate"))
                            if (m.id.StartsWith("seed.") && Stocks.Count(w, "seed", m.id.Substring(5)) > 0) { Add(m); break; }
                    break;
                case "plant":
                    s_title = Lang.T("Plant it", "Gieo hạt");
                    s_body = Lang.T("Carry it to the farm and put it down on an empty plot. Any vegetable or wheat can be planted, even one from the pantry.",
                        "Mang tới nông trại và đặt lên một ô đất trống. Rau củ hay lúa mì nào cũng gieo được, kể cả lấy từ kho thực phẩm.");
                    Say(Act.PickUp, Lang.T("PLANT", "GIEO"));
                    foreach (Marker m in Bind.OfKind("plot"))
                    {
                        string id = "homestead." + m.id;
                        if (!Farm.Locked(w, id) && !HasCrop(w, id)) { Add(m); break; }
                    }
                    break;
                case "open":
                    s_title = Lang.T("Open the restaurant", "Mở cửa nhà hàng");
                    s_body = Lang.T("Press USE at the sign by the door and answer Yes. Customers start to come in, and their orders show as tickets at the top left.",
                        "Bấm DÙNG ở biển cạnh cửa và chọn Có. Khách bắt đầu tới, món họ gọi hiện thành phiếu ở góc trên bên trái.");
                    Say(Act.Use, Lang.T("OPEN", "MỞ"));
                    Pin("sign", "restaurant");
                    break;
                case "cook":
                    s_title = Lang.T("Cook and serve", "Nấu và phục vụ");
                    s_body = Lang.T("Take what a ticket needs from the pantry and cold room crates, chop or cook it, put it on a plate and hand it in at the pass. Tomato salad is chopped tomato and lettuce.",
                        "Lấy nguyên liệu phiếu cần từ các thùng trong kho và phòng lạnh, thái hoặc nấu, bày ra đĩa rồi đưa ra quầy chuyển món. Salad cà chua gồm cà chua và xà lách thái.");
                    Say(Act.PickUp, Lang.T("SERVE", "PHỤC VỤ"));
                    Pin("crate", "pantry.tomato");
                    Pin("crate", "pantry.lettuce");
                    if (!w.restaurantOpen)
                    {
                        s_body = Lang.T("The restaurant is closed, so no orders come. Press USE at the sign by the door to open it again.",
                            "Nhà hàng đang đóng nên không có khách gọi món. Bấm DÙNG ở biển cạnh cửa để mở lại.");
                        Say(Act.Use, Lang.T("OPEN", "MỞ"));
                        s_pins.Clear();
                        Pin("sign", "restaurant");
                    }
                    break;
                case "sell":
                    s_title = Lang.T("Sell at the market", "Bán ở chợ");
                    s_body = Lang.T("Put a spare good on the market stall by the road: it pays today's price at once. The general store's list shows what is cheap or dear today.",
                        "Đặt một món hàng dư lên sạp chợ cạnh đường: sạp trả tiền ngay theo giá hôm nay. Danh sách ở cửa hàng tạp hoá ghi món nào hôm nay rẻ hay đắt.");
                    Say(Act.PickUp, Lang.T("SELL", "BÁN"));
                    Pin("sell", "market");
                    break;
                case "buy":
                    s_title = Lang.T("Restock at the store", "Mua hàng ở cửa hàng");
                    s_body = Lang.T("Press USE at the general store and pick a good. What you buy goes straight into the pantry, cold room or seed shed.",
                        "Bấm DÙNG ở cửa hàng tạp hoá và chọn một món. Hàng mua được đưa thẳng vào kho thực phẩm, phòng lạnh hoặc kho hạt giống.");
                    Say(Act.Use, Lang.T("BUY", "MUA"));
                    Pin("store", "goods");
                    break;
                case "harvest":
                    Harvest(w);
                    break;
                case "travel":
                    s_title = Lang.T("Into the wild", "Ra vùng hoang dã");
                    s_body = Lang.T("Upgrades cost coins and wood, and wood only grows out in the wild. Press USE at the road sign to Greenvale: the whole team travels together.",
                        "Nâng cấp tốn xu và gỗ, mà gỗ chỉ có ở vùng hoang dã. Bấm DÙNG ở biển chỉ đường tới rừng Greenvale: cả đội cùng đi.");
                    Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                    Pin("travel", "greenvale");
                    break;
                case "forage":
                    s_title = Lang.T("Forage", "Hái lượm");
                    s_body = Lang.T("Mushrooms, berries, wood and fish wait out here. Pick up something from a marked spot; a spot grows back after a while.",
                        "Nấm, quả mọng, gỗ và cá có sẵn ngoài này. Nhặt một thứ ở chỗ được đánh dấu; mỗi chỗ sẽ mọc lại sau một lúc.");
                    Say(Act.PickUp, Lang.T("PICK UP", "NHẶT"));
                    Nearest(w, "", MaxPins);
                    break;
                case "pack":
                    s_title = Lang.T("Load the wagon", "Chất hàng lên xe");
                    s_body = Lang.F("Wood piles lie across the stream: cross the log bridge (it floods in the rain). Put at least {0} wood in the wagon at the trailhead; anything else you load comes home too.",
                        "Đống gỗ ở bên kia suối: đi qua cầu gỗ (cầu ngập khi mưa). Chất ít nhất {0} gỗ lên xe ở đầu đường mòn; mọi thứ khác chất lên cũng được mang về.", Tour.WoodNeed);
                    Say(Act.PickUp, Lang.T("LOAD", "CHẤT"));
                    Pin("intake", "cargo");
                    Nearest(w, "wood.", MaxPins - 1);
                    Count(Tour.Wood(w), Tour.WoodNeed, Lang.T("Wood", "Gỗ"));
                    break;
                case "home":
                    s_title = Lang.T("Head home", "Về nhà");
                    s_body = Lang.T("Press USE at the road sign home. The wagon and its cargo travel with you.",
                        "Bấm DÙNG ở biển chỉ đường về nhà. Xe hàng và hàng trên xe đi cùng bạn.");
                    Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                    Pin("travel", "homestead");
                    break;
                case "unload":
                    s_title = Lang.T("Unload the wagon", "Dỡ hàng");
                    s_body = Lang.T("Your cargo waits on the wagon by the road. Pick each good up and take it where it belongs.",
                        "Hàng của bạn nằm trên xe cạnh đường. Nhặt từng món và mang tới đúng chỗ của nó.");
                    Say(Act.PickUp, Lang.T("TAKE", "LẤY"));
                    Pin("unload", "cargo");
                    s_count = Lang.F("Cargo left: {0}", "Hàng còn trên xe: {0}", Stocks.Total(w, "cargo"));
                    break;
                case "woodpile":
                    s_title = Lang.T("Stack the wood", "Xếp gỗ");
                    s_body = Lang.T("Put the wood on the woodpile next to the builder. Upgrades take their wood from there.",
                        "Đặt gỗ lên đống gỗ cạnh thợ xây. Nâng cấp lấy gỗ từ đó.");
                    Say(Act.PickUp, Lang.T("STACK", "XẾP"));
                    Pin("intake", "yard");
                    Count(Stocks.Count(w, "yard", "wood"), Tour.WoodNeed, Lang.T("Wood", "Gỗ"));
                    break;
                case "upgrade":
                    UpgradeDef rod = Defs.Upgrade("rod");
                    int price = rod != null ? rod.prices[0] : 0, wood = rod != null && rod.wood != null ? rod.wood[0] : 0;
                    s_title = Lang.T("Buy an upgrade", "Mua nâng cấp");
                    s_body = Lang.F("Press USE at the builder and pick an upgrade. The fishing rod costs {0} coins and {1} wood. Short of coins? Serve and sell a little more first.",
                        "Bấm DÙNG ở thợ xây và chọn một nâng cấp. Cần câu giá {0} xu và {1} gỗ. Thiếu xu? Phục vụ và bán thêm một chút trước đã.", price, wood);
                    Say(Act.Use, Lang.T("BUILD", "XÂY"));
                    Pin("store", "upgrades");
                    if (price > 0) Count(Math.Min(w.coins, price), price, Lang.T("Coins", "Xu"));
                    break;
                case "finish":
                    s_title = Lang.T("You know the loop!", "Bạn đã nắm vòng chơi!");
                    s_body = Lang.T("Cook, farm, trade, travel and build: that is the frontier. Finish this chapter's goals for a reward. The goals board opens the guide whenever you need it.",
                        "Nấu ăn, trồng trọt, buôn bán, đi xa và xây dựng: đó là miền biên giới. Hoàn thành mục tiêu chương này để nhận thưởng. Bảng mục tiêu mở sổ tay bất cứ lúc nào bạn cần.");
                    Pin("goals", "board");
                    s_progress = 1f - (Time.unscaledTime - s_stepStart) / FinishSeconds;
                    break;
            }
        }

        // Grow and harvest: the card follows the crop (growing, thirsty, ripe).
        private static void Harvest(World w)
        {
            Plot crop = null;
            foreach (Plot p in w.plots)
            {
                if (!p.id.StartsWith("homestead.") || string.IsNullOrEmpty(p.crop)) continue;
                if (crop == null || Farm.Ripe(w, p.id)) crop = p;
                if (Farm.Ripe(w, p.id)) break;
            }
            Marker at = crop != null ? Bind.Find("plot", crop.id.Substring("homestead.".Length)) : null;
            if (at != null) Add(at);
            if (crop == null)
            {
                s_title = Lang.T("Plant again", "Gieo lại");
                s_body = Lang.T("No crop is growing. Put a seed or a vegetable on an empty plot.",
                    "Không có cây nào đang lớn. Đặt một hạt giống hoặc một củ rau lên ô đất trống.");
                Say(Act.PickUp, Lang.T("PLANT", "GIEO"));
                foreach (Marker m in Bind.OfKind("plot"))
                    if (!Farm.Locked(w, "homestead." + m.id)) { Add(m); break; }
            }
            else if (Farm.Ripe(w, crop.id))
            {
                s_title = Lang.T("Harvest!", "Thu hoạch!");
                s_body = Lang.T("Your crop is ripe: pick it up. Cook with it, or put it back on its crate to store it.",
                    "Cây đã chín: nhặt lên. Đem nấu, hoặc đặt lại lên thùng của nó để cất vào kho.");
                Say(Act.PickUp, Lang.T("HARVEST", "THU HOẠCH"));
            }
            else if (Farm.Dry(crop))
            {
                s_title = Lang.T("It's thirsty", "Cây đang khát");
                s_body = Lang.T("The plot has dried out and grows slowly now. Press USE next to it to water it. Rain waters every plot.",
                    "Ô đất đã khô nên cây lớn chậm. Bấm DÙNG cạnh ô đất để tưới. Trời mưa sẽ tưới mọi ô.");
                Say(Act.Use, Lang.T("WATER", "TƯỚI"));
                s_progress = (float)Math.Min(1.0, crop.growth);
            }
            else
            {
                s_title = Lang.T("Let it grow", "Chờ cây lớn");
                s_body = Lang.T("Crops grow with the clock. Keep cooking while you wait. If the plot dries out, press USE next to it to water it.",
                    "Cây lớn theo giờ trong game. Cứ nấu ăn trong lúc chờ. Nếu ô đất khô, bấm DÙNG cạnh nó để tưới.");
                s_verb = Lang.T("GROWING", "ĐANG LỚN");
                s_progress = (float)Math.Min(1.0, crop.growth);
                s_count = Lang.F("{0}% grown", "Đã lớn {0}%", (int)(Math.Min(1.0, crop.growth) * 100));
            }
            s_key += crop == null ? ":none" : Farm.Ripe(w, crop.id) ? ":ripe" : Farm.Dry(crop) ? ":dry" : ":grow";
        }

        private static void Say(Act act, string verb)
        {
            s_act = act;
            s_verb = verb;
        }

        private static void Count(int have, int need, string what)
        {
            s_progress = need > 0 ? Mathf.Clamp01((float)have / need) : -1f;
            s_count = what + " " + Math.Min(have, need) + "/" + need;
        }

        private static void Pin(string kind, string id)
        {
            Add(s_pins, Bind.Find(kind, id));
        }

        private static void Add(Marker m)
        {
            Add(s_pins, m);
        }

        private static void Add(List<Marker> to, Marker m)
        {
            if (m != null && m.t != null && to.Count < MaxPins && !to.Contains(m)) to.Add(m);
        }

        // The forage spots with something on them (id starting with prefix), nearest to this machine's first chef.
        private static void Nearest(World w, string prefix, int n)
        {
            Vector3 from = ChefPosition();
            var spots = new List<Marker>();
            foreach (Marker m in Bind.OfKind("forage"))
                if (m.t != null && m.id.StartsWith(prefix) && Nodes.Available(w, w.scene + "." + m.id)) spots.Add(m);
            spots.Sort(delegate(Marker a, Marker b) { return Flat(a.t.position, from).CompareTo(Flat(b.t.position, from)); });
            for (int i = 0; i < spots.Count && i < n; i++) Add(spots[i]);
        }

        private static bool HasCrop(World w, string plotId)
        {
            foreach (Plot p in w.plots)
                if (p.id == plotId) return !string.IsNullOrEmpty(p.crop);
            return false;
        }

        // ---------------------------------------------------------------- the guide book

        /// <summary>The goals board's list: the chapter goals, one page per topic, and starting or skipping the tour.</summary>
        internal static void OpenBook(int seat, int start)
        {
            var rows = new List<string> { Lang.T("Chapter goals", "Mục tiêu chương") };
            foreach (string t in Topics) rows.Add(TopicTitle(t));
            rows.Add(Touring ? Lang.T("Skip the tutorial", "Bỏ qua hướng dẫn") : Lang.T("Start the tutorial again", "Chơi lại hướng dẫn"));
            var on = new bool[rows.Count];
            for (int i = 0; i < on.Length; i++) on[i] = true;
            Prompt.Choose(seat, Lang.T("Frontier guide", "Sổ tay miền biên giới"), rows.ToArray(), on,
                Lang.T("Read", "Đọc"), Lang.T("Close", "Đóng"), delegate(int i) { Picked(seat, i, rows.Count); }, start);
        }

        private static void Picked(int seat, int row, int rows)
        {
            if (row < 0) return;
            if (row == 0)
            {
                Stations.ShowGoals(Frontier.W);
                return;
            }
            if (row == rows - 1)
            {
                if (!Touring)
                {
                    Restart();
                    Toasts.Push(Lang.T("The tutorial starts again: follow the card on the right.", "Hướng dẫn bắt đầu lại: làm theo thẻ bên phải."));
                    return;
                }
                Prompt.Ask(seat, Lang.T("Skip the tutorial? You can start it again from this guide.", "Bỏ qua hướng dẫn? Bạn có thể chơi lại từ sổ tay này."),
                    Lang.T("Skip", "Bỏ qua"), Lang.T("Back", "Quay lại"), delegate(bool yes)
                    {
                        if (yes) Skip();
                        else if (!Ui.GameMenuOpen()) OpenBook(seat, row);   // closed by the pause menu, not a Back press
                    });
                return;
            }
            string topic = Topics[row - 1];
            Prompt.Choose(seat, TopicTitle(topic) + "\n" + TopicText(topic),
                new[] { Lang.T("Show me where", "Chỉ cho tôi chỗ đó"), Lang.T("Back to the guide", "Quay lại sổ tay") }, new[] { true, true },
                Lang.T("Select", "Chọn"), Lang.T("Close", "Đóng"), delegate(int i)
                {
                    if (i == 0) Look(topic, true);
                    else if (i == 1) OpenBook(seat, row);
                });
        }

        private static string TopicTitle(string topic)
        {
            switch (topic)
            {
                case "restaurant": return Lang.T("Restaurant and menu", "Nhà hàng và thực đơn");
                case "stock": return Lang.T("Crates, stock and freshness", "Thùng hàng, kho và độ tươi");
                case "farm": return Lang.T("Farming", "Trồng trọt");
                case "market": return Lang.T("Market and general store", "Chợ và cửa hàng tạp hoá");
                case "workshop": return Lang.T("Workshop and animals", "Xưởng và vật nuôi");
                case "trips": return Lang.T("Trips and the wagon", "Đi xa và xe hàng");
                case "upgrades": return Lang.T("Upgrades and wood", "Nâng cấp và gỗ");
                case "deals": return Lang.T("Contracts, catering and the festival", "Hợp đồng, đặt tiệc và lễ hội");
                case "days": return Lang.T("Days, weather and events", "Ngày, thời tiết và sự kiện");
            }
            return topic;
        }

        private static string TopicText(string topic)
        {
            switch (topic)
            {
                case "restaurant":
                    return Lang.T("Open or close the restaurant with USE at the sign by the door. Customers only order dishes that are on at the menu boards, and a board warns when its dish runs out of an ingredient. Quick service earns tips and reputation; a customer who gives up costs reputation.",
                        "Mở hoặc đóng nhà hàng bằng DÙNG ở biển cạnh cửa. Khách chỉ gọi những món đang bật ở bảng thực đơn, bảng sẽ báo khi món đó hết nguyên liệu. Phục vụ nhanh được thêm tiền boa và danh tiếng; khách bỏ đi làm mất danh tiếng.");
                case "stock":
                    return Lang.T("A crate is stock: its number is what you have, and an empty crate gives nothing. Put a good back on its crate, or on the pantry or cold room counter, to store it. Food ages from fresh to spoiled; the cold room keeps it longer.",
                        "Mỗi thùng là hàng trong kho: con số là số bạn có, thùng hết thì không lấy được gì. Đặt lại món hàng lên thùng của nó, hoặc lên quầy kho thực phẩm hay phòng lạnh, để cất. Thức ăn cũ dần từ tươi tới hỏng; phòng lạnh giữ được lâu hơn.");
                case "farm":
                    return Lang.T("Put a seed or a vegetable on an empty plot to plant it. Press USE next to a plot to water it; rain waters them all. Pick the crop when it is ripe. Tired soil grows less: put a compost sack from the bin on it.",
                        "Đặt hạt giống hoặc rau củ lên ô đất trống để gieo. Bấm DÙNG cạnh ô đất để tưới; mưa tưới tất cả. Nhặt cây khi đã chín. Đất bạc màu thì cây kém: đặt một bao phân ủ từ thùng ủ lên đó.");
                case "market":
                    return Lang.T("Put any good on the market stall to sell it at today's price. USE at the general store opens its list; what you buy goes straight into storage, at a higher price than it sells for.",
                        "Đặt món hàng bất kỳ lên sạp chợ để bán theo giá hôm nay. DÙNG ở cửa hàng tạp hoá để mở danh sách; hàng mua được đưa thẳng vào kho, giá cao hơn giá bán ra.");
                case "workshop":
                    return Lang.T("Put a workshop's input on its counter and the product appears there when it is done; when the shelf is full, the work stops. Animals eat what you put on their counter; press USE next to them to fill the water and clean the pen.",
                        "Đặt nguyên liệu lên quầy của xưởng, thành phẩm sẽ hiện ở đó khi xong; khi kệ đầy thì xưởng dừng. Vật nuôi ăn thứ bạn đặt lên quầy của chúng; bấm DÙNG cạnh chúng để đổ nước và dọn chuồng.");
                case "trips":
                    return Lang.T("The road signs and the map board take the whole team to another region. Forage, fish and cut wood there, put what you want to keep in the wagon, then travel home: the cargo waits on the wagon by the road.",
                        "Biển chỉ đường và bảng bản đồ đưa cả đội tới vùng khác. Hái lượm, câu cá và lấy gỗ ở đó, chất thứ muốn giữ lên xe hàng rồi về nhà: hàng nằm trên xe cạnh đường.");
                case "upgrades":
                    return Lang.T("The builder sells upgrades for coins and wood. Wood comes from the wild: stack it on the woodpile next to the builder. The builder also lets you rearrange the homestead.",
                        "Thợ xây bán nâng cấp bằng xu và gỗ. Gỗ lấy từ vùng hoang dã: xếp lên đống gỗ cạnh thợ xây. Thợ xây cũng cho bạn sắp xếp lại trang trại.");
                case "deals":
                    return Lang.T("The merchant offers a contract each day: accept it with USE, then put the goods on the board. From chapter 4, catering orders bring big batches of tickets. In chapter 5 the Grand Culinary Festival invites you on its day.",
                        "Thương lái đưa ra một hợp đồng mỗi ngày: nhận bằng DÙNG, rồi đặt hàng lên bảng. Từ chương 4, đơn đặt tiệc mang tới nhiều phiếu cùng lúc. Ở chương 5, Đại hội ẩm thực mời bạn vào đúng ngày diễn ra.");
                case "days":
                    return Lang.T("At midnight a card sums up the day and a small upkeep is paid. Rain and storms water the farm and flood the Greenvale bridge. From chapter 2, events are announced a day ahead in the top bar.",
                        "Nửa đêm có thẻ tổng kết ngày và trả một khoản phí duy trì nhỏ. Mưa và bão tưới nông trại và làm ngập cầu ở rừng Greenvale. Từ chương 2, sự kiện được báo trước một ngày ở thanh trên cùng.");
            }
            return "";
        }

        // The places a topic is about, as far as this scene has them (at most MaxPins).
        private static List<Marker> TopicPins(string topic)
        {
            string[] places;
            switch (topic)
            {
                case "restaurant": places = new[] { "sign|restaurant", "menu|tomato_salad" }; break;
                case "stock": places = new[] { "crate|pantry.tomato", "intake|pantry", "intake|cold" }; break;
                case "farm": places = new[] { "plot|01", "crate|seed.lettuce", "work|compost" }; break;
                case "market": places = new[] { "sell|market", "store|goods" }; break;
                case "workshop": places = new[] { "work|mill", "work|dairy", "work|coop" }; break;
                case "trips": places = new[] { "travel|greenvale", "map|board", "intake|cargo", "unload|cargo", "travel|homestead" }; break;
                case "upgrades": places = new[] { "store|upgrades", "intake|yard" }; break;
                case "deals": places = new[] { "contract|merchant", "catering|board", "travel|festival" }; break;
                default: places = new[] { "goals|board", "sign|restaurant" }; break;
            }
            var pins = new List<Marker>();
            foreach (string place in places)
            {
                string[] kv = place.Split('|');
                Add(pins, Bind.Find(kv[0], kv[1]));
            }
            return pins;
        }

        // ---------------------------------------------------------------- chefs

        private static int FirstSeat()
        {
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            int best = int.MaxValue;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                PlayerIDProvider p = all._items[i];
                if (p != null && p.IsLocallyControlled()) best = Math.Min(best, (int)p.GetID());
            }
            return best == int.MaxValue ? 0 : best;
        }

        private static Vector3 ChefPosition()
        {
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                PlayerIDProvider p = all._items[i];
                if (p != null && p.IsLocallyControlled()) return p.transform.position;
            }
            return Vector3.zero;
        }

        private static bool ChefNear(string kind, float reach)
        {
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            List<Marker> places = Bind.OfKind(kind);
            for (int i = 0; all != null && i < all.Count; i++)
            {
                PlayerIDProvider p = all._items[i];
                if (p == null || !p.IsLocallyControlled()) continue;
                foreach (Marker m in places)
                    if (m.t != null && Flat(m.t.position, p.transform.position) <= reach) return true;
            }
            return false;
        }

        // Pans the camera to a step's place when every local chef is far from it.
        private static void LookIfFar(Marker m)
        {
            FastList<PlayerIDProvider> all = PlayerIDProvider.s_AllProviders;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                PlayerIDProvider p = all._items[i];
                if (p != null && p.IsLocallyControlled() && Flat(m.t.position, p.transform.position) < FarMetres) return;
            }
            Cutscene.Look(m.t);
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>Every frame, before Labels: the markers bob over their stations, the card follows what Refresh composed.</summary>
        internal static void Frame(bool hidden)
        {
            float now = Time.unscaledTime;
            Pins(now);
            if (!s_has && s_canvas == null) return;
            if (s_canvas == null) Build();
            bool show = !hidden && s_has && Frontier.Running;
            if (s_canvas.enabled != show) s_canvas.enabled = show;
            if (!show) return;
            s_canvas.sortingOrder = Ui.BaseOrder() + 4;
            if (s_built != s_key + s_title)
            {
                s_built = s_key + s_title;
                s_shownAt = now;
            }
            Fill();
            // Pops in like the prompts: a quick grow and fade.
            float t = Mathf.Clamp01((now - s_shownAt) / 0.2f);
            float pop = Mathf.Lerp(0.9f, 1f, 1f - (1f - t) * (1f - t));
            s_card.localScale = new Vector3(pop, pop, 1f);
            s_group.alpha = Mathf.Max(0.35f, t);
            Edge(now);
        }

        private static void Pins(float now)
        {
            bool live = s_has && Frontier.Running;
            for (int i = 0; i < MaxPins; i++)
            {
                Marker m = live && i < s_pins.Count ? s_pins[i] : null;
                if (m == null || m.t == null)
                {
                    if (s_pinAt[i] != null) Labels.Remove(s_pinKey[i]);
                    continue;
                }
                if (s_pinAt[i] == null)
                    s_pinAt[i] = new GameObject("LF_TutorialPin").transform;   // in the scene: it goes with it
                float bob = 0.22f * Mathf.Sin(now * 4f + i * 1.3f);
                s_pinAt[i].position = m.t.position + Vector3.up * (PinHeight + bob);
                Labels.Put(s_pinKey[i], s_pinAt[i], Labels.I("down") + (s_verb != "" ? " " + s_verb : ""), null, -1f, s_colour);
            }
        }

        private static void Fill()
        {
            s_stripe.color = s_colour;
            s_headText.text = s_head;
            s_titleText.text = s_title;
            s_bodyText.text = s_body;
            s_headText.font = s_titleText.font = s_countText.font = GameArt.Header;
            s_bodyText.font = s_footText.font = GameArt.Body;
            string action = s_act + "|" + s_verb + "|" + s_seat;
            if (action != s_actionBuilt)
            {
                s_actionBuilt = action;
                for (int i = s_actionRow.childCount - 1; i >= 0; i--) Object.Destroy(s_actionRow.GetChild(i).gameObject);
                if (s_act != Act.None)
                    GameArt.AddButtonIcon(s_actionRow, s_act == Act.Use ? PlayerInputLookup.LogicalButtonID.WorkstationInteract : PlayerInputLookup.LogicalButtonID.PickupAndDrop,
                        (PlayerInputLookup.Player)s_seat, 44f, s_act == Act.Use ? Lang.T("Use", "Dùng") : Lang.T("Pick up", "Nhặt"), GameArt.Header);
                Ui.AddText(s_actionRow, GameArt.Header, 28, Ui.Ink, TextAnchor.MiddleLeft).text = s_verb;
            }
            s_actionRow.gameObject.SetActive(s_verb != "");
            s_bar.gameObject.SetActive(s_progress >= 0f);
            if (s_progress >= 0f)
            {
                s_fill.anchorMax = new Vector2(Mathf.Clamp01(s_progress), 1f);
                s_fillImage.color = s_colour;
            }
            s_countText.text = s_count;
            s_countText.gameObject.SetActive(s_count != "");
            s_footText.text = Touring && s_look == ""
                ? Lang.T("Guide and skip: USE at the goals board", "Sổ tay và bỏ qua: DÙNG ở bảng mục tiêu")
                : Lang.T("More in the guide at the goals board", "Xem thêm trong sổ tay ở bảng mục tiêu");
        }

        // An arrow on the screen's edge toward the first marker while it is off screen (one camera only).
        private static void Edge(float now)
        {
            Camera camera = Ui.GameCamera();
            Transform target = s_pins.Count > 0 ? s_pinAt[0] : null;
            bool off = false;
            if (camera != null && target != null && !Labels.Split)
            {
                Vector3 screen = camera.WorldToScreenPoint(target.position);
                Vector2 centre = new Vector2(Screen.width, Screen.height) * 0.5f;
                Vector2 d = (Vector2)screen - centre;
                if (screen.z < 0f) d = -d;
                off = screen.z < 0f || screen.x < EdgeMargin || screen.x > Screen.width - EdgeMargin
                    || screen.y < EdgeMargin || screen.y > Screen.height - EdgeMargin;
                if (off && d.sqrMagnitude > 1f)
                {
                    float k = Mathf.Min((centre.x - EdgeMargin) / Mathf.Max(1f, Mathf.Abs(d.x)), (centre.y - EdgeMargin) / Mathf.Max(1f, Mathf.Abs(d.y)));
                    Vector2 at = centre + d * k;
                    float scale = s_canvas.scaleFactor > 0f ? s_canvas.scaleFactor : 1f;
                    float push = 8f * Mathf.Sin(now * 6f);
                    s_edge.anchoredPosition = at / scale + d.normalized * push;
                    s_edge.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    s_edgeImage.color = s_colour;
                }
            }
            if (s_edge.gameObject.activeSelf != off) s_edge.gameObject.SetActive(off);
        }

        private static void Build()
        {
            Ui.Ensure();
            s_canvas = Ui.MakeCanvas("LF_Tutorial", Ui.BaseOrder() + 4);
            s_canvas.enabled = false;

            Image card = Ui.AddImage(s_canvas.transform, "LF_TutorialCard", GameArt.RoundBox, Ui.Paper);
            s_card = card.rectTransform;
            s_card.anchorMin = s_card.anchorMax = s_card.pivot = new Vector2(1f, 1f);
            s_card.anchoredPosition = new Vector2(-24f, -Top);
            s_card.sizeDelta = new Vector2(Width, 200f);
            s_group = card.gameObject.AddComponent<CanvasGroup>();
            s_group.blocksRaycasts = s_group.interactable = false;
            Shadow shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -5f);
            VerticalLayoutGroup column = card.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(26, 26, 22, 18);
            column.spacing = 10f;
            column.childAlignment = TextAnchor.UpperLeft;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            ContentSizeFitter fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            s_stripe = Ui.AddImage(s_card, "LF_Stripe", null, Green);
            s_stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform stripe = s_stripe.rectTransform;
            stripe.anchorMin = new Vector2(0f, 1f);
            stripe.anchorMax = new Vector2(1f, 1f);
            stripe.offsetMin = new Vector2(18f, -12f);
            stripe.offsetMax = new Vector2(-18f, -5f);

            Color soft = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.6f);
            s_headText = Wrapped(GameArt.Header, 20, soft);
            s_titleText = Wrapped(GameArt.Header, 34, Ui.Ink);
            s_bodyText = Wrapped(GameArt.Body, 24, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.9f));

            s_actionRow = Ui.Row(s_card, "LF_Action", 12f);
            s_actionRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            s_bar = Ui.Child(s_card, "LF_Bar");
            s_bar.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;
            Image track = Ui.AddImage(s_bar, "LF_Track", GameArt.RoundBox, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.18f));
            Ui.Stretch(track.rectTransform);
            s_fillImage = Ui.AddImage(track.rectTransform, "LF_Fill", GameArt.RoundBox, Green);
            s_fill = s_fillImage.rectTransform;
            s_fill.anchorMin = Vector2.zero;
            s_fill.anchorMax = new Vector2(0f, 1f);
            s_fill.offsetMin = s_fill.offsetMax = Vector2.zero;

            s_countText = Wrapped(GameArt.Header, 24, Ui.Ink);
            s_footText = Wrapped(GameArt.Body, 19, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.55f));

            s_edgeImage = Ui.AddImage(s_canvas.transform, "LF_TutorialEdge", GameArt.Shape("arrow"), Green);
            s_edge = s_edgeImage.rectTransform;
            s_edge.anchorMin = s_edge.anchorMax = Vector2.zero;
            s_edge.pivot = new Vector2(0.5f, 0.5f);
            s_edge.sizeDelta = new Vector2(76f, 76f);
            Outline rim = s_edgeImage.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.8f);
            rim.effectDistance = new Vector2(2f, -2f);
            s_edge.gameObject.SetActive(false);
        }

        private static Text Wrapped(Font font, int size, Color colour)
        {
            Text text = Ui.AddText(s_card, font, size, colour, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }
    }
}
