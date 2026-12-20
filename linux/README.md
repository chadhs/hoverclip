# HoverPop for Omarchy

This Copy-only prototype adds a small, non-focusing toolbar to the Omarchy shell.
Select text with the mouse, hover over the icon for its Copy tooltip and click
to copy plain text. The toolbar expires after five seconds. Click the bar icon
to pause, resume or quit. Quit stops HoverPop for this service instance. Reload
the plugin or disable and enable it again to restart.

## Build and verify

The prototype targets Omarchy 4.6.1, Hyprland 0.57 with Lua, native Wayland with
ext-data-control, Quickshell and a working AT-SPI bus. Building needs GNU
Make, Rust with Cargo (tested with 1.98), a C toolchain, pkgconf, libdbus,
jq, and Omarchy's plugin validator. Tests also use Lua, Node.js, Python with
dbus-python and PyGObject, and dbus-daemon.

```sh
cd ~/src/chadhs/hoverpop/linux
make
make test
make render
```

The tests use synthetic gestures, mock accessibility objects, a private D-Bus
daemon and a socket pair simulating the Wayland compositor. They exercise the
compiled helper and a temporary installation without accessing desktop
selections. The optional render check uses Omarchy's preview tool and local
Solarized Dark and Light palettes in ~/.config/omarchy/themes. It prints local
PNG paths. The service in the preview has no shell host and installs no bindings.

## Install for one user

Omarchy's Git installer requires a manifest at the repository root. This is a
multi-platform repository, so Make assembles a manifest-rooted bundle under
`build/io.github.chadhs.hoverpop` and copies it to
`~/.config/omarchy/plugins/io.github.chadhs.hoverpop`. No sudo is needed.
Installation and enabling are separate actions.

```sh
make install
omarchy-shell shell rescanPlugins
omarchy plugin enable io.github.chadhs.hoverpop --section right
```

Disable before upgrading, then repeat installation and enabling. To remove it:

```sh
omarchy plugin disable io.github.chadhs.hoverpop
make uninstall
omarchy-shell shell rescanPlugins
```

Keep the widget on the built-in bar. The service uses its session-lock signal
and stays inactive without it. The installer refuses an unmanaged destination and
leaves other plugins, bar settings and unrelated files alone. Omapop can stay enabled. Both tools can
respond to the same gesture, so their popups can overlap. HoverPop has a
single Copy icon and its own pause control. When Omapop reports a reload,
HoverPop checks for missing mouse bindings by description and restores its
own missing entries. It never unbinds shared keys.

### Arch package

Run `make dist` followed by `makepkg` in this directory to build a local Arch
package. The PKGBUILD uses a reproducible source archive from the checkout.
After editing the sources, regenerate the archive and update the PKGBUILD
checksum with `updpkgsums` before rebuilding. The package stages a shared
bundle and a user command. After package installation, use
`hoverpop-plugin install` or `hoverpop-plugin uninstall` in place of the
corresponding Make targets. Enabling and disabling work as above. Reinstall
the user copy after package upgrades.

## How it works

- Hyprland runs `plugin/engine.lua` through the service's bounded hyprctl
  call. Non-consuming mouse bindings recognize a drag of at least three
  logical pixels, Shift-click and successive clicks within five pixels and
  450 ms. A third click supersedes an earlier request. Any key press, even
  a modifier alone, cancels pending gestures and dismisses the toolbar.
  Hold Shift before clicking to extend a selection. Gestures must land in
  the active window and outside mapped top or overlay surfaces. No key
  identity or window title is sent to the shell.
- The service waits 80 ms, then starts a helper for that gesture. Each request
  has its own process, pipe, generation and deadline. A newer gesture, outside
  press, scroll, typing, window or workspace switch, lock or timeout invalidates
  pending work. An instance ID on the compositor event socket distinguishes
  service reloads. It is visible to other local clients. Shared
  mouse keys are never unbound. A single set of forwarding callbacks becomes
  inert on disable, or after a missed renewal following an abnormal shell exit.
  Hyprland clears them on configuration reload. The service reinstalls after
  a reload and retries up to three times after a missing acknowledgement.
- The helper queries AT-SPI via D-Bus. It matches the compositor PID to a
  unique bus owner and active window, hit-tests both gesture endpoints and
  checks both ancestor chains. Before requesting text it verifies roles,
  attributes, visible and showing states, a single range, and matching offsets.
  Browser documents may own the selection above the hit leaf. Two distinct text
  leaves must share a single selected range. Distant short selections are
  rejected before the text read. A margin must be near the range and belong
  to its container. A reported character offset must agree with the range,
  even in a margin. A drag must match the range boundaries. When AT-SPI
  identifies the moving end, the release must match it. Shift-click must
  also match that end. Multi-clicks, including double-click-and-drag,
  must land inside the selected word or paragraph.
- Every document gesture checks AT-SPI's `Document.GetTextSelections`.
  The helper prefers the object advertising the Document interface over a
  document role alone. A split, empty, or contradictory response suppresses
  the toolbar. If the method is explicitly unsupported, only a drag with
  both endpoints mapped can qualify. A browser may represent a selected child as a single embedded
  object. HoverPop verifies the hyperlink target before following it and
  rejects mixed text and objects. Chromium uses physical hit coordinates,
  logical browser controls, and physical web text coordinates.
  Placement converts back to logical pixels on the release monitor.
- QML receives eligibility, bounds and status only. The toolbar uses Omarchy
  popup colors and a layer-shell surface with keyboard focus disabled. It
  prefers a nearby selection, falls back to the pointer for tall or missing
  bounds, and moves below when space is tight or the button would appear
  under the pointer. Only the button accepts clicks. Lua confirms the hit
  box before the toolbar appears and cancels if the cursor has moved into it.
- While visible the helper rechecks the selection about every 300 ms. Copy
  validates the same application, window, hit objects, selection owner, offsets
  and exact text, asks the compositor to confirm the gesture is still current,
  then validates again. The helper closes its accessibility connection and
  waits for the service to authorize the handoff before offering plain text to
  the regular Wayland clipboard. It keeps serving that copy in memory until
  replaced or stopped. Quitting or reloading can end clipboard ownership.
  Clipboard managers and other plugins have independent policies.

There is no PRIMARY fallback, passive clipboard access, shortcut injection,
selection history, telemetry, text logging, standalone daemon or autostart file.

## Limits and dogfooding

Accessibility coverage is experimental. The application must expose its
accessibility tree. HoverPop does not enable it or change desktop settings.
If a selection spans separate accessible objects, such as two paragraphs
in Writer, HoverPop stays hidden unless one text object exposes the entire
range. It cannot combine fragments from multiple objects.
Missing or ambiguous identity, unknown roles, sensitive attributes,
hidden nodes, unsupported character hit-testing,
multiple ranges, unresolved embedded objects, whitespace-only text, ranges over 65,536
characters and timeouts suppress the toolbar. The helper depends on accurate
toolkit classifications. It cannot identify secrets in an ordinary text field
or correct a mislabelled accessible. A changed selection may remain visible
until the next poll. Selection validation and clipboard ownership are separate
system operations. A change between them cannot be made atomic.

Use disposable content only. Start with a scratch document containing
`alpha café omega` twice on separate lines. Before testing, copy a disposable
sentinel such as `before-hoverpop` using the application. Check the regular
clipboard by pasting into a separate scratch document. Record the app version,
gesture, monitor, scale, theme and outcome without recording selected text.

| Application | Manual exercise | Expected result |
| --- | --- | --- |
| Chromium | Drag in a paragraph, double-click in the address bar, triple-click a paragraph and try a dummy password input. | Web text and browser controls align at 1.6×. Password input stays silent. |
| Omawrite | Select a word, Shift-click to extend, then click Copy. | The toolbar follows a verified range and the editor keeps keyboard focus. |
| LibreOffice Writer | Try Shift-click, margin drags and backward drags across paragraphs, then select identical words at different offsets. | Only the full current range can copy. Split ranges stay silent. |
| Ghostty | Select disposable printed text, then scroll. | Copy requires an accessible text range. Scrolling dismisses it. |
| foot | Try drag, double-click and Shift-drag in mouse-reporting mode. | Mouse behavior is preserved. Without AT-SPI evidence there is no popup. |

Repeat on both 3840×2160 outputs at scale 1.6, near each edge and with both
Solarized variants. Check the hover tooltip, a normal click, a two-pixel drag,
a three-pixel drag, keyboard-only selection and five-second expiry. Check
outside clicks, typing, lock, launcher overlays, workspace and window switches
during settling and while visible. Move the pointer to the proposed button
position during settling and check that the button stays hidden. Try a
second click where the button was
while Copy is being validated. Confirm the sentinel survives every dismissed or rejected
gesture. Verify an explicit Copy pastes exactly once per paste, including
Unicode and surrounding whitespace. Pause, resume, quit, reload twice and
disable. Check that only one HoverPop responds while enabled and that Omapop
and other mouse bindings keep working. Treat missing coverage as a finding
to investigate with synthetic fixtures. Never enable a clipboard fallback.
