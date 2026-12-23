# Windows port of run.sh. Builds ChefBots, ChefCam and BotProbe and lets the bots play a kitchen (SCENE, BOTS, LEVELBOTS,
# SECONDS, MAP, RAYS, FIRE, LIST from the environment) in a private copy of the game, .tools\oc2-probe-game in the main
# checkout (-2 and -3 beside it when runs overlap), refreshed from the Steam install each run. The player's own game, plugins,
# saves and settings are only read, so they can play while a probe runs. A copy runs on a hidden desktop (never on screen,
# never focused), muted, in a 640x360 window at the lowest quality, under its own product name (saves in
# LocalLow\Team17\OC2BotProbe, OC2BotProb2..., settings under the same name in HKCU\Software\Team17). It runs as
# Overcooked! 2 for Steam (the exe's Steam DRM allows no other app id).
# Logs and screenshots go to .tools\chefbots-work\probe-out\. Steam must be running. Usage: powershell -File run.ps1 [limitSeconds]
# With -Set <level set> [-Steps <file>] it tries that set of CustomLevels instead, as CustomLevels/probe/run.sh does on a Mac:
# LevelProbe carries out the steps, results go to CustomLevels\shots\ and CustomLevels\last-log.txt.
param([int]$Limit = 420, [string]$Set, [string]$Steps)
$ErrorActionPreference = 'Stop'
$P = $PSScriptRoot; $Mod = Split-Path $P; $Repo = Split-Path (Split-Path $Mod); $Work = Join-Path $Repo '.tools\chefbots-work'
$Tester = 'BotProbe'; $Source = Join-Path $P 'BotProbe.cs'
if ($Set) {
    $Levels = Join-Path (Split-Path $Mod) 'CustomLevels'; $SetDir = Join-Path $Levels $Set
    [Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'   # the copying, the compiler and the game inherit it
    $Work = Join-Path (Split-Path $Mod) '.tools\levelprobe'; $Tester = 'LevelProbe'; $Source = Join-Path $Levels 'probe\Probe.cs'
    if (-not $Steps) { $Steps = Join-Path $Levels 'probe\steps.txt' }
    if (-not (Test-Path (Join-Path $SetDir "info_$Set"))) { throw "no built set in $SetDir" }
    $Steps = (Resolve-Path -LiteralPath $Steps).ProviderPath
}
$Main = $env:GAME_DIR   # the player's install: only read
if (-not $Main) {
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamPath -replace '/', '\'
    $libs = @($steam) + ([regex]::Matches((Get-Content -Raw (Join-Path $steam 'steamapps\libraryfolders.vdf')), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' })
    $Main = $libs | ForEach-Object { Join-Path $_ 'steamapps\common\Overcooked! 2' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'Overcooked2.exe') } | Select-Object -First 1
}
if (-not $Main) { throw 'Overcooked! 2 not found; set GAME_DIR' }
$env:GAME_DIR = $Main   # the builds only read its assemblies
$common = cmd /c "git -C `"$P`" rev-parse --path-format=absolute --git-common-dir 2>nul"
$Shared = Join-Path $(if ($common) { Split-Path $common } else { $Repo }) '.tools'   # one copy for the main checkout and every worktree
$Seed = Join-Path $Shared 'oc2-probe-seed'

if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { throw 'start Steam first (the game needs it)' }

New-Item -ItemType Directory -Force $Work | Out-Null
$env:TEMP = $env:TMP = Join-Path $Work 'tmp'   # build.cmd compiles in %TEMP%: a run from another checkout must not swap DLLs with this one
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
if (-not $Set) { foreach ($build in @(@{ Dir = $Mod; Out = 'out' }, @{ Dir = (Join-Path (Split-Path $Mod) 'ChefCam'); Out = 'chefcam-out' })) {   # ChefCam with its bot filter
    $env:OC2_BUILD_OUT = Join-Path $Work $build.Out
    cmd /c "`"$(Join-Path $build.Dir 'build.cmd')`"" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "build failed: $($build.Dir)" }
} }
Remove-Item Env:OC2_BUILD_OUT -ErrorAction SilentlyContinue
$M = Join-Path $Main 'Overcooked2_Data\Managed'; $C = Join-Path $Main 'BepInEx\core'
$refs = Get-ChildItem $M -Filter *.dll | Where-Object { $_.Name -notin 'Mono.Security.dll', 'GalaxyCSharp.dll' } | ForEach-Object { "/r:$($_.FullName)" }
$probeDll = Join-Path $Work "$Tester.dll"
Remove-Item $probeDll -ErrorAction SilentlyContinue
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib+ /target:library /langversion:5 "/out:$probeDll" @refs "/r:$C\BepInEx.dll" "/r:$C\0Harmony.dll" $Source | Select-String 'error' | Select-Object -First 20
if (-not (Test-Path $probeDll)) { throw "$Tester build failed" }

$Lock = $null
for ($i = 0; ; $i++) {   # built first, then wait: whichever waiting run sees a copy free first takes it at once
    foreach ($k in 1..3) {   # copies that may play at once
        $G = Join-Path $Shared ('oc2-probe-game' + $(if ($k -gt 1) { "-$k" }))
        New-Item -ItemType Directory -Force $G | Out-Null
        $busy = Get-Process Overcooked2 -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$G\*" }   # the player's own game never counts
        if ($busy -and -not $env:FORCE) { continue }
        try { New-Item -ItemType File (Join-Path $G '.probe-lock') -Value "chefbots probe $(Get-Date)" -Force:([bool]$env:FORCE) -ErrorAction Stop | Out-Null; $Lock = Join-Path $G '.probe-lock'; break } catch { }   # fails while another run holds it
    }
    if ($Lock) { break }
    if ($i -eq 720) { throw "every probe copy was busy for 30 min, or killed probes left their .probe-lock behind: abort" }
    Start-Sleep -Milliseconds 2500
}
$Name = if ($k -gt 1) { "OC2BotProb$k" } else { 'OC2BotProbe' }   # the copy's product name, as long as Overcooked2: its saves and settings are its own
$Plugins = Join-Path $G 'BepInEx\plugins'; $Probe = Join-Path $G 'BepInEx\probe'
$Save = Join-Path $env:USERPROFILE "AppData\LocalLow\Team17\$Name"; $Prefs = "HKCU\Software\Team17\$Name"
$game = $null
try {
    # the player's install minus what costs or reaches out (GraphicsPlus, OptiScaler, Mod Updater); the copy's own files stay
    robocopy $Main $G /MIR "/MT:$(if ($Set) { 2 } else { 16 })" /R:1 /W:1 /NFL /NDL /NJH /NJS /NP `
        /XD (Join-Path $Main 'BepInEx\plugins\GraphicsPlus') (Join-Path $Main 'BepInEx\plugins\ModUpdater') (Join-Path $Main 'BepInEx\cache') (Join-Path $Main 'OptiScaler') $Probe (Join-Path $Plugins $Tester) `
        /XF dxgi.dll OptiScaler.ini Remove_OptiScaler.bat setup_windows.bat steam_appid.txt LogOutput.log .probe-lock globalgamemanagers globalgamemanagers.orig | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "could not refresh the probe copy from $Main (robocopy $LASTEXITCODE)" }
    $ggm = Join-Path $G 'Overcooked2_Data\globalgamemanagers'; $orig = "$ggm.orig"; $src = Join-Path $Main 'Overcooked2_Data\globalgamemanagers'
    $latin = [Text.Encoding]::GetEncoding(28591)   # bytes as chars, one to one
    $z = [string][char]0
    if (-not (Test-Path $ggm) -or -not (Test-Path $orig) -or (Get-FileHash $src).Hash -ne (Get-FileHash $orig).Hash) {   # first run or a game update
        Copy-Item $src $orig -Force
        $b = [IO.File]::ReadAllBytes($orig); $s = $latin.GetString($b)
        $pat = [string][char]6 + $z * 3 + 'Team17' + $z * 2 + [char]11 + $z * 3 + 'Overcooked2'
        $at = $s.IndexOf($pat, [StringComparison]::Ordinal)
        if ($at -lt 0 -or $s.IndexOf($pat, $at + 1, [StringComparison]::Ordinal) -ge 0) { throw 'the product name in globalgamemanagers moved: run.ps1 needs updating for this game version' }
        $latin.GetBytes($Name).CopyTo($b, $at + 16)
        [IO.File]::WriteAllBytes($ggm, $b)
    }
    if ($latin.GetString([IO.File]::ReadAllBytes($ggm)).IndexOf('Team17' + $z * 2 + [char]11 + $z * 3 + $Name, [StringComparison]::Ordinal) -lt 0) {
        throw "the probe copy isn't renamed, so it would write the player's saves: delete $G and run again"
    }
    Set-Content (Join-Path $G 'steam_appid.txt') '728880' -NoNewline   # started outside Steam: without it the game hands the launch back to Steam

    if (-not (Test-Path (Join-Path $Seed 'prefs.reg'))) {   # once: the player's save and settings as the copy's starting point
        New-Item -ItemType Directory -Force (Join-Path $Seed 'save') | Out-Null
        robocopy (Join-Path $env:USERPROFILE 'AppData\LocalLow\Team17\Overcooked2') (Join-Path $Seed 'save') /E /XD Crashes Unity /XF output_log.txt /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw 'could not copy the save for the probe copy' }
        cmd /c "reg export `"HKCU\Software\Team17\Overcooked2`" `"$Seed\user.reg`" /y >nul 2>&1"
        if ($LASTEXITCODE -ne 0) { throw 'could not read the game settings for the probe copy' }
        (Get-Content (Join-Path $Seed 'user.reg')) -replace '\\Team17\\Overcooked2(?=[\]\\])', '\Team17\OC2BotProbe' | Set-Content (Join-Path $Seed 'prefs.reg') -Encoding Unicode
        if (Select-String -LiteralPath (Join-Path $Seed 'prefs.reg') -Pattern '\Team17\Overcooked2' -SimpleMatch -Quiet) { Remove-Item (Join-Path $Seed 'prefs.reg'); throw 'the copied settings still name the player''s key' }
        Remove-Item (Join-Path $Seed 'user.reg')
    }
    robocopy (Join-Path $Seed 'save') $Save /MIR /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null   # every run starts from the same save
    if ($LASTEXITCODE -ge 8) { throw "could not reset the probe's save in $Save" }
    $reg = Join-Path $Seed "prefs-$Name.reg"   # the seed's settings under this copy's name
    (Get-Content (Join-Path $Seed 'prefs.reg')) -replace '\\Team17\\OC2BotProbe(?=[\]\\])', "\Team17\$Name" | Set-Content $reg -Encoding Unicode
    cmd /c "reg delete `"$Prefs`" /f >nul 2>&1"
    cmd /c "reg import `"$reg`" >nul 2>&1"
    if ($LASTEXITCODE -ne 0) { throw "could not reset the probe's settings in $Prefs" }

    New-Item -ItemType Directory -Force (Join-Path $Plugins $Tester) | Out-Null
    if (Test-Path $Probe) { Remove-Item -Recurse -Force $Probe }   # the last run's screenshots
    New-Item -ItemType Directory -Force $Probe | Out-Null
    Copy-Item $probeDll (Join-Path $Plugins $Tester) -Force
    if ($Set) {
        if (-not (Test-Path (Join-Path $Plugins 'OC2DIYLevel\levels'))) { throw 'the game has no OC2DIYLevel pack' }
        robocopy $SetDir (Join-Path $Plugins "OC2DIYLevel\levels\$Set") /MIR /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "could not copy $Set into the probe copy" }
        Copy-Item -LiteralPath $Steps (Join-Path $Probe 'steps.txt')
    }
    else {
        New-Item -ItemType Directory -Force (Join-Path $Plugins 'ChefBots') | Out-Null
        Copy-Item (Join-Path $Work 'out\ChefBots.dll') (Join-Path $Plugins 'ChefBots') -Force
        if (Test-Path (Join-Path $Plugins 'ChefCam')) { Copy-Item (Join-Path $Work 'chefcam-out\ChefCam.dll') (Join-Path $Plugins 'ChefCam\ChefCam.dll') -Force }
        $env:CHEFBOTS_TRACE = '1'; $env:CHEFBOTS_PROBE = '1'
    }
    $log = Join-Path $G 'BepInEx\LogOutput.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    Add-Type -TypeDefinition @'
using System; using System.ComponentModel; using System.Runtime.InteropServices; using System.Text;
public static class ProbeDesktop   // starts the game on a desktop of its own: never shown, never in front of the player's windows
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo { public int cb; public string reserved, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, reserved2; public IntPtr reserved3, stdin, stdout, stderr; }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process, thread; public int pid, tid; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desk);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder line, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref StartupInfo si, out ProcessInfo pi);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr d, EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    static IntPtr desk;
    public static int Start(string exe, string args, string dir)
    {
        desk = CreateDesktop("ChefBotsProbe", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);   // GENERIC_ALL; opens it if it exists
        if (desk == IntPtr.Zero) throw new Win32Exception();
        StartupInfo si = new StartupInfo(); si.cb = Marshal.SizeOf(si); si.desktop = "WinSta0\\ChefBotsProbe";
        si.flags = 1; si.show = 7;   // STARTF_USESHOWWINDOW, SW_SHOWMINNOACTIVE
        ProcessInfo pi;
        if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, dir, ref si, out pi)) throw new Win32Exception();
        CloseHandle(pi.thread); CloseHandle(pi.process);
        return pi.pid;
    }
    // Alone on its desktop the game counts as focused and would read the player's gamepads; told it lost the focus,
    // it ignores them as it does in any background window (its input checks Application.isFocused).
    public static int Blur(int pid)
    {
        int n = 0;
        EnumDesktopWindows(desk, (h, l) => {
            uint p; GetWindowThreadProcessId(h, out p); StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64);
            if (p == pid && c.ToString() == "UnityWndClass") { PostMessage(h, 0x06, IntPtr.Zero, IntPtr.Zero); PostMessage(h, 0x1C, IntPtr.Zero, IntPtr.Zero); PostMessage(h, 0x08, IntPtr.Zero, IntPtr.Zero); n++; }   // WM_ACTIVATE inactive, WM_ACTIVATEAPP off, WM_KILLFOCUS
            return true; }, IntPtr.Zero);
        return n;
    }
    public static void Close() { if (desk != IntPtr.Zero) { CloseDesktop(desk); desk = IntPtr.Zero; } }
}
'@
    $game = Get-Process -Id ([ProbeDesktop]::Start((Join-Path $G 'Overcooked2.exe'), '-screen-fullscreen 0 -screen-width 640 -screen-height 360', $G))
    for ($i = 1; $i -le [math]::Floor($Limit / 3); $i++) {
        Start-Sleep 3
        if (-not $game.HasExited) { [void][ProbeDesktop]::Blur($game.Id) }
        if ((Test-Path $log) -and (Select-String -LiteralPath $log -Pattern 'PROBE DONE' -SimpleMatch -Quiet)) { break }
        if ($i -gt 10 -and $game.HasExited) { Copy-Item (Join-Path $Save 'output_log.txt') $Work -ErrorAction SilentlyContinue; Write-Host "the game quit (see $Work\output_log.txt)"; break }
    }
    Start-Sleep 4
    if ($Set) {
        $Out = Join-Path $Levels 'shots'
        New-Item -ItemType Directory -Force $Out | Out-Null
        Remove-Item (Join-Path $Out '*.png')
        Copy-Item (Join-Path $Probe '*.png') $Out
        Copy-Item $log (Join-Path $Levels 'last-log.txt')
        Write-Host "run done: $Out and last-log.txt"
        return
    }
    $Out = Join-Path $Work 'probe-out'
    if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
    New-Item -ItemType Directory $Out | Out-Null
    Copy-Item (Join-Path $Probe '*.png') $Out -ErrorAction SilentlyContinue
    Copy-Item $log (Join-Path $Out 'LogOutput.log')
    Select-String -LiteralPath (Join-Path $Out 'LogOutput.log') -Pattern 'PROBE|RESULT|STATE|  CHEF|SCENE |Chef Bots|ChefBots|^\[(Error|Fatal)|Exception' |
        ForEach-Object { $_.Line } | Set-Content (Join-Path $Out 'summary.txt') -Encoding UTF8
    Write-Host "run done: $Out"
}
finally {   # runs on errors and Ctrl+C too; nothing of the player's was changed, so there is nothing to put back
    $ErrorActionPreference = 'Continue'
    if ($game -and -not $game.HasExited) { Stop-Process -Id $game.Id -Force; Start-Sleep 2 }
    if ('ProbeDesktop' -as [type]) { [ProbeDesktop]::Close() }
    Remove-Item $Lock -ErrorAction SilentlyContinue
}
