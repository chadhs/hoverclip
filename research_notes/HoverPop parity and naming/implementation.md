# HoverPop Local Implementation Analysis for PopClip & Omapop Parity

> Pre-rename audit. Project names and file links reflect the HoverPop checkout. Measurements refer to the original revision.

## What is implemented, partial, planned, and tested?

### Takeaway
HoverPop (`v0.1.0`) is a compact, zero-dependency native Swift/AppKit macOS 13+ menu bar app (679 LOC across 8 source files) that implements a reliable, privacy-preserving, Accessibility-only floating toolbar with 5 hardcoded actions (Open link, Search Google, Cut, Copy, Paste) and 18 passing XCTest unit tests. There is no extensibility/plugin system, no settings UI or persistence, no per-app exclusions, no keyboard invocation, no clipboard-fallback selection reader, and no documented roadmap or planned feature list in the repository.

### Cited Findings

#### Architecture, Footprint, and Build/Release
- HoverPop is a single-executable Swift 5.9+ package targeting macOS 13.0+ with zero external dependencies, using AppKit, ApplicationServices, Carbon.HIToolbox, and ServiceManagement — [Package.swift:1-15](../../macos/Package.swift), [README.md:13,83](../../README.md), [Resources/Info.plist:19-20](../../macos/Resources/Info.plist).
- Total Swift codebase is 1,045 lines: 679 production lines across 8 files (`HoverPop.swift` 160, `ActionPanel.swift` 124, `Selection.swift` 120, `WebActions.swift` 89, `LaunchAtLogin.swift` 84, `Shortcut.swift` 38, `Placement.swift` 34, `MenuIcon.swift` 30) and 366 test lines across 3 files plus a 65-case JSON fixture (`links.json`) — [Sources/HoverPop](../../macos/Sources/HoverPop), [Tests/HoverPopTests](../../macos/Tests/HoverPopTests), [links.json:1-67](../../macos/Tests/HoverPopTests/links.json).
- Bundle metadata defines `CFBundleIdentifier = io.github.chadhs.HoverPop`, `CFBundleShortVersionString = 0.1.0`, `LSUIElement = true` (no Dock icon), `LSMultipleInstancesProhibited = true`, and BSD 3-Clause licensing — [Resources/Info.plist:5-26](../../macos/Resources/Info.plist), [README.md:87](../../README.md).
- `Makefile` builds a release binary, generates `.icns` from `Resources/HoverPop.svg` via `sips` and `iconutil`, assembles `build/HoverPop.app`, and codesigns with `SIGN_IDENTITY ?= -` (ad hoc by default) — [Makefile:1-28](../../macos/Makefile).
- CI runs `swift test` and `make` on `macos-latest` for pushes and pull requests; there is no release packaging, notarization, DMG/Homebrew distribution, or auto-updater — [.github/workflows/test.yml:1-12](../../.github/workflows/test.yml).

#### Implemented Features
- **Menu bar lifecycle & Launch at Login**: Runs as an `.accessory` app with a programmatically drawn 18×18pt template icon (`MenuIcon.swift`), menu items for `Enable Accessibility…` (when untrusted), opt-in `Launch at Login` backed by `SMAppService.mainApp` (including `.requiresApproval` deep-linking to System Settings and error alerts), and `Quit HoverPop` — [HoverPop.swift:20-72](../../macos/Sources/HoverPop/HoverPop.swift), [MenuIcon.swift:4-29](../../macos/Sources/HoverPop/MenuIcon.swift), [LaunchAtLogin.swift:12-84](../../macos/Sources/HoverPop/LaunchAtLogin.swift).
- **Accessibility permission bootstrap**: Checks `AXIsProcessTrusted()`, prompts once via `AXIsProcessTrustedWithOptions` when untrusted, and polls every 2 seconds until permission is granted — [HoverPop.swift:41-67](../../macos/Sources/HoverPop/HoverPop.swift).
- **Mouse-triggered selection detection**: Uses a global `NSEvent` monitor for `leftMouseDown`/`leftMouseUp`, firing inspection on `clickCount >= 2` (double/triple click), Shift-click, or drags `>= 3` pt, followed by an 80 ms debounce before reading Accessibility on a dedicated background serial queue (`HoverPop.selection`) with a 250 ms AX timeout — [HoverPop.swift:10,46-48,74-119](../../macos/Sources/HoverPop/HoverPop.swift), [Selection.swift:30-36](../../macos/Sources/HoverPop/Selection.swift).
- **Pure-AX selection reading (zero clipboard mutation)**: Reads `kAXFocusedUIElementAttribute`, immediately skips `kAXSecureTextFieldSubrole` (password fields), reads `kAXSelectedTextAttribute` and `kAXSelectedTextRangeAttribute` (+ parameterized range string/bounds), and falls back to browser marker attributes (`AXSelectedTextMarkerRange`, `AXStringForTextMarkerRange`, `AXBoundsForTextMarkerRange`) — [Selection.swift:42-80](../../macos/Sources/HoverPop/Selection.swift), [README.md:79](../../README.md).
- **Anti-stale & gesture-proximity guards**: `Placement.matchesGesture` verifies that drag start or end is within 32×24 pt of selection bounds (when height < 100 pt) to prevent dragging scrollbars/title bars from reviving old selections; before executing any action, `Selection.isCurrent()` re-reads the focused AX element and checks identical `pid`, `CFEqual(element)`, `text`, `range`, and `CFEqual(markers)` — [Placement.swift:10-14](../../macos/Sources/HoverPop/Placement.swift), [Selection.swift:19-26,89-92](../../macos/Sources/HoverPop/Selection.swift), [HoverPop.swift:109-110,121-133](../../macos/Sources/HoverPop/HoverPop.swift).
- **Non-activating floating panel & multi-screen placement**: `ActionPanel` is a borderless `.nonactivatingPanel` at `.popUpMenu` level (`canBecomeKey = false`, `canBecomeMain = false`, `collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .transient, .ignoresCycle]`, `acceptsFirstMouse = true`). `Placement.frame` converts AX top-left coordinates to AppKit bottom-left, anchors above the selection (or pointer for tall/missing bounds), flips below if near the top edge, and clamps inside the active screen's `visibleFrame` — [ActionPanel.swift:16-65,111-112](../../macos/Sources/HoverPop/ActionPanel.swift), [Placement.swift:5-33](../../macos/Sources/HoverPop/Placement.swift).
- **Automatic dismissal**: Dismisses on `leftMouseDown`, `rightMouseDown`, `otherMouseDown`, `scrollWheel`, any `keyDown`, app activation change, active Space change, system sleep, or a 5-second expiry timer — [HoverPop.swift:33-37,46-48,74-91,97,114-115,146-159](../../macos/Sources/HoverPop/HoverPop.swift).
- **Five built-in actions**:
  - **Open link** (conditional): Shown only when `WebActions.firstLink(in:)` finds an HTTP/HTTPS URL or bare domain; handles IPv4, IPv6, ports, balanced parens/brackets, smart-quote stripping, UTF-8 percent encoding, stray `%`, and multiple `#`; rejects `file:`, `javascript:`, `mailto:`, `ftp:`, and userinfo credentials — [WebActions.swift:13-88](../../macos/Sources/HoverPop/WebActions.swift), [ActionPanel.swift:46](../../macos/Sources/HoverPop/ActionPanel.swift).
  - **Search Google** (always shown): Percent-encodes trimmed selection into `https://www.google.com/search?q=...` and opens in default browser — [WebActions.swift:5-11](../../macos/Sources/HoverPop/WebActions.swift), [HoverPop.swift:137-138](../../macos/Sources/HoverPop/HoverPop.swift).
  - **Cut / Copy / Paste** (always shown): Synthesizes `Cmd+X/C/V` `CGEvent`s posted directly to the target `pid`, resolving virtual key codes via `UCKeyTranslate` against the active keyboard layout (supporting Dvorak and Dvorak-QWERTY Cmd) — [Selection.swift:94-104](../../macos/Sources/HoverPop/Selection.swift), [Shortcut.swift:4-37](../../macos/Sources/HoverPop/Shortcut.swift).

#### Partial Features
- **Contextual action filtering**: Only `Open link` is conditionally shown (`hasLink: Bool`); `Cut` and `Paste` are shown unconditionally even in read-only views or when the clipboard is empty, and the README notes "Read-only views may ignore Cut and Paste" — [ActionPanel.swift:43-53](../../macos/Sources/HoverPop/ActionPanel.swift), [README.md:57](../../README.md).
- **Cross-app selection support**: Native AX ranges and browser `AXSelectedTextMarkerRange` are supported, but apps that do not expose selected text via Accessibility are unsupported because there is no clipboard-probe fallback — [Selection.swift:49-79](../../macos/Sources/HoverPop/Selection.swift), [README.md:72](../../README.md).
- **Visual styling**: Clean dark rounded pill with hover/highlight states, but hardcoded sRGB dark colors (`0.133, 0.18, 0.212`), no Light/Dark system theme or vibrancy, no pointer caret/arrow, no animation (`animationBehavior = .none`), and fixed single-row layout — [ActionPanel.swift:30,43-53,67-77,89-123](../../macos/Sources/HoverPop/ActionPanel.swift).
- **Permission lifecycle**: Polls until Accessibility is granted at startup, but once granted (`mouseMonitor` installed, `permissionTimer` invalidated), there is no detection if the user later revokes Accessibility at runtime — [HoverPop.swift:41-67](../../macos/Sources/HoverPop/HoverPop.swift).

#### Not Implemented (Major Parity Surfaces)
- **Extensibility / custom actions / plugin system**: Actions are a closed compile-time `enum Action: String, CaseIterable` with no config file, plugin/extension loader, shell/AppleScript/Shortcuts/JS execution, or action reordering — [ActionPanel.swift:3-13](../../macos/Sources/HoverPop/ActionPanel.swift), [HoverPop.swift:134-141](../../macos/Sources/HoverPop/HoverPop.swift).
- **Settings UI, persistence, and runtime controls**: Zero `UserDefaults` or config persistence; no Settings window; no search engine choice; no timeout or size customization; no per-app exclusion/allowlist; no menu bar Enable/Pause toggle — [HoverPop.swift:41-63](../../macos/Sources/HoverPop/HoverPop.swift).
- **Keyboard invocation and keyboard navigation**: Keyboard-only selections do not trigger the toolbar, there is no global hotkey to summon it, and pressing any key dismisses the panel rather than navigating actions — [HoverPop.swift:74-97](../../macos/Sources/HoverPop/HoverPop.swift), [README.md:53](../../README.md).
- **Broader built-in actions & detectors**: No `mailto:`/email, phone, file path, dictionary/define, translate, reveal, formatting/case transforms, word/char count, paste-and-match-style, or AI/LLM actions — [ActionPanel.swift:3-5](../../macos/Sources/HoverPop/ActionPanel.swift), [WebActions.swift:50-51](../../macos/Sources/HoverPop/WebActions.swift).

#### Planned Work
- No roadmap, issue backlog, design doc, or `TODO`/`FIXME` annotations exist in the repository (`git log` shows 10 commits total on `main`, from initial build to `v0.1.0` hardening and README polish) — [README.md:1-87](../../README.md), [docs/icon.md:1-9](../../docs/icon.md).

#### Testing Coverage
- **Current test run**: `swift test` passes all **18 XCTest cases** (0 failures) in 0.77s across 3 suites:
  - `HoverPopTests` (7 tests): keyboard layout keycodes (US, Dvorak, Dvorak-QWERTY Cmd), 65-case URL parser fixture (`links.json`), Google search encoding, multi-screen AX-to-AppKit coordinate conversion, gesture-proximity guard, screen-edge clamping & `.infinite` bounds fallback, and `ActionPanel` non-activating flags / `prepare(hasLink:)` / button click dispatch — [HoverPopTests.swift:6-95](../../macos/Tests/HoverPopTests/HoverPopTests.swift), [links.json:1-67](../../macos/Tests/HoverPopTests/links.json).
  - `LaunchAtLoginTests` (5 tests): opt-in/reversible toggle, `validateMenuItem` sync with System Settings, error alert + Login Items button, pending approval opening Settings instead of alert, and idempotent pending approval — [LaunchAtLoginTests.swift:26-139](../../macos/Tests/HoverPopTests/LaunchAtLoginTests.swift).
  - `SelectionTests` (6 tests): closure-injected unit tests for `Selection.readContent` and `Content.matches` covering browser marker fallback, native range precedence, reflow survival vs. moved identical text rejection, and secure field skipping — [SelectionTests.swift:5-132](../../macos/Tests/HoverPopTests/SelectionTests.swift).
- **Untested areas**: `HoverPop.swift` (160 LOC event/debounce/generation/timer/permission coordinator) has 0 unit tests; live `AXUIElement` reading (`Selection.read`), `CGEvent` posting (`Selection.send`), and `MenuIcon` have no automated tests; Intel Macs and macOS 13–16 are untested (README states testing only on Apple silicon macOS 27.2.1 with Swift 6.4.2) — [HoverPop.swift:1-160](../../macos/Sources/HoverPop/HoverPop.swift), [Selection.swift:30-40,89-104](../../macos/Sources/HoverPop/Selection.swift), [README.md:13](../../README.md).

### Inferences
- Because the entire app is 679 LOC of clean, dependency-free AppKit with strict separation of pure logic (`WebActions`, `Placement`, `Shortcut`, `Selection.readContent`), adding new features will not fight legacy technical debt — the main structural refactor needed is decoupling the closed `enum Action` and the monolithic `HoverPop` app delegate.
- HoverPop's core design philosophy currently prioritizes low-friction privacy and safety (no clipboard snooping, secure-field skipping, pre-action AX revalidation, zero dependencies) over breadth of actions or compatibility with non-AX apps. Several parity features (especially clipboard-probe fallback and arbitrary script execution) directly tension those guarantees and will need explicit opt-in or careful sandboxing.

### Gaps
- Exact PopClip and Omapop feature matrices are outside this local-codebase scope (covered by sibling researchers), so parity mapping here is anchored to HoverPop's implemented capabilities and structural boundaries rather than external product catalogs.
- No GitHub Issues, Discussions, or external project board were queried, so any planned work tracked outside the local Git repository is unknown.

---

## What engineering changes, risks, acceptance checks, and rough effort (with assumptions) would close major gaps?

### Takeaway
Closing the major parity gaps (extensible actions, settings & per-app exclusions, editable/clipboard-aware context, keyboard invocation, optional non-AX fallback, native visual polish, and notarized distribution) requires roughly **15–25 engineering days** for a clean native implementation (plus **5–10 additional days** if full PopClip `.popclipext` / JavaScriptCore compatibility is required). The highest-leverage foundation is refactoring `enum Action` and `HoverPop.swift` into a data-driven action registry and testable coordinator before layering UI or plugins.

### Cited Findings
- **Closed action model**: `Action` is a 5-case `enum` directly instantiated at `ActionPanel.init()` (`Action.allCases.map(ActionButton.init)`) and switched on inside `HoverPop.perform(_:)` — [ActionPanel.swift:3-18,43-53](../../macos/Sources/HoverPop/ActionPanel.swift), [HoverPop.swift:134-141](../../macos/Sources/HoverPop/HoverPop.swift).
- **Hardcoded search & link behavior**: `WebActions.search` hardcodes Google (`https://www.google.com/search?q=`), and `WebActions.firstLink` only matches HTTP/HTTPS URLs — [WebActions.swift:5-11,50-51](../../macos/Sources/HoverPop/WebActions.swift).
- **Passive global key monitoring**: `HoverPop.inspect` uses `NSEvent.addGlobalMonitorForEvents(matching: .keyDown)`, which observes keystrokes without being able to consume/swallow them — [HoverPop.swift:97](../../macos/Sources/HoverPop/HoverPop.swift).
- **No editable/clipboard inspection**: `Selection.readContent` does not check `AXUIElementIsAttributeSettable` or `NSPasteboard.general`, so Cut/Paste are always displayed — [Selection.swift:42-80](../../macos/Sources/HoverPop/Selection.swift), [ActionPanel.swift:43-53](../../macos/Sources/HoverPop/ActionPanel.swift).
- **Ad hoc signing breaks Accessibility grants on update**: `Makefile` defaults to `SIGN_IDENTITY ?= -`, and the README documents that rebuilding changes the local signature and can force users to remove and re-add HoverPop in Accessibility settings — [Makefile:4,12](../../macos/Makefile), [README.md:65,71](../../README.md).
- **Untestable coordinator coupling**: `HoverPop.swift` directly calls `NSWorkspace.shared`, `NSEvent.addGlobalMonitorForEvents`, `AXIsProcessTrusted`, `Timer.scheduledTimer`, and `DispatchQueue.main.asyncAfter` with no protocol seams — [HoverPop.swift:33-144](../../macos/Sources/HoverPop/HoverPop.swift).

### Inferences

#### Assumptions for Effort Estimates
- Single experienced macOS/Swift engineer working in this repo, preserving native AppKit/SwiftUI (macOS 13+) and minimal/zero external dependencies.
- Estimates are rough person-days for implementation + automated unit tests; they exclude visual design exploration, Apple Developer account/notarization procurement, and broad third-party app QA matrices.

#### Gap-by-Gap Engineering Plan

1. **Dynamic Action Registry & Custom Actions / Extensions** — *Rough effort: 3–5 days (declarative custom actions); +5–10 days (PopClip `.popclipext` / JS runtime)*
   - **Engineering changes**: Replace `enum Action` (`ActionPanel.swift`) and the `switch` in `HoverPop.perform` with an `ActionDescriptor` + `ActionRegistry` + `ActionExecutor` architecture supporting built-in actions, URL templates (configurable search engines, Jira/GitHub/Docs lookups), shell scripts, AppleScript/JXA, Shortcuts (`shortcuts run`), and text-replacement outputs. Update `ActionPanel` to build/layout buttons dynamically with overflow handling (scrolling or multi-row/chevron).
   - **Risks**: Shell injection if selected text is interpolated into command strings instead of passed via environment variables/stdin; long-running scripts hanging UX; `.popclipext` compatibility requires `JavaScriptCore` bridging, YAML/plist manifest parsing, and sandboxing/entitlement decisions.
   - **Acceptance checks**: Custom URL/shell/Shortcuts actions load from an Application Support config folder without recompiling; selections containing quotes/metacharacters (`$(id)`, `'`, `\n`) cannot inject shell commands; timed-out scripts cancel cleanly; unit tests cover manifest parsing, predicate matching, and action dispatch.

2. **Contextual Selection Detectors & Editable/Clipboard Awareness** — *Rough effort: 2–4 days*
   - **Engineering changes**: Extend `Selection.Content` (`Selection.swift`) to inspect editability (e.g., `AXUIElementIsAttributeSettable(element, kAXValueAttribute)` / role heuristics) and check `NSPasteboard.general` availability before showing Paste. Generalize `WebActions` into composable detectors (URLs, email/`mailto:`, file paths, phone numbers, regexes, word/char counts) and add a safe text-replacement primitive (direct AX set or transient pasteboard swap + `Cmd+V` + restore).
   - **Risks**: `AXIsAttributeSettable` can return false negatives in Chromium/Electron `contenteditable` fields (hiding Paste where it should work); pasteboard swap-and-restore can pollute clipboard managers (Raycast, Maccy, Paste) unless `org.nspasteboard.TransientType` / `AutoGeneratedType` markers are written.
   - **Acceptance checks**: Cut/Paste hide in read-only views (Safari article, Preview) and appear in editable fields (TextEdit, `<textarea>`, `contenteditable`); Paste hides on empty clipboard; clipboard managers ignore transient writes during text-transform actions; unit tests cover detector predicates and editability states.

3. **Settings UI, Persistence, Per-App Exclusions & Menu Controls** — *Rough effort: 2–4 days*
   - **Engineering changes**: Add a `SettingsStore` (`UserDefaults` or JSON file) storing default search engine, auto-dismiss timeout, appearance/size, action order/toggles, and excluded bundle IDs. Add a SwiftUI/AppKit Settings window opened from the menu bar, an `Enabled / Pause` toggle that detaches/reattaches `mouseMonitor`, and periodic/on-wake `AXIsProcessTrusted()` verification to detect runtime permission revocation.
   - **Risks**: Managing window activation cleanly in an `LSUIElement` accessory app without leaving a stuck Dock icon or failing to bring Settings to the front; matching bundle IDs for Electron/Catalyst helper processes.
   - **Acceptance checks**: All settings persist across app restarts; selecting text in an excluded app never triggers `inspect`; pausing immediately stops global mouse monitoring; revoking Accessibility in System Settings surfaces `Enable Accessibility…` again; unit tests cover store persistence and exclusion matching.

4. **Keyboard Invocation & In-Panel Keyboard Navigation** — *Rough effort: 2–3 days (hotkey only: ~1 day; full key navigation: +1–2 days)*
   - **Engineering changes**: Add a configurable global hotkey (`RegisterEventHotKey` or Carbon/CGEventTap) that invokes `inspect` for keyboard-selected text (`Cmd+A`, `Shift+Arrow`), bypassing `Placement.matchesGesture` and anchoring to AX bounds (or cursor fallback). For arrow/Return/number-key navigation while the bar is visible, replace passive `NSEvent.addGlobalMonitorForEvents(matching: .keyDown)` with a `CGEventTap` that swallows navigation keys while open.
   - **Risks**: Global hotkey collisions with system/app shortcuts; failing to swallow navigation keys would type into the underlying app and overwrite the user's selection; `CGEventTap` can be disabled by macOS on timeout and must re-enable itself.
   - **Acceptance checks**: Triggering hotkey after `Cmd+A` in TextEdit and Safari opens the toolbar at the selection; `Esc` dismisses without affecting the target document; arrow + `Return` executes the highlighted action without leaking keystrokes into the target app.

5. **Optional Non-AX Clipboard-Probe Fallback** — *Rough effort: 2–3 days*
   - **Engineering changes**: Add an opt-in (global or per-app) fallback in `Selection.swift` when AX returns `nil`: snapshot pasteboard items + `changeCount`, post `Cmd+C`, wait briefly for `changeCount` change, read string, and restore the original pasteboard contents with transient markers.
   - **Risks**: Direct tension with HoverPop's documented privacy guarantee ("leaves the clipboard untouched while detecting selections"); flashes the target app's Edit menu; can trigger unintended side effects in VMs/remote desktop/custom apps; restoring complex multi-UTI pasteboard items (files, images, rich text) can be lossy if not handled carefully.
   - **Acceptance checks**: Disabled by default or explicitly per-app opt-in; never runs in secure fields or excluded apps; preserves plain + rich + image pasteboard contents across probe; unit tests cover pasteboard snapshot/restore state machine.

6. **Visual Polish & Native macOS Presentation** — *Rough effort: 1.5–3 days*
   - **Engineering changes**: Update `ActionPanel.swift` to support system Light/Dark appearance (or `NSVisualEffectView` material), optional directional pointer arrow, subtle show/hide animation, configurable icon-only vs. icon+label density, and overflow handling for >5 actions.
   - **Risks**: Material/vibrancy visual regressions across macOS 13–27 (including newer macOS glass materials); animations adding perceived latency if >100 ms.
   - **Acceptance checks**: Verified in Light Mode, Dark Mode, Reduce Transparency, and mixed-DPI multi-monitor setups; `ActionPanel` unit tests verify dynamic sizing and overflow layout.

7. **Coordinator Testability Refactor & Release Engineering** — *Rough effort: 2–3 days (refactor + universal CI); +2–3 days (notarized DMG/Homebrew/Sparkle)*
   - **Engineering changes**: Extract `HoverPop.swift`'s event/debounce/generation/expiry state machine into a coordinator with injected clock, AX reader, workspace, and event-monitor protocols. Add universal (`arm64` + `x86_64`) build, Developer ID signing, `notarytool` notarization, and DMG/zip/Homebrew Cask release workflow (plus optional Sparkle updater).
   - **Risks**: Without Developer ID signing, every update invalidates macOS TCC Accessibility grants and forces manual re-approval; notarization requires a paid Apple Developer account and CI secrets.
   - **Acceptance checks**: Unit tests cover debounce cancellation, stale-selection rejection, app-switch/scroll/key dismissal, and permission revocation; CI passes `swift test` and produces a verified universal bundle; upgrading a Developer-ID-signed build preserves Accessibility permission without re-prompting.

### Gaps
- Exact prioritization between PopClip `.popclipext` compatibility vs. a simpler native/Omapop-style action format cannot be determined from local code alone and depends on product direction synthesized with the PopClip and Omapop research tracks.
- Real-world AX compatibility failure rates across specific third-party apps (e.g., VS Code/Electron, JetBrains IDEs, Ghostty/iTerm2, Arc/Chrome, PDF viewers) were not empirically measured in this research pass and require manual or UI-test benchmarking.
