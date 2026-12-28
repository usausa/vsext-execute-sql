namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

internal interface ISolutionService
{
    Task<string?> FindDirectoryAsync();
}
