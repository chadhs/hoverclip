using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoverPop.Core;

public enum ToolbarAppearance { Dark, Light, Automatic }
public enum SearchEngine { Google, DuckDuckGo, Bing, Brave, Kagi, Custom }

public sealed record Preferences
{
    public ToolbarAppearance Appearance { get; init; }
    public SearchEngine Engine { get; init; }
    public string CustomUrl { get; init; } = "";
    public HoverPopAction[] Order { get; init; } = ToolbarActions.DefaultOrder.ToArray();
    public HoverPopAction[] Disabled { get; init; } = [];
    public string[] ExcludedApps { get; init; } = [];

    [JsonIgnore]
    public string SearchTemplate => Engine switch
    {
        SearchEngine.Google => WebActions.GoogleSearchTemplate,
        SearchEngine.DuckDuckGo => "https://duckduckgo.com/?q=***",
        SearchEngine.Bing => "https://www.bing.com/search?q=***",
        SearchEngine.Brave => "https://search.brave.com/search?q=***",
        SearchEngine.Kagi => "https://kagi.com/search?q=***",
        _ => CustomUrl
    };

    public bool Allows(string? executable) =>
        Order.Any(action => !Disabled.Contains(action)) &&
        (ExcludedApps.Length == 0 || (executable != null &&
            !ExcludedApps.Contains(executable, StringComparer.OrdinalIgnoreCase)));
}

public static class PreferenceStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true
    };

    public static Preferences Load(string path)
    {
        Preferences saved;
        try
        {
            saved = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path), Options)
                ?? throw new JsonException();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new();
        }

        return saved with
        {
            Appearance = Enum.IsDefined(saved.Appearance) ? saved.Appearance : ToolbarAppearance.Dark,
            Engine = Enum.IsDefined(saved.Engine) ? saved.Engine : SearchEngine.Google,
            CustomUrl = saved.CustomUrl ?? "",
            Order = (saved.Order ?? []).Where(Enum.IsDefined).Union(ToolbarActions.DefaultOrder).ToArray(),
            Disabled = (saved.Disabled ?? []).Where(Enum.IsDefined).Distinct().ToArray(),
            ExcludedApps = (saved.ExcludedApps ?? []).Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
        };
    }

    public static void Save(string path, Preferences settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
