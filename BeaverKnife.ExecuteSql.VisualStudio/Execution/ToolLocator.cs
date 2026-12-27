namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal static class ToolLocator
{
    private static readonly string[] Extensions = [".exe", ".cmd"];

    public static string DefaultDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "tools");

    public static string? Find(string directory, string commandName) =>
        Extensions.Select(x => Path.Combine(directory, commandName + x)).FirstOrDefault(File.Exists);
}
