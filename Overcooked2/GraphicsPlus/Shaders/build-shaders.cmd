@echo off
rem Builds the Graphics Plus shaders (Assets\GraphicsPlus) into ..\Bundles\mac and ..\Bundles\windows
rem with Unity 2017.4.8f1, the version Overcooked! 2 is made with: the Windows counterpart of
rem build-shaders.sh. Unity is expected in game-mods\.tools\Unity-2017.4.8f1 (see Shaders\README.md);
rem set UNITY to use another copy. The built bundles are committed, so building GraphicsPlus.dll
rem (build.cmd) never needs Unity.
setlocal
set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"
for %%I in ("%HERE%\..\..\..") do set "REPO=%%~fI"
if not defined UNITY set "UNITY=%REPO%\.tools\Unity-2017.4.8f1\Editor\Unity.exe"
set "LOG=%HERE%\Logs\build-shaders.log"

if not exist "%UNITY%" (
    echo Unity 2017.4.8f1 not found at "%UNITY%". Set UNITY, or see Shaders\README.md.
    exit /b 1
)
if not exist "%HERE%\Logs" mkdir "%HERE%\Logs"

echo Building shaders with "%UNITY%" ...
"%UNITY%" -batchmode -nographics -quit -projectPath "%HERE%" -executeMethod BuildShaders.Build -logFile "%LOG%"
if errorlevel 1 (
    findstr /i /c:"error" /c:"GRAPHICSPLUS" /c:"licen" "%LOG%"
    echo Build FAILED ^(full log: %LOG%^)
    exit /b 1
)
findstr /c:"GRAPHICSPLUS" /c:"Shader error" /c:"Shader warning" "%LOG%"
findstr /c:"Shader error" "%LOG%" >nul && (
    echo Build FAILED: shader errors ^(full log: %LOG%^)
    exit /b 1
)
dir /b "%HERE%\..\Bundles\mac" "%HERE%\..\Bundles\windows"
endlocal
