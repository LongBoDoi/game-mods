@echo off
rem Removes Streamer Life Tweaks. BepInEx stays installed; delete winhttp.dll in the game's windows_content folder to disable it.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" -Uninstall %*
echo.
pause
