<#
    Checks the built SlotPicker against the installed game.

    The compiler checks everything SlotPicker calls directly. What it cannot check is what Harmony
    and AccessTools look up by name at runtime: patch target methods, the parameter names patch
    methods bind to (a wrong one makes Harmony throw and the plugin unpatch itself), the plugin its
    intro patch orders itself after, and private fields read by name. Each of those is asserted
    here, along with the plugin GUID and the language table built into the DLL.

    Run it after SlotPicker\build.cmd (which installs into the game):
        powershell -NoProfile -File tests\CheckSlotPicker.ps1
    or point it at another build with -PluginPath.
#>
param(
    [string]$GameDir = 'E:\Steam\steamapps\common\Overcooked! 2',
    [string]$PluginPath = ''
)
$ErrorActionPreference = 'Stop'
if (-not $PluginPath) { $PluginPath = Join-Path $GameDir 'BepInEx\plugins\SlotPicker\SlotPicker.dll' }
Add-Type -Path (Join-Path $GameDir 'BepInEx\core\Mono.Cecil.dll')
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.RemoveSearchDirectory('.')
$resolver.RemoveSearchDirectory('bin')
$resolver.AddSearchDirectory((Join-Path $GameDir 'Overcooked2_Data\Managed'))
$resolver.AddSearchDirectory((Join-Path $GameDir 'BepInEx\core'))
$reader = New-Object Mono.Cecil.ReaderParameters
$reader.AssemblyResolver = $resolver
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $PluginPath).Path, $reader)
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly(
    (Join-Path $GameDir 'Overcooked2_Data\Managed\Assembly-CSharp.dll'), $reader)
try {
    $failed = @()
    $checked = 0

    # --- everything the mod compiles against exists in the shipped runtime --------------------
    $references = @($assembly.MainModule.GetTypeReferences()) + @($assembly.MainModule.GetMemberReferences())
    foreach ($reference in $references) {
        if ($reference -isnot [Mono.Cecil.TypeReference] -and
            $reference -isnot [Mono.Cecil.MethodReference] -and
            $reference -isnot [Mono.Cecil.FieldReference]) { continue }
        try {
            if (-not $reference.Resolve()) { $failed += "Missing runtime reference: $($reference.FullName)" }
            else { $checked++ }
        } catch { $failed += "Cannot resolve $($reference.FullName): $($_.Exception.Message)" }
    }

    $corlib = $assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'mscorlib' | Select-Object -First 1
    if ($corlib -and $corlib.Version.Major -ge 4) {
        $failed += "SlotPicker references mscorlib $($corlib.Version); the game runs the 2.0 profile (use build.cmd)"
    } else { $checked++ }

    # Never a reference to ChefSkills: the two only meet through the AppDomain slot.
    if ($assembly.MainModule.AssemblyReferences | Where-Object Name -eq 'ChefSkills') {
        $failed += 'SlotPicker references ChefSkills; it must work without it'
    } else { $checked++ }

    # --- what BepInEx needs to load the plugin ------------------------------------------------
    $plugin = $assembly.MainModule.GetType('SlotPicker.Plugin')
    if (-not $plugin) { $failed += 'Missing SlotPicker.Plugin' }
    else {
        $checked++
        $attribute = $plugin.CustomAttributes |
            Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' } | Select-Object -First 1
        if (-not $attribute) { $failed += 'SlotPicker.Plugin has no [BepInPlugin]' }
        elseif ($attribute.ConstructorArguments[0].Value -ne 'com.manhl.overcooked2.slotpicker') {
            $failed += "[BepInPlugin] GUID is '$($attribute.ConstructorArguments[0].Value)', the installer expects com.manhl.overcooked2.slotpicker"
        } else { $checked++ }
        $hard = $plugin.CustomAttributes | Where-Object {
            $_.AttributeType.FullName -eq 'BepInEx.BepInDependency' -and
            -not ($_.ConstructorArguments.Count -ge 2 -and ([int]$_.ConstructorArguments[1].Value -band 2))
        }
        if ($hard) { $failed += 'SlotPicker.Plugin has a hard [BepInDependency]; it needs no other plugin' }
        else { $checked++ }
        foreach ($name in 'Awake', 'Update') {
            if (-not ($plugin.Methods | Where-Object { $_.Name -eq $name -and $_.Parameters.Count -eq 0 })) {
                $failed += "SlotPicker.Plugin has no $name(); Unity would never call it"
            } else { $checked++ }
        }
    }

    # --- the language table -------------------------------------------------------------------
    if (-not ($assembly.MainModule.Resources | Where-Object Name -eq 'SlotPicker.lang.tsv')) {
        $failed += 'SlotPicker.lang.tsv is not built into the DLL (Lang.cs loads it by that name)'
    } else { $checked++ }

    # --- every Harmony patch binds to a real method with matching parameter names --------------
    $patchKinds = @{ 'Prefix' = 'HarmonyLib.HarmonyPrefix'; 'Postfix' = 'HarmonyLib.HarmonyPostfix'
                     'Finalizer' = 'HarmonyLib.HarmonyFinalizer'; 'Transpiler' = 'HarmonyLib.HarmonyTranspiler' }
    $patchClasses = 0
    $introAfterChefSkills = $false
    foreach ($type in $assembly.MainModule.Types) {
        $patch = $type.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' } |
            Select-Object -First 1
        if (-not $patch -or $patch.ConstructorArguments.Count -lt 2) { continue }
        $patchClasses++
        $targetType = $patch.ConstructorArguments[0].Value.Resolve()
        $methodName = $patch.ConstructorArguments[1].Value
        $candidates = @($targetType.Methods | Where-Object { $_.Name -eq $methodName })
        if ($candidates.Count -ne 1) {
            $failed += "$($type.Name): patch target $($targetType.FullName).$methodName matches $($candidates.Count) methods (need exactly 1)"
            continue
        }
        $target = $candidates[0]
        $checked++
        $targetParams = @($target.Parameters | ForEach-Object Name)

        $found = 0
        foreach ($method in $type.Methods) {
            $isPatch = $patchKinds.ContainsKey($method.Name) -or
                ($method.CustomAttributes | Where-Object { $patchKinds.Values -contains $_.AttributeType.FullName })
            if (-not $isPatch) { continue }
            $found++
            if ($targetType.Name -eq 'LevelIntroFlowroutine' -and ($method.CustomAttributes | Where-Object {
                    $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyAfter' -and
                    @($_.ConstructorArguments[0].Value | ForEach-Object { $_.Value }) -contains 'com.manhl.overcooked2.chefskills' })) {
                $introAfterChefSkills = $true
            }
            foreach ($parameter in $method.Parameters) {
                $name = $parameter.Name
                if ($name -eq '__result' -and $target.ReturnType.FullName -eq 'System.Void') {
                    $failed += "$($type.Name).$($method.Name): __result on a void method"
                } elseif ($name.StartsWith('__')) {
                    if (@('__instance', '__state', '__result', '__exception') -notcontains $name) {
                        $failed += "$($type.Name).$($method.Name): unknown injected parameter $name"
                    } elseif ($name -eq '__instance' -and $target.IsStatic) {
                        $failed += "$($type.Name).$($method.Name): __instance on static $methodName"
                    } else { $checked++ }
                } elseif ($targetParams -notcontains $name) {
                    $failed += "$($type.Name).$($method.Name): parameter '$name' is not on $($targetType.Name).$methodName($($targetParams -join ', '))"
                } else { $checked++ }
            }
        }
        if ($found -eq 0) { $failed += "$($type.Name) has [HarmonyPatch] but no patch methods" }
    }
    if ($patchClasses -ne 5) {
        $failed += "Expected 5 patch classes (record spots, level intro, pause block, emote block, network packets), found $patchClasses"
    }
    # The spot screen must wrap ChefSkills' wrapper, so it runs first.
    if (-not $introAfterChefSkills) { $failed += 'The LevelIntroFlowroutine.Run postfix is not [HarmonyAfter("com.manhl.overcooked2.chefskills")]' }
    else { $checked++ }

    # --- private members reached by name -----------------------------------------------------
    $byName = @{
        'PauseMenuManager'                  = @('m_startButtons')
        'CompetitiveKitchenLoaderManager'   = @('m_redPlayersInScene')
        'Team17.Online.SteamOnlineMultiplayerSessionCoordinator' = @('m_lobbyId')
    }
    foreach ($typeName in $byName.Keys) {
        $type = $game.MainModule.GetType($typeName)
        foreach ($name in $byName[$typeName]) {
            if (-not $type -or -not ($type.Fields | Where-Object Name -eq $name)) { $failed += "Missing field read by name: $typeName.$name" }
            else { $checked++ }
        }
    }

    if ($failed.Count) { throw ($failed -join [Environment]::NewLine) }
    Write-Host "PASS: $checked checks ($patchClasses Harmony patches) against the shipped game runtime."
} finally {
    $game.Dispose()
    $assembly.Dispose()
    $resolver.Dispose()
}
