namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

public interface IDatabaseEngine
{
    DatabaseProvider Provider { get; }

    IReadOnlyList<ExecutionUnit> Split(string sql);

    Task<IDatabaseSession> OpenAsync(string connectionString, int commandTimeout, CancellationToken cancellationToken);
}
