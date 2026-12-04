# ModUpdater

Keeps this repo's Overcooked! 2 mods on the newest GitHub release, and lets players install or remove them from the game. Nobody has to download the zip and run `Install.cmd` again.

Nothing is loaded into the running game. Every change (an update, an install, an uninstall) is made to the files after the game closes and takes effect the next time it starts. **Restart** does that in one go: the game closes, the files change, and Steam starts the game again.

## Updates

1. **When the game starts**, ModUpdater starts `ModUpdater.ps1` hidden in the background. That script asks GitHub for the newest `Overcooked2-v<version>` release and compares it with the release you installed. The installer records that version in `BepInEx\config\com.manhl.overcooked2.package.txt`.
2. **If the release is newer**, the script downloads its zip and unpacks it to `BepInEx\cache\ModUpdater\staged\` while you play.
3. **On the main menu, a dialog asks** what to do with it. It names the new version and the one you have, and the first few mods it changes:
   - **Update** (Cập nhật): installs it when the game closes. A second dialog offers **Restart** (Khởi động lại) or **Later** (Để sau). Later means it is installed whenever you close the game.
   - **Details** (Chi tiết): opens the release page in your browser, then asks again.
   - **Later** (Để sau): keeps what you have. Nothing is installed, and you are asked again the next time the game starts.

   The dialog waits until you are on the main menu, outside an online room, with no other dialog open.
4. **When the game closes after Update**, the script runs that release's own `Install.ps1 -Update`. **An update only upgrades the mods you have installed**, Mod Updater included. It never adds a mod you don't have: new mods appear on the MOD Settings page instead, where you can install them.
5. **At the next launch**, a dialog says once what was installed or removed, or what went wrong.

All network and file work happens in Windows PowerShell. GitHub requires TLS 1.2, which this game's old Mono can't do. The files can only be replaced after the game exits, because Windows won't let anything replace a DLL the game has loaded.

## In MOD Settings

If **MOD Settings** (OC2ModSettings) is installed, **Mod Updater** has its own page there.

**General**

| Row | |
|---|---|
| **Trạng thái** (status) | read-only: checking, downloading, up to date, a new version is ready, or what went wrong |
| **Kiểm tra** (check) button | asks GitHub now. MOD Settings closes, and a dialog shows the check, then the new version, "up to date" or what went wrong. Greyed out while a check or download is running |
| **Cập nhật** (update) button | when a new version is downloaded: the same as **Update** in the dialog. Greyed out except on the main menu outside an online room |
| **Khởi động lại** (restart) button | when something waits to be installed or removed: offers to restart now. Greyed out when nothing is waiting, and away from the main menu |
| **Kiểm tra khi mở game** | on (default): checks each time the game starts. Off: only the **Kiểm tra** button checks |

**Mod**: one row per mod of this collection (ChefSkills, ChefsRoad, SlotPicker, EmoteSync, RelayNet, GraphicsPlus, RandomLevel, Custom Levels, TiengViet), with what the mod does as its description:

| The row says | Its button |
|---|---|
| **Đã cài · 5.0.2** (installed, with its version) | **Gỡ cài đặt** (uninstall): removed when the game restarts |
| **Chưa cài** (not installed) | **Cài đặt** (install): installed when the game restarts, from the newest release (downloaded then if needed) |
| **Cần OC2DIYLevel** (needs OC2DIYLevel) | **Cài đặt**, greyed out: RandomLevel and Custom Levels only install when the third-party mod they extend is there. Install that with `Install.cmd` |
| **Cài khi khởi động lại** / **Gỡ khi khởi động lại** (installs / removed on restart) | **Hủy** (cancel): takes the choice back |

The page stays open, and each row shows straight away what will happen. Press **Khởi động lại** to apply the changes now, or they are applied whenever you close the game.

If a newer release is downloaded when you install a mod, the update is installed with it, so all the mods stay on one release. BepInEx, the OC2DIYLevel pack and Mod Updater itself are not listed: use `Install.cmd` for those. **Custom Levels** is our own level sets rather than a DLL: its version is the release it came from, and uninstalling it removes only the sets the installer listed in `BepInEx\config\com.manhl.overcooked2.customlevels.manifest`.

Without MOD Settings, the switch is `CheckOnStart` in `BepInEx\config\com.manhl.overcooked2.modupdater.cfg`, the update dialog still appears, and the status is written to the BepInEx log. Installing and removing mods needs the page.

## Notes

- **A restart goes through Steam.** After installing, the script opens `steam://rungameid/728880` a few seconds after it exits, from a process outside the game's (Steam counts the game as running while anything it started is still alive). So the game starts the way it always does, BepInEx included. If something failed, the game still starts, and the dialog says what went wrong.
- **A choice survives a crash.** Pending installs and removals are kept in `BepInEx\cache\ModUpdater\changes.txt` and applied the next time the game closes normally. A mod that couldn't be installed stays queued and is tried again. A mod whose requirement is missing is reported and dropped.
- **Hand-made and developer installs** (from a repo checkout, which has no `version.txt`, or copied in by hand) record no release version, so every release counts as new and the dialog offers it.
- **Players need one manual install to get ModUpdater.** Releases from before ModUpdater don't include it. After that one install, each new release is offered in game.
- **Moving from ModUpdater 2.x:** 2.x loaded an update straight into the running game. 3.0 asks you to restart instead. The update that brings 3.0 is still offered by 2.x the old way.
- If the game is in a protected folder (such as `C:\Program Files (x86)`), the install fails. The dialog says so. Run `Install.cmd` as administrator once, or move the Steam library.
- **Files** in `BepInEx\cache\ModUpdater\`:
  - `state.txt`: the status the plugin reads.
  - `update.log`: everything the script and the installer printed.
  - `install.flag`: Update was chosen.
  - `changes.txt`: the mods to install or remove.
  - `restart.flag`: Restart was chosen.
  - `reported.txt`: the last outcome already shown.

## Build

```
build.cmd           build ModUpdater.dll and install it into the game
```

`Release.ps1` writes `version.txt` into every release zip. The installer copies that version into the game, and ModUpdater compares it with GitHub.
