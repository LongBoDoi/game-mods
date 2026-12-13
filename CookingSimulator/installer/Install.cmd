@echo off
rem Double-click to install Cooking Simulator Relay Co-op (installs BepInEx 5 too if it's missing or too old).
rem   Install.cmd -GameDir "D:\Games\CookingSimulator"   uses a specific game folder
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" %*
echo.
pause
