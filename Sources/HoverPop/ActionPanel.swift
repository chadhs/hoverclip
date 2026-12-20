import AppKit

@MainActor
final class ActionPanel: NSPanel {
    var onAction: ((Action) -> Void)?
    private let buttons = Action.allCases.map(ActionButton.init)

    init() {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                   backing: .buffered, defer: false)
        isReleasedWhenClosed = false
        becomesKeyOnlyIfNeeded = true
        hidesOnDeactivate = false
        isOpaque = false
        backgroundColor = .clear
        hasShadow = true
        level = .popUpMenu
        animationBehavior = .none
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .transient, .ignoresCycle]
        contentView = BarBackground()
        for button in buttons {
            button.target = self
            button.action = #selector(chosen(_:))
            contentView?.addSubview(button)
        }
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func prepare(actions: [Action], engine: SearchEngine, linkCount: Int,
                 theme: ToolbarAppearance) -> CGSize {
        appearance = theme.appearance
        var x: CGFloat = 4
        for button in buttons { button.isHidden = true }
        for action in actions {
            guard let button = buttons.first(where: { $0.item == action }) else { continue }
            button.isHidden = false
            button.frame.origin = CGPoint(x: x, y: 3)
            button.resetHover()
            let label = action.label(engine: engine, linkCount: linkCount)
            button.setAccessibilityLabel(label)
            button.toolTip = label
            x += button.frame.width
        }
        return CGSize(width: x + 4, height: 30)
    }

    func present(actions: [Action], engine: SearchEngine, linkCount: Int,
                 theme: ToolbarAppearance, pointer: CGPoint, bounds: CGRect?) {
        guard !actions.isEmpty, let primary = NSScreen.screens.first else { return }
        let screen = NSScreen.screens.first { $0.frame.contains(pointer) } ?? primary
        let size = prepare(actions: actions, engine: engine, linkCount: linkCount, theme: theme)
        let frame = Placement.frame(size: size, pointer: pointer,
                                    selection: bounds, visible: screen.visibleFrame)
        setFrame(frame, display: true)
        orderFrontRegardless()
    }

    @objc private func chosen(_ sender: ActionButton) { onAction?(sender.item) }
}

private final class BarBackground: NSView {
    override func draw(_ dirtyRect: NSRect) {
        let path = NSBezierPath(roundedRect: bounds.insetBy(dx: 0.5, dy: 0.5), xRadius: 9, yRadius: 9)
        let dark = effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
        let ink = NSColor(srgbRed: 0.133, green: 0.18, blue: 0.212, alpha: 1)
        (dark ? ink : .white).setFill()
        path.fill()
        NSColor(white: 0.035, alpha: dark ? 1 : 0.25).setStroke()
        path.stroke()
        NSColor(white: 1, alpha: 0.09).setStroke()
        NSBezierPath(roundedRect: bounds.insetBy(dx: 1.5, dy: 1.5), xRadius: 8, yRadius: 8).stroke()
    }
}

private final class ActionButton: NSButton {
    let item: Action
    private var hovered = false { didSet { needsDisplay = true } }

    init(_ item: Action) {
        self.item = item
        super.init(frame: .zero)
        isBordered = false
        focusRingType = .none
        let label = item.label(engine: .google, linkCount: 1)
        let foreground = NSColor.labelColor
        setAccessibilityLabel(label)
        if let symbol = item.symbol {
            title = ""
            image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)?
                .withSymbolConfiguration(.init(pointSize: 16, weight: .medium))
            imagePosition = .imageOnly
            contentTintColor = foreground
            toolTip = label
            setFrameSize(NSSize(width: 34, height: 24))
        } else {
            attributedTitle = NSAttributedString(string: label, attributes: [
                .foregroundColor: foreground, .font: NSFont.systemFont(ofSize: 13.5, weight: .medium)
            ])
            setFrameSize(NSSize(width: ceil(attributedTitle.size().width) + 14, height: 24))
        }
        addTrackingArea(NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect],
                                       owner: self, userInfo: nil))
    }

    required init?(coder: NSCoder) { fatalError("No nib") }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override var acceptsFirstResponder: Bool { false }
    override func mouseEntered(with event: NSEvent) { hovered = true }
    override func mouseExited(with event: NSEvent) { hovered = false }
    func resetHover() { hovered = false }

    override func draw(_ dirtyRect: NSRect) {
        if hovered || isHighlighted {
            NSColor.labelColor.withAlphaComponent(isHighlighted ? 0.23 : 0.12).setFill()
            NSBezierPath(roundedRect: bounds, xRadius: 7, yRadius: 7).fill()
        }
        super.draw(dirtyRect)
    }
}
