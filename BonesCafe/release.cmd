@echo off
rem Builds this game's mods and zips them with its installer into ..\.release\.
rem   release.cmd <version>             e.g.  release.cmd 1.0.1
rem   release.cmd <version> -Publish    also creates the GitHub release <Game>-v<version>
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Release.ps1" %*
exit /b %errorlevel%
