# HoverPop for Windows (Prototype)

Standalone .NET 10 WPF prototype for Windows 11 (x64) with zero third-party runtime dependencies. Select text by dragging or double-clicking to show a small, non-activating floating **Copy** button near the cursor.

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

- **No passive clipboard access:** HoverPop never reads the clipboard and only writes plain Unicode text when you explicitly click **Copy**.
- **Single-attempt clipboard write:** Clicking **Copy** prepares a movable `CF_UNICODETEXT` buffer before opening the clipboard with HoverPop's valid non-null hidden popup HWND, re-checks cancellation and foreground focus immediately before mutation, and performs a single Win32 `OpenClipboard` -> `EmptyClipboard` -> `SetClipboardData` -> `CloseClipboard` attempt with no retries. Ownership transfers only on `SetClipboardData` success; all resources are released on failure. If another app holds the clipboard lock, HoverPop fails gracefully without retrying, blocking, or reading the clipboard.
- **Revalidation before copy:** Clicking **Copy** re-checks the foreground window, focused element identity, password status, selected text, and selection range (when the app supports range comparison), and verifies the foreground window again immediately before writing to the clipboard.
- **No logging:** HoverPop does not log, store, or transmit selected text.
- **Dismissal:** Outside clicks (including clicks in the transparent shadow margin outside the button), mouse wheel scrolling, window focus loss, or 5 seconds of inactivity dismiss the button and cancel any in-flight reads, revalidations, or clipboard writes.

## Limitations

- **Copy-only prototype:** Only the floating **Copy** action and tray **Quit HoverPop** menu are implemented; settings, exclusions, search, links, cut, and paste are not included yet.
- **UI Automation `TextPattern` only:** Apps that do not expose a single non-blank `TextPattern` selection and element runtime identity (such as custom-drawn canvases, some games, or terminals/editors without UIA `TextPattern`) fail closed and do not show the button.
- **Fail-closed on password and unknown-password controls:** Controls reporting `IsPassword = true` **or** whose UIA `IsPassword` property is unsupported/unknown (`NotSupported` / `null`) fail closed and never trigger the button. This is an intentional privacy trade-off: some non-password custom controls or third-party apps that omit `IsPassword` will not be compatible until verified safe.
- **Mouse gestures only:** Drag-to-select and double-click are bound to the top-level window under the pointer (`GetAncestor(WindowFromPoint, GA_ROOT)`), preserving a pending drag or first click when clicking an inactive window activates that same window. Unrelated foreground switches, cross-window releases, non-activating shadow drags, and keyboard-only selections do not trigger reads.
- **Hook installation and elevation boundary:** If installing the global mouse or foreground event hook fails at startup, HoverPop shows an error dialog and exits cleanly. When running unelevated, Windows UIPI prevents the low-level mouse hook and UI Automation from interacting with elevated (Administrator) windows.

## Manual verification checklist (Windows 11)

1. **Sentinel clipboard check (no passive access):**
   - Copy a sentinel string such as `SENTINEL-123` to the clipboard.
   - Launch `HoverPop.exe` and verify the tray icon appears.
   - In **Notepad**, drag-select `hello world` and let the **Copy** button appear, then dismiss it by clicking elsewhere or waiting 5 seconds.
   - Paste (`Ctrl+V`) and confirm `SENTINEL-123` is still on the clipboard.
2. **Notepad drag, double-click, and focus preservation:**
   - Type `alpha beta gamma` in Notepad.
   - Double-click `beta` -> **Copy** appears near the cursor without deactivating Notepad's title bar or caret/selection highlight.
   - Click **Copy** -> Notepad stays focused, button disappears, and `Ctrl+V` pastes `beta`.
3. **Microsoft Edge:**
   - Open a webpage in Microsoft Edge, drag-select a phrase, click **Copy**, and paste into Notepad to verify plain-text-only paste (no HTML formatting).
   - Scroll the page while the button is visible -> verify the button dismisses immediately.
4. **Unicode and emoji:**
   - In Notepad or Edge, select `café — 日本語 🚀` and click **Copy**.
   - Paste and verify every character and emoji is preserved verbatim.
5. **Password field (fail closed):**
   - Open a page with an `<input type="password">` in Edge, type text, drag-select or double-click inside the password box.
   - Verify the **Copy** button never appears and the clipboard remains unchanged.
6. **Busy clipboard (single-attempt fail gracefully):**
   - Hold the Windows clipboard open from another process (for example, calling Win32 `OpenClipboard` in a separate PowerShell window) while selecting text in Notepad and clicking **Copy**.
   - Verify HoverPop dismisses the button immediately, does not hang or retry, and stays responsive after the lock is released.
7. **Fast click on Copy and transparent margin dismissal:**
   - In Notepad or Edge, select text and click **Copy** as quickly as possible after it appears -> verify the tap is not misclassified as an outside dismissal and copies the selected text.
   - Select text again and click in the transparent drop-shadow margin just outside the visible **Copy** button -> verify the button dismisses immediately.
8. **Same-window selection change (revalidation):**
   - In Notepad, select `alpha` so **Copy** appears, then change the selection (or move the caret) inside Notepad via keyboard before/as **Copy** is clicked -> verify revalidation fails closed and the clipboard remains unchanged.
9. **Inactive-window first gesture, cross-window drag, and focus loss:**
   - Focus Edge, then directly drag-select or double-click a word in an inactive Notepad window (without clicking Notepad first) -> verify Notepad activates, **Copy** appears, and clicking **Copy** copies the selection.
   - Select text in Notepad so **Copy** appears, then press `Alt+Tab` to switch windows -> verify **Copy** dismisses immediately.
   - Start a mouse drag in Notepad and switch/release in Edge (or drag from the popup's transparent drop-shadow margin onto Notepad, or single-click in Notepad and quickly click in Edge at the same spot) -> verify no **Copy** button appears for the target window.
10. **Mixed DPI and screen edges:**
    - On a multi-monitor setup with different scale factors (e.g., 100% and 150%/200%), select text near the top, bottom, left, and right edges of each monitor.
    - Verify the **Copy** button renders crisply, flips below the cursor near the top edge, and stays clamped inside the monitor's work area.
11. **Clean exit:**
    - Right-click the HoverPop tray icon and click **Quit HoverPop**.
    - Verify the tray icon disappears and `HoverPop.exe` exits in Task Manager.
