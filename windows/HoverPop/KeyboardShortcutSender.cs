using System.Runtime.InteropServices;
using HoverPop.Core;

namespace HoverPop;

// Cut and Paste use the source app's own Ctrl+X and Ctrl+V, like the macOS app's Command shortcuts.
internal sealed class KeyboardShortcutSender : IShortcutSender
{
    private static readonly int[] ModifierKeys =
    [
        NativeMethods.VK_SHIFT,
        NativeMethods.VK_CONTROL,
        NativeMethods.VK_MENU,
        NativeMethods.VK_LWIN,
        NativeMethods.VK_RWIN
    ];

    private readonly Func<nint> _getForegroundWindow;

    public KeyboardShortcutSender(Func<nint>? getForegroundWindow = null)
    {
        _getForegroundWindow = getForegroundWindow ?? NativeMethods.GetForegroundWindow;
    }

    public Task<ActionResult> SendAsync(
        HoverPopAction action,
        nint expectedForegroundWindow,
        CancellationToken cancellationToken)
    {
        ushort? key = action switch
        {
            HoverPopAction.Cut => NativeMethods.VK_X,
            HoverPopAction.Paste => NativeMethods.VK_V,
            _ => null
        };

        if (key is null)
        {
            return Task.FromResult(ActionResult.Failure($"{action} has no keyboard shortcut."));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // A held Shift or Alt would turn Ctrl+V into another command (Ctrl+Shift+V, for example).
        if (ModifierKeys.Any(vk => NativeMethods.GetAsyncKeyState(vk) < 0))
        {
            return Task.FromResult(ActionResult.Failure("Release modifier keys and try again."));
        }

        if (expectedForegroundWindow == 0 || _getForegroundWindow() != expectedForegroundWindow)
        {
            return Task.FromResult(ActionResult.Failure("Source window lost focus."));
        }

        NativeMethods.INPUT[] inputs =
        [
            KeyInput(NativeMethods.VK_CONTROL, keyUp: false),
            KeyInput(key.Value, keyUp: false),
            KeyInput(key.Value, keyUp: true),
            KeyInput(NativeMethods.VK_CONTROL, keyUp: true)
        ];

        // One SendInput call keeps the chord from interleaving with other input.
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
        return Task.FromResult(sent == inputs.Length
            ? ActionResult.Success()
            : ActionResult.Failure("Windows blocked the keyboard shortcut."));
    }

    private static NativeMethods.INPUT KeyInput(ushort virtualKey, bool keyUp) => new()
    {
        type = NativeMethods.INPUT_KEYBOARD,
        U = new NativeMethods.InputUnion
        {
            ki = new NativeMethods.KEYBDINPUT
            {
                wVk = virtualKey,
                wScan = (ushort)NativeMethods.MapVirtualKeyW(virtualKey, NativeMethods.MAPVK_VK_TO_VSC),
                dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0
            }
        }
    };
}
