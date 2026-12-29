# Lower Online Lag: Options After RelayNet 1.0

With RelayNet 1.0.0, the game's traffic goes over Steam Datagram Relay. The round trip to a friend in another country is still **70–80 ms**. This document looks at whether 20–30 ms is reachable and lists four options, each with what to do.

The game facts below were checked in the disassembled `Assembly-CSharp.dll` (Mac build).

---

## 0. Short answer

**Distance sets the floor.** 20–30 ms is only possible if the friend is within about 1,000–1,500 km of cable. If not, Option 4 can hide the delay, but nothing can remove it.

| Option | Saves | Cost |
|---|---|---|
| 1. Higher frame rate on both PCs | Up to 33 ms per side if a PC runs at 30 fps | Settings only |
| 2. Wired connection | 5–20 ms, plus fewer spikes | A cable |
| 3. Let Steam try a direct connection | 5–20 ms, only for nearby countries and open routers | Setting `DirectConnection` (RelayNet 1.1) |
| 4. Client-side prediction | Makes the delay *feel* gone; the round trip stays the same | Setting `PredictActions` (RelayNet 1.1), pick-up and put-down only |

Do 1 and 2 first, because they're free. Then measure (section 2) and use section 7 to pick between 3 and 4.

---

## 1. The physical floor

Light in fibre covers about 200 km per millisecond, and cable routes are longer than a straight line. These are rough typical figures, not measurements:

| Friend in (from Vietnam) | Typical best round trip |
|---|---|
| Thailand, Cambodia, Laos | 30–50 ms |
| Singapore, Malaysia, Hong Kong | 35–50 ms |
| Japan, Korea, Taiwan | 60–90 ms |
| Australia | 120+ ms |
| Europe, US | 180–250+ ms |

RelayNet adds no delay of its own. Every relay send uses `k_nSteamNetworkingSend_NoNagle`, so Steam doesn't hold messages back to batch them (`Relay.cs` `TrySend`).

- [ ] Note the friend's country and compare it with the table

---

## 2. Measure first

The F9 overlay shows two numbers per player, and they point to different fixes.

| Number | What it measures | If it is 70–80 ms |
|---|---|---|
| Relay ping (`Steam relay 48 ms via sgp`) | The network path alone, as Steam measures it | The route is the limit: Options 2 and 3 |
| game RTT | Relay ping plus the game's own delay on both PCs | If it is well above relay ping, the gap is frame timing: Option 1 |

Each side reads incoming messages once per frame (in the transport's `Update`), so every frame of waiting adds to game RTT. The data centre code after `via` (sgp, hkg, tyo) shows where the relay goes through.

- [ ] Write down relay ping, game RTT and the data centre code from one match
- [ ] Get the same numbers from the friend's overlay

---

## 3. Option 1: frame rate on both PCs

**The game does not run at a fixed 30 fps.** Its code never sets `Application.targetFrameRate`. Its only frame setting is the V-Sync option (class `VSync`, an `Option<VSync.States>`), which sets `QualitySettings.vSyncCount` to 0 or 1.

| V-Sync | Frame rate | Worst wait per side |
|---|---|---|
| On | The monitor's refresh rate: 60 Hz gives 60 fps, 144 Hz gives 144 fps | 17 ms at 60 Hz, 7 ms at 144 Hz |
| Off | As fast as the PC can draw | A few ms on a decent PC |

The game only drops to 30 fps when the PC can't keep up, or when the graphics driver or a laptop power mode caps it. Frame time counts on both sides: a message waits for the receiver's next frame, and the reply waits for the next frame on the other side.

`LatencyMeasure.SyncFrequencyPerSecond` is 10, so game RTT updates within a second of a change.

- [ ] Check both PCs' fps during a match with Steam's FPS counter (Steam Settings → In Game)
- [ ] Turn V-Sync off on both PCs and compare game RTT
- [ ] On laptops, plug in and use a high-performance power mode
- [ ] Optional: show each PC's fps in the RelayNet overlay

---

## 4. Option 2: wired connection

An Ethernet cable on both PCs typically removes 5–20 ms, and also the spikes Wi-Fi adds when the network is busy. It needs no code.

- [ ] Play one match with both PCs wired and compare the overlay numbers
- [ ] If a cable isn't possible: 5 GHz Wi-Fi, near the router, nothing else downloading

---

## 5. Option 3: let Steam try a direct connection (RelayNet 1.1)

Steam Datagram Relay can also try a direct UDP path to the friend (ICE) and switch to it only when it measures faster. Between neighbouring countries that can save 5–20 ms. It saves nothing when the relay route is already the shortest, or when a router blocks direct UDP.

**Trade-off:** a direct connection shows each player's IP address to the other, so this setting should be opt-in and off by default.

### Plan

1. Add a config entry `DirectConnection` (default `false`), with English and Vietnamese descriptions through `Lang.T` like the other settings.
2. In `SteamMessages.Init`, also get `ISteamNetworkingUtils` through `SteamClient.GetISteamGenericInterface`. Try the newest version string first (`SteamNetworkingUtils004`), then older ones.
3. When `DirectConnection` is on, call `SetConfigValue` at global scope before any session opens:
    - set `P2P_Transport_ICE_Enable` to Private | Public, which allows local and public addresses;
    - leave `P2P_Transport_ICE_Penalty` and `P2P_Transport_SDR_Penalty` at their defaults, so Steam picks the path by measured ping.
4. Call it through the vtable, like the other methods, with a thiscall stub on 32-bit Windows.
5. Log the result, and the value read back with `GetConfigValue`.
6. In the overlay, show `direct` instead of the data centre when `SessionInfo` says the session isn't relayed.

### Check before coding

- Checked against the current Steamworks SDK headers (`steamnetworkingtypes.h`, `isteamnetworkingutils.h`): `k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable` is 104, Private | Public is 2 | 4, Global scope and Int32 are both 1. In `SteamNetworkingUtils004`, `InitRelayNetworkAccess` is inline, not virtual, so `SetConfigValue`, `GetConfigValue` and `GetConfigValueInfo` are vtable slots 16, 17 and 18. Only 004 is used: older versions have another layout. Before writing, RelayNet asks `GetConfigValueInfo` for value 104's name and stops unless it is `P2P_Transport_ICE_Enable`.
- Still open: whether the Steam client's own setting (Steam Settings → In Game → Steam Networking) overrides the game's value. The default value (-1) means "use the user's setting". If the overlay never shows `direct` with both players on, set that option to allow direct connections on both PCs too.

### Test

Both players turn `DirectConnection` on, play one match, then compare the overlay with a match where it's off. If the overlay never shows `direct`, a router blocks it, and the relay stays in use as before.

- [x] Look up the enum values and vtable slots
- [x] Build RelayNet 1.1 with `DirectConnection`
- [ ] Test on the Mac (x86_64) and on Windows (32-bit)

---

## 6. Option 4: client-side prediction

Prediction hides the round trip instead of shortening it. It's the only option that can make 80 ms *feel* like 20 ms, and the largest and riskiest of the four.

**Why it's needed:** the host runs the kitchen (the `Server*` classes), so the host plays with no delay. The other player's pick-ups, put-downs, chops and throws are requests to the host. Each one shows on their screen only after a full round trip.

### Scope

- On the client only, show the player's own action straight away: the item in hand, chopping started, the throw begun.
- The host stays in charge. When its answer arrives, keep the prediction if it matches, and snap back to the host's version if it doesn't.
- Start with the most common action (pick up and put down), measure how it feels, then widen.
- Only the client needs the mod. The host runs unchanged.

### Risks

- A wrong guess makes items jump back or flicker, for example when both players grab the same plate.
- Plates, pans, sinks, conveyors and level events each need their own handling.
- Mistakes can break the game's sync and end the session, so it needs long real-match testing.

### What the game code shows

- Pick-up: `ClientPlayerControlsImpl_Default.Update_Carry` sends `ClientMessenger.ChefEventMessage(PickUp, chef, target)` and nothing moves. The host answers with a carry event, and `ClientPlayerAttachmentCarrier.CarryItem` puts the item in the hand.
- Put-down: `PlayerControlsHelper.PlaceHeldItem_Client` sends `ChefEventMessage(Place, chef, handler)`. The answer calls `ClientPlayerAttachmentCarrier.TakeItem`, and the station gets the item.
- Already predicted by the game: chopping and other interactions (`m_predictedInteracted`) and items riding conveyors (`ConveyorPrediction`). Chef movement is local.

### Prototype (RelayNet 1.1, `PredictActions`)

When the request goes out, RelayNet hides the item's meshes and draws a copy (meshes and materials only, no colliders or scripts) where the item is about to be. When `CarryItem` / `TakeItem` runs with the host's answer, a prefix removes the copy and shows the real meshes before the game's own code runs. If no answer comes within about two round trips (from the game's own RTT, 0.25–1.2 s), the copy goes. No game state is changed, so a wrong guess can't break sync. Only items whose destination is known are predicted: an item lying loose or on a counter going to the hand, and an item going onto an empty counter that accepts it.

- [x] Study the client interaction flow in the game code
- [x] Build a pick-up and put-down prototype
- [ ] Play real matches as the client and check how it feels, and how often the overlay counts "undone"

---

## 7. Decision guide

| What the overlay shows | What it means | Do next |
|---|---|---|
| game RTT more than about 15 ms above relay ping | Frame timing causes the gap | Option 1 on both PCs |
| Relay ping well above the floor in section 1 | The route is the limit | Option 2, then Option 3 |
| Relay ping near the floor, game RTT near relay ping | The network is as good as it gets | Option 4, or accept the delay |

Until then, the player who hosts never feels lag, so swapping hosts between sessions shares the delay fairly.
