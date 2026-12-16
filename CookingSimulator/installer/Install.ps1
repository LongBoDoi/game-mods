<#
    Installs Cooking Simulator Relay Co-op (online co-op for 2-4 players over Steam Datagram Relay).

    - Finds the game through Steam (or use -GameDir "D:\path\to\CookingSimulator").
    - Installs BepInEx 5.4.23.5 if it is not there yet, or replaces an older 5.4.23.x that crashes
      Unity 6 games at startup. Uses a BepInEx zip placed next to this script, or downloads it.
    - Copies RelayCoop.dll into BepInEx\plugins\RelayCoop\.

    The mod files are taken from this script's folder (release zip) or from ..\dist (repo checkout,
    after build.cmd).

    -Uninstall removes the mod; BepInEx is left in place.
#>
param(
    [string]$GameDir,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

$BepInExVersion = '5.4.23.5'
$BepInExZipName = "BepInEx_win_x64_$BepInExVersion.zip"
$BepInExUrl     = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/$BepInExZipName"
$AppId          = '641320'
$GameFolderName = 'CookingSimulator'
$GameExeName    = 'CookingSim.exe'
$PluginName     = 'RelayCoop'

function Write-Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Fail($msg)       { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

function Test-GameDir($dir) {
    return $dir -and (Test-Path -LiteralPath $dir) -and (Test-Path -LiteralPath (Join-Path $dir $GameExeName))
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
            if (Test-GameDir $c) { return $c }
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
if (-not $GameDir) {
    Write-Step 'Looking for Cooking Simulator in your Steam libraries...'
    $GameDir = Find-GameDir
}
if (-not (Test-GameDir $GameDir)) {
    Write-Host 'Could not find Cooking Simulator automatically.' -ForegroundColor Yellow
    $GameDir = (Read-Host "Paste the game folder (the one containing $GameExeName)").Trim('"', ' ')
    if (-not (Test-GameDir $GameDir)) { Fail "$GameExeName not found in '$GameDir'." }
}
Write-Host "    Game folder: $GameDir"

$gameExe = (Resolve-Path -LiteralPath (Join-Path $GameDir $GameExeName)).Path
$running = Get-Process -Name 'CookingSim' -ErrorAction SilentlyContinue |
    Where-Object { -not $_.Path -or $_.Path -eq $gameExe }
if ($running) {
    Fail 'Cooking Simulator is running. Close it and run the installer again.'
}

$pluginDir = Join-Path $GameDir "BepInEx\plugins\$PluginName"

# --- Uninstall --------------------------------------------------------------
if ($Uninstall) {
    if (Test-Path -LiteralPath $pluginDir) {
        Remove-Item -LiteralPath $pluginDir -Recurse -Force
        Write-Step 'Relay Co-op removed.'
    } else {
        Write-Step 'Relay Co-op is not installed; nothing to remove.'
    }
    Write-Host '    BepInEx was left installed; delete winhttp.dll in the game folder to disable all mods.'
    exit 0
}

$dll = Find-Payload "$PluginName.dll"
if (-not $dll) { Fail "$PluginName.dll not found next to this installer (or in ..\dist - run RelayCoop\build.cmd first)." }

# --- BepInEx ----------------------------------------------------------------
$bepCore = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
$loader  = Join-Path $GameDir 'winhttp.dll'
$installed = $null
if ((Test-Path -LiteralPath $bepCore) -and (Test-Path -LiteralPath $loader)) {
    $installed = [Version]((Get-Item -LiteralPath $bepCore).VersionInfo.FileVersion)
}
# Cooking Simulator runs on Unity 6000.3; BepInEx 5.4.23.2 and older crash Unity 6 before the title screen.
if ($installed -and $installed -ge [Version]'5.4.23.5') {
    Write-Step "BepInEx $installed is already installed."
} else {
    if ($installed) { Write-Step "Updating BepInEx $installed to $BepInExVersion (older versions crash this game)..." }
    else            { Write-Step "Installing BepInEx $BepInExVersion..." }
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
    # Overwrites BepInEx's own files only; plugins and config folders are kept.
    Expand-Archive -LiteralPath $zip -DestinationPath $GameDir -Force
    if ($downloaded) { Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue }
}

# --- The mod ----------------------------------------------------------------
Write-Step 'Installing Relay Co-op...'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item -LiteralPath $dll -Destination $pluginDir -Force

Write-Host ''
Write-Host 'Done! Start Cooking Simulator as usual. In the main menu press F8 (or the Co-op button) to host or join.' -ForegroundColor Green
Write-Host 'Settings are in:'
Write-Host "    $(Join-Path $GameDir 'BepInEx\config\com.manhl.cookingsim.relaycoop.cfg')  (created on the first start)"
