local events, timers, bindings, hooks = {}, {}, {}, {}
local x, y, keys = 100, 100, {}
local win = { address = "0xA", pid = 123, class = "chromium", fullscreen = 0, monitor = { scale = 1.6 }, at = { x = 0, y = 0 }, size = { x = 800, y = 600 } }
local mon = { name = "DP-1", x = -2400, y = 0, scale = 2 }
local layers = {}
local bindings_ext = { omapop = true }
hl = {
  on = function(name, fn) hooks[name] = fn; return { remove = function() hooks[name] = nil end } end,
  bind = function(k, fn, o)
    local key = k .. (o.release and ".up" or "")
    assert(o.non_consuming and o.ignore_mods and o.description:match("^HoverPop #"))
    bindings[key] = fn
    return { remove = function() bindings[key] = nil end }
  end,
  unbind = function() error("must not unbind shared mouse keys") end,
  dispatch = function(e) events[#events + 1] = e end,
  dsp = {send_key_state = function(opts) return opts end, event = function(s) return s end },
  timer = function(fn, o) timers[o.timeout] = fn end,
  get_cursor_pos = function() return { x = x, y = y } end,
  get_active_window = function() return win end,
  get_monitor_at_cursor = function() return mon end,
  get_layers = function() return layers end,
  is_key_down = function(k) return keys[k] or false end
}
instance = 1
dofile("plugin/engine.lua"); __chadhs_hoverpop.current.configure(1,"","")
local function last(kind)
  assert(#events > 0 and events[#events]:match("^hoverpop|%d+|" .. kind .. "|"),
         "expected " .. kind .. ", got " .. tostring(events[#events]))
end
local function has_kind_since(start_idx, kind)
  for i = start_idx + 1, #events do
    if events[i]:match("^hoverpop|%d+|" .. kind .. "|") then return true end
  end
  return false
end
local function silent_all(fn)
  local n = #events
  fn()
  assert(#events == n, "expected zero events, got " .. tostring(events[#events]))
end
local function no_inspect(fn)
  local n = #events
  fn()
  assert(not has_kind_since(n, "inspect"), "expected no inspect event, got " .. tostring(events[#events]))
end
local press, release = bindings["mouse:272"], bindings["mouse:272.up"]
local key = hooks["input.keyboard.key"]
local function click(dx, dy)
  press()
  x, y = x + (dx or 0), y + (dy or 0)
  release()
end
last("ready")
no_inspect(function() click(2, 2); timers[450]() end)
for _, name in ipairs({"window.active", "workspace.active", "workspace.special_active", "monitor.focused"}) do
  no_inspect(function()
    press(); hooks[name](); hooks[name](); x = x + 8; release()
    click(); hooks[name](); hooks[name](); click(); hooks[name]()
  end)
end

-- Interactive overlays (keyboard_interactivity > 0) must still block gestures.
layers = {{ namespace = "omarchy-menu", layer = 3, mapped = true, keyboard_interactivity = 2, x = 0, y = 0, w = 700, h = 300 }}
silent_all(function() click(8) end)
layers = {}
no_inspect(function()
  press(); x = x + 10
  layers = {{ namespace = "launcher", layer = 2, mapped = true, keyboard_interactivity = 1, x = 0, y = 0, w = 700, h = 300 }}
  release()
  layers = {}
  local old = x; x = 2000; click(10); x = old
end)

-- Malformed layer metadata and non-table entries must fail closed.
layers = {{ namespace = "broken", layer = 3, mapped = true, x = 0, y = 0, w = 700, h = 300 }}
silent_all(function() click(8) end)
layers = { "invalid-entry" }
silent_all(function() click(8) end)
layers = {}

-- Click-through Omarchy overlays (keyboard_interactivity == 0) must NOT block underlying windows.
layers = {
  { namespace = "omarchy-notifications", layer = 3, mapped = true, keyboard_interactivity = 0, x = 0, y = 0, w = 800, h = 600 },
  { namespace = "omarchy-dock", layer = 2, mapped = true, keyboard_interactivity = 0, x = 0, y = 0, w = 800, h = 600 }
}
click(6); last("inspect"); assert(events[#events]:match("|drag$"))
bindings["mouse:273"](); last("cancel")
layers = {}

-- Gesture detection: single click, double click, drag, shift-click, key dismissal.
no_inspect(function() release(); key(65, 0, 1); click(2, 2); timers[450](); click() end)
click(); last("inspect"); assert(events[#events]:match("|click$"))
-- Multi-click should have emitted press|1 on the second click.
assert(events[#events - 1]:match("|press|%d+|1$"))
click(); last("inspect")
key(77, 0, 1); last("cancel")
assert(not events[#events]:match("77"))
click(3); last("inspect"); assert(events[#events]:match("|drag$"))
assert(events[#events - 1]:match("|press|%d+|0$"))
bindings.mouse_up(); last("cancel")
keys.Shift_R = true; click(); last("inspect")
assert(events[#events]:match("|extend$"))
keys.Shift_R = false

local function arm(engine)
  engine.confirm(engine.serial, x + 10, y, 42, 30)
  last("armed")
  x = x + 10
end
local e = __chadhs_hoverpop.current
local proposed = x + 10
x = proposed + 4
e.confirm(e.serial, proposed, y, 42, 30); last("cancel")
click(8); arm(e)
no_inspect(function() click(1); e.confirm(e.serial - 1) end)
e.edit(e.serial, 1)
last("edited"); table.remove(events)
local cut = table.remove(events)
assert(cut.state=="down" and cut.key=="X" and cut.mods=="CTRL" and cut.window=="address:0xA")
e.cancel()
win.address="0xB"
timers[50]()
local released=table.remove(events)
assert(released.key==cut.key and released.mods==cut.mods and released.state=="up" and released.window==cut.window)
win.address="0xA"
click(6)
bindings["mouse:273"](); last("cancel")

-- Modifiers and window switches cancel gestures.
silent_all(function()
  keys.Super_L = true; click(8); keys.Super_L = false
end)
no_inspect(function()
  press(); win.address = "0xB"; x = x + 20; release()
  click(); win.address = "0xC"; click()
  press(); key(123, 0, 1); x = x + 8; release()
end)
click(8); arm(e)
local n_dbl = #events
click(); click()
assert(has_kind_since(n_dbl, "cancel"), "second click where button was must cancel")
local n_cfm = #events
e.edit(e.serial, 0)
assert(#events == n_cfm, "confirm after cancel must not commit")
click(8); arm(e)
local n_outside = #events
x = x + 42; click()
assert(has_kind_since(n_outside, "cancel"), "outside click must cancel armed popup")
click(10); win.pid = 456; e.edit(e.serial,1); last("cancel")

-- Fullscreen and per-app exclusions must produce zero IPC events.
local function to_hex(s)
  return (s:gsub(".", function(c) return string.format("%02x", c:byte()) end))
end
e.configure(1, to_hex("steam_app_*,gamescope,FortniteClient-Win64-Shipping.exe"))

-- Maximized window (fullscreen == 1) stays active; true fullscreen (fullscreen == 2) is suppressed.
win.fullscreen = 1
click(6); last("inspect")
bindings["mouse:273"](); last("cancel")

win.fullscreen = 2
silent_all(function() click(8); click(); click() end)
e.configure(0, to_hex("steam_app_*,gamescope"))
click(8); last("inspect")
bindings["mouse:273"](); last("cancel")
win.fullscreen = 0
e.configure(1, to_hex("steam_app_*,gamescope,FortniteClient-Win64-Shipping.exe"))

-- Wildcard and case-insensitive exact class exclusions suppress all events.
for _, cls in ipairs({ "steam_app_12345", "STEAM_APP_999", "Gamescope", "fortniteclient-win64-shipping.exe" }) do
  win.class = cls
  silent_all(function() click(10); click(); click() end)
end
win.class = "chromium"
click(8); last("inspect")
-- Adding the active window to exclusions while pending must cancel immediately.
e.configure(1, to_hex("chromium"))
last("cancel")
e.configure(1, to_hex("steam_app_*,gamescope"))

-- Instance replacement, lease expiry, binding repair, double-click-and-drag.
instance = 2; dofile("plugin/engine.lua"); __chadhs_hoverpop.current.configure(1,"",""); e.stop()
click(10); last("inspect")
assert(events[#events]:match("^hoverpop|2|inspect|1|DP%-1|%-2400|0|1%.6|456|"))
local current = __chadhs_hoverpop.current
current.expires = 0; timers[10000]()
assert(not __chadhs_hoverpop.current)
instance = 3; dofile("plugin/engine.lua"); __chadhs_hoverpop.current.configure(1,"","")
current = __chadhs_hoverpop.current
current.renew(); last("ready")
bindings["mouse:272"] = nil
bindings["mouse:272.up"] = nil
current.repair(1, 2)
assert(bindings["mouse:272"] and bindings["mouse:272.up"])
press, release = bindings["mouse:272"], bindings["mouse:272.up"]
click(4); last("inspect")
arm(current)
timers[5500]()
click(4); last("inspect")
arm(current)
press(); x = x + 55; release(); last("cancel")

local omapop = { namespace = "omapop", layer = 3, keyboard_interactivity = 0, mapped = true, x = 0, y = 0, w = 700, h = 300 }
layers = { omapop }
click(4); last("inspect")
arm(current)
bindings.mouse_down(); last("cancel")
layers = {}

click(); click(25); last("inspect")
assert(events[#events]:match("|click$"), "double-click drag should retain word selection")
x = 100
current.configure(1, "", to_hex("foot,kitty"))
win.class = "foot"
click(8); assert(events[#events]:match("|0xC|1|drag$"))
current.confirm(current.serial,x+8,y,238,30)
last("armed")
x=x+244
no_inspect(function() click() end)
current.retain(current.serial)
no_inspect(function() click() end)
current.edit(current.serial,0)
last("edited"); table.remove(events)
local paste = table.remove(events)
assert(paste.mods == "CTRL SHIFT" and paste.key=="V" and paste.state=="down" and paste.window=="address:0xC")
timers[50]()
local up=table.remove(events)
assert(up.mods==paste.mods and up.key==paste.key and up.state=="up" and up.window==paste.window)
click(8); arm(current); click(); silent_all(function() current.edit(current.serial,1) end)
win.class = "chromium"
click(8); win.address = "0xD"; current.edit(current.serial,0); last("cancel")
click(8); arm(current); click(); current.edit(current.serial,0)
last("edited"); table.remove(events)
assert(table.remove(events).mods=="CTRL")
current.stop()
silent_all(function() click(20); key(88, 0, 1) end)
timers[50]()
local final=table.remove(events)
assert(final.state=="up" and final.window=="address:0xD")
instance=4; dofile("plugin/engine.lua")
local unconfigured=__chadhs_hoverpop.current
silent_all(function() click(10) end)
unconfigured.renew()
assert(events[#events]:match("|unconfigured$"))
unconfigured.configure(1,to_hex("*a*a*a*a*a*a*a*a*a*a*a*a*b,foo**bar"))
unconfigured.renew()
assert(events[#events]:match("|configured$"))
win.class="fooXXbar"; silent_all(function() click(10) end)
win.class=string.rep("a",100); click(10); last("inspect")
assert(bindings_ext.omapop)
print("gesture, exclusion and lifecycle tests passed")
