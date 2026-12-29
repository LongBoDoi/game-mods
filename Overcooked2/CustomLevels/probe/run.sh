#!/bin/bash
# Lets LevelProbe carry out steps.txt (or $STEPS) with the built set $SET in a private copy of the game, .tools/oc2-probe-game, made
# anew each run. The ChefBots probe plays in the same copy, so one waits for the other. The player's own game, saves and settings are
# only read: somebody can open the game meanwhile, and the probe doesn't notice. (It once played in the player's game: it took over
# the window the user had just opened, and at the end it would have closed that and put older saves back.)
# The copy runs without a window or sound, at the priority of a backup: whatever the user does goes first. Its own name keeps its
# saves and settings apart (unity.Team17.OC2BotProbe). Photos go to shots/, the log to last-log.txt. Steam must be running.
#   run.sh [seconds]
set -u
P="$(cd "$(dirname "$0")" && pwd)"; W="$(dirname "$P")"; G="$(dirname "$(dirname "$W")")/.tools/oc2-probe-game"
MAIN="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"; SAVES="$HOME/Library/Application Support"
M="$MAIN/Overcooked2.app/Contents/Resources/Data/Managed"; C="$MAIN/BepInEx/core"; NAME=unity.Team17.OC2BotProbe
SET="$W/sets/${SET:-orbitgalley}"; STEPS="${STEPS:-$P/steps.txt}"
[ -d "$SET" ] && [ -f "$STEPS" ] || { echo "no built set $SET, or no steps $STEPS"; exit 1; }
exec 9>> "$G.lock"   # held until this script and its game are gone
for i in $(seq 1 120); do
  if ! pgrep -f "$MAIN/Overcooked2.app|$G/Overcooked2.app" >/dev/null && lockf -s -t 0 9; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$P/LevelProbe.dll"
mcs -langversion:5 -nostdlib+ -target:library -out:"$P/LevelProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P"/Probe.cs 2>&1 | grep -E "error" | head -20
[ -f "$P/LevelProbe.dll" ] || exit 1
rm -rf "$G"; cp -cRp "$MAIN" "$G" && cd "$G" || exit 1   # an APFS clone: takes no space
# its own name first: until then it would write the player's saves (as in ChefBots/probe/run.sh)
/usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $NAME" Overcooked2.app/Contents/Info.plist
python3 - Overcooked2.app/Contents/Resources/Data/globalgamemanagers <<'PY' || { echo "the copy could not be renamed; not started"; exit 1; }
import sys
old, new = (b"\x06\0\0\0Team17\0\0\x0b\0\0\0" + n for n in (b"Overcooked2", b"OC2BotProbe"))
data = open(sys.argv[1], "rb").read()
assert data.count(old) == 1
open(sys.argv[1], "wb").write(data.replace(old, new))
PY
rm -rf "$SAVES/$NAME"; cp -Rp "$SAVES/unity.Team17.Overcooked2" "$SAVES/$NAME"
defaults export unity.Team17.Overcooked2 - | defaults import $NAME -
L="BepInEx/plugins/OC2DIYLevel/levels/$(basename "$SET")"; rm -rf "$L"; cp -Rp "$SET" "$L" || exit 1
rm -rf BepInEx/probe BepInEx/patchers BepInEx/plugins/ModUpdater BepInEx/plugins/ChefCam   # no updates in the copy, nor the retired ChefCam, which moves the camera
mkdir -p BepInEx/plugins/LevelProbe BepInEx/probe
cp "$P/LevelProbe.dll" BepInEx/plugins/LevelProbe/; cp "$STEPS" BepInEx/probe/steps.txt; : > BepInEx/LogOutput.log
taskpolicy -b ./run_bepinex.sh -batchmode -NSAppSleepDisabled YES > /dev/null 2>&1 &
GAME=$!
trap 'kill $GAME 2>/dev/null' EXIT; trap 'exit 1' INT TERM HUP
for i in $(seq 1 $((${1:-240} / 3))); do
  sleep 3; grep -aq "PROBE DONE" BepInEx/LogOutput.log && break
  kill -0 $GAME 2>/dev/null || { echo "the game quit (see ~/Library/Logs/Unity/Player.log)"; break; }
done
sleep 1
mkdir -p "$W/shots"; rm -f "$W/shots/"*.png; cp BepInEx/probe/*.png "$W/shots/" 2>/dev/null; cp BepInEx/LogOutput.log "$W/last-log.txt"
echo "run done"
