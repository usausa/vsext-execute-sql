namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class PostgresExplainTests
{
    [Theory]
    [InlineData("SELECT 1")]
    [InlineData("(SELECT 1) UNION (SELECT 2)")]
    [InlineData("-- a\nselect 1;")]
    [InlineData("WITH a AS (SELECT 1) SELECT * FROM a")]
    [InlineData("WITH a AS (SELECT 1) INSERT INTO t SELECT * FROM a")]
    [InlineData("VALUES (1)")]
    [InlineData("TABLE t")]
    [InlineData("INSERT INTO t VALUES (1)")]
    [InlineData("UPDATE t SET a = 1")]
    [InlineData("DELETE FROM t")]
    [InlineData("MERGE INTO t USING u ON t.a = u.a WHEN MATCHED THEN DELETE")]
    [InlineData("EXECUTE p (1)")]
    [InlineData("CREATE TABLE t AS SELECT 1")]
    [InlineData("CREATE TABLE t (a, b) WITH (fillfactor = 70) AS SELECT 1, 2")]
    [InlineData("CREATE UNLOGGED TABLE IF NOT EXISTS t AS TABLE u")]
    [InlineData("CREATE LOCAL TEMP TABLE t AS EXECUTE p")]
    [InlineData("CREATE GLOBAL TEMPORARY TABLE t AS VALUES (1)")]
    [InlineData("CREATE MATERIALIZED VIEW v AS SELECT 1")]
    public void QueryIsExplained(string sql)
    {
        Assert.Equal("EXPLAIN (VERBOSE, SETTINGS, FORMAT JSON) ", FindPrefix(sql, PlanMode.Estimated));
        Assert.Equal("EXPLAIN (ANALYZE, VERBOSE, BUFFERS, SETTINGS, WAL, FORMAT JSON) ", FindPrefix(sql, PlanMode.Actual));
        Assert.Null(FindPrefix(sql, PlanMode.None));
        Assert.False(ChangesSession(sql));
    }

    [Fact]
    public void CursorIsExplainedOnlyForEstimatedPlan()
    {
        const string sql = "DECLARE c CURSOR FOR SELECT 1";

        Assert.NotNull(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
    }

    [Theory]
    [InlineData("CREATE TABLE t (a int, b int GENERATED ALWAYS AS (a) STORED)")]
    [InlineData("CREATE TABLE t PARTITION OF u DEFAULT")]
    [InlineData("CREATE VIEW v AS SELECT 1")]
    [InlineData("CREATE FUNCTION f() RETURNS int LANGUAGE sql AS 'SELECT 1'")]
    [InlineData("CREATE")]
    [InlineData("REFRESH MATERIALIZED VIEW v")]
    [InlineData("EXPLAIN ANALYZE DELETE FROM t")]
    [InlineData("CALL p()")]
    [InlineData("DO 'BEGIN END'")]
    [InlineData("FETCH c")]
    [InlineData("SHOW work_mem")]
    [InlineData("COPY t TO STDOUT")]
    [InlineData("PREPARE TRANSACTION 'a'")]
    [InlineData("COMMIT PREPARED 'a'")]
    [InlineData("ROLLBACK PREPARED 'a'")]
    [InlineData("DISCARD ALL")]
    [InlineData("VACUUM")]
    public void OtherStatementIsNotExplained(string sql)
    {
        Assert.Null(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
        Assert.False(ChangesSession(sql));
    }

    [Theory]
    [InlineData("SET search_path = a")]
    [InlineData("reset all")]
    [InlineData("BEGIN")]
    [InlineData("START TRANSACTION")]
    [InlineData("COMMIT AND CHAIN")]
    [InlineData("END")]
    [InlineData("ROLLBACK TO a")]
    [InlineData("ABORT")]
    [InlineData("SAVEPOINT a")]
    [InlineData("RELEASE a")]
    [InlineData("PREPARE p AS SELECT 1")]
    [InlineData("DEALLOCATE p")]
    public void StatementChangesSession(string sql)
    {
        Assert.True(ChangesSession(sql));
        Assert.Null(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
    }

    [Theory]
    [InlineData("SELECT 1", true)]
    [InlineData("SELECT 1 AS a INTO t", false)]
    [InlineData("CREATE TABLE t AS SELECT 1", false)]
    [InlineData("INSERT INTO t VALUES (1) RETURNING a", true)]
    public void RowsAreReturned(string sql, bool expected)
    {
        Assert.Equal(expected, PostgresExplain.ReturnsRows(ReadUnit(sql)));
    }

    private static string? FindPrefix(string sql, PlanMode mode) => PostgresExplain.FindPrefix(ReadUnit(sql), Scan(sql), mode);

    private static bool ChangesSession(string sql) => PostgresExplain.ChangesSession(ReadUnit(sql), Scan(sql));

    private static ExecutionUnit ReadUnit(string sql) => Assert.Single(PostgresStatementReader.Read(sql));

    private static List<SqlToken> Scan(string sql) => SqlScanner.Scan(sql, SqlSyntax.Postgres).ToList();
}
