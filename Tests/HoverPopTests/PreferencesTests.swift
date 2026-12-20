import AppKit
import XCTest
@testable import HoverPop

final class PreferencesTests: XCTestCase {
    @MainActor
    private func withDefaults(_ body: (UserDefaults) -> Void) {
        let name = "HoverPopTests.\(UUID().uuidString)"
        let defaults = UserDefaults(suiteName: name)!
        defer { defaults.removePersistentDomain(forName: name) }
        body(defaults)
    }

    @MainActor
    func testPreferencesSurviveRelaunch() {
        withDefaults { defaults in
            let original = Preferences(defaults: defaults)
            XCTAssertEqual(original.order, Action.allCases)
            XCTAssertEqual(original.theme, .dark)
            XCTAssertEqual(original.engine, .google)
            original.move(.search, by: -1)
            original.disabled.insert(.paste)
            original.excluded.insert("com.apple.TextEdit")
            original.engine = .custom
            original.customURL = "https://example.com/search?q=***"
            original.theme = .automatic

            let restored = Preferences(defaults: defaults)
            XCTAssertEqual(restored.visibleActions(linkCount: 2), [.search, .link, .cut, .copy])
            XCTAssertEqual(restored.visibleActions(linkCount: 0), [.search, .cut, .copy])
            XCTAssertFalse(restored.allows("com.apple.TextEdit"))
            XCTAssertTrue(restored.allows("com.apple.Safari"))
            XCTAssertEqual(restored.engine, .custom)
            XCTAssertEqual(restored.customURL, original.customURL)
            XCTAssertEqual(restored.theme, .automatic)
            restored.excluded.remove("com.apple.TextEdit")
            restored.disabled.remove(.paste)
            let reopened = Preferences(defaults: defaults)
            XCTAssertTrue(reopened.allows("com.apple.TextEdit"))
            XCTAssertEqual(reopened.visibleActions(linkCount: 0).last, .paste)
        }
    }

    @MainActor
    func testRecoverPartialOrderAndSuppressEmptyPanel() {
        withDefaults { defaults in
            defaults.set(["copy", "obsolete", "copy"], forKey: "actionOrder")
            let prefs = Preferences(defaults: defaults)
            prefs.move(.copy, by: -1)
            prefs.move(.paste, by: 1)
            XCTAssertEqual(prefs.order, [.copy, .link, .search, .cut, .paste])
            prefs.disabled = Set(Action.allCases)
            XCTAssertFalse(prefs.allows(nil))
            prefs.disabled.remove(.link)
            XCTAssertTrue(prefs.visibleActions(linkCount: 0).isEmpty)
            prefs.disabled.remove(.search)
            prefs.engine = .custom
            XCTAssertEqual(prefs.visibleActions(linkCount: 2), [.link])
        }
    }

    func testMultipleLinksKeepOrderAndSkipDuplicatesAndOtherSchemes() {
        let text = "See example.org, (https://example.net/a%20b).\nhttps://example.org ftp://foo.com a@b.com"
        XCTAssertEqual(WebActions.links(in: text).map(\.absoluteString),
                       ["https://example.org", "https://example.net/a%20b"])
    }

    func testOpeningLargeBatchesRequiresConfirmationBeforeAnyURLIsOpened() {
        let urls = (1...6).map { URL(string: "https://example.org/\($0)")! }
        var opened = [URL]()
        WebActions.openLinks(urls, confirm: { _ in false }) { opened.append($0) }
        XCTAssertTrue(opened.isEmpty)
        WebActions.openLinks(urls, confirm: { $0 == 6 }) { opened.append($0) }
        XCTAssertEqual(opened, urls)
        opened.removeAll()
        WebActions.openLinks(Array(urls.prefix(5)), confirm: { _ in false }) { opened.append($0) }
        XCTAssertEqual(opened, Array(urls.prefix(5)))
    }

    func testProvidersEncodeQueriesAndRejectInvalidTemplates() {
        for engine in SearchEngine.allCases where engine != .custom {
            XCTAssertTrue(WebActions.search("a+b &", engine: engine)?.absoluteString.hasSuffix("a%2Bb%20%26") == true)
        }
        XCTAssertEqual(WebActions.search("cat/dog", engine: .custom,
                                         customURL: "https://example.com/***?lang=en")?.absoluteString,
                       "https://example.com/cat%2Fdog?lang=en")
        for template in ["http://example.org/***", "https://example.org", "https://***.org/",
                         "https://a:b@example.org/***", "https://example.org/***?q=***"] {
            XCTAssertNil(WebActions.search("hello", engine: .custom, customURL: template))
        }
    }

    @MainActor
    func testToolbarUsesRequestedOrderLabelsAndAppearance() {
        _ = NSApplication.shared
        let panel = ActionPanel()
        for theme in ToolbarAppearance.allCases {
            let size = panel.prepare(actions: [.copy, .search, .link], engine: .bing, linkCount: 3, theme: theme)
            panel.setContentSize(size)
            XCTAssertEqual(panel.appearance?.name, theme.appearance?.name)
            let buttons = panel.contentView!.subviews.compactMap { $0 as? NSButton }
                .filter { !$0.isHidden }.sorted { $0.frame.minX < $1.frame.minX }
            XCTAssertEqual(buttons.map { $0.accessibilityLabel() }, ["Copy", "Search Bing", "Open 3 links"])
        }
    }
}
