import AppKit
import ServiceManagement
import XCTest
@testable import HoverClip

private final class TestLoginItem: LoginItemService {
    var status = SMAppService.Status.notRegistered
    var needsApproval = false
    var requests = [Bool]()

    func register() throws {
        requests.append(true)
        status = needsApproval ? .requiresApproval : .enabled
    }

    func unregister() throws {
        requests.append(false)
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
