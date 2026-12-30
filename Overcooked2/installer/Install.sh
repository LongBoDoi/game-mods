#!/bin/sh
# Install.cmd for the Mac. In Terminal type "sh " (with the space), drag this file in and press Return.
# Same menu and options: sh Install.sh -All, -Only ChefSkills, -Uninstall ...; see Install.cmd and README.md.
# Release zip: the other files are in files/ next to this one. Repo checkout: beside it and in ../ModUpdater.
here="$(cd "$(dirname "$0")" && pwd)" || exit 1
if [ -f "$here/files/Install.ps1" ]; then
    exec /bin/sh "$here/files/pwsh.sh" "$here/files/Install.ps1" "$@"
fi
exec /bin/sh "$here/../ModUpdater/pwsh.sh" "$here/Install.ps1" "$@"
