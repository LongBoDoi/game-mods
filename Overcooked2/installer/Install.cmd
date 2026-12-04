@echo off
rem Double-click and it stays open: pick what to install, it does it, then asks again with the
rem list refreshed. Choose Q to close.
rem   ChefSkills       trade skill levels each level, plus special skills
rem   ChefsRoad        Chef's Road campaign and Heat mode (needs ChefSkills)
rem   SlotPicker       pick your starting spot in each kitchen
rem   EmoteSync        Arcade MOD emote texts follow each player, synced online
rem   RandomLevel      random DIY levels (needs OC2DIYLevel)
rem   ModUpdater       asks to update when a new release is out
rem   TiengViet        Vietnamese for the game and these mods
rem   OC2DIYLevel      third-party level pack - NOT included, you supply the extracted folder
rem   BepInEx          the loader itself, newest stable 5.x by default
rem
rem   Install.cmd                                 menu, until you choose Q
rem   Install.cmd -All                            everything, once, no questions
rem   Install.cmd -Only ChefSkills                just that mod, once
rem   Install.cmd -Only ChefSkills,BepInEx        several at once
rem   Install.cmd -Only BepInEx -BepInExVersion 5.4.23.2    pin a BepInEx version
rem   Install.cmd -Only OC2DIYLevel -DiyPackDir "C:\path\to\New Pack OC2"
rem   Install.cmd -GameDir "D:\Games\Overcooked! 2"        use a specific game folder
rem Release zip: everything else is in files\ next to this file. Repo checkout: Install.ps1 sits beside it.
set "PS1=%~dp0Install.ps1"
if exist "%~dp0files\Install.ps1" set "PS1=%~dp0files\Install.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%PS1%" %*
set "rc=%errorlevel%"
rem The menu holds the window open by itself, so only wait for a key when there is something to
rem read that would otherwise vanish: a failure, or a one-shot run started with flags.
if not "%rc%"=="0" (
    echo.
    pause
) else if not "%~1"=="" (
    echo.
    pause
)
exit /b %rc%
