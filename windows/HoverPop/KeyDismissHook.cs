namespace HoverPop;

// Listen only while a selection is pending or visible. Never inspect the key data.
internal sealed class KeyDismissHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int KeyDown = 0x100;
    private const int SystemKeyDown = 0x104;
    private readonly NativeMethods.LowLevelInputProc _callback;
    private nint _handle;

    public KeyDismissHook(Action dismiss)
    {
        _callback = (code, message, data) =>
        {
            if (code >= 0 && (message == KeyDown || message == SystemKeyDown))
            {
                dismiss();
            }
            return NativeMethods.CallNextHookEx(0, code, message, data);
        };
    }

    public void Start()
    {
        if (_handle == 0)
        {
            _handle = NativeMethods.SetWindowsHookExW(WhKeyboardLl, _callback, NativeMethods.GetModuleHandleW(null), 0);
        }
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_handle);
            _handle = 0;
        }
    }
}
