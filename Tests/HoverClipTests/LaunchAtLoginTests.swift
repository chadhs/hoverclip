import AppKit
import ServiceManagement
import XCTest
@testable import HoverClip

private final class TestLoginItem: LoginItemService {
    var status = SMAppService.Status.notRegistered
    var needsApproval = false
    var failure: Error?
    var requests = [Bool]()

    func register() throws {
        requests.append(true)
        if needsApproval { status = .requiresApproval }
        if let failure { throw failure }
        if !needsApproval { status = .enabled }
    }

    func unregister() throws {
        requests.append(false)
        if let failure { throw failure }
        status = .notRegistered
    }
}

final class LaunchAtLoginTests: XCTestCase {
    @MainActor
    func testRegistrationIsOptInAndReversible() {
        _ = NSApplication.shared
        let service = TestLoginItem()
        let controller = LaunchAtLogin(service: service, openSettings: { XCTFail("Unexpected approval request") })
        let item = controller.makeMenuItem()
        let menu = NSMenu()
        menu.addItem(item)
        menu.update()
        XCTAssertEqual(item.title, "Launch at Login")
        XCTAssertEqual(item.state, .off)
        XCTAssertTrue(service.requests.isEmpty)

        menu.performActionForItem(at: 0)
        XCTAssertEqual(item.state, .on)
        menu.performActionForItem(at: 0)
        XCTAssertEqual(item.state, .off)
        XCTAssertEqual(service.requests, [true, false])
    }

    @MainActor
    func testMenuReflectsChangesInSystemSettings() {
        _ = NSApplication.shared
        let service = TestLoginItem()
        let controller = LaunchAtLogin(service: service, openSettings: { XCTFail("Unexpected approval request") })
        let item = controller.makeMenuItem()
        let menu = NSMenu()
        menu.addItem(item)

        service.status = .enabled
        menu.update()
        XCTAssertEqual(item.state, .on)
        service.status = .notRegistered
        menu.update()
        XCTAssertEqual(item.state, .off)
        XCTAssertTrue(service.requests.isEmpty)
    }

    @MainActor
    func testFailedChangesPreserveCheckmarkAndOfferLoginItems() {
        _ = NSApplication.shared
        for enabled in [false, true] {
            let service = TestLoginItem()
            service.status = enabled ? .enabled : .notRegistered
            service.failure = NSError(domain: "HoverClipTests", code: 1,
                                      userInfo: [NSLocalizedDescriptionKey: "Login item failed"])
            var alerts = [String]()
            var opened = 0
            let controller = LaunchAtLogin(service: service, openSettings: { opened += 1 }, presentAlert: { alert in
                alerts.append(alert.informativeText)
                XCTAssertEqual(alert.buttons.map(\.title), ["OK", "Open Login Items…"])
                XCTAssertEqual(alert.window.level, .modalPanel)
                XCTAssertTrue(alert.window.collectionBehavior.contains([.moveToActiveSpace, .fullScreenAuxiliary]))
                return enabled ? .alertSecondButtonReturn : .alertFirstButtonReturn
            })
            let item = controller.makeMenuItem()
            let menu = NSMenu()
            menu.addItem(item)
            menu.performActionForItem(at: 0)

            XCTAssertEqual(service.requests, [!enabled])
            XCTAssertEqual(item.state, enabled ? .on : .off)
            XCTAssertEqual(alerts, ["Login item failed"])
            XCTAssertEqual(opened, enabled ? 1 : 0)
        }
    }

    @MainActor
    func testRegistrationErrorWithPendingApprovalOpensSettingsInsteadOfAnAlert() {
        _ = NSApplication.shared
        let service = TestLoginItem()
        service.needsApproval = true
        service.failure = NSError(domain: "HoverClipTests", code: 2)
        var opened = 0
        let controller = LaunchAtLogin(service: service, openSettings: { opened += 1 }, presentAlert: { _ in
            XCTFail("Pending approval should open Login Items")
            return .alertFirstButtonReturn
        })
        let item = controller.makeMenuItem()
        let menu = NSMenu()
        menu.addItem(item)
        menu.performActionForItem(at: 0)

        XCTAssertEqual(opened, 1)
        XCTAssertEqual(item.state, .off)
        XCTAssertTrue(item.title.contains("Approval Required"))
    }

    @MainActor
    func testPendingApprovalOpensSettingsWithoutRegisteringTwice() {
        _ = NSApplication.shared
        let service = TestLoginItem()
        service.needsApproval = true
        var opened = 0
        let controller = LaunchAtLogin(service: service, openSettings: { opened += 1 })
        let item = controller.makeMenuItem()
        let menu = NSMenu()
        menu.addItem(item)

        menu.performActionForItem(at: 0)
        XCTAssertEqual(opened, 1)
        XCTAssertEqual(item.state, .off)
        XCTAssertTrue(item.title.contains("Approval Required"))
        menu.performActionForItem(at: 0)
        XCTAssertEqual(opened, 2)
        XCTAssertEqual(service.requests, [true])

        service.status = .enabled
        menu.update()
        XCTAssertEqual(item.title, "Launch at Login")
        XCTAssertEqual(item.state, .on)
    }
}
