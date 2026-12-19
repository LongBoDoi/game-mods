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

// Throwaway driver for watching ChefBots play on the Mac game: engages pad One, sets the bot count, loads a
// kitchen (Party mode), logs every chef's job and the score every few seconds, takes screenshots, and quits
// when the round ends or after SECONDS. Settings come from the environment: SCENE, BOTS, SECONDS.
[BepInPlugin("zz.probe.chefbots", "BotProbe", "0.1.0")]
public class BotProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int s_failed, s_expired;
    private readonly Dictionary<PlayerControls, List<KeyValuePair<float, Vector3>>> trail = new Dictionary<PlayerControls, List<KeyValuePair<float, Vector3>>>();
    private readonly HashSet<PlayerControls> falling = new HashSet<PlayerControls>();

    private int mapAt;
    private float[] mapTimes = Env("MAP", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => float.Parse(x)).ToArray();   // MAP=2,90: grid dumps at those seconds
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
        foreach (Travelator b in FindObjectsOfType<Travelator>())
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
        foreach (PlayerControls c in FindObjectsOfType<PlayerControls>())
        {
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
        foreach (PlayerControls c in FindObjectsOfType<PlayerControls>())
        {
            List<KeyValuePair<float, Vector3>> list;
            if (!trail.TryGetValue(c, out list)) trail[c] = list = new List<KeyValuePair<float, Vector3>>();
            if (lowest == float.MaxValue) lowest = FindObjectsOfType<PlayerControls>().Min(x => x.transform.position.y);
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

    private static string Env(string name, string fallback)
    {
        string v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }

    private void Awake()
    {
        if (Env("CHEFBOTS_PROBE", "") != "1") return;   // only run.sh and run.ps1 set it: a probe a killed run left installed never takes over another launch
        s_log = Logger;
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        Directory.CreateDirectory(dir);
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE " + s.name);
        var h = new Harmony("zz.probe.chefbots");
        foreach (string screen in new[] { "ChefSkills.SkillSelectScreen", "SlotPicker.SlotScreen" })
        {
            Type t = AccessTools.TypeByName(screen);
            MethodInfo wrap = t != null ? AccessTools.Method(t, "Wrap") : null;
            if (wrap != null) h.Patch(wrap, prefix: new HarmonyMethod(typeof(BotProbe), "Skip"));
        }
        h.Patch(AccessTools.Method(typeof(T17InGameFlow), "OpenPauseMenu"), prefix: new HarmonyMethod(typeof(BotProbe), "NoPause"));
        h.Patch(AccessTools.Method(typeof(ServerKitchenFlowControllerBase), "OnFailedDelivery"), postfix: new HarmonyMethod(typeof(BotProbe), "Failed"));
        h.Patch(AccessTools.Method(typeof(ServerKitchenFlowControllerBase), "OnOrderExpired"), postfix: new HarmonyMethod(typeof(BotProbe), "Expired"));
        QualitySettings.vSyncCount = 0;   // a locked Mac screen would pace a vsynced game at ~4 fps
        Application.targetFrameRate = 60;
        Application.runInBackground = true;   // Windows: keeps playing while another window has the focus
        StartCoroutine(Run());
    }

    private static bool Skip(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }
    private static bool NoPause() { return false; }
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
    }
    private static void Expired() { s_expired++; s_log.LogWarning("PROBE order expired"); }

    private IEnumerator Run()
    {
        string scene = Env("SCENE", "s_sushi_1_1");
        int bots = int.Parse(Env("BOTS", "3"));
        float seconds = float.Parse(Env("SECONDS", "200"));
        while (SceneManager.GetActiveScene().name != "StartScreen") yield return null;
        yield return new WaitForSecondsRealtime(12f);
        Engage("One");
        Logger.LogInfo("PROBE engaged");
        yield return new WaitForSecondsRealtime(40f);
        QualitySettings.vSyncCount = 0;   // again: the game applies its own options at boot
        Application.targetFrameRate = 60;
        SetBots(bots);
        ServerGameSetup.Mode = GameMode.Party;
        GameSession before = GameUtils.GetGameSession();
        Logger.LogInfo("PROBE session at load: " + (before == null ? "none" : before.TypeSettings == null ? "no type" : before.TypeSettings.Type.ToString())
            + " progress=" + (before != null && before.Progress != null));
        Type messenger = AccessTools.TypeByName("ServerMessenger");
        ServerKitchenFlowControllerBase flow = null;
        // The first load (no game session yet) plays the level's 1-player variant; the second goes through the
        // session's scene directory, as a story or arcade start does, so the bots' variant patch picks the kitchen.
        for (int load = 0; load < 2; load++)
        {
            messenger.GetMethod("LoadLevel", All, null, new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) }, null)
                .Invoke(null, new object[] { scene, GameState.LoadKitchen, true, GameState.RunKitchen });
            Logger.LogInfo("PROBE load " + (load + 1) + " " + scene + " with " + bots + " bots");
            float until = Time.realtimeSinceStartup + 150f;
            ServerKitchenFlowControllerBase old = flow;   // the same scene again: wait for its new kitchen
            flow = null;
            while (Time.realtimeSinceStartup < until)
            {
                HideRejoin();
                if (SceneManager.GetActiveScene().name == scene)
                {
                    flow = FindObjectOfType<ServerKitchenFlowControllerBase>();
                    if (flow != null && flow != old && flow.InRound) break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (flow == null || !flow.InRound) { Logger.LogError("PROBE no round"); Done(); yield break; }
        }
        GameSession session = GameUtils.GetGameSession();
        var variant = session != null ? session.LevelSettings.SceneDirectoryVarientEntry : null;
        if (variant == null || variant.PlayerCount != 1 + bots) Logger.LogError("PROBE wrong variant: " + (variant != null ? variant.PlayerCount : -1) + " players for 1 + " + bots + " bots");
        Logger.LogInfo("PROBE round on, chefs=" + FindObjectsOfType<PlayerControls>().Length + " variant players=" + (variant != null ? variant.PlayerCount : -1)
            + " type=" + (session != null && session.TypeSettings != null ? session.TypeSettings.Type.ToString() : "?") + " chopsPerSlice=" + GameUtils.GetWorkableChopsPerSlice() + " fps=" + (1f / Time.smoothDeltaTime).ToString("F0") + " vsync=" + QualitySettings.vSyncCount);
        foreach (PickupItemSpawner sp in FindObjectsOfType<PickupItemSpawner>())   // what each crate's prefab is made of
        {
            GameObject pf = sp.m_itemPrefab;
            string parts = "";
            if (pf != null) foreach (Component c in pf.GetComponentsInChildren<Component>(true)) if (!(c is Transform) && !(c is Renderer) && !(c is MeshFilter)) parts += " " + c.GetType().Name + (c.gameObject != pf ? "@" + c.gameObject.name : "");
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
        playing = true;
        float start = Time.realtimeSinceStartup, next = 0f;
        float[] shots = { 8f, 30f, 60f, 100f, 140f };
        int shot = 0;
        float fireAt = float.Parse(Env("FIRE", "0"));   // seconds into the round to set a counter on fire (0: never)
        ServerFlammable burning = null;
        float fireStart = 0f;
        while (flow != null && flow.InRound && Time.realtimeSinceStartup - start < seconds)
        {
            float t = Time.realtimeSinceStartup - start;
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
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "shot" + shot + "_" + Mathf.RoundToInt(t) + "s.png"));
                shot++;
            }
            if (t > 3f && !rayed) { rayed = true; Rays(); }
            Fires(t);
            Falls(t);
            if (mapAt < mapTimes.Length && t > mapTimes[mapAt]) { mapAt++; Logger.LogInfo("PROBE map at t=" + Mathf.RoundToInt(t)); Map(); }
            BeltWatch(t);
            HideRejoin();
            yield return null;
        }
        if (flow != null)
        {
            State(flow, Time.realtimeSinceStartup - start);
            TeamMonitor.TeamScoreStats s = flow.GetMonitorForTeam(TeamID.One).Score;
            Logger.LogInfo("RESULT score=" + s.GetTotalScore() + " delivered=" + s.TotalSuccessfulDeliveries + " failed=" + s_failed + " expired=" + s_expired
                + " stars=" + (variant != null ? variant.GetStarForPoints(s.GetTotalScore(), false) : -1) + " secs=" + Mathf.RoundToInt(Time.realtimeSinceStartup - start));
            Logger.LogInfo("RESULT gait " + GaitLine(gaits.Where(e => e.Key != null && (int)e.Key.PlayerIDProvider.GetID() != 0).Select(e => e.Value)));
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
        Logger.LogInfo("STATE t=" + Mathf.RoundToInt(t) + " score=" + s.GetTotalScore() + " delivered=" + s.TotalSuccessfulDeliveries + " x" + s.TotalMultiplier
            + " failed=" + s_failed + " expired=" + s_expired + (T17DialogBoxManager.HasAnyOpenDialogs() ? " DIALOG-OPEN" : "") + (menu != null ? " MENU-OPEN=" + menu : "") + " tickets:" + tickets);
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
                    }
            Gait g;
            Logger.LogInfo("  CHEF " + c.PlayerIDProvider.GetID() + " at " + c.transform.position.ToString("F1") + " holds=" + (held != null ? held.name : "-")
                + (c.m_bRespawning ? " RESPAWNING" : "") + job + (gaits.TryGetValue(c, out g) ? " " + GaitLine(new[] { g }) : ""));
        }
    }

    private void SetBots(int n)
    {
        PluginInfo info;
        if (!Chainloader.PluginInfos.TryGetValue("com.manhl.overcooked2.chefbots", out info)) { Logger.LogError("PROBE ChefBots not loaded"); return; }
        foreach (ConfigDefinition d in info.Instance.Config.Keys)
            if (d.Key == "Bots") info.Instance.Config[d].BoxedValue = n;
        Logger.LogInfo("PROBE bots=" + n);
        // the game's own camera, so screenshots show the whole kitchen (the probe of probe 2 saw ChefCam leave bots out)
        if (Chainloader.PluginInfos.TryGetValue("com.manhl.overcooked2.chefcam", out info))
            foreach (ConfigDefinition d in info.Instance.Config.Keys)
                if (d.Key == "Enabled") info.Instance.Config[d].BoxedValue = false;
    }

    private void Done()
    {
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
