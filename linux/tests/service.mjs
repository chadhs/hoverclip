import assert from "node:assert/strict"
import {readFileSync} from "node:fs"
import vm from "node:vm"

const service = readFileSync("plugin/Service.qml", "utf8")
const barWidget = readFileSync("plugin/BarWidget.qml", "utf8")
const Placement = vm.createContext({})
vm.runInContext(readFileSync("plugin/Placement.js", "utf8"), Placement)
const Web = vm.createContext({}), Actions = vm.createContext({})
for (const [name, ctx] of [["WebActions",Web],["Actions",Actions]]) {
    vm.runInContext(readFileSync("plugin/"+name+".js","utf8"),ctx)
}
const screen = {name:"DP-2", width:2400, height:1350}

function position(x, y, rect, extra = {}) {
    const point = Placement.place({mx:-2400, my:0, x, y, ...extra}, screen, rect, 42, 30)
    return [point.x, point.y]
}
assert.deepEqual(position(-2310, 130, [-2320, 120, 30, 20]), [74, 84])
assert.deepEqual(position(-2399, 2, [-2400, 1, 10, 20]), [5, 27])
assert.deepEqual(position(-1, 1349, [50, 30, 20, 20]), [2353, 1303])
assert.deepEqual(position(-2310, 130, [-2320, 100, 40, 150]), [69, 84])
assert.deepEqual(position(-2310, 130, [0, 0, 0, 0]), [69, 84])
// Downward pointer-only drag places Copy below the release point so it doesn't cover text.
assert.deepEqual(position(-2310, 130, [0, 0, 0, 0], {kind:"drag", sy:100}), [69, 146])
// Upward or horizontal drag places Copy above the release point.
assert.deepEqual(position(-2310, 130, [0, 0, 0, 0], {kind:"drag", sy:130}), [69, 84])

// Exercise production QML functions with synthetic compositor and wl-clipboard processes.
function harness() {
    let now = 10000
    const timer = {restart(){this.pending=true}, stop(){this.pending=false}}
    const readers = []
    const copiers = []
    const inlineUpdates = []
    const c = vm.createContext({
        settings:{}, Web, Actions, terminalClasses:"foot", links:[], searchUrl:"", openQueue:[],
        nextLink:{...timer}, opened:[],
        Date: {now: () => now},
        pluginId: "io.github.chadhs.hoverpop", settingsAnchor:{},
        defaultExcludedApps: "steam_app_*,gamescope,lutris,heroic",
        maxSelectionChars: 262144,
        shell: {barConfig: {}},
        hostBar: {sessionLocked: false, shell: {updateEntryInline(id, obj){inlineUpdates.push([id, obj])}}},
        widgetSettings: null,
        disableInFullscreen: true,
        excludedApps: "steam_app_*,gamescope,lutris,heroic",
        activeAppClass: "",
        activeWindowAddress: "",
        restart: {...timer}, heartbeat: {...timer}, ack: {...timer}, watcherRestart: {...timer},
        retries: 0, audit: {running: false}, activeProbe: {running: false},
        settle: {...timer}, deadline: {...timer},
        phase: "idle", generation: 0, instance: "7", active: true,
        gesture: null, worker: null, snapshot: "",
        selectionSerial: 0, baselineSerial: 0, lastConsumedSerial: 0,
        lastSelectionAt: 0, pressAt: 0, pressIsChain: false,
        watcherStartedAt: 0, watcherCooldown: false, primaryEmpty: true, primarySensitive: false,
        Placement, popup: {buttonWidth: 42, buttonHeight: 30, visible: false},
        Quickshell: {screens: [screen],execDetached(args){ c.opened.push([...args]) }},
        calls: [], evals: [], readers, copiers, inlineUpdates,
        readerComponent: {
            createObject(parent, props) {
                const p = {...props, running: false, signal(n){this.killed = n}}
                readers.push(p)
                return p
            }
        },
        copierComponent: {
            createObject(parent, props) {
                const p = {...props, running: false}
                copiers.push(p)
                return p
            }
        },
        setNow(t){ now = t },
        advance(dt){ now += dt },
    })
    c.root = c
    vm.runInContext([...service.matchAll(/^    function [^]*?^    }/gm)].map(m => m[0]).join("\n"), c)
    c.evaluate = code => c.evals.push(code)
    c.callEngine = (method, args) => c.calls.push([method, ...args])
    c.send = (kind, serial = 1, ...rest) =>
        c.receive(["hoverpop", "7", kind, serial, ...rest].join("|"))
    c.inspectEvent = (serial, kind = "drag", sy = 278, y = 278, terminal = 0) =>
        c.receive(`hoverpop|7|inspect|${serial}|DP-2|-2400|0|1.6|123|-2400|38|-2080|${sy}|-2060|${y}|0x559ebe123456|${terminal}|${kind}`)
    return c
}

// 1. Fresh PRIMARY selection during drag -> settle -> read -> arm -> Copy -> wl-copy.
//    Closing the overlay emits activewindowv2 for the same window on Hyprland; Copy must still succeed.
const c = harness()
assert.match(service, /id: settle; interval: 80; onTriggered: root.onSettle\(\)/)
c.route("activewindowv2", "559ebe123456")
c.send("press", 1, 0)
c.advance(25)
c.onPrimaryEvent("data")
c.inspectEvent(1)
assert.equal(c.phase, "settling")
assert.equal(c.worker, null)
c.onSettle()
assert.equal(c.phase, "reading")
assert.equal(c.readers.length, 1)
c.onReadFinished(c.readers[0], 0, false, "hello world")
assert.equal(c.phase, "arming")
assert.deepEqual(c.calls.at(-1), ["confirm", 1, -2081, 232, 42, 30])
c.send("armed", 1)
assert.equal(c.popup.visible, true)
assert.equal(c.deadline.interval, 5000)
// Redundant activewindowv2 for the same window does not dismiss the armed popup.
c.route("activewindowv2", "559ebe123456")
assert.equal(c.popup.visible, true)
c.perform("copy")
c.perform("copy") // second click ignored
assert.equal(c.popup.visible, false)
assert.equal(c.copiers.length, 1)
assert.equal(c.copiers[0].payload, "hello world")
assert.equal(c.copiers[0].running, true)
assert.equal(c.snapshot, "")
assert.equal(c.phase, "idle")

// 2. Stale PRIMARY (non-text drag / splitter / scrollbar) never reads PRIMARY or shows popup.
const stale = harness()
stale.onPrimaryEvent("data") // old selection from earlier
stale.advance(2000)
stale.send("press", 1, 0)
stale.advance(100)
stale.inspectEvent(1)
stale.onSettle()
assert.equal(stale.phase, "waiting")
assert.equal(stale.deadline.interval, 220)
assert.equal(stale.readers.length, 0)
stale.dismiss()
assert.equal(stale.phase, "idle")

// 3. Delayed PRIMARY arriving during waiting window immediately triggers read.
const delayed = harness()
delayed.send("press", 1, 0)
delayed.inspectEvent(1)
delayed.onSettle()
assert.equal(delayed.phase, "waiting")
delayed.advance(40)
delayed.onPrimaryEvent("data")
assert.equal(delayed.phase, "reading")
assert.equal(delayed.readers.length, 1)

// 4. Race guard: PRIMARY beats press by 10ms on Shift-click -> accepted;
//    unrelated drag 40ms after an already-consumed selection -> rejected.
const race = harness()
race.onPrimaryEvent("data") // fresh update arrives just before press IPC
race.advance(10)
race.send("press", 1, 0)
race.inspectEvent(1, "extend")
race.onSettle()
assert.equal(race.phase, "reading")
race.onReadFinished(race.readers[0], 0, false, "word")
race.send("armed", 1)
race.dismiss()
// Now drag a scrollbar 40ms later with no new PRIMARY event: must NOT reuse.
race.advance(40)
race.send("press", 2, 0)
race.inspectEvent(2, "drag")
race.onSettle()
assert.equal(race.phase, "waiting")
assert.equal(race.readers.length, 1)

// 5. Keyboard-only selection never triggers read or popup.
const kb = harness()
kb.onPrimaryEvent("data")
assert.equal(kb.phase, "idle")
assert.equal(kb.readers.length, 0)

// 6. Sensitive, nil/cleared, whitespace-only, and overflow selections are rejected.
const guard = harness()
guard.send("press", 1, 0)
guard.onPrimaryEvent("sensitive")
guard.inspectEvent(1)
guard.onSettle()
assert.equal(guard.phase, "waiting")
assert.equal(guard.readers.length, 0)

guard.send("press", 2, 0)
guard.onPrimaryEvent("data")
guard.inspectEvent(2)
guard.onSettle()
guard.onReadFinished(guard.readers[0], 0, false, "   \n\t ")
assert.equal(guard.phase, "idle")

guard.send("press", 3, 0)
guard.onPrimaryEvent("data")
guard.inspectEvent(3)
guard.onSettle()
guard.onReadFinished(guard.readers[1], 0, true, "")
assert.equal(guard.phase, "idle")

// 7. Selection change or clear while popup is visible dismisses immediately and blocks Copy.
const changed = harness()
changed.send("press", 1, 0)
changed.onPrimaryEvent("data")
changed.inspectEvent(1)
changed.onSettle()
changed.onReadFinished(changed.readers[0], 0, false, "secret")
changed.send("armed", 1)
assert.equal(changed.popup.visible, true)
changed.onPrimaryEvent("nil")
assert.equal(changed.popup.visible, false)
assert.equal(changed.snapshot, "")
changed.perform("copy")
assert.equal(changed.copiers.length, 0)

// 8. New PRIMARY data event mid-read immediately aborts the in-flight reader,
//    and switching to a different window cancels before Copy can run.
const midread = harness()
midread.send("press", 1, 0)
midread.onPrimaryEvent("data")
midread.inspectEvent(1)
midread.onSettle()
assert.equal(midread.phase, "reading")
midread.onPrimaryEvent("data")
assert.equal(midread.readers[0].killed, 9)
assert.equal(midread.phase, "idle")

const aborted = harness()
aborted.route("activewindowv2", "winA")
aborted.send("press", 1, 0)
aborted.onPrimaryEvent("data")
aborted.inspectEvent(1)
aborted.onSettle()
aborted.onReadFinished(aborted.readers[0], 0, false, "abc")
aborted.send("armed", 1)
aborted.route("activewindowv2", "winB")
aborted.perform("copy")
assert.equal(aborted.copiers.length, 0)

// 9. Startup burst right after watcher starts does not count as fresh gesture selection,
//    even if press arrived before the initial PRIMARY emission.
const boot = harness()
boot.watcherStartedAt = 10000
boot.advance(10)
boot.send("press", 1, 0)
boot.advance(10)
boot.onPrimaryEvent("data")
boot.advance(10)
boot.inspectEvent(1)
boot.onSettle()
assert.equal(boot.phase, "waiting")
assert.equal(boot.readers.length, 0)

// Watcher restart must remain declaratively bound (never imperatively assign watcher.running).
assert.doesNotMatch(service, /\bwatcher\.running\s*=/)
assert.match(service, /running:\s*root\.active\s*&&\s*!root\.watcherCooldown/)
const cool = harness()
cool.watcherCooldown = true
cool.deactivate()
assert.equal(cool.watcherCooldown, false)

// configuredSettings checks centerBegin/centerEnd too.
const sections = harness()
sections.shell = {barConfig: {layout: {centerBegin: [{id: "io.github.chadhs.hoverpop", disableInFullscreen: false}]}}}
assert.equal(sections.configuredSettings().disableInFullscreen, false)

// Oversized excludedApps still configures engine.lua with bounded hex and disableInFullscreen.
const huge = harness()
huge.excludedApps = Array.from({length: 100}, (_, i) => "app_" + "x".repeat(60) + "_" + i).join(",")
huge.disableInFullscreen = false
huge.syncConfig()
assert.equal(huge.evals.length, 1)
assert.match(huge.evals[0], /e\.configure\(0,"[0-9a-f]+"/)
const hexArg = huge.evals[0].match(/e\.configure\(0,"([0-9a-f]+)"/)[1]
assert.ok(hexArg.length > 0 && hexArg.length <= 8192)

// parseExclusions strips interior control characters and toggleAppExclusion respects 128 cap.
assert.deepEqual(Array.from(huge.parseExclusions("foo\x07bar, baz\x1b")), ["foobar", "baz"])
const full128 = Array.from({length: 128}, (_, i) => "app" + i).join(",")
assert.equal(huge.toggleAppExclusion("extraApp", full128), full128)

// 10. Exclusion helpers, activewindow parsing, UTF-8 hex encoding, and tooltip sanitization.
const ex = harness()
assert.equal(ex.matchingExclusion("steam_app_730", ex.defaultExcludedApps), "steam_app_*")
assert.equal(ex.matchingExclusion("Gamescope", ex.defaultExcludedApps), "gamescope")
assert.equal(ex.matchingExclusion("chromium", ex.defaultExcludedApps), "")
assert.equal(ex.isAppExcluded("chromium", ex.defaultExcludedApps), false)
assert.equal(ex.toggleAppExclusion("chromium", "gamescope"), "gamescope,chromium")
assert.equal(ex.toggleAppExclusion("Chromium", "gamescope,chromium"), "gamescope")
assert.equal(ex.toggleAppExclusion("steam_app_730", "steam_app_*,gamescope"), "gamescope")
assert.equal(ex.sanitizeClass("org.quickshell"), "")
assert.equal(ex.sanitizeClass("  my\x07app\n "), "myapp")
assert.equal(ex.utf8Hex("steam_app_*,café"), "737465616d5f6170705f2a2c636166c3a9")
assert.match(ex.utf8Hex("a\"b'c\\d"), /^[0-9a-f]+$/)

ex.route("activewindow", "com.t3tools.T3Code,Secret Window Title")
assert.equal(ex.activeAppClass, "com.t3tools.T3Code")
ex.toggleCurrentAppExcluded()
assert.equal(ex.inlineUpdates.length, 1)
assert.equal(ex.inlineUpdates[0][0], "io.github.chadhs.hoverpop")
assert.match(ex.inlineUpdates[0][1].excludedApps, /com\.t3tools\.T3Code/)
assert.ok(ex.evals.at(-1).includes("e.configure(1,"))

// Verify BarWidget.qml neutralizes markup in dynamic tooltip strings.
const plainTooltipMatch = barWidget.match(/    function plainTooltip[^]*?\n    }/)
assert.ok(plainTooltipMatch, "BarWidget.qml must define plainTooltip")
const tipCtx = vm.createContext({})
vm.runInContext(plainTooltipMatch[0], tipCtx)
assert.equal(tipCtx.plainTooltip('<img src="https://example.invalid">app'), 'img src="https://example.invalid"app')

// 11. Session lock, event dismissal, config sync on install, and engine recovery.
const activeExpr = service.match(/readonly property bool active: (.*)/)[1]
for (const hostBar of [null, {}, {sessionLocked:true}, {sessionLocked:false}]) {
    assert.equal(
        vm.runInNewContext(activeExpr, {shell:{sessionLocked:false}, hostBar, paused:false, stopped:false}),
        hostBar?.sessionLocked === false
    )
}
for (const phase of ["settling", "waiting", "reading", "visible"]) {
    const h = harness()
    h.send("press", 6, 0)
    h.onPrimaryEvent("data")
    h.inspectEvent(6)
    h.onSettle()
    const proc = h.readers[0]
    h.phase = phase
    h.active = false
    vm.runInContext(service.match(/    onActiveChanged: \{([^]*?)\n    }/)[1], h)
    assert.equal(proc.killed, 9)
    assert.equal(h.instance, "")
    assert.equal(h.gesture, null)
    assert.equal(h.snapshot, "")
}
for (const name of ["workspace", "activewindowv2", "activespecialv2", "configreloaded", "openlayer", "fullscreen"]) {
    const h = harness()
    h.send("press", 7, 0)
    h.onPrimaryEvent("data")
    h.inspectEvent(7)
    h.onSettle()
    const proc = h.readers[0]
    h.route(name, "launcher")
    assert.equal(proc.killed, 9)
    if (name === "configreloaded") assert.equal(h.restart.pending, true)
}

const health = harness()
health.send("ready", 0, "installed")
assert.equal(health.heartbeat.pending, true)
assert.equal(health.audit.running, true)
assert.ok(health.evals.some(code => code.includes("e.configure(1,")))
health.recover()
assert.equal(health.restart.pending, true)
assert.equal(health.instance, "")

const repaired = harness()
repaired.checkBindings("7", [3, 4, 5, 6, 7, 8, 9, 10])
assert.deepEqual(repaired.calls.at(-1), ["repair", 1, 2])

// 12. Edge/corner placement invariants (1.6x logical screen bounds + bar insets).
const topBar = {position:"top", barSize:26, barHidden:false}
const nearTop = Placement.place({mx:0, my:0, x:100, y:55}, screen, [0, 0, 0, 0], 42, 30, topBar)
assert.ok(nearTop && nearTop.y >= 31 && (55 < nearTop.y || 55 >= nearTop.y + 30))
for (const x of [0, 2399]) for (const y of [0, 1349]) {
    const p = Placement.place({mx:0, my:0, x, y, kind:"drag", sy:y}, screen, [0, 0, 0, 0], 42, 30)
    assert.ok(p.x >= 5 && p.y >= 5 && p.x + 42 <= 2395 && p.y + 30 <= 1345)
    assert.ok(x < p.x || x >= p.x + 42 || y < p.y || y >= p.y + 30)
}
function show(text, terminal=0, settings={}) {
    const h=harness()
    h.settings=settings
    h.send("press", 1, 0)
    h.onPrimaryEvent("data")
    h.inspectEvent(1,"drag",278,278,terminal)
    h.onSettle()
    h.popup.buttonWidth=230
    h.onReadFinished(h.readers[0],0,false,text)
    h.send("armed")
    return h
}
const multi=show("a.org b.org c.org d.org e.org f.org")
assert.deepEqual([...multi.popup.actions],["link","search","cut","copy","paste"])
assert.deepEqual(multi.calls.at(-1),["confirm",1,-2175,232,230,30])
const originalY=multi.popup.localY
multi.perform("link")
assert.ok(Math.abs(multi.popup.localY-originalY)>=30)
assert.equal(multi.opened.length,0)
assert.equal(multi.popup.confirming,true)
multi.send("armed")
multi.perform("open")
while (multi.openQueue.length) multi.launchNext()
assert.equal(multi.opened.length,6)
assert.deepEqual(multi.opened[0],["/usr/bin/xdg-open","https://a.org"])
const cancel=show("a.org b.org c.org d.org e.org f.org")
cancel.perform("link")
cancel.send("armed")
cancel.perform("cancel")
assert.equal(cancel.opened.length,0)
assert.equal(cancel.phase,"idle")
const search=show("cats & dogs",0,{searchEngine:"Kagi"})
search.perform("search")
assert.equal(search.opened[0][1],"https://kagi.com/search?q=cats%20%26%20dogs")
const off=show("words",0,{disabledActions:"cut,copy,paste",searchEngine:"Custom",customSearchURL:"invalid"})
assert.equal(off.phase,"idle")
const terminal=show("abc",1)
assert.equal(terminal.popup.actions.includes("cut"),false)
terminal.perform("cut")
assert.equal(terminal.copiers.length,0)
terminal.perform("paste")
assert.deepEqual(terminal.calls.at(-1),["edit",1,0])
const cut=show("abc")
cut.perform("cut")
assert.equal(cut.copiers[0].payload,"abc")
cut.finishCut(cut.copiers[0].cutTicket,0)
assert.deepEqual(cut.calls.at(-1),["edit",1,1])
cut.send("edited")
assert.equal(cut.popup.visible,false)
for (const effect of ["failed","stale","focus"]) {
    const h=show("abc")
    h.perform("cut")
    if (effect==="stale") h.onPrimaryEvent("data")
    if (effect==="focus") h.route("activewindowv2","deadcafe")
    h.finishCut(h.copiers[0].cutTicket,effect==="failed"?1:0)
    assert.ok(!h.calls.some(c=>c[0]==="edit"))
}


const batch=show("a.org b.org c.org d.org e.org f.org")
batch.perform("link")
batch.send("armed")
batch.perform("open")
batch.send("press",2,0)
batch.onPrimaryEvent("data")
batch.inspectEvent(2)
batch.onSettle()
batch.onReadFinished(batch.readers.at(-1),0,false,"second request")
batch.send("armed",2)
batch.perform("search")
while (batch.openQueue.length) batch.launchNext()
assert.equal(batch.opened.length,7)
assert.equal(batch.opened[5][1],"https://f.org")
assert.ok(batch.opened[6][1].endsWith("second%20request"))

const retry=harness()
retry.send("ready",0,"installed")
retry.evals.length=0
retry.send("ready",0,"unconfigured")
assert.equal(retry.evals.length,1)
retry.send("ready",0,"configured")
assert.equal(retry.evals.length,1)
retry.applyWindowSeed("\t0x1234\n")
assert.equal(retry.activeAppClass,"")
assert.equal(retry.activeWindowAddress,"1234")
retry.route("activewindow","chromium,Sample")
retry.route("activewindow",",")
assert.equal(retry.activeAppClass,"")
assert.ok(retry.wildcardMatch("ab.com.x","a*b.*.x"))
assert.ok(!retry.wildcardMatch("foobar","foo*oba"))

// A drag from one action to the next produces no Qt click. Retain the
// Lua hit box exactly once, so the next ordinary click still works.
const toolbar = readFileSync("plugin/Toolbar.qml","utf8")
const release = toolbar.match(/onReleased: event => (\{[^]*?\n                    \})/)
assert.ok(release)
const crossed = show("hello")
for (const [x,y] of [[1,1],[36,10]]) {
    vm.runInNewContext(release[1],{event:{x,y}, width:34, height:24, bar:{chosen:a=>crossed.perform(a)}})
}
assert.equal(crossed.calls.filter(c=>c[0]==="retain").length,1)
assert.equal(crossed.phase,"visible")
crossed.perform("copy")
assert.equal(crossed.copiers.length,1)
const surface = readFileSync("plugin/Popup.qml","utf8")
const widthExpr = surface.match(/^    implicitWidth: (.*)$/m)[1]
const dims = {buttonWidth:88,tip:{width:14}}
const initialWidth = vm.runInNewContext(widthExpr,dims)
dims.tip.width = 145
assert.equal(vm.runInNewContext(widthExpr,dims),initialWidth)
assert.ok(initialWidth>=145)
console.log("service, primary correlation, exclusions and placement tests passed")
// Exercise the panel's actual open/save handlers across a service restart.
const panelSource = readFileSync("plugin/Panel.qml","utf8")
function preferences(svc) {
    const context = vm.createContext({
        service:svc, shell:{hide(){}}, Actions, Web, strings:{t:key=>key},
        Qt:{callLater:fn=>fn()}, opened:false, validSearch:true, view:{contentY:0},
        provider:{value:""}, custom:{text:""}, entry:{text:"",clear(){this.text=""}},
    })
    vm.runInContext([...panelSource.matchAll(/^    function [^]*?^    }/gm)].map(m=>m[0]).join("\n"),context)
    context.root = context
    context.open("")
    return context
}
const prefs = harness()
prefs.settings = prefs.widgetSettings = {searchEngine:"Bing",terminalClasses:"foot,myterm"}
prefs.activeAppClass="game"
let panel = preferences(prefs)
panel.engine="Kagi"
panel.close()
assert.equal(prefs.inlineUpdates.length,0)
panel.open("")
assert.equal(panel.engine,"Bing")
panel.validSearch=false
panel.save()
assert.equal(prefs.inlineUpdates.length,0)
panel.validSearch=true
panel.order=Actions.move(panel.order,3,-1)
panel.disabled=["paste"]
panel.fullscreen=false
panel.addClass(panel.currentClass)
panel.addClass("GAME")
panel.engine="Custom"
panel.custom.text="https://example.org/?q=***"
panel.save()
assert.equal(prefs.inlineUpdates.length,1)
const persisted = JSON.parse(JSON.stringify(prefs.inlineUpdates[0][1]))
assert.equal(persisted.terminalClasses,"foot,myterm")
const restored = harness()
restored.settings=restored.widgetSettings=persisted
restored.disableInFullscreen=persisted.disableInFullscreen
restored.excludedApps=persisted.excludedApps
panel=preferences(restored)
assert.equal(panel.order.join(","),"link,search,copy,cut,paste")
assert.equal(panel.disabled.join(","),"paste")
assert.equal(panel.engine,"Custom")
assert.equal(panel.custom.text,"https://example.org/?q=***")
assert.equal(panel.excluded.length,5)
assert.equal(panel.fullscreen,false)
panel.addClass("bad,class")
assert.equal(panel.errorMessage,"invalid_class")
restored.settings={searchEngine:"Brave"}
panel.save()
assert.equal(panel.errorMessage,"conflict")
assert.equal(restored.inlineUpdates.length,0)
assert.match(panelSource,/textFormat: Text.PlainText/)

const reload=harness()
reload.settings=reload.widgetSettings={id:reload.pluginId,searchEngine:"Google",actionOrder:"copy,cut"}
const edit=preferences(reload)
edit.engine="Brave"
edit.open("")
assert.equal(edit.engine,"Brave")
edit.entry.text="pending-game"
edit.addClass("current-game")
assert.equal(edit.entry.text,"pending-game")
edit.addClass(edit.entry.text, true)
assert.equal(edit.entry.text,"")
reload.settings=reload.widgetSettings={actionOrder:"copy,cut",searchEngine:"Google"}
edit.save()
assert.equal(reload.inlineUpdates.length,1)
assert.equal(reload.widgetSettings.id,undefined)
edit.engine="Kagi"
edit.open("")
assert.equal(edit.provider.value,"Google")

const detached=harness()
detached.settingsAnchor=null
detached.hostBar.moduleWidgets=()=>[]
const guardPanel=preferences(detached)
assert.equal(guardPanel.opened,false)
detached.hostBar.moduleWidgets=()=>[{name:"fallback"}]
guardPanel.open("")
assert.equal(guardPanel.opened,true)
assert.equal(detached.settingsAnchor.name,"fallback")


// Saving a built-in provider must not persist a rejected custom URL.
for (const previous of ["https://example.org/search?q=***", ""]) {
    for (const rejected of ["https://demo:placeholder@example.org/?q=***", "http://example.org/***", ""]) {
        const sample = harness()
        sample.settings = sample.widgetSettings = {searchEngine:"Custom",customSearchURL:previous}
        const draft = preferences(sample)
        const binding = panelSource.match(/readonly property bool validSearch: (.*)/)[1]
        Object.defineProperty(draft, "validSearch", {get(){return vm.runInContext(binding,draft)}})
        draft.custom.text = rejected
        assert.equal(draft.validSearch,false)
        draft.save()
        assert.equal(sample.inlineUpdates.length,0)
        draft.engine = "Bing"
        assert.equal(draft.validSearch,true)
        draft.save()
        assert.equal(sample.inlineUpdates[0][1].searchEngine,"Bing")
        assert.equal(sample.inlineUpdates[0][1].customSearchURL,previous)
    }
}
const failed = harness()
const pending = preferences(failed)
pending.entry.text = "unfinished"
pending.save()
assert.equal(pending.errorMessage,"unfinished")
assert.equal(failed.inlineUpdates.length,0)
pending.entry.clear()
failed.hostBar.shell.updateEntryInline = () => false
pending.save()
assert.equal(pending.errorMessage,"save_failed")
assert.equal(pending.opened,true)
assert.equal(failed.widgetSettings,null)
console.log("panel persistence, cancellation, validation and concurrent edits passed")
