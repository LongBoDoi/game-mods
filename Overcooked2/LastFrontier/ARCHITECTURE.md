# The Last Frontier: architecture

How the Game Design Document (`Overcooked_The_Last_Frontier_Game_Design.md`, "GDD") is built inside Overcooked! 2. Research behind every claim here is in `game-mods/.tools/frontier-work/map-*.md` (git-ignored working notes).

## 1. Shape

Two things ship:

| Part | What | Where |
|---|---|---|
| **LastFrontier.dll** | A BepInEx 5 plugin: the campaign state, the simulation, every new mechanic, sync, saves, HUD and boards, and the procedural art. | `Overcooked2/LastFrontier/` |
| **Level set `lastfrontier`** | OC2DIYLevel scenes generated from text layouts: the Homestead hub and the expedition regions. | built by `LastFrontier/levels/build_frontier.py` into `Overcooked2/CustomLevels/lastfrontier/` |

It is built on this repo's own stack: BepInEx + Harmony, the OC2DIYLevel loader and the existing level generator (`CustomLevels/build_level.py`, `lvgen/`). It does not use Swofty Launcher. It needs no other mod besides the level loader, and it does nothing outside its own scenes.

## 2. Engine facts that shape the design

| Fact | Consequence |
|---|---|
| All players are always in the same scene. | The places players must be able to split between (restaurant, farm, yard, pantry, market, nearby forest and river) share **one hub scene**, `s_lf_homestead`. Far regions are separate scenes that the whole team travels to (GDD 4.1 allows this). |
| The host runs every `Server*` component; the game already syncs stations and items. | Every station is a vanilla station placed by the generator (counter, crate, hob, sink...). New behaviour comes from placement hooks and host logic. Physical interactions need no messages of our own. |
| Items carry no custom data, at most about 30 loose items survive (`LimitedQuantityItemManager`), and there are at most 1022 network entities. | Inventory is **numbers in the campaign state**. Physical items exist only while someone handles them. A host table keyed by entity ID carries freshness and quality while an item is in the world. |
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
| Art (Pillar 4, 6) | Built at runtime: low-poly procedural meshes coloured by vertex colours, drawn with the game's own shaders so they match its light. One palette, flat shading for built things and soft shading for plants. Crops have growth stages; animals, trees, fences, stalls and the mill are all built in code. Generated scenes use the game's grass, mud and wood floor tiles and some decor. |

## 4. Code layout

| Folder | Role | Depends on |
|---|---|---|
| `Core/` | Pure C#: data model (`World`), definitions (goods, crops, animals, machines, dishes, customers, upgrades, chapters), simulation, actions, JSON. No Unity or game types, so it runs under plain mono in `tests/`. | nothing |
| `Net/` | Transport over the game's own connection, snapshots and requests, lobby check, players, save files. | Core, game |
| `Game/` | Scene binding (markers to stations), goods to item mapping, station rules, the clock and timer patches, orders, travel, camera. | Core, Net, Art, UI |
| `Art/` | Materials from the game's shaders, the mesh kit, the palette, props. | Unity only |
| `UI/` | Lang, HUD, labels over stations, boards, prompts. | Core, Unity |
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

- **Online play cannot be tested on this Mac** (one machine, one Steam account). Host logic is tested offline and in couch co-op, and the sync code under mono. A two-PC checklist is in `README.md`.
- Everyone in a scene sees the same scene: a player cannot be in a far region while others cook at home. The hub contains the restaurant, farm, yard, market and the nearby forest and river, so splitting up works there.
- At most 5 scenes per level set with the current info template. Further regions go in a second set.
- No crop, animal or farm assets exist in the game. They are procedural models from this mod.
- Generated levels must list the bundle of every sound asset their info copies (music, audio directories, death effect): the DIY loader loads them at scene start, and a missing bundle stops the level intro. `build_frontier.py` adds them.
- GDD items with no game asset (wheat, seeds, compost, feed) are stand-ins: wheat is a grain item restyled in Frontier scenes, seeds are produce planted back (seed stock), and compost and feed are counts.

## 7. Status

| Milestone | GDD phase | State |
|---|---|---|
| M0 Understand | | done: `.tools/frontier-work/map-*.md` |
| M1 Feasibility spike | Phase 0 | offline loop verified in game (probe `steps-m1.txt`: plant, grow, harvest, store, sell, travel to Greenvale and back, save written); online play untested |
| M2 Business foundation | Phase 1 | |
| M3 Farm and production | Phase 2 | |
| M4 Restaurant management | Phase 3 | |
| M5 Expeditions and logistics | Phase 4 | |
| M6 Campaign and content | Phase 5 | |
| M7 Polish, docs, release | Phase 6 | |

## 8. Two-PC online test (M1)

What this Mac cannot test: two machines in one Steam lobby. Each probe run does check the receive path RelayNet uses (`LF NetLoopback`), the packet size limit, and all four languages. Both PCs need the same LastFrontier.dll and level set; run the test once with RelayNet installed on both and once without it.

1. Host makes an online lobby, client joins, host starts Homestead from More Levels. **Expect:** both show the HUD (Day, time, coins 120), the same counts over the crates, and no "same Last Frontier version" toast. If one PC lacks the mod, the other shows that toast naming it, and Frontier stays off for everyone.
2. Client takes a tomato from the pantry crate. **Expect:** the crate count drops by 1 on both screens within about a second.
3. Client plants it on a farm plot. **Expect:** the soil and sprout appear on both, and the plot keeps growing on the client's screen.
4. Client sells something at the market stall. **Expect:** coins rise on both HUDs.
5. Client walks to the restaurant sign and presses Use, then Yes. **Expect:** the restaurant opens on both, and orders start.
6. Client uses the travel post, then Yes. **Expect:** both machines load Greenvale together, with the same coins and day.
7. In Greenvale, client puts a mushroom in the wagon, then everyone travels home. **Expect:** the wagon count shows on both; at home it can be unloaded on either PC.
8. Client leaves and rejoins mid-level. **Expect:** within about 2 s the client shows the host's numbers again.
9. Host quits and restarts the game, then starts Homestead. **Expect:** the campaign continues from the save on the host's PC (coins and stock as left).

Send `BepInEx/LogOutput.log` from both PCs if anything differs; lines start with `Last Frontier`.
