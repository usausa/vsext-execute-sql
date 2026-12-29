namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PostgresPlanTests : IClassFixture<PostgresPlanDatabase>
{
    private const string RowsMessage = "The rows are not shown because 'EXPLAIN ANALYZE' returns only the execution plan.";

    private const string State = "SELECT (SELECT sum(a) FROM t), (SELECT count(*) FROM u), (SELECT count(*) FROM v), to_regclass('w'), to_regclass('x');";

    [Fact]
    public async Task EstimatedPlanIsRead()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("-- a\nSELECT x.b FROM t x WHERE x.id = 5 ORDER BY x.b DESC; UPDATE t SET b = 'x' WHERE id = 1;", PlanMode.Estimated);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["plan", "plan"], GetEvents(result));
        var plans = GetPlans(result);
        Assert.Equal(["SELECT x.b FROM t x WHERE x.id = 5 ORDER BY x.b DESC", "UPDATE t SET b = 'x' WHERE id = 1"], plans.Select(static x => x.Statement.Text));
        Assert.Equal(["SELECT", "UPDATE"], plans.Select(static x => x.Statement.Type));
        Assert.All(plans, static x => Assert.Equal((PlanMode.Estimated, "postgres-json", true, null), (x.Mode, x.Format, x.Statement.Cost > 0, x.Statement.ElapsedMs)));
        var operators = plans[0].Statement.Root.Enumerate().ToList();
        Assert.Equal([PlanKind.Sort, PlanKind.IndexSeek], operators.Select(static x => x.Kind));
        Assert.Equal(("t", "t_pkey", "x"), (operators[1].Target?.Table, operators[1].Target?.Index, operators[1].Target?.Alias));
        Assert.All(operators, static x => Assert.Equal((1, null, null), (x.EstimatedRows, x.ActualRows, x.ElapsedMs)));
    }

    [Theory]
    [InlineData("UPDATE t SET a = 1000;")]
    [InlineData("WITH d AS (DELETE FROM t RETURNING a) SELECT * FROM d;")]
    [InlineData("INSERT INTO v VALUES (1);")]
    [InlineData("CREATE TABLE w AS SELECT 1 AS n;")]
    [InlineData("SELECT 1 AS n INTO w;")]
    [InlineData("CREATE TABLE w (n int);")]
    [InlineData("TRUNCATE t;")]
    [InlineData("EXPLAIN ANALYZE DELETE FROM t;")]
    [InlineData("DO 'BEGIN DELETE FROM t; END';")]
    [InlineData("COPY u FROM STDIN;")]
    [InlineData("SET default_transaction_read_only = off; UPDATE t SET a = 1000; DELETE FROM t;")]
    [InlineData("BEGIN READ WRITE; UPDATE t SET a = 1000; COMMIT; DELETE FROM t; CREATE TABLE w (n int);")]
    [InlineData("PREPARE p AS UPDATE t SET a = 1000; EXECUTE p;")]
    public async Task EstimatedChangeIsNotExecuted(string sql)
    {
        var database = await GetDatabaseAsync();
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;

        var result = await database.RunAsync(sql, PlanMode.Estimated, continueOnError: true);

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
    }

    [Fact]
    public async Task SessionIsChangedForEstimatedPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(
            "SET enable_indexscan = off; BEGIN; SET LOCAL enable_bitmapscan = off; SELECT b FROM t WHERE id = 1; ROLLBACK; RESET ALL; SELECT b FROM t WHERE id = 1; PREPARE p (int) AS SELECT b FROM t WHERE id = $1; EXECUTE p (3); DECLARE c CURSOR FOR SELECT b FROM t;",
            PlanMode.Estimated);

        Assert.Equal(["plan", "plan", "plan", "plan"], GetEvents(result));
        var plans = GetPlans(result);
        Assert.Equal([PlanKind.TableScan, PlanKind.IndexSeek, PlanKind.IndexSeek, PlanKind.TableScan], plans.Select(static x => x.Statement.Root.Kind));
        Assert.Equal(["SELECT", "SELECT", "EXECUTE", "DECLARE"], plans.Select(static x => x.Statement.Type));
        Assert.Equal(["enable_bitmapscan", "enable_indexscan"], plans[0].Statement.Properties.Select(static x => x.Name).Where(static x => x.StartsWith("enable", StringComparison.Ordinal)).Order());
    }

    [Fact]
    public async Task ActualPlanIsRead()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT id FROM t WHERE a < 50 ORDER BY b; SHOW application_name; SELECT 1;", PlanMode.Actual, maxRows: 3);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["plan", "message", "resultSet", "rows", "resultSetEnd", "plan"], GetEvents(result));
        Assert.Equal(new MessageEvent(MessageSeverity.Info, RowsMessage), Assert.Single(result.Events.OfType<MessageEvent>()));
        var statement = GetPlans(result)[0].Statement;
        Assert.NotNull(statement.ElapsedMs);
        Assert.NotNull(statement.PlanningMs);
        Assert.All(statement.Root.Enumerate(), static x => Assert.Equal((1000, 1), (x.ActualRows, x.Loops)));
        Assert.True(statement.Root.Enumerate().Sum(static x => x.LogicalReads) > 0);
    }

    [Fact]
    public async Task ActualChangeIsKept()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(
            "UPDATE t SET b = 'c' WHERE id = 1; CREATE TEMP TABLE w AS SELECT b FROM t WHERE id = 1; BEGIN; DECLARE c CURSOR FOR SELECT b FROM w; FETCH c; COMMIT;",
            PlanMode.Actual);

        Assert.Equal(["plan", "plan", "resultSet", "rows", "resultSetEnd"], GetEvents(result).Where(static x => x != "affected"));
        Assert.Equal([["c"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
        Assert.Equal([["c"]], Assert.Single((await database.RunAsync("SELECT b FROM t WHERE id = 1;", PlanMode.None)).Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("UPDATE t SET b = b WHERE id = 2;", 0)]
    [InlineData("UPDATE t SET b = b WHERE id = 2 RETURNING b;", 1)]
    [InlineData("SELECT 1; SELECT 2;", 1)]
    [InlineData("CREATE TEMP TABLE w AS SELECT 1 AS n; SELECT n INTO TEMP x FROM w;", 0)]
    public async Task MissingRowsAreShownOnce(string sql, int count)
    {
        var database = await GetDatabaseAsync();

        Assert.Equal(count, (await database.RunAsync(sql, PlanMode.Actual)).Events.OfType<MessageEvent>().Count(static x => x.Text == RowsMessage));
        Assert.DoesNotContain((await database.RunAsync(sql, PlanMode.Estimated)).Events, static x => x is MessageEvent { Text: RowsMessage });
    }

    [Fact]
    public async Task StatementAddedByRuleHasPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("BEGIN; INSERT INTO v VALUES (1); ROLLBACK;", PlanMode.Actual);

        var plans = GetPlans(result);
        Assert.Equal(["v", "u"], plans.Select(static x => x.Statement.Root.Target?.Table));
        Assert.DoesNotContain(plans[0].Statement.Properties, static x => x.Name.StartsWith("Trigger", StringComparison.Ordinal));
        Assert.EndsWith(" ms (calls: 1)", Assert.Single(plans[1].Statement.Properties, static x => x.Name == "Trigger 'g' on 'u'").Value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CREATE TABLE w (n int); DROP TABLE t;", PlanMode.Estimated)]
    [InlineData("SET work_mem = '8MB';", PlanMode.Actual)]
    public async Task MissingPlanIsShown(string sql, PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(sql, mode);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new MessageEvent(MessageSeverity.Info, "There is no execution plan for the SQL."), result.Events[^2]);
    }

    [Theory]
    [InlineData(PlanMode.Estimated)]
    [InlineData(PlanMode.Actual)]
    public async Task PositionOfErrorIsShown(PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT 1;\n\nSELECT 'あ😀',\n  x FROM t;", mode);

        Assert.Equal(1, result.ExitCode);
        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal(("42703", 4, 3), (error.Code, error.Line, error.Column));
    }

    [Theory]
    [InlineData(PlanMode.Estimated, 0, 0)]
    [InlineData(PlanMode.Actual, 1, 1)]
    public async Task RemainingTransactionIsRolledBack(PlanMode mode, int messages, int rows)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("BEGIN; UPDATE t SET b = 'd' WHERE id = 3;", mode);

        Assert.Equal(messages, result.Events.OfType<MessageEvent>().Count(static x => x.Text == "The transaction was rolled back because it was not committed."));
        Assert.Equal(rows, GetPlans(result)[0].Statement.Root.Children.Sum(static x => x.ActualRows ?? 0));
        Assert.Equal([["3"]], Assert.Single((await database.RunAsync("SELECT b FROM t WHERE id = 3;", PlanMode.None)).Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData(PlanMode.Estimated, 0)]
    [InlineData(PlanMode.Actual, 1)]
    public async Task RefusedChangeIsConfirmed(PlanMode mode, int count)
    {
        var database = await GetDatabaseAsync();
        var input = new RequestInput();
        var result = await database.RunAsync(
            "SELECT lo_create(0);",
            mode,
            confirm: ConfirmMode.Changes,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(count, result.Events.OfType<ConfirmEvent>().Count());
        Assert.Single(GetPlans(result));
    }

    [Fact]
    public async Task TimeLimitIsShown()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT pg_sleep(20);", PlanMode.Actual, commandTimeout: 1);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("The statement exceeded the time limit (1 s).", Assert.Single(result.Events.OfType<ErrorEvent>()).Text);
    }

    [Fact]
    public async Task ActualPlanIsCanceled()
    {
        var database = await GetDatabaseAsync();
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var input = new RequestInput();
        var timer = new Timer(_ => input.Close(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        await using var timerScope = timer.ConfigureAwait(true);
        var result = await database.RunAsync(
            $"SET application_name = '{name}'; DO $$ BEGIN RAISE NOTICE 'a'; END $$; SELECT pg_sleep(20);",
            PlanMode.Actual,
            input: input,
            written: x =>
            {
                if (x.Contains("\"text\":\"a\"", StringComparison.Ordinal))
                {
                    timer.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan);
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Empty(GetPlans(result));
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 0, 10_000);
        var sessions = await database.RunAsync($"SELECT count(*) FROM pg_stat_activity WHERE (application_name = '{name}') AND (state = 'active');", PlanMode.None);
        Assert.Equal([["0"]], Assert.Single(sessions.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("SELECT id FROM t; UPDATE t SET a = 1000;", "08P01", PlanMode.Estimated, ConfirmMode.Never, 2, 0)]
    [InlineData("SELECT id FROM t; UPDATE t SET a = 1000;", "08P01", PlanMode.Estimated, ConfirmMode.Changes, 2, 0)]
    [InlineData("SELECT id FROM t;", "08P01", PlanMode.Actual, ConfirmMode.Changes, 1, 1)]
    [InlineData("SELECT id FROM t; UPDATE t SET a = 1000;", "28000", PlanMode.Estimated, ConfirmMode.Never, 1, 1)]
    public async Task ConnectionWithoutReadOnlyOptionIsUsed(string sql, string code, PlanMode mode, ConfirmMode confirm, int connections, int errors)
    {
        var database = await GetDatabaseAsync();
        var relay = new PostgresRelay(x => x.Contains("default_transaction_read_only", StringComparison.Ordinal) ? code : null);
        await using var relayScope = relay.ConfigureAwait(true);
        var result = await database.RunAsync(sql, mode, confirm: confirm, options: relay.Options);

        Assert.Equal(connections, relay.Connections);
        Assert.Equal(errors, result.Events.OfType<ErrorEvent>().Count(x => (x.Code == code) && x.Text.EndsWith("refused", StringComparison.Ordinal)));
        Assert.Equal((1 - errors) * 2, GetPlans(result).Count);
        Assert.Equal([["0"]], Assert.Single((await database.RunAsync("SELECT count(*) FROM t WHERE a = 1000;", PlanMode.None)).Events.OfType<RowsEvent>()).Rows);
    }

    private static Task<PostgresPlanDatabase> GetDatabaseAsync() => SharedFixture.GetAsync<PostgresPlanDatabase>();

    private static List<PlanEvent> GetPlans(RequestResult result) => result.Events.OfType<PlanEvent>().ToList();

    private static IEnumerable<string> GetEvents(RequestResult result) => result.Events.Select(GetName).Where(static x => x is not ("start" or "end"));

    private static string GetName(ExecutionEvent value)
    {
        var name = value.GetType().Name;
        return Char.ToLowerInvariant(name[0]) + name[1..^"Event".Length];
    }
}
