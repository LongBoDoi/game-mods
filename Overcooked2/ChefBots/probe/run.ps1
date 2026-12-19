# Windows port of run.sh. Builds ChefBots, ChefCam and BotProbe, installs them into the Steam game, lets the bots play
# a kitchen (SCENE, BOTS, SECONDS, MAP, RAYS, FIRE, LIST from the environment), copies the log and screenshots to
# .tools\chefbots-work\probe-out\, and always takes the plugins out again and puts the saves, the game's registry
# preferences and every config file back. Steam must be running. Usage: powershell -File run.ps1 [limitSeconds]
param([int]$Limit = 420)
$ErrorActionPreference = 'Stop'
$P = $PSScriptRoot; $Mod = Split-Path $P; $Repo = Split-Path (Split-Path $Mod); $Work = Join-Path $Repo '.tools\chefbots-work'
$G = $env:GAME_DIR
if (-not $G) {
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamPath -replace '/', '\'
    $libs = @($steam) + ([regex]::Matches((Get-Content -Raw (Join-Path $steam 'steamapps\libraryfolders.vdf')), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' })
    $G = $libs | ForEach-Object { Join-Path $_ 'steamapps\common\Overcooked! 2' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'Overcooked2.exe') } | Select-Object -First 1
}
if (-not $G) { throw 'Overcooked! 2 not found; set GAME_DIR' }
$env:GAME_DIR = $G
$M = Join-Path $G 'Overcooked2_Data\Managed'; $C = Join-Path $G 'BepInEx\core'; $Lock = Join-Path $G 'BepInEx\.probe-lock'
$Save = Join-Path $env:USERPROFILE 'AppData\LocalLow\Team17\Overcooked2'; $Prefs = 'HKCU\Software\Team17\Overcooked2'
$DiySave = Join-Path $G 'BepInEx\plugins\OC2DIYLevel\savefiles'; $Conf = Join-Path $G 'BepInEx\config'; $B = Join-Path $Work 'probe-backup'
$Plugins = Join-Path $G 'BepInEx\plugins'; $Probe = Join-Path $G 'BepInEx\probe'; $AppId = Join-Path $G 'steam_appid.txt'

for ($i = 0; $i -lt 120 -and -not $env:FORCE; $i++) {
    if (-not (Get-Process Overcooked2 -ErrorAction SilentlyContinue) -and -not (Test-Path $Lock)) { break }
    if ($i -eq 119) { throw "game busy for 10 min, or a killed probe left $Lock behind (then see $B): abort" }
    Start-Sleep 5
}
if ((Test-Path $B) -and -not (Test-Path (Join-Path $B 'restored'))) {
    throw "the last probe was killed before it put things back: what it changed is backed up in $B (put that back, or delete $B if the game is as it was), and it may have left plugins\ChefBots, plugins\BotProbe, BepInEx\probe and steam_appid.txt"
}
if (Test-Path (Join-Path $Plugins 'ChefBots')) { throw "ChefBots is installed in the game; the probe won't touch that install" }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { throw 'start Steam first (the game needs it)' }
$mw = Join-Path $G 'BepInEx\cache\ModUpdater'   # a pending Mod Updater install runs at launch even with CheckOnStart off
if ((Test-Path (Join-Path $mw 'changes.txt')) -or ((Test-Path (Join-Path $mw 'state.txt')) -and (Get-Content (Join-Path $mw 'state.txt') -TotalCount 1) -like 'state=available*')) { throw 'Mod Updater has an install pending: start the game once first' }

New-Item -ItemType Directory -Force $Work | Out-Null
foreach ($build in @(@{ Dir = $Mod; Out = 'out' }, @{ Dir = (Join-Path (Split-Path $Mod) 'ChefCam'); Out = 'chefcam-out' })) {   # ChefCam with its bot filter
    $env:OC2_BUILD_OUT = Join-Path $Work $build.Out
    cmd /c "`"$(Join-Path $build.Dir 'build.cmd')`"" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "build failed: $($build.Dir)" }
}
Remove-Item Env:OC2_BUILD_OUT
$refs = Get-ChildItem $M -Filter *.dll | Where-Object { $_.Name -notin 'Mono.Security.dll', 'GalaxyCSharp.dll' } | ForEach-Object { "/r:$($_.FullName)" }
$probeDll = Join-Path $Work 'BotProbe.dll'
Remove-Item $probeDll -ErrorAction SilentlyContinue
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib+ /target:library /langversion:5 "/out:$probeDll" @refs "/r:$C\BepInEx.dll" "/r:$C\0Harmony.dll" (Join-Path $P 'BotProbe.cs') | Select-String 'error' | Select-Object -First 20
if (-not (Test-Path $probeDll)) { throw 'BotProbe build failed' }

New-Item -ItemType File $Lock -Value "chefbots probe $(Get-Date)" -Force:([bool]$env:FORCE) | Out-Null   # throws if another run took the game during the builds
$ok = $false
try {   # nothing is installed yet, so a failed backup only cleans up and stops
    if (Test-Path $B) { Remove-Item -Recurse -Force $B }
    New-Item -ItemType Directory $B | Out-Null
    Copy-Item -Recurse $Save (Join-Path $B 'save'); Copy-Item -Recurse $Conf (Join-Path $B 'config')
    if (Test-Path $DiySave) { Copy-Item -Recurse $DiySave (Join-Path $B 'diysave') }
    if (Test-Path (Join-Path $Plugins 'ChefCam')) { Copy-Item -Recurse (Join-Path $Plugins 'ChefCam') (Join-Path $B 'chefcam') }
    reg export $Prefs (Join-Path $B 'prefs.reg') /y | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'could not back up the game preferences' }
    $ok = $true
}
finally { if (-not $ok) { Remove-Item -Recurse -Force $B -ErrorAction SilentlyContinue; Remove-Item $Lock -ErrorAction SilentlyContinue } }
$madeAppId = -not (Test-Path $AppId)
$game = $null
try {
    foreach ($d in 'BotProbe', 'ChefBots') { New-Item -ItemType Directory -Force (Join-Path $Plugins $d) | Out-Null }
    New-Item -ItemType Directory -Force $Probe | Out-Null
    Copy-Item $probeDll (Join-Path $Plugins 'BotProbe'); Copy-Item (Join-Path $Work 'out\ChefBots.dll') (Join-Path $Plugins 'ChefBots')
    if (Test-Path (Join-Path $Plugins 'ChefCam')) { Copy-Item (Join-Path $Work 'chefcam-out\ChefCam.dll') (Join-Path $Plugins 'ChefCam\ChefCam.dll') }
    $mu = Join-Path $Conf 'com.manhl.overcooked2.modupdater.cfg'   # no update check mid-probe
    if (Test-Path $mu) { (Get-Content $mu) -replace '^CheckOnStart = true', 'CheckOnStart = false' | Set-Content $mu -Encoding UTF8 }
    if ($madeAppId) { '728880' | Set-Content $AppId }   # started outside Steam: without it the game hands the launch back to Steam
    $log = Join-Path $G 'BepInEx\LogOutput.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    $env:CHEFBOTS_TRACE = '1'; $env:CHEFBOTS_PROBE = '1'
    $game = Start-Process (Join-Path $G 'Overcooked2.exe') -WorkingDirectory $G -PassThru -WindowStyle Minimized `
        -ArgumentList '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720'
    for ($i = 1; $i -le [math]::Floor($Limit / 3); $i++) {
        Start-Sleep 3
        if ((Test-Path $log) -and (Select-String -LiteralPath $log -Pattern 'PROBE DONE' -SimpleMatch -Quiet)) { break }
        if ($i -gt 10 -and $game.HasExited) { Copy-Item (Join-Path $Save 'output_log.txt') $Work -ErrorAction SilentlyContinue; Write-Host "the game quit (see $Work\output_log.txt)"; break }
    }
    Start-Sleep 4
    $Out = Join-Path $Work 'probe-out'
    if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
    New-Item -ItemType Directory $Out | Out-Null
    Copy-Item (Join-Path $Probe '*.png') $Out -ErrorAction SilentlyContinue
    Copy-Item $log (Join-Path $Out 'LogOutput.log')
    Select-String -LiteralPath (Join-Path $Out 'LogOutput.log') -Pattern 'PROBE|RESULT|STATE|  CHEF|SCENE |Chef Bots|ChefBots|^\[(Error|Fatal)|Exception' |
        ForEach-Object { $_.Line } | Set-Content (Join-Path $Out 'summary.txt') -Encoding UTF8
    Write-Host "run done: $Out"
}
finally {   # runs on errors and Ctrl+C too
    $ErrorActionPreference = 'Continue'   # one failed step must not skip the rest of the restore
    $bad = $null; $regBad = $false
    if ($game -and -not $game.HasExited) { Stop-Process -Id $game.Id -Force; Start-Sleep 2 }
    foreach ($r in @(@('save', $Save), @('diysave', $DiySave), @('config', $Conf), @('chefcam', (Join-Path $Plugins 'ChefCam')))) {
        $from = Join-Path $B $r[0]   # copied into the folder: if a file Steam still holds survives the delete, the backup must not land nested inside
        if (Test-Path $from) { Remove-Item -Recurse -Force $r[1]; New-Item -ItemType Directory -Force $r[1] | Out-Null; Copy-Item (Join-Path $from '*') $r[1] -Recurse -Force -ErrorVariable +bad }
    }
    if (Test-Path (Join-Path $B 'prefs.reg')) { reg delete $Prefs /f 2>$null | Out-Null; reg import (Join-Path $B 'prefs.reg') 2>$null | Out-Null; $regBad = $LASTEXITCODE -ne 0 }
    foreach ($d in (Join-Path $Plugins 'BotProbe'), (Join-Path $Plugins 'ChefBots'), $Probe) { if (Test-Path $d) { Remove-Item -Recurse -Force $d } }
    if ($madeAppId -and (Test-Path $AppId)) { Remove-Item $AppId }
    # the next run checks it: while anything failed to go back, the backup must outlive this run
    if (-not $bad -and -not $regBad) { New-Item -ItemType File -Force (Join-Path $B 'restored') | Out-Null }
    else { Write-Warning "could not put everything back: the originals stay in $B" }
    Remove-Item $Lock -ErrorAction SilentlyContinue
}
