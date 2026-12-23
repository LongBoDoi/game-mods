using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CS.GUI;
using HarmonyLib;
using Ionic.Zip;
using Newtonsoft.Json;
using UnityEngine;
using WIUtils;

namespace RelayCoop
{
    // Join-in-progress: the host packs its kitchen into an in-memory .cssave (the game's own save format),
    // the client writes it under Saves\Coop (a subfolder the game's save list never shows) and loads it with
    // the game's own LoadGame. Also tracks when the host's kitchen can be shared, and sends a client back
    // to the main menu when the host's kitchen is gone, so nobody keeps playing a copy of the host's save.
    public class Snapshot : Module
    {
        // This machine is playing a kitchen that came from a host snapshot (saving stays off until the menu).
        public static bool InCoopWorld { get; private set; }
        // Why the host's current kitchen can't be shared, or null when it can. For the co-op menu.
        public static string RefuseReason { get; private set; }

        private const float LoadTimeout = 120f;
        private const float ShareDelay = 1f;   // let a freshly started career finish its next-frame setup

        private static readonly MethodInfo getSave =
            AccessTools.Method(typeof(SaveLoadManager), "GetSave")?.MakeGenericMethod(typeof(CookingSave));

        private static GameManager hookedGm;
        private static bool loadInFlight;
        private static float loadStartedAt;
        private static int loadingEpoch = -1;
        private static byte[] deferredLoad;
        private static string loadPath;
        private static bool menuPending, menuInFlight;
        private static float menuAt;
        private static float shareableSince = -1f;
        private static byte[] cachedSnap;
        private static int cachedFrame = -1;

        public override void Init()
        {
            Session.HostCanShareWorld = CanShare;
            Session.CaptureWorld = Capture;
            Session.LoadWorld = Load;
            Session.Ended += OnEnded;
            Session.HostLeftKitchen += OnHostLeftKitchen;
        }

        public override void Update()
        {
            var gm = Singleton<GameManager>.Me;
            if (gm != null && gm != hookedGm)
            {
                hookedGm = gm;
                gm.OnLoadSceneComplete += () => Guard.Run("Snapshot.SceneShown", OnSceneShown);
            }
            float now = Time.realtimeSinceStartup;

            if (Session.IsHost) PollHost(now);
            else shareableSince = -1f;

            if (loadInFlight)
            {
                if (now - loadStartedAt > LoadTimeout) LoadFailed("it took more than two minutes");
                // LoadGame bounces to the menu when the kitchen or its DLC isn't in this copy of the game.
                else if (gm != null && gm.GameState == GameState.Menu && !menuInFlight)
                    LoadFailed("this copy of the game doesn't have the host's kitchen (missing DLC?)");
            }

            if (menuPending && !loadInFlight && now >= menuAt) GoToMenu();
        }

        public override void OnGUI() => CoopToast.Draw();

        // ------------------------------------------------------------------ host

        private static void PollHost(float now)
        {
            bool can = CanShare();
            if (!can)
            {
                shareableSince = -1f;
                if (Session.WorldReady) Session.HostWorldChanged();
                return;
            }
            if (Session.WorldReady) return;
            if (shareableSince < 0f) shareableSince = now;
            else if (now - shareableSince >= ShareDelay) { shareableSince = -1f; Session.HostWorldChanged(); }
        }

        private static bool CanShare()
        {
            string why = WhyNotShareable();
            if (why != RefuseReason)
            {
                RefuseReason = why;
                if (Session.IsHost && why != null) Log.Info($"This kitchen can't be shared: {why}");
            }
            return why == null;
        }

        private static string WhyNotShareable()
        {
            var gm = Singleton<GameManager>.Me;
            if (gm == null || !GameManager.DuringGame || Player.Me == null) return "not in a kitchen";
            var state = gm.GameState;
            if (state != GameState.Career && state != GameState.Sandbox)
                return $"{state} mode isn't supported in co-op yet (Career and Sandbox only)";
            if (Game.CurrentClassicGameService == null) return "not in a classic kitchen";
            if (gm.KitchenID != "BaseKitchen" && gm.KitchenID != "SkyscraperKitchen")
                return $"the {gm.KitchenID} kitchen isn't supported in co-op yet";
            if (FirstPlayTutorial.Active || CS.CookingSchool.CookSchoolManager.Active) return "finish or skip the tutorial first";
            if (state == GameState.Career && Game.CurrentClassicGameService.StandardTime?.IsRecipeTimeConstrained == null)
                return "pick the time limit setting first";
            if (!Session.WorldReady && Seasonal.Decorating) return "the kitchen decoration is still changing";
            return null;
        }

        private static byte[] Capture()
        {
            // HostWorldChanged captures once per client in the same frame; they all get the same bytes.
            if (cachedSnap != null && cachedFrame == Time.frameCount) return cachedSnap;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (getSave == null) throw new MissingMethodException("SaveLoadManager.GetSave not found");
            if (!(Game.SaveLoadManager is SaveLoadManager slm)) throw new InvalidOperationException("unexpected save manager");
            var save = (CookingSave)getSave.Invoke(slm, new object[] { false });
            ReleaseHeld(save);

            // Same layout as SaveLoadManager.WriteSavePackContainerMD5, but into memory and without the
            // unchecked MD5, the screenshot and the save sheet.
            string json = JsonConvert.SerializeObject(save, Formatting.None, SaveUtility.JsonSerializerSettings);
            byte[] bytes;
            using (var zip = new ZipFile())
            {
                zip.ParallelDeflateThreshold = -1L;
                zip.AddEntry("JSON", json);
                foreach (var pack in save.ToSave)
                    if (pack != null && pack.BinaryData(out int id, out byte[] data)) zip.AddEntry(id.ToString(), data);
                using var ms = new MemoryStream();
                zip.Save(ms);
                bytes = ms.ToArray();
            }
            Log.Info($"Snapshot: {bytes.Length / 1024} KB, {save.ToSave.Count} packs, {sw.ElapsedMilliseconds} ms");
            cachedSnap = bytes;
            cachedFrame = Time.frameCount;
            return bytes;
        }

        // What the host holds would otherwise land in the joining player's own hand.
        private static void ReleaseHeld(CookingSave save)
        {
            var p = Player.Me;
            if (p == null) return;
            var held = new HashSet<int>();
            foreach (var sp in p.GetComponentsInChildren<SpawnPoint>(true))
                if (sp != null && sp.spawn != null) held.Add(sp.spawn.GlobalId);
            if (p.ActiveMovable != null) held.Add(p.ActiveMovable.GlobalId);
            if (held.Count == 0) return;
            foreach (var pack in save.ToSave)
                if (pack is MovableSave m && held.Contains(m.movableId)) m.spawnPointId = -1;
        }

        // ------------------------------------------------------------------ client

        private static void Load(byte[] bytes)
        {
            if (loadInFlight || menuInFlight)
            {
                Log.Info("A newer snapshot arrived while a load is running; it loads next");
                deferredLoad = bytes;
                return;
            }
            // Another player's window on this PC has nothing of its own to keep: it always goes to Player 1's kitchen.
            if (GameManager.DuringGame && !InCoopWorld && !LocalCoop.IsGuest)
            {
                // Loading would throw away the player's unsaved own game; holding it would make the host queue for us forever.
                CoopToast.Show("The host opened a kitchen while you were playing your own game, so you left the co-op session. Save, then join again.", 10f);
                Session.Leave("the host opened a kitchen while you were playing your own game");
                return;
            }
            StartLoad(bytes);
        }

        private static void StartLoad(byte[] bytes)
        {
            string dir = Path.Combine(Game.Saves.SavePath, "Coop");
            Directory.CreateDirectory(dir);
            loadPath = Path.Combine(dir, "host");
            File.WriteAllBytes(loadPath + Game.SaveLoadManager.SaveFileExtension, bytes);

            loadInFlight = true;
            InCoopWorld = true;
            menuPending = false;
            loadStartedAt = Time.realtimeSinceStartup;
            loadingEpoch = Session.Epoch;
            GameFlow.SetPaused(false);
            if (GameManager.DuringGame) GUIGenericWindow.CloseAllWindows();
            Log.Info($"Loading the host's kitchen (epoch {loadingEpoch})");
            try { Singleton<GameManager>.Me.LoadGame(loadPath, false); }
            catch { loadInFlight = false; throw; }
        }

        // GameManager.OnLoadSceneComplete: the last thing ShowKitchenScene does, after the save is applied.
        private static void OnSceneShown()
        {
            if (!loadInFlight) return;
            loadInFlight = false;
            Game.SaveLoadManager.DisableSaving();
            if (deferredLoad != null && Session.IsClient)
            {
                var next = deferredLoad; deferredLoad = null;
                StartLoad(next);
                return;
            }
            TryDeleteLoadFile();
            // A stale epoch means the host left meanwhile: OnHostLeftKitchen already scheduled the menu.
            if (!Session.IsClient || Session.Epoch != loadingEpoch) return;
            Session.ClientWorldLoaded();
        }

        private static void LoadFailed(string why)
        {
            loadInFlight = false;
            deferredLoad = null;
            TryDeleteLoadFile();
            if (Session.IsClient) Session.ClientWorldFailed(why);
        }

        private static void TryDeleteLoadFile()
        {
            try { if (loadPath != null) File.Delete(loadPath + Game.SaveLoadManager.SaveFileExtension); }
            catch (Exception e) { Log.Debug($"Could not delete the snapshot file: {e.Message}"); }
        }

        private static void OnHostLeftKitchen()
        {
            deferredLoad = null;   // older epoch than the WorldLeft
            // While a load runs, GoToMenu waits for it; a newer snapshot loading next cancels the menu.
            if (InCoopWorld) ScheduleMenu("The host left the kitchen. Back to the main menu; you rejoin when the host opens one.");
        }

        private static void OnEnded(string reason)
        {
            deferredLoad = null;
            if (!InCoopWorld) return;
            ScheduleMenu($"Co-op ended: {reason}. Back to the main menu.");
        }

        private static void ScheduleMenu(string message)
        {
            CoopToast.Show(message, 7f);
            menuPending = true;
            menuAt = Time.realtimeSinceStartup + 3f;
        }

        private static void GoToMenu()
        {
            menuPending = false;
            var gm = Singleton<GameManager>.Me;
            if (gm == null || gm.GameState == GameState.Menu) { InCoopWorld = false; return; }
            Log.Info("Leaving the host's kitchen for the main menu");
            menuInFlight = true;
            GameFlow.SetPaused(false);
            GUIGenericWindow.CloseAllWindows();
            gm.OpenMainMenu(() =>
            {
                menuInFlight = false;
                if (deferredLoad != null && Session.IsClient)
                {
                    var next = deferredLoad; deferredLoad = null;
                    Guard.Run("Snapshot.DeferredLoad", () => StartLoad(next));
                }
            });
        }

        // Moves the local player a step sideways so joining players don't stand inside the host or each other.
        public static void OffsetLocalPlayer()
        {
            var p = Player.Me;
            int s = Session.LocalSlot;
            if (p == null || s <= 0) return;
            var t = p.transform;
            float dist = (s + 1) / 2;
            var right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            var dirs = s % 2 == 1 ? new[] { right, -right, -fwd, fwd } : new[] { -right, right, -fwd, fwd };
            var origin = t.position + Vector3.up;
            foreach (var d in dirs)
            {
                if (Physics.Raycast(origin, d, dist + 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                t.position += d * dist;
                Physics.SyncTransforms();
                return;
            }
        }

        internal static void OnKitchenCleared()
        {
            // ClearAndHideKitchenScene runs at the start of every load and on the way to the menu.
            bool leftByHand = Session.IsClient && Session.WorldReady && InCoopWorld && !loadInFlight && !menuInFlight;
            if (!loadInFlight) { InCoopWorld = false; menuPending = false; }
            if (InCoopWorld) Game.SaveLoadManager.DisableSaving();
            if (leftByHand)
            {
                // Pause menu Exit/Load: staying connected would sync the host's world into whatever loads next.
                CoopToast.Show("You left the host's kitchen, so you left the co-op session.", 7f);
                Session.Leave("you left the host's kitchen");
            }
            if (Session.IsHost && Session.WorldReady) Session.HostWorldChanged();
            cachedSnap = null;
        }

        internal static bool PlacingJoiner => loadInFlight && Session.IsClient;
    }

    // ---------------------------------------------------------------------- patches

    [HarmonyPatch]
    internal static class Snap_KitchenCleared
    {
        static MethodBase TargetMethod() => AccessTools.Method(typeof(GameManager), "ClearAndHideKitchenScene", new[] { typeof(bool) });
        static void Postfix()
        {
            try { Snapshot.OnKitchenCleared(); }
            catch (Exception e) { Guard.Report("Snap_KitchenCleared", e); }
        }
    }

    // A client must never write the host's world into its own save slots (autosave at day end, quicksave key, menus).
    [HarmonyPatch]
    internal static class Snap_NoClientSaves
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.Save), new[] { typeof(string), typeof(string) });
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.QuickSave));
        }
        static bool Prefix()
        {
            try
            {
                if (!Snapshot.InCoopWorld) return true;
                Log.Info("Saving is off while playing in someone else's kitchen");
                return false;
            }
            catch (Exception e) { Guard.Report("Snap_NoClientSaves", e); return true; }
        }
    }

    // PlayerStats.AfterLoad puts the player where the host stood; step aside.
    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.AfterLoad))]
    internal static class Snap_JoinerPose
    {
        static void Postfix()
        {
            try { if (Snapshot.PlacingJoiner) Snapshot.OffsetLocalPlayer(); }
            catch (Exception e) { Guard.Report("Snap_JoinerPose", e); }
        }
    }

    // A short, non-blocking message at the top of the screen.
    internal static class CoopToast
    {
        private static string text;
        private static float until;
        private static GUIStyle style;

        public static void Show(string message, float seconds = 6f)
        {
            text = message;
            until = Time.realtimeSinceStartup + seconds;
            Log.Info(message);
        }

        public static void Draw()
        {
            if (text == null || Time.realtimeSinceStartup > until) return;
            style ??= new GUIStyle(GUI.skin.box) { wordWrap = true, fontSize = 16, alignment = TextAnchor.MiddleCenter };
            float w = Mathf.Min(640f, Screen.width - 40f);
            GUI.Box(new Rect((Screen.width - w) / 2f, 40f, w, 64f), text, style);
        }
    }
}
