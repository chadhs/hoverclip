# HoverPop for Windows (Prototype)

Standalone .NET 10 WPF prototype for Windows 11 (x64) with zero third-party runtime dependencies. Select text by dragging, double-clicking, or Shift-clicking to show a small, non-activating toolbar near the cursor with **Open link**, **Search**, **Cut**, **Copy**, and **Paste**.

## Using HoverPop

- **Open link** appears when the selection contains a web address. It opens each distinct HTTP or HTTPS address in your default browser, in selection order. HoverPop asks before opening more than five links. Bare domains like `example.com` open over HTTPS. Link detection matches the macOS app and shares its test cases.
- **Search** sends the selected text to your chosen search engine in your default browser.
- **Cut** and **Paste** send the app's own `Ctrl+X` and `Ctrl+V` shortcuts. Paste replaces the selected text in an editable field. Read-only views, such as a web page, ignore them. Terminals (Windows Terminal and the console host) don't show **Cut** because `Ctrl+X` is a shell key there. When keyboard focus is in a different control from the selection (for example, a chat box that keeps focus while you select a message), HoverPop shows neither, because the shortcut would reach the focused control.
- **Copy** writes the selected text to the clipboard as plain Unicode text.

Works in apps that expose their selection through UI Automation, such as Notepad, Outlook, and Windows Terminal. Chromium-based browsers and apps (Microsoft Edge, Google Chrome, Electron apps such as T3 Code, and WebView2 apps) expose the selection on the page document, which HoverPop also searches. VS Code's editor draws its own selection and exposes it only with `editor.accessibilitySupport` turned on.

## Settings

Right-click the HoverPop tray icon and choose **Settings…**. Changes apply immediately and are saved in `%LOCALAPPDATA%\HoverPop\settings.json`. If HoverPop cannot read the file, it stops before monitoring selections. Repair it or rename it to start with defaults and re-add your exclusions.

- **Toolbar appearance** offers Dark (default), Light, and Automatic. Automatic checks the Windows app theme each time the toolbar appears.
- **Search engine** offers Google (default), DuckDuckGo, Bing, Brave, Kagi, and Custom. Use one `***` in an HTTPS path or query, such as `https://example.com/search?q=***`. Search stays hidden until the template is valid.
- **Actions** lets you hide buttons and reorder them with the arrows. The top action appears on the left. If none apply, the toolbar stays hidden.
- **Excluded apps** skips selection reads for matching executable names regardless of folder or capitalization. Choose **Add applications…** and select one or more `.exe` files. Select an entry and choose **Remove** to undo it. HoverPop checks both the foreground app and the focused control. Apps that share an excluded host executable are skipped together.

Toggle **Launch at Login** in the tray menu to register the current executable for your Windows account. If you move the portable folder, toggle it off and back on from the new location. Windows Startup Apps can also disable automatic launch.

## Prerequisites

- **Running the portable build:** Windows 11 x64 (self-contained, no .NET runtime install required).
- **Building from source:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

## Build, test, and run

Run commands from the repository root:

```powershell
# Run cross-platform decision-logic tests (works on Windows, macOS, and Linux)
dotnet run --project windows/HoverPop.Tests/HoverPop.Tests.csproj -c Release

# Build the Windows WPF app
dotnet build windows/HoverPop/HoverPop.csproj -c Release

# Run Windows UI Automation smoke tests (Windows only; does not touch your clipboard by default)
dotnet run --project windows/HoverPop.SmokeTests/HoverPop.SmokeTests.csproj -c Release

# Opt in to clipboard-mutating Windows smoke tests (overwrites the Windows clipboard; enabled in CI)
dotnet run --project windows/HoverPop.SmokeTests/HoverPop.SmokeTests.csproj -c Release -- --clipboard
# Or set HOVERPOP_RUN_CLIPBOARD_SMOKE_TESTS=1

# Run the app locally on Windows
dotnet run --project windows/HoverPop/HoverPop.csproj -c Release
```

### Publish a self-contained portable folder (Windows 11 x64)

```powershell
dotnet publish windows/HoverPop/HoverPop.csproj -c Release -r win-x64 --self-contained true -o windows/publish/HoverPop-win-x64
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item windows/README.md windows/publish/HoverPop-win-x64/README.md
Copy-Item LICENSE windows/publish/HoverPop-win-x64/LICENSE
```

Launch `HoverPop.exe` from the published folder. A tray icon appears in the Windows notification area; right-click it and choose **Quit HoverPop** to exit and unhook cleanly.

> **Note:** Local and CI builds are unsigned. Windows SmartScreen may prompt on first launch of a downloaded portable archive.

## Privacy and behavior

- **No passive clipboard access:** HoverPop never reads the clipboard. It writes plain Unicode text only when you click **Copy**. **Cut** and **Paste** let the source app use the clipboard through its own shortcuts.
- **Shortcuts:** **Cut** and **Paste** send one `Ctrl+X` or `Ctrl+V` chord to the source window after revalidation. If Shift, Ctrl, Alt, or Windows is held down, HoverPop does nothing rather than send a different shortcut.
- **Browser actions:** **Search** sends the selection to your chosen search engine through your default browser. **Open link** passes only validated HTTP and HTTPS addresses to Windows to open.
- **Single-attempt clipboard write:** Clicking **Copy** prepares a movable `CF_UNICODETEXT` buffer before opening the clipboard with HoverPop's valid non-null hidden popup HWND, re-checks cancellation and foreground focus immediately before mutation, and performs a single Win32 `OpenClipboard` -> `EmptyClipboard` -> `SetClipboardData` -> `CloseClipboard` attempt with no retries. Ownership transfers only on `SetClipboardData` success; all resources are released on failure. If another app holds the clipboard lock, HoverPop fails gracefully without retrying, blocking, or reading the clipboard.
- **Revalidation before every action:** Clicking any button re-checks the foreground window, the identity of the element holding the selection, password status, selected text, selection range (when the app supports range comparison), and that keyboard focus hasn't moved away from the selection. It verifies the foreground window again immediately before acting.
- **Privacy:** HoverPop never saves selections in settings. The temporary keyboard hook dismisses a pending or visible toolbar on key-down without inspecting which key was pressed.
- **Dismissal:** Outside clicks (including clicks in the transparent shadow margin outside the toolbar), mouse wheel scrolling, window focus loss, or 5 seconds of inactivity dismiss the toolbar and cancel any in-flight reads, revalidations, or actions that haven't started. Once you confirm opening more than five links, they open even though the confirmation took the focus.

## Limitations

- **UI Automation `TextPattern` only:** HoverPop looks for a single non-blank `TextPattern` selection on the focused element, its ancestors, and, when the pointer is over the source window, the element under the pointer and its ancestors. Chromium exposes the selection on the page document rather than the focused element, so this search is what makes Edge, Chrome, and Electron apps work. Apps that expose no `TextPattern` selection at all (such as custom-drawn canvases and some games) fail closed and don't show the toolbar.
- **Chromium accessibility warm-up:** Chromium builds its accessibility tree the first time a UI Automation client asks and publishes selection changes asynchronously. HoverPop retries a read that found no selection up to three times over about 800 ms, so the first toolbar in a browser tab can take a moment to appear. If an Electron app never shows the toolbar, start it with `--force-renderer-accessibility`.
- **Fail-closed on password and unknown-password controls:** HoverPop never reads a selection when the focused element, or any text element it checks along the way, reports `IsPassword = true`. A drag that ends over a password box therefore shows nothing. Edit and custom controls whose `IsPassword` state is unsupported or unknown also fail closed. Other control types, such as documents, text, groups, and panes, can't be password boxes themselves, so HoverPop treats an unreported state on them as not a password. Chromium omits the property on page documents.
- **Mouse gestures only:** Drag-to-select, double-click, and Shift-click are bound to the top-level window under the pointer (`GetAncestor(WindowFromPoint, GA_ROOT)`), preserving a pending drag or first click when clicking an inactive window activates that same window. Unrelated foreground switches, cross-window releases, non-activating shadow drags, and keyboard-only selections do not trigger reads.
- **App popups over the selection:** When one of the app's own popups (a tooltip, hover card, or Edge's selection menu) sits where the drag ended, HoverPop skips the pointer search. If the selection isn't on the focused element's chain, the toolbar doesn't appear.
- **Keyboard layouts:** **Cut** and **Paste** send the `X` and `V` virtual keys with `Ctrl`, which most Windows apps map to Cut and Paste on every layout.
- **Hook installation and elevation boundary:** If installing the global mouse or foreground event hook fails at startup, HoverPop shows an error dialog and exits cleanly. When running unelevated, Windows UIPI prevents the low-level mouse hook and UI Automation from interacting with elevated (Administrator) windows.

## Manual verification checklist (Windows 11)

1. **Sentinel clipboard check (no passive access):**
   - Copy a sentinel string such as `SENTINEL-123` to the clipboard.
   - Launch `HoverPop.exe` and verify the tray icon appears.
   - In **Notepad**, drag-select `hello world` and let the toolbar appear, then dismiss it by clicking elsewhere or waiting 5 seconds.
   - Paste (`Ctrl+V`) and confirm `SENTINEL-123` is still on the clipboard.
2. **Notepad drag, double-click, and focus preservation:**
   - Type `alpha beta gamma` in Notepad.
   - Double-click `beta` -> the toolbar appears near the cursor without deactivating Notepad's title bar or caret/selection highlight.
   - Click **Copy** -> Notepad stays focused, the toolbar disappears, and `Ctrl+V` pastes `beta`.
3. **Microsoft Edge:**
   - Open a webpage in Microsoft Edge, drag-select a phrase, click **Copy**, and paste into Notepad to verify plain-text-only paste (no HTML formatting).
   - Scroll the page while the toolbar is visible -> verify the toolbar dismisses immediately.
4. **Unicode and emoji:**
   - In Notepad or Edge, select `café — 日本語 🚀` and click **Copy**.
   - Paste and verify every character and emoji is preserved verbatim.
5. **Password field (fail closed):**
   - Open a page with an `<input type="password">` in Edge, type text, drag-select or double-click inside the password box.
   - Verify the toolbar never appears and the clipboard remains unchanged.
6. **Busy clipboard (single-attempt fail gracefully):**
   - Hold the Windows clipboard open from another process (for example, calling Win32 `OpenClipboard` in a separate PowerShell window) while selecting text in Notepad and clicking **Copy**.
   - Verify HoverPop dismisses the toolbar immediately, does not hang or retry, and stays responsive after the lock is released.
7. **Fast click on Copy and transparent margin dismissal:**
   - In Notepad or Edge, select text and click **Copy** as quickly as possible after it appears -> verify the tap is not misclassified as an outside dismissal and copies the selected text.
   - Select text again and click in the transparent drop-shadow margin just outside the visible toolbar -> verify the toolbar dismisses immediately.
8. **Same-window selection change (revalidation):**
   - In Notepad, select `alpha` so the toolbar appears, then change the selection (or move the caret) inside Notepad via keyboard before/as **Copy** is clicked -> verify revalidation fails closed and the clipboard remains unchanged.
9. **Inactive-window first gesture, cross-window drag, and focus loss:**
   - Focus Edge, then directly drag-select or double-click a word in an inactive Notepad window (without clicking Notepad first) -> verify Notepad activates, the toolbar appears, and clicking **Copy** copies the selection.
   - Select text in Notepad so the toolbar appears, then press `Alt+Tab` to switch windows -> verify the toolbar dismisses immediately.
   - Start a mouse drag in Notepad and switch/release in Edge (or drag from the popup's transparent drop-shadow margin onto Notepad, or single-click in Notepad and quickly click in Edge at the same spot) -> verify no toolbar appears for the target window.
10. **Mixed DPI and screen edges:**
    - On a multi-monitor setup with different scale factors (e.g., 100% and 150%/200%), select text near the top, bottom, left, and right edges of each monitor.
    - Verify the toolbar renders crisply, flips below the cursor near the top edge, and stays clamped inside the monitor's work area.
11. **Clean exit:**
    - Right-click the HoverPop tray icon and click **Quit HoverPop**.
    - Verify the tray icon disappears and `HoverPop.exe` exits in Task Manager.
12. **Browsers and Electron apps (Chromium):**
    - In **Microsoft Edge**, open a page such as `https://example.org`, drag-select a sentence of body text, and confirm the toolbar shows **Search**, **Cut**, **Copy**, and **Paste**. Click **Copy** and paste into Notepad.
    - Double-click a word in the same page and click **Search** -> a Google results tab opens for that word.
    - Type `docs at example.org and example.net` into Notepad, select it, and click the link button (its tooltip reads **Open 2 links**) -> both sites open in your browser. Select seven addresses and confirm HoverPop asks before opening them.
    - In an Electron app such as T3 Code, select text in a read-only area and in an editor. Both show the toolbar. In the editor, select a word, click **Cut**, then select another word and click **Paste** -> the cut text replaces it.
    - In Windows Terminal, select output text -> the toolbar shows **Search**, **Copy**, and **Paste** but not **Cut**.
