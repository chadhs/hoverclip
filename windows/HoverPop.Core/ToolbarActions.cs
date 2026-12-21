namespace HoverPop.Core;

public static class ToolbarActions
{
    public static readonly IReadOnlyList<HoverPopAction> DefaultOrder =
    [
        HoverPopAction.OpenLink,
        HoverPopAction.Search,
        HoverPopAction.Cut,
        HoverPopAction.Copy,
        HoverPopAction.Paste
    ];

    public static ToolbarModel ForSelection(SelectionSnapshot snapshot, IReadOnlyList<string> links,
        Preferences? settings = null)
    {
        settings ??= new();
        return new(settings.Order.Where(action => !settings.Disabled.Contains(action) && action switch
        {
            HoverPopAction.OpenLink => links.Count > 0,
            HoverPopAction.Search => WebActions.Search(snapshot.Text, settings.SearchTemplate) is not null,
            HoverPopAction.Cut => !snapshot.IsTerminal && !snapshot.SelectionOutsideFocus,
            HoverPopAction.Paste => !snapshot.SelectionOutsideFocus,
            _ => true
        }).ToArray(), links.Count) { Settings = settings };
    }

    public static string Label(HoverPopAction action, int linkCount, SearchEngine engine = SearchEngine.Google) => action switch
    {
        HoverPopAction.OpenLink => linkCount > 1 ? $"Open {linkCount} links" : "Open link",
        HoverPopAction.Search => engine == SearchEngine.Custom ? "Search custom site" : $"Search {engine}",
        HoverPopAction.Cut => "Cut",
        HoverPopAction.Copy => "Copy",
        HoverPopAction.Paste => "Paste",
        _ => action.ToString()
    };
}
