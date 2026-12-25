# Chef Bots

Computer chefs that cook with you when your friends can't join. Add them in the lobby like a player, offline
or as the host of an online game: they read the tickets, fetch, chop, cook, plate, serve, wash up and put out
fires with the chefs' own controls, like a player with a pad.

## How it plays

- **Adding a bot**: in the lobby (the kitchen with the player slots), press the empty slot (the "+") and
  pick **ADD BOT CHEF**, under the game's own Invite and Split Pad. A bot takes that player place, with its
  own chef look and name ("Bot chef 1"). Press a bot's slot and pick **Remove** to take it out. Offline,
  or as the host of an online game; a guest's lobby shows the host's bots but can't add or remove them.
- **Just for one level** (with SlotPicker 1.1.4 or later): on the CHOOSE YOUR SPOT screen, the host (or an
  offline player) presses the emote button (**ADD BOT**): free spots light up as **+ BOT**, the picked one shows the bot chef standing there, and confirming adds it: a bot cooks there for
  this level, with no reload (the level keeps the variant it loaded in; where its kitchen and order pace are the
  same for every number of players, as in Floating Market, the stars at the end are those for everybody, bots counted). Again for another bot. To take one
  out before the level starts, press the button again, move onto that bot (**REMOVE BOT?**) and confirm. The bots stay when you
  restart the level, which then loads for the whole team (order pace, star scores), and leave when you go to another one.
- **A bot plays for you**: when you are busy, open the pause menu in a level and pick **LET A BOT PLAY FOR ME**
  (players who don't see the menu's buttons press confirm there), or, with SlotPicker 1.2.0 or later, press the
  emote button on the CHOOSE YOUR SPOT screen, move onto your own spot and confirm. A bot takes over your chef where
  it stands, with what it holds, and a **BOT** tag shows over it. **Press any key or button to play again**: that
  press only takes your chef back. Until then the bot plays on from level to level, and the spot and skill screens
  don't wait for you. Alt, Cmd, the Windows key and Tab don't count, so you can switch to another window, and nor
  do presses while a menu is open. The results screen and the map still need the host to press Continue. As
  a guest online you can do the same when both you and the host have Chef Bots 1.2.0 or later. Not in Versus or Last Frontier.
- **Online**: to the game a bot is one of the host's players, so guests see it in the lobby and in the
  kitchen and don't need Chef Bots. It uses a place in the room: with three bots a room is full, so remove
  one to let a friend in. Joining someone else's game takes your bots out.
- **When they cook**: co-op kitchens (story levels, Arcade co-op). In Versus, the Last Frontier mode and
  story scenes without orders a bot's chef stands still. In the online Arcade lobby a bot picks Random as
  its theme as soon as anyone picks.
- **Rules**: a bot is a player, so a kitchen with bots plays by the game's own rules for that many chefs:
  the level's variant for that many players (order pace, star scores) and team chopping speed (a player
  alone with the game's two chefs chops each slice five times; with bots, or with one chef, it is once).
- **Chefs**: each bot gets a chef look nobody else wears. Bots run, dash, pick up and put down at the same
  speed as players, through the game's own controls; they never teleport themselves or make items appear.
- **Cooking**: the oldest ticket first, then the next; one not yet started that can no longer be made before it
  runs out (or the round ends) waits behind the others. For every part a dish still needs, a bot takes the
  most advanced source there is: a finished part, a pot already cooking it, a raw item to chop, or a crate.
  Every dish gets one place, the pot (or board) with the shortest ways to all it needs, and takes the crates, boards,
  pots and plates nearest to there, by the way a chef walks. Pots, pans, baskets and bowls stay where they are: once all
  a dish still needs is in them, a bot takes a clean plate round, gets to each about when it is done, takes the food (the
  pot stays on its heat, free for the next dish) and goes straight on to the pass. The pot goes to the plate and back
  only where that can't work: no bot walks to both, the pot would take in what is already on the plate, or the dish
  bakes in its bowl or on its base. A plate for chopped or raw parts waits on a counter by that place, or a clean stack
  is plated on where it stands when no free counter is nearer; pots go on a free hob of their
  kind, bowls on a free mixer, chopped food on a free board. A pizza base is chopped from dough, topped on a counter and
  only then baked whole; a burrito's tortilla goes on its plate and is filled there. The nearest free bot sets off for a pot or mixer so it gets there
  about when it is done, and takes it on the moment it is; until then it keeps working. Bots with nothing more to do for the tickets work ahead: while every pot or
  bowl is busy they chop and fetch the next dish's ingredients to a counter by the mixer or hob, and while the
  board has room for more tickets they make the ingredients of the likeliest next orders (by the game's own
  odds) and set them down by the pass. That work never comes before a real ticket's, nothing is plated or served
  before its order is up, and a few counters and an empty pot of each kind stay free.
- **Serving**: the leftmost ticket goes out first, so the tip combo keeps growing. A dish for a later ticket
  waits on the counter unless the combo is worth nothing yet, its own ticket or the leftmost one is about to
  run out, or the round is. It also goes after 20 seconds when the bots have had nothing they can do for the
  leftmost ticket for 20 seconds (they can't make it): that ticket would otherwise hold every other dish until it
  runs out. A leftmost dish that is still being made, however slowly, is waited for.
- **Clearing up**: pots and pans come off the heat (bowls off the mixer) at the last moment the nearest bot can
  still get there before they burn (over-mix), and food isn't put on to cook when no plate can come for it;
  burnt food goes in the bin, and so does what no ticket has a use for when one waits for that kind of pot;
  dirty plates go to the sink and get washed, sooner when clean plates run low or a dish waits for one; a bot
  with nothing left to do with what it holds puts it down (with every counter taken or meant for something, on
  the empty counter or board that matters least), or bins it when no dish on the menu uses it. A part that
  waits for its plate or pot is moved off its board for the next chop, right away when that chop has no other
  free board.
- **Fire**: a bot puts down what it holds, takes the extinguisher and sprays until the fire is out. Fires a
  level lights that burn out on their own are walked around, not fought (what they spread to is).
- **Around you**: a dish, pot or ingredient in your hands is your work, and a board or sink you are using is
  yours, so bots don't take them or make the same thing twice: for a part-made dish you carry they make the
  missing parts and add them once you put it down. Bots don't take from a station you are working at, plan
  without one you block from every side, walk around you with a wide berth, and step away when you come close
  while they have nothing to do. They share out the work among themselves: each item and station is promised
  to one bot at a time, and an idle bot steps off a spot another needs.
- **Walkways**: bots take one when it is the quicker way, counting how long it really takes with it or
  against it. They run with a fast one where their way goes straight along it, let it carry them round its
  turns and up to where they step off, never dash on one (nor toward a drop or down stairs), and use a
  station's other sides when one side is a fast walkway. Walkways that turn round during a level are read
  again every frame. A bot counts itself stuck only when its way's walking time stops coming down, so a ride
  round a walkway loop that first goes away from the station is not mistaken for one.
- **Dashing**: a bot dashes again as soon as the game allows it and 1.2 m of its way are left, round corners too (a chef
  turns as fast in a dash as at a run). It doesn't where the dash would pass within 2 m of a player or 1.2 m of another
  bot, or end past a spot on open floor. Near drops it dashes only straight on, with room to stop.
- **Throwing**: when the station a part goes to is across water or a gap no bot can walk, a bot throws it
  over: onto a free counter or board, into a pot, or (raw food only) onto open floor
  where a bot on the other side picks it up. On its own side it throws food into its pot, pan, basket, bowl or
  blender from the first spot on the way that it flies in from, 2 m off or more, at either side of the pot that
  faces the bot, without touching a wall or the pot next to it first (that one would have it). Where to stand and
  where to aim come from the game's own throw (the chef's throw force and angle, the item's drag and shape, step
  by step against the kitchen's colliders and catch zones), and right before letting go the bot checks again: the
  game allows the throw, it lands where planned (not on a counter's edge), and no chef is near the path or would
  catch it. The game gives a thrown item its velocity outright, so a
  thrower riding a raft throws while it moves; a target on a moving raft is watched while the bot aims, the
  flight is worked out against the target as it moves and the aim led to match, and the bot waits only while
  that floor starts, stops or is about to move. A throw given up three times in a row waits a few seconds, so
  what is in hand goes down and other work runs. Only food is thrown, never plates, pots,
  utensils or chefs, even with a mod that makes them throwable; nothing is thrown on windy levels.
- **Catching and hand-offs**: across a gap, a bot with empty hands on the far side can catch instead: it
  stands where the throw comes by and turns to the thrower, and the game catches the item for it (a chef with
  empty hands catches what flies at its face). The thrower lets go only once the catcher stands on its spot
  facing it, also on a raft that is moving. Where a counter can be reached from both sides, a bot carries anything there instead, a plate or pot
  included, and a bot on the other side takes it on.
- **Teleporters**: bots walk into one when it is the shorter way or the only one (a floor only portals
  reach, stairs that are gone), carrying what they hold, and keep out of portal mouths otherwise. Portals
  that turn during a level are read again several times a second, and at an exit that moves a bot waits by
  the portal until the exit stops where it is going.
- **Wind**: a wind's push (the minecart gusts in mine 5-3) is read every frame like a walkway's. Bots lean
  against it, never stand still in it, keep further from edges while a strong one blows, and work from a
  station's calm side when it has one.
- **Floors on a timer**: floors and stations that the level's own timed animation moves (the stairs in
  wizard 3-4) are known, with the time of their next move read from the game's timers. Bots don't start
  across one that moves before they are over, don't wait or idle on one, step off one in time with what they
  hold, and leave a station on one alone when it moves before the work is done.
- **Floors that carry chefs**: rafts, balloon baskets and lorries that the level's clock moves (with their
  stations on board) get a walking grid of their own that moves with them, so bots walk, stand and work on
  them while they move. Bots step on or off one only where its floor meets the kitchen's (or another one's)
  and keeps meeting until they are across, wait at the edge when it has just moved off, and never dash over
  that edge. Work on the far side of a gap waits until the floors meet again. Until they first meet, a plate
  stays on its own side, used only for a dish it can take to the pass from there. Once every floor has made a
  whole move without meeting another (rapids 4-2), a dish no plate can take to the pass is not started.
- **Platforms players steer** (the terminals from story 5-1 on): when work waits on the far side of a gap (a
  crate, a cooker or the pass that no bot reaches where the platform is now), a bot with empty hands walks to
  the terminal, drives the platform to where that work can be done, and lets go of the controls. It doesn't
  move the platform away from a job a bot is on that is worth about as much, or while a chef is stepping over
  its edge. A carry from one side to the other goes through a free counter on the platform: one bot puts it
  down there, and another takes it on once the platform has moved.
- **Belts and buttons**: food riding a belt is a source like a crate. A bot works out where each item will be
  and when, waits at the first cell down the belt it can reach in time and takes the item as it arrives; a part
  taken off a belt before its plate or pot can have it goes on a counter. When a part the tickets need only
  comes along a belt a button turns, a bot presses the button, and stops pressing one that sent nothing it could reach.
  Where walls split the kitchen (story 4-5), a belt carries things across: a bot puts the item on a belt cell whose
  ride passes a bot on the other side, which takes it off. A belt that goes the wrong way, or only the long way
  round, is turned with its button first, once nothing rides it. Plates go over to the pass side before a dish is
  made on them, and a plate riding a belt is caught onto a counter by the pass. A belt held up (its end full, or a
  turntable mid-turn) is counted on: an item waits where it is held.
- **Sauce and drink dispensers** (ketchup and mustard for hot dogs, sodas for glasses): once everything else is
  on a plate or glass, a bot takes it to the dispenser for each sauce or drink the order wants. When the dispenser
  gives another one, a bot presses the button that turns it, unless a plate or glass is already on its way to a
  dispenser that button turns.
- **Cannons**: a bot climbs into a cannon when the flight is the shorter way or the only one, keeping what it
  holds, and another bot presses the cannon's button once it lights (putting down what it holds first). A
  cannon counts as a way only while another bot can walk to its button, so a single bot never rides. A bot
  that finds another bot in the cannon waits beside it for its turn. A bot nobody fires within 12 seconds
  climbs out and tries another way. Bots fire cannons only for each other: not for you sitting in one, and
  they never wait for you to fire them.
- **Lily pads and ice**: bots don't wait on a lily pad, don't step onto one a chef stood on in the last few
  seconds (it is going down), and step off one they have stood on for a second. On ice they slow down in time
  for where they are going, brake when they wait, and never dash.

Not in this version:
- Floors: a platform that has to carry a chef across a gap (story 5-5: it stops at one side, the chef steps on,
  it moves to the other side) and wind on floors that carry chefs. Rafts that never meet (rapids 4-2) get only
  the dishes their own plates can take to the pass: plates, pots and baskets are never thrown. Where floors come
  and go (stairs that vanish), a bot stops at an edge that opens ahead of it and leaves work on the far side
  until the way is back (a pot on the heat or a bowl on a mixer still comes off). Floors moved by an animation
  the game doesn't wait on (space 6-2's rising floors, and floors a switch moves, until it starts them) are seen
  only as they move.
- Buttons: buttons that open gates, pressure plates and the buttons of the DLC machines (other than the sauce
  and drink dispensers') aren't pressed.
- DLC and community kitchens: bots don't use backpacks (a level whose only dough, cheese or fruit comes from
  one gets nothing made), don't add fuel or work the bellows (barbecues and fire pits cook at their slowest),
  and don't use spray cans of cream, woks on carts, trays, pots pushed along the floor, or a dispenser that
  moves (summer 1-5's float).

## Settings

Bots are added and removed in the lobby. (The **Bot chefs** count of 1.0 is gone; its line in
`com.manhl.overcooked2.chefbots.cfg` is ignored.)

- **One chef when playing alone** (`OneChefAlone`, on by default): a player alone in a co-op kitchen gets
  one chef instead of the game's two, so there is no chef switching; the second chef is left out (with
  SlotPicker, it stays free for an **ADD BOT** on the spot screen). That chef chops as fast as in a team: the
  game's five chops a slice for a lone player, which make up for the second chef, are gone. With bots or other players nothing
  changes. Takes effect from the next level loaded. Levels built for a lone player's two chefs on separate
  sides can't be finished with one: turn it off for those.

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It
follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with
`Overcooked2\tools\langtable.py` (`sync ChefBots`, `check ChefBots`).

## With the other mods

- **A bot playing for you** needs SlotPicker 1.2.0 and the ChefSkills of the same release for their screens not to
  wait for you: you keep your spot, and the last skills you picked.
- **ChefSkills** shows no card for bots on its skill screen, and **ChefCam** gives them no camera (both from
  the releases that come with Chef Bots; older ones wait for a bot's card, or split the screen for bots).
- **SlotPicker** shows a bot's spot with its name, ready from the start: a bot doesn't pick, but a player
  can trade spots with it (SlotPicker 1.1.4 and later; older ones wait for the bot to confirm). Its screen also has
  **ADD BOT**, which calls `Team.AddLevelBot` by name with a chef SlotPicker kept (`Team.LevelSeats` says whether to show it).
- Bots ask the game itself whether a pick-up or a placing works, so mods that change those rules apply to bots
  too: with PlatePartialPlating they plate in any order, as players can.

## How it works

- **Lobby** (`Lobby.cs`): Harmony patches on the lobby's slot menu add the **ADD BOT CHEF** button (a copy
  of Split Pad, the rows shrinking to fit when another mod adds one too) and give a bot's slot only Remove.
- **Team** (`Team.cs`): a bot is a player in the game's own player list on the host's machine, with no pad
  engaged: its `EngagementSlot` is past `Count`, another one for each bot, which is also what marks a bot on every
  other machine (`Count` itself means "any slot" when the game looks a player up). So the game itself
  gives it a lobby slot, a colour, a chef in each kitchen, the level variant and chopping speed for the
  whole team, and sends it to online guests. When the kitchen hands out chefs, the host numbers each bot's
  chef Five to Seven (outside every chef-switching set, with no pad behind it) and plugs in the bot
  controller.
- **Playing for someone** (`Takeover.cs`): the player keeps their place and their chef; only the chef's controller is
  swapped for a bot's, and swapped back on a press. A chef at a platform's controls or in a cannon is let out first, and
  one that fell is waited for.
- **For a guest** (`Handover.cs`): every bot is planned on the host's machine, so the guest's chef is lent to it. The
  guest asks the host over the game's own connection; once the host says it has the chef, the guest's machine stops
  moving it and follows the host, as it does every other player's chef (its dash puff and sound included). On the way back the guest gets the host's exact
  position first.
- **Controller** (`Pad.cs`): each bot chef gets a control scheme of virtual buttons and sticks, read by the
  game's own player controls exactly as a pad would be; the bot never moves a chef any other way. A release
  of Use the game sees would throw what the chef holds, so the bot claims that release, except when it means
  to throw: then it holds Use to aim, turns with the stick and lets go unclaimed.
- **Map** (`Nav.cs`): a walking grid at a third of a tile, probed with physics: floor, counters and walls,
  drops, slippery floor, fire, belts, and floors at each height a chef starts on, joined by stairs and ramps
  (a platform up to 1.3 m higher, up steps, counts as the floor below it).
  A few cells are probed again every frame, so moving floors and doors stay right, and every belt's and
  wind's push is read again every frame. Routes are Dijkstra searches with extra cost around chefs (wide around
  players) and near drops (more beside fast belts and strong wind). The ways between stations are measured on the same
  grid and kept, one station's again at each think.
- **What moves on its own** (`Moves.cs`): wind volumes, and floors and stations that the level's own timed
  animations move, with when each moves next, read from the game's timers.
- **Floors that carry chefs** (`Pieces.cs`): each such floor's own cells, kept in its own frame and placed
  where it is every frame, and the links between floors where they meet, rebuilt ten times a second from how
  fast they move against each other and how long the cells beside the seam stay open.
- **Steered platforms** (`Helm.cs`): the terminals and the platforms they drive, the places each platform
  can stop against another floor and which floors each place joins, when and where to drive it (and which
  carries go through its counters), and the bot at the controls, which steers with its own stick.
- **Kitchen** (`Kitchen.cs`): stations, items, tickets, fires and chefs, read from the host's game objects
  several times a second. Recipes are compared with the game's own recipe trees, and whether a plate takes
  an item is asked of the game itself.
- **Planner** (`Brain.cs`): turns the tickets into jobs (carry, chop, wash, spray, catch, steer, press),
  scores each bot against each job (worth minus walking time, plus sticking with the job it has) and hands
  them out.
- **Bot** (`Bot.cs`): walks a job's route, turns to the station, and presses only when the chef's own scan
  picks that station and the game says the press will work; it then checks that something happened, and
  tries from another spot or leaves the job for a few seconds when nothing did.
- **Throws** (`Toss.cs`): prices a carry that ends in a throw, predicts the flight with the game's own throw
  numbers and catch tests, aims, checks again and lets go; items in the air count as supply for the planner.
  Across a gap a bot over there may wait to catch it (paired with the thrower when jobs are handed out), or
  the item goes on foot to a counter both sides reach.
- **Rafts** (`Rafts.cs`): a throw's target on a moving floor (its velocity, the lead, the waits), and which
  plates can serve a ticket where floors stay apart: a plate is never thrown, so one no bot walks to the pass,
  or to a pot the dish cooks in, is left alone, and a ticket no plate can serve is not started.
- **Portals** (`Portals.cs`): each open teleporter is a ride on the map, from the cells in front of its mouth to
  the cell its exit leaves a chef on, read again several times a second; an exit that moves is watched for
  where and how long it rests, and a closed ring in front of each mouth keeps other routes out of it.
- **Schedule** (`Schedule.cs`): the order tickets are planned in, the next carry for a pot about to be done,
  and the free bots' jobs chosen all together (most bots busy, then the highest total).
- **Work ahead** (`Ahead.cs`): parts for a dish whose pot or bowl isn't free yet, and for the likeliest next
  orders by the game's own pick, planned below every real ticket's work.
- **Bases** (`Bases.cs`): a base (pizza) is chopped, filled on a counter and only then baked.
- **Belts** (`Belts.cs`): where and when each item on a belt will be, the first cell on its way a bot gets to
  in time, and the buttons that turn a belt a needed part comes on.
- **Sauces** (`Condiments.cs`): sauce and drink dispensers as stations of their own, what each one cycles through,
  the button that turns it (followed through the game's trigger chain), and the dip as the plate's last step.
- **Cannons** (`Cannons.cs`): each think a cannon with a free gunner becomes a ride from the cells beside it
  to where its aim lands, priced at the climb in, the wait for the button, the flight and the landing (and the
  ride ahead while another bot has the cannon). A bot in a cannon is the planner's cue for a Fire job: another
  bot presses the button once the game lights it.
- **Belt rides** (`Ferry.cs`): carries no bot can walk or throw go by belt, with the button that turns the belt
  pressed first when that is quicker; plates on the far side or riding a belt go to the pass side.
- **Floors** (`Floors.cs`): lily pads (their cells, and when a chef last stood on each) and steering on ice
  (the speed it can still stop from, held by pulsing the stick).
- **Combo** (`Combo.cs`): how long a finished dish has waited for a leftmost ticket that has none, and how long
  that ticket has had no job a bot can do.

## Build

`build.cmd` builds it and copies it into the game (game closed). Release.ps1 collects it through
`OC2_BUILD_OUT`. On the Mac, `build.sh [out.dll]` only builds.

## Test

`probe/run.sh [limitSeconds]` (Mac, Steam running) lets the bots play a kitchen in a private copy of the
game, `.tools/oc2-probe-game`, made anew each run: without a window or sound, at the priority of a backup,
under its own name. The installed game, its saves and settings are only read. A test driver starts the
kitchen (`SCENE`, default `s_sushi_1_1`; `SECONDS`) with `BOTS` bots and logs every chef's job, the score and
the deliveries every five seconds; the log and `trace.tsv` go to `.tools/chefbots-work/probe-out/`. It loads
the kitchen twice (a level of OC2DIYLevel once: its loader sets the session up itself): the second load goes
through the game session, as a story or arcade start does, so the round plays the variant for the whole team
(an error is logged if not). `SHOTS=1` draws the game and takes screenshots.

To measure the bots: `HUMAN=bot` hands the probe's own chef to a bot too, `ORDERS=<number>` deals the same
orders in every run with that number, `ONLY=<dish,dish>` deals just those (not where the menu changes during
the round), `ROUND=<seconds>` sets the round's length and `SET=<folder>` plays one of our level sets.
`probe/report.py [before.tsv] after.tsv` says what the trace shows, two runs side by side: the score, the
dishes that did not go out, where the chefs' time went, dashes and throws (and what became of them), and how
long each kind of job took against its estimate. The bots were tuned on Floating Market this way:
`SET=<its folder> SCENE=s_floatingmarket_1 BOTS=3 HUMAN=bot ORDERS=1 ROUND=600 SECONDS=630 probe/run.sh 9000`.

`probe/sim/run.sh` tries the planner without the game, in about a minute: its own files in an offline kitchen
with the map and dishes of one of our levels (`LEVEL`). It has one bot make each dish alone, ends in an error
when one can't be made, and plays rounds with one to four bots on the same orders each time, for the scores
before and after a change.

`FIRE=60` sets a counter alight 60 seconds in and logs how long the bots take to put it out. `MAP=2,90` logs
the bots' walking grid at those seconds, and `RAYS=x1,z1,x2,z2` every surface straight down along that line.
A chef that falls off the kitchen logs where it went in its last two seconds; walkways that turn round, and
each fire with what it started on, are logged too. `CHEFBOTS_TRACE=1` (always set by the probe) logs every
job a bot takes and, every five seconds, why parts get no job. The result line also gives how much the bots
turn and weave per metre walked. `AWAY=1` has a bot play for the probe's player: chosen on the spot screen,
taken back with a key, handed over again from the pause menu.

`probe/run.ps1 [limitSeconds]` does the same on Windows (Steam running; the game is found through Steam's
library folders, or `GAME_DIR`), but in a copy of the game of its own: `.tools\oc2-probe-game` in the main
checkout (`-2` and `-3` when runs overlap), refreshed from the installed game each run and started on a
hidden desktop, muted, in a small window, under its own name so its saves and settings are its own. The
installed game, its saves and settings are only read, so you can play while a probe runs (start the game from
its folder then: Steam counts it as running). The log and `trace.tsv` go to
`.tools\chefbots-work\probe-out\`; `SET=` works on the Mac only. With `-Set <level set> [-Steps <file>]` it
tries one of our CustomLevels sets in that copy instead of the bots.

`SCENE` also takes a community level's scene (with OC2DIYLevel installed); `LIST=1` logs every kitchen and
community level there is.
