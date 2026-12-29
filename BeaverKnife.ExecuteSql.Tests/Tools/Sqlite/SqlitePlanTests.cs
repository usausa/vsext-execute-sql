namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqlitePlanTests : IDisposable
{
    private const string Setup =
        """
        CREATE TABLE t(id INTEGER PRIMARY KEY, a INTEGER, b TEXT);
        CREATE INDEX ix ON t(a);
        INSERT INTO t WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 100) SELECT i, i % 10, 'b' FROM n;
        """;

    private readonly TempDirectory directory = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task EstimatedPlanIsRead()
    {
        var result = await ExecuteAsync("-- c\nSELECT * FROM t WHERE a = 1 AND id IN (SELECT id FROM t WHERE b = '日') ORDER BY b ; ", PlanMode.Estimated);

        Assert.Equal(
            """{"event":"plan","mode":"estimated","format":"sqlite-text","raw":"QUERY PLAN\n|--SEARCH t USING INDEX ix (a=? AND rowid=?)\n|--LIST SUBQUERY 1\n|  `--SCAN t\n`--USE TEMP B-TREE FOR ORDER BY\n""" + "\"" +
            ""","statement":{"text":"SELECT * FROM t WHERE a = 1 AND id IN (SELECT id FROM t WHERE b = '日') ORDER BY b","type":"SELECT","root":{"id":0,"kind":"compute","name":"SELECT","children":[""" +
            """{"id":4,"kind":"indexSeek","name":"SEARCH","detail":"INDEX","object":{"table":"t","index":"ix"},"condition":"a=? AND rowid=?","properties":{"Detail":"SEARCH t USING INDEX ix (a=? AND rowid=?)"}},""" +
            """{"id":9,"kind":"materialize","name":"LIST SUBQUERY 1","properties":{"Detail":"LIST SUBQUERY 1"},"children":[{"id":11,"kind":"tableScan","name":"SCAN","object":{"table":"t"},"properties":{"Detail":"SCAN t"}}]},""" +
            """{"id":37,"kind":"sort","name":"USE TEMP B-TREE FOR ORDER BY","properties":{"Detail":"USE TEMP B-TREE FOR ORDER BY"}}]}}}""",
            Assert.Single(result.Body));
    }

    [Theory]
    [InlineData("SELECT * FROM t x JOIN t y ON x.b = y.b", PlanKind.Join, "SELECT")]
    [InlineData("VALUES (1)", PlanKind.Compute, "VALUES")]
    [InlineData("WITH x AS (SELECT 1) SELECT * FROM x", PlanKind.Compute, "SELECT")]
    [InlineData("INSERT INTO t SELECT * FROM t WHERE id < 0", PlanKind.Modify, "INSERT")]
    [InlineData("INSERT INTO t(a) VALUES (1)", PlanKind.Modify, "INSERT")]
    [InlineData("REPLACE INTO t(a) VALUES (1)", PlanKind.Modify, "REPLACE")]
    [InlineData("WITH x AS (SELECT 1) UPDATE t SET a = 1 WHERE id IN (SELECT * FROM x)", PlanKind.Modify, "UPDATE")]
    [InlineData("DELETE FROM t", PlanKind.Modify, "DELETE")]
    [InlineData("CREATE TABLE u AS SELECT * FROM t", PlanKind.Modify, "CREATE")]
    public async Task RootShowsStatement(string sql, PlanKind kind, string type)
    {
        foreach (var mode in new[] { PlanMode.Estimated, PlanMode.Actual })
        {
            var plan = Assert.Single((await ExecuteAsync(sql, mode)).Events.OfType<PlanEvent>());

            Assert.Equal((mode, sql, type, kind, type), (plan.Mode, plan.Statement.Text, plan.Statement.Type, plan.Statement.Root.Kind, plan.Statement.Root.Name));
            Assert.Equal(mode == PlanMode.Actual, plan.Statement.ElapsedMs is not null);
        }
    }

    [Theory]
    [InlineData("BEGIN; COMMIT;")]
    [InlineData("PRAGMA foreign_keys = 0; PRAGMA user_version = 5;")]
    [InlineData("EXPLAIN QUERY PLAN SELECT 1;")]
    [InlineData("CREATE TABLE u(a);")]
    [InlineData("DROP TABLE t;")]
    [InlineData("VACUUM;")]
    [InlineData("ATTACH ':memory:' AS m;")]
    public async Task StatementWithoutPlanIsNotExecuted(string sql)
    {
        var result = await ExecuteAsync(sql, PlanMode.Estimated);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"info","text":"There is no execution plan for the SQL."}"""], result.Body);
        Assert.Equal(["100", "0", "0"], await ReadStateAsync());
    }

    [Fact]
    public async Task PragmaIsNotAppliedToEstimatedPlan()
    {
        const string sql = "PRAGMA automatic_index = 0; SELECT * FROM t x JOIN t y ON x.b = y.b;";

        var estimated = Assert.Single((await ExecuteAsync(sql, PlanMode.Estimated)).Events.OfType<PlanEvent>());
        var actual = Assert.Single((await ExecuteAsync(sql, PlanMode.Actual)).Events.OfType<PlanEvent>());

        Assert.NotEmpty(estimated.Statement.Suggestions);
        Assert.Empty(actual.Statement.Suggestions);
    }

    [Theory]
    [InlineData("INSERT INTO t(a) VALUES (1);")]
    [InlineData("REPLACE INTO t VALUES (1, 2, 'c');")]
    [InlineData("UPDATE t SET a = 1000;")]
    [InlineData("DELETE FROM t;")]
    [InlineData("CREATE TABLE u AS SELECT * FROM t;")]
    public async Task EstimatedChangeIsNotExecuted(string sql)
    {
        await ExecuteAsync(sql, PlanMode.Estimated);

        Assert.Equal(["100", "0", "0"], await ReadStateAsync());
    }

    [Fact]
    public async Task ActualPlanFollowsResult()
    {
        var result = await ExecuteAsync("SELECT id FROM t WHERE b = 'b' ORDER BY a % 3; UPDATE t SET a = 5 WHERE b = 'x';", PlanMode.Actual, maxRows: 2);

        Assert.Equal(["resultSet", "rows", "resultSetEnd", "plan", "affected", "plan"], result.Body.Select(static x => x.Split('"')[3]));
        Assert.Contains(new ResultSetEndEvent(0, 2, 100), result.Events);
        var plans = result.Events.OfType<PlanEvent>().ToList();
        Assert.Equal(["99, 1, 0", "99, 0, 0"], plans.Select(GetCounters));
        Assert.Equal(["Fullscan steps", "Sort operations", "Autoindex inserts", "Virtual machine steps"], plans[0].Statement.Properties.Select(static x => x.Name));
        Assert.All(plans, static x => Assert.NotEqual("0", x.Statement.Properties[3].Value));
    }

    [Fact]
    public async Task ActualChangeIsKept()
    {
        await ExecuteAsync("DELETE FROM t WHERE id > 1; PRAGMA user_version = 5; CREATE TABLE u(a);", PlanMode.Actual);

        Assert.Equal(["1", "1", "5"], await ReadStateAsync());
    }

    [Fact]
    public async Task ReturningStatementHasPlan()
    {
        var result = await ExecuteAsync("DELETE FROM t WHERE id = 1 RETURNING id;", PlanMode.Actual);

        Assert.Equal(["resultSet", "rows", "resultSetEnd", "affected", "plan"], result.Body.Select(static x => x.Split('"')[3]));
        Assert.Equal(4, Assert.Single(result.Events.OfType<PlanEvent>()).Statement.Properties.Count);
    }

    [Fact]
    public async Task CountersOfFullTextSearchAreRead()
    {
        var result = await ExecuteAsync("CREATE VIRTUAL TABLE f USING fts5(a); INSERT INTO f SELECT b FROM t; SELECT count(*) FROM f WHERE f MATCH 'b';", PlanMode.Actual);

        var plans = result.Events.OfType<PlanEvent>().ToList();
        Assert.Equal(["99, 0, 0", "0, 0, 0"], plans.Select(GetCounters));
        Assert.Equal(PlanKind.Function, Assert.Single(plans[1].Statement.Root.Children).Kind);
    }

    [Fact]
    public async Task MissingIndexIsSuggested()
    {
        var plan = Assert.Single((await ExecuteAsync("SELECT * FROM t x JOIN t y ON x.b = y.b UNION ALL SELECT * FROM t x JOIN t y ON x.b = y.b;", PlanMode.Actual)).Events.OfType<PlanEvent>());

        Assert.Equal([new PlanSuggestion("Add an index to 'y' (b=?).", null)], plan.Statement.Suggestions);
        Assert.Equal(new PlanProperty("Autoindex inserts", "198"), plan.Statement.Properties[2]);
    }

    [Fact]
    public async Task IndexOfTemporaryTableIsNotSuggested()
    {
        var plan = Assert.Single((await ExecuteAsync("WITH s AS MATERIALIZED (SELECT b, count(*) AS n FROM t GROUP BY b) SELECT * FROM t LEFT JOIN s ON s.b = t.b;", PlanMode.Estimated)).Events.OfType<PlanEvent>());

        Assert.Contains(plan.Statement.Root.Enumerate(), static x => x.Warnings.Count > 0);
        Assert.Empty(plan.Statement.Suggestions);
    }

    [Theory]
    [InlineData(PlanMode.Estimated)]
    [InlineData(PlanMode.Actual)]
    public async Task ErrorIsReportedOnce(PlanMode mode)
    {
        var result = await ExecuteAsync("SELECT 1;\n/* 日本 */ SELECT x FROM t;\nSELECT 2;", mode);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(new ErrorEvent("1", "no such column: x") { Line = 2, Column = 17 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Single(result.Events.OfType<PlanEvent>());
        Assert.Contains(new MessageEvent(MessageSeverity.Warning, "1 statement was not executed."), result.Events);
    }

    [Fact]
    public async Task ParameterNeedsValueOnlyForExecution()
    {
        const string sql = "SELECT @a;";
        Assert.Single((await ExecuteAsync(sql, PlanMode.Estimated)).Events.OfType<PlanEvent>());

        var result = await ExecuteAsync(sql, PlanMode.Actual);

        Assert.Equal(new ErrorEvent(null, "The parameter '@a' has no value.") { Line = 1, Column = 8 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Empty(result.Events.OfType<PlanEvent>());
    }

    [Fact]
    public async Task FailedStatementHasNoActualPlan()
    {
        var result = await ExecuteAsync("INSERT INTO t(id) VALUES (1);", PlanMode.Actual);

        Assert.Equal("19", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Empty(result.Events.OfType<PlanEvent>());
    }

    [Fact]
    public async Task LargeCompoundHasPlan()
    {
        var result = await ExecuteAsync(String.Join(" UNION ", Enumerable.Range(1, 500).Select(static x => $"SELECT {x}")), PlanMode.Estimated);

        Assert.Equal(500, Assert.Single(result.Events.OfType<PlanEvent>()).Statement.Root.Enumerate().Count(static x => x.Kind == PlanKind.Constant));
    }

    private static string GetCounters(PlanEvent plan) => String.Join(", ", plan.Statement.Properties.Take(3).Select(static x => x.Value));

    private async Task<RequestResult> ExecuteAsync(string sql, PlanMode mode, int maxRows = 0)
    {
        await RequestClient.RunAsync(new SqliteEngine(), RequestClient.CreateRequest($"DROP TABLE IF EXISTS u; DROP TABLE IF EXISTS t; {Setup}", $"{ConnectionString};Mode=ReadWriteCreate")).ConfigureAwait(true);
        return await RequestClient.RunAsync(new SqliteEngine(), RequestClient.CreateRequest(sql, ConnectionString, plan: mode, maxRows: maxRows)).ConfigureAwait(true);
    }

    private async Task<IEnumerable<string?>> ReadStateAsync()
    {
        var result = await RequestClient.RunAsync(new SqliteEngine(), RequestClient.CreateRequest("SELECT count(*) || iif(max(a) > 9, 'changed', '') FROM t; SELECT count(*) FROM sqlite_schema WHERE name = 'u'; PRAGMA user_version;", ConnectionString)).ConfigureAwait(true);
        return result.Events.OfType<RowsEvent>().SelectMany(static x => x.Rows).Select(static x => x[0]);
    }

    private string ConnectionString => $"Data Source={directory.Combine("a.db")}";
}
