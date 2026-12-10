#!/bin/bash
# Builds ChefCam and CamProbe, installs both into the Mac game, runs steps.txt (or $STEPS), copies the log and
# screenshots to .tools/chefcam-work/probe-out/, and always takes both plugins out again and puts the saves back.
set -u
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(dirname "$P")"; WORK="$(dirname "$(dirname "$MOD")")/.tools/chefcam-work"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"; DIYSAVE="$G/BepInEx/plugins/OC2DIYLevel/savefiles"
CFG="$G/BepInEx/config/com.manhl.overcooked2.chefcam.cfg"; LOCK="$G/BepInEx/.probe-lock"; B="$WORK/probe-backup"
[ -n "${FORCE:-}" ] || for i in $(seq 1 120); do
  if ! pgrep -f "Overcooked2.app/Contents/MacOS" >/dev/null && [ ! -e "$LOCK" ]; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
"$MOD/build.sh" "$WORK/ChefCam.dll" || exit 1
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$WORK/CamProbe.dll"
mcs -langversion:5 -nostdlib+ -target:library -out:"$WORK/CamProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P/CamProbe.cs" 2>&1 | grep -E "error" | head -20
[ -f "$WORK/CamProbe.dll" ] || exit 1
echo "chefcam probe $(date)" > "$LOCK"
rm -rf "$B"; mkdir -p "$B"; cp -Rp "$SAVE" "$B/save"; defaults export unity.Team17.Overcooked2 "$B/prefs.plist"; cp -Rp "$DIYSAVE" "$B/diysave"
[ -f "$CFG" ] && cp -p "$CFG" "$B/chefcam.cfg"
restore() {  # always runs, even if this script is killed mid-run
  pkill -f "Overcooked2.app/Contents/MacOS" 2>/dev/null; sleep 2
  rm -rf "$SAVE"; cp -Rp "$B/save" "$SAVE"; defaults import unity.Team17.Overcooked2 "$B/prefs.plist"
  rm -rf "$DIYSAVE"; cp -Rp "$B/diysave" "$DIYSAVE"
  rm -f "$CFG"; [ -f "$B/chefcam.cfg" ] && cp -p "$B/chefcam.cfg" "$CFG"
  rm -rf "$G/BepInEx/plugins/CamProbe" "$G/BepInEx/plugins/ChefCam" "$G/BepInEx/probe"; rm -f "$LOCK"
}
trap restore EXIT INT TERM HUP
mkdir -p "$G/BepInEx/plugins/CamProbe" "$G/BepInEx/plugins/ChefCam" "$G/BepInEx/probe"
cp "$WORK/CamProbe.dll" "$G/BepInEx/plugins/CamProbe/"; cp "$WORK/ChefCam.dll" "$G/BepInEx/plugins/ChefCam/"
cp "${STEPS:-$P/steps.txt}" "$G/BepInEx/probe/steps.txt"; rm -f "$G/BepInEx/probe/"*.png
cd "$G"; : > BepInEx/LogOutput.log
(./run_bepinex.sh > /dev/null 2>&1 &)
limit=${1:-300}
for i in $(seq 1 $((limit / 3))); do sleep 3; grep -q "PROBE DONE" BepInEx/LogOutput.log && break; done
sleep 4
OUT="$WORK/probe-out"; rm -rf "$OUT"; mkdir -p "$OUT"
cp "$G/BepInEx/probe/"*.png "$OUT/" 2>/dev/null; cp BepInEx/LogOutput.log "$OUT/LogOutput.log"
grep -E "PROBE|DO |SCENE |DUMP|  CAM|  CANVAS|CHEF |MOVE |SET |Chef Cam|ChefCam|^\[(Error|Fatal)" "$OUT/LogOutput.log" > "$OUT/summary.txt"
echo "run done: $OUT"
