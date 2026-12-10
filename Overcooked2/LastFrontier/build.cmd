@echo off
rem Builds LastFrontier.dll with the C# compiler that ships with Windows (no .NET SDK needed),
rem against the game's own mscorlib/System (the .NET 3.5 profile Overcooked! 2 runs on), and copies it
rem straight into the installed game: <game>\BepInEx\plugins\LastFrontier. Close the game first.
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT to collect the files in a temporary folder instead.
setlocal
if not defined GAME_DIR for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$id='728880';$dir='Overcooked! 2';$exe='Overcooked2.exe';$libs=@();foreach($k in 'HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam'){$p=Get-ItemProperty $k -ErrorAction SilentlyContinue;foreach($s in $p.SteamPath,$p.InstallPath){if($s){$libs+=$s;$v=Join-Path $s 'steamapps\libraryfolders.vdf';if(Test-Path -LiteralPath $v){foreach($m in [regex]::Matches((Get-Content -LiteralPath $v -Raw),'\x22path\x22\s+\x22([^\x22]+)\x22')){$libs+=$m.Groups[1].Value -replace '\\\\','\'}}}}};foreach($l in $libs|Select-Object -Unique){$c=@();$a=Join-Path $l ('steamapps\appmanifest_'+$id+'.acf');if(Test-Path -LiteralPath $a){$m=[regex]::Match((Get-Content -LiteralPath $a -Raw),'\x22installdir\x22\s+\x22([^\x22]+)\x22');if($m.Success){$c+=Join-Path $l ('steamapps\common\'+$m.Groups[1].Value)}};$c+=Join-Path $l ('steamapps\common\'+$dir);foreach($g in $c){$f=Join-Path $g $exe;if(Test-Path -LiteralPath $f){Split-Path $f;exit}}}"`) do set "GAME_DIR=%%G"
set "MANAGED=%GAME_DIR%\Overcooked2_Data\Managed"
set "CORE=%GAME_DIR%\BepInEx\core"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\oc2-build-LastFrontier"

if not exist "%MANAGED%\Assembly-CSharp.dll" (
    echo Overcooked! 2 not found at "%GAME_DIR%". Set GAME_DIR to your game folder.
    exit /b 1
)
if not exist "%CORE%\BepInEx.dll" (
    echo BepInEx 5 is not installed in the game folder. Run installer\Install.cmd first.
    exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"

echo Building LastFrontier.dll...
"%CSC%" /nologo /noconfig /nostdlib+ /target:library /optimize+ /langversion:5 ^
  /out:"%OUT%\LastFrontier.dll" ^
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
  /r:"%MANAGED%\UnityEngine.InputModule.dll" ^
  /r:"%MANAGED%\UnityEngine.IMGUIModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AnimationModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AudioModule.dll" ^
  /r:"%MANAGED%\UnityEngine.PhysicsModule.dll" ^
  /r:"%MANAGED%\UnityEngine.ImageConversionModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AssetBundleModule.dll" ^
  /r:"%MANAGED%\UnityEngine.JSONSerializeModule.dll" ^
  /resource:"%~dp0lang.tsv",LastFrontier.lang.tsv ^
  /resource:"%~dp0levels\homestead.grid",LastFrontier.homestead.grid ^
  /r:"%CORE%\BepInEx.dll" ^
  /r:"%CORE%\0Harmony.dll" ^
  "%~dp0*.cs" "%~dp0Core\*.cs" "%~dp0Net\*.cs" "%~dp0Game\*.cs" "%~dp0Art\*.cs" "%~dp0UI\*.cs"
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)

if defined OC2_BUILD_OUT (set "DEST=%OC2_BUILD_OUT%") else set "DEST=%GAME_DIR%\BepInEx\plugins\LastFrontier"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\LastFrontier.dll" "%DEST%\LastFrontier.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Overcooked! 2 and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\LastFrontier.dll

rem Installing into the game: its scenes too (the installer does the same), or a slot pick loads nothing.
if defined OC2_BUILD_OUT goto done
set "SET_SRC=%~dp0..\CustomLevels\lastfrontier"
set "LEVELS=%GAME_DIR%\BepInEx\plugins\OC2DIYLevel\levels"
if not exist "%LEVELS%" (
    echo Warning: the OC2DIYLevel pack is not installed, so Last Frontier's scenes were not copied.
    goto done
)
if exist "%LEVELS%\lastfrontier" rmdir /s /q "%LEVELS%\lastfrontier"
xcopy "%SET_SRC%" "%LEVELS%\lastfrontier\" /e /i /y /q >nul
if errorlevel 1 (
    echo Could not copy the scenes into "%LEVELS%\lastfrontier". Close Overcooked! 2 and try again.
    exit /b 1
)
echo Scenes: %LEVELS%\lastfrontier
:done
endlocal
