# Chef Memory

A companion for the third-party **DIYChef FastInit 2.5.0** plugin (`dev.gua.overcooked.diychef`,
`BepInEx\plugins\OC2DIYChef-FastInit\`). DIYChef isn't included here. On its own, DIYChef starts every
player on the first usable chef in `prefer.txt`, so each launch you pick your favourite chef again.
With Chef Memory, **each player on this PC gets back the chef they last picked**, official or custom.
DIYChef's DLL isn't changed. Chef Memory needs DIYChef installed and doesn't load without it.

## What it does

- **Remembers** each player's chef by name (e.g. `Chef_panda`, or `Chef_120-zhaxia` for the custom chef
  in `Resources\120-zhaxia`). Nothing is saved while a chef menu is open (DIYChef's grid or the game's
  carousel), so previews and cancelled picks aren't kept. A chef is saved once the menu is closed and
  the chef has stayed for half a second. The lobby D-pad switch is saved the same way.
- **Gives it back** when the player joins on the next launch (never later, so a chef never changes by itself). It sends the same messages DIYChef sends
  for its default chef (chef, custom chef and hat), so the player looks the same to DIYChef and to
  everyone in the room.
- **Per player**: `Player1` to `Player4` by the order pads joined. The second player on a split pad is
  `Player1Guest` and so on. When a pad splits, its first player keeps their own chef.
- **Missing chefs**: if the remembered chef can't be used now (not unlocked in this save, or no longer
  in `prefer.txt`, which lists the only chefs DIYChef offers), the player gets DIYChef's default. The
  memory stays until that player changes chef, so the chef comes back on a later launch once it's
  available again. Confirming the very default chef they were given doesn't count as a change.
- **Online**: it works for this PC's own players, offline or when hosting. When you join someone
  else's room, nothing is restored or saved, because your chef there follows the host.

The chefs are kept in `BepInEx\config\com.manhl.overcooked2.chefmemory.chefs.cfg`. Delete it to forget
them all.

## Build

`build.cmd` builds it and copies it into the game (game closed). Release.ps1 collects it through
`OC2_BUILD_OUT`. On the Mac, `build.sh [out.dll]` only builds. Both compile against the game's own
assemblies and BepInEx. DIYChef is reached only through reflection: if DIYChef changes, Chef Memory
logs an error and changes nothing.

## Test

`probe/run.sh` (Mac) installs Chef Memory and a test driver, then launches the game four times from no
memory. It picks an official chef and checks it comes back. It picks a custom chef and checks that
comes back. It picks a chef the save hasn't unlocked and checks the player falls back to DIYChef's
default while the memory is kept. The saves and configs are always put back afterwards.

By hand:

1. Start the game, open the chef grid, pick a chef and confirm. `LogOutput.log` shows
   `[Chef Memory] Player1 now remembers <chef>`.
2. Pick another chef, then cancel. No new `remembers` line appears.
3. Restart the game and press a button on the start screen. The log shows
   `Player1 gets back <chef>`, and the menu shows that chef.
