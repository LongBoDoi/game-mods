@echo off
rem Double-click and it stays open: pick what to install, it does it, then asks again with the
rem list refreshed. Choose Q to close.
rem   ChefSkills       trade skill levels each level, plus special skills
rem   SlotPicker       pick your starting spot in each kitchen
rem   ChefCam          a camera per player that follows their chef (split screen or monitors)
rem   EmoteSync        Arcade MOD emote texts follow each player, synced online
rem   UIFixes          what is in a pot stays on that pot; orders, coins and clock hide no crates
rem   LevelBrowser     More Levels picture grid, random DIY levels (needs OC2DIYLevel)
rem   ChefMemory       each player gets back the chef they last picked (needs OC2DIYChef)
rem   ChefBots         computer chefs cook with you when friends can't join (offline co-op)
rem   LastFrontier     co-op farm, restaurant and trips campaign (needs OC2DIYLevel)
rem   ModUpdater       installs new releases while the game starts
rem   TiengViet        Vietnamese for the game and these mods
rem   Third-party mods a zip with a plugins folder (e.g. the OC2DIYLevel pack), from a link or this PC
rem   BepInEx          the loader itself, newest stable 5.x by default
rem
rem   Install.cmd                                 menu, until you choose Q
rem   Install.cmd -All                            everything, once, no questions
rem   Install.cmd -Only ChefSkills                just that mod, once
rem   Install.cmd -Only ChefSkills,BepInEx        several at once
rem   Install.cmd -Only BepInEx -BepInExVersion 5.4.23.2    pin a BepInEx version
rem   Install.cmd -Only ThirdParty -ThirdPartyZip "C:\path\to\pack.zip"   (or a download link)
rem   Install.cmd -GameDir "D:\Games\Overcooked! 2"        use a specific game folder
rem The mods are downloaded from the GitHub release while installing and deleted afterwards.
rem Release zip: Install.ps1 is in files\ next to this file. Repo checkout: it sits beside it.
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
