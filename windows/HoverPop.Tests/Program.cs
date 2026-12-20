using HoverPop.Core;

int passed = 0;
int failed = 0;

async Task RunAsync(string name, Func<Task> test)
{
    try
    {
        await test();
        passed++;
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.Error.WriteLine($"FAIL  {name}: {ex.Message}");
    }
}

void Run(string name, Action test) =>
    RunAsync(name, () => { test(); return Task.CompletedTask; }).GetAwaiter().GetResult();

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void AssertEqual<T>(T expected, T actual, string? context = null)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        string prefix = context is null ? string.Empty : $"{context}: ";
        throw new InvalidOperationException($"{prefix}Expected '{expected}', got '{actual}'.");
    }
}

// --- Gesture tests ---

Run("Gesture: drag past threshold triggers selection read at release point", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);
    var down = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 100);
    AssertEqual(GestureAction.Dismiss, down.Action);

    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(150, 204), 1120, null, 100);
    AssertEqual(GestureAction.TriggerSelectionRead, up.Action);
    AssertEqual(new ScreenPoint(150, 204), up.AnchorPoint);
    AssertEqual((nint)100, up.SourceWindowHandle);
});

Run("Gesture: left mouse down and wheel dismiss even with no visible popup", () =>
{
    var tracker = new SelectionGestureTracker();

    var leftDown = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(50, 50), 1000, null, 100);
    AssertEqual(GestureAction.Dismiss, leftDown.Action, "Left down with no popup");

    var wheel = tracker.OnMouseWheel(null);
    AssertEqual(GestureAction.Dismiss, wheel.Action, "Wheel with no popup");
});

Run("Gesture: single click below threshold does not trigger", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 100);
    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(103, 202), 1050, null, 100);
    AssertEqual(GestureAction.None, up.Action);
});

Run("Gesture: double-click within time and distance triggers selection read", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 1000, null, 100);
    var firstUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 1040, null, 100);
    AssertEqual(GestureAction.None, firstUp.Action);

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(302, 301), 1200, null, 100);
    var secondUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(302, 301), 1240, null, 100);
    AssertEqual(GestureAction.TriggerSelectionRead, secondUp.Action);
    AssertEqual(new ScreenPoint(302, 301), secondUp.AnchorPoint);
    AssertEqual((nint)100, secondUp.SourceWindowHandle);
});

Run("Gesture: slow second click does not trigger double-click", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 300, doubleClickDistancePx: 8);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 1000, null, 100);
    tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 1050, null, 100);

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 1600, null, 100);
    var secondUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 1650, null, 100);
    AssertEqual(GestureAction.None, secondUp.Action);
});

Run("Gesture: click inside active popup does not dismiss or trigger read", () =>
{
    var tracker = new SelectionGestureTracker();
    var popup = new ScreenRect(200, 100, 280, 136);

    var down = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(230, 118), 1000, popup, 100);
    AssertEqual(GestureAction.None, down.Action);

    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(245, 120), 1060, popup, 100);
    AssertEqual(GestureAction.None, up.Action);
});

Run("Gesture: outside click and wheel scroll dismiss active popup", () =>
{
    var tracker = new SelectionGestureTracker();
    var popup = new ScreenRect(200, 100, 280, 136);

    var outsideDown = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(50, 50), 1000, popup, 100);
    AssertEqual(GestureAction.Dismiss, outsideDown.Action);

    var rightDown = tracker.OnMouseDown(MouseButton.Right, new ScreenPoint(50, 50), 1050, popup, 100);
    AssertEqual(GestureAction.Dismiss, rightDown.Action);

    var wheel = tracker.OnMouseWheel(popup);
    AssertEqual(GestureAction.Dismiss, wheel.Action);
});

Run("Gesture: cross-window drag does not trigger selection read", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);
    var down = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 100);
    AssertEqual(GestureAction.Dismiss, down.Action);

    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(220, 200), 1120, null, 200);
    AssertEqual(GestureAction.None, up.Action, "Cross-window drag must not trigger read");
});

Run("Gesture: cross-window double-click does not trigger selection read", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 1000, null, 100);
    AssertEqual(GestureAction.None, tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 1030, null, 100).Action);

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(301, 301), 1150, null, 200);
    var secondUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(301, 301), 1180, null, 200);
    AssertEqual(GestureAction.None, secondUp.Action, "Cross-window double-click must not trigger read");
});

Run("Gesture: reset across foreground switch cancels in-progress drag and double-click", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);

    // Drag interrupted by foreground switch reset.
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 100);
    tracker.Reset();
    var dragUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(200, 200), 1100, null, 100);
    AssertEqual(GestureAction.None, dragUp.Action, "Drag after reset must not trigger");

    // Double-click interrupted by foreground switch reset (even when returning to same HWND).
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 2000, null, 100);
    tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 2030, null, 100);
    tracker.Reset();
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 2150, null, 100);
    var secondUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 2180, null, 100);
    AssertEqual(GestureAction.None, secondUp.Action, "Double-click after reset must not trigger");
});

Run("Gesture: zero source window handle does not trigger selection read", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 0);
    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(180, 200), 1100, null, 0);
    AssertEqual(GestureAction.None, up.Action, "Drag with zero HWND on down and up must not trigger");

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1200, null, 100);
    var zeroUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(180, 200), 1300, null, 0);
    AssertEqual(GestureAction.None, zeroUp.Action, "Drag with zero HWND on up must not trigger");

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1400, null, 0);
    var zeroDown = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(180, 200), 1500, null, 100);
    AssertEqual(GestureAction.None, zeroDown.Action, "Drag with zero HWND on down must not trigger");
});

Run("Gesture: inactive window first drag succeeds when that same window activates", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);

    // Down lands on inactive window 200 (pointer root HWND), then window 200 activates.
    var down = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 200);
    AssertEqual(GestureAction.Dismiss, down.Action);

    tracker.OnForegroundWindowChanged(200);

    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(180, 205), 1120, null, 200);
    AssertEqual(GestureAction.TriggerSelectionRead, up.Action, "Activating the clicked window must preserve pending drag");
    AssertEqual(new ScreenPoint(180, 205), up.AnchorPoint);
    AssertEqual((nint)200, up.SourceWindowHandle);
});

Run("Gesture: inactive window first double-click succeeds when that same window activates", () =>
{
    // Activation between first down and first up.
    var tracker1 = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);
    tracker1.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 1000, null, 200);
    tracker1.OnForegroundWindowChanged(200);
    var firstUp1 = tracker1.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 1030, null, 200);
    AssertEqual(GestureAction.None, firstUp1.Action);

    tracker1.OnMouseDown(MouseButton.Left, new ScreenPoint(301, 300), 1150, null, 200);
    var secondUp1 = tracker1.OnMouseUp(MouseButton.Left, new ScreenPoint(301, 300), 1180, null, 200);
    AssertEqual(GestureAction.TriggerSelectionRead, secondUp1.Action, "Double-click with activation during first click must trigger");
    AssertEqual((nint)200, secondUp1.SourceWindowHandle);

    // Activation between first up and second down.
    var tracker2 = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);
    tracker2.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 2000, null, 200);
    var firstUp2 = tracker2.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 2030, null, 200);
    AssertEqual(GestureAction.None, firstUp2.Action);

    tracker2.OnForegroundWindowChanged(200);

    tracker2.OnMouseDown(MouseButton.Left, new ScreenPoint(301, 300), 2150, null, 200);
    var secondUp2 = tracker2.OnMouseUp(MouseButton.Left, new ScreenPoint(301, 300), 2180, null, 200);
    AssertEqual(GestureAction.TriggerSelectionRead, secondUp2.Action, "Double-click with activation between clicks must trigger");
    AssertEqual((nint)200, secondUp2.SourceWindowHandle);
});

Run("Gesture: unrelated foreground switch resets pending drag and first click", () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6, doubleClickTimeMs: 400, doubleClickDistancePx: 8);

    // Unrelated switch during drag.
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1000, null, 200);
    tracker.OnForegroundWindowChanged(300);
    var dragUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(200, 200), 1100, null, 200);
    AssertEqual(GestureAction.None, dragUp.Action, "Unrelated foreground switch must cancel pending drag");

    // Zero foreground handle during drag.
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(100, 200), 1200, null, 200);
    tracker.OnForegroundWindowChanged(0);
    var zeroSwitchUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(200, 200), 1300, null, 200);
    AssertEqual(GestureAction.None, zeroSwitchUp.Action, "Zero foreground switch must cancel pending drag");

    // Unrelated switch between clicks of a double-click (even if original window later regains focus).
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 2000, null, 200);
    tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 2030, null, 200);
    tracker.OnForegroundWindowChanged(300);
    tracker.OnForegroundWindowChanged(200);
    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(300, 300), 2150, null, 200);
    var secondUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(300, 300), 2180, null, 200);
    AssertEqual(GestureAction.None, secondUp.Action, "Unrelated foreground switch must cancel pending first click");
});

await RunAsync("Gesture + Controller: non-activating shadow drags are rejected before reading", async () =>
{
    var tracker = new SelectionGestureTracker(dragThresholdPx: 6);
    var buttonBounds = new ScreenRect(208, 108, 272, 128);
    nint foregroundWindow = 100;
    nint popupWindow = 900;

    // 1. Down in transparent shadow margin (popup HWND 900), popup hides, release over underlying window 100.
    var marginDown = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(202, 102), 1000, buttonBounds, popupWindow);
    AssertEqual(GestureAction.Dismiss, marginDown.Action, "Shadow margin down must dismiss");

    var underlyingUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(260, 102), 1080, null, foregroundWindow);
    AssertEqual(GestureAction.None, underlyingUp.Action, "Shadow-to-underlying cross-window drag must not trigger");

    // 2. Drag entirely over a non-activating window 900 while window 100 stays foreground.
    int readCalls = 0;
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) =>
        {
            readCalls++;
            return Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(foregroundWindow, 500, [7], "Wrong", "range", pt)));
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => foregroundWindow, new ImmediateDelayScheduler());

    tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(202, 102), 2000, buttonBounds, popupWindow);
    var nonActivatingUp = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(260, 102), 2080, buttonBounds, popupWindow);
    if (nonActivatingUp.Action == GestureAction.TriggerSelectionRead)
    {
        await controller.TriggerSelectionReadAsync(nonActivatingUp.AnchorPoint, nonActivatingUp.SourceWindowHandle);
    }

    AssertEqual(0, readCalls, "Non-activating window drag must be rejected before reading");
    Assert(!popup.IsVisible, "Popup must not show for non-activating window drag");
});

Run("Gesture: hook-time button bounds prevent queued Copy tap from dismissing after popup hides", () =>
{
    var tracker = new SelectionGestureTracker();
    var buttonBoundsAtHookTime = new ScreenRect(208, 108, 272, 128);

    // Down captured inside button bounds at hook time; even if Up arrives after popup hides (null bounds),
    // the Copy tap must not dismiss or trigger a new selection read.
    var down = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(240, 118), 1000, buttonBoundsAtHookTime, 100);
    AssertEqual(GestureAction.None, down.Action, "Copy tap down inside button bounds must not dismiss");

    var up = tracker.OnMouseUp(MouseButton.Left, new ScreenPoint(240, 118), 1040, null, 100);
    AssertEqual(GestureAction.None, up.Action, "Copy tap up after popup hides must not trigger read");

    // Clicking in transparent margin outside button-only bounds must dismiss.
    var marginDown = tracker.OnMouseDown(MouseButton.Left, new ScreenPoint(202, 102), 1200, buttonBoundsAtHookTime, 100);
    AssertEqual(GestureAction.Dismiss, marginDown.Action, "Click in transparent margin outside button must dismiss");
});

// --- Placement tests ---

Run("Placement: centers above cursor with DPI-scaled offset when room exists", () =>
{
    var monitor = new MonitorWorkArea(new ScreenRect(0, 0, 1920, 1080), DpiScale: 1.5);
    var popupSize = new PhysicalSize(120, 48);
    var cursor = new ScreenPoint(500, 400);

    // 14 DIP * 1.5 = 21px
    var pos = PopupPlacement.CalculatePhysicalPosition(cursor, popupSize, monitor);
    AssertEqual(440, pos.X, "X");
    AssertEqual(400 - 48 - 21, pos.Y, "Y");
});

Run("Placement: flips below cursor when near top edge", () =>
{
    var monitor = new MonitorWorkArea(new ScreenRect(0, 0, 1920, 1080), DpiScale: 1.0);
    var popupSize = new PhysicalSize(80, 32);
    var cursor = new ScreenPoint(500, 20);

    var pos = PopupPlacement.CalculatePhysicalPosition(cursor, popupSize, monitor);
    AssertEqual(460, pos.X, "X");
    AssertEqual(20 + 14, pos.Y, "Y flipped below cursor");
});

Run("Placement: clamps inside left, right, and bottom edges on negative-coordinate secondary monitor", () =>
{
    // Secondary 4K monitor at 200% DPI positioned to the left of primary monitor.
    var monitor = new MonitorWorkArea(new ScreenRect(-3840, 0, 0, 2100), DpiScale: 2.0);
    var popupSize = new PhysicalSize(160, 64);

    // Margin at 200% = 16px.
    var leftEdge = PopupPlacement.CalculatePhysicalPosition(new ScreenPoint(-3835, 500), popupSize, monitor);
    AssertEqual(-3840 + 16, leftEdge.X, "Left clamp");

    var rightEdge = PopupPlacement.CalculatePhysicalPosition(new ScreenPoint(-10, 500), popupSize, monitor);
    AssertEqual(0 - 16 - 160, rightEdge.X, "Right clamp");

    var bottomEdge = PopupPlacement.CalculatePhysicalPosition(new ScreenPoint(-1000, 2095), popupSize, monitor);
    Assert(bottomEdge.Y + popupSize.Height <= 2100 - 16, "Bottom clamp");
});

// --- Selection validation & revalidation tests ---

Run("Validation: fails closed on password, blank, multi-range, and own window", () =>
{
    var anchor = new ScreenPoint(100, 100);

    AssertEqual(SelectionReadStatus.PasswordField,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: true, 1, "secret", [1, 2], null, anchor).Status);

    AssertEqual(SelectionReadStatus.BlankSelection,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: false, 1, "   \r\n\t ", [1, 2], null, anchor).Status);

    AssertEqual(SelectionReadStatus.MultipleRanges,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: false, 2, "abc", [1, 2], null, anchor).Status);

    AssertEqual(SelectionReadStatus.OwnWindow,
        SelectionValidation.EvaluateSingleSelection(1, 999, 999, isPassword: false, 1, "abc", [1, 2], null, anchor).Status);

    var unicode = SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: false, 1, "café 🚀 日本語", [1, 2], "tok", anchor);
    Assert(unicode.IsValid && unicode.Snapshot?.Text == "café 🚀 日本語", "Unicode selection should be accepted");
});

Run("Revalidation: detects focus, element, password, text, and range mismatches", () =>
{
    var snap = new SelectionSnapshot(10, 200, [42, 7], "hello", "range-1", new ScreenPoint(10, 10));

    Assert(SelectionValidation.Revalidate(snap, 10, 200, false, [42, 7], 1, "hello", RangeMatchState.Matched).IsValid,
        "Exact match should pass");
    Assert(SelectionValidation.Revalidate(snap, 10, 200, false, [42, 7], 1, "hello", RangeMatchState.Unavailable).IsValid,
        "Unavailable range comparison should pass when window/element/text match");
    Assert(!SelectionValidation.Revalidate(snap, 11, 200, false, [42, 7], 1, "hello", RangeMatchState.Matched).IsValid,
        "Different HWND must fail");
    Assert(!SelectionValidation.Revalidate(snap, 10, 200, false, [42, 8], 1, "hello", RangeMatchState.Matched).IsValid,
        "Different RuntimeId must fail");
    Assert(!SelectionValidation.Revalidate(snap, 10, 200, true, [42, 7], 1, "hello", RangeMatchState.Matched).IsValid,
        "Password field must fail");
    Assert(!SelectionValidation.Revalidate(snap, 10, 200, false, [42, 7], 1, "world", RangeMatchState.Matched).IsValid,
        "Changed text must fail");
    Assert(!SelectionValidation.Revalidate(snap, 10, 200, false, [42, 7], 1, "hello", RangeMatchState.Mismatch).IsValid,
        "Moved range with same text must fail");
});

Run("Validation & Revalidation: fail closed when runtime identity is unavailable", () =>
{
    var anchor = new ScreenPoint(100, 100);

    Assert(!SelectionValidation.RuntimeIdsMatch(null, null), "Null runtime IDs must not match");
    Assert(!SelectionValidation.RuntimeIdsMatch([], []), "Empty runtime IDs must not match");

    AssertEqual(SelectionReadStatus.Unavailable,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: false, 1, "abc", null, null, anchor).Status);
    AssertEqual(SelectionReadStatus.Unavailable,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: false, 1, "abc", [], null, anchor).Status);

    var snapWithoutId = new SelectionSnapshot(10, 200, null, "hello", "range-1", anchor);
    Assert(!SelectionValidation.Revalidate(snapWithoutId, 10, 200, false, [42, 7], 1, "hello", RangeMatchState.Matched).IsValid,
        "Missing captured RuntimeId must fail revalidation");

    var snapWithId = new SelectionSnapshot(10, 200, [42, 7], "hello", "range-1", anchor);
    Assert(!SelectionValidation.Revalidate(snapWithId, 10, 200, false, null, 1, "hello", RangeMatchState.Matched).IsValid,
        "Missing live RuntimeId must fail revalidation");
});

Run("Validation & Revalidation: fail closed when password property is unknown", () =>
{
    var anchor = new ScreenPoint(100, 100);

    AssertEqual(SelectionReadStatus.PasswordField,
        SelectionValidation.EvaluateSingleSelection(1, 200, 999, isPassword: null, 1, "maybe-secret", [1, 2], null, anchor).Status);

    var snap = new SelectionSnapshot(10, 200, [42, 7], "hello", "range-1", anchor);
    Assert(!SelectionValidation.Revalidate(snap, 10, 200, currentIsPassword: null, [42, 7], 1, "hello", RangeMatchState.Matched).IsValid,
        "Unknown password state must fail revalidation");
});

// --- Controller tests (stale reads, passive clipboard safety, explicit Copy, dismissal) ---

await RunAsync("Controller: passive selection shows popup and never touches clipboard", async () =>
{
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [1, 2], "Hello HoverPop", null, pt)))
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(320, 240));

    Assert(popup.IsVisible, "Popup should be visible");
    AssertEqual(new ScreenPoint(320, 240), popup.LastShownAnchor);
    AssertEqual(0, clipboard.Writes.Count, "Passive selection must never touch clipboard");
});

await RunAsync("Controller: stale background read is ignored when superseded by dismissal or newer gesture", async () =>
{
    var firstReadGate = new TaskCompletionSource<SelectionReadResult>();
    int callCount = 0;

    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, ct) =>
        {
            callCount++;
            if (callCount == 1)
            {
                return firstReadGate.Task;
            }

            return Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(100, 500, [1], "Second selection", null, pt)));
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    Task firstTask = controller.TriggerSelectionReadAsync(new ScreenPoint(10, 10));
    Task secondTask = controller.TriggerSelectionReadAsync(new ScreenPoint(200, 200));
    await secondTask;

    Assert(popup.IsVisible, "Second selection should show popup");
    AssertEqual("Second selection", controller.ActiveSnapshot?.Text);

    // Complete stale first read after second already won.
    firstReadGate.SetResult(SelectionReadResult.Success(
        new SelectionSnapshot(100, 500, [1], "Stale first selection", null, new ScreenPoint(10, 10))));
    await firstTask;

    AssertEqual("Second selection", controller.ActiveSnapshot?.Text, "Stale read must not overwrite active snapshot");
    AssertEqual(new ScreenPoint(200, 200), popup.LastShownAnchor, "Stale read must not reposition popup");
});

await RunAsync("Controller: explicit Copy revalidates and writes plain text once", async () =>
{
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Exact text — ✓", "range", pt))),
        RevalidateHandler = (snap, _) => Task.FromResult(RevalidationResult.Valid())
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    var result = await controller.ExecuteExplicitCopyAsync();

    Assert(result.Succeeded, "Explicit Copy should succeed");
    Assert(!popup.IsVisible, "Popup should hide on Copy");
    AssertEqual(1, clipboard.Writes.Count);
    AssertEqual("Exact text — ✓", clipboard.Writes[0]);
});

await RunAsync("Controller: explicit Copy fails closed when revalidation fails and leaves clipboard untouched", async () =>
{
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Original", "range", pt))),
        RevalidateHandler = (snap, _) => Task.FromResult(RevalidationResult.Invalid("Selection range moved."))
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    var result = await controller.ExecuteExplicitCopyAsync();

    Assert(!result.Succeeded, "Stale Copy must fail closed");
    Assert(!popup.IsVisible, "Popup should be hidden");
    AssertEqual(0, clipboard.Writes.Count, "Clipboard must not be written when revalidation fails");
});

await RunAsync("Controller: explicit Copy handles busy clipboard gracefully in a single attempt", async () =>
{
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Copy me", "range", pt))),
        RevalidateHandler = (snap, _) => Task.FromResult(RevalidationResult.Valid())
    };
    var clipboard = new FakeClipboardWriter { ShouldFail = true };
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    var result = await controller.ExecuteExplicitCopyAsync();

    Assert(!result.Succeeded, "Clipboard failure should surface as failure result");
    AssertEqual(1, clipboard.AttemptCount, "Clipboard write must be attempted once without retries");
    Assert(!popup.IsVisible, "Popup should remain hidden");
    Assert(controller.ActiveSnapshot is null, "Active snapshot should be cleared");
});

await RunAsync("Controller: focus loss dismisses active popup and blocks subsequent Copy", async () =>
{
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Selected", "range", pt)))
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    Assert(popup.IsVisible, "Popup should be visible");

    controller.OnForegroundWindowChanged(999);
    Assert(!popup.IsVisible, "Popup should dismiss on focus loss");

    var copyResult = await controller.ExecuteExplicitCopyAsync();
    Assert(!copyResult.Succeeded, "Copy after dismissal must not succeed");
    AssertEqual(0, clipboard.Writes.Count);
});

await RunAsync("Controller: 5s auto-dismiss hides popup", async () =>
{
    var scheduler = new ManualDelayScheduler();
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Timed", "range", pt)))
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(
        reader,
        clipboard,
        popup,
        () => 100,
        scheduler,
        selectionReadDelay: TimeSpan.FromMilliseconds(90),
        autoDismissDelay: TimeSpan.FromSeconds(5));

    Task readTask = controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    // Complete initial 90ms read delay.
    scheduler.ReleaseNext();
    await readTask;

    Assert(popup.IsVisible, "Popup should be visible after read delay");

    // Complete 5s auto-dismiss delay.
    scheduler.ReleaseNext();
    await Task.Yield();
    // Give continuation a moment to settle deterministically.
    for (int i = 0; i < 20 && popup.IsVisible; i++)
    {
        await Task.Delay(5);
    }

    Assert(!popup.IsVisible, "Popup should auto-dismiss after 5s");
    Assert(controller.ActiveSnapshot is null, "Snapshot should be cleared after auto-dismiss");
});

await RunAsync("Controller: foreground change cancels pending delay/read even with no ActiveSnapshot", async () =>
{
    var scheduler = new ManualDelayScheduler();
    int readCalls = 0;
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) =>
        {
            readCalls++;
            return Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(100, 500, [7], "Should not show", "range", pt)));
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => 100, scheduler);

    Task readTask = controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    Assert(controller.ActiveSnapshot is null, "No active snapshot during delay");

    // Foreground changes before the 90ms read delay finishes.
    controller.OnForegroundWindowChanged(999);
    scheduler.ReleaseNext();
    await readTask;

    AssertEqual(0, readCalls, "Pending read must be cancelled before reading");
    Assert(!popup.IsVisible, "Popup must not appear after foreground change during delay");
});

await RunAsync("Controller: dismissal, focus loss, new gesture, and shutdown cancel pending revalidation and clipboard writes", async () =>
{
    foreach (string trigger in new[] { "dismiss", "focus-loss", "new-gesture", "dispose" })
    {
        var revalidateStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var revalidateCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var reader = new FakeSelectionReader
        {
            ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(100, 500, [7], "Secret", "range", pt))),
            RevalidateHandler = async (_, ct) =>
            {
                revalidateStarted.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException)
                {
                    revalidateCancelled.TrySetResult();
                    throw;
                }
                return RevalidationResult.Valid();
            }
        };
        var clipboard = new FakeClipboardWriter();
        var popup = new FakePopupView();
        using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

        await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
        Task<CopyAttemptResult> copyTask = controller.ExecuteExplicitCopyAsync();
        await revalidateStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));

        switch (trigger)
        {
            case "dismiss":
                controller.Dismiss();
                break;
            case "focus-loss":
                controller.OnForegroundWindowChanged(999);
                break;
            case "new-gesture":
                _ = controller.TriggerSelectionReadAsync(new ScreenPoint(200, 200));
                break;
            case "dispose":
                controller.Dispose();
                break;
        }

        Task completed = await Task.WhenAny(revalidateCancelled.Task, Task.Delay(250));
        Assert(completed == revalidateCancelled.Task, $"Revalidation must be cancelled on {trigger}");

        CopyAttemptResult copyResult = await copyTask;
        Assert(!copyResult.Succeeded, $"Copy must fail on {trigger}");
        AssertEqual(0, clipboard.Writes.Count, $"Clipboard must stay untouched on {trigger}");
    }

    // Also verify cancellation during in-flight clipboard write.
    var writeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var writeCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var reader2 = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "RetryText", "range", pt))),
        RevalidateHandler = (_, _) => Task.FromResult(RevalidationResult.Valid())
    };
    var clipboard2 = new FakeClipboardWriter
    {
        WriteHandler = async (_, ct) =>
        {
            writeStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            catch (OperationCanceledException)
            {
                writeCancelled.TrySetResult();
                throw;
            }
            return CopyAttemptResult.Success();
        }
    };
    var popup2 = new FakePopupView();
    using var controller2 = new HoverPopController(reader2, clipboard2, popup2, () => 100, new ImmediateDelayScheduler());

    await controller2.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    Task<CopyAttemptResult> copyTask2 = controller2.ExecuteExplicitCopyAsync();
    await writeStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));

    controller2.OnForegroundWindowChanged(999);
    Task writeWait = await Task.WhenAny(writeCancelled.Task, Task.Delay(250));
    Assert(writeWait == writeCancelled.Task, "In-flight clipboard write must be cancelled on focus loss");
    CopyAttemptResult copyResult2 = await copyTask2;
    Assert(!copyResult2.Succeeded, "Cancelled clipboard write must not succeed");
});

await RunAsync("Controller: continuations serialize on captured SynchronizationContext", async () =>
{
    var syncContext = new RecordingSynchronizationContext();
    SynchronizationContext? previous = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(syncContext);
    try
    {
        var readGate = new TaskCompletionSource<SelectionReadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reader = new FakeSelectionReader
        {
            ReadHandler = (_, _) => readGate.Task
        };
        var clipboard = new FakeClipboardWriter();
        var popup = new FakePopupView
        {
            OnShowAt = () => Assert(SynchronizationContext.Current == syncContext,
                "ShowAt must run on the captured SynchronizationContext")
        };
        using var controller = new HoverPopController(reader, clipboard, popup, () => 100, new ImmediateDelayScheduler());

        Task readTask = controller.TriggerSelectionReadAsync(new ScreenPoint(50, 60));
        Assert(!readTask.IsCompleted, "Read task should await the controlled incomplete task");

        readGate.SetResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "DispatcherBound", "range", new ScreenPoint(50, 60))));

        await readTask;
        Assert(popup.IsVisible, "Popup should be shown");
        Assert(syncContext.PostCount > 0, "Continuations must post back to captured SynchronizationContext");
    }
    finally
    {
        SynchronizationContext.SetSynchronizationContext(previous);
    }
});

await RunAsync("Controller: rejects read when foreground switched between hook capture and queued dispatch", async () =>
{
    nint currentForeground = 200;
    int readCalls = 0;
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) =>
        {
            readCalls++;
            return Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(currentForeground, 500, [7], "Wrong window", "range", pt)));
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => currentForeground, new ImmediateDelayScheduler());

    // Gesture originated in window 100, but foreground already switched to 200 before queued dispatch ran.
    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100), expectedSourceWindowHandle: 100);

    AssertEqual(0, readCalls, "Must not read when foreground changed before queued dispatch");
    Assert(!popup.IsVisible, "Popup must not show for switched foreground");
});

await RunAsync("Controller: captures foreground before delay and rejects switched sources", async () =>
{
    var scheduler = new ManualDelayScheduler();
    nint currentForeground = 100;
    int readCalls = 0;

    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) =>
        {
            readCalls++;
            return Task.FromResult(SelectionReadResult.Success(
                new SelectionSnapshot(currentForeground, 500, [7], "Switched text", "range", pt)));
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => currentForeground, scheduler);

    // Gesture happens in window 100; before the 90ms delay finishes, foreground switches to 200
    // (even without an explicit OnForegroundWindowChanged event).
    Task readTask = controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    currentForeground = 200;
    scheduler.ReleaseNext();
    await readTask;

    AssertEqual(0, readCalls, "Must not read when foreground switched during delay");
    Assert(!popup.IsVisible, "Popup must not show for switched foreground");

    // Also verify rejecting a reader result whose SourceWindowHandle differs from captured source.
    currentForeground = 300;
    var mismatchedReader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(400, 500, [7], "Wrong window", "range", pt)))
    };
    using var controller2 = new HoverPopController(mismatchedReader, clipboard, popup, () => currentForeground, new ImmediateDelayScheduler());

    await controller2.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    Assert(!popup.IsVisible, "Popup must not show when reader returns a different source window");
    Assert(controller2.ActiveSnapshot is null, "ActiveSnapshot must remain null on source mismatch");
});

await RunAsync("Controller: checks foreground right before clipboard write", async () =>
{
    nint currentForeground = 100;
    var reader = new FakeSelectionReader
    {
        ReadHandler = (pt, _) => Task.FromResult(SelectionReadResult.Success(
            new SelectionSnapshot(100, 500, [7], "Sensitive", "range", pt))),
        RevalidateHandler = (_, _) =>
        {
            // Simulate foreground switching right as revalidation finishes, before focus hook runs.
            currentForeground = 200;
            return Task.FromResult(RevalidationResult.Valid());
        }
    };
    var clipboard = new FakeClipboardWriter();
    var popup = new FakePopupView();
    using var controller = new HoverPopController(reader, clipboard, popup, () => currentForeground, new ImmediateDelayScheduler());

    await controller.TriggerSelectionReadAsync(new ScreenPoint(100, 100));
    CopyAttemptResult result = await controller.ExecuteExplicitCopyAsync();

    Assert(!result.Succeeded, "Copy must fail closed if foreground changed before clipboard write");
    AssertEqual(0, clipboard.Writes.Count, "Clipboard must not be written after foreground switch");
});

Console.WriteLine($"\nSummary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

sealed class FakeSelectionReader : ISelectionReader
{
    public Func<ScreenPoint, CancellationToken, Task<SelectionReadResult>> ReadHandler { get; set; } =
        (_, _) => Task.FromResult(SelectionReadResult.Failed(SelectionReadStatus.NoSelection));

    public Func<SelectionSnapshot, CancellationToken, Task<RevalidationResult>> RevalidateHandler { get; set; } =
        (_, _) => Task.FromResult(RevalidationResult.Valid());

    public Task<SelectionReadResult> ReadSelectionAsync(
        ScreenPoint anchorPoint,
        nint expectedSourceWindowHandle,
        CancellationToken cancellationToken) =>
        ReadHandler(anchorPoint, cancellationToken);

    public Task<RevalidationResult> RevalidateAsync(SelectionSnapshot snapshot, CancellationToken cancellationToken) =>
        RevalidateHandler(snapshot, cancellationToken);
}

sealed class FakeClipboardWriter : IClipboardWriter
{
    public List<string> Writes { get; } = [];
    public int AttemptCount { get; private set; }
    public bool ShouldFail { get; set; }
    public Func<string, CancellationToken, Task<CopyAttemptResult>>? WriteHandler { get; set; }

    public Task<CopyAttemptResult> WritePlainTextAsync(
        string text,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken)
    {
        AttemptCount++;

        if (WriteHandler is not null)
        {
            return WriteHandler(text, cancellationToken);
        }

        if (ShouldFail)
        {
            return Task.FromResult(CopyAttemptResult.Failure("Clipboard is busy."));
        }

        Writes.Add(text);
        return Task.FromResult(CopyAttemptResult.Success());
    }
}

sealed class FakePopupView : IPopupView
{
    public bool IsVisible { get; private set; }
    public ScreenRect? BoundsPhysical => IsVisible ? new ScreenRect(0, 0, 80, 32) : null;
    public ScreenPoint LastShownAnchor { get; private set; }
    public Action? OnShowAt { get; set; }

    public void ShowAt(ScreenPoint anchorPoint)
    {
        OnShowAt?.Invoke();
        IsVisible = true;
        LastShownAnchor = anchorPoint;
    }

    public void Hide()
    {
        IsVisible = false;
    }
}

sealed class RecordingSynchronizationContext : SynchronizationContext
{
    private int _postCount;
    public int PostCount => Volatile.Read(ref _postCount);

    public override void Post(SendOrPostCallback d, object? state)
    {
        Interlocked.Increment(ref _postCount);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            SynchronizationContext? previous = Current;
            SetSynchronizationContext(this);
            try
            {
                d(state);
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        });
    }
}

sealed class ImmediateDelayScheduler : IDelayScheduler
{
    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return duration >= TimeSpan.FromSeconds(1)
            ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(cancellationToken)
            : Task.CompletedTask;
    }
}

sealed class ManualDelayScheduler : IDelayScheduler
{
    private readonly Queue<TaskCompletionSource> _pending = new();

    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        lock (_pending)
        {
            _pending.Enqueue(tcs);
        }

        return tcs.Task;
    }

    public void ReleaseNext()
    {
        TaskCompletionSource? tcs = null;
        lock (_pending)
        {
            if (_pending.Count > 0)
            {
                tcs = _pending.Dequeue();
            }
        }

        tcs?.TrySetResult();
    }
}
