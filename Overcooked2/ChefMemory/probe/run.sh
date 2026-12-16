#!/bin/bash
# Builds Chef Memory and MemProbe, installs both into the Mac game and launches it once per argument, each
# "EXPECT <chef>|PICK <chef>" ("-" for none), starting with no remembered chefs. Copies each launch's log to
# .tools/chefmemory-work/probe-out/<n>/, and always takes both plugins out and puts saves and configs back.
# Default: pick an official chef, check it comes back; pick a custom chef, check it comes back; pick a chef this
# save hasn't unlocked (only the probe can), check the player falls back to DIYChef's default (00-Fox here).
# Exit 0 when every launch logged "PROBE DONE fails=0".
set -u
P="$(cd "$(dirname "$0")" && pwd)"; MOD="$(dirname "$P")"; WORK="$(dirname "$(dirname "$MOD")")/.tools/chefmemory-work"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
SAVE="$HOME/Library/Application Support/unity.Team17.Overcooked2"; DIYSAVE="$G/BepInEx/plugins/OC2DIYLevel/savefiles"
CFGS=("$G/BepInEx/config/com.manhl.overcooked2.chefmemory.chefs.cfg" "$G/BepInEx/config/dev.gua.overcooked.diychef.cfg")
LOCK="$G/BepInEx/.probe-lock"; B="$WORK/probe-backup"; GAME="Overcooked2.app/Contents/MacOS"
[ $# -gt 0 ] || set -- "-|PICK Chef_panda" "EXPECT Chef_panda|PICK Chef_120-zhaxia" "EXPECT Chef_120-zhaxia|PICK Chef_Mike" "EXPECT Chef_00-Fox|-"
pgrep -f "$GAME" >/dev/null && { echo "the game is running; close it first"; exit 2; }
[ -e "$LOCK" ] && { echo "another probe holds $LOCK"; exit 2; }
"$MOD/build.sh" "$WORK/ChefMemory.dll" || exit 2
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
rm -f "$WORK/MemProbe.dll"
mcs -nologo -langversion:5 -nostdlib+ -noconfig -target:library -out:"$WORK/MemProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$P/MemProbe.cs" || exit 2
echo "chefmemory probe $(date)" > "$LOCK"
rm -rf "$B"; mkdir -p "$B"; cp -Rp "$SAVE" "$B/save"; defaults export unity.Team17.Overcooked2 "$B/prefs.plist"; cp -Rp "$DIYSAVE" "$B/diysave"
for i in "${!CFGS[@]}"; do [ -f "${CFGS[$i]}" ] && cp -p "${CFGS[$i]}" "$B/cfg$i"; done
restore() {  # always runs, even if this script is killed mid-run
  pkill -f "$GAME" 2>/dev/null; sleep 2
  rm -rf "$SAVE"; cp -Rp "$B/save" "$SAVE"; defaults import unity.Team17.Overcooked2 "$B/prefs.plist"
  rm -rf "$DIYSAVE"; cp -Rp "$B/diysave" "$DIYSAVE"
  for i in "${!CFGS[@]}"; do rm -f "${CFGS[$i]}"; [ -f "$B/cfg$i" ] && cp -p "$B/cfg$i" "${CFGS[$i]}"; done
  rm -rf "$G/BepInEx/plugins/MemProbe" "$G/BepInEx/plugins/ChefMemory" "$G/BepInEx/probe"; rm -f "$LOCK"
}
trap restore EXIT INT TERM HUP
rm -f "${CFGS[0]}"
mkdir -p "$G/BepInEx/plugins/MemProbe" "$G/BepInEx/plugins/ChefMemory" "$G/BepInEx/probe"
cp "$WORK/MemProbe.dll" "$G/BepInEx/plugins/MemProbe/"; cp "$WORK/ChefMemory.dll" "$G/BepInEx/plugins/ChefMemory/"
OUT="$WORK/probe-out"; rm -rf "$OUT"; result=0; n=0
for spec in "$@"; do
  n=$((n + 1)); mkdir -p "$OUT/$n"
  echo "$spec" > "$G/BepInEx/probe/memprobe.txt"; rm -f "$G/BepInEx/probe/"*.png
  : > "$G/BepInEx/LogOutput.log"
  echo "launch $n: $spec"
  (cd "$G" && ./run_bepinex.sh > /dev/null 2>&1 &)
  for i in $(seq 1 60); do sleep 3; grep -q "PROBE DONE" "$G/BepInEx/LogOutput.log" && break; done
  for i in $(seq 1 10); do pgrep -f "$GAME" >/dev/null || break; sleep 1; done; pkill -f "$GAME" 2>/dev/null; sleep 2
  cp "$G/BepInEx/LogOutput.log" "$OUT/$n/LogOutput.log"; cp "$G/BepInEx/probe/"*.png "$OUT/$n/" 2>/dev/null
  cp "${CFGS[0]}" "$OUT/$n/chefs.cfg" 2>/dev/null
  grep -E "PROBE|Chef Memory|ChefMemory|remembers|gets back|^\[(Error|Fatal)" "$OUT/$n/LogOutput.log" | tee "$OUT/$n/summary.txt"
  grep -q "PROBE DONE fails=0" "$OUT/$n/LogOutput.log" || result=1
done
[ $result = 0 ] && echo "PASS. Output: $OUT" || echo "FAIL. Output: $OUT"
exit $result
