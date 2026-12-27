namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

internal sealed class FakeEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public List<string> Calls { get; } = [];

    public Func<CancellationToken, Task> Opening { get; init; } = static _ => Task.CompletedTask;

    public Func<ExecutionUnit, CancellationToken, Task> Execute { get; init; } = static (_, _) => Task.CompletedTask;

    public bool HasTransaction { get; init; }

    public IReadOnlyList<ExecutionUnit> Split(string sql) => StatementReader.Read(sql, static (_, _) => true);

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => unit.Keyword switch
    {
        "ALL" => [new StatementChange("ALL", true)],
        "SOME" => [new StatementChange("SOME", false)],
        "BOTH" => [new StatementChange("SOME", false), new StatementChange("ALL", true)],
        _ => []
    };

    public DatabaseTarget GetTarget(string connectionString) => new(connectionString, "main");

    public async Task<IDatabaseSession> OpenAsync(string connectionString, int commandTimeout, CancellationToken cancellationToken)
    {
        Calls.Add($"open {connectionString} {commandTimeout}");
        await Opening(cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new FakeSession(this);
    }

    private sealed class FakeSession(FakeEngine engine) : IDatabaseSession
    {
        public string Server => "Fake 1.0";

        public Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
        {
            engine.Calls.Add($"execute {unit.Text.Trim()}");
            return engine.Execute(unit, cancellationToken);
        }

        public Task<bool> RollbackAsync()
        {
            if (engine.HasTransaction)
            {
                engine.Calls.Add("rollback");
            }

            return Task.FromResult(engine.HasTransaction);
        }

        public ValueTask DisposeAsync()
        {
            engine.Calls.Add("close");
            return ValueTask.CompletedTask;
        }
    }
}
