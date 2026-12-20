using System.Runtime.InteropServices;
using System.Windows.Threading;
using HoverPop.Core;

namespace HoverPop;

internal sealed class StaClipboardWriter : IClipboardWriter
{
    private readonly Dispatcher _staDispatcher;
    private readonly Func<nint> _getClipboardOwnerWindow;
    private readonly Func<nint> _getForegroundWindow;

    public StaClipboardWriter(
        Dispatcher staDispatcher,
        Func<nint> getClipboardOwnerWindow,
        Func<nint>? getForegroundWindow = null)
    {
        _staDispatcher = staDispatcher;
        _getClipboardOwnerWindow = getClipboardOwnerWindow;
        _getForegroundWindow = getForegroundWindow ?? NativeMethods.GetForegroundWindow;
    }

    public async Task<ActionResult> WritePlainTextAsync(
        string text,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (expectedForegroundWindow == 0)
        {
            return ActionResult.Failure("Source window is unavailable.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_getForegroundWindow() != expectedForegroundWindow)
        {
            return ActionResult.Failure("Source window lost focus.");
        }

        try
        {
            return await _staDispatcher.InvokeAsync(
                () => WritePlainTextOnSta(text, expectedForegroundWindow, cancellationToken),
                DispatcherPriority.Normal,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return ActionResult.Failure("Clipboard could not be updated.");
        }
    }

    private ActionResult WritePlainTextOnSta(
        string text,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_getForegroundWindow() != expectedForegroundWindow)
        {
            return ActionResult.Failure("Source window lost focus.");
        }

        nint ownerWindow = _getClipboardOwnerWindow();
        if (ownerWindow == 0 || !NativeMethods.IsWindow(ownerWindow))
        {
            return ActionResult.Failure("Clipboard owner window is unavailable.");
        }

        nuint byteCount;
        try
        {
            byteCount = checked((nuint)(text.Length + 1) * sizeof(char));
        }
        catch (OverflowException)
        {
            return ActionResult.Failure("Clipboard text is too large.");
        }

        // Prepare movable UTF-16 memory before opening or mutating the clipboard.
        nint hGlobal = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, byteCount);
        if (hGlobal == 0)
        {
            return ActionResult.Failure("Clipboard memory allocation failed.");
        }

        bool ownershipTransferred = false;
        bool clipboardOpen = false;

        try
        {
            nint lockedPtr = NativeMethods.GlobalLock(hGlobal);
            if (lockedPtr == 0)
            {
                return ActionResult.Failure("Clipboard memory lock failed.");
            }

            try
            {
                if (text.Length > 0)
                {
                    Marshal.Copy(text.ToCharArray(), 0, lockedPtr, text.Length);
                }

                Marshal.WriteInt16(lockedPtr, checked(text.Length * sizeof(char)), 0);
            }
            finally
            {
                _ = NativeMethods.GlobalUnlock(hGlobal);
            }

            // Re-check cancellation and foreground immediately before opening or mutating clipboard.
            cancellationToken.ThrowIfCancellationRequested();
            if (_getForegroundWindow() != expectedForegroundWindow)
            {
                return ActionResult.Failure("Source window lost focus.");
            }

            // Single-attempt Win32 clipboard write with a valid non-null owner HWND; no retries.
            if (!NativeMethods.OpenClipboard(ownerWindow))
            {
                return ActionResult.Failure("Clipboard is busy.");
            }

            clipboardOpen = true;

            cancellationToken.ThrowIfCancellationRequested();
            if (_getForegroundWindow() != expectedForegroundWindow)
            {
                return ActionResult.Failure("Source window lost focus.");
            }

            if (!NativeMethods.EmptyClipboard())
            {
                return ActionResult.Failure("Clipboard could not be cleared.");
            }

            if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, hGlobal) == 0)
            {
                return ActionResult.Failure("Clipboard could not be updated.");
            }

            // Ownership of hGlobal transfers to Windows only when SetClipboardData succeeds.
            ownershipTransferred = true;
            return ActionResult.Success();
        }
        finally
        {
            if (clipboardOpen)
            {
                _ = NativeMethods.CloseClipboard();
            }

            if (!ownershipTransferred && hGlobal != 0)
            {
                _ = NativeMethods.GlobalFree(hGlobal);
            }
        }
    }
}
