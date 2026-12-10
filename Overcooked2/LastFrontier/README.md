# Last Frontier

Its own game mode for Overcooked! 2: a cooperative campaign played across its own scenes. Your team runs a frontier homestead: grow crops, keep hens and a cow, mill flour and make cheese, open the restaurant, and take the wagon out to far regions for goods you cannot grow. Days pass on a clock, the weather changes, and the campaign is saved between sessions.

Text is in English, Vietnamese, Simplified Chinese and Traditional Chinese; it follows the TiengViet language choice, or the game's language without it.

## Install

Pick **LastFrontier** in the installer (`Install.cmd -Only LastFrontier`) or in Mod Updater's page in **MOD Settings**. It needs the third-party **OC2DIYLevel** pack, which loads its scenes; they are installed with it (into the pack's `levels\lastfrontier`) and removed with it.

## Play

On the main menu, **Story → LAST FRONTIER**. With a campaign saved it asks **Continue** or **New campaign**; then pick a save slot, as for any custom level. Online, the host starts it the same way. Its scenes do not appear in More Levels.

- **Tutorial:** a new campaign starts a guided first day. A card on the right says what to do and which button to press, a bouncing marker stands over the station to use (an arrow at the screen edge points to it when it is off screen), and each step ends when you have really done it: take a seed, plant, open the restaurant, cook and serve, sell, buy, harvest, travel to Greenvale for wood, load the wagon, come home, unload, stack the wood and buy the first upgrade. Each player's PC follows the team's progress on its own.
- **Guide:** **Use** at the goals board (by the restaurant sign) opens the guide: the chapter goals, a page for each part of the game with **Show me where** (markers on the places and the camera pans there), and **Skip the tutorial** or **Start the tutorial again**. When a chapter opens something new, its page shows by itself.
- **The Homestead** holds everything at home: the restaurant and its kitchen, the farm beds, the coop, the cow and (once the pen is built) the pigs, the workshop (mill, dairy, compost, bun table, jam pot, pickle crock, drying rack), the pantry, cold room and seed shed, the market stall, the general store (goods into the pantry, cold room or seed shed), the builder (every upgrade; nothing stands until it is bought), the road signs and the map board.
- **Use** (the chop button) works the boards, posts and signs: a menu board turns a dish on or off, the sign by the door opens the restaurant, a road sign asks everyone to travel.
- **Crates are stock.** The number over a crate is what you have; taking one takes it from stock, and putting a good back on its crate stores it. Goods bought at the general store go straight into the pantry, cold room or seed shed.
- **Farm:** put produce or wheat on a plot to plant it, keep it watered (Use with a plot, or rain), pick the crop when it is ripe. Plots tire; a sack of compost from the bin restores them. Animals need feed, water and a clean pen (Use tends them).
- **Rearrange:** with the restaurant closed, pick **Rearrange the homestead** at the builder. With empty hands, **Pick up** a station (or the coop, cow or pigs) to lift it, then **Pick up** again to put it down on a green tile; every station and path must stay reachable. **Finish rearranging** at the builder; **Put everything back** restores the first layout.
- **Restaurant:** open it at the sign. Customers order only dishes on the menu, wait for a while, and pay by dish, speed and kind (regulars, travelers, food critics).
- **Trips:** **Greenvale Forest** (forest, river, fishing, a hidden clearing) and **Sunridge Meadow** (honey, berries; opened by a find in Greenvale) and the **Forgotten Coast** (prawns at low tide, seaweed, salt, a shipwreck; opens in chapter 3). Load the wagon; its cargo arrives home in the cargo crates.
- **Campaign:** six chapters, shown on the goals board by the restaurant sign (its first row in the guide). Later chapters bring new recipes, events announced a day ahead, catering orders, and the **Grand Culinary Festival** at the Festival Grounds.
- At midnight a card sums up the day.

Outside its own scenes (names starting `s_lf_`) the mod does nothing.

## Online

Everyone in the room needs the same LastFrontier version and the same level set. If someone lacks it, the others see a toast naming them, and Last Frontier stays off for everyone. The host runs the campaign and keeps the save; the others see it live. RelayNet is optional.

With **ChefCam** installed (optional), every player gets their own view that follows their own chef, so players can work in different corners of the scene without the shared camera pulling everyone together. Each view shows the station labels and the chapter pans. Online, each PC needs ChefCam only for its own players.

Online play has not been tested on two PCs yet. The checklist is in [ARCHITECTURE.md](ARCHITECTURE.md#8-two-pc-online-test-m1); please send `BepInEx/LogOutput.log` from both PCs if anything differs.

## Settings

`BepInEx/config/com.manhl.overcooked2.lastfrontier.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `DayMinutes` | 16 | real minutes in one campaign day (4 to 120) |
| `RelaxedClock` | off | each day lasts 1.75 times longer |
| `Debug` | off | more detail in the log |

## Save

On the host's PC: `BepInEx/config/lastfrontier/slot1.json`, with three backups beside it (`.bak1` to `.bak3`). It is saved on travel, at dawn, every minute while something changed, and on leaving. **New campaign** moves the save and its backups into an `old-<date>` folder beside them, so an old campaign is never deleted. A save from a newer version is never overwritten.

## Build

`build.cmd` (Windows) or `build.sh` (Mac, writes to `.tools/frontier-work/out/`). The scenes are generated by `levels/build_frontier.py` into `../CustomLevels/lastfrontier/`. Tests: `tests/run.sh`. How it works and its known limits: [ARCHITECTURE.md](ARCHITECTURE.md).
