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
        h.Patch(AccessTools.Method(typeof(FixedAspectRatio), "ComputeAspectRatioRect"), prefix: new HarmonyMethod(typeof(LevelProbe), "NoBars"));
        Camera.onPreCull += c => { if (topView && c != null && c.name == "Camera") { c.transform.position = topPos; c.transform.rotation = topRot; } };
    }

    private static bool SkipSkills(IEnumerator original, ref IEnumerator __result) { __result = original; return false; }
    // without a window the screen is 640x480, which the game letterboxes; the photos are 16:9 like a player's screen
    private static bool NoBars(ref Rect __result) { __result = new Rect(0f, 0f, 1f, 1f); return false; }

    private void Update()
    {
        AudioListener.volume = 0f;
        Application.targetFrameRate = Time.timeSinceLevelLoad < 15f ? 30 : 10;   // enough for the steps, and a third of the work
        if (!started)
        {
            if (SceneManager.GetActiveScene().name != "StartScreen") return;
            started = true;
            due = Time.realtimeSinceStartup + 12f;
        }
        if (index >= steps.Length || Time.realtimeSinceStartup < due || loading != null) return;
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
        else if (a.StartsWith("LOAD:")) { loading = a.Substring(5); AccessTools.TypeByName("OC2DIYLevel.DIYLevelAssetBundleManager").GetMethod("LoadLevelServer", All).Invoke(null, new object[] { loading }); }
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
        else if (a.StartsWith("COOK")) Cook(a.Length > 5 ? int.Parse(a.Substring(5)) : 0);
        else if (a == "HEAT") foreach (ServerCookingHandler h in ServerCookingHandler.GetCookingHandlers()) { var own = Own(Seen(h)); Logger.LogInfo("HEAT " + h.name + " " + h.transform.position + " " + h.GetCookingProgress() + " s of " + h.AccessCookingTime + ", the client has " + h.GetComponent<ClientCookingHandler>().GetCookingProgress() + " and shows " + (own != null ? own.name : "nothing of ours")); }
        else if (a == "INSIDE") { var all = Utensils(); var sum = new[] { 0, 0, all.Length }; foreach (var box in all) StartCoroutine(Inside(box, sum)); }
        else if (a == "SERVE") Serve();
        else if (a == "BELLOWS") StartCoroutine(Bellows());
        else if (a == "PLATES") Plates();
        else if (a == "HAND") Hand();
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

    // MENU: each dish of the level must come out of the game's matching as its own model (they are laid out at x 300 for a
    // photo), and each of its steps must have a utensil that takes all it needs.
    private void Menu()
    {
        var items = new System.Collections.Generic.List<GameObject>();  // what comes out of the crates, chopped or not
        foreach (PickupItemSpawner s in FindObjectsOfType<PickupItemSpawner>())
            for (var p = typeof(PickupItemSpawner).GetField("m_itemPrefab", All).GetValue(s) as GameObject; p != null && !items.Contains(p); )
            {
                items.Add(p);
                var w = p.GetComponent<WorkableItem>();
                p = w != null ? w.GetNextPrefab() : null;
            }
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
        var p = item.GetComponent<IngredientPropertiesComponent>();
        return p != null && AssembledDefinitionNode.Matching(p.GetOrderComposition(), what);
    }

    // PLATES: put dishes on real plates and glasses, last of the menu first, and lay those out at x 300, z -20 for a photo.
    private void Plates()
    {
        var dishes = Dishes().Reverse().ToList();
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

    // COOK, COOK:3: fill every pot, pan... with the first or the fourth thing that is made in it, ready to serve.
    private void Cook(int which)
    {
        foreach (ServerIngredientContainer box in Utensils())
        {
            var jobs = Jobs(box);
            if (jobs.Length == 0) continue;
            var pick = jobs[(which + (int)Mathf.Abs(box.transform.position.x * 7f)) % jobs.Length];
            Fill(box, pick, true);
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
                    bool game = seen.Any(t => t.name.Contains("Surface") || t.name.Contains("sauce") || t.name.Contains("Fill") || t.name.Contains("_fill_"));
                    bool ready = done && own != null && own.name.StartsWith("inside/") && job is CookedCompositeOrderNode
                        && (box.GetComponent<ServerMixingHandler>() != null || box.name.Contains("Frier") || job.m_composition[0] is MixedCompositeOrderNode);
                    good = own != null && !game && own.name.Contains(" done") == ready;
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
