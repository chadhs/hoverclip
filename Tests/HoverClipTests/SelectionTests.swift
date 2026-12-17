import ApplicationServices
import XCTest
@testable import HoverClip

final class SelectionTests: XCTestCase {
    func testBrowserSuppliesTextButOnlyMarkersHaveBounds() throws {
        let markers = "markers" as CFString
        var rect = CGRect(x: 80, y: 30, width: 180, height: 16)
        let selection = try XCTUnwrap(Selection.readContent(attribute: { name in
            switch name {
            case kAXSelectedTextAttribute: return "example.com" as CFString
            case "AXSelectedTextMarkerRange": return markers
            default: return nil
            }
        }, parameterized: { name, value in
            XCTAssertEqual(name, "AXBoundsForTextMarkerRange")
            XCTAssertTrue(CFEqual(value, markers))
            return AXValueCreate(.cgRect, &rect)
        }))

        XCTAssertEqual(selection.text, "example.com")
        XCTAssertNil(selection.range)
        XCTAssertEqual(selection.bounds, rect)
        XCTAssertFalse(Placement.matchesGesture(selection: selection.bounds,
                                                start: CGPoint(x: 600, y: 200),
                                                end: CGPoint(x: 650, y: 220)))
    }

    func testMarkerTextAndBoundsFallbackWhenRangeHasNoBounds() throws {
        var range = CFRange(location: 16, length: 4)
        var rect = CGRect(x: 400, y: 20, width: 36, height: 16)
        let selection = try XCTUnwrap(Selection.readContent(attribute: { name in
            switch name {
            case kAXSelectedTextRangeAttribute: return AXValueCreate(.cfRange, &range)
            case "AXSelectedTextMarkerRange": return "markers" as CFString
            default: return nil
            }
        }, parameterized: { name, _ in
            switch name {
            case "AXStringForTextMarkerRange": return "link" as CFString
            case "AXBoundsForTextMarkerRange": return AXValueCreate(.cgRect, &rect)
            default: return nil
            }
        }))

        XCTAssertEqual(selection.text, "link")
        XCTAssertEqual(selection.bounds, rect)
        XCTAssertEqual(selection.range?.location, range.location)
    }

    func testNativeRangeDoesNotRequestBrowserMarkers() throws {
        var range = CFRange(location: 1, length: 4)
        var rect = CGRect(x: 100, y: 100, width: 40, height: 20)
        let selection = try XCTUnwrap(Selection.readContent(attribute: { name in
            XCTAssertNotEqual(name, "AXSelectedTextMarkerRange")
            return name == kAXSelectedTextRangeAttribute ? AXValueCreate(.cfRange, &range) : nil
        }, parameterized: { name, _ in
            switch name {
            case kAXStringForRangeParameterizedAttribute: return "word" as CFString
            case kAXBoundsForRangeParameterizedAttribute: return AXValueCreate(.cgRect, &rect)
            default: return nil
            }
        }))

        XCTAssertEqual(selection.text, "word")
        XCTAssertEqual(selection.bounds, rect)
    }

    func testSecureFieldDoesNotRequestTextOrMarkers() {
        let selection = Selection.readContent(attribute: { name in
            XCTAssertEqual(name, kAXSubroleAttribute)
            return kAXSecureTextFieldSubrole as CFString
        }, parameterized: { _, _ in
            XCTFail("Secure fields must be skipped")
            return nil
        })
        XCTAssertNil(selection)
    }
}
