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
3. The host presses **F8** (or **Co-op** in the main menu) and chooses **Host online (Steam)**, then
   **Invite friends**, which opens Steam's invite window.
4. Friends accept the invite, or click **Join game** on the host in their Steam friends list. Their
   game goes to the main menu if needed, connects, and loads the host's kitchen.

Each friend appears as a chef in their own colour, with their Steam name over their head. **F9**
shows or hides the connection overlay (each player's ping and route). **F8 → Leave** ends the
session for you. When the host leaves, everyone else goes back to the main menu.

## What is shared, and who decides

The host's game owns the kitchen. A player who joins gets a copy of the host's kitchen exactly as it
is at that moment. From then on every change is sent to everyone:

| | How |
|---|---|
| Items (ingredients, pans, plates, tools) | Whoever last picked up, threw or bumped an item moves it, and the others follow. An item in someone's hand can't be taken by anyone else. New items (taken from a crate, cut pieces) and removed ones (binned, served) appear and disappear for everyone. |
| Cooking state | Every game heats food from the same stoves. Whoever moved an item last also sends its temperature, doneness, seasoning and liquids about once a second, so nobody drifts apart. |
| Stoves, ovens, doors, drawers, timers, lights | Sent when anyone changes them. Timers that run on their own (microwave, oven timers, frier oil) are corrected by the host every 2 seconds. |
| Fire | Only the host's game starts and spreads fire; everyone else sees the host's fires. Anyone can put them out. |
| Orders, clock, money, fame, day end | Only the host's game makes orders, runs the clock and keeps the money. A dish served by a friend is scored on their game and paid on the host's. The day ends for everyone at once. |
| Pausing | Menus still open, but the kitchen keeps running while you're in a session. |

**Saves:** only the host's game saves. A friend's game never writes saves while it is showing the
host's kitchen, and their own saves are left alone.

## Not covered yet

- DLC kitchens and modes (Pizza, Sushi, Baking, BBQ, Shelter), challenges, Cooking School, tutorials.
  The co-op panel says why a kitchen can't be shared.
- Recipe unlocks, perks and skills, decorations, contests and the juror are the host's only.
- The kitchen's random "box of stuff" is different for each player.
- Machines that make things by themselves (kneading machine, dough machine) may not start for others.
- If two players grab the same item at the same instant, the host decides who gets it. The other
  player's hand lets go of it.

## Settings

`BepInEx\config\com.manhl.cookingsim.relaycoop.cfg`

| Setting | Default | |
|---|---|---|
| `Session.MaxPlayers` | `4` | Most players in one kitchen, host included (2–4) |
| `Keys.CoopPanel` | `F8` | Opens the co-op panel |
| `Keys.Stats` | `F9` | Shows or hides the connection overlay |
| `Display.ShowStats` | `true` | Show the overlay while in a session |
| `Testing.TcpPort` | `27641` | Port for the direct connection used for testing (below) |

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
direct (TCP) connection for testing: **F8 → Testing → Host direct / Join direct** (`127.0.0.1`).
The game also accepts these command-line options:

| Option | |
|---|---|
| `-relaycoop-host direct` / `steam` | host as soon as the main menu is up |
| `-relaycoop-host steamsocket` | host over Steam without a lobby: nobody can join, but the log shows whether the Steam relay works on this PC |
| `-relaycoop-panel` | open the co-op panel at the main menu |
| `-relaycoop-join direct:<address>` / `steam:<lobby id>` | join as soon as the main menu is up |
| `-relaycoop-sandbox` | host: then open a Sandbox in the base kitchen |
| `-relaycoop-windowed [WxH]` | keep this copy in a window (default 960x540) |
| `-relaycoop-tcpport <n>` | TCP port for this copy only |
| `-relaycoop-selftest` | once the kitchen is shared, each copy picks up, puts down, cuts, heats, throws and bins items and clicks a stove knob, and the other copy checks its own kitchen and logs `SelfTest PASS` or `SelfTest FAIL` for each check |

Start `CookingSim.exe` directly for this, with a `steam_appid.txt` containing `641320` next to it,
so Steam doesn't restart it.
