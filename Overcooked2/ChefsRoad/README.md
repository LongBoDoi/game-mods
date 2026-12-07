# Chef's Road

Two optional modes on top of [ChefSkills](../ChefSkills/): **Chef's Road**, a story campaign with a map, bosses and unlocks, and **Heat**, which makes every level harder. Designed in **[ROAD_AND_FARM_PROPOSAL.md](ROAD_AND_FARM_PROPOSAL.md)**. Needs Chef Skills 5.2.0 or newer; without it the mod doesn't load.

## Picking a mode

On the main menu, open **Story**. Under Continue / New Game / Load Game there is a **MODE** row: each press moves it on **Normal → Heat → Chef's Road**. Then start the story as usual. Online, only the host's mode counts.

| Mode | What it does |
|---|---|
| **Normal** | The normal game (default). |
| **Heat** | Every level runs at the **Heat** set in MOD Settings → Chef's Road → Heat (0–18), with the **Twists** listed there (comma-separated names such as `RushHour, HotPans`). Heat speeds up orders, shortens their lifetimes, slows plate returns, makes food burn sooner, costs extra points per expired order, and adds open orders at Heat 4, 8 and 12. Works in any kitchen except versus. |
| **Chef's Road** | The campaign. Enter the story and start any kitchen. Before the skill screen, a map of the chapter opens. Pick the next node, and the game moves to that node's kitchen. Every level has a score target (the level's 3-star score, raised by Heat). Missing it costs Reputation; at 0 the chapter starts over. Markets sell seeds, upgrades and recipe books. Events, Rest stops, Elites (relics) and a boss with its own rule end each chapter. Tips become coins, and crops grow as you play levels. |

- **Skill unlocks belong to each chef.** On the Road, each chef starts with 10 specials (6 passives, 2 actives, 2 quirks), and the skill screen offers each chef only their own unlocked ones. A boss lets every chef pick one new skill from 3. A recipe book or an Elite's skill offer unlocks for the chef it names. A chef is recognised by Steam account plus player slot on that PC.
- **Online.** Everyone in the lobby needs Chef's Road (and the same Chef Skills); if anyone lacks it, Road and Heat are off for that level. The host's PC owns the save and decides every choice. The other PCs get a copy over the game's own connection (so with RelayNet it takes the same relay, in order with the game), cut into pieces small enough for the game's receive buffer; before that connection opens, over Steam P2P channel 8. A choice is made when every player confirms the same card; each player's cursor shows on every screen. A chef's own unlock pick waits only for that chef. If a player stops answering, the host can **hold Skip** to decide with the host's choice.
- **Save file.** The save is `BepInEx/config/chefskills.road.json` on the host's PC. It is written after every result and every shop purchase, with three backups (`.bak1`–`.bak3`). To host from the other PC, copy the file over. To start the Road over, delete it. While Road is on, story stars and high scores are not written to the story save.
- **Not tuned yet.** Prices, rewards, event numbers and the Heat curve are first guesses, all kept in `RoadTuning.cs`.

## How it plugs into Chef Skills

Chef Skills has a few hooks for this mod (`ChefSkills/RoadHooks.cs`): the screen before the skill screen, which specials each chef may pick, level knobs on the skill multipliers, the passive budget, relics, and crate stock. Each hook does nothing until Chef's Road sets it, so Chef Skills alone plays as before. Chef's Road reads Chef Skills' internals (`InternalsVisibleTo("ChefsRoad")`), so the two are released together.

## Build

`build.cmd` builds against the game and against `ChefSkills.dll` (the one `Release.ps1` just built, else the installed one), so build ChefSkills first; `build-all.cmd` does them in that order. It installs into `<game>\BepInEx\plugins\ChefsRoad`.
