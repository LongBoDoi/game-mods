@echo off
rem Double-click to install Streamer Life Tweaks (installs BepInEx 5 too if it's missing).
rem   Install.cmd -GameDir "D:\Games\Streamer Life Simulator"   uses a specific game folder
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" %*
echo.
pause
