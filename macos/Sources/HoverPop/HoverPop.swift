import AppKit
import ApplicationServices
import Combine

@main
@MainActor
final class HoverPop: NSObject, NSApplicationDelegate {
    private var statusItem: NSStatusItem!
    private let launchAtLogin = LaunchAtLogin()
    private let panel = ActionPanel()
    private let reader = DispatchQueue(label: "HoverPop.selection", qos: .userInitiated)
    private var permissionTimer: Timer?
    private var mouseMonitor: Any?
    private var keyMonitor: Any?
    private var mouseDown: CGPoint?
    private var generation = 0
    private var current: Selection?
    private var links = [URL]()
    private let preferences = Preferences()
    private var preferenceChanges: AnyCancellable?
    private lazy var settings = SettingsWindow(preferences: preferences)
    private var expiry: Timer?

    static func main() {
        let app = NSApplication.shared
        let delegate = HoverPop()
        app.setActivationPolicy(.accessory)
        app.delegate = delegate
        withExtendedLifetime(delegate) { app.run() }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem.button?.image = .hoverPop
        statusItem.button?.toolTip = "HoverPop"
        panel.onAction = { [weak self] in self?.perform($0) }
        preferenceChanges = preferences.objectWillChange.sink { [weak self] _ in self?.dismiss() }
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
        menu.addItem(withTitle: "Settings…", action: #selector(showSettings),
                     keyEquivalent: ",").target = self
        menu.addItem(launchAtLogin.makeMenuItem())
        menu.addItem(.separator())
        menu.addItem(withTitle: "Quit HoverPop", action: #selector(NSApplication.terminate(_:)),
                     keyEquivalent: "q")
        statusItem.menu = menu
    }

    @objc private func permissionChanged() {
        if AXIsProcessTrusted() { checkPermission() }
    }

    @objc private func showSettings() {
        dismiss()
        settings.show()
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
                  let app = NSWorkspace.shared.frontmostApplication,
                  preferences.allows(app.bundleIdentifier) else { return }
            inspect(pid: app.processIdentifier, start: start, pointer: pointer)
        default:
            mouseDown = nil
            dismiss()
        }
    }

    private func inspect(pid: pid_t, start: CGPoint, pointer: CGPoint) {
        dismiss()
        let request = generation
        let detectLinks = !preferences.disabled.contains(.link)
        // Observe only that a key was pressed while a selection is pending or visible.
        keyMonitor = NSEvent.addGlobalMonitorForEvents(matching: .keyDown) { [weak self] _ in self?.dismiss() }
        DispatchQueue.main.asyncAfter(deadline: .now() + .milliseconds(80)) { [weak self] in
            guard let self, generation == request else { return }
            reader.async {
                let selection = Selection.read(pid: pid)
                let urls = detectLinks ? selection.map { WebActions.links(in: $0.text) } ?? [] : []
                DispatchQueue.main.async {
                    guard self.generation == request else { return }
                    guard let selection, NSWorkspace.shared.frontmostApplication?.processIdentifier == pid
                    else { self.dismiss(); return }
                    guard let primary = NSScreen.screens.first else { self.dismiss(); return }
                    let bounds = selection.bounds.map { Placement.appKitRect($0, primaryTop: primary.frame.maxY) }
                    guard Placement.matchesGesture(selection: bounds, start: start, end: pointer)
                    else { self.dismiss(); return }
                    let actions = self.preferences.visibleActions(linkCount: urls.count)
                    guard !actions.isEmpty else { self.dismiss(); return }
                    self.current = selection
                    self.links = urls
                    self.panel.present(actions: actions, engine: self.preferences.engine, linkCount: urls.count,
                                       theme: self.preferences.theme, pointer: pointer, bounds: bounds)
                    self.expiry = Timer.scheduledTimer(timeInterval: 5, target: self,
                        selector: #selector(self.dismiss), userInfo: nil, repeats: false)
                }
            }
        }
    }

    private func perform(_ action: Action) {
        guard let selection = current else { return }
        let urls = links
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
                    WebActions.openLinks(urls, confirm: self.confirmOpenLinks) { NSWorkspace.shared.open($0) }
                case .search:
                    if let search = WebActions.search(selection.text, engine: self.preferences.engine,
                                                      customURL: self.preferences.customURL) {
                        NSWorkspace.shared.open(search)
                    }
                case .cut, .copy, .paste:
                    selection.send(action)
                }
            }
        }
    }

    private func confirmOpenLinks(_ count: Int) -> Bool {
        let alert = NSAlert()
        alert.messageText = "Open \(count) links in your browser?"
        alert.addButton(withTitle: "Cancel")
        alert.addButton(withTitle: "Open All")
        alert.window.level = .modalPanel
        NSApp.activate(ignoringOtherApps: true)
        return alert.runModal() == .alertSecondButtonReturn
    }

    @objc private func dismiss() {
        generation += 1
        if let keyMonitor { NSEvent.removeMonitor(keyMonitor) }
        keyMonitor = nil
        current = nil
        links = []
        hidePanel()
    }

    private func hidePanel() {
        expiry?.invalidate()
        expiry = nil
        if panel.isVisible { panel.orderOut(nil) }
    }
}
