# Streamer Life Tweaks (Streamer Life Simulator)

Press **F1** in game to open the tweak panel. While it is open, the cursor is free and the camera stays still.

| Toggle | Default | What it does |
|---|---|---|
| Instant bag ↔ hand | on | Moving or swapping items between the bag and the hand slot has no 2-second progress bar |
| Instant pick-up | on | Holding E picks an object up at once; a quick tap still does the object's own action |
| No hack attacks | on | Hackers never attack your PC: no hack mini-game, no money or BTC lost |
| Easy Countar Strika bots | on | Every bot is the easiest level: fires every 1.5 s instead of up to 5 times a second, sees 25 m instead of 60, little armor, lowest damage. Applies from the next round |

All other timers (PC boot, app installs, downloads, loading screens...) are unchanged.
Settings are saved in `BepInEx\config\manhl.streamerlife.tweaks.cfg`, which is also where to change the
panel key (`ToggleKey`, a Unity KeyCode name).

Needs BepInEx 5 (x64) in `Streamer Life Simulator\windows_content\`. Build with `build.cmd`; it copies
`StreamerTweaks.dll` into `BepInEx\plugins\StreamerTweaks\` when the game is closed.
