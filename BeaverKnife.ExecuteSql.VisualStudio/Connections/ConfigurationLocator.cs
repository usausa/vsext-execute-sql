namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

internal sealed class ConfigurationLocator
{
    private static readonly string TemporaryDirectory = Normalize(Path.GetTempPath());

    private readonly ISolutionService solution;

    public ConfigurationLocator(ISolutionService solution)
    {
        this.solution = solution;
    }

    public async Task<string> GetDirectoryAsync(string sqlPath)
    {
        var directory = GetSqlDirectory(sqlPath);
        return IsUnsaved(directory) ? await solution.FindDirectoryAsync().ConfigureAwait(false) ?? directory : directory;
    }

    public async Task<string?> FindNewDirectoryAsync(string sqlPath)
    {
        var directory = GetSqlDirectory(sqlPath);
        var solutionDirectory = await solution.FindDirectoryAsync().ConfigureAwait(false);
        if (IsUnsaved(directory))
        {
            return solutionDirectory;
        }

        return (solutionDirectory is not null) && Contains(solutionDirectory, directory) ? solutionDirectory : directory;
    }

    private static string GetSqlDirectory(string sqlPath) => Path.GetDirectoryName(Path.GetFullPath(sqlPath))!;

    private static bool IsUnsaved(string directory) => String.Equals(Normalize(directory), TemporaryDirectory, StringComparison.OrdinalIgnoreCase);

    private static bool Contains(string parent, string directory) => Normalize(directory).StartsWith(Normalize(parent), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string directory)
    {
        var path = Path.GetFullPath(directory);
        return Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }
}
