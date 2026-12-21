using System.Windows;
using HoverPop.Core;
using Controls = System.Windows.Controls;
using System.Windows.Automation;

namespace HoverPop;

internal partial class SettingsWindow : Window
{
    private Preferences _settings;
    private readonly Action<Preferences> _apply;

    public SettingsWindow(Preferences settings, Action<Preferences> apply)
    {
        InitializeComponent();
        _settings = settings;
        _apply = apply;
        Appearance.ItemsSource = Enum.GetValues<ToolbarAppearance>();
        Appearance.SelectedItem = settings.Appearance;
        Engine.ItemsSource = Enum.GetValues<SearchEngine>();
        Engine.SelectedItem = settings.Engine;
        TemplateUrl.Text = settings.CustomUrl;
        Apps.ItemsSource = settings.ExcludedApps;
        Apps.SelectionChanged += (_, _) => Remove.IsEnabled = Apps.SelectedIndex >= 0;
        Appearance.SelectionChanged += (_, _) => Update(_settings with { Appearance = (ToolbarAppearance)Appearance.SelectedItem });
        Engine.SelectionChanged += (_, _) => Update(_settings with { Engine = (SearchEngine)Engine.SelectedItem });
        TemplateUrl.TextChanged += (_, _) => Update(_settings with { CustomUrl = TemplateUrl.Text });
        RefreshSearch();
        BuildRows();
    }

    private void RefreshSearch()
    {
        CustomPanel.Visibility = _settings.Engine == SearchEngine.Custom ? Visibility.Visible : Visibility.Collapsed;
        Hint.Text = WebActions.ValidTemplate(_settings.SearchTemplate)
            ? "*** will be replaced with your selection."
            : "Search is hidden. Use one *** in an HTTPS path or query, e.g. https://example.com/search?q=***";
    }

    private void Update(Preferences next)
    {
        _settings = next;
        RefreshSearch();
        try
        {
            _apply(next);
            Status.Text = "Changes saved.";
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            Status.Text = "Applied for this session only. Could not save settings.";
        }
    }

    private void BuildRows()
    {
        Rows.Children.Clear();
        foreach (HoverPopAction action in _settings.Order)
        {
            int index = Rows.Children.Count;
            string label = action == HoverPopAction.Search ? "Search" : ToolbarActions.Label(action, 1);
            var row = new Controls.DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var check = new Controls.CheckBox
            {
                Content = label,
                IsChecked = !_settings.Disabled.Contains(action),
                VerticalAlignment = VerticalAlignment.Center
            };
            check.Click += (_, _) => Update(_settings with
            {
                Disabled = check.IsChecked == true
                    ? _settings.Disabled.Except([action]).ToArray()
                    : [.. _settings.Disabled, action]
            });

            void AddMove(string icon, string direction, int target)
            {
                var button = new Controls.Button
                {
                    Content = icon,
                    ToolTip = $"Move {label} {direction}",
                    IsEnabled = target >= 0 && target < _settings.Order.Length
                };
                AutomationProperties.SetName(button, (string)button.ToolTip);
                button.Click += (_, _) =>
                {
                    HoverPopAction[] order = [.. _settings.Order];
                    (order[index], order[target]) = (order[target], order[index]);
                    Update(_settings with { Order = order });
                    BuildRows();
                    ((Controls.DockPanel)Rows.Children[target]).Children[2].Focus();
                };
                Controls.DockPanel.SetDock(button, Controls.Dock.Right);
                row.Children.Add(button);
            }

            AddMove("↓", "down", index + 1);
            AddMove("↑", "up", index - 1);
            row.Children.Add(check);
            Rows.Children.Add(row);
        }
    }

    private void AddApps(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Exclude applications",
            Filter = "Applications (*.exe)|*.exe",
            Multiselect = true
        };
        if (picker.ShowDialog(this) == true)
        {
            SetApps(_settings.ExcludedApps.Union(picker.SafeFileNames, StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase).ToArray());
        }
    }

    private void RemoveApp(object sender, RoutedEventArgs e) =>
        SetApps(_settings.ExcludedApps.Where(name => name != (string)Apps.SelectedItem).ToArray());

    private void SetApps(string[] names)
    {
        Apps.ItemsSource = names;
        Update(_settings with { ExcludedApps = names });
    }
}
