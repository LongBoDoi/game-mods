@echo off
rem build-all.cmd <game folder>: runs the build.cmd of every mod in it (<game>\<mod>\build.cmd) and prints a summary.
rem Each game's own build-all.cmd calls this one.
rem Each build installs into the game, so close it first. Exit code is 1 if any build failed.
rem When started by double-click the window stays open at the end so the results can be read.
rem Delayed expansion stays OFF on purpose: the builds inherit it and it would eat the "!" in "Overcooked! 2" paths.
setlocal DisableDelayedExpansion
set "WAIT="
echo %cmdcmdline% | find /i "/c" >nul && set "WAIT=1"
set "OK=0"
set "NFAIL=0"
set "FAILED="
if "%~1"=="" (echo usage: build-all.cmd ^<game folder^> & exit /b 2)
for /d %%M in ("%~1\*") do if exist "%%M\build.cmd" call :run "%%M" "%%~nxM"
echo.
echo ===== Summary: %OK% succeeded, %NFAIL% failed =====
for %%F in (%FAILED%) do echo   FAILED: %%F
if defined WAIT pause
if %NFAIL% gtr 0 exit /b 1
exit /b 0

:run
echo.
echo ===== %~2 =====
call "%~1\build.cmd"
if errorlevel 1 (set /a NFAIL+=1 & set "FAILED=%FAILED% %~2") else set /a OK+=1
exit /b 0
