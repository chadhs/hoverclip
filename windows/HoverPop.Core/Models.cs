namespace HoverPop.Core;

public readonly record struct ScreenPoint(int X, int Y);

public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);

    public bool Contains(ScreenPoint point) =>
        point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;
}

public readonly record struct PhysicalSize(int Width, int Height);

public readonly record struct MonitorWorkArea(ScreenRect WorkArea, double DpiScale);

public enum RangeMatchState
{
    Matched,
    Mismatch,
    Unavailable
}

public enum SelectionReadStatus
{
    Valid,
    NoSelection,
    BlankSelection,
    MultipleRanges,
    PasswordField,
    Unsupported,
    OwnWindow,
    Excluded,
    Unavailable
}

public sealed record SelectionSnapshot(
    nint SourceWindowHandle,
    int SourceProcessId,
    int[]? ElementRuntimeId,
    string Text,
    object? NativeRangeToken,
    ScreenPoint AnchorPoint)
{
    // Terminals treat Ctrl+X as a shell key rather than Cut, so the toolbar omits Cut there.
    public bool IsTerminal { get; init; }

    // The selection was found under the pointer rather than on the focused element's chain, so
    // keyboard shortcuts would reach a different control. The toolbar omits Cut and Paste.
    public bool SelectionOutsideFocus { get; init; }
}

public sealed record SelectionReadResult(
    SelectionReadStatus Status,
    SelectionSnapshot? Snapshot = null)
{
    public bool IsValid => Status == SelectionReadStatus.Valid && Snapshot is not null;

    public static SelectionReadResult Success(SelectionSnapshot snapshot) =>
        new(SelectionReadStatus.Valid, snapshot);

    public static SelectionReadResult Failed(SelectionReadStatus status) =>
        new(status, null);
}

public sealed record RevalidationResult(
    bool IsValid,
    string? FailureReason = null)
{
    public static RevalidationResult Valid() => new(true, null);
    public static RevalidationResult Invalid(string reason) => new(false, reason);
}

// Toolbar order matches the macOS default: Open link, Search, Cut, Copy, Paste.
public enum HoverPopAction
{
    OpenLink,
    Search,
    Cut,
    Copy,
    Paste
}

public sealed record ToolbarModel(IReadOnlyList<HoverPopAction> Actions, int LinkCount)
{
    public Preferences Settings { get; init; } = new();
}

public sealed record ActionResult(
    bool Succeeded,
    string? FailureReason = null)
{
    public static ActionResult Success() => new(true, null);
    public static ActionResult Failure(string reason) => new(false, reason);
}
