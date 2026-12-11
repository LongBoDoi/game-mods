#!/bin/bash
# In-game probe for The Last Frontier on the Mac game. Builds FrontierProbe.dll and LastFrontier.dll, backs up everything
# the run can change, installs both plugins and the level set, runs the steps (steps-m1.txt, or $STEPS) on a fresh campaign,
# copies the log and screenshots to .tools/frontier-work/probe-out/<timestamp>/ and always puts the game folder back.
# Usage: run.sh [timeout seconds, default 900]   |   run.sh --restore   (put back a backup that a killed run left behind)
# WITH_CHEFCAM=1 also installs ChefCam (SplitScreen, a view per player), so road signs move one chef (split mode).
# Exit: 0 every step passed, 1 a step failed or the probe did not finish, 2 could not start, 4 restore incomplete.
set -u
P="$(cd "$(dirname "$0")" && pwd)"; LF="$(dirname "$P")"; OC2="$(dirname "$LF")"
WORK="$(dirname "$OC2")/.tools/frontier-work"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"; DOMAIN=unity.Team17.Overcooked2
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
GAME="Overcooked2.app/Contents/MacOS"
LOCK="$G/BepInEx/.probe-lock"; B="$WORK/probe-backup"; RUN="$G/BepInEx/frontier-probe"; LOG="$G/BepInEx/LogOutput.log"
SET_SRC="${SET_SRC:-$OC2/CustomLevels/lastfrontier}"; SET_DST="$G/BepInEx/plugins/OC2DIYLevel/levels/lastfrontier"
# Every path the run may change. restore() puts each back as it was, or removes it if it did not exist.
KEEP=(
  "$SAVE"
  "$G/BepInEx/plugins/OC2DIYLevel/savefiles"
  "$G/BepInEx/config/lastfrontier"
  "$G/BepInEx/config/com.manhl.overcooked2.lastfrontier.cfg"
  "$G/BepInEx/plugins/LastFrontier"
  "$G/BepInEx/plugins/FrontierProbe"
  "$G/BepInEx/plugins/ChefCam"
  "$G/BepInEx/config/com.manhl.overcooked2.chefcam.cfg"
  "$SET_DST"
  "$RUN"
  "$LOG"
  "$G/BepInEx/cache/chainloader_typeloader.dat"
  "$G/BepInEx/cache/harmony_interop_cache.dat"
)

running() { pgrep -f "$GAME" >/dev/null; }

backup() {
  mkdir -p "$B" || return 1
  : > "$B/manifest" || return 1
  local i=0 path
  for path in "${KEEP[@]}"; do
    i=$((i + 1))
    if [ -e "$path" ]; then
      cp -Rp "$path" "$B/$i" || return 1
      printf '%s\tpresent\t%s\n' "$i" "$path" >> "$B/manifest"
    else
      printf '%s\tabsent\t%s\n' "$i" "$path" >> "$B/manifest"
    fi
  done
  if defaults read "$DOMAIN" >/dev/null 2>&1; then
    defaults export "$DOMAIN" "$B/prefs.plist" || return 1
    echo present > "$B/prefs.state"
  else
    echo absent > "$B/prefs.state"
  fi
}

# Only entries that reached the manifest are touched, so a backup cut short never deletes anything it did not copy.
restore() {
  [ -f "$B/manifest" ] || { rm -rf "$B"; return 0; }
  local ok=1 i state path
  while IFS=$'\t' read -r i state path; do
    [ -n "$path" ] || continue
    rm -rf "$path" || ok=0
    if [ "$state" = present ]; then cp -Rp "$B/$i" "$path" || ok=0; fi
  done < "$B/manifest"
  if [ -f "$B/prefs.state" ]; then
    if [ "$(cat "$B/prefs.state")" = present ]; then defaults import "$DOMAIN" "$B/prefs.plist" || ok=0
    else defaults delete "$DOMAIN" >/dev/null 2>&1; fi
  fi
  if [ $ok = 1 ]; then rm -rf "$B"; echo "restored the game folder, saves and prefs"; return 0; fi
  echo "RESTORE INCOMPLETE: the backup stays in $B. Fix the error above, then run: bash \"$P/run.sh\" --restore"
  return 1
}

release_lock() { grep -q "lastfrontier probe" "$LOCK" 2>/dev/null && rm -f "$LOCK"; }

stop_game() {
  local i
  for i in $(seq 1 10); do running || return 0; sleep 1; done
  pkill -f "$GAME"
  for i in $(seq 1 10); do running || return 0; sleep 1; done
  pkill -9 -f "$GAME"; sleep 2
}

collect() {
  [ -n "${OUT:-}" ] && [ -d "$OUT" ] || return 0
  cp "$LOG" "$OUT/LogOutput.log" 2>/dev/null
  cp "$HOME/Library/Logs/Unity/Player.log" "$OUT/Player.log" 2>/dev/null
  cp "$RUN"/*.png "$OUT/" 2>/dev/null
  cp "$RUN"/*.txt "$OUT/" 2>/dev/null
  cp "$STEPS_FILE" "$OUT/steps.txt" 2>/dev/null
  cp -R "$G/BepInEx/config/lastfrontier" "$OUT/save" 2>/dev/null  # evidence that the game wrote the campaign
  [ -f "$OUT/LogOutput.log" ] || { echo "no BepInEx log was written"; return 0; }
  grep -E "PROBE|STEP [0-9]|LF [A-Za-z]|EXPECT|SCENE |SHOT |TOP " "$OUT/LogOutput.log" > "$OUT/summary.txt"
  grep -E "^\[(Error|Fatal)" "$OUT/LogOutput.log" > "$OUT/errors.txt"
  if [ "$RESULT" = 1 ] && grep -q "PROBE DONE fails=0" "$OUT/LogOutput.log"; then RESULT=0; fi
}

finish() {
  trap - EXIT INT TERM HUP
  stop_game
  collect
  restore || RESULT=4
  release_lock
  if [ -n "${OUT:-}" ] && [ -f "$OUT/summary.txt" ]; then
    echo "---- failures and errors"
    grep -E "PROBE FAIL" "$OUT/summary.txt"
    head -20 "$OUT/errors.txt"
    echo "---- $(grep -E "PROBE DONE" "$OUT/summary.txt" || echo "the probe did not finish")"
  fi
  case $RESULT in
    0) echo "PASS. Output: ${OUT:-}";;
    1) echo "FAIL. Output: ${OUT:-}";;
    4) echo "RESTORE INCOMPLETE (see above). Output: ${OUT:-}";;
    *) echo "stopped (code $RESULT)";;
  esac
  exit $RESULT
}

if [ "${1:-}" = "--restore" ]; then
  running && { echo "the game is running; close it first"; exit 2; }
  [ -f "$B/manifest" ] || { echo "nothing to restore: $B has no manifest"; exit 0; }
  restore || exit 4
  release_lock; exit 0
fi

LIMIT="${1:-900}"
case "$LIMIT" in ''|*[!0-9]*) echo "usage: run.sh [timeout seconds] | run.sh --restore"; exit 2;; esac
STEPS_FILE="${STEPS:-$P/steps-m1.txt}"
fail_start() { echo "cannot start: $*"; exit 2; }
[ -x "$G/run_bepinex.sh" ] || fail_start "no run_bepinex.sh in $G"
[ -f "$M/Assembly-CSharp.dll" ] || fail_start "no game DLLs in $M"
[ -f "$C/BepInEx.dll" ] || fail_start "no BepInEx in $C"
[ -f "$G/BepInEx/plugins/OC2DIYLevel/OC2DIYLevel.dll" ] && [ -d "$(dirname "$SET_DST")" ] || fail_start "OC2DIYLevel (the level loader) or its levels folder is missing"
[ -n "$(ls -A "$SET_SRC" 2>/dev/null)" ] || fail_start "the level set is missing or empty: $SET_SRC (build it with levels/build_frontier.py)"
[ -f "$STEPS_FILE" ] || fail_start "no steps file $STEPS_FILE"
running && fail_start "the game is running; close it first"
[ -e "$LOCK" ] && fail_start "another probe holds $LOCK: $(cat "$LOCK" 2>/dev/null). If none is running, run: bash \"$P/run.sh\" --restore"
[ -e "$B" ] && fail_start "a previous run did not finish restoring ($B exists). Run: bash \"$P/run.sh\" --restore"

BIN="$WORK/out"; mkdir -p "$BIN" || fail_start "cannot create $BIN"
echo "building LastFrontier.dll"
bash "$LF/build.sh" "$BIN/LastFrontier.dll" || fail_start "LastFrontier build failed"
echo "building FrontierProbe.dll"
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$BIN/FrontierProbe.dll"
mcs -nologo -langversion:5 -nostdlib+ -noconfig -target:library -out:"$BIN/FrontierProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" "$P/FrontierProbe.cs" \
  || fail_start "probe build failed"
[ -f "$BIN/FrontierProbe.dll" ] || fail_start "probe build wrote no DLL"
if [ "${WITH_CHEFCAM:-}" = 1 ]; then
  echo "building ChefCam.dll"
  bash "$OC2/ChefCam/build.sh" "$BIN/ChefCam.dll" || fail_start "ChefCam build failed"
fi

OUT="$WORK/probe-out/$(date +%Y%m%d-%H%M%S)"; mkdir -p "$OUT" || fail_start "cannot create $OUT"
echo "lastfrontier probe $$ $(date)" > "$LOCK" || fail_start "cannot write $LOCK"
RESULT=2
trap finish EXIT
trap 'echo "interrupted"; RESULT=130; exit 130' INT TERM HUP
backup || { echo "backup failed; nothing was installed"; exit 2; }

# A fresh campaign every run, so the steps can expect the starting coins and stock.
rm -rf "$G/BepInEx/config/lastfrontier" "$G/BepInEx/config/com.manhl.overcooked2.lastfrontier.cfg"
mkdir -p "$G/BepInEx/plugins/LastFrontier" "$G/BepInEx/plugins/FrontierProbe" "$RUN" \
  && cp "$BIN/LastFrontier.dll" "$G/BepInEx/plugins/LastFrontier/" \
  && cp "$BIN/FrontierProbe.dll" "$G/BepInEx/plugins/FrontierProbe/" \
  && rm -rf "$SET_DST" && cp -Rp "$SET_SRC" "$SET_DST" \
  && cp "$STEPS_FILE" "$RUN/steps.txt" \
  && rm -rf "$G/BepInEx/plugins/ChefCam" "$G/BepInEx/config/com.manhl.overcooked2.chefcam.cfg" \
  && : > "$LOG" \
  || { echo "install failed"; exit 2; }
if [ "${WITH_CHEFCAM:-}" = 1 ]; then
  mkdir -p "$G/BepInEx/plugins/ChefCam" && cp "$BIN/ChefCam.dll" "$G/BepInEx/plugins/ChefCam/" \
    && printf '[General]\nMode = SplitScreen\nPlayerMonitors = \nEveryChef = false\n' > "$G/BepInEx/config/com.manhl.overcooked2.chefcam.cfg" \
    || { echo "ChefCam install failed"; exit 2; }
fi

RESULT=1
echo "starting the game (timeout $LIMIT s); steps: $STEPS_FILE"
(cd "$G" && ./run_bepinex.sh > /dev/null 2>&1 &)
start=$SECONDS; seen=0
while :; do
  sleep 3
  if grep -q "PROBE DONE" "$LOG" 2>/dev/null; then echo "probe finished after $((SECONDS - start)) s"; break; fi
  if running; then seen=1
  elif [ $seen = 1 ] || [ $((SECONDS - start)) -gt 60 ]; then echo "the game exited before the probe finished (crash? see Player.log)"; break; fi
  if [ $((SECONDS - start)) -ge "$LIMIT" ]; then echo "timeout after $LIMIT s"; break; fi
done
