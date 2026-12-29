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
  A community level made for a set number of players (its round lasts a second for any other number) loads once more
  when everyone is ready, for the whole team with its bots; the screen then opens again with the same picks.
- **A bot plays for you**: when you are busy, open the pause menu in a level and press your **emote button** (its key
  or button is shown at the bottom right). Every player on the PC can, with their own button, whoever paused. Or, with
  SlotPicker 1.2.0 or later, press the emote button on the CHOOSE YOUR SPOT screen, move onto your own spot and
  confirm. A bot takes over your chef where it stands, with what it holds, and a **BOT** tag shows over it. **Press any
  key or button to play again**: that press only takes your chef back. The bot plays until the level ends: after a
  restart, or in the next level, you play again and the spot and skill screens wait for you. Alt, Cmd, the Windows key
  and Tab don't count, so you can switch to another window, and nor do presses while a menu is open. As a guest online
  you can do the same when both you and the host have Chef Bots 1.2.0 or later. Not in Versus.
- **Online**: to the game a bot is one of the host's players, so guests see it in the lobby and in the
  kitchen and don't need Chef Bots. It uses a place in the room: with three bots a room is full, so remove
  one to let a friend in. Joining someone else's game takes your bots out.
- **When they cook**: co-op kitchens (story levels, Arcade co-op). In Versus and
  story scenes without orders a bot's chef stands still. In the online Arcade lobby a bot picks Random as
  its theme as soon as anyone picks.
- **Rules**: a bot is a player, so a kitchen with bots plays by the game's own rules for that many chefs:
  the level's variant for that many players (order pace, star scores) and team chopping speed (a player
  alone with the game's two chefs chops each slice five times; with bots, or with one chef, it is once).
- **Chefs**: each bot gets a chef look nobody else wears. Bots run, dash, pick up and put down at the same
  speed as players, through the game's own controls; they never teleport themselves or make items appear.
- **Cooking**: the oldest ticket first, then the next; one not yet started that can no longer be made before it
  runs out (or the round ends) waits behind the others. With three bots or more, what cooks longest goes on the heat sooner
  than its place in the row says, or the dishes behind it would wait for it. For every part a dish still needs, a bot takes the
  most advanced source there is: a finished part, a pot already cooking it, a raw item to chop, or a crate.
  Every dish gets one place, the pot (or board) with the shortest ways to all it needs (the pass, for a dish of one part
  that isn't cooked), and takes the crates, boards,
  pots and plates nearest to there, by the way a chef walks. Pots, pans, baskets and bowls stay where they are: once all
  a dish still needs is in them, a bot takes a clean plate round, gets to each about when it is done, takes the food (the
  pot stays on its heat, free for the next dish) and goes straight on to the pass. The pot goes to the plate and back
  only where that can't work: no bot walks to both, the pot would take in what is already on the plate, or the dish
  bakes in its bowl or on its base. A plate for chopped or raw parts waits on a counter by that place (on a board when
  no counter is free and another board is), or a clean stack
  is plated on where it stands when no free counter is nearer; pots go on a free hob of their
  kind, or on another the level lets them cook on (a griddle pan on a hob), bowls on a free mixer, chopped food on a free
  board. An empty pot no bot can get to is used only when there is no other. A pizza base is chopped from dough, topped on a counter and
  only then baked whole; a burrito's tortilla goes on its plate and is filled there. Cream from a
  spray can goes on where the mug stands, sprayed from a side where the jet gets no other mug. Where the kitchen has trays, a
  burger with a side or a drink is put together on one, and anything else on whichever the game lets it lie on; a pot,
  bowl or blender a level made smaller gets only dishes it has room for. The nearest free bot sets off for a pot or mixer so it gets there
  about when it is done, and takes it on the moment it is; until then it keeps working. Bots with nothing more to do for the tickets work ahead: while every pot or
  bowl is busy they chop and fetch the next dish's ingredients to a counter by the mixer or hob, and while the
  board has room for more tickets they make the ingredients of the likeliest next orders (by the game's own
  odds) and set them down by the pass. That work never comes before a real ticket's, nothing is plated or served
  before its order is up, and a few counters (in a kitchen in two parts: on the pass's side) and an empty pot of each
  kind stay free.
- **Serving**: the leftmost ticket goes out first, so the tip combo keeps growing. A dish for a later ticket
  waits on the counter unless the combo is worth nothing yet, its own ticket or the leftmost one is about to
  run out, or the round is. It also goes after 20 seconds when the bots have had nothing they can do for the
  leftmost ticket for 20 seconds (they can't make it): that ticket would otherwise hold every other dish until it
  runs out. A leftmost dish that is still being made, however slowly, is waited for, unless a bot has had a dish in its
  hands for 4 seconds with nowhere to put it down. A plate begun for one ticket stays with it, even when what lies on it
  so far is already the whole dish of a ticket further right (a plain hot dog that still gets its mustard): that one
  goes out later anyway, and the first would start over. A pot with something in it stays with its ticket too.
- **Clearing up**: pots and pans come off the heat (bowls off the mixer) at the last moment the nearest bot can
  still get there before they burn (over-mix), also when the plate on its way to them would come too late, and an empty
  pot goes back to a burner; food isn't put on to cook when no plate can come for it;
  burnt food goes in the bin, and so does what no ticket has a use for when one waits for that kind of pot;
  dirty plates go to a sink for their kind and get washed, sooner when clean plates run low or a dish waits for one (where
  no sink takes them, as with glasses, a bot washes them with the water gun where they come back); a bot
  with nothing left to do with what it holds puts it down (with every counter taken or meant for something, on
  the empty counter or board that matters least), or bins it when no dish on the menu uses it. A bot that has stood for
  3 seconds with something it can put nowhere, while work waits that it could do with free hands, lays it on the floor. Food or a plate that
  lies where no bot can get to it (under a hob, on a counter nobody walks to) is left there and made or fetched anew. A part that
  waits for its plate or pot is moved off its board for the next chop, right away when that chop has no other
  free board. When food lies on every counter by the pass and no bot has had anything it can do for 3 seconds, food no
  order asks for goes in the bin, or else the part needed last, so that a plate finds a place.
- **Fire**: a bot puts down what it holds, takes the extinguisher or water gun and sprays until the fire is out; when it burns
  on the other side of a wall or gap, the extinguisher is passed over a counter both sides reach (and so is the water gun,
  when the dirty plates lie over there). Fires a
  level lights that burn out on their own are walked around, not fought (what they spread to is). A pot or
  bowl that got its food while its stove or mixer burned is lifted and set back: the game leaves that one off till then.
- **Campfires and barbecues** burn down and then cook slowly. When the heat won't last until the pot on one is done,
  a bot fetches the bellows and pumps until it does. Where there are none but a crate of firewood or coal, a bot puts
  some on the fire (a log chopped first) before it burns low. A furnace that heats the ovens from across the kitchen gets a
  bucket of coal in the same way.
- **The big pot** (a hotpot on a burner in the floor): bots bring the food to it, or throw it in over water, and take the whole
  dish out with one plate; it cooks only while its burner is lit. It can't be lifted off the heat: when its food is about to burn, its next part, which
  sets the cooking back, comes before other work; a burnt one is emptied with the spoon, into the bin. Where the flames
  change places, a bot takes one that can be pushed by its handle and moves it to a lit burner.
- **Kitchens in halls**: where walls split a kitchen into halls with a pass each, and no station can be reached from
  two of them (the community level ChongLou has three), a dish is made from start to finish in one hall that has all
  it needs, by the bots there. When none has, it is made in a hall that can cook it, and the bots elsewhere chop the
  food it lacks and throw it over. Each hall's own extinguisher puts out its fires. A dish that only a hall without
  bots can make alone is left to the players there. When no hall can cook a whole dish and belts join them, its plate
  rides over to the pot with the rest, and the pots stay by their stoves; a baked pizza rides to its plate. A pot that
  did ride over comes back once it is empty. A hall that has run out of clean plates gets one over the belt for each of
  the first two orders in line.
- **Around you**: a dish, pot or ingredient in your hands is your work, and a board or sink you are using is
  yours, so bots don't take them or make the same thing twice: for a part-made dish you carry they make the
  missing parts and add them once you put it down. Bots don't take from a station you are working at, plan
  without one you block from every side, walk around you with a wide berth, and step away when you come close
  while they have nothing to do. They share out the work among themselves: each item and station is promised
  to one bot at a time, and an idle bot steps off a spot another needs and off the way of one at work. Where two chefs meet in
  a gap too narrow for both, a bot backs out of a player's way, and of two bots the one with nothing to do lets the other
  through, else the one that is out of the way sooner; between two floors they settle that before either steps over. A bot
  doesn't run into a chef who has water or a drop right behind him. Where a bot
  got stuck, it goes round for the next 8 seconds.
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
  utensils or chefs, even with a mod that makes them throwable; nothing is thrown on windy levels, or onto the floor
  within 3 m of a belt that runs into a pass (the belt would serve it).
- **Catching and hand-offs**: across a gap, a bot with empty hands on the far side can catch instead: it
  stands where the throw comes by and turns to the thrower, and the game catches the item for it (a chef with
  empty hands catches what flies at its face). The thrower lets go only once the catcher stands on its spot
  facing it, also on a raft that is moving. Where a counter can be reached from both sides, a bot carries anything there instead, a plate or pot
  included, and a bot on the other side takes it on. That counter is kept free from the moment the job is given out (a
  bot still on its way there with a less urgent job, its hands empty, gives way), and
  when something lies on every counter that could serve, a bot clears one, onto a board if no other counter is free.
- **Teleporters**: bots walk into one when it is the shorter way or the only one (a floor only portals
  reach, stairs that are gone), carrying what they hold, and keep out of portal mouths otherwise. Portals
  that turn during a level are read again several times a second, and at an exit that moves a bot waits by
  the portal until the exit stops where it is going. Of the bots that wait there, the one with the most urgent job
  goes first.
- **Wind**: a wind's push (the minecart gusts in mine 5-3) is read every frame like a walkway's. Bots lean
  against it, never stand still in it, keep further from edges while a strong one blows, and work from a
  station's calm side when it has one.
- **Floors on a timer**: floors and stations that the level's own timed animation moves (the stairs in
  wizard 3-4) are known, with the time of their next move read from the game's timers. Bots don't start
  across one that moves before they are over, don't wait or idle on one, step off one in time with what they
  hold, and leave a station on one alone when it moves before the work is done.
- **Kitchens that change their layout** (turning tables, rows of counters that slide, lorries, rafts that go under at the
  end of their way, islands that turn, kitchens that lift away while others come, levels that change over after a set time): where the level's own
  animations take each counter, crate, stove and floor is known up to 18 seconds ahead. Bots go to where a station will be and use it as it comes by, wait
  at the edge for a floor that is about to touch theirs, have no job cut short by a move, and get off a floor
  that sinks, lifts away or leaves. What no chef can walk to its place rides there on a counter that moves from one side
  to the other, a chef with nothing to do gets aboard the floor that goes to where work waits, and a part that has gone
  off with its floor is made anew on this side when that is quicker. Nothing goes on a hob, a mixer or a blender nobody
  gets to when the food is done; one chef stays with what cooks on a floor that leaves, and one goes along on a floor that
  leaves with work on it. Where rows of counters are about to cut a kitchen into rooms, a chef goes into the room that would be left
  with work and nobody to do it. Finished dishes that wait their turn go on counters that stay. What has gone for good is left
  out of the plan, and chefs are off a floor before it takes them along. They step down from a floor to a lower one, ride the
  lifts between two storeys (on to none that goes under before they are off it), let
  rocks, cars and carts pass (also while they wash or chop), and cross drifting floes like any floor that carries them.
- **Buttons and levers that move the kitchen** (bridges, gates, lifts, rooms, rows of counters): when something the dishes need is out of everybody's
  reach, a bot tries each such button once and learns how the kitchen lies then. A button is taken to do to whatever lies there next
  what it did before, so rooms that turn in a ring are known after a few presses. Right after a first try everybody stands still
  for a moment, and nobody steps on to a bridge a press has set moving. From then on one is pressed when work
  waits that can only be done as the kitchen lies after it, and is worth more than what the move cuts off. The one who
  presses gives chefs it would shut in a moment to step out. Food on the
  heat that nobody would get to holds a press back, and food about to burn over there brings it on. Clean plates cross to
  the stoves' side, and what no one layout lets a bot carry goes over a belt or a counter both sides have in reach in turn.
- **Floors that carry chefs**: rafts, balloon baskets and lorries that the level's clock moves (with their
  stations on board) get a walking grid of their own that moves with them, so bots walk, stand and work on
  them while they move. Bots step on or off one only where its floor meets the kitchen's (or another one's)
  and keeps meeting until they are across, wait at the edge when it has just moved off, and never dash over
  that edge. Work on the far side of a gap waits until the floors meet again. Until they first meet, a plate
  stays on its own side, used only for a dish it can take to the pass from there. Once every floor has made a
  whole move without meeting another, a dish no plate can take to the pass is not started. Where two drift past each other
  (rapids 4-2), belts and counters at their edges hand things over in the moments they meet.
- **Platforms players steer** (the terminals from story 5-1 on): when work waits on the far side of a gap (a
  crate, a cooker or the pass that no bot reaches where the platform is now), a bot with empty hands walks to
  the terminal, drives the platform to where that work can be done, and lets go of the controls. It doesn't
  move the platform away from a job a bot is on that is worth about as much, or while a chef is stepping over
  its edge. A carry from one side to the other goes through a free counter on the platform: one bot puts it
  down there, and another takes it on once the platform has moved. Where a platform meets no shore, it stops beside a station
  so that chefs use it over the edge, and when the whole team sails on it, plates come aboard first. Food about to burn on a stove
  ashore goes before a dish, and a fire there is put out from the deck. With the terminal ashore, a bot takes others across to
  the work, or things go from hand to hand over counters both have in reach (story 5-5). Bots also steer blocks of crates
  nobody stands on to where they are needed (6-4), an island whose belts join two shores, and floors that slide under
  counters that stay, and call everybody off what is about to go under. Two rafts that each carry one part of the kitchen and their own
  controls are brought side by side now and then, and things go across where they touch.
- **Belts and buttons**: food riding a belt is a source like a crate. A bot works out where each item will be
  and when, waits at the first cell down the belt it can reach in time and takes the item as it arrives; a part
  taken off a belt before its plate or pot can have it goes on a counter. When a part the tickets need only
  comes along a belt a button turns, a bot presses the button, and stops pressing one that sent nothing it could reach.
  Where walls split the kitchen (story 4-5), a belt carries things across: a bot puts the item on a belt cell whose
  ride passes a bot on the other side, which takes it off. A belt that goes the wrong way, or only the long way
  round, is turned with its button first, once nothing rides it. Plates go over to the pass side before a dish is
  made on them, and a plate riding a belt is caught onto a counter by the pass, or filled at the belt's end when no
  counter is free. A full bowl or pizza goes on the belt that runs into an oven, and a finished dish on the one that runs
  into a pass no bot can walk to. Where each chef has a room of its own and one belt goes by all of them to the only pass,
  the plate goes down the row and gets in each room what is made there; the last bot turns the belt to the pass. A belt held up (its end full, or a
  turntable mid-turn) is counted on: an item waits where it is held.
- **Sauce and drink dispensers** (ketchup and mustard for hot dogs, sodas for glasses): once everything else is
  on a plate or glass, a bot takes it to the dispenser for each sauce or drink the order wants. When the dispenser
  gives another one, a bot presses the button that turns it, unless a plate or glass is already on its way to a
  dispenser that button turns.
- **Guillotines**: where a kitchen chops with them (the castle kitchens), bots lay raw food under the blades and press their button.
- **Backpacks**: a bot puts a backpack with food on and goes on with its work; the others take what it holds from its back, and
  a wearer stops and turns its back to whoever comes for it, you included.
- **Cannons**: a bot climbs into a cannon when the flight is the shorter way or the only one, keeping what it
  holds, and another bot presses the cannon's button once it lights (putting down what it holds first). A
  cannon counts as a way only while another bot can walk to its button, so a single bot never rides. A bot
  that finds another bot in the cannon waits beside it for its turn. Where islands drift by under the landing, the
  button is pressed when one will lie there. The job a bot rides for stays its own till
  it is done, so no two ride for the same plates. A bot nobody fires within 12 seconds
  climbs out and tries another way. Bots fire cannons only for each other: not for you sitting in one, and
  they never wait for you to fire them.
- **Lily pads and ice**: a lily pad goes under 1.75 seconds after a chef or a thrown item touches it, and is back up
  5.3 seconds after. Bots cross a row of pads only when none of them will be down as they get there and no chef comes the
  other way; till then they wait on firm floor, one behind the other, and make way for whoever comes off the pads. Of two
  bots that want to cross towards each other the one with the more urgent job goes first, and one with a lesser job lets
  it go first when both wait for the same pads. They step off a pad that goes down under them,
  over the pads that still hold. The wait counts in what a job costs, and a counter that is reached only from a pad is
  used only when no other is free.
  On ice they slow down in time for where they are going, brake when they wait, and dash only with room to slide on.

Not in this version:
- Floors: three or more steered rafts that would have to lie side by side to hand things over, and wind on floors that carry chefs.
  Rafts that never meet, and have no belt or
  counter to hand things over, get only the dishes their own plates can take to the pass: plates, pots and baskets are never thrown. Where floors come
  and go (stairs that vanish), a bot stops at an edge that opens ahead of it and leaves work on the far side
  until the way is back (a pot on the heat or a bowl on a mixer still comes off). What a random pick or a counter of
  presses sets moving is seen only as it moves.
- Buttons: puzzles (several buttons in the right order, a sum to press, a rhythm), pressure plates and the buttons of the
  DLC machines (other than the sauce and drink dispensers') aren't worked.
- DLC and community kitchens: bots don't use woks on carts, or a dispenser that moves (summer 1-5's float).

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
- **ChefSkills** shows no card for bots on its skill screen (from the release that comes with Chef Bots; older ones
  wait for a bot's card).
- **SlotPicker** shows a bot's spot with its name, ready from the start: a bot doesn't pick, but a player
  can trade spots with it (SlotPicker 1.1.4 and later; older ones wait for the bot to confirm). Its screen also has
  **ADD BOT**, which calls `Team.AddLevelBot` by name with a chef SlotPicker kept (`Team.LevelSeats` says whether to show it).
- Bots ask the game itself whether a pick-up or a placing works, so mods that change those rules apply to bots
  too: with PlatePartialPlating they plate in any order, as players can. Its rule and the one of the community levels' own
  library together turn down every sauce on a salad (star_9, tutu_28), for players and bots alike.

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
  (a platform up to 1.3 m higher, up steps, counts as the floor below it). It reaches 40 tiles from the chefs, for the
  community kitchens that lie in pieces.
  A few cells are probed again every frame, so moving floors and doors stay right, and every belt's and
  wind's push is read again every frame. Routes are Dijkstra searches with extra cost around chefs (wide around
  players) and near drops (more beside fast belts and strong wind). The ways between stations are measured on the same
  grid and kept, one station's again at each think.
- **What moves on its own** (`Moves.cs`): wind volumes, floors and stations that the level's own timed
  animations move, with when each moves next, read from the game's timers, and rocks, cars and carts that travel.
- **Looking ahead** (`Reels.cs`): bare copies of what the level's animations move (no pictures, colliders or scripts), played
  by the level's own animator controllers, timers and trigger queues 18 seconds ahead of the kitchen, at 20 steps a second (every
  fifth is kept) and at most 2 ms a frame. That gives each station the places it will be at and until when, and each pair of floors
  the moments they meet. When the kitchen does something else (a player's press), the copies start again from what is seen.
- **Layouts** (`Shift.cs`): for the buttons that move parts of a kitchen, how it lies while everything rests, which places a
  chef can walk between then, and which button turned one layout into which other; and the rooms that sliding counters are about to
  cut it into.
- **Riding along** (`Along.cs`): which stations one chef ever has in reach together; a carry nobody can walk goes over a counter
  that has been beside its goal, and an idle bot boards the floor that has been where the best work is.
- **Floors that carry chefs** (`Pieces.cs`): each such floor's own cells, kept in its own frame and placed
  where it is every frame, and the links between floors where they meet, rebuilt ten times a second from how
  fast they move against each other and how long the cells beside the seam stay open.
- **Steered platforms** (`Helm.cs`): the terminals and the platforms they drive, the places each platform
  can stop against another floor and which floors each place joins, when and where to drive it (and which
  carries go through its counters), and the bot at the controls, which steers with its own stick. A big pot is pushed by
  its handle the same way. `Passage.cs` is for terminals ashore: who can use which station with the platform at each place, relays
  over counters ashore, and rides for the others. `Blocks.cs` steers what nobody stands on, and `Slides.cs` a frame of floor that
  goes under counters that stay.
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
  and the free bots' jobs chosen all together (most bots busy, then the highest total); the bot that has to catch a throw
  counts as busy with it.
- **Work ahead** (`Ahead.cs`): parts for a dish whose pot or bowl isn't free yet, and for the likeliest next
  orders by the game's own pick, planned below every real ticket's work.
- **Halls** (`Halls.cs`): the parts that walls keep apart, each with its own pass; none where two of them reach the
  same station, since things can change hands there. A ticket gets the hall that can cook it and lacks the fewest of its
  ingredients, then the one with the fewest tickets for each bot there. Only an ingredient the hall has no crate for
  comes from another one, chopped where its crate is.
- **Fires that burn down** (`Heat.cs`): when a campfire or barbecue gets the bellows, or wood, and a furnace its coal. Cooking
  times are read at the speed the fire has now.
- **Bases** (`Bases.cs`): a base (pizza) is chopped, filled on a counter and only then baked.
- **Belts** (`Belts.cs`): where and when each item on a belt will be, the first cell on its way a bot gets to
  in time, and the buttons that turn a belt a needed part comes on (followed through the game's trigger chain, and the
  relay community levels put into it).
- **Sauces** (`Condiments.cs`): sauce and drink dispensers as stations of their own, what each one cycles through,
  the button that turns it (followed through the game's trigger chain), and the dip as the plate's last step.
- **Cannons** (`Cannons.cs`): each think a cannon with a free gunner becomes a ride from the cells beside it
  to where its aim lands, priced at the climb in, the wait for the button, the flight and the landing (and the
  ride ahead while another bot has the cannon). A bot in a cannon is the planner's cue for a Fire job: another
  bot presses the button once the game lights it.
- **Belt rides** (`Ferry.cs`): carries no bot can walk or throw go by belt, with the button that turns the belt
  pressed first when that is quicker; plates on the far side or riding a belt go to the pass side.
- **Floors** (`Floors.cs`): lily pads (their cells, when each was touched, read from its animator, whether the way
  over them is open, and how long the wait is; `Nav.Fill` adds it to the route) and steering on ice
  (the speed it can still stop from, held by pulsing the stick).
- **Combo** (`Combo.cs`): how long a finished dish has waited for the leftmost one to go out, and how long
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
with the map and dishes of one of our levels (`LEVEL`). It has one bot make each dish alone (and one of each zone
in the same kitchen with a wall through it: halls), ends in an error
when one can't be made, and plays rounds with one to four bots on the same orders each time, for the scores
before and after a change. Try a change to the planner on a large kitchen and on a small one (`LEVEL=sushi
SECONDS=150`, story 1-1): what helps in Floating Market can cost dishes there.

`FIRE=60` sets a counter alight 60 seconds in and logs how long the bots take to put it out. `MAP=2,90` logs
the bots' walking grid at those seconds, and `RAYS=x1,z1,x2,z2` every surface straight down along that line.
A chef that falls off the kitchen logs where it went in its last two seconds; walkways that turn round, and
each fire with what it started on, are logged too. `CHEFBOTS_TRACE=1` (always set by the probe) logs every
job a bot takes and, every five seconds, why parts get no job. The result line also gives how much the bots
turn and weave per metre walked. `AWAY=1` has a bot play for the probe's player: chosen on the spot screen,
taken back with a key. `LOCALS=split` or `LOCALS=pads` (with `BOTS=0`) plays two people on this PC, on one keyboard or on
a keyboard and a pretend gamepad, through the spot screen, the pause menu and a restart, and logs each check as
`PROBE ok` or `PROBE WRONG`.

`probe/run.ps1 [limitSeconds]` does the same on Windows (Steam running; the game is found through Steam's
library folders, or `GAME_DIR`), but in a copy of the game of its own: `.tools\oc2-probe-game` in the main
checkout (`-2` and `-3` when runs overlap), refreshed from the installed game each run and started on a
hidden desktop, muted, in a small window, under its own name so its saves and settings are its own. The
installed game, its saves and settings are only read, so you can play while a probe runs (start the game from
its folder then: Steam counts it as running). The log and `trace.tsv` go to
`.tools\chefbots-work\probe-out\`; `SET=` works on the Mac only. With `-Set <level set> [-Steps <file>]` it
tries one of our CustomLevels sets in that copy instead of the bots.

With `LEVELBOTS=2` (a bot as from SlotPicker's spot screen), `SCREENBOTS=<n>` adds that many in a community level:
`SCENE=s_patrick_3 LEVELBOTS=2 SCREENBOTS=3` checks a level only four can play.

`SCENE` also takes a community level's scene (with OC2DIYLevel installed); `LIST=1` logs every kitchen and
community level there is.
