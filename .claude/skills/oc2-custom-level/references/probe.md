# Trying it in the game

A probe starts the game without a window or sound, carries out a list of steps and takes photos.

**The user works on the same computer: minimal probes, in the background only.** Write one short steps file with just what is still unproven. Never start the game with a window, and use only the two commands below. Run it as a background command, one at a time, never with a build beside it. 240 is the limit in seconds. Results on both systems: `CustomLevels/shots/*.png` and `CustomLevels/last-log.txt` (not in git).

**Mac**

    SET=<set> STEPS=<absolute path>/steps.txt Overcooked2/CustomLevels/probe/run.sh 240

It plays in a private copy of the game, `.tools/oc2-probe-game`, made anew each run (a clone, so it takes no space) with saves and settings of its own. The ChefBots probe uses the same copy. The player's own game is only read: until 25 December 2026 the probe played in it, and when the user opened their game during a run, the probe took over their window. It still waits up to 10 minutes while the game is open or another session's probe runs, and then gives up; ask for a turn, never close their game.

So nothing is installed yet. When the level is good, with the game closed:

    L="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2/BepInEx/plugins/OC2DIYLevel/levels/<set>"
    pgrep -f "common/Overcooked! 2/Overcooked2.app" || { rsync -a --delete Overcooked2/CustomLevels/sets/<set>/ "$L/" && diff -r Overcooked2/CustomLevels/sets/<set> "$L"; }

**Windows** (Steam must be running)

    powershell.exe -NoProfile -ExecutionPolicy Bypass -File Overcooked2/ChefBots/probe/run.ps1 240 -Set <set> -Steps <path>/steps.txt

It plays in a copy of the game in `.tools/oc2-probe-game`, which the ChefBots probe uses too (the first run copies the whole game, about 10 GB, slowly on purpose: check the disk space), on a hidden desktop, and only reads the player's own game. So nothing is installed yet. When the level is good:

    powershell.exe -NoProfile -ExecutionPolicy Bypass -File Overcooked2/installer/Install.ps1 -Only CustomLevels

with the game closed. If `Overcooked2/dist/levels` exists from an earlier release build, the installer takes the sets from there, not the new one.

**What keeps it light**, on both: no window and no sound, 10 frames a second once a level runs, and a priority below everything the user does (`taskpolicy -b` on the Mac, below normal on Windows). Leave that in. If the computer is busy the game loads slowly; the step after a LOAD therefore starts counting when the level is there. Give waits more seconds rather than the game more power. On the Mac a whole run with one level took about four minutes that way. On Windows a run with one level took under two minutes.

## Steps

One line each: `seconds to wait|action;action|photo name`. A run for a new level:

```
1|PLAIN;ENGAGE:One|
25|LOAD:s_<scene>|
30|GRID;MENU;SERVE;STACKS;HAND|
1|PLACES:<whole path of the layout file>|
9|STACKS;POS:traffic|hud
1|RENDER|
1|FALL:17.9,-6|
7|CHEFS;HUDOFF|plain
1|INSIDE|
60|COOK|
1||cookers
1|QUIT|
```

| Action | Tells |
|---|---|
| PLAIN | switches off SlotPicker, so the round starts by itself (always first) |
| GRID | stations nobody could use: `bad=0` |
| MENU (20 s after LOAD; at 4 s nearly everything is still "bad") | every dish gets its own model, and there is a crate and a utensil for each part and step: `bad=0` |
| COOK, COOK:3; RAW, RAW:3; BURN | fills every utensil with the first or the fourth thing made in it, cooked, not yet or burnt, for a photo in the next step |
| HEAT, some seconds after COOK | how long each thing has cooked: more than its own time (`12.3 s of 10`) means that the station heats it; needed for a utensil on a station the game doesn't use it on. It also tells what the player's side knows and which model it shows ("done" once it is ready) |
| INSIDE (wait 60 s, 100 on a busy computer; no `looks=` line in the log means the next step cut it off; never beside COOK or POUR, which fill the same utensils) | everything that is made in a utensil shows our model there, raw and done, and not the game's: `bad=0` |
| CLICK:confirm, CLICK:decline, CLICK:cancel | presses that button of the dialog on screen (decline: the middle one) |
| LANG:vi (en, zh-CN, zh-TW) | the mods' own language from now on |
| SERVE | hands in the oldest order: score goes up |
| POUR | for each finished pot, pan, blender... whether the game lets it be emptied onto a clean plate or glass: every one `True` |
| RECIPES | what each dish is made of, and what each bun takes and how much of it |
| PICK, PICK:1/3 (a share for each of three copies at once; several levels in one run: repeat LOAD and PICK) | a chef with a plate, tray or glass in hand picks up every dish's parts in every order (dishes of more than 8 parts: 25 orders by chance), with each bun that counts as its bun: `bad=0`. Meal deals refused on a plain plate count as `on a tray only`, which is fine. `not tested` names dishes without a plate in the level or out of time |
| PLACES:<layout file> | whether one area can make all cooked parts of each dish, by what the utensils in the game take: `bad=0`; `in several areas` counts the dishes that more than one area can make. The areas are those of the file's `#!zones` map; give its whole path |
| HAND, then STACKS some seconds later | a plate and a glass through every pass, and where they came back |
| POS:name | where objects are; twice, to see that they move |
| FALL:x,z, then CHEFS | a chef dropped there comes back on the floor |
| RENDER | milliseconds a frame at 1080p. A photo in the same step has no HUD |
| PLATES, PLATES:name,name | dishes on real plates, the named ones first, laid out at x 300 in rows of 10 (photo with `TOP:x,y,z,pitch`, back with UNTOP; pitch 132 looks at them from behind, upside down): the only look at a dish as the game draws it |
| HUDOFF | for the level's picture |

For belts and teleporters: CONV, BELT, BELTPOS. `Probe.cs` has the rest.

## Reading the result

- `UNITY ...` lines are the game's errors, with a stack. First find out whose they are: `UI.Image.get_mainTexture` comes from the game's menu and appears without our level too. A `NullReferenceException` in `PseudoPrefab...` is ours: a wrong path ID or a missing bundle.
- `unresolved level references` means a null in one of the level's lists, and the level doesn't start.
- "Default audio device was changed" is the computer, not the level.
- On a Mac, in `hud.png` the cooking signs over the pots stand too far out sideways, because the game without a window thinks the screen is 4:3. On Windows the pluses and signs stand too far out and up when the computer's screen isn't 16:9 at that moment (`screen=1680x1050` in the log). That is the photo's fault: a player sees them right above their station. Trust the panels and the kitchen.
- Leave at least 1 s between two photos. A row of them without a pause crashed the game.
- Look at the photos yourself. A clean log does not show boats in houses, white leaves or a bird over the stove.

Don't use the other probes here for a level: that of ChefMemory opens a window.
