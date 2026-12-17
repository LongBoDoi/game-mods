using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;

// Test driver for The Last Frontier, installed only by probe/run.sh. Reads BepInEx/frontier-probe/steps.txt,
// one command per line ("#" comments), runs them in order and ends with "PROBE DONE fails=<n>" in the log.
// Commands: LOADLF homestead|world [timeout] | SCENE <place> [timeout] (chef 0 is there) | WAIT <s> | SHOT <name> | TOP <name>
//           | MENU (engage pad One at the start screen: the main menu) | DUMP <name> (front-end hierarchy to <name>.txt)
//           | LF <method> <args...> | EXPECT <substring> | EXPECTRE <regex> | QUIT
[BepInPlugin("zz.probe.lastfrontier", "FrontierProbe", "0.1.0")]
public class FrontierProbe : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const float StepGap = 0.5f;
    private const float EngageSettle = 40f;   // seconds the CustomLevels probe proved enough between engaging and loading
    private const float StartScreenLimit = 180f;
    private const float DefaultSceneTimeout = 180f;

    private string dir;
    private string[] steps = new string[0];
    private bool started;
    private string last = "";
    private int fails;
    private Type api;

    private Camera topCam;
    private Vector3 topPos;
    private Quaternion topRot;
    private float topFar;
    private float topFarWas;
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "frontier-probe");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "steps.txt");
        if (File.Exists(file)) steps = File.ReadAllLines(file);
        else Logger.LogError("PROBE no steps file at " + file);
        SceneManager.sceneLoaded += (s, m) => Logger.LogInfo("SCENE loaded " + s.name);
        Camera.onPreCull += PreCull;
    }

    private void PreCull(Camera c)
    {
        if (c == null || c != topCam) return;
        c.transform.position = topPos;
        c.transform.rotation = topRot;
        if (c.farClipPlane < topFar) c.farClipPlane = topFar;
    }

    private void Update()
    {
        if (started) return;
        if (SceneManager.GetActiveScene().name == "StartScreen")
        {
            started = true;
            StartCoroutine(Run());
        }
        else if (Time.realtimeSinceStartup > StartScreenLimit)
        {
            started = true;
            Fail(0, "start", "the game never reached StartScreen (active scene: " + SceneManager.GetActiveScene().name + ")");
            Finish();
        }
    }

    private IEnumerator Run()
    {
        Logger.LogInfo("PROBE start, " + steps.Length + " lines");
        yield return new WaitForSecondsRealtime(12f);
        if (steps.Length == 0) Fail(0, "steps", "no steps to run");
        for (int i = 0; i < steps.Length; i++)
        {
            string line = steps[i].Trim();
            if (line == "" || line.StartsWith("#")) continue;
            if (line == "QUIT") break;
            int n = i + 1;
            Logger.LogInfo("STEP " + n + ": " + line);
            IEnumerator e = Step(n, line);
            while (true)
            {
                bool more;
                try { more = e.MoveNext(); }
                catch (Exception ex) { Fail(n, line, ex.ToString()); more = false; }
                if (!more) break;
                yield return e.Current;
            }
            EndTop();
            yield return new WaitForSecondsRealtime(StepGap);
        }
        Finish();
    }

    private void Finish()
    {
        Logger.LogInfo("PROBE DONE fails=" + fails);
        Application.Quit();
    }

    private IEnumerator Step(int n, string line)
    {
        string[] w = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        string rest = line.Substring(w[0].Length).Trim();
        switch (w[0])
        {
            case "WAIT":
                yield return new WaitForSecondsRealtime(Num(w, 1, 1f));
                break;
            case "SHOT":
                Shot(Arg(w, 1));
                yield return null;
                yield return null;
                break;
            case "TOP":
                IEnumerator top = Top(n, line, Arg(w, 1));
                while (top.MoveNext()) yield return top.Current;
                break;
            case "LOADLF":
                IEnumerator load = LoadLf(n, line, Arg(w, 1), Num(w, 2, DefaultSceneTimeout));
                while (load.MoveNext()) yield return load.Current;
                break;
            case "SCENE":
                IEnumerator scene = WaitScene(n, line, Arg(w, 1), Num(w, 2, DefaultSceneTimeout));
                while (scene.MoveNext()) yield return scene.Current;
                break;
            case "MENU":
                if (SceneManager.GetActiveScene().name != "StartScreen") { Fail(n, line, "not at the start screen"); break; }
                Engage();
                yield return new WaitForSecondsRealtime(EngageSettle);
                break;
            case "DUMP":
                Dump(Arg(w, 1));
                break;
            case "LF":
                bool ok;
                last = Call(Arg(w, 1), w.Skip(2).ToArray(), out ok);
                Logger.LogInfo("LF " + w[1] + " -> " + last);
                if (!ok) Fail(n, line, last);
                break;
            case "EXPECT":
                if (last.Contains(rest)) Logger.LogInfo("EXPECT ok: " + rest);
                else Fail(n, line, "the last LF result lacks it: " + last);
                break;
            case "EXPECTRE":
                if (Regex.IsMatch(last, rest)) Logger.LogInfo("EXPECTRE ok: " + rest);
                else Fail(n, line, "the last LF result does not match: " + last);
                break;
            default:
                Fail(n, line, "unknown command");
                break;
        }
    }

    private static string Arg(string[] w, int i)
    {
        if (i >= w.Length) throw new ArgumentException("missing argument " + i);
        return w[i];
    }

    private static float Num(string[] w, int i, float fallback)
    {
        return i < w.Length ? float.Parse(w[i], CultureInfo.InvariantCulture) : fallback;
    }

    private void Fail(int n, string line, string reason)
    {
        fails++;
        Logger.LogError("PROBE FAIL step " + n + " [" + line + "]: " + reason);
        try { Shot("fail_" + n); } catch (Exception e) { Logger.LogError("PROBE fail shot: " + e.Message); }
    }

    private void Shot(string name)
    {
        string file = Path.Combine(dir, Path.GetFileName(name) + ".png");
        ScreenCapture.CaptureScreenshot(file);
        Logger.LogInfo("SHOT " + file);
    }

    // The one-world level holds every place; a fresh campaign starts everyone at the Homestead.
    private const string World = "s_lf_world";

    private IEnumerator LoadLf(int n, string line, string key, float timeout)
    {
        string scene = World;
        if (key != "homestead" && key != "world") { Fail(n, line, "LOADLF starts at the Homestead (homestead or world); travel with LF TravelTo"); yield break; }
        if (SceneManager.GetActiveScene().name == "StartScreen")
        {
            Engage();
            Logger.LogInfo("LOADLF engaged pad One, settling " + EngageSettle + " s");
            yield return new WaitForSecondsRealtime(EngageSettle);
        }
        else
        {
            // Same teardown as a host-driven scene change (LevelBrowser/SkipLevel.cs).
            var multiplayer = GameUtils.RequireManager<MultiplayerController>();
            if (multiplayer != null) multiplayer.StopSynchronisation();
        }
        Type mgr = FindType("OC2DIYLevel.DIYLevelAssetBundleManager");
        MethodInfo loader = mgr != null ? mgr.GetMethod("LoadLevelServer", All, null, new[] { typeof(string) }, null) : null;
        if (loader == null) { Fail(n, line, "OC2DIYLevel.DIYLevelAssetBundleManager.LoadLevelServer not found"); yield break; }
        Logger.LogInfo("LOADLF LoadLevelServer(" + scene + ")");
        loader.Invoke(null, new object[] { scene });
        IEnumerator wait = WaitScene(n, line, key, timeout);
        while (wait.MoveNext()) yield return wait.Current;
    }

    // Ready = the scene is active and Frontier has bound its stations (DebugApi.Stations lists "kind:id@x,z"),
    // and chef 0 stands in place <key> ("world": anywhere).
    private IEnumerator WaitScene(int n, string line, string key, float timeout)
    {
        string scene = World;
        float start = Time.realtimeSinceStartup;
        while (SceneManager.GetActiveScene().name != scene)
        {
            if (Time.realtimeSinceStartup - start > timeout)
            {
                Fail(n, line, scene + " not active after " + timeout + " s (active: " + SceneManager.GetActiveScene().name + ")");
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
        Logger.LogInfo("SCENE active " + scene + " after " + (int)(Time.realtimeSinceStartup - start) + " s");
        while (true)
        {
            bool ok;
            string r = Call("Stations", new string[0], out ok);
            if (ok && r.Contains("@")) break;
            if (Time.realtimeSinceStartup - start > timeout)
            {
                Fail(n, line, "Frontier did not bind stations in " + scene + " within " + timeout + " s (Stations: " + r + ")");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
        while (key != "world")
        {
            bool ok;
            string r = Call("Where", new[] { "0" }, out ok);
            if (ok && r == "ok place=" + key) break;
            if (Time.realtimeSinceStartup - start > timeout)
            {
                Fail(n, line, "chef 0 is not in " + key + " within " + timeout + " s (Where: " + r + ")");
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
        Logger.LogInfo("SCENE ready " + scene + (key != "world" ? " in " + key : "") + " after " + (int)(Time.realtimeSinceStartup - start) + " s");
    }

    private IEnumerator Top(int n, string line, string name)
    {
        Camera c = GameCamera();
        if (c == null) { Fail(n, line, "no game camera"); yield break; }
        bool any = false;
        var b = new Bounds();
        foreach (StaticGridLocation g in FindObjectsOfType<StaticGridLocation>()) Grow(ref b, ref any, g.transform.position);
        foreach (PlayerControls p in FindObjectsOfType<PlayerControls>()) Grow(ref b, ref any, p.transform.position);
        if (!any) { Fail(n, line, "no stations or chefs to frame"); yield break; }
        b.Expand(new Vector3(8f, 0f, 8f));
        float tan = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float height = Mathf.Max(b.extents.z / tan, b.extents.x / (tan * Mathf.Max(0.1f, c.aspect))) + 2f;
        topPos = new Vector3(b.center.x, b.center.y + height, b.center.z);
        topRot = Quaternion.Euler(90f, 0f, 0f);
        topFar = height + 60f;
        topFarWas = c.farClipPlane;
        foreach (Canvas cv in FindObjectsOfType<Canvas>())
            if (cv.enabled) { cv.enabled = false; hiddenCanvases.Add(cv); }
        topCam = c;
        yield return null;
        yield return null;
        Shot(name);
        Logger.LogInfo("TOP " + name + " centre=" + b.center + " size=" + b.size + " height=" + height);
        yield return null;
        yield return null;
    }

    private void EndTop()
    {
        if (topCam != null) topCam.farClipPlane = topFarWas;
        topCam = null;
        foreach (Canvas cv in hiddenCanvases) if (cv != null) cv.enabled = true;
        hiddenCanvases.Clear();
    }

    private static void Grow(ref Bounds b, ref bool any, Vector3 p)
    {
        if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
        else b.Encapsulate(p);
    }

    private static Camera GameCamera()
    {
        foreach (Camera c in Camera.allCameras) if (c != null && c.name == "Camera") return c;
        return Camera.main;
    }

    private string Call(string method, string[] args, out bool ok)
    {
        ok = false;
        if (api == null) api = FindType("LastFrontier.Game.DebugApi");
        if (api == null) return "PROBE-ERROR LastFrontier.Game.DebugApi is not loaded";
        MethodInfo m = api.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == args.Length);
        if (m == null) return "PROBE-ERROR no DebugApi." + method + " taking " + args.Length + " arguments";
        ParameterInfo[] ps = m.GetParameters();
        var values = new object[ps.Length];
        try
        {
            for (int i = 0; i < ps.Length; i++) values[i] = Convert.ChangeType(args[i], ps[i].ParameterType, CultureInfo.InvariantCulture);
        }
        catch (Exception e) { return "PROBE-ERROR bad arguments for " + method + ": " + e.Message; }
        try
        {
            object r = m.Invoke(null, values);
            ok = true;
            return r == null ? "null" : r.ToString();
        }
        catch (TargetInvocationException e) { return "PROBE-ERROR DebugApi." + method + " threw " + e.InnerException; }
    }

    private static Type FindType(string name)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = null;
            try { t = asm.GetType(name, false); } catch { }
            if (t != null) return t;
        }
        return null;
    }

    // Every FrontendRootMenu in the scene, with inactive children: path, active, components, button targets, texts.
    private void Dump(string name)
    {
        var sb = new System.Text.StringBuilder();
        foreach (FrontendRootMenu root in Resources.FindObjectsOfTypeAll<FrontendRootMenu>())
            if (root.gameObject.scene.name != null) DumpNode(root.transform, "", sb);
        string file = Path.Combine(dir, Path.GetFileName(name) + ".txt");
        File.WriteAllText(file, sb.ToString());
        Logger.LogInfo("DUMP " + file + " (" + sb.Length + " chars)");
    }

    private static void DumpNode(Transform t, string path, System.Text.StringBuilder sb)
    {
        path = path + "/" + t.name;
        sb.Append(t.gameObject.activeSelf ? "+ " : "- ").Append(path).Append(" [");
        foreach (Component c in t.GetComponents<Component>())
        {
            if (c == null) continue;
            sb.Append(c.GetType().Name).Append(' ');
            var button = c as UnityEngine.UI.Button;
            if (button != null)
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                {
                    UnityEngine.Object target = button.onClick.GetPersistentTarget(i);
                    sb.Append("onClick=").Append(target != null ? target.GetType().Name : "null").Append('.').Append(button.onClick.GetPersistentMethodName(i)).Append(' ');
                }
            var sel = c as UnityEngine.UI.Selectable;
            if (sel != null) sb.Append("nav=").Append(sel.navigation.mode).Append(' ');
            var text = c as UnityEngine.UI.Text;
            if (text != null) sb.Append("text=\"").Append(text.text.Replace("\n", " ")).Append("\" enabled=").Append(text.enabled).Append(" color=").Append(text.color).Append(' ');
            var image = c as UnityEngine.UI.Image;
            if (image != null) sb.Append("sprite=").Append(image.sprite != null ? image.sprite.name : "none").Append(' ');
            // Layout numbers, only for the Story tab's list (where LAST FRONTIER goes).
            if (path.Contains("CampaignOptions/"))
            {
                var rt = c as RectTransform;
                if (rt != null) sb.Append("amin=").Append(rt.anchorMin).Append(" amax=").Append(rt.anchorMax).Append(" pivot=").Append(rt.pivot)
                    .Append(" size=").Append(rt.sizeDelta).Append(" pos=").Append(rt.anchoredPosition).Append(" rect=").Append(rt.rect).Append(' ');
                var vl = c as UnityEngine.UI.VerticalLayoutGroup;
                if (vl != null) sb.Append("spacing=").Append(vl.spacing).Append(" pad=").Append(vl.padding).Append(" align=").Append(vl.childAlignment)
                    .Append(" ctrlH=").Append(vl.childControlHeight).Append(" expandH=").Append(vl.childForceExpandHeight).Append(' ');
                var le = c as UnityEngine.UI.LayoutElement;
                if (le != null) sb.Append("ignore=").Append(le.ignoreLayout).Append(" minH=").Append(le.minHeight).Append(" prefH=").Append(le.preferredHeight).Append(" flexH=").Append(le.flexibleHeight).Append(' ');
            }
        }
        sb.Append("]\n");
        for (int i = 0; i < t.childCount; i++) DumpNode(t.GetChild(i), path, sb);
    }

    private void Engage()
    {
        var flow = StartScreenFlow.Instance;
        if (flow == null) throw new InvalidOperationException("StartScreenFlow.Instance is null");
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow,
            typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement(ControlPadInput.PadNum.One, new EngagmentCircumstances(), cb);
    }
}
