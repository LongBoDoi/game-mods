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

`.` floor, `1-4` chefs, `C` counter, `K` corner, `B` board, `H` pot, `P` pan, `G` steamer, `F` fryer, `M` mixer, `O` oven, `Xx` pass, `R` plate return, `Q` clean plates, `T` bin, `E` extinguisher. Crates are any free letters, named in `#!crates a=Flour ...` lines.
- Only `build_market.py`: `L` blender, `Nn` pass from both sides, `r` glass return, `q` clean glasses.
- Only `build_level.py`: `Ss` sink, `@ & % $` teleporter pairs, `> < ^ v` belts, space = void.

## What makes a kitchen good

- Proven size: 25 x 15 tiles with 224 floor tiles for four players. 25 x 13 suits one or two.
- **Aisles 2 tiles wide**, no choke tiles, every island can be walked round.
- What shortens walks most, in this order: a pass every 27-60 floor tiles (so 4-5 passes, in all four walls and the middle), cookers 2-3 steps from a pass, common foods (egg, flour, onion) in several places, boards inside the crate runs.
- Cookers far in the corners cost about half again as much walking. Corners are for bins, extinguishers and rare foods.
- Equal stations stand in runs of 2-6. Mixer beside oven, and beside pans or fryers for batter; blenders beside the fruit and glasses.
- Stations per 10 % of the dishes that need them: pots 2.4, pans 2.5, steamers 2.8, fryers 2.9, ovens 3.1, mixers 1.9, blenders 2.4, boards 1.7 (the pack's). Below that is possible if the dish takes little time, but expect a queue.
- A menu grows by combining the same 25-45 foods, not by adding foods. 100 dishes from 27 foods needed 58 crates.
- **One place for each dish** (what the user wants, December 2026): all its crates and cookers in one zone, and no second zone where it can be cooked, **not even with ingredients carried there** (the user found those at once), so two players don't cook the same dish side by side. Zones are parts of **one open kitchen**, not rooms: the user turned down a plan of six bays with thick walls between them as "separate isolated areas". Floating Market keeps its ring, four islands and middle row; its six zones are drawn in the layout's `#!zones` map and their dishes are in `menu.ZONES` (9-22 each).
- **The cookers of a zone stand in one unbroken row**, equal ones side by side (`MMFFPO`, `HHHH`, `GGHHPM`), the crates facing them across an aisle 2 wide: a wall stretch with the island row in front of it, or the middle row between two island rows. The user wants no cooker standing alone. `build_market.py --check` refuses a cooker apart from its row and a dish that can be made in two zones, and one whose crates and cookers are more than `FAR` = 6 steps apart; it prints the distances (3-4 steps on average). The user called 9-11 steps too far.
- What makes that possible: a utensil only takes what the dishes of its own zone need (`menu.takes(step, dishes)`), so pancake batter doesn't go into the pan of the bread zone. An oven and a board take everything. So **sort the menu by what is cooked, not by theme**: all dishes with a plain part from the pan on a plate share one zone, everything made of batter another, everything with lettuce one. Where two zones still share a plain part (grilled meat on rice and in bread), change the step in one of them (the breads' fillings are fried). `menu.elsewhere()` finds what is left; a part may be possible elsewhere (boiled noodles) as long as another part of the dish is not.
- Place the tiles with a search over the whole room, not zone by zone: swap tiles, count for each dish the farthest two of its crates and cookers, add a large cost for a split row of cookers. Three or four minutes on 14 cores took the farthest dish from 11 steps to 6.
- A zone needs 17-23 stations round its aisle.
- **Crates are never turned** (yaw 0): their picture stands upright for the player, and they give from every side.

Target: 5-6 steps from crate to pass per ingredient (the pack's levels have 5-10). `--check` prints distances. That is enough to place crates by hand. Where the notes exist there is also the crate search used for Floating Market, `.tools/level-work/feast/layouts-work/market.py [layout.txt]`: it has fixed paths of the Mac it was written on, takes the menu from `lvgen/menu.py` and prints its own crate plan and the mean steps beside yours. An ingredient new to the menu must be added to `SO` in that file.

## Numbers of the round

Taken from the pack's levels with 60-90 dishes:

| | 1 player | 2 | 3 | 4 |
|---|---|---|---|---|
| seconds between orders (only while fewer orders are open than `max_orders`) | 10 | 8 | 6 | 6 |
| plate return, seconds | 7 | 7 | 6 | 6 |

Order life 300 s, round 600 s, always 8 open orders, 9 plates on each of 4 piles, 6 glasses (more on one pile is too tall to see past). `returnClean=1` means no washing up. An expired order costs 30 points and **stays**, so short order lives punish slow teams again and again. For a small menu of base-game dishes see the numbers in `build_level.py` (300 s rounds, 100-160 s order life).

## Stars

The rule: every star extremely hard, the fourth almost impossible, no time to rest, and different for each number of players, ChefBots bots included. `menu.stars(seconds, zones)` in `lvgen/menu.py` calculates them; `build_market.py` shows how to call it, and `--check` prints them.

- **Measure**: seconds one chef has for each ingredient of a dish, from crate to pass. It makes levels with any menu comparable. The pack's hardest twentieth of fourth stars allows 3.9 / 4.8 / 5.2 s with 2 / 3 / 4 players, its middle 5.8 / 6.6 / 6.7. `PACE` holds ours: 3.9 / 4.4 / 4.6. Under about 4 nobody can walk, chop and carry.
- **Alone** it is 4.1 s, the pack's hardest twentieth. That fits both ways to play alone: the game's two chefs, who need five chops a slice (7 s a piece), and the one chef ChefBots gives (its setting `OneChefAlone`, on by default), who needs one chop (1.4 s).
- **The first star** is 0.65 of the fourth, about what the pack's middle fourth star asks; then 0.78 and 0.9.
- **The board must never be empty**: `min_orders` = `max_orders` = 8, so a new order comes the moment one goes out. A pause between orders caps the score: 6 s in a 600 s round make at most 108 dishes, and the fourth star of four players needs 180.
- **The stations must allow it**: the function stops with "too few stations" if a step would be busy more than 80 % of the round in any zone. Add stations rather than lower the stars.
- **Bots**: added in the lobby they are players, and the level loads for all of them. A bot added on SlotPicker's spot screen joins after loading; `ChefBots/Stars.cs` then counts it in the results, but only if `timeBetweenOrders` is the same for all numbers of players and they share one scene. Keep it that way.
- When the pack's hardest levels get harder, or somebody has really played one of ours, correct `PACE` and rebuild. Say that the scores are calculated, not played.
