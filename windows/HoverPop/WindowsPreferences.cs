using Microsoft.Win32;

namespace HoverPop;

internal static class WindowsPreferences
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool UsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ThemeKey);
            return key?.GetValue("AppsUseLightTheme") is not 0;
        }
        catch (Exception ex) when (IsRegistryError(ex))
        {
            return false;
        }
    }

    public static bool LaunchAtLogin
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("HoverPop") is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
            {
                string path = Environment.ProcessPath ?? throw new InvalidOperationException();
                string command = $"\"{path}\"";
                if (System.IO.Path.GetFileName(path).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                {
                    command += $" \"{typeof(App).Assembly.Location}\"";
                }
                key.SetValue("HoverPop", command);
            }
            else
            {
                key.DeleteValue("HoverPop", throwOnMissingValue: false);
            }
        }
    }

    public static bool IsRegistryError(Exception ex) =>
        ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException;
}
