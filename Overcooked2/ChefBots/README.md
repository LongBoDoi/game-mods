# Chef Bots

Computer chefs that cook with you when your friends can't join. Play a kitchen alone, or two or three on one
PC, and up to three bot chefs fill the free places: they read the tickets, fetch, chop, cook, plate, serve,
wash up and put out fires with the chefs' own controls, like a player with a pad.

## How it plays

- **When**: offline co-op kitchens (story levels, Arcade co-op) with fewer than four players on this PC. A
  kitchen gets **Bot chefs** bots (0 to 3, default 1), never more than the free places. Online, in Versus,
  in the Last Frontier mode and in story scenes without orders there are no bots. A change takes effect from
  the next kitchen.
- **Rules**: a kitchen with bots plays by the rules for that many chefs: the level's variant for that many
  players (order pace, star scores) and team chopping speed (a player alone normally chops each slice five
  times; with bots it is once, as in any team).
- **Chefs**: each bot gets a chef look nobody else wears. Bots run, dash, pick up and put down at the same
  speed as players, through the game's own controls; they never teleport or make items appear.
- **Cooking**: the oldest ticket first, then the next. For every part a dish still needs, a bot takes the
  most advanced source there is: a finished part, a pot already cooking it, a raw item to chop, or a crate.
  Plates are picked (or fetched from a clean stack) near the pass, pots go on a free hob of their kind, bowls
  on a free mixer, chopped food on a free board.
- **Serving**: the leftmost ticket goes out first, so the tip combo keeps growing. A dish for a later ticket
  waits on the counter unless the combo is worth nothing yet, its own ticket or the leftmost one is about to
  run out, or the round is.
- **Clearing up**: pots and pans come off the heat before they burn; burnt food goes in the bin; dirty
  plates go to the sink and get washed, sooner when clean plates run low; a bot with nothing left to do with
  what it holds puts it down or bins it.
- **Fire**: a bot puts down what it holds, takes the extinguisher and sprays until the fire is out. Fires a
  level lights that burn out on their own are walked around, not fought (what they spread to is).
- **Around you**: a dish, pot or ingredient in your hands is your work, and a board or sink you are using is
  yours, so bots don't take them or make the same thing twice: for a part-made dish you carry they make the
  missing parts and add them once you put it down. Bots don't take from a station you are working at, plan
  without one you block from every side, walk around you with a wide berth, and step away when you come close
  while they have nothing to do. They share out the work among themselves: each item and station is promised
  to one bot at a time, and an idle bot steps off a spot another needs.
- **Walkways**: bots ride them only when there is no other way, let a fast one carry them round its turns
  instead of running on it, never dash on one (nor toward a drop or down stairs), and use a station's other
  sides when one side is a fast walkway. Walkways that turn round during a level are read again every frame.

Not in this version: throwing and catching, levels that need prep stations for a base (pizza, burritos),
teleporters, cannons, moving platforms, kitchens whose food only comes along belts that buttons switch, and
preparing ahead for orders not yet on a ticket. Where floors come and go (stairs that vanish), a bot stops at
an edge that opens ahead of it and leaves work on the far side until the way is back (a pot on the heat or a
bowl on a mixer still comes off), but falls if the floor goes from under it.

## Settings

`BepInEx\config\com.manhl.overcooked2.chefbots.cfg`, also in MOD Settings:

| Setting | Default | |
|---|---|---|
| General / Bots (Bot chefs) | 1 | How many bot chefs join a kitchen (0 to 3); 0 turns them off. Takes effect from the next kitchen |

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It
follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with
`Overcooked2\tools\langtable.py` (`sync ChefBots`, `check ChefBots`).

## With the other mods

- **ChefSkills** shows no card for bots on its skill screen, and **ChefCam** gives them no camera (both from
  the releases that come with Chef Bots; older ones wait for a bot's card, or split the screen for bots).
- **SlotPicker** offers only the players' own spots; bots keep theirs.
- Bots ask the game itself whether a pick-up or a placing works, so mods that change those rules apply to bots
  too: with PlatePartialPlating they plate in any order, as players can.

## How it works

- **Team** (`Team.cs`): every kitchen scene holds four chefs and the game destroys the ones nobody owns.
  With bots on, a player alone keeps one chef (no chef switching), and up to three spare chefs are kept and
  numbered Five to Seven: controlled on this PC, outside every chef-switching set and with no pad behind
  them. Harmony patches on the kitchen loader do this, pick the level variant for the whole team, and set
  the chopping multiplier.
- **Controller** (`Pad.cs`): each bot chef gets a control scheme of virtual buttons and sticks, read by the
  game's own player controls exactly as a pad would be; the bot never moves a chef any other way. A release
  of Use the game sees would throw what the chef holds, so the bot claims that release.
- **Map** (`Nav.cs`): a walking grid at a third of a tile, probed with physics: floor, counters and walls,
  drops, slippery floor, fire, belts, and floors at each height a chef starts on, joined by stairs and ramps.
  A few cells are probed again every frame, so moving floors and doors stay right, and every belt's push is
  read again every frame. Routes are Dijkstra searches with extra cost around chefs (wide around players) and
  near drops (more beside fast belts).
- **Kitchen** (`Kitchen.cs`): stations, items, tickets, fires and chefs, read from the host's game objects
  several times a second. Recipes are compared with the game's own recipe trees, and whether a plate takes
  an item is asked of the game itself.
- **Planner** (`Brain.cs`): turns the tickets into jobs (carry, chop, wash, spray), scores each bot against
  each job (worth minus walking time, plus sticking with the job it has) and hands them out.
- **Bot** (`Bot.cs`): walks a job's route, turns to the station, and presses only when the chef's own scan
  picks that station and the game says the press will work; it then checks that something happened, and
  tries from another spot or leaves the job for a few seconds when nothing did.

## Build

`build.cmd` builds it and copies it into the game (game closed). Release.ps1 collects it through
`OC2_BUILD_OUT`. On the Mac, `build.sh [out.dll]` only builds.

## Test

`probe/run.sh` (Mac) installs Chef Bots, this folder's ChefCam and a test driver, starts a kitchen with
`BOTS` bots (`SCENE`, default `s_sushi_1_1`; `SECONDS`), and logs every chef's job, the score and the
deliveries every five seconds, with screenshots. It loads the kitchen twice: the second load goes through the
game session, as a story or arcade start does, so the round plays the variant for the whole team (an error is
logged if not). `FIRE=60` sets a counter alight 60 seconds in and logs how long the bots take to put it out.
`MAP=2,90` logs the bots' walking grid at those seconds, and `RAYS=x1,z1,x2,z2` every surface straight down
along that line. A chef that falls off the kitchen logs where it went in its last two seconds; walkways that
turn round, and each fire with what it started on, are logged too. `CHEFBOTS_TRACE=1` logs every job a
bot takes and, every five seconds, why parts get no job. The result line also gives how much the bots turn
and weave per metre walked. The game runs without vsync and App Nap, so a locked screen doesn't slow it down.
The saves, preferences, configs and the installed ChefCam are always put back afterwards.

`probe/run.ps1 [limitSeconds]` does the same on Windows (Steam running; the game is found through Steam's
library folders, or `GAME_DIR`), with the log in `.tools\chefbots-work\probe-out\`. Its backup stays in
`.tools\chefbots-work\probe-backup\`, and if a run was killed, or could not put everything back, the next one
refuses to start until that backup is dealt with.
