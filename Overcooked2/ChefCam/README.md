# ChefCam

A camera for each player on this PC instead of the one shared camera. Each camera keeps its chef in the middle, so nobody walks off the screen in a big kitchen.

## How it plays

- **SplitScreen** (the default): the window is split, one part per player on this PC: two side by side, three as two quarters on top and a wide half below, four in quarters. The views share **one HUD** (orders on top, coins and timer at the bottom), while each view shows the hover icons and progress bars over its own part of the kitchen.
- **Monitors** (Windows only): each player on this PC gets a monitor of their own, a full-screen window with its own HUD. With more players than monitors, the players on one monitor split it as above. **Monitor of each player** sets who goes where: in MOD Settings it shows your monitors laid out as Windows has them, each split the way ChefCam will split it, with a tile per player. Drag a tile onto a monitor, or press it (mouse, keyboard or controller) to send that player to the next monitor; **Players shown** changes how many tiles the drawing shows, and **Default order** clears it. In the config file it is plain text (`2,1`: player 1 on monitor 2, player 2 on monitor 1). Unity can't close a monitor it has opened, so a monitor nobody is on (Split screen chosen, Chef Cam off, back on the map) has its window hidden and shows the desktop again; those windows never take the focus from the game and stay out of the taskbar. On other systems Monitors works as SplitScreen, because opening a second display there can crash the game.
- **A view for each chef**: a view per chef instead of per player, so a player alone with two chefs sees both. Off, a player's view follows the chef they control and moves with the chef-switch button.
- **One player on this PC** (online, or alone): the whole screen follows that chef.
- **Follow chefs** off: the cameras stay put. Monitors still gives each player their monitor, showing the kitchen as the game frames it at the start (at that player's **Camera distance**); with SplitScreen it is the game's own camera, exactly as without the mod (every part would show the same picture).

Every setting takes effect on the next frame, also while the game is paused; **Camera distance** moves the camera while its slider is dragged or pressed.

The camera follows the chef across the floor at the kitchen's height with some slack (**Camera follow**), so small steps at a station don't move the picture, so a chef falling off the edge doesn't drag it down, and it cuts straight to a chef who teleports more than 8 m.

Only kitchens change; menus, the map and the lobby keep the game's camera. Online, each PC follows only its own chefs and nothing is sent, so other players don't need it.

## Languages

English, Vietnamese, Simplified Chinese and Traditional Chinese; any other game language shows English. It follows TiengViet's **LANGUAGE / NGÔN NGỮ** choice. The Chinese is in `lang.tsv`, kept with `Overcooked2\tools\langtable.py` (`sync ChefCam`, `export` / `import`, `check ChefCam`).

## Settings

`BepInEx\config\com.manhl.overcooked2.chefcam.cfg`, also in MOD Settings:

| Setting | Default | |
|---|---|---|
| General / Enabled (Follow chefs) | true | Whether the cameras follow the chefs. Off: with Monitors, every view keeps the kitchen camera's picture from when the views began (at that player's distance); with SplitScreen, the game's own camera. A config from before this switch with `Mode = Off` turns it off |
| General / Mode (View) | SplitScreen | SplitScreen or Monitors |
| General / PlayerMonitors (Monitor of each player) | empty | Monitors mode: the monitor of player 1, 2, 3 and 4, e.g. `2,1`; MOD Settings draws it as a monitor picker (`MonitorPicker.cs`). Empty: player 1 on monitor 1, player 2 on monitor 2, and so on. A monitor no player is on shows the desktop again (its window is hidden: Unity can't close it) |
| General / EveryChef (A view for each chef) | false | A view per chef instead of per player |
| General / Follow (Camera follow) | Calm | Calm: the chef moves about 1.8 m across (1.3 m up and down) before the camera moves, then it glides back onto them over about 2 s. Normal: 1 m and quicker. Tight: on the chef at every step (before this setting) |
| General / Player1Distance … Player4Distance (Camera distance: player 1 … 4) | 1 | How far each player's camera is from their chef, 0.5 to 2 times the kitchen camera's distance (smaller is closer). Players are counted in player order on this PC, so online the one local player is player 1; with EveryChef both of a player's chefs use theirs. Changes glide in straight away; in MOD Settings it is a slider that saves at every 0.05 step (MOD Settings' own slider only saves on release, and drops the change when the selection moves on); a farther camera's far clip plane grows with it |

## How it works

- **Views** (`Views.cs`): in a kitchen (a scene with `MultiplayerCamera`), it pauses the game's `MultiplayerCamera`, `FixedAspectRatioCamera` and `LockCameraAspectRatio`, keeps the kitchen camera as view 1 (taken off the game's screen-resize callback, and kept off if the game switches its group camera back on) and copies it (with its post-processing profile) for the others, then sets each camera's `rect` and `targetDisplay`. Every half second, and on the next frame after any setting changes, it checks the local players (`PlayerIDProvider.IsLocallyControlled`), their chefs and the settings, and rebuilds when they change; a setting change also gives it another try after an error. With no view on monitor 1, a camera that only clears keeps the main window from smearing. Each `LateUpdate` it moves every camera over its chef (`PlayerSwitchingManager.SelectedAvatar`) at the original angle and distance.
- **Icons and HUD** (`UiMirror.cs`): with two or more views, or a view on a monitor other than 1, each view gets a UI camera, and the game's `HoverIconCanvas` moves into view 1's camera-space canvas, which clips it to that view. Every other view gets a copy of that canvas, rebuilt in `Canvas.willRenderCanvases` from the original's images, texts and layout each frame, with every icon placed by that view's camera (`HoverIconUIController` places icons through the `_Offset` of a material, so each copy has its own material). The HUD stays one screen-wide overlay on the main monitor; in Monitors mode, the other monitors get copies of it the same way, drawn by a UI camera on that monitor (`ChefCam HUD n`): Unity 2017 draws an overlay on another monitor at the main monitor's size, so on a monitor of another resolution it came out shrunk into a corner. A camera canvas' `CanvasScaler` also reads the main monitor's size, so the copies and the hover icons on another monitor get their scale set from that monitor's size.
- **Monitors** (`Displays.cs`, Windows only): every frame it compares the monitors the views use with the shown ones. A change finds this game's "Unity Secondary Display" windows (`EnumWindows`, matched to Unity's displays by their top-left corner), makes them never take the focus and leave the taskbar (`WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`), and shows (`SW_SHOWNA`) or hides them. Unity keeps drawing to an open monitor, so while one is open vsync is off and frames are paced by the main monitor's refresh rate.
- **Patches** (`Patches.cs`): once a second monitor is open, `Display.RelativeMouseAt` answers from the real cursor (`GetCursorPos`), so UI raycasters on every monitor get the right point whatever the resolutions and positions; and every `OnGUI` of the loaded plugins returns early except on the main monitor, the only one IMGUI input reaches. With HostUtilities, its collision ping and "hide object under mouse" go through the view under the mouse.
- **Off, a scene change or an error** puts everything back: cameras, canvases, and the paused components.

- **Monitor picker** (`MonitorPicker.cs`, `DistanceSlider.cs`): registers a renderer for PlayerMonitors, and a slider for each Camera distance, through MOD Settings' API v1 (`RegisterRendererV1`, reached by name). Monitor places come from Windows (`EnumDisplayMonitors`, `EnumDisplaySettings`), in Unity's `Display.displays` order (the main monitor first, then left to right, then top to bottom); each monitor's split comes from the same `Views.Place` the cameras use. Without MOD Settings, or off Windows, nothing changes: the setting is still the text.

## With other mods

ChefCam is optional for other mods: they reach it by name (reflection), never by reference. What they can rely on:

- **Per view or screen-wide.** When `Views.All` has entries and every view's `Ui` is set (two or more views, or a view on a monitor other than 1), draw per view; otherwise draw screen-wide as without ChefCam. A view's `World` and `Ui` cameras share its `Rect` and its `Display` (0-based). `WorldToScreenPoint` and `pixelRect` of a view camera are in the pixels of that view's monitor, not `Screen`'s.
- **A canvas per view**: ScreenSpaceCamera with `worldCamera = view.Ui` is clipped to that view and never mirrored. CanvasScaler doesn't follow a camera's rect: set the canvas' `targetDisplay = view.Display` and its `scaleFactor` yourself each frame from `view.Ui.pixelRect` (as SlotPicker does).
- **Screen-wide canvases** (ScreenSpaceOverlay on display 0) are copied onto every other monitor that has a view, scaled so content laid out for the main screen still fits. To keep a root canvas off the other monitors, end its GameObject's name with `[ChefCam:local]` or give it a component whose type is named `ChefCamNoMirror`.
- **The mouse**: once a second monitor is open, `Display.RelativeMouseAt(Input.mousePosition)` gives x, y in that monitor's pixels and z = its display; with one monitor use `Input.mousePosition` on display 0. Code that hit-tests the mouse by hand must go through it. Simpler: `internal static bool Views.Mouse(out Camera world, out Vector3 pixel)` gives the `World` camera of the view under the mouse and the mouse in that camera's pixels (for `ScreenPointToRay`), false when no view is under it.
- **IMGUI** (`OnGUI`) of plugins is drawn on the main monitor only while a second monitor is open.

[UI Fixes](../UIFixes/README.md) moves the views that stand still (**Follow chefs** off) so that the HUD hides no station: after `Views.Follow` it adds to the position of each view's `World` camera. It reads `Plugin.Enabled`, `Views.All`, `Views.s_distance` and `World` by name, so keep those names.

## With LastFrontier

LastFrontier draws its station labels in every view and moves each view in its chapter pans: it reads `Views.All` and patches `Views.Aim` by name, so keep those names.

Players can split up between LastFrontier's places (a road sign moves only the chef who used it) only when **every PC** in the room runs ChefCam with Follow chefs on; LastFrontier reads `Plugin.Enabled` and `Plugin.Mode` by name for that (an older ChefCam has no `Enabled`, and Mode Off), so keep those names too. Otherwise the whole team travels together.

## With SlotPicker

SlotPicker draws its spot markers in every view and judges its directions through the view of the chef being moved: it reads `Views.All` and each view's `World` and `Ui` cameras and `Chefs` by name, so keep those names.

## Known limits

- Labels other mods place with `Camera.main.WorldToScreenPoint` follow view 1 only. ChefSkills' labels, SlotPicker's spot markers and LastFrontier's station labels are drawn in every view.
- Once a second monitor has been opened, vsync stays off and the frame rate is capped at the main monitor's refresh rate until the game closes (two monitors each waiting for their own vsync made it jump); the other monitor may tear.
- IMGUI windows of other mods (`OnGUI`) show on the main monitor only, while a second monitor is open.

## Build

```
build.cmd           build and install into the game (close the game first)
build.sh            macOS: build with mcs into .tools/chefcam-work
probe/run.sh        macOS: build, install with a probe plugin, play probe/steps.txt and keep screenshots
```

`OC2_BUILD_OUT` set: build into that folder instead (Release.ps1 uses it).
