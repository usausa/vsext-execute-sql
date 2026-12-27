namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

public interface IDatabaseEngine
{
    DatabaseProvider Provider { get; }

    IReadOnlyList<ExecutionUnit> Split(string sql);

    IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit);

    DatabaseTarget GetTarget(string connectionString);

    Task<IDatabaseSession> OpenAsync(string connectionString, int commandTimeout, CancellationToken cancellationToken);
}
