namespace HoverPop;

internal sealed class ForegroundWindowHook : IDisposable
{
    private readonly Action<nint> _onForegroundChanged;
    private readonly NativeMethods.WinEventDelegate _callback;
    private nint _hookHandle;
    private bool _disposed;

    public ForegroundWindowHook(Action<nint> onForegroundChanged)
    {
        _onForegroundChanged = onForegroundChanged;
        _callback = HandleWinEvent;
        _hookHandle = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            0,
            _callback,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
    }

    public bool IsInstalled => _hookHandle != 0;

    private void HandleWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (!_disposed && eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND)
        {
            _onForegroundChanged(hwnd);
        }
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
            NativeMethods.UnhookWinEvent(_hookHandle);
            _hookHandle = 0;
        }
    }
}
