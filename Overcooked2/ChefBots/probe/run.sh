#!/bin/bash
# Builds ChefBots, SlotPicker, ChefSkills and BotProbe and lets the bots play a kitchen (settings: BotProbe.cs, from the
# environment) in a private copy of the game, .tools/oc2-probe-game, made anew each run. The player's own game, saves and settings
# are only read. The copy runs without a window or sound, at the priority of a backup, under its own name (its saves and settings
# are unity.Team17.OC2BotProbe). The log, trace.tsv (report.py reads it) and screenshots go to .tools/chefbots-work/probe-out/.
# Steam must be running. Usage: run.sh [limitSeconds]; SET=<folder of a built level set> puts that set into the copy first;
# SHOTS=1 draws the game, for the screenshots (without it nothing is drawn, which is much lighter).
set -u
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(dirname "$P")"; S="$(dirname "$MOD")"; WORK="$(dirname "$S")/.tools/chefbots-work"
MAIN="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"; G="$(dirname "$WORK")/oc2-probe-game"
M="$MAIN/Overcooked2.app/Contents/Resources/Data/Managed"; C="$MAIN/BepInEx/core"; NAME=unity.Team17.OC2BotProbe
[ -z "${SET:-}" ] || SET="$(cd "$SET" && pwd)" || exit 1
mkdir -p "$WORK"; exec 9>> "$G.lock"   # held until this script and its game are gone: a run's results are still in the copy when its game quits
[ -n "${FORCE:-}" ] || for i in $(seq 1 120); do   # the player's game, another probe at work in it, or the last run in the copy goes first
  if ! pgrep -f "$MAIN/Overcooked2.app|$G/Overcooked2.app" >/dev/null && [ ! -e "$MAIN/BepInEx/.probe-lock" ] && lockf -s -t 0 9; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
"$MOD/build.sh" "$WORK/ChefBots.dll" > /dev/null || exit 1
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
build() {  # <name> <mcs arguments...>
  rm -f "$WORK/$1.dll"
  mcs -langversion:5 -nostdlib+ -target:library -out:"$WORK/$1.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "${@:2}" 2>&1 | grep -E "error" | head -20
  [ -f "$WORK/$1.dll" ] || { echo "$1 doesn't build"; exit 1; }
}
build BotProbe "$P/BotProbe.cs"
build SlotPicker "-resource:$S/SlotPicker/lang.tsv,SlotPicker.lang.tsv" "$S"/SlotPicker/src/*.cs
build ChefSkills "-resource:$S/ChefSkills/lang.tsv,ChefSkills.lang.tsv" "-resource:$S/ChefSkills/Art/SpecialIcons.png,ChefSkills.SpecialIcons.png" \
  "$S"/ChefSkills/src/*.cs "$S"/ChefSkills/src/Specials/*.cs "$S"/ChefSkills/src/Specials/Modules/*.cs
rm -rf "$G"; cp -cRp "$MAIN" "$G" || exit 1   # an APFS clone: takes no space
cd "$G" || exit 1
rm -rf BepInEx/cache BepInEx/probe BepInEx/patchers   # patchers: no Mod Updater in the copy
# only the mods that change how a kitchen plays: the others take more time per frame than the game itself
mv BepInEx/plugins BepInEx/all; mkdir BepInEx/plugins
for m in OC2DIYLevel DIYLevelFastInit.dll OC2ThrowAny.dll PlatePartialPlating.dll CleanPlates.dll 最大订单数修复-星空.dll; do mv "BepInEx/all/$m" BepInEx/plugins/; done
rm -rf BepInEx/all
# its own name first: until then it would write the player's saves
/usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $NAME" Overcooked2.app/Contents/Info.plist
python3 - Overcooked2.app/Contents/Resources/Data/globalgamemanagers <<'PY' || { echo "the copy could not be renamed; not started"; exit 1; }
import sys
old, new = (b"\x06\0\0\0Team17\0\0\x0b\0\0\0" + n for n in (b"Overcooked2", b"OC2BotProbe"))
data = open(sys.argv[1], "rb").read()
assert data.count(old) == 1
open(sys.argv[1], "wb").write(data.replace(old, new))
PY
SAVES="$HOME/Library/Application Support"
rm -rf "$SAVES/$NAME"; cp -Rp "$SAVES/unity.Team17.Overcooked2" "$SAVES/$NAME"
defaults export unity.Team17.Overcooked2 - | defaults import $NAME -
for m in ChefBots SlotPicker ChefSkills BotProbe; do mkdir -p "BepInEx/plugins/$m"; cp "$WORK/$m.dll" "BepInEx/plugins/$m/$m.dll"; done
[ -z "${SET:-}" ] || { L=BepInEx/plugins/OC2DIYLevel/levels; rm -rf $L; mkdir $L; cp -R "$SET" $L/; }   # alone, so the game starts sooner
: > BepInEx/LogOutput.log
CHEFBOTS_PROBE=1 CHEFBOTS_TRACE=1 taskpolicy -b ./run_bepinex.sh -batchmode $([ -n "${SHOTS:-}" ] || echo -nographics) -logFile ../chefbots-work/Player.log -NSAppSleepDisabled YES > /dev/null 2>&1 &   # no App Nap while the screen is locked; the log's path is relative: run_bepinex.sh splits it at spaces
GAME=$!
trap 'kill $GAME 2>/dev/null' EXIT; trap 'exit 1' INT TERM HUP
for i in $(seq 1 $((${1:-3600} / 3))); do   # real seconds: in the background a second of the game takes 7 to 10
  sleep 3; grep -q "PROBE DONE" BepInEx/LogOutput.log && break
  kill -0 $GAME 2>/dev/null || { echo "the game quit (see $WORK/Player.log)"; break; }
done
sleep 4
OUT="$WORK/probe-out"; rm -rf "$OUT"; mkdir -p "$OUT"
cp BepInEx/probe/* BepInEx/LogOutput.log "$OUT/" 2>/dev/null
grep -E "PROBE|RESULT|STATE|  CHEF|SCENE |Chef Bots|ChefBots|^\[(Error|Fatal)|Exception" "$OUT/LogOutput.log" > "$OUT/summary.txt"
echo "run done: $OUT"
