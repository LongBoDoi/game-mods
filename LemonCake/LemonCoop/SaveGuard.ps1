# LemonCoop save guard.
#
# Playing co-op can make the game save with every shop-upgrade flag cleared (money, level, day and
# recipes stay correct — only the four "purchased" arrays are wiped). This watches the save folder
# and restores those arrays right after such a write, so a co-op session cannot cost you upgrades.
#
# Safety: it remembers each room's flags as it first sees them and only puts back flags that were
# set before and are all 0 now, in an advanced game (SV_Day >= $MinDay). It never sets a flag that
# was not set before, and a genuinely new game is left alone.
#
# Usage: SaveGuard.ps1            # watch until the game exits (fixsave.js repairs a save by hand)
param([int]$MinDay = 10)
$ErrorActionPreference = "Stop"

$saves = Join-Path $env:LOCALAPPDATA "LemonCake\Saved\SaveGames"
$logFile = Join-Path $env:LOCALAPPDATA "LemonCake\Saved\SaveGuard.log"
$arrays = @("SV_IsStoreUpgradePurchased", "SV_IsKitchenUpgradePurchased",
            "SV_IsGreenhouseUpgradePurchased", "SV_IsBedroomUpgradePurchased")
$latin1 = [System.Text.Encoding]::GetEncoding(28591)   # 1 byte per char: string index == byte offset

function Write-Log([string]$m) {
  $line = "[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $m
  Add-Content -Path $logFile -Value $line -Encoding ASCII
}

# Reads an IntProperty's value by name, or $null.
function Get-IntProp($bytes, $text, [string]$name) {
  $i = $text.IndexOf($name)
  if ($i -lt 0) { return $null }
  $j = $text.IndexOf("IntProperty", $i)
  if ($j -lt 0 -or ($j - $i) -gt 64) { return $null }
  # "IntProperty" + NUL + int64 size + guid byte, then the int32 value
  $p = $j + 11 + 1 + 8 + 1
  if ($p + 4 -gt $bytes.Length) { return $null }
  return [BitConverter]::ToInt32($bytes, $p)
}

# Each upgrade array in the save: name -> @{ At = offset of the first flag; Flags = the flag bytes }.
function Get-Arrays($bytes, $text) {
  $found = @{}
  foreach ($name in $arrays) {
    $i = $text.IndexOf($name)
    if ($i -lt 0) { continue }
    $j = $text.IndexOf("BoolProperty", $i)
    if ($j -lt 0 -or ($j - $i) -gt 96) { continue }
    # "BoolProperty" + NUL + guid byte, then int32 count, then one byte per element
    $p = $j + 12 + 1 + 1
    if ($p + 4 -gt $bytes.Length) { continue }
    $count = [BitConverter]::ToInt32($bytes, $p)
    $p += 4
    if ($count -lt 1 -or $count -gt 64 -or ($p + $count) -gt $bytes.Length) { continue }
    $flags = New-Object byte[] $count
    [Array]::Copy($bytes, $p, $flags, 0, $count)
    $found[$name] = @{ At = $p; Flags = $flags }
  }
  return $found
}

function Test-Any($flags) { foreach ($b in $flags) { if ($b -ne 0) { return $true } }; return $false }

# Puts back the flags $before had when the game wrote them all as 0; returns the arrays now in the file.
function Repair-Save([string]$path, $before) {
  $file = Get-Item -LiteralPath $path
  $stamp = "$($file.Length):$($file.LastWriteTimeUtc.Ticks)"
  $bytes = [System.IO.File]::ReadAllBytes($path)
  if ($bytes.Length -lt 64) { return $null }
  if ([System.Text.Encoding]::ASCII.GetString($bytes, 0, 4) -ne "GVAS") { return $null }
  $text = $latin1.GetString($bytes)
  $now = Get-Arrays $bytes $text
  if ($null -eq $before) { return $now }          # first sight: only remember

  $day = Get-IntProp $bytes $text "SV_Day"
  if ($null -eq $day -or $day -lt $MinDay) { return $now }   # new game: never touch

  $fixed = @()
  foreach ($name in @($now.Keys)) {
    $old = $before[$name]
    $new = $now[$name]
    if ($null -eq $old -or $old.Flags.Length -ne $new.Flags.Length) { continue }
    if ((Test-Any $new.Flags) -or -not (Test-Any $old.Flags)) { continue }
    [Array]::Copy($old.Flags, 0, $bytes, $new.At, $old.Flags.Length)
    $now[$name] = @{ At = $new.At; Flags = $old.Flags }
    $fixed += "$name x$($old.Flags.Length)"
  }
  if ($fixed.Count -eq 0) { return $now }

  # The game may have saved again since the read: never write an older copy over it.
  $file = Get-Item -LiteralPath $path
  if ("$($file.Length):$($file.LastWriteTimeUtc.Ticks)" -ne $stamp) { Write-Log "skipped $($file.Name): saved again meanwhile"; return $before }

  # keep a copy of what the game wrote, then write the repair
  $side = Join-Path $env:LOCALAPPDATA ("LemonCake\Saved\SaveGuard_wiped\" + (Get-Date -Format "yyyyMMdd_HHmmss"))
  New-Item -ItemType Directory -Path $side -Force | Out-Null
  Copy-Item -LiteralPath $path -Destination $side -Force
  [System.IO.File]::WriteAllBytes($path, $bytes)
  Write-Log ("repaired {0} (day {1}): {2}" -f (Split-Path $path -Leaf), $day, ($fixed -join ", "))
  return $now
}

Write-Log "guard started (MinDay=$MinDay)"
$stamps = @{}
$seen = @{}
while ($true) {
  $proc = Get-Process -Name "LemonCake-Win64-Shipping" -ErrorAction SilentlyContinue
  if (-not $proc) { Write-Log "game closed; guard exiting"; break }
  Get-ChildItem -Path $saves -Filter "SaveSlot*.sav" -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -notlike "*Global*" } |
    ForEach-Object {
      $key = $_.FullName
      $sig = "$($_.Length):$($_.LastWriteTimeUtc.Ticks)"
      if ($stamps[$key] -ne $sig) {
        if ($seen.ContainsKey($key)) { Start-Sleep -Milliseconds 400 }   # let the game finish writing
        $stamps[$key] = $sig   # the stamp as listed: a save written meanwhile (or our repair) is looked at next tick
        try { $seen[$key] = Repair-Save $key $seen[$key] } catch { Write-Log ("error: " + $_.Exception.Message) }
      }
    }
  Start-Sleep -Seconds 2
}
exit 0
