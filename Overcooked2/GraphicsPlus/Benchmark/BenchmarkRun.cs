using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraphicsPlus
{
    /// <summary>
    /// The benchmark, start to finish: snapshot the settings, play the demo kitchens with scripted
    /// chefs while testing ladder steps (<see cref="Search"/>), come back to the main menu and
    /// offer the result. Back/Esc (or the pause button) during the run stops it with everything
    /// put back. A recovery file puts the settings back on the next start if the game closes
    /// mid-run.
    /// </summary>
    internal sealed class BenchmarkRun : MonoBehaviour
    {
        /// <summary>The demo kitchens, in order: kitchen 1 searches, kitchen 2 checks.</summary>
        internal static readonly string[] Kitchens = { "s_sushi_1_1", "s_sushi_1_4" };

        private const float Settle = 1f, Measure = 4f, LoadTimeout = 90f;

        private static BenchmarkRun running;
        internal static bool Active { get { return running != null; } }

        private string[] snapshot;            // serialized values of every MenuChoice entry + Quality
        private int savedLevel;
        private static int savedVSync = -1;
        private List<BenchStep> ladder;
        private float target;
        private readonly List<ChefBrain> brains = new List<ChefBrain>();
        private readonly List<string> report = new List<string>();
        private readonly Dictionary<int, float>[] measured = { new Dictionary<int, float>(), new Dictionary<int, float>() };
        private ServerFlammable fire;
        private bool cancelled;
        private Suppressor timerHold, clockHold;
        private BenchOverlay overlay;
        private Font font;

        // ---- starting ------------------------------------------------------------------------------

        /// <summary>Why the button can't be used now, or null.</summary>
        internal static string Blocked()
        {
            if (Active) return Lang.T("The benchmark is already running.", "Đang đo hiệu năng rồi.");
            try
            {
                if (InSession())
                    return Lang.T("Leave the online game first.", "Hãy rời phòng online trước đã.");
                if (Team17.Online.ClientUserSystem.m_Users.Count > 1)
                    return Lang.T("Only when you are playing alone: other players would be dropped.", "Chỉ chạy được khi bạn chơi một mình, không thì người chơi khác sẽ bị văng ra.");
                MetaGameProgress progress = GameUtils.GetMetaGameProgress();
                if (progress != null && progress.AccessOptionsData != null && progress.AccessOptionsData.AnyChangesToCommit())
                    return Lang.T("Save or cancel your Game Settings changes first.", "Hãy lưu hoặc hủy thay đổi trong Cài đặt trò chơi trước đã.");
            }
            catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus (benchmark check): " + error.Message); }
            return null;
        }

        // ServerMessenger and ConnectionStatus are internal to the game: reached by name.
        private static readonly Type Messenger = AccessTools.TypeByName("ServerMessenger");
        private static readonly Type Connection = AccessTools.TypeByName("ConnectionStatus");

        private static bool InSession()
        {
            System.Reflection.MethodInfo m = Connection != null ? AccessTools.Method(Connection, "IsInSession") : null;
            return m != null && (bool)m.Invoke(null, null);
        }

        /// <summary>ServerMessenger.LoadLevel(scene, state, loading screen, wait for hide), as the
        /// game's lobby and Quit do.</summary>
        private static void LoadLevel(string scene, GameState begin, GameState waitForHide)
        {
            System.Reflection.MethodInfo m = AccessTools.Method(Messenger, "LoadLevel",
                new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) });
            m.Invoke(null, new object[] { scene, begin, true, waitForHide });
        }

        /// <summary>The button: confirm, then run.</summary>
        internal static void Ask(Font font)
        {
            string why = Blocked();
            if (why != null)
            {
                Dialogs.Ask(Lang.T("Benchmark", "Đo hiệu năng"), why, Lang.T("OK", "OK"), "", "", null, null, null);
                return;
            }
            Dialogs.Ask(Lang.T("Run benchmark?", "Đo hiệu năng nhé?"),
                Lang.T("The game plays two demo kitchens for 2 to 3 minutes with your other mods paused, then comes back here. Back stops it with nothing changed.",
                       "Game tự chơi thử hai căn bếp trong 2 đến 3 phút, tạm dừng các mod khác, rồi quay lại đây. Nhấn Quay lại để dừng, không có gì thay đổi."),
                Lang.T("Start", "Bắt đầu"), "", Lang.T("Cancel", "Hủy"),
                delegate { Begin(font); }, null, null);
        }

        private static void Begin(Font font)
        {
            if (Active) return;
            var holder = new GameObject(MenuRows.Prefix + "Benchmark");
            DontDestroyOnLoad(holder);
            running = holder.AddComponent<BenchmarkRun>();
            running.font = font;
            running.StartCoroutine(running.Run());
        }

        // ---- the run -------------------------------------------------------------------------------

        private IEnumerator Run()
        {
            bool ok = false;
            int answer = -1;
            IEnumerator body = Body(delegate(int a) { answer = a; ok = true; });
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) break;
                    current = body.Current;
                }
                catch (Exception error)
                {
                    Plugin.Log.LogError("Graphics Plus benchmark failed: " + error);
                    break;
                }
                yield return current;
            }
            Release();
            if (!ok || cancelled) Restore();
            else Presets.Quietly(delegate { Settings.Enabled.Value = true; });

            // Back to the main menu, then the result.
            if (SceneManager.GetActiveScene().name != "StartScreen")
            {
                returning = true;
                testEnds = 0f;
                pieceEnds = Time.realtimeSinceStartup + loadSeconds;
                if (overlay != null) overlay.Status = cancelled ? Lang.T("Stopping…", "Đang dừng…") : Lang.T("Back to the menu…", "Đang về menu…");
                // The other mods come back once the kitchen is gone and before the menu is built,
                // so they see a plain return to the menu.
                string leaving = SceneManager.GetActiveScene().name;
                UnityEngine.Events.UnityAction<Scene> gone = delegate(Scene s) { if (s.name == leaving) OtherMods.Resume(); };
                SceneManager.sceneUnloaded += gone;
                ServerGameSetup.Mode = GameMode.OnlineKitchen;
                LoadLevel("StartScreen", GameState.MainMenu, GameState.NotSet);
                float until = Time.realtimeSinceStartup + LoadTimeout;
                while (SceneManager.GetActiveScene().name != "StartScreen" && Time.realtimeSinceStartup < until) yield return null;
                SceneManager.sceneUnloaded -= gone;
                OtherMods.Resume();
                until = Time.realtimeSinceStartup + 20f;
                while (Dialogs.Busy && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
            }
            OtherMods.Resume();
            if (overlay != null) Destroy(overlay.gameObject);
            // Back pressed on the way back to the menu: still "nothing changes".
            if (cancelled) Restore();
            if (ok && !cancelled) Offer(answer);
            else if (!cancelled)
                Dialogs.Ask(Lang.T("Benchmark", "Đo hiệu năng"),
                    Lang.T("The benchmark could not finish. Your settings are as they were.", "Không đo xong được. Cài đặt của bạn vẫn như cũ."),
                    Lang.T("OK", "OK"), "", "", null, null, null);
            if (ok && !cancelled) yield break;   // Offer clears up when answered
            Finish();
        }

        private IEnumerator Body(Action<int> done)
        {
            Snapshot();
            // The kitchens play as the game ships them: no other mod's skills, rules or screens.
            OtherMods.Pause();
            target = FrameMeter.Target(Screen.currentResolution.refreshRate);
            int top = Mathf.Max(0, QualitySettings.names.Length - 1);
            ladder = Ladder.Build(top);
            firstSearchTests = new Search(ladder).MaxLeft;
            Presets.Quietly(delegate { Settings.Enabled.Value = true; Settings.Preset.Value = QualityPreset.Custom; });
            started = Time.realtimeSinceStartup;
            overlay = BenchOverlay.Create(font, Progress);
            Plugin.Log.LogInfo("Graphics Plus benchmark: " + ladder.Count + " steps, target " + target + " fps.");

            int answer = -1;
            for (int k = 0; k < Kitchens.Length && !cancelled; k++)
            {
                kitchenNow = k;
                searching = null;
                overlay.Kitchen = Lang.F("Kitchen {0}/{1}", "Bếp {0}/{1}", k + 1, Kitchens.Length);
                overlay.Status = Lang.T("Loading…", "Đang tải…");
                bool loaded = false;
                IEnumerator load = LoadKitchen(Kitchens[k], delegate { loaded = true; });
                while (load.MoveNext()) yield return load.Current;
                if (!loaded) { Plugin.Log.LogWarning("Graphics Plus benchmark: " + Kitchens[k] + " did not start."); if (k == 0) yield break; continue; }

                Search search = k == 0 ? new Search(ladder) : Search.Continue(ladder, answer);
                searching = search;
                for (int s = search.Next(); s >= 0 && !cancelled; s = search.Next())
                {
                    FrameMeter.Result result = new FrameMeter.Result();
                    IEnumerator test = Test(ladder[s], delegate(FrameMeter.Result r) { result = r; });
                    while (test.MoveNext()) yield return test.Current;
                    if (cancelled) break;
                    string own = OwnTime.Summary();
                    if (FrameMeter.Borderline(result, target))
                    {
                        FrameMeter.Result again = new FrameMeter.Result();
                        test = Test(ladder[s], delegate(FrameMeter.Result r) { again = r; });
                        while (test.MoveNext()) yield return test.Current;
                        result = FrameMeter.Average(result, again);
                        own += "; again " + OwnTime.Summary();
                    }
                    bool passed = FrameMeter.Passes(result, target);
                    string line = Kitchens[k] + " step " + s + " (" + ladder[s].Label + "): " + result.AverageFps.ToString("0.0") + " fps, p95 " + result.P95FrameMs.ToString("0.0") + " ms → " + (passed ? "pass" : "fail")
                        + " [" + own + "]";
                    report.Add(line);
                    Plugin.Log.LogInfo("Graphics Plus benchmark: " + line);
                    measured[k][s] = result.AverageFps;
                    search.Report(passed);
                }
                if (cancelled) yield break;
                answer = search.Answer;
                if (index != null)
                    Plugin.Log.LogInfo("Graphics Plus benchmark: " + Kitchens[k] + " routes worked out during play " + index.Map.LateRoutes
                        + ", items found by station " + index.ByStation + " / board " + index.ByBoard + " / place " + index.ByPlace
                        + ", served " + overlay.Served + ", nudges " + Nudges());
                StopPlaying();
            }
            if (!cancelled && answer >= 0) done(answer);
        }

        private int Nudges()
        {
            int n = 0;
            foreach (ChefBrain b in brains) n += b.Nudges;
            return n;
        }

        // ---- progress --------------------------------------------------------------------------------

        private float started;
        private float loadSeconds = 15f;      // a kitchen's load and warm-up; the first one is timed
        private float pieceEnds;              // when the load, test or return going on now should end
        private float testEnds;               // the test going on now, or 0
        private bool returning;
        private int kitchenNow;
        private Search searching;
        private int firstSearchTests;
        private float shownProgress;

        /// <summary>How far the run is, 0 to 1: time so far over time so far plus an estimate of
        /// what is left (the most tests the search may still need, a kitchen load, the way back).
        /// Never goes back: when the search ends early the bar jumps ahead instead.</summary>
        private float Progress()
        {
            float now = Time.realtimeSinceStartup;
            float test = Settle + Measure;
            float piece = Mathf.Max(0.25f, (testEnds > 0f ? testEnds : pieceEnds) - now);
            float after = loadSeconds;                       // the way back to the menu
            if (!returning)
            {
                bool testing = testEnds > 0f;
                int tests = searching != null ? searching.MaxLeft - (testing ? 1 : 0)
                          : kitchenNow == 0 ? firstSearchTests : 1;
                after += Mathf.Max(0, tests) * test;
                if (kitchenNow == 0) after += loadSeconds + test;   // the second kitchen
            }
            float elapsed = now - started;
            float p = elapsed / Mathf.Max(0.001f, elapsed + piece + after);
            if (p > shownProgress) shownProgress = Mathf.Min(0.99f, p);
            return shownProgress;
        }

        /// <summary>Loads a kitchen the way a lobby does and waits until the chefs can move, then
        /// holds the round timer, lights the fire and hands the chefs to their scripts.</summary>
        private IEnumerator LoadKitchen(string scene, Action started)
        {
            StopPlaying();
            float loadStart = Time.realtimeSinceStartup;
            pieceEnds = loadStart + loadSeconds;
            ServerGameSetup.Mode = GameMode.Party;
            LoadLevel(scene, GameState.LoadKitchen, GameState.RunKitchen);
            float until = Time.realtimeSinceStartup + LoadTimeout;
            // Stopped meanwhile: the load already sent still lands, so wait for the kitchen before
            // going back, or the player would be left in it (or two loads would overlap).
            while (Time.realtimeSinceStartup < until)
            {
                HideRejoin(true);
                bool landed = SceneManager.GetActiveScene().name == scene
                    && UnityEngine.Object.FindObjectsOfType<PlayerControls>().Length > 0;
                if (landed && (cancelled || InRound())) break;
                yield return null;
            }
            if (cancelled || Time.realtimeSinceStartup >= until) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Stage();
            started();
            // A few seconds of play before the first test, so the kitchen is busy.
            float warm = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < warm && !cancelled) { Play(false); yield return null; }
            if (kitchenNow == 0) loadSeconds = Time.realtimeSinceStartup - loadStart;
        }

        /// <summary>The round is running: the local player is in the level (after the intro's
        /// Ready… Go!) and the kitchen isn't paused.</summary>
        private static bool InRound()
        {
            if (TimeManager.IsPaused(TimeManager.PauseLayer.Main)) return false;
            var users = Team17.Online.ClientUserSystem.m_Users;
            if (users == null) return false;
            for (int i = 0; i < users.Count; i++)
            {
                var user = users._items[i];
                if (user != null && user.IsLocal && user.GameState == GameState.InLevel) return true;
            }
            return false;
        }

        private void Stage()
        {
            var kitchen = UnityEngine.Object.FindObjectOfType<ServerKitchenFlowControllerBase>();
            var timer = kitchen != null ? kitchen.RoundTimer as ServerRoundTimer : null;
            if (timer != null) timerHold = timer.Suppressor.AddSuppressor(this);
            // The clock on screen runs on its own; held too, so it shows the round standing still.
            var clientKitchen = UnityEngine.Object.FindObjectOfType<ClientKitchenFlowControllerBase>();
            IClientRoundTimer clock = clientKitchen != null ? clientKitchen.RoundTimer : null;
            if (clock != null && clock.Suppressor != null) clockHold = clock.Suppressor.AddSuppressor(this);

            PlayerControls[] chefs = UnityEngine.Object.FindObjectsOfType<PlayerControls>();
            var ignore = new List<Collider>();
            foreach (PlayerControls chef in chefs) ignore.AddRange(chef.GetComponentsInChildren<Collider>());
            Bounds area = new Bounds(chefs[0].transform.position, Vector3.one);
            foreach (ServerAttachStation s in UnityEngine.Object.FindObjectsOfType<ServerAttachStation>()) area.Encapsulate(s.transform.position);
            area.Expand(new Vector3(3f, 0f, 3f));
            var map = new KitchenMap(area, chefs[0].transform.position.y, ignore);

            var crates = new List<ServerPickupItemSpawner>(UnityEngine.Object.FindObjectsOfType<ServerPickupItemSpawner>());
            // Everything the chefs look at, and every route they walk, gathered now: nothing
            // searches the scene while frames are measured.
            index = new KitchenIndex(map, crates.ConvertAll(c => (Component)c));
            var boards = new List<ServerAttachStation>();
            foreach (Workstation w in UnityEngine.Object.FindObjectsOfType<Workstation>())
            {
                ServerAttachStation s = w.GetComponent<ServerAttachStation>();
                if (s != null) boards.Add(s);
            }
            for (int i = 0; i < chefs.Length && crates.Count > 0 && boards.Count > 0; i++)
            {
                ServerPickupItemSpawner crate = crates[i % crates.Count];
                ServerAttachStation board = NearestTo(boards, crate.transform.position);
                boards.Remove(board);
                brains.Add(new ChefBrain(chefs[i], index, crate, board));
                if (boards.Count == 0) break;
            }

            // A fire kept burning on the plain counter farthest from where the chefs work, and every hob on.
            var busy = new List<Vector3>();
            foreach (ChefBrain b in brains) { busy.Add(b.Chef.transform.position); busy.Add(b.Board.transform.position); busy.Add(b.Crate.transform.position); }
            foreach (ServerPlateStation hatch in UnityEngine.Object.FindObjectsOfType<ServerPlateStation>()) busy.Add(hatch.transform.position);
            ServerFlammable far = null;
            float farthest = -1f;
            foreach (ServerFlammable f in index.Flammables)
            {
                if (!KitchenIndex.PlainCounter(f.GetComponent<ServerAttachStation>())) continue;
                float d = float.MaxValue;
                foreach (Vector3 p in busy) d = Mathf.Min(d, (f.transform.position - p).sqrMagnitude);
                if (d > farthest) { farthest = d; far = f; }
            }
            fire = far;
            flammables = index.Flammables;
            foreach (CookingStation hob in UnityEngine.Object.FindObjectsOfType<CookingStation>())
                try { hob.SetCookerOn(true); } catch (Exception) { }
            RejoinPrompts(true);
            OtherMods.SwitchOff();   // anything another mod brought up with the kitchen
            OwnTime.Precompile(typeof(ChefBrain), typeof(KitchenIndex), typeof(KitchenMap), typeof(ScriptedPad),
                typeof(BenchOverlay), typeof(OwnTime), typeof(FrameMeter), typeof(Search), typeof(BenchmarkRun),
                // and the game's own code the chefs and the fire call directly
                typeof(ServerFlammable), typeof(ServerAttachStation), typeof(ServerPlayerAttachmentCarrier), typeof(ServerWorkableItem),
                typeof(ServerIngredientContainer), typeof(ServerPlate), typeof(ServerWorkstation), typeof(PlayerControls));
            Plugin.Log.LogInfo("Graphics Plus benchmark: " + SceneManager.GetActiveScene().name + ", " + brains.Count + " chefs scripted, map "
                + map.OpenCells + " open cells, " + map.Routes + " routes, " + index.Stations.Length + " stations, fire "
                + (fire != null ? fire.name : "none") + ", timer held " + (timerHold != null));
        }

        private KitchenIndex index;

        private static ServerAttachStation NearestTo(List<ServerAttachStation> list, Vector3 p)
        {
            ServerAttachStation best = list[0];
            foreach (ServerAttachStation s in list)
                if ((s.transform.position - p).sqrMagnitude < (best.transform.position - p).sqrMagnitude) best = s;
            return best;
        }

        private float fireCheck;
        private ServerFlammable[] flammables = new ServerFlammable[0];

        /// <summary>One frame of the demo: the chefs play, the fire keeps burning. While a test is
        /// measured (<paramref name="measuring"/>) nothing here searches the scene, and its time is
        /// counted (<see cref="OwnTime"/>).</summary>
        private void Play(bool measuring)
        {
            long mark = OwnTime.Start();
            HideRejoin(!measuring);
            for (int i = 0; i < brains.Count; i++)
                if (brains[i].Chef != null) brains[i].Tick(Time.deltaTime);
            if (overlay != null && brains.Count > 0)
            {
                int served = 0;
                for (int i = 0; i < brains.Count; i++) served += brains[i].Served;
                overlay.Served = served;
            }
            OwnTime.Stop(mark, OwnTime.Play);
            // The fire is timed apart: lighting it or putting a spread fire out is the game's own
            // fire code, started by the benchmark.
            mark = OwnTime.Start();
            if (fire != null && Time.realtimeSinceStartup > fireCheck)
            {
                fireCheck = Time.realtimeSinceStartup + 0.25f;
                if (!fire.OnFire()) try { fire.Ignite(); } catch (Exception) { }
                // Fire spreads to its neighbours; only the one fire stays, so every test faces the same load.
                for (int i = 0; i < flammables.Length; i++)
                {
                    ServerFlammable other = flammables[i];
                    if (other != null && other != fire && other.OnFire()) try { other.Extinguish(); } catch (Exception) { }
                }
            }
            OwnTime.Stop(mark, OwnTime.Fire);
        }

        private readonly FrameMeter meter = new FrameMeter();

        private IEnumerator Test(BenchStep step, Action<FrameMeter.Result> measured)
        {
            Apply(step);
            overlay.Status = Lang.F("Testing: {0}", "Đang thử: {0}", step.Label);
            testEnds = Time.realtimeSinceStartup + Settle + Measure;
            float settle = Time.realtimeSinceStartup + Settle;
            // Settling frames aren't measured: any looking around (the rejoin prompt) happens here.
            while (Time.realtimeSinceStartup < settle && !cancelled) { Play(false); yield return null; }
            meter.Begin();
            OwnTime.Begin();
            float end = Time.realtimeSinceStartup + Measure;
            while (Time.realtimeSinceStartup < end && !cancelled)
            {
                Play(true);
                yield return null;
                meter.Add(Time.unscaledDeltaTime);
                overlay.Fps = 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            }
            OwnTime.End();
            testEnds = 0f;
            measured(meter.Measure());
        }

        private static void Apply(BenchStep step)
        {
            ConfigEntryBase[] covered = Presets.Covered;
            Presets.Quietly(delegate
            {
                for (int i = 0; i < covered.Length; i++)
                    if (!Equals(covered[i].BoxedValue, step.Values[i])) covered[i].BoxedValue = step.Values[i];
                Settings.Preset.Value = QualityPreset.Custom;
            });
            SetLevel(step.GameLevel);
        }

        /// <summary>The game's quality level without its V-Sync: SetQualityLevel applies the level's
        /// own V-Sync, so the player's is put back (the game's own Quality option does the same).</summary>
        private static void SetLevel(int level)
        {
            if (QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
            if (savedVSync >= 0 && QualitySettings.vSyncCount != savedVSync) QualitySettings.vSyncCount = savedVSync;
        }

        private void StopPlaying()
        {
            foreach (ChefBrain brain in brains) try { brain.Release(); } catch (Exception) { }
            brains.Clear();
            if (timerHold != null) { timerHold.Release(); timerHold = null; }
            if (clockHold != null) { clockHold.Release(); clockHold = null; }
            fire = null;
        }

        private void Release() { StopPlaying(); }

        /// <summary>With one player engaged, the second chef's empty slot asks someone to join; the
        /// prompt holds the level, so it stays hidden during the demo. The prompts are looked for
        /// (a scan of every object) only when <paramref name="mayLook"/>: never in a measured frame.</summary>
        private static void HideRejoin(bool mayLook)
        {
            List<GameObject> prompts = mayLook ? RejoinPrompts(false) : rejoins;
            for (int i = 0; i < prompts.Count; i++)
            {
                GameObject g = prompts[i];
                if (g != null && g.activeSelf) g.SetActive(false);
            }
        }

        private static float rejoinScan;
        private static readonly List<GameObject> rejoins = new List<GameObject>();

        private static List<GameObject> RejoinPrompts(bool now)
        {
            if (now || Time.realtimeSinceStartup > rejoinScan)
            {
                rejoinScan = Time.realtimeSinceStartup + 2f;
                rejoins.Clear();
                foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
                    if (g.name == "RejoinUI" && g.scene.name != null) rejoins.Add(g);
            }
            return rejoins;
        }

        private void Update()
        {
            if (cancelled) return;
            long mark = OwnTime.Start();
            try
            {
                // Looking the button up costs more than the rest of the benchmark's frame together:
                // done between measurements only, and the button kept.
                if (backButton == null || (!OwnTime.Measuring && Time.realtimeSinceStartup > backLookup))
                {
                    backButton = PlayerInputLookup.GetUIButton(PlayerInputLookup.LogicalButtonID.UICancel);
                    backLookup = Time.realtimeSinceStartup + 1f;
                }
                if ((backButton != null && backButton.JustPressed()) || Input.GetKeyDown(KeyCode.Escape)) Cancel();
            }
            catch (Exception) { }
            OwnTime.Stop(mark, OwnTime.Back);
        }

        private ILogicalButton backButton;
        private float backLookup;

        /// <summary>However the run ends, the other mods come back.</summary>
        private void OnDestroy()
        {
            OtherMods.Resume();
            if (running == this) running = null;
        }

        /// <summary>Stops the run; everything goes back.</summary>
        internal static void Cancel()
        {
            if (running == null || running.cancelled) return;
            running.cancelled = true;
            if (running.overlay != null) running.overlay.Status = Lang.T("Stopping…", "Đang dừng…");
            Plugin.Log.LogInfo("Graphics Plus benchmark: stopped by the player.");
        }

        /// <summary>The pause button during the run stops it instead of pausing.</summary>
        internal static bool BeforePause()
        {
            if (!Active) return true;
            Cancel();
            return false;
        }

        // ---- the result ------------------------------------------------------------------------------

        private void Offer(int answer)
        {
            BenchStep step = ladder[answer];
            string name = step.Milestone >= 0 ? Ladder.PresetName(step.Milestone) : Lang.T("Custom", "Tùy chỉnh");
            var lowered = new List<string>();
            if (step.Milestone < 0)
            {
                // What differs from the preset just above: each setting lowered past it, at its new value.
                int above = answer;
                while (above > 0 && ladder[above].Milestone < 0) above--;
                var seen = new List<ConfigEntryBase>();
                for (int i = answer; i > above; i--)
                {
                    ConfigEntryBase changed = ladder[i].Changed;
                    if (changed == null || seen.Contains(changed)) continue;
                    seen.Add(changed);
                    lowered.Insert(0, ladder[i].Label);
                }
            }
            // A step the second kitchen stepped down to wasn't tested in the first.
            string first = Fps(0, answer), second = Fps(1, answer);
            string fps = first != null && second != null
                ? Lang.F("{0} fps and {1} fps in the two kitchens.", "{0} fps và {1} fps ở hai bếp.", first, second)
                : second != null ? Lang.F("{0} fps in the second kitchen.", "{0} fps ở bếp thứ hai.", second)
                : first != null ? Lang.F("{0} fps in the first kitchen.", "{0} fps ở bếp thứ nhất.", first)
                : "";
            string message = Lang.F("Recommended: {0}.", "Nên dùng: {0}.", name) + (fps != "" ? Punctuation.Space + fps : "");
            // The game's dialog shrinks long text: the first few changes, then a count.
            if (lowered.Count > 0)
            {
                const int Listed = 4;
                string list = string.Join(Punctuation.Comma, lowered.GetRange(0, Math.Min(Listed, lowered.Count)).ToArray());
                if (lowered.Count > Listed) list = Lang.F("{0} and {1} more", "{0} và {1} mục khác", list, lowered.Count - Listed);
                message += "\n" + Lang.F("Lowered: {0}", "Đã hạ: {0}", list);
            }
            Plugin.Log.LogInfo("Graphics Plus benchmark result: step " + answer + " (" + name + "). " + string.Join(" | ", report.ToArray()));
            Restore();   // the player's settings stay until they choose Apply
            bool shown = Dialogs.Ask(Lang.T("Benchmark result", "Kết quả đo"), message,
                Lang.T("Apply", "Áp dụng"), "", Lang.T("Keep my settings", "Giữ cài đặt cũ"),
                delegate { Use(step); Finish(); },
                null,
                delegate { Finish(); });
            if (!shown) Finish();
        }

        /// <summary>What step <paramref name="step"/> measured in kitchen <paramref name="k"/>, or null
        /// when it wasn't tested there.</summary>
        private string Fps(int k, int step)
        {
            float value;
            return measured[k].TryGetValue(step, out value) ? value.ToString("0") : null;
        }

        /// <summary>Apply: a preset when the result is one, Custom otherwise (look-only settings
        /// keep the player's own values).</summary>
        private void Use(BenchStep step)
        {
            if (step.Milestone >= 0)
            {
                int levels = Math.Max(1, QualitySettings.names.Length);
                SetGameQuality(Math.Min(step.Milestone, levels - 1));
                Presets.Quietly(delegate
                {
                    Settings.Enabled.Value = true;
                    Settings.Preset.Value = step.Milestone >= Presets.HighestRow ? QualityPreset.Highest : QualityPreset.FollowGame;
                });
                Presets.Apply();
            }
            else
            {
                SetGameQuality(step.GameLevel);
                ConfigEntryBase[] covered = Presets.Covered;
                Presets.Quietly(delegate
                {
                    Settings.Enabled.Value = true;
                    Settings.Preset.Value = QualityPreset.Custom;
                    for (int i = 0; i < covered.Length; i++)
                        if (Ladder.Tuned(covered[i]) && !Equals(covered[i].BoxedValue, step.Values[i])) covered[i].BoxedValue = step.Values[i];
                });
            }
            MenuRows.SyncAll();
            Plugin.Log.LogInfo("Graphics Plus benchmark: applied " + (step.Milestone >= 0 ? "preset " + step.Milestone : "Custom") + ", game Quality " + QualitySettings.GetQualityLevel() + ".");
        }

        /// <summary>Sets and saves the game's own Quality option, as Game Settings' Save does.</summary>
        private static void SetGameQuality(int level)
        {
            MetaGameProgress progress = GameUtils.GetMetaGameProgress();
            OptionsData options = progress != null ? progress.AccessOptionsData : null;
            var quality = options != null ? options.GetOption((OptionsData.OptionType)Enum.Parse(typeof(OptionsData.OptionType), "Quality")) as INameListOption : null;
            if (quality == null) { QualitySettings.SetQualityLevel(level, true); return; }
            quality.SetOption(level);
            options.AddToSave();
            try { GameUtils.RequireManager<SaveManager>().SaveMetaProgress(); }
            catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus (benchmark save): " + error.Message); }
        }

        private void Finish()
        {
            OtherMods.Resume();
            savedVSync = -1;
            DeleteRestoreFile();
            running = null;
            Destroy(gameObject);
        }

        // ---- snapshot and recovery -------------------------------------------------------------------

        private static string RestorePath { get { return Path.Combine(Paths.ConfigPath, "graphicsplus-benchmark.restore"); } }

        private static List<ConfigEntryBase> Saved()
        {
            var entries = new List<ConfigEntryBase>();
            foreach (MenuChoice row in MenuChoice.All) entries.Add(row.Entry);
            entries.Add(Settings.Preset);
            return entries;
        }

        private void Snapshot()
        {
            List<ConfigEntryBase> entries = Saved();
            snapshot = new string[entries.Count];
            var file = new StringBuilder();
            savedLevel = QualitySettings.GetQualityLevel();
            savedVSync = QualitySettings.vSyncCount;
            file.Append("level=").Append(savedLevel).Append('\n');
            file.Append("vsync=").Append(savedVSync).Append('\n');
            for (int i = 0; i < entries.Count; i++)
            {
                snapshot[i] = entries[i].GetSerializedValue();
                file.Append(entries[i].Definition.Section).Append('|').Append(entries[i].Definition.Key).Append('=').Append(snapshot[i]).Append('\n');
            }
            try { File.WriteAllText(RestorePath, file.ToString()); }
            catch (Exception error) { Plugin.Log.LogWarning("Graphics Plus (benchmark): no recovery file: " + error.Message); }
        }

        private void Restore()
        {
            if (snapshot == null) return;
            List<ConfigEntryBase> entries = Saved();
            Presets.Quietly(delegate
            {
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].GetSerializedValue() != snapshot[i]) entries[i].SetSerializedValue(snapshot[i]);
            });
            SetLevel(savedLevel);
            MenuRows.SyncAll();
        }

        private static void DeleteRestoreFile()
        {
            try { if (File.Exists(RestorePath)) File.Delete(RestorePath); }
            catch (Exception) { }
        }

        /// <summary>At start: a recovery file means the game closed mid-run; put the settings back.</summary>
        internal static void RecoverIfNeeded(ConfigFile config)
        {
            if (!File.Exists(RestorePath)) return;
            try
            {
                int level = -1, vsync = -1;
                var byKey = new Dictionary<string, string>();
                foreach (string line in File.ReadAllLines(RestorePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq), value = line.Substring(eq + 1);
                    if (key == "level") int.TryParse(value, out level);
                    else if (key == "vsync") int.TryParse(value, out vsync);
                    else byKey[key] = value;
                }
                // Quietly, and Quality last: putting a setting back must not count as a change by
                // hand (which would turn Quality to Custom).
                Presets.Quietly(delegate
                {
                    string quality = null;
                    foreach (ConfigDefinition d in config.Keys)
                    {
                        string value;
                        if (!byKey.TryGetValue(d.Section + "|" + d.Key, out value)) continue;
                        if (config[d] == Settings.Preset) { quality = value; continue; }
                        if (config[d].GetSerializedValue() != value) config[d].SetSerializedValue(value);
                    }
                    if (quality != null && Settings.Preset.GetSerializedValue() != quality) Settings.Preset.SetSerializedValue(quality);
                });
                if (level >= 0 && level < QualitySettings.names.Length) QualitySettings.SetQualityLevel(level, true);
                if (vsync >= 0) QualitySettings.vSyncCount = vsync;
                Plugin.Log.LogInfo("Graphics Plus: the benchmark was interrupted last time; your settings are put back.");
            }
            catch (Exception error) { Plugin.Log.LogError("Graphics Plus (benchmark recovery): " + error); }
            DeleteRestoreFile();
        }

        /// <summary>ChefSkills' skill-select screen (if installed) waits at the start of every
        /// level for players to pick; during the benchmark the level starts with the game's own
        /// intro instead. <see cref="OtherMods"/> already takes ChefSkills off for the run; this
        /// stays in case its patches could not be lifted.</summary>
        private static bool BeforeSkillScreen(IEnumerator original, ref IEnumerator __result)
        {
            if (!Active) return true;
            __result = original;
            return false;
        }

        internal static void Patch(Harmony harmony)
        {
            Type skills = AccessTools.TypeByName("ChefSkills.SkillSelectScreen");
            System.Reflection.MethodInfo wrap = skills != null ? AccessTools.Method(skills, "Wrap") : null;
            if (wrap != null)
                harmony.Patch(wrap, prefix: new HarmonyMethod(typeof(BenchmarkRun), "BeforeSkillScreen"));
            harmony.Patch(AccessTools.Method(typeof(T17InGameFlow), "OpenPauseMenu"),
                prefix: new HarmonyMethod(typeof(BenchmarkRun), "BeforePause"));
        }
    }
}
