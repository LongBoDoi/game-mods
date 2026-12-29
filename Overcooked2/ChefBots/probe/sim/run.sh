#!/bin/bash
# The bots' planner without the game, in half a minute: its real files (Brain, Schedule, Combo, Bases, Ahead, Halls) and the mod's rules for food,
# in an offline kitchen with the map and the dishes of one of our levels, or of story 1-1 (sushi.txt): try a change on a large kitchen and on
# a small one.
# 1. Each dish of the menu alone, with one bot: names the dishes not served within 150 s; run.sh then ends with exit code 1.
# 2. Rounds with 1, 2, 3 and 4 bots: averages of the score, dishes served, food burnt, orders expired, presses the game would refuse (a dish
#    nobody ordered among them) and jobs dropped on the way there, then the score of each round. Round n has the same orders every time.
# 3. As 1, in the same kitchen twice with a wall between: two halls, the bot in the left one, a dish of each zone (Halls.cs).
# Usage: run.sh, one at a time. Settings come from the environment: LEVEL=<module of CustomLevels/generator/lvgen/levels, or sushi> (floating), RUNS=<rounds
# for each number of bots> (8), SECONDS=<length of a round> (600; give 150 for story 1-1); TRACE=<bots>: instead of the checks, round RUNS (1) job
# by job, with CHEFBOTS_TRACE=1 also the planner's own notes.
# Not in this kitchen: throws, fire, belts, moving floors, human players, dirty plates, the big pot, fires that burn down; nor sauces, pizza
# and guesses at the next orders.
# So a change to Toss.cs, Bot.cs, Nav.cs and the like shows only in the game (../run.sh). Which foods are not chopped is a list in Kitchen.cs.
# When the planner uses something new of the mod or the game, the build names it: it needs a stand-in in Engine.cs.
set -euo pipefail
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(cd "$P/../.." && pwd)"; S="$(dirname "$MOD")"; WORK="$(dirname "$S")/.tools/chefbots-work/sim"
ROUND="$(printenv SECONDS || echo 600)"   # in bash itself SECONDS is a clock
mkdir -p "$WORK"
LEVEL="${LEVEL:-floating}"
if [ -f "$P/$LEVEL.txt" ]; then cp "$P/$LEVEL.txt" "$WORK/kitchen.txt"
else "$S/.tools/python/bin/python3" -B "$P/kitchen.py" "$WORK/kitchen.txt" "$LEVEL"; fi
{
  echo "using System.Collections.Generic; namespace ChefBots { internal static partial class Kitchen {"
  awk '/ bool Same\(/ { on = 1 } / bool LetsIn\(/ { exit } on' "$MOD/src/Kitchen.cs"   # the rules for food, from Same to Does
  echo "} }"
} > "$WORK/Rules.cs"
mcs -optimize+ -langversion:5 -nowarn:0649,0660,0661 -out:"$WORK/sim.exe" "$P"/*.cs "$WORK/Rules.cs" "$MOD"/src/{Brain,Schedule,Combo,Bases,Ahead,Halls}.cs
sim=(nice mono "$WORK/sim.exe" "$WORK/kitchen.txt")
if [ -n "${TRACE:-}" ]; then "${sim[@]}" "$TRACE" "${RUNS:-1}" "$ROUND" trace; exit; fi
bad=0; "${sim[@]}" || bad=1
awk '/^(row|zone) / { $0 = $0 "K" substr($0, index($0, " ") + 1) } /^dish / && seen[$3]++ { next } 1' "$WORK/kitchen.txt" > "$WORK/halls.txt"
nice mono "$WORK/sim.exe" "$WORK/halls.txt" || bad=1
printf '%s\n' 4 3 2 1 | xargs -P 4 -I BOTS "${sim[@]}" BOTS "${RUNS:-8}" "$ROUND" | sort -nu   # each prints the table's head too: -u leaves one
exit $bad
