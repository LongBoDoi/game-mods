#!/bin/bash
# Install out/<set> into OC2DIYLevel/levels, run steps.txt (or $STEPS) with LevelProbe, restore the player's state.
# The generated level set itself stays installed (it is the deliverable); everything else is put back.
set -u
P="$(cd "$(dirname "$0")" && pwd)"; W="$(dirname "$P")"; B="$W/probe-backup"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"
DIYSAVE="$G/BepInEx/plugins/OC2DIYLevel/savefiles"
LOCK="$G/BepInEx/.probe-lock"; SET="${SET:-orbitgalley}"
for i in $(seq 1 120); do
  if ! pgrep -f "Overcooked2.app/Contents/MacOS" >/dev/null && [ ! -e "$LOCK" ]; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
echo "game-mods level-work probe $(date)" > "$LOCK"; trap 'rm -f "$LOCK"' EXIT
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$P/LevelProbe.dll"
mcs -langversion:5 -nostdlib+ -target:library -out:"$P/LevelProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P"/Probe.cs 2>&1 | grep -E "error" | head -20
[ -f "$P/LevelProbe.dll" ] || exit 1
rm -rf "$B"; mkdir -p "$B"; cp -Rp "$SAVE" "$B/save"; defaults export unity.Team17.Overcooked2 "$B/prefs.plist"; cp -Rp "$DIYSAVE" "$B/diysave"
restore() {  # always runs, even if this script is killed mid-run
  pkill -f "Overcooked2.app/Contents/MacOS" 2>/dev/null; sleep 2
  rm -rf "$SAVE"; cp -Rp "$B/save" "$SAVE"; defaults import unity.Team17.Overcooked2 "$B/prefs.plist"
  rm -rf "$DIYSAVE"; cp -Rp "$B/diysave" "$DIYSAVE"
  rm -rf "$G/BepInEx/plugins/LevelProbe" "$G/BepInEx/probe"; rm -f "$LOCK"
}
trap restore EXIT INT TERM HUP
rm -rf "$G/BepInEx/plugins/OC2DIYLevel/levels/$SET"; cp -Rp "$W/$SET" "$G/BepInEx/plugins/OC2DIYLevel/levels/$SET"
mkdir -p "$G/BepInEx/plugins/LevelProbe" "$G/BepInEx/probe"
cp "$P/LevelProbe.dll" "$G/BepInEx/plugins/LevelProbe/"
cp "${STEPS:-$P/steps.txt}" "$G/BepInEx/probe/steps.txt"; rm -f "$G/BepInEx/probe/"*.png
cd "$G"; : > BepInEx/LogOutput.log
(./run_bepinex.sh > /dev/null 2>&1 &)
limit=${1:-240}
for i in $(seq 1 $((limit / 3))); do sleep 3; grep -q "PROBE DONE" BepInEx/LogOutput.log && break; done
sleep 4; pkill -f "Overcooked2.app/Contents/MacOS" 2>/dev/null; sleep 3
mkdir -p "$W/shots"; rm -f "$W/shots/"*.png; cp "$G/BepInEx/probe/"*.png "$W/shots/" 2>/dev/null; cp BepInEx/LogOutput.log "$W/last-log.txt"
echo "run done"
