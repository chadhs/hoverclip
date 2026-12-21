using System.Runtime.InteropServices;
using System.Windows.Threading;
using HoverPop.Core;

namespace HoverPop;

internal enum MouseHookEventKind
{
    Down,
    Up,
    Wheel
}

internal readonly record struct MouseHookEvent(
    MouseHookEventKind Kind,
    MouseButton Button,
    ScreenPoint Point,
    long TimestampMs,
    ScreenRect? ActivePopupBounds,
    nint SourceWindow,
    bool ShiftDown = false);

internal sealed class LowLevelMouseHook : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly Action<MouseHookEvent> _onEvent;
    private readonly Func<ScreenRect?> _getPopupBounds;
    private readonly Func<ScreenPoint, nint> _getSourceWindowAtPoint;
    private readonly NativeMethods.LowLevelInputProc _proc;
    private nint _hookHandle;
    private bool _disposed;

    public LowLevelMouseHook(
        Dispatcher dispatcher,
        Action<MouseHookEvent> onEvent,
        Func<ScreenRect?> getPopupBounds,
        Func<ScreenPoint, nint> getSourceWindowAtPoint)
    {
        _dispatcher = dispatcher;
        _onEvent = onEvent;
        _getPopupBounds = getPopupBounds;
        _getSourceWindowAtPoint = getSourceWindowAtPoint;
        _proc = HookCallback;

        nint moduleHandle = NativeMethods.GetModuleHandleW(null);
        _hookHandle = NativeMethods.SetWindowsHookExW(NativeMethods.WH_MOUSE_LL, _proc, moduleHandle, 0);
        LastWin32Error = _hookHandle == 0 ? Marshal.GetLastWin32Error() : 0;
    }

    public bool IsInstalled => _hookHandle != 0;
    public int LastWin32Error { get; }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        // Keep the low-level mouse hook callback minimal and non-blocking:
        // snapshot cached button bounds + pointer root HWND and post asynchronously at Normal priority.
        if (nCode >= 0 && !_disposed)
        {
            int message = unchecked((int)wParam);
            if (TryBuildEvent(message, lParam, out MouseHookEvent mouseEvent))
            {
                _ = _dispatcher.BeginInvoke(DispatcherPriority.Normal, _onEvent, mouseEvent);
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private bool TryBuildEvent(int message, nint lParam, out MouseHookEvent mouseEvent)
    {
        switch (message)
        {
            case NativeMethods.WM_LBUTTONDOWN:
            case NativeMethods.WM_LBUTTONUP:
            case NativeMethods.WM_RBUTTONDOWN:
            case NativeMethods.WM_MBUTTONDOWN:
            case NativeMethods.WM_XBUTTONDOWN:
            case NativeMethods.WM_MOUSEWHEEL:
            case NativeMethods.WM_MOUSEHWHEEL:
                break;
            default:
                mouseEvent = default;
                return false;
        }

        var hookData = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
        var point = new ScreenPoint(hookData.pt.X, hookData.pt.Y);
        long timestamp = Environment.TickCount64;
        ScreenRect? activePopupBounds = _getPopupBounds();
        nint sourceWindow = message is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_LBUTTONUP
            ? _getSourceWindowAtPoint(point)
            : 0;

        mouseEvent = message switch
        {
            NativeMethods.WM_LBUTTONDOWN => new MouseHookEvent(MouseHookEventKind.Down, MouseButton.Left, point, timestamp, activePopupBounds, sourceWindow,
                NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) < 0),
            NativeMethods.WM_LBUTTONUP => new MouseHookEvent(MouseHookEventKind.Up, MouseButton.Left, point, timestamp, activePopupBounds, sourceWindow),
            NativeMethods.WM_RBUTTONDOWN => new MouseHookEvent(MouseHookEventKind.Down, MouseButton.Right, point, timestamp, activePopupBounds, sourceWindow),
            NativeMethods.WM_MBUTTONDOWN => new MouseHookEvent(MouseHookEventKind.Down, MouseButton.Middle, point, timestamp, activePopupBounds, sourceWindow),
            NativeMethods.WM_XBUTTONDOWN => new MouseHookEvent(MouseHookEventKind.Down, MouseButton.Other, point, timestamp, activePopupBounds, sourceWindow),
            NativeMethods.WM_MOUSEWHEEL or NativeMethods.WM_MOUSEHWHEEL => new MouseHookEvent(MouseHookEventKind.Wheel, MouseButton.Other, point, timestamp, activePopupBounds, sourceWindow),
            _ => default
        };

        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hookHandle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
    }
}
