@echo off
rem Builds StreamerTweaks.dll with the C# compiler that ships with Windows (no .NET SDK needed),
rem against the game's own mscorlib/System (the .NET 4.x profile Streamer Life Simulator runs on), and copies it
rem straight into the installed game: <game>\BepInEx\plugins\StreamerTweaks. Close the game first.
rem It is also staged in ..\dist\ for Release.ps1.
rem The game is found through Steam; set GAME_DIR (the windows_content folder) before running to point at another copy.
setlocal
if not defined GAME_DIR for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$id='1261040';$dir='Streamer Life Simulator';$exe='windows_content\Streamer Life Simulator.exe';$libs=@();foreach($k in 'HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam'){$p=Get-ItemProperty $k -ErrorAction SilentlyContinue;foreach($s in $p.SteamPath,$p.InstallPath){if($s){$libs+=$s;$v=Join-Path $s 'steamapps\libraryfolders.vdf';if(Test-Path -LiteralPath $v){foreach($m in [regex]::Matches((Get-Content -LiteralPath $v -Raw),'\x22path\x22\s+\x22([^\x22]+)\x22')){$libs+=$m.Groups[1].Value -replace '\\\\','\'}}}}};foreach($l in $libs|Select-Object -Unique){$c=@();$a=Join-Path $l ('steamapps\appmanifest_'+$id+'.acf');if(Test-Path -LiteralPath $a){$m=[regex]::Match((Get-Content -LiteralPath $a -Raw),'\x22installdir\x22\s+\x22([^\x22]+)\x22');if($m.Success){$c+=Join-Path $l ('steamapps\common\'+$m.Groups[1].Value)}};$c+=Join-Path $l ('steamapps\common\'+$dir);foreach($g in $c){$f=Join-Path $g $exe;if(Test-Path -LiteralPath $f){Split-Path $f;exit}}}"`) do set "GAME_DIR=%%G"
set "MANAGED=%GAME_DIR%\Streamer Life Simulator_Data\Managed"
set "CORE=%GAME_DIR%\BepInEx\core"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\sls-build-StreamerTweaks"

if not exist "%MANAGED%\Assembly-CSharp.dll" (
    echo Streamer Life Simulator not found at "%GAME_DIR%". Set GAME_DIR to the game's windows_content folder.
    exit /b 1
)
if not exist "%CORE%\BepInEx.dll" (
    echo BepInEx 5 x64 is not installed in the game folder "%GAME_DIR%".
    exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"

echo Building StreamerTweaks.dll...
"%CSC%" /nologo /noconfig /nostdlib+ /target:library /optimize+ /langversion:5 ^
  /out:"%OUT%\StreamerTweaks.dll" ^
  /r:"%MANAGED%\mscorlib.dll" ^
  /r:"%MANAGED%\System.dll" ^
  /r:"%MANAGED%\System.Core.dll" ^
  /r:"%MANAGED%\netstandard.dll" ^
  /r:"%MANAGED%\Assembly-CSharp.dll" ^
  /r:"%MANAGED%\UnityEngine.dll" ^
  /r:"%MANAGED%\UnityEngine.CoreModule.dll" ^
  /r:"%MANAGED%\UnityEngine.IMGUIModule.dll" ^
  /r:"%MANAGED%\UnityEngine.InputLegacyModule.dll" ^
  /r:"%MANAGED%\UnityEngine.TextRenderingModule.dll" ^
  /r:"%CORE%\BepInEx.dll" ^
  /r:"%CORE%\0Harmony.dll" ^
  "%~dp0src\*.cs"
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)

set "DIST=%~dp0..\dist"
if not exist "%DIST%" mkdir "%DIST%"
copy /y "%OUT%\StreamerTweaks.dll" "%DIST%\StreamerTweaks.dll" >nul
if errorlevel 1 (
    echo Could not stage into "%DIST%".
    exit /b 1
)

set "DEST=%GAME_DIR%\BepInEx\plugins\StreamerTweaks"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\StreamerTweaks.dll" "%DEST%\StreamerTweaks.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Streamer Life Simulator and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\StreamerTweaks.dll
endlocal
