namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;

internal sealed class FakeEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public SqlSyntax Syntax => SqlSyntax.Sqlite;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public bool SupportsPlans { get; init; }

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

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken)
    {
        Calls.Add($"open {connectionString} {options.CommandTimeout}{(options.IsReadOnly ? " read-only" : string.Empty)}{(options.Plan == PlanMode.None ? string.Empty : $" {options.Plan}")}");
        await Opening(cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return new FakeSession(this, options);
    }

    private sealed class FakeSession(FakeEngine engine, SessionOptions options) : IDatabaseSession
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

            if (unit.Keyword == "PLAN")
            {
                writer.Write(new PlanEvent(options.Plan, "fake", string.Empty, new PlanStatement(unit.Text, unit.Keyword, new PlanOperator(0, PlanKind.Other, "a"))));
            }

            if (options.IsReadOnly && (unit.Keyword == "HIDDEN"))
            {
                return Task.FromException(new ChangeRefusedException(unit, new InvalidOperationException("refused")));
            }

            if ((options.Plan == PlanMode.Actual) && (unit.Keyword == "DENIED"))
            {
                return Task.FromException(new PlanRefusedException(unit, "denied."));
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
