<#
    Installs Streamer Life Tweaks (F1 panel: instant bag <-> hand, instant pick-up, no hack attacks,
    easy Countar Strika bots).

    - Finds the game through Steam (or use -GameDir "D:\path\to\Streamer Life Simulator").
      Either the game's Steam folder or its windows_content folder (where the .exe is) will do.
    - Installs BepInEx 5 (x64) if it is not there yet (a BepInEx zip placed next to this script, or downloaded).
    - Copies StreamerTweaks.dll into windows_content\BepInEx\plugins\StreamerTweaks\.

    The mod files are taken from this script's folder (release zip) or from ..\dist (repo checkout,
    after build.cmd).

    -Uninstall removes only the mod; BepInEx is left in place.
#>
param(
    [string]$GameDir,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

$BepInExVersion = '5.4.23.2'
$BepInExZipName = "BepInEx_win_x64_$BepInExVersion.zip"
$BepInExUrl     = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/$BepInExZipName"
$AppId          = '1261040'
$GameFolderName = 'Streamer Life Simulator'
$GameExeName    = 'Streamer Life Simulator.exe'
$PluginName     = 'StreamerTweaks'

function Write-Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Fail($msg)       { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

# The game's .exe sits in windows_content\ under its Steam folder; accept either folder.
function Resolve-GameDir($dir) {
    if (-not $dir -or -not (Test-Path -LiteralPath $dir)) { return $null }
    foreach ($d in $dir, (Join-Path $dir 'windows_content')) {
        if (Test-Path -LiteralPath (Join-Path $d $GameExeName)) { return $d }
    }
    return $null
}

function Find-GameDir {
    $steamRoots = @()
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        try {
            $item = Get-ItemProperty -Path $key -ErrorAction Stop
            if ($item.SteamPath)   { $steamRoots += $item.SteamPath }
            if ($item.InstallPath) { $steamRoots += $item.InstallPath }
        } catch {}
    }

    $libraries = @()
    foreach ($root in ($steamRoots | Select-Object -Unique)) {
        $root = $root -replace '/', '\'
        $libraries += $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }

    foreach ($lib in ($libraries | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $lib)) { continue }   # Join-Path throws for a drive that is not there (unplugged library)
        # Prefer the folder named in the app manifest, fall back to the default name.
        $candidates = @()
        $manifest = Join-Path $lib "steamapps\appmanifest_$AppId.acf"
        if (Test-Path -LiteralPath $manifest) {
            $m = [regex]::Match((Get-Content -LiteralPath $manifest -Raw), '"installdir"\s+"([^"]+)"')
            if ($m.Success) { $candidates += Join-Path $lib "steamapps\common\$($m.Groups[1].Value)" }
        }
        $candidates += Join-Path $lib "steamapps\common\$GameFolderName"
        foreach ($c in $candidates) {
            $found = Resolve-GameDir $c
            if ($found) { return $found }
        }
    }
    return $null
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path

# Release zip: files sit next to this script. Repo checkout: build.cmd stages them in ..\dist.
function Find-Payload($name) {
    foreach ($dir in $here, (Join-Path $here '..\dist')) {
        $p = Join-Path $dir $name
        if (Test-Path -LiteralPath $p) { return (Resolve-Path -LiteralPath $p).Path }
    }
    return $null
}

# --- Locate the game --------------------------------------------------------
if ($GameDir) {
    $GameDir = Resolve-GameDir $GameDir.Trim('"', ' ')
} else {
    Write-Step 'Looking for Streamer Life Simulator in your Steam libraries...'
    $GameDir = Find-GameDir
}
if (-not $GameDir) {
    Write-Host 'Could not find Streamer Life Simulator automatically.' -ForegroundColor Yellow
    $typed = (Read-Host "Paste the game folder (the one containing $GameExeName)").Trim('"', ' ')
    $GameDir = Resolve-GameDir $typed
    if (-not $GameDir) { Fail "$GameExeName not found in '$typed'." }
}
Write-Host "    Game folder: $GameDir"

$gameExe = (Resolve-Path -LiteralPath (Join-Path $GameDir $GameExeName)).Path
$running = Get-Process -Name 'Streamer Life Simulator' -ErrorAction SilentlyContinue |
    Where-Object { -not $_.Path -or $_.Path -eq $gameExe }
if ($running) {
    Fail 'Streamer Life Simulator is running. Close the game and run the installer again.'
}

$pluginDir = Join-Path $GameDir "BepInEx\plugins\$PluginName"

# --- Uninstall --------------------------------------------------------------
if ($Uninstall) {
    if (Test-Path -LiteralPath $pluginDir) {
        Remove-Item -LiteralPath $pluginDir -Recurse -Force
        Write-Step 'Streamer Life Tweaks removed. (BepInEx was left installed; delete winhttp.dll in the game''s windows_content folder to disable all mods.)'
    } else {
        Write-Step 'Streamer Life Tweaks is not installed; nothing to remove.'
    }
    exit 0
}

$dll = Find-Payload "$PluginName.dll"
if (-not $dll) { Fail "$PluginName.dll not found next to this installer (or in ..\dist - run StreamerTweaks\build.cmd first)." }

# --- BepInEx ----------------------------------------------------------------
$bepCore = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
$loader  = Join-Path $GameDir 'winhttp.dll'
if ((Test-Path -LiteralPath $bepCore) -and (Test-Path -LiteralPath $loader)) {
    Write-Step 'BepInEx is already installed.'
} else {
    Write-Step "Installing BepInEx $BepInExVersion..."
    $zip = Find-Payload $BepInExZipName
    $downloaded = $false
    if (-not $zip) {
        $zip = Join-Path $env:TEMP $BepInExZipName
        Write-Host "    Downloading $BepInExUrl"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'   # the progress bar makes 5.1's download crawl
        try {
            Invoke-WebRequest -Uri $BepInExUrl -OutFile $zip -UseBasicParsing
        } catch {
            Fail "Download failed: $($_.Exception.Message)"
        }
        $downloaded = $true
    }
    Expand-Archive -LiteralPath $zip -DestinationPath $GameDir -Force
    if ($downloaded) { Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue }
}

# --- The mod ----------------------------------------------------------------
Write-Step 'Installing Streamer Life Tweaks...'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item -LiteralPath $dll -Destination $pluginDir -Force

Write-Host ''
Write-Host 'Done! Launch Streamer Life Simulator and press F1 in-game to open the panel.' -ForegroundColor Green
Write-Host 'All four tweaks start switched on: instant bag <-> hand, instant pick-up, no hack attacks and easy Countar Strika bots.'
Write-Host 'Settings are saved to:'
Write-Host "    $(Join-Path $GameDir 'BepInEx\config\manhl.streamerlife.tweaks.cfg')"
