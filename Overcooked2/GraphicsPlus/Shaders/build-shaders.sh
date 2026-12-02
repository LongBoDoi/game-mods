#!/bin/bash
# Builds the Graphics Plus shaders (Assets/GraphicsPlus) into ../Bundles/mac and ../Bundles/windows
# with Unity 2017.4.8f1, the version Overcooked! 2 is made with. Mac only (the editor kept in
# game-mods/.tools/Unity-2017.4.8f1; see Shaders/README.md for setting it up). The built bundles are
# committed, so building GraphicsPlus.dll (build.cmd) never needs Unity.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../../.." && pwd)"
unity="${UNITY:-$repo/.tools/Unity-2017.4.8f1/Unity.app/Contents/MacOS/Unity}"
log="$here/Logs/build-shaders.log"   # not Temp: Unity empties it on exit
[ -x "$unity" ] || { echo "Unity 2017.4.8f1 not found at $unity (set UNITY)"; exit 1; }
mkdir -p "$here/Logs"
# Unity 2017 on macOS reopens the project it used last and ignores -projectPath once it has one,
# so point its "last project" at this one first.
defaults write com.unity3d.UnityEditor5.x kProjectBasePath -string "$here"
defaults write com.unity3d.UnityEditor5.x RecentlyUsedProjectPaths-0 -string "$here"
echo "Building shaders with $unity ..."
if ! "$unity" -batchmode -nographics -quit -projectPath "$here" -executeMethod BuildShaders.Build -logFile "$log"; then
    grep -E "error|Error|GRAPHICSPLUS|licen" "$log" | head -40
    echo "Build FAILED (full log: $log)"
    exit 1
fi
grep -E "GRAPHICSPLUS|Shader error|Shader warning" "$log" | head -40
if grep -q "Shader error" "$log"; then echo "Build FAILED: shader errors (full log: $log)"; exit 1; fi
ls -l "$here/../Bundles/mac" "$here/../Bundles/windows"
