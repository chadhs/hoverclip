import QtQuick
import Quickshell
import Quickshell.Hyprland
import Quickshell.Io
import "Placement.js" as Placement

Item {
    id: root
    readonly property string pluginId: "io.github.chadhs.hoverpop"
    readonly property string defaultExcludedApps: "steam_app_*,gamescope,lutris,heroic"
    readonly property int maxSelectionChars: 262144
    property var shell: null
    property var manifest: null
    property bool paused: false
    property bool stopped: false
    // The third-party service facade does not publish lock state.
    property QtObject hostBar: null
    property var widgetSettings: null
    readonly property bool active: !!shell && !!hostBar && hostBar.sessionLocked === false && !paused && !stopped
    readonly property string directory: decodeURIComponent(Qt.resolvedUrl(".").toString().slice(7))
    readonly property var settings: configuredSettings()
    readonly property bool disableInFullscreen: settings.disableInFullscreen !== false
    readonly property string excludedApps: typeof settings.excludedApps === "string"
        ? settings.excludedApps : defaultExcludedApps
    property string activeAppClass: ""
    readonly property string activeExclusionMatch: matchingExclusion(activeAppClass, excludedApps)
    readonly property bool activeAppExcluded: activeExclusionMatch.length > 0
    property string instance: ""
    property int retries: 0
    property int generation: 0
    property var gesture: null
    property var worker: null
    property string snapshot: ""
    property string phase: "idle"
    property int selectionSerial: 0
    property int baselineSerial: 0
    property int lastConsumedSerial: 0
    property real lastSelectionAt: 0
    property real pressAt: 0
    property bool pressIsChain: false
    property real watcherStartedAt: 0
    property bool watcherCooldown: false
    property bool primaryEmpty: true
    property bool primarySensitive: false

    FileView {
        id: engine
        path: root.directory + "engine.lua"
        blockLoading: true
    }

    function configuredSettings() {
        if (widgetSettings && typeof widgetSettings === "object") return widgetSettings
        const cfg = shell && shell.barConfig ? shell.barConfig : null
        const layout = cfg && cfg.layout ? cfg.layout : null
        const pools = layout
            ? [layout.left, layout.centerBegin, layout.center, layout.centerEnd, layout.right, layout.tray]
            : []
        for (const list of pools) {
            if (!Array.isArray(list)) continue
            for (const entry of list) {
                if (entry && entry.id === pluginId) return entry
            }
        }
        return ({})
    }

    function sanitizeClass(raw) {
        const cleaned = String(raw || "").replace(/[\x00-\x1f\x7f]/g, "").trim().slice(0, 128)
        if (!cleaned || cleaned === "org.quickshell" || cleaned === "hoverpop") return ""
        return cleaned
    }

    function parseExclusions(csv) {
        const out = []
        for (const part of String(csv || "").split(/[,\r\n]+/)) {
            const item = part.replace(/[\x00-\x1f\x7f]/g, "").trim()
            if (item && item.length <= 128) out.push(item)
            if (out.length >= 128) break
        }
        return out
    }

    function wildcardMatch(text, pattern) {
        const escaped = pattern.toLowerCase().replace(/[.+?^${}()|[\]\\]/g, "\\$&").replace(/\*/g, ".*")
        return new RegExp("^" + escaped + "$").test(text.toLowerCase())
    }

    function matchingExclusion(appClass, csv) {
        const cls = sanitizeClass(appClass)
        if (!cls) return ""
        for (const pat of parseExclusions(csv)) {
            if (wildcardMatch(cls, pat)) return pat
        }
        return ""
    }

    function isAppExcluded(appClass, csv) {
        return matchingExclusion(appClass, csv).length > 0
    }

    function toggleAppExclusion(appClass, csv) {
        const cls = sanitizeClass(appClass)
        if (!cls) return String(csv || "")
        const matched = matchingExclusion(cls, csv)
        const list = parseExclusions(csv)
        if (matched) {
            const target = matched.toLowerCase()
            return list.filter(pat => pat.toLowerCase() !== target).join(",")
        }
        list.push(cls)
        return list.join(",")
    }

    function utf8Hex(text) {
        const str = String(text || "")
        let hex = ""
        for (let i = 0; i < str.length; i++) {
            let cp = str.codePointAt(i)
            if (cp > 0xffff) i++
            if (cp < 0x80) {
                hex += cp.toString(16).padStart(2, "0")
            } else if (cp < 0x800) {
                hex += (0xc0 | (cp >> 6)).toString(16).padStart(2, "0")
                hex += (0x80 | (cp & 0x3f)).toString(16).padStart(2, "0")
            } else if (cp < 0x10000) {
                hex += (0xe0 | (cp >> 12)).toString(16).padStart(2, "0")
                hex += (0x80 | ((cp >> 6) & 0x3f)).toString(16).padStart(2, "0")
                hex += (0x80 | (cp & 0x3f)).toString(16).padStart(2, "0")
            } else {
                hex += (0xf0 | (cp >> 18)).toString(16).padStart(2, "0")
                hex += (0x80 | ((cp >> 12) & 0x3f)).toString(16).padStart(2, "0")
                hex += (0x80 | ((cp >> 6) & 0x3f)).toString(16).padStart(2, "0")
                hex += (0x80 | (cp & 0x3f)).toString(16).padStart(2, "0")
            }
        }
        return hex
    }

    function updateSettings(patch) {
        const base = configuredSettings()
        const next = { id: pluginId }
        for (const key in base) next[key] = base[key]
        next.disableInFullscreen = disableInFullscreen
        next.excludedApps = excludedApps
        for (const key in patch) next[key] = patch[key]
        widgetSettings = next
        const target = hostBar && hostBar.shell && typeof hostBar.shell.updateEntryInline === "function"
            ? hostBar.shell
            : shell && typeof shell.updateEntryInline === "function" ? shell : null
        if (target) target.updateEntryInline(pluginId, next)
        syncConfig()
    }

    function setDisableInFullscreen(value) {
        updateSettings({ disableInFullscreen: !!value })
    }

    function toggleCurrentAppExcluded() {
        const cls = sanitizeClass(activeAppClass)
        if (!cls) return
        const next = toggleAppExclusion(cls, excludedApps)
        if (next !== excludedApps) updateSettings({ excludedApps: next })
    }

    // Only validated numeric or hex arguments generated here may enter Lua source.
    function evaluate(code) {
        Quickshell.execDetached(["/usr/bin/timeout", "2", "/usr/bin/hyprctl", "eval", code])
    }

    function callEngine(method, args) {
        if (!instance || !args.every(Number.isSafeInteger)) return
        evaluate("local s=__chadhs_hoverpop; local e=s and s.current; if e and e.id=="
                 + instance + " then e." + method + "(" + args.join(",") + ") end")
    }

    function encodedExclusions(csv) {
        const commaHex = "2c"
        let hex = ""
        for (const pat of parseExclusions(csv)) {
            const partHex = utf8Hex(pat)
            if (!/^[0-9a-f]+$/.test(partHex)) continue
            const next = hex ? hex + commaHex + partHex : partHex
            if (next.length > 8192) break
            hex = next
        }
        return hex
    }

    function syncConfig() {
        if (!active || !instance) return
        const flag = disableInFullscreen ? 1 : 0
        const hex = encodedExclusions(excludedApps)
        if (!/^[0-9a-f]*$/.test(hex) || hex.length > 8192) return
        evaluate("local s=__chadhs_hoverpop; local e=s and s.current; if e and e.id=="
                 + instance + " then e.configure(" + flag + ",\"" + hex + "\") end")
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

    function seedActiveWindow() {
        if (!active || activeProbe.running) return
        activeProbe.running = true
    }

    Process {
        id: activeProbe
        command: ["/usr/bin/timeout", "2", "/usr/bin/bash", "-o", "pipefail", "-c",
                  "/usr/bin/hyprctl -j activewindow | /usr/bin/jq -r '.class // empty'"]
        stdout: StdioCollector { id: activeClassOut }
        onExited: (code, status) => {
            if (code !== 0) return
            const cls = root.sanitizeClass(activeClassOut.text)
            if (cls) root.activeAppClass = cls
        }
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

    // Watch Wayland PRIMARY selection change notifications without reading text.
    Process {
        id: watcher
        running: root.active && !root.watcherCooldown
        command: ["/usr/bin/setpriv", "--pdeathsig", "TERM", "/usr/bin/wl-paste",
                  "--primary", "--watch", "/usr/bin/sh", "-c",
                  "printf '%s\\n' \"${CLIPBOARD_STATE:-data}\""]
        stdout: SplitParser {
            onRead: data => root.onPrimaryEvent(String(data))
        }
        stderr: SplitParser { onRead: data => {} }
        onStarted: {
            root.watcherStartedAt = Date.now()
            watcherRestart.stop()
        }
        onExited: {
            if (root.active) {
                root.watcherCooldown = true
                watcherRestart.restart()
            }
        }
    }

    Timer {
        id: watcherRestart
        interval: 1500
        onTriggered: root.watcherCooldown = false
    }

    function deactivate() {
        ack.stop()
        restart.stop()
        heartbeat.stop()
        watcherRestart.stop()
        watcherCooldown = false
        dismiss()
        callEngine("stop", [])
        instance = ""
    }

    function quit() {
        stopped = true
    }

    onActiveChanged: {
        if (active) {
            retries = 0
            restart.restart()
            seedActiveWindow()
        } else {
            deactivate()
        }
    }
    onDisableInFullscreenChanged: syncConfig()
    onExcludedAppsChanged: syncConfig()
    Component.onDestruction: deactivate()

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
    Timer { id: settle; interval: 80; onTriggered: root.onSettle() }
    Timer { id: deadline; onTriggered: root.dismiss() }

    Popup {
        id: popup
        onChosen: root.copy()
    }

    Component {
        id: readerComponent
        Process {
            id: proc
            required property int ticket
            property string buffer: ""
            property bool overflow: false
            command: ["/usr/bin/setpriv", "--pdeathsig", "KILL", "/usr/bin/sh", "-c",
                      "types=$(/usr/bin/timeout 1 /usr/bin/wl-paste --primary --list-types 2>/dev/null) || exit 1\n" +
                      "printf '%s\\n' \"$types\" | /usr/bin/grep -iq '^x-kde-passwordmanagerhint$' && exit 1\n" +
                      "for t in 'text/plain;charset=utf-8' 'text/plain' 'UTF8_STRING' 'STRING' 'TEXT'; do\n" +
                      "  matched=$(printf '%s\\n' \"$types\" | /usr/bin/grep -Fixm1 \"$t\") || true\n" +
                      "  if [ -n \"$matched\" ]; then\n" +
                      "    exec /usr/bin/wl-paste --primary --no-newline --type \"$matched\"\n" +
                      "  fi\n" +
                      "done\n" +
                      "exit 1"]
            stdout: SplitParser {
                splitMarker: ""
                onRead: chunk => {
                    if (proc.overflow) return
                    const piece = String(chunk)
                    if (proc.buffer.length + piece.length > root.maxSelectionChars) {
                        proc.overflow = true
                        proc.buffer = ""
                        proc.signal(9)
                        return
                    }
                    proc.buffer += piece
                }
            }
            stderr: SplitParser { onRead: data => {} }
            onExited: (code, status) => {
                root.onReadFinished(proc, code, proc.overflow, proc.buffer)
                proc.buffer = ""
                proc.destroy()
            }
        }
    }

    Component {
        id: copierComponent
        Process {
            id: proc
            required property string payload
            stdinEnabled: true
            command: ["/usr/bin/wl-copy", "--type", "text/plain;charset=utf-8"]
            onStarted: {
                proc.write(proc.payload)
                proc.payload = ""
                proc.stdinEnabled = false
            }
            onExited: proc.destroy()
        }
    }

    function dismiss() {
        generation++
        settle.stop()
        deadline.stop()
        popup.visible = false
        phase = "idle"
        snapshot = ""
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

    function hasFreshSelection() {
        if (primarySensitive || primaryEmpty) return false
        if (selectionSerial > baselineSerial) return true
        return selectionSerial > lastConsumedSerial
            && lastSelectionAt > 0
            && lastSelectionAt >= pressAt - 80
    }

    function onPrimaryEvent(raw) {
        if (!active) return
        const state = String(raw || "").trim().toLowerCase()
        if (!state) return
        if (state === "nil" || state === "clear" || state === "sensitive") {
            primaryEmpty = true
            primarySensitive = (state === "sensitive")
            if (phase === "visible" || phase === "reading" || phase === "arming" || phase === "confirming") {
                dismiss()
            }
            return
        }
        primaryEmpty = false
        primarySensitive = false
        const now = Date.now()
        // Ignore the initial state emission right after the watcher starts.
        if (now - watcherStartedAt < 80 && !gesture) return
        selectionSerial++
        lastSelectionAt = now
        if (phase === "waiting") {
            readPrimary()
        } else if (phase === "visible" || phase === "arming" || phase === "confirming") {
            dismiss()
        }
    }

    function receive(data) {
        if (!active || !instance || data.length > 512) return
        const f = data.split("|")
        if (f[0] !== "hoverpop" || f[1] !== instance) return
        if (f[2] === "ready") {
            ack.stop()
            retries = 0
            heartbeat.restart()
            if (f[3] === "0" && f[4] === "installed") {
                syncConfig()
                auditBindings()
            }
            return
        }
        const serial = Number(f[3])
        if (!Number.isSafeInteger(serial) || serial < 1) return
        if (f[2] === "press" && f.length === 5) {
            dismiss()
            const isMulti = f[4] === "1"
            if (!isMulti || !pressIsChain) {
                baselineSerial = selectionSerial
                pressAt = Date.now()
            }
            pressIsChain = true
            return
        }
        if (f[2] === "inspect" && f.length === 16 && ["click", "drag", "extend"].includes(f[15])) {
            dismiss()
            const values = f.slice(5, 15).map(Number)
            if (!values.every(Number.isFinite)) return
            const [mx, my, scale, pid, ox, oy, sx, sy, x, y] = values
            const screen = Quickshell.screens.find(s => s.name === f[4])
            if (!screen || scale < 0.25 || scale > 8 || !Number.isSafeInteger(pid) || pid < 1) return
            gesture = {serial, screen, mx, my, x, y, pid, scale, ox, oy, sx, sy, kind: f[15], selectionSerial: 0}
            phase = "settling"
            settle.restart()
        } else if (gesture && gesture.serial === serial) {
            if (f[2] === "cancel") dismiss()
            else if (f[2] === "armed" && phase === "arming") {
                popup.visible = true
                waitFor("visible", 5000)
            } else if (f[2] === "commit" && phase === "confirming") {
                publishCopy()
            }
        }
    }

    function onSettle() {
        if (!gesture || !active || phase !== "settling") return
        if (hasFreshSelection()) {
            readPrimary()
        } else {
            waitFor("waiting", 220)
        }
    }

    function readPrimary() {
        const g = gesture
        if (!g || !active || (phase !== "settling" && phase !== "waiting")) return
        if (!hasFreshSelection()) { dismiss(); return }
        g.selectionSerial = selectionSerial
        lastConsumedSerial = selectionSerial
        waitFor("reading", 500)
        worker = readerComponent.createObject(root, {ticket: generation})
        if (worker) worker.running = true
        else dismiss()
    }

    function onReadFinished(proc, code, overflow, text) {
        if (proc !== worker) return
        worker = null
        if (proc.ticket !== generation || !active || !gesture || phase !== "reading") return
        if (code !== 0 || overflow || primarySensitive || primaryEmpty
            || selectionSerial !== gesture.selectionSerial
            || !text || !text.trim().length) {
            dismiss()
            return
        }
        const g = gesture
        const w = popup.buttonWidth, h = popup.buttonHeight
        const position = Placement.place(g, g.screen, [0, 0, 0, 0], w, h, hostBar)
        if (!position) { dismiss(); return }
        snapshot = text
        popup.screen = g.screen
        popup.localX = position.x
        popup.localY = position.y
        waitFor("arming", 350)
        callEngine("confirm", [g.serial, Math.round(g.mx + position.x), Math.round(g.my + position.y), w, h])
    }

    function copy() {
        if (phase !== "visible" || !active || !gesture || !snapshot) return
        if (selectionSerial !== gesture.selectionSerial || primarySensitive || primaryEmpty) {
            dismiss()
            return
        }
        popup.visible = false
        waitFor("confirming", 250)
        callEngine("confirm", [gesture.serial])
    }

    function publishCopy() {
        if (phase !== "confirming" || !active || !gesture || !snapshot
            || selectionSerial !== gesture.selectionSerial || primarySensitive || primaryEmpty) {
            dismiss()
            return
        }
        const text = snapshot
        dismiss()
        const proc = copierComponent.createObject(root, {payload: text})
        if (proc) proc.running = true
    }

    function route(name, data) {
        if (name === "custom") {
            if (data.startsWith("omapop|ready|")) auditBindings()
            else receive(data)
        } else if (name === "activewindow") {
            const comma = data.indexOf(",")
            const cls = sanitizeClass(comma >= 0 ? data.slice(0, comma) : data)
            if (cls) activeAppClass = cls
        } else if (name === "configreloaded") {
            deactivate()
            retries = 0
            if (active) restart.restart()
        } else if (name === "openlayer" && data !== "hoverpop" && data !== "omapop") {
            dismiss()
        } else if (["activewindowv2", "workspace", "workspacev2", "focusedmon", "focusedmonv2",
                    "monitorremoved", "movewindowv2", "activespecial", "activespecialv2",
                    "fullscreen", "closewindow"].includes(name)) {
            pressIsChain = false
            dismiss()
        }
    }

    Connections {
        target: Hyprland
        function onRawEvent(event) { root.route(event.name, String(event.data)) }
        function onActiveToplevelChanged() {
            root.pressIsChain = false
            root.dismiss()
        }
    }
}
