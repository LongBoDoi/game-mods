# Last Frontier One World Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each player can be in a different Last Frontier place at the same time. All five places live in one level, and a road sign moves only the chef who used it.

**Architecture:**
- The generator builds one scene, `s_lf_world`, holding all five places side by side along x. The Homestead stays at the origin, so its coordinates, `homestead.grid` and Rearrange are unchanged.
- Every machine loads that one scene, so network entity IDs match everywhere.
- Which place a chef is in comes from its position, read against `LF|place|<key>|WxH` markers. Nothing about it is stored or synced.
- Travel teleports the chef: the host moves it and the game's own position sync carries the move to the owner.
- ChefCam gives each player a view of their own place. Without ChefCam on every PC, travel moves the whole team at once (today's rule, without the level load).

**Tech Stack:**
- C# 5 (`mcs -langversion:5`), net35, Unity 2017.4, BepInEx 5 + Harmony.
- Python 3 + UnityPy for the level generator (`levels/build_frontier.py`, `CustomLevels/lvgen`).
- `tests/run.sh` (Core under mono) and the in-game probe (`probe/run.sh`).

**Spec:** none written. The decisions below (D1–D6) were agreed in conversation on 2026-12-10 and stand in for one. Confirm them before Task 1.

## Decisions (defaults; confirm before starting)

- **D1. Split or team travel.** Players travel alone only when every PC in the room runs ChefCam with View not Off. Otherwise a road sign moves the whole team (no level load).
- **D2. Hands empty.** A chef holding something cannot travel ("Put it down first."). This keeps the wagon the only way to move goods between places.
- **D3. One shared wagon.** Cargo loaded in any region can be unloaded at home at once by anyone, with the same capacity as today.
- **D4. Festival day.** While the festival is open (08:00–20:00 on its day), every order is a festival guest. The home restaurant closes and cannot open, because the level has one order list.
- **D5. Loading a save.** Everyone starts at the Homestead spawns.
- **D6. No separate scenes.** The five `s_lf_*` scene files are replaced by `s_lf_world`, with no fallback to separate levels. Places keep their keys (`homestead`, `greenvale`, `meadow`, `festival`, `coast`), so saved node states (`greenvale.mushroom.03`…) still match.

## Global Constraints

- **Place layout:** centres at x = 0 (homestead), −160 (greenvale), +160 (meadow), −320 (coast), +320 (festival), all at z = 0 and floor y = 0. The 160 m spacing keeps the scenery rings (55 m) and camera views (about 25 m past an edge) from reaching a neighbour.
- **State keys:** node and plot state keys stay `<place>.<id>` exactly as today.
- **Entity budget:** at most 700 network entities in `s_lf_world` at load, out of the game's 1022. Items are capped at 120 for the whole level.
- **Optional mods:** LastFrontier still installs and runs without ChefCam, and reads ChefCam only by reflection.
- **Language:** every new player-facing string goes through `Lang.T`/`Lang.F` with English and Vietnamese. Chinese goes in `lang.tsv` via `tools/langtable.py`.
- **Concurrent work:** another session is changing `Art/Scenery*.cs`, `UI/Tutorial.cs` and `Core/Tour.cs`. Rebase on it before Tasks 3 and 4 and keep its interfaces.

## Review Focus

1. **Two chefs, one player.** A solo player's chef A travels to Greenvale while chef B stays home. Chef switching must cut the view between places, and B's labels and prompts must still work. Probe step: Task 6.
2. **Plates in the festival kitchen.** Plates served at the festival pass must come back to the festival's return, not the Homestead's. Probe step: Task 5.
3. **Item cap across places.** The 120-item cap is shared. A busy restaurant must not make forage nodes in another place stop spawning without a reason shown. Probe step: Task 5.
4. **Respawn with ChefSkills installed.** A chef who drowns at the coast must respawn at the coast. If ChefSkills' Quick Respawn is active, it may still pick its own spot. Probe step: Task 7.
5. **Old saves.** A save written before this change (`"scene":"greenvale"`) loads with everyone at home and every node state intact. Core test: Task 4.

---

### Task 1: Spike — one level with all five places (go/no-go)

**Files:**
- Modify: `Overcooked2/LastFrontier/levels/build_frontier.py`. `build(lay, no_cr)` gets an optional `into=None, origin=(0.0, 0.0)`; new `build_world(lays, no_cr)`; `--world` flag in `main()`.
- Create: `Overcooked2/LastFrontier/probe/steps-world.txt`
- Modify: `Overcooked2/LastFrontier/Game/DebugApi.cs`. Add `Entities()` returning `"ok entities=<n> ms=<frame ms>"`: the live network entities counted from `EntitySerialisationRegistry`, and `Time.smoothDeltaTime` in ms.

**Interfaces:**
- Produces: the `s_lf_world` scene with info key `LF_World` and the `HUB_RECIPES` recipe list. Each place is offset by its constraint centre.
- Produces: one `KillPlane` copy per place, sized as `build()` sizes it today.
- Produces: `GridManager.m_gridHalfSize` covering all places.
- Produces: a Transform marker `LF|place|<key>|<W>x<H>` at each place centre (W, H in tiles).
- Produces: markers `LF|spawn|<key>.<1-4>` at each non-homestead place's spawn tiles. The real `Chefs` stay on the Homestead spawns.

- [ ] **Step 1:** Implement `build_world` by building each layout into one `Bundle` at its origin.
  - Reuse `build()` and add `origin` to `pos()`.
  - Copy `KillPlane` per place.
  - Skip the camera and `Chefs` edits for every place except the Homestead.
  - Assert `set(FESTIVAL_RECIPES) <= set(HUB_RECIPES)`.
  - `--world` writes `info_lastfrontier` + `s_lf_world` to a scratch folder `.tools/frontier-work/world-set/`, not over the shipping set.
- [ ] **Step 2:** Run `python3 levels/build_frontier.py --world`. Expected: `verify` passes for the one scene, and `homestead.grid` is unchanged (`git diff --exit-code levels/homestead.grid`).
- [ ] **Step 3:** Write `probe/steps-world.txt`:
  ```
  LOADLF world
  WAIT 5
  LF Entities
  EXPECTRE ^ok entities=(\d{1,2}|[1-6]\d\d|700) ms=
  SHOT world_home
  LF MoveTo 0 landmark old_trail
  WAIT 2
  LF Entities
  SHOT world_greenvale
  LF MoveTo 0 landmark shipwreck
  WAIT 2
  LF Entities
  SHOT world_coast
  LF MoveTo 0 stage festival
  WAIT 2
  LF Entities
  SHOT world_festival
  ```
  `MoveTo` already teleports on the host. Use only markers that appear once in the world: `travel|homestead`, `intake|cargo` and the supply crates now exist in several places. Bind may log wrong state keys here; that is expected until Task 3.
- [ ] **Step 4:** Point the probe at the scratch set: `SET_SRC=.tools/frontier-work/world-set STEPS=probe/steps-world.txt bash probe/run.sh 400`. `run.sh` needs `SET_SRC` to be overridable; make that a one-line change. Expected: `PROBE DONE fails=0`.
- [ ] **Step 5:** Record in the commit message:
  - the entity count;
  - load time against `s_lf_homestead` (the LOADLF log timestamps);
  - frame time in each place (the `ms=` values).

  **Go** if entities ≤ 700, load ≤ 1.5× the Homestead's, and frame time ≤ 1.2× the Homestead's. **No-go:** stop and report the numbers to the user.
- [ ] **Step 6:** Commit with `git commit -m "LastFrontier: one-world level spike (--world)"`.

### Task 2: Places — which place a point is in

**Files:**
- Create: `Overcooked2/LastFrontier/Core/Places.cs`
- Create: `Overcooked2/LastFrontier/Game/Where.cs`
- Test: `Overcooked2/LastFrontier/tests/PlacesTests.cs`

**Interfaces:**
- Produces (Core):
  - `public sealed class Place { public string key; public float x0, z0, x1, z1; }`
  - `public static class Places { public static string Of(IList<Place> all, float x, float z); public static Place Parse(string id, float cx, float cz); }`
  - `Of` returns `""` outside every place. `Parse("greenvale|34x24", cx, cz)` gives bounds of ±W·1.2/2 and ±H·1.2/2 around the centre, widened by 2 m.
- Produces (Game):
  - `internal static class Where { void Scan(List<Marker> all); string Of(Vector3 p); string OfChef(PlayerControls c); Vector3 Spawn(string place, int slot); Vector3 Centre(string place); }`
  - `Spawn` falls back to the Homestead's real chef spawns for `homestead`.

- [ ] **Step 1:** Write the failing test.
  ```csharp
  public static class PlacesTests
  {
      public static int Run()
      {
          int fail = 0;
          var all = new List<Place> { Places.Parse("homestead|40x28", 0f, 0f), Places.Parse("greenvale|34x24", -160f, 0f) };
          if (Places.Of(all, 0f, 0f) != "homestead") fail++;
          if (Places.Of(all, -160f + 21f, 0f) != "greenvale") fail++;  // 20.4 m half width + 2 m margin
          if (Places.Of(all, -160f + 23f, 0f) != "") fail++;
          if (Places.Of(all, 80f, 0f) != "") fail++;
          if (Places.Parse("bad", 0f, 0f) != null) fail++;
          return fail;
      }
  }
  ```
- [ ] **Step 2:** Run `bash tests/run.sh`. Expected: compile error, because `Places` is not defined.
- [ ] **Step 3:** Implement `Core/Places.cs`. Then implement `Game/Where.cs`, which reads `LF|place|…` and `LF|spawn|…` markers from `Bind.All`. Call `Where.Scan` from `Frontier` right after `Bind.Scan()`.
- [ ] **Step 4:** Run `bash tests/run.sh`. Expected: `ALL PASS`.
- [ ] **Step 5:** Commit with `git commit -m "LastFrontier: places by position"`.

### Task 3: Ship the one-world level and bind every place

**Files:**
- Modify: `levels/build_frontier.py`. `build_all` writes only `s_lf_world` into `CustomLevels/lastfrontier/` and deletes the five old scene files. `verify()` expects `["info_lastfrontier", "s_lf_world"]`.
- Modify: `Game/Frontier.cs:48-57`. `Active` means the scene name is `s_lf_world`. Remove `SceneKey`.
- Modify: `Game/Menu.cs:67`. `FirstScene = "s_lf_world"`.
- Modify: `Game/Stations.cs:92`, `:413`, `:1551`, `:1571`. Add a `place` field to `Slot`, set from `Where.Of(m.t.position)` in `Make`, and use `s.place` wherever `Frontier.SceneKey` was read.
- Modify: `Game/Rearrange.cs:61`, `Game/DebugApi.cs:616`, `Game/Orders.cs:81,118` (the orders lines are only re-pointed here; Task 5 changes their rules).
- Modify: `Game/Bind.cs:33`. Add `Find(string kind, string id, string place)`. Audit every `Bind.Find`/`OfKind` caller (`grep -rn "Bind\.\(Find\|OfKind\)" Game UI Art`) and pass the place wherever the same kind|id exists in several places: `travel|homestead`, `intake|cargo`, `crate|supply.*`, `fish|NN`.
- Modify: `Game/Journey.cs`. Until Task 6, `Go(to)` moves every chef to `Where.Spawn(to, slot)` (team travel) instead of loading a level, because the old scenes are gone after this task.
- Modify: `Art/Scenery.cs:42-49`. Build one ring per place: filter `Ground.Areas(all)` to the place's bounds, `theme = SceneryPlan.Theme("s_lf_" + place)`, seed by place key.
- Modify: `Game/Clock.cs:159-171`. One directional light for the level; check it still finds it.
- Modify: `probe/run.sh`, every `probe/steps-*.txt`, `probe/FrontierProbe.cs` (`LOADLF`).
  - `LOADLF <key>` loads `s_lf_world` and moves chef 0 to that place's spawn.
  - `SCENE <key>` becomes `LF Where 0` + `EXPECT ok place=<key>`.

**Interfaces:**
- Consumes: `Where.Of`, `Where.Spawn` (Task 2).
- Produces: `DebugApi.Where(int chef)` returning `"ok place=<key>"`.

- [ ] **Step 1:** In `probe/steps-m1.txt`, replace every `SCENE <key>` after `LF TravelTo <key>` with `LF Where 0` / `EXPECT ok place=<key>`. Run the probe. Expected: it fails, because `Where` does not exist yet.
- [ ] **Step 2:** Make the changes listed above, then rebuild the set with `python3 levels/build_frontier.py`.
- [ ] **Step 3:** Run `bash tests/run.sh`, then `bash probe/run.sh 900` (m1), `STEPS=probe/steps-m8.txt bash probe/run.sh 900` and `STEPS=probe/steps-scenery.txt bash probe/run.sh 600`. Expected: `PROBE DONE fails=0` in each.
- [ ] **Step 4:** Look at the scenery screenshots of each place. Expected: each place has its own ring and theme, and no ring reaches into another place.
- [ ] **Step 5:** Commit with `git commit -m "LastFrontier: one level for all places"`.

### Task 4: Campaign state without one current scene

**Files:**
- Modify: `Core/World.cs:18`. Remove `scene`.
- Modify: `Core/Json.cs:421`. Ignore an old `scene` field when reading.
- Modify: `Core/Actions.cs:557,565,640-660`.
  - `Interval` and `MaxOrders` test `Festival.Open(w)` instead of the scene.
  - `Travel.CanGo(World w, string from, string to)`.
  - `Travel.Arrive(World w, string who, string to)` pushes the `arrived` feed with `who`.
- Modify: `Core/Tour.cs:66,69`. `"travel"` and `"home"` take the local chef's place as a parameter.
- Modify: `UI/Tutorial.cs:258,268,508`, `Game/Map.cs:46`. Use `Where.OfChef` of the local player's selected chef.
- Test: `tests/CoreTests.cs`

**Interfaces:**
- Produces: `Travel.CanGo(World, string from, string to) -> bool`, `Travel.Arrive(World, string who, string to)`.

- [ ] **Step 1:** Write the failing tests in `CoreTests`.
  - `CanGo(w, "homestead", "greenvale")` is true.
  - `CanGo(w, "greenvale", "greenvale")` is false.
  - `CanGo(w, "homestead", "coast")` is false while `w.chapter < Defs.CoastChapter`.
  - Old-save round trip: JSON containing `"scene":"greenvale"` and a node state `greenvale.mushroom.03` reads without error and keeps that node state.
- [ ] **Step 2:** Run `bash tests/run.sh`. Expected: compile error on the new `CanGo` signature.
- [ ] **Step 3:** Implement the changes listed above and update every caller (`grep -rn "w.scene\|CanGo\|Arrive(" Core Game UI`).
- [ ] **Step 4:** Run `bash tests/run.sh`. Expected: `ALL PASS`, including `TourTests`.
- [ ] **Step 5:** Commit with `git commit -m "LastFrontier: no single current scene in the campaign"`.

### Task 5: One order list for two kitchens (D4)

**Files:**
- Modify: `Game/Orders.cs:81,118`.
  - `Serving` is `Festival.Open(w) || w.restaurantOpen`.
  - In `Seat`, while `Festival.Open(w)`, set `Seating = "guest"` and offer only `Defs.FestivalDishes`.
- Modify: `Core/Defs.cs`. Add `FestivalDishes` (the dish ids of `FESTIVAL_RECIPES`).
- Modify: `Core/Actions.cs`. `Restaurant.SetOpen(w, true, …)` refuses while `Festival.Open(w)`. When the festival opens, `Sim.Tick` closes the restaurant.
- Modify: `Game/Stations.cs`. The sign shows "Closed for the festival today." while the festival is open.
- Test: `tests/CoreTests.cs`, `probe/steps-m1.txt` (festival section)

- [ ] **Step 1:** Write the failing Core tests.
  - On the festival day at 09:00, `Restaurant.SetOpen(w, true, "")` leaves `w.restaurantOpen == false`.
  - With the restaurant open at 07:59, ticking past 08:00 closes it.
  - `Defs.FestivalDishes` has 8 ids, and each one has a dish definition.
- [ ] **Step 2:** Run `bash tests/run.sh`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `bash tests/run.sh`. Expected: `ALL PASS`.
- [ ] **Step 5:** Extend the probe's festival section.
  - Serve at the festival pass, then `LF State` / `EXPECTRE` showing the festival score went up.
  - Wait for the plate return and `LF Plates festival` → `EXPECTRE ^ok plates=[1-9]`. Add `Plates(place)`, which counts plate entities inside the place, to `DebugApi`.
  - Log the live item count with `LF Entities` after a busy restaurant stretch (Review Focus 3).
- [ ] **Step 6:** Run `bash probe/run.sh 900`. Expected: `PROBE DONE fails=0`.
- [ ] **Step 7:** Commit with `git commit -m "LastFrontier: festival and restaurant share one order list"`.

### Task 6: Travel moves the chef, not the level (D1, D2)

**Files:**
- Modify: `Game/Journey.cs`. Rewrite as `public static bool Go(string to, uint chefId)`. Remove `LoaderType`, `s_load`, `s_leaving` and the level load.
- Modify: `Game/Stations.cs:1486-1510,1543-1545`.
  - The sign prompt reads "Travel to {0}?" in split mode and keeps today's "Travel to {0}? The whole team goes." in team mode.
  - The `Op` carries `n = EntitySerialisationRegistry.GetId(chef)`.
  - A chef holding something gets "Put it down first." (D2).
- Modify: `Game/DebugApi.cs:296`. `TravelTo(string key, int chef = 0)`.
- Modify: `probe/steps-m1.txt`, `probe/steps-m8.txt`. Trips use `LF TravelTo <key> <chef>` + `LF Where <chef>`.

**Interfaces:**
- Consumes: `Where.Spawn`, `Where.OfChef` (Task 2), `Travel.CanGo/Arrive` (Task 4), `Split.Allowed` (Task 8; until then, treat it as `true`).
- Produces: `Journey.Go(string to, uint chefId) -> bool`, replacing Task 3's team-only `Go(to)`. It runs on the host and does the following:
  - validate;
  - save;
  - move the chef's transform and `Rigidbody.position` to `Where.Spawn(to, slot)`, where slot = the chef's player index + 1;
  - in team mode, move every chef.

  The owner's machine follows through the game's chef correction. If the probe shows a pull-back, add the ChefSkills `Warp.HoldCorrection` approach (`ChefSkills/Specials/Modules/Teleport.cs:632-660`).

- [ ] **Step 1:** Edit the m1 probe trip to:
  ```
  LF TravelTo greenvale 0
  EXPECT ok travelling to greenvale
  WAIT 2
  LF Where 0
  EXPECT ok place=greenvale
  LF Where 1
  EXPECT ok place=homestead
  ```
  Then run it. Expected: FAIL on `LF Where 1`, because Task 3's travel still moves both chefs.
- [ ] **Step 2:** Implement.
- [ ] **Step 3:** Add a carry check to the probe: `LF Give 0 tomato` / `LF TravelTo greenvale 0` / `EXPECT refused`.
- [ ] **Step 4:** Add a two-chefs check (Review Focus 1). ChefCam is installed as in the ChefCam wiring run, with EveryChef off.
  - Chef 0 travels.
  - `LF Switch 0` swaps to chef 1 (add it to `DebugApi` if it is missing).
  - `SHOT two_chefs_switch`. Expected: the view is cut to the Homestead, and labels are present.
- [ ] **Step 5:** Run `bash probe/run.sh 900` and `STEPS=probe/steps-m8.txt bash probe/run.sh 900`. Expected: `PROBE DONE fails=0`.
- [ ] **Step 6:** Commit with `git commit -m "LastFrontier: travel moves one chef"`.

### Task 7: Respawn in the chef's own place

**Files:**
- Create: `Game/Respawn.cs`. Add Harmony prefixes on `ServerPlayerRespawnBehaviour.RespawnCoroutine` and `ClientPlayerRespawnBehaviour.RunSpawnAtSpawnPoint`, at `Priority.High` so ChefSkills' own prefixes run after and can override.
- Test: `probe/steps-world.txt`

**Interfaces:**
- Consumes: `Where.OfChef`, `Where.Spawn`.
- Produces: before a respawn, `PlayerRespawnBehaviour.m_startLocation` is set to `Where.Spawn(place, slot)`, and `m_startParent` is set to `null`, on every machine. The client reaches the behaviour through the field `ClientPlayerRespawnBehaviour.m_PlayerRespawnBehaviour`.

- [ ] **Step 1:** Add to the probe:
  ```
  LF TravelTo coast 0
  LF MoveTo 0 fish 01
  LF Push 0 0 0 3
  WAIT 6
  LF Where 0
  EXPECT ok place=coast
  ```
  `Push` shoves the chef 3 m north into the sea; add it to `DebugApi` if it is missing. Run the probe. Expected: FAIL, with `place=homestead`.
- [ ] **Step 2:** Implement `Game/Respawn.cs`.
- [ ] **Step 3:** Run the probe again. Expected: `PROBE DONE fails=0`. Run it once more with ChefSkills installed (Review Focus 4). Expected: the chef respawns at the coast, or at ChefSkills' Quick Respawn spot if that skill is picked.
- [ ] **Step 4:** Commit with `git commit -m "LastFrontier: respawn in the chef's place"`.

### Task 8: Split or team mode (D1)

**Files:**
- Create: `Game/Split.cs`
  - `internal static class Split { static bool Allowed; static bool LocalChefCam(); }`
  - `LocalChefCam()` reads `ChefCam.Plugin.Mode` by reflection and is true when it is not `Off`.
  - `Allowed` is true when this PC's value is true and every lobby member's data says the same.
- Modify: `Net/FrontierNet.cs:115-126,175+`.
  - The member data value becomes `<proto>|<version>|cc=<0|1>`.
  - Add `internal static bool EveryoneChefCam()`.
  - `HasOurs` keeps accepting values without `cc` (as `cc=0`).
- Modify: `Game/Cutscene.cs`. In team mode with the game's camera, the `GetIdealLocation` postfix also shifts the framing to `Where.Centre(team place)`. Task 1's spike shows whether `m_maxRDistance` clamps the shift; if it does, also patch the clamp centre.
- Test: `tests/NetTests.cs` (member value parsing), probe.

- [ ] **Step 1:** Write the failing `NetTests`.
  - `FrontierNet.ParseMember("7|1.0.0|cc=1")` gives proto 7 and chefCam true.
  - `"7|1.0.0"` gives chefCam false.
  - `"x"` gives null.

  Move the parsing into `Net/Pieces.cs` so it compiles under mono.
- [ ] **Step 2:** Run `bash tests/run.sh`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `bash tests/run.sh`. Expected: `ALL PASS`.
- [ ] **Step 5:** Run the probe without ChefCam installed. `LF TravelTo greenvale 0`, then `LF Where 1` → `EXPECT ok place=greenvale` (team mode moved both). Take `SHOT team_mode_greenvale`. Expected: the game's camera frames Greenvale.
- [ ] **Step 6:** Commit with `git commit -m "LastFrontier: split travel needs ChefCam on every PC"`.

### Task 9: Docs and release checks

**Files:**
- Modify: `LastFrontier/README.md`. Play: "a road sign takes you there". Online: the D1 rule.
- Modify: `LastFrontier/ARCHITECTURE.md`. Section 2's first row, the section 6 limits ("Everyone in a scene sees the same scene…" and the 5-scene template limit), section 3 Expeditions, and a new place-layout note.
- Modify: `ChefCam/README.md`. Add "With LastFrontier: needed on every PC for players to split up".
- Check: `ModUpdater/Catalog.cs:60` and `installer/Install.ps1:687-700` copy the `lastfrontier` folder whole. Expected: no change needed; `Install-FrontierScenes` already deletes the old folder first.
- Check: `RandomLevel` leaves `s_lf_world` out (it filters the `s_lf_` prefix).

- [ ] **Step 1:** Make the doc edits. Run `python3 tools/langtable.py check LastFrontier`. Expected: no missing keys.
- [ ] **Step 2:** Run the full probe set (`steps-m1`, `-m8`, `-menu`, `-layout`, `-scenery`, `-tutorial`, `-world`). Expected: `fails=0` in each.
- [ ] **Step 3:** Commit with `git commit -m "LastFrontier: docs for one world"`.
