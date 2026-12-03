@echo off
rem Builds GraphicsPlus.dll with the C# compiler that ships with Windows (no .NET SDK needed),
rem against the game's own mscorlib/System (the .NET 3.5 profile Overcooked! 2 runs on), and copies it
rem straight into the installed game: <game>\BepInEx\plugins\GraphicsPlus. Close the game first.
rem The game is found through Steam; set GAME_DIR before running to point at another copy.
rem Release.ps1 sets OC2_BUILD_OUT to collect the files in a temporary folder instead.
setlocal
call "%~dp0..\find-game.cmd" || exit /b 1
set "MANAGED=%GAME_DIR%\Overcooked2_Data\Managed"
set "CORE=%GAME_DIR%\BepInEx\core"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "OUT=%TEMP%\oc2-build-GraphicsPlus"

if not exist "%MANAGED%\Assembly-CSharp.dll" (
    echo Overcooked! 2 not found at "%GAME_DIR%". Set GAME_DIR to your game folder.
    exit /b 1
)
if not exist "%CORE%\BepInEx.dll" (
    echo BepInEx 5 is not installed in the game folder. Run installer\Install.cmd first.
    exit /b 1
)
if not exist "%OUT%" mkdir "%OUT%"

echo Building GraphicsPlus.dll...
"%CSC%" /nologo /noconfig /nostdlib+ /target:library /optimize+ /langversion:5 ^
  /out:"%OUT%\GraphicsPlus.dll" ^
  /r:"%MANAGED%\mscorlib.dll" ^
  /r:"%MANAGED%\System.dll" ^
  /r:"%MANAGED%\System.Core.dll" ^
  /r:"%MANAGED%\Assembly-CSharp.dll" ^
  /r:"%MANAGED%\Assembly-CSharp-firstpass.dll" ^
  /r:"%MANAGED%\UnityEngine.dll" ^
  /r:"%MANAGED%\UnityEngine.CoreModule.dll" ^
  /r:"%MANAGED%\UnityEngine.UI.dll" ^
  /r:"%MANAGED%\UnityEngine.UIModule.dll" ^
  /r:"%MANAGED%\UnityEngine.TextRenderingModule.dll" ^
  /r:"%MANAGED%\UnityEngine.InputModule.dll" ^
  /r:"%MANAGED%\UnityEngine.IMGUIModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AnimationModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AudioModule.dll" ^
  /r:"%MANAGED%\UnityEngine.PhysicsModule.dll" ^
  /r:"%MANAGED%\UnityEngine.AssetBundleModule.dll" ^
  /r:"%MANAGED%\UnityEngine.ImageConversionModule.dll" ^
  /resource:"%~dp0lang.tsv",GraphicsPlus.lang.tsv ^
  /r:"%CORE%\BepInEx.dll" ^
  /r:"%CORE%\0Harmony.dll" ^
  /resource:"%~dp0Bundles\mac\graphicsplus-shaders",GraphicsPlus.shaders.mac ^
  /resource:"%~dp0Bundles\windows\graphicsplus-shaders",GraphicsPlus.shaders.windows ^
  /resource:"%~dp0Previews\AOIntensity.jpg",GraphicsPlus.preview.AOIntensity.jpg ^
  /resource:"%~dp0Previews\AOQuality.jpg",GraphicsPlus.preview.AOQuality.jpg ^
  /resource:"%~dp0Previews\AORadius.jpg",GraphicsPlus.preview.AORadius.jpg ^
  /resource:"%~dp0Previews\AmbientOcclusion.jpg",GraphicsPlus.preview.AmbientOcclusion.jpg ^
  /resource:"%~dp0Previews\Anisotropic.jpg",GraphicsPlus.preview.Anisotropic.jpg ^
  /resource:"%~dp0Previews\AntiAliasing.jpg",GraphicsPlus.preview.AntiAliasing.jpg ^
  /resource:"%~dp0Previews\BetterAO.jpg",GraphicsPlus.preview.BetterAO.jpg ^
  /resource:"%~dp0Previews\Bloom.jpg",GraphicsPlus.preview.Bloom.jpg ^
  /resource:"%~dp0Previews\BloomIntensity.jpg",GraphicsPlus.preview.BloomIntensity.jpg ^
  /resource:"%~dp0Previews\BloomThreshold.jpg",GraphicsPlus.preview.BloomThreshold.jpg ^
  /resource:"%~dp0Previews\Brightness.jpg",GraphicsPlus.preview.Brightness.jpg ^
  /resource:"%~dp0Previews\Contrast.jpg",GraphicsPlus.preview.Contrast.jpg ^
  /resource:"%~dp0Previews\Enabled.jpg",GraphicsPlus.preview.Enabled.jpg ^
  /resource:"%~dp0Previews\FilmLook.jpg",GraphicsPlus.preview.FilmLook.jpg ^
  /resource:"%~dp0Previews\FloorReflections.jpg",GraphicsPlus.preview.FloorReflections.jpg ^
  /resource:"%~dp0Previews\HeatHaze.jpg",GraphicsPlus.preview.HeatHaze.jpg ^
  /resource:"%~dp0Previews\KitchenLightStrength.jpg",GraphicsPlus.preview.KitchenLightStrength.jpg ^
  /resource:"%~dp0Previews\KitchenLights.jpg",GraphicsPlus.preview.KitchenLights.jpg ^
  /resource:"%~dp0Previews\LightShafts.jpg",GraphicsPlus.preview.LightShafts.jpg ^
  /resource:"%~dp0Previews\LiveLamps.jpg",GraphicsPlus.preview.LiveLamps.jpg ^
  /resource:"%~dp0Previews\Miniature.jpg",GraphicsPlus.preview.Miniature.jpg ^
  /resource:"%~dp0Previews\Outlines.jpg",GraphicsPlus.preview.Outlines.jpg ^
  /resource:"%~dp0Previews\PixelLights.jpg",GraphicsPlus.preview.PixelLights.jpg ^
  /resource:"%~dp0Previews\RenderScale.jpg",GraphicsPlus.preview.RenderScale.jpg ^
  /resource:"%~dp0Previews\RichMaterials.jpg",GraphicsPlus.preview.RichMaterials.jpg ^
  /resource:"%~dp0Previews\Saturation.jpg",GraphicsPlus.preview.Saturation.jpg ^
  /resource:"%~dp0Previews\ShadowCascades.jpg",GraphicsPlus.preview.ShadowCascades.jpg ^
  /resource:"%~dp0Previews\ShadowDistance.jpg",GraphicsPlus.preview.ShadowDistance.jpg ^
  /resource:"%~dp0Previews\ShadowResolution.jpg",GraphicsPlus.preview.ShadowResolution.jpg ^
  /resource:"%~dp0Previews\Shadows.jpg",GraphicsPlus.preview.Shadows.jpg ^
  /resource:"%~dp0Previews\Vignette.jpg",GraphicsPlus.preview.Vignette.jpg ^
  "%~dp0*.cs" "%~dp0Benchmark\*.cs"
if errorlevel 1 (
    echo.
    echo Build FAILED.
    exit /b 1
)

if defined OC2_BUILD_OUT (set "DEST=%OC2_BUILD_OUT%") else set "DEST=%GAME_DIR%\BepInEx\plugins\GraphicsPlus"
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\GraphicsPlus.dll" "%DEST%\GraphicsPlus.dll" >nul
if errorlevel 1 (
    echo Could not copy into "%DEST%". Close Overcooked! 2 and try again.
    exit /b 1
)
rmdir /s /q "%OUT%"
echo Built: %DEST%\GraphicsPlus.dll
endlocal
