const defaults = ["link", "search", "cut", "copy", "paste"]
const terminals = "Alacritty,kitty,foot,footclient,com.mitchellh.ghostty,Ghostty,wezterm,org.wezfurlong.wezterm,konsole,xterm"

function defaultTerminals() { return terminals }

function ids(csv) {
    const out = []
    for (const part of String(csv || "").split(",")) {
        const key = part.trim()
        if (defaults.includes(key) && !out.includes(key)) out.push(key)
    }
    return out
}

function order(csv) {
    const saved = ids(csv)
    return saved.concat(defaults.filter(key => !saved.includes(key)))
}

function visible(settings, linkCount, searchable, terminal) {
    const disabled = ids(settings.disabledActions)
    return order(settings.actionOrder).filter(key => {
        if (disabled.includes(key)) return false
        if (key === "link") return linkCount > 0
        if (key === "search") return searchable
        if (key === "cut") return !terminal
        return true
    })
}

function move(list, index, delta) {
    const next = list.slice()
    const target = index + delta
    if (index >= 0 && index < list.length && target >= 0 && target < list.length)
        next.splice(target, 0, next.splice(index, 1)[0])
    return next
}
