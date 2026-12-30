---
name: oc2-release
description: Commit and push the Overcooked! 2 mods, write Mod Updater's "What's new" pages, build, test and publish a new Overcooked2 GitHub release (players' games install it by themselves), and delete the older Overcooked2 releases. Use when the user asks to release, publish or ship the Overcooked 2 mods, to make a new version, to clean up old releases, or to write the what's-new text. For other games' releases see "Other games".
---

# Release the Overcooked! 2 mods

A release is the tag `Overcooked2-v<version>` with two zips on GitHub. Mod Updater installs it in every player's game at the next start, so a mistake reaches everybody. The version is the newest tag's with the last number + 1, unless the user names one.

Everything goes straight to `main`; never a side branch. A request for a release covers all of it: commit, push, publish, delete the older releases. Don't ask again in between; stop only where a step says so. Asked for one part, such as the what's-new text, do that part.

The order matters: the new release is published and checked before the old ones go. Release.ps1 compares with the newest one, and players' games must always find one.

`<s>` is this skill's `scripts/`; run everything from the repo root.

| | Windows | Mac |
|---|---|---|
| Python | `.tools\oc2-python\python.exe` | `python3` |
| This release's files, `<out>` | a temporary folder; the zips go to `.release\` | `.tools/release-work/r<version>` (not in git) |
| Build, pack, publish | `Overcooked2\build-all.cmd`, `Overcooked2\release.cmd` | `build-mod.py`, `pack.py`, `publish.py release` |

## 1. Take stock

- `git fetch --tags origin` and `git status -sb`. Behind `origin/main` (the user works on two computers)? Read the local changes, commit them (step 4 says how), then `git pull --no-rebase --no-edit origin main`. In a conflict keep what both sides added. Do this before anything else: the other computer may have written what's-new rows already.
- `git status` and `git diff Overcooked2-v<previous>`: read all of it. It is both what gets committed and the source of the what's-new text. Several sessions work in this tree: make sure none is in the middle of an edit (file times).
- Raise the version of every mod whose DLL changes: `AssemblyVersion`, `AssemblyFileVersion` and the `BepInPlugin` version, all in its `src/Plugin.cs`. ModUpdater always changes, because the what's-new pages are in it. A third number is enough.
- A new mod also needs rows in `ModUpdater/src/Catalog.cs`, `installer/Install.ps1`, `installer/Install.cmd`, `Overcooked2/README.md` and the root `README.md`. The README is the text of the release on GitHub.
- If something that goes into the level bundles changed after they were built (`CustomLevels/generator`, `CustomLevels/levels`), build them again. An unchanged source gives the same bytes, so a build in a copy of the folder tells whether they are up to date.

## 2. What's new

Rows at the top of `Overcooked2/ModUpdater/src/News.cs`. Some for the coming version may be there already: check them against the diff and add what is missing. Each has the coming version, the mod's key, a picture or `null`, English and Vietnamese. In the game each row is one page; a release has about 3 to 9.

- Say what the player sees or can do now, in one to three short sentences. No code words, no file names, nothing that wasn't checked. The biggest news first, a small thing last or left out.
- If online play needs it on every PC, say "Everyone in the room needs this version."
- Name buttons, levels and skills as the game shows them in that language (`lang.tsv`, `TiengViet/mods.tsv`, `ChefSkills/src/Specials/Catalog.cs`).
- Pictures: `ModUpdater/News/<name>.jpg`, 640x360, from real screenshots. Look for existing ones in `.tools/*-work` before starting the game. Before and after side by side works well for a fix.
- `python3 Overcooked2/tools/langtable.py sync ModUpdater`, fill in both Chinese columns in `ModUpdater/lang.tsv`, then `langtable.py check` for all mods.
- Rows of releases older than the last 5 come out, with their pictures (Release.ps1 does it on Windows).

## 3. Build and check

**Windows** (PowerShell; builds every mod into `<out>\dll` and leaves the installed game alone):

```powershell
$env:OC2_BUILD_OUT = '<out>\dll'; New-Item -ItemType Directory -Force $env:OC2_BUILD_OUT | Out-Null
.\Overcooked2\build-all.cmd
powershell -NoProfile -ExecutionPolicy Bypass -File Overcooked2\tests\CheckNews.ps1 -PluginPath "$env:OC2_BUILD_OUT\ModUpdater.dll"
Remove-Item Env:\OC2_BUILD_OUT
```

The checks look for the game in `E:\Steam`; elsewhere add `-GameDir`. CheckLevelBrowser and CheckUpdate run here too.

**Mac**: `python3 <s>/build-mod.py <Mod> <out>/dll` for every changed mod. `pack.py` stops if one is missing. Exceptions:

- LevelBrowser: `.tools/dotnet/dotnet build` with `-p:GameDir`, `-p:ManagedDir` (`Overcooked2.app/Contents/Resources/Data/Managed` in the game), `-p:OutDir` and `-p:BaseIntermediateOutputPath`.
- A mod whose folder changed but none of its sources, resources or references: put its old DLL from the previous zip into `<out>/dll`.

Then the checks of the mods that changed, against the new DLLs:

```bash
export DOTNET_ROOT="$PWD/.tools/dotnet" PATH="$PWD/.tools/dotnet:$PATH" TEMP=<temp folder> TMPDIR=<temp folder>
.tools/pwsh/pwsh -NoProfile -File Overcooked2/tests/CheckNews.ps1 -GameDir "$PWD/.tools/lang-work/wingame" -PluginPath <out>/dll/ModUpdater.dll
```

The same way: CheckChefSkills, CheckSlotPicker, CheckTiengViet, CheckShownTexts (TiengViet.dll). Without a DLL: CheckEmoteSync, `UIFixes/probe/check.sh`, `ChefBots/probe/sync.sh`. CheckUpdate (the installer) runs with `sh Overcooked2/ModUpdater/pwsh.sh Overcooked2/tests/CheckUpdate.ps1 -Installer <stage>/files/Install.ps1` after packing, once as it is (Mac) and once with `-Windows`. A failed check stops the release.

## 4. Commit, push, pack

Commit **every** change `git status` shows, in all folders, one commit per game. Message: `Overcooked! 2: ` (or the other game) and what changed for the player, by mod.

The repo is public, so read the new files first. Logins, personal names or paths, decompiled game code, other people's mods and temporary files stay out: leave them uncommitted or add them to `.gitignore`, delete nothing, and tell the user.

Then `git push origin main`, and `git status -sb` must show a clean tree that is neither ahead nor behind.

**Windows**: `.\Overcooked2\release.cmd -DryRun` builds, and lists every file as same, CHANGED, NEW or REMOVED against the previous release. "News.cs has nothing new" or an unexpected file stops the release; "not bumped" means step 1 missed a version.

**Mac**: `python3 <s>/pack.py <version> <out>/dll <zip of the previous release> <out>` packs what is committed and pushed, and lists every file as same, changed, new or removed. Read that list: anything unexpected in it stops the release.

## 5. Start it once

Mac only. There is no script for this on Windows: skip it there and say so in step 7.

`<s>/smoke.sh <out>/stage <steps file> <previous version> [seconds]`, as a background command and with no build beside it, starts a private copy of the game with the packed release: no window, no sound, lowest priority. It refuses while the user's game is open. Steps are explained in the oc2-custom-level skill (`references/probe.md`):

```
1|ENGAGE:One|
15||news1
1|CLICK:decline|
4||news2
1|CLICK:cancel|
4||menu
1|PLAIN|
2|LOAD:s_floatingmarket_3|
30|GRID;MENU|kitchen
5|QUIT|
```

One `CLICK:decline` and photo per further page. Look at every page in `.tools/release-work/smoke-out/`: text cut off, picture wrong, page count. In `LogOutput.log` look for `[Error` lines that the last release didn't have, and `bad=0`. Then delete `.tools/release-work/smoke-game/` (9.5 GB).

## 6. Publish

**Windows**: `.\Overcooked2\release.cmd <version> -Yes`. With `-Yes` it asks nothing, not even about missing what's-new rows, so only after a good dry run. It may commit and push by itself (version numbers, old what's-new rows).

**Mac**: `python3 <s>/publish.py release <version> <out>` creates the tag and the release, uploads both zips and checks them.

Then delete the older releases:

```
<python> <s>/publish.py prune <version> <folder>
```

It saves the files of every older Overcooked2 release in the folder (`.release` on Windows, `.tools/release-work/old` on the Mac), then deletes the release. It refuses when `<version>` isn't the newest or lacks a zip: then repair the new release first. The last line lists what is left: one Overcooked2 release, and those of the other games, which are their only downloads and stay. Git tags stay too, because the next version number comes from them.

`publish.py` uses the login git has saved (`gh` answers 401) and never prints it. `delete <folder> <tag>...` deletes single releases that are already saved. After a change to it, run `<s>/test_publish.py`.

## 7. Tell the user

The link, what's new in a few lines, which old releases were deleted and where their files are, what was left out of the commit, what wasn't tested (usually Windows, online play, more than one real player), and whatever is still open. Update the memory notes that say "not released".

## Other games

`Release.ps1` in the repo root releases every other game on Windows. On the Mac there is no script for them. Say so when another game has unreleased changes, rather than releasing it along.
