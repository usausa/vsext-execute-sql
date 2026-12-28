namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqlServerSessionTests
{
    private const string Numbers = "SELECT TOP 200000 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS n FROM sys.all_columns a CROSS JOIN sys.all_columns b;";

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
            """{"event":"resultSetEnd","index":0,"rows":2,"total":3}""",
            """{"event":"affected","rows":3}""");
    }

    [Fact]
    public async Task LimitedSelectIsStopped()
    {
        var result = await SqlServerClient.RunAsync($"{Numbers}\nGO\nSELECT 1 AS a;", maxRows: 2);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([new ResultSetEndEvent(0, 2, null), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.DoesNotContain(result.Events, static x => x is ErrorEvent or MessageEvent or AffectedEvent);
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(3, 3L)]
    [InlineData(4, 3L)]
    public async Task ResultWithinLimitHasTotal(int maxRows, long? total)
    {
        var result = await SqlServerClient.RunAsync("SELECT n FROM (VALUES (1), (2), (3)) t(n);", maxRows: maxRows);

        Assert.Equal(new ResultSetEndEvent(0, Math.Min(maxRows, 3), total), Assert.Single(result.Events.OfType<ResultSetEndEvent>()));
    }

    [Fact]
    public async Task ChangesAreKeptWhenRowsAreLimited()
    {
        var result = await SqlServerClient.RunAsync(
            $"""
            SET XACT_ABORT ON;
            CREATE TABLE #t (id int);
            GO
            BEGIN TRAN;
            INSERT #t VALUES (1);
            GO
            {Numbers}
            GO
            INSERT #t VALUES (2);
            COMMIT;
            GO
            INSERT #t OUTPUT inserted.id SELECT TOP 100000 3 FROM sys.all_columns a CROSS JOIN sys.all_columns b;
            {Numbers}
            DELETE TOP (10) #t WHERE id = 3;
            GO
            SELECT id, COUNT(*) AS n FROM #t GROUP BY id ORDER BY id;
            """,
            maxRows: 3);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            [new ResultSetEndEvent(0, 3, 200000), new ResultSetEndEvent(1, 3, 100000), new ResultSetEndEvent(2, 3, 200000), new ResultSetEndEvent(3, 3, 3)],
            result.Events.OfType<ResultSetEndEvent>());
        Assert.Equal([["1", "1"], ["2", "1"], ["3", "99990"]], result.Events.OfType<RowsEvent>().Where(static x => x.Index == 3).SelectMany(static x => x.Rows));
    }

    [Fact]
    public async Task RowCountOfLimitedSelectIsKept()
    {
        var result = await SqlServerClient.RunAsync($"{Numbers}\nGO\nSELECT @@ROWCOUNT AS n;", maxRows: 1);

        Assert.Equal([["200000"]], result.Events.OfType<RowsEvent>().Last().Rows);
    }

    [Fact]
    public async Task ErrorAfterLimitIsShown()
    {
        var result = await SqlServerClient.RunAsync("SELECT 10 / (5 - n) AS x FROM (VALUES (1), (3), (4), (5)) t(n); PRINT 'a';", maxRows: 1);

        Assert.Equal("8134", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Equal(new ResultSetEndEvent(0, 1, null), Assert.Single(result.Events.OfType<ResultSetEndEvent>()));
        Assert.Equal("a", Assert.Single(result.Events.OfType<MessageEvent>()).Text);
    }

    [Theory]
    [InlineData("FOR JSON PATH", "JSON_F52E2B61-18A1-11d1-B105-00805F49916B", """[{"n":1}""", """{"n":5000}]""")]
    [InlineData("FOR XML PATH('a')", "XML_F52E2B61-18A1-11d1-B105-00805F49916B", "<a><n>1</n></a>", "<a><n>5000</n></a>")]
    public async Task DividedDocumentIsJoined(string clause, string name, string start, string end)
    {
        var result = await SqlServerClient.RunAsync($"SELECT TOP 5000 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS n FROM sys.all_columns ORDER BY n {clause}; SELECT 1;", maxRows: 1);

        Assert.Equal(name, Assert.Single(result.Events.OfType<ResultSetEvent>().First().Columns).Name);
        var text = Assert.Single(Assert.Single(result.Events.OfType<RowsEvent>(), static x => x.Index == 0).Rows)[0];
        Assert.StartsWith(start, text, StringComparison.Ordinal);
        Assert.EndsWith(end, text, StringComparison.Ordinal);
        Assert.Equal([new ResultSetEndEvent(0, 1, 1), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.Empty(result.Events.OfType<AffectedEvent>());
    }

    [Fact]
    public async Task JoinedDocumentIsCut()
    {
        var result = await SqlServerClient.RunAsync("SELECT TOP 5000 1 AS n FROM sys.all_columns FOR JSON PATH;", maxCellLength: 10);

        var rows = Assert.Single(result.Events.OfType<RowsEvent>());
        Assert.Equal(["""[{"n":1},{"""], Assert.Single(rows.Rows));
        Assert.Equal([new CutCell(0, 0, 40001)], rows.Cut);
    }

    [Fact]
    public async Task EmptyDocumentHasNoRow()
    {
        var result = await SqlServerClient.RunAsync("SELECT 1 AS n WHERE 1 = 0 FOR JSON PATH;");

        Assert.Empty(result.Events.OfType<RowsEvent>());
        Assert.Equal(new ResultSetEndEvent(0, 0, 0), Assert.Single(result.Events.OfType<ResultSetEndEvent>()));
    }

    [Fact]
    public async Task DocumentWithErrorHasNoTotal()
    {
        var result = await SqlServerClient.RunAsync("SELECT 10 / (3000 - n) AS x FROM (SELECT TOP 5000 ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS n FROM sys.all_columns) t FOR JSON PATH;");

        Assert.Equal("8134", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Null(Assert.Single(result.Events.OfType<ResultSetEndEvent>()).Total);
    }

    [Fact]
    public async Task DocumentAfterErrorHasTotal()
    {
        var result = await SqlServerClient.RunAsync("SELECT 1 / 0 AS x; SELECT 1 AS n FOR JSON PATH;");

        Assert.Equal([new ResultSetEndEvent(0, 0, null), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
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

    [Theory]
    [InlineData("SELECT a.object_id FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c;", 0)]
    [InlineData("SELECT a.object_id FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c; PRINT 'b';", 1)]
    [InlineData("SELECT a.object_id AS n FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c FOR JSON PATH;", 0)]
    [InlineData("SELECT COUNT_BIG(*) FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c WHERE a.name + b.name <> c.name;", 0)]
    [InlineData("CREATE TABLE #t (id int); INSERT #t SELECT a.object_id FROM sys.all_columns a CROSS JOIN sys.all_columns b CROSS JOIN sys.all_columns c;", 0, "The statement has been terminated.")]
    [InlineData("WAITFOR DELAY '00:01:00';", 0)]
    public async Task RunningStatementIsCanceled(string sql, int maxRows, params string[] messages)
    {
        var input = new RequestInput();
        var timer = new Timer(_ => input.Close(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        await using var timerScope = timer.ConfigureAwait(true);

        var result = await SqlServerClient.RunAsync(
            $"BEGIN TRAN; RAISERROR('a', 0, 1) WITH NOWAIT;\nGO\n{sql}\nGO\nPRINT 'c';",
            commandTimeout: 0,
            maxRows: maxRows,
            input: input,
            written: x =>
            {
                if (x.Contains("\"text\":\"a\"", StringComparison.Ordinal))
                {
                    timer.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan);
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal(["a", .. messages, "1 batch was not executed.", "The transaction was rolled back because it was not committed."], result.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.All(result.Events.OfType<ResultSetEndEvent>(), static x => Assert.Null(x.Total));
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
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
