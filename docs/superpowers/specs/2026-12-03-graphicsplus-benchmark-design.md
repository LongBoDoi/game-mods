# GraphicsPlus: Benchmark — design

Date: 2026-12-03. Mod: `Overcooked2/GraphicsPlus`. Status: draft for approval.

## Intent

Players shouldn't have to work through ~35 graphics settings to find the best look their PC can
run smoothly. A **Run Benchmark** button in Advanced Graphics plays demo kitchens with chefs who
really cook, measures the frame rate, and picks the highest settings that hold 60 fps. It works
like the benchmark mode of games such as Mortal Kombat 11: a fixed, scripted scene that plays
the same way every time, with a frame-rate overlay. Unlike MK11's, it also chooses the settings.

## Goals

- One button that, start to finish without touching the controls, leaves GraphicsPlus on the
  best settings that hold 60 fps.
- Every GraphicsPlus option is considered, not only the five Quality presets.
- Start from the highest settings and lower only what's needed to reach 60 fps.
- If the result matches a Quality preset exactly, set that preset (Highest, or the game's Quality
  level with GraphicsPlus following it). Otherwise set Quality to Custom with the chosen values.
- The load being measured is real play: chefs walking, picking up, chopping, cooking, plating and
  serving, with fires, lit hobs, steam, held food and orders on screen.
- The same run on the same PC gives the same answer, because the script is fixed.
- The benchmark button can't be mistaken for a setting.

## Non-goals

- Not available in the pause menu. It needs its own demo kitchens (the user's choice).
- It doesn't change the game's own options (resolution, V-Sync, window mode).
- It doesn't tune the look-only settings: Ink Outlines, Bloom and its strength/threshold,
  Vignette, Saturation, Contrast, Brightness, Kitchen Light Strength. They take the Highest
  preset's values while measuring and are put back to the player's own values afterwards
  (see "Result"), unless the result is a preset, which sets them like any preset does.
- No online play, no high scores, no progress saved from the demo kitchens.
- No general AI chef. The chefs follow a hand-written script per demo kitchen.

## Anti-goals (would count as failure even if it "works")

- Leaving the player's save, progress, game options or GraphicsPlus settings changed after a
  cancelled or failed run.
- A run that gets stuck, such as a chef walking into a counter forever or a kitchen that never loads,
  with no way out but quitting the game.
- Settings recommended from a scene much lighter than real play (e.g. empty kitchen, chefs idle).
- A button that looks like one more ◀ value ▶ row.

## Constraints

- Unity 2017.4, Mono, .NET 3.5 profile, C# 5 (`-langversion:5`), built with `build.cmd` (csc) on
  Windows and mcs on the Mac. No new DLL dependencies.
- Every visible text goes through `Lang.T(en, vi)`; Chinese via `lang.tsv`
  (`tools/langtable.py sync`).
- Other mods in the user's install (HostTools, DIYLevel set, ChefSkills, ModSettings…) must keep
  working; the run must not trigger HostTools' MOD Update dialog or online flows.
- Two machines: the user's Windows PC and an Apple M2 Mac (Rosetta). The script must play the same
  way at 20 fps and at 200 fps, so steering and timings run on game time, never frame counts.

## Approaches considered

1. **Staged kitchens, chefs looping:** the mod walks the chefs on fixed loops between stations,
   without game logic. Cheap and repeatable, but it isn't play. *Not chosen.*
2. **Robot player through a real game:** a real level started the normal way, with a scripted
   controller cooking. Real load, but the normal flow (level intro, timer, results screen)
   makes runs drift. *Not chosen on its own.*
3. **Camera fly-through:** fires lit, chefs idle. Lighter than real play, so it recommends too
   high. *Not chosen.*
4. **Chosen: staged kitchens where the chefs really play.** The mod starts the demo kitchens
   itself, frames the camera the game's way, and drives the level's chefs with a **scripted
   controller** plugged into each chef's controls (`PlayerControls.SetControlSchemeData`; its
   `ControlSchemeData` exposes pick-up, use/chop, dash and move X/Y as `ILogicalButton` /
   `ILogicalValue`). So every pick-up, chop, cook, plate and serve goes through the game's own
   mechanics and costs what it costs in play, while the mod controls the intro, the timer and the
   ending so every run is the same.

## How it works

### The button

- First row of the Advanced Graphics list (main menu only), above **Enabled**.
- Looks like a button, not a setting: a coloured bar the full width of the row, in the accent
  colour of the game's "confirm" buttons, centred title **▶ RUN BENCHMARK**, with no ◀ ▶ arrows
  and no value. It's selectable and scrolls like any row; pressing it (A / Enter / click) starts the
  benchmark.
- With it selected or hovered, the preview panel shows a short explanation in place of a picture:
  what it does, about 2 minutes, that the game will load demo kitchens and come back, and
  that Back stops it with nothing changed.

### When the button can't be used

The button stays in the list but is greyed out, and the preview says why, when:
- an online session is open or other players have joined (the run leaves the main menu, which
  would drop them);
- Game Settings has changes not yet saved, including a Quality picked there and not saved
  ("Save or cancel your Game Settings changes first").

If GraphicsPlus is switched off (Enabled = Off), the run switches it on while measuring. Apply
leaves it on; Keep my settings switches it back off.

### Before it starts

A confirmation using the game's own dialog: "Run the benchmark? The game will play demo
kitchens for about 2 minutes, then come back here. [Start] [Cancel]". On Start:
1. Snapshot every GraphicsPlus setting and the Quality in force (`MenuChoice.Snapshot`), plus the
   game's Quality level and options save state, kept in memory and in a recovery file
   (`BepInEx/config/graphicsplus-benchmark.restore`) so a crash mid-run can be put back on the
   next start.
2. Set the game's Quality level to its top level and every GraphicsPlus setting to the
   **Highest** preset, quietly (`Presets.Quietly`), without saving the config file.

### The demo kitchens

- **Two kitchens**, picked during the build by probing the game. They should be:
  (a) one with plenty of fire/hob cooking and daylight sun (Kitchen Lights, Heat Haze,
  Light Shafts, Film Look), and (b) one at night or indoors with lamps (Live Lamps, Rich
  Materials, Floor Reflections). Each should have a recipe simple enough to script reliably
  with **2 chefs** (e.g. chop → pot → plate → serve).
- Loaded through the game's own kitchen-loading path, as a local offline game with 2 chefs and
  no human input. Which call is used (`PlayerLobbyFlowroutine.LoadKitchen`,
  `ServerMessenger.LoadLevel`, or a direct scene load plus the setup it needs) is settled by a
  feasibility spike, the first task of the plan.
- The level intro, countdown, timer and results screen are skipped or held. The run controls
  how long each kitchen plays. Orders keep coming so the order bar is on screen.
- The camera uses the game's own framing for the kitchen. The game's HUD stays visible; it's
  part of the real load.

### The scripted chefs

- Each demo kitchen has a hand-written script per chef: a looping list of steps such as
  "go to the onion crate → pick up → go to board 2 → chop until done → pick up → go to pot 1 → put
  in → …, plate → serve". Targets are named by kind plus a position recorded from the kitchen, and
  resolved to the nearest live object of that kind at run time.
- Movement: the controller steers the stick toward the next waypoint of a hand-placed route
  (waypoints recorded per kitchen so chefs walk around counters), on game time. A chef that
  makes no progress for 2 s is nudged (dash, or a teleport to the next waypoint) so the run
  never stalls.
- **Steady load.** Every 4-second test must face about the same load, so the script keeps the
  heavy parts going the whole time rather than in turns: one fire is kept burning in a corner
  away from the route (lit at the start, re-lit if it goes out), the hobs are always cooking,
  and both chefs are always moving or working. Once per loop a chef also uses the extinguisher
  on a second, short fire, so the extinguisher cloud appears in many tests without being needed
  in all of them.
- **Noise guard.** A test whose result is within 3 % of the pass line is run once more and the two
  are averaged, so one quiet or busy moment can't decide a step.
- Deterministic: fixed order of steps, fixed timings, the same random seed for orders.

### On screen during the run (MK11-style overlay)

Top-left, over the game, in the game's font:
`BENCHMARK · Kitchen 1/2 · Testing: Render Scale 1.5x · 58 fps` with a thin progress bar
under it. Bottom: "Back: stop (nothing changes)". The overlay is a separate canvas,
drawn the same way for every setting tested so it costs the same.

### Finding the settings

- **Measuring:** each test applies a set of values, waits 1 s for it to settle (shader warm-up,
  render targets), then measures for 4 s: average fps and the 95th-percentile frame time, from
  `Time.unscaledDeltaTime`.
- **Target:** 60 fps, or the monitor's refresh rate if it's lower (a 50 Hz screen can't show 60).
  A test **passes** when the average is ≥ 97 % of the target *and* the 95th-percentile frame is no
  slower than 1 / (85 % of the target). V-Sync can cap the average at the target, which still passes.
- **The game's own Quality level is part of every test.** GraphicsPlus's "Game" values hand a
  setting back to whatever the game's Quality level sets, so a test that ignored the level would
  measure something different from what Apply gives. Each milestone sets the game's level it
  belongs to (Highest and High → the game's top level, Medium → Medium, Low → Low, Super Low →
  Super Low). A step between two milestones keeps the level of the milestone above it. A Custom
  result keeps the level it was measured at, and Apply saves that level to the game's Quality option.
- **The ladder:** an ordered list of one-notch steps from the Highest preset down to Super Low,
  built so that the presets are milestones on it:
  `Highest → … → High → … → Medium → … → Low → … → Super Low`.
  Between two milestones, the steps lower the options that cost the most and show the least
  first. For example, from Highest to High: Render Scale 2 → 1.75 → 1.5, Anti-Aliasing 8x → 4x,
  Shadow Cascades 4 → 2, Shadow Quality Ultra → Very High, AO Quality High → Medium,
  Pixel Lights 16 → 8, Light Shafts 0.75 → 0.5, Floor Reflections 0.5 → 0.35, Detail Distance 3 → 2.
  Every option the presets cover is on the ladder.
- **Search (kitchen 1):** test Highest. If it passes, done. Otherwise test the milestones going
  down until one passes; then binary-search the steps between that milestone and the one above
  it for the highest step that passes. That's about 8–10 tests (~50 s). If even Super Low
  fails, the result is Super Low.
- **Check (kitchen 2):** start from kitchen 1's result. If it fails here, keep stepping down the
  ladder one step at a time until it passes. The answer is the lower of the two.

### Result

- Back to the main menu (the game's own transition), Settings → Game Settings → Advanced
  Graphics reopened, with a result panel in place of the preview: the chosen Quality (**High**,
  or **Custom**), fps measured per kitchen, and what was lowered from Highest. Buttons:
  **Apply** and **Keep my settings**.
- **Apply:**
  - If the values match a preset row exactly (`Presets` table): Highest → Quality = Highest.
    High/Medium/Low/Super Low → the game's Quality option set to that level and saved, and
    GraphicsPlus Quality = follow the game.
  - Otherwise → Quality = Custom with the chosen values for every laddered option, and the
    look-only options put back to the player's own values.
  - The config file is saved once.
- **Keep my settings**, Back, a cancelled run, or a failure all restore the snapshot exactly,
  game Quality level included. The recovery file is then deleted.

## Decided by the user

- Every option is considered, not only presets; a result that matches a preset becomes that
  preset, otherwise Custom.
- Highest settings first, lowered only until 60 fps holds.
- Runs only from the main menu, on demo levels with scripted play (approach 4, MK11-like).
- The chefs really play the level; they don't just loop.
- The button must look clearly different from the settings.

## Calls I made (open to correction)

- 2 kitchens, 2 chefs, ~2 minutes in total; first row of the list; target 60 fps, capped by the
  monitor's refresh rate.
- The pass rule (97 % average, 95th-percentile frame) and the ladder order.
- Look-only options (outlines, colour grading, bloom, vignette) are neither tested nor changed by
  a Custom result.
- The result is shown and confirmed, not applied silently.
- Recovery file for crashes mid-run.
- The game's Quality level moves with the ladder's milestones, and a Custom result keeps the level
  it was measured at.
- A steady-load script (a fire kept burning, hobs always cooking) so every test sees about the
  same load, plus a re-test near the pass line.
- Greyed-out button online, with other players, or with unsaved Game Settings changes.
- Enabled = Off doesn't block the run; Apply switches it on.

## Left to the builder

- Which two kitchens, their scripts, waypoints and recorded positions (by probing the game).
- How the level is started and its intro/timer/results held (feasibility spike first; if a real
  game session can't be started cleanly from the main menu, come back before falling back to
  anything less than real play).
- The exact ladder between milestones.
- Overlay styling details, as long as it uses the game's font and stays readable.
