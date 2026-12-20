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
    ScreenPoint AnchorPoint = default);

public sealed class SelectionGestureTracker
{
    private readonly int _dragThresholdPx;
    private readonly int _doubleClickTimeMs;
    private readonly int _doubleClickDistancePx;

    private bool _leftButtonDown;
    private bool _pressedInsidePopup;
    private ScreenPoint _leftDownPoint;

    private bool _hasPreviousClick;
    private ScreenPoint _previousClickPoint;
    private long _previousClickTimestampMs;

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
        ScreenRect? activePopupBounds)
    {
        bool insidePopup = activePopupBounds.HasValue && activePopupBounds.Value.Contains(point);

        if (button != MouseButton.Left)
        {
            _leftButtonDown = false;
            _pressedInsidePopup = false;
            _hasPreviousClick = false;
            return insidePopup
                ? new GestureDecision(GestureAction.None)
                : new GestureDecision(GestureAction.Dismiss);
        }

        _leftButtonDown = true;
        _pressedInsidePopup = insidePopup;
        _leftDownPoint = point;

        if (insidePopup)
        {
            // Clicking the non-activating Copy button should not start a selection gesture or dismiss before click fires.
            _hasPreviousClick = false;
            return new GestureDecision(GestureAction.None);
        }

        // Always dismiss/cancel pending reads or copy retries on any mouse down outside the popup,
        // even when no popup is currently visible.
        return new GestureDecision(GestureAction.Dismiss);
    }

    public GestureDecision OnMouseUp(
        MouseButton button,
        ScreenPoint point,
        long timestampMs,
        ScreenRect? activePopupBounds)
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
        _leftButtonDown = false;
        _pressedInsidePopup = false;

        if (startedInsidePopup)
        {
            return new GestureDecision(GestureAction.None);
        }

        if (activePopupBounds.HasValue && activePopupBounds.Value.Contains(point))
        {
            return new GestureDecision(GestureAction.None);
        }

        int dx = Math.Abs(point.X - downPoint.X);
        int dy = Math.Abs(point.Y - downPoint.Y);
        if (dx >= _dragThresholdPx || dy >= _dragThresholdPx)
        {
            // Drag selection completed.
            _hasPreviousClick = false;
            return new GestureDecision(GestureAction.TriggerSelectionRead, point);
        }

        if (_hasPreviousClick)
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
                return new GestureDecision(GestureAction.TriggerSelectionRead, point);
            }
        }

        _hasPreviousClick = true;
        _previousClickPoint = point;
        _previousClickTimestampMs = timestampMs;
        return new GestureDecision(GestureAction.None);
    }

    public GestureDecision OnMouseWheel(ScreenRect? activePopupBounds = null)
    {
        _hasPreviousClick = false;
        return new GestureDecision(GestureAction.Dismiss);
    }

    public void Reset()
    {
        _leftButtonDown = false;
        _pressedInsidePopup = false;
        _hasPreviousClick = false;
    }
}
