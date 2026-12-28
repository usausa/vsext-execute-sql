namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

internal sealed class FakeSolutionService : ISolutionService
{
    public string? Directory { get; set; }

    public Task<string?> FindDirectoryAsync() => Task.FromResult(Directory);
}
