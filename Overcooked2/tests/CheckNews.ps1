<#
    Checks what Mod Updater shows after an update (News.cs) in the built DLL: every row names a mod
    of the catalog and has its picture, and an update shows the changes since the release it came from.
    Also that Release.ps1 takes out all but the last 5 releases (in a made-up copy).
    No game window is needed, only its assemblies.

    Run it after ModUpdater\build.cmd:
        powershell -NoProfile -File tests\CheckNews.ps1
#>
param(
    [string]$GameDir = 'E:\Steam\steamapps\common\Overcooked! 2',
    [string]$Managed = (Join-Path $GameDir 'Overcooked2_Data\Managed'),
    [string]$PluginPath = (Join-Path $GameDir 'BepInEx\plugins\ModUpdater\ModUpdater.dll')
)
$ErrorActionPreference = 'Stop'
foreach ($dll in 'UnityEngine.CoreModule.dll', 'UnityEngine.UI.dll', 'UnityEngine.dll') { [void][Reflection.Assembly]::LoadFrom((Join-Path $Managed $dll)) }
[void][Reflection.Assembly]::LoadFrom((Join-Path $GameDir 'BepInEx\core\BepInEx.dll'))
$mod = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $PluginPath).Path)
$any = [Reflection.BindingFlags]'Static, Instance, NonPublic, Public'
[AppDomain]::CurrentDomain.SetData('com.manhl.overcooked2.language', 'en')   # else it asks Steam
$between = $mod.GetType('ModUpdater.News').GetMethod('Between', $any)
$find = $mod.GetType('ModUpdater.Catalog').GetMethod('Find', $any)
$script:checked = 0
function Check($ok, $what) { if (-not $ok) { throw $what }; $script:checked++ }
function Rows($from, $to) {
    , @($between.Invoke($null, @([string]$from, [string]$to)) | ForEach-Object {
        $row = $_; $o = @{}
        foreach ($name in 'Release', 'Mod', 'Picture', 'Text') { $o[$name] = $row.GetType().GetField($name, $any).GetValue($row) }
        [pscustomobject]$o
    })
}

$all = Rows '0.0.0' '999.0.0'
Check ($all.Count -gt 0) 'News.cs has rows'
$pictures = $mod.GetManifestResourceNames()
foreach ($row in $all) {
    Check ($row.Mod -eq 'ModUpdater' -or $null -ne $find.Invoke($null, @([string]$row.Mod))) "unknown mod $($row.Mod)"
    Check (-not $row.Picture -or $pictures -contains "ModUpdater.news.$($row.Picture).jpg") "no picture $($row.Picture).jpg"
}
$newest = $all[0].Release
Check (-not ($all | Where-Object { [version]$_.Release -gt [version]$newest })) 'the newest release comes first'
$ofNewest = @($all | Where-Object Release -eq $newest).Count
Check ((Rows '' '999.0.0').Count -eq $ofNewest) 'release before unknown: only the newest changes'
Check ((Rows 'unknown' '999.0.0').Count -eq $ofNewest) 'same for "unknown"'
Check ((Rows $newest '999.0.0').Count -eq 0) 'nothing new since the newest release'
Check ((Rows '0.0.0' '0.0.1').Count -eq 0) 'nothing from releases after the one installed'
# --- Release.ps1 keeps the last 5 releases, here of 7 in a made-up copy ---------------------
$ast = [Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot '..\Release.ps1'), [ref]$null, [ref]$null)
$function = $ast.Find({ param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Remove-OldNews' }, $true)
Invoke-Expression $function.Extent.Text
$Game = 'Overcooked2'
$copy = Join-Path ([IO.Path]::GetTempPath()) ('oc2news-' + [Guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Force -Path (Join-Path $copy 'News'), (Join-Path $copy 'src') | Out-Null
    $cs = "return new[]`r`n            {`r`n"; $tsv = "en`tzh-CN`tzh-TW`r`nOK`ta`tb`r`n"
    # 1.0.10 is newer than 1.0.9; 1.0.4 shares its picture with 1.0.10; 1.0.5 has none, and a tricky text.
    foreach ($n in 10, 9, 8, 7, 6, 5, 4) {
        $picture = switch ($n) { 4 { '"p10"' } 5 { 'null' } default { "`"p$n`"" } }
        $english = if ($n -eq 5) { 'Say \"hi\" (5)),' } else { "Text $n." }
        $cs  += "                new Change(`"1.0.$n`", `"ChefBots`", $picture, Lang.T(`r`n                    `"$english`",`r`n                    `"Vi $n.`")),`r`n"
        $tsv += "$english`tx`ty`r`n"
        [IO.File]::WriteAllText((Join-Path $copy "News\p$n.jpg"), 'x')
    }
    $cs += "            };`r`n"
    $newsFile = Join-Path $copy 'src\News.cs'; $tableFile = Join-Path $copy 'lang.tsv'
    [IO.File]::WriteAllText($newsFile, $cs); [IO.File]::WriteAllText($tableFile, $tsv)

    $dry = Remove-OldNews $copy 5 $true
    Check (($dry.Versions -join ',') -eq '1.0.5,1.0.4' -and [IO.File]::ReadAllText($newsFile) -ceq $cs) 'a dry run names the old releases and changes nothing'
    $done = Remove-OldNews $copy 5 $false
    $left = [IO.File]::ReadAllText($newsFile)
    Check ($left -ceq ($cs.Substring(0, $cs.IndexOf('                new Change("1.0.5"')) + "            };`r`n")) 'the rows of the last 5 releases stay as they were'
    Check ([IO.File]::ReadAllText($tableFile) -ceq $tsv.Substring(0, $tsv.IndexOf('Say '))) 'only the Chinese of the old rows goes'
    Check ((Test-Path -LiteralPath (Join-Path $copy 'News\p10.jpg')) -and -not ($done.Files -match 'p10')) 'a picture a newer row shows stays'
    Check (-not (Remove-OldNews $copy 5 $false).Versions) 'nothing more to take out the second time'
    [IO.File]::WriteAllText($newsFile, $left.Replace('            };', "                new Change(`"1.0.3`", `"ChefBots`", `"p5`", Lang.T(`"Old.`", `"Cu.`")),`r`n            };"))
    $again = Remove-OldNews $copy 5 $false
    Check (-not (Test-Path -LiteralPath (Join-Path $copy 'News\p5.jpg')) -and $again.Files -contains 'Overcooked2/ModUpdater/News/p5.jpg') 'an old picture nothing shows is deleted'
} finally { Remove-Item -LiteralPath $copy -Recurse -Force -ErrorAction SilentlyContinue }
Write-Host "PASS: $script:checked checks, $($all.Count) change(s)."
