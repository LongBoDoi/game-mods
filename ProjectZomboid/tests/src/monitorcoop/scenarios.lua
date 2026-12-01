--[[
    What each player should see of the others, played through offline against stubs.lua and the
    mod's real MonitorCoop.lua. The layout (set up by LuaTests.java) puts player one on the right
    hand monitor and player two on the left one - the arrangement where anything that still
    treats the window as one screen shows up.

        player two: 2560x1440 at 0,0        player one: 2560x1440 at 2560,0
--]]

local checks, failures = 0, {}
local function is(what, expected, actual)
    checks = checks + 1
    if expected ~= actual then
        failures[#failures + 1] = what .. ": expected " .. tostring(expected) .. ", got " .. tostring(actual)
    end
end

players[0] = Player.new(0)
players[1] = Player.new(1)
local pad = { player = 1 }
JoypadState.players[2] = pad
JoypadState.joypads[2] = pad
local controller = JoypadControllerData.new(pad)

local function hud(x, player)
    local window = ISUIElement:new(x, 50, 200, 100)
    window.playerNum = player
    window:addToUIManager()
    return window
end
local hudOne = hud(2600, 0)
local hudTwo = hud(50, 1)

MainScreen.instance = MainScreen:new()
local menu = MainScreen.instance
menu:instantiate()
menu:addToUIManager()
menu:setVisible(false)

function runLive()
    -- Player one opens the pause menu with the keyboard.
    fire("OnKeyPressed", ESC)
    is("P1's menu is open", true, menu:isVisible())
    is("P1's menu is on P1's monitor", 2560, menu:getX())
    is("P1's menu is one monitor wide", 2560, menu:getWidth())
    is("P1's menu is laid out for one monitor", 2560, menu.sawScreen)
    is("P1's options panel fits one monitor", 2560 * 0.7, menu.optionsWidth)
    is("P1's menu does not pause P2", 1, speed)
    is("P1's menu leaves the paused message alone", true, pausedMessage)
    is("P1's menu puts P1's HUD away", false, hudOne:isVisible())
    is("P1's menu leaves P2's HUD alone", true, hudTwo:isVisible())
    is("P1's menu does not hide the whole UI", true, globalUIVisible)

    notes = {}
    controller:onPressButton("A")
    is("P2 plays on while P1 is in the menu", "player 1 pressed A", notes[1])
    is("P2's controller does not take over P1's menu", nil, pad.focus)
    controller:onPauseButtonPressed()
    is("P2's Start does not close P1's menu", true, menu:isVisible())

    fire("OnKeyPressed", ESC)
    is("P1 closes their menu", false, menu:isVisible())
    is("P1's HUD comes back", true, hudOne:isVisible())
    is("still nobody paused", 1, speed)

    -- Player two opens it with their controller, while player one is placing something.
    cell:setDrag("ghost", 0)
    controller:onPauseButtonPressed()
    is("P2 opening their menu keeps P1's carpentry ghost", "ghost", cell:getDrag(0))
    is("P2's menu is open", true, menu:isVisible())
    is("P2's menu is on P2's monitor", 0, menu:getX())
    is("P2's menu is one monitor wide", 2560, menu:getWidth())
    is("P2's controller drives P2's menu", menu, pad.focus)
    is("P2's menu puts P2's HUD away", false, hudTwo:isVisible())
    is("P2's menu leaves P1's HUD alone", true, hudOne:isVisible())
    is("P2's menu does not pause P1", 1, speed)
    cell:setDrag(nil, 0)
    fire("OnKeyPressed", ESC)
    is("P1's Escape does not close P2's menu", true, menu:isVisible())
    ToggleEscapeMenu(ESC)       -- "Return to game", from inside the menu
    is("P2 leaves their menu", false, menu:isVisible())
    is("P2's HUD comes back", true, hudTwo:isVisible())
    is("P2's controller goes back to playing", nil, pad.focus)

    -- A map each.
    ISWorldMap.ToggleWorldMap(1)
    local mapTwo = ISWorldMap_instance
    is("P2's map is open", true, mapTwo ~= nil and mapTwo:isVisible())
    is("P2's map is on P2's monitor", 0, mapTwo:getX())
    is("P2's map is one monitor wide", 2560, mapTwo:getWidth())
    is("P2's map does not pause P1", 1, speed)
    is("P2's map holds P2 still", true, players[1]:isBlockMovement())
    is("P2's map does not hold P1 still", false, players[0]:isBlockMovement())

    ISWorldMap.ToggleWorldMap(0)
    local mapOne = ISWorldMap_instance
    is("P1 gets a map of their own", true, mapOne ~= mapTwo)
    is("P1's map is on P1's monitor", 2560, mapOne:getX())
    is("both maps are open", true, mapOne:isVisible() and mapTwo:isVisible())
    is("P1's map holds P1 still", true, players[0]:isBlockMovement())
    is("P2 is still held by their own map", true, players[1]:isBlockMovement())

    drawn(mapTwo)
    is("drawing P2's map keeps it one monitor wide", 2560, mapTwo:getWidth())
    is("drawing a map leaves the world on for the others", true, world.draw)

    ISWorldMap.ToggleWorldMap(1)
    is("P2 closes their map", false, mapTwo:isVisible())
    is("P1's map stays open", true, mapOne:isVisible())
    is("P2 is free again", false, players[1]:isBlockMovement())
    is("P1 is still held by their map", true, players[0]:isBlockMovement())
    fire("OnPlayerDeath", players[1])
    is("P2 dying leaves P1's map open", true, mapOne:isVisible())
    fire("OnPlayerDeath", players[0])
    is("P1 dying closes P1's map", false, mapOne:isVisible())
    is("nobody was paused by the maps", 1, speed)

    -- A dialog opened from inside a whole-screen menu goes on that menu's monitor.
    MonitorCoop.pushScreen(0)
    local dialog = ISUIElement:new(100, 100, 300, 200)
    dialog:addToUIManager()
    MonitorCoop.popScreen()
    is("a dialog placed against P1's screen lands on it", 2660, dialog:getX())
    is("and belongs to P1", 0, dialog.monitorCoopOwner)
    local plain = ISUIElement:new(10, 10, 50, 50)
    plain:addToUIManager()
    is("an ordinary window is remembered as whoever opened it", 0, plain.monitorCoopOwner)
    dialog:setVisible(false)
    plain:setVisible(false)

    -- "Hide UI" is player one's key.
    ISUIHandler.toggleUI()
    is("hide UI hides P1's HUD", false, hudOne:isVisible())
    is("hide UI leaves P2's HUD", true, hudTwo:isVisible())
    ISUIHandler.toggleUI()
    is("show UI brings P1's HUD back", true, hudOne:isVisible())

    -- A map left open when the layout goes away.
    ISWorldMap.ToggleWorldMap(1)
    return checks, failures
end

function runOff()
    -- The layout has gone (one player left, F7): one map, and the game's own pause menu.
    fire("OnPreUIDraw")
    local map = ISWorldMap_instance
    is("the open map is kept", true, map ~= nil and map:isVisible())
    is("and fills the window again", 0, map:getX())
    ISWorldMap.ToggleWorldMap(1)
    is("and closes the game's way", false, map:isVisible())

    fire("OnKeyPressed", ESC)
    is("the game's own menu", true, menu:isVisible())
    is("the game's own menu fills the window", 0, menu:getX())
    is("the game's own menu is laid out for the window", 5120, menu.sawScreen)
    is("the game's own menu pauses", 0, speed)
    is("the game's own menu hides every HUD", false, hudTwo:isVisible())
    fire("OnKeyPressed", ESC)
    is("the game's own menu unpauses", 1, speed)
    is("every HUD comes back", true, hudTwo:isVisible() and hudOne:isVisible())
    return checks, failures
end
