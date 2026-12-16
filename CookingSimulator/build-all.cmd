@echo off
rem Runs the build.cmd of every CookingSimulator mod and prints a summary (see ..\build-all.cmd).
call "%~dp0..\build-all.cmd" "%~dp0."
