<#
    Checks how TiengViet matches other mods' words on screen (ShownTexts, the Text rows of
    mods.tsv): exact rows, Chinese-only rows in English, both kinds of Chinese, {0} patterns with the parts looked up
    again, the same placeholder twice, and Default (Steam) changing nothing. It loads the built
    DLL and calls the matcher directly, so no game is needed (only its assemblies).

    Run it after TiengViet\build.cmd:
        powershell -NoProfile -File tests\CheckShownTexts.ps1
#>
param(
    [string]$GameDir = 'E:\Steam\steamapps\common\Overcooked! 2',
    [string]$PluginPath = (Join-Path $GameDir 'BepInEx\plugins\TiengViet\TiengViet.dll')
)
$ErrorActionPreference = 'Stop'
$dirs = @((Join-Path $GameDir 'Overcooked2_Data\Managed'), (Join-Path $GameDir 'BepInEx\core'))
[AppDomain]::CurrentDomain.add_AssemblyResolve({ param($s, $e)
    $f = (New-Object Reflection.AssemblyName $e.Name).Name + '.dll'
    foreach ($d in $dirs) { $p = Join-Path $d $f; if (Test-Path -LiteralPath $p) { return [Reflection.Assembly]::LoadFrom($p) } }
    return $null }.GetNewClosure())
$mod = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $PluginPath).Path)
$script:checks = 0
$any = [Reflection.BindingFlags]'Static, NonPublic, Public'
$plugin = $mod.GetType('TiengViet.Plugin')
$plugin.GetField('Log', $any).SetValue($null, (New-Object BepInEx.Logging.ManualLogSource 'test'))
$cfg = New-Object BepInEx.Configuration.ConfigFile ((Join-Path $env:TEMP 'tv-test.cfg'), $false)
$langType = $mod.GetType('TiengViet.GameLanguage')
$bind = [BepInEx.Configuration.ConfigFile].GetMethods() | Where-Object { $_.Name -eq 'Bind' -and $_.GetParameters().Count -eq 4 -and $_.GetParameters()[2].ParameterType.Name -eq 'T' -and $_.GetParameters()[3].ParameterType.Name -eq 'ConfigDescription' } | Select-Object -First 1
$desc = New-Object BepInEx.Configuration.ConfigDescription @('x', $null, [object[]]@())
$entry = $bind.MakeGenericMethod($langType).Invoke($cfg, @('General', 'Language', [Enum]::Parse($langType, 'Vietnamese'), $desc.psobject.BaseObject))
$plugin.GetField('Language', $any).SetValue($null, $entry)
$st = $mod.GetType('TiengViet.ShownTexts')
$add = $st.GetMethod('Add', $any); $tr = $st.GetMethod('Translate', $any)
# Words by the codes of Plugin.Codes: en, zh-CN, zh-TW, vi. Without Chinese, the mod's own stays.
function Row($s, $e, $v, $cn = '', $tw = '') { [void]$add.Invoke($null, [object[]]@([string]$s, [string[]]@($e, $cn, $tw, $v), [int]1)) }
Row 'Search' 'Search' 'Tìm'
Row '投掷达人' 'Throw Master' 'Cao thủ ném'
Row 'Loaded {0} levels in {1}s' 'Loaded {0} levels in {1}s' 'Đã tải {0} màn trong {1} giây'
Row 'Mode: {0}' 'Mode: {0}' 'Chế độ: {0}'
Row 'Author' 'Author' 'Tác giả'
Row 'Duel: {0} vs {0}!' 'Duel: {0} vs {0}!' 'Đấu: {0} với {0}!'
Row '{0}: {1}' '{0}: {1}' '{0}: {1}'
$fail = 0
function Expect($lang, $in, $want) {
    $entry.Value = [Enum]::Parse($langType, $lang)
    $got = $tr.Invoke($null, @([string]$in))
    $script:checks++; if ($got -ne $want) { $script:fail++; Write-Host "FAIL [$lang] '$in' -> '$got' (want '$want')" } else { $null = $got }
}
Expect Vietnamese 'Search' 'Tìm'
Expect English 'Search' 'Search'
Expect GameDefault 'Search' 'Search'
Expect Vietnamese '投掷达人' 'Cao thủ ném'
Expect English '投掷达人' 'Throw Master'
Expect GameDefault '投掷达人' '投掷达人'
Expect Vietnamese 'Loaded 12 levels in 3.5s' 'Đã tải 12 màn trong 3.5 giây'
Expect English 'Loaded 12 levels in 3.5s' 'Loaded 12 levels in 3.5s'
Expect Vietnamese 'Mode: Author' 'Chế độ: Tác giả'
Expect Vietnamese 'Mode: Something' 'Chế độ: Something'
Expect Vietnamese 'Duel: Bob vs Bob!' 'Đấu: Bob với Bob!'
Expect Vietnamese 'Duel: Bob vs Ann!' 'Duel: Bob vs Ann!'
Expect Vietnamese 'Mode: ' 'Mode: '
Expect Vietnamese 'a: b' 'a: b'
Expect Vietnamese 'Unrelated' 'Unrelated'
Expect Vietnamese '' ''
Expect English 'Mode: Author' 'Mode: Author'
Expect Vietnamese "Line1`nLoaded 1 levels in 2s" "Line1`nĐã tải 1 màn trong 2 giây"
Row "Two`nLines {0}" "Two`nLines {0}" "Hai`ndòng {0}"
Expect Vietnamese "Two`nLines x`ny" "Hai`ndòng x`ny"
# The most particular pattern wins, whatever the order of the rows.
Row 'Saved {0}' 'Saved {0}' 'Đã lưu {0}'
Row 'Saved layout {0} for this level.' 'Saved layout {0} for this level.' 'Đã lưu bố cục {0} cho màn này.'
Expect Vietnamese 'Saved layout A for this level.' 'Đã lưu bố cục A cho màn này.'
Expect Vietnamese 'Saved B' 'Đã lưu B'
# A part is looked up through the patterns too.
Row 'Preset: {0}  ▼' 'Preset: {0}  ▼' 'Mẫu: {0}  ▼'
Expect Vietnamese 'Preset: Saved 3  ▼' 'Mẫu: Đã lưu 3  ▼'
# Lines joined into one text, with no row for the whole: a line each.
Row 'Chef missing' 'Chef missing' 'Thiếu đầu bếp'
Expect Vietnamese "Chef missing`nSaved 2`nsomething else" "Thiếu đầu bếp`nĐã lưu 2`nsomething else"
Expect English "Chef missing`n投掷达人" "Chef missing`nThrow Master"
# Both kinds of Chinese, from the English or the Simplified words a mod shows; none = its own.
Row 'Close board' 'Close board' 'Đóng bảng' '关闭面板' '關閉面板'
Expect Chinese 'Close board' '关闭面板'
Expect ChineseTraditional 'Close board' '關閉面板'
Expect ChineseTraditional '关闭面板' '關閉面板'
Row 'Zoom: {0}%' 'Zoom: {0}%' 'Thu phóng: {0}%' '缩放：{0}%' '縮放：{0}%'
Expect ChineseTraditional '缩放：50%' '縮放：50%'
Expect ChineseTraditional 'Search' 'Search'
Expect ChineseTraditional 'Mode: Author' 'Mode: Author'
# A level search also finds the name on the screen, in capitals or not (ModTexts.FoundByShownName).
$find = $mod.GetType('TiengViet.ModTexts').GetMethod('FoundByShownName', $any)
function Finds($lang, $name, $query, $want) {
    $entry.Value = [Enum]::Parse($langType, $lang)
    $call = [object[]]@([object[]]@($name, $query), $false); [void]$find.Invoke($null, $call)
    $script:checks++; if ($call[1] -ne $want) { $script:fail++; Write-Host "FAIL [$lang] search '$query' in '$name' -> $($call[1])" }
}
Row 'Floating Market' 'Floating Market' 'Chợ nổi' '水上市场' '水上市場'
Finds Vietnamese 'Floating Market' 'CHỢ NỔI ' $true
Finds Vietnamese 'Floating Market' 'phố' $false
Finds ChineseTraditional '水上市场' '市場' $true
Finds English '水上市场' 'market' $true
Finds GameDefault 'Floating Market' 'chợ' $false
Finds Vietnamese 'Unrelated' 'chợ' $false
if ($fail) { Write-Host "$fail FAILED"; exit 1 } else { Write-Host "ShownTexts: $script:checks checks passed." }
