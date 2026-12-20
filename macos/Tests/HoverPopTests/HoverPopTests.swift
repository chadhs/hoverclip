import AppKit
import Carbon.HIToolbox
import XCTest
@testable import HoverPop

final class HoverPopTests: XCTestCase {
    func testCommandKeysFollowLayout() throws {
        let cases = [
            ("US", [kVK_ANSI_X, kVK_ANSI_C, kVK_ANSI_V]),
            ("Dvorak", [kVK_ANSI_B, kVK_ANSI_I, kVK_ANSI_Period]),
            ("DVORAK-QWERTYCMD", [kVK_ANSI_X, kVK_ANSI_C, kVK_ANSI_V])
        ]
        for (layoutName, expected) in cases {
            let filter = [kTISPropertyInputSourceID as String: "com.apple.keylayout." + layoutName]
            let sources = TISCreateInputSourceList(filter as CFDictionary, true).takeRetainedValue() as! [TISInputSource]
            let layout = try XCTUnwrap(sources.first)
            for (action, key) in zip([Action.cut, .copy, .paste], expected) {
                XCTAssertEqual(Shortcut.keyCode(for: action, layout: layout), CGKeyCode(key), layoutName)
            }
        }
    }

    func testWebAddresses() throws {
        let file = try XCTUnwrap(Bundle.module.url(forResource: "links", withExtension: "json"))
        let cases = try JSONDecoder().decode([[String?]].self, from: Data(contentsOf: file))
        for pair in cases {
            let text = try XCTUnwrap(pair[0])
            XCTAssertEqual(WebActions.links(in: text).first?.absoluteString, pair[1], text)
        }
    }

    func testSearchEncodesOneQuery() throws {
        let url = try XCTUnwrap(WebActions.search("  C++ & 猫 / #1 = 10%?\n"))
        XCTAssertEqual(url.absoluteString, "https://www.google.com/search?q=C%2B%2B%20%26%20%E7%8C%AB%20%2F%20%231%20%3D%2010%25%3F")
        XCTAssertNil(WebActions.search("  \n"))
    }

    func testSelectionBoundsOnAnotherScreen() {
        let axRect = CGRect(x: -660, y: 250, width: 100, height: 20)
        let bounds = Placement.appKitRect(axRect, primaryTop: 900)
        let frame = Placement.frame(size: CGSize(width: 200, height: 36),
                                    pointer: CGPoint(x: -561, y: 640), selection: bounds,
                                    visible: CGRect(x: -1280, y: 0, width: 1280, height: 800))
        XCTAssertEqual(frame, CGRect(x: -710, y: 656, width: 200, height: 36))
    }

    func testDraggingElsewhereDoesNotReviveASelection() {
        let selection = CGRect(x: 100, y: 90, width: 50, height: 20)
        let far = CGPoint(x: 600, y: 600)
        let near = CGPoint(x: 155, y: 100)
        XCTAssertFalse(Placement.matchesGesture(selection: selection, start: .zero, end: far))
        XCTAssertTrue(Placement.matchesGesture(selection: selection, start: near, end: far))
        XCTAssertTrue(Placement.matchesGesture(selection: selection, start: far, end: near))
        XCTAssertTrue(Placement.matchesGesture(selection: nil, start: .zero, end: far))
    }

    func testCornersAndInvalidBounds() {
        let visible = CGRect(x: 0, y: 80, width: 1000, height: 720)
        for x in [1, 999] {
            for y in [81, 799] {
                let point = CGPoint(x: x, y: y)
                let frame = Placement.frame(size: CGSize(width: 210, height: 36), pointer: point,
                                            selection: .infinite, visible: visible)
                XCTAssertTrue(visible.contains(frame))
                XCTAssertFalse(frame.contains(point))
                XCTAssertEqual(frame.midY > point.y, y == 81)
            }
        }
    }

    @MainActor
    func testPanelRetainsFocusAndDispatchesOnlyVisibleActions() {
        _ = NSApplication.shared
        let panel = ActionPanel()
        XCTAssertFalse(panel.canBecomeKey)
        XCTAssertFalse(panel.canBecomeMain)
        XCTAssertTrue(panel.styleMask.contains(.nonactivatingPanel))
        var performed = [Action]()
        panel.onAction = { performed.append($0) }
        for hasLink in [true, false, true] {
            let expected = Action.allCases.filter { hasLink || $0 != .link }
            let size = panel.prepare(actions: expected, engine: .google,
                                     linkCount: hasLink ? 1 : 0, theme: .dark)
            panel.setContentSize(size)
            let buttons = panel.contentView!.subviews.compactMap { $0 as? NSButton }.filter { !$0.isHidden }
            XCTAssertEqual(buttons.map { $0.accessibilityLabel() }, expected.map { $0.label(engine: .google, linkCount: 1) })
            for button in buttons {
                XCTAssertTrue(panel.contentView!.bounds.contains(button.frame))
                XCTAssertTrue(button.acceptsFirstMouse(for: nil))
                button.performClick(nil)
            }
            XCTAssertEqual(performed, expected)
            performed.removeAll()
        }
    }
}
