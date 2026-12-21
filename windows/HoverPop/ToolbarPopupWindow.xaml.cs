using System.Windows;
using System.Windows.Interop;
using HoverPop.Core;

namespace HoverPop;

public partial class ToolbarPopupWindow : Window, IPopupView
{
    private const double FallbackWidthDip = 240;
    private const double FallbackHeightDip = 44;

    private sealed class BoundsSnapshot(ScreenRect bounds)
    {
        public ScreenRect Bounds { get; } = bounds;
    }

    private HwndSource? _hwndSource;
    private bool _hasShownOnce;
    private bool _isClosed;
    private long _visibilityVersion;
    private BoundsSnapshot? _cachedButtonBounds;

    public ToolbarPopupWindow()
    {
        InitializeComponent();
        Toolbar.SizeChanged += (_, _) =>
        {
            if (Visibility == Visibility.Visible)
            {
                RefreshCachedButtonBounds();
            }
        };
    }

    public event Action<HoverPopAction>? ActionRequested;
    internal event Action? Dismissed;

    bool IPopupView.IsVisible => CheckVisible();

    // Lock-free cached physical screen bounds of the visible toolbar only (excluding transparent window margin).
    public ScreenRect? BoundsPhysical => Volatile.Read(ref _cachedButtonBounds)?.Bounds;

    internal nint GetClipboardOwnerHandle()
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(GetClipboardOwnerHandle);
        }

        if (_isClosed)
        {
            return 0;
        }

        var helper = new WindowInteropHelper(this);
        nint hwnd = helper.Handle;
        if (hwnd == 0)
        {
            hwnd = helper.EnsureHandle();
        }

        return hwnd;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0)
        {
            nint exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            nint updatedStyle = new(exStyle.ToInt64() | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, updatedStyle);

            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        ClearCachedButtonBounds();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new nint(NativeMethods.MA_NOACTIVATE);
        }

        return 0;
    }

    public void ShowAt(ScreenPoint anchorPoint, ToolbarModel toolbar)
    {
        if (!Dispatcher.CheckAccess())
        {
            long version = Interlocked.Read(ref _visibilityVersion);
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (Interlocked.Read(ref _visibilityVersion) == version)
                {
                    ShowAt(anchorPoint, toolbar);
                }
            });
            return;
        }

        ApplyToolbar(toolbar);
        MonitorWorkArea monitor = NativeMethods.GetMonitorWorkAreaForPoint(anchorPoint);

        if (!_hasShownOnce)
        {
            Show();
            UpdateLayout();
            _hasShownOnce = true;
        }
        else
        {
            Visibility = Visibility.Visible;
            // Measure again because the set of visible buttons may have changed.
            UpdateLayout();
        }

        double widthDip = ActualWidth > 1 ? ActualWidth : FallbackWidthDip;
        double heightDip = ActualHeight > 1 ? ActualHeight : FallbackHeightDip;

        var popupSizePhysical = new PhysicalSize(
            PopupPlacement.ScaleDipToPhysical(widthDip, monitor.DpiScale),
            PopupPlacement.ScaleDipToPhysical(heightDip, monitor.DpiScale));

        ScreenPoint targetPos = PopupPlacement.CalculatePhysicalPosition(
            anchorPoint,
            popupSizePhysical,
            monitor);

        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0)
        {
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                targetPos.X,
                targetPos.Y,
                0,
                0,
                NativeMethods.SWP_NOSIZE |
                NativeMethods.SWP_NOACTIVATE |
                NativeMethods.SWP_SHOWWINDOW |
                NativeMethods.SWP_NOOWNERZORDER);
        }

        RefreshCachedButtonBounds();
    }

    public new void Hide()
    {
        Interlocked.Increment(ref _visibilityVersion);
        ClearCachedButtonBounds();

        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(Hide);
            return;
        }

        Dismissed?.Invoke();
        if (Visibility == Visibility.Visible)
        {
            Visibility = Visibility.Hidden;
        }
    }

    private void ApplyToolbar(ToolbarModel toolbar)
    {
        bool light = toolbar.Settings.Appearance switch
        {
            ToolbarAppearance.Light => true,
            ToolbarAppearance.Automatic => WindowsPreferences.UsesLightTheme(),
            _ => false
        };
        Resources["InkBrush"] = Brush(light ? "#1E2026" : "#F5F7FA");
        Resources["HoverBrush"] = Brush(light ? "#16000000" : "#1FFFFFFF");
        Resources["PressBrush"] = Brush(light ? "#30000000" : "#3AFFFFFF");
        Toolbar.Background = Brush(light ? "#F5FFFFFF" : "#E81E2026");
        Toolbar.BorderBrush = Brush(light ? "#40000000" : "#40FFFFFF");

        var buttons = Buttons().ToDictionary(pair => pair.Item1, pair => pair.Item2);
        ButtonsPanel.Children.Clear();
        foreach (HoverPopAction action in toolbar.Actions)
        {
            var button = buttons[action];
            string label = ToolbarActions.Label(action, toolbar.LinkCount, toolbar.Settings.Engine);
            button.ToolTip = label;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            ButtonsPanel.Children.Add(button);
        }
    }

    private static System.Windows.Media.SolidColorBrush Brush(string color) =>
        new((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(color));

    private IEnumerable<(HoverPopAction, System.Windows.Controls.Button)> Buttons()
    {
        yield return (HoverPopAction.OpenLink, OpenLinkButton);
        yield return (HoverPopAction.Search, SearchButton);
        yield return (HoverPopAction.Cut, CutButton);
        yield return (HoverPopAction.Copy, CopyButton);
        yield return (HoverPopAction.Paste, PasteButton);
    }

    private void RefreshCachedButtonBounds()
    {
        if (Visibility != Visibility.Visible || Toolbar.ActualWidth <= 0 || Toolbar.ActualHeight <= 0)
        {
            ClearCachedButtonBounds();
            return;
        }

        try
        {
            System.Windows.Point topLeft = Toolbar.PointToScreen(new System.Windows.Point(0, 0));
            System.Windows.Point bottomRight = Toolbar.PointToScreen(
                new System.Windows.Point(Toolbar.ActualWidth, Toolbar.ActualHeight));

            int left = (int)Math.Round(topLeft.X, MidpointRounding.AwayFromZero);
            int top = (int)Math.Round(topLeft.Y, MidpointRounding.AwayFromZero);
            int right = (int)Math.Round(bottomRight.X, MidpointRounding.AwayFromZero);
            int bottom = (int)Math.Round(bottomRight.Y, MidpointRounding.AwayFromZero);

            if (right > left && bottom > top)
            {
                Volatile.Write(ref _cachedButtonBounds, new BoundsSnapshot(new ScreenRect(left, top, right, bottom)));
                return;
            }
        }
        catch
        {
            // Fall through and clear cached bounds if the visual is detached.
        }

        ClearCachedButtonBounds();
    }

    private void ClearCachedButtonBounds() =>
        Volatile.Write(ref _cachedButtonBounds, null);

    private bool CheckVisible()
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(() => Visibility == Visibility.Visible);
        }

        return Visibility == Visibility.Visible;
    }

    private void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag, out HoverPopAction action))
        {
            ActionRequested?.Invoke(action);
        }
    }
}
