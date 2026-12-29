#!/bin/bash
# Runs EmoteNet as three machines over a pretend Steam (no game needed; mono's mcs). Non-zero exit when a check fails.
set -eu
P="$(cd "$(dirname "$0")" && pwd)"; S="$(dirname "$P")"; O="$(mktemp -d)"; trap 'rm -rf "$O"' EXIT
mcs -nologo -target:library -out:"$O/Stubs.dll" "$P/Stubs.cs"
for i in 1 2 3; do  # one assembly each: a machine's state is static
  mcs -nologo -langversion:5 -target:library -out:"$O/Node$i.dll" -r:"$O/Stubs.dll" "$P/Node.cs" "$S/src/EmoteNet.cs" "$S/src/EmoteProfile.cs" "$S/src/Emotes.cs"
done
mcs -nologo -out:"$O/NetSim.exe" -r:"$O/Stubs.dll" "$P/NetSim.cs"
mono "$O/NetSim.exe" "$O"/Node{1,2,3}.dll
