using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

// Throwaway driver for checking ChefCam on the Mac game. Reads BepInEx/probe/steps.txt:
// "seconds|action;action|shot" per line, each run that many seconds after the previous one.
[BepInPlugin("zz.probe.chefcam", "CamProbe", "0.1.0")]
public class CamProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private string dir;
    private string[] steps = new string[0];
    private int index;
    private float due = -1f;
    private bool started;

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "steps.txt");
        if (File.Exists(file)) steps = File.ReadAllLines(file).Where(l => l.Trim() != "" && !l.StartsWith("#")).ToArray();
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE " + s.name + " " + m);
        var h = new Harmony("zz.probe.chefcam");
        foreach (string screen in new[] { "ChefSkills.SkillSelectScreen", "SlotPicker.SlotScreen" })
        {
            Type t = AccessTools.TypeByName(screen);
            MethodInfo wrap = t != null ? AccessTools.Method(t, "Wrap") : null;
            if (wrap != null) h.Patch(wrap, prefix: new HarmonyMethod(typeof(CamProbe), "Skip"));
        }
    }

    private static bool Skip(System.Collections.IEnumerator original, ref System.Collections.IEnumerator __result) { __result = original; return false; }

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
        else if (a.StartsWith("SET:")) Set(a.Substring(4));
        else if (a == "DUMP") Dump();
        else if (a == "CHEFS") foreach (PlayerControls pc in FindObjectsOfType<PlayerControls>()) Logger.LogInfo("CHEF " + pc.name + " at " + pc.transform.position);
        else if (a.StartsWith("MOVE:")) Move(a.Substring(5));
        else if (a == "QUIT") { Logger.LogInfo("PROBE DONE"); Application.Quit(); }
        else Logger.LogWarning("unknown " + a);
    }

    // SET:EveryChef=true / SET:Enabled=false : a ChefCam setting, as MOD Settings would change it.
    private void Set(string arg)
    {
        string[] kv = arg.Split('=');
        Type plugin = AccessTools.TypeByName("ChefCam.Plugin");
        // Name[i] picks from an array of entries (Distance[1] = player 2's camera distance).
        int at = kv[0].IndexOf('[');
        object entry = plugin.GetField(at < 0 ? kv[0] : kv[0].Substring(0, at), All).GetValue(null);
        if (at >= 0) entry = ((Array)entry).GetValue(int.Parse(kv[0].Substring(at + 1).TrimEnd(']')));
        PropertyInfo boxed = entry.GetType().GetProperty("BoxedValue");
        Type type = entry.GetType().GetGenericArguments()[0];
        boxed.SetValue(entry, type.IsEnum ? Enum.Parse(type, kv[1]) : Convert.ChangeType(kv[1], type), null);
        Logger.LogInfo("SET " + arg);
    }

    // MOVE:<chef index>,<dx>,<dz> : shifts a chef (by name order) that far, to check the views follow.
    private void Move(string arg)
    {
        string[] v = arg.Split(',');
        PlayerControls pc = FindObjectsOfType<PlayerControls>().OrderBy(p => p.name).ElementAt(int.Parse(v[0]));
        Vector3 to = pc.transform.position + new Vector3(float.Parse(v[1]), 0f, float.Parse(v[2]));
        Rigidbody body = pc.GetComponent<Rigidbody>();
        if (body != null) { body.position = to; body.velocity = Vector3.zero; }
        pc.transform.position = to;
        Logger.LogInfo("MOVE " + pc.name + " to " + to);
    }

    private void Dump()
    {
        var sb = new StringBuilder();
        sb.Append("DUMP main=" + (Camera.main != null ? PathOf(Camera.main.transform) : "none") + " displays=" + Display.displays.Length + "\n");
        foreach (Camera c in Camera.allCameras.OrderBy(c => c.depth))
            sb.Append("  CAM " + PathOf(c.transform) + " depth=" + c.depth + " rect=" + c.rect + " display=" + c.targetDisplay + " mask=" + c.cullingMask
                + " rt=" + (c.targetTexture != null) + " pos=" + c.transform.position + " parts=" + string.Join(",", c.GetComponents<Component>().Select(x => x.GetType().Name).ToArray()) + "\n");
        foreach (Canvas c in FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas).OrderBy(c => c.sortingOrder))
            sb.Append("  CANVAS " + PathOf(c.transform) + " mode=" + c.renderMode + " cam=" + (c.worldCamera != null ? c.worldCamera.name : "-") + " order=" + c.sortingOrder
                + " layer=" + c.gameObject.layer + " nodes=" + c.GetComponentsInChildren<Transform>(true).Length + " size=" + ((RectTransform)c.transform).rect.size + "\n");
        Logger.LogInfo(sb.ToString());
    }

    private static string PathOf(Transform t)
    {
        string p = t.name;
        for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
        return p;
    }

    private void Engage(string pad)
    {
        var flow = StartScreenFlow.Instance;
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow, typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement((ControlPadInput.PadNum)Enum.Parse(typeof(ControlPadInput.PadNum), pad), new EngagmentCircumstances(), cb);
    }
}
