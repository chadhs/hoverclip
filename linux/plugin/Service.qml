import QtQuick
import Quickshell
import Quickshell.Hyprland
import Quickshell.Io
import "Placement.js" as Placement

Item {
    id: root
    property var shell: null
    property var manifest: null
    property bool paused: false
    property bool stopped: false
    // The third-party service facade does not publish lock state.
    property QtObject hostBar: null
    readonly property bool active: !!shell && !!hostBar && hostBar.sessionLocked === false && !paused && !stopped
    readonly property string directory: decodeURIComponent(Qt.resolvedUrl(".").toString().slice(7))
    property string instance: ""
    property int retries: 0
    property int generation: 0
    property var gesture: null
    property var worker: null
    property var owners: []
    property string phase: "idle"

    FileView {
        id: engine
        path: root.directory + "engine.lua"
        blockLoading: true
    }

    // Only numeric arguments generated here may enter Lua source.
    function evaluate(code) {
        Quickshell.execDetached(["/usr/bin/timeout", "2", "/usr/bin/hyprctl", "eval", code])
    }

    function callEngine(method, args) {
        if (!instance || !args.every(Number.isSafeInteger)) return
        evaluate("local s=__chadhs_hoverpop; local e=s and s.current; if e and e.id=="
                 + instance + " then e." + method + "(" + args.join(",") + ") end")
    }

    function install() {
        if (!active || !engine.text()) return
        instance = String(Math.floor(Math.random() * 2000000000) + 1)
        evaluate("local instance=" + instance + "\n" + engine.text())
        ack.restart()
    }

    function recover() {
        deactivate()
        if (active && ++retries <= 3) restart.restart()
    }

    // A plugin upgrade can remove a shared key. Only restore IDs confirmed
    // missing from a successful snapshot, never remove or inspect old handles.
    function checkBindings(ticket, present) {
        if (!active || !instance || ticket !== instance || !Array.isArray(present)) return
        if (!present.every(i => Number.isInteger(i) && i >= 1 && i <= 10)) return
        const missing = []
        for (let i = 1; i <= 10; i++) if (!present.includes(i)) missing.push(i)
        if (missing.length) callEngine("repair", missing)
    }

    function auditBindings() {
        if (!active || !instance) return
        if (audit.running) {
            audit.pending = true
            return
        }
        audit.ticket = instance
        audit.running = true
    }

    function endAudit(code, output) {
        if (audit.pending) {
            audit.pending = false
            auditBindings()
            return
        }
        if (code !== 0 || output.length > 256) return
        try { checkBindings(audit.ticket, JSON.parse(output)) } catch (_) {}
    }

    Process {
        id: audit
        property bool pending: false
        property string ticket: ""
        // Fixed pipeline. Discard all other bind descriptions and commands.
        command: ["/usr/bin/timeout", "2", "/usr/bin/bash", "-o", "pipefail", "-c",
                  "/usr/bin/hyprctl -j binds | /usr/bin/jq -ec 'select(type == \"array\" and length > 0) | [.[] | .description // empty | select(test(\"^HoverPop #([1-9]|10)$\")) | split(\"#\")[1] | tonumber]'"]
        stdout: StdioCollector { id: ids }
        onExited: (code, status) => {
            root.endAudit(code, ids.text)
        }
    }

    function deactivate() {
        ack.stop()
        restart.stop()
        heartbeat.stop()
        dismiss()
        callEngine("stop", [])
        instance = ""
    }

    function quit() {
        stopped = true
        for (const proc of owners) proc.signal(9)
    }

    onActiveChanged: {
        if (active) { retries = 0; restart.restart() }
        else deactivate()
    }
    Component.onDestruction: {
        deactivate()
        for (const proc of owners) proc.signal(9)
    }

    Timer { id: restart; interval: 150; onTriggered: root.install() }
    Timer { id: ack; interval: 2200; onTriggered: root.recover() }
    Timer {
        id: heartbeat
        interval: 10000
        onTriggered: {
            root.callEngine("renew", [])
            ack.restart()
        }
    }
    Timer { id: settle; interval: 80; onTriggered: root.inspect() }
    Timer { id: deadline; onTriggered: root.dismiss() }

    Popup {
        id: popup
        onChosen: root.copy()
    }

    Component {
        id: helper
        Process {
            id: process
            required property int ticket
            stdinEnabled: true
            stdout: SplitParser {
                onRead: data => root.reply(process, String(data))
            }
            stderr: SplitParser { onRead: data => {} }
            onExited: {
                if (root.worker === process) root.dismiss()
                root.owners = root.owners.filter(proc => proc !== process)
                process.destroy()
            }
        }
    }

    function dismiss() {
        generation++
        settle.stop()
        deadline.stop()
        popup.visible = false
        phase = "idle"
        if (gesture) callEngine("finish", [gesture.serial])
        gesture = null
        const old = worker
        worker = null
        if (old && old.running) old.signal(9)
    }

    function waitFor(next, ms) {
        phase = next
        deadline.interval = ms
        deadline.restart()
    }

    function receive(data) {
        if (!active || !instance || data.length > 512) return
        const f = data.split("|")
        if (f[0] !== "hoverpop" || f[1] !== instance) return
        if (f[2] === "ready") {
            ack.stop()
            retries = 0
            heartbeat.restart()
            if (f[3] === "0" && f[4] === "installed") auditBindings()
            return
        }
        const serial = Number(f[3])
        if (!Number.isSafeInteger(serial) || serial < 1) return
        if (f[2] === "inspect" && f.length === 16 && ["click", "drag", "extend"].includes(f[15])) {
            dismiss()
            const values = f.slice(5, 15).map(Number)
            if (!values.every(Number.isFinite)) return
            const [mx, my, scale, pid, ox, oy, sx, sy, x, y] = values
            const screen = Quickshell.screens.find(s => s.name === f[4])
            if (!screen || scale < 0.25 || scale > 8 || !Number.isSafeInteger(pid) || pid < 1) return
            gesture = {serial, screen, mx, my, x, y, pid, scale, ox, oy, sx, sy, kind: f[15]}
            phase = "settling"
            settle.restart()
        } else if (gesture && gesture.serial === serial) {
            if (f[2] === "cancel") dismiss()
            else if (f[2] === "armed" && phase === "arming") {
                popup.visible = true
                waitFor("visible", 5000)
            } else if (f[2] === "commit" && phase === "confirming") {
                waitFor("writing", 750)
                worker.write("commit\n")
            }
        }
    }

    function inspect() {
        const g = gesture
        if (!g || !active || phase !== "settling") return
        waitFor("reading", 900)
        const command = [directory + "hoverpop-helper", String(g.pid), String(g.scale), g.kind]
                         .concat([g.ox, g.oy, g.sx, g.sy, g.x, g.y].map(n => String(Math.round(n))))
        worker = helper.createObject(root, {ticket: generation, command: command})
        if (worker) worker.running = true
        else dismiss()
    }

    function reply(proc, line) {
        if (proc !== worker || proc.ticket !== generation || !active || !gesture) return
        const g = gesture
        if (phase === "reading" && /^eligible( -?\d{1,10}){4}$/.test(line) && g.screen) {
            const rect = line.split(" ").slice(1).map(Number)
            const w = popup.buttonWidth, h = popup.buttonHeight
            const position = Placement.place(g, g.screen, rect, w, h, hostBar)
            if (!position) { dismiss(); return }
            popup.screen = g.screen
            popup.localX = position.x
            popup.localY = position.y
            waitFor("arming", 350)
            callEngine("confirm", [g.serial, Math.round(g.mx + position.x), Math.round(g.my + position.y), w, h])
        } else if (phase === "checking" && line === "validated") {
            waitFor("confirming", 250)
            callEngine("confirm", [g.serial])
        } else if (phase === "writing" && line === "prepared") {
            // The helper has completed its last check. Transfer it to the
            // clipboard lifetime before it can make the Wayland request.
            owners = owners.concat([proc])
            proc.write("publish\n")
            worker = null
            dismiss()
        } else dismiss()
    }

    function copy() {
        if (phase !== "visible" || !worker || !active) return
        popup.visible = false
        // A poll already in progress and the Copy check each get 500 ms.
        waitFor("checking", 1300)
        worker.write("copy\n")
    }

    function route(name, data) {
        if (name === "custom") {
            if (data.startsWith("omapop|ready|")) auditBindings()
            else receive(data)
        } else if (name === "configreloaded") {
            deactivate()
            retries = 0
            if (active) restart.restart()
        } else if (name === "openlayer" && data !== "hoverpop" && data !== "omapop") {
            dismiss()
        } else if (["activewindowv2", "workspace", "workspacev2", "focusedmon", "focusedmonv2",
                    "monitorremoved", "movewindowv2", "activespecial", "activespecialv2",
                    "fullscreen", "closewindow"].includes(name)) dismiss()
    }

    Connections {
        target: Hyprland
        function onRawEvent(event) { root.route(event.name, String(event.data)) }
        function onActiveToplevelChanged() { root.dismiss() }
    }
}
