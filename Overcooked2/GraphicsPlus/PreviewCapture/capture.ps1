# Takes the screenshots for the Graphics Plus preview pictures (development tool, not shipped).
#   powershell -ExecutionPolicy Bypass -File capture.ps1 [-Steps steps.txt] [-Out <folder>] [-Minutes 30]
#       [-GraphicsPlusDll <a build to use for this run only; the installed one is put back after>]
# Builds Capture.cs into a throwaway plugin, backs up BepInEx\config, starts the game through
# Steam, waits for the steps to finish, then closes the game and puts the config back and the
# plugin away, whatever happened. The screenshots land in -Out (default: .\shots).
# Close the game first. The game runs full screen while it works: leave the PC alone.
param(
    [string]$Steps = (Join-Path $PSScriptRoot 'steps.txt'),
    [string]$Out = (Join-Path $PSScriptRoot 'shots'),
    [int]$Minutes = 30,
    [string]$GraphicsPlusDll = ''
)
$ErrorActionPreference = 'Stop'
$game = if ($env:GAME_DIR) { $env:GAME_DIR } else { & {
    # Overcooked! 2 (Steam, Mono build), found through Steam's registry entries,
    # its libraryfolders.vdf and the game's appmanifest. Returns nothing if it isn't found.
    $appId = '728880'
    $roots = @()
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        $item = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        if ($item.SteamPath)   { $roots += $item.SteamPath }
        if ($item.InstallPath) { $roots += $item.InstallPath }
    }
    foreach ($root in ($roots | Select-Object -Unique)) {
        $libs = @($root)
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += $m.Groups[1].Value -replace '\\\\', '\' }
        }
        foreach ($lib in ($libs | Select-Object -Unique)) {
            $candidates = @()
            $manifest = Join-Path $lib "steamapps\appmanifest_$appId.acf"
            if (Test-Path -LiteralPath $manifest) {
                $m = [regex]::Match((Get-Content -LiteralPath $manifest -Raw), '"installdir"\s+"([^"]+)"')
                if ($m.Success) { $candidates += Join-Path $lib "steamapps\common\$($m.Groups[1].Value)" }
            }
            $candidates += Join-Path $lib 'steamapps\common\Overcooked! 2'
            foreach ($c in $candidates) {
                if (Test-Path -LiteralPath (Join-Path $c 'Overcooked2.exe')) { return $c }
            }
        }
    }
} }
$managed = Join-Path $game 'Overcooked2_Data\Managed'
$core = Join-Path $game 'BepInEx\core'
$plugin = Join-Path $game 'BepInEx\plugins\zzPreviewCapture'
$work = Join-Path $game 'BepInEx\capture'
$config = Join-Path $game 'BepInEx\config'
$backup = Join-Path $env:TEMP 'graphicsplus-capture-config'
$log = Join-Path $game 'BepInEx\LogOutput.log'
$installed = Join-Path $game 'BepInEx\plugins\GraphicsPlus\GraphicsPlus.dll'
$keptDll = Join-Path $env:TEMP 'graphicsplus-capture-installed.dll'

if (Get-Process Overcooked2 -ErrorAction SilentlyContinue) { throw 'Overcooked! 2 is running: close it first.' }
if ($GraphicsPlusDll -and (Test-Path $keptDll)) { throw "The installed GraphicsPlus.dll from an earlier run is still at $keptDll. Put it back at $installed first." }
if (Test-Path $backup) { throw "A config backup from an earlier run is still at $backup. Put it back into $config (or delete it) first." }

# Build.
$dll = Join-Path $env:TEMP 'zzPreviewCapture.dll'
$refs = Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -notin 'Mono.Security.dll', 'GalaxyCSharp.dll' } | ForEach-Object { '/r:' + $_.FullName }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc /nologo /noconfig /nostdlib+ /target:library /langversion:5 "/out:$dll" @refs "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" (Join-Path $PSScriptRoot 'Capture.cs')
if ($LASTEXITCODE -ne 0) { throw 'Capture.cs did not build.' }

Copy-Item $config $backup -Recurse
if ($GraphicsPlusDll) { Copy-Item $installed $keptDll -Force; Copy-Item $GraphicsPlusDll $installed -Force }
try {
    # Other mods' screens would hold the kitchen: Slot Picker off for the run (the config is put back after).
    $slot = Join-Path $config 'com.manhl.overcooked2.slotpicker.cfg'
    if (Test-Path $slot) { (Get-Content $slot) -replace '^Enabled = true', 'Enabled = false' | Set-Content $slot -Encoding UTF8 }

    New-Item -ItemType Directory -Force $plugin, $work | Out-Null
    Copy-Item $dll (Join-Path $plugin 'zzPreviewCapture.dll') -Force
    Copy-Item $Steps (Join-Path $work 'steps.txt') -Force
    Get-ChildItem $work -Filter *.png | Remove-Item
    if (Test-Path $log) { Clear-Content $log }

    Start-Process 'steam://rungameid/728880'
    $until = (Get-Date).AddMinutes($Minutes)
    $done = $false
    while ((Get-Date) -lt $until) {
        Start-Sleep -Seconds 5
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern 'CAPTURE DONE' -Quiet)) { $done = $true; break }
        if (((Get-Date) - $until.AddMinutes(-$Minutes)).TotalSeconds -gt 90 -and -not (Get-Process Overcooked2 -ErrorAction SilentlyContinue)) { break }
    }
    Start-Sleep -Seconds 3
}
finally {
    Get-Process Overcooked2 -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 3
    Remove-Item $plugin -Recurse -Force -ErrorAction SilentlyContinue
    if ($GraphicsPlusDll) { Copy-Item $keptDll $installed -Force; Remove-Item $keptDll -Force }
    Remove-Item $config -Recurse -Force
    Copy-Item $backup $config -Recurse
    Remove-Item $backup -Recurse -Force
    New-Item -ItemType Directory -Force $Out | Out-Null
    Get-ChildItem $Out -Filter *.png | Remove-Item
    if (Test-Path $work) {
        Get-ChildItem $work -Filter *.png | Move-Item -Destination $Out
        Remove-Item $work -Recurse -Force
    }
    if (Test-Path $log) { Copy-Item $log (Join-Path $Out 'log.txt') -Force }
}
if ($done) { 'Capture finished: ' + $Out } else { 'Capture did not finish; see ' + (Join-Path $Out 'log.txt') }
