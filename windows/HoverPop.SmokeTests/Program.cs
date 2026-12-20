using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using HoverPop;
using HoverPop.Core;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("HoverPop.SmokeTests must be run on Windows.");
            return 1;
        }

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

        var panel = new StackPanel();
        panel.Children.Add(safeTextBox);
        panel.Children.Add(emptySelectionTextBox);
        panel.Children.Add(passwordBox);

        var window = new Window
        {
            Title = "HoverPop UIA Smoke Fixture",
            Width = 320,
            Height = 160,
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

            nint hwnd = new WindowInteropHelper(window).Handle;
            int currentPid = Environment.ProcessId;
            int simulatedOtherOwnPid = currentPid == int.MaxValue ? 1 : currentPid + 1;

            // Run UIA queries on a dedicated MTA thread while the STA thread pumps WPF messages.
            var mtaThread = new Thread(() =>
            {
                try
                {
                    RunUiaSmokeChecks(hwnd, currentPid, simulatedOtherOwnPid);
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
            Console.Error.WriteLine($"FAIL  Windows UIA smoke test: {failure}");
            return 1;
        }

        Console.WriteLine("PASS  Windows UIA smoke test: safe TextBox, PasswordBox fail-closed, empty selection, and own-window guard.");
        return exitCode;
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
