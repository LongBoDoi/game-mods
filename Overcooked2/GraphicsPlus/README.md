# GraphicsPlus

Better image quality for Overcooked! 2, and a cinematic look: kitchens filmed like miniatures, fires and stoves that really light the room, film-like colour and glow, heat haze over flames and optional cartoon ink outlines. Chefs, food and pans get glossy highlights and reflections, the level's lamps light whoever walks under them, polished floors reflect the kitchen and sunlight hangs in the air. Underneath: supersampling, better anti-aliasing, real shadows, better ambient occlusion and sharper textures. Everything follows the game's Quality option and is adjustable while you play.

## What it can and can't do

The game runs on Unity 2017.4 with its built-in forward renderer. Its files already contain most of what GraphicsPlus uses: Unity's Post Processing Stack, with shaders for ambient occlusion, depth of field, TAA, FXAA, bloom and tone mapping, and the engine's shadow, light and texture-filtering settings. Most of it is turned off or set low, and GraphicsPlus switches it on and tunes it. Several effects need shaders the game doesn't have (the miniature focus band, heat haze, ink outlines, rich materials, better ambient occlusion, floor reflections and light shafts). GraphicsPlus carries its own for those, built with the game's Unity version (see [Shaders](Shaders/README.md)).

- **No DLSS, FSR or frame generation.** They lower the rendering resolution or invent frames to gain frame rate, and this game already runs fast at full resolution, so there's nothing for them to win back. Frame generation would also add input lag. Adding DLSS to a 2017 Unity build would need a native graphics hook and motion vectors for every object. GraphicsPlus goes the other way: it spends frame rate on quality.
- **No new art or engine.** The models, textures and Team17's own shading stay the same, and the game stays on its Unity 2017 engine (a newer Unity can't load the shipped game). What changes is how it's filmed and lit: lens, live light from fire and lamps, highlights and reflections laid over the game's materials, colour, edges, shadows, contact shading and texture sharpness.
- **Only local.** Nothing is sent online, so other players don't need it, and it doesn't change gameplay.

## What it changes

| | Game | GraphicsPlus at the game's High Quality |
|---|---|---|
| Supersampling | none | the 3D scene drawn at **1.5×** your resolution, then shrunk to fit |
| Anti-aliasing | FXAA (blurry) | **MSAA 4x** (also offers 2x, 8x, TAA, sharper FXAA) |
| Shadows | set by Quality (none on the lowest) | **soft**, *very high* resolution, 2 cascades |
| Ambient occlusion | off | **on**, GraphicsPlus's own: soft shading in corners and under objects |
| Texture filtering | off | **16x** anisotropic |
| Detail distance | set by Quality (0.4 on the lowest) | **2** |
| Per-pixel lights | set by Quality (4 on the lowest) | **8** |
| Texture resolution | set by Quality | always **full** |
| Bloom, colour, vignette | the level's own look | unchanged by default; bloom, saturation, contrast and brightness can be adjusted |

The Cinematic settings below come on as well; they're the change you notice first.

**Supersampling** gives the biggest improvement: palm leaves, railings and counter edges stop shimmering. It's also the most expensive setting (2× means 4× the pixels). The menus, order tickets, progress bars and icons are drawn at your normal resolution and aren't affected.

## Cinematic

| Setting | Default | What you see |
|---|---|---|
| **Miniature** | Light | The kitchen is filmed like a model on a table through a long lens: the whole kitchen stays sharp, and what is in front of it (trees, beams, the street) and behind it goes soft. *Strong* is the full miniature look. Only in kitchens. |
| **Kitchen Lights** | On | Live lights where there's fire. Fire pits and barbecues glow, hobs, ovens and fryers light up while they cook, and anything that catches fire lights the kitchen around it, flickering, and casts shadows when shadows are on. **Kitchen Light Strength** scales them (0.25×–2×). |
| **Film Look** | On | The kitchen is rendered in high dynamic range and developed like film (ACES tone mapping): flames, lamps and sunlight keep their colour instead of clipping to flat white. It adds no glow of its own (the game's white flashes when serving, chopping or throwing turned into glare); turn on **Bloom** for that. |
| **Heat Haze** | On | Hot air shimmers above fires, fire pits and anything cooking. |
| **Ink Outlines** | Off | Cartoon ink lines around chefs, counters and everything in the kitchen. *Thin* or *Bold*. Off by default because it changes the game's art style. |

Almost every light the level designers placed is *baked* into the level's textures: it brightens the walls and floor it was baked onto, but nothing that moves, and a fire lights nothing at all. That's why Kitchen Lights stand out, especially in the night and cave kitchens.

## Materials and light

| Setting | High | What you see |
|---|---|---|
| **Rich Materials** | On | Chefs, customers, food, pans and plates get glossy highlights from the sun, fires and lamps, reflections of the kitchen on smooth and metal surfaces (pans shine, plates look glazed) and a soft rim of light. It's drawn as a second layer over the game's own material, so chef colours, the highlight on what you can pick up and burnt food look as the game draws them. |
| **Live Lamps** | On | The level's lamps, candles and spotlights are baked into its textures: they brighten the walls and floor but never a chef walking under them. With this on, each one also lights chefs, customers, held food, pans and plates, and only those, so the level isn't lit twice. |
| **Floor Reflections** | 0.35 | The kitchen floor reflects the counters, chefs and pans standing on it, like a polished floor. 0 = off. From the game's high camera the reflections show mostly near the bases of counters and chefs. |
| **Light Shafts** | 0.5 | Sunlight hangs in the air: beams through gaps in walls and trees, and shadows with depth. Works in kitchens with a sun, whatever the shadow settings. 0 = off. |
| **Better AO** | On | GraphicsPlus's own ambient occlusion in place of the game's: measured in metres and following the shape of surfaces, so corners and the ground under chefs and pans darken while flat floors stay clean. Uses AO Strength and AO Quality, and needs Ambient Occlusion on. |

## In game

Everything is in the game's own menus, and works with a pad, keyboard or mouse like the rows around it:

- **Settings → Game Settings** (main menu): an **Advanced Graphics** row right after Quality. Press it to open the **Advanced Graphics** screen with every setting; Game Settings comes back when you leave it. The first setting, **Enabled On/Off**, switches the whole mod, to compare with the game's own look. Changes apply as you make them, so the van behind shows the result. **Save** or Back (Esc / B) keeps them; **Cancel** puts back what they were when the screen opened.
- **Pause menu inside a level**: a **Graphics** button above Quit opens the same **Advanced Graphics** screen, so you can see the result in the kitchen as you change them. **Save** or Back (Esc / B) keeps the changes; **Cancel** puts back what they were when the screen opened.
- The same settings are on its page in **MOD Settings**, if you have it.

**Previews.** Next to the list, both screens show what the selected setting does: a picture of a kitchen with the setting at the value its row is on, and the setting's description beside it. Every value of every row has its own picture, so stepping the value left and right swaps the picture in place and the change stands out. A strip along the bottom of the picture names the value (marking the default), shows a dot for each of the row's values with the current one lit and the default tinted, and says how far the picture is zoomed in: each setting's pictures are cropped to where it makes its difference (*4x zoom* for anti-aliasing and render scale, a whole-screen view for brightness or vignette). The pictures are screenshots from the game with every other setting at its default, except where another one would hide this one (anti-aliasing is shown at render scale 1, render scale without anti-aliasing, the shadow settings without Miniature's blur and shadow resolution with hard shadows), or where it needs its parent on (bloom strength and threshold with Bloom on). Texture Filtering and Shadow Cascades have no picture either, and say why: the camera looks almost straight down, so floors are never seen at the angle anisotropic filtering sharpens, and in the sunny kitchens tried every number of cascades gave exactly the same picture. Detail Distance and Full-Res Textures have no picture: in the game's own kitchens they make no visible difference (every Quality level already loads full-size textures, and the kitchens have no level-of-detail models).

**Moving through the list.** Up and down move one row; the list scrolls just far enough to keep the selected row in view, as the game's own lists do, in both screens. With a mouse, the preview shows the row under the pointer; a pad or keyboard move goes back to the selected row.

**Settings that belong to another** are indented under it with a dash, and greyed out while it's off: the shadow settings under Shadows, AO Strength, AO Quality, AO Spread and Better AO under Ambient Occlusion, Kitchen Light Strength under Kitchen Lights, Bloom Strength and Bloom Threshold under Bloom. A greyed row can still be selected, and its preview says which setting to turn on, but its value can't be changed.

## Benchmark

The orange **▶ RUN BENCHMARK** bar at the top of Advanced Graphics (main menu only) finds the best settings your computer holds at 60 fps. It is a button, not a setting: pressing it asks once, then the game plays two demo kitchens on its own for 2 to 3 minutes.

- **Real play.** Two chefs are played by a script through the game's own controls: they take fish from the crates, chop it, plate it and serve it, while a fire burns on a counter and the hobs are on. Every run plays the same way. The round's timer is held.
- **Without other mods.** For the run, every other installed mod (ChefSkills, Slot Picker, Level Browser, Clean Plates, Throw Any and so on) is set aside: its Harmony patches come off the game, its scene handlers are taken off and its components are switched off, so the kitchens play as the game ships them and every computer is measured on the same work. Kept running: Tieng Viet, MOD Settings and Mod Updater, which only change words, fonts and menus. Everything is put back as soon as the last kitchen is unloaded, before the main menu comes back; the log lists what was set aside and put back.
- **Highest first.** It starts at the Highest preset and lowers one setting at a time, the most expensive for the least visible difference first, passing through High, Medium, Low and Super Low on the way. Each test settles for a second, then measures for four. A test passes when the frame rate averages at least 97 % of 60 (or of the monitor's refresh rate, if that is lower) and 95 % of frames take no longer than 1 / 51 s. The first kitchen finds the highest passing step (presets first, then a binary search between two presets); the second checks it and steps down if needed.
- **Measured as the game.** The chefs' script does its looking around while each kitchen loads: where every counter, board, crate and hatch is, and the route to each. During the frames that are measured it only reads those lists and searches nothing; the only memory it takes is the strip's text when a number on it changes. Its code is compiled while the kitchen loads, so no first-time compile lands in a measured frame. Its own time is measured on every one of those frames and written to the log with each test's result (`own work … µs/frame`, split into the chefs, the strip and the Back check).
- **On screen** a strip at the top left shows the kitchen, the setting being tested, the frame rate and a progress bar. The bar estimates from the most tests the search may still need, so it never goes back; when the search finishes early it jumps ahead. Back or Esc stops the run and changes nothing.
- **The result** comes back to the main menu as a dialog: the recommended settings, the frame rate in each kitchen, and what was lowered. **Apply** sets it: a result that matches a preset becomes that preset (the game's own Quality option is saved too), anything else becomes Custom. The look-only settings (Ink Outlines, colour, bloom, vignette, Kitchen Light Strength) keep your own values. **Keep my settings** leaves everything as it was.
- It can't run online, with other players in the game, or with unsaved Game Settings changes; the bar is greyed and its preview says why. If the game closes during a run, your settings are put back the next time it starts.

There are no keyboard shortcuts, and no frame rate counter; Steam's own (Settings → In Game → In-game FPS counter) works.

All changes apply immediately. With GraphicsPlus off, every value goes back to what the game set.

## Quality

GraphicsPlus follows the game's own **Quality** option (Settings → Game Settings), which gets two more choices after the game's levels: **Highest** and **Custom**. Every GraphicsPlus setting except **Enabled** belongs to the presets. Like the game's other options, a new Quality takes effect when you press **Save**; Cancel drops it.

| | Super Low | Low | Medium | High | **Highest** |
|---|---|---|---|---|---|
| Miniature | off | off | Light | Light | Light |
| Kitchen Lights | off | on | on | on | on |
| Film Look, Heat Haze, Rich Materials | off | off | on | on | on |
| Live Lamps, Better AO | off | off | off | on | on |
| Floor Reflections | off | off | off | 0.35 | 0.5 |
| Light Shafts | off | off | off | 0.5 | 0.75 |
| Ink Outlines | off | off | off | off | off |
| Render scale | 1 (off) | 1 (off) | 1.25 | 1.5 | 2 |
| Anti-aliasing | game's | FXAA | MSAA 2x | MSAA 4x | MSAA 8x |
| Shadows | game's | hard, medium, 1 cascade | soft, high, 2 cascades | soft, very high, 2 cascades | soft, ultra, 4 cascades |
| Ambient occlusion | off | off | on, low | on, medium | on, high |
| Per-pixel lights | game's | 4 | 6 | 8 | 16 |
| Texture filtering | game's | 4x | 8x | 16x | 16x |
| Detail distance | game's | 1 | 1.5 | 2 | 3 |
| Full-res textures | game's | on | on | on | on |
| Bloom, vignette, saturation, contrast, brightness | the level's own | | | | |

Super Low is the game's own look. High is every setting's default. **Custom** keeps the settings as you set them.

Highest also sets the game's own quality to its top level (High). Changing any setting by hand, in Advanced Graphics, the pause menu, MOD Settings or the config file, turns Quality to **Custom**. Cancel in Advanced Graphics or the pause screen undoes the switch to Custom along with the change. Ink Outlines and the look settings (bloom, vignette, colour) are the same in every preset, so turning one of them on is a Custom choice.

## Performance

Roughly from cheapest to most expensive: texture filtering and detail distance (nearly free), heat haze, ink outlines, Live Lamps, Rich Materials (each object drawn once more), per-pixel lights and Kitchen Lights (each lit station draws the objects near it once more), Film Look, Floor Reflections, MSAA, Miniature, Better AO, Light Shafts (the kitchen drawn once more from the sun), shadows (*Ultra* uses an 8192 shadow map; a burning fire's light casts shadows in every direction), then supersampling.

Measured on a Mac with an M2 Pro (the game runs there through Rosetta and OpenGL), in a busy mine kitchen: Super Low to High all hold the game's 75 FPS; Highest runs at about 45, mostly from Render scale 2 with MSAA 8x.

The **Benchmark** (above) finds the right settings for your computer on its own. By hand: if the frame rate drops, lower **Render scale** first (1.25, or 1 to turn it off), then MSAA. On a recent graphics card, try Render scale 2. MSAA and supersampling multiply, so 2× with MSAA 8x is very heavy.

## Updates

**Mod Updater updates GraphicsPlus like the other mods** once it is installed, and its page in MOD Settings can install or remove it. You can also run `Install.cmd` from a release and pick **GraphicsPlus**, or use `Install.cmd -Only GraphicsPlus`.

## How it works

- **Menus.** The rows are copies of the game's own Resolution row (a left/right selector), the way TiengViet adds its language row, so they look and navigate like the game's. The Advanced Graphics row is a copy of the Screen Area Adjustment row, and its screen a copy of Game Settings, opened the way the game opens one screen from another. The pause screen is a copy of the pause menu's Mode Settings screen, and its button a copy of the Controls button. The Resolution row comes with the main menu's asset bundle, and a copy made during a level loses its scripts, so the pause screen's rows are made while the main menu is loaded, kept for the whole session, lent to each level's pause menu, and taken back out just before a level is unloaded.
- **Supersampling.** The simplest method, pointing the camera at a bigger texture, would shift the game's progress bars and icons, because they're placed by the camera's pixel size. Instead, a hidden copy of each 3D camera (same position, lens and post-processing profile, copied every frame) renders the scene into a texture *Render scale* times larger. The game's camera keeps its normal size, draws nothing itself, and shows that texture, halved in steps (each 2×2 block averaged) down to the screen size.
- **Post-processing.** Every kitchen camera already has a Post Processing Stack profile set up by the level designers (FXAA, vignette, a colour look-up table). GraphicsPlus changes only the features whose setting differs from *Game*. It saves the profile's own values the first time and puts them back when you switch back. The game's ambient occlusion is Team17's version: it needs a small noise texture and a blur, which some kitchens' profiles don't have, so GraphicsPlus uses the game's own 4×4 noise (`Noise 1`) and a blur of 2.
- **Quality settings.** The game sets shadows, anti-aliasing and the rest when you change Quality in Settings, and some levels change the shadow settings while they're loaded. GraphicsPlus checks each value every frame. When the game has changed one, it remembers the new value as the game's own and then applies its own setting again.
- **Miniature.** The game's own depth of field, focused on the kitchen. The kitchen is found from its counters and stations (every one is an `AttachStation`), as a box from the floor to a chef's height, measured again every two seconds since some kitchens move. A real lens can only be sharp at one distance, so GraphicsPlus swaps a modified copy of the game's depth-of-field shader onto the material the game makes (`MaterialFactory.Get`): its first pass, which decides how blurred each pixel is, keeps the kitchen's whole depth sharp and blurs more the further something is in front of it or behind it. Every other pass is unchanged, so the game's own component drives it. Without GraphicsPlus's shaders (an unsupported graphics card), it falls back to the game's lens, fitted each frame so the kitchen's near and far edges stay almost sharp, which gives a much milder effect.
- **Kitchen Lights.** Twice a second GraphicsPlus finds the cooking stations (`CookingStation`: fire pits and barbecues always, hobs, ovens, fryers and burners while their `ClientCookingStation` is cooking or their flame effect shows) and everything on fire (`ClientFlammable.GetAllOnFire`, with its fire strength). Each gets a real-time point light, flickering from two noise curves and fading in and out. These lights are local to your screen: the stations and fires are the ones the game already shows you.
- **Film Look.** HDR on the kitchen camera, ACES tone mapping and +0.2 exposure in the profile's colour grading (added to the level's own grading, if it has some). No bloom unless the Bloom setting is on. While MSAA is on, the supersampled image is HDR whatever Film Look says: on the Mac (OpenGL) MSAA into a non-HDR texture was far slower.
- **Heat haze and ink outlines.** Drawn over the finished picture, after the game's post-processing, on the camera that renders the kitchen. The haze moves the picture with rising ripples inside a column above each flame (up to eight at once, from the same flames Kitchen Lights finds). The outlines darken a pixel where the depth of the scene jumps or bends, fade with distance, and leave out whatever Miniature blurs.
- **Rich Materials.** Every moving object drawn with one of Team17's opaque materials (`Overcooked_2/…`, one material, not lightmapped) gets a second material, the Rich Overlay shader, drawn additively on top with the same texture coordinates. It reads the object's own `_Roughness`/`_Metallic` (or the packed `_SAORRoughnessGMetallicBAO` map) and adds GGX highlights for the sun and every real-time light, reflections and a rim; characters (`OC2_Character_*`) get less gloss and more rim. The reflections come from GraphicsPlus's own cubemap of the kitchen (a hidden camera at a chef's head height in the middle of the kitchen, filmed one face per frame when the kitchen is found and every 20 seconds after), so the level's own materials keep the reflections they had. The overlays are taken off again when the setting or the mod is switched off.
- **Live Lamps.** Every point and spot light the level baked gets a real-time twin with the same colour, strength, range and cone. Its culling mask keeps only the layers of things that move (Players, Beings, Attachments, HeldAttachments, AttachedBackpack, PlayersRespawn and the plates' layer 19), and it follows the lamp if the level dims or switches it.
- **Better AO, Floor Reflections, Light Shafts.** Drawn on the opaque scene (`ImageEffectOpaque`), before smoke, fire and the game's colour grading. Each pixel's position is rebuilt from the depth texture and the camera's corner rays. Better AO takes 8, 12 or 16 samples in a half-metre hemisphere at half resolution, then blurs them without crossing edges, and replaces the game's AO. Floor Reflections apply only to level pixels at the kitchen floor's height (where its stations stand) inside the kitchen, and march the mirrored view ray across the depth of the picture, so only what is on screen can be reflected. Light Shafts render the kitchen from the sun each frame with a depth-only replacement shader (1024², orthographic, around the kitchen), then march 40 steps of air per pixel at half resolution through that view.
- **Benchmark.** The demo kitchens (`s_sushi_1_1`, `s_sushi_1_4`) are loaded the way a lobby starts a level (`ServerMessenger.LoadLevel`, Party mode) and left the way Quit does. Each chef gets a scripted controller in place of a pad (`PlayerControls.SetControlSchemeData` with buttons and sticks of its own), so picking up, chopping and serving go through the game's code. Routes come from a 0.4 m grid of where a chef fits, built from the kitchen's colliders: while the kitchen loads, a distance field to every station is worked out (Dijkstra), and a chef steps to the neighbouring cell nearest its goal. Items on stations are read from the station (`InspectItem`) or the board, with a small physics query as the last resort. A chef that makes no progress for 2 seconds dashes, then is moved on. The steps tested are the [Quality](#quality) table's columns with the settings in between; frames slower than 4× the median are left out of the average when they are rare (a texture loading once), and counted when they repeat (stutter). The settings are saved to `BepInEx/config/graphicsplus-benchmark.restore` before the run and put back from it after a crash.
- **Lights.** Lights the level gave hard shadows get soft ones. With *Ultra* shadow resolution, shadow-casting directional lights get an 8192 shadow map. Lights the level made shadowless stay that way.

## Settings

`BepInEx\config\com.manhl.overcooked2.graphicsplus.cfg`. Every setting can also be changed in the game's menus and in MOD Settings. In the menus a number steps through a short list of useful values; a value typed into the file that is not on the list shows as the nearest one.

The Advanced Graphics screen, the pause menu's Graphics screen and MOD Settings all list them in
the order below: the switch and preset, then what the preset sets (image, textures, lighting:
shadows, ambient occlusion, then lights), then the looks laid over it (cinematic, then colour and
glow).

| Setting | Default | |
|---|---|---|
| `General.Enabled` | `true` | Master switch |
| `General.Quality` | `FollowGame` | `FollowGame` (the game's Quality level), `Highest`, `Custom`; see [Quality](#quality). Every default below is the High preset |
| `Image.RenderScale` | `1.5` | 1–3; 1 = no supersampling |
| `Image.AntiAliasing` | `Msaa4x` | `Game`, `Off`, `Fxaa`, `Msaa2x`, `Msaa4x`, `Msaa8x`, `Taa` |
| `Textures.FullResTextures` | `true` | |
| `Textures.Anisotropic` | `X16` | `Game`, `Off`, `X2`, `X4`, `X8`, `X16` |
| `Textures.LodBias` | `2` | 0 = the game's Quality setting |
| `Lighting.Shadows` | `Soft` | `Game`, `Off`, `Hard`, `Soft` |
| `Lighting.ShadowResolution` | `VeryHigh` | `Game`, `Low`, `Medium`, `High`, `VeryHigh`, `Ultra` (8192 for the main light) |
| `Lighting.ShadowCascades` | `Two` | `Game`, `One`, `Two`, `Four` |
| `Lighting.ShadowDistance` | `0` | metres; 0 = what each level asks for |
| `Lighting.AmbientOcclusion` | `true` | |
| `Lighting.BetterAO` | `true` | needs `Lighting.AmbientOcclusion` |
| `Lighting.AOIntensity` | `1.25` | 0–3 |
| `Lighting.AOQuality` | `Medium` | `Low`, `Medium`, `High` samples |
| `Lighting.AORadius` | `0.35` | 0.1–1. The game's AO measures this on screen, not in metres. Lower spreads it wider but turns grainy below about 0.25 |
| `Lighting.PixelLights` | `8` | 0 = the game's Quality setting |
| `Lighting.LiveLamps` | `true` | |
| `Lighting.RichMaterials` | `true` | |
| `Lighting.FloorReflections` | `0.35` | 0–1; 0 = off |
| `Lighting.LightShafts` | `0.5` | 0–2; 0 = off |
| `Cinematic.Miniature` | `Light` | `Off`, `Light`, `Strong` |
| `Cinematic.FilmLook` | `true` | |
| `Cinematic.KitchenLights` | `true` | |
| `Cinematic.KitchenLightStrength` | `1` | 0.25–2 |
| `Cinematic.HeatHaze` | `true` | |
| `Cinematic.Outlines` | `Off` | `Off`, `Thin`, `Bold` |
| `Effects.Brightness` | `0` | exposure in stops |
| `Effects.Contrast` | `1` | |
| `Effects.Saturation` | `1` | 1 = the game's colours |
| `Effects.Bloom` | `false` | |
| `Effects.BloomIntensity` | `0.3` | |
| `Effects.BloomThreshold` | `0.95` | |
| `Effects.Vignette` | `true` | false removes the darkened corners |

## Test checklist

On Windows, with the game's Quality setting at its lowest and then its highest:

1. Settings → Game Settings: the Advanced Graphics row is after Quality; pressing it opens the Advanced Graphics screen. Turning Enabled off and on changes the van behind straight away. Cancel puts it back; Save and Back keep it; either way the selection returns to the Advanced Graphics row, and Back again closes Game Settings.
2. A kitchen: shadows under counters and palm trees; soft shading where counters meet the floor; order tickets, the timer and progress bars sit in the right place and are sharp.
3. In a level, Pause → Graphics: change Render scale to 1, then 2; the HUD doesn't move. Cancel puts it back, Save and Back keep it, and the selection returns to the Graphics button. Do it again in the next level (the screen's rows are kept between levels).
4. Try each anti-aliasing mode. With TAA, check for trails behind running chefs.
5. Settings → Game Settings → Quality: step through Super Low … High, Highest, Custom and Save each; Advanced Graphics shows each level's values. Pick Highest and press Cancel, then Discard: nothing changes. Change one setting in Advanced Graphics: Quality shows Custom. In a level, change a setting in Pause → Graphics, then Cancel: Quality goes back to what it was. Switch GraphicsPlus off: the game's values for that Quality level return.
6. Cinematic: in a kitchen with trees or beams in front (Campfire Cook Off, the mines), Miniature blurs them while every counter stays sharp; Strong blurs more, still not the kitchen. Let a pan burn: the fire lights the counters and chefs around it, its light fades when it's put out, and hot air shimmers above it. A fire pit or barbecue kitchen glows. Film Look off and on: bright things keep their colour instead of going flat white, and serving or chopping flashes don't spread into glare. Ink Outlines Thin and Bold: lines around chefs and counters, none on blurred trees.
7. The main menu, the world map and a menu over a kitchen: no Miniature blur where there's no kitchen.
8. Materials and light: pans shine and plates look glazed, chefs keep their colours, and the highlight on what a chef can pick up still shows. In the mines, a chef under a lantern is lit by it. The sushi kitchen's floor reflects counter bases. At the beach and the campsite the air in the sun is brighter than in shade. Switch Better AO off and on: corners and the ground under chefs darken, and flat floors show no stripes.
9. Quality: step through Super Low … Highest and check Advanced Graphics shows each column of the [Quality](#quality) table; change any row and Quality shows Custom.
10. Online with a friend who doesn't have it: nothing changes for them.
11. Watch the frame rate (Steam's FPS counter) in a busy kitchen, with a fire burning, at High and Highest.
12. Previews: in Advanced Graphics and in Pause → Graphics, move through every row with a pad, the keyboard and the mouse; the picture, its value strip and the description follow the selected row, and stay on the last row when Save or Cancel is selected. Step a row's value left and right: the picture, the value name and the lit dot follow at once, and the default value says so. Switch the language (TiengViet): labels and descriptions follow. The list scrolls to keep the selected row in view, down to Vignette and back up, and with the mouse the preview follows the row under the pointer.
13. Child rows: turn Ambient Occlusion off; AO Strength, AO Quality, AO Spread and Better AO grey out and can't be changed, and their preview says to turn Ambient Occlusion on. Same for Shadows, Kitchen Lights and Bloom.
14. Benchmark: from the main menu, press RUN BENCHMARK and Start. Both kitchens play with chefs serving, the strip at the top shows the tests and its progress bar fills, and the result dialog appears on the main menu. Apply, then open Advanced Graphics: the values match. Run again and press Back during a kitchen: the main menu comes back and nothing changed. Run again and choose Keep my settings: nothing changed.

## Build

```
build.cmd           build and install into the game
build.cmd deploy    also copy into the game's BepInEx\plugins\GraphicsPlus (game closed)
```

`build.cmd` embeds the shader bundles from `Bundles\` and the preview pictures from `Previews\` (both committed) into GraphicsPlus.dll; it doesn't need Unity. To change a shader, edit it under `Shaders\Assets\GraphicsPlus` and rebuild the bundles with Unity 2017.4.8f1, the game's own version: `Shaders\build-shaders.cmd` on Windows or `Shaders/build-shaders.sh` on a Mac. Either one builds the bundles for both platforms. [Shaders/README.md](Shaders/README.md) explains how to install that Unity version inside the repo (`.tools\Unity-2017.4.8f1`) on each.

The preview pictures come from the game itself, with `PreviewCapture\` (Windows, game closed, Steam running):

```
powershell -ExecutionPolicy Bypass -File PreviewCapture\capture.ps1 -Out <shots folder>
python PreviewCapture\make_previews.py <shots folder>
```

`capture.ps1` builds a throwaway plugin (`Capture.cs`), backs up `BepInEx\config`, starts the game through Steam and runs `steps.txt`: it loads each kitchen in it, lights a fire, holds the kitchen still and takes a full-screen screenshot for every value of each setting; then it closes the game and puts the config back and the plugin away. It takes about ten minutes, with the game full screen. `make_previews.py` (Pillow) crops every setting's screenshots to the same spot, where its values differ most unless `crops.tsv` gives a centre, at the zoom `crops.tsv` gives, and writes `Previews\<key>.<value index>.jpg` and `Previews\zoom.tsv`.
