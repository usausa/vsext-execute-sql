namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqliteSessionTests
{
    private const string Numbers = "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 50000000)";

    [Fact]
    public Task ValuesAreWrittenAsSqliteText()
    {
        return AssertBodyAsync(
            """
            CREATE TABLE t(a, b);
            INSERT INTO t VALUES (9223372036854775807, 1.0), (1e300, -0.0), (9e999, 0.1), ('', '日本😀'), (x'', x'00FF'), (NULL, char(97, 0, 98));
            SELECT * FROM t;
            """,
            """{"event":"affected","rows":6,"statement":"INSERT"}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number","nullable":true},{"name":"b","type":"REAL","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["9223372036854775807","1.0"],["1.0e+300","0.0"],["Inf","0.1"],["","日本\uD83D\uDE00"],["0x","0x00FF"],[null,"a\u0000b"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":6,"total":6}""");
    }

    [Fact]
    public Task ResultsAreNumbered()
    {
        return AssertBodyAsync(
            "SELECT 1 AS a; SELECT 2 AS b;",
            """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["1"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""",
            """{"event":"resultSet","index":1,"columns":[{"name":"b","type":"INTEGER","kind":"number"}]}""",
            """{"event":"rows","index":1,"rows":[["2"]]}""",
            """{"event":"resultSetEnd","index":1,"rows":1,"total":1}""");
    }

    [Fact]
    public Task ColumnsAreDescribed()
    {
        return AssertBodyAsync(
            """
            CREATE TABLE t(id INTEGER PRIMARY KEY, name TEXT NOT NULL, price DECIMAL(10,2), created DATETIME);
            CREATE TABLE u(a INTEGER, b TEXT, PRIMARY KEY(a, b)) WITHOUT ROWID;
            CREATE VIEW v AS SELECT name AS title FROM t;
            INSERT INTO t VALUES (1, 'a', NULL, '2026-12-25');
            SELECT t.*, v.title, u.a, 1 + 1 AS n, 1.5, 'x' || 'y' "a b", x'01' AS "a b", NULL AS z FROM t LEFT JOIN v LEFT JOIN u;
            """,
            """{"event":"affected","rows":1,"statement":"INSERT"}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"INTEGER","kind":"number"},{"name":"name","type":"TEXT","kind":"text","nullable":false},{"name":"price","type":"DECIMAL(10,2)","kind":"number","nullable":true},{"name":"created","type":"DATETIME","kind":"text","nullable":true},{"name":"title","type":"TEXT","kind":"text","nullable":false},{"name":"a","type":"INTEGER","kind":"number","nullable":false},{"name":"n","type":"INTEGER","kind":"number"},{"name":"1.5","type":"REAL","kind":"number"},{"name":"a b","type":"TEXT","kind":"text"},{"name":"a b","type":"BLOB","kind":"text"},{"name":"z","type":"","kind":"text"}]}""",
            """{"event":"rows","index":0,"rows":[["1","a",null,"2026-12-25","a",null,"2","1.5","xy","0x01",null]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""");
    }

    [Fact]
    public Task NullableIsNotWrittenWithoutTableDefinition()
    {
        return AssertBodyAsync(
            "SELECT key FROM json_each('[1]');",
            """{"event":"resultSet","index":0,"columns":[{"name":"key","type":"INTEGER","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["0"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""");
    }

    [Theory]
    [InlineData("INTEGER", "number")]
    [InlineData("REAL", "number")]
    [InlineData("float", "number")]
    [InlineData("DOUBLE", "number")]
    [InlineData("NUMERIC", "number")]
    [InlineData("decimal(5,2)", "number")]
    [InlineData("TEXT", "text")]
    [InlineData("DATETIME", "text")]
    [InlineData("BLOB", "text")]
    public Task EmptyResultIsDescribedByDeclaredType(string type, string kind)
    {
        return AssertBodyAsync(
            $"CREATE TABLE t(a {type}); SELECT a FROM t;",
            $$"""{"event":"resultSet","index":0,"columns":[{"name":"a","type":"{{type}}","kind":"{{kind}}","nullable":true}]}""",
            """{"event":"resultSetEnd","index":0,"rows":0,"total":0}""");
    }

    [Fact]
    public Task ChangedRowsAreCounted()
    {
        return AssertBodyAsync(
            """
            CREATE TABLE t(a INTEGER);
            CREATE TABLE log(a INTEGER);
            CREATE TRIGGER r AFTER INSERT ON t BEGIN INSERT INTO log VALUES (NEW.a); INSERT INTO log VALUES (NEW.a); END;
            INSERT INTO t VALUES (1), (2), (3);
            WITH x AS (SELECT 1 AS a) UPDATE t SET a = 9 WHERE a IN (SELECT a FROM x);
            replace into log values (1);
            DELETE FROM t WHERE a = 5;
            PRAGMA user_version = 3;
            CREATE TEMP TABLE s(a);
            INSERT INTO s VALUES (1), (2);
            BEGIN;
            DELETE FROM log;
            COMMIT;
            """,
            """{"event":"affected","rows":3,"statement":"INSERT"}""",
            """{"event":"affected","rows":1,"statement":"UPDATE"}""",
            """{"event":"affected","rows":1,"statement":"REPLACE"}""",
            """{"event":"affected","rows":0,"statement":"DELETE"}""",
            """{"event":"affected","rows":2,"statement":"INSERT"}""",
            """{"event":"affected","rows":7,"statement":"DELETE"}""");
    }

    [Theory]
    [InlineData(1, """{"event":"rows","index":0,"rows":[["1"]]}""")]
    [InlineData(2, null)]
    public Task ReturnedRowsAreWrittenBeforeCount(int id, string? rows)
    {
        var count = rows is null ? 0 : 1;
        return AssertBodyAsync(
            $"CREATE TABLE t(id INTEGER); INSERT INTO t VALUES (1); UPDATE t SET id = 1 WHERE id = {id} RETURNING id;",
            [
                """{"event":"affected","rows":1,"statement":"INSERT"}""",
                """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"INTEGER","kind":"number","nullable":true}]}""",
                .. rows is null ? Array.Empty<string>() : [rows],
                $$"""{"event":"resultSetEnd","index":0,"rows":{{count}},"total":{{count}}}""",
                $$"""{"event":"affected","rows":{{count}},"statement":"UPDATE"}"""
            ]);
    }

    [Theory]
    [InlineData("SELECT 1;\r\n  SELCT 2;", "1", "near \\\"SELCT\\\": syntax error", 2, 3)]
    [InlineData("-- 日本\nSELECT '日本😀', x;", "1", "no such column: x", 2, 16)]
    [InlineData("SELECT * FROM;", "1", "near \\\";\\\": syntax error", 1, 14)]
    [InlineData("SELECT 'a;", "1", "unrecognized token: \\\"'a;\\\"", 1, 8)]
    [InlineData("SELECT 1;\n\n -- a\n SELECT (1", "1", "incomplete input", 4, 2)]
    [InlineData("SELECT 1;\n SELECT *\n FROM missing;", "1", "no such table: missing", 2, 2)]
    [InlineData("CREATE TABLE t(a UNIQUE);\nINSERT INTO t VALUES (1), (1);", "19", "UNIQUE constraint failed: t.a", 2, 1)]
    public async Task ErrorHasPosition(string sql, string code, string text, int line, int column)
    {
        var result = await ExecuteAsync(sql);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal($$"""{"event":"error","code":"{{code}}","text":"{{text}}","line":{{line}},"column":{{column}}}""", result.Body.Last());
    }

    [Theory]
    [InlineData("SELECT ':a', /* @b */ @id, ?;", "@id", 23)]
    [InlineData("SELECT ?, @id;", "?", 8)]
    public async Task ParameterHasNoValue(string sql, string name, int column)
    {
        var result = await ExecuteAsync(sql);

        Assert.Equal([$$"""{"event":"error","text":"The parameter '{{name}}' has no value.","line":1,"column":{{column}}}"""], result.Body);
    }

    [Fact]
    public Task RowsBeforeErrorAreWritten()
    {
        return AssertBodyAsync(
            "SELECT abs(column1) AS a FROM (VALUES (1), (-9223372036854775807 - 1), (3)); SELECT 2;",
            """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["1"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1}""",
            """{"event":"error","code":"1","text":"integer overflow","line":1,"column":1}""",
            """{"event":"message","severity":"warning","text":"1 statement was not executed."}""");
    }

    [Fact]
    public async Task EachResultIsLimited()
    {
        var result = await ExecuteAsync("SELECT column1 AS a FROM (VALUES (1), (2), (3)); SELECT column1 AS a FROM (VALUES (4), (5));", maxRows: 2);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            [
                """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number"}]}""",
                """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
                """{"event":"resultSetEnd","index":0,"rows":2}""",
                """{"event":"resultSet","index":1,"columns":[{"name":"a","type":"INTEGER","kind":"number"}]}""",
                """{"event":"rows","index":1,"rows":[["4"],["5"]]}""",
                """{"event":"resultSetEnd","index":1,"rows":2,"total":2}"""
            ],
            result.Body);
    }

    [Fact]
    public async Task UpdateIsCompletedWhenReturnedRowsAreLimited()
    {
        using var directory = new TempDirectory();
        var connectionString = $"Data Source={directory.Combine("a.db")}";
        await ExecuteAsync($"CREATE TABLE t(a INTEGER); {Numbers} INSERT INTO t SELECT 0 FROM n LIMIT 1000;", $"{connectionString};Mode=ReadWriteCreate");

        var result = await ExecuteAsync("UPDATE t SET a = 1 RETURNING a;", connectionString, maxRows: 1);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            [
                """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number","nullable":true}]}""",
                """{"event":"rows","index":0,"rows":[["1"]]}""",
                """{"event":"resultSetEnd","index":0,"rows":1}""",
                """{"event":"affected","rows":1000,"statement":"UPDATE"}"""
            ],
            result.Body);
        Assert.Contains("""{"event":"rows","index":0,"rows":[["1000"]]}""", (await ExecuteAsync("SELECT sum(a) FROM t;", connectionString)).Body);
    }

    [Theory]
    [InlineData("'abcde'", 0, "abcde", null)]
    [InlineData("'abcde'", 5, "abcde", null)]
    [InlineData("'abcde'", 4, "abcd", 5L)]
    [InlineData("'日本語'", 3, "日本語", null)]
    [InlineData("'日本語'", 2, "日本", 3L)]
    [InlineData("'a😀b'", 4, "a😀b", null)]
    [InlineData("'a😀b'", 3, "a😀", 4L)]
    [InlineData("'a😀b'", 2, "a", 4L)]
    [InlineData("'😀'", 1, "", 2L)]
    [InlineData("''", 1, "", null)]
    [InlineData("NULL", 1, null, null)]
    [InlineData("char(97, 0, 98)", 2, "a\0", 3L)]
    [InlineData("CAST(x'61FF62' AS TEXT)", 2, "a\uFFFD", 3L)]
    [InlineData("1234567890", 10, "1234567890", null)]
    [InlineData("1234567890", 4, "1234", 10L)]
    [InlineData("1.5", 2, "1.", 3L)]
    [InlineData("x'00FF'", 6, "0x00FF", null)]
    [InlineData("x'00FF'", 5, "0x00F", 6L)]
    [InlineData("x'00FF'", 4, "0x00", 6L)]
    [InlineData("x'00FF'", 1, "0", 6L)]
    [InlineData("x''", 1, "0", 2L)]
    [InlineData("zeroblob(100000)", 3, "0x0", 200002L)]
    public async Task LongValueIsCut(string value, int maxCellLength, string? expected, long? length)
    {
        var result = await ExecuteAsync($"SELECT 'a', {value};", maxCellLength: maxCellLength);

        var rows = Assert.Single(result.Events.OfType<RowsEvent>());
        Assert.Equal(["a", expected], Assert.Single(rows.Rows));
        Assert.Equal(length is null ? [] : [new CutCell(0, 1, length.Value)], rows.Cut);
    }

    [Theory]
    [InlineData("UTF-16le")]
    [InlineData("UTF-16be")]
    public async Task ValuesOfUtf16DatabaseAreRead(string encoding)
    {
        var result = await ExecuteAsync($"PRAGMA encoding = '{encoding}'; CREATE TABLE t(a, b, c); INSERT INTO t VALUES ('日本', 'abcdef', 12); SELECT * FROM t; PRAGMA encoding;", maxCellLength: 5);

        var rows = result.Events.OfType<RowsEvent>().ToList();
        Assert.Equal(["日本", "abcde", "12"], Assert.Single(rows[0].Rows));
        Assert.Equal([new CutCell(0, 1, 6)], rows[0].Cut);
        Assert.Equal(encoding[..5], Assert.Single(rows[1].Rows)[0]);
    }

    [Fact]
    public async Task VersionOfServerIsWritten()
    {
        var result = await ExecuteAsync("SELECT 1");

        Assert.Matches(@"^SQLite 3\.\d+\.\d+$", Assert.IsType<StartEvent>(result.Events[0]).Server);
    }

    [Fact]
    public async Task MissingFileIsNotCreated()
    {
        using var directory = new TempDirectory();
        var path = directory.Combine("a.db");

        var result = await ExecuteAsync("SELECT 1", $"Data Source={path}");

        Assert.Equal(2, result.ExitCode);
        var error = Assert.IsType<ErrorEvent>(result.Events[0]);
        Assert.Equal("14", error.Code);
        Assert.Equal($"Cannot open '{path}'. SQLite Error 14: 'unable to open database file'.", error.Text);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task UriIsShownAsWritten()
    {
        var result = await ExecuteAsync("SELECT 1", "Data Source=file:missing/a.db");

        Assert.Equal("Cannot open 'file:missing/a.db'. SQLite Error 14: 'unable to open database file'.", Assert.IsType<ErrorEvent>(result.Events[0]).Text);
    }

    [Fact]
    public async Task FileIsReleasedAfterExecution()
    {
        using var directory = new TempDirectory();
        var path = directory.Combine("a.db");

        var created = await ExecuteAsync("CREATE TABLE t(a); INSERT INTO t VALUES (1);", $"Data Source={path};Mode=ReadWriteCreate");
        var read = await ExecuteAsync("INSERT INTO t VALUES (2);", $"Data Source={path};Mode=ReadOnly;Pooling=True");

        Assert.Equal(0, created.ExitCode);
        Assert.Equal("8", Assert.IsType<ErrorEvent>(read.Events[1]).Code);
        File.Delete(path);
    }

    [Theory]
    [InlineData("Server=a;Password=secret")]
    [InlineData("Data Source=:memory:;Password=secret")]
    [InlineData("secret")]
    public async Task PasswordIsNotShown(string connectionString)
    {
        var result = await ExecuteAsync("SELECT 1", connectionString);

        Assert.Equal(2, result.ExitCode);
        Assert.DoesNotContain("secret", Assert.IsType<ErrorEvent>(result.Events[0]).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("BEGIN; INSERT INTO t VALUES (1);", 0)]
    [InlineData("SAVEPOINT a; INSERT INTO t VALUES (1);", 0)]
    [InlineData("BEGIN; INSERT INTO t VALUES (1); x; COMMIT;", 1)]
    public async Task UncommittedTransactionIsRolledBack(string sql, int exitCode)
    {
        using var directory = new TempDirectory();
        var connectionString = $"Data Source={directory.Combine("a.db")}";
        await ExecuteAsync("CREATE TABLE t(a INTEGER);", $"{connectionString};Mode=ReadWriteCreate");

        var result = await ExecuteAsync(sql, connectionString);

        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal("""{"event":"message","severity":"warning","text":"The transaction was rolled back because it was not committed."}""", result.Body.Last());
        Assert.Contains("""{"event":"rows","index":0,"rows":[["0"]]}""", (await ExecuteAsync("SELECT count(*) FROM t;", connectionString)).Body);
    }

    [Fact]
    public Task CompletedTransactionIsNotReported()
    {
        return AssertBodyAsync("BEGIN; CREATE TABLE t(a); COMMIT; BEGIN; ROLLBACK; SAVEPOINT a; RELEASE a;");
    }

    [Theory]
    [InlineData(ConfirmMode.WithoutWhere, "UPDATE t SET a = 1 WHERE a = 2; DELETE FROM t;", """{"event":"confirm","id":7,"reason":"withoutWhere","statements":["DELETE"],"dataSource":"App/日本.db"}""")]
    [InlineData(ConfirmMode.Changes, "SELECT 1; INSERT INTO t VALUES (1);", """{"event":"confirm","id":7,"reason":"changes","statements":["INSERT"],"dataSource":"App/日本.db"}""")]
    public async Task ConfirmShowsDataSource(ConfirmMode confirm, string sql, string expected)
    {
        var input = new RequestInput();

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest(sql, "Data Source=App/日本.db", confirm: confirm),
            input,
            x => CloseWhen(x, "\"confirm\"", input, 0));

        Assert.Equal(130, result.ExitCode);
        Assert.Equal([expected], result.Body);
    }

    [Fact]
    public async Task CanceledStatementIsStopped()
    {
        var input = new RequestInput();

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest($"{Numbers} SELECT count(*) FROM n; SELECT 2;"),
            input,
            x => CloseWhen(x, "start", input, 300));

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"warning","text":"1 statement was not executed."}"""], result.Body);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task RowsBeforeCancelAreWritten()
    {
        var input = new RequestInput();

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest($"{Numbers} SELECT 1 AS a UNION ALL SELECT 2 UNION ALL SELECT count(*) FROM n;"),
            input,
            x => CloseWhen(x, "[\"2\"]", input, 0));

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(
            [
                """{"event":"resultSet","index":0,"columns":[{"name":"a","type":"INTEGER","kind":"number"}]}""",
                """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
                """{"event":"resultSetEnd","index":0,"rows":2}"""
            ],
            result.Body);
    }

    [Theory]
    [InlineData("rows", null)]
    [InlineData("resultSetEnd", 1000L)]
    public async Task UnfinishedUpdateIsUndone(string canceled, long? affected)
    {
        using var directory = new TempDirectory();
        var connectionString = $"Data Source={directory.Combine("a.db")}";
        await ExecuteAsync($"CREATE TABLE t(a INTEGER); {Numbers} INSERT INTO t SELECT 0 FROM n LIMIT 1000;", $"{connectionString};Mode=ReadWriteCreate");
        var input = new RequestInput();

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest("UPDATE t SET a = 1 RETURNING a;", connectionString),
            input,
            x =>
            {
                if (x.Contains($"\"{canceled}\"", StringComparison.Ordinal))
                {
                    input.Close();
                    Thread.Sleep(300);
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(affected, result.Events.OfType<AffectedEvent>().SingleOrDefault()?.Rows);
        Assert.Contains($$"""{"event":"rows","index":0,"rows":[["{{affected ?? 0}}"]]}""", (await ExecuteAsync("SELECT sum(a) FROM t;", connectionString)).Body);
    }

    [Fact]
    public async Task PasswordIsNotShownInConfirmation()
    {
        var result = await RequestClient.RunAsync(new SqliteEngine(), RequestClient.CreateRequest("DELETE FROM t;", "Server=a;Password=secret", confirm: ConfirmMode.Changes));

        Assert.Equal(2, result.ExitCode);
        Assert.DoesNotContain("secret", Assert.IsType<ErrorEvent>(result.Events[0]).Text, StringComparison.Ordinal);
    }

    private static void CloseWhen(string written, string text, RequestInput input, int delay)
    {
        if (written.Contains(text, StringComparison.Ordinal))
        {
            _ = Task.Delay(delay, CancellationToken.None).ContinueWith(_ => input.Close(), TaskScheduler.Default);
        }
    }

    private static async Task AssertBodyAsync(string sql, params string[] body)
    {
        Assert.Equal(body, (await ExecuteAsync(sql).ConfigureAwait(true)).Body);
    }

    private static Task<RequestResult> ExecuteAsync(string sql, string connectionString = "Data Source=:memory:", int maxRows = 0, int maxCellLength = 0) =>
        RequestClient.RunAsync(new SqliteEngine(), RequestClient.CreateRequest(sql, connectionString, maxRows: maxRows, maxCellLength: maxCellLength));
}
