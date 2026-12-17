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
        guard element.attribute(kAXSubroleAttribute) as? String != kAXSecureTextFieldSubrole
        else { return nil }

        let selection = element.attribute(kAXSelectedTextRangeAttribute)
        var range = CFRange()
        let hasRange = selection.map {
            CFGetTypeID($0) == AXValueGetTypeID() &&
                AXValueGetValue($0 as! AXValue, .cfRange, &range)
        } ?? false
        var text = element.attribute(kAXSelectedTextAttribute) as? String
        var boundsParameter = selection
        var boundsAttribute = kAXBoundsForRangeParameterizedAttribute
        if (text ?? "").isEmpty, hasRange, range.length > 0, let selection {
            text = element.parameterized(kAXStringForRangeParameterizedAttribute, selection) as? String
        }
        // Browser documents can expose text markers instead of an integer range.
        if (text ?? "").isEmpty, let markers = element.attribute("AXSelectedTextMarkerRange") {
            text = element.parameterized("AXStringForTextMarkerRange", markers) as? String
            boundsParameter = markers
            boundsAttribute = "AXBoundsForTextMarkerRange"
        }
        guard let text, !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        else { return nil }

        var rect = CGRect.zero
        if let boundsParameter, let result = element.parameterized(boundsAttribute, boundsParameter),
           CFGetTypeID(result) == AXValueGetTypeID() {
            AXValueGetValue(result as! AXValue, .cgRect, &rect)
        }
        return Selection(pid: pid, text: text, bounds: rect.isEmpty ? nil : rect,
                         element: element, range: hasRange ? range : nil)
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
