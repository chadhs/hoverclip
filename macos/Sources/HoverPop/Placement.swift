import CoreGraphics

enum Placement {
    // AppKit measures from the bottom left. Accessibility measures from the top left.
    static func appKitRect(_ bounds: CGRect, primaryTop: CGFloat) -> CGRect {
        CGRect(x: bounds.minX, y: primaryTop - bounds.maxY, width: bounds.width, height: bounds.height)
    }

    // A dragged title bar or scrollbar can leave a previous selection in place.
    static func matchesGesture(selection: CGRect?, start: CGPoint, end: CGPoint) -> Bool {
        guard let selection, !selection.isEmpty, selection.height < 100 else { return true }
        let vicinity = selection.insetBy(dx: -32, dy: -24)
        return vicinity.contains(start) || vicinity.contains(end)
    }

    static func frame(size: CGSize, pointer: CGPoint, selection: CGRect?, visible: CGRect) -> CGRect {
        let area = visible.insetBy(dx: 5, dy: 5)
        // Use the cursor for long selections or implausible bounds reported by the source app.
        let nearby = selection.flatMap { rect -> CGRect? in
            guard !rect.isEmpty, rect.height < 100, rect.intersects(visible),
                  rect.insetBy(dx: -24, dy: -24).contains(pointer) else { return nil }
            return rect
        }
        let target = nearby ?? CGRect(origin: pointer, size: .zero).insetBy(dx: 0, dy: -10)
        let center = target.width <= size.width ? target.midX : pointer.x
        let above = target.maxY + 6
        let y = above + size.height <= area.maxY ? above : target.minY - size.height - 6
        return CGRect(
            x: max(area.minX, min(center - size.width / 2, area.maxX - size.width)).rounded(),
            y: max(area.minY, min(y, area.maxY - size.height)).rounded(),
            width: size.width, height: size.height
        )
    }
}
