using System.Runtime.InteropServices;
using System.Windows.Threading;
using HoverPop.Core;

namespace HoverPop;

internal sealed class StaClipboardWriter : IClipboardWriter
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(25);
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

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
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

                    System.Windows.Clipboard.SetText(text, System.Windows.TextDataFormat.UnicodeText);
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
            catch (ExternalException) when (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception)
            {
                return CopyAttemptResult.Failure("Clipboard could not be updated.");
            }
        }

        return CopyAttemptResult.Failure("Clipboard is busy.");
    }
}
