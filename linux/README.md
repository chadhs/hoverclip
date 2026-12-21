# HoverPop for Omarchy

This Copy-only plugin adds a small, non-focusing toolbar to the Omarchy shell.
Select text with the mouse, hover over the icon for its Copy tooltip, and click
to copy plain text. The toolbar expires after five seconds. Click the bar icon
to pause, exclude the current app, toggle fullscreen disabling, or quit.

## Build and verify

HoverPop for Omarchy is a pure QML and Hyprland Lua plugin with no native build
step. It targets Omarchy 4.6.1, Hyprland 0.57 with Lua, Quickshell,
`wl-clipboard`, and `jq`. Running tests also uses Lua and Node.js.

```sh
cd ~/src/chadhs/hoverpop/linux
make
make test
make render
```

The test suite exercises Hyprland gesture, overlay, and exclusion rules, QML
selection correlation and placement logic, and isolated installation without
accessing desktop selections or your clipboard. The optional `make render`
check uses Omarchy's preview tool and local Solarized Dark and Light palettes
in `~/.config/omarchy/themes`.

## Install for one user

Omarchy's Git installer expects a manifest at the repository root. Because this
is a multi-platform repository, Make assembles a manifest-rooted bundle under
`build/io.github.chadhs.hoverpop` and copies it to
`~/.config/omarchy/plugins/io.github.chadhs.hoverpop`. No `sudo` is needed.

```sh
make install
omarchy-shell shell rescanPlugins
omarchy plugin enable io.github.chadhs.hoverpop --section right
```

To remove it:

```sh
omarchy plugin disable io.github.chadhs.hoverpop
make uninstall
omarchy-shell shell rescanPlugins
```

Keep the widget on the built-in bar so the service receives Omarchy's
session-lock signal. The installer refuses an unmanaged destination, cleans up
obsolete files from earlier versions, and leaves other plugins (including
Omapop) untouched.

### Arch package

Run `make dist` followed by `makepkg` in this directory to build a local Arch
package (`arch=('any')`). After editing sources, regenerate the tarball and
update the checksum with `updpkgsums` before rebuilding. After installing the
package, run `hoverpop-plugin install` or `hoverpop-plugin uninstall` as your
regular user.

## Per-app and game exclusions

Click the HoverPop bar icon to:

- **Pause / Resume** HoverPop globally.
- **Disable in `<app>`** — adds or removes the active window's Hyprland class
  (or its matching wildcard rule) in your exclusion list.
- **Disable in fullscreen** (on by default) — suppresses HoverPop whenever a
  window is in true fullscreen (`fullscreen == 2`), such as games or fullscreen
  video, while keeping maximized windows (`fullscreen == 1`) working.
- **Quit HoverPop** — stops HoverPop for the current shell session.

Exclusions and fullscreen settings are stored in HoverPop's entry in
`~/.config/omarchy/shell.json` and can also be edited with `omarchy bar set`:

```sh
omarchy bar set io.github.chadhs.hoverpop excludedApps 'steam_app_*,gamescope,lutris,heroic'
omarchy bar set io.github.chadhs.hoverpop disableInFullscreen true --json
```

Exclusions are enforced inside Hyprland's Lua engine before any IPC event is
sent or any child process is spawned, so excluded apps and fullscreen games see
zero background activity.

## How it works

- **Compositor gesture engine (`plugin/engine.lua`):** Installs 10
  non-consuming Hyprland mouse bindings (`mouse:272`–`276` and scroll) plus a
  key-press cancellation listener that discards the keycode (no keylogging).
  Recognizes drags of at least 3 logical pixels, double-click, triple-click,
  and Shift-click. Click-through overlays (`keyboard_interactivity == 0`, such
  as `omarchy-notifications` and `omarchy-dock`) do not block windows
  underneath, while interactive overlays (`keyboard_interactivity > 0`, such as
  launchers and menus) do. Shared mouse keys are never unbound.
- **Selection correlation (`plugin/Service.qml`):** Watches Wayland `PRIMARY`
  selection change notifications via `wl-paste --primary --watch` (checking
  `CLIPBOARD_STATE` to ignore cleared or `sensitive` selections). After an
  80 ms settle delay following a mouse gesture (with up to 220 ms extra wait
  for slower apps), HoverPop checks that `PRIMARY` actually changed during that
  gesture, then runs a single size-bounded (256 KiB) plain-text `wl-paste`
  read. Stale selections, non-text drags, whitespace-only selections, and
  keyboard-only selections stay silent.
- **Popup and Copy (`plugin/Popup.qml`, `plugin/Placement.js`):** Renders a
  compact non-focusing overlay styled from the active Omarchy theme. Positions
  above the release point by default (below when near the top edge or dragging
  downward), clamped within the active monitor and never under the pointer.
  Clicking **Copy** reconfirms the window and selection state with Hyprland and
  writes plain UTF-8 text to the regular clipboard via `wl-copy`. The regular
  clipboard is never read or modified unless you explicitly click **Copy**.

## Limits and dogfooding

- Placement anchors near the mouse release point rather than an accessibility
  character bounding box.
- Applications must publish mouse selections to Wayland's `PRIMARY` selection.
  Custom canvas editors that do not update `PRIMARY` will not trigger the
  toolbar.
- Standard browsers, GTK, and Qt do not publish password fields to `PRIMARY`,
  and `x-kde-passwordManagerHint` selections are skipped, but HoverPop does not
  query AT-SPI roles.

### Manual check

1. Copy a disposable sentinel such as `before-hoverpop` to your regular
   clipboard.
2. Drag-select and double-click disposable text in Chromium, Slack, T3 Code,
   Omawrite, LibreOffice Writer, Ghostty, and foot — including near the right
   and bottom edges of both monitors at 1.6× scaling.
3. Confirm dismissing a toolbar (outside click, typing, scrolling, or waiting
   5 seconds) leaves `before-hoverpop` intact, and clicking **Copy** replaces
   it with the exact selected text without stealing keyboard focus.
4. Confirm keyboard-only selections (`Shift+Arrow`, `Ctrl+A`) and password
   inputs do not show the toolbar.
5. Open the bar icon menu, click **Disable in `<app>`**, confirm selections
   stay silent in that app, then toggle it back on and verify fullscreen games
   remain silent with **Disable in fullscreen** enabled.
