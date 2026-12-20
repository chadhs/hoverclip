local x, y, keys, events, timers = 10, 20, {}, {}, {}
local layers = {}
local win = { size={x=4000,y=1350},monitor={scale=1.6}, address = "A", pid = 123, at = {x = -2400, y = 0} }
local bindings = { omapop = true }
local key, hooks = nil, {}
hl = {
  bind = function(name, fn, opts)
    assert(opts.non_consuming and opts.ignore_mods)
    if opts.release then name = name .. ".up" end
    assert(not bindings[name])
    bindings[name] = fn
    return {}
  end,
  on = function(name, fn)
    assert(not hooks[name])
    hooks[name] = fn
    if name == "input.keyboard.key" then key = fn end
    return {}
  end,
  timer = function(fn, opts) timers[opts.timeout] = fn end,
  get_layers = function() return layers end,
  get_active_window = function() return win end,
  get_cursor_pos = function() return {x=x, y=y} end,
  get_monitor_at_cursor = function() return {name="DP-1",x=-2400,y=0,scale=2} end,
  is_key_down = function(k) return keys[k] end,
  dsp = {event = function(s) return s end},
  dispatch = function(s) table.insert(events, s) end
}
instance = 1
dofile("plugin/engine.lua")
local press, release = bindings["mouse:272"], bindings["mouse:272.up"]
local function click(dx,dy)
  press(); x=x+(dx or 0); y=y+(dy or 0); release()
end
local function last(kind)
  assert(events[#events]:find("|"..kind.."|",1,true), events[#events])
end
local function silent(fn)
  local n = #events; fn(); assert(#events == n)
end
for _, name in ipairs({"window.active", "workspace.active", "workspace.special_active", "monitor.focused"}) do
  silent(function()
    press(); hooks[name](); hooks[name](); x=x+8; release()
    click(); hooks[name](); hooks[name](); click(); hooks[name]()
  end)
end
layers={{layer=3, mapped=true, keyboard_interactivity=2,x=0,y=0,w=700,h=300}}
silent(function() click(8) end)
layers={}
silent(function()
  press(); x=x+10; layers={{layer=2,mapped=true,keyboard_interactivity=1,x=0,y=0,w=700,h=300}}; release()
  layers={}
  local old=x; x=2000; click(10); x=old
end)
silent(function() release(); key(65, 0, 1); click(2,2); timers[450](); click() end)
click(); last("inspect"); assert(events[#events]:match("|click$"))
click(); last("inspect")
key(77, 0, 1); last("cancel")
assert(not events[#events]:match("77"))
click(3); last("inspect"); assert(events[#events]:match("|drag$"))
bindings.mouse_up(); last("cancel")
keys.Shift_R = true; click(); last("inspect")
assert(events[#events]:match("|extend$"))
keys.Shift_R = false
local function arm(engine)
  engine.confirm(engine.serial, x+10, y, 42, 30)
  last("armed")
  x=x+10
end
local e = __chadhs_hoverpop.current
local proposed=x+10
x=proposed+4
e.confirm(e.serial, proposed,y,42,30); last("cancel")
click(8); arm(e)
silent(function() click(1); e.confirm(e.serial-1) end)
e.confirm(e.serial); last("commit")
bindings["mouse:273"](); last("cancel")
silent(function()
  keys.Super_L = true; click(8); keys.Super_L = false
  press(); win.address = "B"; x=x+20; release()
  click(); win.address = "C"; click()
  press(); key(123, 0, 1); x=x+8; release()
end)
click(8); arm(e); click(); click()
e.confirm(e.serial); last("cancel")
click(8); arm(e)
x=x+42; click(); last("cancel")
click(10); win.pid=456; e.confirm(e.serial); last("cancel")
instance=2; dofile("plugin/engine.lua"); e.stop()
click(10); last("inspect")
assert(events[#events]:match("^hoverpop|2|inspect|1|DP%-1|%-2400|0|1%.6|456|"))
local current=__chadhs_hoverpop.current
current.expires=0; timers[10000]()
assert(not __chadhs_hoverpop.current)
instance=3; dofile("plugin/engine.lua")
current=__chadhs_hoverpop.current
current.renew(); last("ready")
bindings["mouse:272"]=nil
bindings["mouse:272.up"]=nil
current.repair(1,2)
assert(bindings["mouse:272"] and bindings["mouse:272.up"])
press,release=bindings["mouse:272"],bindings["mouse:272.up"]
click(4); last("inspect")
arm(current)
timers[5500]()
click(4); last("inspect")
click(4); arm(current)
press(); x=x+55; release(); last("cancel")
local omapop={namespace="omapop",layer=3,keyboard_interactivity=0,mapped=true,x=0,y=0,w=700,h=300}
click(4); layers={omapop}
arm(current)
bindings.mouse_down(); last("cancel")
silent(function() click(8) end)
layers={}
click(); click(25); last("inspect")
assert(events[#events]:match("|click$"), "double-click drag should retain word selection")
current.stop()
silent(function() click(20); key(88,0,1) end)
assert(bindings.omapop)
print("gesture and lifecycle tests passed")
