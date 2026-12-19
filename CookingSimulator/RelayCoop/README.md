# RelayCoop — online co-op for Cooking Simulator

Cooking Simulator is single-player. This mod lets 2–4 friends cook in the same kitchen online. Each
player walks around as their own chef and uses the kitchen as usual, and everyone sees the same
kitchen: items picked up, put down, cut, thrown, binned or heated; stove knobs, oven and cupboard
doors, drawers, timers and fires; orders, the clock and the money.

Players connect through **Steam Datagram Relay** (Valve's relay network, `SteamNetworkingSockets`).
No port forwarding is needed, and nobody sees anyone else's IP address.

## Playing

1. Everyone installs the mod (see the [game README](../README.md)).
2. The host opens the kitchen to share: **Career** or **Sandbox**, in the base kitchen or the
   skyscraper kitchen.
3. The host picks **Co-op** in the main menu or the pause menu (or presses **F8**) and chooses **Host online (Steam)**, then
   **Invite friends**, which opens Steam's invite window.
4. Friends accept the invite, or click **Join game** on the host in their Steam friends list. Their
   game goes to the main menu if needed, connects, and loads the host's kitchen.

Each friend appears as a chef in their own colour, with their Steam name over their head. **F9**
shows or hides the connection overlay (each player's ping and route). **F8 → Leave** ends the
session for you. When the host leaves, everyone else goes back to the main menu.

## Playing on one PC (local co-op)

Up to 4 players on one PC, each with their own monitor and controller. Each extra player gets their
own copy of the game in their own window, joined to Player 1's kitchen like an online friend. So
everything in the next section applies to them too, and online friends can join the same kitchen.

1. Start the game as usual (from Steam).
2. Press **F7** (or **F8 → Add a player**). A window opens for Player 2; press F7 again for Players 3
   and 4. **Shift+F7** closes the most recently opened one.
3. Player 2 presses **LB + RB together** on a controller. That controller is theirs from now on,
   and stops working in Player 1's window.
4. Player 1 opens a Career or Sandbox kitchen. The other windows join it on their own.

| Players | Enough monitors | One monitor |
|---|---|---|
| 2 | a monitor each | left and right halves (or top and bottom) |
| 3–4 | a monitor each while there are enough, otherwise players on one monitor share it | quarters |

**Settings → Co-op** (a tab in the game's own Settings window, from the main menu or the pause menu)
chooses this. Changes apply at once; open windows move straight away:

- **Co-op screens** (with two or more monitors): *A monitor each* or *Split screen* (everybody on
  Player 1's monitor).
- **Two on a screen**: *Side by side* or *Top / bottom*.
- **Player 1 … 4**: which monitor each player gets, or with split screen which part of the screen
  (picking a part someone else has swaps the two of them). Before anyone else has joined, Players 1
  and 2 are shown so you can set this up ahead of time.

- **Player 1** keeps the keyboard, the mouse, and every controller nobody else has taken.
- **Every other player** needs a controller (tested with Xbox-style XInput controllers). Their window
  never takes the keyboard from Player 1, even when clicked, and stays on top of other apps.
- Player 1 hosts for the other windows by themselves (on this PC only). To have online friends join
  as well, use **F8 → Host online (Steam)** as usual: the other windows rejoin the new session.
- Only Player 1's window plays sound (`Local.GuestSound` turns it on for the others). Rumble goes to
  each player's own controller.
- While windows are open, each one draws no faster than its monitor's refresh rate (or the game's FPS
  setting when lower), because they share one graphics card. Every window logs `Frames: …` to its
  BepInEx log every 10 seconds.
- The other players' windows keep their own data in
  `Documents\Wastelands-Interactive\CookingSim\LocalCoop\Player<n>\`: saves, a copy of `settings.ini`
  (refreshed from Player 1's at every start), PlayerPrefs, and their Unity log. They never write
  Player 1's saves, settings or PlayerPrefs. Unity's own window settings (in the registry, shared by
  every copy) are put back once every window has closed.
- Closing Player 1's game closes the other windows.

## What is shared, and who decides

The host's game owns the kitchen. A player who joins gets a copy of the host's kitchen exactly as it
is at that moment. From then on every change is sent to everyone:

| | How |
|---|---|
| Items (ingredients, pans, plates, tools) | Whoever last picked up, threw or bumped an item moves it, and the others follow. If an item settles a little differently on someone's screen, it goes back to where the player moving it has it. An item in someone's hand can't be taken by anyone else, and neither can a tool they are using in its own mode (seasoning, cutting, pouring): it stays theirs until they finish. An item someone else is still moving (being put down or thrown) can be picked up once it lands. New items (taken from a crate, cut pieces) and removed ones (binned, served) appear and disappear for everyone. A fish moves as one piece, the way it moves for whoever carries it. The mop's head, handle and holder look the same for everyone, also for a mop a save left lying out. |
| Cooking state | Every game heats food from the same stoves. Whoever moved an item last sends its temperature, and the temperature of the liquid in a pot, ten times a second, so every thermometer shows the same; its doneness, seasoning and liquids follow about once a second, so nobody drifts apart. Seasoning or pouring onto food takes that food over, so it is sent from the game of whoever seasoned it. A bottle or bag pours by tilting only in its holder's game; the others get what it poured and how much is left in it. Filling a ladle, pipette or pot from a bottle or pot takes that bottle or pot over the same way. |
| Stoves, ovens, doors, drawers, timers, lights | Sent when anyone changes them. A door knocked off its hinges breaks for everyone. Timers that run on their own (microwave, oven timers, frier oil) are corrected by the host every 2 seconds. |
| Fire | Only the host's game starts and spreads fire; everyone else sees the host's fires. Anyone can put them out. |
| Orders, clock, money, fame, day end | Only the host's game makes orders, runs the clock and keeps the money. A dish served by a friend is scored on their game and paid on the host's. The day ends for everyone at once. |
| Shop | What anyone buys appears for everyone, in the buyer's hand; a pack, can or bottle shows the same pieces left and the same lid on or off for everyone. A recipe bought or upgraded by anyone is bought for everyone, with its ingredients in everyone's shop and fridges. |
| Pausing | Menus still open, but the kitchen keeps running while you're in a session. |

**Saves:** only the host's game saves. A friend's game never writes saves while it is showing the
host's kitchen, and their own saves are left alone.

## Not covered yet

- DLC kitchens and modes (Pizza, Sushi, Baking, BBQ, Shelter), challenges, Cooking School, tutorials.
  The co-op menu says why a kitchen can't be shared.
- Recipe unlocks, perks and skills, decorations, contests and the juror are the host's only.
- The kitchen's random "box of stuff" is different for each player.
- Machines that make things by themselves (kneading machine, dough machine) may not start for others.
- If two players grab the same item at the same instant, the host decides who gets it. The other
  player's hand lets go of it.
- Dirt and stains: each game keeps its own, so mopping cleans the floor only for the player mopping.

## Settings

`BepInEx\config\com.manhl.cookingsim.relaycoop.cfg`

| Setting | Default | |
|---|---|---|
| `Session.MaxPlayers` | `4` | Most players in one kitchen, host included (2–4) |
| `Keys.CoopPanel` | `F8` | Opens the co-op menu (in a kitchen, through the pause menu) |
| `Keys.Stats` | `F9` | Shows or hides the connection overlay |
| `Display.ShowStats` | `true` | Show the overlay while in a session |
| `Testing.TcpPort` | `27641` | Port for the direct connection used for testing (below) |
| `Local.AddPlayerKey` | `F7` | Opens a window for another player on this PC; with Shift, closes the last one |
| `Local.Layout` | `Auto` | `Auto`: each player on their monitor (`PlayerMonitors`); `SplitScreen`: always share Player 1's monitor |
| `Local.TwoPlayerSplit` | `SideBySide` | Two players on one monitor: `SideBySide` or `Stacked` |
| `Local.PlayerMonitors` | empty | Monitor of Player 1, 2, 3, 4, e.g. `2,1` (monitor 1 = the main one); empty = Player 1's monitor first |
| `Local.PlayerOrder` | empty | Order in which players split a shared monitor, e.g. `2,1` puts Player 2 left (or on top) |
| `Local.FrameRateCap` | `0` | Highest frame rate per window while playing together; `0` = the monitor's refresh rate |
| `Local.GuestSound` | `false` | Sound in the other players' windows too |
| `Local.AutoHost` | `true` | Host for the other windows when Player 1 is not in a session |
| `Local.PlayersAtStart` | `1` | Open this many windows (Player 1 included) at the main menu; also `-relaycoop-players <n>` |

## How it works

The game assumes one player everywhere (`Player.Me` has over a thousand uses). Its actions, its
context strategies and its hand all belong to that one player. So every game runs its own player and
its own interactions unchanged, and the mod sends the *results* (where an item ended up, which switch
mode was set, which order started) instead of key presses.

- **Joining** (`Sync/Snapshot.cs`): the host's game builds a save in memory (the game's own
  `.cssave` format) and sends it. The friend's game loads it with the game's own `LoadGame`, from
  `Saves\Coop\`, a folder the game's save list doesn't show.
- **Identity** (`Sync/SceneKeys.cs`): items keep the `GlobalId` the save gives them. New items get ids
  from a range that belongs to the player who made them, so nobody has to ask the host. Items placed
  in the scene itself, and fixed things (switches, doors, counters), get an id from their place in the
  kitchen's hierarchy, because the game's own ids repeat.
- **Network** (`Net/`): one host, and everyone else connects to it. The host applies a friend's
  message and passes it on to the others. Events go reliably; positions go 20 times a second and may
  be dropped. Big messages (the kitchen) are sent in pieces. Messages for a friend who is still
  loading wait in a queue, so they see the kitchen and then everything that happened since, in order.
- **Avatars** (`Sync/Players.cs`): a simple chef built from shapes, with no colliders, so it never
  blocks clicks or movement.

## Testing on one PC

Two copies of the game can't both use one Steam account for the Steam connection, so there is a
direct (TCP) connection for testing, started from the command line (`-relaycoop-host direct` in one
copy, `-relaycoop-join direct:127.0.0.1` in the other). The game accepts these command-line options:

| Option | |
|---|---|
| `-relaycoop-host direct` / `steam` | host as soon as the main menu is up |
| `-relaycoop-host steamsocket` | host over Steam without a lobby: nobody can join, but the log shows whether the Steam relay works on this PC |
| `-relaycoop-panel` | open the co-op menu at the main menu |
| `-relaycoop-join direct:<address>` / `steam:<lobby id>` | join as soon as the main menu is up |
| `-relaycoop-sandbox` | host: then open a Sandbox in the base kitchen |
| `-relaycoop-load <save>` | host: then load this save instead, e.g. `quicksave` |
| `-relaycoop-windowed [WxH]` | keep this copy in a window (default 960x540) |
| `-relaycoop-tcpport <n>` | TCP port for this copy only |
| `-relaycoop-players <n>` | open windows for local co-op at the main menu (with `-relaycoop-selftest`, they run it too) |
| `-relaycoop-selftest` | once the kitchen is shared, each copy picks up, puts down, cuts, heats, throws, pushes and bins items, clicks a stove knob, breaks a door, unlocks a recipe and buys one of each kind of ingredient from the shop (opening a bottle, taking from a pack); then both compare every object in their kitchens (place, look, owner), and the other copy checks its own kitchen and logs `SelfTest PASS` or `SelfTest FAIL` for each check. The other copy also follows each pick-up and put-down on its screen and checks it moves the way it moves for the player doing it. The host also mops a little and hangs the mop up |
| `-relaycoop-selftest-buy` | with `-relaycoop-selftest`: only buy a salmon each and pass it around (a quick check) |
| `-relaycoop-selftest-buyall` | with `-relaycoop-selftest`: buy every product on sale and every fish or bird (unlocked for the test, not paid), the two players taking turns; each is carried, put down, picked up again and taken by the other player |

Start `CookingSim.exe` directly for this, with a `steam_appid.txt` containing `641320` next to it,
so Steam doesn't restart it.
