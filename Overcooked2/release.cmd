@echo off
rem Builds every Overcooked! 2 mod; if the mods changed since the last release, commits the new
rem DLLs (dist\), pushes and publishes a GitHub release.
rem   release.cmd              release if the mods changed (version = newest tag, patch + 1)
rem   release.cmd 5.5.0        same, as version 5.5.0
rem   release.cmd -DryRun      build and report only
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Release.ps1" %*
exit /b %errorlevel%
