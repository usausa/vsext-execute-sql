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
    public async Task LimitedSelectIsStopped()
    {
        var result = await PostgresClient.RunAsync("SELECT generate_series(1, 100000000); SELECT 1 AS a;", maxRows: 2);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([new ResultSetEndEvent(0, 2, null), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.DoesNotContain(result.Events, static x => x is ErrorEvent or MessageEvent or AffectedEvent);
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 0, 3_000);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task SmallResultHasTotal(int maxRows)
    {
        var result = await PostgresClient.RunAsync("SELECT n FROM generate_series(1, 3) n;", maxRows: maxRows);

        Assert.Equal(new ResultSetEndEvent(0, Math.Min(maxRows, 3), 3), Assert.Single(result.Events.OfType<ResultSetEndEvent>()));
    }

    [Theory]
    [InlineData("BEGIN; INSERT INTO t VALUES (0); SELECT repeat('x', 1000) FROM generate_series(1, 20000) n; COMMIT;", 1)]
    [InlineData("BEGIN; SELECT repeat('x', 1000) FROM generate_series(1, 20000) n; INSERT INTO t VALUES (0); COMMIT;", 1)]
    [InlineData("SELECT pg_temp.f(n), repeat('x', 1000) FROM generate_series(1, 20000) n;", 20000)]
    [InlineData("WITH a AS (INSERT INTO t SELECT generate_series(1, 20000) RETURNING n) SELECT repeat('x', 1000) FROM a;", 20000)]
    [InlineData("INSERT INTO t SELECT generate_series(1, 20000) RETURNING repeat('x', 1000);", 20000)]
    public async Task ChangesAreKeptWhenRowsAreLimited(string sql, int count)
    {
        var result = await PostgresClient.RunAsync(
            $"""
            CREATE TEMP TABLE t (n int);
            CREATE FUNCTION pg_temp.f(n int) RETURNS int LANGUAGE plpgsql AS $$ BEGIN INSERT INTO t VALUES (n); RETURN n; END $$;
            {sql}
            SELECT count(*) FROM t;
            """,
            maxRows: 3);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([new ResultSetEndEvent(0, 3, 20000), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.Equal([[$"{count}"]], result.Events.OfType<RowsEvent>().Last().Rows);
    }

    [Fact]
    public async Task PositionOfCursorIsKeptWhenRowsAreLimited()
    {
        var result = await PostgresClient.RunAsync(
            "BEGIN; DECLARE c CURSOR WITH HOLD FOR SELECT n, repeat('x', 1000) FROM generate_series(1, 20001) n; COMMIT; FETCH 20000 FROM c; FETCH c;",
            maxRows: 3);

        Assert.Equal(new ResultSetEndEvent(0, 3, 20000), result.Events.OfType<ResultSetEndEvent>().First());
        Assert.Equal("20001", Assert.Single(result.Events.OfType<RowsEvent>().Last().Rows)[0]);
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

    [Theory]
    [InlineData(4294967)]
    [InlineData(4294968)]
    [InlineData(Int32.MaxValue)]
    public async Task LongTimeoutIsAccepted(int commandTimeout)
    {
        var result = await PostgresClient.RunAsync("SELECT 'a';", commandTimeout: commandTimeout);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("SELECT generate_series(1, 100000000);", 0)]
    [InlineData("SELECT count(*) FROM pg_attribute a, pg_attribute b, pg_attribute c WHERE a.attname || b.attname <> c.attname;", 0)]
    [InlineData("SELECT CASE WHEN n > 2 THEN pg_sleep(60) END FROM generate_series(1, 3) n;", 0)]
    [InlineData("SELECT CASE WHEN n > 2 THEN pg_sleep(60) END FROM generate_series(1, 9) n;", 1)]
    [InlineData("INSERT INTO t SELECT generate_series(1, 100000000);", 0)]
    [InlineData("SELECT pg_sleep(60);", 0)]
    public async Task RunningStatementIsCanceled(string sql, int maxRows)
    {
        var name = $"cancel {Guid.NewGuid()}";
        var input = new RequestInput();
        var timer = new Timer(_ => input.Close(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        await using var timerScope = timer.ConfigureAwait(true);

        var result = await PostgresClient.RunAsync(
            $"SET application_name = '{name}'; BEGIN; CREATE TEMP TABLE t (n int); DO $$ BEGIN RAISE NOTICE 'a'; END $$; {sql} SELECT 1;",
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
        Assert.Equal(["a", "1 statement was not executed.", "The transaction was rolled back because it was not committed."], result.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.All(result.Events.OfType<ResultSetEndEvent>(), static x => Assert.Null(x.Total));
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
        Assert.InRange(((EndEvent)result.Events[^1]).ElapsedMs, 0, 10_000);
        var sessions = await PostgresClient.RunAsync($"SELECT count(*) FROM pg_stat_activity WHERE (application_name = '{name}') AND (state = 'active');");
        Assert.Equal([["0"]], Assert.Single(sessions.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("SELECT count(*) FROM pg_am;", 0)]
    [InlineData("BEGIN; DECLARE c CURSOR WITH HOLD FOR SELECT 1; FETCH c; COMMIT; SET work_mem = '8MB'; RESET ALL; LISTEN a; UNLISTEN a;", 0)]
    [InlineData("SELECT 1; SELECT lo_create(0);", 1)]
    [InlineData("SELECT 1; SELECT 1 / 0; BEGIN; SELECT lo_create(0); COMMIT;", 1)]
    [InlineData("RESET ALL; DISCARD ALL; SELECT lo_create(0);", 1)]
    [InlineData("SELECT CASE WHEN n = 5000 THEN lo_create(0) END FROM generate_series(1, 5000) n;", 1)]
    public async Task HiddenChangeIsConfirmed(string sql, int count)
    {
        var input = new RequestInput();

        var result = await PostgresClient.RunAsync(
            sql,
            continueOnError: true,
            confirm: ConfirmMode.Changes,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            });

        Assert.Equal(count, result.Events.OfType<ConfirmEvent>().Count());
        Assert.All(result.Events.OfType<ConfirmEvent>(), static x => Assert.Equal((ConfirmReason.Refused, "SELECT"), (x.Reason, Assert.Single(x.Statements))));
        Assert.Equal(count + 1, result.Events.OfType<StartEvent>().Count());
        Assert.DoesNotContain(result.Events, static x => x is ErrorEvent { Code: not "22012" });
        Assert.DoesNotContain(result.Events, static x => x is MessageEvent);
    }

    [Theory]
    [InlineData(ConfirmMode.Never, "off")]
    [InlineData(ConfirmMode.WithoutWhere, "off")]
    [InlineData(ConfirmMode.Changes, "on")]
    public async Task OptionsInConnectionStringAreKept(ConfirmMode confirm, string isReadOnly)
    {
        var result = await PostgresClient.RunAsync("SHOW work_mem; SHOW transaction_read_only;", confirm: confirm, options: ";Options=-c work_mem=9MB");

        Assert.Equal(["9MB", isReadOnly], result.Events.OfType<RowsEvent>().Select(static x => x.Rows[0][0]));
    }

    [Fact]
    public async Task TransactionDeclaredReadOnlyIsConfirmedOnce()
    {
        var input = new RequestInput();

        var result = await PostgresClient.RunAsync(
            "BEGIN READ ONLY; SELECT lo_create(0);",
            confirm: ConfirmMode.Changes,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":true}""" + "\n");
                }
            });

        Assert.Equal(1, result.ExitCode);
        Assert.Single(result.Events.OfType<ConfirmEvent>());
        Assert.Equal("25006", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
    }

    [Fact]
    public Task LostClientIsDetected()
    {
        return AssertBodyAsync(
            "SHOW client_connection_check_interval;",
            """{"event":"resultSet","index":0,"columns":[{"name":"client_connection_check_interval","type":"text","kind":"text"}]}""",
            """{"event":"rows","index":0,"rows":[["500ms"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1,"total":1}""");
    }

    [Theory]
    [InlineData("SET client_encoding = 'SJIS';", "SJIS")]
    [InlineData("SET NAMES 'EUC_JP';", "EUC_JP")]
    [InlineData("BEGIN; SET LOCAL client_encoding = 'LATIN1';", "LATIN1")]
    [InlineData("DO $$ BEGIN SET client_encoding = 'SJIS'; COMMIT; PERFORM 1 / 0; END $$;", "SJIS")]
    [InlineData("BEGIN; SET client_encoding = 'SJIS'; SELECT 1 / 0; ROLLBACK;", "SJIS")]
    public async Task CharactersAreKeptAfterChangeOfClientEncoding(string sql, string encoding)
    {
        var result = await PostgresClient.RunAsync($"CREATE TEMP TABLE t (a text); INSERT INTO t VALUES ('あ'); {sql} INSERT INTO t VALUES ('い'); SELECT a, length(a) FROM t; SELECT '表'; COMMIT;", continueOnError: true);

        Assert.Equal([["あ", "1"], ["い", "1"], ["表"]], result.Events.OfType<RowsEvent>().SelectMany(static x => x.Rows));
        Assert.Contains(new MessageEvent(MessageSeverity.Info, $"'client_encoding' was changed back from '{encoding}' to 'UTF8'."), result.Events.OfType<MessageEvent>());
    }

    [Theory]
    [InlineData(";Client Encoding=SJIS")]
    [InlineData(";Encoding=iso-8859-1")]
    public async Task EncodingInConnectionStringIsNotUsed(string options)
    {
        var result = await PostgresClient.RunAsync("SELECT 'あ', length('あ');", options: options);

        Assert.Equal([["あ", "1"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
        Assert.Empty(result.Events.OfType<MessageEvent>());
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
