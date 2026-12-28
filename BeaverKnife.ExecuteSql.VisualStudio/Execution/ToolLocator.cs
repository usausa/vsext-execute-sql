namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal static class ToolLocator
{
    private static readonly string[] Extensions = [".exe", ".cmd"];

    private static readonly string DefaultDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "tools");

    public static string GetDirectory(string folder) => folder.Length == 0 ? DefaultDirectory : folder;

    public static string? Find(string folder, string commandName) =>
        Extensions.Select(x => Path.Combine(GetDirectory(folder), commandName + x)).FirstOrDefault(File.Exists);
}
