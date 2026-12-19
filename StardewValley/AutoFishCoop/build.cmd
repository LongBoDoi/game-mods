@echo off
rem Builds AutoFishCoop.dll and stages it with its manifest in ..\dist\AutoFishCoop\ for Release.ps1.
rem   build.cmd -p:DeployToGame=true                     also installs it into the game's Mods folder
rem   build.cmd -p:GameDir="D:\Games\Stardew Valley"     game somewhere else
rem Uses the repo's private .NET SDK in .tools\dotnet (git-ignored), else a dotnet on PATH.
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
"%DOTNET%" build "%~dp0AutoFishCoop.csproj" -c Release -nologo %*
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)
