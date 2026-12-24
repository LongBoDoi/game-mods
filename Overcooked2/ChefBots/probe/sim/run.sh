#!/bin/bash
# The bots' planner without the game, in half a minute: its real files (Brain, Schedule, Combo, Bases, Ahead) and the mod's rules for food,
# in an offline kitchen with the map and the dishes of one of our levels.
# 1. Each dish of the menu alone, with one bot: names the dishes not served within 150 s; run.sh then ends with exit code 1.
# 2. Rounds with 1, 2, 3 and 4 bots: averages of the score, dishes served, food burnt, orders expired, presses the game would refuse (a dish
#    nobody ordered among them) and jobs dropped on the way there, then the score of each round. Round n has the same orders every time.
# Usage: run.sh, one at a time. Settings come from the environment: LEVEL=<module of CustomLevels/lvgen> (floating), RUNS=<rounds for each
# number of bots> (8), SECONDS=<length of a round> (600); TRACE=<bots>: instead of the checks, round RUNS (1) job by job, with
# CHEFBOTS_TRACE=1 also the planner's own notes.
# Not in this kitchen: throws, fire, belts, moving floors, human players, dirty plates; nor sauces, pizza and guesses at the next orders.
# So a change to Toss.cs, Bot.cs, Nav.cs and the like shows only in the game (../run.sh). Which foods are not chopped is a list in Kitchen.cs.
# When the planner uses something new of the mod or the game, the build names it: it needs a stand-in in Engine.cs.
set -euo pipefail
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(cd "$P/../.." && pwd)"; S="$(dirname "$MOD")"; WORK="$(dirname "$S")/.tools/chefbots-work/sim"
ROUND="$(printenv SECONDS || echo 600)"   # in bash itself SECONDS is a clock
mkdir -p "$WORK"
"$S/.tools/python/bin/python3" -B "$P/kitchen.py" "$WORK/kitchen.txt" "${LEVEL:-floating}"
{
  echo "using System.Collections.Generic; namespace ChefBots { internal static partial class Kitchen {"
  awk '/ bool Same\(/ { on = 1 } / bool LetsIn\(/ { exit } on' "$MOD/Kitchen.cs"   # the rules for food, from Same to Does
  echo "} }"
} > "$WORK/Rules.cs"
mcs -optimize+ -langversion:5 -nowarn:0649,0660,0661 -out:"$WORK/sim.exe" "$P"/*.cs "$WORK/Rules.cs" "$MOD"/{Brain,Schedule,Combo,Bases,Ahead}.cs
sim=(nice mono "$WORK/sim.exe" "$WORK/kitchen.txt")
if [ -n "${TRACE:-}" ]; then "${sim[@]}" "$TRACE" "${RUNS:-1}" "$ROUND" trace; exit; fi
bad=0; "${sim[@]}" || bad=1
printf '%s\n' 4 3 2 1 | xargs -P 4 -I BOTS "${sim[@]}" BOTS "${RUNS:-8}" "$ROUND" | sort -nu   # each prints the table's head too: -u leaves one
exit $bad
