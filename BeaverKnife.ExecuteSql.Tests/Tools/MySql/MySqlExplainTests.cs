namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class MySqlExplainTests
{
    [Theory]
    [InlineData("SELECT 1", false)]
    [InlineData("-- a\nselect 1;", false)]
    [InlineData("(SELECT 1) UNION (SELECT 2)", false)]
    [InlineData("WITH a AS (SELECT 1) SELECT * FROM a", false)]
    [InlineData("TABLE t", false)]
    [InlineData("VALUES ROW(1)", false)]
    [InlineData("SELECT `into`, 'INTO' FROM t -- INTO", false)]
    [InlineData("SELECT row_count, found_rows, warning_count FROM t", false)]
    [InlineData("SELECT 1 INTO @a", true)]
    [InlineData("SELECT * FROM t FOR UPDATE", true)]
    [InlineData("SELECT * FROM t FOR SHARE", true)]
    [InlineData("SELECT * FROM t LOCK IN SHARE MODE", true)]
    [InlineData("INSERT INTO t VALUES (1)", true)]
    [InlineData("REPLACE INTO t VALUES (1)", true)]
    [InlineData("UPDATE t SET a = 1", true)]
    [InlineData("DELETE FROM t", true)]
    [InlineData("WITH a AS (SELECT 1) DELETE FROM t", true)]
    public void QueryIsExplained(string sql, bool mustExecute)
    {
        Assert.Equal("EXPLAIN FORMAT=TREE ", FindPrefix(sql, PlanMode.Estimated));
        Assert.Equal("EXPLAIN ANALYZE FORMAT=TREE ", FindPrefix(sql, PlanMode.Actual));
        Assert.Null(FindPrefix(sql, PlanMode.None));
        Assert.Equal(mustExecute, MySqlExplain.MustExecute(ReadUnit(sql), Scan(sql)));
        Assert.False(MySqlExplain.ChangesSession(ReadUnit(sql)));
    }

    [Theory]
    [InlineData("SELECT ROW_COUNT()")]
    [InlineData("INSERT INTO t SELECT row_count()")]
    [InlineData("SELECT FOUND_ROWS()")]
    [InlineData("SELECT @@warning_count")]
    [InlineData("INSERT INTO t SELECT @@session.`Error_Count`")]
    public void PreviousResultIsNotMeasured(string sql)
    {
        Assert.NotNull(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
    }

    [Theory]
    [InlineData("CREATE TABLE t AS SELECT 1")]
    [InlineData("EXPLAIN SELECT 1")]
    [InlineData("SHOW TABLES")]
    [InlineData("CALL p()")]
    [InlineData("DO f(1)")]
    [InlineData("START TRANSACTION")]
    [InlineData("COMMIT")]
    [InlineData("PREPARE s FROM 'DELETE FROM t'")]
    [InlineData("EXECUTE s")]
    [InlineData("LOCK TABLES t WRITE")]
    [InlineData("SET GLOBAL sort_buffer_size = 300000")]
    [InlineData("SET PASSWORD = 'a'")]
    public void OtherStatementIsNotExplained(string sql)
    {
        Assert.Null(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
        Assert.False(MySqlExplain.ChangesSession(ReadUnit(sql)));
    }

    [Theory]
    [InlineData("USE d", true)]
    [InlineData("SET @a = 1, sql_mode = ''", true)]
    [InlineData("SET NAMES utf8mb4", true)]
    [InlineData("SET @a = f(1)", false)]
    public void StatementChangesSession(string sql, bool canRepeat)
    {
        Assert.True(MySqlExplain.ChangesSession(ReadUnit(sql)));
        Assert.Equal(canRepeat, MySqlExplain.CanRepeat(ReadUnit(sql), Scan(sql)));
        Assert.Null(FindPrefix(sql, PlanMode.Estimated));
        Assert.Null(FindPrefix(sql, PlanMode.Actual));
    }

    private static string? FindPrefix(string sql, PlanMode mode) => MySqlExplain.FindPrefix(ReadUnit(sql), Scan(sql), mode);

    private static ExecutionUnit ReadUnit(string sql) => Assert.Single(MySqlStatementReader.Read(sql));

    private static List<SqlToken> Scan(string sql) => SqlScanner.Scan(sql, SqlSyntax.MySql).ToList();
}
