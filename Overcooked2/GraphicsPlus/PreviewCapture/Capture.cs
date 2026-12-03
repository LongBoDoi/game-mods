using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

// Development tool, not shipped: takes the screenshots the Graphics Plus preview pictures are
// made from (see capture.ps1, which installs it, runs the game and puts everything back).
// Reads BepInEx/capture/steps.txt, one command per line, run in order:
//   SCENES                    log every scene in the build
//   LOAD <scene>              play that kitchen (Party mode), hold the clock, hide the HUD
//   FIRE <n>                  set n counters on fire (spread fires are put out), hobs on
//   COOK <seconds>            let the kitchen run that long, then freeze it (again after a shot
//                             that turned Graphics Plus off: its fire lights fade back in on
//                             game time, which the freeze holds still)
//   BASE                      every Graphics Plus setting back to its default, mod on, Custom
//   SET <Key>=<value>         one setting (values as in the .cfg file)
//   SNAP <name>               a screenshot, <name>.png
//   SHOT <Key>[.variant]      a screenshot for each value the menu row steps through:
//                             <Key>[.variant].<index>.png, then the setting back as it was
//   WAIT <seconds>            real time
//   SETTLE <seconds>          extra real time before each screenshot from now on (0: none)
//   MENU <Key> [index]        on the main menu: open Settings → Game Settings → Advanced
//                             Graphics, select that row (at that value), screenshot menu.<Key>.png
//   QUIT
[BepInPlugin("zz.graphicsplus.capture", "GraphicsPlus preview capture", "0.1.0")]
[BepInDependency("com.manhl.overcooked2.graphicsplus")]
public class PreviewCapture : BaseUnityPlugin
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private string dir;
    private string[] steps = new string[0];
    private Type choiceType;
    private IList choices;

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "capture");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "steps.txt");
        if (File.Exists(file)) steps = File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l != "" && !l.StartsWith("#")).ToArray();
        Application.runInBackground = true;
        var h = new Harmony("zz.graphicsplus.capture");
        Type skills = AccessTools.TypeByName("ChefSkills.SkillSelectScreen");
        MethodInfo wrap = skills != null ? AccessTools.Method(skills, "Wrap") : null;
        if (wrap != null) h.Patch(wrap, prefix: new HarmonyMethod(typeof(PreviewCapture), "SkipSkills"));
        h.Patch(AccessTools.Method(typeof(T17InGameFlow), "OpenPauseMenu"), prefix: new HarmonyMethod(typeof(PreviewCapture), "NoPause"));
        StartCoroutine(Run());
    }

    private static bool SkipSkills(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }
    private static bool NoPause() { return false; }

    private IEnumerator Run()
    {
        while (SceneManager.GetActiveScene().name != "StartScreen") yield return null;
        yield return new WaitForSecondsRealtime(10f);
        Engage();
        yield return new WaitForSecondsRealtime(6f);
        choiceType = AccessTools.TypeByName("GraphicsPlus.MenuChoice");
        choices = (IList)AccessTools.Property(choiceType, "All").GetValue(null, null);
        Logger.LogInfo("CAPTURE start, " + choices.Count + " rows, " + steps.Length + " steps, screen " + Screen.width + "x" + Screen.height);
        foreach (string line in steps)
        {
            Logger.LogInfo("DO " + line);
            IEnumerator step = null;
            try { step = Do(line); }
            catch (Exception e) { Logger.LogError("STEP " + line + ": " + e); }
            while (step != null)
            {
                object current;
                try { if (!step.MoveNext()) break; current = step.Current; }
                catch (Exception e) { Logger.LogError("STEP " + line + ": " + e); break; }
                yield return current;
            }
        }
        Logger.LogInfo("CAPTURE DONE");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    private IEnumerator Do(string line)
    {
        int space = line.IndexOf(' ');
        string cmd = space < 0 ? line : line.Substring(0, space);
        string arg = space < 0 ? "" : line.Substring(space + 1).Trim();
        switch (cmd)
        {
            case "SCENES":
                foreach (SceneDirectoryData data in Resources.FindObjectsOfTypeAll<SceneDirectoryData>())
                    foreach (SceneDirectoryData.SceneDirectoryEntry entry in data.Scenes)
                        foreach (SceneDirectoryData.PerPlayerCountDirectoryEntry v in entry.SceneVarients)
                            if (v != null && v.PlayerCount == 2)
                                Logger.LogInfo("SCENE " + data.name + " " + entry.Theme + " " + entry.World + " " + entry.Label + " " + v.SceneName);
                return null;
            case "LOAD": return Load(arg);
            case "FIRE": Fire(int.Parse(arg)); return null;
            case "COOK": return Cook(float.Parse(arg));
            case "BASE": Base(); return null;
            case "SET": Set(arg.Substring(0, arg.IndexOf('=')).Trim(), arg.Substring(arg.IndexOf('=') + 1).Trim()); return null;
            case "SNAP": return Snap(arg);
            case "SHOT": return Shot(arg);
            case "WAIT": return Wait(float.Parse(arg));
            case "SETTLE": settle = float.Parse(arg); return null;
            case "MENU": return Menu(arg.Split(' ')[0], arg.Split(' ').Length > 1 ? int.Parse(arg.Split(' ')[1]) : -1);
            case "QUIT": return null;
        }
        Logger.LogWarning("unknown " + line);
        return null;
    }

    private static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    private void Engage()
    {
        var flow = StartScreenFlow.Instance;
        if (flow == null) { Logger.LogWarning("no StartScreenFlow"); return; }
        var pm = (PlayerManager)typeof(StartScreenFlow).GetField("m_PlayerManager", All).GetValue(flow);
        var cb = (VoidGeneric<GamepadUser>)Delegate.CreateDelegate(typeof(VoidGeneric<GamepadUser>), flow, typeof(StartScreenFlow).GetMethod("OnEngagementFinished", All));
        pm.StartGameownerEngagement(ControlPadInput.PadNum.One, new EngagmentCircumstances(), cb);
    }

    // ---- the menu -------------------------------------------------------------------------------

    private BaseMenuBehaviour advanced;

    private IEnumerator Menu(string key, int index)
    {
        Freeze(false);
        if (advanced == null || !advanced.gameObject.activeInHierarchy)
        {
            FrontendOptionsMenu options = Resources.FindObjectsOfTypeAll<FrontendOptionsMenu>().FirstOrDefault(m => m.gameObject.scene.name != null);
            FrontendRootMenu root = Resources.FindObjectsOfTypeAll<FrontendRootMenu>().FirstOrDefault(m => m.gameObject.scene.name != null);
            FieldInfo userField = AccessTools.Field(typeof(BaseMenuBehaviour), "m_CurrentGamepadUser");
            var user = root != null ? userField.GetValue(root) as GamepadUser : null;
            Logger.LogInfo("MENU options=" + (options != null) + " root=" + (root != null) + " user=" + (user != null));
            options.Show(user, root, null, false);
            for (int i = 0; i < 30; i++) yield return null;
            Type type = AccessTools.TypeByName("GraphicsPlus.AdvancedMenu");
            advanced = (BaseMenuBehaviour)Resources.FindObjectsOfTypeAll(type).FirstOrDefault(m => ((Component)m).gameObject.scene.name != null);
            AccessTools.Method(type, "Open").Invoke(advanced, new object[] { options });
            for (int i = 0; i < 30; i++) yield return null;
        }
        Type rowType = AccessTools.TypeByName("GraphicsPlus.MenuRows+RowView");
        foreach (Component row in advanced.GetComponentsInChildren(rowType, true))
        {
            object choice = AccessTools.Field(rowType, "Choice").GetValue(row);
            if (choice == null) continue;
            var entry = (ConfigEntryBase)AccessTools.Field(choiceType, "Entry").GetValue(choice);
            if (entry.Definition.Key != key) continue;
            if (index >= 0)
            {
                entry.BoxedValue = Values(key)[index];
                AccessTools.Method(AccessTools.TypeByName("GraphicsPlus.MenuRows"), "SyncAll").Invoke(null, null);
            }
            var events = (UnityEngine.EventSystems.EventSystem)AccessTools.Field(typeof(BaseMenuBehaviour), "m_CachedEventSystem").GetValue(advanced);
            UnityEngine.UI.Selectable pick = row.GetComponentInChildren<UnityEngine.UI.Selectable>();
            events.SetSelectedGameObject(pick != null ? pick.gameObject : row.gameObject);
        }
        IEnumerator s = Snap("menu." + key + (index >= 0 ? "." + index : ""));
        while (s.MoveNext()) yield return s.Current;
    }

    // ---- kitchens ------------------------------------------------------------------------------

    private IEnumerator Load(string scene)
    {
        Freeze(false);
        ServerGameSetup.Mode = GameMode.Party;
        Type messenger = AccessTools.TypeByName("ServerMessenger");
        AccessTools.Method(messenger, "LoadLevel", new[] { typeof(string), typeof(GameState), typeof(bool), typeof(GameState) })
            .Invoke(null, new object[] { scene, GameState.LoadKitchen, true, GameState.RunKitchen });
        float until = Time.realtimeSinceStartup + 90f;
        while (Time.realtimeSinceStartup < until)
        {
            if (SceneManager.GetActiveScene().name == scene && FindObjectsOfType<PlayerControls>().Length > 0 && InRound()) break;
            yield return null;
        }
        Logger.LogInfo("LOADED " + SceneManager.GetActiveScene().name + " inRound=" + InRound());
        yield return new WaitForSecondsRealtime(1f);
        var kitchen = FindObjectOfType<ServerKitchenFlowControllerBase>();
        var timer = kitchen != null ? kitchen.RoundTimer as ServerRoundTimer : null;
        if (timer != null) timer.Suppressor.AddSuppressor(this);
        HideHud();
    }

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

    private void HideHud()
    {
        foreach (Canvas c in FindObjectsOfType<Canvas>())
            if (c.gameObject.scene.name != null && !c.name.StartsWith("GraphicsPlus")) c.enabled = false;
        foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            if (g.name == "RejoinUI" && g.scene.name != null) g.SetActive(false);
    }

    private readonly List<ServerFlammable> fires = new List<ServerFlammable>();

    private void Fire(int count)
    {
        fires.Clear();
        PlayerControls[] chefs = FindObjectsOfType<PlayerControls>();
        var all = FindObjectsOfType<ServerFlammable>().Where(f => f.GetComponent<ServerAttachStation>() != null).ToList();
        // The counters nearest the middle of the kitchen first, away from the chefs.
        Vector3 middle = Vector3.zero;
        foreach (var f in all) middle += f.transform.position;
        if (all.Count > 0) middle /= all.Count;
        foreach (var f in all.OrderBy(f => (f.transform.position - middle).sqrMagnitude))
        {
            if (fires.Count >= count) break;
            if (chefs.Any(c => (c.transform.position - f.transform.position).sqrMagnitude < 4f)) continue;
            if (fires.Any(o => (o.transform.position - f.transform.position).sqrMagnitude < 9f)) continue;
            fires.Add(f);
        }
        foreach (var f in fires) try { f.Ignite(); } catch (Exception e) { Logger.LogWarning("ignite: " + e.Message); }
        foreach (CookingStation hob in FindObjectsOfType<CookingStation>())
            try { hob.SetCookerOn(true); } catch (Exception) { }
        Logger.LogInfo("FIRES " + fires.Count + " of " + all.Count);
    }

    private IEnumerator Cook(float seconds)
    {
        Freeze(false);
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until)
        {
            foreach (var f in FindObjectsOfType<ServerFlammable>())
            {
                bool want = fires.Contains(f);
                try
                {
                    if (want && !f.OnFire()) f.Ignite();
                    else if (!want && f.OnFire()) f.Extinguish();
                }
                catch (Exception) { }
            }
            HideHud();
            yield return new WaitForSecondsRealtime(0.25f);
        }
        Freeze(true);
        HideHud();
    }

    // ---- holding the kitchen still -------------------------------------------------------------

    // The game sets Time.timeScale back on its own, and some props animate on unscaled time: while
    // frozen, the time scale is forced to 0 after every Update and at the end of every frame, and
    // animators, animations and particles are paused, so every value is shot on the same frame.
    private bool frozen;
    private readonly Dictionary<Animator, float> animators = new Dictionary<Animator, float>();
    private readonly List<ParticleSystem> particles = new List<ParticleSystem>();
    private readonly List<AnimationState> animations = new List<AnimationState>();

    private void Freeze(bool on)
    {
        frozen = on;
        Time.timeScale = on ? 0f : 1f;
        var clock = FindObjectOfType<TimeManager>();
        if (clock != null) try { clock.SetPaused(TimeManager.PauseLayer.Main, on, this); } catch (Exception e) { Logger.LogWarning("pause: " + e.Message); }
        if (on)
        {
            animators.Clear(); particles.Clear(); animations.Clear();
            foreach (Animator a in FindObjectsOfType<Animator>()) { animators[a] = a.speed; a.speed = 0f; }
            foreach (ParticleSystem p in FindObjectsOfType<ParticleSystem>()) if (p.isPlaying) { p.Pause(false); particles.Add(p); }
            foreach (Animation an in FindObjectsOfType<Animation>())
                foreach (AnimationState s in an) if (s.speed != 0f) { animations.Add(s); s.speed = 0f; }
            StartCoroutine(HoldFrames());
            Logger.LogInfo("FROZEN " + animators.Count + " animators, " + particles.Count + " particles, " + animations.Count + " animations");
        }
        else
        {
            foreach (var a in animators) if (a.Key != null) a.Key.speed = a.Value;
            foreach (ParticleSystem p in particles) if (p != null) p.Play(false);
            foreach (AnimationState s in animations) if (s != null) s.speed = 1f;
            animators.Clear(); particles.Clear(); animations.Clear();
        }
    }

    private IEnumerator HoldFrames()
    {
        var end = new WaitForEndOfFrame();
        while (frozen)
        {
            Time.timeScale = 0f;
            yield return end;
            if (frozen) Time.timeScale = 0f;
        }
    }

    private void LateUpdate()
    {
        if (!frozen) return;
        if (Time.timeScale != 0f && Time.frameCount % 120 == 0) Logger.LogInfo("time scale was set back to " + Time.timeScale);
        Time.timeScale = 0f;
    }

    // ---- settings ------------------------------------------------------------------------------

    private ConfigEntryBase Entry(string key)
    {
        foreach (object c in choices)
        {
            var e = (ConfigEntryBase)AccessTools.Field(choiceType, "Entry").GetValue(c);
            if (e.Definition.Key == key) return e;
        }
        Type settings = AccessTools.TypeByName("GraphicsPlus.Settings");
        foreach (FieldInfo f in settings.GetFields(All))
        {
            var e = f.GetValue(null) as ConfigEntryBase;
            if (e != null && e.Definition.Key == key) return e;
        }
        throw new ArgumentException("no setting " + key);
    }

    private object[] Values(string key)
    {
        foreach (object c in choices)
        {
            var e = (ConfigEntryBase)AccessTools.Field(choiceType, "Entry").GetValue(c);
            if (e.Definition.Key == key) return (object[])AccessTools.Property(choiceType, "Values").GetValue(c, null);
        }
        throw new ArgumentException("no row " + key);
    }

    private void Set(string key, string value)
    {
        ConfigEntryBase e = Entry(key);
        e.BoxedValue = TomlTypeConverter.ConvertToValue(value, e.SettingType);
    }

    private void Base()
    {
        Set("Quality", "Custom");
        foreach (object c in choices)
        {
            var e = (ConfigEntryBase)AccessTools.Field(choiceType, "Entry").GetValue(c);
            if (!Equals(e.BoxedValue, e.DefaultValue)) e.BoxedValue = e.DefaultValue;
        }
        Set("Enabled", "true");
        Set("Quality", "Custom");
    }

    private IEnumerator Settle()
    {
        // A few frames for the settings to apply, TAA and the AO to converge, and the effects
        // that ease in on real time (Miniature, the camera's look) to get there.
        for (int i = 0; i < 30; i++) yield return null;
        yield return new WaitForSecondsRealtime(0.8f + settle);
        for (int i = 0; i < 10; i++) yield return null;
    }

    private float settle;

    private IEnumerator Snap(string name)
    {
        IEnumerator s = Settle();
        while (s.MoveNext()) yield return s.Current;
        string path = Path.Combine(dir, name + ".png");
        if (File.Exists(path)) File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        float until = Time.realtimeSinceStartup + 10f;
        long last = -1;
        while (Time.realtimeSinceStartup < until)
        {
            yield return null;
            if (!File.Exists(path)) continue;
            long size = new FileInfo(path).Length;
            if (size > 0 && size == last) break;
            last = size;
        }
        Logger.LogInfo("SNAP " + name + (File.Exists(path) ? "" : " MISSING"));
    }

    /// <summary><paramref name="name"/> is the setting's key, or key.variant for a second scene:
    /// the pictures are named &lt;name&gt;.&lt;index&gt;.png.</summary>
    private IEnumerator Shot(string name)
    {
        string key = name.Split('.')[0];
        ConfigEntryBase e = Entry(key);
        object was = e.BoxedValue;
        object[] values = Values(key);
        for (int i = 0; i < values.Length; i++)
        {
            e.BoxedValue = values[i];
            Set("Quality", "Custom");
            IEnumerator s = Snap(name + "." + i);
            while (s.MoveNext()) yield return s.Current;
        }
        e.BoxedValue = was;
    }
}
