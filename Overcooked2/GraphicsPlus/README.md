# GraphicsPlus

Better image quality for Overcooked! 2: supersampling, better anti-aliasing, real shadows, ambient occlusion and sharper textures, all adjustable while you play.

## What it can and can't do

The game runs on Unity 2017.4 with its built-in forward renderer. Its files already contain everything below: Unity's Post Processing Stack, with shaders for ambient occlusion, TAA, FXAA and bloom, and the engine's shadow and texture-filtering settings. Most of it is turned off or set low. GraphicsPlus switches these on and tunes them. It doesn't add new shaders.

- **No DLSS, FSR or frame generation.** They lower the rendering resolution or invent frames to gain frame rate, and this game already runs fast at full resolution, so there's nothing for them to win back. Frame generation would also add input lag. Adding DLSS to a 2017 Unity build would need a native graphics hook and motion vectors for every object. GraphicsPlus goes the other way: it spends frame rate on quality.
- **No new lighting model or textures.** The art stays the same. What changes is how cleanly it's drawn: edges, shadows, contact shading and texture sharpness.
- **Only local.** Nothing is sent online, so other players don't need it, and it doesn't change gameplay.

## What it changes

| | Game | GraphicsPlus default |
|---|---|---|
| Supersampling | none | the 3D scene drawn at **1.5×** your resolution, then shrunk to fit |
| Anti-aliasing | FXAA (blurry) | **MSAA 4x** (also offers 2x, 8x, TAA, sharper FXAA) |
| Shadows | set by Quality (none on the lowest) | **soft**, *very high* resolution, 2 cascades |
| Ambient occlusion | off | **on**: soft shading in corners and under objects |
| Texture filtering | off | **16x** anisotropic |
| Detail distance | set by Quality (0.4 on the lowest) | **2** |
| Per-pixel lights | set by Quality (4 on the lowest) | **8** |
| Texture resolution | set by Quality | always **full** |
| Bloom, colour, vignette | the level's own look | unchanged by default; bloom, saturation, contrast and brightness can be adjusted |

**Supersampling** gives the biggest improvement: palm leaves, railings and counter edges stop shimmering. It's also the most expensive setting (2× means 4× the pixels). The menus, order tickets, progress bars and icons are drawn at your normal resolution and aren't affected.

## In game

- **F10** opens the panel: every setting, with arrows to change it while the kitchen stays in view. It also shows the frame rate and the resolution the scene is drawn at. Point at a setting to see what it does. Use the mouse.
- **F11** switches GraphicsPlus on and off, to compare with the game's own look.
- The same settings are on its page in **MOD Settings**, if you have it.

All changes apply immediately. With GraphicsPlus off, every value goes back to what the game set.

## Performance

Roughly from cheapest to most expensive: texture filtering and detail distance (nearly free), per-pixel lights, MSAA, shadows (*Ultra* uses an 8192 shadow map), ambient occlusion, then supersampling.

If the frame rate drops, lower **Render scale** first (1.25, or 1 to turn it off), then MSAA. On a recent graphics card, try Render scale 2. MSAA and supersampling multiply, so 2× with MSAA 8x is very heavy.

## Updates

**Mod Updater doesn't update GraphicsPlus.** A new version could look different or cost more frame rate, so you decide when to take it. Mod Updater doesn't list GraphicsPlus in its update dialog, doesn't reload it, and the installer's `-Update` (what Mod Updater runs when the game closes) neither adds it nor upgrades it. To install or update it, run `Install.cmd` from a release and pick **GraphicsPlus**, or use `Install.cmd -Only GraphicsPlus`.

## How it works

- **Supersampling.** The simplest method, pointing the camera at a bigger texture, would shift the game's progress bars and icons, because they're placed by the camera's pixel size. Instead, a hidden copy of each 3D camera (same position, lens and post-processing profile, copied every frame) renders the scene into a texture *Render scale* times larger. The game's camera keeps its normal size, draws nothing itself, and shows that texture, halved in steps (each 2×2 block averaged) down to the screen size.
- **Post-processing.** Every kitchen camera already has a Post Processing Stack profile set up by the level designers (FXAA, vignette, a colour look-up table). GraphicsPlus changes only the features whose setting differs from *Game*. It saves the profile's own values the first time and puts them back when you switch back. The game's ambient occlusion is Team17's version: it needs a small noise texture and a blur, which some kitchens' profiles don't have, so GraphicsPlus uses the game's own 4×4 noise (`Noise 1`) and a blur of 2.
- **Quality settings.** The game sets shadows, anti-aliasing and the rest when you change Quality in Settings, and some levels change the shadow settings while they're loaded. GraphicsPlus checks each value every frame. When the game has changed one, it remembers the new value as the game's own and then applies its own setting again.
- **Lights.** Lights the level gave hard shadows get soft ones. With *Ultra* shadow resolution, shadow-casting directional lights get an 8192 shadow map. Lights the level made shadowless stay that way.

## Settings

`BepInEx\config\com.manhl.overcooked2.graphicsplus.cfg`. Every setting can also be changed on the F10 panel and in MOD Settings.

| Setting | Default | |
|---|---|---|
| `General.Enabled` | `true` | Master switch (F11) |
| `General.PanelKey` | `F10` | Opens the panel |
| `General.ToggleKey` | `F11` | Switches GraphicsPlus on and off |
| `Image.RenderScale` | `1.5` | 1–3; 1 = no supersampling |
| `Image.AntiAliasing` | `Msaa4x` | `Game`, `Off`, `Fxaa`, `Msaa2x`, `Msaa4x`, `Msaa8x`, `Taa` |
| `Lighting.Shadows` | `Soft` | `Game`, `Off`, `Hard`, `Soft` |
| `Lighting.ShadowResolution` | `VeryHigh` | `Game`, `Low`, `Medium`, `High`, `VeryHigh`, `Ultra` (8192 for the main light) |
| `Lighting.ShadowCascades` | `Two` | `Game`, `One`, `Two`, `Four` |
| `Lighting.ShadowDistance` | `0` | metres; 0 = what each level asks for |
| `Lighting.AmbientOcclusion` | `true` | |
| `Lighting.AOIntensity` | `1.25` | 0–3 |
| `Lighting.AORadius` | `0.35` | 0.1–1. The game's AO measures this on screen, not in metres. Lower spreads it wider but turns grainy below about 0.25 |
| `Lighting.AOQuality` | `Medium` | `Low`, `Medium`, `High` samples |
| `Lighting.PixelLights` | `8` | 0 = the game's Quality setting |
| `Textures.Anisotropic` | `X16` | `Game`, `Off`, `X2`, `X4`, `X8`, `X16` |
| `Textures.LodBias` | `2` | 0 = the game's Quality setting |
| `Textures.FullResTextures` | `true` | |
| `Effects.Bloom` | `false` | |
| `Effects.BloomIntensity` | `0.3` | |
| `Effects.BloomThreshold` | `0.95` | |
| `Effects.Vignette` | `true` | false removes the darkened corners |
| `Effects.Saturation` | `1` | 1 = the game's colours |
| `Effects.Contrast` | `1` | |
| `Effects.Brightness` | `0` | exposure in stops |

## Test checklist

On Windows, with the game's Quality setting at its lowest and then its highest:

1. Main menu: the van looks sharper with GraphicsPlus on; F11 switches between the two looks; F10 opens the panel, and the arrows change settings immediately.
2. A kitchen: shadows under counters and palm trees; soft shading where counters meet the floor; order tickets, the timer and progress bars sit in the right place and are sharp.
3. Set Render scale to 1, then 2: the panel's "scene drawn at" follows, and the HUD doesn't move.
4. Try each anti-aliasing mode. With TAA, check for trails behind running chefs.
5. Change Quality in the game's Settings while GraphicsPlus is on: its values come back within a frame. Switch GraphicsPlus off: the game's values for that Quality level return.
6. Online with a friend who doesn't have it: nothing changes for them.
7. Watch the frame rate on the panel in a busy kitchen.

## Build

```
build.cmd           build and stage in ..\dist\
build.cmd deploy    also copy into the game's BepInEx\plugins\GraphicsPlus (game closed)
```
