namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

internal sealed class FakeEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public List<string> Calls { get; } = [];

    public Func<Task> Opening { get; init; } = static () => Task.CompletedTask;

    public Func<ExecutionUnit, Task> Execute { get; init; } = static _ => Task.CompletedTask;

    public IReadOnlyList<ExecutionUnit> Split(string sql) => StatementReader.Read(sql, static (_, _) => true);

    public async Task<IDatabaseSession> OpenAsync(string connectionString, int commandTimeout, CancellationToken cancellationToken)
    {
        Calls.Add($"open {connectionString} {commandTimeout}");
        await Opening().ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new FakeSession(this);
    }

    private sealed class FakeSession(FakeEngine engine) : IDatabaseSession
    {
        public string Server => "Fake 1.0";

        public Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
        {
            engine.Calls.Add($"execute {unit.Text.Trim()}");
            return engine.Execute(unit);
        }

        public ValueTask DisposeAsync()
        {
            engine.Calls.Add("close");
            return ValueTask.CompletedTask;
        }
    }
}
