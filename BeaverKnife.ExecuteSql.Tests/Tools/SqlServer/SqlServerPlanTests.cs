namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqlServerPlanTests : IClassFixture<SqlServerPlanDatabase>
{
    private const string Denied = "SHOWPLAN permission denied in database '";

    [Fact]
    public async Task EstimatedPlanIsRead()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("-- a\nSELECT x.b FROM t x WHERE x.a = 5 ORDER BY x.b DESC; PRINT 'a'; UPDATE t SET b = 'x' WHERE id = 1;", PlanMode.Estimated);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["plan", "plan"], GetEvents(result));
        var plans = GetPlans(result);
        Assert.Equal(["SELECT x.b FROM t x WHERE x.a = 5 ORDER BY x.b DESC", "UPDATE t SET b = 'x' WHERE id = 1"], plans.Select(static x => x.Statement.Text));
        Assert.Equal(["SELECT", "UPDATE"], plans.Select(static x => x.Statement.Type));
        Assert.All(plans, static x => Assert.Equal((PlanMode.Estimated, true, null), (x.Mode, x.Statement.Cost > 0, x.Statement.ElapsedMs)));
        Assert.All(plans, static x => Assert.Single(new SqlServerPlanReader(x.Raw, string.Empty).Read(PlanMode.Estimated)));
        var operators = plans[0].Statement.Root.Enumerate().ToList();
        Assert.Equal(["Sort", "Nested Loops", "Index Seek", "Key Lookup"], operators.Select(static x => x.Name));
        Assert.Equal(["x.b DESC", null, "a=(5)", "id=x.id"], operators.Select(static x => x.Condition));
        Assert.Equal(new PlanObject { Schema = "dbo", Table = "t", Index = "ix_a", Alias = "x" }, operators[2].Target);
        Assert.Equal((2, 2, 1), (operators[2].EstimatedRows, operators[3].EstimatedRows, operators[3].Properties.Count(static x => x.Name == "EstimateRewinds")));
        Assert.All(operators, static x => Assert.Null(x.ActualRows));
    }

    [Theory]
    [InlineData("UPDATE t SET a = 1000;")]
    [InlineData("CREATE TABLE v (id int);")]
    [InlineData("EXEC p 1;")]
    [InlineData("SET SHOWPLAN_XML OFF\nGO\nUPDATE t SET a = 1000;")]
    [InlineData("SET SHOWPLAN_XML OFF\nGO\nCREATE TABLE v (id int);\nGO 2")]
    [InlineData("SET SHOWPLAN_TEXT ON\nGO\nSET SHOWPLAN_XML OFF\nGO\nSET SHOWPLAN_TEXT OFF\nGO\nUPDATE t SET a = 1000;")]
    [InlineData("SET NOEXEC ON\nGO\nSET SHOWPLAN_XML OFF\nGO\nSET NOEXEC OFF\nGO\nUPDATE t SET a = 1000;")]
    [InlineData("SET PARSEONLY ON\nGO\nSET SHOWPLAN_XML OFF\nGO\nSET PARSEONLY OFF\nGO\nUPDATE t SET a = 1000;")]
    [InlineData("SET SHOWPLAN_XML OFF; UPDATE t SET a = 1000;")]
    [InlineData("USE master\nGO\nUSE tempdb\nGO\nCREATE TABLE ##execute_sql (id int);")]
    public async Task EstimatedChangeIsNotExecuted(string sql)
    {
        var database = await GetDatabaseAsync();
        const string State = "SELECT CONCAT(COUNT(*), ' ', MAX(a), ' ', COUNT(CASE b WHEN 'p' THEN 1 END), OBJECT_ID('v'), OBJECT_ID('tempdb..##execute_sql')) FROM t;";
        var expected = (await database.RunAsync(State, PlanMode.None)).Body;

        await database.RunAsync(sql, PlanMode.Estimated, continueOnError: true);

        Assert.Equal(expected, (await database.RunAsync(State, PlanMode.None)).Body);
    }

    [Fact]
    public async Task DatabaseIsChangedForEstimatedPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync($"USE [{database.OtherName.Replace("]", "]]", StringComparison.Ordinal)}]\nGO\nSELECT id FROM u;\nGO\nUSE tempdb; USE [{database.OtherName.Replace("]", "]]", StringComparison.Ordinal)}]\nGO\nSELECT id FROM u;", PlanMode.Estimated);

        Assert.Equal(["plan", "plan"], GetEvents(result));
        Assert.All(GetPlans(result), static x => Assert.Equal("u", x.Statement.Root.Target?.Table));
    }

    [Fact]
    public async Task ActualPlanFollowsStatement()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(
            "SELECT id FROM t WHERE id > 1000; UPDATE t SET c = 'd' WHERE id = 1; PRINT 'a'; SET NOCOUNT ON; SELECT TOP 2 id FROM t ORDER BY id FOR JSON AUTO; DECLARE @a int = 1; SELECT @a; SET NOCOUNT OFF; UPDATE t SET c = 'e' WHERE id IN (1, 2);",
            PlanMode.Actual,
            maxRows: 3);

        Assert.Equal(
            ["resultSet", "rows", "resultSetEnd", "plan", "affected", "plan", "message", "resultSet", "rows", "resultSetEnd", "plan", "resultSet", "rows", "resultSetEnd", "affected", "plan"],
            GetEvents(result));
        Assert.Contains(new ResultSetEndEvent(0, 3, 1000), result.Events);
        Assert.Equal([1, 2], result.Events.OfType<AffectedEvent>().Select(static x => x.Rows));
        var statement = GetPlans(result)[0].Statement;
        Assert.NotNull(statement.ElapsedMs);
        Assert.Equal((1000, 1), (statement.Root.ActualRows, statement.Root.Loops));
        Assert.True(statement.Root.LogicalReads > 0);
        Assert.Equal("""{"event":"rows","index":0,"rows":[["e"]]}""", (await database.RunAsync("SELECT RTRIM(c) FROM t WHERE id = 1;", PlanMode.None)).Body.ElementAt(1));
    }

    [Fact]
    public async Task LimitedResultHasPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT id FROM t;", PlanMode.Actual, maxRows: 3);

        Assert.Equal(["resultSet", "rows", "resultSetEnd", "plan"], GetEvents(result));
        Assert.Contains(new ResultSetEndEvent(0, 3, 2000), result.Events);
    }

    [Fact]
    public async Task PlanRequestedBySqlIsResult()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SET STATISTICS XML ON;\nGO\nSELECT id FROM t WHERE id = 1;", PlanMode.None);

        Assert.Equal(["resultSet", "rows", "resultSetEnd", "resultSet", "rows", "resultSetEnd"], GetEvents(result));
        Assert.Equal("Microsoft SQL Server 2005 XML Showplan", result.Events.OfType<ResultSetEvent>().Last().Columns[0].Name);
    }

    [Fact]
    public async Task StatementsInProcedureHavePlans()
    {
        var database = await GetDatabaseAsync();
        const string Sql = "EXEC p 1;\nGO\nEXEC p 2;";
        string[] expected = ["UPDATE t SET b = 'p' WHERE id = @a", "SELECT COUNT(*) AS n FROM t WHERE a = @a"];

        var estimated = GetPlans(await database.RunAsync(Sql, PlanMode.Estimated));
        var actual = GetPlans(await database.RunAsync(Sql, PlanMode.Actual));

        Assert.Equal([$"CREATE PROCEDURE p @a int AS {expected[0]}", expected[1], $"CREATE PROCEDURE p @a int AS {expected[0]}", expected[1]], estimated.Select(static x => x.Statement.Text));
        Assert.Equal([.. expected, .. expected], actual.Select(static x => x.Statement.Text));
        Assert.Contains(new PlanProperty("@a", "(2) (compiled for (1))"), actual[^1].Statement.Properties);
    }

    [Fact]
    public async Task SuggestedIndexCanBeCreated()
    {
        var database = await GetDatabaseAsync();
        var other = $"[{database.OtherName.Replace("]", "]]", StringComparison.Ordinal)}]";
        const string Rows = "SELECT TOP 20000 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS [k ]]1], x.column_id AS v, REPLICATE('x', 80) AS c";
        var tables = new[] { "[s ]]1]", "#s", "##execute_sql_s", $"{other}.dbo.s" };
        foreach (var table in tables)
        {
            var setup = $"{Rows} INTO {table} FROM sys.all_columns x CROSS JOIN sys.objects y;";
            var result = await database.RunAsync($"{setup}\nGO\nSELECT x.v, COUNT(*) FROM {table} x JOIN sys.objects y ON y.object_id <> x.v WHERE x.[k ]]1] = 5 GROUP BY x.v;", PlanMode.Actual);
            var suggestion = Assert.Single(GetPlans(result)[^1].Statement.Suggestions);
            var isTemporary = table.StartsWith('#');

            var created = await database.RunAsync($"{(isTemporary ? setup : string.Empty)}\nGO\n{suggestion.Sql}\nGO\nDROP TABLE {table};", PlanMode.None);

            Assert.Equal(0, created.ExitCode);
        }
    }

    [Theory]
    [InlineData("CREATE TABLE #t (id int); PRINT 'a';", PlanMode.Estimated)]
    [InlineData("SET STATISTICS XML OFF;\nGO\nSELECT id FROM t WHERE id = 1;", PlanMode.Actual)]
    [InlineData("DECLARE @a int = 1; SET @a = 2;", PlanMode.Actual)]
    public async Task MissingPlanIsShown(string sql, PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync(sql, mode);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(new MessageEvent(MessageSeverity.Info, "There is no execution plan for the SQL."), result.Events[^2]);
    }

    [Fact]
    public async Task EmptyResultIsShownWithPlan()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT id FROM t WHERE id = -1; SELECT id FROM t WHERE id = 1 / 0;", PlanMode.Actual);

        Assert.Equal(["resultSet", "resultSetEnd", "plan", "error"], GetEvents(result));
        Assert.Contains(new ResultSetEndEvent(0, 0, 0), result.Events);
    }

    [Fact]
    public async Task ErrorOfEstimatedPlanIsShown()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunAsync("SELECT 1;\nGO\nSELECT x FROM t;", PlanMode.Estimated);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(new ErrorEvent("207", "Invalid column name 'x'.") { Line = 3 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
    }

    [Fact]
    public async Task RemainingTransactionIsRolledBack()
    {
        var database = await GetDatabaseAsync();
        var actual = await database.RunAsync("BEGIN TRAN; UPDATE t SET a = 2000 WHERE id = 3;", PlanMode.Actual);
        var estimated = await database.RunAsync("BEGIN TRAN; UPDATE t SET a = 2000 WHERE id = 3;", PlanMode.Estimated);

        Assert.Equal(["The transaction was rolled back because it was not committed."], actual.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.Empty(estimated.Events.OfType<MessageEvent>());
    }

    [Theory]
    [InlineData("SELECT COUNT(*) AS n FROM t WHERE id = 5;", "resultSet", "rows", "resultSetEnd")]
    [InlineData("UPDATE t SET c = 'f' WHERE id = 5; UPDATE t SET c = 'g' WHERE id = 5;", "affected", "affected")]
    public async Task StatementIsExecutedWithoutPlan(string sql, params string[] events)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunWithoutPermissionAsync(sql, PlanMode.Actual);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["start", "confirm", "start", .. events, "end"], result.Events.Select(GetName));
        var confirm = Assert.Single(result.Events.OfType<ConfirmEvent>());
        Assert.Equal(ConfirmReason.PlanRefused, confirm.Reason);
        Assert.StartsWith(Denied, confirm.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefusedStatementIsNotExecuted()
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunWithoutPermissionAsync("UPDATE t SET a = 3000 WHERE id = 6;", PlanMode.Actual, answer: false);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["start", "confirm", "end"], result.Events.Select(GetName));
        Assert.Equal("""{"event":"rows","index":0,"rows":[["6"]]}""", (await database.RunAsync("SELECT a FROM t WHERE id = 6;", PlanMode.None)).Body.ElementAt(1));
    }

    [Theory]
    [InlineData("CREATE TABLE w1 (id int); DROP TABLE w1; SELECT id FROM t;", PlanMode.Actual)]
    [InlineData("SELECT id FROM [{0}]..u;\nGO\nSELECT id FROM t;", PlanMode.Actual)]
    [InlineData("SET STATISTICS XML OFF;\nGO\nUPDATE t SET c = 'h' WHERE id = 7;\nGO\nSET STATISTICS XML ON;\nGO\nSELECT id FROM t;", PlanMode.Actual)]
    [InlineData("SELECT id FROM t;", PlanMode.Estimated)]
    public async Task RefusedPlanIsError(string sql, PlanMode mode)
    {
        var database = await GetDatabaseAsync();
        var result = await database.RunWithoutPermissionAsync(sql.Replace("{0}", database.OtherName.Replace("]", "]]", StringComparison.Ordinal), StringComparison.Ordinal), mode);

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Events.OfType<ConfirmEvent>());
        var error = Assert.IsType<ErrorEvent>(result.Events[^2]);
        Assert.Equal("262", error.Code);
        Assert.StartsWith(Denied, error.Text, StringComparison.Ordinal);
    }

    private static Task<SqlServerPlanDatabase> GetDatabaseAsync() => SharedFixture.GetAsync<SqlServerPlanDatabase>();

    private static List<PlanEvent> GetPlans(RequestResult result) => result.Events.OfType<PlanEvent>().ToList();

    private static IEnumerable<string> GetEvents(RequestResult result) => result.Events.Select(GetName).Where(static x => x is not ("start" or "end"));

    private static string GetName(ExecutionEvent value)
    {
        var name = value.GetType().Name;
        return Char.ToLowerInvariant(name[0]) + name[1..^"Event".Length];
    }
}
