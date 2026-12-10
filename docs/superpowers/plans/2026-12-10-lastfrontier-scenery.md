# Last Frontier Scenery Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fill the black around every Last Frontier scene with land built in code that continues each place past the playable edge.

**Architecture:**
- A pure planner (`Art/SceneryPlan.cs`, no Unity types, unit-tested under mono) reads the map's ground and water rectangles. It decides the bounds, the theme, and which water and roads continue past each side.
- `Art/Scenery.cs` turns that plan into a terrain ring, water, and scattered props under its own root `LF_Scenery`. It is built once per scene from `Dress.Scene`.
- `Clock` paints the camera background in the theme's far colour, scaled by daylight.

**Tech Stack:**
- C# 5 (`-langversion:5`: no string interpolation, no `=>` members).
- Unity 2017.4 and BepInEx 5 + Harmony.
- mono `mcs` for tests.
- The in-game probe (`probe/run.sh`).

**Spec:** `docs/superpowers/specs/2026-12-10-lastfrontier-scenery-design.md`

## Global Constraints

- Ring reach: **40 m south; 55 m north, east and west** of the map bounds.
- South band: **within 10 m south of the map, nothing (terrain or prop) above 2 m**. South hills at most **6 m**. Hills elsewhere at most **12 m**.
- Seam: the first **2 m** outside the map is flat at y = `Ground` top (0.004), and its colour matches the map's edge.
- Edge sampling:
  - water within **2 tiles** (1.2 m tiles) of a side continues as water;
  - dirt within **3 tiles** continues as road;
  - anything else continues as the theme's land.
- Budget per scene: **≤ 150,000 vertices, ≤ 8 renderers, build ≤ 100 ms**. One log line per build.
- Shadows: casting **off** for everything under `LF_Scenery`.
- Determinism: seed only from the scene name through `Dress.Seed`. Never use `UnityEngine.Random` or `System.Random` without a seed. Every PC must build identical scenery.
- Far clip: world cameras under **110 m** are raised to 110 m in Frontier scenes. The original value is logged.
- Directions: north = +z (row 0 of a layout), east = +x (`build_frontier.py:361`).
- **No commits.** The working tree holds the user's uncommitted rearrange work in `Art/Dress.cs`, `Art/Props.cs`, `Game/DebugApi.cs` and others. Only the user commits. Edit those files only at the hooks named here.
- Log text follows the existing files (Vietnamese log lines, prefix `Last Frontier: `).

## Review Focus

Five ways this could fail that the unit tests don't exercise, most likely first:

1. **Rearranging in Homestead:** `Dress.Scene` runs again. The scenery must not be rebuilt, and its water must keep bobbing. → probe step in Task 5.
2. **Travelling to another scene and back:** the scenery is built fresh in each scene (build count 1 per scene), with the new scene's theme. → probe step in Task 5.
3. **An unknown future `s_lf_*` scene:** it gets the `default` theme and builds without errors. → unit test in Task 1.
4. **Night:** the scenery and the camera background darken with the sun, with no bright band at the ring's edge. → probe shot at 23:00 in Task 5.
5. **Coast:** no dirt lip and no foam line where the map's sea meets the scenery's sea, and the two water surfaces bob in phase. → probe shots in Task 5, plus the shared clock in Task 2.

---

### Task 1: The pure planner

**Files:**
- Create: `Overcooked2/LastFrontier/Art/SceneryPlan.cs`. Namespace `LastFrontier.Art`, `using System; using System.Collections.Generic;` only, no UnityEngine.
- Create: `Overcooked2/LastFrontier/tests/SceneryPlanTests.cs`. Same style as `tests/LayoutTests.cs`: static class, `public static int Run()`, `Check`/`Eq` helpers.
- Modify: `Overcooked2/LastFrontier/tests/run.sh`. Add `"$ROOT/Art/SceneryPlan.cs"` to both `srcs` and the .NET 3.5 `lib` list, next to `Net/Pieces.cs`.

**Interfaces:**
- Produces:
  - `public sealed class Patch { public string type; public float x0, z0, x1, z1; }`. A ground or water rectangle in metres; `type` is `grass|dirt|sand|wood|stone|water`.
  - `public sealed class Strip { public int side; public string type; public float from, to; }`.
    - `side` is `SceneryPlan.North=0, East=1, South=2, West=3`.
    - `type` is `"water"` or `"road"`.
    - `from` and `to` run along the side: x for North and South, z for East and West, with `from < to`.
  - `public static class SceneryPlan`:
    - `const float Tile = 1.2f`.
    - `static float Reach(int side)`: 40 for South, 55 otherwise.
    - `static bool Bounds(List<Patch> areas, out float x0, out float z0, out float x1, out float z1)`: false when the list is empty.
    - `static List<Strip> Edges(List<Patch> areas)`.
    - `static string Theme(string sceneName)`.
    - `static float Outside(float x0, float z0, float x1, float z1, float x, float z)`: distance from the rectangle, 0 inside.

- [ ] **Step 1: Write the failing tests** in `SceneryPlanTests`:

```csharp
// Map 10x10 tiles: x 0..12, z 0..12. Water column at x 4.8..6.0 runs the full height; a road row at z 4.8..6.0
// (4 tiles from the south edge, 5 from the north) runs the full width.
static List<Patch> Map() { return new List<Patch> {
    new Patch { type = "grass", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 12f },
    new Patch { type = "water", x0 = 4.8f, z0 = 0f, x1 = 6f, z1 = 12f },
    new Patch { type = "dirt",  x0 = 0f, z0 = 4.8f, x1 = 12f, z1 = 6f } }; }

float x0, z0, x1, z1;
Check(SceneryPlan.Bounds(Map(), out x0, out z0, out x1, out z1), "bounds found");
Eq(0f, x0, "x0"); Eq(12f, x1, "x1"); Eq(0f, z0, "z0"); Eq(12f, z1, "z1");
Check(!SceneryPlan.Bounds(new List<Patch>(), out x0, out z0, out x1, out z1), "no areas, no bounds");

var e = SceneryPlan.Edges(Map());
// The stream leaves north and south, one strip each, 4.8..6.0
Check(e.Exists(s => s.side == SceneryPlan.North && s.type == "water" && Near(s.from, 4.8f) && Near(s.to, 6f)), "stream north");
Check(e.Exists(s => s.side == SceneryPlan.South && s.type == "water" && Near(s.from, 4.8f) && Near(s.to, 6f)), "stream south");
// The road leaves east and west, 4.8..6.0
Check(e.Exists(s => s.side == SceneryPlan.West && s.type == "road" && Near(s.from, 4.8f) && Near(s.to, 6f)), "road west");
Check(e.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "road east");
Eq(4, e.Count, "nothing else continues");

// Water 2.5 tiles in from the east edge does not continue; dirt within 3 tiles does.
var deep = new List<Patch> { new Patch { type = "grass", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 7.2f },
    new Patch { type = "water", x0 = 6f, z0 = 2.4f, x1 = 9f, z1 = 4.8f },      // ends 3 m (2.5 tiles) short of x 12
    new Patch { type = "dirt",  x0 = 8.4f, z0 = 4.8f, x1 = 9.6f, z1 = 6f } };   // reaches 2 tiles in from the east edge
var d = SceneryPlan.Edges(deep);
Check(!d.Exists(s => s.type == "water"), "water deeper than 2 tiles stays");
Check(d.Exists(s => s.side == SceneryPlan.East && s.type == "road"), "dirt within 3 tiles continues");

// Water wins over dirt on the same stretch.
var both = new List<Patch> { new Patch { type = "dirt", x0 = 0f, z0 = 0f, x1 = 12f, z1 = 7.2f },
    new Patch { type = "water", x0 = 0f, z0 = 6f, x1 = 12f, z1 = 7.2f } };
Check(SceneryPlan.Edges(both).Exists(s => s.side == SceneryPlan.North && s.type == "water"), "water first");
Check(!SceneryPlan.Edges(both).Exists(s => s.side == SceneryPlan.North && s.type == "road"), "no road under water");

Eq("homestead", SceneryPlan.Theme("s_lf_homestead"), "homestead");
Eq("coast", SceneryPlan.Theme("s_lf_coast"), "coast");
Eq("default", SceneryPlan.Theme("s_lf_tundra"), "unknown scene");
Eq("default", SceneryPlan.Theme(null), "no scene");
Eq(40f, SceneryPlan.Reach(SceneryPlan.South), "south reach");
Eq(55f, SceneryPlan.Reach(SceneryPlan.North), "north reach");
Eq(0f, SceneryPlan.Outside(0f, 0f, 12f, 7.2f, 3f, 3f), "inside is 0");
Check(Near(SceneryPlan.Outside(0f, 0f, 12f, 7.2f, 15f, 3f), 3f), "3 m east");
```

`Near(a, b)` is `Math.Abs(a - b) < 0.01f`.

- [ ] **Step 2: Run `Overcooked2/LastFrontier/tests/run.sh`.** Expected: the build fails because `SceneryPlan` is missing.

- [ ] **Step 3: Implement `SceneryPlan`.**
  - `Edges` walks each side in tile steps, sampling at tile centres along the side.
  - At each step it samples depths 0.5 and 1.5 tiles inside for water, and 0.5, 1.5 and 2.5 tiles inside for dirt. Water wins.
  - It merges consecutive equal samples into one `Strip` per run, with `from` and `to` on the tile edges.
  - `Theme` strips the `s_lf_` prefix and maps `homestead, greenvale, meadow, coast, festival`. Anything else is `"default"`.

- [ ] **Step 4: Run `tests/run.sh`.** Expected: `ALL PASS`, including the .NET 3.5 compile check.

---

### Task 2: `Ground` shares its areas, drops boundary lips, and bobs in phase

**Files:**
- Modify: `Overcooked2/LastFrontier/Art/Ground.cs`:
  - the marker parsing in `Build`;
  - `Shore`, `Edge` (banks) and `Noise`.
- Modify: `Overcooked2/LastFrontier/Art/Dress.cs`, `ArtTicker.Update`: the water bob only.

**Interfaces:**
- Consumes: `Patch` and `SceneryPlan.Bounds` / `SceneryPlan.Outside` (Task 1).
- Produces:
  - `internal static List<Patch> Ground.Areas(List<Marker> markers)`: every valid ground and water rectangle, water typed `"water"`. This is the same parsing and 90° swap `Build` does today; `Build` now uses it.
  - `internal static float Ground.Noise(float x, float z)`: made internal.
  - `internal const float Ground.Top = 0.004f, Ground.WaterTop = -0.14f`: made internal.

- [ ] **Step 1: Refactor the parsing in `Build` into `Areas`.** `Build` keeps its `Area` class, built from the `Patch` list.
- [ ] **Step 2: Treat the map boundary as water for the water edges.** `Build` computes the bounds once. In `Shore` and in the bank `Edge`, a probe point with `Outside(bounds, x, z) > 0` counts as water. Water touching the boundary always continues past it, by Task 1's 2-tile rule, so its boundary sides get no dirt lip and no foam line.
- [ ] **Step 3: Use `Time.timeSinceLevelLoad` for the water bob** in `ArtTicker.Update`, instead of `_time`. Two tickers then bob in phase. Wind keeps `_time`.
- [ ] **Step 4: Build.** Run `Overcooked2/LastFrontier/build.sh`. Expected: no errors. Then run `tests/run.sh`. Expected: `ALL PASS`.

---

### Task 3: Far prop kinds

**Files:**
- Modify: `Overcooked2/LastFrontier/Art/Props.cs`: add cases in `Append`'s switch, plus their builders.

**Interfaces:**
- Produces new kinds for `Props.Append(kind, seed, B[] into, Matrix4x4 at)`. Each is about 1 m-footprint scale at scale 1; the caller scales them:
  - `far_pine`: about 20–40 vertices. One or two stacked cones on a short trunk, about 5 m tall at scale 1. `Pine`/`PineLight`/`Bark`.
  - `far_tree`: about 30–60 vertices. A low-subdivision `Blob` crown on a trunk, about 4.5 m tall. `Leaf`/`LeafDark`/`Bark`.
  - `tent`: a pitched canvas tent about 2.4 m wide, 2 m tall. `Canvas` with an `Awning` stripe. Flat-shaded.
  - `flag`: a pole about 3 m tall with a small pennant. The colour comes from the seed, picking among the `Flower*` colours.

Existing kinds the scenery reuses as they are: `hedge`, `fence`, `rock`, `bush`, `flowers`, `reeds`, `wagon`, `barrel`, `stall`.

- [ ] **Step 1: Add the four cases and their builders.** Use `k.Organic()` for the two trees, as `tree` and `pine` do.
- [ ] **Step 2: Build.** Run `build.sh`. Expected: no errors. They are checked visually in Task 5's shots.

---

### Task 4: `Scenery` builds the ring

**Files:**
- Create: `Overcooked2/LastFrontier/Art/Scenery.cs`.
- Modify: `Overcooked2/LastFrontier/Art/Dress.cs`, `Dress.Scene`: one call, `Scenery.Build(all);`, right after `Ground.Build(all);`.

**Interfaces:**
- Consumes:
  - `Ground.Areas`, `Ground.Noise`, `Ground.Top`, `Ground.WaterTop` (Task 2);
  - `SceneryPlan` (Task 1);
  - `Props.Append` and the new kinds (Task 3);
  - `Props.NewBuilders`, `Props.Renderer`, `Dress.Emit`, `Dress.Seed`, `OwnedAssets`, `ArtTicker` (existing).
- Produces:
  - `public static class Scenery` with `internal static void Build(List<Marker> all)`.
  - `internal static Color Far`: the theme's far colour, before daylight. Black before any build.
  - `internal static string Stats()`, for example: `"builds=1 theme=coast verts=93120 renderers=6 ms=41 strips=N:water,E:water,W:water,W:road budget=ok"`.
    - `builds` counts builds in the active scene and resets when the scene changes.
    - `budget=ok` when verts ≤ 150000, renderers ≤ 8 and ms ≤ 100; otherwise `budget=over`.

- [ ] **Step 1: Root and once-per-scene guard.**
  - If `GameObject.Find("LF_Scenery")` exists, return.
  - Otherwise create `LF_Scenery` with `OwnedAssets` and `ArtTicker` (`DriveWind = false`).
  - Track the active scene's handle, so `builds` resets per scene.
  - Wrap everything in `try`/`catch` → `Plugin.Fail("Scenery.Build", e)`, as `Ground.Build` does.
- [ ] **Step 2: Terrain.**
  - One soft-shaded heightfield grid over the ring's outer rectangle, with the map rectangle cut out.
  - Cells are about 2.4 m, sized as `(x1 - x0) / round((x1 - x0) / 2.4)` per axis (the same for z). That puts the map's bounds exactly on grid lines, with no cracks at the seam.
  - Height: `ramp(d) * maxH * Noise(...)`.
    - `d` is `SceneryPlan.Outside`.
    - `ramp` is 0 for d ≤ 2, rising smoothly to 1 at d = 15.
    - `maxH` is 12 m, or for the south side 2 m until d = 10, then up to 6 m.
  - In water strips, the terrain dips below `WaterTop`. In road strips, the height is scaled by 0.3.
  - Colour comes from the theme, as in the spec's Goals:
    - Homestead: field patches about 10 × 7 m in `Wheat`, `Grass` or `Soil`, hashed per patch.
    - Greenvale: forest floor `Moss`/`GrassDark`.
    - Meadow: `GrassLight` with flower tints.
    - Coast: `Sand` near water, then grass.
    - Festival: trampled `Dirt`/`Grass` mix.
    - Default: grass.
  - In the first 2 m the colour blends toward `Paint` of the nearest map edge, so there is no colour step.
  - Then `Palette.Shade` by `lerp(1, 0.55, d / Reach)` for haze.
  - Material slot `MatKind.Scenery`, AoMin 1, flushed at `MeshKit.MaxVertices`.
- [ ] **Step 3: Water.**
  - One flat surface at `Ground.WaterTop` on the `MatKind.Water` slot.
  - It covers each water strip from the boundary out to `Reach`, and for the coast also the corners between neighbouring water strips, so the sea is one sheet.
  - Its transform goes on the `LF_Scenery` ticker's `Water` list.
  - Colour: `Water`, deepening outward.
- [ ] **Step 4: Scatter.**
  - Seeded with `Dress.Seed(sceneName)`, on jittered cells: about 3 m within 35 m of the map and about 5 m beyond.
  - Never inside water or road strips, and never within 2 m of the map.
  - In the south band (d < 10 south) only kinds 2 m tall or lower: `bush`, `rock`, `flowers`, `hedge`, `fence`, `reeds`.
  - Per theme:
    - Homestead: hedgerows (`hedge`) along some patch edges within 30 m, lone `far_tree`, and `far_pine` thickening at the north edge.
    - Greenvale: dense `far_pine` and `far_tree`.
    - Meadow: sparse `far_tree`, `flowers` and `bush`, with forest thickening past 35 m.
    - Coast: `reeds` and `rock` on the sand, and `far_pine` behind the south border.
    - Festival: a loose ring of `tent`, `flag`, `wagon` and `barrel` within 6–18 m, then fields.
  - Each prop sits at the terrain height at its point, turned and scaled 0.8–1.6 from the seeded random.
  - All slots go into one `Props.NewBuilders()` set, emitted with `Dress.Emit` whenever a builder passes `MaxVertices`.
  - Set `shadowCastingMode = Off` on every renderer under the root.
- [ ] **Step 5: Stats and log.**
  - Time the build with `System.Diagnostics.Stopwatch`.
  - Count vertices and renderers under the root.
  - Log one line: `Last Frontier: cảnh xa <theme> <verts> đỉnh, <renderers> lưới, <ms> ms`.
  - Set `Far` from the theme's outer haze colour.
- [ ] **Step 6: Add the `Dress.Scene` hook.** Then build with `build.sh`. Expected: no errors. Run `tests/run.sh`. Expected: `ALL PASS`.

---

### Task 5: Camera background, debug commands, probe run

**Files:**
- Modify: `Overcooked2/LastFrontier/Game/Clock.cs`, `Begin` and `Refresh`.
- Modify: `Overcooked2/LastFrontier/Game/DebugApi.cs`: three methods.
- Create: `Overcooked2/LastFrontier/probe/steps-scenery.txt`.
- Modify: `Overcooked2/LastFrontier/ARCHITECTURE.md`:
  - in the §3 Art row, one sentence on the scenery ring;
  - in §6, correct the loose-item cap from "about 30" to 120 (`build_frontier.py:592`).
- Modify: `Overcooked2/LastFrontier/README.md`: none needed (it covers player-facing play, which is unchanged).

**Interfaces:**
- Consumes: `Scenery.Far` and `Scenery.Stats()` (Task 4).
- Produces debug commands, called by the probe as `LF <Method> <args>`:
  - `public static string Scenery()` returns `Scenery.Stats()`.
  - `public static string CameraFar(string where)`:
    - `where` is one of `nw n ne e se s sw w c`.
    - It disables every `MultiplayerCamera` component, then moves its camera to `point - forward * 56` with the rotation kept.
    - `point` is that corner or side midpoint of the map bounds (from `Ground.Areas(Bind.All)`), at y 0.
    - Returns `"ok <where>"`.
  - `public static string CameraFree()` re-enables them and returns `"ok"`.

**Camera background (`Clock`):**
- Each refresh, set `backgroundColor = Scenery.Far * Mathf.Lerp(0.25f, 1f, day)` (alpha 1) on every camera in `Camera.allCameras` that meets both conditions:
  - its `clearFlags == CameraClearFlags.SolidColor`;
  - its `cullingMask` includes layer 0.
- UI cameras (Depth-only, as ChefCam's are) are skipped by the `clearFlags` check.
- In `Begin`, log every such camera's `farClipPlane`, and raise any below 110 to 110.

- [ ] **Step 1: Implement the `Clock` changes and the three `DebugApi` methods.** Wrap each method in the existing `Safe(name, ...)`.

- [ ] **Step 2: Write `probe/steps-scenery.txt`**, with a header comment in the style of `steps-layout.txt`:

```
LOADLF homestead
WAIT 3
LF Scenery
EXPECT builds=1
EXPECT theme=homestead
EXPECT budget=ok
LF CameraFar nw
WAIT 1
SHOT sc_home_nw
# ... the same for n ne e se s sw w (SHOT sc_home_<where>)
LF CameraFree
LF LayoutMode 1
LF LayoutMode 0
LF Scenery
EXPECT builds=1
LF AdvanceTo 23
WAIT 2
LF CameraFar ne
SHOT sc_home_night
LF CameraFree
# then for greenvale, meadow, coast, festival: LF TravelTo <key>, SCENE <key>, WAIT 3,
# LF Scenery + EXPECT builds=1, theme=<key>, budget=ok, and CameraFar + SHOT at all eight points.
# Coast also: SHOT sc_coast_seam with CameraFar n (the sea seam).
```

Use the exact command forms already in `steps-m1.txt` for `TravelTo` and `SCENE`. Use the `LayoutMode` toggle from `steps-layout.txt`. Check how `AdvanceTo` and `SCENE` take their arguments in `FrontierProbe.cs` and `DebugApi.cs` before writing.

- [ ] **Step 3: Run the probe.**

Run: `STEPS=steps-scenery.txt Overcooked2/LastFrontier/probe/run.sh`

Expected: exit 0, and `PROBE DONE fails=0` in the copied log.

- [ ] **Step 4: Look at every shot** in `.tools/frontier-work/probe-out/<timestamp>/`. Check each one for:
  - no black anywhere in frame;
  - no seam or colour step at the map edge;
  - nothing tall covering the south edge of play;
  - the night shot dark, with no bright band;
  - the coast's sea joined to the map's sea with no lip or foam line;
  - roads and the Greenvale stream continuing behind the border trees.

  Fix what fails, and re-run Step 3. Report the `Scenery` stats line for each scene to the user.

- [ ] **Step 5: Run the regression probes.**
  - Run `STEPS=steps-m1.txt probe/run.sh`. Expected: exit 0.
  - Run `tests/run.sh`. Expected: `ALL PASS`.

- [ ] **Step 6: Update `ARCHITECTURE.md`** as listed above. Hand the change to the user to commit.
