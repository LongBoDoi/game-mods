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
    /// The tutorial. A new campaign gets a guided first day: a step card on the right edge (the step as a row of icons
    /// with one short line, the button to press, a progress bar where there is something to count), a bouncing marker over each station to use, and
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
        private const float PicSize = 64f, PicGap = 10f;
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
        // The step as pictures: icon keys (Icons.Get) with ">" for an arrow and "+" between them.
        private static string s_pic = "";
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
        private static Image s_stripe, s_fillImage;
        private static readonly List<Canvas> s_edgeViews = new List<Canvas>();   // an edge arrow per ChefCam view (Labels.ViewCanvases)
        private static Text s_headText, s_titleText, s_bodyText, s_countText, s_footText;
        private static RectTransform s_picRow;
        private static string s_built = "", s_actionBuilt = "", s_picBuilt = "";
        private static float s_shownAt;

        internal static bool Touring { get { return s_step >= 0 && s_step < Tour.Steps.Length; } }

        /// <summary>The tour has not got past its cook step: its one tomato salad is the only order until it is served.</summary>
        internal static bool BeforeFirstServe { get { return Touring && s_step <= System.Array.IndexOf(Tour.Steps, "cook"); } }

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
                    Lang.T("Follow the card on the right and the arrows.", "Cứ làm theo thẻ bên phải và các mũi tên nhé."));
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
            bool done = s_marked || Tour.Done(step, w, s_base, Here())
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
                    Lang.T("Use the goals board any time to read the guide again.", "Muốn xem lại hướng dẫn thì bấm Dùng ở bảng mục tiêu nhé."));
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
            s_pic = "";
            float now = Time.unscaledTime;
            if (s_look != "" && now > s_lookUntil) s_look = "";
            if (s_look != "")
            {
                s_has = true;
                s_colour = Blue;
                s_head = Lang.T("GUIDE", "SỔ TAY");
                s_title = TopicTitle(s_look);
                s_pic = TopicPic(s_look);
                s_body = "";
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
            string here = Here();
            if (where == "homestead" && here != "homestead")
            {
                s_title = Lang.T("Head home", "Về nhà");
                s_pic = "pine > house";
                s_body = Lang.T("The next step is at home.", "Bước tiếp theo ở nhà.");
                Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                Pin("travel", "homestead");
                s_key += ":away";
                return;
            }
            if (where == "wild" && !Tour.Wild(here))
            {
                s_title = Lang.T("Back to Greenvale", "Quay lại rừng Greenvale");
                s_pic = "house > pine";
                s_body = Lang.T("This step is out in the wild.", "Bước này ở ngoài rừng.");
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
                    s_title = Lang.T("Your goals", "Mục tiêu");
                    s_pic = "trophy";
                    s_body = Lang.T("The board beside the restaurant sign.", "Tấm bảng cạnh biển nhà hàng.");
                    Say(Act.Use, Lang.T("USE", "DÙNG"));
                    Pin("goals", "board");
                    break;
                case "menu":
                    s_title = Lang.T("Today's menu", "Thực đơn hôm nay");
                    s_pic = "";
                    for (int i = 0; i < w.menu.Count && i < 4; i++) s_pic += (i > 0 ? " " : "") + "dish:" + w.menu[i];
                    s_body = Lang.T("Customers only order the dishes on the menu board.", "Khách chỉ gọi những món có trên bảng thực đơn.");
                    s_verb = Lang.T("WALK HERE", "ĐI TỚI ĐÂY");
                    Pin("menu", "board");
                    break;
                case "seed":
                    s_title = Lang.T("Take a seed", "Lấy hạt giống");
                    s_pic = "crate > good:lettuce";
                    s_body = Lang.T("Lettuce grows fastest.", "Xà lách lớn nhanh nhất.");
                    Say(Act.PickUp, Lang.T("TAKE", "LẤY"));
                    if (Stocks.Count(w, "seed", "lettuce") > 0) Pin("crate", "seed.lettuce");
                    else foreach (Marker m in Bind.OfKind("crate"))
                            if (m.id.StartsWith("seed.") && Stocks.Count(w, "seed", m.id.Substring(5)) > 0) { Add(m); break; }
                    break;
                case "plant":
                    s_title = Lang.T("Plant it", "Gieo hạt");
                    s_pic = "good:lettuce > sprout";
                    s_body = Lang.T("On an empty plot.", "Gieo vào ô đất trống.");
                    Say(Act.PickUp, Lang.T("PLANT", "GIEO"));
                    foreach (Marker m in Bind.OfKind("plot"))
                    {
                        string id = "homestead." + m.id;
                        if (!Farm.Locked(w, id) && !HasCrop(w, id)) { Add(m); break; }
                    }
                    break;
                case "open":
                    s_title = Lang.T("Open the restaurant", "Mở cửa nhà hàng");
                    s_pic = "house > table";
                    s_body = Lang.T("At the sign by the door: answer Yes.", "Ở biển cạnh cửa: chọn Có.");
                    Say(Act.Use, Lang.T("OPEN", "MỞ"));
                    Pin("sign", "restaurant");
                    break;
                case "cook":
                    s_title = Lang.T("Cook and serve", "Nấu và giao món");
                    s_pic = "good:tomato + good:lettuce > dish:tomato_salad";
                    s_body = Lang.T("Chop, plate, hand it in at the pass.", "Thái, bày ra đĩa, đem ra cửa giao món.");
                    Say(Act.PickUp, Lang.T("SERVE", "GIAO"));
                    Pin("crate", "pantry.tomato");
                    Pin("crate", "pantry.lettuce");
                    if (!w.restaurantOpen)
                    {
                        s_pic = "house > table";
                        s_body = Lang.T("Closed: no orders come. Open it again.", "Đang đóng cửa nên không có khách. Mở lại đi.");
                        Say(Act.Use, Lang.T("OPEN", "MỞ"));
                        s_pins.Clear();
                        Pin("sign", "restaurant");
                    }
                    break;
                case "sell":
                    s_title = Lang.T("Sell at the market", "Bán ở chợ");
                    s_pic = "crate > coin";
                    s_body = Lang.T("Any spare good, on the stall by the road.", "Hàng gì dư thì đặt lên sạp cạnh đường.");
                    Say(Act.PickUp, Lang.T("SELL", "BÁN"));
                    Pin("sell", "market");
                    break;
                case "buy":
                    s_title = Lang.T("Restock at the store", "Mua thêm ở tạp hóa");
                    s_pic = "coin > crate";
                    s_body = Lang.T("It goes straight into storage.", "Hàng mua vào thẳng kho.");
                    Say(Act.Use, Lang.T("BUY", "MUA"));
                    Pin("store", "goods");
                    break;
                case "harvest":
                    Harvest(w);
                    break;
                case "travel":
                    s_title = Lang.T("Into the wild", "Vào rừng");
                    s_pic = "house > pine > wood";
                    s_body = Split.Allowed
                        ? Lang.T("Put down what you hold first.", "Đặt đồ đang cầm xuống trước.")
                        : Lang.T("Put down what you hold: the whole team travels.", "Đặt đồ đang cầm xuống: cả đội cùng đi.");
                    Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                    Pin("travel", "greenvale");
                    break;
                case "forage":
                    s_title = Lang.T("Forage", "Hái lượm");
                    s_pic = "good:mushroom good:berries good:fish wood";
                    s_body = Lang.T("Spots grow back after a while.", "Hái xong, một lúc sau sẽ mọc lại.");
                    Say(Act.PickUp, Lang.T("PICK UP", "NHẶT"));
                    Nearest(w, "", MaxPins);
                    break;
                case "pack":
                    s_title = Lang.T("Load the wagon", "Chất hàng lên xe");
                    s_pic = "wood > wagon";
                    s_body = Lang.T("Wood lies over the log bridge (it floods in the rain).", "Gỗ nằm bên kia cầu gỗ (trời mưa là cầu ngập).");
                    Say(Act.PickUp, Lang.T("LOAD", "CHẤT"));
                    Pin("intake", "cargo");
                    Nearest(w, "wood.", MaxPins - 1);
                    Count(Tour.Wood(w), Tour.WoodNeed, Lang.T("Wood", "Gỗ"));
                    break;
                case "home":
                    s_title = Lang.T("Head home", "Về nhà");
                    s_pic = "pine > house";
                    s_body = Lang.T("The wagon comes too.", "Xe hàng cũng đi theo.");
                    Say(Act.Use, Lang.T("TRAVEL", "ĐI"));
                    Pin("travel", "homestead");
                    break;
                case "unload":
                    s_title = Lang.T("Unload the wagon", "Dỡ hàng");
                    s_pic = "wagon > crate";
                    s_body = Lang.T("Take each good where it belongs.", "Mang từng món về đúng chỗ.");
                    Say(Act.PickUp, Lang.T("TAKE", "LẤY"));
                    Pin("unload", "cargo");
                    s_count = Lang.F("Cargo left: {0}", "Hàng còn trên xe: {0}", Stocks.Total(w, "cargo"));
                    break;
                case "woodpile":
                    s_title = Lang.T("Stack the wood", "Xếp gỗ");
                    s_pic = "wood > hammer";
                    s_body = Lang.T("On the woodpile next to the builder.", "Xếp lên đống gỗ cạnh thợ xây.");
                    Say(Act.PickUp, Lang.T("STACK", "XẾP"));
                    Pin("intake", "yard");
                    Count(Stocks.Count(w, "yard", "wood"), Tour.WoodNeed, Lang.T("Wood", "Gỗ"));
                    break;
                case "upgrade":
                    UpgradeDef rod = Defs.Upgrade("rod");
                    int price = rod != null ? rod.prices[0] : 0;
                    s_title = Lang.T("Buy an upgrade", "Mua nâng cấp");
                    s_pic = "coin + wood > up:rod";
                    s_body = Lang.T("Short of coins? Serve and sell a little more.", "Thiếu xu? Nấu và bán thêm chút nữa.");
                    Say(Act.Use, Lang.T("BUILD", "XÂY"));
                    Pin("store", "upgrades");
                    if (price > 0) Count(Math.Min(w.coins, price), price, Lang.T("Coins", "Xu"));
                    break;
                case "finish":
                    s_title = Lang.T("You know the loop!", "Nắm được cách chơi rồi!");
                    s_pic = "dish:tomato_salad sprout coin wagon hammer > trophy";
                    s_body = Lang.T("Finish the chapter goals for a reward.", "Hoàn thành mục tiêu chương để nhận thưởng.");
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
                s_pic = "good:lettuce > sprout";
                s_body = Lang.T("No crop is growing.", "Chưa có cây nào đang lớn.");
                Say(Act.PickUp, Lang.T("PLANT", "GIEO"));
                foreach (Marker m in Bind.OfKind("plot"))
                    if (!Farm.Locked(w, "homestead." + m.id)) { Add(m); break; }
            }
            else if (Farm.Ripe(w, crop.id))
            {
                s_title = Lang.T("Harvest!", "Thu hoạch!");
                s_pic = "sprout > good:" + crop.crop;
                s_body = Lang.T("Cook it, or store it on its crate.", "Đem nấu luôn, hoặc cất vào thùng của nó.");
                Say(Act.PickUp, Lang.T("HARVEST", "THU HOẠCH"));
            }
            else if (Farm.Dry(crop))
            {
                s_title = Lang.T("It's thirsty", "Cây đang khát");
                s_pic = "drop > sprout";
                s_body = Lang.T("USE next to the plot. Rain waters them all.", "Bấm DÙNG cạnh ô đất. Trời mưa thì ô nào cũng được tưới.");
                Say(Act.Use, Lang.T("WATER", "TƯỚI"));
                s_progress = (float)Math.Min(1.0, crop.growth);
            }
            else
            {
                s_title = Lang.T("Let it grow", "Chờ cây lớn");
                s_pic = "sprout clock";
                s_body = Lang.T("Keep cooking while you wait.", "Trong lúc chờ cứ nấu tiếp.");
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
            Add(s_pins, Bind.Find(kind, id, Here()));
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
                if (m.t != null && m.id.StartsWith(prefix) && Where.Of(m.t.position) == Here() && Nodes.Available(w, Here() + "." + m.id)) spots.Add(m);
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
            foreach (string t in Topics) rows.Add(Labels.I(TopicIcon(t)) + " " + TopicTitle(t));
            rows.Add(Touring ? Lang.T("Skip the tutorial", "Bỏ qua hướng dẫn") : Lang.T("Start the tutorial again", "Chơi lại hướng dẫn"));
            var on = new bool[rows.Count];
            for (int i = 0; i < on.Length; i++) on[i] = true;
            Prompt.Choose(seat, Lang.T("Frontier guide", "Sổ tay biên cương"), rows.ToArray(), on,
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
                    Toasts.Push(Lang.T("The tutorial starts again: follow the card on the right.", "Bắt đầu lại hướng dẫn: làm theo thẻ bên phải nhé."));
                    return;
                }
                Prompt.Ask(seat, Lang.T("Skip the tutorial? You can start it again from this guide.", "Bỏ qua hướng dẫn? Muốn chơi lại thì mở sổ tay này."),
                    Lang.T("Skip", "Bỏ qua"), Lang.T("Back", "Quay lại"), delegate(bool yes)
                    {
                        if (yes) Skip();
                        else if (!Ui.GameMenuOpen()) OpenBook(seat, row);   // closed by the pause menu, not a Back press
                    });
                return;
            }
            string topic = Topics[row - 1];
            Prompt.Choose(seat, TopicTitle(topic) + TopicText(topic),
                new[] { Lang.T("Show me where", "Chỉ chỗ cho tôi"), Lang.T("Back to the guide", "Quay lại sổ tay") }, new[] { true, true },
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
                case "market": return Lang.T("Market and general store", "Chợ và cửa hàng tạp hóa");
                case "workshop": return Lang.T("Workshop and animals", "Xưởng và vật nuôi");
                case "trips": return Lang.T("Trips and the wagon", "Đi xa và xe hàng");
                case "upgrades": return Lang.T("Upgrades and wood", "Nâng cấp và gỗ");
                case "deals": return Lang.T("Contracts, catering and the festival", "Hợp đồng, đặt tiệc và lễ hội");
                case "days": return Lang.T("Days, weather and events", "Ngày, thời tiết và sự kiện");
            }
            return topic;
        }

        // The guide page: one short line per point, each led by its pictures (Prompt draws the icons).
        private static string TopicText(string topic)
        {
            switch (topic)
            {
                case "restaurant":
                    return Line("house", Lang.T("Sign by the door: open or close", "Biển cạnh cửa: mở hoặc đóng"))
                        + Line("menu", Lang.T("Menu board: pick today's dishes", "Bảng thực đơn: chọn món hôm nay"))
                        + Line("coin star", Lang.T("Fast service: tips and reputation", "Giao nhanh: thêm tiền boa và danh tiếng"));
                case "stock":
                    return Line("crate", Lang.T("Its number is what you have", "Con số cho biết bạn có bao nhiêu"))
                        + Line("good:tomato crate", Lang.T("Put a good back on its crate to store it", "Đặt hàng lại lên thùng để cất"))
                        + Line("snow clock", Lang.T("Food ages; the cold room keeps it longer", "Đồ ăn để lâu sẽ hỏng; kho lạnh giữ được lâu hơn"));
                case "farm":
                    return Line("good:lettuce sprout", Lang.T("A seed or vegetable on an empty plot", "Gieo hạt hoặc trồng rau củ vào ô đất trống"))
                        + Line("drop rain", Lang.T("USE beside a plot waters it; so does rain", "Bấm DÙNG cạnh ô đất để tưới; trời mưa khỏi tưới"))
                        + Line("sack", Lang.T("Tired soil? Compost from the bin", "Đất bạc màu? Bón phân ủ từ thùng ủ phân"));
                case "market":
                    return Line("crate coin", Lang.T("Market stall: sell at today's price", "Sạp chợ: bán theo giá hôm nay"))
                        + Line("coin crate", Lang.T("General store: buy, straight into storage", "Tạp hóa: mua về là vào thẳng kho"))
                        + Line("cheap dear", Lang.T("Prices change every day", "Giá đổi mỗi ngày"));
                case "workshop":
                    return Line("good:wheat good:flour", Lang.T("Input on the counter, the product appears there", "Đặt nguyên liệu lên quầy, thành phẩm sẽ ra ở đó"))
                        + Line("lock", Lang.T("A full shelf stops the work", "Kệ đầy thì xưởng dừng"))
                        + Line("pig drop", Lang.T("Animals: food on the counter, USE to water and clean", "Vật nuôi: để thức ăn lên quầy, bấm DÙNG để cho uống nước và dọn chuồng"));
                case "trips":
                    return Line("map", Lang.T("Road signs and the map board: the team travels", "Biển chỉ đường và bảng bản đồ: cả đội cùng đi"))
                        + Line("good:mushroom good:fish wood", Lang.T("Forage, fish and cut wood", "Hái lượm, câu cá và chặt gỗ"))
                        + Line("wagon house", Lang.T("Load the wagon; it waits by the road at home", "Chất lên xe; về nhà xe đợi cạnh đường"));
                case "upgrades":
                    return Line("hammer", Lang.T("The builder sells upgrades", "Thợ xây bán nâng cấp"))
                        + Line("coin wood", Lang.T("Paid with coins and the woodpile's wood", "Trả bằng xu và gỗ ở đống gỗ"))
                        + Line("house", Lang.T("The builder also rearranges the homestead", "Thợ xây cũng sắp xếp lại trang trại"));
                case "deals":
                    return Line("crate coin", Lang.T("Merchant: a contract a day, goods on the board", "Thương lái: mỗi ngày một hợp đồng, đặt hàng lên bảng"))
                        + Line("cloche", Lang.T("Chapter 4: catering, big batches of tickets", "Chương 4: đặt tiệc, một lúc cả đống phiếu"))
                        + Line("trophy", Lang.T("Chapter 5: the Grand Culinary Festival", "Chương 5: Đại hội ẩm thực"));
                case "days":
                    return Line("clock coin", Lang.T("Midnight: the day's summary and a small upkeep", "Nửa đêm: tổng kết ngày, trừ chút tiền duy trì"))
                        + Line("rain", Lang.T("Rain waters the farm and floods the Greenvale bridge", "Mưa tưới nông trại và làm ngập cầu ở rừng Greenvale"))
                        + Line("bee", Lang.T("From chapter 2: events are announced a day ahead", "Từ chương 2: sự kiện được báo trước một ngày"));
            }
            return "";
        }

        private static string Line(string icons, string text)
        {
            string line = "\n";
            foreach (string icon in icons.Split(' ')) line += Labels.I(icon);
            return line + "  " + text;
        }

        // A topic in the guide's list.
        private static string TopicIcon(string topic)
        {
            switch (topic)
            {
                case "restaurant": return "table";
                case "stock": return "crate";
                case "farm": return "sprout";
                case "market": return "coin";
                case "workshop": return "wheat";
                case "trips": return "wagon";
                case "upgrades": return "hammer";
                case "deals": return "cloche";
            }
            return "clock";
        }

        // A topic on the card while its places are shown.
        private static string TopicPic(string topic)
        {
            switch (topic)
            {
                case "restaurant": return "house > table > coin";
                case "stock": return "good:tomato > crate + snow";
                case "farm": return "good:lettuce > sprout + drop";
                case "market": return "crate > coin > crate";
                case "workshop": return "good:wheat > good:flour";
                case "trips": return "house > pine > wagon > house";
                case "upgrades": return "coin + wood > hammer";
                case "deals": return "crate cloche trophy";
            }
            return "clock rain bee";
        }

        // The places a topic is about, as far as this scene has them (at most MaxPins).
        private static List<Marker> TopicPins(string topic)
        {
            string[] places;
            switch (topic)
            {
                case "restaurant": places = new[] { "sign|restaurant", "menu|board" }; break;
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
                Add(pins, Bind.Find(kv[0], kv[1], Here()));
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

        /// <summary>The place of this machine's first chef.</summary>
        private static string Here()
        {
            return Where.Of(ChefPosition());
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
            foreach (Canvas view in s_edgeViews)
                if (view != null && view.enabled != show) view.enabled = show;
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
            s_bodyText.gameObject.SetActive(s_body != "");
            if (s_pic != s_picBuilt)
            {
                s_picBuilt = s_pic;
                Picture();
            }
            s_picRow.gameObject.SetActive(s_pic != "");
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
                ? Lang.T("Guide and skip: USE at the goals board", "Xem sổ tay, bỏ qua: bấm DÙNG ở bảng mục tiêu")
                : Lang.T("More in the guide at the goals board", "Xem thêm trong sổ tay ở bảng mục tiêu");
        }

        // An arrow on the edge toward the first marker while it is out of sight: in each ChefCam view (each player looks
        // their own way, maybe on their own monitor), else on the screen.
        private static void Edge(float now)
        {
            Transform target = s_pins.Count > 0 ? s_pinAt[0] : null;
            bool views = Labels.ViewCanvases(s_edgeViews, "LF_TutorialEdge", Ui.BaseOrder() + 4, null);
            List<Labels.View> all = Labels.Views();
            for (int i = 0; i < s_edgeViews.Count; i++)
            {
                Transform canvas = s_edgeViews[i].transform;
                Point(canvas.childCount > 0 ? (RectTransform)canvas.GetChild(0) : Arrow(canvas), all[i].World, all[i].Ui, target, now);
            }
            Point(s_edge, views ? null : Ui.GameCamera(), null, target, now);
        }

        /// <summary>Pins the arrow to the edge of the camera's part of its monitor, toward the target, while the target is outside it (ui: the canvas's camera, null for the overlay).</summary>
        private static void Point(RectTransform arrow, Camera camera, Camera ui, Transform target, float now)
        {
            bool off = false;
            if (camera != null && target != null)
            {
                Rect area = camera.pixelRect;
                Vector3 screen = camera.WorldToScreenPoint(target.position);
                Vector2 centre = area.center;
                Vector2 d = (Vector2)screen - centre;
                if (screen.z < 0f) d = -d;
                Canvas canvas = arrow.parent.GetComponent<Canvas>();
                float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                float halfX = Mathf.Max(1f, area.width * 0.5f - EdgeMargin * scale), halfY = Mathf.Max(1f, area.height * 0.5f - EdgeMargin * scale);
                off = screen.z < 0f || Mathf.Abs(d.x) > halfX || Mathf.Abs(d.y) > halfY;
                Vector2 local;
                if (off && d.sqrMagnitude > 1f
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)arrow.parent,
                        centre + d * Mathf.Min(halfX / Mathf.Max(1f, Mathf.Abs(d.x)), halfY / Mathf.Max(1f, Mathf.Abs(d.y))), ui, out local))
                {
                    arrow.anchoredPosition = local + d.normalized * 8f * Mathf.Sin(now * 6f);
                    arrow.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    arrow.GetComponent<Image>().color = s_colour;
                }
            }
            if (arrow.gameObject.activeSelf != off) arrow.gameObject.SetActive(off);
        }

        private static RectTransform Arrow(Transform canvas)
        {
            Image image = Ui.AddImage(canvas, "LF_TutorialEdge", GameArt.Shape("arrow"), Green);
            RectTransform arrow = image.rectTransform;
            arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = new Vector2(76f, 76f);
            Outline rim = image.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.8f);
            rim.effectDistance = new Vector2(2f, -2f);
            arrow.gameObject.SetActive(false);
            return arrow;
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
            s_picRow = Ui.Row(s_card, "LF_Picture", PicGap);
            s_picRow.gameObject.AddComponent<LayoutElement>().minHeight = PicSize;

            s_actionRow = Ui.Row(s_card, "LF_Action", 12f);
            s_actionRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            s_bodyText = Wrapped(GameArt.Body, 22, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.8f));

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

            s_edge = Arrow(s_canvas.transform);
        }

        // The step's pictures, centred and shrunk to fit one row of the card.
        private static void Picture()
        {
            for (int i = s_picRow.childCount - 1; i >= 0; i--) Object.Destroy(s_picRow.GetChild(i).gameObject);
            if (s_pic == "") return;
            string[] parts = s_pic.Split(' ');
            float room = Width - 52f - PicGap * (parts.Length - 1);
            float size = Mathf.Min(PicSize, room / parts.Length);
            Color faint = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.45f);
            foreach (string part in parts)
            {
                if (part == "+")
                {
                    Ui.AddText(s_picRow, GameArt.Header, Mathf.RoundToInt(size * 0.6f), faint, TextAnchor.MiddleCenter).text = "+";
                    continue;
                }
                Sprite sprite;
                Color colour;
                float side = size;
                if (part == ">")
                {
                    sprite = GameArt.Shape("arrow");
                    colour = faint;
                    side = size * 0.55f;
                }
                else if (!Icons.Get(part, out sprite, out colour))
                {
                    Ui.AddText(s_picRow, GameArt.Header, Mathf.RoundToInt(size * 0.4f), Ui.Ink, TextAnchor.MiddleCenter).text = Icons.Word(part);
                    continue;
                }
                Image image = Ui.AddImage(s_picRow, "LF_Pic", sprite, colour);
                image.preserveAspect = true;
                LayoutElement layout = image.gameObject.AddComponent<LayoutElement>();
                layout.preferredWidth = layout.preferredHeight = side;
                if (part == ">") continue;
                // Pale icons (salt, milk, the cloche) need an edge on the paper.
                Outline rim = image.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.6f);
                rim.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        private static Text Wrapped(Font font, int size, Color colour)
        {
            Text text = Ui.AddText(s_card, font, size, colour, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }
    }
}
