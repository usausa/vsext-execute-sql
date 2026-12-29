namespace BeaverKnife.ExecuteSql.VisualStudio.Settings;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Settings;

internal static class ExecuteSqlSettings
{
    private const string CategoryDisplayName = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.Category.DisplayName%";

    private const string ToolFolderDisplayName = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.ToolFolder.DisplayName%";

    private const string ToolFolderDescription = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.ToolFolder.Description%";

    private const string PlanViewDisplayName = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.PlanView.DisplayName%";

    private const string PlanViewDescription = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.PlanView.Description%";

    private const string PlanViewTree = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.PlanView.Tree%";

    private const string PlanViewGraph = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.PlanView.Graph%";

    public const string Tree = "tree";

    public const string Graph = "graph";

    [VisualStudioContribution]
    internal static SettingCategory Category { get; } = new("executeSql", CategoryDisplayName)
    {
        GenerateObserverClass = false
    };

    [VisualStudioContribution]
    internal static Setting.FormattedString ToolFolder { get; } = new("toolFolder", ToolFolderDisplayName, Category, SettingStringFormat.Path(SettingPathKind.Folder), defaultValue: string.Empty)
    {
        Description = ToolFolderDescription
    };

    [VisualStudioContribution]
    internal static Setting.Enum PlanView { get; } = new("planView", PlanViewDisplayName, Category, [new EnumSettingEntry(Tree, PlanViewTree), new EnumSettingEntry(Graph, PlanViewGraph)], defaultValue: Tree)
    {
        Description = PlanViewDescription
    };
}
