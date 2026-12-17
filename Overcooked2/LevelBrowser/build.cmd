@echo off
rem Builds LevelBrowser.dll and copies it straight into the installed game:
rem <game>\BepInEx\plugins\LevelBrowser. Close the game first. OC2DIYLevel must be installed there.
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT to collect the file in a temporary folder instead.
rem Uses dotnet from PATH, else %USERPROFILE%\.dotnet, else the repo's .tools\dotnet.
setlocal
if not defined GAME_DIR for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$id='728880';$dir='Overcooked! 2';$exe='Overcooked2.exe';$libs=@();foreach($k in 'HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam'){$p=Get-ItemProperty $k -ErrorAction SilentlyContinue;foreach($s in $p.SteamPath,$p.InstallPath){if($s){$libs+=$s;$v=Join-Path $s 'steamapps\libraryfolders.vdf';if(Test-Path -LiteralPath $v){foreach($m in [regex]::Matches((Get-Content -LiteralPath $v -Raw),'\x22path\x22\s+\x22([^\x22]+)\x22')){$libs+=$m.Groups[1].Value -replace '\\\\','\'}}}}};foreach($l in $libs|Select-Object -Unique){$c=@();$a=Join-Path $l ('steamapps\appmanifest_'+$id+'.acf');if(Test-Path -LiteralPath $a){$m=[regex]::Match((Get-Content -LiteralPath $a -Raw),'\x22installdir\x22\s+\x22([^\x22]+)\x22');if($m.Success){$c+=Join-Path $l ('steamapps\common\'+$m.Groups[1].Value)}};$c+=Join-Path $l ('steamapps\common\'+$dir);foreach($g in $c){$f=Join-Path $g $exe;if(Test-Path -LiteralPath $f){Split-Path $f;exit}}}"`) do set "GAME_DIR=%%G"
set "DOTNET=dotnet"
where dotnet >nul 2>&1
if not errorlevel 1 goto build
set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
if exist "%DOTNET%" goto build
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"
:build
set "OUT=%TEMP%\oc2-build-LevelBrowser"
"%DOTNET%" build "%~dp0LevelBrowser.csproj" -c Release -nologo "-p:GameDir=%GAME_DIR%" "-p:OutDir=%OUT%\bin\\" "-p:BaseIntermediateOutputPath=%OUT%\obj\\" %*
if errorlevel 1 exit /b 1
if defined OC2_BUILD_OUT (set "DEST=%OC2_BUILD_OUT%") else set "DEST=%GAME_DIR%\BepInEx\plugins\LevelBrowser"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\bin\LevelBrowser.dll" "%DEST%\LevelBrowser.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Overcooked! 2 and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\LevelBrowser.dll
endlocal
