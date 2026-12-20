using System.Windows.Automation;
using System.Windows.Automation.Text;
using HoverPop.Core;

namespace HoverPop;

internal sealed class UiaSelectionReader : ISelectionReader
{
    public volatile Preferences Settings = new();

    private bool AllowsProcess(int pid)
    {
        Preferences settings = Settings;
        if (settings.ExcludedApps.Length == 0)
        {
            return settings.Allows(null);
        }

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return settings.Allows(process.ProcessName + ".exe");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private readonly int _ownProcessId = Environment.ProcessId;

    public Task<SelectionReadResult> ReadSelectionAsync(
        ScreenPoint anchorPoint,
        nint expectedSourceWindowHandle,
        CancellationToken cancellationToken) =>
        RunOnMtaAsync(() => ReadSelectionCore(anchorPoint, expectedSourceWindowHandle, cancellationToken), cancellationToken);

    public Task<RevalidationResult> RevalidateAsync(SelectionSnapshot snapshot, CancellationToken cancellationToken) =>
        RunOnMtaAsync(() => RevalidateCore(snapshot, cancellationToken), cancellationToken);

    private static Task<T> RunOnMtaAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        // ThreadPool threads in .NET are MTA by default; verify and fall back to an explicit MTA thread if needed.
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA)
            {
                return work();
            }

            T? result = default;
            Exception? error = null;
            var mtaThread = new Thread(() =>
            {
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            })
            {
                IsBackground = true
            };
            mtaThread.SetApartmentState(ApartmentState.MTA);
            mtaThread.Start();
            mtaThread.Join();

            if (error is not null)
            {
                throw error;
            }

            return result!;
        }, cancellationToken);
    }

    private SelectionReadResult ReadSelectionCore(
        ScreenPoint anchorPoint,
        nint expectedSourceWindowHandle,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (expectedSourceWindowHandle == 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        nint foregroundHwnd = NativeMethods.GetForegroundWindow();
        if (foregroundHwnd == 0 || foregroundHwnd != expectedSourceWindowHandle)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        _ = NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out uint foregroundPid);
        if (foregroundPid == 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        if (!AllowsProcess((int)foregroundPid))
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Excluded);
        }

        if ((int)foregroundPid == _ownProcessId)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.OwnWindow);
        }

        AutomationElement? focused;
        try
        {
            focused = AutomationElement.FocusedElement;
        }
        catch
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        if (focused is null)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            SelectionReadResult result = ReadSelectionFromFocus(
                focused,
                TryGetElementFromPoint(anchorPoint, foregroundHwnd),
                foregroundHwnd,
                (int)foregroundPid,
                _ownProcessId,
                anchorPoint,
                cancellationToken,
                AllowsProcess);

            if (!result.IsValid)
            {
                return result;
            }

            if (NativeMethods.GetForegroundWindow() != expectedSourceWindowHandle)
            {
                return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
            }

            return SelectionReadResult.Success(result.Snapshot! with
            {
                IsTerminal = SelectionValidation.IsTerminalWindowClass(NativeMethods.GetWindowClassName(foregroundHwnd))
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Fail closed on any UI Automation error.
            return SelectionReadResult.Failed(SelectionReadStatus.Unsupported);
        }
    }

    internal static SelectionReadResult ReadSelectionFromElement(
        AutomationElement element,
        nint sourceWindowHandle,
        int sourceProcessId,
        int ownProcessId,
        ScreenPoint anchorPoint) =>
        ReadSelectionFromFocus(element, null, sourceWindowHandle, sourceProcessId, ownProcessId, anchorPoint, CancellationToken.None);

    internal static SelectionReadResult ReadSelectionFromFocus(
        AutomationElement focused,
        AutomationElement? pointElement,
        nint sourceWindowHandle,
        int sourceProcessId,
        int ownProcessId,
        ScreenPoint anchorPoint,
        CancellationToken cancellationToken,
        Func<int, bool>? allowsProcess = null)
    {
        SelectionProbe probe = Probe(focused, pointElement, ownProcessId, cancellationToken, allowsProcess);
        if (probe.Status != SelectionReadStatus.Valid)
        {
            return SelectionReadResult.Failed(probe.Status);
        }

        SelectionReadResult result = SelectionValidation.EvaluateSingleSelection(
            sourceWindowHandle,
            sourceProcessId,
            ownProcessId,
            probe.IsPassword,
            probe.RangeCount,
            probe.Text,
            probe.RuntimeId,
            probe.Range is null ? null : TryCloneRange(probe.Range),
            anchorPoint);

        return result.IsValid
            ? SelectionReadResult.Success(result.Snapshot! with { SelectionOutsideFocus = !probe.KeyboardTarget })
            : result;
    }

    // The result of searching for the element that holds the selection.
    internal sealed record SelectionProbe(
        SelectionReadStatus Status,
        bool? IsPassword = null,
        int[]? RuntimeId = null,
        int RangeCount = 0,
        string? Text = null,
        TextPatternRange? Range = null,
        // True when the selection is in the nearest text provider that contains keyboard focus, so
        // Ctrl+X and Ctrl+V act on it. False when focus sits in another text control (a chat composer
        // inside the same page) or the selection was found only under the pointer.
        bool KeyboardTarget = true);

    // Most native controls expose TextPattern on the focused element itself. Chromium (Edge, Chrome,
    // WebView2 and Electron apps such as T3 Code) exposes it on the page document or the editable
    // field instead, and focus often sits on a focusable container or link inside the page. Search the
    // focused element and its ancestors, then the element under the pointer and its ancestors, for the
    // first TextPattern provider that reports a single non-blank selection.
    internal static SelectionProbe Probe(
        AutomationElement focused,
        AutomationElement? pointElement,
        int ownProcessId,
        CancellationToken cancellationToken,
        Func<int, bool>? allowsProcess = null)
    {
        int focusedPid = focused.Current.ProcessId;
        if (focusedPid == ownProcessId)
        {
            return new SelectionProbe(SelectionReadStatus.OwnWindow);
        }

        // Hosted controls may belong to a different executable than the foreground window.
        if (allowsProcess?.Invoke(focusedPid) == false)
        {
            return new SelectionProbe(SelectionReadStatus.Excluded);
        }

        bool? focusedIsPassword = GetEffectivePasswordState(focused);
        if (focusedIsPassword != false)
        {
            return new SelectionProbe(SelectionReadStatus.PasswordField, focusedIsPassword);
        }

        SelectionReadStatus fallback = SelectionReadStatus.Unsupported;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        bool passedFocusedTextProvider = false;

        foreach ((AutomationElement candidate, bool onFocusChain) in Candidates(focused, pointElement, focusedPid))
        {
            cancellationToken.ThrowIfCancellationRequested();

            int[]? runtimeId = TryGetRuntimeId(candidate);
            if (runtimeId is null || runtimeId.Length == 0)
            {
                // An unreadable element on the focus chain may be the focused text control, so
                // stop treating anything above it as the shortcut target.
                passedFocusedTextProvider |= onFocusChain;
                continue;
            }

            if (!visited.Add(string.Join('.', runtimeId)))
            {
                continue;
            }

            TextPattern? textPattern = TryGetTextPattern(candidate, out bool queryFailed);
            if (textPattern is null)
            {
                passedFocusedTextProvider |= onFocusChain && queryFailed;
                continue;
            }

            bool receivesShortcuts = onFocusChain && !passedFocusedTextProvider;
            passedFocusedTextProvider |= onFocusChain;

            bool? isPassword = SelectionValidation.CombinePasswordStates(
                focusedIsPassword,
                GetEffectivePasswordState(candidate));
            if (isPassword != false)
            {
                return new SelectionProbe(SelectionReadStatus.PasswordField, isPassword, runtimeId);
            }

            TextPatternRange[]? ranges;
            string? text = null;
            try
            {
                ranges = textPattern.GetSelection();
                if (ranges?.Length == 1)
                {
                    text = ranges[0].GetText(-1);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A stale or misbehaving element shouldn't stop the search; revalidation still
                // requires the same element, text and range before any action runs.
                continue;
            }

            int rangeCount = ranges?.Length ?? 0;
            if (rangeCount > 1)
            {
                return new SelectionProbe(SelectionReadStatus.MultipleRanges, isPassword, runtimeId, rangeCount);
            }

            if (rangeCount == 0)
            {
                fallback = Prefer(fallback, SelectionReadStatus.NoSelection);
                continue;
            }

            if (!SelectionValidation.IsUsableText(text))
            {
                fallback = Prefer(fallback, SelectionReadStatus.BlankSelection);
                continue;
            }

            return new SelectionProbe(SelectionReadStatus.Valid, isPassword, runtimeId, 1, text, ranges![0], receivesShortcuts);
        }

        return new SelectionProbe(fallback, focusedIsPassword);
    }

    private static SelectionReadStatus Prefer(SelectionReadStatus current, SelectionReadStatus candidate) =>
        current == SelectionReadStatus.Unsupported ? candidate : current;

    private static TextPattern? TryGetTextPattern(AutomationElement element, out bool queryFailed)
    {
        queryFailed = false;
        try
        {
            return element.TryGetCurrentPattern(TextPattern.Pattern, out object? pattern)
                ? pattern as TextPattern
                : null;
        }
        catch
        {
            queryFailed = true;
            return null;
        }
    }

    // Web pages nest deeply; the walk also stops at the process boundary.
    private const int MaxAncestorDepth = 40;

    // The flag says whether the element is on the focused element's chain.
    private static IEnumerable<(AutomationElement Element, bool OnFocusChain)> Candidates(
        AutomationElement focused,
        AutomationElement? pointElement,
        int processId)
    {
        foreach (AutomationElement element in SelfAndAncestors(focused, processId))
        {
            yield return (element, true);
        }

        if (pointElement is not null && TryGetProcessId(pointElement) == processId)
        {
            foreach (AutomationElement element in SelfAndAncestors(pointElement, processId))
            {
                yield return (element, false);
            }
        }
    }

    // Stay inside the source process so the search never reaches the desktop or another app.
    private static IEnumerable<AutomationElement> SelfAndAncestors(AutomationElement start, int processId)
    {
        AutomationElement? current = start;
        for (int depth = 0; current is not null && depth <= MaxAncestorDepth; depth++)
        {
            yield return current;

            AutomationElement? parent;
            try
            {
                parent = TreeWalker.ControlViewWalker.GetParent(current);
            }
            catch
            {
                yield break;
            }

            if (parent is null || TryGetProcessId(parent) != processId)
            {
                yield break;
            }

            current = parent;
        }
    }

    // Only consult the pointer when it is over the source window itself, not another window of the
    // same app (Explorer, Edge and Outlook run several top-level windows in one process).
    private static AutomationElement? TryGetElementFromPoint(ScreenPoint point, nint sourceWindowHandle)
    {
        try
        {
            return NativeMethods.GetRootWindowAtPoint(point) == sourceWindowHandle
                ? AutomationElement.FromPoint(new System.Windows.Point(point.X, point.Y))
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static int TryGetProcessId(AutomationElement element)
    {
        try
        {
            return element.Current.ProcessId;
        }
        catch
        {
            return 0;
        }
    }

    private RevalidationResult RevalidateCore(SelectionSnapshot snapshot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        nint foregroundHwnd = NativeMethods.GetForegroundWindow();
        _ = NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out uint foregroundPid);

        if (foregroundHwnd == 0 || foregroundHwnd != snapshot.SourceWindowHandle || (int)foregroundPid != snapshot.SourceProcessId ||
            !AllowsProcess((int)foregroundPid))
        {
            return RevalidationResult.Invalid("Source window is no longer focused.");
        }

        AutomationElement? focused;
        try
        {
            focused = AutomationElement.FocusedElement;
        }
        catch
        {
            return RevalidationResult.Invalid("Focused element is unavailable.");
        }

        if (focused is null)
        {
            return RevalidationResult.Invalid("No focused element.");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            SelectionProbe probe = Probe(
                focused,
                TryGetElementFromPoint(snapshot.AnchorPoint, foregroundHwnd),
                _ownProcessId,
                cancellationToken,
                AllowsProcess);

            if (probe.Status == SelectionReadStatus.Excluded)
            {
                return RevalidationResult.Invalid("The focused app is excluded.");
            }

            if (probe.Status == SelectionReadStatus.Valid && !probe.KeyboardTarget && !snapshot.SelectionOutsideFocus)
            {
                return RevalidationResult.Invalid("Keyboard focus moved away from the selection.");
            }

            if (probe.Status == SelectionReadStatus.OwnWindow)
            {
                return RevalidationResult.Invalid("Focused element belongs to HoverPop.");
            }

            if (probe.Status == SelectionReadStatus.Unsupported)
            {
                return RevalidationResult.Invalid("TextPattern is no longer supported.");
            }

            RangeMatchState rangeMatch = probe.Range is null
                ? RangeMatchState.Unavailable
                : CompareRanges(probe.Range, snapshot.NativeRangeToken as TextPatternRange);

            return SelectionValidation.Revalidate(
                snapshot,
                NativeMethods.GetForegroundWindow(),
                (int)foregroundPid,
                probe.Status == SelectionReadStatus.PasswordField ? probe.IsPassword ?? true : probe.IsPassword,
                probe.RuntimeId,
                probe.Status == SelectionReadStatus.Valid ? 1 : probe.RangeCount,
                probe.Text,
                rangeMatch);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return RevalidationResult.Invalid("Unable to revalidate selection.");
        }
    }

    internal static bool? TryGetIsPassword(AutomationElement element)
    {
        try
        {
            object? value = element.GetCurrentPropertyValue(
                AutomationElement.IsPasswordProperty,
                ignoreDefaultValue: true);

            return value is bool isPassword ? isPassword : null;
        }
        catch
        {
            // Fail closed if password state cannot be determined.
            return null;
        }
    }

    internal static bool? GetEffectivePasswordState(AutomationElement element) =>
        SelectionValidation.EffectivePasswordState(TryGetIsPassword(element), MayBePasswordControl(element));

    private static bool MayBePasswordControl(AutomationElement element)
    {
        try
        {
            ControlType controlType = element.Current.ControlType;
            return controlType == ControlType.Edit || controlType == ControlType.Custom;
        }
        catch
        {
            return true;
        }
    }

    private static int[]? TryGetRuntimeId(AutomationElement element)
    {
        try
        {
            return element.GetRuntimeId();
        }
        catch
        {
            return null;
        }
    }

    private static TextPatternRange? TryCloneRange(TextPatternRange range)
    {
        try
        {
            return range.Clone();
        }
        catch
        {
            return null;
        }
    }

    private static RangeMatchState CompareRanges(TextPatternRange liveRange, TextPatternRange? capturedRange)
    {
        if (capturedRange is null)
        {
            return RangeMatchState.Unavailable;
        }

        try
        {
            return liveRange.Compare(capturedRange)
                ? RangeMatchState.Matched
                : RangeMatchState.Mismatch;
        }
        catch
        {
            // Some providers do not support comparing ranges across refreshes.
            return RangeMatchState.Unavailable;
        }
    }
}
