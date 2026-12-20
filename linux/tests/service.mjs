import assert from "node:assert/strict"
import {readFileSync} from "node:fs"
import vm from "node:vm"

const service = readFileSync("plugin/Service.qml", "utf8")
const Placement = vm.createContext({})
vm.runInContext(readFileSync("plugin/Placement.js", "utf8"), Placement)
const screen = {name:"DP-2", width:2400, height:1350}
function position(x,y,rect) {
    const point = Placement.place({mx:-2400,my:0,x,y},screen,rect,42,30)
    return [point.x,point.y]
}
assert.deepEqual(position(-2310,130,[-2320,120,30,20]), [74,84])
assert.deepEqual(position(-2399,2,[-2400,1,10,20]), [5,27])
assert.deepEqual(position(-1,1349,[50,30,20,20]), [2353,1303])
assert.deepEqual(position(-2310,130,[-2320,100,40,150]), [69,84])
assert.deepEqual(position(-2310,130,[0,0,0,0]), [69,84])

// Exercise production QML functions with synthetic compositor and child pipes.
function harness() {
    const timer = {restart(){this.pending=true},stop(){this.pending=false}}
    const c = vm.createContext({
        restart:{...timer}, heartbeat:{...timer}, ack:{...timer}, retries:0, hostBar:null, audit:{running:false}, settle:{...timer}, deadline:{...timer}, phase:"idle", generation:0,
        instance:"7", active:true, gesture:null, worker:null, owners:[],
        directory:"/test/", Placement, popup:{buttonWidth:42,buttonHeight:30},
        Quickshell:{screens:[screen]}, calls:[],
        helper:{createObject(parent,props) {
            return {...props,commands:[],signal(n){this.killed=n},write(s){this.commands.push(s)}}
        }},
    })
    c.root = c
    vm.runInContext([...service.matchAll(/^    function [^]*?^    }/gm)].map(m=>m[0]).join("\n"), c)
    c.callEngine = (method,args)=>c.calls.push([method,...args])
    c.send = (kind,serial=1)=>c.receive("hoverpop|7|"+kind+"|"+serial)
    c.start = serial=>{
        c.receive("hoverpop|7|inspect|"+serial+"|DP-2|-2400|0|1.6|123|-2400|38|-2080|278|-2060|278|drag")
        assert.equal(c.phase,"settling")
        assert.equal(c.worker,null)
        c.inspect()
        return c.worker
    }
    return c
}
const eligible = "eligible -2100 268 60 20"
const c = harness()
assert.match(service,/id: settle; interval: 80; onTriggered: root.inspect\(\)/)
c.receive("hoverpop|7|inspect|1|DP-2|-2400|0|1.6|123|-2400|38|-2080|278|-2060|278|drag")
c.send("cancel")
c.inspect()
assert.equal(c.worker,null)
const old = c.start(2)
const fresh = c.start(3)
assert.equal(old.killed,9)
c.reply(old,eligible)
c.send("armed",2)
assert.equal(c.popup.visible,false)
c.reply(fresh,eligible)
assert.deepEqual(c.calls.at(-1),["confirm",3,-2081,232,42,30])
c.send("armed",3)
assert.equal(c.popup.visible,true)
assert.equal(c.deadline.interval,5000)
assert.deepEqual(fresh.commands,[])
c.copy()
c.copy()
assert.equal(c.popup.visible,false)
c.reply(fresh,"validated")
c.send("cancel",3)
c.send("commit",3)
assert.deepEqual(fresh.commands,["copy\n"])
assert.equal(fresh.killed,9)
const next = c.start(4)
c.reply(next,eligible)
c.send("armed",4)
c.copy()
c.reply(next,"validated")
c.send("commit",4)
c.reply(next,"prepared")
c.dismiss()
c.reply(next,"copied")
assert.equal(c.owners[0],next)
assert.equal(next.killed,undefined)
assert.deepEqual(next.commands,["copy\n","commit\n","publish\n"])
const bad = c.start(5)
c.reply(bad,"eligible <img src='bad'>")
assert.equal(bad.killed,9)
assert.equal(c.phase,"idle")
assert.equal(c.owners[0],next)
console.log("placement, generations, cancellation and copy handshake passed")

// The third-party service shell reports false even when the bar is locked.
const active = service.match(/readonly property bool active: (.*)/)[1]
for (const hostBar of [null, {}, {sessionLocked:true}, {sessionLocked:false}]) {
    assert.equal(vm.runInNewContext(active,{shell:{sessionLocked:false},hostBar,paused:false,stopped:false}),
        hostBar?.sessionLocked === false)
}
for (const phase of ["settling","reading","visible","checking","confirming","writing"]) {
    const h = harness()
    const proc = h.start(6)
    h.phase = phase
    h.active = false
    vm.runInContext(service.match(/    onActiveChanged: \{([^]*?)\n    }/)[1],h)
    assert.equal(proc.killed,9)
    assert.equal(h.instance,"")
    assert.equal(h.gesture,null)
}
for (const name of ["workspace","activewindowv2","activespecialv2","configreloaded","openlayer","fullscreen"]) {
    const h = harness()
    const proc = h.start(7)
    h.route(name,"launcher")
    assert.equal(proc.killed,9)
    if (name === "configreloaded") assert.equal(h.restart.pending,true)
}
const health=harness()
health.send("ready",0)
assert.equal(health.heartbeat.pending,true)
health.recover()
assert.equal(health.restart.pending,true)
assert.equal(health.instance,"")
const repaired=harness()
repaired.checkBindings("7",[3,4,5,6,7,8,9,10])
assert.deepEqual(repaired.calls.at(-1),["repair",1,2])
console.log("session lock, event dismissal and engine recovery passed")

const topBar={position:"top",barSize:26,barHidden:false}
const nearTop=Placement.place({mx:0,my:0,x:100,y:55},screen,[80,50,40,15],42,30,topBar)
assert.equal(nearTop.y,71)
for (const x of [0,2399]) for (const y of [0,1349]) {
    const p=Placement.place({mx:0,my:0,x,y},screen,[0,0,0,0],42,30)
    assert.ok(p.x>=5 && p.y>=5 && p.x+42<=2395 && p.y+30<=1345)
    assert.ok(x<p.x || x>=p.x+42 || y<p.y || y>=p.y+30)
}
const delayed = harness()
const checking=delayed.start(8)
delayed.phase="writing"
delayed.route("workspace","2")
delayed.reply(checking,"prepared")
assert.deepEqual(checking.commands,[])
assert.equal(delayed.owners.length,0)
assert.deepEqual(Array.from(checking.command.slice(-4)),["-2080","278","-2060","278"])

const missing = harness()
missing.checkBindings("7",[])
assert.deepEqual(missing.calls.at(-1),["repair",1,2,3,4,5,6,7,8,9,10])
missing.audit.running=true
missing.auditBindings()
assert.equal(missing.audit.pending,true)
missing.audit.running=false
missing.endAudit(0,"[1,2]")
assert.equal(missing.calls.length,1)
assert.equal(missing.audit.running,true)
missing.audit.running=false
missing.endAudit(0,"[1,2]")
assert.deepEqual(missing.calls.at(-1),["repair",3,4,5,6,7,8,9,10])

const extension=harness()
extension.receive("hoverpop|7|inspect|1|DP-2|-2400|0|1.6|123|-2400|38|-2080|278|-2080|278|extend")
extension.inspect()
assert.equal(extension.worker.command[3],"extend")
assert.equal(checking.command[3],"drag")

for (const y of [221, 227, 240, 259, 273]) {
    const g={mx:0,my:0,x:320,y}
    const p=Placement.place(g,screen,[300,230,60,20],42,30)
    assert.ok(p && (y < p.y || y >= p.y + 30), "Copy must not open beneath the pointer")
}
