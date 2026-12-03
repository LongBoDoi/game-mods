# GraphicsPlus Benchmark (and child rows) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Run Benchmark button in Advanced Graphics that plays two demo kitchens with scripted chefs and picks the highest GraphicsPlus settings that hold 60 fps. Also: child settings rows drawn indented under their parent and disabled while the parent is off.

**Architecture:** New files under `Overcooked2/GraphicsPlus/Benchmark/`: the ladder and search (pure logic), the frame meter, the scripted controller that plugs into `PlayerControls.SetControlSchemeData`, per-kitchen scripts, the run controller (a DontDestroyOnLoad MonoBehaviour that drives scenes), the overlay, and the button and result rows. Child rows: a parent link on `MenuChoice`, with display and blocking in `MenuRows.RowView`.

**Tech Stack:** Unity 2017.4 (Mono, .NET 3.5, C# 5), BepInEx 5, HarmonyX. Built with mcs on the Mac (`scratchpad/build-gp.sh`) and with `build.cmd` on Windows.

**Spec:** `docs/superpowers/specs/2026-12-03-graphicsplus-benchmark-design.md`

## Global Constraints

- C# 5 only (`-langversion:5`): no `$""`, no `?.`, no expression-bodied members, no `nameof`.
- Every visible text is `Lang.T("English", "Tiếng Việt")`; run `tools/langtable.py sync` for lang.tsv's Chinese rows.
- Leave the other session's uncommitted edits in Lang.cs, Settings.cs, MenuChoices.cs (row order), README.md and lang.tsv in place; build on them.
- New .cs files in subfolders must be added to `build.cmd`'s source list (it compiles `"%~dp0*.cs"` only), as `"%~dp0Benchmark\*.cs"`.
- Target 60 fps, capped by the monitor's refresh rate. A test passes when the average is ≥ 97 % of the target and the 95th-percentile frame time is ≤ 1 / (0.85 × target).
- Each test settles for 1 s, then measures for 4 s. A result within 3 % of the pass line is measured once more and the two are averaged.
- A cancelled or failed run restores the snapshot exactly: GraphicsPlus settings, Quality preset, and the game's Quality level.
- No commits unless the user asks (repo rule: main branch only).

## Review Focus

- Back pressed in the middle of a kitchen load → the run stops after the load finishes, returns to the main menu, and everything is restored.
- The game quits or crashes mid-run → the next start sees `graphicsplus-benchmark.restore` and puts the settings back (Task 6 probe: write the file, start, check the restored values).
- A chef stuck on a counter → it's nudged after 2 s and the run keeps going (Task 4 probe: block a waypoint).
- Monitor refresh below 60 (e.g. 50 Hz) → the target becomes 50 (Task 2 test on `Target(refresh)`).
- V-Sync caps the average at exactly the target → passes (Task 2 test: average 59.9 at target 60 passes).

---

### Task 1: Child rows indented and disabled while the parent is off

**Files:** Modify `MenuChoices.cs`, `MenuRows.cs`, `PreviewPanel.cs`.

**Interfaces — Produces:** `MenuChoice.Parent` (MenuChoice or null), `bool MenuChoice.Available` (parent null, or parent's value is on: `true` for bool, and not `ShadowMode.Off` for Shadows).

- [ ] Parents: KitchenLightStrength → KitchenLights; BetterAO, AoIntensity, AoSamples, AoRadius → AmbientOcclusion; ShadowResolution, ShadowCascades, ShadowDistance → Shadows; BloomIntensity, BloomThreshold → Bloom. Set them in `Build()` after the rows are made (don't reorder the rows).
- [ ] `SetOption` does nothing while `!Available` (then `MenuRows.SyncAll()`, so the display snaps back).
- [ ] `RowView`: child rows get their title indented 36 units, prefixed with "– ". While unavailable, the whole row is drawn at 40 % alpha (CanvasGroup, `interactable` left on, so it can still be selected and the preview still explains it). Refreshed in `SyncAll`.
- [ ] Preview description of an unavailable row ends with "Turn on <parent title> to use this."
- [ ] Verify (probe): AO Off → AO Strength row has alpha 0.4, pressing right leaves its value unchanged; AO On → alpha 1 and the value changes. Screenshot both screens.

### Task 2: Ladder, pass rule and search (pure logic)

**Files:** Create `Benchmark/Ladder.cs`, `Benchmark/Search.cs`, `Benchmark/FrameMeter.cs`.

**Interfaces — Produces:**
- `sealed class Step { string Name; KeyValuePair<ConfigEntryBase, object>[] Values; int GameLevel; int Milestone /* preset row 0..4, or -1 */ }`
- `static List<Step> Ladder.Build()`: Highest first, Super Low last. Each step is the previous step with one option lowered one notch. Milestones are exactly the `Presets` table rows (needs `internal static object[] Presets.Row(int)` and `internal static ConfigEntryBase[] Presets.Covered`). Between milestones, lower first what the README's cost list calls most expensive (supersampling, shadows, Light Shafts, Better AO, Miniature, MSAA, Floor Reflections, Film Look, …).
- `static float FrameMeter.Target(int refreshRate)` → `Mathf.Min(60, refresh > 0 ? refresh : 60)`.
- `FrameMeter`: `Begin()`, `Add(float dt)`, `Result { float AverageFps; float P95FrameMs }`, `static bool Passes(Result r, float target)`.
- `class Search` (state machine, no Unity calls): `Search(List<Step> ladder)`, `Step Next()` (null when done), `void Report(bool passed)`, `int Answer`. Milestones first (top down), then binary search between the passing milestone and the one above it. `Continue(int fromIndex)` for kitchen 2 walks down one step at a time.
- [ ] Self-test (`Benchmark/SelfTest.cs`, run by the probe via reflection and logged): consecutive ladder steps differ in exactly one value (or in the game level at a milestone); every milestone equals its `Presets` row; Search on fake pass/fail patterns (all pass → 0, none → last, threshold at k → k); `Passes` at 59.9 avg / 18 ms p95, target 60 → true; `Target(50)` → 50.

### Task 3: Feasibility spike — start a kitchen with 2 driven chefs from the main menu, and come back

**Files:** probe only (scratchpad). The result decides Task 5's load and return calls.

- [ ] Try in order and log which works: `ServerMessenger.LoadLevel(sceneName, GameState, useLoadingScreen)` from the main menu in offline mode; `PlayerLobbyFlowroutine.LoadKitchen(...)`; a direct `GameUtils.LoadScene` plus the setup the probe used for previews.
- [ ] Pass: 2 chefs present with `PlayerControls`; replacing each chef's `ControlSchemeData` buttons/values with constants makes the chef walk and pick up; the round's timer can be held; the main menu can be reloaded afterwards and Settings opens normally (no MOD Update dialog answered).
- [ ] If nothing passes cleanly, stop and report to the user before going on (the spec says so).

### Task 4: Scripted controller and kitchen scripts

**Files:** Create `Benchmark/ScriptedPad.cs`, `Benchmark/ChefScript.cs`, `Benchmark/Kitchens.cs`.

**Interfaces — Produces:** `ScriptedPad : ILogicalButton`/`ILogicalValue` pieces with `Press()`, `Hold(bool)`, `Stick(Vector2)`; `ChefScript.Attach(PlayerControls chef, Step[] steps)`; `Kitchens.All` (2 entries: scene name, chef routes, fire spot, camera framing).

- [ ] Steps: `GoTo(waypoints…)`, `PickUp`, `Place`, `ChopUntilDone`, `WaitCooked`, `Serve`, `Extinguish`. Targets resolved at run time to the nearest object of a kind near a recorded point. Steering on game time; a chef with no progress for 2 s dashes, then is moved to the next waypoint.
- [ ] Pick the two kitchens by probing (spec criteria) and record their positions with a probe dump.
- [ ] Steady load: one fire kept burning off-route, hobs always cooking.
- [ ] Verify: 3 minutes of play in each kitchen, unattended, with at least 3 dishes served and no chef stuck for over 5 s (log counts).

### Task 5: The run — button, confirm, snapshot, kitchens, overlay, search, result

**Files:** Create `Benchmark/BenchmarkRun.cs`, `Benchmark/Overlay.cs`, `Benchmark/BenchmarkRow.cs`; modify `SettingsScreen.cs` (row first in the list, result panel), `Plugin.cs` (recovery check at start).

- [ ] Button row: a copy of the Screen Area Adjustment row (a plain clickable row) with a coloured full-width background, centred "▶ RUN BENCHMARK", no arrows; greyed with the reason when online, when other players have joined, or when Game Settings has unsaved changes. The preview shows its explanation.
- [ ] Confirm through the game's own dialog; snapshot plus recovery file; Highest and the top game level applied quietly.
- [ ] Kitchen 1: Search; kitchen 2: Continue. Overlay as specified. Back stops the run: restore and return.
- [ ] Return to the main menu → Settings → Game Settings → Advanced Graphics opened, result panel with **Apply** / **Keep my settings**. Apply as in the spec: preset match → preset (game level saved through the game's option), otherwise Custom (look-only options back to the player's own).
- [ ] Verify (probe on the Mac): a full run completes; log the steps tested, fps and the answer; Apply leaves the matching cfg values; a second run with Keep leaves the cfg byte-identical; a run cancelled mid-kitchen restores everything.

### Task 6: Docs and languages

- [ ] README: a Benchmark section and child rows; `tools/langtable.py sync`, then fill the zh-CN/zh-TW cells for new texts.
- [ ] Build on the Mac with mcs; check `build.cmd` lists `Benchmark\*.cs`.
- [ ] Recovery probe: write a `.restore` file with known values, start the game, check they're applied and the file is gone.
