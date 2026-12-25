---
name: oc2-release
description: Commit and push the Overcooked! 2 mods, write Mod Updater's "What's new" pages, and build, test and publish a new Overcooked2 GitHub release (players' games install it by themselves). Use when the user asks to release, publish or ship the Overcooked 2 mods, to make a new version, or to write the what's-new text. For other games' releases see "Other games".
---

# Release the Overcooked! 2 mods

A release is the tag `Overcooked2-v<version>` with two zips on GitHub. Mod Updater installs it in every player's game at the next start, so a mistake reaches everybody. The version is the newest tag's with the last number + 1, unless the user names one.

Everything goes straight to `main`; never a side branch. Publish only when the user asked for a release.

On Windows, `Overcooked2\release.cmd` does steps 3, 4 and 6. On the Mac, use the scripts in this skill's `scripts/` (`<s>` below), from the repo root. They keep their files in `.tools/release-work/` (not in git); `r<version>` there is this release's folder, `<out>` below.

## 1. Take stock

- `git status` and `git diff Overcooked2-v<previous>`: read all of it. It is both what gets committed and the source of the what's-new text. Several sessions work in this tree: make sure none is in the middle of an edit (file times, `HANDOFF.md`).
- Raise the version of every mod whose DLL changes: `AssemblyVersion`, `AssemblyFileVersion` and the `BepInPlugin` version, all in its `Plugin.cs`. ModUpdater always changes, because the what's-new pages are in it. A third number is enough.
- A new mod also needs rows in `ModUpdater/Catalog.cs`, `installer/Install.ps1`, `installer/Install.cmd`, `Overcooked2/README.md` and the root `README.md`. The README is the text of the release on GitHub.
- If something that goes into the level bundles changed after they were built (`CustomLevels/lvgen`, `build_market.py`, the layouts), build them again. An unchanged source gives the same bytes, so a build in a copy of the folder tells whether they are up to date.

## 2. What's new

Rows at the top of `Overcooked2/ModUpdater/News.cs`, each with the coming version, the mod's key, a picture or `null`, English and Vietnamese. In the game each row is one page; a release has about 3 to 9.

- Say what the player sees or can do now, in one to three short sentences. No code words, no file names, nothing that wasn't checked. The biggest news first, a small thing last or left out.
- If online play needs it on every PC, say "Everyone in the room needs this version."
- Name buttons, levels and skills as the game shows them in that language (`lang.tsv`, `TiengViet/mods.tsv`, `ChefSkills/Specials/Catalog.cs`).
- Pictures: `ModUpdater/News/<name>.jpg`, 640x360, from real screenshots. Look for existing ones in `.tools/*-work` before starting the game. Before and after side by side works well for a fix.
- `python3 Overcooked2/tools/langtable.py sync ModUpdater`, fill in both Chinese columns in `ModUpdater/lang.tsv`, then `langtable.py check` for all mods.
- Rows of releases older than the last 5 come out, with their pictures (Release.ps1 does it on Windows).

## 3. Build and check

`python3 <s>/build-mod.py <Mod> <out>/dll` for every changed mod. `pack.py` stops if one is missing. Exceptions:

- LevelBrowser: `.tools/dotnet/dotnet build` with `-p:GameDir`, `-p:ManagedDir` (`Overcooked2.app/Contents/Resources/Data/Managed` in the game), `-p:OutDir` and `-p:BaseIntermediateOutputPath`.
- A mod whose folder changed but none of its sources, resources or references: put its old DLL from the previous zip into `<out>/dll`.

Then the checks of the mods that changed, against the new DLLs:

```bash
export DOTNET_ROOT="$PWD/.tools/dotnet" PATH="$PWD/.tools/dotnet:$PATH" TEMP=<temp folder> TMPDIR=<temp folder>
.tools/pwsh/pwsh -NoProfile -File Overcooked2/tests/CheckNews.ps1 -GameDir "$PWD/.tools/lang-work/wingame" -PluginPath <out>/dll/ModUpdater.dll
```

The same way: CheckChefSkills, CheckSlotPicker, CheckTiengViet, CheckShownTexts (TiengViet.dll). Without a DLL: CheckEmoteSync, `UIFixes/probe/check.sh`, `ChefBots/probe/sync.sh`. CheckUpdate (the installer) needs Windows.

## 4. Commit, push, pack

Commit everything that belongs to the work, not `HANDOFF.md` or temporary files. The repo is public: no personal names, paths or logins in the diff. Message: `Overcooked! 2: ` and what changed for the player, by mod. Then `git push origin main`.

`python3 <s>/pack.py <version> <out>/dll <zip of the previous release> <out>` packs what is committed and pushed, and lists every file as same, changed, new or removed. Read that list: anything unexpected in it stops the release.

## 5. Start it once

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

`python3 <s>/publish.py release <version> <out>` creates the tag and the release, uploads both zips and checks them. It uses the login git has saved (`gh` answers 401) and never prints it.

Old releases stay. Only when the user asks: `publish.py delete <folder> <tag>...` deletes releases whose files are saved in the folder unchanged; git tags stay, and so does the newest release of every game.

## 7. Tell the user

The link, what's new in a few lines, what wasn't tested (usually Windows, online play, more than one real player), and whatever is still open. Update the memory notes that say "not released".

## Other games

`Release.ps1` in the repo root releases every other game on Windows. On the Mac there is no script for them. Say so when another game has unreleased changes, rather than releasing it along.
