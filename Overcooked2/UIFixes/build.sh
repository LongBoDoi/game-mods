#!/bin/bash
# mcs build of UIFixes on the Mac (mirrors build.cmd). Usage: build.sh [out.dll]. Never installs.
set -e
SRC="$(cd "$(dirname "$0")" && pwd)"
G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
M="$G/Overcooked2.app/Contents/Resources/Data/Managed"; C="$G/BepInEx/core"
OUT="${1:-$SRC/../../.tools/uifixes-work/UIFixes.dll}"
mkdir -p "$(dirname "$OUT")"; rm -f "$OUT"
[ -f "$M/Assembly-CSharp.dll" ] || { echo "Overcooked! 2 not found at $G"; exit 1; }
refs=()
for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule \
  UnityEngine.PhysicsModule UnityEngine.UI UnityEngine.UIModule UnityEngine.TextRenderingModule; do refs+=("-r:$M/$d.dll"); done
refs+=("-r:$C/BepInEx.dll" "-r:$C/0Harmony.dll")
mcs -nologo -noconfig -nostdlib+ -target:library -optimize+ -langversion:5 -out:"$OUT" "${refs[@]}" \
  "-resource:$SRC/lang.tsv,UIFixes.lang.tsv" "$SRC"/src/*.cs
echo "Built: $OUT"
