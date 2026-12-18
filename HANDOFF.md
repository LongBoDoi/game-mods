# Handoff

> Generated: 2026-12-18 17:00 (+07)
> Project: the game-mods repo, folder Overcooked2/ChefBots. All paths below are relative to the repo root unless they say "original Mac".
> Machine: written on the user's Mac. The next session runs on another machine, so nothing outside git came along. That includes `.tools/`, Claude's auto-memory, and the old transcript.
> Session summary: Built ChefBots (1 to 3 computer chefs for Overcooked! 2 offline co-op), tested it in the real game with a probe harness on 7 kitchens, and fixed what the probes showed. A review of the last fixes was still running at 5 pm, so the work was committed and pushed as it stood.

## Goal

The user asked, verbatim: "Implement a bot system mod that can help me play when my friends cannot join me. The bots must be as smart and professional as possible." They chose Overcooked! 2 and up to 3 bots.

The end state:

- ChefBots plays any normal kitchen well next to one human.
- The bots read the tickets, fetch, chop, mix, cook, plate, serve, wash and fight fires.
- The bots use only the chefs' own controls. There is no teleporting.
- It ships in the next Overcooked2 release through the installer and the Mod Updater.

## Current State

**Committed and pushed on main, in the same commit as this file.** At the user's request ("commit and push everything"), the commit holds every change in the working tree:

- `Overcooked2/ChefBots/`: ChefBots 1.0.0, BepInEx GUID `com.manhl.overcooked2.chefbots`. Its config is MOD Settings → "Bot chefs", from 0 to 3, default 1. It works in offline co-op only.
- Small edits in other folders:
  - ChefSkills and ChefCam skip bot chefs.
  - The installer installs ChefBots.
  - The Mod Updater catalog lists it.
  - The READMEs mention it.
- The user's own LevelBrowser work, which this session did not write:
  - `LevelGrid.cs`: the grid glides to a card selected out of sight, and the menu's own follow-the-selection scrolling is off while the grid places the buttons.
  - `SearchBar.cs`: the DIYLevel Search Tool's bar is one line high at 0.75 scale, just above the grid.
  - It compiles. It was not tested in the game by this session.
- No version numbers were bumped.

**Probe results.** All runs used 3 bots with the human chef standing idle at its spawn, in the team variant. Scores vary about ±30% from run to run.

| Scene | What it tests | Latest result |
|---|---|---|
| s_sushi_1_1 | chopping only (the regression scene) | 34 delivered, 1696 points, 3 stars, 0 failed in 150 s |
| s_balloon_6_4 | cakes: crates, mixers, ovens; level fires every 20 s | 4 delivered, 377 points, 0 stars in 200 s (an earlier run: 5 delivered, 526 points). About half the samples idle |
| s_wizard_school_3_4 | pancakes on two floors joined by stairs that vanish | 3–4 delivered, 186–294 points, 0–1 star, 1–2 falls a run |
| s_mine_4_3 | burgers; walkways turn round every 37 s | 3 delivered, 53 points, 0 stars, 0 falls (fps 59). A pan burned at t=57 and the fire spread to the counters |
| s_sushi_1_4 | rice, walkways, sink (older 1-player variant) | 11 delivered, 940 points |
| s_sushi_5_1 | food only on belts that buttons switch | 0 delivered (unsupported) |
| s_space_6_2 | moving islands | 0 delivered (unsupported) |

**Weak or broken:**

- **s_mine_4_3 (burgers).** The pans burn while every bot is far away. The kitchen halves are joined only by walkways, and a trip to the bin takes about 27 s.
- **s_wizard_school_3_4.**
  - While the stairs are gone, a plate delivery has no route (cost ∞) and the job loops.
  - A bot stops at an edge that opens ahead of it, but it falls if the floor vanishes under it.
- **s_balloon_6_4.** The bots are idle a lot. Two bowls limit throughput, and bots never prepare for orders that are not yet on a ticket.
- **Not supported:**
  - belts that buttons switch, moving islands, moving platforms, teleporters, cannons
  - throwing and catching
  - prep-station bases (pizza, burritos)
  - preparing ahead for orders not yet on a ticket
- **Untested:**
  - online play
  - a real human moving around the bots
  - deep fryer kitchens (s_rapids_2_1, s_mine_5_3)
  - the Windows `build.cmd`. Only `build.sh` on the Mac was run.
- **Review not finished.** The review of the late fixes was stopped at 17:10 with two unverified findings. See "Review of the Late Fixes".

## Files in Play

| File | Why It Matters |
|------|---------------|
| `Overcooked2/ChefBots/Plugin.cs` | BepInEx entry, the "Bot chefs" config (0–3, default 1), Harmony setup |
| `Overcooked2/ChefBots/Team.cs` | Which chefs are bots. Keeps the spare chefs the game would destroy and dresses them (`Dress(p, ClientUserSystem.m_Users.Count + i)`). Its ownership patch is `HarmonyPriority(Priority.First)` so SlotPicker never sees bots |
| `Overcooked2/ChefBots/Brain.cs` | The planner. Turns tickets into jobs (`Provide`: crate branch, maker branch, `SelfMix`, `Slots`) and sets their priorities. With `CHEFBOTS_TRACE=1` it logs why each job was or wasn't planned |
| `Overcooked2/ChefBots/Bot.cs` | Runs each bot's job. `Walk` covers route, walkway drift, look-ahead and the edge guard. `Dash` checks the landing. Also facing and pressing |
| `Overcooked2/ChefBots/Kitchen.cs` | Reads the world: stations (`Spot` kinds), things (vessels with `Mix`/`Cook`/`Progress`), fires (skips level FireHazards with `m_lifetime > 0`), plate checks |
| `Overcooked2/ChefBots/Nav.cs` | The 0.4 m walking grid: floor levels, `Ramp` cells (SlopedGround layer), `Step`, belts, `Deadly` cells, `Fill` (Dijkstra) and `Clear` (straight-line check) |
| `Overcooked2/ChefBots/Pad.cs` | The bot's virtual controller. Release with `Pad.Use.Hold(false); Pad.Use.ClaimReleaseEvent();` |
| `Overcooked2/ChefBots/Lang.cs`, `lang.tsv` | UI text through `Lang.T(en, vi)`. Chinese is in lang.tsv |
| `Overcooked2/ChefBots/README.md` | Player docs, including the "Not in this version" list. Release.ps1 ships it as the mod's notes |
| `Overcooked2/ChefBots/build.sh`, `build.cmd`, `ChefBots.csproj` | Builds. `build.sh [out.dll]` never installs |
| `Overcooked2/ChefBots/probe/run.sh`, `probe/BotProbe.cs` | Automated in-game test (see Key Constraints) |
| `Overcooked2/ChefSkills/SkillSelectScreen.cs`, `Overcooked2/ChefCam/Views.cs` | Skip bot chefs (`GetID() >= Player.Five`) |
| `Overcooked2/installer/Install.ps1`, `Install.cmd` | Install ChefBots (CRLF) |
| `Overcooked2/ModUpdater/Catalog.cs`, `lang.tsv`, `README.md` | The Mod Updater lists ChefBots |
| `README.md`, `Overcooked2/README.md`, `Overcooked2/TiengViet/README.md` | List ChefBots |

## What Has Been Tried (and Why It Failed)

### One floor height for the whole grid
- **What:** Nav probed every cell around the first bot's height.
- **Why it failed:** s_wizard_school_3_4 has floors at 0 and -1.8, so every station had 0 cells to stand on. Floor levels now come from the chefs' start heights, merged when within 1.2 m.
- **Still wrong:** a floor no chef starts on is missed. A shortcut comment in Nav.Build says so.

### A 0.45 m step limit between cells
- **Why it failed:** the wizard stairs rise 0.48–0.51 m per 0.4 m cell, so the two floors never joined.
- **Fix:** stairs are on the `SlopedGround` layer. Those cells get the `Ramp` flag and a 0.6 m step limit, in both `Fill` and `Clear`.

### Cake bowls going into the oven half-filled
- **Why it failed:** a part-filled bowl reads as mixed (`IsMixed`), so it was baked before all its parts were in. That gave "bỏ qua Carry Flour -> Oven" 11 times.
- **Game rules:**
  - Adding parts doesn't reset mixing; only emptying the bowl does.
  - A bowl on a CookingStation accepts no ingredients (`MixableContainer.AllowItemPlacement`).
  - A bowl needs cooking progress 0 to accept ingredients.
- **Fix:**
  - A bowl that both mixes and bakes is mixed only once all its parts are in.
  - If it is missing parts while on the heat, it goes back to a mixer.
  - Once it has started to bake, it is binned.

### Fighting the level's own fires
- **Why it failed:** s_balloon_6_4 lights FireHazard fires every 20 s that burn out by themselves (`ServerFireHazard`, `m_lifetime > 0`). The bots dropped everything to spray them.
- **Fix:** those fires are ignored. Fires they spread to are still fought.

### Bowl ping-pong
- **What happened:** "Cool" moved a mixed bowl to a counter, then the placement rule put it back on the mixer, over and over.
- **Fix:** a bowl with `Mixed >= 1` waits on a counter.

### Falls
- **Dashes:** bots dashed off ledges and down stairs. Now a dash happens only if the spot about 4 m ahead is reachable in a straight line and within 0.3 m of the current height.
- **Vanishing stairs:** `Bot.Walk` now stops when the next cell ahead turns `Deadly`, except on walkways, and asks for a new route. A floor that vanishes under the bot still drops it.

### Probe runs that lie
- **Locked screen:** with the Mac's screen locked, the game drops to about 5 fps and chefs fall constantly. Probes 35 and 36 were invalid. Check `fps=` on the "PROBE round on" line before trusting a run.
- **Killing the runner:** `pkill -f "run.sh 600"` kills your own shell. Stop the runner by PID; its trap restores the game install.
- **FMOD crash:** the game once crashed natively in FMOD at the start screen. run.sh now stops waiting when the game quits.

### Kitchens left unsupported on purpose
- s_sushi_5_1: food only on belts that buttons switch.
- s_space_6_2: moving islands.
- Both deliver 0. Both need new systems (button logic, moving-platform navigation), not tuning.

## Current Best Theory

The core loop is sound. s_sushi_1_1 reaches 3 stars with no failures. The remaining weakness is timing and anticipation, not missing actions.

1. **Burgers.** Keep a bot within reach of pans that are about to finish, or take a pan off the heat when no bot can get back before it burns.
   - Compare the route time (`Field.Dist` over chef speed) with the cook time left.
   - Burning starts at cooking progress > 2 × cookingTime.
   - `ServerCookingStation` ignites only when its pot is burning.
2. **Wizard.** When a job's route is ∞ because the stairs are gone, park the job and do same-floor work until `Nav` re-probes and finds the stairs back. Don't let it loop.
3. **Idle time.** Idle bots could prepare ahead for likely next orders: chop or fetch the parts the current tickets' recipes share. The README lists this as not in this version, so it would be a feature, not a fix.

## Review of the Late Fixes

The review ran as a workflow in the old session from 15:40. It was stopped at 17:10 when the work moved to another machine:

- Only the planner reviewer returned, with the two findings below.
- Its verifier never finished.
- The nav reviewer never returned.

Both findings are **unverified**.

**What the late fixes changed.** Review these. The code from before them is not in git, because the mod was first committed after them.

- **Nav.cs, fix_levels:**
  - The grid's bounds cover stations on every GridManager, converted with `GetUnclampedGridLocationFromPos`.
  - The grid has several floor levels instead of one reference height. Levels come from the chefs' start heights, merged when within 1.2 m.
  - `Probe(idx)` casts down from each level, top first, and may accept Ground-layer surfaces between levels as stairs ("climb").
- **Nav.cs, fix_ramp:** cells on the SlopedGround layer get the `Ramp` flag. `Step(a, b)` allows 0.6 m between neighbours when either cell is a ramp, else 0.45 m. Both `Fill` and `Clear` use it.
- **Nav.cs, fix_belt3:** belt cells cache their Travelator and hit point, and `Belts()` re-reads every belt's push each frame.
- **Brain.cs, fix_cake** (the maker branch of `Provide`):
  - A bowl that bakes (`Mix` and `Cook` both set) and still misses parts goes from a cooker back to a mixer, or to the bin once it has started to bake.
  - `mixing` stays true for a SelfMix bowl while parts are missing.
- **fix_dash:**
  - Bot.cs `Dash`: the bot dashes only if `Nav.Clear(pos, pos + forward * 4)` holds and the floor there is within 0.3 m of its height.
  - Brain.cs: a held or loose bowl with `Mixed >= 1` waits on a counter instead of going back to the mixer.
- **Bot.cs, fix_edge:** `Walk` stops steering when the cell just ahead has turned `Deadly` since the route was made (not on walkways), and sets `fresh` to re-route.
- **Kitchen.cs, fix_hazard:** fires on FireHazard objects with `m_lifetime > 0` are left out of `Kitchen.Fires`.
- **Bot.cs, fix_belt4:** on a fast walkway going the bot's way, the walkway carries the bot (`Steer` zero). The look-ahead target is 3 cells ahead on fast walkways.

**Where to look hardest:**

- Single-floor kitchens must behave exactly as before, and counters must never become walkable.
- The k-loop in `Nav.Probe`: index bounds, the `hit` reused across iterations, the `k == 0` case.
- `Roll()` re-probes, `Step` called with index -1, and the belts dictionary changing while it is iterated.
- Jobs that undo each other.
- A bot that freezes: `fresh = true` without re-sensing, or the edge stop repeating.
- Pancake bowls, which only mix, against cake bowls, which mix and then bake.
- Fires that need fighting being ignored.

1. **Brain.cs:426 (fix_cake), medium. A finished cake can be binned.**
   - **Cause:**
     - On s_balloon_6_4 the plain cake's parts (flour, egg, honey) are a subset of the carrot and chocolate cakes' parts.
     - `Kitchen.CanMake` checks only that a tin's contents fit, so an older carrot or chocolate ticket can claim a plain cake that is baking or baked.
     - `Maker` picks again every tick and scores a tin a bot holds higher (`Count * 10 + Rank`, held = 2).
     - The claiming ticket sees a missing part with `Progress > 0` and adds "carry to bin". That bins a finished plain cake that another ticket wanted.
   - **Reverse ticket order:** a baking tin goes off and on the oven over and over.
   - **The reviewer's suggested fix:** `CanMake` rejects a tin that has started to bake unless its contents already complete the part. First check what would then keep an unclaimed, half-filled tin from burning in the oven.
2. **Brain.cs:433 (fix_cake with fix_dash), medium. A mixed tin goes back and forth.**
   - **Setup:**
     - Tickets: [carrot (0), plain (1)].
     - Two mixed flour+egg+honey tins sit on counters.
     - No carrot has been chopped.
   - **What happens:**
     - Ticket 1 sends its tin to the oven, and a bot lifts it.
     - Ticket 0's `Maker` then takes the held tin (score 32 against 31). Its carrot is missing, so `mixing` stays true, and `Mixed >= 1` sends the tin to a counter.
     - The claims go back to how they were, and the bot lifts it again, until the plain ticket expires.
   - **Before the fixes**, both tickets sent a mixed tin to the oven, so a claim switch changed nothing.

**Both have one cause:** `Maker` re-picks tins every tick across tickets whose recipes nest, and a held tin outranks the others. A likely shared fix is to keep each ticket's tin from the last tick while it still fits (sticky claims). Probe s_balloon_6_4 against its baseline after any change.

## Next Steps

1. Finish the review:
   - Verify the two cake-tin findings against the code and the decompiled game rules.
   - Review the late fixes listed in "Review of the Late Fixes": one reviewer for Nav.cs, one for Brain.cs, Bot.cs and Kitchen.cs, then an adversarial check of what they find.
   - Apply only the confirmed findings.
2. Build. CS0649 on `ObjToStr` is the only expected warning.
   - On a Mac: `bash Overcooked2/ChefBots/build.sh /tmp/cb.dll`. It never installs.
   - On Windows: `Overcooked2\ChefBots\build.cmd`. It finds the game through Steam, or through `GAME_DIR` if set, and copies the DLL straight into `<game>\BepInEx\plugins\ChefBots`. Close the game first.
3. Run the regression probe. The harness works only on a Mac with the Steam game, BepInEx and Mono's `mcs`, because run.sh uses the Mac game path and `defaults`. On Windows, test by hand or port run.sh first. On a Mac, from `Overcooked2/ChefBots/probe`:
   - `SCENE=s_sushi_1_1 BOTS=3 SECONDS=150 caffeinate -dimsu ./run.sh 600`
   - Expect about 34 delivered and 3 stars.
   - Then probe the scene the change touches with `SECONDS=200`.
   - Read `.tools/chefbots-work/probe-out/summary.txt`. Check `fps=` and that there is no "PROBE wrong variant".
4. Burgers (s_mine_4_3): add the pan watch or pan rescue from Current Best Theory 1. Probe s_mine_4_3, then s_sushi_1_1.
5. Wizard (s_wizard_school_3_4): park jobs whose route is ∞ (Current Best Theory 2). Probe it with `MAP=60` to see the grid while the stairs are gone.
6. Probe a deep fryer kitchen (s_rapids_2_1 or s_mine_5_3) once. It has never been run.
7. Before the next release, bump versions. The repo bumps changed mods in a separate commit before a release (see `521b376`). ModUpdater, ChefCam, ChefSkills and the installer changed in this work. Ask the user before bumping or releasing. This `HANDOFF.md` is committed at the repo root, so remove it (`git rm HANDOFF.md`) in the next commit once it has been read.
8. Ask the user whether "Bot chefs" should default to 1. The Mod Updater auto-installs mods, so every solo player would get a bot by default. Changing it is one line in `Plugin.cs` (`Config.Bind(general, "Bots", 1, ...)`) plus the README.

## Key Constraints

- **Game and build:**
  - Overcooked! 2 is the Steam Mono build: Unity 2017.4, .NET 3.5, BepInEx 5.4.23.2. On the original Mac it is at `~/Library/Application Support/Steam/steamapps/common/Overcooked! 2/`. On Windows, `build.cmd` finds it through Steam.
  - C# 5 only (`mcs -langversion:5`): no `?.`, `$""`, `nameof`, expression-bodied members, `out var`, tuples or pattern matching.
  - The decompiled game code was in `Overcooked2/_decompiled/Assembly-CSharp/` on the original Mac. It is gitignored, so decompile `Assembly-CSharp.dll` again (with ILSpy or dnSpy) to check game rules on a new machine.
- **Text and files:**
  - Log text is in Vietnamese and code comments are in English.
  - UI text goes through `Lang.T(en, vi)`, with Chinese in `lang.tsv`. Check it with `python3 -I tools/langtable.py check ChefBots`, run from `Overcooked2/`.
  - `*.cmd` and `*.ps1` must be CRLF (`.gitattributes` enforces it).
- **Git:**
  - Commit and push straight to main, and only when the user asks.
  - End commit messages with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
  - Subject style: `Overcooked! 2: <Mod> <version> — <what changed>`.
  - `Overcooked2/LevelBrowser/LevelGrid.cs` and `SearchBar.cs` hold the user's own LevelBrowser work. It was committed with everything else at the user's request. Don't change it as part of ChefBots work.
- **The mod's design:**
  - Bots act only through their chef's controls (virtual pad), never by moving items or chefs directly.
  - The host runs the planner, and the mod works offline only.
- **Probes:**
  - The human chef (One) stands idle at its spawn. Any rule that protects the space a player stands in or faces can deadlock the bots.
  - The user's game has PlatePartialPlating, so plates take parts in any order.
  - A kitchen loaded from the start screen plays the 1-player variant, so the probe loads twice.
  - Options: `MAP=t1,t2` dumps the grid (x marks cells bot 0 can't reach), `RAYS=x1,z1,x2,z2` dumps every surface along a line, `FIRE=t` lights a counter, `LIST=1` lists kitchens.
  - The probe swaps in the repo's ChefCam and turns following off.
  - Other scenes:
    - s_sushi_1_2: rice.
    - s_rapids_2_1 and s_mine_5_3: deep fryer, never probed.
    - s_mine_2_4 (burritos) and s_wizard_3_1 (pizza): these need prep bases, which the bots don't support.
  - `.tools/` is gitignored, so the old session's fix scripts, probe logs and review script stayed on the original Mac.
- **How the user works:** this session ran with `/ponytail:ponytail ultra` (the smallest complete change, pushing back on extras, and ending each reply with what was skipped and the risks) and with Ultracode on (workflows with adversarial verification for substantive work).

## Memory Pointers

None of these exist on the new machine. Everything the next session needs is in this file.

- **Auto-memory:** on the original Mac, the note `chefbots-probe-gotchas.md` held the probe notes. Its content is in "What Has Been Tried" and "Key Constraints" above.
- **claude-mem:** search returned HTTP 503 ("Service initializing") at handoff time, so no observation IDs are listed.
- **Transcript:** the old session's transcript stayed on the original Mac.
