# HoverPop for Omarchy

Select text with the mouse to show **Open link**, **Search**, **Cut**, **Copy**,
and **Paste** in a non-focusing toolbar.  Hover over a button for its label.
HoverPop follows the active Omarchy theme. The toolbar expires after five seconds. Click the bar icon
to pause, exclude the current app, toggle fullscreen disabling, or quit.

## Build and verify

HoverPop for Omarchy is a pure QML and Hyprland Lua plugin with no native build
step. It targets Omarchy 4.6.1, Hyprland 0.57 with Lua, Quickshell,
`wl-clipboard`, `xdg-utils`, `util-linux`, and `jq`. Running tests also uses Lua and Node.js.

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

## Toolbar preferences

Click the HoverPop bar icon and choose **Settings…**.  Toggle a row to
show or hide its action.  Use the arrows to reorder the toolbar.  Choose
a search provider, add a window class or wildcard, or exclude the application
that was active when you opened the panel.  **Save** applies the changes to
all monitors and persists them in Omarchy's shell configuration.  **Cancel**,
Escape, and outside clicks discard panel edits.  Quick toggles in the bar
menu still apply immediately.

These settings are also available from the command line.
For example, to put Copy first, use DuckDuckGo, and hide Paste:

```sh
omarchy bar set io.github.chadhs.hoverpop actionOrder 'copy,link,search,cut,paste'
omarchy bar set io.github.chadhs.hoverpop searchEngine DuckDuckGo
omarchy bar set io.github.chadhs.hoverpop disabledActions paste
```

- `actionOrder` defaults to `link,search,cut,copy,paste`.  Missing actions are
  appended.  Use `disabledActions` to hide actions.  No eligible buttons means
  no toolbar.
- `searchEngine` supports Google (default), DuckDuckGo, Bing, Brave, Kagi, and
  Custom.  Set `customSearchURL` to an HTTPS URL with exactly one `***` in the
  path or query and no credentials.  Invalid custom templates hide Search.
  Only clicking Search sends the trimmed selection to the chosen provider.
- Open link recognizes whole HTTP(S) addresses and bare domains, removes
  duplicates, and asks before opening more than five links.  Search and Open
  link pass URLs to `xdg-open`.  URLs can appear in process arguments and
  browser history.  Pause or quit to cancel queued links.
- Copy immediately sends the selected plain text to `wl-copy`.  Cut does the
  same and then requests Ctrl+X from the original window.  Paste requests
  Ctrl+V there.  The app decides whether editing is possible.  On read-only
  text Cut may only copy.  No action reads the regular clipboard.
- The Omarchy terminal tag and `terminalClasses` identify terminals.  Cut is
  hidden there and Paste uses Ctrl+Shift+V.  Both editing actions recheck
  the original window, class, process, and exclusions before sending a key.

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

Hyprland ignores gestures in excluded apps before sending a press event.
The plugin's shared bindings, heartbeat, and PRIMARY watcher remain active.
Pause or disable the plugin if a game's policies require it.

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
- **Toolbar (`plugin/Popup.qml`, `plugin/Placement.js`):** Renders a
  compact non-focusing overlay styled from the active Omarchy theme. Positions
  above the release point by default (below when near the top edge or dragging
  downward), clamped within the active monitor and never under the pointer.
  A change to the source window or PRIMARY selection dismisses the toolbar.
  The Copy and Cut buttons use the in-memory snapshot for that gesture.

## Limits and dogfooding

- Placement anchors near the mouse release point rather than an accessibility
  character bounding box.
- Applications must publish mouse selections to Wayland's `PRIMARY` selection.
  Custom canvas editors that do not update `PRIMARY` will not trigger the
  toolbar.
- HoverPop relies on applications to protect password fields.  It skips
  sensitive offers and `x-kde-passwordManagerHint` and does not query AT-SPI
  roles.  The watcher discards input and reports selection state only.

### Manual check

1. Copy a disposable sentinel such as `before-hoverpop` to your regular
   clipboard.
2. Drag-select and double-click disposable text in Chromium, Slack, T3 Code,
   Omawrite, LibreOffice Writer, Ghostty, and foot — including near the right
   and bottom edges of both monitors at 1.6× scaling.
3. Confirm dismissing a toolbar (outside click, typing, scrolling, or waiting
   5 seconds) leaves `before-hoverpop` intact, and clicking **Copy** replaces
   it with the exact selected text without stealing keyboard focus.
4. Select `example.org` twice and check it opens once.  Select six distinct
   example domains and cancel the confirmation.  Test Search with `C++ & 猫`.
   In a disposable editor, Cut and Paste should replace only the source
   selection.  In a terminal verify Cut is absent.
5. Confirm keyboard-only selections (`Shift+Arrow`, `Ctrl+A`) and password
   inputs do not show the toolbar.
6. Open the bar icon menu, click **Disable in `<app>`**, confirm selections
   stay silent in that app, then toggle it back on and verify fullscreen games
   remain silent with **Disable in fullscreen** enabled.
