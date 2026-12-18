# Tiếng Việt (Overcooked! 2)

Plays Overcooked! 2 in Vietnamese, together with every mod in this collection, and adds a language
menu to the game: English, Vietnamese, Simplified or Traditional Chinese, without changing Steam.

## Using it

Open **Settings → Game Settings** (Cài đặt → Cài đặt trò chơi). The first row is
**LANGUAGE** (**NGÔN NGỮ (LANGUAGE)** while Vietnamese is on): press left/right, or click the arrows, to
choose one of:

- **English**: the game in English, whatever language Steam is set to. The mods in this collection
  show English too.
- **Tiếng Việt**: everything below.
- **简体中文 / 繁體中文**: the game in Simplified or Traditional Chinese, from the game's own text
  (it carries all its languages and picks one by asking Steam; the mod gives its answer
  instead), whatever language Steam is set to. The mods in this collection show their own text
  in that Chinese too.
- **Default (Steam)**: the game in the language Steam has for it, with nothing from this mod: no
  translations, no font changes, just as if TiengViet were not installed. The mods in this
  collection follow the game's language when it is Chinese, show Vietnamese if the game is in
  English and the Steam client is in Vietnamese, and English otherwise (French, German, Japanese
  and the game's other languages included). Only this row stays, so you can switch back.

Each language is named in its own words, so a player can find theirs whatever is on screen, and
the row's title keeps "(Language)" after it in Chinese and Vietnamese.

The change happens straight away and is saved at once. The screen's Save/Cancel buttons only
cover the game's own options, so Cancel does not undo it.

The default is **Default (Steam)**: a fresh install changes nothing until you pick a language in
this row. A config that already has a language keeps it.

A few things the game sets up once per scene in its own language, such as some logos, catch up
at the next scene.

What changes:

- **The game**: all 1,357 texts the game shows from its text tables are translated: menus,
  settings, level names, tutorials, the story dialogue, DLC and seasonal content, and credit titles.
  Most text on screen redraws in the new language when you switch. A few texts the game builds
  from several pieces, such as score lines, switch the next time the game rewrites them.
- **The mods in this collection**: ChefSkills (the skill screen, all 112 special skills, the
  skill bar and its status chips), EmoteSync, LevelBrowser, RelayNet, GraphicsPlus, ModUpdater, SlotPicker, ChefCam, ChefBots and LastFrontier
  all follow the same choice. Each mod shows its own text in English, Vietnamese or Chinese to
  match.
- **Titles**: the game's title font (Naughty Squirrel) has letters such as é and â, but not the
  Vietnamese letters with a hook, a dot below or a horn (ả, ạ, ơ, ư, ộ…). Unity would fill in only
  the missing letters from another font, leaving one word in two typefaces. So while Vietnamese is
  on, every title with words in it is drawn in the font chosen in the `TitleFont` setting; a row
  of tabs or buttons then shares one typeface. By default that is the game's own font with the
  missing letters added (see [The game's title font in Vietnamese](#the-games-title-font-in-vietnamese)),
  so titles look exactly as they do in English. Numbers and symbols, such as timers and scores, keep
  the game's font. With another font chosen: each font sits its letters at a different height in the line, so a swapped
  title is moved up or down until its capitals are where the game's font would put them, in the
  middle of their banner or button. With English chosen, only a title that needs one of those letters switches. A
  one-line label that the wider font would push onto a second line is shrunk just enough to fit,
  down to 70% of its size. Everything goes back to the game's font and sizes when you switch to
  Default (Steam).
- **Other mods' dialog texts**: a few texts that third-party mods show on the game's dialogs are
  translated too, such as DIYChef's "Invalid default chef" warning (see the end of `vi.tsv`).
- **MOD Settings and Arcade MOD (HostTools)**: MOD Settings' own buttons, every Arcade MOD text
  (its settings, panels and dialogs: 580 texts), and the setting names and descriptions of the
  other installed mods, from `mods.tsv` (see below).

Other mods' own texts (the last two points) have Vietnamese only. In Chinese and English those
mods show their own words, in the languages they have (MOD Settings and Arcade MOD follow the
game's language themselves); a mod worded only in Chinese shows the English from `mods.tsv` in
English.

It only changes what you see on your own PC. Other players can use any language, with or without
the mod.

## Settings

`BepInEx\config\com.manhl.overcooked2.tiengviet.cfg`:

| Setting | Default | |
|---|---|---|
| `Language` | `GameDefault` | `English`, `Vietnamese`, `Chinese` (Simplified), `ChineseTraditional`, or `GameDefault` (Default (Steam): the mod changes nothing); the same setting as the in-game row |
| `TitleFont` | `NaughtySquirrel` | Font for titles and buttons: `NaughtySquirrel`, the game's own with the Vietnamese letters added on your PC; `Coiny`, `Grandstander` (Black), `Baloo2` (ExtraBold), `Nunito` (Black), `PaytoneOne`, `FiraSans` (ExtraBold), all built into the mod; `SegoeUI` (Bold, from Windows); or `GameFont`, the game's own as it is, which lacks Vietnamese letters. A dropdown in MOD Settings; a change shows at once |

The built-in fonts are in `fonts/` with their licences (SIL Open Font License 1.1). Unity 2017
cannot load a font file at runtime, so `tools/fonts.py` packs them into `fonts.bundle`, an asset
bundle made from the game's own font bundle, and `build.cmd` builds that into the DLL. Baloo 2,
Grandstander and Nunito are fixed-weight copies of their Google Fonts variable fonts. A taller
font can make a one-line label clip; such a label is shrunk to fit its box like a too-wide one.

### The game's title font in Vietnamese

Naughty Squirrel (StudioTypo) is a commercial font, so the mod does not carry it, changed or not.
Instead, `VietGlyphs.cs` adds the missing letters on your PC, from the copy inside your game, the
first time a title needs one. It reads the font out of the game's font bundle
(`StreamingAssets\Windows\bundle22`, or `StreamingAssets/OSX/bundle22` in the Mac game) and adds
94 letters made from the font's own parts:

- **The font's own accents**: grave, acute, tilde, the hat of â/ê/ô and the breve of ă, cut
  from the letters that already have them (à, á, ã, â, ă…), and set where the font sets them.
- **The hook above (ả)**: the top of its question mark, a little taller than its acute.
- **The dot below (ạ)**: its dot accent, at 80%.
- **The horn (ơ, ư)**: its apostrophe at half the letter's height, the round end above the
  letter's right shoulder and the tail running down into it.
- **Stacked tones**: the acute, grave and hook go beside the hat on its right, as in Vietnamese
  typesetting; the tilde goes on top. Both are 80% size.

The letters the font already has are copied unchanged, so English text is identical. The result is
kept in `BepInEx\cache\TiengViet\title-vi.otf` and made again when the game's bundle or the mod's
letters change. Unity 2017 cannot load a font file, so it is copied into `title.bundle.lz4`, a
bundle built into the DLL by `tools/fonts.py`. That bundle holds the game's Header_Font asset
with the same metrics and fallbacks, and empty room in place of the font file. If anything
fails, the log says why and titles use Coiny instead.

`tests\CheckTiengViet.ps1` makes the font from the installed game, so it notices if a game update
moves or changes it.

### The body font

The game's body font (Body_Font, Carlito Bold 1.103) draws the capitals **Ậ, Ệ and Ộ** with
the dot below but without the hat, so BẬT reads BẠT and MỞ RỘNG reads MỞ RỌNG (the current
Carlito, 1.104, has the same fault). A text in that font with one of those letters is drawn in
`fonts/TiengVietBody-Bold.ttf` instead: Carlito Bold with the three letters rebuilt from its own
Ạ/Ẹ/Ọ and the hat of Â/Ê/Ô, and the game copy's line metrics, so nothing else changes.
`tools/carlito.py` makes it (it needs fontTools); Carlito's licence reserves its name, so the
repaired copy is called TiengViet Body.

MOD Settings (OC2ModSettings) copies its font from the game's titles and stops working if that
font isn't the game's own. TiengViet gives it the game's title font, so its pages keep working
and are fixed up like any other text.

The game asks Steam for its language each time it looks up a text (`Localization.GetLanguage`),
and keeps every language's text loaded. TiengViet answers with the language chosen, so it is that
language on any Steam language; **Tiếng Việt** answers English, so a text the Vietnamese table
lacks falls back to English. With **Default (Steam)** the answer is left alone, and the language
slot below is left empty. MOD Settings and Arcade MOD ask the same question, so they follow too,
in the languages they have.

When Mod Updater 2.x loads a new version into the running game (3.0 and later restart the game instead), the new copy reuses the font bundle
the old copy opened (Unity opens a bundle only once), puts back and swaps again the titles the
old copy swapped, and points the existing LANGUAGE row at its own setting.

## How the mods follow it

TiengViet writes the chosen language's code into one AppDomain slot,
`com.manhl.overcooked2.language`: `en`, `vi`, `zh-CN` or `zh-TW` (nothing for Default (Steam)).
Each mod in the collection has a small `Lang.cs` that reads that slot when it builds text,
through `Lang.T("English", "Tiếng Việt")`. English and Vietnamese are written in the code; the
Chinese comes from the mod's `lang.tsv`, built into its DLL, by the English text, and a text the
table lacks shows in English. No mod references another, so each one still works on its own.
When the slot is empty (Default (Steam), or TiengViet not installed) every mod follows the
game's own language when it is Chinese, shows Vietnamese if the game is in English and the Steam
client is in Vietnamese (Steam can never give the game itself Vietnamese, as the game does not
offer it), and English for any other language. The client's
language is read from Steam once Steam is running, and before that from the setting Steam keeps
in the registry (`HKCU\Software\Valve\Steam\Language`).

To make a new mod follow the setting, copy any mod's `Lang.cs`, change its namespace, and wrap
each visible string in `Lang.T(...)`, or `Lang.F("… {0} …", "… {0} …", value)` for a sentence
with parts that change (never join translated pieces of one sentence). Read the value when text
is built rather than caching it, because the player can switch languages mid-game. Then add the
table (`/resource:"%~dp0lang.tsv",<Mod>.lang.tsv` in `build.cmd`) and fill it:

```
python -I Overcooked2\tools\langtable.py sync <Mod>     add rows for new texts
python -I Overcooked2\tools\langtable.py check          missing cells, {0} parts that don't match
python -I Overcooked2\tools\langtable.py export <Mod> zh-CN zh-CN.tsv   one language, to translate
python -I Overcooked2\tools\langtable.py import <Mod> zh-CN zh-CN.tsv
```

The tool finds a text by the English literal at `Lang.T`, `Lang.F`, `Lang.Both`, `Lang.BothF`,
`Lang.Part`, `Lang.Key` or `Lang.En` (which only marks English kept in a data table), or
anywhere between a `// lang-keys` and a `// lang-keys end` comment.

A mod's settings are worded once, when it loads, so write each setting's name and description
as `Lang.T("English", "Tiếng Việt")`: the description as the `ConfigDescription`'s text, the name
as the `DispName` of a `ConfigurationManagerAttributes` tag (a setting without one is shown by its
raw key, such as `DirectConnection`, in every language). The section stays English in the config
file whatever the language, so write it as `Lang.Key("General", "Chung")`, which returns the
English and keeps the Vietnamese. MOD Settings then shows all three in the new language after a
switch: TiengViet asks each mod of the collection to reword its own (`Lang.Reword`, which every
mod leaves in the AppDomain slot `com.manhl.overcooked2.reword`), and TiengViet's own two
settings the same way. The `OwnSetting` rows in `mods.tsv` (below) do the same between English
and Vietnamese for older versions of the mods.

## The translation table

`vi.tsv` holds one line per game text: `Tag<TAB>English<TAB>Vietnamese`. The English column is
only a reference for whoever edits the file. Keep `[NAME]`-style placeholders, `<quad …/>` and
`<key …/>` markup, and `[A]`/`[B]`/`[X]`/`[Y]` button markers exactly as they are in the English. A
`\n` is a line break. The table is built into the DLL, so rebuild the mod after editing it.

After a game update, compare the table with the game's current text:

```
.tools\oc2-python\python.exe -I Overcooked2\TiengViet\tools\table.py check "E:\Steam\steamapps\common\Overcooked! 2"
```

It lists untranslated tags, tags the game dropped, texts whose English changed since they were
translated, and placeholders that no longer match.

### Other mods' texts

`mods.tsv` holds `Source<TAB>Key<TAB>English<TAB>Vietnamese`, in C# escape form (`\n` is a line
break):

- `ModSettings`: MOD Settings' labels, by the name of its own text (Title, Close, Refresh…).
- `HostTools`: Arcade MOD's texts, by the key of its own table (its `Language.cs`). It has its
  own Chinese/English/Korean/Japanese table and follows the game's language; TiengViet answers
  its lookups in Vietnamese and adds the Vietnamese to its table, so choice settings still
  match.
- `Setting`: names, sections and descriptions of other mods' settings as MOD Settings shows
  them, matched by their exact words: the Key column when the mod words a setting only in
  another language (Chinese), so English shows the English column, else the English column
  (Key empty). Left alone on Default (Steam).
- `OwnSetting`: the same for this collection's mods. They word their settings with `Lang.T`
  when they load, so these work both ways: after a switch a Vietnamese wording turns back into
  the English, and on Default (Steam) they follow Steam's language like the mods do.
- `Text`: words other mods put on screen themselves, with no text table to hook (DIY level and
  chef tools, the recipe viewer, plugin names in MOD Settings…). Each string is matched where
  every text reaches the screen: uGUI `Text.text` (the game's `T17Text` too, but not what the
  player types into an input field), IMGUI's `GUIContent.Temp` and `GUIContent` constructor
  (every `GUI`/`GUILayout` call that takes a string; not text fields), and the game's lookup
  of a quoted tag (`"\"words\""`, which mods use on the game's dialogs). Key is the words as the
  mod shows them when they are not the English column (Chinese-only), else empty.
  `{0}`…`{9}` stand for parts that change, such as numbers and names; a pattern needs three
  fixed letters at its start or end, and each part is looked up again on its own. After a
  switch, uGUI texts already on screen are turned too; IMGUI is drawn again every frame.
  Nothing is changed on Default (Steam).

The rows cover the other mods installed alongside this collection: MOD Settings, Arcade MOD
(HostTools, including its settings page, which MOD Settings is handed in English with raw
section keys), DIYLevel and its Ingredient Splitter module, DIYLevel FastInit, DIYLevel
Experience Optimization, DIYLevel Search, Long Message Fix, the W and Young level loaders, DIYChef
FastInit, Throw Any, Recipe Viewer, HUD Customization (its settings and in-game HUD editor), and
the plugin names of Clean Plates, Music Sync, Plate Partial Plating, Skip Loading, XH Horde Door
Menu and the W loader's DebugLog (which show nothing else). HUD Customization hands MOD Settings
its own English labels, which take the place of the setting names TiengViet gives MOD Settings, so
its settings are `Text` rows, matched where MOD Settings draws them.
Not covered: player and level-pack content (names, authors), text a mod truncates to fit before
showing it, and messages shaped like `{0}: {1}` (a name and a .NET error), which no pattern can
tell apart.

With BepInEx's disk log at `Debug`, each text MOD Settings shows that has no row is logged once
as `No Vietnamese for MOD Settings text`.

MOD Settings and Arcade MOD relabel themselves only when the game's language changes, so
TiengViet tells them to look again when you switch. A mod that is not installed, or changed its code, keeps its own
words.

## Building

```
TiengViet\build.cmd            build and install into the game
TiengViet\build.cmd deploy     also copy into the game (game closed)
powershell -NoProfile -File tests\CheckTiengViet.ps1
```

`CheckTiengViet.ps1` checks that everything the mod reaches by name in the installed game still
exists: the Harmony targets and the private fields it reads. It also checks the plugin GUID and
the table built into the DLL.

For the Steam Mono build (Unity 2017, 32-bit, BepInEx 5 x86).
