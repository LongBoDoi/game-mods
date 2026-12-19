@echo off
rem Builds PlayerTweaks.dll, installs it into the game's BepInEx\plugins\PlayerTweaks\ (when the game is closed)
rem and stages it in ..\dist\ for Release.ps1.
rem Game somewhere else?  build.cmd -p:GameDir="D:\Games\<game folder>"
rem Uses the repo's private .NET SDK in .tools\dotnet (git-ignored), else a dotnet on PATH.
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
"%DOTNET%" build "%~dp0PlayerTweaks.csproj" -c Release -nologo %*
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)
