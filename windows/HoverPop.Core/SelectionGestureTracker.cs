namespace HoverPop.Core;

public enum MouseButton
{
    Left,
    Right,
    Middle,
    Other
}

public enum GestureAction
{
    None,
    Dismiss,
    TriggerSelectionRead
}

public sealed record GestureDecision(
    GestureAction Action,
    ScreenPoint AnchorPoint = default,
    nint SourceWindowHandle = 0);

public sealed class SelectionGestureTracker
{
    private readonly int _dragThresholdPx;
    private readonly int _doubleClickTimeMs;
    private readonly int _doubleClickDistancePx;

    private bool _shiftDown;
    private bool _leftButtonDown;
    private bool _pressedInsidePopup;
    private ScreenPoint _leftDownPoint;
    private nint _leftDownWindowHandle;

    private bool _hasPreviousClick;
    private ScreenPoint _previousClickPoint;
    private long _previousClickTimestampMs;
    private nint _previousClickWindowHandle;

    public SelectionGestureTracker(
        int dragThresholdPx = 5,
        int doubleClickTimeMs = 500,
        int doubleClickDistancePx = 8)
    {
        _dragThresholdPx = Math.Max(1, dragThresholdPx);
        _doubleClickTimeMs = Math.Max(50, doubleClickTimeMs);
        _doubleClickDistancePx = Math.Max(1, doubleClickDistancePx);
    }

    public GestureDecision OnMouseDown(
        MouseButton button,
        ScreenPoint point,
        long timestampMs,
        ScreenRect? activePopupBounds,
        nint sourceWindowHandle,
        bool shiftDown = false)
    {
        bool insidePopup = activePopupBounds.HasValue && activePopupBounds.Value.Contains(point);

        if (button != MouseButton.Left)
        {
            _leftButtonDown = false;
            _pressedInsidePopup = false;
            _leftDownWindowHandle = 0;
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
            return insidePopup
                ? new GestureDecision(GestureAction.None)
                : new GestureDecision(GestureAction.Dismiss);
        }

        _shiftDown = shiftDown;
        _leftButtonDown = true;
        _pressedInsidePopup = insidePopup;
        _leftDownPoint = point;
        _leftDownWindowHandle = sourceWindowHandle;

        if (insidePopup)
        {
            // Clicking the non-activating Copy button should not start a selection gesture or dismiss before click fires.
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
            return new GestureDecision(GestureAction.None);
        }

        if (_hasPreviousClick && _previousClickWindowHandle != sourceWindowHandle)
        {
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
        }

        // Always dismiss/cancel pending reads or in-flight copies on any mouse down outside the popup,
        // even when no popup is currently visible.
        return new GestureDecision(GestureAction.Dismiss);
    }

    public GestureDecision OnMouseUp(
        MouseButton button,
        ScreenPoint point,
        long timestampMs,
        ScreenRect? activePopupBounds,
        nint sourceWindowHandle)
    {
        if (button != MouseButton.Left)
        {
            return new GestureDecision(GestureAction.None);
        }

        if (!_leftButtonDown)
        {
            return new GestureDecision(GestureAction.None);
        }

        bool startedInsidePopup = _pressedInsidePopup;
        ScreenPoint downPoint = _leftDownPoint;
        nint downWindowHandle = _leftDownWindowHandle;
        _leftButtonDown = false;
        _pressedInsidePopup = false;
        _leftDownWindowHandle = 0;

        if (startedInsidePopup)
        {
            return new GestureDecision(GestureAction.None);
        }

        if (activePopupBounds.HasValue && activePopupBounds.Value.Contains(point))
        {
            return new GestureDecision(GestureAction.None);
        }

        if (sourceWindowHandle == 0 || downWindowHandle == 0 || sourceWindowHandle != downWindowHandle)
        {
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
            return new GestureDecision(GestureAction.None);
        }

        int dx = Math.Abs(point.X - downPoint.X);
        int dy = Math.Abs(point.Y - downPoint.Y);
        if (_shiftDown || dx >= _dragThresholdPx || dy >= _dragThresholdPx)
        {
            // Drag or Shift-click selection completed.
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
            return new GestureDecision(GestureAction.TriggerSelectionRead, point, sourceWindowHandle);
        }

        if (_hasPreviousClick && _previousClickWindowHandle == sourceWindowHandle)
        {
            long elapsed = timestampMs - _previousClickTimestampMs;
            int cdx = Math.Abs(point.X - _previousClickPoint.X);
            int cdy = Math.Abs(point.Y - _previousClickPoint.Y);

            if (elapsed >= 0 &&
                elapsed <= _doubleClickTimeMs &&
                cdx <= _doubleClickDistancePx &&
                cdy <= _doubleClickDistancePx)
            {
                // Double-click (or triple-click continuation) completed.
                _previousClickPoint = point;
                _previousClickTimestampMs = timestampMs;
                _previousClickWindowHandle = sourceWindowHandle;
                return new GestureDecision(GestureAction.TriggerSelectionRead, point, sourceWindowHandle);
            }
        }

        _hasPreviousClick = true;
        _previousClickPoint = point;
        _previousClickTimestampMs = timestampMs;
        _previousClickWindowHandle = sourceWindowHandle;
        return new GestureDecision(GestureAction.None);
    }

    public GestureDecision OnMouseWheel(ScreenRect? activePopupBounds = null)
    {
        _hasPreviousClick = false;
        _previousClickWindowHandle = 0;
        return new GestureDecision(GestureAction.Dismiss);
    }

    public void OnForegroundWindowChanged(nint newForegroundWindow)
    {
        if (newForegroundWindow == 0)
        {
            Reset();
            return;
        }

        if (_leftButtonDown && (_pressedInsidePopup || _leftDownWindowHandle != newForegroundWindow))
        {
            _leftButtonDown = false;
            _pressedInsidePopup = false;
            _leftDownWindowHandle = 0;
        }

        if (_hasPreviousClick && _previousClickWindowHandle != newForegroundWindow)
        {
            _hasPreviousClick = false;
            _previousClickWindowHandle = 0;
        }
    }

    public void Reset()
    {
        _leftButtonDown = false;
        _pressedInsidePopup = false;
        _leftDownWindowHandle = 0;
        _hasPreviousClick = false;
        _previousClickWindowHandle = 0;
    }
}
