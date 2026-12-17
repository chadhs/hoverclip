import Carbon.HIToolbox
import CoreGraphics

enum Shortcut {
    // Physical key positions can mean something else on layouts such as Dvorak.
    // Ask macOS what a key produces with Command held, including layout overrides.
    static func keyCode(
        for action: Action,
        layout: TISInputSource? = TISCopyCurrentKeyboardLayoutInputSource()?.takeRetainedValue()
    ) -> CGKeyCode? {
        let target: Unicode.Scalar
        switch action {
        case .cut: target = "x"
        case .copy: target = "c"
        case .paste: target = "v"
        case .link, .search: return nil
        }
        guard let source = layout,
              let property = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData)
        else { return nil }
        let data = Unmanaged<CFData>.fromOpaque(property).takeUnretainedValue()
        guard let bytes = CFDataGetBytePtr(data) else { return nil }
        return withExtendedLifetime(source) {
            let layout = UnsafeRawPointer(bytes).assumingMemoryBound(to: UCKeyboardLayout.self)
            let keyboard = UInt32(LMGetKbdType())
            for key in CGKeyCode(0)...CGKeyCode(50) {
                var deadKeyState: UInt32 = 0
                var length = 0
                var character: UniChar = 0
                let status = UCKeyTranslate(layout, key, UInt16(kUCKeyActionDown), UInt32(cmdKey >> 8),
                                            keyboard, OptionBits(kUCKeyTranslateNoDeadKeysMask),
                                            &deadKeyState, 1, &length, &character)
                if status == noErr && length == 1 && Unicode.Scalar(character) == target { return key }
            }
            return nil
        }
    }
}
