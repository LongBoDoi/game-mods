# Mod Updater: install and uninstall mods in game, restart to apply

Date: 2026-12-02 · Status: approved design

> **Superseded in ModUpdater 3.1 (2026-12-07):** changes no longer wait for the game to close. A
> BepInEx preloader (`ModUpdater.Preloader.dll`) runs the helper while the game starts, before any
> mod loads. Updates install automatically then, with no dialog asking first, and so do the queued
> installs and uninstalls. See README.md.
>
> **Superseded in ModUpdater 3.2 (2026-12-13):** updates install every mod of the collection, new
> ones included, except the mods the player uninstalled from then on
> (`BepInEx\config\com.manhl.overcooked2.uninstalled.txt`; the old `removed.txt` below is deleted,
> so a mod left out before is installed with the next release).

## Goal

- **Install and uninstall from the game.** Players install and uninstall this collection's
  Overcooked! 2 mods from Mod Updater's page in MOD Settings (OC2ModSettings), instead of running
  `Install.cmd`.
- **Updates touch only what is installed.** A release never adds a mod on its own.
- **Every change applies on restart.** That covers an update, an install and an uninstall: nothing
  is hot-reloaded any more. The game offers **Restart now**, which closes the game, lets the helper
  install the changes and starts the game again through Steam.
- **The popups look like the game's own.** Short text at the game's dialog text size, and nothing
  that only makes sense with hot reload.

## Decisions

| Question | Decision |
| --- | --- |
| When an update, install or uninstall takes effect | When the game next starts. The helper changes the files after the game closes. **Restart now** does this right away. Otherwise the changes go in whenever the player closes the game. |
| Hot reload | Removed. `Reloader.Run`, assembly renaming and the "load into the running game" texts all go. |
| What updates touch | Only mods that are installed, plus Mod Updater itself. No new mods are added automatically. |
| GraphicsPlus | It is updated like every other mod for players who have it, and listed on the page like the others. |
| Which mods are listed | ChefSkills, EmoteSync, RelayNet, GraphicsPlus, LevelBrowser, CustomLevels (our DIY level sets), LastFrontier (its own scenes come with it), TiengViet. Not listed: BepInEx, the OC2DIYLevel pack, and Mod Updater itself. The installer still handles those. |
| Where the list comes from | A catalog built into Mod Updater, which updates itself, so a mod added in a later release appears after that update lands. |
| How a restart starts the game again | Once the helper has finished, it opens `steam://rungameid/728880`, so Steam launches the game as usual, BepInEx included. The launch runs outside the game's process tree (WMI `Win32_Process.Create`) and five seconds later, because Steam counts the game as running while the helper, which the game started, is still alive. |

## 1. Updates touch only installed mods

- **`installer/Install.ps1 -Update`** selects `Kind = Mod` targets whose DLL is installed, plus
  `ModUpdater`. The "add the ones the player doesn't have" clause goes, and so does
  `AutoUpdate = $false` on GraphicsPlus.
- **`removed.txt`** (`com.manhl.overcooked2.removed.txt`) existed only to keep `-Update` from adding
  back a mod the player removed. Its reading and writing are removed. A leftover file does no harm.
- **New `-Add <mods>` switch,** used with `-Update`: the installed mods plus these. This is how
  installs from the page are applied (section 4).
- **Rollout:** the helper runs the *staged release's* `Install.ps1`, so the new rule applies from
  the first update after this release.

## 2. No hot reload

- **`Reloader.cs` becomes `StagedRelease.cs`.** It keeps:
  - `SafeNow()`: main menu, outside an online room, which is when dialogs may open.
  - `Changes(stagedDir)`: the Cecil read of the staged DLLs, now listing only installed mods whose
    DLL differs from the one on disk, with old and new version.

  It loses `Run`, `LoadRenamed`, `FindPlugin`, `NotUpdated` and the `running` hash table.
- **`Plugin.LoadNow`, `loadedVersion` and `loadFailed` go.** "Update" now means: write `install.flag`,
  so the helper installs at close, then offer the restart.

## 3. Dialogs

**Matching the game's style.** Measured in game (1920×1080) with a probe:

| Dialog | Title | Body text | Buttons |
| --- | --- | --- | --- |
| Game's Quit and Leave Lobby | `QUIT`, `LEAVE LOBBY`: Header_Font 80 | one sentence, Body_Font **30**, best fit 10–30 in a 993×111 box, 1 line | `QUIT` / `CANCEL`: Header_Font 70 |
| ModUpdater 2.x offer | `Mod update` | 4 paragraphs, shrunk to **19**, 5 lines | `Update now`... |
| ModUpdater 3.0 offer | `MOD UPDATE` | 2 short lines, **30** | `UPDATE` / `DETAILS` / `LATER` (70; `VIEW DETAILS` shrank to 55) |
| ModUpdater 3.0 next-launch report | `MODS UPDATED` | sentences run together, wrapping (one line each shrank it to 24) | `OK` |

So the text was small only because the message was long. The box is left at the game's own
settings:

- Messages are at most two short lines, and there is no paragraph explaining the buttons.
- Titles and button labels are in capitals, like the game's.

**Update offer** (on the main menu, when a newer release is downloaded):

```
Mod update
Version 5.5.1 is ready (you have 5.5.0).
Chef Skills 5.0.1 → 5.0.2, Tiếng Việt 1.4.0 → 1.4.1
[UPDATE]  [DETAILS]  [LATER]
```

- **More than three changed mods** shows the first three and "+N more".
- **Update** writes `install.flag` and opens the restart dialog.
- **Details** opens the release page, then asks again.
- **Later** asks again at the next launch.

**Restart dialog**, after Update, and after Restart on the settings page:

```
Restart to finish
The update is installed when the game closes. Restart now?
[RESTART]  [LATER]
```

The wording depends on what is pending: "The update", "ChefSkills will be installed", or "the
changes". The buttons do this:

- **Restart** writes `restart.flag`, makes sure a helper is waiting, and calls
  `Application.Quit()`.
- **Later** leaves everything pending, and it is installed whenever the game closes.
- Without the helper, on macOS, the dialog has only **OK**.

**Next-launch report**, shown once on the main menu after the helper applied something:

```
Mods updated
Version 5.5.1 is installed. Added: Graphics Plus. Removed: Emote Sync.
[OK]
```

Or, when something failed, the reason, as in `Texts.Error`. "Shown once": the plugin writes the
state's `time=` to `cache/ModUpdater/reported.txt` after showing it.

The check spinner and the "up to date" and "check failed" notes stay, with their texts shortened in
the same way.

## 4. Catalog (`ModUpdater/Catalog.cs`)

Each entry has:
- `Key`, which is the DLL and folder name.
- `Guid`.
- A display name.
- A one-line description in English and Vietnamese.
- `Requires`: the GUID of a third-party plugin that must be loaded, plus its display name.
  LevelBrowser requires `dev.gua.overcooked.diylevel` ("OC2DIYLevel").

State per mod:
- **Installed:** `BepInEx/plugins/<Key>/<Key>.dll` exists. For `Levels` entries (CustomLevels) it is
  the installer's `com.manhl.overcooked2.customlevels.manifest` in `BepInEx/config`, and the version shown is
  the installed release (`com.manhl.overcooked2.package.txt`). The version comes from
  `Chainloader.PluginInfos` if the mod is loaded, otherwise from the DLL through Cecil.
- **Pending:** the mod has an `install` or `remove` line in `changes.txt`.
- **Blocked:** not installed, and its `Requires` plugin is not loaded.

## 5. The page

Mod Updater's MOD Settings page keeps the **General** section:

- **Status**, read-only.
- **Check when the game starts.**
- **Check**.
- **Update**: enabled while a newer release is ready. Opens the restart dialog after setting
  `install.flag`.
- **Restart** (new): enabled while anything is pending (`install.flag` or `changes.txt`) and the
  helper is present. Closes the page and opens the restart dialog.

A new **Mods** section (category "Mods" / "Mod", ordered after General) has one read-only string
config entry per catalog mod, `Mods/<Key>`. The entry is named after the mod, its description is the
mod's description, and its value is the state in the current language:

| State | EN | VI |
| --- | --- | --- |
| installed | `Installed · 4.2.1` | `Đã cài · 4.2.1` |
| not installed | `Not installed` | `Chưa cài` |
| blocked | `Needs OC2DIYLevel` | `Cần OC2DIYLevel` |
| install pending | `Installs on restart` | `Cài khi khởi động lại` |
| remove pending | `Removed on restart` | `Gỡ khi khởi động lại` |

One action per row, registered with `RegisterActionV1`, with `Entry` set to the row and
`ClosePage = false`. Its label says what pressing it does now:

- **Install**: the mod is not installed and nothing is queued. Greyed out when the mod is blocked.
- **Uninstall**: the mod is installed and nothing is queued.
- **Cancel**: a choice is queued, and pressing it takes the choice back.

The first in-game run had two buttons per row, Install and Uninstall. A greyed-out button looked
almost the same as an active one, and the second button wrapped onto its own line.

A press rewrites `changes.txt`, updates the row values, registers that row's action again (labels
are copied at registration) and calls `RefreshV1`. All actions are re-registered when the language
changes.

## 6. Helper: applying when the game closes

**`changes.txt`** (`BepInEx/cache/ModUpdater/`) holds `install <Key>` and `remove <Key>` lines.
Only the plugin writes it while the game runs, and the helper rewrites it after the game has closed.

**`restart.flag`:** after the helper has finished, it starts the game again.

**Keeping a helper running:** whenever `install.flag` or `changes.txt` is pending and no helper is
`Busy`, the plugin's poll starts one with `-NoCheck -WaitPid <game>`. **Restart now** does the same
before quitting.

**`ModUpdater.ps1` flow:**

1. **Check and download** as today, unless `-NoCheck`. When up to date, a staged copy of the latest
   version is kept rather than deleted, since it may serve installs.
2. **Wait for the game,** if there is pending work: `install.flag`, a non-empty `changes.txt`, or
   `restart.flag`. Otherwise exit.
3. **Removals:** after the game closes, it deletes `plugins/<Key>/<Key>.dll` itself, and the folder
   if it is now empty. No download needed. Done first.
4. **Installs and updates:** if there are installs, or `install.flag`:
   - If nothing is staged, it downloads the newest release, even when that is the installed
     version.
   - It then runs `staged/Install.ps1 -GameDir … -Update -Add <installs>`.

   As a result, installing a mod while a newer release is staged also installs the update. Mods
   stay on one release, and `package.txt` stays true.
5. **Recording the outcome:** it removes the applied lines from `changes.txt`, and writes `applied`,
   meaning the release was installed, or `changed`, with `added=` and `removed=`. On failure it
   writes `error` with the usual codes. Install lines that did not apply stay, to retry next time.
6. **Restarting:** if `restart.flag` exists, it deletes it and starts the game again through `steam://rungameid/728880`, from outside the game's process tree and once the helper has exited (see Decisions). It
   does this even after an error, so the player sees the report in game.

## 7. Docs and versions

- **ModUpdater 2.0.1 → 3.0.0,** because the hot reload is removed. Bump `Plugin.Version`,
  `AssemblyVersion` and `AssemblyFileVersion`.
- **`ModUpdater/README.md`:** rewritten for the new flow. The "Updating without restarting"
  section goes.
- **`Overcooked2/README.md`:** the ModUpdater row.
- **`installer/Install.ps1`:** the header (the `-Update` and `-Add` examples) and the GraphicsPlus
  notes.

## Testing

- **`tests/CheckUpdate.ps1`** (Windows): extend it for:
  - `-Update` with a mod missing: the mod is not added.
  - `-Update -Add X`: X is added.
  - GraphicsPlus installed: it is upgraded.
  - The helper applying `changes.txt` and `restart.flag` against a fake game folder.
- **macOS:**
  - Build with `mcs` against the game's DLLs.
  - A headless probe shows the update offer, the restart dialog and the report next to the game's
    Quit dialog (screenshots and text metrics), and the Mods rows and buttons in MOD Settings.
  - The helper itself only runs on Windows.

## Not in this change

- Managing third-party mods, BepInEx or the level pack.
- Choosing an older release.
