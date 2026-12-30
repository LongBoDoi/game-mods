@echo off
rem Builds ModUpdater.dll (with its helper ModUpdater.ps1, pwsh.sh for the Mac and its launch step ModUpdater.Preloader.dll) with the C# compiler that ships with Windows (no .NET SDK needed),
rem against the game's own mscorlib/System (the .NET 3.5 profile Overcooked! 2 runs on), and copies it
rem straight into the installed game: <game>\BepInEx\plugins\ModUpdater, and the preloader into BepInEx\patchers. Close the game first.
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT to collect the files in a temporary folder instead.
setlocal
if not defined GAME_DIR for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$id='728880';$dir='Overcooked! 2';$exe='Overcooked2.exe';$libs=@();foreach($k in 'HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam'){$p=Get-ItemProperty $k -ErrorAction SilentlyContinue;foreach($s in $p.SteamPath,$p.InstallPath){if($s){$libs+=$s;$v=Join-Path $s 'steamapps\libraryfolders.vdf';if(Test-Path -LiteralPath $v){foreach($m in [regex]::Matches((Get-Content -LiteralPath $v -Raw),'\x22path\x22\s+\x22([^\x22]+)\x22')){$libs+=$m.Groups[1].Value -replace '\\\\','\'}}}}};foreach($l in $libs|Select-Object -Unique){$c=@();$a=Join-Path $l ('steamapps\appmanifest_'+$id+'.acf');if(Test-Path -LiteralPath $a){$m=[regex]::Match((Get-Content -LiteralPath $a -Raw),'\x22installdir\x22\s+\x22([^\x22]+)\x22');if($m.Success){$c+=Join-Path $l ('steamapps\common\'+$m.Groups[1].Value)}};$c+=Join-Path $l ('steamapps\common\'+$dir);foreach($g in $c){$f=Join-Path $g $exe;if(Test-Path -LiteralPath $f){Split-Path $f;exit}}}"`) do set "GAME_DIR=%%G"
set "MANAGED=%GAME_DIR%\Overcooked2_Data\Managed"
set "CORE=%GAME_DIR%\BepInEx\core"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\oc2-build-ModUpdater"

if not exist "%MANAGED%\Assembly-CSharp.dll" (
    echo Overcooked! 2 not found at "%GAME_DIR%". Set GAME_DIR to your game folder.
    exit /b 1
)
if not exist "%CORE%\BepInEx.dll" (
    echo BepInEx 5 is not installed in the game folder. Run installer\Install.cmd first.
    exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"

echo Building ModUpdater.dll...
rem The pictures of what each release changed (News.cs), one resource each.
type nul > "%OUT%\news.rsp"
for %%F in ("%~dp0News\*.jpg") do echo /resource:"%%~fF",ModUpdater.news.%%~nxF>> "%OUT%\news.rsp"
"%CSC%" /nologo /noconfig /nostdlib+ /target:library /optimize+ /langversion:5 ^
  /out:"%OUT%\ModUpdater.dll" ^
  /r:"%MANAGED%\mscorlib.dll" ^
  /r:"%MANAGED%\System.dll" ^
  /r:"%MANAGED%\System.Core.dll" ^
  /r:"%MANAGED%\Assembly-CSharp.dll" ^
  /r:"%MANAGED%\Assembly-CSharp-firstpass.dll" ^
  /r:"%MANAGED%\UnityEngine.dll" ^
  /r:"%MANAGED%\UnityEngine.CoreModule.dll" ^
  /r:"%MANAGED%\UnityEngine.UI.dll" ^
  /r:"%MANAGED%\UnityEngine.UIModule.dll" ^
  /r:"%MANAGED%\UnityEngine.TextRenderingModule.dll" ^
  /r:"%MANAGED%\UnityEngine.ImageConversionModule.dll" ^
  @"%OUT%\news.rsp" ^
  /resource:"%~dp0lang.tsv",ModUpdater.lang.tsv ^
  /r:"%CORE%\BepInEx.dll" ^
  /r:"%CORE%\Mono.Cecil.dll" ^
  "%~dp0src\*.cs" "%~dp0Preloader\HelperProcess.cs"
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)

echo Building ModUpdater.Preloader.dll...
"%CSC%" /nologo /noconfig /nostdlib+ /target:library /optimize+ /langversion:5 ^
  /out:"%OUT%\ModUpdater.Preloader.dll" ^
  /r:"%MANAGED%\mscorlib.dll" ^
  /r:"%MANAGED%\System.dll" ^
  /r:"%CORE%\BepInEx.dll" ^
  /r:"%CORE%\Mono.Cecil.dll" ^
  "%~dp0Preloader\*.cs"
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)

if defined OC2_BUILD_OUT (set "DEST=%OC2_BUILD_OUT%") else set "DEST=%GAME_DIR%\BepInEx\plugins\ModUpdater"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\ModUpdater.dll" "%DEST%\ModUpdater.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Overcooked! 2 and try again.
    exit /b 1
)
copy /y "%~dp0ModUpdater.ps1" "%DEST%\ModUpdater.ps1" >nul
copy /y "%~dp0pwsh.sh" "%DEST%\pwsh.sh" >nul
rem Release.ps1 packs it beside the DLLs; the installer puts it in BepInEx\patchers.
if defined OC2_BUILD_OUT (set "PATCHERS=%DEST%") else set "PATCHERS=%GAME_DIR%\BepInEx\patchers"
if not exist "%PATCHERS%" mkdir "%PATCHERS%"
copy /y "%OUT%\ModUpdater.Preloader.dll" "%PATCHERS%\ModUpdater.Preloader.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%PATCHERS%". Close Overcooked! 2 and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\ModUpdater.dll
endlocal
