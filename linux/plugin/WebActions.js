// Shared by Quickshell and the Node fixture tests. Do not depend on browser APIs.
const engines = ["Google", "DuckDuckGo", "Bing", "Brave", "Kagi", "Custom"]
const templates = [
    "https://www.google.com/search?q=***",
    "https://duckduckgo.com/?q=***",
    "https://www.bing.com/search?q=***",
    "https://search.brave.com/search?q=***",
    "https://kagi.com/search?q=***"
]

function engineName(name) { return engines.includes(name) ? name : engines[0] }
function engineNames() { return engines.slice() }

function ipv4(host) {
    const groups = host.split(".")
    return groups.length === 4 && groups.every(s => /^(0|[1-9][0-9]{0,2})$/.test(s) && Number(s) < 256)
}

function ipv6(host) {
    let address = host.slice(1, -1)
    if (address.includes(".")) {
        const split = address.lastIndexOf(":") + 1
        if (!split || !ipv4(address.slice(split))) return false
        address = address.slice(0, split) + "0:0"
    }
    const sides = address.split("::")
    if (sides.length > 2) return false
    const groups = []
    for (const side of sides) if (side) groups.push(...side.split(":"))
    return (sides.length === 2 ? groups.length < 8 : groups.length === 8)
        && groups.every(s => /^[a-f0-9]{1,4}$/i.test(s))
}

function validHost(host, explicit) {
    if (!host || host.length > 253) return false
    if (host[0] === "[") return explicit && ipv6(host)
    if (/^[0-9.]+$/.test(host)) return explicit && ipv4(host)
    const labels = host.split(".")
    if (!labels.every(s => /^[a-z0-9-]{1,63}$/i.test(s) && !s.startsWith("-") && !s.endsWith("-"))) return false
    return labels.length === 1 ? explicit : /^[a-z]{2,}$/i.test(labels[labels.length - 1])
}

function template(engine, custom) {
    const index = engines.indexOf(engine)
    if (index < 0) return templates[0]
    if (engine !== "Custom") return templates[index]
    if (typeof custom !== "string" || custom.length > 4096 || custom.split("***").length !== 2) return ""
    const match = /^https:\/\/(\[[a-f0-9:.]+\]|[a-z0-9.-]+)(?::(\d{1,5}))?([/?][^#]*)(?:#.*)?$/i.exec(custom)
    if (!match || !match[3].includes("***") || !validHost(match[1], true)
        || (match[2] && (+match[2] < 1 || +match[2] > 65535))
        || /[\s\x00-\x1f\x7f<>"\\]|%(?![a-f\d]{2})/i.test(custom)) return ""
    return custom
}

function search(text, pattern) {
    if (!pattern || !text.trim()) return ""
    try {
        const encoded = encodeURIComponent(text.trim()).replace(/[-_.!~*'()]/g,
            c => "%" + c.charCodeAt(0).toString(16).toUpperCase())
        return pattern.replace("***", encoded)
    } catch (_) { return "" }
}

function trimToken(word) {
    let start = 0, end = word.length, quotes = 0, parens = 0, brackets = 0
    while (start < end && "(\"'[{<“‘".includes(word[start])) {
        if (word[start++] === "'") quotes++
    }
    for (let i = start; i < end; i++) {
        if (word[i] === "(") parens--
        if (word[i] === ")") parens++
        if (word[i] === "[") brackets--
        if (word[i] === "]") brackets++
    }
    while (end > start) {
        const c = word[end - 1]
        if (c === ")" && parens > 0) parens--
        else if (c === "]" && brackets > 0) brackets--
        else if (c === "'" && quotes > 0) quotes--
        else if (!".,;:!?\"}>”’".includes(c)) break
        end--
    }
    return word.slice(start, end)
}

function webURL(token) {
    if (/[\x00-\x1f\x7f-\x9f]/.test(token)) return ""
    const m = /^(https?:\/\/)?(\[[a-f0-9:.]+\]|[a-z0-9.-]+)(?::(\d{1,5}))?([/?#][^<>"\\]*)?$/i.exec(token)
    if (!m || !validHost(m[2], !!m[1]) || (m[3] && (+m[3] < 1 || +m[3] > 65535))) return ""
    const authority = (m[1] || "https://") + m[2] + (m[3] ? ":" + m[3] : "")
    try {
        // Preserve existing escapes and only the first fragment delimiter.
        const parts = (m[4] || "").split("#")
        const encode = s => encodeURI(s).replace(/%25(?=[a-f0-9]{2})/gi, "%").replace(/#/g, "%23")
        return authority + encode(parts[0]) + (parts.length > 1 ? "#" + encode(parts.slice(1).join("#")) : "")
    } catch (_) { return "" }
}

function links(text) {
    const found = new Set()
    for (const word of text.split(/\s+/)) {
        const url = webURL(trimToken(word))
        if (url && url.length <= 120000) found.add(url)
    }
    return Array.from(found)
}
