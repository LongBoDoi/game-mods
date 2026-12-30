<#
    Helper of the Mod Updater plugin. It never asks anything itself. It is started three ways:

    -AtLaunch   By ModUpdater.Preloader.dll (BepInEx\patchers) while the game starts, before any
                mod loads. The game waits for it, so what it installs runs in this same launch.
                  1. Removes the mods queued as "remove <Mod>" in changes.txt (Uninstall in MOD
                     Settings).
                  2. Asks GitHub for the newest Overcooked2-v<version> release of this repo. If it
                     is newer than the package installed (BepInEx\config\com.manhl.overcooked2.package.txt),
                     or mods are queued as "install <Mod>" (Install in MOD Settings), it downloads
                     the release zip into a temporary folder and runs that release's Install.ps1
                     -Update [-Add <mods>] -GameStarting. Then it deletes the download. An update
                     installs every mod of the release, new ones included, except the ones the player
                     uninstalled (BepInEx\config\com.manhl.overcooked2.uninstalled.txt).
                With -NoCheck ("Update when the game starts" is off) it skips GitHub, unless the
                Check button found a new version. Queued installs then come from the release
                already installed.
    -CheckOnly  By the Check button in MOD Settings. Asks GitHub only and reports whether a newer
                release is out. That release installs at the next launch.
    -Restart    By Restart now. Waits for the game (-WaitPid) to close, then starts it again (through
                Steam; on a Mac with run_bepinex.sh), so the launch step installs what is pending.

    Runs in Windows PowerShell 5.1, and on a Mac in PowerShell 7, which pwsh.sh next to it starts.

    Progress goes to BepInEx\cache\ModUpdater\state.txt as key=value lines, which the plugin
    shows in MOD Settings and in its dialogs. Everything else goes to update.log next to it.
    Messages are codes; the plugin turns them into text.
#>
param(
    [Parameter(Mandatory = $true)] [string] $GameDir,
    [switch] $AtLaunch,
    [switch] $CheckOnly,
    [switch] $Restart,
    [switch] $NoCheck,
    [int] $WaitPid = 0
)

$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

$Repo        = 'LongBoDoi/game-mods'
$Game        = 'Overcooked2'
$SteamAppId  = '728880'
$GameDir     = $GameDir.TrimEnd('\', '/')
$mac         = [bool]$IsMacOS   # Windows PowerShell has no $IsMacOS
$work        = Join-Path $GameDir 'BepInEx\cache\ModUpdater'
$download    = Join-Path $work 'download'
$stateFile   = Join-Path $work 'state.txt'
$logFile     = Join-Path $work 'update.log'
$changesFile = Join-Path $work 'changes.txt'
$pluginRoot  = Join-Path $GameDir 'BepInEx\plugins'
$packageFile = Join-Path $GameDir 'BepInEx\config\com.manhl.overcooked2.package.txt'
# CustomLevels is level sets, not a DLL: the installer lists the sets it put in OC2DIYLevel\levels here.
$levelsList  = Join-Path $GameDir 'BepInEx\config\com.manhl.overcooked2.customlevels.manifest'
$levelsRoot  = Join-Path $pluginRoot 'OC2DIYLevel\levels'
# The mods the player uninstalled: an update installs every mod of the release, new ones included,
# except these (the release's Install.ps1 reads it; it also writes it for its own installs and removals).
$removedList = Join-Path $GameDir 'BepInEx\config\com.manhl.overcooked2.uninstalled.txt'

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

function Get-LatestRelease {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    # Short: the game waits for this at launch, and offline it should start right away.
    $releases = Invoke-RestMethod -UseBasicParsing -Uri "https://api.github.com/repos/$Repo/releases?per_page=50" `
        -Headers @{ 'User-Agent' = 'OC2-ModUpdater'; Accept = 'application/vnd.github+json' } -TimeoutSec 15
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

# Downloads a release into $download and unpacks it. Returns the folder holding its Install.ps1, or
# $null with the state saying why. The caller deletes $download.
function Save-Release([string]$version, [string]$url) {
    Set-State 'downloading' @{ latest = $version }
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        New-Item -ItemType Directory -Force -Path $download | Out-Null
        $zip = Join-Path $download 'release.zip'
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip -TimeoutSec 120 -Headers @{ 'User-Agent' = 'OC2-ModUpdater' }
        $unpack = Join-Path $download 'x'
        if ($mac) {
            # Expand-Archive makes files named "files\x" of a zip made on Windows; macOS's tar makes the folders (Install.ps1's Expand-Zip).
            New-Item -ItemType Directory -Force -Path $unpack | Out-Null
            $output = & /usr/bin/env LC_ALL=en_US.UTF-8 /usr/bin/tar -xf $zip -C $unpack 2>&1
            if ($LASTEXITCODE) { throw "tar: $output" }
        } else { Expand-Archive -LiteralPath $zip -DestinationPath $unpack -Force }
        # Install.cmd plus files\ in the zip; older packages had other layouts. Take the folder with Install.ps1.
        $installer = Get-ChildItem -LiteralPath $unpack -Recurse -File -Filter 'Install.ps1' | Select-Object -First 1
        if (-not $installer) { throw 'The release zip has no Install.ps1.' }
        # The installer records the release it installed from this file; older packages lack it.
        Set-Content -LiteralPath (Join-Path $installer.DirectoryName 'version.txt') -Value $version -Encoding ASCII
        return $installer.DirectoryName
    } catch {
        Set-State 'error' @{ error = 'download'; latest = $version; detail = $_.Exception.Message }
        return $null
    }
}

function Remove-Download {
    if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download -Recurse -Force -ErrorAction SilentlyContinue }
}

# Steam counts the game as running while any process it started is alive, and this helper is one
# of them. So the new start is made outside the game's process tree (through WMI) and a few
# seconds later, once this helper has exited; plain Start-Process is only the fallback.
function Start-GameLater {
    if ($mac) {
        # Not through Steam: without a launch option its Play button starts the game without the mods.
        # The loader's variables, inherited from the game that closed, would keep it from loading again.
        Get-ChildItem Env: | Where-Object { $_.Name -match '^(DOORSTOP|DYLD|LD)_' } | ForEach-Object { Remove-Item "Env:$($_.Name)" }
        Write-Log 'Starting the game again.'
        try { Start-Process -FilePath '/bin/sh' -ArgumentList '-c', '"sleep 2; exec /bin/sh ./run_bepinex.sh"' -WorkingDirectory $GameDir }
        catch { Write-Log "Could not start the game: $($_.Exception.Message)" }
        return
    }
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

# CustomLevels counts as installed only while its sets are really there: a third-party pack copied
# in by hand replaces OC2DIYLevel\levels and takes them out, but leaves the installer's list behind.
function Test-ModInstalled($key) {
    if ($key -eq 'CustomLevels') {
        if (-not (Test-Path -LiteralPath $levelsList)) { return $false }
        return [bool](@(Get-Content -LiteralPath $levelsList) | Where-Object {
            $_.Trim() -match '^[A-Za-z0-9_-]+$' -and (Test-Path -LiteralPath (Join-Path $levelsRoot $_.Trim()))
        })
    }
    return Test-Path -LiteralPath (Join-Path $pluginRoot "$key\$key.dll")
}

# Our mods on disk: plugins\<Key>\<Key>.dll, and CustomLevels. Compared before and after an update,
# so the mods it brought in are reported like the ones installed from MOD Settings.
function Get-InstalledMods {
    $keys = @()
    if (Test-Path -LiteralPath $pluginRoot) {
        $keys = @(Get-ChildItem -LiteralPath $pluginRoot -Directory | Where-Object {
            $_.Name -match '^[A-Za-z0-9]+$' -and (Test-Path -LiteralPath (Join-Path $_.FullName "$($_.Name).dll"))
        } | ForEach-Object Name)
    }
    if (Test-ModInstalled 'CustomLevels') { $keys += 'CustomLevels' }
    return $keys
}

# Adds the keys to the removed list ($removed) or takes them off it. Same list and format as Install.ps1's
# Set-ModsRemoved (this one runs before any installer is downloaded): keep the two in step.
function Set-ModsRemoved($keys, [bool]$removed) {
    $keys = @($keys | Where-Object { $_ })
    if (-not $keys.Count) { return }
    $current = @()
    if (Test-Path -LiteralPath $removedList) {
        $current = @(Get-Content -LiteralPath $removedList | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[A-Za-z0-9]+$' } | Select-Object -Unique)
    }
    $next = if ($removed) { @($current + $keys | Select-Object -Unique) } else { @($current | Where-Object { $keys -notcontains $_ }) }
    if (($current -join ',') -eq ($next -join ',')) { return }
    try {
        if ($next.Count) { Set-Content -LiteralPath $removedList -Value $next -Encoding ASCII }
        elseif (Test-Path -LiteralPath $removedList) { Remove-Item -LiteralPath $removedList -Force }
    } catch { Write-Log "Could not write the removed list: $($_.Exception.Message)" }
}

if ($Restart) {
    if ($WaitPid -gt 0) {
        $game = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
        if ($game) { $game.WaitForExit() }
    }
    Start-GameLater
    exit 0
}
if (-not ($AtLaunch -or $CheckOnly)) { Write-Log 'Started without -AtLaunch, -CheckOnly or -Restart; nothing to do.'; exit 0 }

# One helper at a time per machine. A check still running from the last session finishes within
# seconds, so the launch waits for it; a second check just leaves the work to the first.
$mutex = New-Object Threading.Mutex($false, 'Local\com.manhl.overcooked2.modupdater')
try { $owned = $mutex.WaitOne($(if ($AtLaunch) { 30000 } else { 0 })) }
catch [Threading.AbandonedMutexException] { $owned = $true }
if (-not $owned) { Write-Log 'Another helper is already running; leaving it to that one.'; exit 0 }

$script:lastState = ''
try {
    $script:installed = 'unknown'
    if (Test-Path -LiteralPath $packageFile) {
        $value = (Get-Content -LiteralPath $packageFile -TotalCount 1).Trim()
        if ($value -match '^\d+(\.\d+){1,3}$') { $script:installed = $value }
    }

    # --- What is the newest release? ------------------------------------------------------------
    # A version the Check button found was promised for this launch, even with the switch off.
    if ($NoCheck -and $AtLaunch -and (Test-Path -LiteralPath $stateFile) -and
        (Get-Content -LiteralPath $stateFile -TotalCount 1) -eq 'state=available') { $NoCheck = $false }
    $latest = $null
    if (-not $NoCheck) {
        Set-State 'checking'
        try { $latest = Get-LatestRelease }
        catch { Set-State 'error' @{ error = 'offline'; detail = $_.Exception.Message } }
        if ($latest) {
            if (Test-Newer $latest.Version $script:installed) {
                if ($CheckOnly) { Set-State 'available' @{ latest = $latest.Version } }
            } else {
                Set-State 'uptodate' @{ latest = $latest.Version }
            }
        } elseif ($script:lastState -ne 'error') {
            Set-State 'error' @{ error = 'norelease' }
        }
    }
    if ($CheckOnly) { exit 0 }

    # --- At launch: no plugin is loaded yet, so every DLL can be replaced -----------------------
    # Mod Updater 3.0 kept its download in staged\ and acted on these flags once the game closed.
    foreach ($old in 'staged', 'install.flag', 'restart.flag') {
        $path = Join-Path $work $old
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue }
    }
    Remove-Download

    $queue     = @(Get-Changes)
    $removes   = @($queue | Where-Object Op -eq 'remove' | ForEach-Object Key | Select-Object -Unique)
    $installs  = @($queue | Where-Object Op -eq 'install' | ForEach-Object Key | Select-Object -Unique)
    $remaining = @()
    $removed   = @()
    $added     = @()
    $failed    = @()
    $applied   = $false
    $broke     = $false   # the download or the install failed: the state says why, keep it

    # Removals: just this mod's DLL, and its folder when nothing else is in it.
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
    # Before the installer runs, so the update below leaves them out too.
    Set-ModsRemoved $removes $true

    # The update and the installs: the downloaded release's own installer.
    $update = $latest -and (Test-Newer $latest.Version $script:installed)
    if ($update -or $installs.Count) {
        # Installs alone come from the release already installed, so they never update the rest;
        # with the check on, that is the newest one anyway.
        $version = if ($latest) { $latest.Version } elseif ($script:installed -ne 'unknown') { $script:installed } else { $null }
        if (-not $version) {
            try { $latest = Get-LatestRelease; if ($latest) { $version = $latest.Version } }
            catch { Set-State 'error' @{ error = 'offline'; detail = $_.Exception.Message } }
        }
        $url = if ($latest -and $latest.Version -eq $version) { $latest.Url }
               else { "https://github.com/$Repo/releases/download/$Game-v$version/$Game-v$version.zip" }
        $dir = if ($version) { Save-Release $version $url } else { $null }

        if (-not $dir) {
            $broke = $true
            foreach ($key in $installs) { $remaining += [pscustomobject]@{ Op = 'install'; Key = $key } }
        } else {
            Set-State 'applying' @{ latest = $version }
            if ($mac) { $powershell = '/bin/sh'; $arguments = @((Join-Path $PSScriptRoot 'pwsh.sh')) }
            else {
                $powershell = Join-Path $PSHOME 'powershell.exe'
                $arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File')
            }
            $arguments += @((Join-Path $dir 'Install.ps1'), '-GameDir', $GameDir, '-Update', '-GameStarting')
            if ($installs.Count) { $arguments += @('-Add', ($installs -join ',')) }
            $before = @(Get-InstalledMods)
            # Windows PowerShell turns a child's stderr lines into errors, which 'Stop' would make
            # fatal here; the exit code is what says whether the install worked.
            $ErrorActionPreference = 'Continue'
            $output = @(& $powershell @arguments 2>&1 | ForEach-Object { "$_" })
            $code = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'
            $output | ForEach-Object { Write-Log "  | $_" }

            if ($code -eq 0) {
                $applied = Test-Newer $version $script:installed
                $from = $script:installed   # the plugin shows what changed since this release
                $script:installed = $version
                # The installer records this too; written here as well so an older installer cannot
                # leave the old number behind and have the same update installed every launch.
                Set-Content -LiteralPath $packageFile -Value $version -Encoding ASCII
                foreach ($key in $installs) {
                    # Not there after a good run: its requirement (OC2DIYLevel) is missing. Asking
                    # again would not help, so it leaves the queue and is reported.
                    if (Test-ModInstalled $key) { $added += $key } else { $failed += $key }
                }
                # Wanted again: installing it took it off the removed list (an older installer may not have).
                Set-ModsRemoved $added $false
                # The mods the update brought in by itself: new in this release, or not installed before.
                foreach ($key in @(Get-InstalledMods)) {
                    if ($before -notcontains $key -and $added -notcontains $key) { $added += $key }
                }
            } else {
                $reason = if ($output -match 'Cannot write') { 'denied' } else { 'install' }
                Set-State 'error' @{ error = $reason; latest = $version; detail = "installer exit code $code" }
                $broke = $true
                foreach ($key in $installs) { $remaining += [pscustomobject]@{ Op = 'install'; Key = $key } }
            }
        }
        Remove-Download
    }

    Save-Changes $remaining

    # --- What happened, for the plugin to report on the main menu -------------------------------
    # Changes made are worth more than "GitHub was offline"; a failed install is worth keeping.
    if (-not $broke -and ($applied -or $added.Count -or $removed.Count -or $failed.Count)) {
        $extra = @{ added = ($added -join ','); removed = ($removed -join ','); failed = ($failed -join ',') }
        if ($applied) { $extra.latest = $script:installed; $extra.from = $from; Set-State 'applied' $extra }
        else { Set-State 'changed' $extra }
    } elseif ($script:lastState -notin 'error', 'uptodate') {
        Set-State 'uptodate' @{ latest = $script:installed }
    }
} catch {
    Set-State 'error' @{ error = 'unexpected'; detail = $_.Exception.Message }
    $exitCode = 1
} finally {
    Remove-Download
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
if ($exitCode) { exit $exitCode }
