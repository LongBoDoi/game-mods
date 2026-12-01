<#
.SYNOPSIS
    Builds every Overcooked! 2 mod into dist\ and, if the mods changed since the last release,
    commits the new DLLs, pushes, and publishes a GitHub release.

.DESCRIPTION
    1. Checks the mod sources are committed (so the tag matches what was built), the branch is not
       behind origin, and the saved GitHub login works.
    2. Clears dist\ and runs every <Mod>\build.cmd (each stages its DLL there).
    3. Compares a hash of the mods' sources with the one stored in dist\.source-hash by the last
       release. Same hash = no new DLLs: dist\ is restored and nothing is released. (The DLLs
       themselves can't be compared byte for byte; every compile stamps them differently.)
    4. Otherwise: commits dist\ and pushes, zips dist + installer + READMEs, creates the tag
       Overcooked2-v<Version> and a GitHub release (notes = README.md) and uploads the zip.

    The version is the newest Overcooked2-v* tag with its patch number + 1, unless you pass one.
    Uses the GitHub login saved in Git Credential Manager.

.EXAMPLE
    Overcooked2\release.cmd                 release if the mods changed
.EXAMPLE
    Overcooked2\release.cmd 5.5.0           same, as version 5.5.0 (for a minor/major bump)
.EXAMPLE
    Overcooked2\release.cmd -DryRun         build and report whether and as what it would release
#>
param(
    [Parameter(Position = 0)] [string] $Version,
    [switch] $DryRun
)

$ErrorActionPreference = 'Stop'
$gameDir = $PSScriptRoot                    # this script lives in the game's folder
$repo    = Split-Path $gameDir -Parent
$Game    = Split-Path $gameDir -Leaf
$dist    = Join-Path $gameDir 'dist'
$hashFile = Join-Path $dist '.source-hash'

function Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Invoke-Git { $out = & git.exe -C $repo @args; if ($LASTEXITCODE -ne 0) { throw "git $args failed" }; $out }

if (-not (Test-Path -LiteralPath (Join-Path $gameDir 'installer\Install.ps1'))) { throw "$Game has no installer\Install.ps1." }
if ($Version -and $Version -notmatch '^\d+\.\d+\.\d+([-.][0-9A-Za-z.]+)?$') { throw "Version should look like 1.2.3, got '$Version'." }

$mods = @(Get-ChildItem -LiteralPath $gameDir -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'build.cmd') })

# --- Preflight -------------------------------------------------------------------------------
Step 'Checking git and GitHub'
$dirty = Invoke-Git status --porcelain -- $Game ":(exclude)$Game/dist"
if ($dirty) {
    $dirty | ForEach-Object { "    $_" }
    throw "Commit your changes in $Game\ first (everything except dist\), so the release tag matches the code that was built."
}
Invoke-Git fetch --quiet --tags origin
if ((Invoke-Git rev-list --count 'HEAD..@{u}') -ne '0') { throw 'The branch is behind origin; pull first.' }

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
$api = @{ Headers = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json' } }

# Version: the one given, else the newest Overcooked2-v* tag with its patch + 1.
if (-not $Version) {
    $last = Invoke-Git tag --list "$Game-v*" |
        ForEach-Object { if ($_ -match "^$Game-v(\d+)\.(\d+)\.(\d+)$") { [version]"$($matches[1]).$($matches[2]).$($matches[3])" } } |
        Sort-Object -Descending | Select-Object -First 1
    $Version = if ($last) { "$($last.Major).$($last.Minor).$($last.Build + 1)" } else { '1.0.0' }
}
$tag = "$Game-v$Version"
try {
    Invoke-RestMethod @api -Uri "https://api.github.com/repos/$slug/releases/tags/$tag" | Out-Null
    throw "Release $tag already exists."
} catch [Net.WebException] {
    if ($_.Exception.Response.StatusCode -ne 404) { throw }
}

# --- Build ---------------------------------------------------------------------------------
if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
$failed = @()
foreach ($mod in $mods) {
    Step "Building $($mod.Name)"
    & (Join-Path $mod.FullName 'build.cmd')
    if ($LASTEXITCODE -ne 0) { $failed += $mod.Name }
}
if ($failed) {
    Invoke-Git checkout -- "$Game/dist" | Out-Null
    throw "Build failed: $($failed -join ', '). Nothing was committed or released."
}
$built = @(Get-ChildItem -LiteralPath $dist -Filter *.dll | ForEach-Object Name)
Step "Built $($built.Count) DLLs: $($built -join ', ')"

# --- Did the mods change? ------------------------------------------------------------------
# Hash of every mod source file (not READMEs, not build output).
$sha = [Security.Cryptography.SHA256]::Create()
$lines = foreach ($mod in $mods) {
    Get-ChildItem -LiteralPath $mod.FullName -Recurse -File |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' -and $_.Extension -ne '.md' } |
        Sort-Object { $_.FullName } |
        ForEach-Object {
            $h = [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($_.FullName))) -replace '-', ''
            "$($_.FullName.Substring($gameDir.Length + 1).Replace('\', '/')) $h"
        }
}
$hash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))) -replace '-', ''

function Restore-Dist { Invoke-Git checkout -- "$Game/dist" | Out-Null; Invoke-Git clean -fdq -- "$Game/dist" | Out-Null }

$previous = (Invoke-Git show "HEAD:$Game/dist/.source-hash" 2>$null)
if ($previous -and $previous.Trim() -eq $hash) {
    Restore-Dist
    Write-Host "No new DLLs: the mods are unchanged since the last release. Nothing to release." -ForegroundColor Yellow
    exit 0
}
if ($DryRun) {
    Restore-Dist
    Write-Host "Dry run: the mods changed, so this would release $tag." -ForegroundColor Green
    exit 0
}

# --- Commit + push the DLLs ----------------------------------------------------------------
Set-Content -LiteralPath $hashFile -Value $hash -Encoding ASCII
Step "New DLLs: committing $Game\dist and pushing"
Invoke-Git add -A -- "$Game/dist" | Out-Null
# Pathspec form commits only dist, even if other files are staged.
Invoke-Git commit -m "Overcooked! 2: rebuild mods for $Version" -- "$Game/dist" | Out-Null
$head = Invoke-Git rev-parse HEAD
Invoke-Git push origin (Invoke-Git rev-parse --abbrev-ref HEAD) | Out-Null

# --- Package -------------------------------------------------------------------------------
Step "Packaging $tag"
$outDir = Join-Path $repo '.release'
$stage  = Join-Path $outDir $tag
$zip    = Join-Path $outDir "$tag.zip"
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
if (Test-Path -LiteralPath $zip)   { Remove-Item -LiteralPath $zip -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Get-ChildItem -LiteralPath $dist -Force | Where-Object { $_.Name -ne '.source-hash' } |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stage -Recurse }
# OC2's installer can consume a user-supplied third-party pack from installer\plugins locally.
# It is not our payload and must never be included in the release archive.
Get-ChildItem -LiteralPath (Join-Path $gameDir 'installer') |
    Where-Object { $_.Name -ne 'plugins' } |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stage -Recurse }
Copy-Item -LiteralPath (Join-Path $gameDir 'README.md') -Destination $stage
# Lets an installer record which release it installed (Mod Updater compares it with the newest
# release on GitHub).
Set-Content -LiteralPath (Join-Path $stage 'version.txt') -Value $Version -Encoding ASCII
foreach ($mod in $mods) {
    $readme = Join-Path $mod.FullName 'README.md'
    $inStage = Join-Path $stage "$($mod.Name)\README.md"
    if ((Test-Path -LiteralPath $readme) -and -not (Test-Path -LiteralPath $inStage)) {
        Copy-Item -LiteralPath $readme -Destination (Join-Path $stage "README-$($mod.Name).md")
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
# The last argument puts everything inside a "<tag>" folder in the zip instead of loose at its root.
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
Get-ChildItem -LiteralPath $stage -Recurse -File | ForEach-Object { '    ' + $_.FullName.Substring($stage.Length + 1) }
Write-Host "    -> $zip ($([math]::Round((Get-Item $zip).Length / 1KB)) KB)"

# --- Publish -------------------------------------------------------------------------------
Step "Publishing $tag"
$readme = Get-Content -LiteralPath (Join-Path $gameDir 'README.md') -Raw -Encoding UTF8
$title  = ([regex]::Match($readme, '^#\s+(.+)$', 'Multiline').Groups[1].Value).Trim()
if (-not $title) { $title = $Game }
# Relative links in the README point into the repo; make them absolute at this tag.
$notes = [regex]::Replace($readme, '\]\((?!https?:|#)([^)]+)\)', { param($m) "](https://github.com/$slug/tree/$tag/$Game/$($m.Groups[1].Value))" })
$notes = ($notes -replace '^#\s+.+\r?\n', '').Trim()

$body = @{
    tag_name         = $tag
    target_commitish = $head
    name             = "$title v$Version"
    body             = $notes
} | ConvertTo-Json
$release = Invoke-RestMethod @api -Method Post -Uri "https://api.github.com/repos/$slug/releases" `
    -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body))

$uploadUrl = ($release.upload_url -replace '\{.*\}$', '') + '?name=' + [Uri]::EscapeDataString("$tag.zip")
Invoke-RestMethod @api -Method Post -Uri $uploadUrl -ContentType 'application/zip' -InFile $zip | Out-Null

Write-Host ''
Write-Host "Released: $($release.html_url)" -ForegroundColor Green
