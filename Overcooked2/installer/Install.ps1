<#
    Installs or removes the Overcooked! 2 mods, and the BepInEx loader they run on.

    - Works on Windows (Install.cmd, Windows PowerShell 5.1) and on a Mac (Install.sh, PowerShell 7).
    - Finds the game through Steam (or use -GameDir "D:\path\to\Overcooked! 2").
    - BepInEx defaults to the newest stable 5.x release for win_x86 (on a Mac, macos). On Windows this game is
      a 32-bit Unity 2017 Mono build: the x64 loader and the BepInEx 6 prereleases do not work on it, so "latest"
      deliberately means latest 5.x and never simply the newest release on GitHub.
    - Mods are copied into BepInEx\plugins\<Mod>\, leaving other plugins alone.

    The mod files are not shipped with the installer: like BepInEx, the release zip is downloaded to a
    temporary folder when first needed and deleted when the installer closes. Files already next to this
    script (Mod Updater's own download, or ..\dist in a repo checkout) are used instead. A BepInEx zip
    placed next to this script is used instead of downloading.

    Run with no arguments and it asks Install or Uninstall first, then asks what you want,
    does it, and asks again until you choose Q. Pass -All/-Only/-Yes and it does that one thing
    and exits, so scripted use never loops.

    Examples:
      Install.ps1                                  ask mode, then keep asking until you quit
      Install.ps1 -All                             install everything, once, no questions
      Install.ps1 -Only ChefSkills                 install just that mod, once
      Install.ps1 -Only BepInEx                    install or upgrade just the loader
      Install.ps1 -Only CustomLevels               install our own DIY levels (needs the OC2DIYLevel pack)
      Install.ps1 -Only ThirdParty -ThirdPartyZip "C:\Downloads\pack.zip"   third-party mods from a zip
                                                   (or a download link) holding a plugins folder
      Install.ps1 -Only BepInEx -BepInExVersion 5.4.23.2    pin a version
      Install.ps1 -Uninstall                       ask what to remove, until you quit
      Install.ps1 -Uninstall -All                  remove all mods and the loader, once
      Install.ps1 -Update                          upgrade to this release, once: every mod, new ones
                                                   included, except those you uninstalled
      Install.ps1 -Update -Add GraphicsPlus        the same, plus these mods even if you uninstalled
                                                   them (Mod Updater's Install button in MOD Settings)
      Install.ps1 -Update -GameStarting            what Mod Updater runs while the game starts: the
                                                   game is running, but no plugin is loaded yet
#>
param(
    [string]$GameDir,
    [switch]$Uninstall,
    [switch]$Update,
    [switch]$GameStarting,
    [string[]]$Add,
    [Alias('Mods')]
    [string[]]$Only,
    [switch]$All,
    [switch]$Yes,
    [string]$BepInExVersion,
    [switch]$PurgeBepInEx,
    [string]$ThirdPartyZip
)

$ErrorActionPreference = 'Stop'

# Expand-Archive arrived in PowerShell 5.0. Windows 10 and 11 ship 5.1; say so plainly rather
# than failing later with "the term Expand-Archive is not recognized".
if ($PSVersionTable.PSVersion.Major -lt 5) {
    Write-Host "ERROR: Needs Windows PowerShell 5.0 or newer; this is $($PSVersionTable.PSVersion)." -ForegroundColor Red
    Write-Host '       Windows 10 and 11 already have it. On older Windows, install Windows Management Framework 5.1.'
    exit 1
}

$AppId          = '728880'
$GameFolderName = 'Overcooked! 2'

# What differs between the Windows and the Mac game. Windows PowerShell has no $IsMacOS, so there this is $false.
# LoaderFiles: what BepInEx puts in the game folder besides BepInEx\; the first one is what makes the game load it.
$mac = [bool]$IsMacOS
if ($mac) {
    $GameExeName = 'Overcooked2.app/Contents/MacOS/Overcooked2'
    $GameCode    = 'Overcooked2.app/Contents/Resources/Data/Managed/Assembly-CSharp.dll'
    $BepInExZips = '^BepInEx_macos_(x64|universal)_.*\.zip$'
    $LoaderFiles = 'libdoorstop.dylib', 'run_bepinex.sh', '.doorstop_version', 'steam_appid.txt'
} else {
    $GameExeName = 'Overcooked2.exe'
    $GameCode    = 'Overcooked2_Data\Managed\Assembly-CSharp.dll'
    $BepInExZips = '^BepInEx_win_x86_.*\.zip$'
    $LoaderFiles = 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version'
}

# Used when GitHub cannot be reached and no zip was bundled.
$BepInExFallback = '5.4.23.2'

# LegacyId: a config this mod used to write under a different plugin GUID. It is renamed on install
# so settings made before the mod moved into this repo are not silently abandoned.
# Files: other files the mod needs next to its DLL in its plugin folder.
# Requires: a plugin DLL the mod cannot load without (third-party, or one of ours), looked for anywhere under
# BepInEx\plugins. Without it the mod is skipped.
# Mod Updater's Catalog.cs lists the same mods (Kind = Mod and Levels, except ModUpdater) for its MOD Settings page.
# Kind = Levels: our own DIY level sets (CustomLevels\sets\<set> in the repo, levels\<set> in the release zip),
# copied into the OC2DIYLevel pack's levels folder.
$Targets = @(
    [pscustomobject]@{ Key = 'ThirdParty'; Name = 'Third-party mods'; Kind = 'Pack'
        Blurb = 'a zip with a plugins folder (e.g. the OC2DIYLevel pack), from a link or this PC'
        Id = $null; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'BepInEx'; Kind = 'Loader'
        Blurb = 'the mod loader itself (BepInEx 5)'
        Id = $null; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'ChefSkills'; Kind = 'Mod'
        Blurb = 'trade skill levels each level: 9 skills, raise some by lowering others'
        Id = 'com.manhl.overcooked2.chefskills'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'SlotPicker'; Kind = 'Mod'
        Blurb = 'pick your starting spot in each kitchen; everyone online needs it'
        Id = 'com.manhl.overcooked2.slotpicker'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'EmoteSync'; Kind = 'Mod'
        Blurb = 'Arcade MOD (HostTools) emote texts follow each player, synced online'
        Id = 'com.manhl.overcooked2.emotesync'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'RelayNet'; Kind = 'Mod'
        Blurb = 'online play over Steam''s relay network (everyone needs it); F9 shows ping'
        Id = 'com.manhl.overcooked2.relaynet'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'GraphicsPlus'; Kind = 'Mod'
        Blurb = 'sharper image, shadows, AO; set in Settings and pause'
        Id = 'com.manhl.overcooked2.graphicsplus'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'UIFixes'; Kind = 'Mod'
        Blurb = 'what is in a pot stays on that pot; orders, coins and clock hide no crates or stations'
        Id = 'com.manhl.overcooked2.uifixes'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'LevelBrowser'; Kind = 'Mod'
        Blurb = 'More Levels as a picture grid, and random DIY levels; F8 skips, Continue plays the next random level'
        Id = 'com.manhl.overcooked2.levelbrowser'; LegacyId = 'com.manhl.overcooked2.randomlevel'; Files = @(); Requires = 'OC2DIYLevel.dll' }
    [pscustomobject]@{ Key = 'ChefMemory'; Kind = 'Mod'
        Blurb = 'each player gets back the chef they last picked (needs OC2DIYChef)'
        Id = 'com.manhl.overcooked2.chefmemory'; LegacyId = $null; Files = @(); Requires = 'DIYChefFastInit.dll' }
    [pscustomobject]@{ Key = 'ChefBots'; Kind = 'Mod'
        Blurb = 'computer chefs cook with you when friends can''t join (offline co-op, up to 3)'
        Id = 'com.manhl.overcooked2.chefbots'; LegacyId = $null; Files = @(); Requires = $null }
    [pscustomobject]@{ Key = 'CustomLevels'; Kind = 'Levels'
        Blurb = 'our own DIY levels, three sets in More Levels; everyone online needs them'
        Id = $null; LegacyId = $null; Files = @(); Requires = 'OC2DIYLevel.dll' }
    [pscustomobject]@{ Key = 'ModUpdater'; Kind = 'Mod'
        Blurb = 'installs new releases while the game starts; add or remove mods in MOD Settings'
        Id = 'com.manhl.overcooked2.modupdater'; LegacyId = $null; Files = @('ModUpdater.ps1', 'pwsh.sh'); Requires = $null
        Patcher = 'ModUpdater.Preloader.dll' }
    [pscustomobject]@{ Key = 'TiengViet'; Kind = 'Mod'
        Blurb = 'Vietnamese for the game and these mods: Settings > Game Settings > LANGUAGE'
        Id = 'com.manhl.overcooked2.tiengviet'; LegacyId = $null; Files = @(); Requires = $null }
)

# Which release these files came from: Release.ps1 puts version.txt in the zip. Recorded in the
# game on install so Mod Updater knows what is there. A repo checkout has none and records nothing.
$PackageVersionName = 'com.manhl.overcooked2.package.txt'

# The mods the player took out (here or with Uninstall on Mod Updater's page), one key per line.
# An update installs every mod of the release, new ones included, except these. Installing a mod
# again takes it off the list. Mod Updater's ModUpdater.ps1 writes it too.
$RemovedListName = 'com.manhl.overcooked2.uninstalled.txt'
# Older releases kept such a list as removed.txt (Mod Updater before 3.1, and 5.7.11). Deleted, so
# a mod those left out comes in with the next update; only what is uninstalled
# from now on stays out.
$LegacyRemovedList = 'com.manhl.overcooked2.removed.txt'

function Get-RemovedMods {
    $list = Join-Path $configDir $RemovedListName
    if (-not (Test-Path -LiteralPath $list)) { return @() }
    $keys = @(Get-Content -LiteralPath $list | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[A-Za-z0-9]+$' } | Select-Object -Unique)
    # A mod uninstalled under its old name stays out under the new one.
    foreach ($new in $RenamedMods.Keys) { if (@($RenamedMods[$new] | Where-Object { $keys -contains $_ }).Count) { $keys += $new } }
    return @($keys | Select-Object -Unique)
}

# Adds the keys to the list ($removed) or takes them off it. ModUpdater.ps1 has its own copy (it runs
# before any installer is downloaded): keep the two in step.
function Set-ModsRemoved($keys, [bool]$removed) {
    $keys = @($keys | Where-Object { $_ })
    if (-not $keys.Count) { return }
    $current = @(Get-RemovedMods)
    $next = if ($removed) { @($current + $keys | Select-Object -Unique) } else { @($current | Where-Object { $keys -notcontains $_ }) }
    if (($current -join ',') -eq ($next -join ',')) { return }
    $list = Join-Path $configDir $RemovedListName
    if ($next.Count) {
        New-Item -ItemType Directory -Force -Path $configDir | Out-Null
        Set-Content -LiteralPath $list -Value $next -Encoding ASCII
    } elseif (Test-Path -LiteralPath $list) {
        Remove-Item -LiteralPath $list -Force
    }
}

# Mods that were renamed: installing or removing the new one also takes out the old plugin, so the
# two never load side by side. (ChefRoles 1.0.0 became ChefSkills 2.0.0; its role settings don't
# carry over to skills, so its config file is left where it is, unused. RandomLevel 1.1.15 became
# LevelBrowser 1.2.0; its LegacyId carries the config over.)
$RenamedMods = @{ 'ChefSkills' = @('ChefRoles'); 'LevelBrowser' = @('RandomLevel') }

function Remove-RenamedMod($key) {
    if (-not $RenamedMods.ContainsKey($key)) { return }
    foreach ($old in $RenamedMods[$key]) {
        $oldDir = Get-PluginDir $old
        $oldDll = Join-Path $oldDir "$old.dll"
        if (-not (Test-Path -LiteralPath $oldDll)) { continue }
        Remove-Item -LiteralPath $oldDll -Force
        if (-not (Get-ChildItem -LiteralPath $oldDir -Force)) { Remove-Item -LiteralPath $oldDir -Force }
        Write-Note "Removed $old, which $key replaces."
    }
}

<#
    Mods no longer in this collection. Release 4.3.0 installed OC2Tweaks for everyone it
    updated, and DIYChefFix, ChefCam and LastFrontier were dropped later, so every install takes them back out: the plugin DLL
    (and its folder when nothing else is in it), the Relay Kitchen level and LastFrontier's scenes. Their settings are left alone.
#>
$RetiredMods = @('OC2Tweaks', 'DIYChefFix', 'ChefCam', 'LastFrontier')
$RetiredLevels = @('manhl_relay_kitchen', 'lastfrontier')

function Remove-RetiredMods {
    foreach ($old in $RetiredMods) {
        $oldDir = Get-PluginDir $old
        $oldDll = Join-Path $oldDir "$old.dll"
        if (-not (Test-Path -LiteralPath $oldDll)) { continue }
        Remove-Item -LiteralPath $oldDll -Force
        if (-not (Get-ChildItem -LiteralPath $oldDir -Force)) { Remove-Item -LiteralPath $oldDir -Force }
        Write-Note "Removed $old, which is no longer part of these mods."
    }
    foreach ($name in $RetiredLevels) {
        $level = Get-PluginDir "OC2DIYLevel\levels\$name"
        if (-not (Test-Path -LiteralPath $level)) { continue }
        Remove-Item -LiteralPath $level -Recurse -Force
        Write-Note "Removed the level set $name, which is no longer part of these mods."
    }
}

<#
    Third-party mods: a zip holding a "plugins" folder - typically the OC2DIYLevel level pack (well over
    a gigabyte of other people's plugins and level bundles, see its own READ ME) - downloaded from a
    link or picked on this computer. Not ours, so never committed or bundled.

    The new plugins folder replaces the old one instead of being copied over it. Copying over is what
    broke DIY levels: the level sets are folders named by version ("blni_v2.1(...)"), so an update leaves
    the old version beside the new one and every level loads twice, and a plugin DLL renamed between
    packs loads twice the same way. Replacing has none of that. Only the old pack's entries and the names
    the new zip brings are replaced; kept across it: OC2DIYLevel's save files, our own mods (our level sets
    are put back right after) and plugins added by hand (OC2DIYChef, Arcade MOD). Only plugins\ is
    changed: BepInEx\config, with every mod's settings and ChefSkills' saved skill sets
    (com.manhl.overcooked2.chefskills.sets.txt), is never touched. What went in is recorded in a manifest so removing the third-party mods takes
    exactly those entries back out.
#>
$PackName = 'OC2DIYLevel'
$PackManifestName = 'com.manhl.overcooked2.diypack.manifest'
# Fallback for a pack that was copied in by hand, before any manifest existed.
$PackKnownEntries = @(
    'OC2DIYLevel', 'OC2DIYLevelRuntimeWLoader', 'DIYLevelFastInit.dll', 'JonnyLevelLoaderPlugin.dll',
    'JonnyLevelScripts.dll', 'OC2ExtinguisherWash.dll', 'OC2ManyRecipes.dll', 'OC2RandomSize.dll',
    'OC2StageThumbnailPreview.dll', 'OC2ThrowAny.dll', 'Overcooked2RecipeViewer.dll'
)

function Write-Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Write-Note($msg) { Write-Host "    $msg" }
function Write-Warn($msg) { Write-Host "    $msg" -ForegroundColor Yellow }
function Fail($msg)       { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

<#
    Join-Path throws DriveNotFoundException for a path on a drive that does not exist, and with
    ErrorActionPreference = Stop that would end the script instead of just saying "not the game
    folder". A mistyped drive letter and an unplugged external drive both land here.
#>
function Test-GameDir($dir) {
    if (-not $dir) { return $false }
    try {
        return (Test-Path -LiteralPath (Join-Path $dir $GameExeName)) -and
            (Test-Path -LiteralPath (Join-Path $dir $GameCode))
    } catch { return $false }
}

function Find-GameDir {
    $steamRoots = @(if ($mac) { Join-Path $HOME 'Library/Application Support/Steam' })
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        try {
            $item = Get-ItemProperty -Path $key -ErrorAction Stop
            if ($item.SteamPath)   { $steamRoots += $item.SteamPath }
            if ($item.InstallPath) { $steamRoots += $item.InstallPath }
        } catch {}
    }

    $libraries = @()
    foreach ($root in ($steamRoots | Select-Object -Unique)) {
        if (-not $mac) { $root = $root -replace '/', '\' }
        $libraries += $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }

    foreach ($lib in ($libraries | Select-Object -Unique)) {
        # A library on a drive that is not plugged in must not end the search for the others.
        try {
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
        } catch {
            Write-Note "Skipped an unreachable Steam library: $lib"
        }
    }
    return $null
}

# Unpacks a zip that may have been made on Windows, where names in it can have \ between folders. On a Mac
# Expand-Archive makes one file named "a\b" of that; macOS's tar makes the folders. It needs a UTF-8 locale for
# names such as Chinese ones, and the game starts this without one.
function Expand-Zip($zip, $to) {
    if (-not $mac) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $to)
        return
    }
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    $output = & /usr/bin/env LC_ALL=en_US.UTF-8 /usr/bin/tar -xf $zip -C $to 2>&1
    if ($LASTEXITCODE) { throw "tar: $output" }
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
# Where Release.ps1 publishes (Mod Updater downloads from the same place).
$Repo = 'LongBoDoi/game-mods'
$script:releaseDir   = $null
$script:releaseWork  = $null
$script:releaseTried = $false

<#
    The release's files (DLLs, level sets), downloaded the first time one is needed, the way BepInEx is:
    the release zip goes to a temporary folder, is unpacked, and the folder is deleted when the
    installer closes (Remove-ReleaseDownload). version.txt next to this script names the release;
    without one it is the newest. $null when it cannot be downloaded.
#>
function Get-ReleaseDir {
    if ($script:releaseTried) { return $script:releaseDir }
    $script:releaseTried = $true
    $headers = @{ 'User-Agent' = 'OC2-installer' }
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'   # the progress bar makes 5.1's download crawl
    $script:releaseWork = Join-Path ([IO.Path]::GetTempPath()) "oc2-mods-$PID"
    try {
        $tagFile = Join-Path $here 'version.txt'
        if (Test-Path -LiteralPath $tagFile) {
            $tag = "Overcooked2-v$((Get-Content -LiteralPath $tagFile -TotalCount 1).Trim())"
        } else {
            $releases = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases?per_page=50" -UseBasicParsing -Headers $headers
            $tag = @($releases | Where-Object { -not $_.draft -and -not $_.prerelease -and $_.tag_name -match '^Overcooked2-v\d+\.\d+\.\d+$' } |
                Sort-Object { [version]($_.tag_name -replace '^Overcooked2-v') } -Descending | ForEach-Object tag_name)[0]
            if (-not $tag) { throw 'GitHub lists no Overcooked2 release' }
        }
        $url = "https://github.com/$Repo/releases/download/$tag/$tag.zip"
        Write-Note "Downloading the mods: $url"
        New-Item -ItemType Directory -Force -Path $script:releaseWork | Out-Null
        $zip = Join-Path $script:releaseWork 'release.zip'
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing -Headers $headers
        $unpacked = Join-Path $script:releaseWork 'x'
        Expand-Zip $zip $unpacked
        # Packages keep everything in files\ next to Install.cmd (older ones elsewhere): take the folder with Install.ps1.
        $installer = Get-ChildItem -LiteralPath $unpacked -Recurse -File -Filter 'Install.ps1' | Select-Object -First 1
        if (-not $installer) { throw "$tag.zip has no Install.ps1" }
        $script:releaseDir = $installer.DirectoryName
    } catch {
        Write-Warn "Could not download the mods ($($_.Exception.Message))."
        Remove-ReleaseDownload
    }
    return $script:releaseDir
}

function Remove-ReleaseDownload {
    if ($script:releaseWork -and (Test-Path -LiteralPath $script:releaseWork)) {
        Remove-Item -LiteralPath $script:releaseWork -Recurse -Force -ErrorAction SilentlyContinue
    }
    $script:releaseDir = $null
}

# Mod Updater runs this from its own download, which has the files, and a repo checkout can stage them
# in ..\dist (each build.cmd with OC2_BUILD_OUT set to it); otherwise they come from the release download.
function Find-Payload($name) {
    foreach ($dir in $here, (Join-Path $here '..\dist')) {
        $p = Join-Path $dir $name
        if (Test-Path -LiteralPath $p) { return (Resolve-Path -LiteralPath $p).Path }
    }
    $dir = Get-ReleaseDir
    if ($dir -and (Test-Path -LiteralPath (Join-Path $dir $name))) { return (Join-Path $dir $name) }
    return $null
}

# A BepInEx zip bundled next to the installer, whatever 5.x version it happens to be.
function Find-BepInExZip {
    foreach ($dir in $here, (Join-Path $here '..\dist')) {
        if (-not (Test-Path -LiteralPath $dir)) { continue }
        $found = Get-ChildItem -LiteralPath $dir -Filter 'BepInEx_*.zip' -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match $BepInExZips } | Sort-Object Name -Descending | Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return $null
}

# The name of the zip of one BepInEx version. The Mac one was called macos_x64 up to 5.4.23.4.
function Get-BepInExZipName($version) {
    if (-not $mac) { return "BepInEx_win_x86_$version.zip" }
    $build = 'universal'
    try { if ([version]$version -lt [version]'5.4.23.5') { $build = 'x64' } } catch {}
    return "BepInEx_macos_${build}_$version.zip"
}

<#
    The newest stable 5.x release for this system. BepInEx 6 is a different loader for IL2CPP and .NET
    Core builds and its prereleases top the release list, so filtering to non-prerelease v5.* is
    what keeps "latest" meaning "latest thing that runs this game".
#>
function Get-LatestBepInEx {
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $releases = Invoke-RestMethod -Uri 'https://api.github.com/repos/BepInEx/BepInEx/releases' `
            -UseBasicParsing -Headers @{ 'User-Agent' = 'GameMods-installer' }
        foreach ($release in $releases) {
            if ($release.prerelease -or $release.tag_name -notmatch '^v5\.') { continue }
            $asset = $release.assets | Where-Object { $_.name -match $BepInExZips } | Select-Object -First 1
            if ($asset) {
                return [pscustomobject]@{ Version = $release.tag_name.TrimStart('v'); Url = $asset.browser_download_url }
            }
        }
    } catch {
        Write-Warn "Could not ask GitHub for the newest BepInEx ($($_.Exception.Message))."
    }
    return $null
}

<#
    Strip the "came from the internet" tag (the Zone.Identifier stream) off what we just put in the
    game. Copy-Item carries that stream along, so files from a zip the browser marked stay marked.
    Unity's Mono almost certainly ignores it where .NET Framework would not, but it costs nothing to
    remove and it also stops Windows nagging about the files later.
#>
function Unblock-Copied($path) {
    try {
        if (Test-Path -LiteralPath $path -PathType Container) {
            Get-ChildItem -LiteralPath $path -Recurse -File -Force -ErrorAction SilentlyContinue |
                Unblock-File -ErrorAction SilentlyContinue
        } else {
            Unblock-File -LiteralPath $path -ErrorAction SilentlyContinue
        }
    } catch {}
}

function Get-BepInExVersionAt($dir) {
    $core = Join-Path $dir 'BepInEx\core\BepInEx.dll'
    if (-not (Test-Path -LiteralPath $core)) { return $null }
    try { return (Get-Item -LiteralPath $core).VersionInfo.FileVersion } catch { return 'unknown' }
}

# --- Locate the game --------------------------------------------------------
if (-not $GameDir) {
    Write-Step 'Looking for Overcooked! 2 in your Steam libraries...'
    $GameDir = Find-GameDir
}
if (-not (Test-GameDir $GameDir)) {
    Write-Host 'Could not find the Steam (Mono) build of Overcooked! 2 automatically.' -ForegroundColor Yellow
    # Read-Host returns $null when there is no console to read from (a scheduler, piped input, CI):
    # fall back to an empty string so this fails with the message below instead of
    # "You cannot call a method on a null-valued expression".
    $typed = Read-Host "Paste the game folder (the one containing $(($GameExeName -split '/')[0]))"
    $GameDir = "$typed".Trim().Trim('"', ' ')
    if (-not (Test-GameDir $GameDir)) { Fail "$GameExeName not found in '$GameDir'." }
}
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
Write-Note "Game folder: $GameDir"

$pluginRoot = [IO.Path]::GetFullPath((Join-Path $GameDir 'BepInEx\plugins'))
$configDir  = Join-Path $GameDir 'BepInEx\config'
$gameExe    = (Resolve-Path -LiteralPath (Join-Path $GameDir $GameExeName)).Path

<#
    A loaded DLL cannot be replaced, so every round re-checks this rather than only once at
    startup: the menu stays open long enough for the game to be launched behind it.
#>
function Test-GameClosed {
    # Mod Updater's launch step: the game waits for this before it loads any plugin.
    if ($GameStarting) { return $true }
    $running = @(Get-Process -Name 'Overcooked2' -ErrorAction SilentlyContinue | Where-Object {
        # Reading .Path throws for a process owned by another user or running elevated; treat an
        # unreadable path as "might be ours" rather than letting it end the script.
        $path = $null
        try { $path = $_.Path } catch {}
        (-not $path) -or ($path -eq $gameExe)
    })
    if ($running.Count) {
        Write-Host ''
        Write-Warn 'Overcooked! 2 is running. Close the game first; nothing was changed.'
        return $false
    }
    return $true
}

<#
    Steam is often under C:\Program Files (x86), which a normal user cannot write to. Check before
    touching anything, so the answer is "run it as administrator" rather than a PowerShell
    access-denied stack trace halfway through a copy.
#>
function Test-CanModifyGame {
    $probeDir = if (Test-Path -LiteralPath $pluginRoot) { $pluginRoot } else { $GameDir }
    $probe = Join-Path $probeDir ('.write-test-' + [guid]::NewGuid().ToString('N'))
    try {
        New-Item -ItemType File -Path $probe -Force -ErrorAction Stop | Out-Null
        Remove-Item -LiteralPath $probe -Force -ErrorAction SilentlyContinue
        return $true
    } catch {}

    $elevated = $false
    try {
        $elevated = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).
            IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    } catch {}

    Write-Host ''
    Write-Warn "Cannot write to $probeDir - nothing was changed."
    if ($mac) { Write-Note 'Check that the folder is yours and not read-only.'; return $false }
    if ($elevated) {
        Write-Note 'This is already running as administrator, so something else is in the way: check the'
        Write-Note 'folder is not read-only, and that antivirus is not locking it.'
    } else {
        Write-Note 'The game is in a protected folder. Close this window, right-click Install.cmd (or'
        Write-Note 'Uninstall.cmd) and choose "Run as administrator", then try again.'
    }
    return $false
}

# Keep each mod inside plugins\ even if a plugin name ever gains a path separator.
function Get-PluginDir($name) {
    $dir = [IO.Path]::GetFullPath((Join-Path $pluginRoot $name))
    if (-not $dir.StartsWith($pluginRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        Fail "The mod path for '$name' would land outside BepInEx\plugins."
    }
    return $dir
}

function Get-InstalledDll($target) {
    $path = Join-Path (Get-PluginDir $target.Key) "$($target.Key).dll"
    if (Test-Path -LiteralPath $path) { return $path }
    return $null
}

# True when the third-party plugin the mod needs (if any) is somewhere under BepInEx\plugins.
function Test-Requirement($target) {
    if (-not $target.Requires) { return $true }
    if (-not (Test-Path -LiteralPath $pluginRoot)) { return $false }
    return [bool](Get-ChildItem -LiteralPath $pluginRoot -Recurse -File -Filter $target.Requires -ErrorAction SilentlyContinue |
        Select-Object -First 1)
}

# --- What each target looks like right now ----------------------------------
# Re-read at the top of every round so the menu reflects what just happened.
function Update-LoaderState {
    $script:loaderInstalled = (Test-Path -LiteralPath (Join-Path $GameDir 'BepInEx\core\BepInEx.dll')) -and
                              (Test-Path -LiteralPath (Join-Path $GameDir $LoaderFiles[0]))
    $script:loaderVersion   = Get-BepInExVersionAt $GameDir
}

# Only asked for when it is actually needed, so the common paths stay offline and instant.
$script:latestBepInEx = $null
$script:latestChecked = $false
function Get-LatestOnce {
    if (-not $script:latestChecked) {
        $script:latestChecked = $true
        $script:latestBepInEx = Get-LatestBepInEx
    }
    return $script:latestBepInEx
}

# --- The level pack ---------------------------------------------------------
function Get-PackManifestPath { return (Join-Path $configDir $PackManifestName) }

# What the pack put in plugins\: the manifest if we installed it, otherwise the known names.
function Get-PackEntries {
    $manifest = Get-PackManifestPath
    if (Test-Path -LiteralPath $manifest) {
        $listed = @(Get-Content -LiteralPath $manifest | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        if ($listed.Count) { return $listed }
    }
    return $PackKnownEntries
}

function Get-PackInstalledEntries {
    if (-not (Test-Path -LiteralPath $pluginRoot)) { return @() }
    return @(Get-PackEntries | Where-Object { Test-Path -LiteralPath (Join-Path $pluginRoot $_) })
}

# Where the zip comes from: -ThirdPartyZip, or asked. Returns a link, a file path, or $null to skip.
function Read-ThirdPartySource {
    if ($ThirdPartyZip) { return $ThirdPartyZip.Trim().Trim('"') }
    # "All of them" should not stop to ask about a huge download nobody requested.
    if ($script:choseAll) {
        Write-Note 'Skipped third-party mods: pick them on their own (or pass -ThirdPartyZip) to give the zip.'
        return $null
    }
    Write-Host ''
    Write-Host '  Third-party mods come as a zip with a "plugins" folder inside. Where is it?' -ForegroundColor Cyan
    Write-Host '    1) Download it from a link'
    Write-Host '    2) Choose the zip on this computer'
    $answer = "$(Read-Host 'Choose 1 or 2, or Enter to skip')".Trim()
    if ($answer -eq '1') {
        return "$(Read-Host 'Paste the download link (it must download the zip itself)')".Trim().Trim('"')
    }
    if ($answer -ne '2') { return $null }
    if ($mac) { return "$(& osascript -e 'POSIX path of (choose file with prompt "Choose the zip with the plugins folder")' 2>$null)".Trim() }
    try {
        Add-Type -AssemblyName System.Windows.Forms
        $dialog = New-Object Windows.Forms.OpenFileDialog -Property @{
            Title = 'Choose the zip with the plugins folder'; Filter = 'Zip files (*.zip)|*.zip|All files (*.*)|*.*'
            InitialDirectory = Join-Path $env:USERPROFILE 'Downloads' }
        # A TopMost owner, or the dialog can open hidden behind this console window.
        $owner = New-Object Windows.Forms.Form -Property @{ TopMost = $true }
        try {
            if ($dialog.ShowDialog($owner) -eq [Windows.Forms.DialogResult]::OK) { return $dialog.FileName }
        } finally { $owner.Dispose() }
        return $null
    } catch {
        return "$(Read-Host 'Paste the path of the zip')".Trim().Trim('"')
    }
}

function Install-ThirdParty {
    $source = Read-ThirdPartySource
    if (-not $source) { Write-Warn 'Skipped third-party mods.'; return $false }

    # Unpacked under BepInEx\ (the same drive as plugins\), so moving it in is a rename, not another copy.
    $work        = Join-Path $GameDir "BepInEx\cache\third-party-$PID"
    $saves       = Join-Path $pluginRoot "$PackName\savefiles"
    $savesBackup = Join-Path $GameDir "BepInEx\$PackName-savefiles-backup"
    try {
        New-Item -ItemType Directory -Force -Path $work | Out-Null
        if ($source -match '^https?://') {
            $zip = Join-Path $work 'download.zip'
            Write-Note "Downloading $source"
            Write-Note 'A big pack takes a while; nothing is shown until it is done.'
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            $ProgressPreference = 'SilentlyContinue'   # the progress bar makes 5.1's download crawl
            try {
                Invoke-WebRequest -Uri $source -OutFile $zip -UseBasicParsing
            } catch {
                Write-Warn "Download failed: $($_.Exception.Message.TrimEnd('.')). Nothing was changed."
                return $false
            }
        } else {
            $zip = $source
            if (-not (Test-Path -LiteralPath $zip -PathType Leaf)) { Write-Warn "No file at '$zip'. Nothing was changed."; return $false }
        }

        Write-Note 'Unpacking it. This takes a while.'
        $unpacked = Join-Path $work 'x'
        try {
            Expand-Zip $zip $unpacked
        } catch {
            Write-Warn "Could not open it as a zip ($($_.Exception.Message))."
            Write-Note 'A link must download the zip itself, not a web page about it. Nothing was changed.'
            return $false
        }
        # The outermost "plugins" folder, wherever the zip put it.
        $new = Get-ChildItem -LiteralPath $unpacked -Recurse -Directory -Filter 'plugins' |
            Sort-Object { $_.FullName.Length } | Select-Object -First 1
        $entries = @(if ($new) { Get-ChildItem -LiteralPath $new.FullName -Force })
        if (-not $entries.Count) { Write-Warn 'The zip has no "plugins" folder with anything in it. Nothing was changed.'; return $false }

        # Kept somewhere that outlives this run until they are back, so a failure halfway loses no saves.
        if (Test-Path -LiteralPath $saves) {
            New-Item -ItemType Directory -Force -Path $savesBackup | Out-Null
            Get-ChildItem -LiteralPath $saves -Force | Copy-Item -Destination $savesBackup -Recurse -Force
        }

        $ours = @($Targets | Where-Object { $_.Kind -eq 'Mod' } | ForEach-Object Key)
        # Only the old pack's entries and the names the new one brings: plugins added by hand (DIYChef, Arcade MOD) stay.
        $replaced = @(@(Get-PackEntries) + @($entries | ForEach-Object Name) | Select-Object -Unique)
        Write-Note "Replacing the pack's plugins ($($entries.Count) entries; our own mods, other plugins, your settings and saved skill sets stay)."
        if (Test-Path -LiteralPath $pluginRoot) {
            Get-ChildItem -LiteralPath $pluginRoot -Force | Where-Object { $_.Name -notin $ours -and $_.Name -in $replaced } |
                ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }
        }
        New-Item -ItemType Directory -Force -Path $pluginRoot | Out-Null
        $moved = @()
        foreach ($entry in $entries) {
            if ($entry.Name -in $ours) { Write-Note "Kept the installed $($entry.Name) rather than the zip's copy."; continue }
            Move-Item -LiteralPath $entry.FullName -Destination $pluginRoot
            Unblock-Copied (Join-Path $pluginRoot $entry.Name)
            $moved += $entry.Name
        }

        if (Test-Path -LiteralPath $savesBackup) {
            New-Item -ItemType Directory -Force -Path $saves | Out-Null
            Get-ChildItem -LiteralPath $savesBackup -Force | Copy-Item -Destination $saves -Recurse -Force
            Remove-Item -LiteralPath $savesBackup -Recurse -Force
            Write-Note "Kept your $PackName save files."
        }

        New-Item -ItemType Directory -Force -Path $configDir | Out-Null
        Set-Content -LiteralPath (Get-PackManifestPath) -Value $moved -Encoding UTF8
        Write-Note "Recorded $($moved.Count) entries, so removing third-party mods later takes back exactly these."
        return $true
    } catch {
        if (Test-Path -LiteralPath $savesBackup) { Write-Warn "Your $PackName save files are safe in $savesBackup" }
        throw
    } finally {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Remove-DiyPack {
    $entries = Get-PackInstalledEntries
    if (-not $entries.Count) { Write-Note "No third-party mods are installed."; return }

    # Hundreds of megabytes that only come back from a download or a long copy, so confirm it the
    # way BepInEx does rather than deleting it on the way past during an "all of them".
    $size = 0
    try {
        $size = [math]::Round((Get-ChildItem -LiteralPath $pluginRoot -Recurse -File -Force -ErrorAction SilentlyContinue |
            Measure-Object Length -Sum).Sum / 1MB)
    } catch {}
    $go = $Yes
    if (-not $go) {
        Write-Host ''
        Write-Warn "About to delete the third-party mods ($PackName pack): $($entries.Count) entries$(if ($size) { ", about $size MB" })."
        Write-Note 'Putting them back means installing the whole zip again.'
        $answer = Read-Host 'Remove the third-party mods? [y/N]'
        $go = ("$answer".Trim() -in @('y', 'Y', 'yes'))
    }
    if (-not $go) { Write-Note 'Left the third-party mods in place.'; return }

    # The saves live inside the pack's folder: kept where Install-ThirdParty puts them back from.
    $saves = Join-Path $pluginRoot "$PackName\savefiles"
    $savesBackup = Join-Path $GameDir "BepInEx\$PackName-savefiles-backup"
    if (Test-Path -LiteralPath $saves) {
        New-Item -ItemType Directory -Force -Path $savesBackup | Out-Null
        Get-ChildItem -LiteralPath $saves -Force | Copy-Item -Destination $savesBackup -Recurse -Force
        Write-Note "Kept your $PackName save files in $savesBackup; installing the pack again brings them back."
    }

    foreach ($name in $entries) {
        Remove-Item -LiteralPath (Join-Path $pluginRoot $name) -Recurse -Force
        Write-Host "    removed $name"
    }
    $manifest = Get-PackManifestPath
    if (Test-Path -LiteralPath $manifest) { Remove-Item -LiteralPath $manifest -Force }
    # Our level sets lived inside the pack's folder, so they are gone with it.
    $levels = Get-LevelsManifestPath
    if (Test-Path -LiteralPath $levels) { Remove-Item -LiteralPath $levels -Force }
    Write-Note "Third-party mods removed ($($entries.Count) entries). Their settings were left in place."
}

# --- Our own level sets --------------------------------------------------------
# What was installed is listed in a manifest, so removing takes out exactly those sets and the
# hundreds of third-party sets next to them are never touched.
$LevelsManifestName = 'com.manhl.overcooked2.customlevels.manifest'
function Get-LevelsManifestPath { return (Join-Path $configDir $LevelsManifestName) }

# A set is a folder holding its info_* bundle. Release zip: levels\ next to this script.
# Repo checkout: ..\CustomLevels\sets, where the build_*.py scripts write them. Otherwise the release download.
function Get-LevelSetsIn($dir) {
    if (-not $dir -or -not (Test-Path -LiteralPath $dir)) { return @() }
    return @(Get-ChildItem -LiteralPath $dir -Directory | Where-Object {
        $_.Name -match '^[A-Za-z0-9_-]+$' -and (Get-ChildItem -LiteralPath $_.FullName -File -Filter 'info_*')
    })
}
function Find-LevelSets {
    foreach ($dir in (Join-Path $here 'levels'), (Join-Path $here '..\dist\levels'), (Join-Path $here '..\CustomLevels\sets')) {
        $sets = Get-LevelSetsIn $dir
        if ($sets.Count) { return $sets }
    }
    $release = Get-ReleaseDir
    if ($release) { return Get-LevelSetsIn (Join-Path $release 'levels') }
    return @()
}

function Get-InstalledLevelSets {
    $manifest = Get-LevelsManifestPath
    if (-not (Test-Path -LiteralPath $manifest)) { return @() }
    return @(Get-Content -LiteralPath $manifest | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[A-Za-z0-9_-]+$' })
}

function Install-CustomLevels {
    $sets = @(Find-LevelSets)
    if (-not $sets.Count) { Write-Warn 'No level sets found (next to this installer or in the release); skipped CustomLevels.'; return $false }
    $root = Get-PluginDir "$PackName\levels"
    if (-not (Test-Path -LiteralPath $root)) { Write-Warn "Skipped CustomLevels: the $PackName pack has no levels folder."; return $false }
    # Sets from an older release that this one no longer has go too.
    foreach ($name in (@(Get-InstalledLevelSets) + @($sets | ForEach-Object Name) | Select-Object -Unique)) {
        $dest = Get-PluginDir "$PackName\levels\$name"
        if (Test-Path -LiteralPath $dest) { Remove-Item -LiteralPath $dest -Recurse -Force }
    }
    foreach ($set in $sets) {
        Copy-Item -LiteralPath $set.FullName -Destination $root -Recurse -Force
        Unblock-Copied (Join-Path $root $set.Name)
        Write-Note "Level set: $($set.Name)"
    }
    New-Item -ItemType Directory -Force -Path $configDir | Out-Null
    Set-Content -LiteralPath (Get-LevelsManifestPath) -Value @($sets | ForEach-Object Name) -Encoding UTF8
    return $true
}

function Remove-CustomLevels {
    $names = Get-InstalledLevelSets
    if (-not $names.Count) { Write-Note 'CustomLevels is not installed.'; return }
    foreach ($name in $names) {
        $dir = Get-PluginDir "$PackName\levels\$name"
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    }
    Remove-Item -LiteralPath (Get-LevelsManifestPath) -Force
    Write-Note "CustomLevels removed ($($names -join ', '))."
}

function Get-Status($target) {
    if ($target.Kind -eq 'Loader') {
        if (-not $script:loaderInstalled) { return 'not installed' }
        return "installed $script:loaderVersion"
    }
    if ($target.Kind -eq 'Levels') {
        $names = Get-InstalledLevelSets
        if ($names.Count) { return "installed: $($names -join ', ')" }
        if (-not (Test-Requirement $target)) { return 'needs OC2DIYLevel' }
        return 'not installed'
    }
    if ($target.Kind -eq 'Pack') {
        $entries = Get-PackInstalledEntries
        if (-not $entries.Count) { return 'not installed' }
        $levels = @(Get-ChildItem -LiteralPath (Join-Path $pluginRoot 'OC2DIYLevel\levels') -Directory `
            -ErrorAction SilentlyContinue).Count
        if ($levels) { return "installed, $levels level sets" }
        return "installed, $($entries.Count) entries"
    }
    $dll = Get-InstalledDll $target
    if (-not $dll) { return 'not installed' }
    $version = (Get-Item -LiteralPath $dll).VersionInfo.FileVersion
    if ($version) { return "installed $version" }
    return 'installed'
}

# --- Choosing what to act on -------------------------------------------------
<#
    Deduplicate by Key, keeping the order chosen. Not Select-Object -Unique: these are
    [pscustomobject]s whose ToString() is empty, so -Unique sees them all as the same object and
    silently keeps only the first - which quietly turned "1,2" into just "1".
#>
function Select-UniqueTargets($targets) {
    $seen = @{}
    $result = @()
    foreach ($target in $targets) {
        if (-not $target) { continue }
        if ($seen.ContainsKey($target.Key)) { continue }
        $seen[$target.Key] = $true
        $result += $target
    }
    return @($result)
}

function Resolve-Named($names, $candidates) {
    $chosen = @()
    foreach ($name in $names) {
        foreach ($part in ($name -split '[,;\s]+' | Where-Object { $_ })) {
            if ($part -in @('all', 'a', '*')) { return @($candidates) }
            $match = $candidates | Where-Object { $_.Key -eq $part } | Select-Object -First 1
            if (-not $match) {
                $known = ($candidates | ForEach-Object Key) -join ', '
                Fail "Don't know '$part'. Choose from: $known (or -All)."
            }
            $chosen += $match
        }
    }
    return Select-UniqueTargets $chosen
}

function Select-Interactive($candidates, $verb) {
    Write-Host ''
    Write-Host "Which would you like to ${verb}?" -ForegroundColor Cyan
    Write-Host ''
    $width = ($candidates | ForEach-Object { $_.Blurb.Length } | Measure-Object -Maximum).Maximum
    for ($i = 0; $i -lt $candidates.Count; $i++) {
        $target = $candidates[$i]
        $label = if ($target.Name) { $target.Name } else { $target.Key }
        Write-Host ('  {0}) {1,-16} {2}  ' -f ($i + 1), $label, $target.Blurb.PadRight($width)) -NoNewline
        Write-Host "[$(Get-Status $target)]" -ForegroundColor DarkGray
    }
    Write-Host ''
    Write-Host '  A) all of them        Q) quit'
    Write-Host ''

    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        $answer = Read-Host "Choose, e.g. 1,3 [A]"
        # No console to read from (a scheduler, piped input, CI). Take everything, and record it:
        # looping would re-prompt a prompt that can never be answered, forever.
        if ($null -eq $answer) {
            $script:noConsole = $true
            $script:choseAll = $true
            return @($candidates)
        }
        $answer = $answer.Trim()
        if (-not $answer -or $answer -in @('a', 'A', 'all')) {
            $script:choseAll = $true
            return @($candidates)
        }
        if ($answer -in @('q', 'Q', 'quit', 'exit')) { return $null }
        $script:choseAll = $false

        $chosen = @()
        $bad = $false
        foreach ($part in ($answer -split '[,;\s]+' | Where-Object { $_ })) {
            $match = $null
            if ($part -match '^\d+$') {
                $index = [int]$part - 1
                if ($index -ge 0 -and $index -lt $candidates.Count) { $match = $candidates[$index] }
            } else {
                $match = $candidates | Where-Object { $_.Key -eq $part } | Select-Object -First 1
            }
            if (-not $match) { Write-Warn "Not one of the options: $part"; $bad = $true; break }
            $chosen += $match
        }
        if (-not $bad -and $chosen.Count) { return Select-UniqueTargets $chosen }
    }
    Fail 'No valid choice made.'
}

# --- Doing it ---------------------------------------------------------------
function Invoke-Remove($selected) {
    foreach ($target in @($selected | Where-Object { $_.Kind -eq 'Mod' })) {
        $pluginDir = Get-PluginDir $target.Key
        # Only this mod's DLL: anything else the user put in the folder stays.
        $installed = Join-Path $pluginDir "$($target.Key).dll"
        Remove-RenamedMod $target.Key
        if (Test-Path -LiteralPath $installed) {
            Remove-Item -LiteralPath $installed -Force
            foreach ($file in $target.Files) {
                $extra = Join-Path $pluginDir $file
                if (Test-Path -LiteralPath $extra) { Remove-Item -LiteralPath $extra -Force }
            }
            if ($target.Patcher) {
                $patcher = Join-Path $GameDir "BepInEx\patchers\$($target.Patcher)"
                if (Test-Path -LiteralPath $patcher) { Remove-Item -LiteralPath $patcher -Force }
            }
            Write-Note "$($target.Key) removed."
            # Tidy up the folder the installer made, but never one with anything else in it.
            if ((Test-Path -LiteralPath $pluginDir) -and -not (Get-ChildItem -LiteralPath $pluginDir -Force)) {
                Remove-Item -LiteralPath $pluginDir -Force
            }
        } else {
            Write-Note "$($target.Key) is not installed."
        }
    }

    if ($selected | Where-Object { $_.Kind -eq 'Levels' }) { Remove-CustomLevels }
    if ($selected | Where-Object { $_.Kind -eq 'Pack' }) { Remove-DiyPack }

    # Taken out on purpose, so updates leave them out.
    Set-ModsRemoved @($selected | Where-Object { $_.Kind -in 'Mod', 'Levels' } | ForEach-Object Key) $true

    if (-not ($selected | Where-Object { $_.Kind -eq 'Loader' })) { return }

    # Removing the loader stops every BepInEx mod in this game.
    $others = @()
    $packEntries = @(Get-PackInstalledEntries)
    if (Test-Path -LiteralPath $pluginRoot) {
        $keys = @($Targets | ForEach-Object Key) + $packEntries
        $others = @(Get-ChildItem -LiteralPath $pluginRoot -Force |
            Where-Object { $_.Name -notin $keys } | ForEach-Object Name)
    }
    Write-Host ''
    Write-Warn 'Removing BepInEx disables every mod in this game, including ones installed by hand.'
    if ($packEntries.Count) { Write-Warn "The third-party mods ($($packEntries.Count) entries) would stop loading." }
    if ($others.Count) { Write-Warn "These would stop loading: $($others -join ', ')" }
    if ($PurgeBepInEx) {
        Write-Warn 'With -PurgeBepInEx, their files and all saved settings will be DELETED as well.'
    } else {
        Write-Note 'Their files and your settings are kept, so reinstalling BepInEx brings them back.'
    }

    $go = $Yes
    if (-not $go) {
        $answer = Read-Host 'Remove BepInEx? [y/N]'
        $go = ("$answer".Trim() -in @('y', 'Y', 'yes'))
    }
    if (-not $go) { Write-Note 'Left BepInEx in place.'; return }

    foreach ($relative in $LoaderFiles) {
        $path = Join-Path $GameDir $relative
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
    }
    # BepInEx ships a changelog.txt into the game folder; only remove that one.
    $changelog = Join-Path $GameDir 'changelog.txt'
    if (Test-Path -LiteralPath $changelog) {
        $head = (Get-Content -LiteralPath $changelog -TotalCount 5 -ErrorAction SilentlyContinue) -join "`n"
        if ($head -match 'commits since v|BepInEx') { Remove-Item -LiteralPath $changelog -Force }
        else { Write-Note "Left changelog.txt alone; it does not look like BepInEx's." }
    }
    # core and cache are BepInEx's own and are rebuilt on install; the rest is user data.
    foreach ($relative in 'BepInEx\core', 'BepInEx\cache') {
        $path = Join-Path $GameDir $relative
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }
    if ($PurgeBepInEx) {
        foreach ($relative in 'BepInEx\plugins', 'BepInEx\config', 'BepInEx\patchers') {
            $path = Join-Path $GameDir $relative
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
        }
    }
    $bepDir = Join-Path $GameDir 'BepInEx'
    if ((Test-Path -LiteralPath $bepDir) -and -not (Get-ChildItem -LiteralPath $bepDir -Force)) {
        Remove-Item -LiteralPath $bepDir -Force
    }
    Write-Note 'BepInEx removed.'
    if (-not $PurgeBepInEx -and (Test-Path -LiteralPath $bepDir)) {
        Write-Note "Kept your plugins and settings in $bepDir (use -PurgeBepInEx to delete them too)."
    }
}

function Install-BepInEx {
    $zip = Find-BepInExZip
    $downloaded = $false
    $wanted = $null

    if ($BepInExVersion) {
        # An explicit version wins over a bundled zip of a different one.
        $expected = Get-BepInExZipName $BepInExVersion
        if (-not $zip -or (Split-Path -Leaf $zip) -ne $expected) {
            $zip = $null
            $wanted = [pscustomobject]@{ Version = $BepInExVersion
                Url = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/$expected" }
        }
    } elseif ($zip) {
        Write-Note "Using the BepInEx zip next to the installer: $(Split-Path -Leaf $zip)"
    } else {
        $wanted = Get-LatestOnce
        if (-not $wanted) {
            $wanted = [pscustomobject]@{ Version = $BepInExFallback
                Url = "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExFallback/$(Get-BepInExZipName $BepInExFallback)" }
            Write-Warn "Falling back to the pinned BepInEx $BepInExFallback."
        }
    }

    $upToDate = $false
    if ($script:loaderInstalled -and $wanted -and $script:loaderVersion -and $script:loaderVersion -ne 'unknown') {
        try { $upToDate = ([version]$script:loaderVersion -ge [version]$wanted.Version) } catch {}
    }

    if ($script:loaderInstalled -and $upToDate -and -not $BepInExVersion) {
        Write-Step "BepInEx $script:loaderVersion is already current."
        return
    }

    if ($script:loaderInstalled) {
        Write-Step "Updating BepInEx $script:loaderVersion -> $(if ($wanted) { $wanted.Version } else { 'bundled zip' })..."
    } else {
        Write-Step "Installing BepInEx $(if ($wanted) { $wanted.Version } else { 'from the bundled zip' })..."
    }

    if (-not $zip) {
        $zip = Join-Path ([IO.Path]::GetTempPath()) (Split-Path -Leaf ([Uri]$wanted.Url).AbsolutePath)
        Write-Note "Downloading $($wanted.Url)"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'   # the progress bar makes 5.1's download crawl
        try {
            Invoke-WebRequest -Uri $wanted.Url -OutFile $zip -UseBasicParsing
        } catch {
            Fail "Download failed: $($_.Exception.Message)"
        }
        $downloaded = $true
    }

    # The 5.x zip holds only the loader and BepInEx\core, so this never touches plugins or configs.
    Expand-Archive -LiteralPath $zip -DestinationPath $GameDir -Force
    if ($downloaded) { Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue }
    Unblock-Copied (Join-Path $GameDir 'BepInEx\core')
    foreach ($loaderFile in $LoaderFiles) {
        $path = Join-Path $GameDir $loaderFile
        if (Test-Path -LiteralPath $path) { Unblock-Copied $path }
    }
    if ($mac) {
        # BepInEx's start script has to be told the game, and without steam_appid.txt Steam would start the game over, without the mods.
        $start = Join-Path $GameDir 'run_bepinex.sh'
        [IO.File]::WriteAllText($start, ([IO.File]::ReadAllText($start) -replace '(?m)^executable_name=.*$', 'executable_name="Overcooked2.app"'))
        & chmod +x $start
        [IO.File]::WriteAllText((Join-Path $GameDir 'steam_appid.txt'), $AppId)
    }

    Update-LoaderState
    Write-Note "BepInEx is now $script:loaderVersion."
}

<#
    A preloader patcher goes in BepInEx\patchers. Mod Updater's is loaded while it updates the mods at
    launch, so it cannot be overwritten then: an unchanged one is left alone, and a changed one is
    renamed out of the way (Windows allows that for a loaded file) and deleted at a later install.
    Missing from the release, or still in the way: the old one keeps working, so it only warns.
#>
function Install-Patcher($name) {
    $dir = Join-Path $GameDir 'BepInEx\patchers'
    $dest = Join-Path $dir $name
    Get-ChildItem -LiteralPath $dir -Filter "$name.*.old" -ErrorAction SilentlyContinue |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue }
    $source = Find-Payload $name
    if (-not $source) { Write-Warn "$name is not in the release; kept the one installed (if any)."; return }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    if ((Test-Path -LiteralPath $dest) -and
        (Get-FileHash -LiteralPath $dest).Hash -eq (Get-FileHash -LiteralPath $source).Hash) { return }
    try {
        # A Mac lets a loaded file be overwritten, which can crash the game reading it; deleted first, the game keeps the old one.
        if ($mac -and (Test-Path -LiteralPath $dest)) { Remove-Item -LiteralPath $dest -Force }
        Copy-Item -LiteralPath $source -Destination $dest -Force
    } catch {
        try {
            Move-Item -LiteralPath $dest -Destination "$dest.$PID.old" -Force
            Copy-Item -LiteralPath $source -Destination $dest -Force
        } catch {
            Write-Warn "Could not replace $name ($($_.Exception.Message)); the old one stays until the next update."
            return
        }
    }
    Unblock-Copied $dest
}

function Invoke-Install($selected) {
    $payloads = @()
    foreach ($target in @($selected | Where-Object { $_.Kind -eq 'Mod' })) {
        $dll = Find-Payload "$($target.Key).dll"
        $files = @($target.Files | ForEach-Object { Find-Payload $_ } | Where-Object { $_ })
        if ($dll -and $files.Count -lt @($target.Files).Count) {
            Write-Warn "$($target.Key) needs $($target.Files -join ', ') next to its DLL, and some are missing; skipping it."
        } elseif ($dll) {
            $payloads += [pscustomobject]@{ Target = $target; Dll = $dll; Files = $files }
        } else {
            Write-Warn "$($target.Key).dll is not in the release (or in ..\dist, where build.cmd stages it with OC2_BUILD_OUT set to that folder); skipping it."
        }
    }
    $loaderSelected = [bool]($selected | Where-Object { $_.Kind -eq 'Loader' })
    $packSelected   = [bool]($selected | Where-Object { $_.Kind -eq 'Pack' })
    $levelsTarget   = $selected | Where-Object { $_.Kind -eq 'Levels' } | Select-Object -First 1

    if (-not $payloads.Count -and -not $loaderSelected -and -not $packSelected -and -not $levelsTarget) {
        Write-Warn "No mod DLLs found: the release could not be downloaded."
        return $false
    }

    # Nothing loads without the loader, so bring BepInEx along rather than appearing to succeed.
    if (($payloads.Count -or $packSelected -or $levelsTarget) -and -not $script:loaderInstalled -and -not $loaderSelected) {
        Write-Note 'BepInEx is not installed yet; adding it, because nothing loads without it.'
        $loaderSelected = $true
    }

    if ($loaderSelected) { Install-BepInEx }

    $packInstalled = $false
    if ($packSelected) {
        Write-Step 'Installing third-party mods...'
        $packInstalled = Install-ThirdParty
    }

    # Copying the pack in replaces its whole folder, our level sets included: put them back.
    if ($packInstalled -and -not $levelsTarget -and @(Get-InstalledLevelSets).Count) {
        $levelsTarget = $Targets | Where-Object { $_.Kind -eq 'Levels' } | Select-Object -First 1
    }
    $levelsInstalled = $false
    if ($levelsTarget) {
        if (Test-Requirement $levelsTarget) {
            Write-Step 'Installing CustomLevels...'
            $levelsInstalled = Install-CustomLevels
        } else {
            Write-Warn "Skipped CustomLevels: it needs $($levelsTarget.Requires), which is not installed."
        }
    }

    # A companion cannot load without the third-party plugin it extends. Checked after the pack
    # install, since both may have been chosen in the same round.
    $payloads = @($payloads | Where-Object {
        if (Test-Requirement $_.Target) { return $true }
        Write-Warn "Skipped $($_.Target.Key): it needs $($_.Target.Requires), which is not installed."
        return $false
    })

    foreach ($payload in $payloads) {
        $target    = $payload.Target
        $pluginDir = Get-PluginDir $target.Key
        Write-Step "Installing $($target.Key)..."
        New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
        $destination = Join-Path $pluginDir "$($target.Key).dll"
        Copy-Item -LiteralPath $payload.Dll -Destination $destination -Force
        Unblock-Copied $destination
        foreach ($file in $payload.Files) {
            Copy-Item -LiteralPath $file -Destination $pluginDir -Force
            Unblock-Copied (Join-Path $pluginDir (Split-Path -Leaf $file))
        }
        Remove-RenamedMod $target.Key
        if ($target.Patcher) { Install-Patcher $target.Patcher }

        # The mod's GUID changed when it moved into this repo. BepInEx names the config after the
        # GUID, so carry the old file over rather than leaving the user's key binding behind.
        if ($target.LegacyId) {
            $legacy  = Join-Path $configDir "$($target.LegacyId).cfg"
            $current = Join-Path $configDir "$($target.Id).cfg"
            if ((Test-Path -LiteralPath $legacy) -and -not (Test-Path -LiteralPath $current)) {
                Move-Item -LiteralPath $legacy -Destination $current
                Write-Note "Kept your existing settings (was $($target.LegacyId).cfg)."
            }
        }
    }

    if ($payloads.Count) { Remove-RetiredMods }

    $installedNames = @($payloads | ForEach-Object { $_.Target.Key })
    if ($packInstalled) { $installedNames += 'Third-party mods' }
    if ($levelsInstalled) { $installedNames += 'CustomLevels' }
    Set-ModsRemoved $installedNames $false

    $versionFile = Join-Path $here 'version.txt'
    if (-not (Test-Path -LiteralPath $versionFile) -and $script:releaseDir) { $versionFile = Join-Path $script:releaseDir 'version.txt' }
    if (($payloads.Count -or $levelsInstalled) -and (Test-Path -LiteralPath $versionFile)) {
        $packageVersion = (Get-Content -LiteralPath $versionFile -TotalCount 1).Trim()
        New-Item -ItemType Directory -Force -Path $configDir | Out-Null
        Set-Content -LiteralPath (Join-Path $configDir $PackageVersionName) -Value $packageVersion -Encoding ASCII
        Write-Note "Mods from release $packageVersion."
    }

    Write-Host ''
    if ($installedNames.Count) {
        Write-Host "Installed: $($installedNames -join ', ')." -ForegroundColor Green
    } else {
        Write-Host "BepInEx $script:loaderVersion is in place. Nothing else was installed." -ForegroundColor Green
    }
    if ($packInstalled) {
        Write-Note 'Third-party mods : everyone in the match needs the same ones.'
    }
    if ($installedNames -contains 'CustomLevels') {
        Write-Note 'CustomLevels : More Levels -> Orbit Galley, Markets of Vietnam, Kingdom of the Deep. Everyone in the match needs the same levels.'
    }
    if ($installedNames -contains 'LevelBrowser') {
        Write-Note 'LevelBrowser : More Levels -> a set shows its levels as pictures. Choi ngau nhien = random levels:'
        Write-Note '               F8 = skip round, Continue = next random level, Restart = same level,'
        Write-Note '               F7 = main menu from the results. Host only.'
    }
    if ($installedNames -contains 'GraphicsPlus') {
        Write-Note 'GraphicsPlus : Settings > Game Settings > Advanced Graphics, or Pause > Graphics in a level.'
    }
    if ($installedNames -contains 'ModUpdater' -and -not $Update) {
        Write-Note 'ModUpdater : new releases install by themselves while the game starts.'
        Write-Note '             Install or remove mods from its page in MOD Settings.'
    }
    if ($mac -and -not $Update) {
        Write-Host ''
        Write-Warn "On a Mac, Steam's Play button starts the game without the mods. To play with them, open Steam and run in Terminal:"
        Write-Note "`"$GameDir/run_bepinex.sh`""
        Write-Note "or put this in Steam > Overcooked! 2 > Properties > Launch Options, and Play has them too:"
        Write-Note "`"$GameDir/run_bepinex.sh`" %command%"
    }
    return $true
}

# --- The menu, round after round --------------------------------------------
$legacyList = Join-Path $configDir $LegacyRemovedList
if (Test-Path -LiteralPath $legacyList) { Remove-Item -LiteralPath $legacyList -Force -ErrorAction SilentlyContinue }
# Flags mean "do this one thing": looping on them would never end.
$oneShot = [bool]($All -or $Only -or $Yes -or $Update)
if ($Update -and $Uninstall) { Fail '-Update and -Uninstall cannot be used together.' }
if ($Add -and -not $Update) { Fail '-Add only goes with -Update.' }
# Through powershell -File a list arrives as one "A,B" string.
$Add = @($Add | ForEach-Object { "$_" -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$didWork = $false
$script:noConsole = $false
$script:choseAll  = $false

# Interactive: when no mode flag was passed, ask install or uninstall first.
if (-not $oneShot -and -not $Uninstall) {
    Write-Host ''
    Write-Host 'What would you like to do?' -ForegroundColor Cyan
    Write-Host '  I) Install or upgrade mods'
    Write-Host '  U) Uninstall mods'
    Write-Host ''
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        $modeAnswer = Read-Host 'Choose [I]'
        if ($null -eq $modeAnswer) { $script:noConsole = $true; break }
        $modeAnswer = "$modeAnswer".Trim()
        if (-not $modeAnswer -or $modeAnswer -in @('i', 'I')) { break }
        if ($modeAnswer -in @('u', 'U')) { $Uninstall = $true; break }
        Write-Warn "Enter I to install or U to uninstall."
    }
}

$verb = if ($Uninstall) { 'remove' } else { 'install' }

# The release download is temporary: gone when the installer closes, however it closes.
try {
    while ($true) {
        Update-LoaderState

        if ($Uninstall) {
            # Nothing to offer for something that is not there.
            # $target, not $_: switch rebinds $_ to its own input (the Kind string), so passing $_
            # into Get-InstalledDll here would hand it "Mod" instead of the target object.
            $candidates = @($Targets | Where-Object {
                $target = $_
                switch ($target.Kind) {
                    'Loader' { $script:loaderInstalled }
                    'Pack'   { @(Get-PackInstalledEntries).Count -gt 0 }
                    'Levels' { @(Get-InstalledLevelSets).Count -gt 0 }
                    default  { $null -ne (Get-InstalledDll $target) }
                }
            })
            if (-not $candidates.Count) {
                Write-Host ''
                Write-Step $(if ($didWork) { 'Everything is removed; nothing left to do.' }
                             else { 'Nothing is installed; nothing to remove.' })
                break
            }
        } else {
            $candidates = @($Targets)
        }

        # choseAll distinguishes "everything" from a deliberate pick, so optional extras that need a
        # separate download can be skipped quietly instead of interrogating someone who pressed Enter.
        if ($Update) {
            # Every mod of the release, new ones included, except the ones the player took out (the
            # removed list); those only come back when named with -Add (Install on Mod Updater's page).
            # Mods already installed are always upgraded, and Mod Updater, which installs the update.
            # Requirements (LevelBrowser needs OC2DIYLevel) are checked by Invoke-Install, which skips
            # a mod whose requirement is missing.
            $removedMods = @(Get-RemovedMods)
            $selected = @($Targets | Where-Object {
                $wanted = $Add -contains $_.Key -or $removedMods -notcontains $_.Key
                ($_.Kind -eq 'Mod' -and ($_.Key -eq 'ModUpdater' -or (Get-InstalledDll $_) -or $wanted)) -or
                ($_.Kind -eq 'Levels' -and (@(Get-InstalledLevelSets).Count -or $wanted))
            })
            $unknown = @($Add | Where-Object { $_ -and -not ($Targets | Where-Object Key -eq $_) })
            if ($unknown.Count) { Write-Warn "Not mods of this release, skipped: $($unknown -join ', ')." }
            $script:choseAll = $false
        }
        elseif ($All)  { $selected = @($candidates); $script:choseAll = $true }
        elseif ($Only) { $selected = Resolve-Named $Only $candidates; $script:choseAll = $false }
        elseif ($Yes)  { $selected = @($candidates); $script:choseAll = $true }
        else           { $selected = Select-Interactive $candidates $verb }

        # Q at the menu.
        if ($null -eq $selected) {
            Write-Host ''
            Write-Host $(if ($didWork) { 'Done. Closing.' } else { 'Nothing to do. Closing.' })
            break
        }

        Write-Host ''
        Write-Step "$(if ($Uninstall) { 'Removing' } else { 'Installing' }): $(($selected | ForEach-Object Key) -join ', ')"

        # Both re-checked every round: the game may have been started, or a folder locked, since the
        # last one. Interactively these loop back to the menu; with nobody to re-prompt they fail.
        if (-not (Test-GameClosed)) {
            if ($oneShot -or $script:noConsole) { exit 1 }
        } elseif (-not (Test-CanModifyGame)) {
            if ($oneShot -or $script:noConsole) { exit 1 }
        } else {
            if ($Uninstall) { Invoke-Remove $selected; $didWork = $true }
            elseif (Invoke-Install $selected) { $didWork = $true }
        }

        if ($oneShot -or $script:noConsole) { break }

        Write-Host ''
        Write-Host ('  ' + ('-' * 66)) -ForegroundColor DarkGray
    }
} finally {
    Remove-ReleaseDownload
}
