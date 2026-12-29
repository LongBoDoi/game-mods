# Layout

The rules here come from a close study of 14 big levels. Check them against what `study_levels.py` prints for all the levels installed now (pack-levels.md).

Full study with maps of 14 levels of the pack: `.tools/level-work/feast/layouts.md` (only on some computers, see SKILL.md). "Step" = one tile walked.

## Hard limits

- 1 tile = 1.2 m. Keep every station within 20 tiles of the origin, or no chef can use it. Centre the kitchen on the origin.
- Every station has a reachable floor tile beside it. Passes and sinks take 2 tiles (capital letter, then small letter to the east or south).
- Exactly one start for each of the chefs 1-4. A solo player switches between 1 and 2: put them in opposite halves.
- The ring of stations is the wall. A gap in it is an open edge.
- Each pass must be linked to a return for plates **and** one for glasses, or the dishes never come back. `build_market.py` links the nearest by itself.
- A pass in the middle of the room must be the one with an open back (`N`), usable from both sides.

## Letters

`.` floor, `1-4` chefs, `C` counter, `K` corner, `B` board, `H` pot, `P` pan, `G` steamer, `F` fryer, `M` mixer, `O` oven, `Xx` pass, `R` plate return, `Q` clean plates, `T` bin, `E` extinguisher. Crates are any free letters or the digits 5-9 and 0, named in `#!crates a=Flour ...` lines. That makes 31 beside all the station letters (`v` is a belt, in the check of `build_market.py` too); a 32nd food takes a sign such as `*`.
- Only `build_market.py`: `L` blender, `Y` skewer on a barbecue, `Z` counter with the bellows for the barbecues (needed with `Y`, 1-3 steps from them), `Nn` pass from both sides, `r` glass return, `q` clean glasses, space = outside a cut-off corner, or a pond or a square for guests if stations close it in (`hills.ponds()`; what is thrown in sinks). The letters below can't name a crate there either (the check stops at `S` and `s`). `build_deepsea.py` adds `J` griddle pan on a hob and `D` roasting tray in an oven.
- Only `build_level.py`: `Ss` sink, `@ & % $` teleporter pairs, `> < ^ v` belts, space = void.

## Floor plans so far

A new level looks and plays unlike these (rule 12). Compare the three columns and look at the plans side by side; a count of equal tiles tells nothing (73 % with Floating Market for the plan the user turned down, 75 % for the one that replaced it).

| Level | What stands free | Middle | Passes |
|---|---|---|---|
| Floating Market | four blocks of two rows, west to east | open, with a short row in each half | in the middle of the four walls |
| Highland Market | two rings of stations round ponds of 4 x 7 tiles, north to south | an open lane 5 wide; aisles 3 wide at the sides, 2 north and south | in the four corners |
| Train Street Market | one ring of 11 x 9 tiles and a row one tile thick on each side of it, north to south | closed: the ring's 9 x 7 tiles are the guests' square; aisles 3 wide round the ring's sides, 2 elsewhere | in the west, east and south side of the ring, in to the guests |
| Turtleback Reef (27 x 15, the wall is an oval) | six plates of 8 to 12 stations, laid round a seventh like the plates of a turtle's shell | closed: that seventh plate, 8 stations and no hole; aisles 2 wide or more on every side of every plate, 1.4 from corner to corner (1.7 m, two chefs just pass) | two on the slanting walls north-west and north-east, two in the south wall |
| Lantern Trench (27 x 15, the wall is a rectangle) | two crosses of slanting arms, the outer arms two stations thick, the inner ones one | open: a diamond between the crosses, where the chefs start; an open field on every side of each cross | four, at the outer ends of the north and south wall |
| Lantern Festival (27 x 15, corners cut off) | one long table in each half, bent round a stage of 11 x 6 tiles that is let into the north wall like the stage of a theatre | open: an aisle 3 wide along the front of the stage and from there to the south wall; 2 wide at the stage's sides, behind the tables and along the south wall | two at the back of the stage's sides, two on the slanting walls south-west and south-east, with the plates coming back on their side towards the middle |

## What makes a kitchen good

- Proven size: 25 x 15 tiles with 190-230 floor tiles for four players. 25 x 13 suits one or two.
- **Aisles 2 tiles wide**, no choke tiles, every island can be walked round. `build_market.py --check` refuses a step where two chefs can't pass, also between two corners; the first plan of Turtleback Reef had four such places.
- **Every area as near to a pass as the others.** Turtleback Reef first had its passes in the north and south wall: 18 to 29 steps a dish in six areas, 38 and 40 in the two at the far ends. Two passes moved to the slanting walls made it 21 to 30 everywhere, with the same score for the bots. Count the plate returns as well as the piles: plates come back clean, and a pile is empty after nine dishes.
- What shortens walks most, in this order: a pass every 27-60 floor tiles (so 4-5 passes, in the walls or the corners; the user wants none in the middle), cookers 2-3 steps from a pass, common foods (egg, flour, onion) in several places, boards inside the crate runs.
- Cookers far in the corners cost about half again as much walking. Corners are for bins, extinguishers and rare foods, or for the passes with cookers near them.
- Equal stations stand in runs of 2-6. Mixers beside the ovens, and beside the pans, fryers or steamers for batter, **one for each of them** (rule 8); blenders beside the fruit and glasses.
- Stations per 10 % of the dishes that need them: pots 2.4, pans 2.5, steamers 2.8, fryers 2.9, ovens 3.1, blenders 2.4, boards 1.7 (the pack's; its 1.9 mixers are too few for the user: count one for each cooker of mixed food). Below that is possible if the dish takes little time, but expect a queue.
- A menu grows by combining the same 25-45 foods, not by adding foods. 100 dishes from 27 foods needed 75 crates in Floating Market and 65 in Train Street Market, from 30 foods 60 in Highland Market.
- **A home for each dish, not a cage** (what the user wants, 29 December 2026): all its crates and cookers in one zone, so that whoever stands there has everything near. But a prawn from any crate goes into any pot: `build()` gives every utensil what any dish of the level needs for its step (`menu.takes(level, step)`). Before that a utensil took only the foods of its own zone's dishes, and players couldn't see why one of two equal pots refused what they brought. Zones are parts of **one open kitchen**, not rooms: the user turned down a plan of six bays with thick walls between them as "separate isolated areas". Floating Market keeps its ring, four islands and a short row in the middle of each half; its six zones are drawn in the layout's `#!zones` map and their dishes are in the module's `ZONES` (14-19 each).
- **The cookers of a zone stand in one unbroken row**, equal ones side by side (`OOOMMM`, `MMMMOOFF`, `HHH`; the row may turn a corner), the crates facing them across an aisle 2 wide: a wall stretch with the island row in front of it, the middle row between two island rows, or a row from north to south with the crates 3 tiles across (Highland Market's blenders and pots). The user wants no cooker standing alone. `build_market.py --check` refuses a cooker apart from its row or from its kind, a dish that lacks something in its own zone, and one whose crates and cookers are more than `FAR` = 6 steps apart; it prints the distances (3-5 steps on average). The user called 9-11 steps too far.
- **Sort the menu by what is cooked, not by theme**, so that a zone needs few kinds of cookers and crates: all dishes with a plain part from the pan on a plate share one zone, everything made of batter another, everything with lettuce one.
- **Mirror the halves** (the user's rules 8 to 11): draw one corner area and one middle area with fixed tiles for cookers, boards, bin, plates and extinguisher, and mirror them. Only the crates differ. The two areas that need mixers go in opposite halves, since they are the most work. `build_market.py --check` (`fair()`) refuses a station without its like on the mirrored tile, fewer than 2 cookers of a kind or more than 3 between the most and the fewest (mixers aside: `one_place()` wants as many as the zone has cookers of mixed food), and halves whose dishes, ingredients, mixing or cooking steps differ by more than 5 % of both together (or 4). Floating Market has 50/50, 150/136, 16/12 and 67/69, Highland Market 50/50, 134/145, 13/17 and 67/70, Train Street Market 50/50, 135/146, 21/25 and 74/75.
- **Boards near the crates of their own area.** The 6 steps count crates and cookers only, so an area can pass with its boards 12 steps from the potatoes; two more boards saved a quarter of the walking there. `--check` prints the farthest ("from a board"): 7 steps in Highland Market, 10 in Floating Market, 5 in Train Street Market. Count them in when comparing plans: two for Train Street Market took 21 and 26 steps a dish without the chopping, 26 and 41 with it, and four bots scored 14200 and 11600. Bins too: about 8 steps at most from every cooker, or burnt food blocks it for long. `--check` doesn't measure that; the farthest is 7 to 9 steps in our levels, 12 in Floating Market.
- An area on both sides of a row of cookers needs open floor at the ends of that row, or its two sides are too far apart: 3 cookers under an island of 8 tiles work, 4 did not.
- With the stations fixed, search the crates zone by zone: swap tiles, count for each dish the farthest two of its crates and cookers, add a large cost above 6 steps, and try each place for the boards. That takes half a minute. A dish that stays too far has to change its recipe.
- A zone needs 15-21 stations round its aisle (crates, cookers, boards).
- **Crates are never turned** (yaw 0): their picture stands upright for the player, and they give from every side.
- Mixers, ovens and blenders face the camera even where the chefs stand behind them (`build()` does it): from behind, an oven is a blank grey box. A chef can use them from every side. Ovens in a north-south column would hide each other's doors, so `build()` turns those to the middle of the kitchen; but from the side nobody sees whether one is in use. The game shuts an oven's door while it bakes (the food shows again when it is taken out), and opens it when the oven is free. So lay ovens and roasting trays side by side from west to east, with free floor south of them, in a front row or on the northern wall.
- **An oven (1.9 m) and a pass (2.5 m) hide what stands on the tile north of them.** At the left and right edge of the picture a pass's hood also leans outwards, over the tile on that side: in Lantern Festival it hid the plates that come back, until they stood on the side towards the middle. Put no cooker, mixer, board, crate or plate return there, at most a pile of clean plates. The first plan of Train Street Market hid a pot, a blender and a mixing bowl that way, which only a photo from the game showed: the previews draw every station 1 m high.
- **The round plus over an empty mixer, pot, steamer or roasting oven covers the tile north of it**, for as long as it is empty (fryers and pans show none). In the first plan of Lantern Festival it lay over the crates of milk, ice, mushrooms and sausages. Plates, glasses and an empty counter can stand there, or a crate that half of it tells apart, such as bananas.

Target: 5-6 steps from crate to pass per ingredient (the pack's levels have 5-10). `--check` prints distances. That is enough to place crates by hand. Where the notes exist, `.tools/level-work/plans/kit.py` does it: it searches the crates of a layout with a `#!zones` map in half a minute and draws the plan as the player sees it; the head of the file says how to run it. `BRIEF.md` beside it holds the rules it follows; `drafts/` holds plans that were tried.

## Numbers of the round

Taken from the pack's levels with 60-90 dishes:

| | 1 player | 2 | 3 | 4 |
|---|---|---|---|---|
| seconds between orders (only while fewer orders are open than `max_orders`) | 10 | 8 | 6 | 6 |
| plate return, seconds | 7 | 7 | 6 | 6 |

Order life 300 s, round 600 s, always 8 open orders, 9 plates on each of 4 piles (more on one is too tall to see past), 5 glasses: with 6 the middle of the pile is above the counter's box, and the game takes the counter for empty. `returnClean=1` means no washing up. An expired order costs 30 points and **stays**, so short order lives punish slow teams again and again. For a small menu of base-game dishes see the numbers in `build_level.py` (300 s rounds, 100-160 s order life).

## Stars

The rule: every star, the fourth too, asks for a bit less than ChefBots' bots score on their own, because people often can't play as fast; different for each number of players, ChefBots bots included. `menu.stars(bots, seconds, zones)` in `lvgen/dishes/menu.py` calculates them; `build_market.py` shows how to call it, and `--check` prints them.

    fourth star = offline bot score x 1.17 (REAL) x 0.9 (TOP)
    stars 1, 2, 3 = 0.65, 0.78, 0.9 (SHARE) of the fourth; all rounded to 50

Example, Floating Market with 4 players: 14760 x 1.17 x 0.9 = 15550, so 10100 / 12100 / 14000 / 15550.

- **Measure**: what ChefBots' bots score when nobody helps them, for 1, 2, 3 and 4 of them. Every number of players and every level is then equally hard, which a fixed time for each ingredient did not give: up to 1.3.0 the fourth star was 1.08 times the bots' score with 3 players in Floating Market and 1.44 times with 1 player in Highland Market (on its barbecues).
- **How**: the offline kitchen needs no build and no game: `LEVEL=<module> RUNS=24 Overcooked2/ChefBots/probe/sim/run.sh`. Its scores go into the level's module as `BOTS`. Measure again after every change of layout, menu or cookers. In the game the same bots score `REAL` = 1.17 times that (three runs, all with 4 bots: 1.17, 1.18 and 1.17; not measured with 1 to 3).
- **The fourth star** is `TOP` = 0.9 times what the bots score in the game, the others 0.65, 0.78 and 0.9 of it. So bots left alone normally get all four. 1.2 and 1.1 were too hard for the user (25 December 2026). For one level alone, set `EASE` in its module: 0.9 makes all its star scores 10 % lower, as the user wanted for Lantern Trench. It leaves one chef 5.0-5.6 s for each ingredient of a dish in Floating Market; the pack's fourth stars allow 5.8 / 6.6 / 6.7 s with 2 / 3 / 4 players in the middle and 3.9 / 4.8 / 5.2 in the hardest twentieth.
- **The board must never be empty**: `min_orders` = `max_orders` = 8, so a new order comes the moment one goes out. A pause between orders caps the score: 6 s in a 600 s round make at most 108 dishes, and the fourth star of four players needs about 150 in Floating Market.
- **The stations must allow it**: the function stops with "too few stations" if a step would be busy more than 80 % of the round in any zone. Add stations rather than lower the stars.
- **Bots**: added in the lobby they are players, and the level loads for all of them. A bot added on SlotPicker's spot screen joins after loading; `ChefBots/src/Stars.cs` then counts it in the results, but only if `timeBetweenOrders` is the same for all numbers of players and they share one scene. Keep it that way.
- When people have really played one of ours, correct `TOP` or `SHARE` and rebuild. The player's results are in `BepInEx/config/OC2HostUtilities/Data/PointsRecord/records.json` of the game (score, dishes, tips, stars; it doesn't say whether a bot stood in for the player, `LogOutput.log` does).
