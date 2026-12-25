<#
.SYNOPSIS
    Builds every Overcooked! 2 mod, compares the DLLs with the newest GitHub release and, if any are
    new, publishes a new release. Nothing is committed; the DLLs only exist temporarily.

.DESCRIPTION
    Run it with no arguments for the menu, or with options for a one-shot run.

    1. Checks the mod sources are committed and pushed (so the tag matches what was built) and that
       the saved GitHub login works. Takes the changes of all but the last 5 releases out of Mod
       Updater's what's new (ModUpdater\News.cs) and commits that.
    2. Builds every <Mod>\build.cmd into a temporary folder (OC2_BUILD_OUT).
    3. Downloads the newest release and compares each DLL with it (ignoring compile timestamps and
       GUIDs). All the same = nothing is released.
    4. Otherwise: asks to confirm, zips Install.cmd + files\ (DLLs, installer, READMEs), creates the tag
       Overcooked2-v<Version> and a GitHub release (notes = README.md) and uploads the zip, plus
       Overcooked2-Installer-v<Version>.zip (just the installer, which downloads the first zip).
    5. Deletes the temporary DLLs.

    The version is the newest Overcooked2-v* tag with its patch number + 1, unless you give one.
    Uses the GitHub login saved in Git Credential Manager.

.PARAMETER Version
    Release as this version (1.2.3), e.g. for a minor or major bump.
.PARAMETER DryRun
    Build and compare, report what would be released, publish nothing.
.PARAMETER Status
    Only show the newest release, the next version and the state of the repo.
.PARAMETER Commit
    Only commit (and optionally push) the uncommitted changes in this folder.
.PARAMETER Yes
    Don't ask before publishing.

.EXAMPLE
    release.cmd                  menu
.EXAMPLE
    release.cmd -DryRun          build and report whether and as what it would release
.EXAMPLE
    release.cmd 5.5.0 -Yes       release as 5.5.0 without asking
#>
param(
    [Parameter(Position = 0)] [string] $Version,
    [switch] $DryRun,
    [switch] $Status,
    [switch] $Commit,
    [switch] $Yes
)

$ErrorActionPreference = 'Stop'
$gameDir = $PSScriptRoot                    # this script lives in the game's folder
$repo    = Split-Path $gameDir -Parent
$Game    = Split-Path $gameDir -Leaf
$dist    = Join-Path ([IO.Path]::GetTempPath()) "oc2-release-dist-$PID"   # temporary; each build.cmd copies its files here
$compareDir = Join-Path ([IO.Path]::GetTempPath()) "oc2-release-compare-$PID"

# --- Looks -----------------------------------------------------------------------------------
function Line($ch = '-') { Write-Host ($ch * 64) -ForegroundColor DarkGray }
function Banner {
    Write-Host ''
    Line '='
    Write-Host '  OVERCOOKED! 2 MODS  -  RELEASE' -ForegroundColor White
    Line '='
}
function Step($n, $total, $msg) { Write-Host ''; Write-Host "[$n/$total] $msg" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "  [ OK ] $msg" -ForegroundColor Green }
function Note($msg) { Write-Host "         $msg" -ForegroundColor Gray }
function Warn($msg) { Write-Host "  [ !! ] $msg" -ForegroundColor Yellow }
function Bad($msg)  { Write-Host "  [FAIL] $msg" -ForegroundColor Red }
function Row($label, $value, $color = 'White') {
    Write-Host ('  {0,-22}' -f $label) -NoNewline -ForegroundColor Gray
    Write-Host $value -ForegroundColor $color
}
function Invoke-Git { $out = & git.exe -C $repo @args; if ($LASTEXITCODE -ne 0) { throw "git $args failed" }; $out }
function Ask-YesNo($question) {
    Write-Host ''
    Write-Host "  $question [y/N] " -NoNewline -ForegroundColor White
    $a = Read-Host
    $a -match '^\s*y'
}

# --- Repo and GitHub -------------------------------------------------------------------------
function Get-Mods { @(Get-ChildItem -LiteralPath $gameDir -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'build.cmd') }) }

function Get-NewestTag {
    Invoke-Git tag --list "$Game-v*" |
        Where-Object { $_ -match "^$Game-v\d+\.\d+\.\d+$" } |
        Sort-Object { [version]($_ -replace "^$Game-v", '') } -Descending | Select-Object -First 1
}

function Get-NextVersion($newest) {
    if (-not $newest) { return '1.0.0' }
    $v = [version]($newest -replace "^$Game-v", '')
    "$($v.Major).$($v.Minor).$($v.Build + 1)"
}

function Get-RepoState {
    Invoke-Git fetch --quiet --tags origin
    [pscustomobject]@{
        Branch = Invoke-Git rev-parse --abbrev-ref HEAD
        Dirty  = @(Invoke-Git status --porcelain -- $Game)
        Behind = [int](Invoke-Git rev-list --count 'HEAD..@{u}')
        Ahead  = [int](Invoke-Git rev-list --count '@{u}..HEAD')
    }
}

function Get-GitHub {
    $remote = Invoke-Git remote get-url origin
    if ($remote -notmatch 'github\.com[:/]([^/]+)/([^/]+?)(\.git)?$') { throw "origin is not a GitHub repo: $remote" }
    $slug = "$($matches[1])/$($matches[2])"
    # Ask Git Credential Manager for the saved login. Fed through files: piping text into
    # git from some PowerShell hosts arrives without the protocol line.
    $env:GCM_INTERACTIVE = 'never'
    $credIn = [IO.Path]::GetTempFileName(); $credOut = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($credIn, "protocol=https`nhost=github.com`n`n")
        Start-Process git.exe -ArgumentList 'credential', 'fill' -RedirectStandardInput $credIn `
            -RedirectStandardOutput $credOut -NoNewWindow -Wait
        $token = (Get-Content $credOut | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
    } finally {
        Remove-Item $credIn, $credOut -Force -ErrorAction SilentlyContinue
    }
    if (-not $token) { throw 'No GitHub login in Git Credential Manager (push to github.com once to store one).' }
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    [pscustomobject]@{
        Slug  = $slug
        Token = $token
        Api   = @{ Headers = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json' } }
    }
}

# --- Comparing DLLs --------------------------------------------------------------------------
function Get-NormalizedDll([byte[]] $b) {
    # Every compile stamps the PE header time, the module's MVID GUID and a random GUID into a
    # helper class name, so byte-for-byte comparison always differs. Zero those, then compare.
    $b = $b.Clone()
    $pe = [BitConverter]::ToInt32($b, 0x3C)
    for ($i = 0; $i -lt 4; $i++) { $b[$pe + 8 + $i] = 0 }                        # TimeDateStamp
    $nSec = [BitConverter]::ToUInt16($b, $pe + 6); $optSize = [BitConverter]::ToUInt16($b, $pe + 20)
    $opt = $pe + 24
    $dirOff = if ([BitConverter]::ToUInt16($b, $opt) -eq 0x20B) { 112 } else { 96 }
    $cliRva = [BitConverter]::ToUInt32($b, $opt + $dirOff + 14 * 8)
    $sec = $opt + $optSize
    $toFile = {
        param($rva)
        for ($s = 0; $s -lt $nSec; $s++) {
            $o = $sec + 40 * $s
            $va = [BitConverter]::ToUInt32($b, $o + 12); $raw = [BitConverter]::ToUInt32($b, $o + 20)
            $size = [Math]::Max([BitConverter]::ToUInt32($b, $o + 8), [BitConverter]::ToUInt32($b, $o + 16))
            if ($rva -ge $va -and $rva -lt $va + $size) { return [int]($rva - $va + $raw) }
        }
        -1
    }
    $cli = & $toFile $cliRva
    if ($cli -ge 0) {
        $md = & $toFile ([BitConverter]::ToUInt32($b, $cli + 8))
        $verLen = [BitConverter]::ToInt32($b, $md + 12)
        $p = $md + 16 + $verLen + 2
        $streams = [BitConverter]::ToUInt16($b, $p); $p += 2
        for ($s = 0; $s -lt $streams; $s++) {
            $off = [BitConverter]::ToUInt32($b, $p); $p += 8
            $name = ''
            while ($b[$p] -ne 0) { $name += [char]$b[$p]; $p++ }
            $p = ($p + 4) -band -bnot 3
            if ($name -eq '#GUID') { for ($i = 0; $i -lt 16; $i++) { $b[$md + $off + $i] = 0 } }   # Module MVID
        }
    }
    # Old csc names its helper class <PrivateImplementationDetails>{random GUID}.
    $pat = [Text.Encoding]::ASCII.GetBytes('<PrivateImplementationDetails>{')
    for ($i = 0; $i -le $b.Length - $pat.Length - 37; $i++) {
        if ($b[$i] -ne 0x3C) { continue }
        $k = 0; while ($k -lt $pat.Length -and $b[$i + $k] -eq $pat[$k]) { $k++ }
        if ($k -eq $pat.Length) { for ($j = 0; $j -lt 36; $j++) { $b[$i + $k + $j] = 0 } }
    }
    , $b
}
function Test-SameBytes($x, $y) {
    if ($x.Length -ne $y.Length) { return $false }
    [System.Linq.Enumerable]::SequenceEqual([byte[]]$x, [byte[]]$y)
}

# --- Committing ------------------------------------------------------------------------------
# Commits everything changed in this game's folder (only this folder), then offers to push.
# Returns $true if the repo was changed.
function Invoke-CommitChanges([bool] $NoAsk) {
    $files = @(Invoke-Git status --porcelain -- $Game)
    if (-not $files) { Ok "Nothing to commit in $Game\."; return $false }
    Write-Host ''
    Write-Host "  $($files.Count) changed file(s) in $Game\:" -ForegroundColor White
    foreach ($f in ($files | Select-Object -First 25)) {
        $color = switch -Regex ($f.Substring(0, 2)) { '\?\?' { 'Green' } 'D' { 'Red' } default { 'Yellow' } }
        Write-Host "    $f" -ForegroundColor $color
    }
    if ($files.Count -gt 25) { Note "... and $($files.Count - 25) more" }
    Write-Host ''
    $default = "Overcooked! 2: update mods"
    Write-Host "  Commit message [$default]: " -NoNewline -ForegroundColor White
    $msg = (Read-Host).Trim()
    if (-not $msg) { $msg = $default }
    if (-not $NoAsk -and -not (Ask-YesNo "Commit these $($files.Count) file(s) as '$msg'?")) { Warn 'Not committed.'; return $false }
    Invoke-Git add -A -- $Game | Out-Null
    # Pathspec form commits only this folder, even if other files are staged.
    Invoke-Git commit -m $msg -- $Game | Out-Null
    Ok "Committed $((Invoke-Git rev-parse --short HEAD))"
    Push-IfAhead $NoAsk
    return $true
}

function Push-IfAhead([bool] $NoAsk) {
    $ahead = [int](Invoke-Git rev-list --count '@{u}..HEAD')
    if ($ahead -eq 0) { return }
    if ($NoAsk -or (Ask-YesNo "Push $ahead commit(s) to origin/$(Invoke-Git rev-parse --abbrev-ref HEAD)?")) {
        # git push writes its normal progress to stderr; under 'Stop', Windows PowerShell turns that
        # into an error even when the push worked, so judge it by the exit code instead.
        $branch = Invoke-Git rev-parse --abbrev-ref HEAD
        $eap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
        try { $msg = & git.exe -C $repo push origin $branch 2>&1 | Out-String } finally { $ErrorActionPreference = $eap }
        if ($LASTEXITCODE -ne 0) { throw "git push failed: $($msg.Trim())" }
        Ok 'Pushed'
    } else { Warn "$ahead commit(s) not pushed yet." }
}

# --- Per-mod versions ------------------------------------------------------------------------
# A mod's version lives in its Plugin.cs (AssemblyVersion, BepInPlugin, Version const) and, for
# the dotnet-built ones, its .csproj. Raises the patch number everywhere; returns the changed
# files (repo-relative) and the new version.
function Step-ModVersion([string] $ModName, [version] $Current) {
    $cur = "$($Current.Major).$($Current.Minor).$($Current.Build)"
    $new = "$($Current.Major).$($Current.Minor).$($Current.Build + 1)"
    $files = @()
    foreach ($name in 'Plugin.cs', "$ModName.csproj") {
        $path = Join-Path (Join-Path $gameDir $ModName) $name
        if (-not (Test-Path -LiteralPath $path)) { continue }
        $enc = New-Object Text.UTF8Encoding($false)
        $text = [IO.File]::ReadAllText($path); $hit = $false
        $out = ($text -split "(?<=\n)" | ForEach-Object {
            if ($_ -match 'Assembly(File)?Version|BepInPlugin\(|const string Version|<Version>') {
                $r = $_ -replace "(?<![\d.])$([regex]::Escape($cur))(?=(\.0)?(?![\d.]))", $new
                if ($r -ne $_) { $hit = $true }
                $r
            } else { $_ }
        }) -join ''
        if ($hit) { [IO.File]::WriteAllText($path, $out, $enc); $files += "$Game/$ModName/$name" }
    }
    [pscustomobject]@{ Version = $new; Files = $files }
}

# Mod Updater's "what's new" (News.cs) keeps the changes of the newest $Keep releases. Takes older rows
# out, with their pictures and their Chinese (lang.tsv). Returns the versions dropped and the changed
# files (repo-relative); with $Dry nothing is written.
function Remove-OldNews([string] $ModDir, [int] $Keep, [bool] $Dry) {
    $enc  = New-Object Text.UTF8Encoding($false)
    $file = Join-Path $ModDir 'News.cs'
    $text = [IO.File]::ReadAllText($file)
    # A row runs up to the next one, or to the end of the list.
    $rows = [regex]::Matches($text, '(?ms)^[ \t]*new Change\("(\d+\.\d+\.\d+)", "[^"]*", (?:null|"([^"]+)"),.*?(?=^[ \t]*(?:new Change\(|\};))')
    $versions = @($rows | ForEach-Object { [version]$_.Groups[1].Value } | Sort-Object -Descending -Unique)
    $drop = @($versions | Select-Object -Skip $Keep)
    $files = @()
    if ($drop -and -not $Dry) {
        $old = @($rows | Where-Object { $drop -contains [version]$_.Groups[1].Value })
        foreach ($row in ($old | Sort-Object Index -Descending)) { $text = $text.Remove($row.Index, $row.Length) }
        [IO.File]::WriteAllText($file, $text, $enc); $files += "$Game/ModUpdater/News.cs"
        foreach ($name in @($old | ForEach-Object { $_.Groups[2].Value } | Where-Object { $_ } | Select-Object -Unique)) {
            $picture = Join-Path $ModDir "News\$name.jpg"
            if ($text.Contains("`"$name`"") -or -not (Test-Path -LiteralPath $picture)) { continue }   # a newer row shows it too
            Remove-Item -LiteralPath $picture -Force; $files += "$Game/ModUpdater/News/$name.jpg"
        }
        # lang.tsv has the English as the code writes it, escapes included.
        $english = @($old | ForEach-Object { [regex]::Match($_.Value, 'Lang\.T\(\s*"((?:[^"\\]|\\.)*)"').Groups[1].Value } |
            Where-Object { $_ -and -not $text.Contains("`"$_`"") })
        $table = Join-Path $ModDir 'lang.tsv'
        $lines = [IO.File]::ReadAllText($table) -split '(?<=\n)'
        [IO.File]::WriteAllText($table, (@($lines | Where-Object { $english -cnotcontains ($_ -split "`t")[0] }) -join ''), $enc)
        $files += "$Game/ModUpdater/lang.tsv"
    }
    [pscustomobject]@{ Versions = $drop; Files = $files }
}

function Get-DllVersion([string] $path) {
    try { [version]([Diagnostics.FileVersionInfo]::GetVersionInfo($path).FileVersion) } catch { $null }
}

# --- The release run -------------------------------------------------------------------------
# Returns the exit code. $total is the number of steps shown as [n/total].
function Invoke-Release([string] $Ver, [bool] $Dry, [bool] $NoAsk) {
    $total = if ($Dry) { 4 } else { 6 }
    $mods = Get-Mods
    try {
        # 1 -------------------------------------------------------------------------------
        Step 1 $total 'Checking git and GitHub'
        $state = Get-RepoState
        if ($state.Dirty -and $script:canAsk) {
            Warn "$($state.Dirty.Count) uncommitted change(s) in $Game\. The release tag has to match the code that is built."
            if (Ask-YesNo 'Commit them now?') { [void](Invoke-CommitChanges $false); $state = Get-RepoState }
        }
        if ($state.Dirty) {
            $state.Dirty | Select-Object -First 10 | ForEach-Object { Note $_ }
            Bad "Uncommitted changes in $Game\. Commit them first (release.cmd -Commit) so the release tag matches the code that was built."
            return 1
        }
        Ok "Working tree clean on '$($state.Branch)'"
        if ($state.Behind -gt 0) { Bad "The branch is $($state.Behind) commit(s) behind origin; pull first."; return 1 }
        $gh = Get-GitHub; $api = $gh.Api
        Ok "GitHub login found for $($gh.Slug)"

        $newest = Get-NewestTag
        if (-not $Ver) { $Ver = Get-NextVersion $newest }
        $tag = "$Game-v$Ver"
        try {
            Invoke-RestMethod @api -Uri "https://api.github.com/repos/$($gh.Slug)/releases/tags/$tag" | Out-Null
            Bad "Release $tag already exists."
            return 1
        } catch [Net.WebException] {
            if ($_.Exception.Response.StatusCode -ne 404) { throw }
        }
        Row 'Newest release' $(if ($newest) { $newest } else { '(none yet)' })
        Row 'This release would be' $tag 'White'
        # Mod Updater shows players what an update changed, from the rows in News.cs.
        $news = @([regex]::Matches([IO.File]::ReadAllText((Join-Path $gameDir 'ModUpdater\News.cs')), 'new Change\("(\d+\.\d+\.\d+)"') |
            Where-Object { $v = [version]$_.Groups[1].Value; $v -le [version]$Ver -and (-not $newest -or $v -gt [version]($newest -replace "^$Game-v", '')) })
        if ($news) { Ok "$($news.Count) change(s) to show players after the update (ModUpdater\News.cs)" }
        else {
            Warn "ModUpdater\News.cs has nothing new for $Ver, so players won't see what this release changes."
            if (-not $NoAsk -and -not $Dry -and -not (Ask-YesNo 'Release without it?')) { return 1 }
        }
        $old = Remove-OldNews (Join-Path $gameDir 'ModUpdater') 5 $Dry
        if ($old.Versions -and $Dry) { Note "The changes of $($old.Versions -join ', ') would be taken out of News.cs (it keeps the last 5 releases)." }
        elseif ($old.Versions) {
            $changedNews = @($old.Files)
            Invoke-Git add -- @changedNews | Out-Null
            Invoke-Git commit -m "Overcooked! 2: ModUpdater keeps the changes of the last 5 releases, without $($old.Versions -join ', ')" -- @changedNews | Out-Null
            Ok "Took the changes of $($old.Versions -join ', ') out of News.cs (it keeps the last 5 releases); committed $(Invoke-Git rev-parse --short HEAD)"
        }

        $oldDir = Join-Path $compareDir 'old'
        $pass = 0
        while ($true) {
        $pass++
        if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
        # 2 -------------------------------------------------------------------------------
        Step 2 $total "Building $($mods.Count) mods (temporary, nothing is installed or committed)"
        $env:OC2_BUILD_OUT = $dist
        $failed = @(); $i = 0
        foreach ($mod in $mods) {
            $i++
            Write-Progress -Activity 'Building mods' -Status $mod.Name -PercentComplete (100 * ($i - 1) / $mods.Count)
            $sw = [Diagnostics.Stopwatch]::StartNew()
            $ErrorActionPreference = 'Continue'
            $log = & (Join-Path $mod.FullName 'build.cmd') 2>&1 | Out-String
            $ErrorActionPreference = 'Stop'
            $code = $LASTEXITCODE
            $sw.Stop()
            $secs = '{0:N1}s' -f $sw.Elapsed.TotalSeconds
            if ($code -eq 0) { Ok ('{0,-14} built in {1}' -f $mod.Name, $secs) }
            else {
                Bad ('{0,-14} FAILED' -f $mod.Name)
                $log.TrimEnd().Split("`n") | Select-Object -Last 15 | ForEach-Object { Note $_.TrimEnd() }
                $failed += $mod.Name
            }
        }
        Write-Progress -Activity 'Building mods' -Completed
        if ($failed) { Bad "Build failed: $($failed -join ', '). Nothing was released."; return 1 }
        # Our DIY level sets are committed already built (CustomLevels\build_level.py); the installer's
        # CustomLevels option copies them from levels\ in the zip. A set is a folder with an info_* bundle.
        $levelSets = @(Get-ChildItem -LiteralPath (Join-Path $gameDir 'CustomLevels') -Directory -ErrorAction SilentlyContinue |
            Where-Object { Get-ChildItem -LiteralPath $_.FullName -File -Filter 'info_*' })
        foreach ($set in $levelSets) {
            New-Item -ItemType Directory -Force -Path (Join-Path $dist 'levels') | Out-Null
            Copy-Item -LiteralPath $set.FullName -Destination (Join-Path $dist 'levels') -Recurse
            Ok ('{0,-14} level set copied' -f $set.Name)
        }
        # LastFrontier's scenes belong to that mod, so they get a folder of their own, the same as in the repo.
        $frontierLevels = Join-Path $dist 'LastFrontier\levels'
        New-Item -ItemType Directory -Force -Path $frontierLevels | Out-Null
        Copy-Item -LiteralPath (Join-Path $gameDir 'LastFrontier\levels\lastfrontier') -Destination $frontierLevels -Recurse
        Ok ('{0,-14} scenes copied' -f 'LastFrontier')
        $built = @(Get-ChildItem -LiteralPath $dist -Filter *.dll)
        $levelFiles = @(Get-ChildItem -LiteralPath (Join-Path $dist 'levels'), $frontierLevels -Recurse -File -ErrorAction SilentlyContinue)

        # 3 -------------------------------------------------------------------------------
        Step 3 $total $(if ($newest) { "Comparing $($built.Count) DLLs with $newest" } else { 'Comparing with the previous release' })
        $rows = @()
        if ($newest) {
            $rel = Invoke-RestMethod @api -Uri "https://api.github.com/repos/$($gh.Slug)/releases/tags/$newest"
            $asset = $rel.assets | Where-Object name -eq "$newest.zip" | Select-Object -First 1
            if (-not $asset) {
                Warn "$newest has no zip attached; treating every DLL as new."
                $rows = @($built | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Result = 'NEW' } })
                $rows += @($levelFiles | ForEach-Object { [pscustomobject]@{ Name = $_.FullName.Substring($dist.Length + 1); Result = 'NEW' } })
            } else {
                New-Item -ItemType Directory -Force -Path $compareDir, $oldDir | Out-Null
                $oldZip = Join-Path $compareDir 'old.zip'
                $h = @{ Authorization = "Bearer $($gh.Token)"; Accept = 'application/octet-stream' }
                $ProgressPreference = 'SilentlyContinue'
                Invoke-WebRequest -Headers $h -Uri $asset.url -OutFile $oldZip -UseBasicParsing
                Add-Type -AssemblyName System.IO.Compression.FileSystem
                $z = [IO.Compression.ZipFile]::OpenRead($oldZip)
                try {
                    foreach ($dll in $built) {
                        $entry = $z.Entries | Where-Object { $_.Name -eq $dll.Name } | Select-Object -First 1
                        if (-not $entry) { $rows += [pscustomobject]@{ Name = $dll.Name; Result = 'NEW' }; continue }
                        $ms = New-Object IO.MemoryStream
                        $s = $entry.Open(); $s.CopyTo($ms); $s.Dispose()
                        [IO.File]::WriteAllBytes((Join-Path $oldDir $dll.Name), $ms.ToArray())
                        $a = Get-NormalizedDll $ms.ToArray()
                        $b = Get-NormalizedDll ([IO.File]::ReadAllBytes($dll.FullName))
                        $rows += [pscustomobject]@{ Name = $dll.Name; Result = $(if (Test-SameBytes $a $b) { 'same' } else { 'CHANGED' }) }
                    }
                    foreach ($e in $z.Entries) {
                        if ($e.Name -like '*.dll' -and $e.FullName -notmatch '[\\/]levels[\\/]' -and -not ($built | Where-Object Name -eq $e.Name)) {   # a level set's own DLL is compared below
                            $rows += [pscustomobject]@{ Name = $e.Name; Result = 'REMOVED' }
                        }
                    }
                    # Level bundles are rebuilt byte for byte, so plain bytes compare them.
                    # Zip entries are "<tag or files>/[LastFrontier/]levels/<set>/<file>" with / or \ (Windows-built zips);
                    # match on the part after the first folder.
                    $oldLevels = @{}
                    foreach ($e in $z.Entries) {
                        $rel = ($e.FullName -replace '/', '\') -replace '^[^\\]+\\', ''
                        if ($rel -match '^(LastFrontier\\)?levels\\' -and $e.Name) { $oldLevels[$rel] = $e }
                    }
                    foreach ($f in $levelFiles) {
                        $rel = $f.FullName.Substring($dist.Length + 1)
                        if (-not $oldLevels.ContainsKey($rel)) { $rows += [pscustomobject]@{ Name = $rel; Result = 'NEW' }; continue }
                        $ms = New-Object IO.MemoryStream
                        $s = $oldLevels[$rel].Open(); $s.CopyTo($ms); $s.Dispose()
                        $same = Test-SameBytes $ms.ToArray() ([IO.File]::ReadAllBytes($f.FullName))
                        $rows += [pscustomobject]@{ Name = $rel; Result = $(if ($same) { 'same' } else { 'CHANGED' }) }
                        $oldLevels.Remove($rel)
                    }
                    foreach ($rel in $oldLevels.Keys) { $rows += [pscustomobject]@{ Name = $rel; Result = 'REMOVED' } }
                } finally { $z.Dispose() }
            }
        } else {
            $rows = @($built | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Result = 'NEW' } })
            $rows += @($levelFiles | ForEach-Object { [pscustomobject]@{ Name = $_.FullName.Substring($dist.Length + 1); Result = 'NEW' } })
        }
        # The installer and the updater script ship as files, not DLLs: a fix to them alone is a release too.
        if ($newest) {
            $rows += @(Invoke-Git diff --name-only $newest HEAD -- "$Game/installer" "$Game/ModUpdater/ModUpdater.ps1" |
                ForEach-Object { [pscustomobject]@{ Name = $_; Result = 'CHANGED' } })
        }
        foreach ($r in $rows) {
            $color = switch ($r.Result) { 'same' { 'DarkGray' } 'CHANGED' { 'Yellow' } default { 'Green' } }
            Write-Host ('    {0,-22} {1}' -f $r.Name, $r.Result) -ForegroundColor $color
        }
        $changed = @($rows | Where-Object Result -ne 'same')
        if (-not $changed) {
            Write-Host ''
            Warn "No new DLLs, levels or installer changes: all $($rows.Count) files match $newest. Nothing to release."
            return 0
        }
        Ok "$($changed.Count) of $($rows.Count) files (DLLs, levels, installer) are new or changed"

        # Every changed DLL has to carry a new version of itself.
        $stale = @()
        foreach ($r in ($changed | Where-Object { $_.Result -eq 'CHANGED' -and $_.Name -like '*.dll' -and $_.Name -notlike '*.Preloader.dll' })) {
            $ov = Get-DllVersion (Join-Path $oldDir $r.Name); $nv = Get-DllVersion (Join-Path $dist $r.Name)
            if (-not $ov -or -not $nv) { continue }
            $ok = $nv -gt $ov
            Write-Host ('    {0,-22} {1} -> {2}{3}' -f $r.Name, $ov, $nv, $(if ($ok) { '' } else { '   (not bumped)' })) -ForegroundColor $(if ($ok) { 'Green' } else { 'Yellow' })
            if (-not $ok) { $stale += [pscustomobject]@{ Mod = ($r.Name -replace '\.dll$', ''); Old = $ov } }
        }
        if ($stale) {
            if ($pass -gt 1) { Bad "Version bump didn't take effect for: $(($stale | ForEach-Object Mod) -join ', ')."; return 1 }
            Warn "$($stale.Count) changed DLL(s) still carry their old version."
            if ($Dry) { Warn 'Dry run: they would be bumped (patch + 1), committed and rebuilt first.'; break }
            if (-not $NoAsk -and -not (Ask-YesNo 'Raise their patch version, commit it and rebuild?')) {
                Bad 'Cancelled: changed mods must be released with a new version.'; return 1
            }
            $files = @()
            foreach ($s in $stale) {
                $res = Step-ModVersion $s.Mod $s.Old
                if (-not $res.Files) { Bad "Couldn't find the version of $($s.Mod) in its sources."; return 1 }
                Ok "$($s.Mod) $($s.Old.ToString(3)) -> $($res.Version)"
                $files += $res.Files
            }
            Invoke-Git add -- @files | Out-Null
            Invoke-Git commit -m "Overcooked! 2: bump $(($stale | ForEach-Object Mod) -join ', ') for the next release" -- @files | Out-Null
            Ok "Committed $(Invoke-Git rev-parse --short HEAD); rebuilding"
            continue
        }
        break
        }

        if ($Dry) {
            Step 4 $total 'Dry run: stopping here'
            Write-Host ''
            Write-Host "  The DLLs are new, so this would release $tag. Nothing was published." -ForegroundColor Green
            return 0
        }

        # 4 -------------------------------------------------------------------------------
        Step 4 $total 'Confirm'
        # -Yes pushes too: a bump commit made above has to reach GitHub before the tag can.
        if ($NoAsk) { Push-IfAhead $true } elseif ($script:canAsk) { Push-IfAhead $false }
        if ([int](Invoke-Git rev-list --count '@{u}..HEAD') -gt 0) { Bad 'The branch has unpushed commits; push first so the release tag matches GitHub.'; return 1 }
        $head = Invoke-Git rev-parse HEAD
        Row 'Release' $tag 'White'
        Row 'Commit' $head.Substring(0, 8)
        Row 'Changed files' (($changed | ForEach-Object Name) -join ', ') 'Yellow'
        if (-not $NoAsk -and -not (Ask-YesNo "Publish $tag to GitHub?")) { Warn 'Cancelled. Nothing was published.'; return 0 }

        # 5 -------------------------------------------------------------------------------
        Step 5 $total "Packaging $tag"
        $outDir = Join-Path $repo '.release'
        $stage  = Join-Path $outDir $tag
        $zip    = Join-Path $outDir "$tag.zip"
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
        if (Test-Path -LiteralPath $zip)   { Remove-Item -LiteralPath $zip -Force }
        # The zip holds Install.cmd and a files\ folder with everything else, so Install.cmd is easy to
        # find. Mod Updater (every version) looks for Install.ps1 at the top or one folder down.
        $files  = Join-Path $stage 'files'
        New-Item -ItemType Directory -Force -Path $files | Out-Null

        Get-ChildItem -LiteralPath $dist -Force |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $files -Recurse }
        # The installer can consume a user-supplied third-party pack from installer\plugins locally.
        # It is not our payload and must never be included in the release archive.
        Get-ChildItem -LiteralPath (Join-Path $gameDir 'installer') |
            Where-Object { $_.Name -ne 'plugins' } |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $(if ($_.Name -eq 'Install.cmd') { $stage } else { $files }) -Recurse }
        Copy-Item -LiteralPath (Join-Path $gameDir 'README.md') -Destination $files
        # Lets an installer record which release it installed (Mod Updater compares it with the
        # newest release on GitHub).
        Set-Content -LiteralPath (Join-Path $files 'version.txt') -Value $Ver -Encoding ASCII
        foreach ($mod in $mods) {
            $readme = Join-Path $mod.FullName 'README.md'
            $inStage = Join-Path $files "$($mod.Name)\README.md"
            if ((Test-Path -LiteralPath $readme) -and -not (Test-Path -LiteralPath $inStage)) {
                Copy-Item -LiteralPath $readme -Destination (Join-Path $files "README-$($mod.Name).md")
            }
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        # $false: Install.cmd and files\ at the zip's root (Extract All makes the "<tag>" folder itself).
        [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
        Get-ChildItem -LiteralPath $stage -Recurse -File | ForEach-Object { Note $_.FullName.Substring($stage.Length + 1) }
        Ok "$zip ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"
        # What players download: just the installer. It fetches the mods from $tag.zip above (which Mod
        # Updater also uses) while installing. Its name must not match "$Game-v*.zip", Mod Updater's pick.
        $setupStage = Join-Path $outDir "$Game-Installer-v$Ver"
        $setupZip   = "$setupStage.zip"
        if (Test-Path -LiteralPath $setupStage) { Remove-Item -LiteralPath $setupStage -Recurse -Force }
        if (Test-Path -LiteralPath $setupZip)   { Remove-Item -LiteralPath $setupZip -Force }
        New-Item -ItemType Directory -Force -Path (Join-Path $setupStage 'files') | Out-Null
        Copy-Item -LiteralPath (Join-Path $stage 'Install.cmd') -Destination $setupStage
        foreach ($name in 'Install.ps1', 'version.txt', 'README.md') {
            Copy-Item -LiteralPath (Join-Path $files $name) -Destination (Join-Path $setupStage 'files')
        }
        [IO.Compression.ZipFile]::CreateFromDirectory($setupStage, $setupZip, [IO.Compression.CompressionLevel]::Optimal, $false)
        Ok "$setupZip ($([math]::Round((Get-Item $setupZip).Length / 1KB)) KB)"

        # 6 -------------------------------------------------------------------------------
        Step 6 $total "Publishing $tag"
        $readmeText = Get-Content -LiteralPath (Join-Path $gameDir 'README.md') -Raw -Encoding UTF8
        $title = ([regex]::Match($readmeText, '^#\s+(.+)$', 'Multiline').Groups[1].Value).Trim()
        if (-not $title) { $title = $Game }
        # Relative links in the README point into the repo; make them absolute at this tag.
        $notes = [regex]::Replace($readmeText, '\]\((?!https?:|#)([^)]+)\)', { param($m) "](https://github.com/$($gh.Slug)/tree/$tag/$Game/$($m.Groups[1].Value))" })
        $notes = ($notes -replace '^#\s+.+\r?\n', '').Trim()

        $body = @{
            tag_name         = $tag
            target_commitish = $head
            name             = "$title v$Ver"
            body             = $notes
        } | ConvertTo-Json
        $release = Invoke-RestMethod @api -Method Post -Uri "https://api.github.com/repos/$($gh.Slug)/releases" `
            -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body))
        Ok 'Release created'
        $uploadUrl = ($release.upload_url -replace '\{.*\}$', '') + '?name=' + [Uri]::EscapeDataString("$tag.zip")
        Invoke-RestMethod @api -Method Post -Uri $uploadUrl -ContentType 'application/zip' -InFile $zip | Out-Null
        $uploadUrl = ($release.upload_url -replace '\{.*\}$', '') + '?name=' + [Uri]::EscapeDataString((Split-Path -Leaf $setupZip))
        Invoke-RestMethod @api -Method Post -Uri $uploadUrl -ContentType 'application/zip' -InFile $setupZip | Out-Null
        Ok 'Zips uploaded'

        Write-Host ''
        Line '='
        Write-Host "  RELEASED  $tag" -ForegroundColor Green
        Write-Host "  $($release.html_url)" -ForegroundColor Green
        Line '='
        return 0
    } catch {
        Bad $_.Exception.Message
        return 1
    } finally {
        # The DLLs never stay behind.
        Remove-Item Env:\OC2_BUILD_OUT -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $dist, $compareDir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Progress -Activity 'Building mods' -Completed
    }
}

function Show-Status {
    Step 1 1 'Status'
    try {
        $state = Get-RepoState
        $newest = Get-NewestTag
        $gh = $null; try { $gh = Get-GitHub } catch { }
        Row 'Branch' $state.Branch
        Row 'Newest release' $(if ($newest) { $newest } else { '(none yet)' })
        Row 'Next version' "$Game-v$(Get-NextVersion $newest)"
        if ($newest) {
            $n = & git.exe -C $repo diff --name-only $newest HEAD -- $Game ':(exclude)*.md' | Measure-Object | ForEach-Object Count
            Row 'Source files changed' "$n since $newest" $(if ($n) { 'Yellow' } else { 'DarkGray' })
        }
        Row 'Uncommitted changes' $(if ($state.Dirty) { "$($state.Dirty.Count) file(s)" } else { 'none' }) $(if ($state.Dirty) { 'Red' } else { 'Green' })
        Row 'Unpushed commits' $state.Ahead $(if ($state.Ahead) { 'Red' } else { 'Green' })
        Row 'Behind origin' $state.Behind $(if ($state.Behind) { 'Red' } else { 'Green' })
        Row 'GitHub login' $(if ($gh) { "ok ($($gh.Slug))" } else { 'NOT FOUND' }) $(if ($gh) { 'Green' } else { 'Red' })
        if ($state.Dirty) { $state.Dirty | Select-Object -First 8 | ForEach-Object { Note $_ } }
        return 0
    } catch { Bad $_.Exception.Message; return 1 }
}

# --- Main ------------------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath (Join-Path $gameDir 'installer\Install.ps1'))) { throw "$Game has no installer\Install.ps1." }
if ($Version -and $Version -notmatch '^\d+\.\d+\.\d+([-.][0-9A-Za-z.]+)?$') { throw "Version should look like 1.2.3, got '$Version'." }

Banner
$interactive = $PSBoundParameters.Count -eq 0 -and [Environment]::UserInteractive -and -not [Console]::IsInputRedirected
$script:canAsk = $interactive -or (-not [Console]::IsInputRedirected -and -not $Yes)
if (-not $interactive) {
    if ($Status) { exit (Show-Status) }
    if ($Commit) { try { [void](Invoke-CommitChanges ([bool]$Yes)); exit 0 } catch { Bad $_.Exception.Message; exit 1 } }
    exit (Invoke-Release $Version ([bool]$DryRun) ([bool]$Yes))
}

while ($true) {
    Write-Host ''
    Write-Host '  What do you want to do?' -ForegroundColor White
    Write-Host '    1  Release   build, compare with the newest release, publish if new'
    Write-Host '    2  Dry run   same, but publish nothing'
    Write-Host '    3  Release as a specific version (minor/major bump)'
    Write-Host '    4  Commit    commit (and push) the uncommitted changes in this folder'
    Write-Host '    5  Status    newest release, next version, repo state'
    Write-Host '    Q  Quit'
    Write-Host ''
    Write-Host '  Choose: ' -NoNewline -ForegroundColor White
    switch -Regex ((Read-Host).Trim()) {
        '^1$' { [void](Invoke-Release '' $false $false) }
        '^2$' { [void](Invoke-Release '' $true $false) }
        '^3$' {
            Write-Host '  Version (e.g. 5.5.0): ' -NoNewline -ForegroundColor White
            $v = (Read-Host).Trim()
            if ($v -match '^\d+\.\d+\.\d+$') { [void](Invoke-Release $v $false $false) } else { Bad "'$v' is not a version like 1.2.3." }
        }
        '^4$' { try { [void](Invoke-CommitChanges $false) } catch { Bad $_.Exception.Message } }
        '^5$' { [void](Show-Status) }
        '^[qQ]' { exit 0 }
        default { Warn 'Pick 1, 2, 3, 4, 5 or Q.' }
    }
    Write-Host ''
    Line
}
