# Last Frontier

Its own game mode for Overcooked! 2: a cooperative campaign played across five places of one level. Your team runs a frontier homestead: grow crops, keep hens and a cow, mill flour and make cheese, open the restaurant, and take the wagon out to far regions for goods you cannot grow. Days pass on a clock, the weather changes, and the campaign is saved between sessions.

Text is in English, Vietnamese, Simplified Chinese and Traditional Chinese; it follows the TiengViet language choice, or the game's language without it.

## Install

Pick **LastFrontier** in the installer (`Install.cmd -Only LastFrontier`) or in Mod Updater's page in **MOD Settings**. It needs the third-party **OC2DIYLevel** pack, which loads its level; it is installed with it (into the pack's `levels\lastfrontier`) and removed with it.

## Play

On the main menu, **Story → LAST FRONTIER**. Last Frontier has its own three save slots, apart from the game's Story and custom-level slots: choose **Continue** or **New campaign** (only **New campaign** while no slot holds one), then pick a slot on the game's own save-slot screen, which shows each campaign's day and chapter, and its coins where Story shows stars. **Continue** plays the slot you pick (an empty one starts a new campaign there); **New campaign** on a used slot asks before it starts over. Online, the host starts it the same way. A player alone has one chef, not Story's two with a switch button, and chops as fast as a team (no solo slowdown). A chef who falls in the water comes back where it last stood, and a chef returning to a place it has been to comes back where it left it. Its level does not appear in More Levels.

- **Tutorial:** a new campaign starts a guided first day. A card on the right shows each step as pictures (seed → plot, ingredients → dish, coins + wood → upgrade) with one short line and the button to press, a bouncing marker stands over the station to use (an arrow at the screen edge points to it when it is off screen), and each step ends when you have really done it: take a seed, plant, open the restaurant, cook and serve, sell, buy, harvest, travel to Greenvale for wood, load the wagon, come home, unload, stack the wood and buy the first upgrade. Until the first dish is served the restaurant takes one order at a time and it is always a tomato salad, whatever is on the menu boards; after it the day's menu takes over. Each player's PC follows the team's progress on its own.
- **Guide:** **Use** at the goals board (by the restaurant sign) opens the guide: the chapter goals, a page of short icon-led lines for each part of the game with **Show me where** (markers on the places and the camera pans there), and **Skip the tutorial** or **Start the tutorial again**. When a chapter opens something new, its page shows by itself.
- **The Homestead** holds everything at home: the restaurant and its kitchen, the farm beds, the coop, the cow and (once the pen is built) the pigs, the workshop (mill, dairy, compost, bun table, jam pot, pickle crock, drying rack), the pantry, cold room and seed shed, the market stall, the general store (goods into the pantry, cold room or seed shed) with the builder beside it (every upgrade; nothing stands until it is bought), the road signs and the map board.
- **Use** (the chop button) works the boards, posts and signs: the menu board by the kitchen door opens today's menu (every dish as a picture card: pick one to put it on or take it off; locked dishes show what unlocks them, and a dish short of an ingredient shows which), the sign by the door opens the restaurant, a road sign takes you to another place (alone with ChefCam, see Online; otherwise the whole team goes).
- **Crates are stock.** The number over a crate is what you have; taking one takes it from stock, and putting a good back on its crate stores it. Goods bought at the general store go straight into the pantry, cold room or seed shed.
- **Farm:** put produce or wheat on a plot to plant it, keep it watered (Use with a plot, or rain), pick the crop when it is ripe. Plots tire; a sack of compost from the bin restores them. Animals need feed, water and a clean pen (Use tends them).
- **Rearrange:** with the restaurant closed, pick **Rearrange the homestead** at the builder. With empty hands, **Pick up** a station (or the coop, cow or pigs) to lift it, then **Pick up** again to put it down on a green tile; every station and path must stay reachable. **Finish rearranging** at the builder; **Put everything back** restores the first layout.
- **Restaurant:** open it at the sign. Customers order only dishes on the menu, wait for a while, and pay by dish, speed and kind (regulars, travelers, food critics).
- **Trips:** **Greenvale Forest** (forest, river, fishing, a hidden clearing) and **Sunridge Meadow** (honey, berries; opened by a find in Greenvale) and the **Forgotten Coast** (prawns at low tide, seaweed, salt, a shipwreck; opens in chapter 3). Load the wagon; its cargo arrives home in the cargo crates. Travel with empty hands: goods go by wagon. A chef who falls in the water comes back in the same place.
- **Campaign:** six chapters, shown on the goals board by the restaurant sign (its first row in the guide). Later chapters bring new recipes, events announced a day ahead, catering orders, and the **Grand Culinary Festival** at the Festival Grounds. On the festival's day (08:00 to 20:00) every order is a festival guest's and the restaurant stays closed.
- At midnight a card sums up the day.

Outside its level (`s_lf_world`) the mod does nothing. A save from before the one level loads with everyone at the Homestead.

## Online

Everyone in the room needs the same LastFrontier version and the same level set. If someone lacks it, the others see a toast naming them, and Last Frontier stays off for everyone. The host runs the campaign and keeps the save; the others see it live. RelayNet is optional.

With **ChefCam** installed (optional), every player gets their own view that follows their own chef, so players can work in different corners, or different places, without the shared camera pulling everyone together. Each view shows the station labels (sized to that view's monitor, so a 4K monitor's labels look as big as a 1080p one's), the tutorial's edge arrow toward the station to use, and the chapter pans. A yes/no, list or shop panel opens in the view of the player who asked for it, fitted to that view, so in Monitors mode it shows only on that player's monitor. This also holds with one view sent to another monitor and with monitors of different resolutions; the tutorial card and the HUD are one per screen, and ChefCam copies them to its other monitors. **Splitting up** (a road sign moves only the chef who used it) needs ChefCam with its view on (Mode not Off) on **every** PC in the room; otherwise a road sign moves the whole team, as before, and the game's camera follows it.

Online play has not been tested on two PCs yet. The checklist is in [ARCHITECTURE.md](ARCHITECTURE.md#8-two-pc-online-test-m1); please send `BepInEx/LogOutput.log` from both PCs if anything differs.

## Settings

`BepInEx/config/com.manhl.overcooked2.lastfrontier.cfg`:

| Setting | Default | What it does |
|---|---|---|
| `DayMinutes` | 16 | real minutes in one campaign day (4 to 120) |
| `RelaxedClock` | off | each day lasts 1.75 times longer |
| `Debug` | off | more detail in the log |

## Save

On the host's PC: `BepInEx/config/lastfrontier/slot1.json` to `slot3.json` (one per slot; a campaign from before the slots is slot 1), each with three backups beside it (`.bak1` to `.bak3`). It is saved on travel, at dawn, every minute while something changed, and on leaving. **New campaign** moves the save and its backups into an `old-<date>` folder beside them, so an old campaign is never deleted. A save from a newer version is never overwritten.

## Build

`build.cmd` (Windows) or `build.sh` (Mac, writes to `.tools/frontier-work/out/`). The scenes are generated by `levels/build_frontier.py` into `../CustomLevels/lastfrontier/`. Tests: `tests/run.sh`. How it works and its known limits: [ARCHITECTURE.md](ARCHITECTURE.md).
