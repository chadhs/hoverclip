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

    func testBrowserPositionSurvivesReflowButRejectsIdenticalTextElsewhere() throws {
        func read(_ marker: String?, text: String = "same words", y: CGFloat? = nil) throws -> Selection.Content {
            try XCTUnwrap(Selection.readContent(includeBounds: y != nil, attribute: { name in
                switch name {
                case kAXSelectedTextAttribute: return text as CFString
                case "AXSelectedTextMarkerRange": return marker.map { $0 as CFString }
                default: return nil
                }
            }, parameterized: { name, _ in
                guard let y else {
                    XCTFail("Revalidation should not request screen coordinates")
                    return nil
                }
                XCTAssertEqual(name, "AXBoundsForTextMarkerRange")
                var rect = CGRect(x: 20, y: y, width: 80, height: 16)
                return AXValueCreate(.cgRect, &rect)
            }))
        }

        let original = try read("first", y: 20)
        XCTAssertTrue(original.matches(try read("first")))
        XCTAssertTrue(original.matches(try read("first", y: 100)))
        XCTAssertFalse(original.matches(try read("second", y: 20)))
        XCTAssertFalse(original.matches(try read("second")))
        XCTAssertFalse(original.matches(try read(nil)))
        XCTAssertFalse(original.matches(try read("first", text: "new words")))
    }

    func testNativePositionTakesPrecedenceOverBoundsFallback() throws {
        func read(_ location: Int, includeBounds: Bool) throws -> Selection.Content {
            var range = CFRange(location: location, length: 4)
            return try XCTUnwrap(Selection.readContent(includeBounds: includeBounds, attribute: { name in
                switch name {
                case kAXSelectedTextAttribute: return "word" as CFString
                case kAXSelectedTextRangeAttribute: return AXValueCreate(.cfRange, &range)
                case "AXSelectedTextMarkerRange":
                    XCTAssertTrue(includeBounds)
                    return "geometry only" as CFString
                default: return nil
                }
            }, parameterized: { name, _ in
                XCTAssertTrue(includeBounds)
                guard name == "AXBoundsForTextMarkerRange" else { return nil }
                var rect = CGRect(x: 15, y: 40, width: 80, height: 16)
                return AXValueCreate(.cgRect, &rect)
            }))
        }

        let original = try read(1, includeBounds: true)
        XCTAssertTrue(original.matches(try read(1, includeBounds: false)))
        XCTAssertFalse(original.matches(try read(20, includeBounds: false)))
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
