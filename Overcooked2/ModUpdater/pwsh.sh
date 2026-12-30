#!/bin/sh
# Runs a PowerShell script on a Mac: sh pwsh.sh <script.ps1> [its arguments]
# Install.sh and Mod Updater use it. A Mac has no PowerShell of its own, so without one this downloads
# Microsoft's PowerShell 7 (about 65 MB, once) into the user's Library; nothing is installed system-wide.
# Started as /bin/sh on purpose: macOS clears DYLD_* for it, which keeps the game's mod loader out of PowerShell.
# shortcut: an older version's folder stays behind when the version below goes up, clean up once that adds up.
version=7.6.11
home="$HOME/Library/Application Support/OC2Mods"
pwsh="$home/powershell-$version/pwsh"

if [ ! -x "$pwsh" ]; then
    for installed in /usr/local/bin/pwsh /opt/homebrew/bin/pwsh; do
        [ -x "$installed" ] && pwsh="$installed" && break
    done
fi

if [ ! -x "$pwsh" ]; then
    # Not uname -m: it says x86_64 when the game, which runs under Rosetta, starts this.
    if [ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ]; then
        arch=arm64; sum=6af1cfb0751ba648e58a200c25dd90aed7407b4ea07c6b22cb7791fe6ddb5b69
    else
        arch=x64; sum=8d6eece785c833d39c28460c782dbf144b32036d408da5d9c763dca3b85d2a6c
    fi
    echo "Downloading PowerShell $version, which the installer runs on (about 65 MB, only this once)..."
    mkdir -p "$home" && work="$(mktemp -d "$home/download.XXXXXX")" || exit 1
    trap 'rm -rf "${work:?}"' EXIT
    trap 'exit 1' INT TERM HUP
    # In Terminal with a progress bar. Without one the game is waiting (it gives up after 5 minutes): stop before that.
    if [ -t 2 ]; then show="-#"; else show="-sS --max-time 240"; fi
    # shellcheck disable=SC2086
    curl -fL $show --connect-timeout 15 -o "$work/pwsh.tar.gz" \
        "https://github.com/PowerShell/PowerShell/releases/download/v$version/powershell-$version-osx-$arch.tar.gz" ||
        { echo "ERROR: PowerShell could not be downloaded. Check the internet connection and try again." >&2; exit 1; }
    echo "$sum  $work/pwsh.tar.gz" | shasum -a 256 -c - > /dev/null 2>&1 ||
        { echo "ERROR: The PowerShell download is damaged. Try again." >&2; exit 1; }
    mkdir "$work/x" && tar -xzf "$work/pwsh.tar.gz" -C "$work/x" && chmod +x "$work/x/pwsh" || exit 1
    # Moved in whole, so a stopped download never looks installed.
    [ -x "$pwsh" ] || mv "$work/x" "$home/powershell-$version" || exit 1
    rm -rf "${work:?}"
    trap - EXIT
fi

exec "$pwsh" -NoLogo -NoProfile -File "$@"
