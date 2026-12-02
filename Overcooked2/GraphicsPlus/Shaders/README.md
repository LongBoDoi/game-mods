# GraphicsPlus shaders

A small Unity project with GraphicsPlus's own shaders:

| Shader | Used for |
|---|---|
| `Miniature/Miniature.shader` | Miniature: the game's depth-of-field shader (Post Processing Stack v1, MIT, see `LICENSE-PostProcessing.txt`) with its first pass changed so the kitchen's whole depth is in focus. Every pass keeps its number, so the game's own depth-of-field component drives it. |
| `HeatHaze.shader` | Heat haze above flames. |
| `Outlines.shader` | Ink outlines. |
| `RichOverlay.shader` | Rich Materials: highlights, reflections and rim drawn over Team17's materials. |
| `AmbientOcclusion.shader` | Better AO. |
| `FloorReflections.shader` | Floor reflections. |
| `LightShafts.shader`, `SunDepth.shader` | Light shafts, and the depth-only view from the sun they march through. |
| `GraphicsPlusScreen.cginc` | What the screen-space shaders share (positions from depth). |

`build-shaders.sh` (Mac) or `build-shaders.cmd` (Windows) builds them into `../Bundles/mac/graphicsplus-shaders` (OpenGL Core and Metal, as the Mac game uses) and `../Bundles/windows/graphicsplus-shaders` (Direct3D 11 and OpenGL Core). The bundles are committed, and `build.cmd` embeds both into GraphicsPlus.dll. Building the mod never needs Unity; only changing a shader does.

## Unity for this repo

Asset bundles only load in the Unity version that built them, so this needs **Unity 2017.4.8f1**, the game's own version (`globalgamemanagers` says so). It is kept inside the repo, in `game-mods/.tools/` (git-ignored), not installed in `/Applications`:

```
.tools/Unity-2017.4.8f1/Unity.app
.tools/Unity-2017.4.8f1/PlaybackEngines/WindowsStandaloneSupport
.tools/UnityHub/Unity Hub.app        only to activate the licence
```

Either a Mac or a Windows PC can build both platforms' bundles; set up whichever you use.

### Mac

Setting it up (done once):

1. Download the editor and the Windows build support from Unity's archive (build hash `5ab7f4878ef1`):
   `https://download.unity3d.com/download_unity/5ab7f4878ef1/MacEditorInstaller/Unity-2017.4.8f1.pkg` and
   `.../MacEditorTargetInstaller/UnitySetup-Windows-Support-for-Editor-2017.4.8f1.pkg`.
   Both are signed and notarized by Apple (`pkgutil --check-signature`).
2. Unpack them without installing: `pkgutil --expand-full <pkg> <dir>`. Move `Payload/Unity/Unity.app` to `.tools/Unity-2017.4.8f1/`, and the Windows package's `Payload` to `.tools/Unity-2017.4.8f1/PlaybackEngines/WindowsStandaloneSupport` (the layout the installer would make under `/Applications/Unity`).
3. The editor is an Intel app from 2018 and runs under Rosetta. Its app bundle isn't notarized on its own, so macOS blocks it the first time: **System Settings → Privacy & Security → Open Anyway**.
4. Unity 2017 keeps its licence in a system folder, which needs an administrator once:
   `sudo mkdir -p "/Library/Application Support/Unity" && sudo chmod a+rwx "/Library/Application Support/Unity"`
5. Licence: the editor's own sign-in window (a 2018 browser) can't load Unity's current login page. Use **Unity Hub** instead (copied from `UnityHubSetup-arm64.dmg` into `.tools/UnityHub/`): sign in, then **Settings → Licenses → Add → Get a free personal license**. It writes `/Library/Application Support/Unity/Unity_lic.ulf`, which Unity 2017 accepts. Nothing needs installing through the Hub.

Then `./build-shaders.sh` runs Unity headless (about half a minute). Unity 2017 on macOS reopens the project it used last and ignores `-projectPath` once it has one, so the script first sets that preference to this project. It fails on any shader error. Its log is `Logs/build-shaders.log`. Unity compiles the Direct3D shaders on the Mac with the `D3Dcompiler_47.dll` it ships.

### Windows

The same Unity version, kept in the same place:

```
.tools\Unity-2017.4.8f1\Editor\Unity.exe
.tools\Unity-2017.4.8f1\Editor\Data\PlaybackEngines\MacStandaloneSupport
```

1. Download the editor and the Mac build support from Unity's archive (build hash `5ab7f4878ef1`):
   `https://download.unity3d.com/download_unity/5ab7f4878ef1/Windows64EditorInstaller/UnitySetup64-2017.4.8f1.exe` and
   `.../TargetSupportInstaller/UnitySetup-Mac-Support-for-Editor-2017.4.8f1.exe`.
   The Mac support is needed for the `mac` bundle; Windows support is part of the editor.
2. Install both into the repo, not Program Files. From the `game-mods` folder, in a terminal opened as administrator:
   ```
   UnitySetup64-2017.4.8f1.exe /S /D=%CD%\.tools\Unity-2017.4.8f1
   UnitySetup-Mac-Support-for-Editor-2017.4.8f1.exe /S /D=%CD%\.tools\Unity-2017.4.8f1
   ```
   `/D=` must be last on the line and unquoted, even with spaces in the path.
3. Licence: install **Unity Hub** (any current version), sign in, then **Settings → Licenses → Add → Get a free personal license**. It writes `C:\ProgramData\Unity\Unity_lic.ulf`, which Unity 2017 accepts. As on the Mac, the 2017 editor's own sign-in window can't load Unity's current login page.

Then run `build-shaders.cmd`. Its log is `Logs\build-shaders.log`. If the log shows Unity opened another project (the Mac editor reopens the last project it used, whatever `-projectPath` says), open this folder once with **Unity Hub → Projects → Add**, close the editor, and run it again.

`build-shaders.cmd` hasn't been run on Windows yet; every bundle so far was built on the Mac.

## Testing

Test a new bundle in the game on both platforms. The Mac game was used for every check so far. The Windows bundle is built the same way, but hasn't been tried in the Windows game yet.
