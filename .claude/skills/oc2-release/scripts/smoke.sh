#!/bin/bash
# smoke.sh <pack.py's stage folder> <steps file> <previous version> [seconds]: starts a private copy of the installed game, third-party mods and all, with the mods and
# levels of a packed release in it, as if Mod Updater had just installed it (state.txt). No window, no sound, lowest priority; the player's game,
# saves and settings are only read. Steps: Overcooked2/CustomLevels/probe/Probe.cs. Photos and log go to .tools/release-work/smoke-out/.
set -u
R="$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"; W="$R/.tools/release-work"; F="$(cd "$1" && pwd)/files"; STEPS="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"; G="$W/smoke-game"; NAME=unity.Team17.OC2NewProbe
MAIN="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"; M="$MAIN/Overcooked2.app/Contents/Resources/Data/Managed"; C="$MAIN/BepInEx/core"
pgrep -f "Overcooked2.app/Contents/MacOS" > /dev/null && { echo "a game is running"; exit 1; }
rm -rf "$G" "$W/smoke-out"; mkdir -p "$W/smoke-out"; cp -cRp "$MAIN" "$G" || exit 1
P="$G/BepInEx/plugins"; rm -rf "$G/BepInEx/cache" "$G/BepInEx/patchers"; mkdir -p "$G/BepInEx/probe" "$G/BepInEx/cache/ModUpdater" "$P/LevelProbe"
refs=(); for f in "$M"/*.dll; do case "$(basename "$f")" in Mono.Security.dll|GalaxyCSharp.dll) ;; *) refs+=("-r:$f");; esac; done
mcs -langversion:5 -nostdlib+ -target:library -out:"$P/LevelProbe/LevelProbe.dll" "${refs[@]}" -r:"$C/BepInEx.dll" -r:"$C/0Harmony.dll" "$R/Overcooked2/CustomLevels/probe/Probe.cs" 2>&1 | grep error && exit 1
for f in "$F"/*.dll; do m="$(basename "$f" .dll)"; [ "$m" = ModUpdater.Preloader ] || { mkdir -p "$P/$m"; cp "$f" "$P/$m/"; }; done
cp "$F/ModUpdater.ps1" "$P/ModUpdater/"
rm -rf "$P/ChefCam" "$P/LastFrontier" "$P/OC2DIYLevel/levels/lastfrontier"   # retired: the installer takes them out too
for s in "$F"/levels/*; do rm -rf "$P/OC2DIYLevel/levels/$(basename "$s")"; cp -R "$s" "$P/OC2DIYLevel/levels/"; done
cp "$STEPS" "$G/BepInEx/probe/steps.txt"
V="$(tr -d '\r\n' < "$F/version.txt")"; printf "state=applied\ninstalled=$V\ntime=2026-01-01T10:00:00\nadded=\nfailed=\nremoved=\nlatest=$V\nfrom=$3\n" > "$G/BepInEx/cache/ModUpdater/state.txt"
cd "$G" || exit 1
/usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $NAME" Overcooked2.app/Contents/Info.plist
python3 -I - Overcooked2.app/Contents/Resources/Data/globalgamemanagers <<'PY' || { echo "not renamed; not started"; exit 1; }
import sys
old, new = (b"\x06\0\0\0Team17\0\0\x0b\0\0\0" + n for n in (b"Overcooked2", b"OC2NewProbe"))
data = open(sys.argv[1], "rb").read(); assert data.count(old) == 1
open(sys.argv[1], "wb").write(data.replace(old, new))
PY
S="$HOME/Library/Application Support"; rm -rf "${S:?}/${NAME:?}"; cp -Rp "$S/unity.Team17.Overcooked2" "$S/$NAME"; defaults export unity.Team17.Overcooked2 - | defaults import $NAME -
: > BepInEx/LogOutput.log
taskpolicy -b ./run_bepinex.sh -batchmode -NSAppSleepDisabled YES > /dev/null 2>&1 &
GAME=$!
trap 'kill $GAME 2>/dev/null; rm -rf "${S:?}/${NAME:?}"; defaults delete $NAME 2>/dev/null' EXIT; trap 'exit 1' INT TERM HUP
for i in $(seq 1 "${4:-900}"); do sleep 1; grep -aq "PROBE DONE" BepInEx/LogOutput.log && break; kill -0 $GAME 2>/dev/null || { echo "the game quit"; break; }; done
sleep 1; cp BepInEx/probe/*.png "$W/smoke-out/" 2>/dev/null; cp BepInEx/LogOutput.log "$W/smoke-out/"; echo "run done"
