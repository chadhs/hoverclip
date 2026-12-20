using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using HoverPop.Core;

namespace HoverPop;

internal sealed class ShellUrlLauncher : IUrlLauncher
{
    private readonly Dispatcher _dispatcher;

    public ShellUrlLauncher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public async Task<ActionResult> OpenAsync(IReadOnlyList<string> urls, CancellationToken cancellationToken)
    {
        // ShellExecute runs whatever it is given, so re-check every address before launching any.
        if (urls.Count == 0 || !urls.All(WebActions.IsWebUrl))
        {
            return ActionResult.Failure("Only HTTP and HTTPS addresses can be opened.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return await _dispatcher.InvokeAsync(() => OpenOnDispatcher(urls), DispatcherPriority.Normal, cancellationToken);
    }

    private static ActionResult OpenOnDispatcher(IReadOnlyList<string> urls)
    {
        if (WebActions.RequiresConfirmation(urls.Count))
        {
            MessageBoxResult answer = System.Windows.MessageBox.Show(
                $"Open {urls.Count} links in your browser?",
                "HoverPop",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question,
                MessageBoxResult.Cancel,
                System.Windows.MessageBoxOptions.DefaultDesktopOnly);

            if (answer != MessageBoxResult.OK)
            {
                return ActionResult.Failure("Opening links was cancelled.");
            }
        }

        // HoverPop just received the click, so let the browser take the foreground.
        _ = NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);

        foreach (string url in urls)
        {
            using Process? _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        return ActionResult.Success();
    }
}
