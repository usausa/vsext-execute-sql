namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

internal sealed record ToolSetup(DatabaseProvider Provider, string Folder, bool IsUpdate)
{
    public string Title => IsUpdate ? "Update" : "Install";

    public string Progress => IsUpdate ? "Updating" : "Installing";

    public string Result => $"'{Provider.CommandName}' was {(IsUpdate ? "updated" : "installed")}.";

    public string CommandLine => $"dotnet {String.Join(' ', Arguments.Select(static x => x.Contains(' ', StringComparison.Ordinal) ? $"\"{x}\"" : x))}";

    public IReadOnlyList<string> Arguments => ["tool", IsUpdate ? "update" : "install", Provider.PackageId, .. FolderArguments];

    private string[] FolderArguments => Folder.Length == 0 ? ["-g"] : ["--tool-path", Folder];
}
