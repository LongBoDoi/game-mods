# Learning from the pack's levels

**All installed levels are the training material, every time.** The pack grows and sets get updated, so never work from this page alone: read the pack as it is now.

    P=.claude/skills/oc2-custom-level/scripts
    $P/py $P/study_levels.py <scratch folder>/levels.tsv     # every level, half a minute
    $P/py $P/study_levels.py s_pear_8 manhan1                # maps, crates, menus of single levels

1. Run it over all levels. It prints the usual numbers for each size of menu, a line `new since the lessons`, and any level it could not read.
2. Read the whole table, not only the top. Pick out every level near yours in menu size, theme, number of players or mechanic, and look at the maps of all of these, at least ten.
3. Look at the map of **every** new level and add what it teaches to this page. Then add its `set/scene` to `known-levels.txt`, one a line. (An updated set has another folder name, so its levels count as new again.)
4. Where the numbers of today's run differ from the ones here or in layout.md, today's count: correct the page.
5. Write down for yourself which levels each decision came from, and name the main ones to the user at the end. Learn from them, don't copy a map, a menu or a name.

Columns that need a word: `own` = dishes made by the set itself; `rooms` = separate floors on which chefs start; `one_wide` = percent of the floor where only one chef fits; `crate_board`, `cooker_pass` = median steps; `props` = scenery pieces, `moving` = animators; `every` = seconds between orders for 1/2/3/4 players. A level made for certain player counts has leftover numbers for the others. `?` = no plain floor (rafts, moving ground): look at it in the game's own pictures instead. Levels with few crates and many dishes get their food from belts or spawners.

## Lessons from the 215 levels of December 2026

**Size.** Medians by number of dishes, of all sets installed on 29 December 2026:

| dishes | levels | own dishes | foods | crates | floor tiles | passes | floor per pass | boards | seconds between orders 1/2/3/4p | round | orders open |
|---|---|---|---|---|---|---|---|---|---|---|---|
| under 10 | 68 | 0 | 5 | 5 | 92 | 1 | 82 | 2 | 15/10/10/10 | 240 | 5 |
| 10-19 | 39 | 5 | 13 | 13 | 90 | 2 | 56 | 4 | 10/10/10/10 | 300 | 5 |
| 20-39 | 56 | 0-1 | 21 | 22 | 125 | 2 | 60 | 8 | 10/8/6/5 | 300 | 6 |
| 40-59 | 33 | 9 | 29 | 37 | 134 | 2 | 59 | 9 | 11/9/8/7 | 389 | 8 |
| 60 and more | 19 | 34 | 46 | 68 | 224 | 4 | 59 | 16 | 15/10/7/6 | 900 | 9 |

- The bigger the menu, the more the kitchen is one room: 37 of 52 levels with 40 or more dishes, 14 of 19 with 60 or more. Small levels are split about half the time.
- Big menus drop everything that costs time without being cooking. With 60 or more dishes only `star_3`, `star_6`, `star_7` and `star_9` have belts or teleporters, and 15 of 19 return the plates clean. Small levels live from such a mechanic: washing up in 78 of the 107 with under 20 dishes.
- Foods grow much slower than dishes: 1.2 dishes for each food at 20-39 dishes, 2.0 at 60 or more. The basics then stand in several crates.
- From 20 dishes on, a board is one step from its crate and a cooker 4-5 steps from a pass. Tiny levels are far (4 and 7): there the walk is the difficulty.
- One player's 4-star score is about 0.3 of four players', in small levels 0.4. Ours are set by what bots score, see "Stars" in layout.md.
- Feasts keep the board full: about a quarter of the levels with 40 or more dishes have as many orders open at least as at most (8-8, 9-9, 10-10), most others at least 3-6.
- Scenery and size exclude each other in the pack: people stand in 61 of the 107 small levels but in none with 60 or more dishes, and the big ones have about 10 props. A feast that is also lively is what the pack lacks; that is where ours can be better.
- Some themes come as two maps, one for 1-2 and one for 3-4 players (`dongsanyueshuang`, `nono_4/5`, `patrick_3-6`, `young_1/2`).

**Shapes worth looking at**, by map:

| Shape | Levels |
|---|---|
| ring of stations round islands of crates and boards | `pear_10`, `xia_1`, `yi _level`, `tutu_20`, `tutu_22` |
| one island in the middle used from all sides, ring outside | `dmm_10`, `nono_3`, `foryou`, `tutu_12` |
| columns: every lane is a whole little kitchen | `pear_13`, `young_12`, `nono_7` |
| rows of long bars | `mianhua_25`, `young_19` |
| mirror halves with everything twice | `rw_5`, `winter`, `xh_level`, `rw_1` |
| cross with four arms | `pear_9` |
| four corners, one per player, food must be handed over | `patrick_14`, `rw_7` |

**The 13 levels new on 23 December 2026** (`mianhua_23`, `paopao1-3`, `star_1_1` to `star_9`, `s_hh_level`): seven of them have 50 dishes or more, in one to three rooms, mostly with boards one step from the crates and 8-10 orders open at most. `paopao1` keeps islands of crates round a board (a small zone each), `s_hh_level` makes 52 dishes from 17 foods with equal cookers in the walls.

**Mechanics**, if the user wants one (told by names and parts, so look first): belt round the whole kitchen `young_4-7`, `yizhijuan_2`, `rw_10`; belt as a wall between halves `mianhua_20`, `liushuixian`, `rw_2`; belts in the middle `patrick_8`, `young_18`; teleporters `mianhua_3`, `rw_4`, `young_9`; cannons `young_8`; turntable `rw_3`; platforms that change place `rw_8`; wind `rw_9`; pressure plates `tutu_10`, `tutu_11`, `tutu_16`, `young_13`; rafts `patrick_3-6`; two floors joined by a way `patrick_12`, `rw_6`. Lively places: `patrick_7-13` (camp, circus, river town), `oc1_story_*`, `nono_1`, `nono_2`, `young_16`.
