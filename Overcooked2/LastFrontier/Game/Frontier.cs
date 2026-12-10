using System;
using System.IO;
using BepInEx;
using LastFrontier.Art;
using LastFrontier.Core;
using LastFrontier.Net;
using LastFrontier.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastFrontier.Game
{
    /// <summary>
    /// The life of a Frontier scene. Once the round runs, the host loads (or starts) the campaign and
    /// shares it, every machine binds the scene's stations, dresses the scene and shows the HUD; then
    /// the host runs the world clock and the station rules, and everything stops when the scene is left.
    /// </summary>
    public static class Frontier
    {
        internal const string ScenePrefix = "s_lf_";
        private const float SlowStep = 0.25f;
        private const float HeartbeatSeconds = 2f;
        private const float SaveSeconds = 60f;
        private const float WaitHintSeconds = 5f;

        private enum Phase { Idle, Waiting, Running, Refused }

        private static string s_sceneName = "";
        private static int s_sceneFrame = -1;
        private static int s_sceneSerial;

        private static Phase s_phase = Phase.Idle;
        private static int s_runSerial;
        private static bool s_started;
        private static bool s_lobbyWarned;
        private static float s_nextWait, s_nextSlow, s_nextHide, s_lastCommit, s_lastSave;
        private static bool s_dirty, s_saveNow, s_lastOpen, s_waitHinted;
        private static float s_waitSince;
        private static int s_feedSeen = -1;
        private static bool s_saveWarned;
        private static long s_signature;
        // Host: the campaign kept in memory between Frontier scenes, so travel never depends on the last save succeeding.
        private static World s_carry;

        /// <summary>New campaign: the world carried from the last scene must not come back over the fresh start.</summary>
        internal static void DropCarry() { s_carry = null; }

        public static bool Active { get { return SceneName().StartsWith(ScenePrefix, StringComparison.Ordinal); } }

        public static string SceneKey
        {
            get
            {
                string name = SceneName();
                return name.StartsWith(ScenePrefix, StringComparison.Ordinal) ? name.Substring(ScenePrefix.Length) : "";
            }
        }

        public static World W { get { return FrontierSync.World; } }

        public static double RealSecondsPerMinute
        {
            get { return Plugin.DayMinutes * 60.0 / 1440.0 * (Plugin.RelaxedClock ? 1.75 : 1.0); }
        }

        /// <summary>True once the scene is bound and the campaign runs on this machine.</summary>
        internal static bool Running { get { return s_phase == Phase.Running; } }

        /// <summary>The scene's markers are bound and its art built (done as soon as the scene is active,
        /// so the level intro can wait for it and play starts on a finished map).</summary>
        internal static bool Prepared { get { return s_prepared && s_runSerial == s_sceneSerial; } }
        private static bool s_prepared;

        // Read at most once a frame (patches ask often), and again as soon as the scene changes.
        private static string SceneName()
        {
            if (s_sceneFrame != Time.frameCount)
            {
                s_sceneName = SceneManager.GetActiveScene().name ?? "";
                s_sceneFrame = Time.frameCount;
            }
            return s_sceneName;
        }

        internal static void Hook()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private static void OnSceneChanged(Scene from, Scene to)
        {
            s_sceneSerial++;
            s_sceneFrame = -1;
        }

        /// <summary>Every frame, from Plugin.Update.</summary>
        internal static void Update()
        {
            Intro.Apply();
            bool active = Active;
            // A restart reloads the same scene name: the change counter tells it apart.
            if (s_phase != Phase.Idle && (!active || s_runSerial != s_sceneSerial)) Shutdown();
            if (!active) return;
            if (Time.realtimeSinceStartup >= s_nextHide)
            {
                s_nextHide = Time.realtimeSinceStartup + SlowStep;
                Part("Clock.HideTimers", Clock.HideTimers);
            }
            if (s_phase == Phase.Idle)
            {
                s_phase = Phase.Waiting;
                s_runSerial = s_sceneSerial;
                s_nextWait = 0f;
                s_lobbyWarned = false;
                Part("Bind.Scan", Bind.Scan);
                Part("Rearrange.Scan", Rearrange.Scan);
                Part("Goods.Learn", Goods.Learn);
                Part("Dress.Scene", delegate { Dress.Scene(Bind.All); });
                s_prepared = true;
            }
            if (s_phase == Phase.Waiting) TryBegin();
            else if (s_phase == Phase.Running) Run();
        }

        private static void TryBegin()
        {
            float now = Time.realtimeSinceStartup;
            if (now < s_nextWait) return;
            s_nextWait = now + SlowStep;

            ClientFlowControllerBase flow = UnityEngine.Object.FindObjectOfType<ClientFlowControllerBase>();
            if (flow == null || !flow.InRound) return;

            if (FrontierSync.Online)
            {
                string missing;
                if (!FrontierSync.LobbyOk(out missing))
                {
                    if (!s_lobbyWarned)
                    {
                        s_lobbyWarned = true;
                        Plugin.Log.LogWarning("Last Frontier không chạy trực tuyến: " + missing);
                        Toast(Lang.F("Everyone in the room needs the same Last Frontier version. Missing: {0}",
                            "Mọi người trong phòng cần cùng phiên bản Last Frontier. Còn thiếu: {0}", missing));
                    }
                    s_nextWait = now + HeartbeatSeconds;
                    return;
                }
            }

            bool host = FrontierSync.IsHost;
            if (host)
            {
                string status = "";
                World w = s_carry;
                s_carry = null;
                Journey.Reset();   // a scene runs: the scene the last trip left from may be travelled from again
                if (w == null) w = FrontierStore.Load(out status);
                if (w == null)
                {
                    if (SaveExists())
                    {
                        // A newer or unreadable save: never start over it, or the next save would overwrite it.
                        s_phase = Phase.Refused;
                        Plugin.Log.LogError("Last Frontier: không đọc được bản lưu, giữ nguyên và không chạy (" + status + ").");
                        Toast(Lang.F("Last Frontier: the save could not be read, so it was left untouched ({0}).",
                            "Last Frontier: không đọc được bản lưu nên giữ nguyên, không ghi đè ({0}).", status));
                        return;
                    }
                    var random = new System.Random();
                    w = Sim.New(Guid.NewGuid().ToString("N"), random.Next());
                    Plugin.Log.LogInfo("Last Frontier: bắt đầu chiến dịch mới.");
                }
                // Recovered from a backup, or saving is off: the host should know.
                if (!string.IsNullOrEmpty(status)) Toast(status);
                s_feedSeen = w.feedSeq;
                Travel.Arrive(w, SceneKey);
                FrontierSync.Start(w);
            }
            else
            {
                s_feedSeen = -1;
                s_waitSince = now;
                s_waitHinted = false;
                FrontierSync.Start(null);
            }
            s_started = true;

            Part("Stations.Init", Stations.Init);
            if (host) Part("Orders.Init", Orders.Init);
            Part("Clock.Begin", Clock.Begin);
            Part("Hud.Show", delegate { Hud.Show(true); });
            FrontierSync.OnRequest = Stations.HandleOp;
            FrontierSync.OnSnapshot = OnSnapshot;

            float t = Time.realtimeSinceStartup;
            s_nextSlow = 0f;
            s_lastCommit = t;
            s_lastSave = t;
            s_dirty = false;
            s_saveNow = false;
            World world = W;
            s_signature = Signature(world);
            s_lastOpen = world != null && world.restaurantOpen;
            if (host)
            {
                Part("Orders.Apply", Orders.Apply);
                FrontierSync.Commit();
            }
            s_phase = Phase.Running;
            Plugin.Log.LogInfo("Last Frontier: bắt đầu " + SceneKey + (host ? " (máy chủ)." : " (máy khách)."));
        }

        private static void Run()
        {
            World w = W;
            if (w == null) return;
            bool host = FrontierSync.IsHost;
            float now = Time.realtimeSinceStartup;

            if (host && !TimeManager.IsPaused(TimeManager.PauseLayer.Main))
            {
                float dt = Time.deltaTime;
                if (dt > 0f)
                {
                    double before = w.minutes;
                    double rate = RealSecondsPerMinute;
                    Sim.Tick(w, dt / rate, rate);
                    s_dirty = true;
                    // Saved at 06:00 every day.
                    if (Math.Floor((before - 360) / 1440) != Math.Floor((w.minutes - 360) / 1440)) s_saveNow = true;
                }
            }

            if (!host && !FrontierSync.HasSnapshot)
            {
                // Nothing to show or ask yet: the world here is a blank placeholder.
                if (now - s_waitSince > WaitHintSeconds && !s_waitHinted)
                {
                    s_waitHinted = true;
                    Toast(Lang.T("Waiting for the host's Last Frontier…", "Đang chờ Last Frontier của chủ phòng…"));
                }
                return;
            }

            try
            {
                Stations.PollUse();
            }
            catch (Exception e)
            {
                Plugin.Fail("Stations.PollUse", e);
            }
            Part("Rearrange.PollCarry", Rearrange.PollCarry);

            if (now >= s_nextSlow)
            {
                s_nextSlow = now + SlowStep;
                if (host)
                {
                    Part("Stations.Reconcile", Stations.Reconcile);
                    if (w.restaurantOpen != s_lastOpen)
                    {
                        s_lastOpen = w.restaurantOpen;
                        Part("Orders.Apply", Orders.Apply);
                    }
                    long signature = Signature(w);
                    if (signature != s_signature || now - s_lastCommit >= HeartbeatSeconds)
                    {
                        s_signature = signature;
                        s_lastCommit = now;
                        s_dirty = true;
                        FrontierSync.Commit();
                    }
                }
                Part("Rearrange.Apply", delegate { Rearrange.Apply(w); });
                Part("Stations.Refresh", Stations.Refresh);
                Part("Tickets.Refresh", delegate { Tickets.Refresh(w); });
                Part("Hud.Refresh", delegate { Hud.Refresh(w); });
                Part("Clock.Refresh", delegate { Clock.Refresh(w); });
                Part("Tutorial.Refresh", delegate { Tutorial.Refresh(w); });
                Part("Frontier.Feed", delegate { ToastFeed(w, host); });
            }

            if (host && (s_saveNow || (s_dirty && now - s_lastSave >= SaveSeconds)))
            {
                s_saveNow = false;
                s_dirty = false;
                s_lastSave = now;
                Save();
            }
        }

        /// <summary>Host: writes the campaign now. False when there is nothing to save or the store refused.</summary>
        internal static bool Save()
        {
            World w = W;
            if (!s_started || w == null || !FrontierSync.IsHost) return false;
            try
            {
                bool ok = FrontierStore.Save(w);
                if (!ok && !s_saveWarned)
                {
                    s_saveWarned = true;
                    Plugin.Log.LogWarning("Last Frontier: không lưu được chiến dịch (chỉ ghi một lần).");
                }
                return ok;
            }
            catch (Exception e)
            {
                Plugin.Fail("Frontier.Save", e);
                return false;
            }
        }

        /// <summary>Scene left (or the game closes): save, unhook, forget the scene.</summary>
        internal static void Shutdown()
        {
            if (s_phase == Phase.Idle) return;
            bool wasRunning = s_phase == Phase.Running;
            s_phase = Phase.Idle;
            if (wasRunning)
            {
                Save();
                Part("Stations.Shutdown", Stations.Shutdown);
                Part("Hud.Show", delegate { Hud.Show(false); });
            }
            Part("Clock.End", Clock.End);
            FrontierSync.OnRequest = null;
            FrontierSync.OnSnapshot = null;
            s_prepared = false;
            Bind.Clear();
            Rearrange.Reset();
            Goods.Reset();
            Tickets.Reset();
            Cutscene.Reset();
            Tutorial.Reset();
            if (s_started)
            {
                if (FrontierSync.IsHost && W != null) s_carry = W;
                s_started = false;
                Part("FrontierSync.Stop", FrontierSync.Stop);
            }
            Plugin.Verbose("Last Frontier: đã dừng cảnh.");
        }

        private static void OnSnapshot()
        {
            try
            {
                World w = W;
                if (s_phase == Phase.Running && w != null) Hud.Refresh(w);
            }
            catch (Exception e)
            {
                Plugin.Fail("Frontier.OnSnapshot", e);
            }
        }

        // A cheap fingerprint of what players see change outside the clock (commit when it moves).
        private static long Signature(World w)
        {
            if (w == null) return 0;
            unchecked
            {
                long h = w.feedSeq;
                h = h * 31 + w.coins;
                h = h * 31 + w.reputation;
                h = h * 31 + (w.restaurantOpen ? 1 : 0) + (w.layoutMode ? 2 : 0);
                h = h * 31 + (w.scene ?? "").GetHashCode();
                h = h * 31 + (w.weather ?? "").GetHashCode();
                h = h * 31 + (long)Math.Floor(w.minutes / 60);
                foreach (Stock s in w.stock)
                {
                    h = h * 31 + (s.loc ?? "").GetHashCode() + (s.good ?? "").GetHashCode();
                    foreach (Lot lot in s.lots) h = h * 31 + lot.qty;
                }
                foreach (Plot p in w.plots)
                    h = h * 31 + (p.crop ?? "").GetHashCode() + p.yieldLeft * 7 + (int)(p.growth * 20);
                foreach (Node n in w.nodes)
                    h = h * 31 + n.left + (n.biteUntil > 0 ? 1 : 0) * 13 + (Hazards.Swarming(w, n) ? 1 : 0) * 17;
                h = h * 31 + w.cargoCap;
                if (w.works != null)
                    foreach (Work k in w.works)
                        h = h * 31 + k.input * 7 + k.output * 101 + (int)(k.progress * 20) + k.second * 3 + k.mess * 5
                            + (int)(k.water * 8) * 11 + (int)(k.health * 8) * 13;
                if (w.upgrades != null)
                    foreach (var u in w.upgrades) h = h * 31 + u.Key.GetHashCode() + u.Value;
                if (w.prices != null)
                    foreach (var pr in w.prices) h = h * 31 + pr.Key.GetHashCode() + pr.Value;
                foreach (Plot p in w.plots)
                    h = h * 31 + (Farm.Dry(p) ? 1 : 0);
                if (w.menu != null)
                    foreach (string d in w.menu) h = h * 31 + d.GetHashCode();
                h = h * 31 + w.chapter * 7 + w.festivalDay * 13 + w.festivalServed;
                if (w.events != null)
                    foreach (Core.Event e in w.events) h = h * 31 + e.kind.GetHashCode() + e.good.GetHashCode() + e.day + e.last * 3 + (e.fixedUp ? 1 : 0);
                if (w.seated != null)
                    foreach (var kv in w.seated) h = h * 31 + kv.Key.GetHashCode() + kv.Value.GetHashCode();
                if (w.catering != null)
                    foreach (Part p in w.catering.parts) h = h * 31 + p.dish.GetHashCode() + p.done + (w.catering.accepted ? 17 : 0);
                if (w.contract != null)
                    h = h * 31 + w.contract.good.GetHashCode() + w.contract.done * 7 + (w.contract.accepted ? 1 : 0);
                if (w.layout != null)
                    foreach (Place p in w.layout)
                        if (p != null) h = h * 31 + (p.unit ?? "").GetHashCode() + p.c * 7 + p.r * 101 + p.q * 3;
                return h;
            }
        }

        // Each machine words the campaign's news itself. A client's first snapshot shows only the last few world minutes.
        private static void ToastFeed(World w, bool host)
        {
            if (!host && !FrontierSync.HasSnapshot) return;
            if (s_feedSeen < 0)
            {
                s_feedSeen = 0;
                foreach (Feed f in w.feed)
                    if (f.at < w.minutes - 5 && f.seq > s_feedSeen) s_feedSeen = f.seq;
            }
            int newest = s_feedSeen;
            foreach (Feed f in w.feed)
            {
                if (f.seq <= s_feedSeen) continue;
                if (f.seq > newest) newest = f.seq;
                if (f.kind == "day") DayCard(w, f.n);
                else if (f.kind == "chapter" || f.kind == "event" || f.kind == "festival") Notice(w, f);
                else
                {
                    string text = FeedText(f);
                    if (text != null) Toast(text);
                }
            }
            s_feedSeen = newest;
        }

        private static string FeedText(Feed f)
        {
            switch (f.kind)
            {
                case "composted": return Lang.F("Compost spread on {0} plots.", "Đã bón phân cho {0} ô đất.", f.n);
                case "upgraded": return Lang.F("Upgrade bought: {0} for {1} coins.", "Đã nâng cấp: {0} với giá {1} xu.", LastFrontier.Game.Stations.UpgradeName(f.a), f.n);
                case "spoiled": return Lang.F("{0} ×{1} spoiled in the {2}.", "{0} ×{1} đã hỏng trong {2}.", Goods.Name(f.a), f.n, PlaceName(f.b));
                case "bought":
                case "sold": return null;   // the coin counter pops +/- the amount
                case "served":
                    if (f.b == "critic") return Lang.F("The food critic loved the {0}: +{1} coins and a big boost to your name!", "Nhà phê bình ẩm thực rất thích {0}: +{1} xu và danh tiếng tăng mạnh!", DishName(f.a), f.n);
                    return null;   // the ticket leaves and the coin counter pops
                case "expired":
                    if (f.b == "critic") return Lang.F("The food critic walked out waiting for {0}. That will hurt your name.", "Nhà phê bình ẩm thực đã bỏ về vì chờ {0}. Danh tiếng sẽ bị ảnh hưởng.", DishName(f.a));
                    return Lang.F("A customer gave up waiting for {0}.", "Một vị khách đã bỏ về vì chờ {0} quá lâu.", DishName(f.a));
                case "customer":
                    if (f.b == "critic") return Lang.F("A food critic is here and orders {0}!", "Một nhà phê bình ẩm thực đã đến và gọi {0}!", DishName(f.a));
                    if (f.b == "traveler") return Lang.F("A traveler orders {0}: in a hurry, tips well.", "Một khách lữ hành gọi {0}: vội, nhưng trả hậu.", DishName(f.a));
                    return null;   // regulars are the usual stream: the ticket is enough
                case "menu": return null;   // the board's dish icon lights up or greys out
                case "contract":
                    if (f.b == "accepted") return Lang.F("Contract accepted: {0} {1} for the merchant.", "Đã nhận hợp đồng: {0} {1} cho thương lái.", f.n, Goods.Name(f.a).ToLowerInvariant());
                    if (f.b == "done") return Lang.F("Contract filled: +{0} coins and a better name.", "Đã hoàn thành hợp đồng: +{0} xu và danh tiếng tăng.", f.n);
                    if (f.b == "failed") return Lang.F("The merchant's contract ran out ({0} {1} missing). Reputation lost.", "Hợp đồng của thương lái đã hết hạn (thiếu {0} {1}). Mất danh tiếng.", f.n, Goods.Name(f.a).ToLowerInvariant());
                    return null;
                case "open":
                case "closed":     // the top bar's pill
                case "arrived":    // the loading card named the place
                    return null;
                case "discovered":
                    if (f.a == Core.Defs.TrailDiscovery) return Lang.T("Discovery: an old trail to Sunridge Meadow! The road sign at home now leads there, and honey cake can go on the menu.",
                        "Phát hiện mới: đường mòn cũ tới đồng cỏ Sunridge! Biển chỉ đường ở nhà giờ dẫn tới đó, và bánh mật ong có thể vào thực đơn.");
                    return Lang.F("Discovery: {0}! Word spreads: your name grows.", "Phát hiện mới: {0}! Tin lan nhanh: danh tiếng tăng.", DiscoveryName(f.a));
                case "catering":
                    if (f.b == "accepted") return Lang.T("Catering accepted: its tickets come in while the restaurant is open.", "Đã nhận đặt tiệc: phiếu sẽ đến khi nhà hàng mở cửa.");
                    if (f.b == "done") return Lang.F("Catering filled: +{0} coins and a better name.", "Đã xong đơn đặt tiệc: +{0} xu và danh tiếng tăng.", f.n);
                    if (f.b == "failed") return Lang.T("The catering order ran out. Reputation lost.", "Đơn đặt tiệc đã quá hạn. Mất danh tiếng.");
                    return null;
                case "layout":
                    return f.n != 0
                        ? Lang.T("Rearranging: with empty hands, PICK UP a station to lift it, then PICK UP again to put it down on a green tile. Finish at the builder.",
                            "Đang sắp xếp: tay không, bấm NHẶT vào một trạm để nhấc lên, rồi bấm NHẶT lần nữa để đặt xuống ô màu xanh. Kết thúc ở chỗ thợ xây.")
                        : Lang.T("Rearranging done.", "Đã sắp xếp xong.");
                case "fish_away": return Lang.T("The fish got away.", "Con cá đã thoát mất.");
                case "travel_failed": return Lang.T("Travel failed. Leave the level from the pause menu.",
                    "Không lên đường được. Hãy rời màn chơi từ menu tạm dừng.");
                case "no_loader": return Lang.T("Travel is not possible: the level loader was not found.",
                    "Không thể lên đường: không tìm thấy trình tải màn chơi.");
                default: return null;
            }
        }

        private static string DishName(string id)
        {
            switch (id)
            {
                case "tomato_salad": return Lang.T("tomato salad", "salad cà chua");
                case "mushroom_soup": return Lang.T("mushroom soup", "súp nấm");
                case "pancake": return Lang.T("pancakes", "bánh kếp");
                case "carrot_bun": return Lang.T("carrot buns", "bánh bao cà rốt");
                case "steamed_fish": return Lang.T("steamed fish", "cá hấp");
                case "pizza": return Lang.T("cheese pizza", "pizza phô mai");
                case "honey_cake": return Lang.T("honey cake", "bánh mật ong");
                case "cucumber_salad": return Lang.T("cucumber salad", "salad dưa leo");
                case "onion_soup": return Lang.T("onion soup", "súp hành");
                case "carrot_cake": return Lang.T("honey carrot cake", "bánh cà rốt mật ong");
                case "steamed_prawns": return Lang.T("steamed prawn buns", "bánh bao tôm");
                case "cucumber_sushi": return Lang.T("cucumber sushi", "sushi dưa leo");
                case "steamed_meat": return Lang.T("steamed meat buns", "bánh bao thịt");
                case "burger": return Lang.T("burgers", "bánh burger");
                case "cheeseburger": return Lang.T("cheeseburgers", "burger phô mai");
                default: return Lang.T("a dish", "một món");
            }
        }

        private static string PlaceName(string loc)
        {
            switch (loc)
            {
                case "pantry": return Lang.T("pantry", "kho thực phẩm");
                case "cold": return Lang.T("cold room", "phòng lạnh");
                case "seed": return Lang.T("seed shed", "kho hạt giống");
                case "cargo": return Lang.T("wagon", "xe hàng");
                case "yard": return Lang.T("woodpile", "đống gỗ");
                default: return Lang.T("storage", "kho");
            }
        }

        private static string DiscoveryName(string id)
        {
            switch (id)
            {
                case "golden_morel": return Lang.T("Golden Morel", "Nấm moren vàng");
                case "silver_trout": return Lang.T("Silver Trout", "Cá hồi bạc");
                case "golden_comb": return Lang.T("Golden Honeycomb", "Tổ mật vàng");
                case "king_prawn": return Lang.T("King Prawn", "Tôm vua");
                case "shipwreck": return Lang.T("The Shipwreck", "Xác tàu");
                default: return id ?? "";
            }
        }

        private static bool SaveExists()
        {
            try
            {
                return File.Exists(Path.Combine(Path.Combine(Paths.ConfigPath, "lastfrontier"), "slot1.json"));
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Chapters, events and the festival: a card each (UI.Results queues them).
        private static void Notice(World w, Feed f)
        {
            try
            {
                Color gold = new Color(0.86f, 0.6f, 0.12f, 1f), orange = new Color(0.9f, 0.45f, 0.15f, 1f);
                Color purple = new Color(0.5f, 0.3f, 0.65f, 1f), grey = new Color(0.45f, 0.42f, 0.4f, 1f);
                if (f.kind == "chapter")
                {
                    Results.Notice(Lang.T("Chapter complete", "Hoàn thành chương"), gold, "star", LastFrontier.Game.Stations.ChapterTitle(f.n), ChapterLine(w, f.n));
                    Cutscene.Chapter(f.n);
                    return;
                }
                if (f.kind == "event")
                {
                    bool today = f.n <= Core.Sim.Day(w);
                    string icon = f.a == "drought" ? "drop" : f.a == "shortage" ? "good:" + f.b : f.a == "breakdown" ? "cross" : "star";
                    Results.Notice(today ? Lang.T("Today", "Hôm nay") : Lang.T("Tomorrow", "Ngày mai"), orange, icon, EventName(f.a, f.b), EventLine(f.a, f.b));
                    return;
                }
                if (f.b == "invited")
                    Results.Notice(Lang.T("Invitation", "Thư mời"), purple, "trophy", Lang.T("The Grand Culinary Festival", "Đại hội ẩm thực"),
                        Lang.F("Day {0}, 08:00 to 20:00 at the Festival Grounds: serve {1} dishes. Pack the wagon at home: the stalls cook only what you bring.",
                            "Ngày {0}, 08:00 đến 20:00 tại sân lễ hội: phục vụ {1} món. Hãy chất hàng lên xe ở nhà: quầy chỉ nấu được những gì cả đội mang theo.", f.n, w.festivalTarget));
                else if (f.b == "won")
                    Results.Notice(Lang.T("Festival won!", "Thắng lễ hội!"), gold, "trophy", Lang.F("+{0} coins", "+{0} xu", Core.Defs.FestivalPrize),
                        Lang.F("{0} dishes served. The next festival is on day {1}, and it will be busier.", "Đã phục vụ {0} món. Lễ hội tới vào ngày {1}, và sẽ đông hơn.", f.n, w.festivalDay));
                else if (f.b == "lost")
                    Results.Notice(Lang.T("Festival over", "Lễ hội kết thúc"), grey, "trophy", Lang.F("{0} of {1} dishes", "{0}/{1} món", f.n, w.festivalTarget),
                        Lang.F("Not enough this time. The organisers invite you back on day {0}.", "Lần này chưa đủ. Ban tổ chức mời cả đội quay lại vào ngày {0}.", w.festivalDay));
            }
            catch (Exception e)
            {
                Plugin.Fail("Frontier.Notice", e);
            }
        }

        private static string ChapterLine(World w, int n)
        {
            switch (n)
            {
                case 2: return Lang.T("New recipes: cucumber salad and onion soup. From now on, events are announced a day ahead.",
                    "Công thức mới: salad dưa leo và súp hành. Từ giờ, sự kiện được báo trước một ngày.");
                case 3: return Lang.T("New recipes: honey carrot cake and steamed prawn buns. The coast road is open: prawns, seaweed and salt, when the tide allows.",
                    "Công thức mới: bánh cà rốt mật ong và bánh bao tôm. Đường ra biển đã mở: tôm, rong biển và muối, khi thủy triều cho phép.");
                case 4: return Lang.T("From now on, catering orders arrive at dawn from time to time: big orders, big pay.", "Đơn đặt tiệc giờ thỉnh thoảng đến lúc bình minh: đơn lớn, trả hậu.");
                case 5: return Lang.F("You are invited to the Grand Culinary Festival on day {0}.", "Cả đội được mời tới Đại hội ẩm thực vào ngày {0}.", w.festivalDay);
                case 6: return Lang.T("Last goals: every rare find, every dish served once, and a top rating.", "Mục tiêu cuối: mọi phát hiện hiếm, phục vụ mỗi món một lần, và danh tiếng cao nhất.");
                default: return Lang.T("The campaign is complete. The festivals go on, each harder than the last.", "Chiến dịch hoàn tất. Lễ hội vẫn tiếp tục, mỗi lần một khó hơn.");
            }
        }

        private static string EventName(string kind, string good)
        {
            switch (kind)
            {
                case "drought": return Lang.T("Dry spell", "Đợt hạn");
                case "shortage": return Lang.F("{0} shortage", "Thiếu {0}", Goods.Name(good));
                case "breakdown": return Lang.F("{0} breakdown", "{0} hỏng", LastFrontier.Game.Stations.WorkName(string.IsNullOrEmpty(good) ? "mill" : good));
                default: return Lang.T("A food critic is coming", "Nhà phê bình ẩm thực sắp đến");
            }
        }

        private static string EventLine(string kind, string good)
        {
            switch (kind)
            {
                case "drought": return Lang.T("No rain, and plots dry twice as fast. Water by hand, use the sprinkler, or buy from the shop.",
                    "Không mưa, và đất khô nhanh gấp đôi. Tưới tay, dùng vòi tưới, hoặc mua ở cửa hàng.");
                case "shortage": return Lang.F("The shop has no {0} all day, and the market pays half again for it. Harvest early, stock up, or change the menu.",
                    "Cả ngày cửa hàng không có {0}, và chợ trả thêm một nửa giá. Thu hoạch sớm, tích trữ, hoặc đổi thực đơn.", Goods.Name(good).ToLowerInvariant());
                case "breakdown": return Lang.F("The {0} stops until it is repaired with {1} wood. Buy what it makes, or cook without it.",
                    "{0} dừng cho đến khi sửa bằng {1} gỗ. Hãy mua thứ nó làm ra, hoặc nấu món không cần đến.",
                    LastFrontier.Game.Stations.WorkName(string.IsNullOrEmpty(good) ? "mill" : good).ToLowerInvariant(), Core.Defs.RepairWood);
                default:
                    if (!string.IsNullOrEmpty(good))
                        return Lang.F("The first customer will be a critic, and wants {0}: serve it for a bonus. A long wait hurts.",
                            "Vị khách đầu tiên sẽ là nhà phê bình, muốn ăn {0}: phục vụ món này để được thưởng. Chờ lâu sẽ mất điểm.",
                            LastFrontier.Game.Stations.DishName(good).ToLowerInvariant());
                    return Lang.T("The first customer will be a critic. A broad, well-stocked menu impresses; a long wait hurts.",
                        "Vị khách đầu tiên sẽ là nhà phê bình. Thực đơn phong phú, đủ nguyên liệu sẽ gây ấn tượng; chờ lâu sẽ mất điểm.");
            }
        }

        // The dawn card: the day that just closed, as a results card (UI.Results).
        private static void DayCard(World w, int day)
        {
            Ledger y = null;
            if (w.history != null)
                foreach (Ledger l in w.history)
                    if (l != null && l.day == day - 1) y = l;
            try
            {
                Results.Show(day, y);
            }
            catch (Exception e)
            {
                Plugin.Fail("Frontier.DayCard", e);
            }
        }

        private static void Toast(string text)
        {
            try
            {
                Toasts.Push(text);
            }
            catch (Exception e)
            {
                Plugin.Fail("Frontier.Toast", e);
            }
        }

        private static void Part(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Plugin.Fail(name, e);
            }
        }
    }
}
