# The Last Frontier: architecture

How the Game Design Document (`Overcooked_The_Last_Frontier_Game_Design.md`, "GDD") is built inside Overcooked! 2. Research behind every claim here is in `game-mods/.tools/frontier-work/map-*.md` (git-ignored working notes).

## 1. Shape

Two things ship:

| Part | What | Where |
|---|---|---|
| **LastFrontier.dll** | A BepInEx 5 plugin: the campaign state, the simulation, every new mechanic, sync, saves, HUD and boards, and the procedural art. | `Overcooked2/LastFrontier/` |
| **Level set `lastfrontier`** | OC2DIYLevel scenes generated from text layouts: the Homestead hub and the expedition regions. Installed and removed with the DLL (never by CustomLevels), hidden from More Levels. | built by `LastFrontier/levels/build_frontier.py` into `Overcooked2/CustomLevels/lastfrontier/` |

It is built on this repo's own stack: BepInEx + Harmony, the OC2DIYLevel loader and the existing level generator (`CustomLevels/build_level.py`, `lvgen/`). It does not use Swofty Launcher. It needs no other mod besides the level loader, and it does nothing outside its own scenes.

## 2. Engine facts that shape the design

| Fact | Consequence |
|---|---|
| All players are always in the same scene. | The places players must be able to split between (restaurant, farm, yard, pantry, market, nearby forest and river) share **one hub scene**, `s_lf_homestead`. Far regions are separate scenes that the whole team travels to (GDD 4.1 allows this). |
| The host runs every `Server*` component; the game already syncs stations and items. | Every station is a vanilla station placed by the generator (counter, crate, hob, sink...). New behaviour comes from placement hooks and host logic. Physical interactions need no messages of our own. |
| Items carry no custom data, at most 120 loose items survive (`LimitedQuantityItemManager`, set by the generator at `build_frontier.py:592`), and there are at most 1022 network entities. | Inventory is **numbers in the campaign state**. Physical items exist only while someone handles them. A host table keyed by entity ID carries freshness and quality while an item is in the world. |
| A spawned prefab is identified as (spawner entity, index 0–15). A crate in the scene can spawn its own item type with no registration. | Each good has a crate somewhere in the scene, and harvests, eggs and machine outputs spawn through that crate. |
| Orders: the generator can be switched off and orders added one at a time; `RemoveOrder` tells no client. | Customers drive orders. Removing an order also sends our own message. |
| Round timer: no config makes a round endless. | `GetTimeLimit` is patched on every machine, and the plugin owns the world clock. A "day" is not a level. |
| Messages on the game's connection are at most 1024 bytes each. | Our messages ride the game's own connection behind a 5-byte prefix and are filtered out before the game reads them, as EmoteSync does for emotes. Snapshots are cut into pieces that fit (`FrontierNet`). |

## 3. Systems: GDD to implementation

| GDD system | Implementation |
|---|---|
| World clock, day/night, weather (3.2) | `Core.Sim` advances `World.minutes` on the host (default 1 day ≈ 16 real minutes, relaxed mode slower). The light colour and intensity follow the hour. Weather (sun, cloud, rain, storm) is rolled per half-day and forecast a day ahead. Rain waters crops and turns paths to mud. |
| Restaurant (5) | Hub kitchen built from vanilla stations. The restaurant is open or closed from the sign by the door. Customers arrive by hour, reputation, menu and price; each customer is an order with patience, a budget and a type. Delivery pays coins through our economy, scaled by quality and speed. A customer who leaves costs reputation. The menu board picks today's dishes from known recipes. |
| Farm (6) | A **plot** is a counter. Put produce or grain on it to plant (seed stock); it grows by world time while watered and fertile; when ripe, the crop sits on the plot and each pick-up gives one unit until the yield runs out. Crop families and fertility make rotation matter, and compost restores fertility. Watering uses the watering can, and rain waters everything. |
| Livestock (6.4) | Hens: put grain in the **feeder**; eggs appear on the **nest** counter while they are fed. Cow: feed plus water in the **trough**; milk appears on the **pail** counter. Animals are procedural models wandering their pens, with readable mood icons. |
| Processing (7) | A **machine** is an input counter plus an output counter plus a queue in the state: mill (grain to flour), dairy (milk to cheese), preserving (fruit to dried fruit), compost (scraps and spoiled food to compost), and later the smokehouse (fish plus wood). Machines have processing time, capacity, fuel or condition, and upgrade levels. |
| Storage and freshness (9) | Pantry, cold room and seed shed are crates whose count is a number in the state (a crate gives nothing at 0). Putting a good back on its crate, or on a location's intake counter, stores it. Stock is kept in lots with a harvest time; freshness stages are Fresh, Aging, Stale and Spoiled, and the rate depends on the location (the cold room is slower). |
| Market (10.4) | A stall in the hub: the **sell counter** pays the current price for whatever is put on it; the **buy board** orders stock delivered to the pantry; the contracts board offers merchant requests. Prices move within bounds with season, events and what you sold. |
| Expeditions (8) | Each region scene has **forage nodes** (counters where mushrooms, berries or herbs regrow), **fishing spots** (a fish bites for a short window), **timber**, hazards (mud, rising water, wildlife that steals items), a rare discovery, and a **cargo wagon** at the trailhead. What is loaded into the wagon, up to its capacity, arrives home in the hub's cargo crates. |
| Economy (10) | Coins, reputation, discoveries and materials. Income: orders, contracts, market. Expenses (feed, repairs, upkeep, purchases) are summed per day. A recovery loan, available once per chapter, and the always-open market prevent failure spirals. |
| Progression (11) | Five tracks (reputation, agriculture, exploration, production, culinary). Upgrade stations already exist in the scene, hidden and locked, and appear when bought, so entity IDs never change. Chapters 1–5 have milestones from GDD 11.3. |
| Multiplayer (12) | Host-authoritative. Physical play goes through the game's own sync. Our state is replicated with snapshots (revision-numbered, chunked, coalesced, resent on demand); board actions are requests the host validates. Every Frontier scene requires every player to have the same mod and protocol. The host's PC owns the save. |
| UI (13) | Top HUD strip (day, time, weather, coins, reputation, warnings), labels over stations (stock, growth, prices, timers), boards (menu, inventory, farm, production, market, upgrades, goals) docked per player without pausing anyone, and a travel screen voted by everyone. All text in English, Vietnamese and Simplified and Traditional Chinese. |
| Art (Pillar 4, 6) | Built at runtime: low-poly procedural meshes coloured by vertex colours, drawn with the game's own shaders so they match its light. One palette, flat shading for built things and soft shading for plants. Crops have growth stages; animals, trees, fences, stalls and the mill are all built in code. Generated scenes use the game's grass, mud and wood floor tiles and some decor. Past the map's edge, `Art/Scenery.cs` builds a ring of land once per scene (40 m south, 55 m elsewhere), themed per scene: hills, fields and hedgerows, forest, beach and sea, festival tents. Water and roads carry on where they meet the edge (a road only beside a travel sign; `Art/SceneryPlan.cs`, tested under mono), and the camera background takes the far land's colour, dimmed at night. |

## 4. Code layout

| Folder | Role | Depends on |
|---|---|---|
| `Core/` | Pure C#: data model (`World`), definitions (goods, crops, animals, machines, dishes, customers, upgrades, chapters), simulation, actions, JSON. No Unity or game types, so it runs under plain mono in `tests/`. | nothing |
| `Net/` | Transport over the game's own connection, snapshots and requests, lobby check, players, save files. | Core, game |
| `Game/` | Scene binding (markers to stations), goods to item mapping, station rules, the clock and timer patches, orders, travel, camera. | Core, Net, Art, UI |
| `Art/` | Materials from the game's shaders, the mesh kit, the palette, props. | Unity only |
| `UI/` | Lang, HUD, labels over stations, boards, prompts, the tutorial (`UI/Tutorial.cs`; its step rules are `Core/Tour.cs`). | Core, Unity |
| `levels/` | Layout text files and the generator script. | the CustomLevels generator |
| `tests/` | Core tests (mono). | Core |
| `probe/` | In-game probe for automated checks on the Mac game. | the plugin's debug hooks |

### Scene contract

The generator names the stub GameObject of every special station `LF|<kind>|<id>` under `Design/Counters`. Non-station points are Transform-only markers `LF|<kind>|<id>` under `Design/LF_Markers`. Markers carry no synchronised component, so entity IDs are unchanged. The plugin binds stations by those names when a Frontier scene starts, and the scene is a Frontier scene when its name starts with `s_lf_`.

## 5. State, sync and saves

- `World` holds everything persistent. The host mutates it only through `Core` (`Sim.Tick` plus actions) and calls `FrontierSync.Commit()`. Clients hold a replica from the last snapshot and send `Op` requests for board actions.
- **Snapshot:** the JSON of `World`, cut into pieces that each fit the game's 1024-byte packet limit, over its reliable channel. Commits are coalesced (at most 4 a second), with a heartbeat every 2 s. A client whose revision is old asks again.
- **Save:** `BepInEx/config/lastfrontier/slot1.json` on the host, written through `.tmp` with `.bak1`–`.bak3` rotation. It is saved on travel, at dawn, every 60 s while dirty, and on leaving. Versioned with explicit migrations, and a newer file is never overwritten. The JSON code is our own (`Core/Json.cs`), tested at start-up with a round trip, because `JsonUtility` drops nested data.

## 6. Limits (honest list)

M8 worked through the earlier list; what is left:

- **Online play cannot be tested on this Mac** (one machine, one Steam account). Host logic is tested offline and in couch co-op, and the sync code under mono. A two-PC checklist is in section 8. Everything M8 added (map, ticket badges, bee slow-down, tide wall, camera pan) is untested online.
- Everyone in a scene sees the same scene: a player cannot be in a far region while others cook at home. This is how the game loads levels, not something the mod can change. The hub holds the restaurant, farm, yard, market and the nearby forest and river, so splitting up works there.
- The level set uses all 5 scenes of the current info template (Homestead, Greenvale, Meadow, Festival Grounds, Forgotten Coast). A sixth needs the `oc1_story` info template (28 LevelInfos; its CAB, `LevelInfo_OC1_Story_*` names, `info_ext` and the audio roots that assume common01 first); the generator does not do this yet.
- Level info recipes still come from common01 only: a common02/03 recipe pointer loads as null from the info bundle and DIYLevel FastInit refuses the level. The likely cause is the external file ID the generator writes for those recipes; not fixed. Crate items from common02/03 work (milk, berries, wood and the M8 stand-ins).
- No recipe uses milk directly: the milk pudding needs a commonW3 sub-recipe the generator does not write, and DLC03 hot chocolate needs mugs and a common03 recipe (see above). Milk goes into cheese.
- Stand-ins: goods with no game item are other unused raw items redrawn on every machine when they spawn in a Frontier scene: wheat (rice) as a sheaf; jam, pickles and dried mushrooms (beans, noodles, pasta) as jars; salt, compost and feed (frankfurter, beef roast, chicken roast) as sacks; anything from a seed crate as a seed pouch. Order and crate icons follow. No recipe of ours takes those items and none of them can be chopped. An item with several meshes gets one jar or sack per mesh.
- The kitchen's pizza oven is there from the start; the oven upgrade only unlocks the dish. More tables and decor show one extra table and two planters in the dining room.
- The chapter cutscene is the chapter card plus a 5-second camera pan (the game's follow camera is pulled toward the newly opened place); there is no scripted scene.
- Generated levels must list the bundle of every sound asset their info copies (music, audio directories, death effect): the DIY loader loads them at scene start, and a missing bundle stops the level intro. `build_frontier.py` adds them.

## 7. Status

| Milestone | GDD phase | State |
|---|---|---|
| M0 Understand | | done: `.tools/frontier-work/map-*.md` |
| M1 Feasibility spike | Phase 0 | offline loop verified in game (probe `steps-m1.txt`: plant, water, grow, harvest, store, sell, travel to Greenvale and back, save written). Extended: plots dry out in 12 h and grow at a quarter speed below 40 % water; a chef waters a plot with Use, rain waters everything; at midnight a card sums up the day and a small upkeep is charged (never below 0 coins); online play untested |
| M2 Business foundation | Phase 1 | ten shop crates by the market (farm, animal and kitchen goods; forest and river finds stay trip rewards), a take costs 1.5x the sell price and nothing goes back in; every price is redrawn at dawn in 80-120 % of list (green label = cheap today, orange = dear); four upgrade posts in the yard (bigger wagon 20/30, second farm bed, sprinkler, better cold room); serving an order pays the dish price. Probe `steps-m1.txt` buys, upgrades, opens, serves through the game's pass and saves; online play untested |
| M3 Farm and production | Phase 2 | the workshop and coop: mill (wheat to flour, bran feeds the hens), dairy (2 milk to cheese, whey to compost), hens (grain to eggs), cow (2 feed to milk, manure to compost), compost bin (anything, 4 h) spread on tired plots at the bin. One counter each: put the input on it, the product appears on it; a waiting product stops the building (the bottleneck). Probe `steps-m1.txt` grows wheat, mills it, collects an egg, milk and cheese, and spreads compost; online play untested |
| M4 Restaurant management | Phase 3 | six menu boards in the dining room (Use turns a dish on or off; orders come only for menu dishes; a board warns when the pantry and cold room cannot cook one portion); three customer kinds per order (regular: waits 1.3x, favours the most served dish; traveler: waits 0.75x, pays 1.3x when served quickly; food critic from 250 reputation, at most one a day: pays 2x, +30 reputation and +15 more for a menu of 4+ dishes, -40 if left waiting); quick service +1 reputation; customers come sooner with a broader menu, more reputation and more tables; three restaurant upgrade posts (more tables: 4/5 orders at once, decor: customers wait 1.25x, pizza oven: cheese pizza on the menu), each also raising the upkeep; the bakery table in the kitchen kneads flour into dough; the merchant's contract board by the market offers one contract a day (a good, a quantity, a reward of 2.2x list), due two days after accepting, +20 reputation when filled, -25 when missed; the dawn card shows the day's reputation change |
| M5 Expeditions and logistics | Phase 4 | a second region, Sunridge Meadow (`s_lf_meadow`): five wild beehives (honey: only here, never in the shop), three berry bushes, three wood piles and a rare hive (Golden Honeycomb) in a hidden clearing. It stays off the road signs until the team reads the old trail sign in Greenvale's hidden clearing, which also unlocks honey cake (`Cake_Honey_SO`, flour + egg + honey, 50 coins). Greenvale's log bridge floods while it rains or storms: a wall and a sheet of water on every machine, with the time shown at the bridge half a day ahead and while flooded; nothing carried is lost, and chefs can throw goods across. Wood (forest and meadow only; wood piles now give 3) goes on the woodpile by the road, and every upgrade costs wood from it as well as coins. Two travel gear posts: the wagon cold box (cargo spoils at 0.35x) and the fishing rod (bites last 1.75x, rare fish twice as often). Every discovery adds 25 reputation once |
| M6 Campaign and content | Phase 5 | six chapters (goals board by the restaurant sign; each chapter pays coins and reputation and shows a card): 1 first profits, upgrade and 10 served; 2 harvest, workshop goods and 30 served (unlocks cucumber salad and onion soup, and warned events); 3 old trail, honey cake and contracts (unlocks honey carrot cake); 4 reputation 500, a catering order and 6 upgrades; 5 the Grand Culinary Festival; 6 endgame (all finds, every dish, reputation 900). Warned events from chapter 2, announced a day ahead with a card and a HUD chip: dry spell (no rain, plots dry 2x), shortage (shop crate closed, market pays 1.5x), mill breakdown (2 wood repairs it), food critic first in line. Catering from chapter 4: an offer some dawns on the board by the merchant (2-3 dishes, 2-4 plates each, pays 2x their value + 40 reputation; -20 when missed after 2 days); its tickets come first. Grand Culinary Festival: invitation card, the festival road sign opens on the day only, 08:00-20:00 at the Festival Grounds (`s_lf_festival`), every customer a guest (pays 1.5x), kitchen crates draw from wagon cargo; reaching the target pays 500 + 100 reputation; every week again (+4 dishes), retry in 3 days on a loss. New crop cucumber (seed shed, shop). Probe `steps-m1.txt` M6 section passes in game (events, mill repair, chapter goals, catering, festival win); catering plates pay no game tip (tested offline); online play untested |
| M7 Polish, docs, release | Phase 6 | its own game mode: **Story → LAST FRONTIER** on the main menu (a copy of the Story list's Load Game item; Continue or New campaign when a save exists, New campaign moves the old save to `old-<date>`; then the game's save-slot dialog as for a DIY level), and the set hidden from More Levels. Probe `steps-menu.txt` checks the entry, the hidden set and the slot dialog. The installer and Mod Updater install the `lastfrontier` set with LastFrontier itself and remove it with it; CustomLevels skips it. Player `README.md`, collection READMEs; RandomLevel leaves `s_lf_` scenes out. Not released yet |
| M8 The old limits | | Forgotten Coast (`s_lf_coast`, chapter 3): prawn beds on an islet behind a sandbar that high tide (14:00-17:00 and 02:00-05:00) walls off, seaweed, salt pans, fishing pier, the shipwreck (unlocks cucumber sushi) and the king prawn. Pig pen upgrade and pigsty (feed or scraps to meat; burgers, cheeseburgers, steamed meat buns), bun table (mill upgrade), preserving: jam pot, pickle crock (cucumbers + salt), drying rack (dry weather only). Animal care: water, mucking out (muck to compost), health that slows a neglected animal; Use tends. Production upgrades for mill, dairy and preserving. Compost and feed are items (sacks), not counts. Up to two events at once, from chapter 4 one day apart; breakdowns hit any work that has made something; shortages run 1-2 days, droughts 2; the critic names a signature dish. Catering plates pay at the pass. Festival bakery wing (pan, steamer, oven, mixer; 8 dishes). Map board (where to go, routes, hazards, finds). Customer badge on every order ticket. Bees swarm after a take and slow chefs nearby. Gated tables and planters. Probe `steps-m8.txt` written, not run yet; online play untested |
| Tutorial | | A new campaign (day 1, nothing served, planted or upgraded) gets a 17-step guided first day: a step card on the right (button glyph, progress bar), bobbing markers over the stations (through `Labels`, so ChefCam views get them), an edge arrow while the place is off screen (one camera only), and a camera pan when the place is far. Steps end on real World changes read on every machine (`Core/Tour.cs`, tested in `tests/TourTests.cs`); the welcome step ends on a Use at the goals board, the menu step on a chef reaching a menu board. The goals board opens the guide book (chapter goals, 9 topics with Show me where, skip or restart). Chapters 2-5 show their topic by themselves. Progress is local per PC in `lastfrontier/tutorial.txt`, keyed by the campaign id; nothing is synced. Probe `steps-tutorial.txt`; online play untested |

## 8. Two-PC online test (M1)

What this Mac cannot test: two machines in one Steam lobby. Each probe run does check the receive path RelayNet uses (`LF NetLoopback`), the packet size limit, and all four languages. Both PCs need the same LastFrontier.dll and level set; run the test once with RelayNet installed on both and once without it.

1. Host makes an online lobby, client joins, host starts it from Story → LAST FRONTIER. **Expect:** both show the HUD (Day, time, coins 120), the same counts over the crates, and no "same Last Frontier version" toast. If one PC lacks the mod, the other shows that toast naming it, and Frontier stays off for everyone.
2. Client takes a tomato from the pantry crate. **Expect:** the crate count drops by 1 on both screens within about a second.
3. Client plants it on a farm plot. **Expect:** the soil and sprout appear on both, and the plot keeps growing on the client's screen.
4. Client sells something at the market stall. **Expect:** coins rise on both HUDs.
5. Client walks to the restaurant sign and presses Use, then Yes. **Expect:** the restaurant opens on both, and orders start.
6. Client uses the travel post, then Yes. **Expect:** both machines load Greenvale together, with the same coins and day.
7. In Greenvale, client puts a mushroom in the wagon, then everyone travels home. **Expect:** the wagon count shows on both; at home it can be unloaded on either PC.
8. Client leaves and rejoins mid-level. **Expect:** within about 2 s the client shows the host's numbers again.
9. Host quits and restarts the game, then starts Homestead. **Expect:** the campaign continues from the save on the host's PC (coins and stock as left).

Send `BepInEx/LogOutput.log` from both PCs if anything differs; lines start with `Last Frontier`.
