namespace BeaverKnife.ExecuteSql.Tools.MySql;

public sealed class RowLimitRuleTests
{
    [Theory]
    [InlineData("SELECT a FROM t;")]
    [InlineData("SET @a := 1; INSERT INTO t SELECT a FROM u; UPDATE t SET a = 1; SELECT @a; COMMIT;")]
    [InlineData("SELECT 'INTO', `for`, \"FOUND_ROWS\" /* LOCK */ FROM t;")]
    [InlineData("DESCRIBE t; SHOW TABLES; EXPLAIN UPDATE t SET a = 1;")]
    [InlineData("CREATE PROCEDURE p() BEGIN SELECT 1 INTO @a; END;")]
    public void RowsAreLimited(string sql)
    {
        Assert.True(RowLimitRule.CanLimit(MySqlStatementReader.Read(sql)));
    }

    [Theory]
    [InlineData("SELECT 1; SELECT a INTO OUTFILE 'a.txt' FROM t;")]
    [InlineData("SELECT a FROM t INTO @a;")]
    [InlineData("SELECT /*!80000 a INTO @a */ FROM t;")]
    [InlineData("WITH a AS (SELECT 1) SELECT * INTO @a FROM a;")]
    [InlineData("TABLE t INTO OUTFILE 'a.txt';")]
    [InlineData("SELECT @n := @n + 1 FROM t;")]
    [InlineData("SELECT a FROM t FOR UPDATE;")]
    [InlineData("SELECT a FROM t LOCK IN SHARE MODE;")]
    [InlineData("SELECT SQL_CALC_FOUND_ROWS a FROM t; SELECT found_rows();")]
    [InlineData("SELECT a FROM t; SET @n = FOUND_ROWS();")]
    [InlineData("SELECT a FROM t; SET SQL_SELECT_LIMIT = 5;")]
    [InlineData("SELECT @@session.sql_select_limit;")]
    [InlineData("SELECT 1 / 0 FROM t; SELECT @@warning_count;")]
    [InlineData("PREPARE s FROM 'SELECT 1'; EXECUTE s;")]
    [InlineData("EXPLAIN SELECT a FROM t;")]
    [InlineData("DESC FORMAT = TREE TABLE t;")]
    public void RowsAreNotLimitedWhenStatementDependsOnThem(string sql)
    {
        Assert.False(RowLimitRule.CanLimit(MySqlStatementReader.Read(sql)));
    }
}
