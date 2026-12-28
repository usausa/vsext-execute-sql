namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

public sealed class RowLimitRuleTests
{
    [Theory]
    [InlineData("SELECT a FROM t")]
    [InlineData("select a from t with (nolock) where b = 1 order by a option (recompile);")]
    [InlineData("DECLARE @a int = 1; SET @a = 2; SELECT a FROM t WHERE b = @a;")]
    [InlineData("DECLARE @a int = (SELECT 1); SET NOCOUNT ON; SELECT @a;")]
    [InlineData("DECLARE @a int = CASE WHEN 1 = 1 THEN 2 ELSE 3 END; SELECT CASE @a WHEN 1 THEN 2 ELSE 3 END;")]
    [InlineData("SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED; SELECT a FROM t;")]
    [InlineData("WITH x AS (SELECT 1 AS a), y AS (SELECT 2 AS a) SELECT a FROM x UNION ALL SELECT a FROM y;")]
    [InlineData("SELECT 1 UNION SELECT 2 EXCEPT SELECT 3 INTERSECT SELECT 4;")]
    [InlineData("SELECT a FROM t WHERE b IN (SELECT b FROM u) AND EXISTS (SELECT 1 FROM v);")]
    [InlineData("SELECT a FROM t ORDER BY a OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY;")]
    [InlineData("SELECT a FROM t ORDER BY a OFFSET 1 ROW FETCH FIRST (5) ROWS ONLY;")]
    [InlineData("SELECT [exec], 'BEGIN TRAN' FROM t -- COMMIT")]
    [InlineData("SELECT a FROM t FOR UPDATE;")]
    [InlineData("DECLARE @rowCount int = 1, @error int; SELECT TOP (@rowCount) a FROM t;")]
    public void LastSelectCanBeStopped(string sql)
    {
        Assert.True(CanStop(sql));
    }

    [Theory]
    [InlineData("SELECT 1; SELECT 2;")]
    [InlineData("SELECT 1 SELECT 2")]
    [InlineData("SELECT 1; WITH x AS (SELECT 1 AS a) SELECT a FROM x;")]
    [InlineData("SELECT a FROM t; UPDATE t SET a = 1;")]
    [InlineData("SELECT a FROM t UPDATE t SET a = 1")]
    [InlineData("INSERT t VALUES (1); SELECT a FROM t;")]
    [InlineData("UPDATE t SET a = 1 OUTPUT inserted.a;")]
    [InlineData("SELECT a INTO u FROM t;")]
    [InlineData("SELECT NEXT VALUE FOR s FROM t;")]
    [InlineData("SELECT a FROM OPENQUERY(x, 'UPDATE');")]
    [InlineData("SELECT a FROM t; SET NOCOUNT ON;")]
    [InlineData("SELECT a FROM t; DECLARE @a int;")]
    [InlineData("SELECT a FROM t; PRINT 'a';")]
    [InlineData("SELECT a FROM t REVERT")]
    [InlineData("SELECT a FROM t SETUSER")]
    [InlineData("SELECT a FROM t READTEXT t.a @p 0 0")]
    [InlineData("SELECT 1 AS rows FETCH NEXT FROM c;")]
    [InlineData("SELECT 1 AS a FETCH FIRST FROM c;")]
    [InlineData("IF 1 = 1 SELECT a FROM t ELSE SELECT b FROM t;")]
    [InlineData("WHILE 1 = 1 SELECT a FROM t;")]
    [InlineData("BEGIN SELECT a FROM t; END")]
    [InlineData("BEGIN TRY SELECT a FROM t; END TRY BEGIN CATCH THROW; END CATCH")]
    [InlineData("(SELECT 1) UNION (SELECT 2);")]
    [InlineData("a: SELECT a FROM t;")]
    [InlineData("PRINT 'a';")]
    [InlineData("CREATE VIEW v AS SELECT 1 AS a")]
    public void BatchIsReadToEndWhenItHasOtherStatement(string sql)
    {
        Assert.False(CanStop(sql));
    }

    [Theory]
    [InlineData("BEGIN TRAN;\nGO\nSELECT a FROM t;")]
    [InlineData("BEGIN TRANSACTION;\nGO\nSELECT a FROM t;")]
    [InlineData("BEGIN DISTRIBUTED TRAN;\nGO\nSELECT a FROM t;")]
    [InlineData("SET IMPLICIT_TRANSACTIONS ON;\nGO\nSELECT a FROM t;")]
    [InlineData("SET ANSI_DEFAULTS ON;\nGO\nSELECT a FROM t;")]
    [InlineData("SET STATISTICS IO ON;\nGO\nSELECT a FROM t;")]
    [InlineData("SET STATISTICS IO ON; SELECT a FROM t;")]
    [InlineData("EXEC p;\nGO\nSELECT a FROM t;")]
    [InlineData("EXECUTE p;\nGO\nSELECT a FROM t;")]
    [InlineData("p;\nGO\nSELECT a FROM t;")]
    [InlineData("dbo.p 1;\nGO\nSELECT a FROM t;")]
    [InlineData("SELECT a FROM t;\nGO\nIF @@ROWCOUNT > 0 UPDATE t SET a = 1;")]
    [InlineData("SELECT a FROM t;\nGO\nSELECT ROWCOUNT_BIG();")]
    [InlineData("SELECT a FROM t;\nGO\nIF @@ERROR = 0 PRINT 'a';")]
    public void SelectIsReadToEndWhenOtherBatchUsesSession(string sql)
    {
        Assert.All(BatchReader.Read(sql), x => Assert.False(new RowLimitRule(BatchReader.Read(sql)).CanStop(x)));
    }

    [Fact]
    public void SelectBetweenChangesCanBeStopped()
    {
        var units = BatchReader.Read("UPDATE t SET a = 1;\nGO\nSELECT a FROM t;\nGO\nINSERT t VALUES (NEXT VALUE FOR s);");
        var rule = new RowLimitRule(units);

        Assert.Equal([false, true, false], units.Select(rule.CanStop));
    }

    private static bool CanStop(string sql)
    {
        var units = BatchReader.Read(sql);
        return new RowLimitRule(units).CanStop(Assert.Single(units));
    }
}
