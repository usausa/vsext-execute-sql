namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class MySqlSessionTests
{
    private const string CreateRows = "CREATE TABLE t (a int); INSERT INTO t VALUES (1), (2), (3), (4), (5);";

    private const string ManyRows = "t a, t b, t c, t d, t e, t f, t g, t h, t i, t j, t k, t l";

    [Fact]
    public Task ResultsCountsAndMessagesAreInOrder()
    {
        return AssertBodyAsync(
            """
            CREATE TABLE t (id int PRIMARY KEY, v varchar(3));
            INSERT IGNORE INTO t VALUES (1, 'a'), (1, 'b'), (2, 'abcd');
            SELECT id FROM t;
            UPDATE t SET v = 'a';
            SELECT 1 / 0 AS a;
            DROP TABLE IF EXISTS missing;
            DELETE FROM t WHERE id = 9;
            """,
            """{"event":"affected","rows":2,"statement":"INSERT"}""",
            """{"event":"message","severity":"warning","text":"Duplicate entry '1' for key 't.PRIMARY'"}""",
            """{"event":"message","severity":"warning","text":"Data truncated for column 'v' at row 3"}""",
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"int","kind":"number","nullable":false}]}""",
            """{"event":"rows","index":0,"rows":[["1"],["2"]]}""",
            """{"event":"resultSetEnd","index":0,"rows":2,"total":2}""",
            """{"event":"affected","rows":2,"statement":"UPDATE"}""",
            """{"event":"resultSet","index":1,"columns":[{"name":"a","type":"decimal(5,4)","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":1,"rows":[[null]]}""",
            """{"event":"resultSetEnd","index":1,"rows":1,"total":1}""",
            """{"event":"message","severity":"warning","text":"Division by 0"}""",
            """{"event":"message","severity":"info","text":"Unknown table '{0}.missing'"}""",
            """{"event":"affected","rows":0,"statement":"DELETE"}""");
    }

    [Theory]
    [InlineData("SET @a = 1; DO 1; ALTER TABLE t ADD b int, ALGORITHM = COPY; TRUNCATE TABLE t; CREATE TABLE u (a int); DROP TABLE u;")]
    [InlineData("CREATE SCHEMA execute_sql_schema; DROP SCHEMA execute_sql_schema;")]
    [InlineData("INSERT INTO t VALUES (3);", "INSERT", 1)]
    [InlineData("INSERT INTO t SELECT a FROM t WHERE a > 9;", "INSERT", 0)]
    [InlineData("REPLACE INTO t VALUES (3);", "REPLACE", 1)]
    [InlineData("REPLACE INTO t SELECT a FROM t WHERE a > 9;", "REPLACE", 0)]
    [InlineData("WITH a AS (SELECT 1 AS a) UPDATE t SET a = a;", "UPDATE", 2)]
    [InlineData("WITH a AS (SELECT 1 AS a) DELETE FROM t WHERE a = 9;", "DELETE", 0)]
    [InlineData("/*!80000 DELETE FROM t */;", "DELETE", 2)]
    [InlineData("CREATE TABLE u AS SELECT * FROM t;", "CREATE", 2)]
    [InlineData("SELECT a INTO @a FROM t LIMIT 1;", "SELECT", 1)]
    public async Task CountIsWritten(string sql, string? statement = null, long count = 0)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"CREATE TABLE t (a int); INSERT INTO t VALUES (1), (2); {sql}");

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal(statement is null ? [] : [new AffectedEvent(count, statement)], result.Events.OfType<AffectedEvent>().Skip(1));
    }

    [Fact]
    public async Task ResultsOfProcedureAreRead()
    {
        var result = await MySqlClient.RunInDatabaseAsync(
            """
            DELIMITER $$
            CREATE PROCEDURE p()
            BEGIN
              SELECT 1 AS a;
              SELECT 2 AS b, 3 AS c;
              SIGNAL SQLSTATE '01000' SET MESSAGE_TEXT = 'd';
            END$$
            DELIMITER ;
            CALL p();
            """);

        Assert.Equal([["1"], ["2", "3"]], result.Events.OfType<RowsEvent>().SelectMany(static x => x.Rows));
        Assert.Equal([new ResultSetEndEvent(0, 1, 1), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.Equal([new MessageEvent(MessageSeverity.Warning, "d")], result.Events.OfType<MessageEvent>());
    }

    [Theory]
    [InlineData("INSERT IGNORE INTO t VALUES (1), (1); SELECT ROW_COUNT();", "1")]
    [InlineData("SELECT SQL_CALC_FOUND_ROWS 1 / 0 FROM t LIMIT 1; SELECT FOUND_ROWS();", "2")]
    [InlineData("SELECT 1 / 0; SELECT @@warning_count;", "1")]
    [InlineData("INSERT INTO t VALUES (NULL); SELECT 1 / 0; SELECT LAST_INSERT_ID();", "4")]
    public async Task ReadingWarningsDoesNotChangeNextStatement(string sql, string value)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"CREATE TABLE t (a int PRIMARY KEY AUTO_INCREMENT); INSERT INTO t VALUES (2), (3); {sql}");

        Assert.Equal(value, Assert.Single(result.Events.OfType<RowsEvent>().Last().Rows)[0]);
    }

    [Theory]
    [InlineData("SELECT 1 / 0 AS warnings;")]
    [InlineData("SELECT 1 / 0; SELECT 'ROW_COUNT';")]
    public async Task WarningsOfQueryAreWritten(string sql)
    {
        var result = await MySqlClient.RunAsync(sql);

        Assert.Equal([new MessageEvent(MessageSeverity.Warning, "Division by 0")], result.Events.OfType<MessageEvent>());
    }

    [Fact]
    public async Task ErrorIsNotWrittenAsWarning()
    {
        var result = await MySqlClient.RunAsync("SELECT missing; SHOW ERRORS;", continueOnError: true);

        Assert.Empty(result.Events.OfType<MessageEvent>());
        Assert.Equal("1054", Assert.Single(result.Events.OfType<RowsEvent>()).Rows[0][1]);
    }

    [Fact]
    public async Task NumberInOtherErrorIsNotPosition()
    {
        var result = await MySqlClient.RunInDatabaseAsync("CREATE TABLE t (a varchar(1));\nINSERT INTO t\nVALUES ('aa')", continueOnError: true);

        Assert.Equal(new ErrorEvent("1406", "Data too long for column 'a' at row 1") { Line = 2, Column = 1 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
    }

    [Fact]
    public async Task WarningsAreNotWrittenTwice()
    {
        var result = await MySqlClient.RunAsync("SELECT 1 / 0; SHOW WARNINGS; SHOW COUNT(*) WARNINGS;");

        Assert.Equal(["Division by 0"], result.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.Equal([null, "Warning", "1"], result.Events.OfType<RowsEvent>().Select(static x => x.Rows[0][0]));
    }

    [Theory]
    [InlineData("SET NAMES cp932")]
    [InlineData("SET CHARACTER SET cp932")]
    [InlineData("set charset cp932")]
    [InlineData("/*!40101 SET NAMES cp932 */")]
    [InlineData("SET character_set_client = cp932, character_set_results = cp932")]
    public async Task CharactersAreKeptAfterChangeOfCharacterSet(string sql)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"CREATE TABLE t (a varchar(10)) CHARACTER SET utf8mb4; {sql}; INSERT INTO t VALUES ('表あ'); SELECT a, HEX(a), 'ソ' FROM t;");

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal([["表あ", "E8A1A8E38182", "ソ"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task CharacterSetOfLiteralFollowsScript()
    {
        var result = await MySqlClient.RunAsync("SET NAMES cp932; SELECT HEX('あ'), @@character_set_connection;");

        Assert.Equal([["82A0", "cp932"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task AllRowsAreCounted()
    {
        var result = await MySqlClient.RunAsync("SET cte_max_recursion_depth = 100000; WITH RECURSIVE a AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM a WHERE n < 100000) SELECT n FROM a; SELECT 1;");

        Assert.Equal(Enumerable.Range(1, 100000), result.Events.OfType<RowsEvent>().Where(static x => x.Index == 0).SelectMany(static x => x.Rows).Select(static x => Int32.Parse(x[0]!, CultureInfo.InvariantCulture)));
        Assert.Equal([new ResultSetEndEvent(0, 100000, 100000), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
    }

    [Fact]
    public async Task ErrorsHavePositionInSource()
    {
        var result = await MySqlClient.RunAsync("SELECT 1;\r\n\r\nSELECT '😀' AS a,,\r\n 'あ';\r\n-- a\r\nSELECT 1 +;\r\nSELECT missing;\r\nSELECT 1 AS\r\n;SELECT (1", continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("1064", 3, 18), ("1064", 6, 11), ("1054", 7, 1), ("1064", 8, 12), ("1064", 9, 11)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line, x.Column)));
    }

    [Theory]
    [InlineData("あ")]
    [InlineData("😀")]
    [InlineData("a")]
    public async Task PositionIsFoundWhenTextInMessageIsCut(string character)
    {
        var result = await MySqlClient.RunAsync($"SELECT 1,\n  2,, '{new string(character[0], 1)}{character[1..]}', '{String.Concat(Enumerable.Repeat(character, 100))}';");

        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal((2, 5), (error.Line, error.Column));
    }

    [Fact]
    public async Task PositionIsFoundInOtherLanguage()
    {
        var result = await MySqlClient.RunAsync("SET lc_messages = 'ja_JP'; SELECT 1,\n  2,, 3;");

        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal((2, 5), (error.Line, error.Column));
    }

    [Fact]
    public async Task ErrorInRoutineBodyHasPosition()
    {
        var result = await MySqlClient.RunInDatabaseAsync("\nCREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\n  SELEC 2;\nEND;\nSELECT 1;");

        var error = Assert.Single(result.Events.OfType<ErrorEvent>());
        Assert.Equal((5, 9), (error.Line, error.Column));
    }

    [Fact]
    public async Task ChangesBeforeErrorAreKept()
    {
        var result = await MySqlClient.RunInDatabaseAsync("CREATE TABLE t (id int PRIMARY KEY); INSERT INTO t VALUES (1);\nINSERT INTO t VALUES (1);\nSELECT id FROM t;", continueOnError: true);

        Assert.Equal(new ErrorEvent("1062", "Duplicate entry '1' for key 't.PRIMARY'") { Line = 2, Column = 1 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Equal([["1"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task StatementsAfterErrorAreNotExecuted()
    {
        var result = await MySqlClient.RunAsync("SELECT missing; SELECT 1; SELECT 2;");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("2 statements were not executed.", Assert.Single(result.Events.OfType<MessageEvent>()).Text);
    }

    [Fact]
    public Task RowsBeforeErrorAreWritten()
    {
        return AssertBodyAsync(
            "SELECT n, (SELECT 1 UNION ALL SELECT 2 LIMIT 1, 1) + (SELECT x.n FROM (SELECT 1 AS n UNION ALL SELECT 1) x WHERE t.n = 2) AS a FROM (SELECT 1 AS n UNION ALL SELECT 2) t;",
            """{"event":"resultSet","index":0,"columns":[{"name":"n","type":"bigint","kind":"number","nullable":false},{"name":"a","type":"bigint","kind":"number","nullable":true}]}""",
            """{"event":"rows","index":0,"rows":[["1",null]]}""",
            """{"event":"resultSetEnd","index":0,"rows":1}""",
            """{"event":"error","code":"1242","text":"Subquery returns more than 1 row","line":2,"column":1}""");
    }

    [Theory]
    [InlineData("SELECT 1 +\n?", 2, 1)]
    [InlineData("SELECT '?', \"?\", `?` /* ? */ -- ?\n, ? # ?", 2, 3)]
    public async Task ParameterWithoutValueIsNotSent(string sql, int line, int column)
    {
        var result = await MySqlClient.RunAsync($"{sql}\n;SELECT 'a';", continueOnError: true);

        Assert.Equal(new ErrorEvent(null, "The parameter '?' has no value.") { Line = line, Column = column }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ParameterOfPreparedStatementIsUsed()
    {
        var result = await MySqlClient.RunAsync("PREPARE p FROM 'SELECT ? + 1'; SET @a = 2; EXECUTE p USING @a;");

        Assert.Equal([["3"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("START TRANSACTION; SELECT 1;", true)]
    [InlineData("START TRANSACTION; INSERT INTO t VALUES (1); SELECT missing;", true)]
    [InlineData("SET autocommit = 0; INSERT INTO t VALUES (1);", true)]
    [InlineData("XA START 'a'; INSERT INTO t VALUES (1);", true)]
    [InlineData("START TRANSACTION; INSERT INTO t VALUES (1); COMMIT;", false)]
    [InlineData("SET autocommit = 0;", false)]
    [InlineData("SELECT missing;", false)]
    public async Task OpenTransactionIsRolledBack(string sql, bool isRolledBack)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"CREATE TABLE t (a int); {sql}");

        Assert.Equal(isRolledBack, result.Events.OfType<MessageEvent>().Any(static x => x.Text == "The transaction was rolled back because it was not committed."));
        Assert.IsType<EndEvent>(result.Events[^1]);
    }

    [Fact]
    public async Task LostConnectionIsShown()
    {
        var result = await MySqlClient.RunAsync("KILL CONNECTION_ID();\nSELECT 1;", continueOnError: true);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([("1317", 1), (null, 2)], result.Events.OfType<ErrorEvent>().Select(static x => (x.Code, x.Line)));
    }

    [Fact]
    public async Task ExecutionEndsAtTimeout()
    {
        var result = await MySqlClient.RunAsync("SELECT COUNT(*) FROM information_schema.columns a, information_schema.columns b, information_schema.columns c WHERE CONCAT(a.column_name, b.column_name) <> c.column_name; SELECT 'a';", continueOnError: true, commandTimeout: 1);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(new ErrorEvent(null, "The statement exceeded the time limit (1 s).") { Line = 1, Column = 1 }, Assert.Single(result.Events.OfType<ErrorEvent>()));
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 1000, 20000);
        Assert.Equal([["a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task LimitedSelectIsStopped()
    {
        var result = await MySqlClient.RunInDatabaseAsync($"{CreateRows} SELECT a.a FROM {ManyRows}; SELECT 1 AS a;", maxRows: 2);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([new ResultSetEndEvent(0, 2, null), new ResultSetEndEvent(1, 1, 1)], result.Events.OfType<ResultSetEndEvent>());
        Assert.DoesNotContain(result.Events, static x => x is ErrorEvent or MessageEvent);
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 0, 5_000);
    }

    [Theory]
    [InlineData("SELECT a FROM t;", 4)]
    [InlineData("SELECT a FROM t;", 5)]
    [InlineData("SELECT a FROM t;", 6)]
    [InlineData("SELECT a FROM t LIMIT 5;", 2)]
    [InlineData("CALL p();", 2)]
    [InlineData("PREPARE s FROM 'SELECT a FROM t'; EXECUTE s;", 2)]
    [InlineData("SELECT a FROM t FOR UPDATE;", 2)]
    public async Task ResultHasTotalWhenServerDoesNotLimitRows(string sql, int maxRows)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"{CreateRows} CREATE PROCEDURE p() SELECT a FROM t; {sql}", maxRows: maxRows);

        Assert.Equal(new ResultSetEndEvent(0, Math.Min(maxRows, 5), maxRows == 4 ? null : 5), Assert.Single(result.Events.OfType<ResultSetEndEvent>()));
    }

    [Theory]
    [InlineData("INSERT INTO u SELECT a FROM t;")]
    [InlineData("REPLACE INTO u SELECT a FROM t;")]
    [InlineData("DROP TABLE u; CREATE TABLE u AS SELECT a FROM t;")]
    [InlineData("SELECT f(a) FROM t FOR SHARE;")]
    [InlineData("SET @n = 0; SELECT @n := @n + 1 FROM t; INSERT INTO u SELECT a FROM t WHERE a <= @n;")]
    [InlineData("INSERT INTO u SELECT a FROM t WHERE a IN (SELECT a FROM t);")]
    public async Task ChangesAreKeptWhenRowsAreLimited(string sql)
    {
        var result = await MySqlClient.RunInDatabaseAsync($"{CreateRows} CREATE TABLE u (a int); CREATE FUNCTION f(n int) RETURNS int MODIFIES SQL DATA BEGIN INSERT INTO u VALUES (n); RETURN n; END; {sql} SELECT COUNT(*) FROM u;", maxRows: 1);

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal([["5"]], result.Events.OfType<RowsEvent>().Last().Rows);
    }

    [Theory]
    [InlineData($"SELECT a.a FROM {ManyRows};", 0)]
    [InlineData($"SELECT a.a FROM {ManyRows} FOR SHARE;", 1)]
    [InlineData($"SELECT COUNT(*) FROM {ManyRows} WHERE a.a + b.a = l.a + 100;", 0)]
    [InlineData($"INSERT INTO u SELECT a.a FROM {ManyRows};", 0)]
    [InlineData("SELECT SLEEP(60);", 0)]
    [InlineData("SELECT REPEAT('x', 100000), IF(a > 2, SLEEP(60), a) FROM t;", 0)]
    [InlineData("CALL p();", 0)]
    public async Task RunningStatementIsCanceled(string sql, int maxRows)
    {
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var input = new RequestInput();
        var timer = new Timer(_ => input.Close(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        await using var timerScope = timer.ConfigureAwait(true);

        var result = await MySqlClient.RunAsync(
            $"CREATE DATABASE {name}; USE {name}; {CreateRows} CREATE TABLE u (a int); CREATE PROCEDURE p() BEGIN SELECT 1; SELECT a.a FROM {ManyRows}; END; START TRANSACTION; INSERT INTO u VALUES (1); SELECT 1 / 0; {sql} SELECT 1;",
            commandTimeout: 0,
            maxRows: maxRows,
            input: input,
            written: x =>
            {
                if (x.Contains("Division by 0", StringComparison.Ordinal))
                {
                    timer.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan);
                }
            });

        var rows = await MySqlClient.RunAsync($"SELECT COUNT(*) FROM information_schema.processlist WHERE (db = '{name}') AND (id <> CONNECTION_ID()); SELECT COUNT(*) FROM {name}.u; DROP DATABASE {name};");
        Assert.Equal(130, result.ExitCode);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
        Assert.Equal(["Division by 0", "1 statement was not executed.", "The transaction was rolled back because it was not committed."], result.Events.OfType<MessageEvent>().Select(static x => x.Text));
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
        Assert.InRange(((EndEvent)result.Events[^1]).ElapsedMs, 0, 10_000);
        Assert.Equal(["0", "0"], rows.Events.OfType<RowsEvent>().Select(static x => x.Rows[0][0]));
    }

    [Theory]
    [InlineData("SELECT COUNT(*) FROM t;", 0)]
    [InlineData("SHOW TABLES; START TRANSACTION; SELECT a FROM t; ROLLBACK; SET @a = 1; DO 1;", 0)]
    [InlineData("EXPLAIN UPDATE t SET a = 1; DESC FORMAT = TREE DELETE FROM t WHERE a = f(1); EXPLAIN SELECT f(1);", 0)]
    [InlineData("EXPLAIN DELETE FROM t; SELECT f(1);", 1)]
    [InlineData("SELECT 1; SELECT f(1);", 1)]
    [InlineData("SELECT missing; START TRANSACTION; SELECT f(1); COMMIT;", 1)]
    [InlineData("SELECT f(a) FROM t;", 1)]
    [InlineData("EXPLAIN ANALYZE SELECT f(1);", 1)]
    [InlineData("SET autocommit = 0; SELECT f(1); COMMIT;", 1)]
    public async Task HiddenChangeIsConfirmed(string sql, int count)
    {
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var input = new RequestInput();
        await MySqlClient.RunAsync($"CREATE DATABASE {name}; USE {name}; {CreateRows} CREATE TABLE u (a int); CREATE FUNCTION f(n int) RETURNS int MODIFIES SQL DATA BEGIN INSERT INTO u VALUES (n); RETURN n; END;");

        var result = await MySqlClient.RunAsync(
            $"USE {name}; {sql} SELECT COUNT(*) FROM u;",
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

        await MySqlClient.RunAsync($"DROP DATABASE {name};");
        Assert.Equal(count, result.Events.OfType<ConfirmEvent>().Count());
        Assert.All(result.Events.OfType<ConfirmEvent>(), static x => Assert.Equal(ConfirmReason.Refused, x.Reason));
        Assert.DoesNotContain(result.Events, static x => x is ErrorEvent { Code: not "1054" });
        Assert.Equal(count > 0, result.Events.OfType<RowsEvent>().Last().Rows[0][0] != "0");
    }

    [Fact]
    public async Task TransactionDeclaredReadOnlyRefusesChange()
    {
        var result = await MySqlClient.RunInDatabaseAsync($"{CreateRows} START TRANSACTION READ ONLY; DELETE FROM t WHERE a = 1;");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("1792", Assert.Single(result.Events.OfType<ErrorEvent>()).Code);
        Assert.Empty(result.Events.OfType<ConfirmEvent>());
    }

    [Fact]
    public async Task RefusedChangeIsNotMade()
    {
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var input = new RequestInput();
        await MySqlClient.RunAsync($"CREATE DATABASE {name}; USE {name}; CREATE TABLE u (a int); CREATE FUNCTION f(n int) RETURNS int MODIFIES SQL DATA BEGIN INSERT INTO u VALUES (n); RETURN n; END;");

        var result = await MySqlClient.RunAsync(
            $"USE {name}; SELECT f(1);",
            confirm: ConfirmMode.Changes,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync("""{"id":7,"confirm":false}""" + "\n");
                }
            });

        var rows = await MySqlClient.RunAsync($"SELECT COUNT(*) FROM {name}.u; DROP DATABASE {name};");
        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["SELECT"], Assert.Single(result.Events.OfType<ConfirmEvent>()).Statements);
        Assert.Equal([["0"]], Assert.Single(rows.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ServerIsWritten()
    {
        var result = await MySqlClient.RunAsync("SELECT 1;");

        Assert.Matches("^MySQL [0-9].*$", Assert.IsType<StartEvent>(result.Events[0]).Server);
    }

    private static async Task AssertBodyAsync(string sql, params string[] body)
    {
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var result = await MySqlClient.RunAsync($"CREATE DATABASE {name}; USE {name};\n{sql}").ConfigureAwait(true);
        await MySqlClient.RunAsync($"DROP DATABASE {name};").ConfigureAwait(true);
        Assert.Equal(body.Select(x => x.Replace("{0}", name, StringComparison.Ordinal)), result.Body);
    }
}
