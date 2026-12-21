// All inputs are global logical pixels, except output dimensions.
// Return screen-local layer margins, independent of the monitor origin.
function place(g, screen, rect, w, h, bar, avoidY) {
    const [x, y, width, height] = rect || [0, 0, 0, 0]
    const near = width > 0 && height > 0 && height < 100
        && x < g.mx + screen.width && x + width > g.mx
        && y < g.my + screen.height && y + height > g.my
        && g.x >= x - 24 && g.x <= x + width + 24
        && g.y >= y - 24 && g.y <= y + height + 24
    const center = near && width <= w ? x + width / 2 : g.x
    const above = (near ? y : g.y - 10) - g.my - h - 6
    const below = (near ? y + height : g.y + 10) - g.my + 6
    const inset = side => bar && !bar.barHidden && bar.position === side ? bar.barSize : 0
    const top = 5 + inset("top")
    const left = 5 + inset("left")
    const right = screen.width - w - 5 - inset("right")
    const bottom = screen.height - h - 5 - inset("bottom")
    if (right < left || bottom < top) return null
    const px = g.x - g.mx, py = g.y - g.my
    const buttonX = Math.round(Math.max(left, Math.min(center - g.mx - w / 2, right)))
    const downward = !near && g.kind === "drag" && Number.isFinite(g.sy) && g.y - g.sy >= 8
    const candidates = downward
        ? [below, above, py + 16, py - h - 16]
        : [above, below, py - h - 16, py + 16]
    // The confirmation must not open under the click on the link button.
    if (Number.isFinite(avoidY)) candidates.push(avoidY - h - 6, avoidY + h + 6)
    // Never arm a button under the pointer, even after switching sides near an edge.
    for (const candidate of candidates) {
        const buttonY = Math.round(candidate)
        if (Number.isFinite(avoidY) && Math.abs(buttonY - avoidY) < h) continue
        if (buttonY < top || buttonY > bottom) continue
        if (px >= buttonX && px < buttonX + w && py >= buttonY && py < buttonY + h) continue
        return { x: buttonX, y: buttonY }
    }
    return null
}
