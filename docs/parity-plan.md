# HoverPop feature parity plan

Planning baseline: `a19e7ba`. This is a proposed delivery sequence for one developer. The app is now called HoverPop. The baseline predates the rename.

## Delivery sequence

See the [sourced comparison](../reports/HoverPop%20parity%20and%20naming.md) for the product decisions. Estimates are incremental developer-days for one experienced macOS engineer including tests and documentation. They assume native AppKit, a source-build release and access to test Macs. These are planning ranges, not measured velocity. Re-estimate after R1 and the R3 compatibility prototype.

| Release | Increment | Scope and exit test |
|---|---:|---|
| R1a · Foundation | 5–8 days | Merge PRs 1–4 below. Existing mouse workflows still work. Users can pause, reorder, disable and exclude without losing settings. |
| R1b · Daily use | 10–17 days | Finish PRs 5–8. Pass the application matrix below, recording unsupported cases. Ship this first public milestone at 15–25 days total. |
| R2 · Mac workflows | 10–18 days | Add Dictionary, spelling suggestions and replacement, folders, separators, duplicate and rename, text or icon styles, browser rules and AppleScript control. Test multilingual text, nested navigation, two differently configured Search actions and unsupported browsers. |
| R3 · Declarative extensions | 10–20 days | Import a documented subset. A custom search, filtered URL action and shortcut package must install, toggle, execute and uninstall. Unsupported code produces a clear diagnostic, never a partially working install. |
| R4 · Scripted extensions and catalog | 25–50+ days | Deliver reviewed package discovery, script execution, dynamic menus and macOS adapters in separate increments. Publish a per-extension compatibility table. Pass the trust and execution tests below. |
| R5 · Sync and release | 10–20+ days | Sync layout, packages and action options across two Macs. Keep exclusions local and credentials in Keychain. Test offline edits, conflicts, removal and revoked trust. Verify a signed, notarized upgrade and preserve local builds. |

Budget 3–5 full-time weeks for R1 and 5–9 weeks cumulatively through R2. The full proposed scope totals roughly 70–133+ developer-days. This excludes ongoing catalog maintenance, any Linux port, identity enrollment delays and a guarantee that every third-party package works. The audit’s shorter plug-in estimate is useful for a prototype only. A working parser does not establish runtime compatibility.

## First pull requests

| Order | Scope | Evidence required to merge |
| --- | --- | --- |
| 1 | Capture the five current actions as regression fixtures. Extract the generation check and dismissal transitions from `HoverPop.swift` into a testable session model. Leave event monitoring in AppKit. | A delayed read after scroll, typing, app switch or a second selection cannot reopen the panel. Clicking near expiry runs at most once. Moving the same words to a different known range cancels the action. |
| 2 | Move the action enum out of `ActionPanel.swift`. Give actions stable IDs, titles, icons, eligibility rules and an execution handler. Replace `hasLink` with an ordered list. Keep `WebActions` and `Shortcut` as adapters. | Existing installations retain order and behavior. Test zero, one and many buttons, both screen edges, two monitors and mixed scale factors. An empty list never opens a blank panel. |
| 3 | Add an in-memory selection context with source bundle ID, selection, detected content and editable, read-only or unknown status. Evaluate rules on the reader queue. Revalidate in `Selection.isCurrent()` before dispatch and again before applying asynchronous output. | Never mutate a known read-only target. For unknown targets preserve existing shortcut behavior but disable automatic replacement. A delayed result after a focus change cannot type into the new app. |
| 4 | Add a Settings window from the menu bar. Persist only versioned preferences and stable action IDs. Support enable, reorder, reset, pause and app exclusions. Check exclusions before reading Accessibility data and invalidate pending work on policy changes. | Relaunch restores settings. Unknown IDs and corrupt preferences recover safely. Paused and excluded apps produce zero selection reads. Launch at Login continues working. |

PRs 1–3 are the shared prerequisite for new actions. Build the settings UI against fixture data while the session work is underway. Avoid a public plug-in API until at least two different kinds of action use the same interface.

## R1b pull requests

5. **Contextual actions.** Require clipboard text for Paste and hide Cut and Paste in read-only views. Give terminals a separate paste policy and suppress Cut. Add Reveal in Finder for a single existing local path, including spaces and home-relative paths. Resolve paths off the main thread. Test read-only pages, empty clipboards, folders and nonexistent paths.
6. **Search and link actions.** Extend `WebActions` to return ordered links. Add provider presets and custom templates, exact phrase search, copy links, plain-text editing modifiers and a confirmation for large batches. Test percent encoding, Unicode, duplicate links and punctuation against the existing JSON fixtures. Handle special schemes only from an explicit allowlist.
7. **Invocation.** Add a configurable global shortcut and keyboard navigation. The current key monitor dismisses on any key. Scope keyboard handling to explicit invocation and verify arrows, Return and Escape never also edit the source. Model caret-only long press separately because `Selection.readContent` rejects blank text. Verify focused element and caret position again before Paste. Cancel on movement, suppression modifier or focus loss.
8. **Presentation.** Extend `Placement` with drag direction, above and below preferences, pointer-distance dismissal and an overflow page. Add tooltips, accessible names, light and dark modes, size, drag threshold and selection limit controls. Triple-click should refresh in place. Verify keyboard reachability and VoiceOver labels on overflow items.

## Decisions before later releases

- **App coverage.** For each failure in R1, distinguish inaccessible selection, incorrect location and ignored shortcuts. Prototype explicit user-triggered copy fallback only if significant gaps remain. Do not probe on passive selection. In R2, publish a browser-by-browser matrix for URL detection, website rules, current-browser routing and background tabs. If a configured rule cannot be evaluated, suppress automatic display for that browser.
- **Extension contract.** Before choosing a YAML dependency, inventory a fixed set of 20 representative, versioned packages across URL templates, key sequences, regex and app requirements, options, scripts, modules and native integrations. Record expected output and limitations. In R3 support selected snippets and local package folders first. Preview requested actions, reject unsupported fields, cap file sizes, and require explicit enablement. Test unknown formats and changed packages.
- **Runtime.** Split R4 into JavaScript modules, shell execution, AppleScript, Shortcuts and Services, then catalog delivery. Define limits for time and output, cancellation, explicit network access, Keychain-backed options, and copy, preview or replace results. Never run untrusted code simply because text was selected. Treat shell scripts as trusted user code. Require renewed review after changes. Verify a stale result cannot overwrite text or the clipboard. Test each fixture in editable and read-only contexts, including copy with feedback when replacement is unavailable.
- **Catalog and sync.** Confirm distribution rights and provenance before bundling packages. Keep downloads optional, validate reviewed versions and test rollback. Sync must never silently enable new code. Verify account and entitlement requirements before committing to iCloud. Local import and export can ship independently. Test upgrades from the previous bundle identifier before distribution.

## Release checks

- Run `swift test` with full Xcode and `make` with the standalone Command Line Tools. Preserve the macOS 13 deployment target unless a separate support decision changes it.
- Record pass, unsupported or regression by app and OS for TextEdit plain and rich text, Safari, Chromium, Preview PDFs, VS Code and Terminal. Include password fields, revoked Accessibility permission, empty selections, long Unicode text, keyboard layouts and multiple displays. Use synthetic test content.
- Compare selection-to-panel latency against the baseline on the same Mac. Separate the existing 80 ms delay from Accessibility and rendering time. Avoid adding network, script or disk waits to that path.
- Verify passive selection never writes the clipboard, records text or sends data externally. Test an intervening clipboard change during every explicit paste workflow. Never restore over newer user content.
- For each release, update the README with actual supported triggers, app limitations, data sent by each network action and recovery instructions. Keep signing, distribution separate from the feature changes.
