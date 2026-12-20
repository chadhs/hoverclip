// All inputs are global logical pixels, except output dimensions.
// Return screen-local layer margins, independent of the monitor origin.
function place(g, screen, rect, w, h, bar) {
    const [x, y, width, height] = rect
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
    return {
        x: Math.max(left, Math.min(Math.round(center - g.mx - w / 2), screen.width - w - 5 - inset("right"))),
        y: Math.max(top, Math.min(Math.round(above >= top ? above : below), screen.height - h - 5 - inset("bottom")))
    }
}
