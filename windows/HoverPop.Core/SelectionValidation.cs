namespace HoverPop.Core;

public static class SelectionValidation
{
    public static bool IsUsableText(string? text) =>
        !string.IsNullOrWhiteSpace(text);

    public static bool RuntimeIdsMatch(int[]? expected, int[]? actual)
    {
        if (expected is null || expected.Length == 0 || actual is null || actual.Length == 0)
        {
            return false;
        }

        if (expected.Length != actual.Length)
        {
            return false;
        }

        for (int i = 0; i < expected.Length; i++)
        {
            if (expected[i] != actual[i])
            {
                return false;
            }
        }

        return true;
    }

    public static SelectionReadResult EvaluateSingleSelection(
        nint sourceWindowHandle,
        int sourceProcessId,
        int ownProcessId,
        bool? isPassword,
        int rangeCount,
        string? text,
        int[]? elementRuntimeId,
        object? nativeRangeToken,
        ScreenPoint anchorPoint)
    {
        if (sourceWindowHandle == 0 || sourceProcessId == 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        if (sourceProcessId == ownProcessId)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.OwnWindow);
        }

        // Fail closed if password state is true or unknown (null / NotSupported).
        if (isPassword != false)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.PasswordField);
        }

        if (elementRuntimeId is null || elementRuntimeId.Length == 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.Unavailable);
        }

        if (rangeCount <= 0)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.NoSelection);
        }

        if (rangeCount > 1)
        {
            return SelectionReadResult.Failed(SelectionReadStatus.MultipleRanges);
        }

        if (!IsUsableText(text))
        {
            return SelectionReadResult.Failed(SelectionReadStatus.BlankSelection);
        }

        var snapshot = new SelectionSnapshot(
            sourceWindowHandle,
            sourceProcessId,
            elementRuntimeId,
            text!,
            nativeRangeToken,
            anchorPoint);

        return SelectionReadResult.Success(snapshot);
    }

    public static RevalidationResult Revalidate(
        SelectionSnapshot captured,
        nint currentForegroundWindow,
        int currentProcessId,
        bool? currentIsPassword,
        int[]? currentElementRuntimeId,
        int currentRangeCount,
        string? currentText,
        RangeMatchState rangeMatch)
    {
        if (currentForegroundWindow == 0 || currentForegroundWindow != captured.SourceWindowHandle)
        {
            return RevalidationResult.Invalid("Source window lost focus.");
        }

        if (currentProcessId != captured.SourceProcessId)
        {
            return RevalidationResult.Invalid("Source process changed.");
        }

        if (currentIsPassword != false)
        {
            return RevalidationResult.Invalid("Focused element is a password field or password state is unknown.");
        }

        if (!RuntimeIdsMatch(captured.ElementRuntimeId, currentElementRuntimeId))
        {
            return RevalidationResult.Invalid("Focused element identity is unavailable or changed.");
        }

        if (currentRangeCount != 1)
        {
            return RevalidationResult.Invalid("Selection is no longer a single range.");
        }

        if (!string.Equals(captured.Text, currentText, StringComparison.Ordinal))
        {
            return RevalidationResult.Invalid("Selected text changed.");
        }

        if (rangeMatch == RangeMatchState.Mismatch)
        {
            return RevalidationResult.Invalid("Selection range moved.");
        }

        return RevalidationResult.Valid();
    }
}
