#!/bin/bash
# mcs build of LastFrontier on the Mac (mirrors build.cmd). Compiles every .cs under this folder except tests/ and probe/.
# Usage: build.sh [out.dll]. Never installs.
set -e
SRC="$(cd "$(dirname "$0")" && pwd)"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
OUT="${1:-$SRC/../../.tools/frontier-work/out/LastFrontier.dll}"
mkdir -p "$(dirname "$OUT")"; rm -f "$OUT"
[ -f "$M/Assembly-CSharp.dll" ] || { echo "Overcooked! 2 not found at $G"; exit 1; }
[ -f "$C/BepInEx.dll" ] || { echo "BepInEx not found in $C"; exit 1; }
refs=()
for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule \
  UnityEngine.UI UnityEngine.UIModule UnityEngine.TextRenderingModule UnityEngine.InputModule UnityEngine.IMGUIModule \
  UnityEngine.AnimationModule UnityEngine.AudioModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule \
  UnityEngine.AssetBundleModule UnityEngine.JSONSerializeModule; do refs+=("-r:$M/$d.dll"); done
refs+=("-r:$C/BepInEx.dll" "-r:$C/0Harmony.dll")
res=()
if [ -f "$SRC/lang.tsv" ]; then res+=("-resource:$SRC/lang.tsv,LastFrontier.lang.tsv"); else echo "warning: lang.tsv missing, not embedded"; fi
res+=("-resource:$SRC/levels/homestead.grid,LastFrontier.homestead.grid")
srcs=()
while IFS= read -r -d '' f; do srcs+=("$f"); done < <(find "$SRC" -name '*.cs' -not -path "$SRC/tests/*" -not -path "$SRC/probe/*" -print0 | sort -z)
[ ${#srcs[@]} -gt 0 ] || { echo "no .cs files under $SRC"; exit 1; }
if ! mcs -nologo -noconfig -nostdlib+ -target:library -optimize+ -langversion:5 -out:"$OUT" "${refs[@]}" "${res[@]}" "${srcs[@]}"; then
    echo "Build FAILED."; exit 1
fi
[ -f "$OUT" ] || { echo "Build FAILED: no $OUT"; exit 1; }
echo "Built: $OUT (${#srcs[@]} files)"
