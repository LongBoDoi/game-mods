@echo off
rem Removes Cooking Simulator Relay Co-op. BepInEx stays installed; delete winhttp.dll in the game folder to disable it.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" -Uninstall %*
echo.
pause
