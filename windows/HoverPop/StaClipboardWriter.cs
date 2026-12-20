using System.Runtime.InteropServices;
using System.Windows.Threading;
using HoverPop.Core;
using WinForms = System.Windows.Forms;

namespace HoverPop;

internal sealed class StaClipboardWriter : IClipboardWriter
{
    private readonly Dispatcher _staDispatcher;
    private readonly Func<nint> _getForegroundWindow;

    public StaClipboardWriter(Dispatcher staDispatcher, Func<nint>? getForegroundWindow = null)
    {
        _staDispatcher = staDispatcher;
        _getForegroundWindow = getForegroundWindow ?? NativeMethods.GetForegroundWindow;
    }

    public async Task<CopyAttemptResult> WritePlainTextAsync(
        string text,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken)
    {
        if (expectedForegroundWindow == 0)
        {
            return CopyAttemptResult.Failure("Source window is unavailable.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_getForegroundWindow() != expectedForegroundWindow)
        {
            return CopyAttemptResult.Failure("Source window lost focus.");
        }

        try
        {
            bool foregroundLost = false;

            await _staDispatcher.InvokeAsync(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (_getForegroundWindow() != expectedForegroundWindow)
                {
                    foregroundLost = true;
                    return;
                }

                var dataObject = new WinForms.DataObject();
                dataObject.SetData(WinForms.DataFormats.UnicodeText, text);
                WinForms.Clipboard.SetDataObject(dataObject, copy: true, retryTimes: 0, retryDelay: 0);
            }, DispatcherPriority.Normal, cancellationToken);

            if (foregroundLost)
            {
                return CopyAttemptResult.Failure("Source window lost focus.");
            }

            return CopyAttemptResult.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ExternalException)
        {
            return CopyAttemptResult.Failure("Clipboard is busy.");
        }
        catch (Exception)
        {
            return CopyAttemptResult.Failure("Clipboard could not be updated.");
        }
    }
}
