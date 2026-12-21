import assert from "node:assert/strict"
import { readFileSync, existsSync } from "node:fs"
import vm from "node:vm"

const web = vm.createContext({}), actions = vm.createContext({})
vm.runInContext(readFileSync("plugin/WebActions.js","utf8"), web)
vm.runInContext(readFileSync("plugin/Actions.js","utf8"), actions)
const cases = JSON.parse(readFileSync((existsSync("macos") ? "" : "../")+"macos/Tests/HoverPopTests/links.json", "utf8"))
for (const [text,want] of cases) assert.equal(web.links(text)[0] ?? null, want, text)
assert.deepEqual([...web.links("a.org a.org b.org")], ["https://a.org","https://b.org"])
assert.equal(web.search("  C++ & 猫 / #1 = 10%?\n", web.template("Google")),
    "https://www.google.com/search?q=C%2B%2B%20%26%20%E7%8C%AB%20%2F%20%231%20%3D%2010%25%3F")
for (const bad of ["https://example.org/#***","http://example.org/***","https://***.org/",
    "https://user@host.com/***", "https://example.org/***?q=***", "https://example.org:70000/***",
    "https://example.org/\\***", "javascript:***"]) assert.equal(web.template("Custom",bad),"")
for (const good of ["https://example.org/***","https://example.org?q=***#section"])
    assert.equal(web.template("Custom",good),good)
assert.deepEqual([...actions.visible({actionOrder:"copy,copy,bad",disabledActions:"paste"},1,true,false)],["copy","link","search","cut"])
assert.deepEqual([...actions.visible({},0,false,true)],["copy","paste"])
assert.deepEqual([...actions.visible({disabledActions:"copy,paste,search,cut,link"},1,true,false)],[])
console.log(cases.length,"macOS URL fixtures, search and action preferences passed")
