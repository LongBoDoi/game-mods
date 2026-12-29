using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

// Throwaway driver for watching ChefBots play on the Mac game: engages pad One, adds bot players, loads a
// kitchen (Party mode), logs every chef's job and the score every few seconds, takes screenshots, and quits
// when the round ends or after SECONDS. Settings come from the environment: SCENE, BOTS, SECONDS. LEVELBOTS=1:
// no lobby bots; once the round is on, one bot as SlotPicker's ADD BOT gives it (Team.AddLevelBot on a kept chef). LEVELBOTS=2:
// the same, but before the intro under the spot screen's pause, as the screen does it. LEVELBOTS=3: SlotPicker's real screen,
// driven: a bot is placed and added through it (screenshots placing.png and added.png), picked again (removing.png),
// taken out (removed.png), added again, then confirmed. LOBBYUI=2: a lobby bot added and removed with its slot's
// Remove button (lobby-bot.png, lobby-removed.png). LOBBYUI=1:
// the lobby chalkboard's empty-slot menu, a layout dump and a screenshot, then quits.
// LOCALS=split: a second player on this machine, on half the keyboard; LOCALS=pads: on a pretend gamepad. Both play SlotPicker's real
// screen and then hand their chefs to bots, by pretend presses read by the game's own input code; each check is logged as "PROBE ok" or
// "PROBE WRONG" (locals-*.png with SHOTS=1). Use a kitchen for up to four with BOTS=0; the run ends after the checks.
// To measure the bots: HUMAN=bot hands the probe's own chef to a bot too; ORDERS=<number> deals the same orders in every run
// with that number; ONLY=<dish,dish> deals just those; ROUND=<seconds> sets the round's length. Every run writes trace.tsv.
[BepInPlugin("zz.probe.chefbots", "BotProbe", "0.1.0")]
public class BotProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int s_failed, s_expired;
    private readonly Dictionary<PlayerControls, List<KeyValuePair<float, Vector3>>> trail = new Dictionary<PlayerControls, List<KeyValuePair<float, Vector3>>>();
    private readonly HashSet<PlayerControls> falling = new HashSet<PlayerControls>();

    private int mapAt;
    private float[] mapTimes = Env("MAP", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x)).ToArray();   // MAP=2,90: grid dumps at those seconds
    private Travelator[] belts;
    private readonly Dictionary<Travelator, Vector3> beltWas = new Dictionary<Travelator, Vector3>();
    private bool rayed;
    private readonly HashSet<ServerFlammable> fires = new HashSet<ServerFlammable>();

    // every fire as it starts: where, and what sat there (and how far it had cooked)
    private void Fires(float t)
    {
        var now = new HashSet<ServerFlammable>(ServerFlammable.GetAllOnFire());
        foreach (ServerFlammable f in now)
        {
            if (fires.Contains(f)) continue;
            ServerAttachStation st = f.GetComponent<ServerAttachStation>();
            GameObject item = st != null ? st.InspectItem() : null;
            ServerCookingHandler cook = item != null ? item.GetComponent<ServerCookingHandler>() : null;
            Logger.LogWarning("PROBE fire starts t=" + Mathf.RoundToInt(t) + " on " + f.name + " at " + f.transform.position.ToString("F1")
                + " holding " + (item != null ? item.name : "-") + (cook != null ? " cooked " + (cook.GetCookingProgress() / Mathf.Max(0.1f, cook.AccessCookingTime)).ToString("F2") : ""));
        }
        fires.Clear();
        fires.UnionWith(now);
    }
    private float lowest = float.MaxValue;   // the lowest chef at the start: below it by a metre is a fall

    // RAYS=x1,z1,x2,z2: every surface straight down along that line, 0.4 m apart (how floors, steps and counters are built)
    private void Rays()
    {
        float[] r = Env("RAYS", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x)).ToArray();
        if (r.Length != 4) return;
        Vector3 a = new Vector3(r[0], 0f, r[1]), b = new Vector3(r[2], 0f, r[3]);
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.4f));
        for (int i = 0; i <= n; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, (float)i / n);
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, 6f, p.z), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            Logger.LogInfo("PROBE ray " + p.x.ToString("F1") + "," + p.z.ToString("F1") + ":" + string.Join("", hits.Select(h => " " + h.point.y.ToString("F2")
                + " " + LayerMask.LayerToName(h.collider.gameObject.layer) + "/" + h.collider.name + "/n" + h.normal.y.ToString("F2")).ToArray()));
        }
    }

    // which walkways turn round or stop while the level plays
    private void BeltWatch(float t)
    {
        int changed = 0;
        string sample = "";
        if (belts == null) belts = FindObjectsOfType<Travelator>();
        foreach (Travelator b in belts)
        {
            Vector3 v = b.enabled ? b.CalculateVelocityAtPoint(b.transform.position, null) : Vector3.zero, was;
            if (beltWas.TryGetValue(b, out was) && (was - v).sqrMagnitude > 0.5f)
            {
                changed++;
                if (sample.Length < 300) sample += " " + b.transform.position.ToString("F1") + was.ToString("F0") + "->" + v.ToString("F0");
            }
            beltWas[b] = v;
        }
        if (changed > 0) Logger.LogInfo("PROBE belts changed t=" + t.ToString("F1") + ": " + changed + sample);
    }

    // how smoothly each chef walks, from its physics position every fixed step while it runs: the heading's
    // turn per metre, and wiggles (a turn of over 4° one way, then within 0.5 s one of over 4° the other way)
    private sealed class Gait { public Vector3 last; public bool has; public float head = float.NaN, face = float.NaN, sigTurn, sigAt, faceTurn, faceAt, dist, turn; public int wiggles, faceWiggles; }
    private readonly Dictionary<PlayerControls, Gait> gaits = new Dictionary<PlayerControls, Gait>();
    private bool playing;

    private void FixedUpdate()
    {
        if (!playing) return;
        float now = Time.time;
        foreach (PlayerControls c in chefs)
        {
            if (c == null) continue;
            Gait g;
            if (!gaits.TryGetValue(c, out g)) gaits[c] = g = new Gait();
            Rigidbody rb = c.GetComponent<Rigidbody>();
            Vector3 p = rb != null ? rb.position : c.transform.position;
            Vector3 d = p - g.last;
            d.y = 0f;
            bool had = g.has;
            g.last = p;
            g.has = true;
            float speed = d.magnitude / Time.fixedDeltaTime;
            if (!had || c.m_bRespawning || speed < 2f || speed > 25f) { g.head = g.face = float.NaN; continue; }
            float head = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, face = Mathf.Atan2(c.transform.forward.x, c.transform.forward.z) * Mathf.Rad2Deg;
            if (!float.IsNaN(g.head))
            {
                float turn = Mathf.DeltaAngle(g.head, head), fturn = Mathf.DeltaAngle(g.face, face);
                g.turn += Mathf.Abs(turn);
                g.dist += d.magnitude;
                if (Mathf.Abs(turn) > 4f)
                {
                    if (now - g.sigAt < 0.5f && Mathf.Sign(turn) != Mathf.Sign(g.sigTurn)) g.wiggles++;
                    g.sigTurn = turn; g.sigAt = now;
                }
                if (Mathf.Abs(fturn) > 4f)
                {
                    if (now - g.faceAt < 0.5f && Mathf.Sign(fturn) != Mathf.Sign(g.faceTurn)) g.faceWiggles++;
                    g.faceTurn = fturn; g.faceAt = now;
                }
            }
            g.head = head;
            g.face = face;
        }
    }

    private string GaitLine(IEnumerable<Gait> list)
    {
        float dist = 0f, turn = 0f;
        int w = 0, fw = 0;
        foreach (Gait g in list) { dist += g.dist; turn += g.turn; w += g.wiggles; fw += g.faceWiggles; }
        float per = Mathf.Max(dist, 0.01f);
        return "walked=" + dist.ToString("F0") + "m turn/m=" + (turn / per).ToString("F1") + " wiggles/10m=" + (w * 10f / per).ToString("F2") + " facewiggles/10m=" + (fw * 10f / per).ToString("F2");
    }

    // the bots' walking grid, one character a cell: # blocked, . floor, <>^v walkway (world -x +x +z -z), ~ slip, * fire, blank a drop,
    // x open but out of the first bot's reach
    private void Map()
    {
        Type brain = AccessTools.TypeByName("ChefBots.Brain");
        object nav = brain != null ? brain.GetField("Nav", All).GetValue(null) : null;
        if (nav == null) { Logger.LogWarning("PROBE map: no grid"); return; }
        Type nt = nav.GetType();
        int w = (int)nt.GetField("W", All).GetValue(nav), h = (int)nt.GetField("H", All).GetValue(nav);
        byte[] flags = (byte[])nt.GetField("Flags", All).GetValue(nav);
        Vector2[] drift = (Vector2[])nt.GetField("Drift", All).GetValue(nav);
        MethodInfo pos = nt.GetMethod("Pos", All, null, new[] { typeof(int) }, null);
        var cells = new char[w * h];
        object bots = AccessTools.TypeByName("ChefBots.Team").GetField("Bots", All).GetValue(null);
        object bot0 = ((System.Collections.IList)bots).Count > 0 ? ((System.Collections.IList)bots)[0] : null;
        object field = bot0 != null ? bot0.GetType().GetField("Field", All).GetValue(bot0) : null;
        float[] reach = field != null ? (float[])field.GetType().GetField("Dist", All).GetValue(field) : null;
        int x0 = w, x1 = -1, z0 = h, z1 = -1;
        for (int i = 0; i < w * h; i++)
        {
            byte f = flags[i];
            char c = (f & 2) != 0 ? ' ' : (f & 1) == 0 ? '#' : (f & 8) != 0 ? '*' : (f & 4) != 0 ? '~' : '.';
            if ((f & 32) != 0 && (f & 2) == 0)
            {
                c = Mathf.Abs(drift[i].x) >= Mathf.Abs(drift[i].y) ? (drift[i].x > 0 ? '>' : '<') : (drift[i].y > 0 ? '^' : 'v');
            }
            if (c != ' ' && c != '#' && reach != null && reach[i] == float.MaxValue) c = 'x';   // open, but the first bot can't get there
            cells[i] = c;
            if (c != ' ') { x0 = Mathf.Min(x0, i % w); x1 = Mathf.Max(x1, i % w); z0 = Mathf.Min(z0, i / w); z1 = Mathf.Max(z1, i / w); }
        }
        if (x1 < 0) return;
        Vector3 p0 = (Vector3)pos.Invoke(nav, new object[] { z0 * w + x0 }), p1 = (Vector3)pos.Invoke(nav, new object[] { z1 * w + x1 });
        Logger.LogInfo("PROBE map cells " + (x1 - x0 + 1) + "x" + (z1 - z0 + 1) + " from " + p0.ToString("F1") + " to " + p1.ToString("F1") + " (rows from the far end)");
        for (int z = z1; z >= z0; z--)
        {
            var row = new System.Text.StringBuilder();
            for (int x = x0; x <= x1; x++) row.Append(cells[z * w + x]);
            Vector3 rp = (Vector3)pos.Invoke(nav, new object[] { z * w + x0 });
            Logger.LogInfo("PROBE map " + rp.z.ToString("F1").PadLeft(6) + " |" + row);
        }
    }

    // where a chef went in its last two seconds before it fell off the kitchen
    private void Falls(float t)
    {
        if (t < 1f) return;   // at the start they hang a metre up
        foreach (PlayerControls c in chefs)
        {
            if (c == null) continue;
            List<KeyValuePair<float, Vector3>> list;
            if (!trail.TryGetValue(c, out list)) trail[c] = list = new List<KeyValuePair<float, Vector3>>();
            if (lowest == float.MaxValue) lowest = chefs.Min(x => x.transform.position.y);
            if (c.m_bRespawning || c.transform.position.y < lowest - 1f)
            {
                if (falling.Add(c))
                    Logger.LogWarning("PROBE fall " + c.PlayerIDProvider.GetID() + " at t=" + Mathf.RoundToInt(t) + ": "
                        + string.Join(" ", list.Select(e => (e.Key - t).ToString("F1") + "s" + e.Value.ToString("F1")).ToArray()));
                continue;
            }
            falling.Remove(c);
            if (list.Count == 0 || t - list[list.Count - 1].Key >= 0.2f) list.Add(new KeyValuePair<float, Vector3>(t, c.transform.position));
            while (list.Count > 0 && t - list[0].Key > 2f) list.RemoveAt(0);
        }
    }
    private string dir;

    // --- the game's own clock, the same orders each run, and trace.tsv ---

    private const int Fps = 60;   // of the game's clock, however slow the Mac: a run at background priority plays the same game

    // the game's network clock (pick-up delays, belts, timed floors) counts real seconds: here it counts the frames'
    private static IEnumerable<CodeInstruction> FrameClock(IEnumerable<CodeInstruction> code)
    {
        MethodInfo real = AccessTools.Property(typeof(Time), "realtimeSinceStartup").GetGetMethod(), game = AccessTools.Property(typeof(Time), "time").GetGetMethod();
        foreach (CodeInstruction c in code)
        {
            if (Equals(c.operand, real)) c.operand = game;
            yield return c;
        }
    }

    private static readonly int s_orders = int.Parse(Env("ORDERS", "0"));
    private static readonly string[] s_only = Env("ONLY", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
    private static void Deal(uint ___m_nextOrderID, ref UnityEngine.Random.State __state)
    {
        __state = UnityEngine.Random.state;
        if (s_orders != 0) UnityEngine.Random.InitState(s_orders + (int)___m_nextOrderID - 1);   // the first order is number 1
    }
    private static void Dealt(UnityEngine.Random.State __state) { if (s_orders != 0) UnityEngine.Random.state = __state; }
    private static void Added(RecipeList.Entry _entry) { Row("O", "dealt", _entry.m_order.name); }
    private static void Only(RoundData __instance)
    {
        if (s_only.Length > 0) __instance.m_recipes.m_recipes = __instance.m_recipes.m_recipes.Where(e => s_only.Contains(e.m_order.name)).ToArray();
    }

    // real milliseconds the bots' planner took since the last S row, its longest think, and all the time that went by
    private static readonly System.Diagnostics.Stopwatch s_think = new System.Diagnostics.Stopwatch();
    private static double s_thinkFrom, s_thinkMost;
    private static float s_thinkRow;
    private static void ThinkStarts() { s_thinkFrom = s_think.Elapsed.TotalMilliseconds; s_think.Start(); }
    private static void ThinkEnds() { s_think.Stop(); s_thinkMost = Math.Max(s_thinkMost, s_think.Elapsed.TotalMilliseconds - s_thinkFrom); }
    private static void Longer(ref float ___m_timeLimit) { ___m_timeLimit = float.Parse(Env("ROUND", "0")); }
    private static void Served(RecipeList.Entry _entry, float _timePropRemainingPercentage, bool _wasCombo)
    {
        Row("O", "served", _entry.m_order.name, _timePropRemainingPercentage.ToString("F2"), _wasCombo ? "combo" : "");
    }

    // rows: kind, game time, fields. C: a chef, ten times a second; O: an order; L: a line Chef Bots logs; S: the score
    private static StreamWriter s_trace;
    private static float s_start;
    private static void Row(string kind, params string[] fields)
    {
        if (s_trace != null) s_trace.WriteLine(kind + "\t" + (Time.time - s_start).ToString("F2") + "\t" + string.Join("\t", fields));
    }

    private sealed class Lines : BepInEx.Logging.ILogListener
    {
        public void LogEvent(object sender, BepInEx.Logging.LogEventArgs e) { if (e.Source.SourceName == "Chef Bots") Row("L", e.Data.ToString().Replace('\n', ' ')); }
        public void Dispose() { }
    }

    private PlayerControls[] chefs = new PlayerControls[0];
    private float traceAt;
    private static readonly FieldInfo s_dashTimer = AccessTools.Field(typeof(ClientPlayerControlsImpl_Default), "m_dashTimer");
    private void Chefs()
    {
        if (Time.time < traceAt) return;
        traceAt = Time.time + 0.1f;
        foreach (PlayerControls c in chefs)
        {
            if (c == null) continue;
            ServerPlayerAttachmentCarrier carrier = c.GetComponent<ServerPlayerAttachmentCarrier>();
            GameObject held = carrier != null ? carrier.InspectCarriedItem() : null;
            Vector3 p = c.transform.position, v = c.GetComponent<Rigidbody>().velocity, f = c.transform.forward;
            ClientPlayerControlsImpl_Default impl = c.GetComponent<ClientPlayerControlsImpl_Default>();
            Row("C", c.PlayerIDProvider.GetID().ToString(), p.x.ToString("F2"), p.z.ToString("F2"), new Vector2(v.x, v.z).magnitude.ToString("F1"), Mathf.Atan2(f.x, f.z).ToString("F2"),
                held != null ? held.name : "-", impl != null && (float)s_dashTimer.GetValue(impl) > 0f ? "dash" : c.GetCurrentlyInteracting() != null ? "work" : "");
        }
    }

    private static string Env(string name, string fallback)
    {
        string v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }

    private void Awake()
    {
        if (Env("CHEFBOTS_PROBE", "") != "1") return;   // only run.sh and run.ps1 set it: a probe a killed run left installed never takes over another launch
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;   // report.py reads the numbers
        s_log = Logger;
        s_me = this;
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        Directory.CreateDirectory(dir);
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE " + s.name);
        var h = new Harmony("zz.probe.chefbots");
        foreach (MethodInfo m in new[] { AccessTools.Method(typeof(ClientTime), "Time"), AccessTools.Method(typeof(ClientTime), "Update"), AccessTools.Method(typeof(ClientTime), "OnTimeSyncReceived"), AccessTools.Method(typeof(ServerTime), "Update") })
            h.Patch(m, transpiler: new HarmonyMethod(typeof(BotProbe), "FrameClock"));
        h.Patch(AccessTools.Method(typeof(RoundData), "InitialiseRound"), prefix: new HarmonyMethod(typeof(BotProbe), "Only"));
        h.Patch(AccessTools.Method(typeof(ServerOrderControllerBase), "AddNewOrder", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(BotProbe), "Deal"), postfix: new HarmonyMethod(typeof(BotProbe), "Dealt"));
        h.Patch(AccessTools.Method(typeof(ServerOrderControllerBase), "AddNewOrder", new[] { typeof(RecipeList.Entry) }), postfix: new HarmonyMethod(typeof(BotProbe), "Added"));
        if (Env("ROUND", "0") != "0") h.Patch(AccessTools.Method(typeof(ServerRoundTimer), "Initialise"), postfix: new HarmonyMethod(typeof(BotProbe), "Longer"));
        h.Patch(AccessTools.Method(typeof(ServerKitchenFlowControllerBase), "OnSuccessfulDelivery"), postfix: new HarmonyMethod(typeof(BotProbe), "Served"));
        BepInEx.Logging.Logger.Listeners.Add(new Lines());
        h.Patch(AccessTools.Method(AccessTools.TypeByName("ChefBots.Brain"), "Think"), prefix: new HarmonyMethod(typeof(BotProbe), "ThinkStarts"), postfix: new HarmonyMethod(typeof(BotProbe), "ThinkEnds"));
        if (Away)
        {
            h.Patch(AccessTools.Method(AccessTools.TypeByName("SlotPicker.SlotScreen"), "HandleInput"), prefix: new HarmonyMethod(typeof(BotProbe), "AwayScreen"));
            h.Patch(AccessTools.Method(AccessTools.TypeByName("ChefBots.Takeover"), "Listening"), prefix: new HarmonyMethod(typeof(BotProbe), "FakeKey"));
        }
        else foreach (string screen in new[] { "ChefSkills.SkillSelectScreen", "SlotPicker.SlotScreen" })
        {
            Type t = AccessTools.TypeByName(screen);
            MethodInfo wrap = t != null ? AccessTools.Method(t, "Wrap") : null;
            if (wrap == null) continue;
            if (screen == "SlotPicker.SlotScreen" && s_locals != "")
            {
                h.Patch(AccessTools.Method(t, "HandleInput"), prefix: new HarmonyMethod(typeof(BotProbe), "LocalsScreen"));
                continue;
            }
            if (screen == "SlotPicker.SlotScreen" && Env("LEVELBOTS", "0") == "3")   // the real screen, driven: place a bot, screenshots, confirm
            {
                h.Patch(AccessTools.Method(t, "HandleInput"), prefix: new HarmonyMethod(typeof(BotProbe), "DriveScreen"));
                continue;
            }
            if (screen == "SlotPicker.SlotScreen" && Env("LEVELBOTS", "0") == "2") h.Patch(wrap, prefix: new HarmonyMethod(typeof(BotProbe), "ScreenBot"));
            else h.Patch(wrap, prefix: new HarmonyMethod(typeof(BotProbe), "Skip"));
        }
        if (s_locals != "")
        {
            h.Patch(AccessTools.Method(typeof(Input), "GetKey", new[] { typeof(KeyCode) }), prefix: new HarmonyMethod(typeof(BotProbe), "HeldKey"));
            h.Patch(AccessTools.Property(typeof(Input), "anyKey").GetGetMethod(), prefix: new HarmonyMethod(typeof(BotProbe), "HeldAny"));
            h.Patch(AccessTools.Property(typeof(Application), "isFocused").GetGetMethod(), prefix: new HarmonyMethod(typeof(BotProbe), "Focused"));
        }
        h.Patch(AccessTools.Method(typeof(T17InGameFlow), "OpenPauseMenu"), prefix: new HarmonyMethod(typeof(BotProbe), "NoPause"));
        h.Patch(AccessTools.Method(typeof(ServerKitchenFlowControllerBase), "OnFailedDelivery"), postfix: new HarmonyMethod(typeof(BotProbe), "Failed"));
        h.Patch(AccessTools.Method(typeof(ServerKitchenFlowControllerBase), "OnOrderExpired"), postfix: new HarmonyMethod(typeof(BotProbe), "Expired"));
        Quiet();
        Application.runInBackground = true;   // Windows: keeps playing while another window has the focus
        StartCoroutine(Run());
    }

    /// <summary>The probe plays unseen beside the player's own game: no vsync, 60 fps, a 640x360 window, the lowest
    /// quality and no sound (the game plays through Unity's AudioSources only). Again after boot: the game applies its options.</summary>
    private static void Quiet()
    {
        QualitySettings.SetQualityLevel(0, true);
        QualitySettings.vSyncCount = 0;   // a locked Mac screen would pace a vsynced game at ~4 fps
        Application.targetFrameRate = 60;
        Screen.SetResolution(640, 360, false);
        AudioListener.volume = 0f;
    }

    private static bool Skip(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }

    // LEVELBOTS=2: on the second load, the bot is added the way SlotPicker's spot screen does it: under the screen's
    // pause, before the level intro, then the kept chefs are released with the bot's kept. A community level loads once: there
    // SCREENBOTS bots (1) are added on that load, and none when ChefBots or the probe loads it again.
    private static int s_wraps;
    private static bool s_diy;
    private static bool ScreenBot(IEnumerator original, ref IEnumerator __result)
    {
        __result = (s_diy ? ++s_wraps > 1 : ++s_wraps < 2) ? original : ScreenBotRun(original);
        return false;
    }
    // LEVELBOTS=3: the first load's screen is confirmed at once; on the second, the probe's player starts placing a
    // bot (screenshot), adds it (screenshot), then confirms.
    private static readonly List<object> s_cardLists = new List<object>();
    private static float s_driveAt;
    private static int s_driveStep, s_botSpot;
    private static bool DriveScreen(object[] __args)
    {
        object card = __args[0], cards = __args[1], seats = __args[2];
        Type screen = AccessTools.TypeByName("SlotPicker.SlotScreen");
        if (s_diy && s_cardLists.Count == 0) s_cardLists.Add(null);   // loads once: the bot is placed on that load
        if (!s_cardLists.Contains(cards)) { s_cardLists.Add(cards); s_driveAt = Time.unscaledTime; s_driveStep = 0; }
        Traverse c = Traverse.Create(card);
        if (s_cardLists.Count < 2) { c.Field("Ready").SetValue(true); return false; }
        float t = Time.unscaledTime - s_driveAt;
        string dir = Path.Combine(Paths.BepInExRootPath, "probe");
        if (s_cardLists.Count > 2)   // restarts: the bot and the spots are still there; on the second one the bot is taken out
        {
            if (s_driveStep == 0 && t > 2f)
            {
                string who = "";
                object bot = null;
                foreach (object seat in (IList)seats)
                {
                    Traverse owner = Traverse.Create(Traverse.Create(seat).Field("Owner").GetValue());
                    bool removable = (bool)owner.Field("Removable").GetValue();
                    if (removable) bot = seat;
                    who += " " + owner.Field("Name").GetValue() + "@" + Traverse.Create(seat).Field("Spot").GetValue() + (removable ? "(removable)" : "");
                }
                s_log.LogInfo("PROBE screen after restart:" + who);
                if (s_cardLists.Count > 3) s_log.LogInfo("PROBE screen RemoveBot removed=" + (bot != null && (bool)AccessTools.Method(screen, "RemoveBot").Invoke(null, new object[] { bot, cards, seats })));
                s_driveStep = 1;
            }
            else if (s_driveStep == 1 && t > 4f)
            {
                s_log.LogInfo("PROBE screen free=" + AccessTools.Property(AccessTools.TypeByName("SlotPicker.Spares"), "Free").GetValue(null, null));
                Shot(Path.Combine(dir, "restart" + (s_cardLists.Count - 2) + ".png"));
                s_driveStep = 2;
            }
            else if (s_driveStep == 2 && t > 5f) { c.Field("Ready").SetValue(true); s_driveStep = 3; }
            return false;
        }
        if (s_driveStep == 0 && t > 2f)
        {
            IList seatList = (IList)c.Field("Seats").GetValue();
            int spot = (int)AccessTools.Method(screen, "NearestFree").Invoke(null, new object[] { seats, seatList[0] });
            c.Field("Placing").SetValue(spot);
            s_log.LogInfo("PROBE placing on " + spot);
            s_driveStep = 1;
        }
        else if (s_driveStep == 1 && t > 4f)
        {
            Shot(Path.Combine(dir, "placing.png"));
            s_driveStep = 2;
        }
        else if (s_driveStep == 2 && t > 5f)
        {
            int spot = (int)c.Field("Placing").GetValue();
            bool added = (bool)AccessTools.Method(screen, "AddBot").Invoke(null, new object[] { spot, cards, seats });
            c.Field("Placing").SetValue(0);
            s_log.LogInfo("PROBE screen AddBot on " + spot + " added=" + added);
            s_driveStep = 3;
        }
        else if (s_driveStep == 3 && t > 7f) { Shot(Path.Combine(dir, "added.png")); s_driveStep = 4; }
        else if (s_driveStep == 4 && t > 8f)
        {
            s_botSpot = (int)AccessTools.Method(screen, "NearestFree").Invoke(null, new object[] { seats, ((IList)c.Field("Seats").GetValue())[0] });
            c.Field("Placing").SetValue(s_botSpot);   // the nearest pick is the bot just added, or a free spot
            s_log.LogInfo("PROBE picking " + s_botSpot + " held=" + (AccessTools.Method(screen, "HolderOf").Invoke(null, new object[] { seats, s_botSpot }) != null));
            s_driveStep = 5;
        }
        else if (s_driveStep == 5 && t > 10f) { Shot(Path.Combine(dir, "removing.png")); s_driveStep = 6; }
        else if (s_driveStep == 6 && t > 11f)
        {
            object bot = null;
            foreach (object seat in (IList)seats)
                if ((bool)Traverse.Create(Traverse.Create(seat).Field("Owner").GetValue()).Field("Removable").GetValue()) bot = seat;
            bool removed = bot != null && (bool)AccessTools.Method(screen, "RemoveBot").Invoke(null, new object[] { bot, cards, seats });
            c.Field("Placing").SetValue(0);
            s_log.LogInfo("PROBE screen RemoveBot removed=" + removed + " cards=" + ((IList)cards).Count + " free=" + AccessTools.Property(AccessTools.TypeByName("SlotPicker.Spares"), "Free").GetValue(null, null));
            s_driveStep = 7;
        }
        else if (s_driveStep == 7 && t > 13f) { Shot(Path.Combine(dir, "removed.png")); s_driveStep = 8; }
        else if (s_driveStep == 8 && t > 14f)
        {
            int spot = (int)AccessTools.Method(screen, "NearestFree").Invoke(null, new object[] { seats, ((IList)c.Field("Seats").GetValue())[0] });
            bool added = (bool)AccessTools.Method(screen, "AddBot").Invoke(null, new object[] { spot, cards, seats });
            s_log.LogInfo("PROBE screen AddBot again on " + spot + " added=" + added);
            s_driveStep = 9;
        }
        else if (s_driveStep == 9 && t > 16f) { c.Field("Ready").SetValue(true); s_driveStep = 10; }
        return false;
    }

    private static IEnumerator ScreenBotRun(IEnumerator original)
    {
        TimeManager time = GameUtils.RequestManager<TimeManager>();
        object key = new object();
        if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, true, key);
        for (float w = 0f; w < 1.5f; w += Time.unscaledDeltaTime) yield return null;
        Type spares = AccessTools.TypeByName("SlotPicker.Spares");
        Type team = AccessTools.TypeByName("ChefBots.Team");
        var kept = new HashSet<uint>();
        for (int i = int.Parse(Env("SCREENBOTS", "1")); i > 0; i--)
        {
            uint chef = spares != null ? (uint)AccessTools.Method(spares, "Take").Invoke(null, null) : 0u;
            object added = chef != 0 ? AccessTools.Method(team, "AddLevelBot").Invoke(null, new object[] { chef }) : null;
            s_log.LogInfo("PROBE screen AddLevelBot chef=" + chef + " added=" + (added != null));
            kept.Add(chef);
        }
        for (float w = 0f; w < 1.5f; w += Time.unscaledDeltaTime) yield return null;
        if (spares != null) AccessTools.Method(spares, "Release").Invoke(null, new object[] { kept });
        bool more;
        try { more = original.MoveNext(); }
        finally { if (time != null) time.SetPaused(TimeManager.PauseLayer.Main, false, key); }
        if (!more) yield break;
        yield return original.Current;
        while (original.MoveNext()) yield return original.Current;
    }
    private static bool s_pause;
    private static bool NoPause() { return s_pause; }

    // AWAY=1: a bot plays for the probe's player, chosen on the real spot screen of each load with pretend presses (the
    // skill screen then passes on its own); 30 s into the round a pretend key takes the chef back.
    private static readonly bool Away = Env("AWAY", "0") == "1";
    private static bool s_key;
    private static bool FakeKey(ref bool __result, ref bool down) { down = s_key; __result = true; return false; }

    private sealed class FakeButton : LogicalButtonBase
    {
        internal int Until;
        public override bool IsDown() { return Time.frameCount < Until; }
        protected override bool CanProcessInput() { return true; }
        public override void GetLogicTreeData(out AcyclicGraph<ILogicalElement, LogicalLinkInfo> t, out AcyclicGraph<ILogicalElement, LogicalLinkInfo>.Node n)
        {
            t = new AcyclicGraph<ILogicalElement, LogicalLinkInfo>(this);
            n = t.GetNode(this);
        }
    }

    private static readonly FakeButton s_bots = new FakeButton(), s_select = new FakeButton();
    private static void AwayScreen(object[] __args)
    {
        Traverse c = Traverse.Create(__args[0]);
        if (c.Field("Bots").GetValue() != (object)s_bots)
        {
            c.Field("Bots").SetValue(s_bots);
            c.Field("Select").SetValue(s_select);
            s_driveAt = Time.unscaledTime;
            s_driveStep = 0;
            s_log.LogInfo("PROBE spot screen: away=" + c.Field("Away").GetValue());
        }
        float t = Time.unscaledTime - s_driveAt;
        if (s_driveStep == 0 && t > 1.5f) { s_bots.Until = Time.frameCount + 2; s_driveStep = 1; }
        else if (s_driveStep == 1 && t > 2.5f)
        {
            s_log.LogInfo("PROBE bot button picked " + c.Field("Placing").GetValue());
            Shot(Path.Combine(Path.Combine(Paths.BepInExRootPath, "probe"), "away-free.png"));
            c.Field("Placing").SetValue(Traverse.Create(((IList)c.Field("Seats").GetValue())[0]).Field("Spot").GetValue());
            s_driveStep = 2;
        }
        else if (s_driveStep == 2 && t > 3.5f)
        {
            Shot(Path.Combine(Path.Combine(Paths.BepInExRootPath, "probe"), "away-self.png"));
            s_select.Until = Time.frameCount + 2;
            s_driveStep = 3;
        }
    }

    // --- LOCALS: two players on this machine ---

    private static readonly string s_locals = Env("LOCALS", "");
    private static readonly HashSet<KeyCode> s_keys = new HashSet<KeyCode>();
    private static readonly HashSet<InControl.InputControlType> s_pad = new HashSet<InControl.InputControlType>();
    private static bool HeldKey(KeyCode __0, ref bool __result) { __result = s_keys.Contains(__0); return false; }
    private static bool HeldAny(ref bool __result) { __result = s_keys.Count > 0; return false; }
    private static bool Focused(ref bool __result) { __result = true; return false; }

    private sealed class FakePad : InControl.InputDevice
    {
        private static readonly InControl.InputControlType[] Has = { InControl.InputControlType.Action1, InControl.InputControlType.Action2, InControl.InputControlType.Action4, InControl.InputControlType.Start,
            InControl.InputControlType.LeftStickLeft, InControl.InputControlType.LeftStickRight, InControl.InputControlType.LeftStickUp, InControl.InputControlType.LeftStickDown };
        internal FakePad() : base("Probe pad") { foreach (InControl.InputControlType c in Has) AddControl(c, c.ToString()); }
        public override void Update(ulong tick, float dt) { foreach (InControl.InputControlType c in Has) GetControl(c).UpdateWithState(s_pad.Contains(c), tick, dt); }
    }

    // each player's own controls: right, up, the bot button, confirm, back, pause (Esc for both halves)
    private const int Right = 0, Up = 1, BotKey = 2, Ok = 3, Back = 4, Pause = 5;
    private static readonly object[][] s_controls =
    {
        s_locals == "split" ? new object[] { KeyCode.D, KeyCode.W, KeyCode.E, KeyCode.LeftShift, KeyCode.LeftControl, KeyCode.Escape }
            : new object[] { KeyCode.D, KeyCode.W, KeyCode.E, KeyCode.Space, KeyCode.Escape, KeyCode.Escape },
        s_locals == "split" ? new object[] { KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.I, KeyCode.RightShift, KeyCode.Slash, KeyCode.Escape }
            : new object[] { InControl.InputControlType.LeftStickRight, InControl.InputControlType.LeftStickUp, InControl.InputControlType.Action4,
                InControl.InputControlType.Action1, InControl.InputControlType.Action2, InControl.InputControlType.Start }
    };

    private static IEnumerator Press(int player, int control)
    {
        object c = s_controls[player][control];
        if (c is KeyCode) s_keys.Add((KeyCode)c); else s_pad.Add((InControl.InputControlType)c);
        for (int i = 0; i < 4; i++) yield return null;
        s_keys.Clear();
        s_pad.Clear();
        for (int i = 0; i < 4; i++) yield return null;
    }

    private static void Check(bool right, string what) { s_log.LogInfo((right ? "PROBE ok: " : "PROBE WRONG: ") + what); }

    private IEnumerator Locals()
    {
        FastList<Team17.Online.User> users = Team17.Online.ServerUserSystem.m_Users;
        if (s_locals == "split") Team17.Online.ServerUserSystem.SplitUser(EngagementSlot.One);
        else
        {
            InControl.InputManager.AttachDevice(new FakePad());
            yield return new WaitForSecondsRealtime(1f);
            GameUtils.RequireManager<PlayerManager>().StartPadEngagement(ControlPadInput.PadNum.Two, new EngagmentCircumstances(), null);
        }
        yield return new WaitForSecondsRealtime(8f);
        Type team = AccessTools.TypeByName("ChefBots.Team");
        if (s_locals == "split")
        {
            AccessTools.Method(team, "Add").Invoke(null, new object[] { 0u });
            FrontendPlayerLobby lobby = Resources.FindObjectsOfTypeAll<FrontendPlayerLobby>().FirstOrDefault();
            if (lobby == null) Logger.LogWarning("PROBE no lobby: Split Pad not checked");
            else Check(AccessTools.Method(typeof(FrontendPlayerLobby), "GetFirstUnsplitUser").Invoke(lobby, null) == null, "Split Pad leaves the bot alone");
            AccessTools.Method(team, "RemoveAll").Invoke(null, null);
            yield return new WaitForSecondsRealtime(2f);
        }
        for (int i = 0; i < users.Count; i++)
            Logger.LogInfo("PROBE user " + i + ": slot=" + users._items[i].Engagement + " split=" + users._items[i].Split + " local=" + users._items[i].IsLocal);
        for (int i = 0; i < 2; i++)
        {
            PlayerGameInput input = PlayerInputLookup.GetInputConfig().GetInputData((PlayerInputLookup.Player)i);
            Logger.LogInfo("PROBE input " + i + ": " + (input == null ? "none" : input.Pad + " " + input.Side + " keyboard=" + KeyboardUtils.IsKeyboard(input)));
        }
        Check(users.Count == 2, "two players here");
    }

    private static object s_cards;
    private static bool s_firstLoad = true, s_restarted, s_again;
    private static BotProbe s_me;
    private static bool LocalsScreen(object[] __args)
    {
        if (s_cards != __args[1])
        {
            if (s_cards != null || s_diy) s_firstLoad = false;
            s_cards = __args[1];
            if (s_restarted) s_again = true;
            else if (!s_firstLoad) s_me.StartCoroutine(s_me.LocalsPick());
        }
        if (s_firstLoad) Traverse.Create(__args[0]).Field("Ready").SetValue(true);
        return !s_firstLoad;
    }

    private static T Of<T>(int player, string field)   // of this player's card
    {
        foreach (object card in (IList)s_cards)
        {
            Traverse c = Traverse.Create(card);
            if (c.Field("Local").GetValue<bool>() && (int)c.Field("Player").GetValue() == player) return c.Field(field).GetValue<T>();
        }
        return default(T);
    }
    private static float Moved(int player) { return Math.Max(Of<float>(player, "PunchAt"), Of<float>(player, "DeniedAt")); }
    private static int Bots() { return ((IList)s_cards).Cast<object>().Count(c => Traverse.Create(c).Field("Bot").GetValue<bool>()); }

    private IEnumerator LocalsPick()
    {
        yield return new WaitForSecondsRealtime(2f);
        Shot(Path.Combine(dir, "locals-start.png"));
        for (int p = 0; p < 2; p++)
        {
            float mine = Moved(p), other = Moved(1 - p);
            yield return Press(p, Right);
            Check(Moved(p) != mine, "player " + (p + 1) + " moves with their own key");
            Check(Moved(1 - p) == other, "player " + (p + 1) + " moves only their own chef");
        }
        for (int p = 1; p >= 0; p--)   // a bot plays for each player, chosen on their own spot, until their own key
        {
            yield return Press(p, BotKey);
            int own = Traverse.Create(Of<IList>(p, "Seats")[0]).Field("Spot").GetValue<int>();
            for (int i = 0; i < 12 && Of<int>(p, "Placing") != own; i++) yield return Press(p, i % 3 == 2 ? Up : Right);
            Check(Of<int>(p, "Placing") == own, "player " + (p + 1) + " gets to their own spot: " + Of<int>(p, "Placing") + " of " + own);
            yield return Press(p, Ok);
            Check(Of<bool>(p, "Away") && !Of<bool>(1 - p, "Away"), "a bot plays for player " + (p + 1) + ", chosen on the spot screen");
            yield return Press(p, Up);
            Check(!Of<bool>(p, "Away"), "player " + (p + 1) + " is back with their own key");
        }
        yield return Press(0, BotKey);
        yield return Press(1, BotKey);
        int a = Of<int>(0, "Placing"), b = Of<int>(1, "Placing");
        Check(a != 0 && b != 0 && a != b, "both pick a spot for a bot, not the same one: " + a + " and " + b);
        yield return new WaitForSecondsRealtime(1f);
        Shot(Path.Combine(dir, "locals-placing.png"));
        yield return Press(0, Ok);
        Check(Bots() == 1, "player 1 adds a bot: " + Bots());
        yield return Press(1, Ok);
        Check(Bots() == 2, "player 2 adds another: " + Bots());
        yield return new WaitForSecondsRealtime(1f);
        for (int p = 0; p < 2; p++)
        {
            yield return Press(p, Ok);
            Check(Of<bool>(p, "Ready") && !Of<bool>(1 - p, "Ready"), "player " + (p + 1) + " confirms only for themselves");
            yield return Press(p, Back);
            Check(!Of<bool>(p, "Ready"), "player " + (p + 1) + " takes it back");
        }
        yield return Press(0, Ok);
        Shot(Path.Combine(dir, "locals-ready.png"));
        yield return Press(1, Ok);
        Check(Of<bool>(0, "Ready") && Of<bool>(1, "Ready"), "both are ready");
    }

    private IEnumerator LocalsRound()
    {
        Type takeover = AccessTools.TypeByName("ChefBots.Takeover");
        Func<int, string, object> ask = (p, what) => AccessTools.Method(takeover, what).Invoke(null, new object[] { (PlayerInputLookup.Player)p });
        yield return new WaitForSecondsRealtime(3f);
        Check(Team17.Online.ServerUserSystem.m_Users.Count == 4, "two players and two bots play: " + Team17.Online.ServerUserSystem.m_Users.Count);
        for (int p = 0; p < 2; p++)
        {
            ask(p, "Leave");
            for (int i = 0; i < 10; i++) yield return null;
            Check((bool)ask(p, "IsAway") && !(bool)ask(1 - p, "IsAway"), "a bot plays for player " + (p + 1) + " alone");
            foreach (int control in new[] { Right, Up, Ok }) yield return Press(1 - p, control);
            Check((bool)ask(p, "IsAway"), "player " + (2 - p) + "'s keys leave that bot playing");
            yield return Press(p, Up);
            Check(!(bool)ask(p, "IsAway"), "player " + (p + 1) + "'s own key takes the chef back");
        }
        // the emote button in the pause menu: each player's own, whoever opened it
        s_pause = true;
        for (int opener = 0; opener < 2; opener++) for (int p = 0; p < 2; p++)
        {
            string who = "player " + (p + 1) + ", player " + (opener + 1) + " paused: ";
            yield return Press(opener, Pause);
            yield return new WaitForSecondsRealtime(1f);
            Check(T17InGameFlow.Instance.IsPauseMenuOpen(), who + "the pause menu is open");
            GameObject hint = GameObject.Find("ChefBots_Hint");
            Check(hint != null, who + "the line shows " + (hint == null ? "nothing" : string.Join(" ", hint.transform.Cast<Transform>().Select(
                g => g.GetComponent<UnityEngine.UI.Text>() != null ? g.GetComponent<UnityEngine.UI.Text>().text : "(" + g.GetComponent<UnityEngine.UI.Image>().sprite.name + ")").ToArray())));
            if (p == 0 && opener == 0) Shot(Path.Combine(dir, "locals-pause1.png"));   // a second picture of this menu crashes the game (BufferGLES::EndWrite)
            yield return Press(p, BotKey);
            for (int i = 0; i < 20; i++) yield return null;
            Check(!T17InGameFlow.Instance.IsPauseMenuOpen(), who + "the menu closes");
            Check((bool)ask(p, "IsAway") && !(bool)ask(1 - p, "IsAway"), who + "a bot plays for them alone");
            PlayerControls chef = FindObjectsOfType<PlayerControls>().First(c => c.PlayerIDProvider.GetID() == (PlayerInputLookup.Player)p);
            Check(chef.ControlScheme.m_pickupButton.GetType().Name == "VButton", who + "their chef has the bot's pad");
            if (p == 0 && opener == 0) Shot(Path.Combine(dir, "locals-away1.png"));
            yield return new WaitForSecondsRealtime(1f);
            yield return Press(p, Up);
            for (int i = 0; i < 10; i++) yield return null;
            Check(!(bool)ask(p, "IsAway") && chef.ControlScheme.m_pickupButton.GetType().Name != "VButton" && chef.GetDirectlyUnderPlayerControl(), who + "they have the chef back");
        }
        s_pause = false;
        Shot(Path.Combine(dir, "locals-round.png"));

        // both away, and the level restarts: everyone is asked again
        ask(0, "Leave");
        ask(1, "Leave");
        for (int i = 0; i < 20; i++) yield return null;
        s_restarted = true;
        GameUtils.RequireManager<MultiplayerController>().StopSynchronisation();
        AccessTools.Method(AccessTools.TypeByName("ServerMessenger"), "LoadLevel", new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) })
            .Invoke(null, new object[] { SceneManager.GetActiveScene().name, GameState.LoadKitchen, true, GameState.RunKitchen });
        for (float w = 0f; w < 300f && !s_again; w += 1f) yield return new WaitForSecondsRealtime(1f);
        Check(s_again, "the spot screen opens after the restart");
        yield return new WaitForSecondsRealtime(3f);
        Check(!(bool)ask(0, "IsAway") && !(bool)ask(1, "IsAway"), "no bot plays for anyone after the restart");
        Check(!Of<bool>(0, "Ready") && !Of<bool>(1, "Ready"), "the spot screen waits for both players");
        Shot(Path.Combine(dir, "locals-restart.png"));
    }

    private int awayStep;
    private void AwayStep(float t)
    {
        if (awayStep == 0 && t > 30f) { Whose("before the key"); s_key = true; awayStep = 1; }
        else if (awayStep == 1 && t > 31f) { s_key = false; Whose("after the key"); Shot(Path.Combine(dir, "away-back.png")); awayStep = 2; }
    }

    private void Whose(string when)
    {
        IList bots = (IList)AccessTools.TypeByName("ChefBots.Team").GetField("Bots", All).GetValue(null);
        foreach (PlayerControls c in FindObjectsOfType<PlayerControls>())
            Logger.LogInfo("PROBE " + when + ": chef " + c.PlayerIDProvider.GetID() + " pickup=" + c.ControlScheme.m_pickupButton.GetType().Name + " under=" + c.GetDirectlyUnderPlayerControl()
                + " bots=" + bots.Count + " menu=" + (T17InGameFlow.Instance.m_Rootmenu.GetCurrentOpenMenu() != null));
    }

    // run.sh starts the game without a window (-batchmode), where a screenshot has nothing to capture: draw the
    // cameras into a texture instead, then the HUD through a camera of its own, far from the scene.
    private static void Shot(string file)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;   // run.sh without SHOTS=1
        var rt = new RenderTexture(1280, 720, 24);
        foreach (Camera c in Camera.allCameras.Where(x => x.targetTexture == null).OrderBy(x => x.depth)) { c.targetTexture = rt; c.Render(); c.targetTexture = null; }
        var ui = new GameObject("probe ui").AddComponent<Camera>();
        ui.enabled = false; ui.clearFlags = CameraClearFlags.Depth; ui.farClipPlane = 50f;
        ui.transform.position = new Vector3(0f, 5000f, 0f);
        // the picture is 16:9, the unseen screen 4:3: no black bars, and the HUD over all of it
        foreach (FixedAspectRatioLetterbox bars in FindObjectsOfType<FixedAspectRatioLetterbox>()) bars.gameObject.SetActive(false);
        foreach (FixedAspectRatioCanvas c in FindObjectsOfType<FixedAspectRatioCanvas>()) { ((RectTransform)c.transform).anchorMin = Vector2.zero; ((RectTransform)c.transform).anchorMax = Vector2.one; }
        Canvas[] hud = FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        ui.targetTexture = rt;
        float[] scales = hud.Select(c => c.scaleFactor).ToArray();
        foreach (Canvas c in hud) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = ui; c.planeDistance = 10f; c.scaleFactor = rt.width / 1920f; }
        Canvas.ForceUpdateCanvases();
        ui.Render();
        for (int i = 0; i < hud.Length; i++) { hud[i].renderMode = RenderMode.ScreenSpaceOverlay; hud[i].worldCamera = null; hud[i].scaleFactor = scales[i]; }
        ui.targetTexture = null;
        Destroy(ui.gameObject);
        RenderTexture old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = old;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Destroy(tex);
        rt.Release();
    }

    // every community level OC2DIYLevel loaded, by scene name; logged as "PROBE diy <pack>: <scene>" when asked
    private static List<string> DiyScenes(Type diy, bool log)
    {
        var all = new List<string>();
        PropertyInfo ready = diy != null ? AccessTools.Property(diy, "IsInitialized") : null;
        if (ready == null || !(bool)ready.GetValue(null, null)) return all;
        var sets = AccessTools.Field(diy, "levelSetInfos").GetValue(null) as IEnumerable;
        if (sets == null) return all;
        foreach (object kv in sets)
        {
            object set = kv.GetType().GetProperty("Key").GetValue(kv, null), info = kv.GetType().GetProperty("Value").GetValue(kv, null);
            var levels = Member(info, "levelInfos") as IEnumerable;
            if (levels == null) continue;
            foreach (object l in levels)
            {
                string name = Member(l, "sceneName") as string;
                if (string.IsNullOrEmpty(name)) continue;
                all.Add(name);
                if (log) s_log.LogInfo("PROBE diy " + set + ": " + name);
            }
        }
        return all;
    }

    private static object Member(object o, string name)
    {
        if (o == null) return null;
        Traverse t = Traverse.Create(o);
        return t.Field(name).FieldExists() ? t.Field(name).GetValue() : t.Property(name).GetValue();
    }
    private static BepInEx.Logging.ManualLogSource s_log;
    private static void Failed(ServerPlateStation _plateStation)
    {
        s_failed++;
        ServerPlate plate = (ServerPlate)AccessTools.Field(typeof(ServerPlateStation), "m_plate").GetValue(_plateStation);
        string what = "";
        if (plate != null)
            foreach (AssembledDefinitionNode n in plate.GetComponent<ServerIngredientContainer>().GetContents())
                foreach (AssembledDefinitionNode leaf in n)
                {
                    IngredientAssembledNode i = leaf as IngredientAssembledNode;
                    what += " " + (i != null && i.m_ingriedientOrderNode != null ? i.m_ingriedientOrderNode.name : leaf.GetType().Name);
                }
        s_log.LogWarning("PROBE failed delivery:" + what);
        Row("O", "failed", what.Trim());
    }
    private static void Expired(ServerKitchenFlowControllerBase __instance, TeamID _teamID, OrderController.OrderID _orderID)
    {
        s_expired++;
        IList active = (IList)AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders").GetValue(__instance.GetMonitorForTeam(_teamID).OrdersController);
        string name = active.Cast<OrderController.ServerOrderData>().Where(o => o.ID == _orderID).Select(o => o.RecipeListEntry.m_order.name).FirstOrDefault();
        s_log.LogWarning("PROBE order expired: " + name);
        Row("O", "expired", name);
    }

    private IEnumerator Run()
    {
        string scene = Env("SCENE", "s_sushi_1_1");
        bool levelBots = Env("LEVELBOTS", "0") == "1", screenBots = Env("LEVELBOTS", "0") == "2" || Env("LEVELBOTS", "0") == "3";
        int bots = levelBots || screenBots ? 0 : int.Parse(Env("BOTS", "3"));
        Type team = AccessTools.TypeByName("ChefBots.Team");
        float seconds = float.Parse(Env("SECONDS", "200"));
        while (SceneManager.GetActiveScene().name != "StartScreen") yield return null;
        yield return new WaitForSecondsRealtime(12f);
        Engage("One");
        Logger.LogInfo("PROBE engaged");
        yield return new WaitForSecondsRealtime(40f);
        if (Env("LOBBYUI", "0") == "2")   // a bot added, then taken out through its slot's Remove button
        {
            FrontendPlayerLobby lobby = FindObjectOfType<FrontendPlayerLobby>();
            if (lobby == null) { Logger.LogError("PROBE no lobby"); Done(); yield break; }
            AccessTools.Method(team, "Add").Invoke(null, new object[] { 0u });
            yield return new WaitForSecondsRealtime(2f);
            Logger.LogInfo("PROBE lobby added: server=" + Team17.Online.ServerUserSystem.m_Users.Count + " client=" + Team17.Online.ClientUserSystem.m_Users.Count);
            typeof(FrontendPlayerLobby).GetMethod("OpenOptionsMenuForPlayerslot", All).Invoke(lobby, new object[] { 1 });
            yield return new WaitForSecondsRealtime(1.5f);
            Logger.LogInfo("PROBE lobby remove button active=" + (lobby.m_RemoveButton != null && lobby.m_RemoveButton.activeInHierarchy));
            Shot(Path.Combine(dir, "lobby-bot.png"));
            yield return new WaitForSecondsRealtime(1f);
            lobby.OnRemovePlayer();
            yield return new WaitForSecondsRealtime(2f);
            Logger.LogInfo("PROBE lobby removed: server=" + Team17.Online.ServerUserSystem.m_Users.Count + " client=" + Team17.Online.ClientUserSystem.m_Users.Count);
            Shot(Path.Combine(dir, "lobby-removed.png"));
            yield return new WaitForSecondsRealtime(2f);
            Done();
            yield break;
        }
        if (Env("LOBBYUI", "0") == "1")   // the empty slot's menu on the lobby chalkboard: layout dump and a screenshot
        {
            FrontendPlayerLobby lobby = FindObjectOfType<FrontendPlayerLobby>();
            if (lobby == null) { Logger.LogError("PROBE no lobby"); Done(); yield break; }
            typeof(FrontendPlayerLobby).GetMethod("OpenOptionsMenuForPlayerslot", All).Invoke(lobby, new object[] { 1 });
            yield return new WaitForSecondsRealtime(2f);
            Transform top = lobby.m_OptionsParent.transform;
            for (int up = 0; up < 3 && top.parent != null; up++) top = top.parent;
            var sb = new System.Text.StringBuilder();
            UiDump(top, "", sb);
            Logger.LogInfo("PROBE lobby ui\n" + sb);
            Shot(Path.Combine(dir, "lobby.png"));
            yield return new WaitForSecondsRealtime(2f);
            Done();
            yield break;
        }
        if (s_locals != "") yield return Locals();
        Quiet();   // again: the game applies its own options at boot
        SetBots(bots);
        ServerGameSetup.Mode = GameMode.Party;
        GameSession before = GameUtils.GetGameSession();
        Logger.LogInfo("PROBE session at load: " + (before == null ? "none" : before.TypeSettings == null ? "no type" : before.TypeSettings.Type.ToString())
            + " progress=" + (before != null && before.Progress != null));
        Type messenger = AccessTools.TypeByName("ServerMessenger");
        // a community level (OC2DIYLevel's packs, LIST=1 names them) loads through that mod's own loader, which sets up its session
        Type diy = AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager");
        bool isDiy = s_diy = DiyScenes(diy, Env("LIST", "0") == "1").Contains(scene);
        ServerKitchenFlowControllerBase flow = null;
        // The first load (no game session yet) plays the level's 1-player variant; the second goes through the
        // session's scene directory, as a story or arcade start does, so the bots' variant patch picks the kitchen.
        for (int load = isDiy ? 1 : 0; load < 2; load++)   // OC2DIYLevel's loader sets the session up itself: once is enough
        {
            if (isDiy) diy.GetMethod("LoadLevelServer", All).Invoke(null, new object[] { scene });
            else messenger.GetMethod("LoadLevel", All, null, new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) }, null)
                .Invoke(null, new object[] { scene, GameState.LoadKitchen, true, GameState.RunKitchen });
            Logger.LogInfo("PROBE load " + (load + 1) + " " + scene + " with " + bots + " bots");
            float until = Time.realtimeSinceStartup + 900f;
            ServerKitchenFlowControllerBase old = flow;   // the same scene again: wait for its new kitchen
            flow = null;
            while (Time.realtimeSinceStartup < until)
            {
                HideRejoin();
                string active = SceneManager.GetActiveScene().name;
                if (active == scene)
                {
                    flow = FindObjectOfType<ServerKitchenFlowControllerBase>();
                    if (flow != null && flow != old && flow.InRound) break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (flow == null || !flow.InRound) { Logger.LogError("PROBE no round"); Done(); yield break; }
        }
        Logger.LogInfo("PROBE players=" + Team17.Online.ServerUserSystem.m_Users.Count + " chopsPerSlice=" + GameUtils.GetWorkableChopsPerSlice());   // 1 alone too, with OneChefAlone
        if (levelBots)   // as SlotPicker's ADD BOT does: a bot on a chef nobody plays (SlotPicker kept it), no reload
        {
            Type spares = AccessTools.TypeByName("SlotPicker.Spares");
            uint chef = spares != null ? (uint)AccessTools.Method(spares, "Take").Invoke(null, null) : 0u;
            object added = chef != 0 ? AccessTools.Method(team, "AddLevelBot").Invoke(null, new object[] { chef }) : null;
            yield return new WaitForSecondsRealtime(1f);
            if (spares != null) AccessTools.Method(spares, "Release").Invoke(null, new object[] { null });   // the screen's end
            yield return new WaitForSecondsRealtime(0.5f);
            GameObject go = chef != 0 ? Team17.Online.Multiplayer.Messaging.EntitySerialisationRegistry.GetEntry(chef).m_GameObject : null;
            Logger.LogInfo("PROBE AddLevelBot chef=" + chef + " added=" + (added != null) + " players=" + Team17.Online.ServerUserSystem.m_Users.Count
                + " clientPlayers=" + Team17.Online.ClientUserSystem.m_Users.Count + " providers=" + PlayerIDProvider.s_AllProviders.Count
                + " chefs=" + FindObjectsOfType<PlayerControls>().Length + " shown=" + (go != null && go.GetComponentsInChildren<Renderer>().Any(r => r.enabled))
                + " id=" + (go != null ? go.GetComponent<PlayerIDProvider>().GetID().ToString() : "-") + " tag=" + (go != null ? go.tag : "-"));
            object results = FindObjectOfType<ClientCampaignFlowController>();   // Stars.cs: the bot counts for the stars
            if (results != null) Logger.LogInfo("PROBE stars with the bot: " + string.Join(" ", new[] { 1000, 3000, 7000, 9000, 12000 }.Select(
                p => p + "=" + typeof(ClientCampaignFlowController).GetMethod("GetStarRating", All).Invoke(results, new object[] { p })).ToArray()));
        }
        if (s_locals != "") { yield return LocalsRound(); Done(); yield break; }
        GameSession session = GameUtils.GetGameSession();
        var variant = session != null ? session.LevelSettings.SceneDirectoryVarientEntry : null;
        if (variant == null || (variant.PlayerCount != 1 + bots && variant.PlayerCount != Team17.Online.ServerUserSystem.m_Users.Count)) Logger.LogError("PROBE wrong variant: " + (variant != null ? variant.PlayerCount : -1) + " players for 1 + " + bots + " bots");
        Logger.LogInfo("PROBE round on, chefs=" + FindObjectsOfType<PlayerControls>().Length + " variant players=" + (variant != null ? variant.PlayerCount : -1)
            + " type=" + (session != null && session.TypeSettings != null ? session.TypeSettings.Type.ToString() : "?") + " chopsPerSlice=" + GameUtils.GetWorkableChopsPerSlice() + " fps=" + (1f / Time.smoothDeltaTime).ToString("F0") + " vsync=" + QualitySettings.vSyncCount
            + " focus=" + Application.isFocused + " screen=" + Screen.width + "x" + Screen.height + " quality=" + QualitySettings.GetQualityLevel() + " volume=" + AudioListener.volume);
        foreach (PickupItemSpawner sp in FindObjectsOfType<PickupItemSpawner>())   // what each crate's prefab is made of
        {
            GameObject pf = sp.m_itemPrefab;
            string parts = "";
            if (pf != null) foreach (Component c in pf.GetComponentsInChildren<Component>(true)) if (c != null && !(c is Transform) && !(c is Renderer) && !(c is MeshFilter)) parts += " " + c.GetType().Name + (c.gameObject != pf ? "@" + c.gameObject.name : "");
            Logger.LogInfo("PROBE crate " + sp.name + " gives " + (pf != null ? pf.name : "null") + ":" + parts);
        }
        // the level-variant patch: what a one-player load would get for this scene now that bots are counted
        foreach (SceneDirectoryData dirData in Resources.FindObjectsOfTypeAll<SceneDirectoryData>())
            foreach (SceneDirectoryData.SceneDirectoryEntry e in dirData.Scenes)
            {
                if (Env("LIST", "0") == "1" && e != null && e.SceneVarients != null)   // every kitchen, to pick test levels
                    Logger.LogInfo("PROBE scene " + dirData.name + " " + e.World + " " + e.Theme + " " + e.Label + ": "
                        + string.Join(" ", e.SceneVarients.Where(v => v != null).Select(v => v.PlayerCount + "=" + v.SceneName).ToArray()));
                if (e != null && e.SceneVarients != null && e.SceneVarients.Any(v => v != null && v.SceneName == scene))
                {
                    var one = e.GetSceneVarient(1);
                    Logger.LogInfo("PROBE variant for 1 player now: players=" + (one != null ? one.PlayerCount : -1)
                        + " of " + string.Join(",", e.SceneVarients.Select(v => v.PlayerCount.ToString()).ToArray()));
                }
            }
        chefs = FindObjectsOfType<PlayerControls>();
        PlayerControls any = chefs.FirstOrDefault(c => c.PlayerIDProvider.GetID() != PlayerInputLookup.Player.One) ?? chefs[0];
        PlayerControls.MovementData mv = any.Movement;
        Logger.LogInfo("PROBE chef: run=" + mv.RunSpeed + " dash=" + mv.DashSpeed + " for=" + mv.DashTime + " cooldown=" + mv.DashCooldown + " max=" + mv.MaxSpeed + " turn=" + mv.TurnSpeed
            + " bump=" + mv.DashImpactData.Multiplier + "x" + mv.DashImpactData.Time + "s pickupDelay=" + any.m_pickupDelay + " fixed=" + Time.fixedDeltaTime);
        if (Env("HUMAN", "") == "bot") AccessTools.Method(AccessTools.TypeByName("ChefBots.Takeover"), "Leave").Invoke(null, new object[] { PlayerInputLookup.Player.One });
        Time.captureFramerate = Fps;
        Application.targetFrameRate = 2 * Fps;   // at most twice as fast as life
        playing = true;
        float real = Time.realtimeSinceStartup, watched = 0f, hidden = 0f;
        float start = s_start = Time.time, next = 0f;
        s_trace = new StreamWriter(Path.Combine(dir, "trace.tsv"));
        float[] shots = { 8f, 30f, 60f, 100f, 140f };
        int shot = 0;
        float fireAt = float.Parse(Env("FIRE", "0"));   // seconds into the round to set a counter on fire (0: never)
        ServerFlammable burning = null;
        float fireStart = 0f;
        while (flow != null && flow.InRound && Time.time - start < seconds)
        {
            float t = Time.time - start;
            Chefs();
            if (t >= next) { next += 5f; State(flow, t); }
            if (fireAt > 0f && t >= fireAt && burning == null)
            {
                foreach (ServerFlammable f in FindObjectsOfType<ServerFlammable>())
                    if (f.GetComponent<ServerAttachStation>() != null && f.GetComponent<ServerAttachStation>().InspectItem() == null) { burning = f; break; }
                if (burning != null) { burning.Ignite(); fireStart = t; Logger.LogInfo("PROBE fire on " + burning.name + " at " + burning.transform.position.ToString("F1")); }
                else fireAt = 0f;
            }
            if (burning != null && fireStart > 0f && !burning.OnFire() && ServerFlammable.GetAllOnFire().Count() == 0)
            {
                Logger.LogInfo("PROBE fire out after " + Mathf.RoundToInt(t - fireStart) + "s");
                fireStart = 0f;
            }
            if (shot < shots.Length && t >= shots[shot])
            {
                Shot(Path.Combine(dir, "shot" + shot + "_" + Mathf.RoundToInt(t) + "s.png"));
                shot++;
            }
            if (Away) AwayStep(t);
            if (t > 3f && !rayed) { rayed = true; Rays(); }
            if (t >= watched) { watched = t + 0.2f; Fires(t); Falls(t); BeltWatch(t); }
            if (mapAt < mapTimes.Length && t > mapTimes[mapAt]) { mapAt++; Logger.LogInfo("PROBE map at t=" + Mathf.RoundToInt(t)); Map(); }
            if (t >= hidden) { hidden = t + 2f; HideRejoin(); }
            yield return null;
        }
        Time.captureFramerate = 0;
        if (flow != null)
        {
            State(flow, Time.time - start);
            TeamMonitor.TeamScoreStats s = flow.GetMonitorForTeam(TeamID.One).Score;
            Logger.LogInfo("RESULT score=" + s.GetTotalScore() + " delivered=" + s.TotalSuccessfulDeliveries + " failed=" + s_failed + " expired=" + s_expired
                + " stars=" + (variant != null ? variant.GetStarForPoints(s.GetTotalScore(), false) : -1) + " secs=" + Mathf.RoundToInt(Time.time - start) + " fps=" + Mathf.RoundToInt((Time.time - start) * Fps / (Time.realtimeSinceStartup - real)));
            Logger.LogInfo("RESULT gait " + GaitLine(gaits.Where(e => e.Key != null && (int)e.Key.PlayerIDProvider.GetID() != 0).Select(e => e.Value)));
        }
        if (levelBots)   // the level's end with a player added mid-level, then what a scene other than this level does to its bots
        {
            if (flow != null && !flow.InRound)
            {
                yield return new WaitForSecondsRealtime(15f);
                Shot(Path.Combine(dir, "outro.png"));
                yield return new WaitForSecondsRealtime(1f);
            }
        }
        // restarts as the pause menu does them: the bot stays, and the level loads for everybody
        for (int restart = 1; restart <= (screenBots ? 2 : levelBots ? 1 : 0); restart++)
        {
            GameUtils.RequireManager<MultiplayerController>().StopSynchronisation();
            ServerKitchenFlowControllerBase left = FindObjectOfType<ServerKitchenFlowControllerBase>();
            messenger.GetMethod("LoadLevel", All, null, new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) }, null)
                .Invoke(null, new object[] { scene, GameState.LoadKitchen, true, GameState.RunKitchen });
            ServerKitchenFlowControllerBase again = null;
            for (float until = Time.realtimeSinceStartup + 900f; Time.realtimeSinceStartup < until && (again == null || again == left || !again.InRound); )
            {
                yield return new WaitForSecondsRealtime(0.25f);
                again = FindObjectOfType<ServerKitchenFlowControllerBase>();
            }
            var entry = GameUtils.GetGameSession().LevelSettings.SceneDirectoryVarientEntry;
            Logger.LogInfo("PROBE restarted: inRound=" + (again != null && again.InRound) + " players=" + Team17.Online.ServerUserSystem.m_Users.Count + " clientPlayers=" + Team17.Online.ClientUserSystem.m_Users.Count
                + " chefs=" + FindObjectsOfType<PlayerControls>().Length + " variant players=" + entry.PlayerCount + " first star=" + entry.OneStarScore + " stars for 4000=" + typeof(ClientCampaignFlowController).GetMethod("GetStarRating", All).Invoke(FindObjectOfType<ClientCampaignFlowController>(), new object[] { 4000 }) + " chopsPerSlice=" + GameUtils.GetWorkableChopsPerSlice());
            if (again == null || !again.InRound) break;
            yield return new WaitForSecondsRealtime(restart == 1 ? 25f : 3f);
            State(again, restart == 1 ? 25f : 3f);
        }
        Done();
    }

    private void State(ServerKitchenFlowControllerBase flow, float t)
    {
        TeamMonitor.TeamScoreStats s = flow.GetMonitorForTeam(TeamID.One).Score;
        ServerOrderControllerBase orders = flow.GetMonitorForTeam(TeamID.One).OrdersController;
        IList active = AccessTools.Field(typeof(ServerOrderControllerBase), "m_activeOrders").GetValue(orders) as IList;
        string tickets = "";
        if (active != null)
            foreach (object o in active)
            {
                var d = (OrderController.ServerOrderData)o;
                tickets += " " + d.RecipeListEntry.m_order.name + "(" + Mathf.RoundToInt(d.Remaining) + "s)";
            }
        T17InGameFlow game = T17InGameFlow.Instance;   // the bots' pads are dead while a dialog or menu is open: such a run is no measure
        object menu = game != null && game.m_Rootmenu != null ? game.m_Rootmenu.GetCurrentOpenMenu() : null;
        Row("S", s.GetTotalScore().ToString(), s.TotalSuccessfulDeliveries.ToString(), s.TotalMultiplier.ToString(), tickets.Trim(),
            s_think.ElapsedMilliseconds.ToString(), s_thinkMost.ToString("F0"), (1000f * (Time.realtimeSinceStartup - s_thinkRow)).ToString("F0"));
        s_think.Reset();
        s_thinkMost = 0.0;
        s_thinkRow = Time.realtimeSinceStartup;
        Logger.LogInfo("STATE t=" + Mathf.RoundToInt(t) + " score=" + s.GetTotalScore() + " delivered=" + s.TotalSuccessfulDeliveries + " x" + s.TotalMultiplier
            + " failed=" + s_failed + " expired=" + s_expired + (T17DialogBoxManager.HasAnyOpenDialogs() ? " DIALOG-OPEN" : "") + (menu != null ? " MENU-OPEN=" + menu : "")
            + (Application.isFocused ? " FOCUSED" : "") + " tickets:" + tickets);   // focused, the game would read the player's gamepads
        Type team = AccessTools.TypeByName("ChefBots.Team");
        IList bots = team != null ? team.GetField("Bots", All).GetValue(null) as IList : null;
        foreach (PlayerControls c in FindObjectsOfType<PlayerControls>().OrderBy(p => (int)p.PlayerIDProvider.GetID()))
        {
            ServerPlayerAttachmentCarrier carrier = c.GetComponent<ServerPlayerAttachmentCarrier>();
            GameObject held = carrier != null ? carrier.InspectCarriedItem() : null;
            string job = "";
            if (bots != null)
                foreach (object b in bots)
                    if ((PlayerControls)b.GetType().GetField("Chef", All).GetValue(b) == c)
                    {
                        object j = b.GetType().GetField("Job", All).GetValue(b);
                        job = " job=" + (j != null ? j.ToString() : "none");
                        object pad = b.GetType().GetField("Pad", All).GetValue(b);
                        Rigidbody rb = c.GetComponent<Rigidbody>();
                        object mx = pad.GetType().GetField("MoveX", All).GetValue(pad), my = pad.GetType().GetField("MoveY", All).GetValue(pad);
                        job += " BOTDIAG enabled=" + c.enabled + " active=" + c.gameObject.activeInHierarchy + " live=" + pad.GetType().GetMethod("Live", All).Invoke(pad, null)
                            + " installed=" + pad.GetType().GetMethod("Installed", All).Invoke(pad, null) + " under=" + c.GetDirectlyUnderPlayerControl()
                            + " kin=" + (rb != null ? rb.isKinematic.ToString() : "-") + " vel=" + (rb != null ? rb.velocity.ToString("F1") : "-")
                            + " mv=" + mx.GetType().GetField("Amount", All).GetValue(mx) + "," + my.GetType().GetField("Amount", All).GetValue(my)
                            + " phase=" + b.GetType().GetField("phase", All).GetValue(b) + " checking=" + b.GetType().GetField("checking", All).GetValue(b)
                            + " tag=" + c.tag + " id=" + c.PlayerIDProvider.GetID()
                            + " impl=" + (c.GetComponent<ClientPlayerControlsImpl_Default>() != null ? c.GetComponent<ClientPlayerControlsImpl_Default>().enabled.ToString() : "-")
                            + " cols=" + c.GetComponentsInChildren<Collider>().Count(x => x.enabled) + "/" + c.GetComponentsInChildren<Collider>().Length
                            + " parent=" + (c.transform.parent != null ? c.transform.parent.name : "-");
                    }
            Gait g;
            Logger.LogInfo("  CHEF " + c.PlayerIDProvider.GetID() + " at " + c.transform.position.ToString("F1") + " holds=" + (held != null ? held.name : "-")
                + (c.m_bRespawning ? " RESPAWNING" : "") + job + (gaits.TryGetValue(c, out g) ? " " + GaitLine(new[] { g }) : ""));
        }
    }

    private static void UiDump(Transform t, string indent, System.Text.StringBuilder sb)
    {
        RectTransform r = t as RectTransform;
        sb.Append(indent).Append(t.gameObject.activeSelf ? "" : "(off) ").Append(t.name);
        if (r != null) sb.Append(" rect=").Append(r.rect.ToString("F0")).Append(" anchor=").Append(r.anchorMin.ToString("F2")).Append(r.anchorMax.ToString("F2"))
            .Append(" pivot=").Append(r.pivot.ToString("F2")).Append(" pos=").Append(r.anchoredPosition.ToString("F0")).Append(" scale=").Append(r.localScale.ToString("F2"));
        foreach (Component c in t.GetComponents<Component>())
        {
            if (c == null || c is Transform) continue;
            sb.Append(" [").Append(c.GetType().Name);
            var lg = c as UnityEngine.UI.HorizontalOrVerticalLayoutGroup;
            if (lg != null) sb.Append(" spacing=").Append(lg.spacing).Append(" pad=").Append(lg.padding.top).Append("/").Append(lg.padding.bottom).Append(" ctrlH=").Append(lg.childControlHeight).Append(" expH=").Append(lg.childForceExpandHeight);
            var le = c as UnityEngine.UI.LayoutElement;
            if (le != null) sb.Append(" min=").Append(le.minHeight).Append(" pref=").Append(le.preferredHeight).Append(" flex=").Append(le.flexibleHeight).Append(" ignore=").Append(le.ignoreLayout);
            var fit = c as UnityEngine.UI.ContentSizeFitter;
            if (fit != null) sb.Append(" v=").Append(fit.verticalFit);
            sb.Append("]");
        }
        sb.Append("\n");
        if (indent.Length < 24) for (int i = 0; i < t.childCount; i++) UiDump(t.GetChild(i), indent + "  ", sb);
    }

    private void SetBots(int n)
    {
        PluginInfo info;
        if (!Chainloader.PluginInfos.TryGetValue("com.manhl.overcooked2.chefbots", out info)) { Logger.LogError("PROBE ChefBots not loaded"); return; }
        MethodInfo add = AccessTools.Method(AccessTools.TypeByName("ChefBots.Team"), "Add");   // what the lobby's Add bot chef does
        for (int i = 0; i < n; i++) add.Invoke(null, new object[] { 0u });
        Logger.LogInfo("PROBE bots=" + n + " players=" + Team17.Online.ServerUserSystem.m_Users.Count);
    }

    private void Done()
    {
        if (s_trace != null) s_trace.Dispose();
        Logger.LogInfo("PROBE DONE");
        Application.Quit();
    }

    private static void HideRejoin()
    {
        foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            if (g.name == "RejoinUI" && g.scene.name != null && g.activeSelf) g.SetActive(false);
    }

    private void Engage(string pad)
    {
        var flow = StartScreenFlow.Instance;
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow, typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement((ControlPadInput.PadNum)Enum.Parse(typeof(ControlPadInput.PadNum), pad), new EngagmentCircumstances(), cb);
    }
}
