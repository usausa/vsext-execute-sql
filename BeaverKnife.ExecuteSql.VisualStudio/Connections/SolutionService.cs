namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.ProjectSystem.Query;

internal sealed class SolutionService : ISolutionService
{
    private readonly VisualStudioExtensibility extensibility;

    public SolutionService(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public async Task<string?> FindDirectoryAsync()
    {
        var solutions = await extensibility.Workspaces().QuerySolutionAsync(static x => x.With(static y => y.Directory), CancellationToken.None).ConfigureAwait(false);
        return solutions.FirstOrDefault()?.Directory is { Length: > 0 } directory ? Path.TrimEndingDirectorySeparator(directory) : null;
    }
}
