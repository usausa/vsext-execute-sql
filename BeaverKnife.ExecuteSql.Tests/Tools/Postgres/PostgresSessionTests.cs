namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PostgresSessionTests
{
    [Fact]
    public Task ResultsCountsAndMessagesAreInOrder()
    {
        return AssertBodyAsync(
            """
            CREATE TEMP TABLE t (id int);
            INSERT INTO t VALUES (1), (2);
            SELECT id FROM t;
            UPDATE t SET id = 3 RETURNING id;
            DO $$ BEGIN RAISE NOTICE 'a;b'; RAISE WARNING 'c' USING DETAIL = 'd', HINT = 'e'; END $$;
            DELETE FROM t WHERE id = 9;
            """,
            """{"event":"affected","rows":2,"statement":"INSERT"}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"integer","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2,"total":2}""",
            """{"event":"resultSet","index":1,"columns":[{"name":"id","type":"integer","kind":"number"}]}""",
            """{"event":"rows","index":1,"rows":[["3"],["3"]]}""",
            """{"event":"resultSetEnd","index":1,"rows":2,"total":2}""",
            """{"event":"affected","rows":2,"statement":"UPDATE"}""",
            """{"event":"message","severity":"info","text":"a;b"}""",
            """{"event":"message","severity":"warning","text":"c\nDETAIL: d\nHINT: e"}""",
            """{"event":"affected","rows":0,"statement":"DELETE"}""");
    }

    [Fact]
    public Task ResultWithoutColumnsIsWritten()
    {
        return AssertBodyAsync(
            "SELECT; SELECT FROM generate_series(1, 2);",
            """{"event":"resultSet","index":0,"columns":[]}""",
            """{"event":"rows","index":0,"rows":[[]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""",
            """{"event":"resultSet","index":1,"columns":[]}""",
            """{"event":"rows","index":1,"rows":[[],[]]}""",
            """{"event":"resultSetEnd","index":1,"rows":2,"total":2}""");
    }

    [Fact]
    public Task RoutineWithBodyIsCreated()
    {
        return AssertBodyAsync(
            "CREATE FUNCTION pg_temp.f(a int) RETURNS int BEGIN ATOMIC SELECT 1; SELECT $1 + a; END; SELECT pg_temp.f(2);",
            """{"event":"resultSet","index":0,"columns":[{"name":"f","type":"integer","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["4"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""");
    }

    [Fact]
    public Task StatementOutsideTransactionIsExecuted()
    {
        return AssertBodyAsync("SELECT set_config('a.b', 'c', false) WHERE false; VACUUM pg_am; SET search_path = pg_temp;", """{"event":"resultSet","index":0,"columns":[{"name":"set_config","type":"text","kind":"text"}]}""", """{"event":"resultSetEnd","index":0,"rows":0,"total":0}""");
    }

    [Fact]
    public async Task AllRowsAreCounted()
    {
        var result = await PostgresClient.RunAsync("SELECT n FROM generate_series(1, 100000) n; SELECT 1;");

        Assert.Equal(Enumerable.Range(1, 100000), result.Events.OfType<RowsEvent>().Where(static x => x.Index == 0).SelectMany(static x => x.Rows).Select(static x => Int32.Parse(x[0]!, CultureInfo.InvariantCulture)));
        Assert.Equal([new ResultSetEndEvent(0, 100000, 100000), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
    }

    [Fact]
    public async Task ErrorsHavePositionInSource()
    {
        var result = await PostgresClient.RunAsync("SELECT 1;\r\n\r\nSELECT '😀' AS a, x\r\nFROM pg_am;\r\nSELECT 1 +;\r\nSELECT 1 / 0;\r\nSELECT (1", continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("42703", 3, 19), ("42601", 5, 11), ("22012", 6, 1), ("42601", 7, 10)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line, x.Column)));
    }

    [Fact]
    public async Task StatementsAfterErrorAreNotExecuted()
    {
        var result = await PostgresClient.RunAsync("CREATE TEMP TABLE t (id int PRIMARY KEY); INSERT INTO t VALUES (1);\nINSERT INTO t VALUES (1);\nSELECT 1; SELECT 2;");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(new ErrorEvent("23505", "duplicate key value violates unique constraint \"t_pkey\"\nDETAIL: Key (id)=(1) already exists.") { Line = 2, Column = 1 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Equal("2 statements were not executed.", Assert.Single(result.Events.OfType<MessageEvent>()).Text);
    }

    [Fact]
    public async Task ChangesBeforeErrorAreKept()
    {
        var result = await PostgresClient.RunAsync("CREATE TEMP TABLE t (id int); INSERT INTO t VALUES (1); SELECT 1 / 0; SELECT id FROM t;", continueOnError: true);

        Assert.Equal([["1"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ErrorInRoutineHasContext()
    {
        var result = await PostgresClient.RunAsync("DO $$\nBEGIN\n  PERFORM * FROM missing;\nEND $$;");

        Assert.Equal("relation \"missing\" does not exist\nQUERY: SELECT * FROM missing\nCONTEXT: PL/pgSQL function inline_code_block line 3 at PERFORM", Assert.Single(result.Events.OfType<ErrorEvent>()).Text);
    }

    [Fact]
    public Task RowsBeforeErrorAreWritten()
    {
        return AssertBodyAsync(
            "SELECT 10 / (3 - n) AS x FROM generate_series(1, 4) n;",
            """{"event":"resultSet","index":0,"columns":[{"name":"x","type":"integer","kind":"number"}]}""",
            """{"event":"rows","index":0,"rows":[["5"],["10"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2}""",
            """{"event":"error","code":"22012","text":"division by zero","line":1,"column":1}""");
    }

    [Theory]
    [InlineData("INSERT INTO b VALUES (1);", 0)]
    [InlineData("INSERT INTO b VALUES (1) RETURNING id;", 1)]
    public async Task ErrorAtCommitIsShown(string sql, int resultCount)
    {
        var result = await PostgresClient.RunAsync($"CREATE TEMP TABLE a (id int PRIMARY KEY); CREATE TEMP TABLE b (id int REFERENCES a DEFERRABLE INITIALLY DEFERRED); {sql}");

        Assert.Equal("23503", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Equal(resultCount, result.Events.OfType<ResultSetEvent>().Count());
        Assert.Empty(result.Events.OfType<AffectedEvent>());
    }

    [Theory]
    [InlineData("SELECT 1 +\n$1", "The parameter '$1' has no value.", 2, 1)]
    [InlineData("CREATE TEMP TABLE t AS SELECT $2", "The parameter '$2' has no value.", 1, 31)]
    [InlineData("EXPLAIN SELECT $1", "The parameter '$1' has no value.", 1, 16)]
    [InlineData("COPY pg_am FROM STDIN", "'STDIN' of 'COPY' is not supported.", 1, 17)]
    [InlineData("COPY (SELECT 1) to stdout WITH (FORMAT csv)", "'stdout' of 'COPY' is not supported.", 1, 20)]
    public async Task UnsupportedStatementIsNotSent(string sql, string text, int line, int column)
    {
        var result = await PostgresClient.RunAsync($"{sql};SELECT 'a';", continueOnError: true);

        Assert.Equal(new ErrorEvent(null, text) { Line = line, Column = column }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task TableNamedAsStreamIsRead()
    {
        var result = await PostgresClient.RunAsync("WITH stdin(a) AS (SELECT 'a') SELECT a FROM stdin;");

        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ParameterOfPreparedStatementIsUsed()
    {
        var result = await PostgresClient.RunAsync("PREPARE p (int) AS SELECT $1 + 1; EXECUTE p (2);");

        Assert.Equal([["3"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("BEGIN; SELECT 1;", true)]
    [InlineData("BEGIN; SELECT 1 / 0;", true)]
    [InlineData("BEGIN; SAVEPOINT execute_sql; SELECT 1;", true)]
    [InlineData("BEGIN; SELECT 1; COMMIT;", false)]
    [InlineData("SELECT 1 / 0;", false)]
    public async Task OpenTransactionIsRolledBack(string sql, bool isRolledBack)
    {
        var result = await PostgresClient.RunAsync(sql);

        Assert.Equal(isRolledBack, result.Events.OfType<MessageEvent>().Any(static x => x.Text.StartsWith("The transaction was rolled back", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task LostConnectionIsShown()
    {
        var result = await PostgresClient.RunAsync("SELECT pg_terminate_backend(pg_backend_pid());\nSELECT 1;", continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("57P01", 1), (null, 2)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line)));
    }

    [Fact]
    public async Task ExecutionEndsAtTimeout()
    {
        var result = await PostgresClient.RunAsync("SELECT pg_sleep(20); SELECT 'a';", continueOnError: true, commandTimeout: 1);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(new ErrorEvent(null, "The statement exceeded the time limit (1 s).") { Line = 1, Column = 1 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ServerIsWritten()
    {
        var result = await PostgresClient.RunAsync("SELECT 1;");

        Assert.Matches("^PostgreSQL [0-9][^ ]*$", Assert.IsType<StartEvent>(result.Events[0]).Server);
    }

    private static async Task AssertBodyAsync(string sql, params string[] body)
    {
        Assert.Equal(body, (await PostgresClient.RunAsync(sql).ConfigureAwait(true)).Body);
    }
}
