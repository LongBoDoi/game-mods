@echo off
rem Sets GAME_DIR to the installed Overcooked! 2 folder (found through Steam) unless it is already
rem set. Used by every mod's build.cmd:  call "%~dp0..\find-game.cmd" || exit /b 1
if defined GAME_DIR exit /b 0
for /f "usebackq delims=" %%G in (`powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0find-game.ps1"`) do set "GAME_DIR=%%G"
if not defined GAME_DIR (
    echo Overcooked! 2 was not found through Steam. Set GAME_DIR to the game folder and try again.
    exit /b 1
)
exit /b 0
