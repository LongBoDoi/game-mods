# ModUpdater

Keeps this repo's Overcooked! 2 mods on the newest GitHub release, and lets players install or remove them from the game. Nobody has to download the zip and run `Install.cmd` again.

**Updates install while the game starts**, before any mod loads, so the new versions run in that same launch: no restart needed. Installs and uninstalls chosen in MOD Settings are made at the same moment, the next time the game starts. **Restart** gets there in one go: the game closes and Steam starts it again.

## Updates

1. **When the game starts**, BepInEx runs Mod Updater's launch step (`BepInEx\patchers\ModUpdater.Preloader.dll`) before it loads any mod. That step runs `ModUpdater.ps1` hidden and waits for it.
2. **The script asks GitHub** for the newest `Overcooked2-v<version>` release and compares it with the release you installed. The installer records that version in `BepInEx\config\com.manhl.overcooked2.package.txt`.
3. **If the release is newer**, the script downloads its zip into a temporary folder (`BepInEx\cache\ModUpdater\download\`). It runs that release's own `Install.ps1 -Update`, then deletes the folder. **An update installs every mod of the collection**, new mods included, Mod Updater too. Only the mods you uninstalled stay out: uninstalling (on the MOD Settings page or with `Install.cmd`) puts a mod in `BepInEx\config\com.manhl.overcooked2.uninstalled.txt`, and installing it again takes it off. A mod that needs OC2DIYLevel is skipped while that pack is missing.
4. **The game carries on loading**, now with the new versions. On the main menu, a dialog shows once **what the new version changed**, one picture and a short text at a time (**Next**, **Back**). **Close** is only on the last one: a player who quits the game before that sees them again at the next launch. If you skipped releases, it goes through all of them. Changes to a mod you don't have are left out. Mods that were added or removed, and anything that went wrong, are said there too.

Checking takes a second or two. A download adds the time a 15 MB zip takes. Offline, the check gives up after 15 seconds and the game starts with what you have.

All network and file work happens in PowerShell: Windows PowerShell on Windows, PowerShell 7 on a Mac. GitHub requires TLS 1.2, which this game's old Mono can't do. The mods are replaced before they load, because Windows won't let anything replace a DLL the game has loaded.

## In MOD Settings

If **MOD Settings** (OC2ModSettings) is installed, **Mod Updater** has its own page there.

**General**

| Row | |
|---|---|
| **Trạng thái** (status) | read-only: up to date, updated at launch, a new version is out, or what went wrong |
| **Kiểm tra** (check) button | asks GitHub now. MOD Settings closes and a dialog shows the result. A new version offers **Restart** (it installs while the game starts again), **Details** (the release page) or **Later** (it installs the next time the game starts). Greyed out while a check is running |
| **Khởi động lại** (restart) button | when something waits to be installed or removed: offers to restart now. Greyed out when nothing is waiting, and away from the main menu |
| **Cập nhật khi mở game** | on (default): updates each time the game starts. Off: only the **Kiểm tra** button looks for new versions, and nothing is updated by itself |

**Mod**: one row per mod of this collection (ChefSkills, SlotPicker, EmoteSync, RelayNet, GraphicsPlus, UIFixes, LevelBrowser, ChefMemory, ChefBots, Custom Levels, TiengViet), with what the mod does as its description:

| The row says | Its button |
|---|---|
| **Đã cài · 5.0.2** (installed, with its version) | **Gỡ cài đặt** (uninstall): removed when the game starts again |
| **Chưa cài** (not installed) | **Cài đặt** (install): when the game starts again, downloaded from the release and installed |
| **Cần OC2DIYLevel** (needs OC2DIYLevel) | **Cài đặt**, greyed out: LevelBrowser and Custom Levels only install when the third-party mod they extend is there. Install that with `Install.cmd` (Third-party mods) |
| **Cài khi khởi động lại** / **Gỡ khi khởi động lại** (installs / removed on restart) | **Hủy** (cancel): takes the choice back |

The page stays open, and each row shows straight away what will happen. Press **Khởi động lại** to apply the changes now, or they are applied the next time you start the game.

Installs come from the newest release, so a newer release is installed with them and all the mods stay on one release. With **Cập nhật khi mở game** off, they come from the release you already have instead. BepInEx, the third-party mods and Mod Updater itself are not listed: use `Install.cmd` for those. **Custom Levels** is our own level sets rather than a DLL: its version is the release it came from, and uninstalling it removes only the sets the installer listed in `BepInEx\config\com.manhl.overcooked2.customlevels.manifest`. It counts as installed only while those sets are in `OC2DIYLevel\levels`, so after a third-party pack is copied over them by hand, **Cài đặt** puts them back.

Without MOD Settings, the switch is `CheckOnStart` in `BepInEx\config\com.manhl.overcooked2.modupdater.cfg`, and the status is written to the BepInEx log. Installing and removing mods needs the page.

## Notes

- **On a Mac** everything works the same way, as long as the game is started with `run_bepinex.sh` (see the [collection's README](../README.md)); started any other way, no mod loads, Mod Updater included. `pwsh.sh` next to `ModUpdater.ps1` runs it: with the PowerShell 7 that `Install.sh` downloaded to `~/Library/Application Support/OC2Mods`, or one you installed yourself. If neither is there it downloads it, which makes that one start slower.
- **A restart goes through Steam** (on a Mac: through `run_bepinex.sh`). Restart starts the script, which waits for the game to close and then opens `steam://rungameid/728880` from a process outside the game's (Steam counts the game as running while anything it started is still alive). So the game starts the way it always does, BepInEx and the launch step included.
- **A choice survives a crash.** Pending installs and removals are kept in `BepInEx\cache\ModUpdater\changes.txt` and applied at the next launch. A mod that couldn't be installed (offline, for one) stays queued and is tried again. A mod whose requirement is missing is reported and dropped.
- **Hand-made and developer installs** (from a repo checkout, which has no `version.txt`, or copied in by hand) record no release version, so every release counts as new and is installed at the next launch.
- **Players need one manual install to get ModUpdater.** Releases from before ModUpdater don't include it. On a Mac that install has to be release 5.7.25 or newer: older ones only update on Windows.
- **Moving from ModUpdater 3.0:** 3.0 asked before updating and installed after the game closed. The update that brings 3.1 is still offered and installed by 3.0 that way. From then on, updates install at launch.
- If the game is in a protected folder (such as `C:\Program Files (x86)`), the install fails. The dialog says so. Run `Install.cmd` as administrator once, or move the Steam library.
- **Files** in `BepInEx\cache\ModUpdater\`:
  - `state.txt`: the status the plugin reads.
  - `update.log`: everything the script and the installer printed.
  - `changes.txt`: the mods to install or remove.
  - `BepInEx\config\com.manhl.overcooked2.uninstalled.txt` (in the config folder): the mods you uninstalled, which updates leave out.
  - `reported.txt`: the last outcome already shown.
  - `download\`: the release being installed, only while the game starts.

## Build

```
build.cmd           build ModUpdater.dll and ModUpdater.Preloader.dll and install them into the game
```

**What's new.** Before a release, add what players will notice to `All` in `News.cs`: the coming version, the mod, one or two short sentences in English and Vietnamese, and a picture from the game, `News\<name>.jpg` (640x360). Then run `Overcooked2\tools\langtable.py sync ModUpdater` and fill in the Chinese in `lang.tsv`. The pictures are built into the DLL, so the dialog needs no internet. `Release.ps1` warns when a release has nothing there. It also keeps only the last 5 releases in the list: older rows go out with their pictures and Chinese, and it commits that. `tests\CheckNews.ps1` checks the rows and pictures of the built DLL.

`Release.ps1` writes `version.txt` into every release zip. The installer copies that version into the game, and ModUpdater compares it with GitHub. The installer puts `ModUpdater.Preloader.dll` in `BepInEx\patchers`. When an update changes it, the old copy is still loaded, so it is renamed aside (`*.old`) and deleted at a later update.
