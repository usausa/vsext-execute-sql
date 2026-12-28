namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqlServerSessionTests
{
    [Fact]
    public Task ResultsCountsAndMessagesAreInOrder()
    {
        return AssertBodyAsync(
            """
            CREATE TABLE #t (id int);
            INSERT #t VALUES (1), (2);
            SELECT id FROM #t;
            UPDATE #t SET id = 3;
            PRINT 'a';
            SELECT COUNT(*) AS n FROM #t;
            DELETE #t WHERE id = 9;
            """,
            """{"event":"affected","rows":2}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2,"total":2}""",
            """{"event":"affected","rows":2}""",
            """{"event":"message","severity":"info","text":"a"}""",
            """{"event":"resultSet","index":1,"columns":[{"name":"n","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":1,"rows":[["2"]]}""",
            """{"event":"resultSetEnd","index":1,"rows":1,"total":1}""",
            """{"event":"affected","rows":0}""");
    }

    [Fact]
    public Task RowsReturnedFromChangeAreFollowedByCount()
    {
        return AssertBodyAsync(
            "CREATE TABLE #t (id int); INSERT #t VALUES (1), (2); UPDATE #t SET id = 3 OUTPUT inserted.id; DELETE #t OUTPUT deleted.id WHERE id = 9;",
            """{"event":"affected","rows":2}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["3"],["3"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2,"total":2}""",
            """{"event":"affected","rows":2}""",
            """{"event":"resultSet","index":1,"columns":[{"name":"id","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"resultSetEnd","index":1,"rows":0,"total":0}""");
    }

    [Fact]
    public Task CountsAreNotShownWhenTurnedOff()
    {
        return AssertBodyAsync(
            "SET NOCOUNT ON; CREATE TABLE #t (id int); INSERT #t VALUES (1); SELECT id FROM #t; SET NOCOUNT OFF; UPDATE #t SET id = 2;",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["1"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""",
            """{"event":"affected","rows":1}""");
    }

    [Fact]
    public Task ChangeOfDatabaseIsNotShown()
    {
        return AssertBodyAsync("USE tempdb; SET LANGUAGE us_english;");
    }

    [Fact]
    public async Task AllRowsAreCounted()
    {
        var result = await SqlServerClient.RunAsync("SELECT TOP 100000 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS n FROM sys.all_columns a CROSS JOIN sys.all_columns b; SELECT 1;");

        Assert.Equal(Enumerable.Range(1, 100000), result.Events.OfType<RowsEvent>().Where(static x => x.Index == 0).SelectMany(static x => x.Rows).Select(static x => Int32.Parse(x[0]!, CultureInfo.InvariantCulture)));
        Assert.Equal([new ResultSetEndEvent(0, 100000, 100000), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.Empty(result.Events.OfType<AffectedEvent>());
    }

    [Fact]
    public Task CountOfLimitedResultIsNotShownAsChange()
    {
        return AssertBodyAsync(
            "CREATE TABLE #t (id int); INSERT #t VALUES (1), (2), (3); SELECT id FROM #t; UPDATE #t SET id = 4;",
            2,
            """{"event":"affected","rows":3}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2}""",
            """{"event":"affected","rows":3}""");
    }

    [Fact]
    public async Task ErrorsHaveLineInSource()
    {
        var result = await SqlServerClient.RunAsync("SELECT 1\r\nGO\r\n\r\nPRINT 'a'\r\nSELECT 1 / 0\r\nPRINT 'b'\r\nSELECT * FROM missing\r\nGO\r\nSELECT 1");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("8134", 5, null), ("208", 7, null)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line, x.Column)));
        Assert.Equal(["a", "b", "1 batch was not executed."], result.Events.OfType<MessageEvent>().Select(static x => x.Text));
    }

    [Fact]
    public Task RowsBeforeErrorAreWritten()
    {
        return AssertBodyAsync(
            "SELECT 10 / (5 - n) AS x FROM (VALUES (1), (3), (5), (6)) t(n);",
            """{"event":"resultSet","index":0,"columns":[{"name":"x","type":"int","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["2"],["5"]]}""",
            """{"event":"error","code":"8134","text":"Divide by zero error encountered.","line":1}""",
            """{"event":"resultSetEnd","index":0,"rows":2}""");
    }

    [Fact]
    public async Task ErrorInProcedureHasNameAndLine()
    {
        var result = await SqlServerClient.RunAsync("CREATE PROCEDURE #p AS\nSELECT 1\nSELECT 1 / 0\nGO\n\nEXEC #p");

        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal(new ErrorEvent("8134", "Divide by zero error encountered. (procedure '#p', line 3)") { Line = 6, Column = 1 }, error);
    }

    [Fact]
    public async Task ErrorInDefinitionHasLineInSource()
    {
        var result = await SqlServerClient.RunAsync("SELECT 1\nGO\nCREATE PROCEDURE #p AS\nSELECT 1 +\nGO");

        Assert.Equal(4, Assert.Single(result.Events.OfType<ErrorEvent>()).Line);
    }

    [Theory]
    [InlineData("BEGIN TRAN; SELECT 1;", true)]
    [InlineData("SET XACT_ABORT OFF; BEGIN TRAN; SELECT 1 / 0;", true)]
    [InlineData("BEGIN TRAN; SELECT 1; COMMIT;", false)]
    [InlineData("BEGIN TRAN; SELECT 1;\nGO\nSET NOEXEC ON;", false)]
    public async Task OpenTransactionIsRolledBack(string sql, bool isRolledBack)
    {
        var result = await SqlServerClient.RunAsync(sql);

        Assert.Equal(isRolledBack, result.Events.OfType<MessageEvent>().Any(static x => x.Text.StartsWith("The transaction was rolled back", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task LostConnectionIsShown()
    {
        var result = await SqlServerClient.RunAsync("RAISERROR('a', 20, 1) WITH LOG;\nGO\nSELECT 1;", continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Events, static x => x is ErrorEvent { Line: 1 });
        Assert.Contains(result.Events, static x => x is ErrorEvent { Line: 3 });
        Assert.Empty(result.Events.OfType<ResultSetEvent>());
    }

    [Fact]
    public async Task ExecutionEndsAtTimeout()
    {
        var result = await SqlServerClient.RunAsync("WAITFOR DELAY '00:00:20';", commandTimeout: 1);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("-2", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
    }

    [Fact]
    public async Task ClosedInputCancelsExecution()
    {
        var input = new RequestInput();

        var result = await SqlServerClient.RunAsync(
            "SELECT 1; RAISERROR('a', 0, 1) WITH NOWAIT; WAITFOR DELAY '00:00:20'; SELECT 2;",
            input: input,
            written: x =>
            {
                if (x.Contains("\"text\":\"a\"", StringComparison.Ordinal))
                {
                    input.Close();
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Single(result.Events.OfType<ResultSetEvent>());
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public Task BatchIsRepeated()
    {
        return AssertBodyAsync(
            "PRINT 'a'\nGO 3",
            """{"event":"message","severity":"info","text":"a"}""",
            """{"event":"message","severity":"info","text":"a"}""",
            """{"event":"message","severity":"info","text":"a"}""");
    }

    private static Task AssertBodyAsync(string sql, params string[] body) => AssertBodyAsync(sql, 0, body);

    private static async Task AssertBodyAsync(string sql, int maxRows, params string[] body)
    {
        Assert.Equal(body, (await SqlServerClient.RunAsync(sql, maxRows: maxRows).ConfigureAwait(true)).Body);
    }
}
