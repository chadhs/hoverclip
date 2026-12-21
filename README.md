<img src="macos/Resources/HoverPop.svg" width="104" alt="A floating bar above an angled highlight">

# HoverPop

Select text to open links, search the web, cut, copy, or paste. [Customize the toolbar](#settings) to choose which actions appear, arrange them, and exclude apps.

HoverPop supports **macOS**, **Windows 11**, and **Omarchy Linux**:

- [Install on macOS](#macos)
- [Install on Windows 11](#windows-11) ([full Windows guide](windows/README.md))
- [Install on Omarchy Linux](#omarchy-linux) ([full Omarchy guide](linux/README.md))

| Dark · Default order (macOS) | Light · Copy moved before Cut (macOS) |
| --- | --- |
| <img src="docs/hoverpop.png" width="211" alt="Dark toolbar with Open link, Search, Cut, Copy, and Paste"> | <img src="docs/hoverpop-light.png" width="211" alt="Light toolbar with Open link, Search, Copy, Cut, and Paste"> |

## Install HoverPop

### macOS

Build HoverPop on your Mac with Apple’s free Command Line Tools. **You don’t need a paid Apple Developer membership or a signing certificate.** The build signs the app locally for your Mac.

HoverPop targets **macOS 13 or later** and needs **Swift 5.9 or later** to build. We’ve tested it on Apple silicon running macOS 27.2.1 with Swift 6.4.2. We haven’t run it on Intel Macs or earlier macOS versions yet.

#### 1. Get the free tools

Press **⌘ Space**, type **Terminal**, and press Return. If you don’t already have Xcode or the Command Line Tools, run this command in Terminal.

```sh
xcode-select --install
```

Click **Install** and wait for the [Command Line Tools](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools) to finish installing. If macOS says they’re already installed, continue.

On macOS Ventura, run `swift --version` before building. If it reports a version earlier than 5.9, update macOS and the Command Line Tools in **System Settings → General → Software Update**. If you use full Xcode, [Xcode 15.0 with Swift 5.9 requires macOS 13.5 or later](https://developer.apple.com/xcode/system-requirements).

#### 2. Download and build

1. On this repository’s GitHub page, click **Code → Download ZIP**. If your browser didn’t extract the ZIP, double-click it in Finder. Skip this download if you already have the source folder.
2. In Terminal, type `cd` followed by a space. Drag the repository folder containing `Makefile` and the `macos` folder from Finder into Terminal, then press Return.
3. Paste the command below and press Return. The first build may take a few minutes.

```sh
make && open -R build/HoverPop.app
```

When the build succeeds, Finder selects **HoverPop.app** in the `build` folder.

#### 3. Install and grant permission

1. In Finder, copy the selected app (⌘C), open Applications (⇧⌘A), and paste (⌘V).
2. Open **HoverPop** from Applications. Its icon appears in the menu bar. There’s no Dock icon or main window.
3. When prompted, open **System Settings → Privacy & Security → Accessibility** and turn on **HoverPop**. If it’s missing, click **+** and select `/Applications/HoverPop.app`.

HoverPop uses [Accessibility access](https://support.apple.com/guide/mac-help/allow-accessibility-apps-to-access-your-mac-mh43185/mac) to read selected text and send editing shortcuts. Only grant this access to a build you trust.

#### 4. Check that it works

In TextEdit, type `Meet me at example.com`. Drag across the whole sentence and release the mouse. With the default settings, you should see all five actions. Select just `Meet me` and the link button disappears.

### Windows 11

HoverPop for Windows is a standalone .NET 10 WPF app for **Windows 11 (x64)** with no third-party runtime dependencies. Building from source requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). A published portable folder is self-contained and doesn’t require a separate .NET runtime install.

#### 1. Download and build

Clone this repository (or click **Code → Download ZIP** and extract it), open PowerShell in the repository root, and publish a self-contained portable folder:

```powershell
dotnet publish windows/HoverPop/HoverPop.csproj -c Release -r win-x64 --self-contained true -o windows/publish/HoverPop-win-x64
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item windows/README.md windows/publish/HoverPop-win-x64/README.md
Copy-Item LICENSE windows/publish/HoverPop-win-x64/LICENSE
```

To run directly from source instead of publishing a portable folder:

```powershell
dotnet run --project windows/HoverPop/HoverPop.csproj -c Release
```

#### 2. Launch and check that it works

1. Move `windows/publish/HoverPop-win-x64` to a folder you want to keep and launch `HoverPop.exe`. Its icon appears in the Windows notification area (system tray).
2. Right-click the tray icon to toggle **Launch at Login**, open **Settings…**, or choose **Quit HoverPop**.
3. In Notepad, type `Meet me at example.com`. Drag across the whole sentence and release the mouse. With the default settings, you should see all five actions. Select just `Meet me` and the link button disappears.

> **Note:** Local and CI builds are unsigned. Windows SmartScreen may prompt on first launch of a downloaded portable archive.

See the [Windows README](windows/README.md) for UI Automation details, limitations, and the full verification checklist.

### Omarchy Linux

HoverPop for Omarchy is a pure QML and Hyprland Lua shell plugin with no native build step. It targets **Omarchy 4.6.1** with **Hyprland 0.57 (Lua)**, **Quickshell**, `wl-clipboard`, `xdg-utils`, `util-linux`, and `jq`.

#### 1. Install for one user

Clone or download this repository, then run the commands below from the repository root. No `sudo` is needed. Because this is a multi-platform repository, `make install` assembles a manifest-rooted plugin bundle under `linux/build/io.github.chadhs.hoverpop` and copies it to `~/.config/omarchy/plugins/io.github.chadhs.hoverpop`.

```sh
cd linux
make install
omarchy-shell shell rescanPlugins
omarchy plugin enable io.github.chadhs.hoverpop --section right
```

Keep the widget enabled on the built-in bar so HoverPop receives Omarchy’s session-lock signal.

#### 2. Check that it works

In a text editor such as Omawrite or LibreOffice Writer, type `Meet me at example.com`. Drag across the whole sentence and release the mouse. With the default settings, you should see all five actions. Select just `Meet me` and the link button disappears.

#### Optional: Arch package or uninstall

- **Arch package:** From `linux/`, run `make dist` followed by `makepkg` to build a local `arch=('any')` package. After installing the package, run `hoverpop-plugin install` as your regular user, then run `omarchy-shell shell rescanPlugins` and `omarchy plugin enable io.github.chadhs.hoverpop --section right`.
- **Uninstall:** Run `omarchy plugin disable io.github.chadhs.hoverpop`, then `make uninstall` from `linux/` (or `hoverpop-plugin uninstall` if installed from the package), followed by `omarchy-shell shell rescanPlugins`.

See the [Omarchy README](linux/README.md) for architecture details, CLI configuration, and manual verification steps.

## Using HoverPop

Drag to select, double- or triple-click, or Shift-click to extend a selection. Keyboard-only selections don’t trigger the toolbar. Click elsewhere, type, scroll, or wait five seconds to dismiss it.

- **Open link** appears when the selection contains a web address. It opens each distinct HTTP or HTTPS address in your default browser, in selection order. Separate addresses with spaces or newlines. When you select multiple links, hover over the button to see how many will open. HoverPop asks before opening more than five links. Bare domains like `example.com` open over HTTPS.
- **Search** sends the selected text to your chosen search engine in your default browser. Google is the default.
- **Cut**, **Copy**, and **Paste**:
  - **macOS:** Uses the original app’s Command shortcuts. Paste replaces selected text in an editable field; read-only views may ignore Cut and Paste.
  - **Windows 11:** Copy writes plain Unicode text directly to the clipboard. Cut and Paste send `Ctrl+X` and `Ctrl+V` to the original app. Cut is hidden in Windows Terminal and the console host, and both Cut and Paste stay hidden when keyboard focus is in a different control from the selection.
  - **Omarchy Linux:** Copy sends the selected plain text to `wl-copy`. Cut copies and sends `Ctrl+X` to the original window, and Paste sends `Ctrl+V` (or `Ctrl+Shift+V` in terminals, where Cut is hidden).

Manage HoverPop from its status icon:

- **macOS (menu bar icon):** Open **Settings…**, toggle **Launch at Login** (if macOS requires approval, HoverPop opens Login Items in System Settings), or choose **Quit HoverPop**.
- **Windows 11 (right-click tray icon):** Open **Settings…**, toggle **Launch at Login**, or choose **Quit HoverPop**.
- **Omarchy Linux (bar icon):** **Pause / Resume**, **Disable in `<app>`**, toggle **Disable in fullscreen** (on by default), open **Settings…**, or choose **Quit HoverPop**.

## Settings

Open **Settings…** from the menu bar icon (macOS), right-click tray menu (Windows 11), or bar icon (Omarchy Linux).

- On **macOS** and **Windows 11**, changes apply immediately and are saved locally (Windows stores them in `%LOCALAPPDATA%\HoverPop\settings.json`).
- On **Omarchy Linux**, click **Save** in the settings panel to apply changes across all monitors and persist them in `~/.config/omarchy/shell.json` (**Cancel**, Escape, and outside clicks discard edits). Quick toggles in the bar menu apply immediately, and every option can also be set from the terminal with `omarchy bar set io.github.chadhs.hoverpop <key> <value>` (add `--json` for boolean options such as `disableInFullscreen`).

<img src="docs/settings.png" width="480" alt="HoverPop Settings on macOS with appearance and search controls, action checkboxes and reorder arrows, and the Add Applications button">

- **Appearance** (macOS; **Toolbar appearance** on Windows 11) sets the toolbar to Dark (the default), Light, or Automatic. Automatic follows the system appearance. On **Omarchy Linux**, HoverPop automatically follows the active Omarchy theme.
- **Search engine** offers Google, DuckDuckGo, Bing, Brave, Kagi, and Custom. For Custom, enter an HTTPS URL such as `https://example.com/search?q=***`. Use one `***` in the path or query for the encoded selection. Search stays hidden until the template is valid.
- **Actions** (**Toolbar actions** on Omarchy Linux) lets you turn buttons on or off and reorder them with the arrows. The top action appears on the left. Starting with the default order, move **Copy** up once to place it before **Cut**. If no actions apply, the toolbar stays hidden.
- **Excluded apps** (**App exclusions** on Omarchy Linux) skips apps before reading selected text:
  - **macOS:** Click **Add Applications…**, select one or more apps, then click **Exclude**. Click the minus button to remove an exclusion.
  - **Windows 11:** Click **Add applications…** and choose one or more `.exe` files (matched by executable name regardless of folder or capitalization). Select an entry and click **Remove** to undo it.
  - **Omarchy Linux:** Add a Hyprland window class or `*` wildcard (such as `steam_app_*`), click **Exclude current app**, or use **Disable in `<app>`** from the bar menu. **Disable in fullscreen** is enabled by default to stay out of games and fullscreen video while keeping maximized windows working.

## Updating

### Updating on macOS

**Moving from the previous app name?** Turn off Launch at Login in the old app and quit it first. Install HoverPop as a new app, grant it Accessibility access, and enable Launch at Login again if desired. The bundle identifier changed, so the old copy can remain installed separately. Remove it once you have verified HoverPop.

1. Repeat [Download and build](#2-download-and-build) with the latest ZIP. If you use Git, run `git pull --ff-only` in your checkout and rebuild there.
2. Choose **Quit HoverPop** from the menu bar. Copy the new app into Applications, choose **Replace**, and reopen it from Applications.
3. Try the [TextEdit check](#4-check-that-it-works) again. The [local signature can change with each build](https://developer.apple.com/documentation/technotes/tn3127-inside-code-signing-requirements), so macOS may ask you to approve Accessibility again. If the toolbar stays hidden even with permission enabled, [remove and re-add HoverPop](#troubleshooting-on-macos).
4. If you use **Launch at Login**, check that it still has a checkmark in HoverPop’s menu.

### Updating on Windows 11

1. Pull the latest changes (`git pull --ff-only`) or download the latest ZIP.
2. Right-click the tray icon and choose **Quit HoverPop**.
3. Re-run the `dotnet publish` command in [Install on Windows 11](#windows-11) and replace the files in your portable folder, then launch `HoverPop.exe`.
4. If you moved the portable folder to a new path, toggle **Launch at Login** off and back on so Windows registers the new executable location.

### Updating on Omarchy Linux

1. Pull the latest changes (`git pull --ff-only`) or download the latest ZIP.
2. From `linux/`, run `make install` followed by `omarchy-shell shell rescanPlugins`. The installer cleans up obsolete files from earlier versions while keeping your settings intact.
3. If you use the local Arch package, from `linux/` run `make dist`, run `updpkgsums` if you edited local sources, then run `makepkg`, reinstall the package, and run `hoverpop-plugin install` followed by `omarchy-shell shell rescanPlugins`.

## Troubleshooting

### Troubleshooting on macOS

- **Build fails.** Check that Terminal is in the folder containing `Makefile`. Run `swift --version`. If it’s older than 5.9, update the Command Line Tools in **System Settings → General → Software Update**.
- **No toolbar in TextEdit.** In [Settings](#settings), enable **Copy** and make sure TextEdit isn’t excluded. Try selecting text again. If the toolbar still doesn’t appear, open **System Settings → Privacy & Security → Accessibility** and turn on HoverPop. If it’s already on after an update, select the old entry and click **−**. Click **+**, choose `/Applications/HoverPop.app`, and turn it on again.
- **Works in TextEdit but not another app.** Check **Excluded apps** in [Settings](#settings). Some apps don’t expose selected text through Accessibility. HoverPop also skips secure text fields.
- **Search is missing.** Check that Search is enabled under **Actions**. If you chose **Custom**, switch to Google to test, then check that your HTTPS template contains exactly one `***` in its path or query.
- **Missing menu bar icon.** Check **System Settings → Menu Bar → Allow in the Menu Bar** if available. On macOS 27, [Thaw can hide apps launched outside Applications](https://github.com/thaw-app/Thaw/issues/1374). Quit the build copy in Activity Monitor and open `/Applications/HoverPop.app`.

### Troubleshooting on Windows 11

- **SmartScreen warning on first launch.** Local and CI builds are unsigned, so Windows SmartScreen may prompt before running a downloaded portable archive.
- **Toolbar is slow on the first selection in Edge, Chrome, or Electron apps.** Chromium builds its UI Automation accessibility tree on first request, so the first toolbar in a tab can take a moment. If an Electron app never shows the toolbar, launch it with `--force-renderer-accessibility`.
- **No toolbar in VS Code or custom canvas apps.** VS Code only exposes editor selections when `editor.accessibilitySupport` is enabled. Apps that don’t expose UI Automation `TextPattern` selections (such as custom-drawn canvases and some games) won’t trigger the toolbar.
- **No toolbar in Administrator windows.** When HoverPop runs unelevated, Windows UIPI prevents it from interacting with elevated (Administrator) windows.
- **Settings file error on startup.** If `%LOCALAPPDATA%\HoverPop\settings.json` can’t be read, HoverPop stops before monitoring selections. Repair or rename the file to reset to defaults and re-add your exclusions.

### Troubleshooting on Omarchy Linux

- **Toolbar doesn’t appear in an app.** Check the bar icon menu to make sure HoverPop isn’t paused, excluded for that app, or suppressed by **Disable in fullscreen**. Applications must also publish mouse selections to Wayland’s `PRIMARY` selection; custom canvas editors that don’t update `PRIMARY` won’t trigger the toolbar.
- **Plugin doesn’t show up or respond after installing.** Run `omarchy-shell shell rescanPlugins` and confirm the plugin is enabled on the bar (`omarchy plugin enable io.github.chadhs.hoverpop --section right`). Keep the bar widget enabled so HoverPop receives session-lock signals.
- **Search is missing.** Check that Search is enabled in **Settings…** (or not listed in `disabledActions`). For **Custom**, verify your HTTPS template contains exactly one `***` in its path or query and has no embedded credentials.

## Privacy

Before acting, HoverPop verifies the active app, selection context, and selected text, and cancels the action if the selection or focus changes underneath it. All three platforms skip password fields (secure text fields on macOS, password and unknown-password edit/custom controls on Windows 11, and `sensitive` / `x-kde-passwordManagerHint` offers on Omarchy Linux).

HoverPop keeps no selection history, records no keystrokes, and has no analytics. It leaves the regular clipboard untouched while detecting selections. Choosing **Search** sends the selection to the configured search provider through your default browser. Choosing **Open link** passes validated HTTP and HTTPS addresses to your default browser. On Omarchy Linux, both actions pass URLs to `xdg-open`, where they can appear in process arguments and browser history.

## Development

- **macOS ([macos/](macos/)):** Native Swift package using AppKit and SwiftUI with no external dependencies. Run `make` from the repository root to build with ad hoc signing (or `make SIGN_IDENTITY="your identity"` if you have a signing identity). To run the XCTest suite, select full Xcode as your developer toolchain and run `make test` from the repository root, or `swift test --package-path macos`.
- **Windows 11 ([windows/](windows/), [windows/README.md](windows/README.md)):** Standalone .NET 10 WPF app with cross-platform unit tests (`dotnet run --project windows/HoverPop.Tests/HoverPop.Tests.csproj -c Release`), app build (`dotnet build windows/HoverPop/HoverPop.csproj -c Release`), and Windows UI Automation smoke tests (`dotnet run --project windows/HoverPop.SmokeTests/HoverPop.SmokeTests.csproj -c Release`, plus `-- --clipboard` for clipboard tests).
- **Omarchy Linux ([linux/](linux/), [linux/README.md](linux/README.md)):** Pure QML and Hyprland Lua shell plugin. From `linux/`, run `make` to assemble and validate the bundle, `make test` to run the Lua, Node.js, and installer test suites, and optionally `make render` for local theme previews.

[BSD 3-Clause license](LICENSE) · [Icon artwork](docs/icon.md)
