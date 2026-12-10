#!/bin/bash
# Core tests under plain mono: compiles Core/*.cs (+ Net/Pieces.cs when present) + tests/*.cs into one exe and runs it.
# Exit code 0 = every test class passed.
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

srcs=("$ROOT"/Core/*.cs)
[ -f "$ROOT/Net/Pieces.cs" ] && srcs+=("$ROOT/Net/Pieces.cs")
srcs+=("$ROOT/Art/SceneryPlan.cs")
srcs+=("$ROOT"/tests/*.cs)

# Core also ships inside the game build (mscorlib 2.0 / .NET 3.5): check it compiles against the game's own libraries.
M="$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2/Overcooked2.app/Contents/Resources/Data/Managed"
if [ -f "$M/mscorlib.dll" ]; then
    lib=("$ROOT"/Core/*.cs)
    [ -f "$ROOT/Net/Pieces.cs" ] && lib+=("$ROOT/Net/Pieces.cs")
    lib+=("$ROOT/Art/SceneryPlan.cs")
    if ! mcs -nologo -noconfig -nostdlib+ -target:library -langversion:5 -out:"$TMP/core35.dll" \
        -r:"$M/mscorlib.dll" -r:"$M/System.dll" -r:"$M/System.Core.dll" "${lib[@]}"; then
        echo "FAIL: Core does not compile against the game's .NET 3.5 libraries"; exit 1
    fi
else
    echo "note: game not found, skipped the .NET 3.5 compile check"
fi

if ! mcs -nologo -langversion:5 -target:exe -out:"$TMP/tests.exe" "${srcs[@]}"; then
    echo "FAIL: test build"; exit 1
fi
mono "$TMP/tests.exe"
