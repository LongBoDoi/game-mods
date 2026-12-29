@echo off
rem Copies our level sets into the installed game: <game>\BepInEx\plugins\OC2DIYLevel\levels. Close the game first.
rem The sets are in git already built, so this does not generate them: after a change to a level run
rem build_level.py, build_market.py or build_deepsea.py in generator\ first (see .claude\skills\oc2-custom-level\SKILL.md).
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT and copies the sets itself, so there is nothing to do then.
setlocal
if defined OC2_BUILD_OUT (
    echo CustomLevels: the level sets are already built.
    exit /b 0
)
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0..\installer\Install.ps1" -Only CustomLevels -GameDir "%GAME_DIR%"
