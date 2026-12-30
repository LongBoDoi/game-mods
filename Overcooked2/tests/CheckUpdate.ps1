<#
    Checks what Install.ps1 -Update (what Mod Updater runs while the game starts) installs, by
    running the real installer against a throwaway game folder.

    An update upgrades the mods that are there and installs the rest of the release, except those
    in the uninstalled list; -Add names mods to install even if they were uninstalled (Mod Updater's
    Install button in MOD Settings), and a companion whose third-party plugin is missing is still
    skipped. Mods that left the collection (OC2Tweaks, DIYChefFix, the Relay Kitchen level) are taken
    back out. A third-party pack replaces only its own entries: plugins added by hand stay, and its
    save files survive both installing and removing it.

    Needs every mod's build.cmd run with OC2_BUILD_OUT set to ..\dist (otherwise the installer
    downloads the release instead), and a real BepInEx.dll to copy in so the installer sees a loader.

        powershell -NoProfile -File tests\CheckUpdate.ps1

    On a Mac: sh ModUpdater/pwsh.sh tests/CheckUpdate.ps1. It checks the Mac game's layout there; -Windows checks
    the Windows one instead, on a copy of the installer told that it isn't on a Mac.
#>
param(
    [string]$GameDir = $(if ($IsMacOS) { "$HOME/Library/Application Support/Steam/steamapps/common/Overcooked! 2" } else { 'E:\Steam\steamapps\common\Overcooked! 2' }),
    [string]$Installer = (Join-Path $PSScriptRoot '..\installer\Install.ps1'),
    [switch]$Windows
)
$ErrorActionPreference = 'Stop'
$mac = $IsMacOS -and -not $Windows
$powershell = if ($IsMacOS) { Join-Path $PSHOME 'pwsh' } else { 'powershell' }
$game = if ($mac) { 'Overcooked2.app/Contents/MacOS/Overcooked2', 'libdoorstop.dylib', 'Overcooked2.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll' }
        else { 'Overcooked2.exe', 'winhttp.dll', 'Overcooked2_Data\Managed\Assembly-CSharp.dll' }

$bepInEx = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
if (-not (Test-Path -LiteralPath $bepInEx)) {
    throw "Need a real BepInEx.dll to copy into the sandbox; not found at $bepInEx. Pass -GameDir."
}
$Installer = (Resolve-Path -LiteralPath $Installer).Path

$root = Join-Path ([IO.Path]::GetTempPath()) ('oc2update-' + [Guid]::NewGuid().ToString('N'))
$failed = @()
$checked = 0
if ($IsMacOS -and $Windows) {
    # Next to the real one, so it finds ..\dist too.
    $text = [IO.File]::ReadAllText($Installer)
    $Installer = Join-Path (Split-Path -Parent $Installer) "Install-as-windows-$PID.ps1"
    $asWindows = $text.Replace('$mac = [bool]$IsMacOS', '$mac = $false')
    if ($asWindows -eq $text) { throw 'Install.ps1 no longer sets $mac the way this test replaces it.' }
    [IO.File]::WriteAllText($Installer, $asWindows)
}
function Check($ok, $what) {
    if ($ok) { $script:checked++ } else { Write-Host "  FAIL $what" -ForegroundColor Red; $script:failed += $what }
}

$plugins = Join-Path $root 'BepInEx\plugins'
$config  = Join-Path $root 'BepInEx\config'
function Installed($mod) { Test-Path -LiteralPath (Join-Path $plugins "$mod\$mod.dll") }
function Invoke-Installer([string[]]$arguments) {
    & $powershell -NoProfile -ExecutionPolicy Bypass -File $Installer -GameDir $root @arguments | Out-Null
    return $LASTEXITCODE
}

try {
    # --- a player on an older release: ChefSkills and Mod Updater, plus the retired mods -------
    New-Item -ItemType Directory -Force -Path (Join-Path $root 'BepInEx\core') | Out-Null
    New-Item -ItemType Directory -Force -Path $config | Out-Null
    foreach ($stub in $game) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent (Join-Path $root $stub)) | Out-Null
        Set-Content -LiteralPath (Join-Path $root $stub) -Value 'stub' -Encoding Ascii
    }
    Copy-Item -LiteralPath $bepInEx -Destination (Join-Path $root 'BepInEx\core\BepInEx.dll')
    foreach ($stub in 'ChefSkills\ChefSkills.dll', 'ModUpdater\ModUpdater.dll', 'OC2Tweaks\OC2Tweaks.dll',
                      'RandomLevel\RandomLevel.dll', 'RandomLevel\keep.txt', 'DIYChefFix\DIYChefFix.dll',
                      'OC2DIYLevel\OC2DIYLevel.dll', 'OC2DIYLevel\levels\manhl_relay_kitchen\info_manhl_relay',
                      'ChefCam\ChefCam.dll', 'LastFrontier\LastFrontier.dll', 'OC2DIYLevel\levels\lastfrontier\info_lastfrontier') {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent (Join-Path $plugins $stub)) | Out-Null
        Set-Content -LiteralPath (Join-Path $plugins $stub) -Value 'old' -Encoding Ascii
    }
    # Uninstalled before: an update must leave it out.
    Set-Content -LiteralPath (Join-Path $config 'com.manhl.overcooked2.uninstalled.txt') -Value 'SlotPicker' -Encoding Ascii

    Check ((Invoke-Installer '-Update') -eq 0) 'update exited 0'
    Check ((Get-Content -LiteralPath (Join-Path $plugins 'ChefSkills\ChefSkills.dll') -Raw) -ne "old$([Environment]::NewLine)") 'installed mod upgraded'
    Check (Test-Path -LiteralPath (Join-Path $plugins 'ModUpdater\ModUpdater.ps1')) 'Mod Updater upgraded with its script'
    Check (Test-Path -LiteralPath (Join-Path $plugins 'ModUpdater\pwsh.sh')) 'Mod Updater upgraded with its Mac starter'
    Check (Test-Path -LiteralPath (Join-Path $root 'BepInEx\patchers\ModUpdater.Preloader.dll')) 'its launch step is in patchers'
    Check (Installed 'TiengViet') 'update installed TiengViet'
    Check (-not (Installed 'SlotPicker')) 'update left out SlotPicker, which is in the uninstalled list'
    Check (-not (Test-Path -LiteralPath (Join-Path $plugins 'OC2Tweaks'))) 'retired OC2Tweaks removed with its folder'
    Check (Installed 'LevelBrowser') 'LevelBrowser replaced RandomLevel with OC2DIYLevel there'
    Check (-not (Installed 'RandomLevel')) 'renamed RandomLevel removed'
    Check (Test-Path -LiteralPath (Join-Path $plugins 'RandomLevel\keep.txt')) 'other files in its folder kept'
    Check (-not (Test-Path -LiteralPath (Join-Path $plugins 'OC2DIYLevel\levels\manhl_relay_kitchen'))) 'retired Relay Kitchen level removed'
    Check (Installed 'EmoteSync') 'update installed EmoteSync'
    Check (Installed 'GraphicsPlus') 'update installed GraphicsPlus'
    Check (-not (Installed 'DIYChefFix')) 'retired DIYChefFix removed'
    Check (-not (Installed 'ChefCam')) 'retired ChefCam removed'
    Check (-not (Installed 'LastFrontier')) 'retired LastFrontier removed'
    Check (-not (Test-Path -LiteralPath (Join-Path $plugins 'OC2DIYLevel\levels\lastfrontier'))) 'retired LastFrontier scenes removed'

    # --- -Add installs the mods named along with the update ------------------------------------
    Check ((Invoke-Installer '-Update', '-Add', 'TiengViet,EmoteSync') -eq 0) 'update -Add exited 0'
    Check (Installed 'TiengViet') 'update -Add installed TiengViet'
    Check (Installed 'EmoteSync') 'update -Add installed EmoteSync'
    Check ((Invoke-Installer '-Uninstall', '-Only', 'TiengViet', '-Yes') -eq 0) 'uninstall exited 0'
    Check ((Invoke-Installer '-Update') -eq 0) 'third update exited 0'
    Check (-not (Installed 'TiengViet')) 'update did not bring back TiengViet after it was removed'
    Check ((Invoke-Installer '-Add', 'TiengViet') -ne 0) '-Add without -Update refused'

    # --- GraphicsPlus: installed by hand, then upgraded by updates like the rest ---------------
    Check ((Invoke-Installer '-Only', 'GraphicsPlus', '-Yes') -eq 0) 'install GraphicsPlus exited 0'
    Check (Installed 'GraphicsPlus') 'GraphicsPlus installed when picked'
    Set-Content -LiteralPath (Join-Path $plugins 'GraphicsPlus\GraphicsPlus.dll') -Value 'old' -Encoding Ascii
    Check ((Invoke-Installer '-Update') -eq 0) 'update with GraphicsPlus exited 0'
    Check ((Get-Content -LiteralPath (Join-Path $plugins 'GraphicsPlus\GraphicsPlus.dll') -Raw) -ne "old$([Environment]::NewLine)") 'update upgraded GraphicsPlus'

    # --- a companion chosen by hand without its third-party plugin is skipped -----------------
    Remove-Item -LiteralPath (Join-Path $plugins 'OC2DIYLevel') -Recurse -Force
    Check ((Invoke-Installer '-Uninstall', '-Only', 'LevelBrowser', '-Yes') -eq 0) 'uninstall LevelBrowser exited 0'
    Invoke-Installer '-Only', 'LevelBrowser', '-Yes' | Out-Null
    Check (-not (Installed 'LevelBrowser')) 'LevelBrowser skipped without OC2DIYLevel'
    Invoke-Installer '-Update', '-Add', 'LevelBrowser' | Out-Null
    Check (-not (Installed 'LevelBrowser')) 'update -Add LevelBrowser skipped without OC2DIYLevel'

    # --- a third-party pack: hand-installed plugins and the pack's saves survive it ------------
    $other = Join-Path $plugins 'Other\x.dll'
    $save  = Join-Path $plugins 'OC2DIYLevel\savefiles\slot.sav'
    foreach ($stub in $other, $save) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $stub) | Out-Null
        Set-Content -LiteralPath $stub -Value 'mine' -Encoding Ascii
    }
    $packSrc = Join-Path $root 'packsrc'
    foreach ($stub in 'plugins\OC2DIYLevel\OC2DIYLevel.dll', 'plugins\PackExtra.dll') {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent (Join-Path $packSrc $stub)) | Out-Null
        Set-Content -LiteralPath (Join-Path $packSrc $stub) -Value 'pack' -Encoding Ascii
    }
    $packZip = Join-Path $root 'pack.zip'
    if ($mac) {
        # As Windows makes them: \ between folders, and "made on Windows" (0) in each central directory entry.
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::Open($packZip, 'Create')
        foreach ($name in 'plugins\OC2DIYLevel\OC2DIYLevel.dll', 'plugins\PackExtra.dll', "plugins\OC2DIYLevel\levels\$([char]0x5929)\info_x") {
            $out = $zip.CreateEntry($name).Open(); $out.WriteByte(65); $out.Dispose()
        }
        $zip.Dispose()
        $bytes = [IO.File]::ReadAllBytes($packZip)
        for ($i = 0; $i -lt $bytes.Length - 5; $i++) {
            if ($bytes[$i] -eq 0x50 -and $bytes[$i + 1] -eq 0x4B -and $bytes[$i + 2] -eq 1 -and $bytes[$i + 3] -eq 2) { $bytes[$i + 5] = 0 }
        }
        [IO.File]::WriteAllBytes($packZip, $bytes)
    } else { Compress-Archive -Path (Join-Path $packSrc 'plugins') -DestinationPath $packZip }
    Check ((Invoke-Installer '-Only', 'ThirdParty', '-ThirdPartyZip', $packZip, '-Yes') -eq 0) 'pack install exited 0'
    Check (Test-Path -LiteralPath (Join-Path $plugins 'PackExtra.dll')) 'pack installed'
    if ($mac) { Check (Test-Path -LiteralPath (Join-Path $plugins "OC2DIYLevel/levels/$([char]0x5929)/info_x")) 'folders and Chinese names of a Windows zip kept' }
    Check (Test-Path -LiteralPath $other) 'pack install kept a hand-installed plugin'
    Check (Test-Path -LiteralPath $save) 'pack install kept the pack save files'
    Check ((Invoke-Installer '-Uninstall', '-Only', 'ThirdParty', '-Yes') -eq 0) 'pack removal exited 0'
    Check (-not (Test-Path -LiteralPath (Join-Path $plugins 'PackExtra.dll'))) 'pack removed'
    Check (Test-Path -LiteralPath $other) 'pack removal kept a hand-installed plugin'
    Check ((Invoke-Installer '-Only', 'ThirdParty', '-ThirdPartyZip', $packZip, '-Yes') -eq 0) 'pack reinstall exited 0'
    Check (Test-Path -LiteralPath $save) 'pack save files back after remove and reinstall'

    if ($failed.Count) { throw "$($failed.Count) check(s) failed." }
    Write-Host "PASS: $checked checks (-Update installs all but uninstalled mods, -Add installs, requirements respected, retired mods dropped, pack keeps other plugins and saves)."
} finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue }
    if ($IsMacOS -and $Windows) { Remove-Item -LiteralPath $Installer -Force -ErrorAction SilentlyContinue }
}
