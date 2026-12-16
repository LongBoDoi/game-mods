@echo off
rem Compile check for parallel work: copies this project to %TEMP%\relaycoop-check-<name> and builds it there
rem without deploying into the game.   check.cmd <name>
setlocal
set "NAME=%~1"
if "%NAME%"=="" set "NAME=default"
set "DST=%TEMP%\relaycoop-check-%NAME%"
if exist "%DST%" rmdir /s /q "%DST%"
robocopy "%~dp0." "%DST%" /E /XD bin obj /NFL /NDL /NJH /NJS /NP >nul
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
"%DOTNET%" build "%DST%\RelayCoop.csproj" -c Release -nologo -p:NoDeploy=true -p:SharedDir="%~dp0..\..\Shared" -clp:NoSummary
