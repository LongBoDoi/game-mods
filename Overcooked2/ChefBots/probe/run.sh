#!/bin/bash
# Builds ChefBots and BotProbe, installs both into the Mac game, lets the bots play a kitchen (SCENE, BOTS, LEVELBOTS, SECONDS
# from the environment), copies the log and screenshots to .tools/chefbots-work/probe-out/, and always takes both
# plugins out again and puts the saves, preferences and every config file back.
set -u
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(dirname "$P")"; WORK="$(dirname "$(dirname "$MOD")")/.tools/chefbots-work"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"; DIYSAVE="$G/BepInEx/plugins/OC2DIYLevel/savefiles"
CONF="$G/BepInEx/config"; LOCK="$G/BepInEx/.probe-lock"; B="$WORK/probe-backup"
[ -n "${FORCE:-}" ] || for i in $(seq 1 120); do
  if ! pgrep -f "Overcooked2.app/Contents/MacOS" >/dev/null && [ ! -e "$LOCK" ]; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
[ -e "$G/BepInEx/plugins/ChefBots" ] && { echo "ChefBots is installed in the game; the probe won't touch that install"; exit 1; }
"$MOD/build.sh" "$WORK/ChefBots.dll" > /dev/null || exit 1
"$(dirname "$MOD")/ChefCam/build.sh" "$WORK/ChefCam.dll" > /dev/null || exit 1   # with its Chef Bots filter
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$WORK/BotProbe.dll"
mcs -langversion:5 -nostdlib+ -target:library -out:"$WORK/BotProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P/BotProbe.cs" 2>&1 | grep -E "error" | head -20
[ -f "$WORK/BotProbe.dll" ] || exit 1
echo "chefbots probe $(date)" > "$LOCK"
rm -rf "$B"; mkdir -p "$B"; cp -Rp "$SAVE" "$B/save"; defaults export unity.Team17.Overcooked2 "$B/prefs.plist"
cp -Rp "$DIYSAVE" "$B/diysave"; cp -Rp "$CONF" "$B/config"; cp -Rp "$G/BepInEx/plugins/ChefCam" "$B/chefcam"
restore() {  # always runs, even if this script is killed mid-run
  pkill -f "Overcooked2.app/Contents/MacOS" 2>/dev/null; sleep 2
  rm -rf "$SAVE"; cp -Rp "$B/save" "$SAVE"; defaults import unity.Team17.Overcooked2 "$B/prefs.plist"
  rm -rf "$DIYSAVE"; cp -Rp "$B/diysave" "$DIYSAVE"
  rm -rf "$CONF"; cp -Rp "$B/config" "$CONF"
  [ -d "$B/chefcam" ] && { rm -rf "$G/BepInEx/plugins/ChefCam"; cp -Rp "$B/chefcam" "$G/BepInEx/plugins/ChefCam"; }
  rm -rf "$G/BepInEx/plugins/BotProbe" "$G/BepInEx/plugins/ChefBots" "$G/BepInEx/probe"; rm -f "$LOCK"
}
trap restore EXIT INT TERM HUP
mkdir -p "$G/BepInEx/plugins/BotProbe" "$G/BepInEx/plugins/ChefBots" "$G/BepInEx/probe"
cp "$WORK/BotProbe.dll" "$G/BepInEx/plugins/BotProbe/"; cp "$WORK/ChefBots.dll" "$G/BepInEx/plugins/ChefBots/"
cp "$WORK/ChefCam.dll" "$G/BepInEx/plugins/ChefCam/ChefCam.dll"
cd "$G"; : > BepInEx/LogOutput.log
(CHEFBOTS_PROBE=1 CHEFBOTS_TRACE=1 ./run_bepinex.sh -NSAppSleepDisabled YES > /dev/null 2>&1 &)   # no App Nap while the screen is locked
limit=${1:-420}
for i in $(seq 1 $((limit / 3))); do
  sleep 3; grep -q "PROBE DONE" BepInEx/LogOutput.log && break
  [ $i -gt 10 ] && ! pgrep -f "Overcooked2.app/Contents/MacOS" >/dev/null && { echo "the game quit (see ~/Library/Logs/Unity/Player.log)"; break; }
done
sleep 4
OUT="$WORK/probe-out"; rm -rf "$OUT"; mkdir -p "$OUT"
cp "$G/BepInEx/probe/"*.png "$OUT/" 2>/dev/null; cp BepInEx/LogOutput.log "$OUT/LogOutput.log"
grep -E "PROBE|RESULT|STATE|  CHEF|SCENE |Chef Bots|ChefBots|^\[(Error|Fatal)|Exception" "$OUT/LogOutput.log" > "$OUT/summary.txt"
echo "run done: $OUT"
