# Handoff

> Generated: 2026-12-25 17:30 (+07)
> Project: game-mods, folder `Overcooked2/` (Overcooked! 2 mods, BepInEx 5.4.23.2, Unity 2017.4.8 with Mono)
> Session summary: built Train Street Market, the third level of the set "Markets of Vietnam", made it right in four languages and fixed the last untranslated names the user had been told about. Installed on this Mac, nothing committed or released.

For the next session; delete this file when its steps are done.

**Everything described here except this file is uncommitted.** It exists only in the working tree of the Mac it was made on, and in the game installed there. A fresh clone or another computer has neither the level nor the fixes until that work is committed and pushed.

Paths are from the repo root. `<game>` is `~/Library/Application Support/Steam/steamapps/common/Overcooked! 2`, `<lang>` is `.tools/level-work/trainstreet/lang` (not in git).

## Goal

The user asked for "another level in the Vietnamese Market level set", then "Make sure the level supports all 4 configured languages too" (English, Vietnamese, Simplified and Traditional Chinese), then "Fix the remaining untranslated names too". End state: the level is played and fair, every name on screen is in the chosen language, and it reaches the user's friends in a release. The level and the names from the user's list are done. Left are three wrong texts found by the last review, the tests only people can do, and commit and release when the user asks.

## Current State

**Working (checked):**
- Train Street Market: scene `s_floatingmarket_3`, key `FloatingMarket_3`, set version 1.4.0. The installed set equals the built one (`diff -r`). In the real game: grid, menu and places report `bad=0`, an order was served, menus, search, loading, pause and results are right in all four languages.
- Four bots played a full round: 17,260 points, 153 dishes, 0 expired. Stars for 4 players: 9,750 / 11,700 / 13,500 / 15,000. The stars for 1 to 3 players come from the offline simulation only.
- Pocket and Pack Mule show pictures of the food instead of English names. The recipe viewer's messages after dragging a card no longer name the dish. Seen in the real game in all four languages.
- Installed in `<game>/BepInEx/plugins`: ChefSkills 5.2.14 and TiengViet 1.3.1, both built from the current sources. `CheckTiengViet.ps1` 739, `CheckShownTexts.ps1` 36, `CheckChefSkills.ps1` 3126 checks passed; text cases 114, bad 0.

**Wrong (found by reading code, none seen on screen yet):**
1. DIYChef FastInit's chef grid shows the game's internal English chef names ("Black cat", "FemalePirate", "Male Asian") in every language.
2. Arcade MOD's theme names keep the old language after a switch between English and Vietnamese, until the level list changes or the game restarts.
3. Last Frontier's travel message reads "local.0 set out for ." offline and "<Steam ID>.0 set out for ." online; "The team arrived at ." lacks the place too. Older bug, in every language.

**Not checked:** the last six rows of `mods.tsv` (Null, Campaign, None, 无边距, Hardhat, Wizardhat) passed the text cases but were not seen in the game. No person has played the level for the stars. Online play, four human players and Windows are untested.

The user was offered two sessions with buttons: "Translate chef names in the chef picker" (1 and 2) and "Fix Last Frontier's travel message" (3). Check `git diff` on the files below first: one may already have done it.

## Files in Play

| File | Why it matters |
|---|---|
| `Overcooked2/TiengViet/ModTexts.cs` | hooks into other mods' texts: `Patch` (line 106), `Hook` (140), `RecipeUnnamed` (192, the pattern to copy for 1), `WordHostTools` (315, the place for 2) |
| `Overcooked2/TiengViet/mods.tsv` | the translations: `Text`, Shown, English, Vietnamese, zh-CN, zh-TW, separated by tabs |
| `Overcooked2/TiengViet/ShownTexts.cs` | how `Text` rows match (exact first, then `{0}` patterns) |
| `Overcooked2/LastFrontier/Game/Frontier.cs` | lines 456-459: the travel message (3) |
| `Overcooked2/CustomLevels/lvgen/trainstreet.py` | the level: menu, areas, `BOTS`; layout in `trainstreet.txt`, dishes in `looks_trainstreet.py`, scenery in `oldquarter.py`, `railway.py`, `citizens.py` |
| `Overcooked2/CustomLevels/lvgen/menu.py` | `TOP`, `SHARE` and `stars()`: how hard the stars are |
| `Overcooked2/CustomLevels/build_market.py` | builds the whole set; `VERSION` |
| `Overcooked2/CustomLevels/trainstreetmarket-map.html` | the kitchen map for the user |
| `Overcooked2/ModUpdater/News.cs` | three rows for 5.7.22 (line 37 on) |
| `<lang>/run.sh`, `live.sh`, `Probe.cs`, `steps-*.txt` | the names test in the real game |
| `<lang>/textcheck/` | text cases without the game (`T.cs`, `cases4.txt`) |
| `<lang>/ref/` | decompiled third-party code to read: `chefinit` (DIYChef FastInit), `arc3` (Arcade MOD), `Overcooked2RecipeViewer`, `OC2DIYLevel`. Never commit it |

## What Has Been Tried (and Why It Failed)

- **Ingredient names in Pocket and Pack Mule as text:** the game has no translated ingredient names, only object names in English. Solved with pictures (`Carrying.cs`, `PictureOf`).
- **A new picture list for the skill bar every time:** the chip popped and flashed whenever anything changed. `SpecialRuntime.SetStatus` now keeps the old list when the pictures are the same.
- **Plain `Text` rows for the chef names:** not done on purpose. They match any text on screen and would also rename players called Mike, Bear or Shark. It needs the hook in step 1.
- **Chinese words by guess:** a reviewer proposed 战役模式 for Campaign; the game's own menu says 故事模式. Take words from the game's screens.
- **Reading exact words from tool output:** a proxy shortens and rewords command output, which put a wrong English sentence into a row. Write to a file and use Read.
- **Loading a level twice in one test:** the second start left an old POCKET bar on top of the next skill's. Test each skill in a freshly loaded level.
- **The old probe script in the player's own game folder:** it took over the game when the user opened it. `CustomLevels/probe/run.sh` now plays in a private copy.

## Current Best Theory

1. **Chef names:** `OC2DIYChef.ChefGridEntry.Label` is `Avatar.HeadName` without `Chef_`, with `_` as a space. A postfix on `get_Label` that looks up `"Chef: " + name` and keeps the result only when a row was found translates the names and touches nothing else. Arcade MOD has Simplified Chinese names for all 61.
2. **Theme names:** `HostUtilities.LevelSelector` clears its name caches only when the static string `cachedDisplayLanguage` differs from the current code, which is `en-us` for both English and Vietnamese. Setting that field to null at the end of `WordHostTools` clears them. Open question: whether touching the type that early runs its static constructor too soon.
3. **Travel message:** `Core/Actions.cs:649` calls `FeedLog.Push(w, "arrived", who, to, "", 0)`, so the place is in `f.a`, but `Frontier.cs` reads `f.b`. `f.who` is a player key, not a name.

## Next Steps

1. **Chef names** in `Overcooked2/TiengViet/ModTexts.cs`: after line 130 add `Hook(harmony, AccessTools.TypeByName("OC2DIYChef.ChefGridEntry"), "get_Label", "ChefName");` and a postfix like `RecipeUnnamed`. Add 61 rows `Text<TAB><TAB>Chef: Black cat<TAB>Mèo đen<TAB>黑猫<TAB>黑貓` to `mods.tsv`. The names are in `<game>/BepInEx/plugins/OC2DIYChef-FastInit/official-all.txt`, the Simplified ones in `<lang>/ref/arc3/HostUtilities__CustomizationDefaultChef.cs` from line 1729.
2. **Theme names** in the same file: at the end of `WordHostTools` set the static field `cachedDisplayLanguage` of `HostUtilities.LevelSelector` to null, skipped if it isn't found.
3. **Travel message** in `Overcooked2/LastFrontier/Game/Frontier.cs`, instead of lines 456-459 (compiled in a scratch copy, not seen in the game; `lang.tsv` needs no change):

   ```csharp
                   case "arrived":
                       if (f.who == "") return Lang.F("The team arrived at {0}.", "Cả đội đã đến {0}.", LastFrontier.Game.Stations.SceneName(f.a));
                       PlayerInfo chef = Players.All().Find(p => p.key == f.who);   // null: that player has left the room
                       return chef == null ? null : Lang.F("{0} set out for {1}.", "{0} đã lên đường tới {1}.", chef.name, LastFrontier.Game.Stations.SceneName(f.a));
   ```
4. **Build and check:**

   ```bash
   python3 .tools/release-work/build-mod.py TiengViet <outdir>
   L=.tools/level-work/trainstreet/lang/textcheck; MONO_PATH="$PWD/$L/lib" mono $L/T.exe <outdir>/TiengViet.dll $L $L/cases4.txt
   export DOTNET_ROOT="$PWD/.tools/dotnet" PATH="$PWD/.tools/dotnet:$PATH" TEMP=<outdir> TMPDIR=<outdir>
   .tools/pwsh/pwsh -NoProfile -File Overcooked2/tests/CheckTiengViet.ps1 -GameDir .tools/lang-work/wingame -PluginPath <outdir>/TiengViet.dll
   ```
   The same for `CheckShownTexts.ps1`.
5. **See it in the game:** in the background `TV=<outdir>/TiengViet.dll <lang>/run.sh 700`, then `<lang>/live.sh "0|ENGAGE|" "12|LANG:Vietnamese|"` and so on; steps are `seconds|ACTION;ACTION|photo`. Include the six unseen rows. End it with `touch <lang>/stop`.
6. **Install** while the player's game is closed (`pgrep -f "common/Overcooked! 2/Overcooked2.app"` finds nothing): copy the DLL to `<game>/BepInEx/plugins/TiengViet/`, then `cmp`.
7. **After the user has played the level:** read their score in `PointsRecord/records.json`. If the stars are off, change `TOP` or `SHARE` in `lvgen/menu.py` and rebuild the set with `build_market.py`.
8. **Commit and release only when the user asks.** Raise ModUpdater to 3.2.1 (`Plugin.cs` lines 9 and 38). Build, pack and publish as in the memory note "Release from the Mac".

## Key Constraints

- Commit or push only when asked, straight to `main`. The repo is public: no personal names or paths.
- Several sessions work in this tree. Uncommitted changes to ChefBots, UIFixes, SlotPicker, LastFrontier, the installer, `Release.ps1`, `tests/CheckUpdate.ps1` and Highland Market's barbecues belong to others.
- Tests run in the background, without window or sound, at the lowest priority, never in the player's own game folder. Never close the user's game.
- Never Harmony-patch Arcade MOD's own methods; reading and writing its fields is fine.
- "Default (Steam)" must change nothing.
- The stars, the fourth too, stay a bit below what the bots score (`TOP = 0.9`).
- Install nothing on the system. Art is made in code. Visuals for the user are one local HTML file, never online.
- Friends don't have set 1.4.0 yet: no online play in the markets before a release.
