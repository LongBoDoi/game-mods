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
                Part("Stations.Refresh", Stations.Refresh);
                Part("Hud.Refresh", delegate { Hud.Refresh(w); });
                Part("Clock.Refresh", delegate { Clock.Refresh(w); });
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
            Goods.Reset();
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
                h = h * 31 + (w.restaurantOpen ? 1 : 0);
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
                    h = h * 31 + n.left + (n.biteUntil > 0 ? 1 : 0) * 13;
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
                string text = FeedText(f);
                if (text != null) Toast(text);
            }
            s_feedSeen = newest;
        }

        private static string FeedText(Feed f)
        {
            switch (f.kind)
            {
                case "day": return Lang.F("Day {0} begins.", "Ngày {0} bắt đầu.", f.n);
                case "spoiled": return Lang.F("{0} ×{1} spoiled in the {2}.", "{0} ×{1} đã hỏng trong {2}.", Goods.Name(f.a), f.n, PlaceName(f.b));
                case "sold": return Lang.F("Sold {0} for {1} coins.", "Đã bán {0} được {1} xu.", Goods.Name(f.a), f.n);
                case "served": return Lang.F("Served {0}: +{1} coins.", "Đã phục vụ {0}: +{1} xu.", DishName(f.a), f.n);
                case "expired": return Lang.F("A customer gave up waiting for {0}.", "Một vị khách đã bỏ về vì chờ {0} quá lâu.", DishName(f.a));
                case "open": return Lang.T("The restaurant is open.", "Nhà hàng đã mở cửa.");
                case "closed": return Lang.T("The restaurant is closed.", "Nhà hàng đã đóng cửa.");
                case "arrived": return Lang.F("Arrived at {0}.", "Đã đến {0}.", SceneTitle(f.a));
                case "discovered": return Lang.F("Discovery: {0}!", "Phát hiện mới: {0}!", DiscoveryName(f.a));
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
                default: return Lang.T("a dish", "một món");
            }
        }

        private static string SceneTitle(string key)
        {
            switch (key)
            {
                case "homestead": return Lang.T("the Homestead", "Trang trại");
                case "greenvale": return Lang.T("Greenvale Forest", "Rừng Greenvale");
                default: return key ?? "";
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
                default: return Lang.T("storage", "kho");
            }
        }

        private static string DiscoveryName(string id)
        {
            switch (id)
            {
                case "golden_morel": return Lang.T("Golden Morel", "Nấm moren vàng");
                case "silver_trout": return Lang.T("Silver Trout", "Cá hồi bạc");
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
