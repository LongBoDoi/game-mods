# ChefCam

A camera for each player on this PC instead of the one shared camera. Each camera keeps its chef in the middle, so nobody walks off the screen in a big kitchen.

## How it plays

- **SplitScreen** (the default): the window is split, one part per player on this PC: two side by side, three as two quarters on top and a wide half below, four in quarters. The views share **one HUD** (orders on top, coins and timer at the bottom), while each view shows the hover icons and progress bars over its own part of the kitchen.
- **Monitors** (Windows only): each player on this PC gets a monitor of their own, a full-screen window with its own HUD. With more players than monitors, the players on one monitor split it as above. **Monitor of each player** sets who goes where: in MOD Settings it shows your monitors laid out as Windows has them, each split the way ChefCam will split it, with a tile per player. Drag a tile onto a monitor, or press it (mouse, keyboard or controller) to send that player to the next monitor; **Players shown** changes how many tiles the drawing shows, and **Default order** clears it. In the config file it is plain text (`2,1`: player 1 on monitor 2, player 2 on monitor 1). On other systems Monitors works as SplitScreen, because opening a second display there can crash the game.
- **A view for each chef**: a view per chef instead of per player, so a player alone with two chefs sees both. Off, a player's view follows the chef they control and moves with the chef-switch button.
- **One player on this PC** (online, or alone): the whole screen follows that chef.
- **Use Chef Cam** off: the game's own camera, exactly as without the mod.

The camera follows the chef across the floor at the kitchen's height with some slack (**Camera follow**), so small steps at a station don't move the picture, so a chef falling off the edge doesn't drag it down, and it cuts straight to a chef who teleports more than 8 m.

Only kitchens change; menus, the map and the lobby keep the game's camera. Online, each PC follows only its own chefs and nothing is sent, so other players don't need it.

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with `Overcooked2\tools\langtable.py` (`sync ChefCam`, `export` / `import`, `check ChefCam`).

## Settings

`BepInEx\config\com.manhl.overcooked2.chefcam.cfg`, also in MOD Settings:

| Setting | Default | |
|---|---|---|
| General / Enabled (Use Chef Cam) | true | Off: the game's own camera. A config from before this switch with `Mode = Off` turns it off |
| General / Mode (View) | SplitScreen | SplitScreen or Monitors |
| General / PlayerMonitors (Monitor of each player) | empty | Monitors mode: the monitor of player 1, 2, 3 and 4, e.g. `2,1`; MOD Settings draws it as a monitor picker (`MonitorPicker.cs`). Empty: player 1 on monitor 1, player 2 on monitor 2, and so on. A monitor that has been opened stays black until the game closes (Unity can't close it) |
| General / EveryChef (A view for each chef) | false | A view per chef instead of per player |
| General / Follow (Camera follow) | Calm | Calm: the chef moves about 1.8 m across (1.3 m up and down) before the camera moves, then it glides back onto them over about 2 s. Normal: 1 m and quicker. Tight: on the chef at every step (before this setting) |
| General / Player1Distance … Player4Distance (Camera distance: player 1 … 4) | 1 | How far each player's camera is from their chef, 0.5 to 2 times the kitchen camera's distance (smaller is closer). Players are counted in player order on this PC, so online the one local player is player 1; with EveryChef both of a player's chefs use theirs. Changes glide in straight away; a farther camera's far clip plane grows with it |

## How it works

- **Views** (`Views.cs`): in a kitchen (a scene with `MultiplayerCamera`), it pauses the game's `MultiplayerCamera`, `FixedAspectRatioCamera` and `LockCameraAspectRatio`, keeps the kitchen camera as view 1 (taken off the game's screen-resize callback, and kept off if the game switches its group camera back on) and copies it (with its post-processing profile) for the others, then sets each camera's `rect` and `targetDisplay`. Every half second it checks the local players (`PlayerIDProvider.IsLocallyControlled`), their chefs and the settings, and rebuilds when they change. Each `LateUpdate` it moves every camera over its chef (`PlayerSwitchingManager.SelectedAvatar`) at the original angle and distance.
- **Icons and HUD** (`UiMirror.cs`): with two or more views, each view gets a UI camera, and the game's `HoverIconCanvas` moves into view 1's camera-space canvas, which clips it to that view. Every other view gets a copy of that canvas, rebuilt in `Canvas.willRenderCanvases` from the original's images, texts and layout each frame, with every icon placed by that view's camera (`HoverIconUIController` places icons through the `_Offset` of a material, so each copy has its own material). The HUD stays one screen-wide overlay on the main monitor; in Monitors mode, the other monitors get copies of it the same way.
- **Off, a scene change or an error** puts everything back: cameras, canvases, and the paused components.

- **Monitor picker** (`MonitorPicker.cs`): registers a renderer for PlayerMonitors through MOD Settings' API v1 (`RegisterRendererV1`, reached by name). Monitor places come from Windows (`EnumDisplayMonitors`, `EnumDisplaySettings`), the main one first as in Unity's `Display.displays`; each monitor's split comes from the same `Views.Place` the cameras use. Without MOD Settings, or off Windows, nothing changes: the setting is still the text.

## With LastFrontier

LastFrontier draws its station labels in every view and moves each view in its chapter pans: it reads `Views.All` and patches `Views.Aim` by name, so keep those names.

Players can split up between LastFrontier's places (a road sign moves only the chef who used it) only when **every PC** in the room runs ChefCam switched on; LastFrontier reads `Plugin.Enabled` and `Plugin.Mode` by name for that (an older ChefCam has no `Enabled`, and Mode Off), so keep those names too. Otherwise the whole team travels together.

## With SlotPicker

SlotPicker draws its spot markers in every view and judges its directions through the view of the chef being moved: it reads `Views.All` and each view's `World` and `Ui` cameras and `Chefs` by name, so keep those names.

## Known limits

- Other mods' labels placed with `Camera.main.WorldToScreenPoint` (ChefSkills' labels over chefs) follow view 1 only. SlotPicker's spot markers and LastFrontier's station labels are drawn in every view.
- With views on two or more monitors, vsync is off and the frame rate is capped at the main monitor's refresh rate (two monitors each waiting for their own vsync made it jump); the other monitor may tear. Vsync comes back when the views end.

## Build

```
build.cmd           build and install into the game (close the game first)
build.sh            macOS: build with mcs into .tools/chefcam-work
probe/run.sh        macOS: build, install with a probe plugin, play probe/steps.txt and keep screenshots
```

`OC2_BUILD_OUT` set: build into that folder instead (Release.ps1 uses it).
