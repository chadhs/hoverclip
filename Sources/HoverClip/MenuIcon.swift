import AppKit

extension NSImage {
    static var hoverClip: NSImage {
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
            NSColor.black.setFill()
            let bar = NSBezierPath(roundedRect: NSRect(x: 1, y: 2, width: 16, height: 6),
                                   xRadius: 2, yRadius: 2)
            bar.fill()

            // Overlap the bar by one point so the tip has no hairline seam.
            let tip = NSBezierPath()
            tip.move(to: NSPoint(x: 6, y: 7))
            tip.line(to: NSPoint(x: 9, y: 10))
            tip.line(to: NSPoint(x: 12, y: 7))
            tip.fill()

            let highlight = NSBezierPath()
            highlight.move(to: NSPoint(x: 4, y: 12))
            highlight.line(to: NSPoint(x: 16, y: 12))
            highlight.line(to: NSPoint(x: 14, y: 16))
            highlight.line(to: NSPoint(x: 2, y: 16))
            highlight.fill()
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "HoverClip"
        return image
    }
}
