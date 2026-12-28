namespace BeaverKnife.ExecuteSql.VisualStudio.Settings;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Settings;

internal static class ExecuteSqlSettings
{
    private const string CategoryDisplayName = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.Category.DisplayName%";

    private const string ToolFolderDisplayName = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.ToolFolder.DisplayName%";

    private const string ToolFolderDescription = "%BeaverKnife.ExecuteSql.VisualStudio.Settings.ToolFolder.Description%";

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
}
