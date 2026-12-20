namespace HoverPop.Core;

public interface ISelectionReader
{
    Task<SelectionReadResult> ReadSelectionAsync(
        ScreenPoint anchorPoint,
        nint expectedSourceWindowHandle,
        CancellationToken cancellationToken);

    Task<RevalidationResult> RevalidateAsync(
        SelectionSnapshot snapshot,
        CancellationToken cancellationToken);
}

public interface IClipboardWriter
{
    Task<CopyAttemptResult> WritePlainTextAsync(
        string text,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken);
}

public interface IPopupView
{
    bool IsVisible { get; }
    ScreenRect? BoundsPhysical { get; }
    void ShowAt(ScreenPoint anchorPoint);
    void Hide();
}

public interface IDelayScheduler
{
    Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken);
}

public sealed class SystemDelayScheduler : IDelayScheduler
{
    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken) =>
        Task.Delay(duration, cancellationToken);
}

public sealed class HoverPopController : IDisposable
{
    private readonly ISelectionReader _selectionReader;
    private readonly IClipboardWriter _clipboardWriter;
    private readonly IPopupView _popupView;
    private readonly Func<nint> _getForegroundWindow;
    private readonly IDelayScheduler _delayScheduler;
    private readonly TimeSpan _selectionReadDelay;
    private readonly TimeSpan _autoDismissDelay;
    private readonly object _gate = new();

    private long _generation;
    private CancellationTokenSource? _pendingReadCts;
    private CancellationTokenSource? _autoDismissCts;
    private CancellationTokenSource? _pendingCopyCts;
    private SelectionSnapshot? _activeSnapshot;
    private nint _trackedSourceWindowHandle;
    private bool _disposed;

    public HoverPopController(
        ISelectionReader selectionReader,
        IClipboardWriter clipboardWriter,
        IPopupView popupView,
        Func<nint> getForegroundWindow,
        IDelayScheduler? delayScheduler = null,
        TimeSpan? selectionReadDelay = null,
        TimeSpan? autoDismissDelay = null)
    {
        _selectionReader = selectionReader;
        _clipboardWriter = clipboardWriter;
        _popupView = popupView;
        _getForegroundWindow = getForegroundWindow;
        _delayScheduler = delayScheduler ?? new SystemDelayScheduler();
        _selectionReadDelay = selectionReadDelay ?? TimeSpan.FromMilliseconds(90);
        _autoDismissDelay = autoDismissDelay ?? TimeSpan.FromSeconds(5);
    }

    public SelectionSnapshot? ActiveSnapshot
    {
        get
        {
            lock (_gate)
            {
                return _activeSnapshot;
            }
        }
    }

    public Task TriggerSelectionReadAsync(ScreenPoint anchorPoint, nint? expectedSourceWindowHandle = null)
    {
        nint currentForegroundWindow = _getForegroundWindow();
        nint expectedSourceWindow = expectedSourceWindowHandle ?? currentForegroundWindow;
        bool sourceMatchesCurrent = expectedSourceWindow != 0 && currentForegroundWindow == expectedSourceWindow;
        CancellationTokenSource? readCts = null;
        long generation;

        lock (_gate)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }

            CancelPendingReadLocked();
            CancelAutoDismissLocked();
            CancelPendingCopyLocked();
            _activeSnapshot = null;
            _generation++;
            generation = _generation;

            if (!sourceMatchesCurrent)
            {
                _trackedSourceWindowHandle = 0;
            }
            else
            {
                _trackedSourceWindowHandle = expectedSourceWindow;
                readCts = new CancellationTokenSource();
                _pendingReadCts = readCts;
            }
        }

        _popupView.Hide();

        if (readCts is null)
        {
            return Task.CompletedTask;
        }

        return RunSelectionReadAsync(anchorPoint, expectedSourceWindow, generation, readCts);
    }

    private async Task RunSelectionReadAsync(
        ScreenPoint anchorPoint,
        nint expectedSourceWindow,
        long generation,
        CancellationTokenSource readCts)
    {
        CancellationToken token = readCts.Token;

        try
        {
            if (_selectionReadDelay > TimeSpan.Zero)
            {
                await _delayScheduler.DelayAsync(_selectionReadDelay, token);
            }

            if (IsStale(generation, token))
            {
                return;
            }

            if (_getForegroundWindow() != expectedSourceWindow)
            {
                DismissIfGenerationMatches(generation);
                return;
            }

            SelectionReadResult result = await _selectionReader
                .ReadSelectionAsync(anchorPoint, expectedSourceWindow, token);

            if (IsStale(generation, token))
            {
                return;
            }

            if (!result.IsValid ||
                result.Snapshot is null ||
                result.Snapshot.SourceWindowHandle != expectedSourceWindow ||
                _getForegroundWindow() != expectedSourceWindow)
            {
                DismissIfGenerationMatches(generation);
                return;
            }

            CancellationTokenSource dismissCts;
            lock (_gate)
            {
                if (_disposed || generation != _generation || token.IsCancellationRequested)
                {
                    return;
                }

                _activeSnapshot = result.Snapshot;
                _trackedSourceWindowHandle = result.Snapshot.SourceWindowHandle;
                CancelAutoDismissLocked();
                dismissCts = new CancellationTokenSource();
                _autoDismissCts = dismissCts;
            }

            _popupView.ShowAt(result.Snapshot.AnchorPoint);
            _ = RunAutoDismissAsync(generation, dismissCts);
        }
        catch (OperationCanceledException)
        {
            // Expected when superseded by a newer gesture, focus loss, or dismissal.
        }
        catch
        {
            // Fail closed on unexpected UIA/COM errors.
            DismissIfGenerationMatches(generation);
        }
        finally
        {
            ReleasePendingReadCts(readCts, generation);
        }
    }

    private async Task RunAutoDismissAsync(long generation, CancellationTokenSource dismissCts)
    {
        try
        {
            await _delayScheduler.DelayAsync(_autoDismissDelay, dismissCts.Token);
            DismissIfGenerationMatches(generation);
        }
        catch (OperationCanceledException)
        {
            // Dismissed or superseded earlier.
        }
        finally
        {
            ReleaseAutoDismissCts(dismissCts);
        }
    }

    public async Task<CopyAttemptResult> ExecuteExplicitCopyAsync(CancellationToken cancellationToken = default)
    {
        SelectionSnapshot? snapshot;
        CancellationTokenSource copyCts;
        long generation;

        lock (_gate)
        {
            if (_disposed)
            {
                return CopyAttemptResult.Failure("Controller is disposed.");
            }

            snapshot = _activeSnapshot;
            if (snapshot is null)
            {
                return CopyAttemptResult.Failure("No active selection.");
            }

            // Invalidate active popup and cancel pending timers/reads/copies immediately.
            CancelPendingReadLocked();
            CancelAutoDismissLocked();
            CancelPendingCopyLocked();
            _activeSnapshot = null;
            _generation++;
            generation = _generation;
            _trackedSourceWindowHandle = snapshot.SourceWindowHandle;
            copyCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _pendingCopyCts = copyCts;
        }

        _popupView.Hide();

        CancellationToken copyToken = copyCts.Token;

        try
        {
            RevalidationResult validation;
            try
            {
                validation = await _selectionReader.RevalidateAsync(snapshot, copyToken);
            }
            catch (OperationCanceledException)
            {
                return CopyAttemptResult.Failure("Revalidation cancelled.");
            }
            catch
            {
                return CopyAttemptResult.Failure("Revalidation failed.");
            }

            if (IsStale(generation, copyToken))
            {
                return CopyAttemptResult.Failure("Copy superseded by a newer action.");
            }

            if (!validation.IsValid)
            {
                return CopyAttemptResult.Failure(validation.FailureReason ?? "Selection is stale.");
            }

            if (_getForegroundWindow() != snapshot.SourceWindowHandle)
            {
                DismissIfGenerationMatches(generation);
                return CopyAttemptResult.Failure("Source window lost focus.");
            }

            try
            {
                return await _clipboardWriter.WritePlainTextAsync(
                    snapshot.Text,
                    snapshot.SourceWindowHandle,
                    copyToken);
            }
            catch (OperationCanceledException)
            {
                return CopyAttemptResult.Failure("Clipboard write cancelled.");
            }
            catch
            {
                return CopyAttemptResult.Failure("Clipboard write failed.");
            }
        }
        finally
        {
            ReleasePendingCopyCts(copyCts, generation);
        }
    }

    public void OnForegroundWindowChanged(nint newForegroundWindow)
    {
        bool shouldDismiss;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            bool hasActiveWork = _activeSnapshot is not null ||
                                 _pendingReadCts is not null ||
                                 _pendingCopyCts is not null;

            shouldDismiss = hasActiveWork &&
                            (newForegroundWindow == 0 || newForegroundWindow != _trackedSourceWindowHandle);
        }

        if (shouldDismiss)
        {
            Dismiss();
        }
    }

    public void Dismiss()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _generation++;
            _activeSnapshot = null;
            _trackedSourceWindowHandle = 0;
            CancelPendingReadLocked();
            CancelAutoDismissLocked();
            CancelPendingCopyLocked();
        }

        _popupView.Hide();
    }

    private bool IsStale(long generation, CancellationToken token)
    {
        lock (_gate)
        {
            return _disposed || token.IsCancellationRequested || generation != _generation;
        }
    }

    private void DismissIfGenerationMatches(long generation)
    {
        bool shouldHide;
        lock (_gate)
        {
            if (_disposed || generation != _generation)
            {
                return;
            }

            shouldHide = _activeSnapshot is not null;
            _activeSnapshot = null;
            _trackedSourceWindowHandle = 0;
            CancelAutoDismissLocked();
        }

        if (shouldHide)
        {
            _popupView.Hide();
        }
    }

    private void CancelPendingReadLocked()
    {
        if (_pendingReadCts is not null)
        {
            try { _pendingReadCts.Cancel(); } catch { }
            _pendingReadCts = null;
        }
    }

    private void CancelAutoDismissLocked()
    {
        if (_autoDismissCts is not null)
        {
            try { _autoDismissCts.Cancel(); } catch { }
            _autoDismissCts = null;
        }
    }

    private void CancelPendingCopyLocked()
    {
        if (_pendingCopyCts is not null)
        {
            try { _pendingCopyCts.Cancel(); } catch { }
            _pendingCopyCts = null;
        }
    }

    private void ReleasePendingReadCts(CancellationTokenSource readCts, long generation)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_pendingReadCts, readCts))
            {
                _pendingReadCts = null;
            }

            if (generation == _generation && _activeSnapshot is null && _pendingCopyCts is null)
            {
                _trackedSourceWindowHandle = 0;
            }
        }

        readCts.Dispose();
    }

    private void ReleaseAutoDismissCts(CancellationTokenSource dismissCts)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_autoDismissCts, dismissCts))
            {
                _autoDismissCts = null;
            }
        }

        dismissCts.Dispose();
    }

    private void ReleasePendingCopyCts(CancellationTokenSource copyCts, long generation)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_pendingCopyCts, copyCts))
            {
                _pendingCopyCts = null;
            }

            if (generation == _generation && _activeSnapshot is null && _pendingReadCts is null)
            {
                _trackedSourceWindowHandle = 0;
            }
        }

        copyCts.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _generation++;
            _activeSnapshot = null;
            _trackedSourceWindowHandle = 0;
            CancelPendingReadLocked();
            CancelAutoDismissLocked();
            CancelPendingCopyLocked();
        }

        _popupView.Hide();
    }
}
