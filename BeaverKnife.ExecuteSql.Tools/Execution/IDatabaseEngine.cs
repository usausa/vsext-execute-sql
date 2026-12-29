namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Syntax;

public interface IDatabaseEngine
{
    DatabaseProvider Provider { get; }

    SqlSyntax Syntax { get; }

    (string Singular, string Plural) UnitName { get; }

    bool SupportsPlans { get; }

    IReadOnlyList<ExecutionUnit> Split(string sql);

    IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit);

    DatabaseTarget GetTarget(string connectionString);

    Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken);
}
