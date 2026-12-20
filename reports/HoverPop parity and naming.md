# HoverPop parity and naming

**Ship a configurable native toolbar first.** The current app already handles mouse selection, secure-field exclusion, multiple displays, browser text markers and stale selections. Preserve those behaviors. The biggest immediate improvement is to show only useful actions, let people decide where the bar appears and make it usable without a mouse. The largest long-term investment is running and maintaining other developers’ extensions.

[Engineering plan and acceptance checks](../docs/parity-plan.md) · [Local code audit](../research_notes/HoverPop%20parity%20and%20naming/implementation.md) · [Name screening](../research_notes/HoverPop%20parity%20and%20naming/naming.md)

## What counts as parity

Compared on December 19, 2026 against [PopClip’s published history, including 2026.11](https://www.popclip.app/changelog) and [Omapop’s public README](https://github.com/jondkinney/omapop). This is a documentation comparison with a source audit of HoverPop at `a19e7ba`. No side-by-side competitor testing was performed. Omapop runs on Omarchy and Hyprland. Match its workflows using macOS APIs. Linux compositor integration and Linux-specific key mapping fall outside this plan.

| Workflow | HoverPop now | PopClip | Omapop | Target |
|---|---|---|---|---|
| Invoke and dismiss | Drag, repeated clicks, Shift-click, timeout and input dismissal | Long press, shortcut, keyboard navigation, suppression, AppleScript | Optional long press, shortcut, suppress modifier, distance dismissal, triple-click refresh | R1, automation in R2 |
| Editing | Cut, Copy and Paste always offered on selection | Editable and clipboard checks, plain-text variants | Terminal-aware checks, read-only transformation fallback | R1 |
| Search and links | Google and first HTTP(S) link | Multiple providers, exact phrase, multiple links, copy links, browser targeting | Custom provider, exact phrase, suppress Search on URL-only input, multiple links | R1, browser integration in R2 |
| Local actions | None beyond editing | Reveal in Finder, Dictionary, Spelling | Reveal in Files, no Dictionary or Spelling | Reveal in R1, language tools in R2 |
| Settings | Login toggle | Automatic mode, app and website rules, size, color, placement | App exclusions, threshold, selection size, terminal and placement controls | R1–R2 |
| Organize | Fixed dark bar and fixed order | Rename, duplicate, icons, folders, separators, delete | Overflow, submenus, extension toggles and options | R1–R2 |
| Extend | No importer or runtime | Snippets, packages, scripts, dynamic modules, macOS integrations | Reviewed subset, local packages, scripts, modules, per-content enablement | R3–R4 |
| Transfer between Macs | No action preferences | iCloud for extensions, layout and action options, Keychain for secrets | User-managed config files | R5 |

Sources for the table include PopClip’s [interaction guide](https://www.popclip.app/guide/basics), [built-ins](https://www.popclip.app/guide/actions), [settings](https://www.popclip.app/guide/settings), [organization](https://www.popclip.app/guide/organizing), [developer reference](https://www.popclip.app/dev/) and [sync scope](https://www.popclip.app/kb/sync), plus Omapop’s [button rules](https://github.com/jondkinney/omapop#when-each-button-appears) and [extension format](https://github.com/jondkinney/omapop#writing-your-own).

Three differences warrant explicit defaults. Keep Search available on a URL as it is today, with an option to hide it. Ship long press disabled to avoid surprising existing users. Make hard app exclusions apply even to keyboard invocation, while turning automatic appearance off still allows manual use. Treat these as product choices when comparing behavior.

## Naming decision

**HoverPop** was selected for the Mac toolbar. The earlier [name screening](../research_notes/HoverPop%20parity%20and%20naming/naming.md) documents the initial shortlist and rejected alternatives.

The December 2026 follow-up found no exact US Mac App Store or Homebrew match. Prior unrelated uses include a [JavaScript image popup](https://github.com/modrockermarketing/Hoverpop) and an [iOS icon effect](https://buufjuiced.yourepo.com/pack/effects-hoverpop). The .com domain was registered and the .app registry returned no record. These checks do not establish trademark clearance or guarantee domain availability.
