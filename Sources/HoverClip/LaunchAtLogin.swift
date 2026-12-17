import AppKit
import ServiceManagement

protocol LoginItemService {
    var status: SMAppService.Status { get }
    func register() throws
    func unregister() throws
}

extension SMAppService: LoginItemService {}

@MainActor
final class LaunchAtLogin: NSObject, NSMenuItemValidation {
    private let service: LoginItemService
    private let openSettings: () -> Void
    private let presentAlert: (NSAlert) -> NSApplication.ModalResponse

    init(service: LoginItemService = SMAppService.mainApp,
         openSettings: @escaping () -> Void = SMAppService.openSystemSettingsLoginItems,
         presentAlert: ((NSAlert) -> NSApplication.ModalResponse)? = nil) {
        self.service = service
        self.openSettings = openSettings
        self.presentAlert = presentAlert ?? Self.showAlert
    }

    func makeMenuItem() -> NSMenuItem {
        let item = NSMenuItem(title: "Launch at Login", action: #selector(toggle(_:)), keyEquivalent: "")
        item.target = self
        refresh(item, status: service.status)
        return item
    }

    // AppKit validates the item each time the menu opens. The user can also
    // change this setting while HoverClip runs, including revoking approval.
    func validateMenuItem(_ menuItem: NSMenuItem) -> Bool {
        refresh(menuItem, status: service.status)
        return true
    }

    private func refresh(_ item: NSMenuItem, status: SMAppService.Status) {
        item.state = status == .enabled ? .on : .off
        item.title = status == .requiresApproval ? "Launch at Login (Approval Required)…" : "Launch at Login"
    }

    @objc private func toggle(_ item: NSMenuItem) {
        let previous = service.status
        var failure: Error?
        do {
            if previous == .enabled {
                try service.unregister()
            } else if previous != .requiresApproval {
                try service.register()
            }
        } catch {
            failure = error
        }

        // Registration can request approval even when it reports an error.
        let current = service.status
        refresh(item, status: current)
        if current == .requiresApproval {
            openSettings()
        } else if let failure {
            let alert = NSAlert()
            alert.messageText = "Couldn’t change Launch at Login"
            alert.informativeText = failure.localizedDescription
            alert.addButton(withTitle: "OK")
            alert.addButton(withTitle: "Open Login Items…")
            alert.window.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary]
            alert.window.level = .modalPanel
            if presentAlert(alert) == .alertSecondButtonReturn { openSettings() }
        }
    }

    private static func showAlert(_ alert: NSAlert) -> NSApplication.ModalResponse {
        // A status menu can invoke us while another app still has focus.
        if #available(macOS 14, *) {
            NSApp.activate()
        } else {
            NSApp.activate(ignoringOtherApps: true)
        }
        return alert.runModal()
    }
}
