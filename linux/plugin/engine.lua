-- The service prefixes this chunk with a numeric instance ID. Install stable
-- forwarders once per compositor Lua state. Never unbind a shared mouse key.
local slot = rawget(_G, "__chadhs_hoverpop")
local watches = {
  {"mouse:272", "press"}, {"mouse:272", "release", true},
  {"mouse:273", "cancel"}, {"mouse:274", "cancel"},
  {"mouse:275", "cancel"}, {"mouse:276", "cancel"},
  {"mouse_up", "cancel"}, {"mouse_down", "cancel"},
  {"mouse_left", "cancel"}, {"mouse_right", "cancel"}
}
if not slot then
  slot = { handles = {}, callbacks = {} }
  _G.__chadhs_hoverpop = slot
  slot.keyboard = hl.on("input.keyboard.key", function(_, _, state)
    if slot.current and state == 1 then slot.current.cancel() end
  end)
end

-- Cancel incomplete drags and click chains synchronously, even when the
-- same window becomes active again before the button comes back up.
slot.hooks = slot.hooks or {}
for _, event in ipairs({"window.active", "workspace.active", "workspace.special_active", "monitor.focused"}) do
  if not slot.hooks[event] then
    slot.hooks[event] = hl.on(event, function()
      if slot.current then slot.current.cancel() end
    end)
  end
end

local function observe(index)
  local watch = watches[index]
  if not watch then return end
  local function dispatch()
    if slot.current and slot.callbacks[index] == dispatch then
      slot.current[watch[2]]()
    end
  end
  slot.handles[index] = hl.bind(watch[1], dispatch, {
    description = "HoverPop #" .. index, non_consuming = true,
    ignore_mods = true, release = watch[3] or false
  })
  slot.callbacks[index] = dispatch
end
for index in ipairs(watches) do
  if not slot.callbacks[index] then observe(index) end
end

local e = { id = instance, serial = 0 }
slot.current = e
local down, previous, pending, button, pressedButton

local function send(kind, ...)
  hl.dispatch(hl.dsp.event(table.concat({"hoverpop", e.id, kind, e.serial, ...}, "|")))
end

function e.cancel()
  if pending then send("cancel") end
  down, previous, pending, button, pressedButton = nil, nil, nil, nil, nil
end

function e.stop()
  if slot.current == e then
    e.cancel()
    slot.current = nil
  end
end

-- An unclean shell exit should also leave the observers inert.
function e.renew()
  e.expires = os.time() + 30
  send("ready")
end
function e.repair(...)
  for _, index in ipairs({...}) do observe(index) end
end
e.expires = os.time() + 30
local function check()
  if slot.current ~= e then return end
  if os.time() >= e.expires then e.stop() else
    hl.timer(check, { timeout = 10000, type = "oneshot" })
  end
end
check()

local function held(key)
  return hl.is_key_down(key .. "_L") or hl.is_key_down(key .. "_R")
end

local function distance2(a, b)
  return (a.x - b.x)^2 + (a.y - b.y)^2
end

-- An active window can sit underneath a launcher or an overlay that owns
-- the mouse. Reject either endpoint if its target cannot be established.
local function in_window(win, p, confirming)
  if not win or not p or not win.at or not win.size then return false end
  local a, size = win.at, win.size
  if not a.x or not a.y or not size.x or not size.y or p.x < a.x or p.y < a.y
      or p.x >= a.x + size.x or p.y >= a.y + size.y then return false end
  local ok, layers = pcall(hl.get_layers)
  if not ok or type(layers) ~= "table" or #layers > 256 then return false end
  for _, layer in ipairs(layers) do
    local level = tonumber(layer.layer)
    if type(layer.mapped) ~= "boolean" or not level then return false end
    -- Once both endpoints have been checked, another non-focusing
    -- selection toolbar may appear in response to the same gesture.
    local peer = confirming and layer.namespace == "omapop" and layer.keyboard_interactivity == 0
    if layer.mapped and level >= 2 and layer.namespace ~= "hoverpop" and not peer then
      if type(layer.x) ~= "number" or type(layer.y) ~= "number"
          or type(layer.w) ~= "number" or type(layer.h) ~= "number" then return false end
      if p.x >= layer.x and p.y >= layer.y
          and p.x < layer.x + layer.w and p.y < layer.y + layer.h then return false end
    end
  end
  return true
end

local function inside(rect, p)
  return rect and p and p.x >= rect.x and p.x < rect.x + rect.w
      and p.y >= rect.y and p.y < rect.y + rect.h
end

function e.press()
  local p = hl.get_cursor_pos()
  down = nil
  if inside(button, p) then
    pressedButton, previous, button = button, nil, nil
    return
  end
  local last = previous
  e.cancel()
  local win = hl.get_active_window()
  if not in_window(win, p) or not win.address or not win.pid or held("Super") or held("Alt") or held("Control") then return end
  e.serial = e.serial + 1
  down = { x = p.x, y = p.y, pid = win.pid, address = win.address, ox = win.at.x, oy = win.at.y, shift = held("Shift"),
           multi = last and last.address == win.address and distance2(last, p) <= 25 }
end

local function matches(win, target)
  return win and target and win.pid == target.pid and win.address == target.address
      and win.at and win.at.x == target.ox and win.at.y == target.oy
end

function e.release()
  if pressedButton then
    if not inside(pressedButton, hl.get_cursor_pos()) then e.cancel() end
    pressedButton = nil
    return
  end
  local start = down
  down = nil
  local win = hl.get_active_window()
  if not matches(win, start) then return end
  local p, m = hl.get_cursor_pos(), hl.get_monitor_at_cursor()
  if not m or not m.x or not m.y or not m.scale or not m.name or not m.name:match("^[%w._%-]+$") then return end
  if not in_window(win, p) or not in_window(win, start) then return end
  local drag = distance2(start, p) >= 9
  local shift = start.shift and held("Shift")
  if not drag and not shift then
    local click = { x = p.x, y = p.y, address = win.address }
    previous = click
    hl.timer(function() if previous == click then previous = nil end end,
             { timeout = 450, type = "oneshot" })
  end
  if drag or shift or start.multi then
    start.release = p
    pending = start
    local mon = win.monitor
    local scale = (type(mon) == "table" or type(mon) == "userdata") and mon.scale or m.scale
    send("inspect", m.name, m.x, m.y, scale, win.pid, win.at.x, win.at.y,
         start.x, start.y, p.x, p.y, start.shift and "extend" or start.multi and "click" or "drag")
  end
end

-- Publish only after the hit box is installed. Recheck compositor identity
-- after each asynchronous accessibility operation, including on Copy.
function e.confirm(serial, x, y, w, h)
  if serial ~= e.serial or not pending then return end
  local win = hl.get_active_window()
  if not matches(win, pending) or not in_window(win, pending, true) or not in_window(win, pending.release, true) then
    e.cancel()
    return
  end
  if x then
    -- Placement used the release location. The cursor may have moved
    -- while the application was answering the accessibility queries.
    local armed = { x = x, y = y, w = w, h = h }
    local cursor = hl.get_cursor_pos()
    if not cursor or inside(armed, cursor) then e.cancel(); return end
    button = armed
    hl.timer(function()
      if button == armed then e.finish(serial) end
    end, { timeout = 5500, type = "oneshot" })
    send("armed")
  else
    button = nil
    send("commit")
  end
end

function e.finish(serial)
  if serial == e.serial then pending, button, pressedButton = nil, nil, nil end
end
send("ready", "installed")
