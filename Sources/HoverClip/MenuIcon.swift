import AppKit

extension NSImage {
    /// Draw the action bar and selected text as a monochrome menu-bar template.
    static var hoverClip: NSImage {
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
            NSGraphicsContext.saveGraphicsState()
            defer { NSGraphicsContext.restoreGraphicsState() }
            NSColor.black.setFill()
            let bar = NSBezierPath(roundedRect: NSRect(x: 3, y: 0, width: 12, height: 5),
                                   xRadius: 2, yRadius: 2)
            bar.windingRule = .evenOdd
            for center in [5.5, 9, 12.5] {
                bar.appendOval(in: NSRect(x: center - 0.875, y: 1.625, width: 1.75, height: 1.75))
            }
            bar.fill()

            NSRect(x: 2, y: 7, width: 14, height: 8).fill()
            NSBezierPath(ovalIn: NSRect(x: 1, y: 5, width: 3, height: 3)).fill()
            NSBezierPath(ovalIn: NSRect(x: 14, y: 14, width: 3, height: 3)).fill()

            let label = NSAttributedString(string: "Aa", attributes: [
                .font: NSFont.systemFont(ofSize: 8, weight: .bold)
            ])
            let size = label.size()
            NSGraphicsContext.current?.compositingOperation = .destinationOut
            label.draw(at: NSPoint(x: 9 - size.width / 2, y: 11 - size.height / 2))
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "HoverClip"
        return image
    }
}
