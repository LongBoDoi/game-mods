--[[
    Just enough of Project Zomboid's own client Lua for MonitorCoop.lua to be run offline, in the
    game's own Lua engine (Kahlua, from projectzomboid.jar). Every stand-in has the shape of the
    game's function where it matters to the mod - what it pauses, hides, blocks and clamps - and
    the MonitorCoop table is the mod's real one (LuaBridge.api), answering from a real layout.
--]]

WINDOW_W, WINDOW_H = 5120, 1440
notes = {}
local function note(text)
    notes[#notes + 1] = text
end

-- The Java side of a UI element.
local Java = {}
Java.__index = Java
function Java.new(owner)
    return setmetatable({ x = owner.x or 0, y = owner.y or 0, w = owner.width or 0, h = owner.height or 0,
        visible = true, table = owner }, Java)
end
function Java:getX() return self.x end
function Java:getY() return self.y end
function Java:setX(x) self.x = x end
function Java:setY(y) self.y = y end
function Java:getWidth() return self.w end
function Java:getHeight() return self.h end
function Java:setWidth(w) self.w = w end
function Java:setHeight(h) self.h = h end
function Java:isVisible() return self.visible end
function Java:setVisible(v) self.visible = v end

UI = {}
UIManager = {}
function UIManager.getUI()
    return { size = function() return #UI end, get = function(_, i) return UI[i + 1] end }
end
function UIManager.AddUI(j)
    for _, v in ipairs(UI) do
        if v == j then return end
    end
    UI[#UI + 1] = j
end
function UIManager.RemoveUI(j)
    for i = #UI, 1, -1 do
        if UI[i] == j then table.remove(UI, i) end
    end
end
globalUIVisible = true
function UIManager.setVisibleAllUI(v) globalUIVisible = v end

speed = 1
pausedMessage = true
local controls = {}
function controls:getCurrentGameSpeed() return speed end
function controls:SetCurrentGameSpeed(s) speed = s end
function UIManager.getSpeedControls() return controls end
function setGameSpeed(s) speed = s end
function setShowPausedMessage(b) pausedMessage = b end

-- In the game this is Java, and the mod answers the screen scope's size in Lua's view of it
-- (LuaBridge.ScopedSize); here it is the same thing in Lua.
local core = {}
function core:getScreenWidth()
    local x, y, w, h = MonitorCoop.currentScreen()
    return x and w or WINDOW_W
end
function core:getScreenHeight()
    local x, y, w, h = MonitorCoop.currentScreen()
    return x and h or WINDOW_H
end
function getCore() return core end

Events = {}
for _, name in ipairs({ "OnKeyPressed", "OnPlayerDeath", "OnPreUIDraw" }) do
    local event = { list = {} }
    function event.Add(fn) event.list[#event.list + 1] = fn end
    function event.Remove(fn)
        for i = #event.list, 1, -1 do
            if event.list[i] == fn then table.remove(event.list, i) end
        end
    end
    Events[name] = event
end
function fire(name, ...)
    local list = {}
    for i, fn in ipairs(Events[name].list) do list[i] = fn end
    for _, fn in ipairs(list) do fn(...) end
end

-- ISUIElement, as the game has it where it counts: a top-level window is clamped into the whole
-- window unless keepOnScreen says otherwise.
ISUIElement = {}
ISUIElement.__index = ISUIElement
function ISUIElement:derive(kind)
    local o = {}
    setmetatable(o, self)
    self.__index = self
    o.Type = kind
    return o
end
function ISUIElement:new(x, y, w, h)
    local o = { x = x, y = y, width = w, height = h }
    setmetatable(o, self)
    self.__index = self
    return o
end
function ISUIElement:instantiate() self.javaObject = Java.new(self) end
function ISUIElement:getKeepOnScreen()
    if self.keepOnScreen ~= nil then return self.keepOnScreen end
    return not self.parent
end
function ISUIElement:setX(x)
    local xs = x
    if self:getKeepOnScreen() then
        xs = math.max(0, math.min(x, getCore():getScreenWidth() - self.width))
    end
    self.x = xs
    if self.javaObject then self.javaObject:setX(xs) end
end
function ISUIElement:setY(y)
    local ys = y
    if self:getKeepOnScreen() then
        ys = math.max(0, math.min(y, getCore():getScreenHeight() - self.height))
    end
    self.y = ys
    if self.javaObject then self.javaObject:setY(ys) end
end
function ISUIElement:setWidth(w)
    self.width = w
    if self:getKeepOnScreen() then
        self.x = math.max(0, math.min(self.x, getCore():getScreenWidth() - self.width))
    end
    if self.javaObject then
        self.javaObject:setWidth(w)
        self.javaObject:setX(self.x)
    end
end
function ISUIElement:setHeight(h)
    self.height = h
    if self:getKeepOnScreen() then
        self.y = math.max(0, math.min(self.y, getCore():getScreenHeight() - self.height))
    end
    if self.javaObject then
        self.javaObject:setHeight(h)
        self.javaObject:setY(self.y)
    end
end
function ISUIElement:getX() if not self.javaObject then self:instantiate() end return self.javaObject:getX() end
function ISUIElement:getY() if not self.javaObject then self:instantiate() end return self.javaObject:getY() end
function ISUIElement:getWidth() if not self.javaObject then self:instantiate() end return self.javaObject:getWidth() end
function ISUIElement:getHeight() if not self.javaObject then self:instantiate() end return self.javaObject:getHeight() end
function ISUIElement:isVisible() return self.javaObject ~= nil and self.javaObject:isVisible() end
function ISUIElement:isReallyVisible() return self:isVisible() end
function ISUIElement:getIsVisible() return self:isVisible() end
function ISUIElement:setVisible(v)
    if not self.javaObject then self:instantiate() end
    self.javaObject:setVisible(v)
end
function ISUIElement:addToUIManager()
    if not self.javaObject then self:instantiate() end
    UIManager.AddUI(self.javaObject)
end
function ISUIElement:removeFromUIManager()
    if self.javaObject then UIManager.RemoveUI(self.javaObject) end
end

-- Players.
players = {}
Player = {}
Player.__index = Player
function Player.new(n) return setmetatable({ n = n, blocked = false }, Player) end
function Player:getPlayerNum() return self.n end
function Player:isBlockMovement() return self.blocked end
function Player:setBlockMovement(b) self.blocked = b end
function Player:isDead() return false end
function getSpecificPlayer(n) return players[n] end
function getNumActivePlayers()
    local count = 0
    for i = 0, 3 do
        if players[i] then count = i + 1 end
    end
    return count
end
function getMaxActivePlayers() return 4 end

world = { draw = true }
function world:setDrawWorld(b) self.draw = b end
function getWorld() return world end
cell = { drags = {} }
function cell:getDrag(p) return self.drags[p] end
function cell:setDrag(d, p) self.drags[p] = d end
function getCell() return cell end

-- ISUIHandler: hide every window, remember which, bring them back.
ISUIHandler = { visibleUI = {}, allUIVisible = true }
ISUIHandler.setVisibleAllUI = function(visible)
    local ui = UIManager.getUI()
    if not visible then
        for i = 0, ui:size() - 1 do
            if ui:get(i):isVisible() then
                table.insert(ISUIHandler.visibleUI, ui:get(i))
                ui:get(i):setVisible(false)
            end
        end
    else
        for _, v in ipairs(ISUIHandler.visibleUI) do v:setVisible(true) end
        ISUIHandler.visibleUI = {}
    end
    UIManager.setVisibleAllUI(visible)
end
ISUIHandler.toggleUI = function()
    ISUIHandler.allUIVisible = not ISUIHandler.allUIVisible
    ISUIHandler.setVisibleAllUI(ISUIHandler.allUIVisible)
end

JoypadState = { players = {}, joypads = {} }
function JoypadState.saveAllFocus()
    JoypadState.saveFocus = {}
    for i, joypad in pairs(JoypadState.joypads) do JoypadState.saveFocus[i] = joypad.focus end
end
function JoypadState.restoreAllFocus()
    if not JoypadState.saveFocus then return end
    for i, joypad in pairs(JoypadState.joypads) do
        local focus = JoypadState.saveFocus[i]
        joypad.focus = focus and focus:isVisible() and focus or nil
    end
    JoypadState.saveFocus = nil
end
function JoypadState.getMainMenuJoypad()
    for _, joypad in pairs(JoypadState.joypads) do
        if joypad.inMainMenu then return joypad end
    end
    return nil
end

-- The pause menu: laid out against the whole screen, as the game's is.
ESC = 1
MainScreen = ISUIElement:derive("MainScreen")
function MainScreen:new()
    local o = ISUIElement.new(self, 0, 0, getCore():getScreenWidth(), getCore():getScreenHeight())
    o.inGame = true
    return o
end
function MainScreen.onResolutionChange(oldw, oldh, neww, newh)
    local self = MainScreen.instance
    self:setWidth(neww)
    self:setHeight(newh)
    self.optionsWidth = neww * 0.7
    self.sawScreen = getCore():getScreenWidth()
end
ToggleEscapeMenu = function(key)
    if key ~= ESC then return end
    local menu = MainScreen.instance
    ISUIHandler.setVisibleAllUI(menu:isVisible())
    menu:setVisible(not menu:isVisible())
    if menu:isVisible() then
        menu:addToUIManager()
        setGameSpeed(0)
        setShowPausedMessage(false)
        JoypadState.saveAllFocus()
        local joypad = JoypadState.getMainMenuJoypad()
        if joypad then
            joypad.inMainMenu = true
            joypad.focus = menu
        end
    else
        menu:removeFromUIManager()
        setGameSpeed(1)
        setShowPausedMessage(true)
        local joypad = JoypadState.getMainMenuJoypad()
        if joypad then joypad.inMainMenu = false end
        JoypadState.restoreAllFocus()
    end
end
Events.OnKeyPressed.Add(ToggleEscapeMenu)

-- Controllers, with the pause button and the "no focus" case that takes over an open menu.
JoypadControllerData = {}
JoypadControllerData.__index = JoypadControllerData
function JoypadControllerData.new(joypad) return setmetatable({ joypad = joypad }, JoypadControllerData) end
function JoypadControllerData:onPauseButtonPressed()
    local joypad = self.joypad
    local menu = MainScreen.instance
    ISUIHandler.setVisibleAllUI(menu:isVisible())
    if menu:isVisible() then
        menu:setVisible(false)
        menu:removeFromUIManager()
    else
        menu:setVisible(true)
        menu:addToUIManager()
    end
    if menu:isVisible() then
        getCell():setDrag(nil, 0)
        setGameSpeed(0)
        setShowPausedMessage(false)
        JoypadState.saveAllFocus()
        joypad.focus = menu
        joypad.inMainMenu = true
    else
        setGameSpeed(1)
        setShowPausedMessage(true)
        joypad.inMainMenu = false
        JoypadState.restoreAllFocus()
    end
end
function JoypadControllerData:onPressButtonNoFocus(button)
    local joypad = self.joypad
    if MainScreen.instance and MainScreen.instance:isReallyVisible() then
        if button == "A" then
            joypad.inMainMenu = true
            joypad.focus = MainScreen.instance
        end
        return
    end
    note("player " .. tostring(joypad.player) .. " pressed " .. button)
end
function JoypadControllerData:onPressButton(button)
    if not self.joypad.focus then
        self:onPressButtonNoFocus(button)
        return
    end
    note("focus got " .. button)
end

-- The map: one for everybody, the size of the whole screen, which holds everybody still, may
-- pause, and switches the world off while it is drawn.
ISWorldMap = ISUIElement:derive("ISWorldMap")
function ISWorldMap.shouldPause() return true end
function ISWorldMap.ShowWorldMap(playerNum)
    if not ISWorldMap_instance then
        ISWorldMap_instance = ISWorldMap:new(0, 0, getCore():getScreenWidth(), getCore():getScreenHeight())
        ISWorldMap_instance:instantiate()
        ISWorldMap_instance.playerNum = playerNum
        ISWorldMap_instance:addToUIManager()
        if ISWorldMap.shouldPause() then setGameSpeed(0) end
        for i = 1, getNumActivePlayers() do
            if getSpecificPlayer(i - 1) then getSpecificPlayer(i - 1):setBlockMovement(true) end
        end
        return
    end
    ISWorldMap_instance.playerNum = playerNum
    ISWorldMap_instance:setVisible(true)
    ISWorldMap_instance:addToUIManager()
    for i = 1, getNumActivePlayers() do
        if getSpecificPlayer(i - 1) then getSpecificPlayer(i - 1):setBlockMovement(true) end
    end
    if ISWorldMap.shouldPause() then setGameSpeed(0) end
end
function ISWorldMap.HideWorldMap(playerNum)
    ISWorldMap_instance:close()
end
function ISWorldMap.ToggleWorldMap(playerNum)
    if ISWorldMap_instance and ISWorldMap_instance:isVisible() then
        ISWorldMap.HideWorldMap(playerNum)
        return
    end
    ISWorldMap.ShowWorldMap(playerNum)
end
function ISWorldMap:close()
    self:setVisible(false)
    self:removeFromUIManager()
    if getSpecificPlayer(0) then getWorld():setDrawWorld(true) end
    if ISWorldMap.shouldPause() then setGameSpeed(1) end
    for i = 1, getNumActivePlayers() do
        if getSpecificPlayer(i - 1) then getSpecificPlayer(i - 1):setBlockMovement(false) end
    end
end
function ISWorldMap:render()
    getWorld():setDrawWorld(false)
    local w, h = getCore():getScreenWidth(), getCore():getScreenHeight()
    if self.width ~= w or self.height ~= h then
        self:setWidth(w)
        self:setHeight(h)
    end
end
function ISWorldMap.OnPlayerDeath(playerObj)
    if ISWorldMap_instance and ISWorldMap_instance:isVisible() then
        ISWorldMap.HideWorldMap(0)
    end
end
Events.OnPlayerDeath.Add(ISWorldMap.OnPlayerDeath)

-- What UIManager does when it gives a window its turn to draw: inside its screen's scope.
function drawn(window)
    local screen = window.monitorCoopScreen
    if type(screen) == "number" then
        MonitorCoop.pushScreen(screen)
    elseif type(screen) == "table" then
        MonitorCoop.pushScreen(screen.x, screen.y, screen.w, screen.h)
    else
        MonitorCoop.pushScreen(nil)
    end
    local ok, err = pcall(window.render, window)
    MonitorCoop.popScreen()
    if not ok then error(err, 0) end
end
