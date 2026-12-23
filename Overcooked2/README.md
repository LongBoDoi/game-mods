# Overcooked! 2 mods

| Mod | What it does |
|---|---|
| [ChefSkills](ChefSkills/) | After each kitchen loads, every player shapes their chef on a screen built from the game's own dialog art (one card per player, in their chef colour, including online players' live builds and lock-in status): nine skills — **cooking**, **slow burn**, **chopping**, **washing**, **serving**, **running**, **dashing**, **throwing** and **firefighting** — where raising one costs a point freed by lowering another, and a build locks in only when it adds up to zero. The level starts once everyone has locked in. Each player also picks **special skills**: up to two actives (a skill button, RB by default, plus a switch button), up to three passives whose levels add up to at most 3, and an optional quirk that frees points (118 offered, e.g. Blink, Pack Mule, Hot Hands, Rally Cry). Holding the game's **Skip** button skips the screen. Replaces ChefRoles |
| [SlotPicker](SlotPicker/) | Pick your **starting spot** in each kitchen without remaking the lobby. When a kitchen loads, you pick it **on the kitchen itself** (**CHOOSE YOUR SPOT**): a numbered marker floats over every spot with who stands there, and a direction moves your chef to the nearest spot that way at once, **trading** with whoever stands on it unless they have confirmed, and its respawn point moves with it. A player alone with two chefs moves either one (chef-switch button). The level starts once everyone has confirmed; holding **Skip** keeps the lobby spots. Restarting a level starts from the last picks. Versus: your own team's spots. Comes before ChefSkills' screen, which then lists its cards in spot order. Online, the host decides and everyone needs it. With ChefBots, the host can put a bot on a free spot for that level, with no reload (**ADD BOT**) |
| [ChefCam](ChefCam/) | A **camera for each player** on this PC instead of one shared camera, each keeping its chef in the middle so nobody leaves the screen. **SplitScreen** splits the window (two side by side, three or four in quarters) and the views share one HUD (orders, coins, timer), while every view shows the icons and progress bars over its own part of the kitchen. **Monitors** (Windows) gives each player a monitor of their own with its own HUD; more players than monitors split one. **A view for each chef** lets a player alone with two chefs see both. With one player on this PC (online) the whole screen follows that chef. Set in **MOD Settings**. Only local: other players don't need it |
| [EmoteSync](EmoteSync/) | Companion for the third-party **Arcade MOD (HostTools)**: its emote wheel settings and custom emote texts belong to each player instead of to whoever is watching. Every bubble shows the sender's text, font size and colour (and the voice-pack file name the sender's game picked) on every screen, over the right lobby card or chef, shared through Steam lobby member data. Emotes are recognised by their localisation key, so every custom text applies whatever language each player's game is in. Everyone in the lobby needs it; chefs of players without it show the game's own bubble |
| [RelayNet](RelayNet/) | Online play over **Steam Datagram Relay**, Valve's modern relay network, instead of the legacy Steam P2P API the game was built on, which often goes the long way round through Valve's old relays between countries. Each pair of players who both have it switches without reordering any of the game's messages; everyone else keeps the old path, so mixed lobbies work. **F9** shows each connection's path, relay ping and data centre, and the round trip the game itself measures. Both players need it |
| [GraphicsPlus](GraphicsPlus/) | A **cinematic look** and better image quality. Kitchens filmed like **miniatures** (sharp kitchen, soft surroundings), **fires and stoves that really light the kitchen**, a **film look** (HDR, ACES colour, glow), **heat haze** over flames and optional cartoon **ink outlines**; underneath, **supersampling**, **MSAA/TAA** instead of the game's blurry FXAA, **soft shadows**, **ambient occlusion** and 16x texture filtering. Chefs, food and pans get **glossy highlights and reflections**, the level's **lamps light the chefs**, polished **floors reflect** the kitchen and **sunlight hangs in the air**. Every option follows the presets. Everything is in the game's own menus: presets that follow the game's **Quality** option, which gains **Highest** and **Custom**, and an **Advanced Graphics** screen opened from **Settings → Game Settings**, and the same screen from a **Graphics** button in the **pause menu** inside a level, so you can change them while you play. Only local: other players don't need it |
| [LevelBrowser](LevelBrowser/) | Opening a **More Levels** set shows its levels as a **grid of picture cards**, with a **Chơi ngẫu nhiên — bộ này** card for that set alone. **More Levels → Chơi ngẫu nhiên — tất cả màn** starts a shuffled rotation of the installed DIY levels. **F8** skips the current round; **Continue** loads the next random level directly; **Restart** keeps the current level; **F7** on the results returns to the main menu. Host only. Requires OC2DIYLevel |
| [ChefMemory](ChefMemory/) | Companion for the third-party **DIYChef FastInit 2.5.0** (not included): each player on this PC **gets back the chef they last picked** when the game starts, official or custom, instead of DIYChef's `prefer.txt` default. Remembered per player (pad order; a split pad's second player has their own). Nothing is saved while a chef menu is open, so previews and cancelled picks aren't kept. A chef that can't be used now (not unlocked, or no longer in `prefer.txt`) gives DIYChef's default for now, and is kept for when it's back. Only the PC's own players, offline or hosting |
| [ChefBots](ChefBots/) | **Computer chefs** that cook with you when your friends can't join: in the lobby, press an empty player slot and pick **Add bot chef** (offline, or as the host of an online game; up to three, a bot's slot has **Remove**). They read the tickets, fetch, chop, cook, plate and serve the leftmost ticket first to keep the tip combo, wash plates and put out fires, all with the chefs' own controls. They throw and catch across gaps, work on rafts and moving floors, and use teleporters, cannons, belts and sauce dispensers; they keep out of your way and leave what you hold or work on to you. To the game a bot is a player, so the kitchen plays by the rules for that many chefs, and online guests see the host's bots without needing the mod. Bots cook in co-op kitchens. With SlotPicker, the host can also put a bot on a free spot for one level only, from its CHOOSE YOUR SPOT screen, with no reload. |
| [CustomLevels](CustomLevels/) | Our own DIY levels for **More Levels**, made with a level generator. The **Orbit Galley** set has two kitchens over the void. **Twin Orbit**: three pods (bakery, grill, pass) joined by belts and two teleporter pairs, with 16 recipes (sushi, pizza, burgers, nuggets & chips, honey cakes, pancakes, steamed dishes). **Rift Decks**, the hard one, for 2 to 4 players: two long decks across a rift that chefs cross only by teleporter (or with Chef Skills jumps, pulls and throws), belts carrying food and washed plates over the void, open edges to fall from, 4 plates and 24 recipes (burritos, pasta, burgers, steamed dishes, honey cakes, pancakes, fries, salads). Pick **CustomLevels** in the installer or in Mod Updater. Everyone in the match needs them. Requires OC2DIYLevel |
| [LastFrontier](LastFrontier/) | **Its own game mode**, a **cooperative campaign** started from **Story → LAST FRONTIER** on the main menu: grow crops, keep hens and a cow, mill flour and make cheese, run the restaurant, and take the wagon to **Greenvale Forest** and **Sunridge Meadow** for goods you cannot grow. A world clock with weather, six chapters with goals, events announced a day ahead, catering orders and the **Grand Culinary Festival**. The host's PC keeps the save. Its scenes come with it and stay out of More Levels. Online, everyone needs it (not yet tested on two PCs). Requires OC2DIYLevel |
| [TiengViet](TiengViet/) | **Vietnamese** for the game and every mod here, and a **LANGUAGE / NGÔN NGỮ** row at the top of **Settings → Game Settings** to pick it, English or the game's Chinese without changing Steam (English, Tiếng Việt, 简体中文, 繁體中文, or Default (Steam), the default, being the game's own language with the mod doing nothing until you pick another). The change applies instantly, with no restart. All 1,357 game texts are translated: menus, levels, tutorials, story and DLC. Every mod here shows its own text in English, Vietnamese, Simplified or Traditional Chinese to match (each one follows the game's Chinese on its own too, without TiengViet), and English in the game's other languages. The game's title font lacks letters such as ạ, ơ and ư, so the mod adds them on your PC from the game's own font, and titles keep their look in Vietnamese (six other fonts to choose from in MOD Settings). Each player picks their own language |
| [ModUpdater](ModUpdater/) | Keeps every mod of this collection on the newest release, new mods included, and installs or removes mods from the game. Each time the game starts, before any mod loads, it checks GitHub and installs a new version, so it runs in that same launch; the main menu then says what was updated. Its page in **MOD Settings** shows the status, has **Kiểm tra** (check) and **Khởi động lại** (restart) buttons, and lists every mod of this collection with **Cài đặt** (install) and **Gỡ cài đặt** (uninstall), which apply the next time the game starts |

**Install:** download `Overcooked2-Installer-v*.zip` from the release, extract it anywhere, and double-click `Install.cmd` with the game closed. It holds only the installer: like BepInEx, the mods are downloaded from that release into a temporary folder while installing, and the folder is deleted when the installer closes (so it needs internet). It finds the game through Steam and then **stays open**, asking what you want, doing it, and asking again with the list refreshed — so you can install one mod, upgrade BepInEx and check the result in one sitting. It closes when you choose **Q**.

```
Which would you like to install?

  1) Third-party mods a zip with a plugins folder (e.g. the OC2DIYLevel pack), from a link or this PC [installed, 12 level sets]
  2) BepInEx          the mod loader itself (BepInEx 5 x86)                                      [installed 5.4.23.6]
  3) ChefSkills       trade skill levels each level: 9 skills, raise some by lowering others     [installed 4.1.0.0]
  4) EmoteSync        Arcade MOD (HostTools) emote texts follow each player, synced online       [not installed]
  ...

  A) all of them        Q) quit

Choose, e.g. 1,3 [A]:
```

Press Enter for everything, or pick items by number or name; the `[installed]` markers update after each round. `Uninstall.cmd` works the same way but only lists what's actually installed, and closes itself once there's nothing left. Mods go in `BepInEx\plugins\<Mod>\`; removing one leaves its settings alone.

Because the menu keeps running, the game doesn't have to be closed when you start it: if the game is open when you pick something, it says so, changes nothing, and returns to the menu — close the game and choose again.

To do one thing and exit instead (these never loop, so they're safe in scripts):

| Command | What it does |
|---|---|
| `Install.cmd -All` | all available mods and BepInEx, no prompts, once |
| `Install.cmd -Only ChefSkills` | one mod (BepInEx is added too if it's missing, since mods don't load without it) |
| `Install.cmd -Only LevelBrowser` | the More Levels picture grid and random DIY rotation (install OC2DIYLevel first); replaces RandomLevel |
| `Install.cmd -Only ChefMemory` | remember each player's chef (install OC2DIYChef first) |
| `Install.cmd -Only ChefBots` | computer chefs you add from the lobby, offline or online as host, when friends can't join |
| `Install.cmd -Only CustomLevels` | our own DIY levels, copied into the pack's `levels` folder (install OC2DIYLevel first) |
| `Install.cmd -Only LastFrontier` | the Last Frontier game mode and its scenes (install OC2DIYLevel first) |
| `Install.cmd -Only GraphicsPlus` | install or update GraphicsPlus |
| `Install.cmd -Only BepInEx` | install or upgrade just the loader |
| `Install.cmd -Only BepInEx -BepInExVersion 5.4.23.2` | pin a specific BepInEx |
| `Uninstall.cmd -Only EmoteSync` | remove one mod |
| `Uninstall.cmd -All` | remove all mods and the loader |
| `Install.cmd -Update` | upgrade to this release: every mod, new ones included, except the ones you uninstalled (with `-GameStarting`, what ModUpdater runs while the game starts) |
| `Install.cmd -Update -Add GraphicsPlus` | the same, plus the mods named even if you uninstalled them (what ModUpdater runs for **Cài đặt** on its MOD Settings page) |

Every install also removes OC2Tweaks and the Relay Kitchen level, which are no longer part of this collection (release 4.3.0 installed OC2Tweaks by mistake). Their settings files are left alone.

**BepInEx** defaults to the newest stable **5.x** release for `win_x86`, not simply the newest release on GitHub: this game is a 32-bit Unity 2017 Mono build, so the x64 loader and the BepInEx 6 prereleases (which currently top that list) don't work on it. A `BepInEx_win_x86_*.zip` placed next to the installer is used instead of downloading. Upgrading only replaces the loader and `BepInEx\core`, so plugins and settings are untouched.

**Removing BepInEx** disables every BepInEx mod in the game, so it asks first and names the other plugins that would stop loading. Their files and all saved settings are kept — reinstalling BepInEx brings them back. Add `-PurgeBepInEx` to delete those as well.

## Third-party mods (e.g. the OC2DIYLevel level pack)

**Third-party mods** puts other people's plugins in place, typically the **OC2DIYLevel** custom-level pack. They are **not my mods and are not included here** (see the `READ ME` in the pack for its author), and the pack is well over a gigabyte, so you download it yourself. It must be a zip with a `plugins` folder somewhere inside.

Pick it from the menu and it asks where the zip is: **1** a download link (it must download the zip itself, not a web page about it) or **2** a zip on this computer, chosen in a file dialog. It then:

1. downloads the zip (to a temporary folder) or uses yours, and unpacks it next to `BepInEx\plugins`;
2. backs up `plugins\OC2DIYLevel\savefiles` (to `BepInEx\OC2DIYLevel-savefiles-backup`, kept if anything fails);
3. deletes the old `plugins` folder's contents **except these mods**, and moves the new `plugins` folder's contents in;
4. restores the save files, deletes the temporary files, and puts CustomLevels back.

Nothing is deleted until the zip has been unpacked and found to hold a `plugins` folder.

```
Install.cmd -Only ThirdParty -ThirdPartyZip "C:\Users\you\Downloads\pack.zip"
Install.cmd -Only ThirdParty -ThirdPartyZip "https://example.com/pack.zip"
Uninstall.cmd -Only ThirdParty
```

**Why it replaces instead of copying over.** Copying a new pack over the old one leaves DIY levels broken because the pack's level sets are folders named by version (`blni_v2.1(...)`): an update leaves the old version's folder beside the new one, so every level in it loads twice, and a plugin DLL renamed between packs loads twice the same way. That is why the pack's `READ ME` says to delete `plugins` first. The installer does that for you, but keeps these mods and your saves. What it put in is recorded in `BepInEx\config\com.manhl.overcooked2.diypack.manifest`, so removing third-party mods takes exactly those entries back out. That asks first, since putting them back means installing the whole zip again; `-Yes` skips the question.

Custom levels have to match across the match: everyone playing needs the same pack.

**CustomLevels** (our own level sets, shipped in the release zip under `levels\`) goes into the pack's `OC2DIYLevel\levels\` folder. The sets it copied are listed in `BepInEx\config\com.manhl.overcooked2.customlevels.manifest`, so removing it takes out exactly those and none of the pack's own levels. Reinstalling the pack replaces its whole folder, so the installer puts CustomLevels back right after. Mod Updater keeps them on the newest release like a mod.

## LevelBrowser

Called RandomLevel before 1.2.0; installing it removes RandomLevel and keeps its settings. Opening a set in **More Levels** shows its levels as picture cards, four to a row, with the level's own screenshot; arrows and the controller move between them. The first card, **Chơi ngẫu nhiên — bộ này**, starts a random run of that set only. `General.LevelGrid = false` brings back the pack's list.

For random play across all sets, in **More Levels** choose **Chơi ngẫu nhiên — tất cả màn**, then pick your usual DIY save slot. During a round, **F8** skips straight to another level without recording a score for the unfinished round; no panel is shown during gameplay. The results screen shows just an **F7 — Về menu chính** key hint. **Continue** goes straight to another random custom level, **Restart** replays the current level, and **F7** returns to the main menu once the results animation finishes. The regular controller buttons still work for Continue and Restart.

Levels are drawn from the installed sets without repeats within each shuffled cycle; cycle boundaries also avoid the level just played. Choosing a specific DIY level returns to normal play. The host chooses the next scene and the game waits for everyone's Continue as usual. Only the host needs LevelBrowser for these. Since 1.2.2 it also fixes orders that never show up on a DIY level whose recipe has the same contents as another recipe (pear's Evening Glow Party: 红酒). Those orders expired out of sight and broke the combo. Every player needs 1.2.2 for that fix. Requires **OC2DIYLevel 0.10.0**; everyone still needs the same custom-level pack. See [LevelBrowser/README.md](LevelBrowser/README.md) for build commands, settings and the in-game test checklist.

## LastFrontier

On the main menu choose **Story → LAST FRONTIER** (with a campaign saved: **Continue** or **New campaign**), then a save slot. **Use** (the chop button) works its boards, posts and road signs; the goals board by the restaurant sign shows the chapter. Its scenes are hidden from More Levels and left out by LevelBrowser's random play, and it does nothing outside them. See [LastFrontier/README.md](LastFrontier/README.md) for how it plays, settings and the save.

## ModUpdater

Install it once with the installer (it is in the list like the other mods) and later releases come to you. Each time the game starts, before any mod loads, it asks GitHub for the newest `Overcooked2-v*` release. If that is newer than the one you installed, it downloads it into a temporary folder and runs that release's own installer with `-Update`. Then it deletes the download and the game carries on loading with the new versions, so there is nothing to restart. A dialog on the main menu says what was updated. An update installs every mod of the release, new mods included, except the ones you uninstalled: those are listed in `BepInEx\config\com.manhl.overcooked2.uninstalled.txt` and stay out until you install them again.

Its page in **MOD Settings** lists every mod of this collection with **Cài đặt** (install) and **Gỡ cài đặt** (uninstall). Choices are downloaded and installed the next time the game starts (**Khởi động lại** does it now). **Kiểm tra** (check) asks GitHub straight away. Nobody needs to download a zip or run `Install.cmd` again. See [ModUpdater/README.md](ModUpdater/README.md) for the settings and the files it keeps.

## ChefSkills

Right after the loading screen (and after any intro cutscene), before **Ready… Go!**, the kitchen stays frozen and a **CHOOSE YOUR SKILLS** dialog appears with one card per player. Online, that includes the other PCs' players, whose cards show their build and whether they've locked in. **Up/Down** picks a skill, **Left** lowers it to free a point (as many as you like), **Right** raises it (even past what you have freed), and **Select** locks the build in only when it adds up to exactly zero; **Back** unlocks it. There is no timer: the level starts only when every player has locked in, or when someone holds the game's **Skip** button for a second, like skipping a cutscene (the host's skip counts for everyone). Each player's last build is pre-selected on the next level.

Online, everyone in the lobby needs Chef Skills: if anyone doesn't have it, each level is played the normal way, with no skill screen and no skill changes for anybody. With everyone on board, running and dashing apply on each player's own PC, and the rest on the host, which matches each joining player's chef to their build. ChefSkills 2.0.0 replaces ChefRoles 1.0.0 (Cook / Server roles), and the installer removes the old plugin. See [ChefSkills/README.md](ChefSkills/README.md) for every skill's numbers and how to tune them, and [ChefSkills/SPECIAL_SKILLS.md](ChefSkills/SPECIAL_SKILLS.md) for the special skills. Chef Skills 4.1.0 changes the online protocol again, so everyone needs 4.1.0 (a lobby mixing 4.0.0 and 4.1.0 plays without skills). Chef Skills 4.3.0 is a balance pass (a cap on freed points, limits on stacking, and most specials retuned) and changes it once more, so everyone needs 4.3.0. Chef Skills 5.0.0 gives every passive a level (up to three passives, at most 3 levels in all), adds a second active with a switch button, and moves the controller skill button from EMOTE to RB (pick EMOTE again on the card's SKILL KEY row if you prefer it); it changes the protocol again, so everyone needs 5.0.0. Chef Skills 5.0.1 removes the cap on freed points again (any build that adds up to zero locks in) and retunes Running (5% a level), Dashing (8%) and Throwing (15%); it changes the protocol, so everyone needs 5.0.1.

For the Steam Mono build only (Unity 2017, 32-bit, BepInEx 5 **x86**). See each mod's README for details and in-match test checklists.
