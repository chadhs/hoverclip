using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Threading;
using HoverPop;
using HoverPop.Core;

internal static class Program
{
    private const string ClipboardOptInEnvVar = "HOVERPOP_RUN_CLIPBOARD_SMOKE_TESTS";

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("HoverPop.SmokeTests must be run on Windows.");
            return 1;
        }

        bool runClipboardTests = ShouldRunClipboardSmokeTests(args);
        int exitCode = 1;
        Exception? failure = null;

        var app = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        var safeTextBox = new TextBox
        {
            Text = "hello hoverpop"
        };
        AutomationProperties.SetAutomationId(safeTextBox, "SafeTextBox");

        var emptySelectionTextBox = new TextBox
        {
            Text = "no selection here"
        };
        AutomationProperties.SetAutomationId(emptySelectionTextBox, "EmptySelectionTextBox");

        var passwordBox = new PasswordBox
        {
            Password = "s3cr3t!"
        };
        AutomationProperties.SetAutomationId(passwordBox, "SecretPasswordBox");

        // Chromium-style layout: the TextPattern provider is a document, and focus can sit on a
        // focusable child inside it or on an unrelated control while the pointer is over the document.
        var embeddedButton = new Button { Content = "inside" };
        AutomationProperties.SetAutomationId(embeddedButton, "EmbeddedButton");
        var embeddedComposer = new TextBox { Text = "composer" };
        AutomationProperties.SetAutomationId(embeddedComposer, "EmbeddedComposer");
        var documentBox = new RichTextBox
        {
            IsDocumentEnabled = true,
            Document = new FlowDocument(new Paragraph(new Run("alpha document beta")))
            {
                Blocks = { new BlockUIContainer(embeddedButton), new BlockUIContainer(embeddedComposer) }
            }
        };
        AutomationProperties.SetAutomationId(documentBox, "DocumentBox");
        var outsideButton = new Button { Content = "outside" };
        AutomationProperties.SetAutomationId(outsideButton, "OutsideButton");

        var panel = new StackPanel();
        panel.Children.Add(safeTextBox);
        panel.Children.Add(emptySelectionTextBox);
        panel.Children.Add(passwordBox);
        panel.Children.Add(documentBox);
        panel.Children.Add(outsideButton);

        var window = new Window
        {
            Title = "HoverPop UIA Smoke Fixture",
            Width = 320,
            Height = 320,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = panel
        };

        var timeoutTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        timeoutTimer.Tick += (_, _) =>
        {
            timeoutTimer.Stop();
            failure = new TimeoutException("Timed out waiting for UI Automation smoke checks.");
            window.Close();
            app.Shutdown(1);
        };

        window.Loaded += (_, _) =>
        {
            safeTextBox.Select(6, 8);
            emptySelectionTextBox.Select(0, 0);
            passwordBox.SelectAll();
            TextPointer wordStart = FindTextPosition(documentBox.Document, "document");
            documentBox.Selection.Select(wordStart, wordStart.GetPositionAtOffset("document".Length)!);

            nint hwnd = new WindowInteropHelper(window).Handle;
            int currentPid = Environment.ProcessId;
            int simulatedOtherOwnPid = currentPid == int.MaxValue ? 1 : currentPid + 1;

            // Run UIA queries on a dedicated MTA thread while the STA thread pumps WPF messages.
            var mtaThread = new Thread(() =>
            {
                try
                {
                    RunUiaSmokeChecks(hwnd, currentPid, simulatedOtherOwnPid);
                    if (runClipboardTests)
                    {
                        RunClipboardSmokeChecks(app.Dispatcher, hwnd);
                    }
                    app.Dispatcher.Invoke(RunSettingsChecks);
                    exitCode = 0;
                }
                catch (Exception ex)
                {
                    failure = ex;
                    exitCode = 1;
                }
                finally
                {
                    _ = app.Dispatcher.BeginInvoke(() =>
                    {
                        timeoutTimer.Stop();
                        window.Close();
                        app.Shutdown(exitCode);
                    });
                }
            })
            {
                IsBackground = true
            };
            mtaThread.SetApartmentState(ApartmentState.MTA);
            mtaThread.Start();
        };

        timeoutTimer.Start();
        window.Show();
        app.Run();

        if (failure is not null)
        {
            Console.Error.WriteLine($"FAIL  Windows smoke test: {failure}");
            return 1;
        }

        Console.WriteLine("PASS  Windows UIA smoke test: safe TextBox, PasswordBox fail-closed, empty selection, own-window guard, and document selection found from a child, a composer, or the pointer.");
        if (runClipboardTests)
        {
            Console.WriteLine("PASS  Windows clipboard smoke test: hidden popup owner HWND Unicode write and busy-clipboard sentinel preservation.");
        }
        else
        {
            Console.WriteLine($"SKIP  Windows clipboard smoke test (opt in via --clipboard or {ClipboardOptInEnvVar}=1 to avoid overwriting your clipboard).");
        }

        return exitCode;
    }

    private static bool ShouldRunClipboardSmokeTests(string[] args)
    {
        if (args.Any(arg => string.Equals(arg, "--clipboard", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        string? envValue = Environment.GetEnvironmentVariable(ClipboardOptInEnvVar);
        return string.Equals(envValue, "1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(envValue, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static void RunSettingsChecks()
    {
        var settings = new Preferences();
        var window = new SettingsWindow(settings, next => settings = next);
        var popup = new ToolbarPopupWindow();
        try
        {
            window.Show();
            window.Engine.SelectedItem = SearchEngine.Bing;
            window.Appearance.SelectedItem = ToolbarAppearance.Light;
            var row = (DockPanel)window.Rows.Children[3];
            ((Button)row.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (settings.Order[2] != HoverPopAction.Copy || settings.Engine != SearchEngine.Bing)
            {
                throw new InvalidOperationException("Settings did not apply immediately.");
            }

            var snapshot = new SelectionSnapshot(1, 2, [3], "hello", null, default);
            popup.ShowAt(new ScreenPoint(100, 100), ToolbarActions.ForSelection(snapshot, [], settings));
            if (popup.ButtonsPanel.Children[1] != popup.CopyButton ||
                popup.SearchButton.ToolTip as string != "Search Bing" ||
                ((System.Windows.Media.SolidColorBrush)popup.Toolbar.Background).Color.R != 255)
            {
                throw new InvalidOperationException("Popup did not reflect the configured order, engine and theme.");
            }
        }
        finally
        {
            popup.Close();
            window.Close();
        }
    }

    private static void RunClipboardSmokeChecks(Dispatcher dispatcher, nint fixtureHwnd)
    {
        ToolbarPopupWindow popupWindow = dispatcher.Invoke(() => new ToolbarPopupWindow());
        try
        {
            nint ownerHwnd = popupWindow.GetClipboardOwnerHandle();
            if (ownerHwnd == 0 || !NativeMethods.IsWindow(ownerHwnd))
            {
                throw new InvalidOperationException("Hidden ToolbarPopupWindow did not provide a valid clipboard owner HWND.");
            }

            bool popupVisible = dispatcher.Invoke(() => popupWindow.IsVisible);
            if (popupVisible)
            {
                throw new InvalidOperationException("ToolbarPopupWindow must remain hidden when creating its clipboard owner handle.");
            }

            var writer = new StaClipboardWriter(
                dispatcher,
                popupWindow.GetClipboardOwnerHandle,
                () => fixtureHwnd);

            // 1. Unicode plain-text write succeeds via single-attempt Win32 CF_UNICODETEXT.
            const string unicodeSample = "café — 日本語 🚀\r\nHoverPop";
            ActionResult unicodeResult = writer
                .WritePlainTextAsync(unicodeSample, fixtureHwnd, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            if (!unicodeResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Expected Unicode clipboard write to succeed, got failure: '{unicodeResult.FailureReason}'.");
            }

            string actualUnicode = dispatcher.Invoke(() => Clipboard.GetText(TextDataFormat.UnicodeText));
            if (!string.Equals(unicodeSample, actualUnicode, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Clipboard Unicode text mismatch. Expected '{unicodeSample}', got '{actualUnicode}'.");
            }

            // 2. When another thread holds the clipboard open, write fails cleanly without retrying
            // and leaves the existing sentinel untouched.
            const string sentinel = "HOVERPOP-CLIPBOARD-SENTINEL-9d12a3a";
            ActionResult sentinelResult = writer
                .WritePlainTextAsync(sentinel, fixtureHwnd, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            if (!sentinelResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to seed clipboard sentinel: '{sentinelResult.FailureReason}'.");
            }

            using var clipboardHeld = new ManualResetEventSlim(false);
            using var releaseClipboard = new ManualResetEventSlim(false);
            Exception? holderFailure = null;

            var holderThread = new Thread(() =>
            {
                bool opened = false;
                try
                {
                    var parameters = new HwndSourceParameters("HoverPopClipboardHolder")
                    {
                        Width = 1,
                        Height = 1,
                        WindowStyle = 0
                    };

                    using var holderSource = new HwndSource(parameters);
                    nint holderHwnd = holderSource.Handle;
                    if (holderHwnd == 0)
                    {
                        throw new InvalidOperationException("Failed to create clipboard holder window.");
                    }

                    if (!NativeMethods.OpenClipboard(holderHwnd))
                    {
                        throw new InvalidOperationException("Holder thread could not open clipboard.");
                    }

                    opened = true;
                    clipboardHeld.Set();
                    releaseClipboard.Wait(TimeSpan.FromSeconds(10));
                }
                catch (Exception ex)
                {
                    holderFailure = ex;
                    clipboardHeld.Set();
                }
                finally
                {
                    if (opened)
                    {
                        _ = NativeMethods.CloseClipboard();
                    }
                }
            })
            {
                IsBackground = true
            };
            holderThread.SetApartmentState(ApartmentState.STA);
            holderThread.Start();

            try
            {
                if (!clipboardHeld.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("Timed out waiting for holder thread to acquire clipboard.");
                }

                if (holderFailure is not null)
                {
                    throw new InvalidOperationException("Clipboard holder thread failed.", holderFailure);
                }

                ActionResult busyResult = writer
                    .WritePlainTextAsync("SHOULD-NOT-OVERWRITE", fixtureHwnd, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
                if (busyResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Expected clipboard write to fail when clipboard is held by another thread.");
                }
            }
            finally
            {
                releaseClipboard.Set();
                if (!holderThread.Join(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("Timed out waiting for clipboard holder thread to exit.");
                }
            }

            if (holderFailure is not null)
            {
                throw new InvalidOperationException("Clipboard holder thread failed.", holderFailure);
            }

            string afterBusy = dispatcher.Invoke(() => Clipboard.GetText(TextDataFormat.UnicodeText));
            if (!string.Equals(sentinel, afterBusy, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Expected sentinel '{sentinel}' to remain unchanged after busy write, got '{afterBusy}'.");
            }
        }
        finally
        {
            dispatcher.Invoke(() => popupWindow.Close());
        }
    }

    private static void RunUiaSmokeChecks(nint windowHandle, int fixturePid, int simulatedOwnPid)
    {
        if (windowHandle == 0)
        {
            throw new InvalidOperationException("Fixture window handle was zero.");
        }

        AutomationElement root = AutomationElement.FromHandle(windowHandle)
            ?? throw new InvalidOperationException("AutomationElement.FromHandle returned null.");

        AutomationElement safeElement = FindByAutomationIdWithRetry(root, "SafeTextBox");
        AutomationElement emptyElement = FindByAutomationIdWithRetry(root, "EmptySelectionTextBox");
        AutomationElement passwordElement = FindByAutomationIdWithRetry(root, "SecretPasswordBox");

        var anchor = new ScreenPoint(100, 100);

        // 1. Safe TextBox with selection.
        bool? safeIsPassword = UiaSelectionReader.TryGetIsPassword(safeElement);
        if (safeIsPassword != false)
        {
            throw new InvalidOperationException($"Expected SafeTextBox IsPassword=false, got '{safeIsPassword?.ToString() ?? "null"}'.");
        }

        SelectionReadResult safeResult = UiaSelectionReader.ReadSelectionFromElement(
            safeElement,
            windowHandle,
            fixturePid,
            simulatedOwnPid,
            anchor);
        if (!safeResult.IsValid || safeResult.Snapshot?.Text != "hoverpop")
        {
            throw new InvalidOperationException(
                $"Expected valid selection 'hoverpop' from SafeTextBox, got Status={safeResult.Status}, Text='{safeResult.Snapshot?.Text}'.");
        }

        // 2. PasswordBox must fail closed.
        bool? passwordIsPassword = UiaSelectionReader.TryGetIsPassword(passwordElement);
        if (passwordIsPassword != true)
        {
            throw new InvalidOperationException($"Expected SecretPasswordBox IsPassword=true, got '{passwordIsPassword?.ToString() ?? "null"}'.");
        }

        SelectionReadResult passwordResult = UiaSelectionReader.ReadSelectionFromElement(
            passwordElement,
            windowHandle,
            fixturePid,
            simulatedOwnPid,
            anchor);
        if (passwordResult.Status != SelectionReadStatus.PasswordField || passwordResult.Snapshot is not null)
        {
            throw new InvalidOperationException(
                $"Expected PasswordField fail-closed result for SecretPasswordBox, got Status={passwordResult.Status}.");
        }

        // 3. Unselected TextBox must fail with NoSelection (or BlankSelection).
        SelectionReadResult emptyResult = UiaSelectionReader.ReadSelectionFromElement(
            emptyElement,
            windowHandle,
            fixturePid,
            simulatedOwnPid,
            anchor);
        if (emptyResult.IsValid || (emptyResult.Status != SelectionReadStatus.NoSelection && emptyResult.Status != SelectionReadStatus.BlankSelection))
        {
            throw new InvalidOperationException(
                $"Expected NoSelection/BlankSelection for EmptySelectionTextBox, got Status={emptyResult.Status}.");
        }

        // 4. Own-window guard must reject elements belonging to HoverPop's own PID.
        SelectionReadResult ownResult = UiaSelectionReader.ReadSelectionFromElement(
            safeElement,
            windowHandle,
            fixturePid,
            fixturePid,
            anchor);
        if (ownResult.Status != SelectionReadStatus.OwnWindow)
        {
            throw new InvalidOperationException(
                $"Expected OwnWindow when ownProcessId matches fixture PID, got Status={ownResult.Status}.");
        }

        RunDocumentSearchSmokeChecks(root, simulatedOwnPid);
    }

    private static void RunDocumentSearchSmokeChecks(AutomationElement root, int simulatedOwnPid)
    {
        AutomationElement documentElement = FindByAutomationIdWithRetry(root, "DocumentBox");
        AutomationElement embeddedButton = FindByAutomationIdWithRetry(root, "EmbeddedButton");
        AutomationElement outsideButton = FindByAutomationIdWithRetry(root, "OutsideButton");
        int[] documentRuntimeId = documentElement.GetRuntimeId();

        var excluded = UiaSelectionReader.Probe(embeddedButton, null, simulatedOwnPid,
            CancellationToken.None, pid => pid != Environment.ProcessId);
        if (excluded.Status != SelectionReadStatus.Excluded || excluded.Text != null)
        {
            throw new InvalidOperationException("An excluded provider must be skipped even inside an allowed host.");
        }

        // 5. Focus on a child without TextPattern: the reader walks up to the document.
        UiaSelectionReader.SelectionProbe fromChild = UiaSelectionReader.Probe(
            embeddedButton, null, simulatedOwnPid, CancellationToken.None);
        if (fromChild.Status != SelectionReadStatus.Valid || fromChild.Text != "document" ||
            !fromChild.KeyboardTarget ||
            !SelectionValidation.RuntimeIdsMatch(documentRuntimeId, fromChild.RuntimeId))
        {
            throw new InvalidOperationException(
                $"Expected the document selection from its child, got Status={fromChild.Status}, Text='{fromChild.Text}'.");
        }

        // 6. Focus elsewhere, pointer over the document: the reader falls back to the pointer element.
        UiaSelectionReader.SelectionProbe fromPointer = UiaSelectionReader.Probe(
            outsideButton, documentElement, simulatedOwnPid, CancellationToken.None);
        if (fromPointer.Status != SelectionReadStatus.Valid || fromPointer.Text != "document" ||
            fromPointer.KeyboardTarget ||
            !SelectionValidation.RuntimeIdsMatch(documentRuntimeId, fromPointer.RuntimeId))
        {
            throw new InvalidOperationException(
                $"Expected the document selection from the pointer element, got Status={fromPointer.Status}, Text='{fromPointer.Text}'.");
        }

        // 7. Focus in a text field inside the document (a chat composer): the document selection is
        //    still found, but Ctrl+X and Ctrl+V would reach the composer, so it isn't the shortcut target.
        AutomationElement embeddedComposer = FindByAutomationIdWithRetry(root, "EmbeddedComposer");
        UiaSelectionReader.SelectionProbe fromComposer = UiaSelectionReader.Probe(
            embeddedComposer, null, simulatedOwnPid, CancellationToken.None);
        if (fromComposer.Status != SelectionReadStatus.Valid || fromComposer.Text != "document" ||
            fromComposer.KeyboardTarget)
        {
            throw new InvalidOperationException(
                $"Expected the document selection without shortcut targeting from the composer, got Status={fromComposer.Status}, Text='{fromComposer.Text}', KeyboardTarget={fromComposer.KeyboardTarget}.");
        }

        // 8. A focused password box still fails closed even when the pointer is over a selection.
        AutomationElement passwordElement = FindByAutomationIdWithRetry(root, "SecretPasswordBox");
        UiaSelectionReader.SelectionProbe fromPassword = UiaSelectionReader.Probe(
            passwordElement, documentElement, simulatedOwnPid, CancellationToken.None);
        if (fromPassword.Status != SelectionReadStatus.PasswordField)
        {
            throw new InvalidOperationException(
                $"Expected PasswordField when a password box has focus, got Status={fromPassword.Status}.");
        }
    }

    private static TextPointer FindTextPosition(FlowDocument document, string word)
    {
        for (TextPointer? pointer = document.ContentStart; pointer is not null; pointer = pointer.GetNextContextPosition(LogicalDirection.Forward))
        {
            if (pointer.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
            {
                string run = pointer.GetTextInRun(LogicalDirection.Forward);
                int index = run.IndexOf(word, StringComparison.Ordinal);
                if (index >= 0)
                {
                    return pointer.GetPositionAtOffset(index)!;
                }
            }
        }

        throw new InvalidOperationException($"Could not find '{word}' in the fixture document.");
    }

    private static AutomationElement FindByAutomationIdWithRetry(AutomationElement root, string automationId)
    {
        var condition = new PropertyCondition(AutomationElement.AutomationIdProperty, automationId);
        DateTime deadline = DateTime.UtcNow.AddSeconds(3);

        while (DateTime.UtcNow < deadline)
        {
            AutomationElement? found = root.FindFirst(TreeScope.Descendants, condition);
            if (found is not null)
            {
                return found;
            }

            Thread.Sleep(50);
        }

        throw new InvalidOperationException($"Could not locate UIA element with AutomationId '{automationId}'.");
    }
}
