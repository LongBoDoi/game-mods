using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

// Throwaway driver for testing a generated DIY level. Reads BepInEx/probe/steps.txt:
// "seconds|action;action|shot" per line, each run that many seconds after the previous one.
[BepInPlugin("zz.probe.level", "LevelProbe", "0.1.0")]
public class LevelProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private string dir;
    private string[] steps = new string[0];
    private int index;
    private float due = -1f;
    private bool started;
    private static bool topView;
    private static Vector3 topPos; private static Quaternion topRot;

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "steps.txt");
        if (File.Exists(file)) steps = File.ReadAllLines(file).Where(l => l.Trim() != "" && !l.StartsWith("#")).ToArray();
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE " + s.name + " " + m);
        var h = new Harmony("zz.probe.level");
        Type skills = AccessTools.TypeByName("ChefSkills.SkillSelectScreen");
        MethodInfo wrap = skills != null ? AccessTools.Method(skills, "Wrap") : null;
        if (wrap != null) h.Patch(wrap, prefix: new HarmonyMethod(typeof(LevelProbe), "SkipSkills"));
        Camera.onPreCull += c => { if (topView && c != null && c.name == "Camera") { c.transform.position = topPos; c.transform.rotation = topRot; } };
    }

    private static bool SkipSkills(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }

    private void Update()
    {
        if (!started)
        {
            if (SceneManager.GetActiveScene().name != "StartScreen") return;
            started = true;
            due = Time.realtimeSinceStartup + 12f;
        }
        if (index >= steps.Length || Time.realtimeSinceStartup < due) return;
        string[] parts = steps[index].Split('|');
        index++;
        foreach (string raw in parts.Length > 1 ? parts[1].Split(';') : new string[0])
        {
            string a = raw.Trim();
            if (a == "") continue;
            try { Do(a); }
            catch (Exception e) { Logger.LogError("STEP " + a + ": " + e); }
        }
        if (parts.Length > 2 && parts[2].Trim() != "") ScreenCapture.CaptureScreenshot(Path.Combine(dir, parts[2].Trim() + ".png"));
        float wait;
        due = Time.realtimeSinceStartup + (index < steps.Length && float.TryParse(steps[index].Split('|')[0], out wait) ? wait : 3f);
    }

    private void Do(string a)
    {
        Logger.LogInfo("DO " + a);
        if (a.StartsWith("ENGAGE:")) Engage(a.Substring(7));
        else if (a.StartsWith("LOAD:")) AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager").GetMethod("LoadLevelServer", All).Invoke(null, new object[] { a.Substring(5) });
        else if (a == "STATE") Logger.LogInfo("STATE scene=" + SceneManager.GetActiveScene().name + " chefs=" + FindObjectsOfType<PlayerControls>().Length);
        else if (a == "INVENTORY") Inventory();
        else if (a == "CONV") Conv();
        else if (a.StartsWith("BELT:")) Belt(a.Substring(5));
        else if (a == "BELTPOS") foreach (GameObject g in onBelt) Logger.LogInfo("BELTPOS " + (g != null ? g.name + " " + g.transform.position : "gone"));
        else if (a.StartsWith("INFO:")) Info(a.Substring(5));
        else if (a.StartsWith("TOP:")) { var v = a.Substring(4).Split(','); topPos = new Vector3(float.Parse(v[0]), float.Parse(v[1]), float.Parse(v[2])); topRot = Quaternion.Euler(float.Parse(v[3]), 0, 0); topView = true; }
        else if (a == "UNTOP") topView = false;
        else if (a == "PAUSE") { var tm = FindObjectOfType<TimeManager>(); if (tm != null) tm.SetPaused(TimeManager.PauseLayer.Main, true, this); }
        else if (a == "HUDOFF") foreach (Canvas c in FindObjectsOfType<Canvas>()) c.enabled = false;
        else if (a == "GRID") Grid();
        else if (a == "FIRE") { var cfg = GameUtils.GetLevelConfig(); Logger.LogInfo("FIRE config=" + (cfg != null) + " fire=" + (cfg != null && cfg.m_hazardInfo != null && cfg.m_hazardInfo.FireConfigData != null)); }
        else if (a == "QUIRKS") Quirks();
        else if (a == "CHEFS") foreach (PlayerControls pc in FindObjectsOfType<PlayerControls>()) Logger.LogInfo("CHEF " + pc.name + " at " + pc.transform.position);
        else if (a.StartsWith("FALL:")) Fall(a.Substring(5));
        else if (a == "QUIT") { Logger.LogInfo("PROBE DONE"); Application.Quit(); }
        else Logger.LogWarning("unknown " + a);
    }

    // A chef finds the station it faces through the grid, which clamps indexes to +-m_gridHalfSize:
    // a station registered under another cell than the one it stands on can't be used.
    private void Grid()
    {
        int total = 0, bad = 0;
        foreach (StaticGridLocation g in FindObjectsOfType<StaticGridLocation>())
        {
            total++;
            GridManager gm = g.AccessGridManager;
            GridIndex reg = g.GridIndex;
            GridIndex real = gm != null ? gm.GetUnclampedGridLocationFromPos(g.transform.position) : reg;
            bool owner = gm != null && g.IsGridOccupant();
            if (owner && reg.X == real.X && reg.Z == real.Z) continue;
            bad++;
            Logger.LogInfo("GRID bad " + g.name + " at " + g.transform.position + " reg=" + reg.X + "," + reg.Z + " real=" + real.X + "," + real.Z + " owner=" + owner);
        }
        Logger.LogInfo("GRID total=" + total + " bad=" + bad);
    }

    // FALL:<x>,<z> : put the first chef over that (void) spot; CHEFS a few seconds later shows where it respawned.
    private void Fall(string arg)
    {
        string[] v = arg.Split(',');
        PlayerControls pc = FindObjectsOfType<PlayerControls>().OrderBy(p => p.name).First();
        var to = new Vector3(float.Parse(v[0]), 0.5f, float.Parse(v[1]));
        Rigidbody body = pc.GetComponent<Rigidbody>();
        if (body != null) { body.position = to; body.velocity = Vector3.zero; }
        pc.transform.position = to;
        Logger.LogInfo("FALL " + pc.name + " moved to " + to);
    }

    // ChefSkills' per-level quirk points (Pyrophobe off = nothing can burn, Fragile off = closed kitchen...).
    private void Quirks()
    {
        Type lq = AccessTools.TypeByName("ChefSkills.LevelQuirks");
        if (lq == null) { Logger.LogWarning("QUIRKS ChefSkills not loaded"); return; }
        lq.GetMethod("Scan", All).Invoke(null, null);
        Logger.LogInfo("QUIRKS " + lq.GetMethod("Format", All).Invoke(null, null));
    }

    private void Inventory()
    {
        var counts = new System.Collections.Generic.Dictionary<string, int>();
        foreach (Component c in FindObjectsOfType<MonoBehaviour>())
        {
            string n = c.GetType().Name;
            if (n.StartsWith("Server") || n.StartsWith("Client")) continue;
            if (n == "Workstation" || n == "PickupItemSpawner" || n == "CookingStation" || n == "PlateStation" || n == "PlateReturnStation" ||
                n == "CookableContainer" || n == "ConveyorStation" || n == "Teleportal" || n == "WashingStation" || n == "AttachStation" ||
                n == "PlayerControls" || n == "CleanPlateStack" || n == "RubbishBin" || n == "MixingStation" || n == "Plate" || n == "PlayerRespawnBehaviour")
                counts[n] = (counts.ContainsKey(n) ? counts[n] : 0) + 1;
        }
        Logger.LogInfo("INVENTORY " + string.Join(", ", counts.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value).ToArray()));
        foreach (PickupItemSpawner s in FindObjectsOfType<PickupItemSpawner>())
        {
            var f = typeof(PickupItemSpawner).GetField("m_itemPrefab", All);
            var p = f != null ? f.GetValue(s) as GameObject : null;
            Logger.LogInfo("CRATE " + s.transform.position + " " + (p != null ? p.name + (p.GetComponent<IngredientPropertiesComponent>() != null ? "" : " (no IngredientPropertiesComponent)") : "null"));
        }
        var lvl = GameUtils.GetGameSession() != null ? GameUtils.GetGameSession().LevelSettings : null;
        Logger.LogInfo("LEVELSETTINGS " + (lvl != null && lvl.SceneDirectoryVarientEntry != null ? lvl.SceneDirectoryVarientEntry.SceneName : "null"));
    }

    private readonly System.Collections.Generic.List<GameObject> onBelt = new System.Collections.Generic.List<GameObject>();
    // BELT:<ingredient>,<x>,<z> : take one item from that crate and put it on the station nearest (x,z)
    private void Belt(string arg)
    {
        string[] v = arg.Split(',');
        var want = new Vector3(float.Parse(v[1]), 0, float.Parse(v[2]));
        ICarrier carrier = null;
        foreach (PlayerControls pc in FindObjectsOfType<PlayerControls>())
            foreach (MonoBehaviour m in pc.GetComponents<MonoBehaviour>()) if (m is ICarrier && m is ICarrierPlacement) { carrier = (ICarrier)m; break; }
        ServerPickupItemSpawner spawner = null;
        foreach (PickupItemSpawner s in FindObjectsOfType<PickupItemSpawner>())
        {
            var p = typeof(PickupItemSpawner).GetField("m_itemPrefab", All).GetValue(s) as GameObject;
            if (p != null && p.name == v[0]) spawner = s.GetComponent<ServerPickupItemSpawner>();
        }
        ServerAttachStation best = null; float bd = 99f;
        foreach (ServerAttachStation st in FindObjectsOfType<ServerAttachStation>())
        {
            float d = Vector3.Distance(new Vector3(st.transform.position.x, 0, st.transform.position.z), want);
            if (d < bd) { bd = d; best = st; }
        }
        Logger.LogInfo("BELT carrier=" + (carrier != null) + " spawner=" + (spawner != null) + " station=" + (best != null ? best.name + " " + best.transform.position : "null"));
        spawner.HandlePickup(carrier, Vector2.zero);
        GameObject item = ((ICarrierPlacement)carrier).TakeItem();
        best.AddItem(item, Vector2.zero, default(PlacementContext));
        onBelt.Add(item);
        Logger.LogInfo("BELT placed " + item.name + " at " + item.transform.position);
    }

    private void Info(string scene)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
        Type t = asm.GetType("LevelEditorStub.LevelInfoSO");
        if (t == null) continue;
        Logger.LogInfo("INFO type from " + asm.FullName + " " + asm.Location);
        foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(t))
        {
            if ((string)t.GetField("sceneName").GetValue(o) != scene) continue;
            var recs = (UnityEngine.Object[])t.GetField("recipes").GetValue(o);
            Logger.LogInfo("INFO " + o.name + " recipes=" + string.Join(", ", recs.Select(r => r == null ? "NULL" : r.name + "/" + r.GetType().Name).ToArray()));
        }
        }
    }

    private void Conv()
    {
        foreach (MonoBehaviour m in FindObjectsOfType<MonoBehaviour>())
        {
            string n = m.GetType().Name;
            if (n != "ConveyorStation" && n != "Teleportal") continue;
            var sb = new System.Text.StringBuilder(n + " " + m.transform.position + " fwd=" + m.transform.forward);
            foreach (FieldInfo f in m.GetType().GetFields(All))
            {
                object v = null; try { v = f.GetValue(m); } catch { }
                if (v is Component) sb.Append(" " + f.Name + "=" + ((Component)v).transform.position);
                else if (v is float || v is bool || v is int || v is Enum) sb.Append(" " + f.Name + "=" + v);
            }
            Logger.LogInfo("CONV " + sb);
        }
    }

    private void Engage(string pad)
    {
        var flow = StartScreenFlow.Instance;
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow, typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement((ControlPadInput.PadNum)Enum.Parse(typeof(ControlPadInput.PadNum), pad), new EngagmentCircumstances(), cb);
    }
}
