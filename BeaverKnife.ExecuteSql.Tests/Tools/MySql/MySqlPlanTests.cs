namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class MySqlPlanTests : IClassFixture<MySqlPlanDatabase>
{
    private const string RowsMessage = "The rows are not shown because 'EXPLAIN ANALYZE' returns only the execution plan.";

    private const string MissingPlan = "There is no execution plan for the SQL.";

    private const string State = "SELECT (SELECT sum(a) FROM t), (SELECT sum(v) FROM u), (SELECT count(*) FROM information_schema.tables WHERE table_schema = DATABASE()), @@global.sort_buffer_size;";

    private const string SlowQuery = "SELECT count(*) FROM t a JOIN t b JOIN t c WHERE a.a + b.a + c.a = 1";

    [Fact]
    public async Task EstimatedPlanIsRead()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("-- a\nSELECT b FROM t x WHERE id > 5 ORDER BY b DESC; UPDATE t SET b = 'x' WHERE id = 1;", PlanMode.Estimated);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["plan", "plan"], GetEvents(result));
        var plans = GetPlans(result);
        Assert.Equal([("SELECT b FROM t x WHERE id > 5 ORDER BY b DESC", "SELECT", "mysql-tree"), ("UPDATE t SET b = 'x' WHERE id = 1", "UPDATE", "mysql-json")], plans.Select(static x => (x.Statement.Text, x.Statement.Type, x.Format)));
        Assert.All(plans, static x => Assert.Equal((PlanMode.Estimated, null), (x.Mode, x.Statement.ElapsedMs)));
        Assert.True(plans[0].Statement.Cost > 0);
        Assert.Equal([PlanKind.Sort, PlanKind.Filter, PlanKind.IndexSeek], plans[0].Statement.Root.Enumerate().Select(static x => x.Kind));
        Assert.Equal([PlanKind.Modify, PlanKind.IndexSeek], plans[1].Statement.Root.Enumerate().Select(static x => x.Kind));
        Assert.Equal((new PlanObject { Table = "t", Index = "PRIMARY" }, 1), (plans[1].Statement.Root.Children[0].Target, plans[1].Statement.Root.Children[0].EstimatedRows));
    }

    [Theory]
    [InlineData("UPDATE t SET a = 1000;")]
    [InlineData("UPDATE t JOIN u ON t.id = u.id SET t.a = 1000, u.v = 1;")]
    [InlineData("WITH d AS (SELECT 1 AS id) DELETE FROM t WHERE id IN (SELECT id FROM d);")]
    [InlineData("INSERT INTO u (v) SELECT a FROM t;")]
    [InlineData("REPLACE INTO u VALUES (1, 5);")]
    [InlineData("SELECT f(1); SELECT id FROM t WHERE f(id) > 0;")]
    [InlineData("CALL p(); DO f(1);")]
    [InlineData("CREATE TABLE y AS SELECT 1 AS n; TRUNCATE TABLE t; DROP TABLE u;")]
    [InlineData("SET GLOBAL sort_buffer_size = 300000;")]
    [InlineData("EXPLAIN ANALYZE INSERT INTO u (v) SELECT a FROM t;")]
    [InlineData("SET transaction_read_only = 0; START TRANSACTION; DELETE FROM t; COMMIT;")]
    [InlineData("SET autocommit = 0; SET @a = (SELECT max(id) FROM t); UPDATE t SET a = 1000 WHERE id = @a; COMMIT;")]
    [InlineData("SET @s = 'DELETE FROM t'; PREPARE s FROM @s; EXECUTE s;")]
    [InlineData("DELIMITER $$\nSELECT 1; DELETE FROM t$$\nSET @a = 1; DELETE FROM t$$")]
    public async Task EstimatedChangeIsNotExecuted(string sql)
    {
        var database = await GetDatabaseAsync();
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;

        var result = await database.RunAsync(sql, PlanMode.Estimated, continueOnError: true);

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
    }

    [Fact]
    public async Task ChangeInSettingIsRefused()
    {
        var database = await GetDatabaseAsync();
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;

        var result = await database.RunAsync("SET @a = f(7); UPDATE t SET a = 1000;", PlanMode.Estimated, continueOnError: true);

        Assert.Equal("1792", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Single(GetPlans(result));
        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
    }

    [Fact]
    public async Task SessionIsChangedForEstimatedPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(
            "SET optimizer_switch = 'mrr=off', @a = (SELECT 3); SELECT * FROM t WHERE id = @a; SET NAMES latin1; SELECT 'あ' FROM t; USE information_schema; SELECT * FROM `TABLES` LIMIT 1; SELECT DATABASE() = 'information_schema' AS n FROM t;",
            PlanMode.Estimated);

        Assert.Equal(["plan", "plan", "plan", "error"], GetEvents(result));
        Assert.Equal("1046", Assert.Single((await MySqlClient.RunAsync("SELECT * FROM t; USE mysql;", plan: PlanMode.Estimated)).Events.OfType<ErrorEvent>()).Code);
        Assert.Contains("あ", GetPlans(result)[1].Statement.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SET explain_format = JSON;")]
    [InlineData("SET explain_format = TREE, explain_json_format_version = 2;")]
    [InlineData("SET explain_json_format_version = 2, end_markers_in_json = ON;")]
    public async Task PlanDoesNotDependOnFormatOfSession(string setting)
    {
        var database = await GetDatabaseAsync();
        foreach (var mode in new[] { PlanMode.Estimated, PlanMode.Actual })
        {
            var result = await database.RunAsync($"{setting} SELECT a FROM t; UPDATE t SET b = b WHERE id = 1; EXPLAIN FORMAT=JSON SELECT 1; UPDATE t SET b = b WHERE id = 2;", mode);

            Assert.Equal(["mysql-tree", "mysql-json", "mysql-json"], GetPlans(result).Select(static x => x.Format));
            Assert.Equal(setting.Contains('2', StringComparison.Ordinal) && (mode == PlanMode.Actual) ? 1 : 0, result.Events.OfType<RowsEvent>().Count(static x => x.Rows[0][0]!.Contains("\"query\"", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task ActualPlanIsRead()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT id FROM t WHERE a < 5 ORDER BY b; SHOW VARIABLES LIKE 'autocommit'; SELECT 1;", PlanMode.Actual, maxRows: 3);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["plan", "message", "resultSet", "rows", "resultSetEnd", "plan"], GetEvents(result));
        Assert.Equal(new MessageEvent(MessageSeverity.Info, RowsMessage), Assert.Single(result.Events.OfType<MessageEvent>()));
        var statement = GetPlans(result)[0].Statement;
        Assert.True(statement.ElapsedMs > 0);
        Assert.Equal([(450, 1), (450, 1), (900, 1)], statement.Root.Enumerate().Select(static x => (x.ActualRows, x.Loops)));
        Assert.Equal(statement.ElapsedMs!.Value, statement.Root.Enumerate().Sum(static x => x.SelfMs!.Value), 0.01);
    }

    [Theory]
    [InlineData("INSERT INTO u (v) VALUES (1001); SELECT ROW_COUNT(), LAST_INSERT_ID() = (SELECT max(id) FROM u), (SELECT count(*) FROM u WHERE v = 1001); DELETE FROM u WHERE v = 1001;", "1", "1", "1")]
    [InlineData("INSERT INTO w (v) SELECT a FROM t WHERE id < 4; INSERT INTO w (v) SELECT ROW_COUNT(); SELECT ROW_COUNT(), max(v), count(*) FROM w; DELETE FROM w;", "1", "3", "4")]
    [InlineData("UPDATE t SET b = 'c' WHERE id < 3; SELECT ROW_COUNT(), count(*), max(id) FROM t WHERE b = 'c'; UPDATE t SET b = id WHERE id < 3;", "2", "2", "2")]
    [InlineData("SELECT a, b, id INTO @a, @b, @c FROM t WHERE id = 15; SELECT @a, @b, @c, ROW_COUNT() = 0;", "5", "15", "15", "0")]
    [InlineData("SET @n = 0; SELECT @n := @n + 1 FROM t WHERE id < 4; SELECT @n, 1, ROW_COUNT() < 0;", "3", "1", "1")]
    public async Task ChangeIsExecutedOnce(string sql, params string[] expected)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(sql, PlanMode.Actual);

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.NotEmpty(GetPlans(result));
        Assert.Equal([expected], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("SELECT id FROM t WHERE id = 3 FOR UPDATE;", "plan", "resultSet", "rows", "resultSetEnd")]
    [InlineData("INSERT INTO u (id, v) SELECT 1000, 1; DELETE FROM u WHERE id = 1000;", "plan", "affected", "plan", "affected")]
    [InlineData("SELECT 'a' + 1; SELECT 'b' + 1;", "plan", "message", "message", "plan", "message")]
    [InlineData("SELECT 'a' + 1 INTO @a;", "plan", "affected", "message")]
    [InlineData("SELECT (SELECT max(id) FROM u WHERE u.id = t.a) FROM t;", "plan", "message")]
    public async Task EventsOfActualPlanAreWritten(string sql, params string[] events)
    {
        var database = await GetDatabaseAsync();

        Assert.Equal(events, GetEvents(await database.RunAsync(sql, PlanMode.Actual)));
    }

    [Theory]
    [InlineData("CREATE TEMPORARY TABLE z (n int); DROP TEMPORARY TABLE z;", PlanMode.Estimated)]
    [InlineData("SET @a = 1;", PlanMode.Actual)]
    public async Task MissingPlanIsShown(string sql, PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(sql, mode);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new MessageEvent(MessageSeverity.Info, MissingPlan), result.Events[^2]);
    }

    [Theory]
    [InlineData(PlanMode.Estimated)]
    [InlineData(PlanMode.Actual)]
    public async Task PositionOfErrorIsShown(PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync($"SELECT 1;\n\nSELECT 'あ😀',\n  a FROM FROM t;\n SELECT x FROM t;\n\n\nSELECT a FROM FROM t\nWHERE b = '{new string('a', 100)}'\n  AND a = 1\n  AND a = 2;", mode, continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("1064", 4, 10), ("1054", 5, 2), ("1064", 8, 15)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line, x.Column)));
    }

    [Theory]
    [InlineData("START TRANSACTION;", PlanMode.Estimated, 0)]
    [InlineData("START TRANSACTION;", PlanMode.Actual, 1)]
    [InlineData("SET autocommit = 0;", PlanMode.Estimated, 0)]
    [InlineData("SET autocommit = 0;", PlanMode.Actual, 1)]
    public async Task RemainingTransactionIsRolledBack(string statement, PlanMode mode, int count)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync($"{statement} UPDATE t SET b = 'd' WHERE id = 30; SELECT b FROM t WHERE id = 30;", mode);

        Assert.Equal(count, result.Events.OfType<MessageEvent>().Count(static x => x.Text == "The transaction was rolled back because it was not committed."));
        Assert.Equal(count, result.Events.OfType<AffectedEvent>().Sum(static x => x.Rows));
        Assert.Equal([["30"]], Assert.Single((await database.RunAsync("SELECT b FROM t WHERE id = 30;", PlanMode.None)).Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task RefusedChangeIsConfirmed()
    {
        var database = await GetDatabaseAsync();
        var result = await RunWithConfirmAsync(database, "SELECT f(8) FROM t WHERE id = 1; DELETE FROM u WHERE v = 8;", ConfirmMode.WithoutWhere, string.Empty);

        Assert.Empty(result.Events.OfType<ConfirmEvent>());
        Assert.Equal(1, Assert.Single(result.Events.OfType<AffectedEvent>()).Rows);
        var refused = await RunWithConfirmAsync(database, "SELECT f(9) FROM t WHERE id = 1;", ConfirmMode.Changes, string.Empty);
        Assert.Equal(ConfirmReason.Refused, Assert.Single(refused.Events.OfType<ConfirmEvent>()).Reason);
        Assert.Single(GetPlans(refused));
        Assert.Equal(1, Assert.Single((await database.RunAsync("DELETE FROM u WHERE v = 9;", PlanMode.None)).Events.OfType<AffectedEvent>()).Rows);
    }

    [Theory]
    [InlineData("SELECT * FROM x;", ConfirmMode.Never, 1, 900)]
    [InlineData("SET @a = 1; USE information_schema; SET sql_mode = ''; SELECT * FROM {0}.x WHERE @a = 1;", ConfirmMode.Never, 1, 900)]
    [InlineData("SET @a = (SELECT 1); SELECT * FROM x;", ConfirmMode.Changes, 1, 900)]
    [InlineData("SET @a = (SELECT 1); SELECT * FROM x;", ConfirmMode.Never, 0, 0)]
    [InlineData("SELECT 1; SELECT * FROM x;", ConfirmMode.Never, 0, 0)]
    [InlineData("SET @a = f(1); SELECT * FROM x;", ConfirmMode.Never, 0, 0)]
    [InlineData("CREATE TEMPORARY TABLE z (n int); SET @a = 1; SELECT * FROM x;", ConfirmMode.Never, 0, 0)]
    public async Task PlanRefusalIsConfirmed(string sql, ConfirmMode confirm, int count, int rows)
    {
        var database = await GetDatabaseAsync();
        var result = await RunWithConfirmAsync(database, String.Format(null, sql, database.Name), confirm, database.LimitedUser);

        Assert.Equal(count, result.Events.OfType<ConfirmEvent>().Count(static x => (x.Reason == ConfirmReason.PlanRefused) && x.Text!.Contains("EXPLAIN", StringComparison.Ordinal)));
        Assert.Equal(1 - count, result.Events.OfType<ErrorEvent>().Count(static x => x.Code == "1345"));
        Assert.Equal(rows / 2, result.Events.OfType<RowsEvent>().Sum(static x => x.Rows.Count));
    }

    [Fact]
    public async Task EstimatedPlanRefusalIsError()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT * FROM x;", PlanMode.Estimated, options: database.LimitedUser);

        Assert.Equal("1345", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
    }

    [Theory]
    [InlineData("", "", null, "The statement exceeded the time limit (1 s).")]
    [InlineData("SET max_execution_time = 200; ", "", "1317", "Query execution was interrupted")]
    [InlineData("", "INSERT INTO u (v) ", null, "The statement exceeded the time limit (1 s).")]
    public async Task InterruptedPlanIsError(string setting, string prefix, string? code, string text)
    {
        var database = await GetDatabaseAsync();
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;
        var result = await database.RunAsync($"{setting}{prefix}{SlowQuery};", PlanMode.Actual, commandTimeout: 1);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(["error"], GetEvents(result));
        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal((code, text), (error.Code, error.Text));
        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("INSERT INTO u (v) ")]
    public async Task ActualPlanIsCanceled(string prefix)
    {
        var database = await GetDatabaseAsync();
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;
        var input = new RequestInput();
        var timer = new Timer(_ => input.Close(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        await using var timerScope = timer.ConfigureAwait(true);
        var name = $"a{Guid.NewGuid():N}";
        var result = await database.RunAsync(
            $"SHOW VARIABLES LIKE 'autocommit'; {prefix}/* {name} */ {SlowQuery};",
            PlanMode.Actual,
            input: input,
            written: x =>
            {
                if (x.Contains("autocommit", StringComparison.Ordinal))
                {
                    timer.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan);
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Empty(GetPlans(result));
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 0, 10_000);
        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
        var sessions = await database.RunAsync($"SELECT count(*) FROM information_schema.processlist WHERE (info LIKE '%{name}%') AND (id <> CONNECTION_ID());", PlanMode.None);
        Assert.Equal([["0"]], Assert.Single(sessions.Events.OfType<RowsEvent>()).Rows);
    }

    private static async Task<RequestResult> RunWithConfirmAsync(MySqlPlanDatabase database, string sql, ConfirmMode confirm, string options)
    {
        var input = new RequestInput();
        return await database.RunAsync(
            sql,
            PlanMode.Actual,
            confirm: confirm,
            options: options,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            }).ConfigureAwait(true);
    }

    private static Task<MySqlPlanDatabase> GetDatabaseAsync() => SharedFixture.GetAsync<MySqlPlanDatabase>();

    private static List<PlanEvent> GetPlans(RequestResult result) => result.Events.OfType<PlanEvent>().ToList();

    private static IEnumerable<string> GetEvents(RequestResult result) => result.Events.Select(GetName).Where(static x => x is not ("start" or "end"));

    private static string GetName(ExecutionEvent value)
    {
        var name = value.GetType().Name;
        return Char.ToLowerInvariant(name[0]) + name[1..^"Event".Length];
    }
}
