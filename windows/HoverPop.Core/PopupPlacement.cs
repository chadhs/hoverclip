namespace HoverPop.Core;

public static class PopupPlacement
{
    public const int DefaultVerticalOffsetDip = 14;
    public const int DefaultEdgeMarginDip = 8;

    public static int ScaleDipToPhysical(double dip, double dpiScale)
    {
        double clampedScale = dpiScale > 0.1 ? dpiScale : 1.0;
        return (int)Math.Round(dip * clampedScale, MidpointRounding.AwayFromZero);
    }

    public static ScreenPoint CalculatePhysicalPosition(
        ScreenPoint cursorPhysical,
        PhysicalSize popupSizePhysical,
        MonitorWorkArea monitor,
        int verticalOffsetDip = DefaultVerticalOffsetDip,
        int edgeMarginDip = DefaultEdgeMarginDip)
    {
        double scale = monitor.DpiScale > 0.1 ? monitor.DpiScale : 1.0;
        int verticalOffsetPx = ScaleDipToPhysical(verticalOffsetDip, scale);
        int marginPx = ScaleDipToPhysical(edgeMarginDip, scale);

        ScreenRect work = monitor.WorkArea;

        int minX = work.Left + marginPx;
        int maxX = Math.Max(minX, work.Right - marginPx - popupSizePhysical.Width);
        int desiredX = cursorPhysical.X - (popupSizePhysical.Width / 2);
        int clampedX = Math.Clamp(desiredX, minX, maxX);

        int minY = work.Top + marginPx;
        int maxY = Math.Max(minY, work.Bottom - marginPx - popupSizePhysical.Height);

        // Prefer above cursor; flip below cursor if there isn't enough room above.
        int aboveY = cursorPhysical.Y - popupSizePhysical.Height - verticalOffsetPx;
        int belowY = cursorPhysical.Y + verticalOffsetPx;

        int chosenY = aboveY >= minY ? aboveY : belowY;
        int clampedY = Math.Clamp(chosenY, minY, maxY);

        return new ScreenPoint(clampedX, clampedY);
    }
}
