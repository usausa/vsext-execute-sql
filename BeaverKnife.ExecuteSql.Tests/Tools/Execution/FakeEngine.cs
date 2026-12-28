namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;

internal sealed class FakeEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public SqlSyntax Syntax => SqlSyntax.Sqlite;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public int UnitCount { get; init; } = 1;

    public List<string> Calls { get; } = [];

    public Func<CancellationToken, Task> Opening { get; init; } = static _ => Task.CompletedTask;

    public Func<ExecutionUnit, CancellationToken, Task> Execute { get; init; } = static (_, _) => Task.CompletedTask;

    public bool HasTransaction { get; init; }

    public IReadOnlyList<ExecutionUnit> Split(string sql) => StatementReader.Read(sql, Syntax, static (_, _) => true).Select(x => x with { Count = UnitCount }).ToList();

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => unit.Keyword switch
    {
        "ALL" => [new StatementChange("ALL", true)],
        "SOME" => [new StatementChange("SOME", false)],
        "BOTH" => [new StatementChange("SOME", false), new StatementChange("ALL", true)],
        _ => []
    };

    public DatabaseTarget GetTarget(string connectionString) => new(connectionString, "main");

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, bool isReadOnly, int commandTimeout, CancellationToken cancellationToken)
    {
        Calls.Add($"open {connectionString} {commandTimeout}{(isReadOnly ? " read-only" : string.Empty)}");
        await Opening(cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new FakeSession(this, isReadOnly);
    }

    private sealed class FakeSession(FakeEngine engine, bool isReadOnly) : IDatabaseSession
    {
        public string Server => "Fake 1.0";

        public Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
        {
            engine.Calls.Add($"execute {unit.Text.Trim()}");
            if (unit.Keyword == "QUERY")
            {
                writer.WriteValue(new ResultColumn("a", "text", ColumnKind.Text, null), "b", true);
            }

            if (unit.Keyword == "INFO")
            {
                writer.Write(new MessageEvent(MessageSeverity.Info, "c"));
            }

            if (isReadOnly && (unit.Keyword == "HIDDEN"))
            {
                return Task.FromException(new ChangeRefusedException(unit, new InvalidOperationException("refused")));
            }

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
