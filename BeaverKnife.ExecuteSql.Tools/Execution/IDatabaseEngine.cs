namespace BeaverKnife.ExecuteSql.Tools.Execution;

public interface IDatabaseEngine
{
    IReadOnlyList<ExecutionUnit> Split(string sql);

    Task<IDatabaseSession> OpenAsync(string connectionString, int commandTimeout, CancellationToken cancellationToken);
}
