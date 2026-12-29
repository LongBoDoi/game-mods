<#
    Checks that the installed Arcade MOD (HostTools) still has what EmoteSync looks up at runtime: its names
    are scrambled in each build, so the two methods are found by their signature (EmoteSync\src\HostTools.cs).

        powershell -NoProfile -File tests\CheckEmoteSync.ps1
#>
param([string]$GameDir = 'E:\Steam\steamapps\common\Overcooked! 2')
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $GameDir 'BepInEx\core\Mono.Cecil.dll')
$dll = Get-ChildItem (Join-Path $GameDir 'BepInEx\plugins') -Recurse -Filter 'HostUtilities.dll' | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $dll) { throw 'Arcade MOD (HostUtilities.dll) is not installed.' }
$module = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll.FullName).MainModule
$failed = 0
foreach ($want in @(
        @('HostUtilities.CustomizationEmoteText', 'System.Void', 'ClientEmoteWheel&'),
        @('HostUtilities.CustomizationAudioPack', 'System.Boolean', 'GameOneShotAudioTag,System.String&'))) {
    $type = $module.GetType($want[0])
    $found = @($type.Methods | Where-Object { $_.IsStatic -and $_.ReturnType.FullName -eq $want[1] -and
            (($_.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ',') -eq $want[2] })
    if ($found.Count -ne 1) { $failed++; Write-Host "FAIL $($want[0]): $($found.Count) methods $($want[1]) ($($want[2])), need 1" -ForegroundColor Red }
}
if ($failed) { exit 1 }
Write-Host "EmoteSync: matches $($module.Assembly.Name.Version)." -ForegroundColor Green
