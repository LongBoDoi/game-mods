# Game Mods

My mods for various games, one folder per game. Each game has its own GitHub release with a ready-to-install zip.

| Game | Mods | Loader | Release |
|---|---|---|---|
| [Bone's Cafe](BonesCafe/) | BonesTweaks (fast Act hold, infinite ingredients, infinite souls, cafe size) | BepInEx 5 (Mono) | [BonesCafe](../../releases?q=BonesCafe) |
| [Cooking Simulator](CookingSimulator/) | RelayCoop (online co-op for 2–4 over Steam Datagram Relay: the host's kitchen, items, cooking, stoves, orders and money shared) | BepInEx 5.4.23.5 (Mono, x64) | [CookingSimulator](../../releases?q=CookingSimulator) |
| [Kebab Chefs! - Restaurant Simulator](KebabChefs/) | PlayerTweaks, LoadTweaks | BepInEx 6 (IL2CPP) | [KebabChefs](../../releases?q=KebabChefs) |
| [Lemon Cake](LemonCake/) | LemonCoop (split-screen co-op, save backup + upgrade repair, achievements) | UE4SS 3.0.1 (Lua) + patch pak | [LemonCake](../../releases?q=LemonCake) |
| [Mortal Kombat 11](MK11/) | MK11Tweaks | Ultimate ASI Loader (C++) | [MK11](../../releases?q=MK11) |
| [Overcooked! 2](Overcooked2/) | ChefSkills (trade skill levels and pick special skills before each kitchen), SlotPicker (pick your starting spot in each kitchen), EmoteSync (Arcade MOD emote texts follow each player online), RelayNet (online play over Steam Datagram Relay, F9 shows ping), UIFixes (orders, coins and the clock hide no crates or stations, and what is in a pot shows on that pot, not over the ones around it), ChefMemory (each player gets back the chef they last picked, with DIYChef FastInit), ChefBots (add up to three computer chefs from the lobby, offline or as an online host, when friends can't join), LevelBrowser (More Levels sets as picture grids, and random DIY levels back to back), TiengViet (the game and all these mods in Vietnamese, English or Chinese, switched in Settings), ModUpdater (updates the mods you have, installs or removes mods from MOD Settings) | BepInEx 5 (Mono, x86) | [Overcooked2](../../releases?q=Overcooked2) |
| [Project Zomboid](ProjectZomboid/) | MonitorCoop (local split-screen on a monitor each, laid out like your monitors, with who sits where up to you; each monitor behaves like a screen of its own) | Java agent, with its own launcher | [ProjectZomboid](../../releases?q=ProjectZomboid) |
| [Stardew Valley](StardewValley/) | MonitorCoop (local co-op on a monitor each, laid out like your monitors), AutoFishCoop (Auto Fishing settings per local player, with controller shortcuts and a menu each) | SMAPI 4 | [StardewValley](../../releases?q=StardewValley) |
| [Streamer Life Simulator](StreamerLife/) | StreamerTweaks (F1 panel: instant bag ↔ hand, instant pick-up, no hack attacks, easy Countar Strika bots) | BepInEx 5 (Mono, x64) | [StreamerLife](../../releases?q=StreamerLife) |
| [Tasty Chef](TastyChef/) | LocalCoop (local co-op for up to four: a window and a controller each, joined through the game's LAN room) | BepInEx 5.4.23.5 (Mono) | [TastyChef](../../releases?q=TastyChef) |

## Installing

Download the game's zip from its release, extract it, and double-click `Install.cmd` with the game closed. Each installer finds the game through Steam (or pass `-GameDir "<folder>"`), installs the mod loader if it's missing, and copies the mods in. `Uninstall.cmd` reverses it.

The Project Zomboid installer only copies its mod into the game folder and leaves every game file
alone; that game is then started through `<game>\MonitorCoop\Play.cmd` (or Steam's launch options
pointed at it), which is what loads the mod.

The Overcooked! 2 installer instead stays open on a menu: it asks which mods you want, does it, then asks again until you quit. It can also install, upgrade or remove BepInEx on its own, and put the third-party OC2DIYLevel level pack in place (that pack is not included here — you supply the folder) — see [Overcooked2/README.md](Overcooked2/README.md). It also runs on a Mac, with `Install.sh`.

## Layout

```
<Game>/
  README.md        mods for that game + install notes (also the release notes)
  <Mod>/           README.md, build.cmd (and .csproj, lang.tsv, art where the mod has them)
    src/           the mod's code
    docs/          design notes, if any
    probe/         test runs in the real game or without it, if any
  installer/       Install.cmd, Uninstall.cmd, Install.ps1
  tests/           checks of the built mods, if any
  dist/            build output staged for the release zip (not committed)
  release.cmd      build this game's mods, zip them with its installer, publish a GitHub release
  build-all.cmd    build every mod of this game
Release.ps1        the script every game's release.cmd runs (Overcooked2 has its own)
Shared/            code that mods of more than one game compile in
build-all.cmd      builds every mod of every game; also the script every game's build-all.cmd runs
```

## Building

Every mod has a `build.cmd`, which builds the mod and stages the result in `<Game>\dist\`. Run `installer\Install.cmd` in a checkout to install from `dist\`.

| Mods | Needs |
|---|---|
| C# (BepInEx) | .NET SDK, plus the game with its BepInEx installed (the projects reference the game's assemblies) |
| MonitorCoop, AutoFishCoop (Stardew Valley) | .NET SDK, plus Stardew Valley with SMAPI installed (they reference the game's assemblies and SMAPI's Harmony) |
| MonitorCoop (Project Zomboid) | Project Zomboid (the mod is compiled against its `projectzomboid.jar`), plus a JDK as new as the game's own Java - `JAVA_HOME`, a `javac` on the path, or one downloaded to `.tools\jdk` |
| LemonCoop | Nothing: [repak](https://github.com/trumank/repak) is downloaded on first build |
| MK11Tweaks | Nothing: [llvm-mingw](https://github.com/mstorsjo/llvm-mingw) and the C++ dependencies are downloaded on first build |

## Releasing

```
<Game>\release.cmd <version>              e.g.  MK11\release.cmd 1.0.1
<Game>\release.cmd <version> -Publish     also tag <Game>-v<version> and publish the GitHub release
```

Publishing needs a clean, pushed working tree, and uses the GitHub login saved in Git Credential Manager.

**Overcooked! 2 releases itself.** `Overcooked2\release.cmd` takes no version: it builds every mod into `Overcooked2\dist\` and, if the mods changed since the last release, commits and pushes the new DLLs and publishes the next patch version (`release.cmd 5.5.0` for a specific one, `-DryRun` to only check). It needs the mod sources committed first.
