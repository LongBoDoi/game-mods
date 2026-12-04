<#
    Background helper for the Mod Updater plugin. The plugin starts it hidden when the game
    launches, from the Check button in MOD Settings, and whenever something waits to be installed;
    it never asks anything itself. Nothing is loaded into the running game: every change is made
    to the files after the game closes and takes effect the next time it starts.

    1. Asks GitHub for the newest Overcooked2-v<version> release of this repo and, if it is newer
       than the package last installed (BepInEx\config\com.manhl.overcooked2.package.txt),
       downloads its zip and unpacks it into BepInEx\cache\ModUpdater\staged. The plugin then asks
       the player, in a dialog, whether to update.
    2. If anything is waiting, waits for the game (-WaitPid) to close - a loaded DLL cannot be
       replaced - and then:
         - removes the mods listed as "remove <Mod>" in changes.txt (Uninstall in MOD Settings);
         - runs the staged release's installer with -Update, which upgrades the installed mods,
           plus -Add for the mods listed as "install <Mod>" (Install in MOD Settings). This runs
           when the player chose Update (install.flag) or there is something to install;
           installing with nothing staged downloads the newest release first.
    3. If the player chose Restart now (restart.flag), starts the game again through Steam.

    Progress goes to BepInEx\cache\ModUpdater\state.txt as key=value lines, which the plugin
    shows in MOD Settings and in its dialogs; everything else goes to update.log next to it.
    Messages are codes, the plugin turns them into text.
#>
param(
    [Parameter(Mandatory = $true)] [string] $GameDir,
    [int] $WaitPid = 0,
    [switch] $NoCheck
)

$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

$Repo        = 'LongBoDoi/game-mods'
$Game        = 'Overcooked2'
$SteamAppId  = '728880'
$GameDir     = $GameDir.TrimEnd('\')
$work        = Join-Path $GameDir 'BepInEx\cache\ModUpdater'
$staged      = Join-Path $work 'staged'
$stateFile   = Join-Path $work 'state.txt'
$logFile     = Join-Path $work 'update.log'
$installFlag = Join-Path $work 'install.flag'
$restartFlag = Join-Path $work 'restart.flag'
$changesFile = Join-Path $work 'changes.txt'
$pluginRoot  = Join-Path $GameDir 'BepInEx\plugins'
$packageFile = Join-Path $GameDir 'BepInEx\config\com.manhl.overcooked2.package.txt'
# CustomLevels is level sets, not a DLL: the installer lists the sets it put in OC2DIYLevel\levels here.
$levelsList  = Join-Path $GameDir 'BepInEx\config\com.manhl.overcooked2.customlevels.manifest'
$levelsRoot  = Join-Path $pluginRoot 'OC2DIYLevel\levels'

New-Item -ItemType Directory -Force -Path $work | Out-Null

function Write-Log($msg) {
    try { Add-Content -LiteralPath $logFile -Value ("{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $msg) -Encoding UTF8 } catch {}
}

# Written whole and swapped in, so the plugin never reads half a file.
function Set-State([string]$state, [hashtable]$extra = @{}) {
    $script:lastState = $state
    $lines = @("state=$state", "installed=$script:installed", "time=$((Get-Date).ToString('o'))")
    foreach ($key in $extra.Keys) { $lines += "$key=$(("$($extra[$key])" -replace '[\r\n]+', ' ').Trim())" }
    $temp = "$stateFile.tmp"
    [IO.File]::WriteAllLines($temp, $lines, (New-Object Text.UTF8Encoding $false))
    Move-Item -LiteralPath $temp -Destination $stateFile -Force
    Write-Log "state=$state $(($extra.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' ')"
}

function Get-StagedVersion {
    $file = Join-Path $staged 'version.txt'
    if ((Test-Path -LiteralPath (Join-Path $staged 'Install.ps1')) -and (Test-Path -LiteralPath $file)) {
        return (Get-Content -LiteralPath $file -TotalCount 1).Trim()
    }
    return $null
}

function Test-Newer([string]$candidate, [string]$current) {
    if (-not $candidate) { return $false }
    if (-not $current -or $current -eq 'unknown') { return $true }
    try { return ([version]$candidate -gt [version]$current) } catch { return $candidate -ne $current }
}

# The plugin's queue: "install <Mod>" / "remove <Mod>" lines. Mod names are plain words, so
# nothing in the file can point outside BepInEx\plugins.
function Get-Changes {
    $list = @()
    if (Test-Path -LiteralPath $changesFile) {
        foreach ($line in Get-Content -LiteralPath $changesFile) {
            if ($line.Trim() -match '^(install|remove)\s+([A-Za-z0-9]+)$') {
                $list += [pscustomobject]@{ Op = $matches[1]; Key = $matches[2] }
            }
        }
    }
    return $list
}

function Save-Changes($list) {
    $lines = @($list | ForEach-Object { "$($_.Op) $($_.Key)" })
    if ($lines.Count) { [IO.File]::WriteAllLines($changesFile, $lines, (New-Object Text.UTF8Encoding $false)) }
    elseif (Test-Path -LiteralPath $changesFile) { Remove-Item -LiteralPath $changesFile -Force }
}

function Test-PendingWork {
    return (Test-Path -LiteralPath $installFlag) -or (Test-Path -LiteralPath $restartFlag) -or (@(Get-Changes).Count -gt 0)
}

function Get-LatestRelease {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $releases = Invoke-RestMethod -UseBasicParsing -Uri "https://api.github.com/repos/$Repo/releases?per_page=50" `
        -Headers @{ 'User-Agent' = 'OC2-ModUpdater'; Accept = 'application/vnd.github+json' } -TimeoutSec 30
    $latest = $null
    foreach ($release in $releases) {
        if ($release.draft -or $release.prerelease) { continue }
        if ($release.tag_name -notmatch "^$Game-v(\d+\.\d+\.\d+)$") { continue }
        $version = $matches[1]
        $asset = $release.assets | Where-Object { $_.name -like "$Game-v*.zip" } | Select-Object -First 1
        if (-not $asset) { continue }
        if (-not $latest -or [version]$version -gt [version]$latest.Version) {
            $latest = [pscustomobject]@{ Version = $version; Url = $asset.browser_download_url }
        }
    }
    return $latest
}

# Downloads a release and unpacks it into staged. True when it worked; otherwise the state says why.
function Save-Release($release) {
    Set-State 'downloading' @{ latest = $release.Version }
    $zip = Join-Path $work 'download.zip'
    $unpack = Join-Path $work 'staged.tmp'
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $release.Url -OutFile $zip -TimeoutSec 300 `
            -Headers @{ 'User-Agent' = 'OC2-ModUpdater' }
        if (Test-Path -LiteralPath $unpack) { Remove-Item -LiteralPath $unpack -Recurse -Force }
        Expand-Archive -LiteralPath $zip -DestinationPath $unpack -Force
        # Packages 5.5.0-5.7.1 keep everything inside one "<tag>" folder, later ones in files\ next
        # to Install.cmd, older ones at the top of the zip. Take whichever holds Install.ps1.
        $root = $unpack
        if (-not (Test-Path -LiteralPath (Join-Path $root 'Install.ps1'))) {
            $inner = @(Get-ChildItem -LiteralPath $unpack -Directory |
                Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'Install.ps1') })
            if ($inner.Count -eq 1) { $root = $inner[0].FullName }
        }
        if (-not (Test-Path -LiteralPath (Join-Path $root 'Install.ps1'))) { throw 'The release zip has no Install.ps1.' }
        # Older packages carry no version.txt; the tag says the same thing.
        Set-Content -LiteralPath (Join-Path $root 'version.txt') -Value $release.Version -Encoding ASCII
        if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged -Recurse -Force }
        Move-Item -LiteralPath $root -Destination $staged
        return $true
    } catch {
        Set-State 'error' @{ error = 'download'; latest = $release.Version; detail = $_.Exception.Message }
        return $false
    } finally {
        Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $unpack) { Remove-Item -LiteralPath $unpack -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# Steam counts the game as running while any process it started is alive, and this helper is one
# of them. So the new start is made outside the game's process tree (through WMI) and a few
# seconds later, once this helper has exited; plain Start-Process is only the fallback.
function Start-GameLater {
    $url = "steam://rungameid/$SteamAppId"
    $command = "`"$PSHOME\powershell.exe`" -NoProfile -NonInteractive -WindowStyle Hidden " +
        "-Command `"Start-Sleep -Seconds 5; Start-Process '$url'`""
    try {
        $startup = ([wmiclass]'Win32_ProcessStartup').CreateInstance()
        $startup.ShowWindow = 0
        $result = ([wmiclass]'Win32_Process').Create($command, $GameDir, $startup)
        if ($result.ReturnValue -eq 0) { Write-Log "Starting the game again in a few seconds."; return }
        Write-Log "Could not schedule the restart (WMI code $($result.ReturnValue)); starting it directly."
    } catch {
        Write-Log "Could not schedule the restart ($($_.Exception.Message)); starting it directly."
    }
    try { Start-Process $url } catch { Write-Log "Could not start the game: $($_.Exception.Message)" }
}

function Test-ModInstalled($key) {
    if ($key -eq 'CustomLevels') { return Test-Path -LiteralPath $levelsList }
    return Test-Path -LiteralPath (Join-Path $pluginRoot "$key\$key.dll")
}

# One helper at a time per machine: a second start (the Check button while another is waiting
# for the game to close) leaves the work to the one already running, which reads the queue
# only once the game has closed.
$mutex = New-Object Threading.Mutex($false, 'Local\com.manhl.overcooked2.modupdater')
if (-not $mutex.WaitOne(0)) { Write-Log 'Another helper is already running; leaving it to that one.'; exit 0 }

$script:lastState = ''
try {
    $script:installed = 'unknown'
    if (Test-Path -LiteralPath $packageFile) {
        $value = (Get-Content -LiteralPath $packageFile -TotalCount 1).Trim()
        if ($value -match '^\d+(\.\d+){1,3}$') { $script:installed = $value }
    }

    # --- 1. What is the newest release? Download it if it is newer. ----------------------------
    $latest = $null
    if (-not $NoCheck) {
        Set-State 'checking'
        try { $latest = Get-LatestRelease }
        catch { Set-State 'error' @{ error = 'offline'; detail = $_.Exception.Message } }

        if ($latest) {
            $stagedVersion = Get-StagedVersion
            if (-not (Test-Newer $latest.Version $script:installed)) {
                # A copy of the installed release stays staged: installing a mod needs its files.
                if ($stagedVersion -and $stagedVersion -ne $latest.Version) { Remove-Item -LiteralPath $staged -Recurse -Force }
                Set-State 'uptodate' @{ latest = $latest.Version }
            } elseif ($stagedVersion -ne $latest.Version) {
                if (Save-Release $latest) { Set-State 'ready' @{ latest = $latest.Version } }
            } else {
                Set-State 'ready' @{ latest = $latest.Version }
            }
        } elseif ($script:lastState -ne 'error') {
            Set-State 'error' @{ error = 'norelease' }
        }
    }

    # --- 2. Wait for the game, if there is anything to do once it closes ------------------------
    # A newer release waiting is worth waiting for too: the player may still press Update.
    $readyVersion = Get-StagedVersion
    $offered = $readyVersion -and (Test-Newer $readyVersion $script:installed)
    if (-not (Test-PendingWork) -and -not $offered) { exit 0 }

    if ($WaitPid -gt 0) {
        $game = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
        if ($game) {
            Write-Log "Waiting for the game (pid $WaitPid) to close."
            $game.WaitForExit()
            Start-Sleep -Seconds 2   # let Windows release the DLLs
        }
    }

    # Read only now: the player may have changed their mind until the game closed.
    $queue     = @(Get-Changes)
    $removes   = @($queue | Where-Object Op -eq 'remove' | ForEach-Object Key | Select-Object -Unique)
    $installs  = @($queue | Where-Object Op -eq 'install' | ForEach-Object Key | Select-Object -Unique)
    $update    = Test-Path -LiteralPath $installFlag
    $remaining = @()
    $removed   = @()
    $added     = @()
    $failed    = @()
    $applied   = $false

    if (-not $update -and -not $removes.Count -and -not $installs.Count) {
        Write-Log 'Nothing to install: the player did not choose to update.'
    }

    # --- 3. Removals: just this mod's DLL, and its folder when nothing else is in it ------------
    foreach ($key in $removes) {
        $dir = Join-Path $pluginRoot $key
        $dll = Join-Path $dir "$key.dll"
        try {
            if ($key -eq 'CustomLevels') {
                # Only the sets the installer listed; plain names, so none can point outside levels\.
                if (Test-Path -LiteralPath $levelsList) {
                    foreach ($set in @(Get-Content -LiteralPath $levelsList | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[A-Za-z0-9_-]+$' })) {
                        $setDir = Join-Path $levelsRoot $set
                        if (Test-Path -LiteralPath $setDir) { Remove-Item -LiteralPath $setDir -Recurse -Force }
                    }
                    Remove-Item -LiteralPath $levelsList -Force
                }
            } else {
                if (Test-Path -LiteralPath $dll) { Remove-Item -LiteralPath $dll -Force }
                if ((Test-Path -LiteralPath $dir) -and -not (Get-ChildItem -LiteralPath $dir -Force)) {
                    Remove-Item -LiteralPath $dir -Force
                }
            }
            $removed += $key
            Write-Log "Removed $key."
        } catch {
            Write-Log "Could not remove ${key}: $($_.Exception.Message)"
            $failed += $key
            $remaining += [pscustomobject]@{ Op = 'remove'; Key = $key }
        }
    }

    # --- 4. The update and the installs: the staged release's own installer --------------------
    if ($update -or $installs.Count) {
        $ready = Get-StagedVersion
        if (-not $ready -and $installs.Count) {
            # Up to date with nothing staged: fetch the release to install from.
            try {
                if (-not $latest) { $latest = Get-LatestRelease }
                if (-not $latest) { Set-State 'error' @{ error = 'norelease' } }
                elseif (Save-Release $latest) { $ready = Get-StagedVersion }
            } catch {
                Set-State 'error' @{ error = 'offline'; detail = $_.Exception.Message }
            }
        }

        if (-not $ready) {
            if ($update -and -not $installs.Count) {
                Write-Log 'Update chosen but no release is staged; nothing to install.'
                Remove-Item -LiteralPath $installFlag -Force -ErrorAction SilentlyContinue
            }
            foreach ($key in $installs) { $remaining += [pscustomobject]@{ Op = 'install'; Key = $key } }
        } else {
            Set-State 'applying' @{ latest = $ready }
            $installer = Join-Path $staged 'Install.ps1'
            $powershell = Join-Path $PSHOME 'powershell.exe'
            $arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $installer,
                '-GameDir', $GameDir, '-Update')
            if ($installs.Count) { $arguments += @('-Add', ($installs -join ',')) }
            # Windows PowerShell turns a child's stderr lines into errors, which 'Stop' would make
            # fatal here; the exit code is what says whether the install worked.
            $ErrorActionPreference = 'Continue'
            $output = @(& $powershell @arguments 2>&1 | ForEach-Object { "$_" })
            $code = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'
            $output | ForEach-Object { Write-Log "  | $_" }

            if ($code -eq 0) {
                $applied = Test-Newer $ready $script:installed
                $script:installed = $ready
                # The installer records this too; written here as well so an older installer cannot
                # leave the old number behind and have the same update offered forever.
                Set-Content -LiteralPath $packageFile -Value $ready -Encoding ASCII
                Remove-Item -LiteralPath $installFlag -Force -ErrorAction SilentlyContinue
                foreach ($key in $installs) {
                    # Not there after a good run: its requirement (OC2DIYLevel) is missing. Asking
                    # again would not help, so it leaves the queue and is reported.
                    if (Test-ModInstalled $key) { $added += $key } else { $failed += $key }
                }
            } else {
                $reason = if ($output -match 'is running') { 'running' } elseif ($output -match 'Cannot write') { 'denied' } else { 'install' }
                Set-State 'error' @{ error = $reason; latest = $ready; detail = "installer exit code $code" }
                foreach ($key in $installs) { $remaining += [pscustomobject]@{ Op = 'install'; Key = $key } }
            }
        }
    }

    Save-Changes $remaining

    # --- 5. What happened, for the plugin to report next launch ---------------------------------
    if ($script:lastState -ne 'error') {
        if ($applied -or $added.Count -or $removed.Count -or $failed.Count) {
            $extra = @{ added = ($added -join ','); removed = ($removed -join ','); failed = ($failed -join ',') }
            if ($applied) { $extra.latest = $script:installed; Set-State 'applied' $extra }
            else { Set-State 'changed' $extra }
        } elseif ($script:lastState -eq 'applying') {
            # The same release again (a repeated Update): nothing new to report.
            Set-State 'uptodate' @{ latest = $script:installed }
        }
    }
} catch {
    Set-State 'error' @{ error = 'unexpected'; detail = $_.Exception.Message }
    $exitCode = 1
} finally {
    # --- 6. Restart now: start the game again through Steam, whatever happened above ------------
    if (Test-Path -LiteralPath $restartFlag) {
        Remove-Item -LiteralPath $restartFlag -Force -ErrorAction SilentlyContinue
        if ($WaitPid -le 0 -or -not (Get-Process -Id $WaitPid -ErrorAction SilentlyContinue)) { Start-GameLater }
    }
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
if ($exitCode) { exit $exitCode }
