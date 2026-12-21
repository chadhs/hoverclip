using System.Drawing;
using System.Drawing.Drawing2D;
using WinForms = System.Windows.Forms;

namespace HoverPop;

internal sealed class TrayIconHost : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _contextMenu;
    private readonly Icon _icon;
    private bool _disposed;

    public TrayIconHost(Action showSettings, Action onQuitRequested)
    {
        _icon = CreateTrayIcon();

        _contextMenu = new WinForms.ContextMenuStrip();
        _contextMenu.Items.Add("Settings…", null, (_, _) => showSettings());
        var startup = new WinForms.ToolStripMenuItem("Launch at Login");
        _contextMenu.Opening += (_, _) =>
        {
            try
            {
                startup.Checked = WindowsPreferences.LaunchAtLogin;
                startup.Enabled = true;
            }
            catch (Exception ex) when (WindowsPreferences.IsRegistryError(ex))
            {
                startup.Enabled = false;
            }
        };
        startup.Click += (_, _) =>
        {
            try
            {
                WindowsPreferences.LaunchAtLogin = !startup.Checked;
            }
            catch (Exception ex) when (WindowsPreferences.IsRegistryError(ex))
            {
                WinForms.MessageBox.Show("Could not change Launch at Login.", "HoverPop");
            }
        };
        _contextMenu.Items.Add(startup);
        _contextMenu.Items.Add(new WinForms.ToolStripSeparator());
        var quitItem = new WinForms.ToolStripMenuItem("Quit HoverPop");
        quitItem.Click += (_, _) => onQuitRequested();
        _contextMenu.Items.Add(quitItem);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _icon,
            Text = "HoverPop",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Minimalist floating bar above a highlight bar matching HoverPop's visual motif.
        using (var pillBrush = new SolidBrush(Color.FromArgb(240, 30, 32, 38)))
        using (var borderPen = new Pen(Color.FromArgb(230, 245, 247, 250), 2f))
        {
            var pillRect = new Rectangle(3, 5, 26, 13);
            using var path = CreateRoundedRect(pillRect, 5);
            g.FillPath(pillBrush, path);
            g.DrawPath(borderPen, path);
        }

        using (var highlightBrush = new SolidBrush(Color.FromArgb(255, 86, 156, 214)))
        {
            g.FillRectangle(highlightBrush, 5, 23, 22, 4);
        }

        nint hIcon = bitmap.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _notifyIcon.Icon = null;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _icon.Dispose();
    }
}
