# Prints the Overcooked! 2 (Steam, Mono build) folder, found through Steam's registry entries,
# its libraryfolders.vdf and the game's appmanifest. Prints nothing if it isn't found.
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
        foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += $m.Groups[1].Value -replace '\\', '\' }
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
            if (Test-Path -LiteralPath (Join-Path $c 'Overcooked2.exe')) { Write-Output $c; exit 0 }
        }
    }
}
