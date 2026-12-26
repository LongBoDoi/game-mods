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
    private float due = -1f, wait = 3f;
    private float giveUp;     // when a level that doesn't start is left behind
    private string loading;   // the scene a LOAD step asked for, until it is there
    private bool started;
    private static bool topView;
    private static Vector3 topPos; private static Quaternion topRot;

    private void Awake()
    {
        dir = Path.Combine(Paths.BepInExRootPath, "probe");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "steps.txt");
        if (File.Exists(file)) steps = File.ReadAllLines(file).Where(l => l.Trim() != "" && !l.StartsWith("#")).ToArray();
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        var seen = new System.Collections.Generic.HashSet<string>();
        Application.logMessageReceived += (text, stack, kind) =>
        {
            if (kind == LogType.Log || kind == LogType.Warning) return;
            text += "\n" + (stack != "" ? stack : new System.Diagnostics.StackTrace().ToString());  // the engine's own errors come without one
            if (seen.Add(text)) Logger.LogError("UNITY " + text);
        };
        SceneManager.sceneLoaded += (s, m) =>
        {
            Logger.LogInfo("SCENE " + s.name + " " + m);
            if (loading == null || !string.Equals(s.name, loading, StringComparison.OrdinalIgnoreCase)) return;
            loading = null; due = Time.realtimeSinceStartup + wait;   // the next step's wait starts here: a throttled game loads slowly
        };
        var h = new Harmony("zz.probe.level");
        Type skills = AccessTools.TypeByName("ChefSkills.SkillSelectScreen");
        MethodInfo wrap = skills != null ? AccessTools.Method(skills, "Wrap") : null;
        if (wrap != null) h.Patch(wrap, prefix: new HarmonyMethod(typeof(LevelProbe), "SkipSkills"));
        foreach (var timer in new[] { typeof(ServerRoundTimer), typeof(ServerModifiableRoundTimer) }) h.Patch(AccessTools.Method(timer, "Update"), prefix: new HarmonyMethod(typeof(LevelProbe), "Ticks"));
        h.Patch(AccessTools.Method(typeof(FixedAspectRatio), "ComputeAspectRatioRect"), prefix: new HarmonyMethod(typeof(LevelProbe), "NoBars"));
        Camera.onPreCull += c => { if (topView && c != null && c.name == "Camera") { c.transform.position = topPos; c.transform.rotation = topRot; } };
    }

    private static bool Ticks() { return !picking; }   // the round must not end during PICK
    private static bool SkipSkills(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }
    // without a window the screen is 640x480, which the game letterboxes; the photos are 16:9 like a player's screen
    private static bool NoBars(ref Rect __result) { __result = new Rect(0f, 0f, 1f, 1f); return false; }

    private void Update()
    {
        AudioListener.volume = 0f;
        Application.targetFrameRate = picking ? 120 : Time.timeSinceLevelLoad < 15f ? 30 : 10;   // enough for the steps, and a third of the work
        if (!started)
        {
            if (SceneManager.GetActiveScene().name != "StartScreen") return;
            started = true;
            due = Time.realtimeSinceStartup + 12f;
        }
        if (loading != null && Time.realtimeSinceStartup > giveUp) { Logger.LogError("LOAD " + loading + " never started"); loading = null; }
        if (index >= steps.Length || Time.realtimeSinceStartup < due || loading != null || picking) return;
        string[] parts = steps[index].Split('|');
        index++;
        foreach (string raw in parts.Length > 1 ? parts[1].Split(';') : new string[0])
        {
            string a = raw.Trim();
            if (a == "") continue;
            try { Do(a); }
            catch (Exception e) { Logger.LogError("STEP " + a + ": " + e); }
        }
        if (parts.Length > 2 && parts[2].Trim() != "") Shot(Path.Combine(dir, parts[2].Trim() + ".png"));
        if (index >= steps.Length || !float.TryParse(steps[index].Split('|')[0], out wait)) wait = 3f;
        due = Time.realtimeSinceStartup + wait;
    }

    // run.sh starts the game without a window (-batchmode), where ScreenCapture has nothing to capture: draw the
    // cameras into a texture instead, then the HUD through a camera of its own, far from the scene.
    private static void Shot(string file)
    {
        var rt = new RenderTexture(1280, 720, 24);
        foreach (Camera c in Camera.allCameras.Where(c => c.targetTexture == null).OrderBy(c => c.depth)) Draw(c, rt);
        var ui = new GameObject("probe ui").AddComponent<Camera>();
        ui.enabled = false; ui.clearFlags = CameraClearFlags.Depth; ui.farClipPlane = 50f;
        ui.transform.position = new Vector3(0f, 5000f, 0f);
        Canvas[] hud = FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        ui.targetTexture = rt;
        float[] scales = hud.Select(c => c.scaleFactor).ToArray();
        foreach (Canvas c in hud) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = ui; c.planeDistance = 10f; c.scaleFactor = rt.width / 1920f; }
        Canvas.ForceUpdateCanvases();
        ui.Render();
        for (int i = 0; i < hud.Length; i++) { hud[i].renderMode = RenderMode.ScreenSpaceOverlay; hud[i].worldCamera = null; hud[i].scaleFactor = scales[i]; }
        ui.targetTexture = null;
        Destroy(ui.gameObject);
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = old;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Destroy(tex);
        rt.Release();
    }

    private static void Draw(Camera c, RenderTexture rt) { c.targetTexture = rt; c.Render(); c.targetTexture = null; }

    private void Do(string a)
    {
        Logger.LogInfo("DO " + a);
        if (a.StartsWith("ENGAGE:")) Engage(a.Substring(7));
        else if (a.StartsWith("LOAD:")) { giveUp = Time.realtimeSinceStartup + 120f; if (FindObjectOfType<ServerCampaignFlowController>() != null) GameUtils.RequireManager<MultiplayerController>().StopSynchronisation(); var pack = AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager");
            loading = ((Array)pack.GetMethod("GetAllLevelInfos", All).Invoke(null, null)).Cast<object>().Select(l => (string)l.GetType().GetField("sceneName", All).GetValue(l)).First(n => string.Equals(n, a.Substring(5), StringComparison.OrdinalIgnoreCase));
            pack.GetMethod("LoadLevelServer", All).Invoke(null, new object[] { loading }); }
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
        else if (a.StartsWith("CLICK:"))   // the dialog on screen: confirm, decline (its middle button) or cancel
            foreach (T17DialogBox d in Resources.FindObjectsOfTypeAll<T17DialogBox>().Where(x => x.IsActive))
            { if (a == "CLICK:confirm") d.Confirm(); else if (a == "CLICK:decline") d.Decline(); else d.Cancel(); }
        else if (a.StartsWith("LANG:")) AppDomain.CurrentDomain.SetData("com.manhl.overcooked2.language", a.Substring(5));
        else if (a == "MENU") Menu();
        else if (a.StartsWith("COOK")) Cook(a.Length > 5 ? int.Parse(a.Substring(5)) : 0, true);
        else if (a.StartsWith("RAW")) Cook(a.Length > 4 ? int.Parse(a.Substring(4)) : 0, false);
        else if (a == "HEAT") foreach (ServerCookingHandler h in ServerCookingHandler.GetCookingHandlers()) { var own = Own(Seen(h)); Logger.LogInfo("HEAT " + h.name + " " + h.transform.position + " " + h.GetCookingProgress() + " s of " + h.AccessCookingTime + ", the client has " + h.GetComponent<ClientCookingHandler>().GetCookingProgress() + " and shows " + (own != null ? own.name : "nothing of ours")); }
        else if (a == "INSIDE") { var all = Utensils(); var sum = new[] { 0, 0, all.Length }; foreach (var box in all) StartCoroutine(Inside(box, sum)); }
        else if (a == "SERVE") Serve();
        else if (a == "BELLOWS") StartCoroutine(Bellows());
        else if (a.StartsWith("PLATES")) Plates(a.Substring(6).TrimStart(':').Split(','));
        else if (a == "HAND") Hand();
        else if (a.StartsWith("PICK")) { picking = true; StartCoroutine(Guard(Pick(a.Length > 5 ? a[5] - '0' : 1, a.Length > 7 ? a[7] - '0' : 1))); }
        else if (a == "RECIPES") Recipes();
        else if (a == "POUR") Pour();
        else if (a.StartsWith("PLACES:")) Places(a.Substring(7));
        else if (a == "STACKS") foreach (ServerPlateStackBase t in FindObjectsOfType<ServerPlateStackBase>()) Logger.LogInfo("STACKS " + t.GetType().Name + " " + t.GetPlatingStep().name + " x" + t.GetSize() + " at " + t.transform.position);
        else if (a.StartsWith("POS:")) foreach (Transform t in FindObjectsOfType<Transform>().Where(t => t.name.StartsWith(a.Substring(4)))) Logger.LogInfo("POS " + t.name + " " + t.position + " " + t.eulerAngles);
        else if (a == "RENDER") RenderTime();
        else if (a == "PLAIN") foreach (var mod in BepInEx.Bootstrap.Chainloader.PluginInfos.Values.Where(m => m.Metadata.Name.StartsWith("Chef Cam") || m.Metadata.Name.StartsWith("ChefCam") || m.Metadata.Name.Replace(" ", "") == "SlotPicker"))
        {   // the level's own camera and a round that starts by itself; not written to the mods' settings files
            mod.Instance.Config.SaveOnConfigSet = false;
            foreach (var key in mod.Instance.Config.Keys.Where(k => k.Key == "Enabled" || k.Key == "Mode").ToArray())
            {
                var set = mod.Instance.Config[key];
                set.BoxedValue = key.Key == "Enabled" ? false : Enum.Parse(set.SettingType, "SplitScreen");  // Monitors keeps the camera even when off
                Logger.LogInfo("PLAIN " + mod.Metadata.Name + " " + key.Key + "=" + set.BoxedValue);
            }
        }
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

    private static OrderDefinitionNode[] Dishes()
    {
        return ((KitchenLevelConfigBase)GameUtils.GetLevelConfig()).GetAllRecipes().Distinct().ToArray();
    }

    // What comes out of the crates, chopped or not.
    private static System.Collections.Generic.List<GameObject> Items()
    {
        var items = new System.Collections.Generic.List<GameObject>();
        var made = FindObjectsOfType<PickupItemSpawner>().Select(s => typeof(PickupItemSpawner).GetField("m_itemPrefab", All).GetValue(s) as GameObject)
            .Concat(FindObjectsOfType<PickupItemSwitcher>().SelectMany(s => s.m_itemPrefabs))  // a drinks machine
            .Concat(FindObjectsOfType<TriggerAttachedSpawn>().SelectMany(s => s.m_attachmentPrefabs).Select(w => w.AttachmentPrefab));  // food that comes by belt
        foreach (GameObject first in made.ToArray())
            for (var p = first; p != null && !items.Contains(p); )
            {
                items.Add(p);
                var w = p.GetComponent<WorkableItem>();
                p = w != null ? w.GetNextPrefab() : null;
            }
        return items;
    }

    // MENU: each dish of the level must come out of the game's matching as its own model (they are laid out at x 300 for a
    // photo), and each of its steps must have a utensil that takes all it needs.
    private void Menu()
    {
        var items = Items();
        OrderDefinitionNode[] dishes = Dishes();
        int bad = 0;
        for (int i = 0; i < dishes.Length; i++)
        {
            OrderDefinitionNode d = dishes[i];
            GameObject model = GameUtils.GetOrderPlatingPrefab(d, d.m_platingStep);
            if (model == null || model != d.m_platingPrefab) { bad++; Logger.LogInfo("MENU bad model " + d.name + " " + (model != null ? model.name : "null")); }
            string why = Missing(d, items);
            if (why != "") { bad++; Logger.LogInfo("MENU bad step " + d.name + ": " + why); }
            if (model == null) continue;
            var g = (GameObject)Instantiate(model, new Vector3(300f + i % 13, 0f, -(i / 13)), Quaternion.identity);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.sharedMaterials)
                    if (m == null || m.shader == null || !m.shader.isSupported) { bad++; Logger.LogInfo("MENU bad material " + d.name + " " + (m != null ? m.name : "null")); }
        }
        var known = (OrderDefinitionNode[])typeof(GameUtils).GetMethod("GetAllOrderNodes", All).Invoke(null, null);
        int plates = 0;
        foreach (CompositeOrderNode d in dishes.OfType<CompositeOrderNode>().Where(x => x.GetType() == typeof(CompositeOrderNode)))
            for (int mask = 1; mask < 1 << d.m_composition.Length; mask++)  // a plate with only some of the parts on it
            {
                var some = new CompositeAssembledNode { m_composition = d.m_composition.Where((c, i) => (mask >> i & 1) == 1).Select(c => c.Convert()).ToArray() };
                AssembledDefinitionNode simple = some.Simpilfy();
                plates++;
                if (known.Any(k => k.m_platingPrefab != null && k.m_platingStep == d.m_platingStep && AssembledDefinitionNode.MatchingAlreadySimple(simple, k.Convert().Simpilfy()))) continue;
                bad++;
                Logger.LogInfo("MENU bad plate " + d.name + " parts " + mask);
            }
        Logger.LogInfo("MENU plates=" + plates + " known=" + known.Length);
        Logger.LogInfo("MENU dishes=" + dishes.Length + " items=" + items.Count + " bad=" + bad);
    }

    private static string Missing(OrderDefinitionNode node, System.Collections.Generic.List<GameObject> items)
    {
        var parts = node as CompositeOrderNode;
        if (parts == null) return items.Any(i => Is(i, node)) ? "" : "no crate for " + node.name;
        string why = string.Join("; ", parts.m_composition.Select(c => Missing(c, items)).Where(w => w != "").Distinct().ToArray());
        var cooked = node as CookedCompositeOrderNode;
        Func<GameObject, int> room = g => g.GetComponent<IngredientContainer>().m_capacity;
        if (cooked != null && !FindObjectsOfType<CookableContainer>().Any(c =>
        {
            var h = c.GetComponent<ServerCookingHandler>();
            return h != null && h.AccessCookingType == cooked.m_cookingStep && room(c.gameObject) >= parts.m_composition.Length && parts.m_composition.All(x => x is CompositeOrderNode
                ? c.m_approvedContentsList == null || c.m_approvedContentsList.GetPrefabForNode(x.Convert()) != null || c.GetComponent<MixableContainer>() != null
                : items.Any(i => Is(i, x) && c.AllowItemPlacement(i, default(PlacementContext), h)));
        })) why += " no utensil for " + cooked.m_cookingStep.name + "(" + string.Join("+", parts.m_composition.Select(x => x.name).ToArray()) + ")";
        if (node is MixedCompositeOrderNode && !FindObjectsOfType<MixableContainer>().Any(c =>
            room(c.gameObject) >= parts.m_composition.Length && parts.m_composition.All(x => c.m_ApprovedIngredients.Any(y => y != null && AssembledDefinitionNode.Matching(x.Convert(), y)))))
            why += " no mixer for " + string.Join("+", parts.m_composition.Select(x => x.name).ToArray());
        return why;
    }

    private static bool Is(GameObject item, OrderDefinitionNode what)
    {
        var p = item.GetComponent<IngredientPropertiesComponent>(); var i = item.GetComponent<ItemPropertiesComponent>(); var bun = item.GetComponent<PreparationContainer>();
        return p != null && AssembledDefinitionNode.Matching(p.GetOrderComposition(), what) || i != null && AssembledDefinitionNode.Matching(i.GetOrderComposition(), what)
            || bun != null && AssembledDefinitionNode.Matching(bun.m_ingredientOrderNode, what);
    }

    // PLATES or PLATES:name,name: put dishes on real plates and glasses, the named ones first, then the last of the menu, and lay those out at x 300, z -20 for a photo.
    private void Plates(string[] names)
    {
        var dishes = Dishes().Reverse().OrderByDescending(d => names.Contains(d.name)).ToList();
        int n = 0;
        foreach (ServerPlate p in FindObjectsOfType<ServerPlate>())
        {
            var d = dishes.FirstOrDefault(x => x.m_platingStep == p.GetPlatingStep());
            if (d == null) continue;
            dishes.Remove(d);
            var c = d as CompositeOrderNode;
            var parts = c != null && c.GetType() == typeof(CompositeOrderNode) ? c.m_composition : new[] { d };
            foreach (var x in parts) p.GetComponent<ServerIngredientContainer>().AddIngredient(x.Convert());
            foreach (Rigidbody b in p.GetComponentsInParent<Rigidbody>()) b.isKinematic = true;
            p.transform.SetParent(null);
            p.transform.position = new Vector3(300f + n % 10 * 1.2f, 0f, -20f - n / 10 * 1.2f);
            Logger.LogInfo("PLATES " + n++ + " " + d.name);
        }
    }

    private static string Text(OrderDefinitionNode n)
    {
        var c = n as CompositeOrderNode;
        if (n == null || c == null) return n == null ? "null" : n.name;
        string kind = n is CookedCompositeOrderNode ? ((CookedCompositeOrderNode)n).m_cookingStep.name : n is MixedCompositeOrderNode ? "mix" : "";
        return kind + "(" + string.Join(" + ", c.m_composition.Select(x => Text(x)).ToArray()) + (c.m_optional.Length > 0 ? " optional " + string.Join(", ", c.m_optional.Select(x => Text(x)).ToArray()) : "") + ")";
    }

    // RECIPES: everything the level lets lie on a plate, and what fits into each bun and the like.
    private void Recipes()
    {
        foreach (var d in Dishes()) Logger.LogInfo("RECIPES dish " + d.name + " = " + Text(d) + " on " + (d.m_platingStep != null ? d.m_platingStep.name : "nothing"));
        foreach (var k in (OrderDefinitionNode[])typeof(GameUtils).GetMethod("GetAllOrderNodes", All).Invoke(null, null))
            if (k.m_platingPrefab != null) Logger.LogInfo("RECIPES plate " + k.name + " = " + Text(k) + " on " + (k.m_platingStep != null ? k.m_platingStep.name : "nothing") + " shows " + k.m_platingPrefab.name);
        foreach (var p in Items().Select(i => i.GetComponent<PreparationContainer>()).Where(p => p != null))
            Logger.LogInfo("RECIPES into " + p.name + " (" + p.m_ingredientOrderNode.name + "): " + string.Join(", ", p.m_containerRestrictions.GetContentRestrictions().Select(r => Text(r.m_content) + " x" + r.m_amountAllowed + (r.m_restrictedContent.Length > 0 ? " not with " + string.Join("/", r.m_restrictedContent.Select(x => Text(x)).ToArray()) : "")).ToArray()));
    }

    private static bool picking;

    private static OrderDefinitionNode[] Parts(OrderDefinitionNode[] all) { return all.SelectMany(x => Parts(x)).ToArray(); }

    private static OrderDefinitionNode[] Parts(OrderDefinitionNode d)
    {
        return d.GetType() == typeof(CompositeOrderNode) ? ((CompositeOrderNode)d).m_composition.SelectMany(x => Parts(x)).ToArray() : new[] { d };
    }

    // What lies on a plate, in words: the order it was put there makes no difference.
    private static string Text(AssembledDefinitionNode n)
    {
        var i = n as IngredientAssembledNode; var t = n as ItemAssembledNode; var c = n as CompositeAssembledNode; var cooked = n as CookedCompositeAssembledNode;
        if (i != null) return i.m_ingriedientOrderNode.name;
        if (t != null) return t.m_itemOrderNode.name;
        if (c == null) return n == null ? "null" : n.GetType().Name;
        return (cooked != null ? cooked.m_cookingStep.name + "/" + cooked.m_progress : c is MixedCompositeAssembledNode ? "mix" : "") + "(" + string.Join(" + ", c.m_composition.Select(x => Text(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray()) + ")";
    }

    // An error ends the test, not the whole run's time.
    private IEnumerator Guard(IEnumerator test)
    {
        while (true)
        {
            try { if (!test.MoveNext()) break; }
            catch (Exception e) { Logger.LogError("PICK stopped: " + e); break; }
            yield return test.Current;
        }
        picking = false;
    }

    // PICK, or PICK:1/3 for the first third of the dishes: a chef with a plate in hand picks up the parts of each dish one by one, in every order, by the game's own handling on
    // the server, which alone decides. The plate must take each one and hold the dish at the end. The same step (a part onto what lies on the
    // plate already) is done once a level, however many orders and dishes share it. A part that no crate or utensil gives is only checked by
    // what may lie on the plate.
    private IEnumerator Pick(int share, int shares)
    {
        var context = default(PlacementContext);
        var server = FindObjectsOfType<ServerPlayerAttachmentCarrier>().First();
        var items = Items();
        var boxes = Utensils().ToDictionary(b => b, b => Jobs(b));
        var stations = FindObjectsOfType<ServerAttachStation>();
        var after = new System.Collections.Generic.Dictionary<string, string>();   // what lies on the plate + the part -> what lies there then, or "!" and why not
        var holds = new System.Collections.Generic.Dictionary<string, AssembledDefinitionNode>();
        var looked = new System.Collections.Generic.HashSet<string>(); var loose = new System.Collections.Generic.HashSet<string>(); var tested = new System.Collections.Generic.HashSet<OrderDefinitionNode>();
        int bad = 0, onTray = 0, dishes = 0, shown = 0;
        float end = Time.realtimeSinceStartup + 400f;
        bool cut = false;
        var partial = AccessTools.Method(AccessTools.TypeByName("PlatePartialPlating.PlateCanPlaceOnPlatePatch"), "IsValidPartialRecipeForPlating");
        // a level that starts with dirty plates only, or none: one comes back clean, as after serving or washing
        foreach (var back in FindObjectsOfType<PlateReturnStation>().Where(b => b.m_stackPrefab != null && b.m_stackPrefab.GetComponent<CleanPlateStack>() != null && !FindObjectsOfType<ServerCleanPlateStack>().Any(t => t.GetSize() > 0)))
        {
            var station = back.GetComponent<ServerPlateReturnStation>();
            if (station != null && station.CanReturnPlate()) station.ReturnPlate();
            yield return null; yield return null;
        }
        var piles = FindObjectsOfType<ServerCleanPlateStack>().Where(t => t.GetSize() > 0).GroupBy(t => t.GetComponent<PlateStackBase>().m_platePrefab).Select(g => g.First()).ToArray();
        var names = piles.Select(t => t.GetComponent<PlateStackBase>().m_platePrefab.name).ToArray();
        var lying = stations.Where(s => s.InspectItem() != null && s.InspectItem().GetComponent<ServerPlate>() != null).GroupBy(s => s.InspectItem().name.Replace("(Clone)", "")).Where(g => !names.Contains(g.Key)).Select(g => g.First()).ToArray();
        var trays = piles.Select(t => t.GetComponent<PlateStackBase>().m_platePrefab.GetComponent<Tray>()).Where(t => t != null).ToArray();
        Func<Tray, OrderDefinitionNode, bool> fits = (t, d) => Parts(d).All(x => t.m_slots.Any(s => s.GetPrefabForNode(x.Convert()) != null || s.GetContentRestrictions().Any(c => AssembledDefinitionNode.Matching(c.m_content, x))));
        foreach (var source in piles.Cast<MonoBehaviour>().Concat(lying.Cast<MonoBehaviour>()))
        {   // plates, trays, glasses...
            var pile = source as ServerCleanPlateStack;
            if (pile != null) pile.HandlePickup(server, Vector2.zero); else server.CarryItem(((ServerAttachStation)source).TakeItem());
            yield return null; yield return null;
            GameObject plate = server.InspectCarriedItem();
            PlatingStepData kind = plate.GetComponent<ServerPlate>().GetPlatingStep();
            var on = plate.GetComponent<ServerIngredientContainer>();
            var free = stations.Where(s => s != null && s.InspectItem() == null && s.CanAttachToSelf(plate)).OrderBy(s => s.GetComponents<MonoBehaviour>().Length).ToArray();
            var counter = free.FirstOrDefault(s => s.name.ToLower().Contains("counter")) ?? free.First();
            var tray = plate.GetComponent<Tray>();
            string name = plate.name.Replace("(Clone)", "") + " ";
            Logger.LogInfo("PICK " + name + "at " + counter.name + " " + counter.transform.position);
            foreach (var g in items.Where(i => i.GetComponent<PreparationContainer>() != null && i.GetComponent<WorkableItem>() == null).GroupBy(i => i.GetComponent<PreparationContainer>().m_ingredientOrderNode.m_uID).Where(g => g.Count() > 1)) Logger.LogInfo("PICK same food: " + string.Join(", ", g.Select(i => i.name).ToArray()));
            foreach (var d in Dishes().Where((x, i) => i % shares == share - 1 && x.m_platingStep == kind))
            {
                var parts = Parts(d);
                if (tray != null && !fits(tray, d)) continue;
                tested.Add(d);
                // two DLCs' buns count as the same food: a player takes either, so the dish must work with each
                foreach (var bun in items.Where(i => i.GetComponent<PreparationContainer>() != null && i.GetComponent<WorkableItem>() == null && parts.Any(x => Is(i, x))).DefaultIfEmpty())
                {
                    if (bun != null && parts.Any(x => looked.Add(bun.name + bun.GetInstanceID() + Text(x))))
                    {   // built on the counter, every filling it takes must be seen in it
                        NetworkUtils.RegisterSpawnablePrefab(counter.gameObject, bun);
                        GameObject open = NetworkUtils.ServerSpawnPrefab(counter.gameObject, bun);
                        counter.AddItem(open, Vector2.up);
                        yield return null; yield return null;
                        var look = open.GetComponentInChildren<BurgerBunCosmeticDecisions>();
                        if (look != null)
                            foreach (var x in parts.Where(x => !Is(bun, x) && open.GetComponent<PreparationContainer>().m_containerRestrictions.GetContentRestrictions().Any(c => AssembledDefinitionNode.Matching(c.m_content, x))))
                            {
                                shown++;
                                if (typeof(BurgerBunCosmeticDecisions).GetMethod("GetBurgerPrefab", All).Invoke(look, new object[] { x.Convert() }) as GameObject == null) { bad++; Logger.LogInfo("PICK bad unseen in " + bun.name + ": " + Text(x)); }
                            }
                        NetworkUtils.DestroyObject(counter.TakeItem());
                        yield return null;
                    }
                    dishes++;
                    string which = name + (bun != null ? "with " + bun.name + bun.GetInstanceID() + " " : "");
                    var seen = new System.Collections.Generic.HashSet<string>();
                    var todo = new System.Collections.Generic.Stack<int[]>();
                    int[] live = null;   // which parts lie on the plate right now
                    bool many = parts.Length > 8;   // too many orders to try each: 25 by chance
                    if (!many) for (int i = 0; i < parts.Length; i++) todo.Push(new[] { i });
                    var dice = new System.Random(1);
                    for (int t = 0; many && t < 25; t++)
                    {
                        int[] mixed = Enumerable.Range(0, parts.Length).OrderBy(i => dice.Next()).ToArray();
                        for (int n = parts.Length; n > 0; n--) todo.Push(mixed.Take(n).ToArray());
                    }
                    while (todo.Count > 0)
                    {
                        if (Time.realtimeSinceStartup > end) { cut = true; break; }
                        int[] path = todo.Pop(), before = path.Take(path.Length - 1).ToArray();
                        string state = which;
                        foreach (int i in before) if (state[0] != '!') state = after[state + "|" + Text(parts[i])];
                        if (state[0] == '!') continue;
                        string step = state + "|" + Text(parts[path[path.Length - 1]]);
                        if (!after.ContainsKey(step))
                        {
                            if (live == null || !live.SequenceEqual(before))
                            {
                                foreach (var c in on.GetContents()) if (c.m_freeObject != null) NetworkUtils.DestroyObject(c.m_freeObject);
                                on.Empty();
                                live = new int[0];
                                yield return null;
                            }
                            for (int at = live.Length; at < path.Length; at++)
                            {
                                var part = parts[path[at]];
                                string from = which;
                                foreach (int i in path.Take(at)) from = after[from + "|" + Text(parts[i])];
                                string why = null;
                                var prefab = bun != null && Is(bun, part) ? bun : items.FirstOrDefault(i => i.GetComponent<WorkableItem>() == null && Is(i, part));
                                var box = boxes.Where(b => b.Key != null && b.Value.Any(j => AssembledDefinitionNode.Matching(j, part))).Select(b => b.Key).FirstOrDefault(b => stations.Any(s => s != null && s.InspectItem() == b.gameObject));
                                var station = counter;
                                GameObject food = null;
                                if (prefab != null)
                                {
                                    NetworkUtils.RegisterSpawnablePrefab(counter.gameObject, prefab);
                                    food = NetworkUtils.ServerSpawnPrefab(counter.gameObject, prefab);
                                    yield return null;
                                    counter.AddItem(food, Vector2.up);
                                }
                                else if (box != null)
                                {
                                    station = stations.First(s => s != null && s.InspectItem() == box.gameObject);
                                    food = box.gameObject;
                                    Fill(box, boxes[box].First(j => AssembledDefinitionNode.Matching(j, part)), true);
                                }
                                if (food == null)
                                {
                                    if (loose.Add(Text(part)))
                                    {   // such as a pizza: baked after its base took the toppings
                                        Logger.LogInfo("PICK no object: " + Text(part));
                                        var inside = part is CompositeOrderNode ? Parts(((CompositeOrderNode)part).m_composition) : new OrderDefinitionNode[0];
                                        foreach (var b in items.Where(i => i.GetComponent<PreparationContainer>() != null && i.GetComponent<WorkableItem>() == null && inside.Any(x => Is(i, x))))
                                        {
                                            var takes = b.GetComponent<PreparationContainer>().m_containerRestrictions.GetContentRestrictions();
                                            var rest = inside.Where(x => !Is(b, x)).ToArray();
                                            foreach (var x in rest.Where(x => { var r = takes.FirstOrDefault(c => AssembledDefinitionNode.Matching(c.m_content, x)); return r == null || rest.Count(y => AssembledDefinitionNode.Matching(y, x)) > r.m_amountAllowed || r.m_restrictedContent.Any(c => rest.Any(y => AssembledDefinitionNode.Matching(c, y))); }))
                                            { bad++; Logger.LogInfo("PICK bad base " + b.name + " for " + Text(part) + ": doesn't take " + Text(x)); }
                                        }
                                    }
                                    var all = new CompositeAssembledNode { m_composition = on.GetContents().Concat(new[] { part.Convert() }).ToArray() };
                                    bool bunned = on.GetContentsCount() == 1 && on.GetContents()[0].m_freeObject != null;   // the bun alone decides, as with a sauce from its machine
                                    if (!AssembledNodeTransfer.CanCombineWithContents(part.Convert(), on)) why = "refused (no object)";
                                    else if (!bunned && on.HasContents() && GameUtils.GetOrderPlatingPrefab(all, kind) == null && (partial == null || !(bool)partial.Invoke(null, new object[] { all, kind }))) why = "not allowed beside it (no object)";
                                    else AssembledNodeTransfer.CombineWithContents(part.Convert(), on, false);
                                }
                                else
                                {
                                    yield return null;
                                    if (server.InspectCarriedItem() == null) server.CarryItem(plate);   // something hit the chef, who dropped it
                                    if (!station.CanHandlePlacement(server, Vector2.up, context)) why = "refused";
                                    else
                                    {
                                        station.HandlePlacement(server, Vector2.up, context);
                                        if (counter.InspectItem() == plate) server.CarryItem(counter.TakeItem());
                                        else if (server.InspectCarriedItem() == plate && counter.InspectItem() != null && counter.CanHandlePlacement(server, Vector2.up, context))
                                        {   // what was on the plate went into the bun: the plate goes under it now
                                            counter.HandlePlacement(server, Vector2.up, context);
                                            if (counter.InspectItem() == plate) server.CarryItem(counter.TakeItem());
                                        }
                                        yield return null;
                                    }
                                    if (food != null && food == counter.InspectItem()) NetworkUtils.DestroyObject(counter.TakeItem());
                                    if (box != null && food == box.gameObject)
                                    {
                                        if (why == null && box.HasContents()) why = "what was on the plate went into " + box.name;
                                        box.Empty();
                                    }
                                }
                                // the game reads the player's copy of the plate next, which is a moment behind the host's
                                for (int i = 0; i < 60 && plate.GetComponent<ClientIngredientContainer>().GetContentsCount() != on.GetContentsCount(); i++) yield return null;
                                var now = plate.GetComponent<ServerPlate>().GetOrderComposition();
                                string to = why != null ? "!" + why : which + on.GetContentsCount() + Text(now);
                                after[from + "|" + Text(part)] = to;
                                if (why != null) { live = null; break; }
                                holds[to] = now.Simpilfy();   // a copy: the plate itself goes on changing
                                live = path.Take(at + 1).ToArray();
                            }
                        }
                        string result;
                        string wrong = !after.TryGetValue(step, out result) ? "refused when tried again" : result[0] == '!' ? result.Substring(1) : path.Length == parts.Length && !AssembledDefinitionNode.Matching(holds[result], d) ? "the plate holds something else at the end: " + Text(holds[result]) : null;
                        if (wrong != null)
                        {
                            if (!seen.Add(step)) continue;
                            bool belongs = tray == null && trays.Any(t => fits(t, d));   // a meal deal
                            if (belongs) onTray++; else bad++;
                            Logger.LogInfo((belongs ? "PICK on a tray only " : "PICK bad ") + name + d.name + (bun != null ? " with " + bun.name : "") + ": " + string.Join(" + ", path.Select(i => Text(parts[i])).ToArray()) + ": " + wrong);
                            continue;
                        }
                        if (many) continue;
                        var left = Enumerable.Range(0, parts.Length).Where(i => !path.Contains(i)).GroupBy(i => Text(parts[i])).ToArray();
                        if (!seen.Add(result + "|" + string.Join("|", left.Select(g => g.Key + g.Count()).OrderBy(x => x, StringComparer.Ordinal).ToArray()))) continue;
                        foreach (var g in left) todo.Push(path.Concat(new[] { g.First() }).ToArray());
                    }
                    foreach (var c in on.GetContents()) if (c.m_freeObject != null) NetworkUtils.DestroyObject(c.m_freeObject);
                    on.Empty();
                    yield return null;
                    if (cut) break;
                }
                if (cut) { tested.Remove(d); break; }
            }
            if (server.InspectCarriedItem() != null) NetworkUtils.DestroyObject(server.TakeItem());
            yield return null;
        }
        var missed = Dishes().Where((x, i) => i % shares == share - 1 && !tested.Contains(x)).ToArray();
        if (missed.Length > 0) Logger.LogInfo("PICK not tested " + missed.Length + (cut ? " (out of time)" : "") + ": " + string.Join(", ", missed.Select(d => d.name + " on " + (d.m_platingStep != null ? d.m_platingStep.name : "nothing")).ToArray()));
        Logger.LogInfo("PICK " + SceneManager.GetActiveScene().name + " dishes=" + dishes + " steps=" + after.Count + " parts without an object=" + loose.Count + " fillings drawn=" + shown + " on a tray only=" + onTray + " bad=" + bad);
    }


    // What one of the dishes needs made in this utensil, of what it takes.
    private static CompositeOrderNode[] Jobs(ServerIngredientContainer box)
    {
        var all = new System.Collections.Generic.List<OrderDefinitionNode>();
        Action<OrderDefinitionNode> walk = null;
        walk = n => { all.Add(n); var c = n as CompositeOrderNode; if (c != null) foreach (var x in c.m_composition) walk(x); };
        foreach (var d in Dishes()) walk(d);
        var cook = box.GetComponent<CookableContainer>(); var mix = box.GetComponent<MixableContainer>(); var hob = box.GetComponent<ServerCookingHandler>();
        Func<OrderDefinitionNode, bool> takes = f => mix != null ? mix.m_ApprovedIngredients.Any(a => AssembledDefinitionNode.Matching(a, f)) : cook.m_approvedContentsList.GetPrefabForNode(f.Convert()) != null;
        return all.OfType<CompositeOrderNode>().Where(n => (n is CookedCompositeOrderNode ? hob != null && ((CookedCompositeOrderNode)n).m_cookingStep == hob.AccessCookingType : n is MixedCompositeOrderNode && mix != null)
            && Raw(n, mix != null).All(takes)).GroupBy(n => n.name).Select(g => g.First()).ToArray();
    }

    // A mixing bowl holds its ingredients, also while it stands in the oven.
    private static OrderDefinitionNode[] Raw(CompositeOrderNode job, bool bowl)
    {
        return bowl && job is CookedCompositeOrderNode ? ((CompositeOrderNode)job.m_composition[0]).m_composition : job.m_composition;
    }

    private static void Fill(ServerIngredientContainer box, CompositeOrderNode job, bool done)
    {
        var mix = box.GetComponent<ServerMixingHandler>(); var hob = box.GetComponent<ServerCookingHandler>();
        box.Empty();
        bool baked = job is CookedCompositeOrderNode;
        if (mix != null) mix.SetMixingProgress(done || baked ? mix.AccessMixingTime : 0f);
        if (hob != null) hob.SetCookingProgress(done && baked ? hob.AccessCookingTime * 1.01f : 0f); // cooked only above its time
        foreach (var c in Raw(job, mix != null)) box.AddIngredient(c.Convert());
    }

    private static ServerIngredientContainer[] Utensils()
    {
        return FindObjectsOfType<ServerIngredientContainer>().Where(b => b.GetComponent<ServerCookingHandler>() != null || b.GetComponent<ServerMixingHandler>() != null)
            .OrderBy(b => b.transform.position.x + 100 * b.transform.position.z).ToArray();
    }

    // COOK, COOK:3: fill every pot, pan... with the first or the fourth thing that is made in it, ready to serve. RAW, RAW:3: not cooked yet.
    private void Cook(int which, bool done)
    {
        foreach (ServerIngredientContainer box in Utensils())
        {
            var jobs = Jobs(box);
            if (jobs.Length == 0) continue;
            var pick = jobs[(which + (int)Mathf.Abs(box.transform.position.x * 7f)) % jobs.Length];
            Fill(box, pick, done);
            Logger.LogInfo("COOK " + box.name + " " + box.transform.position + " " + pick.name);
        }
    }

    private static Transform[] Seen(Component box)
    {
        return box.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.transform).ToArray();
    }

    // The level's own model among what is seen in a utensil.
    private static Transform Own(Transform[] seen)
    {
        return seen.FirstOrDefault(t => t.name.StartsWith("in")) ?? seen.Select(t => t.parent).FirstOrDefault(t => t != null && t.name.StartsWith("in"));
    }

    // INSIDE: does everything that is made in a utensil show a model of the level in it, before and after it is cooked?
    // What is fried or baked, and steamed batter, has a second model for when it is ready, named "... done".
    private IEnumerator Inside(ServerIngredientContainer box, int[] sum)
    {
        bool flat = box.name.Contains("griddle") || box.name.Contains("roasting");  // there the raw pieces lie side by side, put there by the game
        foreach (CompositeOrderNode job in Jobs(box))
            foreach (bool done in new[] { false, true })
            {
                Fill(box, job, done);
                Transform own = null; Transform[] seen = null; bool good = false;
                for (int i = 0; i < 20 && !good; i++)  // the game may need some frames to tell its client what is in there
                {
                    yield return null;
                    if (i < 2) continue;
                    seen = Seen(box);
                    own = Own(seen);
                    bool game = seen.Any(t => t.name.Contains("Surface") || t.name.Contains("sauce") || t.name.Contains("Fill") || t.name.Contains("_fill_") || done && t.name.StartsWith("raw/"));
                    bool ready = done && own != null && own.name.StartsWith("inside/") && job is CookedCompositeOrderNode
                        && (flat || box.GetComponent<ServerMixingHandler>() != null || box.name.Contains("Frier") || job.m_composition[0] is MixedCompositeOrderNode);
                    good = !game && (own != null ? own.name.Contains(" done") == ready : flat && !done && seen.Any(t => t.name.StartsWith("raw/")));
                }
                sum[0]++;
                if (good) continue;
                sum[1]++;
                Logger.LogInfo("INSIDE bad " + box.name + " " + box.transform.position + " " + job.name + (done ? " done" : "") + ": " + (own != null ? own.name : "no model") + "; the game shows " + string.Join(", ", seen.Select(t => t.parent.name + "/" + t.name).ToArray()));
            }
        box.Empty();
        if (--sum[2] == 0) Logger.LogInfo("INSIDE looks=" + sum[0] + " bad=" + sum[1]);
    }

    // SERVE: hand in the oldest order at the pass.
    private void Serve()
    {
        var flow = FindObjectOfType<ServerCampaignFlowController>();
        var team = flow.GetMonitorForTeam(TeamID.One);
        var orders = team.OrdersController.ActiveRecipes;
        Logger.LogInfo("SERVE orders=" + string.Join(", ", orders.Select(o => o.m_order.name).ToArray()) + " score=" + team.Score.GetTotalScore());
        var first = orders[0].m_order;
        flow.FoodDelivered(first.Convert(), first.m_platingStep, FindObjectOfType<ServerPlateStation>());
        Logger.LogInfo("SERVE " + first.name + " left=" + team.OrdersController.ActiveRecipes.Count + " score=" + team.Score.GetTotalScore());
    }

    // HAND: at every pass, a chef's plate and glass from the clean piles, each with a dish on it. STACKS some seconds later
    // shows what came back, and where.
    private void Hand()
    {
        ICarrier carrier = FindObjectsOfType<PlayerControls>().SelectMany(p => p.GetComponents<MonoBehaviour>()).OfType<ICarrier>().First(c => c is ICarrierPlacement);
        foreach (ServerPlateStation pass in FindObjectsOfType<ServerPlateStation>())
            foreach (PlatingStepData kind in Dishes().Select(d => d.m_platingStep).Distinct())
            {
                ServerCleanPlateStack pile = FindObjectsOfType<ServerCleanPlateStack>().Where(t => t.GetPlatingStep() == kind).OrderByDescending(t => t.GetSize()).First();
                pile.HandlePickup(carrier, Vector2.zero);
                GameObject plate = ((ICarrierPlacement)carrier).TakeItem();
                OrderDefinitionNode dish = Dishes().First(d => d.m_platingStep == kind);
                plate.GetComponent<ServerIngredientContainer>().AddIngredient(dish.Convert());
                pass.GetComponent<ServerAttachStation>().AddItem(plate, Vector2.up);
                Logger.LogInfo("HAND " + dish.name + " on " + kind.name + " at the pass " + pass.transform.position + " back to " + pass.GetReturnStation(kind).transform.position);
            }
    }

    // POUR: which finished pot, pan, blender... may be emptied onto a clean plate or glass, by the game's own test. A dish that
    // none may fill can't be served; one that two kinds of utensil may fill has two places to make it.
    private void Pour()
    {
        ICarrier carrier = FindObjectsOfType<PlayerControls>().SelectMany(p => p.GetComponents<MonoBehaviour>()).OfType<ICarrier>().First(c => c is ICarrierPlacement);
        foreach (PlatingStepData kind in Dishes().Select(d => d.m_platingStep).Distinct())
        {
            ServerCleanPlateStack pile = FindObjectsOfType<ServerCleanPlateStack>().Where(t => t.GetPlatingStep() == kind).OrderByDescending(t => t.GetSize()).First();
            pile.HandlePickup(carrier, Vector2.zero);
            GameObject plate = ((ICarrierPlacement)carrier).TakeItem();
            foreach (ServerIngredientContainer box in Utensils())
            {
                foreach (CompositeOrderNode job in Jobs(box))
                {
                    OrderDefinitionNode dish = Dishes().FirstOrDefault(d => d.m_platingStep == kind && AssembledDefinitionNode.Matching(d, job));
                    if (dish == null) continue;
                    Fill(box, job, true);
                    var empty = new ServerPlate.IngredientContainerAdapter(plate.GetComponent<ServerIngredientContainer>());  // the test puts the food in it
                    Logger.LogInfo("POUR " + dish.name + " " + box.name + " " + box.transform.position + " " + kind.name + " " + plate.GetComponent<Plate>().CanPlaceOnPlate(box.gameObject, empty));
                }
                box.Empty();
            }
            Destroy(plate);
        }
    }

    // PLACES:<layout file>: in how many areas (its "#!zones" map) could each dish be made, by what the game's utensils take, wherever the
    // food comes from? A dish is fine if at least one of its cooked parts can only be made in one area.
    private void Places(string layout)
    {
        string[] map = File.ReadAllLines(layout).Where(l => l.StartsWith("#!zones")).Select(l => l.Split(' ')[1]).ToArray();
        var rows = new System.Collections.Generic.List<System.Collections.Generic.HashSet<string>>();
        foreach (var area in Utensils().GroupBy(b => map[map.Length / 2 - Mathf.RoundToInt(b.transform.position.z / 1.2f)][map[0].Length / 2 + Mathf.RoundToInt(b.transform.position.x / 1.2f)]).OrderBy(g => g.Key))
        {
            rows.Add(new System.Collections.Generic.HashSet<string>(area.SelectMany(b => Jobs(b)).Select(j => j.name)));
            Logger.LogInfo("PLACES area " + area.Key + ": " + string.Join(", ", area.Select(b => b.name + " " + b.transform.position).ToArray()));
        }
        int cooked = 0, bad = 0;
        foreach (OrderDefinitionNode dish in Dishes())
        {
            var parts = new System.Collections.Generic.List<string>();
            Action<OrderDefinitionNode> walk = null;
            walk = n => { var c = n as CompositeOrderNode; if (c == null) return; if (n is CookedCompositeOrderNode || n is MixedCompositeOrderNode) parts.Add(n.name); foreach (var x in c.m_composition) walk(x); };
            walk(dish);
            if (parts.Count == 0) continue;
            cooked++;
            var at = parts.Select(n => rows.Count(row => row.Contains(n))).ToArray();
            if (at.Contains(1) && !at.Contains(0)) { if (at.Any(n => n > 1)) Logger.LogInfo("PLACES part " + dish.name + ": " + string.Join(", ", parts.Where((n, i) => at[i] > 1).ToArray())); continue; }
            bad++;
            Logger.LogInfo("PLACES bad " + dish.name + ": " + string.Join(", ", parts.Select((n, i) => n + " x" + at[i]).ToArray()));
        }
        Logger.LogInfo("PLACES areas=" + rows.Count + " cooked dishes=" + cooked + " bad=" + bad);
    }

    // RENDER: how long the level's camera takes for a 1080p frame. A photo in the same step comes out without the HUD.
    private void RenderTime()
    {
        var rt = new RenderTexture(1920, 1080, 24); var px = new Texture2D(1, 1);
        Camera cam = Camera.allCameras.First(c => c.name == "Camera");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 30; i++) { Draw(cam, rt); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
        Logger.LogInfo("RENDER " + watch.ElapsedMilliseconds / 30f + " ms a frame, renderers=" + FindObjectsOfType<Renderer>().Length);
    }

    // BELLOWS: a chef takes the bellows and pumps three times at each barbecue from the south: how hot they get and how fast they cook then
    private IEnumerator Bellows()
    {
        var chef = FindObjectsOfType<PlayerControls>().OrderBy(p => p.name).First(); var body = chef.GetComponent<Rigidbody>();
        ICarrier hands = chef.GetComponents<MonoBehaviour>().OfType<ICarrier>().First(c => c is ICarrierPlacement);
        ServerBellowsSpray bellows = FindObjectOfType<ServerBellowsSpray>();
        ServerAttachStation counter = FindObjectsOfType<ServerAttachStation>().First(t => t.HasItem() && t.InspectItem() == bellows.gameObject);
        counter.HandlePickup(hands, Vector2.up);
        yield return new WaitForSeconds(0.6f);
        ServerHeatedCookingStation[] coals = FindObjectsOfType<ServerHeatedCookingStation>().OrderBy(t => t.transform.position.x).ToArray();
        Action<string> say = when => { foreach (var c in coals) Logger.LogInfo("BELLOWS " + when + " " + c.transform.position + " heat " + AccessTools.Field(typeof(ServerHeatedStation), "m_heatValue").GetValue(c.GetComponent<ServerHeatedStation>()) + " speed " + AccessTools.Field(typeof(ServerCookingStation), "m_cookingSpeed").GetValue(c)); };
        say("before, in hand " + (hands.InspectCarriedItem() == bellows.gameObject));
        foreach (var c in coals)
            for (int puff = 0; puff < 3; puff++)
            {
                Vector3 to = c.transform.position + Vector3.back * 1.2f; to.y = chef.transform.position.y;
                body.position = to; body.velocity = Vector3.zero; chef.transform.position = to; chef.transform.rotation = Quaternion.identity;
                AccessTools.Method(typeof(ServerBellowsSpray), "StartSpray").Invoke(bellows, null);
                yield return new WaitForSeconds(0.6f);
            }
        say("after");
        counter.HandlePlacement(hands, Vector2.up, default(PlacementContext));
        yield return new WaitForSeconds(0.6f);
        Logger.LogInfo("BELLOWS back on its counter " + (counter.InspectItem() == bellows.gameObject));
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
