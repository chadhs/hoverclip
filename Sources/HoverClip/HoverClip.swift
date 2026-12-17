import AppKit
import ApplicationServices

@main
@MainActor
final class HoverClip: NSObject, NSApplicationDelegate {
    private var statusItem: NSStatusItem!
    private let launchAtLogin = LaunchAtLogin()
    private let panel = ActionPanel()
    private let reader = DispatchQueue(label: "HoverClip.selection", qos: .userInitiated)
    private var permissionTimer: Timer?
    private var mouseMonitor: Any?
    private var keyMonitor: Any?
    private var mouseDown: CGPoint?
    private var generation = 0
    private var current: Selection?
    private var link: URL?
    private var expiry: Timer?

    static func main() {
        let app = NSApplication.shared
        let delegate = HoverClip()
        app.setActivationPolicy(.accessory)
        app.delegate = delegate
        withExtendedLifetime(delegate) { app.run() }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem.button?.image = .hoverClip
        statusItem.button?.toolTip = "HoverClip"
        panel.onAction = { [weak self] in self?.perform($0) }
        let center = NSWorkspace.shared.notificationCenter
        for name in [NSWorkspace.didActivateApplicationNotification,
                     NSWorkspace.activeSpaceDidChangeNotification, NSWorkspace.willSleepNotification] {
            center.addObserver(self, selector: #selector(dismiss), name: name, object: nil)
        }
        checkPermission()
    }

    private func checkPermission() {
        let menu = NSMenu()
        if AXIsProcessTrusted() {
            permissionTimer?.invalidate()
            permissionTimer = nil
            mouseMonitor = NSEvent.addGlobalMonitorForEvents(
                matching: [.leftMouseDown, .leftMouseUp, .rightMouseDown, .otherMouseDown, .scrollWheel]
            ) { [weak self] event in self?.handle(event) }
        } else {
            menu.addItem(withTitle: "Enable Accessibility…", action: #selector(openSettings),
                         keyEquivalent: "").target = self
            menu.addItem(.separator())
            let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true]
            _ = AXIsProcessTrustedWithOptions(options as CFDictionary)
            permissionTimer = Timer.scheduledTimer(timeInterval: 2, target: self,
                selector: #selector(permissionChanged), userInfo: nil, repeats: true)
        }
        menu.addItem(launchAtLogin.makeMenuItem())
        menu.addItem(.separator())
        menu.addItem(withTitle: "Quit HoverClip", action: #selector(NSApplication.terminate(_:)),
                     keyEquivalent: "q")
        statusItem.menu = menu
    }

    @objc private func permissionChanged() {
        if AXIsProcessTrusted() { checkPermission() }
    }

    @objc private func openSettings() {
        let path = "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility"
        if let url = URL(string: path) { NSWorkspace.shared.open(url) }
    }

    private func handle(_ event: NSEvent) {
        let pointer = NSEvent.mouseLocation
        switch event.type {
        case .leftMouseDown:
            dismiss()
            mouseDown = pointer
        case .leftMouseUp:
            guard let start = mouseDown else { return }
            mouseDown = nil
            guard event.clickCount >= 2 || event.modifierFlags.contains(.shift) ||
                    hypot(start.x - pointer.x, start.y - pointer.y) >= 3,
                  let pid = NSWorkspace.shared.frontmostApplication?.processIdentifier else { return }
            inspect(pid: pid, start: start, pointer: pointer)
        default:
            mouseDown = nil
            dismiss()
        }
    }

    private func inspect(pid: pid_t, start: CGPoint, pointer: CGPoint) {
        dismiss()
        let request = generation
        // Observe only that a key was pressed while a selection is pending or visible.
        keyMonitor = NSEvent.addGlobalMonitorForEvents(matching: .keyDown) { [weak self] _ in self?.dismiss() }
        DispatchQueue.main.asyncAfter(deadline: .now() + .milliseconds(80)) { [weak self] in
            guard let self, generation == request else { return }
            reader.async {
                let selection = Selection.read(pid: pid)
                let url = selection.flatMap { WebActions.firstLink(in: $0.text) }
                DispatchQueue.main.async {
                    guard self.generation == request else { return }
                    guard let selection, NSWorkspace.shared.frontmostApplication?.processIdentifier == pid
                    else { self.dismiss(); return }
                    guard let primary = NSScreen.screens.first else { self.dismiss(); return }
                    let bounds = selection.bounds.map { Placement.appKitRect($0, primaryTop: primary.frame.maxY) }
                    guard Placement.matchesGesture(selection: bounds, start: start, end: pointer)
                    else { self.dismiss(); return }
                    self.current = selection
                    self.link = url
                    self.panel.present(hasLink: url != nil, pointer: pointer, bounds: bounds)
                    self.expiry = Timer.scheduledTimer(timeInterval: 5, target: self,
                        selector: #selector(self.dismiss), userInfo: nil, repeats: false)
                }
            }
        }
    }

    private func perform(_ action: Action) {
        guard let selection = current else { return }
        let url = link
        // Stop the timeout at the click. New input can still cancel the AX check.
        hidePanel()
        let request = generation
        reader.async {
            let valid = selection.isCurrent()
            DispatchQueue.main.async {
                guard self.generation == request else { return }
                self.dismiss()
                guard valid, NSWorkspace.shared.frontmostApplication?.processIdentifier == selection.pid
                else { return }
                switch action {
                case .link:
                    if let url { NSWorkspace.shared.open(url) }
                case .search:
                    if let search = WebActions.search(selection.text) { NSWorkspace.shared.open(search) }
                case .cut, .copy, .paste:
                    selection.send(action)
                }
            }
        }
    }

    @objc private func dismiss() {
        generation += 1
        if let keyMonitor { NSEvent.removeMonitor(keyMonitor) }
        keyMonitor = nil
        current = nil
        link = nil
        hidePanel()
    }

    private func hidePanel() {
        expiry?.invalidate()
        expiry = nil
        if panel.isVisible { panel.orderOut(nil) }
    }
}
