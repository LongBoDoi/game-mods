--[[
    MonitorCoop: each local split-screen player's monitor as a screen of their own.

    Run by the MonitorCoop Java agent (LuaBridge.java) straight after the game has loaded its
    client Lua and every enabled mod's, from inside MonitorCoop.jar - nothing is written to the
    game folder. The Java side gives this file a `MonitorCoop` table:

        MonitorCoop.live()                  each player has a screen of their own right now
        MonitorCoop.players()               how many players the layout is for
        MonitorCoop.screen(p)               x, y, w, h of player p's screen, or nil
        MonitorCoop.futureScreen(p, n)      the screen player p would get with n players, or nil
        MonitorCoop.pushScreen(p | x,y,w,h) inside this, getCore():getScreenWidth()/Height() are
        MonitorCoop.popScreen()               that screen's size (Lua only; the game's Java is
                                              never affected), so UI built for a whole screen
                                              fits one monitor
        MonitorCoop.currentScreen()         x, y, w, h of the screen scope in force, or nil
        MonitorCoop.pauseForEveryone()      the PauseForEveryone setting

    and also keeps every window on its owner's screen, keeps player one's mouse and keyboard out
    of other players' windows, and treats any window carrying `monitorCoopScreen` (a player index,
    or {x=, y=, w=, h=}) as laid out for that screen: it is pinned to the screen's top left corner
    and runs inside that screen's scope whenever it draws, updates or handles input.

    What this file adds on top, using that:

      * the pause menu opens on the screen of the player who opened it, laid out for that monitor
        alone, and neither pauses the others, hides their UI nor takes their controllers;
      * every player has a map of their own, on their own screen, that leaves the others playing;
      * a player joining or respawning builds their character on their own screen;
      * a window the game cannot say the owner of is remembered as belonging to whoever opened it;
      * "hide UI" hides player one's UI only.

    While the layout is not live (one player, the mod switched off, SeparateScreens=false) every
    function here hands straight over to the game's own.
--]]

if not MonitorCoop then
    return
end

local MC = MonitorCoop

-- A re-run of this file (the game reloading its Lua) must not wrap what is already wrapped.
local wrapped = MonitorCoopWrapped or setmetatable({}, { __mode = "k" })
MonitorCoopWrapped = wrapped

local function wrap(original, replacement)
    if type(original) ~= "function" or wrapped[original] then
        return original
    end
    wrapped[replacement] = true
    return replacement
end

local function noop() end

local function active()
    return MC.live()
end

local function log(text)
    MC.log(tostring(text))
end

-- Runs fn and returns what it returns; an error in fn still runs `after` first, then goes on up.
local function finishing(after, ok, ...)
    after()
    if not ok then
        error((...), 0)
    end
    return ...
end

local function inScreen(player, fn, ...)
    MC.pushScreen(player)
    return finishing(MC.popScreen, pcall(fn, ...))
end

local function inRect(rect, fn, ...)
    MC.pushScreen(rect.x, rect.y, rect.w, rect.h)
    return finishing(MC.popScreen, pcall(fn, ...))
end

-- Runs fn with some fields of some tables (globals are fields of _G) swapped for others.
local function withFields(fields, fn, ...)
    local saved = {}
    for i, field in ipairs(fields) do
        saved[i] = field[1][field[2]]
        field[1][field[2]] = field[3]
    end
    return finishing(function()
        for i = #fields, 1, -1 do
            local field = fields[i]
            field[1][field[2]] = saved[i]
        end
    end, pcall(fn, ...))
end

-- Our own bookkeeping must never break the game's: any error in it is logged once and skipped.
local reported = {}
local function safely(what, fn, ...)
    local ok, err = pcall(fn, ...)
    if not ok and not reported[what] then
        reported[what] = true
        log(what .. " failed: " .. tostring(err))
    end
    return ok
end

local function screenKey(x, y, w, h)
    return tostring(x) .. "," .. tostring(y) .. "," .. tostring(w) .. "," .. tostring(h)
end

local function isVisible(window)
    return window ~= nil and window.javaObject ~= nil and window:isVisible()
end

-- Who did it: player one, unless a player's controller is being handled right now.
local acting = nil
local function actingPlayer()
    return acting or 0
end

----------------------------------------------------------------------------------------------------
-- Hiding the UI on one screen instead of all of them
----------------------------------------------------------------------------------------------------

local hidden = {}

-- Hides (or brings back) every window whose middle is on the given screen, except `except`.
local function setScreenUIVisible(key, rect, visible, except)
    if visible then
        local list = hidden[key]
        hidden[key] = nil
        if list then
            for _, window in ipairs(list) do
                safely("showing a window again", function()
                    if not window:isVisible() then
                        window:setVisible(true)
                    end
                end)
            end
        end
        return
    end
    if not rect then
        return
    end
    local list = hidden[key] or {}
    local ui = UIManager.getUI()
    for i = 0, ui:size() - 1 do
        local window = ui:get(i)
        safely("hiding a window", function()
            if window ~= except and window:isVisible() then
                local cx = window:getX() + window:getWidth() / 2
                local cy = window:getY() + window:getHeight() / 2
                if cx >= rect.x and cx < rect.x + rect.w and cy >= rect.y and cy < rect.y + rect.h then
                    table.insert(list, window)
                    window:setVisible(false)
                end
            end
        end)
    end
    hidden[key] = list
end

local function screenRect(player)
    local x, y, w, h = MC.screen(player)
    if not x then
        return nil
    end
    return { x = x, y = y, w = w, h = h }
end

----------------------------------------------------------------------------------------------------
-- Windows the game cannot say the owner of
----------------------------------------------------------------------------------------------------

local function inside(x, y, w, h, rect)
    return x >= rect.x and y >= rect.y and x + w <= rect.x + rect.w and y + h <= rect.y + rect.h
end

local function ownerOfScreen(x, y, w, h)
    for p = 0, MC.players() - 1 do
        local sx, sy, sw, sh = MC.screen(p)
        if sx and sx == x and sy == y and sw == w and sh == h then
            return p
        end
    end
    return nil
end

if ISUIElement and ISUIElement.addToUIManager then
    local original = ISUIElement.addToUIManager
    ISUIElement.addToUIManager = wrap(original, function(self, ...)
        if active() and self.monitorCoopScreen == nil and self.monitorCoopPlayer == nil then
            safely("noting a window's owner", function()
                local sx, sy, sw, sh = MC.currentScreen()
                if sx then
                    -- Opened by a window laid out for one screen (the pause menu, the map...), so
                    -- placed against that screen: it belongs on it.
                    local scope = { x = sx, y = sy, w = sw, h = sh }
                    local w, h = self.width or 0, self.height or 0
                    local x, y = self.x or 0, self.y or 0
                    if not inside(x, y, w, h, scope) and inside(x + sx, y + sy, w, h, scope) then
                        self.x = x + sx
                        self.y = y + sy
                        if self.javaObject then
                            self.javaObject:setX(self.x)
                            self.javaObject:setY(self.y)
                        end
                    end
                    self.monitorCoopOwner = ownerOfScreen(sx, sy, sw, sh) or actingPlayer()
                elseif self.monitorCoopOwner == nil then
                    self.monitorCoopOwner = actingPlayer()
                end
            end)
        end
        return original(self, ...)
    end)
end

----------------------------------------------------------------------------------------------------
-- A whole-screen window on one player's screen
----------------------------------------------------------------------------------------------------

-- Marks a window as laid out for a screen (a player, or a rectangle) and puts it in its corner.
local function pin(window, screen, rect)
    window.keepOnScreen = false         -- the game would clamp it into the whole window's corner
    window.monitorCoopScreen = screen
    window:setX(rect.x)
    window:setY(rect.y)
end

local function unpin(window)
    window.monitorCoopScreen = nil
    window.keepOnScreen = nil
end

----------------------------------------------------------------------------------------------------
-- The pause menu
----------------------------------------------------------------------------------------------------

local menuOwner = nil       -- the player whose screen the in-game pause menu is open on

local function layOutMenu(menu, player)
    local rect = player ~= nil and active() and screenRect(player) or nil
    if rect then
        pin(menu, player, rect)
        inScreen(player, MainScreen.onResolutionChange, rect.w, rect.h, rect.w, rect.h)
        menu:setX(rect.x)
        menu:setY(rect.y)
        menu.monitorCoopLaidOut = screenKey(rect.x, rect.y, rect.w, rect.h)
    elseif menu.monitorCoopLaidOut then
        unpin(menu)
        menu.monitorCoopLaidOut = nil
        menu:setX(0)
        menu:setY(0)
        local w, h = getCore():getScreenWidth(), getCore():getScreenHeight()
        MainScreen.onResolutionChange(w, h, w, h)
    end
end

local function menuNeedsLayout(menu, player)
    local x, y, w, h = MC.screen(player)
    if not x then
        return menu.monitorCoopLaidOut ~= nil
    end
    return menu.monitorCoopLaidOut ~= screenKey(x, y, w, h)
        or menu:getWidth() ~= w or menu:getHeight() ~= h
end

local function menuIsOpen()
    local menu = MainScreen and MainScreen.instance
    return menu ~= nil and menu.inGame and menu:isVisible()
end

-- After the game has opened or closed the pause menu for `player`.
local function menuToggled(player, wasOpen)
    local menu = MainScreen and MainScreen.instance
    if not menu or not menu.inGame then
        return
    end
    local open = menu:isVisible()
    if open and not wasOpen then
        menuOwner = player
        layOutMenu(menu, player)
    elseif wasOpen and not open then
        menuOwner = nil
        unpin(menu)
    end
end

-- The game's own way of opening the menu, minus what would reach the other players: no pause, no
-- "paused" message, and only the opener's UI and controller focus are put away and brought back.
local function asOwnMenu(player, fn, ...)
    local rect = screenRect(player)
    local except = MainScreen.instance and MainScreen.instance.javaObject
    local fields = {
        { _G, "setGameSpeed", noop },
        { _G, "setShowPausedMessage", noop },
        { ISUIHandler, "setVisibleAllUI", function(visible)
            setScreenUIVisible("menu", rect, visible, except)
        end },
        { JoypadState, "saveAllFocus", function()
            local joypad = JoypadState.players[player + 1]
            MC.savedFocus = joypad and joypad.focus or nil
        end },
        { JoypadState, "restoreAllFocus", function()
            local joypad = JoypadState.players[player + 1]
            if joypad then
                local focus = MC.savedFocus
                joypad.focus = focus ~= nil and focus:isVisible() and focus or nil
            end
            MC.savedFocus = nil
        end },
        { JoypadState, "getMainMenuJoypad", function()
            return JoypadState.players[player + 1]
        end },
    }
    return withFields(fields, fn, ...)
end

-- While the menu is open on somebody else's screen, it is not there as far as this is concerned.
local function withoutOthersMenu(player, fn, ...)
    local menu = MainScreen and MainScreen.instance
    if not active() or not menu or not menu.inGame or menuOwner == nil or player == nil
        or player == menuOwner then
        return fn(...)
    end
    local no = function() return false end
    return withFields({
        { menu, "isVisible", no },
        { menu, "isReallyVisible", no },
        { menu, "getIsVisible", no },
    }, fn, ...)
end

-- Opens or closes the pause menu the game's way for `player`. A menu is closed the same way it
-- was opened - a menu opened with everybody paused unpauses everybody when it closes, whatever
-- happened to the layout in between.
local menuOurWay = false
local function toggleMenu(player, fn, ...)
    local wasOpen = menuIsOpen()
    local ourWay
    if wasOpen then
        ourWay = menuOurWay
        player = menuOwner or player
    else
        ourWay = active() and not MC.pauseForEveryone()
    end
    if ourWay then
        asOwnMenu(player, fn, ...)
    else
        fn(...)
    end
    if not wasOpen and menuIsOpen() then
        menuOurWay = ourWay
    end
    safely("placing the pause menu", menuToggled, player, wasOpen)
end

if ToggleEscapeMenu then
    local original = ToggleEscapeMenu
    -- Called by name from the menu itself (Return to game) as well as for every key press: it
    -- toggles the menu for whoever has it open, or for player one.
    local replacement = wrap(original, function(key)
        return toggleMenu(0, original, key)
    end)
    if replacement ~= original then
        Events.OnKeyPressed.Remove(original)
        ToggleEscapeMenu = replacement
        -- The keyboard is player one's: while the menu is open on somebody else's screen, player
        -- one's keys neither close it nor reach it.
        Events.OnKeyPressed.Add(function(key)
            local cell = getCell()
            if active() and menuIsOpen() and menuOwner ~= nil and menuOwner ~= 0
                and not (cell and cell:getDrag(0)) then
                return      -- (Escape still drops player one's own carpentry ghost)
            end
            return ToggleEscapeMenu(key)
        end)
    end
end

if JoypadControllerData then
    local originalPause = JoypadControllerData.onPauseButtonPressed
    if originalPause then
        JoypadControllerData.onPauseButtonPressed = wrap(originalPause, function(self, ...)
            local joypad = self.joypad
            local player = joypad and joypad.player
            if active() and player ~= nil and menuIsOpen() and menuOwner ~= nil and menuOwner ~= player then
                return      -- somebody else's menu; their Start button is theirs to press
            end
            -- The game drops player one's carpentry ghost when any controller opens the menu.
            local cell = getCell()
            local drag = active() and player ~= nil and player ~= 0 and cell and cell:getDrag(0) or nil
            return finishing(function()
                if drag and cell:getDrag(0) == nil then
                    cell:setDrag(drag, 0)
                end
            end, pcall(toggleMenu, player or 0, originalPause, self, ...))
        end)
    end

    -- A controller in play goes on playing while somebody else is in the pause menu, instead of
    -- having its buttons swallowed or taking over that menu.
    local originalPress = JoypadControllerData.onPressButton
    if originalPress then
        JoypadControllerData.onPressButton = wrap(originalPress, function(self, button, ...)
            local player = self.joypad and self.joypad.player
            local before = acting
            acting = player
            return finishing(function() acting = before end,
                pcall(withoutOthersMenu, player, originalPress, self, button, ...))
        end)
    end
    local originalNoFocus = JoypadControllerData.onPressButtonNoFocus
    if originalNoFocus then
        JoypadControllerData.onPressButtonNoFocus = wrap(originalNoFocus, function(self, button, ...)
            local player = self.joypad and self.joypad.player
            return withoutOthersMenu(player, originalNoFocus, self, button, ...)
        end)
    end
end

-- A player who dies while somebody else is in the menu still gets their own death screen.
if ISPostDeathUI and ISPostDeathUI.OnPlayerDeath then
    local original = ISPostDeathUI.OnPlayerDeath
    local replacement = wrap(original, function(playerObj, ...)
        local player = playerObj and playerObj:getPlayerNum() or nil
        return withoutOthersMenu(player, original, playerObj, ...)
    end)
    if replacement ~= original then
        Events.OnPlayerDeath.Remove(original)
        ISPostDeathUI.OnPlayerDeath = replacement
        Events.OnPlayerDeath.Add(replacement)
    end
end

-- "Hide UI" is player one's key, so it hides player one's UI.
if ISUIHandler and ISUIHandler.toggleUI then
    local original = ISUIHandler.toggleUI
    ISUIHandler.toggleUI = wrap(original, function(...)
        if not active() then
            return original(...)
        end
        MC.uiHidden = not MC.uiHidden
        setScreenUIVisible("toggle", screenRect(0), not MC.uiHidden)
    end)
end

----------------------------------------------------------------------------------------------------
-- A map each
----------------------------------------------------------------------------------------------------

local maps = {}     -- player index -> that player's ISWorldMap

-- The map the game knows about is somebody's: remember whose before pointing the game at another.
local function adoptCurrentMap()
    local current = ISWorldMap_instance
    if current and type(current.playerNum) == "number" and maps[current.playerNum] == nil then
        maps[current.playerNum] = current
    end
end

local function mapOf(player)
    local map = maps[player]
    if map == nil and ISWorldMap_instance and ISWorldMap_instance.playerNum == player then
        map = ISWorldMap_instance
        maps[player] = map
    end
    return map
end

-- The map the rest of the game looks at (to keep a context menu off it, say) is player one's
-- when it is open - player one's mouse is what those checks are about - else any open one.
local function settleMap()
    local pick = nil
    if isVisible(maps[0]) then
        pick = maps[0]
    else
        for p = 1, 3 do
            if isVisible(maps[p]) then
                pick = maps[p]
                break
            end
        end
    end
    if pick == nil then
        pick = maps[0] or maps[1] or maps[2] or maps[3] or ISWorldMap_instance
    end
    ISWorldMap_instance = pick
end

-- Whether each player is held still, to put back after the game has held or freed everybody.
local function heldStill()
    local held = {}
    for p = 0, 3 do
        local playerObj = getSpecificPlayer(p)
        if playerObj then
            held[p] = playerObj:isBlockMovement()
        end
    end
    return held
end

local function putBackHeld(held, except)
    for p, was in pairs(held) do
        if p ~= except then
            local playerObj = getSpecificPlayer(p)
            if playerObj then
                playerObj:setBlockMovement(was or isVisible(maps[p]))
            end
        end
    end
end

if ISWorldMap then
    -- A map opened while each player has a screen of their own pauses nobody (unless
    -- PauseForEveryone); one opened the game's way is closed the game's way.
    local originalShouldPause = ISWorldMap.shouldPause
    if originalShouldPause then
        ISWorldMap.shouldPause = wrap(originalShouldPause, function(...)
            if active() and not MC.pauseForEveryone() then
                return false
            end
            return originalShouldPause(...)
        end)
    end

    if ISWorldMap.ShowWorldMap then
        local original = ISWorldMap.ShowWorldMap
        ISWorldMap.ShowWorldMap = wrap(original, function(playerNum, ...)
            if not active() or type(playerNum) ~= "number" or not screenRect(playerNum) then
                local results = { pcall(original, playerNum, ...) }
                if ISWorldMap_instance and ISWorldMap_instance:isVisible() then
                    ISWorldMap_instance.monitorCoopOurWay = nil
                end
                if not results[1] then
                    error(results[2], 0)
                end
                return unpack(results, 2)
            end
            local held = heldStill()
            adoptCurrentMap()
            ISWorldMap_instance = mapOf(playerNum)
            local results = { pcall(inScreen, playerNum, original, playerNum, ...) }
            safely("placing the map", function()
                local map = ISWorldMap_instance
                if map then
                    maps[playerNum] = map
                    map.monitorCoopOurWay = true
                    local rect = screenRect(playerNum)
                    pin(map, playerNum, rect)
                    map:setWidth(rect.w)
                    map:setHeight(rect.h)
                end
                putBackHeld(held, playerNum)
                settleMap()
            end)
            if not results[1] then
                error(results[2], 0)
            end
            return unpack(results, 2)
        end)
    end

    if ISWorldMap.HideWorldMap then
        local original = ISWorldMap.HideWorldMap
        ISWorldMap.HideWorldMap = wrap(original, function(playerNum, ...)
            if not active() or type(playerNum) ~= "number" then
                return original(playerNum, ...)
            end
            adoptCurrentMap()
            local map = mapOf(playerNum)
            if not map then
                return
            end
            ISWorldMap_instance = map
            return finishing(settleMap, pcall(original, playerNum, ...))
        end)
    end

    if ISWorldMap.ToggleWorldMap then
        local original = ISWorldMap.ToggleWorldMap
        ISWorldMap.ToggleWorldMap = wrap(original, function(playerNum, ...)
            if not active() or type(playerNum) ~= "number" then
                return original(playerNum, ...)
            end
            adoptCurrentMap()
            ISWorldMap_instance = mapOf(playerNum)
            return finishing(settleMap, pcall(original, playerNum, ...))
        end)
    end

    if ISWorldMap.close then
        local original = ISWorldMap.close
        ISWorldMap.close = wrap(original, function(self, ...)
            if not self.monitorCoopOurWay then
                -- Opened the game's way (everybody held, maybe paused): closed the game's way.
                if originalShouldPause then
                    return withFields({ { ISWorldMap, "shouldPause", originalShouldPause } }, original, self, ...)
                end
                return original(self, ...)
            end
            self.monitorCoopOurWay = nil
            -- Closing frees every player; the others go back to how they were.
            local held = heldStill()
            return finishing(function()
                safely("closing the map", function()
                    putBackHeld(held, self.playerNum)
                    settleMap()
                end)
            end, pcall(original, self, ...))
        end)
    end

    if ISWorldMap.render then
        -- The map switches the world off while it is up, which is right for a map covering the
        -- whole window and wrong for one covering one player's screen out of several.
        local original = ISWorldMap.render
        ISWorldMap.render = wrap(original, function(self, ...)
            return finishing(function()
                if active() then
                    getWorld():setDrawWorld(true)
                end
            end, pcall(original, self, ...))
        end)
    end

    if ISWorldMap.OnPlayerDeath then
        local original = ISWorldMap.OnPlayerDeath
        local replacement = wrap(original, function(playerObj, ...)
            if not active() or not playerObj then
                return original(playerObj, ...)
            end
            local player = playerObj:getPlayerNum()
            if isVisible(mapOf(player)) then
                ISWorldMap.HideWorldMap(player)
            end
        end)
        if replacement ~= original then
            Events.OnPlayerDeath.Remove(original)
            ISWorldMap.OnPlayerDeath = replacement
            Events.OnPlayerDeath.Add(replacement)
        end
    end
end

----------------------------------------------------------------------------------------------------
-- Joining and respawning
----------------------------------------------------------------------------------------------------

local function overlapsAnotherScreen(rect, player)
    for p = 0, MC.players() - 1 do
        if p ~= player then
            local x, y, w, h = MC.screen(p)
            if x and rect.x < x + w and x < rect.x + rect.w and rect.y < y + h and y < rect.y + rect.h then
                return true
            end
        end
    end
    return false
end

if CoopCharacterCreation and CoopCharacterCreation.newPlayer then
    local original = CoopCharacterCreation.newPlayer
    CoopCharacterCreation.newPlayer = wrap(original, function(joypadIndex, joypadData, ...)
        if not active() or CoopCharacterCreation.instance or not joypadData then
            return original(joypadIndex, joypadData, ...)
        end
        -- The player joining, worked out the way the game does it.
        local player = joypadData.player
        if player == nil then
            for i = 0, getMaxActivePlayers() - 1 do
                local playerObj = getSpecificPlayer(i)
                if not playerObj or playerObj:isDead() then
                    player = i
                    break
                end
            end
        end
        local rect = player ~= nil and screenRect(player) or nil
        if rect == nil and player ~= nil then
            local x, y, w, h = MC.futureScreen(player, MC.players() + 1)
            if x then
                rect = { x = x, y = y, w = w, h = h }
            end
        end
        if rect == nil then
            return original(joypadIndex, joypadData, ...)
        end

        -- Only somebody whose screen the new one covers has to wait for it.
        local everyone = MC.pauseForEveryone() or overlapsAnotherScreen(rect, player)
        local controls = UIManager.getSpeedControls()
        local speed = controls and controls:getCurrentGameSpeed() or nil
        local fields = {
            { CoopCharacterCreation, "setVisibleAllUI", function(visible)
                setScreenUIVisible("join", rect, visible)
            end },
        }
        if not everyone then
            table.insert(fields, { _G, "setShowPausedMessage", noop })
        end
        local results = { pcall(withFields, fields, inRect, rect, original, joypadIndex, joypadData, ...) }
        safely("placing the join screen", function()
            if not everyone and controls and speed and controls:getCurrentGameSpeed() ~= speed then
                controls:SetCurrentGameSpeed(speed)
            end
            local screen = CoopCharacterCreation.instance
            if screen then
                screen.monitorCoopHid = true
                pin(screen, rect, rect)
            end
        end)
        if not results[1] then
            error(results[2], 0)
        end
        return unpack(results, 2)
    end)

    local function bringBackUI(original)
        return wrap(original, function(self, ...)
            if not self.monitorCoopHid then
                return original(self, ...)
            end
            return withFields({
                { CoopCharacterCreation, "setVisibleAllUI", function(visible)
                    setScreenUIVisible("join", nil, visible)
                    if visible then
                        UIManager.setVisibleAllUI(true)
                    end
                end },
            }, original, self, ...)
        end)
    end
    if CoopCharacterCreation.accept then
        CoopCharacterCreation.accept = bringBackUI(CoopCharacterCreation.accept)
    end
    if CoopCharacterCreation.cancel then
        CoopCharacterCreation.cancel = bringBackUI(CoopCharacterCreation.cancel)
    end
end

----------------------------------------------------------------------------------------------------
-- Once a frame: follow the layout as it changes
----------------------------------------------------------------------------------------------------

local wasActive = false

local function upkeep()
    local now = active()

    local menu = MainScreen and MainScreen.instance
    if menu and menu.inGame then
        if menu:isVisible() and menuOwner ~= nil then
            if now then
                if menuNeedsLayout(menu, menuOwner) then
                    layOutMenu(menu, menuOwner)
                end
            elseif menu.monitorCoopLaidOut then
                layOutMenu(menu, nil)
            end
        elseif not menu:isVisible() and menu.monitorCoopLaidOut and not now then
            layOutMenu(menu, nil)
        end
    end

    if wasActive and not now then
        -- Back to one screen: one map, filling it, as the game has it.
        local keep = isVisible(maps[0]) and maps[0] or nil
        for p = 0, 3 do
            local map = maps[p]
            if map then
                if keep == nil and isVisible(map) then
                    keep = map
                end
                if map ~= keep and isVisible(map) then
                    safely("closing a map", function() map:close() end)
                end
                unpin(map)
                safely("resetting a map", function()
                    map:setX(0)
                    map:setY(0)
                end)
            end
        end
        maps = {}
        if keep then
            maps[keep.playerNum or 0] = keep
            ISWorldMap_instance = keep
        end
        for key, _ in pairs(hidden) do
            setScreenUIVisible(key, nil, true)
        end
        MC.uiHidden = false
        local join = CoopCharacterCreation and CoopCharacterCreation.instance
        if join and join.monitorCoopScreen then
            unpin(join)
            join:setX(0)
            join:setY(0)
        end
    elseif now then
        -- A map's screen can move (PlayerMonitors changed, a player left): its size follows.
        for p, map in pairs(maps) do
            if isVisible(map) and map.monitorCoopScreen ~= nil then
                local x, y, w, h = MC.screen(p)
                if x and (map:getWidth() ~= w or map:getHeight() ~= h) then
                    map:setWidth(w)
                    map:setHeight(h)
                end
            end
        end
    end
    wasActive = now
end

Events.OnPreUIDraw.Add(function()
    safely("following the layout", upkeep)
end)

log("Lua loaded: each player's own pause menu, map, join screen and windows.")
