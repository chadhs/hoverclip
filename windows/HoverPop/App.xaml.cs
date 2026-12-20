using System.Windows;
using HoverPop.Core;

namespace HoverPop;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\HoverPop.WindowsPrototype";

    private Mutex? _singleInstanceMutex;
    private SelectionGestureTracker? _gestureTracker;
    private ToolbarPopupWindow? _popupWindow;
    private HoverPopController? _controller;
    private KeyDismissHook? _keyDismissHook;
    private LowLevelMouseHook? _mouseHook;
    private ForegroundWindowHook? _foregroundHook;
    private TrayIconHost? _trayIconHost;
    private readonly string _settingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HoverPop", "settings.json");
    private readonly UiaSelectionReader _reader = new();
    private SettingsWindow? _settingsWindow;
    private bool _cleanedUp;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown(0);
            return;
        }

        int dragThresholdPx = Math.Max(
            4,
            Math.Max(
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDRAG),
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDRAG)));

        int doubleClickTimeMs = (int)Math.Clamp(NativeMethods.GetDoubleClickTime(), 150u, 1500u);
        int doubleClickDistancePx = Math.Max(
            4,
            Math.Max(
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDOUBLECLK),
                NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDOUBLECLK)));

        _gestureTracker = new SelectionGestureTracker(dragThresholdPx, doubleClickTimeMs, doubleClickDistancePx);
        _popupWindow = new ToolbarPopupWindow();
        _popupWindow.ActionRequested += OnActionRequested;

        try
        {
            _reader.Settings = PreferenceStore.Load(_settingsPath);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Windows.MessageBox.Show(
                $"HoverPop could not load your exclusions and settings. Repair or rename {_settingsPath} and restart.",
                "HoverPop", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        var clipboardWriter = new StaClipboardWriter(
            Dispatcher,
            _popupWindow.GetClipboardOwnerHandle,
            NativeMethods.GetForegroundWindow);
        _controller = new HoverPopController(
            _reader,
            clipboardWriter,
            _popupWindow,
            NativeMethods.GetForegroundWindow,
            shortcutSender: new KeyboardShortcutSender(NativeMethods.GetForegroundWindow),
            urlLauncher: new ShellUrlLauncher(Dispatcher)) { Settings = _reader.Settings };

        _keyDismissHook = new KeyDismissHook(() => _ = Dispatcher.BeginInvoke(() => _controller?.Dismiss()));
        _popupWindow.Dismissed += _keyDismissHook.Dispose;
        _mouseHook = new LowLevelMouseHook(
            Dispatcher,
            OnMouseHookEvent,
            () => _popupWindow?.BoundsPhysical,
            NativeMethods.GetRootWindowAtPoint);
        _foregroundHook = new ForegroundWindowHook(OnForegroundWindowChanged);

        if (!_mouseHook.IsInstalled || !_foregroundHook.IsInstalled)
        {
            string failureMessage = BuildHookFailureMessage(_mouseHook, _foregroundHook);
            Cleanup();
            System.Windows.MessageBox.Show(
                failureMessage,
                "HoverPop",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _trayIconHost = new TrayIconHost(() => _ = Dispatcher.BeginInvoke(ShowSettings),
            () => _ = Dispatcher.BeginInvoke(RequestQuit));

        SessionEnding += (_, _) => Cleanup();
    }

    private static string BuildHookFailureMessage(
        LowLevelMouseHook mouseHook,
        ForegroundWindowHook foregroundHook)
    {
        var failures = new List<string>();
        if (!mouseHook.IsInstalled)
        {
            string errorSuffix = mouseHook.LastWin32Error != 0
                ? $" (Win32 error {mouseHook.LastWin32Error})"
                : string.Empty;
            failures.Add($"low-level mouse hook{errorSuffix}");
        }

        if (!foregroundHook.IsInstalled)
        {
            failures.Add("foreground window event hook");
        }

        return $"HoverPop could not start because it failed to install the {string.Join(" and ", failures)}.";
    }

    private void OnForegroundWindowChanged(nint hwnd)
    {
        _gestureTracker?.OnForegroundWindowChanged(hwnd);
        _controller?.OnForegroundWindowChanged(hwnd);
    }

    private void OnMouseHookEvent(MouseHookEvent mouseEvent)
    {
        if (_gestureTracker is null || _controller is null || _popupWindow is null)
        {
            return;
        }

        ScreenRect? activeBounds = mouseEvent.ActivePopupBounds;
        GestureDecision decision = mouseEvent.Kind switch
        {
            MouseHookEventKind.Down => _gestureTracker.OnMouseDown(
                mouseEvent.Button,
                mouseEvent.Point,
                mouseEvent.TimestampMs,
                activeBounds,
                mouseEvent.SourceWindow,
                mouseEvent.ShiftDown),
            MouseHookEventKind.Up => _gestureTracker.OnMouseUp(
                mouseEvent.Button,
                mouseEvent.Point,
                mouseEvent.TimestampMs,
                activeBounds,
                mouseEvent.SourceWindow),
            MouseHookEventKind.Wheel => _gestureTracker.OnMouseWheel(activeBounds),
            _ => new GestureDecision(GestureAction.None)
        };

        switch (decision.Action)
        {
            case GestureAction.Dismiss:
                _controller.Dismiss();
                break;
            case GestureAction.TriggerSelectionRead:
                Task read = _controller.TriggerSelectionReadAsync(decision.AnchorPoint, decision.SourceWindowHandle);
                if (!read.IsCompleted || _controller.ActiveSnapshot is not null)
                {
                    _keyDismissHook?.Start();
                }
                break;
        }
    }

    private void OnActionRequested(HoverPopAction action)
    {
        if (_controller is null)
        {
            return;
        }

        _ = _controller.ExecuteActionAsync(action);
    }

    private void ShowSettings()
    {
        if (_controller is null) return;
        _controller.Dismiss();
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_reader.Settings, ApplySettings);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized)
        {
            _settingsWindow.WindowState = WindowState.Normal;
        }
        _settingsWindow.Activate();
    }

    private void ApplySettings(Preferences settings)
    {
        if (_controller is null) return;
        _controller.Dismiss();
        _reader.Settings = _controller.Settings = settings;
        PreferenceStore.Save(_settingsPath, settings);
    }

    private void RequestQuit()
    {
        Cleanup();
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    private void Cleanup()
    {
        if (_cleanedUp)
        {
            return;
        }

        _cleanedUp = true;

        _keyDismissHook?.Dispose();
        _mouseHook?.Dispose();
        _mouseHook = null;

        _foregroundHook?.Dispose();
        _foregroundHook = null;

        _controller?.Dispose();
        _controller = null;

        if (_popupWindow is not null)
        {
            _popupWindow.ActionRequested -= OnActionRequested;
            try
            {
                _popupWindow.Close();
            }
            catch
            {
                // Best effort on shutdown.
            }

            _popupWindow = null;
        }

        _trayIconHost?.Dispose();
        _trayIconHost = null;

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released.
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }
    }
}
