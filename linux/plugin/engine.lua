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

local e = {
  id = instance,
  serial = 0,
  config = { disable_fullscreen = true, patterns = {}, terminals = {} }
}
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

local function decode_hex(hex)
  if type(hex) ~= "string" or (#hex % 2) ~= 0 or #hex > 8192 then return "" end
  if hex:match("[^%x]") then return "" end
  return (hex:gsub("%x%x", function(pair)
    return string.char(tonumber(pair, 16))
  end))
end

local function compile_patterns(csv)
  local list = {}
  for token in (csv or ""):gmatch("[^,\r\n]+") do
    local trimmed = token:match("^%s*(.-)%s*$"):lower()
    if trimmed ~= "" and #trimmed <= 128 then
      list[#list + 1] = trimmed
      if #list >= 128 then break end
    end
  end
  return list
end

-- Look for each literal run once. Repeated wildcards in user settings
-- must not trigger exponential Lua pattern matching in the compositor.
local function wildcard(cls, pattern)
  local first = pattern:find("*", 1, true)
  if not first then return cls == pattern end
  if cls:sub(1, first - 1) ~= pattern:sub(1, first - 1) then return false end
  local pos = first
  while true do
    local next_star = pattern:find("*", first + 1, true)
    if not next_star then
      local tail = pattern:sub(first + 1)
      return pos <= #cls - #tail + 1 and cls:sub(#cls - #tail + 1) == tail
    end
    local part = pattern:sub(first + 1, next_star - 1)
    local found = cls:find(part, pos, true)
    if not found then return false end
    pos, first = found + #part, next_star
  end
end

local function is_excluded(win)
  if not win or not e.config.ready then return true end
  if e.config.disable_fullscreen and tonumber(win.fullscreen) == 2 then return true end
  local cls = type(win.class) == "string" and win.class:lower() or ""
  if cls ~= "" then
    for _, pat in ipairs(e.config.patterns) do
      if wildcard(cls, pat) then return true end
    end
  end
  return false
end

local function terminal(win)
  for _, tag in ipairs(type(win.tags) == "table" and win.tags or {}) do
    if tag == "terminal" or tag == "terminal*" then return true end
  end
  local cls = (win.class or ""):lower()
  for _, pat in ipairs(e.config.terminals) do
    if wildcard(cls, pat) then return true end
  end
  return false
end

function e.configure(disable_fullscreen, hex_csv, hex_terminals)
  e.config.disable_fullscreen = disable_fullscreen ~= 0 and disable_fullscreen ~= false
  e.config.ready = true
  e.config.terminals = compile_patterns(decode_hex(hex_terminals))
  e.config.patterns = compile_patterns(decode_hex(hex_csv))
  if (pending or down) and is_excluded(hl.get_active_window()) then
    e.cancel()
  end
end

-- An unclean shell exit should also leave the observers inert.
function e.renew()
  e.expires = os.time() + 30
  send("ready", e.config.ready and "configured" or "unconfigured")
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

-- An active window can sit underneath an interactive launcher or overlay that
-- owns input. Click-through top/overlay surfaces (keyboard_interactivity == 0)
-- such as Omarchy's notification/dock regions do not block underlying windows.
local function in_window(win, p)
  if not win or not p or not win.at or not win.size then return false end
  local a, size = win.at, win.size
  if not a.x or not a.y or not size.x or not size.y or p.x < a.x or p.y < a.y
      or p.x >= a.x + size.x or p.y >= a.y + size.y then return false end
  local ok, layers = pcall(hl.get_layers)
  if not ok or type(layers) ~= "table" or #layers > 256 then return false end
  for _, layer in ipairs(layers) do
    if type(layer) ~= "table" and type(layer) ~= "userdata" then return false end
    local level = tonumber(layer.layer)
    local interactive = tonumber(layer.keyboard_interactivity)
    if type(layer.mapped) ~= "boolean" or not level or not interactive then return false end
    if layer.mapped and level >= 2 and interactive > 0 and layer.namespace ~= "hoverpop" then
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
  if is_excluded(win) or not in_window(win, p) or not win.address or not win.pid
      or held("Super") or held("Alt") or held("Control") then return end
  e.serial = e.serial + 1
  local multi = last and last.address == win.address and distance2(last, p) <= 25
  down = { x = p.x, y = p.y, pid = win.pid, address = win.address, class = win.class, ox = win.at.x, oy = win.at.y,
           shift = held("Shift"), multi = multi }
  send("press", multi and 1 or 0)
end

local function matches(win, target)
  return win and target and win.pid == target.pid and win.address == target.address and win.class == target.class
      and win.at and win.at.x == target.ox and win.at.y == target.oy
end

function e.release()
  if pressedButton then
    if pending and inside(pressedButton, hl.get_cursor_pos()) then
      pending.clicked = pressedButton
    else
      e.cancel()
    end
    pressedButton = nil
    return
  end
  local start = down
  down = nil
  local win = hl.get_active_window()
  if is_excluded(win) or not matches(win, start) then return end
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
    if not win.address:match("^0x%x+$") then return end
    start.terminal = terminal(win)
    start.release = p
    pending = start
    local mon = win.monitor
    local scale = (type(mon) == "table" or type(mon) == "userdata") and mon.scale or m.scale
    send("inspect", m.name, m.x, m.y, scale, win.pid, win.at.x, win.at.y,
         start.x, start.y, p.x, p.y, win.address, start.terminal and 1 or 0, start.shift and "extend" or start.multi and "click" or "drag")
  end
end

-- Only the original window can receive an explicit edit shortcut.
local function current(serial)
  if serial ~= e.serial or not pending then return false end
  local win = hl.get_active_window()
  if is_excluded(win) or not matches(win, pending) or terminal(win) ~= pending.terminal
      or not in_window(win, pending) or not in_window(win, pending.release) then
    e.cancel()
    return false
  end
  return true
end

function e.confirm(serial, x, y, w, h)
  if not x or not current(serial) then return end
  local armed = { x = x, y = y, w = w, h = h }
  local cursor = hl.get_cursor_pos()
  if not cursor or inside(armed, cursor) then e.cancel(); return end
  pending.clicked = false
  button = armed
  hl.timer(function()
    if button == armed then e.cancel() end
  end, { timeout = 5500, type = "oneshot" })
  send("armed")
end

-- QML reports a click on padding or the confirmation label. The surface
-- remains open, so restore the same hit box without authorizing an edit.
function e.retain(serial)
  if current(serial) and pending.clicked then
    button, pending.clicked = pending.clicked, nil
  end
end

function e.edit(serial, cut)
  if not current(serial) then return end
  if not pending.clicked or (cut ~= 0 and cut ~= 1) then e.cancel(); return end
  local target = pending
  e.finish(serial)
  if cut == 1 and target.terminal then return end
  -- Match Omarchy's clipboard bindings. Separate down/up avoids a
  -- repeating key. Both events target the same window even after a reload.
  local address = "address:" .. target.address
  local mods = target.terminal and "CTRL SHIFT" or "CTRL"
  local key = cut == 1 and "X" or "V"
  local function chord(state)
    return hl.dsp.send_key_state({ mods = mods, key = key, state = state, window = address })
  end
  local up = chord("up")
  hl.dispatch(chord("down"))
  hl.timer(function() hl.dispatch(up) end, { timeout = 50, type = "oneshot" })
  send("edited")
end

function e.finish(serial)
  if serial == e.serial then pending, button, pressedButton = nil, nil, nil end
end
send("ready", "installed")
