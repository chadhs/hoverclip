<img src="Resources/HoverClip.svg" width="104" alt="A floating bar above an angled highlight">

# HoverClip

Select text on macOS and a small toolbar appears above it. Click a button to act on the selection without switching apps.

<img src="docs/hoverclip.png" width="211" alt="Open link, Search Google, Cut, Copy, Paste">

- **Open link** appears when the selection contains a web address. It opens the first HTTP or HTTPS link in your default browser. A bare domain like `google.com` opens over HTTPS.
- **Search Google** searches for the selected text in your default browser.
- **Cut**, **Copy**, and **Paste** send the usual Command shortcuts to the original app. Paste replaces the selection in an editable field.

Drag to select, double-click a word, or Shift-click to extend a selection. Click elsewhere, type, scroll, or wait five seconds to dismiss the toolbar. To quit, click the HoverClip icon in the menu bar and choose **Quit HoverClip**.

## Build and run

You'll need macOS 13 or later and Swift 5.9 or later from Xcode or the Command Line Tools. There are no external packages.

Run `make` from the repository root. In Finder, copy `build/HoverClip.app` to `/Applications` and open it there. HoverClip runs in the menu bar without a Dock icon.

When prompted, enable HoverClip under **System Settings → Privacy & Security → Accessibility**. The menu bar’s **Enable Accessibility…** item opens the same pane. HoverClip checks for the change automatically.

To start HoverClip automatically when you sign in, click its menu bar icon and choose **Launch at Login**. A checkmark means it’s enabled. Choose it again to turn it off. If macOS requires approval, HoverClip opens Login Items in System Settings.

Try it in TextEdit with `Meet me at example.com`. Select the whole sentence to see all five actions. Select just `Meet me` and the link button disappears.

### Missing menu bar icon

On recent macOS versions, check **System Settings → Menu Bar → Allow in the Menu Bar** and enable HoverClip.

On macOS 27, [Thaw can hide apps launched outside `/Applications`](https://github.com/thaw-app/Thaw/issues/1374) from both the menu bar and the Thaw Bar. If you opened HoverClip from the build folder, quit it in Activity Monitor, then open the copy in `/Applications`. The icon can take a minute or two to appear.

## Privacy and compatibility

HoverClip uses the macOS Accessibility API to read selected text from the focused app. It checks that the selection and app still match before acting. It skips secure text fields and leaves the clipboard untouched while detecting a selection.

HoverClip keeps no selection history, records no keystrokes, and has no analytics. Choosing Search Google sends the selection to Google through your browser. Choosing Open link passes the detected address to your browser.

Apps that don't expose selected text through Accessibility won't show a toolbar. Cut and Paste depend on what the original app allows. Read-only views may ignore them.

## Development

The project is a native Swift package using AppKit. Open `Package.swift` in Xcode or run `swift test` from the repository root. Use the bundled app from `make` for manual testing so macOS associates Accessibility access with the app.

The default build is ad hoc signed for local use. If macOS stops recognizing the app after a rebuild, remove its old Accessibility entry and add the new build. To use a local signing identity, run `make SIGN_IDENTITY="your identity"`.

[BSD 3-Clause license](LICENSE) · [Icon artwork](docs/icon.md)
