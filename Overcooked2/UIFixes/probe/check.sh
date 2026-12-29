#!/bin/bash
# Checks where UI Fixes puts the ingredients, without the game, in a second (Mac).
set -e
P="$(cd "$(dirname "$0")" && pwd)"; O="$P/../../../.tools/uifixes-work/check"; G="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2"
mkdir -p "$O"; refs=()
for d in Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.UI UnityEngine.UIModule UnityEngine.TextRenderingModule BepInEx 0Harmony; do
  f="$G/Overcooked2.app/Contents/Resources/Data/Managed/$d.dll"; [ -f "$f" ] || f="$G/BepInEx/core/$d.dll"
  ln -sf "$f" "$O/"; refs+=("-r:$O/$d.dll")
done
mcs -nologo -langversion:5 -out:"$O/check.exe" "${refs[@]}" "$P/Check.cs" "$P"/../src/*.cs
mono "$O/check.exe"
