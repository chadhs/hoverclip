import AppKit

extension NSImage {
    /// A monochrome version of the hovering clip, drawn at menu-bar scale.
    static var hoverClip: NSImage {
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
            NSColor.black.setStroke()
            let path = NSBezierPath()
            path.lineCapStyle = .round
            path.lineWidth = 1.5
            path.move(to: NSPoint(x: 3, y: 8.5))
            path.line(to: NSPoint(x: 9, y: 2.5))
            path.curve(to: NSPoint(x: 14.5, y: 8),
                       controlPoint1: NSPoint(x: 12.7, y: -1.2), controlPoint2: NSPoint(x: 18.2, y: 4.3))
            path.line(to: NSPoint(x: 9.5, y: 13))
            path.curve(to: NSPoint(x: 5.9, y: 9.4),
                       controlPoint1: NSPoint(x: 7.1, y: 15.4), controlPoint2: NSPoint(x: 3.5, y: 11.8))
            path.line(to: NSPoint(x: 10.8, y: 4.5))
            path.curve(to: NSPoint(x: 12.5, y: 6.2),
                       controlPoint1: NSPoint(x: 11.95, y: 3.35), controlPoint2: NSPoint(x: 13.65, y: 5.05))
            path.line(to: NSPoint(x: 7.7, y: 11))
            path.move(to: NSPoint(x: 4, y: 16.5))
            path.line(to: NSPoint(x: 14, y: 16.5))
            path.stroke()
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "HoverClip"
        return image
    }
}
