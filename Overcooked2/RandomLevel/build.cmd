@echo off
rem Builds RandomLevel.dll and copies it straight into the installed game:
rem <game>\BepInEx\plugins\RandomLevel. Close the game first. OC2DIYLevel must be installed there.
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT to collect the file in a temporary folder instead.
rem Uses dotnet from PATH, else %USERPROFILE%\.dotnet, else the repo's .tools\dotnet.
setlocal
if not defined GAME_DIR for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0..\find-game.ps1"`) do set "GAME_DIR=%%G"
set "DOTNET=dotnet"
where dotnet >nul 2>&1
if not errorlevel 1 goto build
set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
if exist "%DOTNET%" goto build
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"
:build
set "OUT=%TEMP%\oc2-build-RandomLevel"
"%DOTNET%" build "%~dp0RandomLevel.csproj" -c Release -nologo "-p:GameDir=%GAME_DIR%" "-p:OutDir=%OUT%\bin\\" "-p:BaseIntermediateOutputPath=%OUT%\obj\\" %*
if errorlevel 1 exit /b 1
if defined OC2_BUILD_OUT (set "DEST=%OC2_BUILD_OUT%") else set "DEST=%GAME_DIR%\BepInEx\plugins\RandomLevel"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\bin\RandomLevel.dll" "%DEST%\RandomLevel.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Overcooked! 2 and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\RandomLevel.dll
endlocal
