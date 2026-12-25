<#
    Checks the built TiengViet against the installed game.

    The compiler catches renames in what the mod calls directly. What it cannot catch is what is
    reached by name at runtime - Harmony patch targets and the private fields read by reflection -
    so each of those is asserted here, along with the plugin GUID (the config file is named after
    it) and the translation table built into the DLL.

    Run it after TiengViet\build.cmd:
        powershell -NoProfile -File tests\CheckTiengViet.ps1
#>
param(
    [string]$GameDir = 'E:\Steam\steamapps\common\Overcooked! 2',
    [string]$PluginPath = (Join-Path $PSScriptRoot '..\dist\TiengViet.dll')
)
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $GameDir 'BepInEx\core\Mono.Cecil.dll')
$managed = Join-Path $GameDir 'Overcooked2_Data\Managed'
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.RemoveSearchDirectory('.')
$resolver.RemoveSearchDirectory('bin')
$resolver.AddSearchDirectory($managed)
$resolver.AddSearchDirectory((Join-Path $GameDir 'BepInEx\core'))
$reader = New-Object Mono.Cecil.ReaderParameters
$reader.AssemblyResolver = $resolver
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path, $reader)
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'Assembly-CSharp.dll'), $reader)
$ui = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'UnityEngine.UI.dll'), $reader)
$failed = @()
$checked = 0

# --- everything the mod compiles against still exists -------------------------------------
foreach ($reference in @($assembly.MainModule.GetTypeReferences()) + @($assembly.MainModule.GetMemberReferences())) {
    if ($reference -isnot [Mono.Cecil.TypeReference] -and $reference -isnot [Mono.Cecil.MethodReference] -and
        $reference -isnot [Mono.Cecil.FieldReference]) { continue }
    try {
        if (-not $reference.Resolve()) { $failed += "Missing runtime reference: $($reference.FullName)" } else { $checked++ }
    } catch { $failed += "Cannot resolve $($reference.FullName): $($_.Exception.Message)" }
}

# --- what is reached by name ------------------------------------------------------------------
function Find-Type($module, $name) {
    $type = $module.MainModule.GetType($name)
    if (-not $type) { $script:failed += "Missing type $name" }
    return $type
}
function Assert-Field($module, $typeName, $field) {
    $type = Find-Type $module $typeName
    if ($type -and -not ($type.Fields | Where-Object { $_.Name -eq $field })) { $script:failed += "Missing field $typeName.$field" }
    else { $script:checked++ }
}
function Assert-Method($module, $typeName, $method, $parameters) {
    $type = Find-Type $module $typeName
    if (-not $type) { return }
    $found = $type.Methods | Where-Object {
        $_.Name -eq $method -and ($parameters -eq $null -or
            (($_.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ',') -eq $parameters)
    }
    if (-not $found) { $script:failed += "Missing method $typeName.$method($parameters)" } else { $script:checked++ }
}

Assert-Method $game 'Localization' 'Get' 'System.String,System.String&,LocToken[]'   # LocalizationGet
Assert-Method $game 'Localization' 'GetLanguage' ''                                  # LanguageGet
Assert-Method $game 'Localization' 'CheckForMarkup' $null                            # button markers in vi.tsv
Assert-Field  $game 'T17Text' 'm_TextProcessors'                                      # Refresh: has it started?
Assert-Field  $game 'LocalisedText' 'm_tag'                                           # Refresh
Assert-Field  $game 'BaseUIOption`1' 'm_OptionType'                                   # LanguageRow
Assert-Field  $game 'BaseUIOption`1' 'm_Option'
Assert-Field  $game 'SelectorOption' 'm_LocalizeOption'
Assert-Method $game 'T17ScrollView' 'SingleTimeInitialize' ''                         # LanguageRow patch
Assert-Field  $game 'FrontendOptionsMenu' 'm_ScrollView'
Assert-Method $ui 'UnityEngine.UI.Text' 'set_text' 'System.String'                    # HeaderFont patches
Assert-Method $ui 'UnityEngine.UI.Text' 'OnEnable' ''
Assert-Method $ui 'UnityEngine.UI.Text' 'OnPopulateMesh' 'UnityEngine.UI.VertexHelper'
Assert-Method $ui 'UnityEngine.UI.InputField' 'get_textComponent' '' # ShownTexts.Typed
# ShownTexts: IMGUI's internal choke point, the constructor the others call, and the text
# fields whose content must be left alone.
$imgui = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed 'UnityEngine.IMGUIModule.dll'), $reader)
Assert-Method $imgui 'UnityEngine.GUIContent' 'Temp' 'System.String'
Assert-Method $imgui 'UnityEngine.GUIContent' 'Temp' 'System.String,System.String'
Assert-Method $imgui 'UnityEngine.GUIContent' '.ctor' 'System.String,UnityEngine.Texture,System.String'
foreach ($m in 'TextField', 'TextArea', 'PasswordField', 'DoTextField') {
    Assert-Method $imgui 'UnityEngine.GUI' $m $null
}
Assert-Method $imgui 'UnityEngine.GUILayout' 'DoTextField' $null

# --- plugin identity and the table ------------------------------------------------------------
$plugin = $assembly.MainModule.GetType('TiengViet.Plugin')
$attribute = if ($plugin) { $plugin.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' } | Select-Object -First 1 }
if (-not $attribute) { $failed += 'TiengViet.Plugin has no [BepInPlugin]' }
elseif ($attribute.ConstructorArguments[0].Value -ne 'com.manhl.overcooked2.tiengviet') {
    $failed += "GUID is '$($attribute.ConstructorArguments[0].Value)', expected com.manhl.overcooked2.tiengviet"
} else { $checked++ }

$resource = $assembly.MainModule.Resources | Where-Object { $_.Name -eq 'TiengViet.vi.tsv' }
if (-not $resource) { $failed += 'vi.tsv is not built into the DLL' }
else {
    $text = [Text.Encoding]::UTF8.GetString($resource.GetResourceData())
    $rows = @($text -split "`n" | Where-Object { $_ -and -not $_.StartsWith('#') })
    $bad = @($rows | Where-Object { ($_ -split "`t").Count -ne 3 })
    if ($rows.Count -lt 1300) { $failed += "vi.tsv has only $($rows.Count) rows" } else { $checked++ }
    if ($bad.Count) { $failed += "vi.tsv has $($bad.Count) rows without exactly 3 cells, e.g. $($bad[0])" } else { $checked++ }
}

$resource = $assembly.MainModule.Resources | Where-Object { $_.Name -eq 'TiengViet.mods.tsv' }
if (-not $resource) { $failed += 'mods.tsv is not built into the DLL' }
else {
    $text = [Text.Encoding]::UTF8.GetString($resource.GetResourceData())
    $rows = @($text -split "`n" | Where-Object { $_ -and -not $_.StartsWith('#') })
    $rows = @($rows | ForEach-Object { $_.TrimEnd("`r") })
    $bad = @($rows | Where-Object { $cells = $_ -split "`t"; $cells.Count -ne 6 -or -not $cells[3] -or -not $cells[2] -or
        @('ModSettings', 'HostTools', 'Setting', 'Text') -notcontains $cells[0] })
    if ($rows.Count -lt 600) { $failed += "mods.tsv has only $($rows.Count) rows" } else { $checked++ }
    if ($bad.Count) { $failed += "mods.tsv has $($bad.Count) bad rows, e.g. $($bad[0])" } else { $checked++ }
    # Text and Setting rows match by their shown words (Key, else English): one row each, and
    # a Text pattern's {0}..{9} are the same in every column, with 3 fixed letters at an end.
    $holes = { param($s) (([regex]::Matches($s, '\{\d\}') | ForEach-Object { $_.Value } | Sort-Object -Unique) -join ',') }
    foreach ($kind in 'ModSettings', 'HostTools', 'Text', 'Setting') {
        $shown = @($rows | Where-Object { $_.StartsWith("$kind`t") } | ForEach-Object {
            $cells = $_ -split "`t"; if ($cells[1]) { $cells[1] } else { $cells[2] } })
        $twice = @($shown | Group-Object -CaseSensitive | Where-Object { $_.Count -gt 1 })
        if ($twice.Count) { $failed += "mods.tsv has $($twice.Count) $kind texts twice, e.g. $($twice[0].Name)" } else { $checked++ }
    }
    foreach ($row in @($rows | Where-Object { $_.StartsWith("Text`t") })) {
        $cells = $row -split "`t"
        $source = if ($cells[1]) { $cells[1] } else { $cells[2] }
        $set = & $holes $source
        if (-not $set) { continue }
        if ((& $holes $cells[2]) -ne $set -or (& $holes $cells[3]) -ne $set) { $failed += "mods.tsv Text row has different {n} per column: $row"; continue }
        $first = [regex]::Match($source, '\{\d\}').Index
        $last = [regex]::Matches($source, '\{\d\}') | Select-Object -Last 1
        if ($first + ($source.Length - $last.Index - 3) -lt 3) { $failed += "mods.tsv Text pattern has under 3 fixed letters at its ends: $row" } else { $checked++ }
    }
}

# The template for the game's title font with Vietnamese letters (GameTitleFont.cs): LZ4 with
# its size first, unpacking to a bundle with room for the font.
$resource = $assembly.MainModule.Resources | Where-Object { $_.Name -eq 'TiengViet.title.bundle.lz4' }
if (-not $resource) { $failed += 'title.bundle.lz4 is not built into the DLL' }
else {
    $data = $resource.GetResourceData()
    $size = [BitConverter]::ToInt32($data, 0)
    if ($size -lt 400000 -or $size -gt 2000000) { $failed += "title.bundle.lz4 unpacks to $size bytes" } else { $checked++ }
}

# The title font is made on the player's PC, so make it here from the installed game: find
# Naughty Squirrel in the game's font bundle and add the Vietnamese letters.
$bundle22 = Join-Path $GameDir 'Overcooked2_Data\StreamingAssets\Windows\bundle22'
if (Test-Path -LiteralPath $bundle22) {
    try {
        $searchDirs = @($managed, (Join-Path $GameDir 'BepInEx\core'))
        [AppDomain]::CurrentDomain.add_AssemblyResolve({
            param($sender, $e)
            $file = (New-Object Reflection.AssemblyName $e.Name).Name + '.dll'
            foreach ($dir in $searchDirs) {
                $path = Join-Path $dir $file
                if (Test-Path -LiteralPath $path) { return [Reflection.Assembly]::LoadFrom($path) }
            }
            return $null
        }.GetNewClosure())
        $mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $PluginPath).Path))
        $any = [Reflection.BindingFlags]'Static, NonPublic, Public'
        $font = $mod.GetType('TiengViet.GameTitleFont+Bundles').GetMethod('FindFont', $any).Invoke($null, [object[]]@([string]$bundle22, 'Naughty Squirrel'))
        if (-not $font) { $failed += 'Naughty Squirrel is not in the game''s bundle22 any more' }
        else {
            $call = [object[]]@($font, 0)
            $built = $mod.GetType('TiengViet.VietGlyphs').GetMethod('Build', $any).Invoke($null, $call)
            if ($call[1] -ne 94) { $failed += "The title font got $($call[1]) Vietnamese letters, expected 94" } else { $checked++ }
            if ($built.Length -gt 384 * 1024) { $failed += "The title font is $($built.Length) bytes, more than its 384 KB room" } else { $checked++ }
        }
    } catch {
        $inner = $_.Exception
        while ($inner.InnerException) { $inner = $inner.InnerException }
        $failed += "Could not make the title font: $($inner.Message)"
    }
}

# --- other mods' text tables (only checked when that mod is installed) -----------------------
$plugins = Join-Path $GameDir 'BepInEx\plugins'
$modSettings = Get-ChildItem $plugins -Recurse -Filter 'OC2ModSettings.dll' | Select-Object -First 1
if ($modSettings) {
    $ms = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($modSettings.FullName, $reader)
    Assert-Method $ms 'OC2ModSettings.Texts' 'Resolve' $null                  # ModTexts.ModSettingsText
    if ($ms.MainModule.GetType('OC2ModSettings.TranslationCatalog')) {        # 1.4 and later
        Assert-Method $ms 'OC2ModSettings.TranslationCatalog' 'Resolve' $null  # ModTexts.SettingText
        Assert-Method $ms 'OC2ModSettings.NativeUi' 'Label' 'UnityEngine.Transform,System.String' # ModTexts.ChoiceText
    } else {
        Assert-Method $ms 'OC2ModSettings.EntryMetadata' 'Read' $null         # ModTexts.SettingNames
        Assert-Method $ms 'OC2ModSettings.RegisteredAction' 'Metadata' ''
        foreach ($f in 'Name', 'Category', 'Description') { Assert-Field $ms 'OC2ModSettings.EntryMetadata' $f }
    }
    Assert-Field  $ms 'OC2ModSettings.NativePage' 'language'                   # ModTexts.Relabel
    Assert-Field  $ms 'OC2ModSettings.NativeEntry' 'language'
    Assert-Field  $ms 'OC2ModSettings.ModSettingsPlugin' 'Instance'
    Assert-Field  $ms 'OC2ModSettings.ModSettingsPlugin' 'Catalog'
    Assert-Field  $ms 'OC2ModSettings.ModSettingsPlugin' 'entry'
    Assert-Method $ms 'OC2ModSettings.ConfigCatalog' 'Invalidate' ''
    Assert-Method $ms 'OC2ModSettings.NativeFontLease' 'Keep' 'UnityEngine.Font' # HeaderFont.GameFontFirst
}
$hud = Get-ChildItem $plugins -Recurse -Filter 'OC2HudCustomization.dll' | Select-Object -First 1
if ($hud) {
    $hc = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($hud.FullName, $reader)
    Assert-Method $hc 'OC2HudCustomization.HudNativeAssets' 'KeepFont' 'UnityEngine.Font' # HeaderFont.GameFontFirst
}
# The two level searches (ModTexts.FoundByShownName)
$searchTool = Get-ChildItem $plugins -Recurse -Filter 'OC2DIYLevelSearchTool.dll' | Select-Object -First 1
if ($searchTool) {
    $se = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($searchTool.FullName, $reader)
    Assert-Method $se 'OC2DIYLevelSearchTool.SearchState' 'Contains' 'System.String'
    Assert-Field  $se 'OC2DIYLevelSearchTool.SearchState' 'Query'
}
$sorting = Get-ChildItem $plugins -Recurse -Filter 'OC2DIYLevel-ExperienceOptimization*.dll' | Select-Object -First 1
if ($sorting) {
    $so = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($sorting.FullName, $reader)
    Assert-Method $so 'OC2DIYLevelSorting.SearchMatcher' 'Matches' 'System.String,System.String'
}
$viewer = Get-ChildItem $plugins -Recurse -Filter 'Overcooked2RecipeViewer.dll' | Select-Object -First 1
if ($viewer) {
    $rv = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($viewer.FullName, $reader)
    Assert-Method $rv 'Overcooked2RecipeViewer.RecipeUiText' 'Text' $null      # ModTexts.RecipeUnnamed
    foreach ($f in 'MovedRecipe', 'CreatedRow') { Assert-Field $rv 'Overcooked2RecipeViewer.UiTextKey' $f }
    foreach ($t in 'Moved the recipe.', 'Created a new row for the recipe.') { if ($rows -like "Text`t`t$t`t*") { $checked++ } else { $failed += "mods.tsv has no row for '$t'" } }
}
# Arcade MOD (HostTools): its names are scrambled, so its text table is found by type (ModTexts.FindHostTools).
$hostTools = Get-ChildItem $plugins -Recurse -Filter 'HostUtilities.dll' | Sort-Object FullName -Descending | Select-Object -First 1
if ($hostTools) {
    $hu = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($hostTools.FullName, $reader)
    $table = 'System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.Dictionary`2<System.String,System.String>>'
    if (@($hu.MainModule.GetTypes() | ForEach-Object { $_.Fields } | Where-Object { $_.IsStatic -and $_.FieldType.FullName -eq $table }).Count) { $checked++ }
    else { $failed += "HostUtilities.dll has no static text table any more" }
}

if ($failed.Count) {
    $failed | ForEach-Object { Write-Host "FAIL $_" -ForegroundColor Red }
    exit 1
}
Write-Host "TiengViet: $checked checks passed." -ForegroundColor Green
