import ApplicationServices
import Foundation

struct Selection {
    let pid: pid_t
    let text: String
    let bounds: CGRect?
    private let element: AXUIElement
    private let range: CFRange?

    // AX calls may block in another app. Run them on the selection queue.
    static func read(pid: pid_t) -> Selection? {
        let app = AXUIElementCreateApplication(pid)
        AXUIElementSetMessagingTimeout(app, 0.25)
        guard let focused = app.attribute(kAXFocusedUIElementAttribute),
              CFGetTypeID(focused) == AXUIElementGetTypeID() else { return nil }
        let element = focused as! AXUIElement
        AXUIElementSetMessagingTimeout(element, 0.25)
        guard let content = readContent(attribute: element.attribute, parameterized: element.parameterized)
        else { return nil }
        return Selection(pid: pid, text: content.text, bounds: content.bounds,
                         element: element, range: content.range)
    }

    static func readContent(
        attribute: (String) -> CFTypeRef?,
        parameterized: (String, CFTypeRef) -> CFTypeRef?
    ) -> (text: String, bounds: CGRect?, range: CFRange?)? {
        guard attribute(kAXSubroleAttribute) as? String != kAXSecureTextFieldSubrole else { return nil }

        var text = attribute(kAXSelectedTextAttribute) as? String
        var bounds: CGRect?
        var range = CFRange()
        let selection = attribute(kAXSelectedTextRangeAttribute)
        let hasRange = selection.map {
            CFGetTypeID($0) == AXValueGetTypeID() &&
                AXValueGetValue($0 as! AXValue, .cfRange, &range)
        } ?? false

        if hasRange, range.length > 0, let selection {
            if (text ?? "").isEmpty {
                text = parameterized(kAXStringForRangeParameterizedAttribute, selection) as? String
            }
            bounds = rect(parameterized(kAXBoundsForRangeParameterizedAttribute, selection))
        }

        // A browser can supply plain selected text but only expose its geometry via markers.
        if bounds == nil || (text ?? "").isEmpty, let markers = attribute("AXSelectedTextMarkerRange") {
            if (text ?? "").isEmpty {
                text = parameterized("AXStringForTextMarkerRange", markers) as? String
            }
            if bounds == nil {
                bounds = rect(parameterized("AXBoundsForTextMarkerRange", markers))
            }
        }
        guard let text, !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return nil }
        return (text, bounds, hasRange ? range : nil)
    }

    private static func rect(_ value: CFTypeRef?) -> CGRect? {
        var rect = CGRect.zero
        guard let value, CFGetTypeID(value) == AXValueGetTypeID(),
              AXValueGetValue(value as! AXValue, .cgRect, &rect), !rect.isEmpty else { return nil }
        return rect
    }

    func isCurrent() -> Bool {
        guard let current = Self.read(pid: pid),
              CFEqual(current.element, element), current.text == text else { return false }
        return current.range?.location == range?.location && current.range?.length == range?.length
    }

    func send(_ action: Action) {
        guard let code = Shortcut.keyCode(for: action) else { return }
        let source = CGEventSource(stateID: .privateState)
        guard let down = CGEvent(keyboardEventSource: source, virtualKey: code, keyDown: true),
              let up = CGEvent(keyboardEventSource: source, virtualKey: code, keyDown: false)
        else { return }
        for event in [down, up] {
            event.flags = .maskCommand
            event.postToPid(pid)
        }
    }
}

private extension AXUIElement {
    func attribute(_ name: String) -> CFTypeRef? {
        var result: CFTypeRef?
        guard AXUIElementCopyAttributeValue(self, name as CFString, &result) == .success else { return nil }
        return result
    }

    func parameterized(_ name: String, _ parameter: CFTypeRef) -> CFTypeRef? {
        var result: CFTypeRef?
        guard AXUIElementCopyParameterizedAttributeValue(self, name as CFString, parameter, &result) == .success
        else { return nil }
        return result
    }
}
