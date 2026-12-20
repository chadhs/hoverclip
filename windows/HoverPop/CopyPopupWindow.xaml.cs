using System.Windows;
using System.Windows.Interop;
using HoverPop.Core;

namespace HoverPop;

public partial class CopyPopupWindow : Window, IPopupView
{
    private const double FallbackWidthDip = 88;
    private const double FallbackHeightDip = 44;

    private HwndSource? _hwndSource;
    private bool _hasShownOnce;
    private long _visibilityVersion;

    public CopyPopupWindow()
    {
        InitializeComponent();
    }

    public event Action? CopyRequested;

    bool IPopupView.IsVisible => CheckVisible();

    public ScreenRect? BoundsPhysical
    {
        get
        {
            if (!Dispatcher.CheckAccess())
            {
                return Dispatcher.Invoke(() => BoundsPhysical);
            }

            if (!IsVisible)
            {
                return null;
            }

            nint hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == 0 || !NativeMethods.GetWindowRect(hwnd, out NativeMethods.RECT rect))
            {
                return null;
            }

            return rect.ToScreenRect();
        }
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

    public void ShowAt(ScreenPoint anchorPoint)
    {
        if (!Dispatcher.CheckAccess())
        {
            long version = Interlocked.Read(ref _visibilityVersion);
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (Interlocked.Read(ref _visibilityVersion) == version)
                {
                    ShowAt(anchorPoint);
                }
            });
            return;
        }

        MonitorWorkArea monitor = NativeMethods.GetMonitorWorkAreaForPoint(anchorPoint);

        if (!_hasShownOnce)
        {
            Show();
            UpdateLayout();
            _hasShownOnce = true;
        }
        else if (Visibility != Visibility.Visible)
        {
            Visibility = Visibility.Visible;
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
    }

    public new void Hide()
    {
        Interlocked.Increment(ref _visibilityVersion);

        if (!Dispatcher.CheckAccess())
        {
            _ = Dispatcher.BeginInvoke(Hide);
            return;
        }

        if (Visibility == Visibility.Visible)
        {
            Visibility = Visibility.Hidden;
        }
    }

    private bool CheckVisible()
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(() => Visibility == Visibility.Visible);
        }

        return Visibility == Visibility.Visible;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        CopyRequested?.Invoke();
    }
}
