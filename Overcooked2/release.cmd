@echo off
rem Builds every Overcooked! 2 mod and, if the DLLs differ from the newest GitHub release, publishes
rem a new release. Nothing is committed and no DLLs are kept.
rem   release.cmd                menu (release, dry run, specific version, status)
rem   release.cmd -DryRun        build and report only
rem   release.cmd 5.5.0          release as version 5.5.0
rem   release.cmd -Status        newest release and repo state
rem   release.cmd -Commit        commit (and push) the uncommitted changes first
rem   release.cmd -Yes           don't ask before publishing
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Release.ps1" %*
set "RC=%errorlevel%"
rem Started by double-click (not from a terminal)? Keep the window open.
echo %cmdcmdline% | "%SystemRoot%\System32\find.exe" /i "%~nx0" >nul && if "%~1"=="" pause
exit /b %RC%
