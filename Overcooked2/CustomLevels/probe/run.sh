#!/bin/bash
# Install out/<set> into OC2DIYLevel/levels, run steps.txt (or $STEPS) with LevelProbe, restore the player's state.
# The game runs in the background, without a window or sound, at the priority of a backup: whatever the user does goes first.
# The generated level set itself stays installed (it is the deliverable); everything else is put back.
#   run.sh [seconds]     run.sh --restore   (after a run that could not put the player's files back)
set -u
P="$(cd "$(dirname "$0")" && pwd)"; W="$(dirname "$P")"; B="$W/probe-backup"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"
DIYSAVE="$G/BepInEx/plugins/OC2DIYLevel/savefiles"
LOCK="$G/BepInEx/.probe-lock"; SET="${SET:-orbitgalley}"
GAME="$G/Overcooked2.app/Contents/MacOS/Overcooked2"   # not the copies of the game that other sessions probe in
restore() {  # always runs, even if this script is killed mid-run
  trap '' INT TERM HUP  # a second signal must not cut it short
  pkill -f "$GAME" 2>/dev/null; sleep 2
  rm -rf "$G/BepInEx/plugins/LevelProbe" "$G/BepInEx/probe"; rm -f "$LOCK"
  rm -rf "$SAVE" && cp -Rp "$B/save" "$SAVE" && rm -rf "$DIYSAVE" && cp -Rp "$B/diysave" "$DIYSAVE" \
    && defaults import unity.Team17.Overcooked2 "$B/prefs.plist" && rm -rf "$B" \
    || { echo "RESTORE INCOMPLETE: the player's files are in $B; run: $0 --restore"; exit 1; }
}
[ "${1:-}" = --restore ] && { [ ! -d "$B" ] || restore; exit; }
[ -d "$B" ] && { echo "an earlier run did not put the player's files back; run: $0 --restore"; exit 1; }
for i in $(seq 1 120); do
  if ! pgrep -f "$GAME" >/dev/null && [ ! -e "$LOCK" ]; then break; fi
  [ $i -eq 120 ] && { echo "game busy for 10 min; abort"; exit 1; }; sleep 5
done
echo "game-mods level-work probe $(date)" > "$LOCK"; trap 'rm -f "$LOCK"' EXIT
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$P/LevelProbe.dll"
mcs -langversion:5 -nostdlib+ -target:library -out:"$P/LevelProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P"/Probe.cs 2>&1 | grep -E "error" | head -20
[ -f "$P/LevelProbe.dll" ] || exit 1
# the backup gets its name only when it is complete, and goes only when everything is back
rm -rf "$B-new"; mkdir -p "$B-new" && cp -Rp "$SAVE" "$B-new/save" && cp -Rp "$DIYSAVE" "$B-new/diysave" \
  && defaults export unity.Team17.Overcooked2 "$B-new/prefs.plist" && mv "$B-new" "$B" || { echo "backup failed; nothing was changed"; exit 1; }
trap restore EXIT; trap 'exit 1' INT TERM HUP
rm -rf "$G/BepInEx/plugins/OC2DIYLevel/levels/$SET"; cp -Rp "$W/$SET" "$G/BepInEx/plugins/OC2DIYLevel/levels/$SET"
mkdir -p "$G/BepInEx/plugins/LevelProbe" "$G/BepInEx/probe"
cp "$P/LevelProbe.dll" "$G/BepInEx/plugins/LevelProbe/"
cp "${STEPS:-$P/steps.txt}" "$G/BepInEx/probe/steps.txt"; rm -f "$G/BepInEx/probe/"*.png
cd "$G"; : > BepInEx/LogOutput.log
(taskpolicy -b ./run_bepinex.sh -batchmode -NSAppSleepDisabled YES > /dev/null 2>&1 &)  # no window, no sound, background priority: it must not disturb whoever uses this Mac
limit=${1:-240}
for i in $(seq 1 $((limit / 3))); do sleep 3; grep -q "PROBE DONE" BepInEx/LogOutput.log && break; done
sleep 4; pkill -f "$GAME" 2>/dev/null; sleep 3
mkdir -p "$W/shots"; rm -f "$W/shots/"*.png; cp "$G/BepInEx/probe/"*.png "$W/shots/" 2>/dev/null; cp BepInEx/LogOutput.log "$W/last-log.txt"
echo "run done"
