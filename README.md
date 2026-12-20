<img src="macos/Resources/HoverPop.svg" width="104" alt="A floating bar above an angled highlight">

# HoverPop

Select text to open links, search the web, cut, copy, or paste. [Customize the toolbar](#settings) to choose which actions appear, arrange them, and exclude apps.

HoverPop has implementations for **macOS**, **Windows 11**, and **Omarchy Linux**. The screenshots and instructions below cover macOS.

> Looking for Windows? See the [Windows 11 prototype](windows/README.md).

| Dark · Default order | Light · Copy moved before Cut |
| --- | --- |
| <img src="docs/hoverpop.png" width="211" alt="Dark toolbar with Open link, Search, Cut, Copy, and Paste"> | <img src="docs/hoverpop-light.png" width="211" alt="Light toolbar with Open link, Search, Copy, Cut, and Paste"> |

## Install HoverPop

Build HoverPop on your Mac with Apple’s free Command Line Tools. **You don’t need a paid Apple Developer membership or a signing certificate.** The build signs the app locally for your Mac.

HoverPop targets **macOS 13 or later** and needs **Swift 5.9 or later** to build. We’ve tested it on Apple silicon running macOS 27.2.1 with Swift 6.4.2. We haven’t run it on Intel Macs or earlier macOS versions yet.

### 1. Get the free tools

Press **⌘ Space**, type **Terminal**, and press Return. If you don’t already have Xcode or the Command Line Tools, run this command in Terminal.

```sh
xcode-select --install
```

Click **Install** and wait for the [Command Line Tools](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools) to finish installing. If macOS says they’re already installed, continue.

On macOS Ventura, run `swift --version` before building. If it reports a version earlier than 5.9, update macOS and the Command Line Tools in **System Settings → General → Software Update**. If you use full Xcode, [Xcode 15.0 with Swift 5.9 requires macOS 13.5 or later](https://developer.apple.com/xcode/system-requirements).

### 2. Download and build

1. On this repository’s GitHub page, click **Code → Download ZIP**. If your browser didn’t extract the ZIP, double-click it in Finder. Skip this download if you already have the source folder.
2. In Terminal, type `cd` followed by a space. Drag the repository folder containing `Makefile` and the `macos` folder from Finder into Terminal, then press Return.
3. Paste the command below and press Return. The first build may take a few minutes.

```sh
make && open -R build/HoverPop.app
```

When the build succeeds, Finder selects **HoverPop.app** in the `build` folder.

### 3. Install and grant permission

1. In Finder, copy the selected app (⌘C), open Applications (⇧⌘A), and paste (⌘V).
2. Open **HoverPop** from Applications. Its icon appears in the menu bar. There’s no Dock icon or main window.
3. When prompted, open **System Settings → Privacy & Security → Accessibility** and turn on **HoverPop**. If it’s missing, click **+** and select `/Applications/HoverPop.app`.

HoverPop uses [Accessibility access](https://support.apple.com/guide/mac-help/allow-accessibility-apps-to-access-your-mac-mh43185/mac) to read selected text and send editing shortcuts. Only grant this access to a build you trust.

### 4. Check that it works

In TextEdit, type `Meet me at example.com`. Drag across the whole sentence and release the mouse. With the default settings, you should see all five actions. Select just `Meet me` and the link button disappears.

## Using HoverPop

Drag to select, double-click a word, or Shift-click to extend a selection. Keyboard-only selections don’t trigger the toolbar. Click elsewhere, type, scroll, or wait five seconds to dismiss it.

- **Open link** appears when the selection contains a web address. It opens each distinct HTTP or HTTPS address in your default browser, in selection order. Separate addresses with spaces or newlines. When you select multiple links, hover over the button to see how many will open. HoverPop asks before opening more than five links. Bare domains like `example.com` open over HTTPS.
- **Search** sends the selected text to your chosen search engine in your default browser. Google is the default.
- **Cut**, **Copy**, and **Paste** use the original app’s Command shortcuts. Paste replaces selected text in an editable field. Read-only views may ignore Cut and Paste.

Click the menu bar icon to toggle **Launch at Login** or choose **Quit HoverPop**. If macOS requires approval for automatic launch, HoverPop opens Login Items in System Settings.

## Settings

Click the HoverPop icon in the menu bar and choose **Settings…**. Changes apply immediately and are saved on this Mac.

<img src="docs/settings.png" width="480" alt="HoverPop Settings with appearance and search controls, action checkboxes and reorder arrows, and the Add Applications button">

- **Appearance** sets the toolbar to Dark (the default), Light or Automatic. Automatic follows macOS.
- **Search engine** offers Google, DuckDuckGo, Bing, Brave, Kagi and Custom. For Custom, enter an HTTPS URL such as `https://example.com/search?q=***`. Use one `***` in the path or query for the encoded selection. Search stays hidden until the template is valid.
- **Actions** lets you turn buttons on or off. The top action appears on the left. Starting with the default order, click the up arrow beside **Copy** once to move it before **Cut**. If no actions apply, the toolbar stays hidden.
- Under **Excluded apps**, click **Add Applications…**, select one or more apps, then click **Exclude**. HoverPop skips those apps before reading selected text. Click the minus button to remove an exclusion.

## Updating

**Moving from the previous app name?** Turn off Launch at Login in the old app and quit it first. Install HoverPop as a new app, grant it Accessibility access, and enable Launch at Login again if desired. The bundle identifier changed, so the old copy can remain installed separately. Remove it once you have verified HoverPop.

### Updating HoverPop

1. Repeat [Download and build](#2-download-and-build) with the latest ZIP. If you use Git, run `git pull --ff-only` in your checkout and rebuild there.
2. Choose **Quit HoverPop** from the menu bar. Copy the new app into Applications, choose **Replace**, and reopen it from Applications.
3. Try the [TextEdit check](#4-check-that-it-works) again. The [local signature can change with each build](https://developer.apple.com/documentation/technotes/tn3127-inside-code-signing-requirements), so macOS may ask you to approve Accessibility again. If the toolbar stays hidden even with permission enabled, [remove and re-add HoverPop](#troubleshooting).
4. If you use **Launch at Login**, check that it still has a checkmark in HoverPop’s menu.

## Troubleshooting

- **Build fails.** Check that Terminal is in the folder containing `Makefile`. Run `swift --version`. If it’s older than 5.9, update the Command Line Tools in **System Settings → General → Software Update**.
- **No toolbar in TextEdit.** In [Settings](#settings), enable **Copy** and make sure TextEdit isn’t excluded. Try selecting text again. If the toolbar still doesn’t appear, open **System Settings → Privacy & Security → Accessibility** and turn on HoverPop. If it’s already on after an update, select the old entry and click **−**. Click **+**, choose `/Applications/HoverPop.app`, and turn it on again.
- **Works in TextEdit but not another app.** Check **Excluded apps** in [Settings](#settings). Some apps don’t expose selected text through Accessibility. HoverPop also skips secure text fields.
- **Search is missing.** Check that Search is enabled under **Actions**. If you chose **Custom**, switch to Google to test, then check that your HTTPS template contains exactly one `***` in its path or query.
- **Missing menu bar icon.** Check **System Settings → Menu Bar → Allow in the Menu Bar** if available. On macOS 27, [Thaw can hide apps launched outside Applications](https://github.com/thaw-app/Thaw/issues/1374). Quit the build copy in Activity Monitor and open `/Applications/HoverPop.app`.

## Privacy

Before acting, HoverPop checks the active app, focused element, selected text, and the selection’s position when the app provides it. If a page moves the selection to another copy of the same words, HoverPop cancels the action when it can detect that change.

HoverPop keeps no selection history, records no keystrokes, and has no analytics. It leaves the clipboard untouched while detecting selections. Choosing Search sends the selection to the configured search provider through your browser. Choosing Open link passes the detected addresses to your browser.

## Development

The [macOS app](macos/) is a native Swift package using AppKit and SwiftUI with no external dependencies. To run the XCTest suite, select full Xcode as your developer toolchain and run `make test` from the repository root. For Swift Package Manager, run `swift test --package-path macos` or open [macos/Package.swift](macos/Package.swift) in Xcode. The standalone Command Line Tools are enough to build and use the app.

By default, `make` uses ad hoc signing. Developers who already have a signing identity can optionally use `make SIGN_IDENTITY="your identity"`.

[BSD 3-Clause license](LICENSE) · [Icon artwork](docs/icon.md)
