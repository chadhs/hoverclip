import ApplicationServices
import Foundation

struct Selection {
    let pid: pid_t
    private let element: AXUIElement
    private let content: Content

    var text: String { content.text }
    var bounds: CGRect? { content.bounds }

    struct Content {
        let text: String
        let bounds: CGRect?
        let range: NSRange?
        fileprivate let markers: CFTypeRef?

        // Compare document positions. Screen coordinates can change with scrolling.
        func matches(_ other: Content) -> Bool {
            guard text == other.text, range == other.range else { return false }
            switch (markers, other.markers) {
            case let (original?, current?): return CFEqual(original, current)
            case (nil, nil): return true
            default: return false
            }
        }
    }

    // AX calls may block in another app. Run them on the selection queue.
    static func read(pid: pid_t, includeBounds: Bool = true) -> Selection? {
        let app = AXUIElementCreateApplication(pid)
        AXUIElementSetMessagingTimeout(app, 0.25)
        guard let focused = app.attribute(kAXFocusedUIElementAttribute),
              CFGetTypeID(focused) == AXUIElementGetTypeID() else { return nil }
        let element = focused as! AXUIElement
        AXUIElementSetMessagingTimeout(element, 0.25)
        guard let content = readContent(includeBounds: includeBounds, attribute: element.attribute,
                                        parameterized: element.parameterized) else { return nil }
        return Selection(pid: pid, element: element, content: content)
    }

    static func readContent(
        includeBounds: Bool = true,
        attribute: (String) -> CFTypeRef?,
        parameterized: (String, CFTypeRef) -> CFTypeRef?
    ) -> Content? {
        guard attribute(kAXSubroleAttribute) as? String != kAXSecureTextFieldSubrole else { return nil }

        var text = attribute(kAXSelectedTextAttribute) as? String ?? ""
        var bounds: CGRect?
        var range: NSRange?
        var offsets = CFRange()
        if let value = attribute(kAXSelectedTextRangeAttribute),
           CFGetTypeID(value) == AXValueGetTypeID(),
           AXValueGetValue(value as! AXValue, .cfRange, &offsets),
           offsets.location >= 0, offsets.length > 0 {
            range = NSRange(location: offsets.location, length: offsets.length)
            if text.isEmpty {
                text = parameterized(kAXStringForRangeParameterizedAttribute, value) as? String ?? ""
            }
            if includeBounds {
                bounds = rect(parameterized(kAXBoundsForRangeParameterizedAttribute, value))
            }
        }

        // Browsers may expose only an opaque marker range, even for plain selected text.
        var markers: CFTypeRef?
        if range == nil || text.isEmpty || (includeBounds && bounds == nil),
           let value = attribute("AXSelectedTextMarkerRange") {
            if range == nil { markers = value }
            if text.isEmpty {
                text = parameterized("AXStringForTextMarkerRange", value) as? String ?? ""
            }
            if includeBounds && bounds == nil && !text.isEmpty {
                bounds = rect(parameterized("AXBoundsForTextMarkerRange", value))
            }
        }
        guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return nil }
        return Content(text: text, bounds: bounds, range: range, markers: markers)
    }

    private static func rect(_ value: CFTypeRef?) -> CGRect? {
        var rect = CGRect.zero
        guard let value, CFGetTypeID(value) == AXValueGetTypeID(),
              AXValueGetValue(value as! AXValue, .cgRect, &rect), !rect.isEmpty else { return nil }
        return rect
    }

    func isCurrent() -> Bool {
        guard let current = Self.read(pid: pid, includeBounds: false) else { return false }
        return CFEqual(current.element, element) && content.matches(current.content)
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
