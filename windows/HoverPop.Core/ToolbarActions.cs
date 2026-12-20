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

    public static ToolbarModel ForSelection(SelectionSnapshot snapshot, IReadOnlyList<string> links) =>
        new(DefaultOrder.Where(action => action switch
        {
            HoverPopAction.OpenLink => links.Count > 0,
            HoverPopAction.Search => WebActions.Search(snapshot.Text) is not null,
            HoverPopAction.Cut => !snapshot.IsTerminal && !snapshot.SelectionOutsideFocus,
            HoverPopAction.Paste => !snapshot.SelectionOutsideFocus,
            _ => true
        }).ToArray(), links.Count);

    public static string Label(HoverPopAction action, int linkCount) => action switch
    {
        HoverPopAction.OpenLink => linkCount > 1 ? $"Open {linkCount} links" : "Open link",
        HoverPopAction.Search => "Search Google",
        HoverPopAction.Cut => "Cut",
        HoverPopAction.Copy => "Copy",
        HoverPopAction.Paste => "Paste",
        _ => action.ToString()
    };
}
