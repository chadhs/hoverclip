using System.Windows.Automation;
using System.Windows.Automation.Text;
using HoverPop.Core;

namespace HoverPop;

internal sealed class UiaSelectionReader : ISelectionReader
{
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

            SelectionReadResult result = ReadSelectionFromElement(
                focused,
                foregroundHwnd,
                (int)foregroundPid,
                _ownProcessId,
                anchorPoint);

            if (!result.IsValid)
            {
                return result;
            }

            if (NativeMethods.GetForegroundWindow() != expectedSourceWindowHandle)
            {
                return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
            }

            return result;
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
        ScreenPoint anchorPoint)
    {
        int elementPid = element.Current.ProcessId;
        if (elementPid == ownProcessId)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.OwnWindow);
        }

        bool? isPassword = TryGetIsPassword(element);
        if (isPassword != false)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.PasswordField);
        }

        int[]? runtimeId = TryGetRuntimeId(element);
        if (runtimeId is null || runtimeId.Length == 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object? patternObj) ||
            patternObj is not TextPattern textPattern)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unsupported);
        }

        TextPatternRange[]? ranges = textPattern.GetSelection();
        int rangeCount = ranges?.Length ?? 0;
        if (rangeCount != 1)
        {
            return SelectionValidation.EvaluateSingleSelection(
                sourceWindowHandle,
                sourceProcessId,
                ownProcessId,
                isPassword: false,
                rangeCount,
                text: null,
                elementRuntimeId: runtimeId,
                nativeRangeToken: null,
                anchorPoint);
        }

        TextPatternRange selectedRange = ranges![0];
        string? selectedText = selectedRange.GetText(-1);
        TextPatternRange? clonedRange = TryCloneRange(selectedRange);

        return SelectionValidation.EvaluateSingleSelection(
            sourceWindowHandle,
            sourceProcessId,
            ownProcessId,
            isPassword: false,
            rangeCount: 1,
            selectedText,
            runtimeId,
            clonedRange,
            anchorPoint);
    }

    private RevalidationResult RevalidateCore(SelectionSnapshot snapshot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        nint foregroundHwnd = NativeMethods.GetForegroundWindow();
        _ = NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out uint foregroundPid);

        if (foregroundHwnd == 0 || foregroundHwnd != snapshot.SourceWindowHandle || (int)foregroundPid != snapshot.SourceProcessId)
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

            int elementPid = focused.Current.ProcessId;
            if (elementPid == _ownProcessId)
            {
                return RevalidationResult.Invalid("Focused element belongs to HoverPop.");
            }

            bool? isPassword = TryGetIsPassword(focused);
            int[]? runtimeId = TryGetRuntimeId(focused);

            if (isPassword != false)
            {
                return SelectionValidation.Revalidate(
                    snapshot,
                    foregroundHwnd,
                    (int)foregroundPid,
                    currentIsPassword: isPassword,
                    runtimeId,
                    currentRangeCount: 0,
                    currentText: null,
                    RangeMatchState.Unavailable);
            }

            if (!focused.TryGetCurrentPattern(TextPattern.Pattern, out object? patternObj) ||
                patternObj is not TextPattern textPattern)
            {
                return RevalidationResult.Invalid("TextPattern is no longer supported.");
            }

            TextPatternRange[]? ranges = textPattern.GetSelection();
            int rangeCount = ranges?.Length ?? 0;
            if (rangeCount != 1)
            {
                return SelectionValidation.Revalidate(
                    snapshot,
                    foregroundHwnd,
                    (int)foregroundPid,
                    currentIsPassword: false,
                    runtimeId,
                    rangeCount,
                    currentText: null,
                    RangeMatchState.Unavailable);
            }

            TextPatternRange liveRange = ranges![0];
            string? liveText = liveRange.GetText(-1);
            RangeMatchState rangeMatch = CompareRanges(liveRange, snapshot.NativeRangeToken as TextPatternRange);
            nint currentForegroundHwnd = NativeMethods.GetForegroundWindow();

            return SelectionValidation.Revalidate(
                snapshot,
                currentForegroundHwnd,
                (int)foregroundPid,
                currentIsPassword: false,
                runtimeId,
                currentRangeCount: 1,
                liveText,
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
