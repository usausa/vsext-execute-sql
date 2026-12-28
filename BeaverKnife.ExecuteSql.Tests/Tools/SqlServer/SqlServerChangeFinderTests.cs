namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class SqlServerChangeFinderTests
{
    [Theory]
    [InlineData("SELECT * FROM t")]
    [InlineData("WITH c AS (SELECT * FROM t) SELECT * FROM c")]
    [InlineData("(SELECT 1) UNION (SELECT 2)")]
    [InlineData("DECLARE @update int = 1 SELECT @update")]
    [InlineData("SET NOCOUNT ON; SELECT * FROM t WITH (UPDLOCK)")]
    [InlineData("SELECT 'DELETE FROM t', [update], \"insert\" FROM (SELECT 1 AS [update], 2 AS \"insert\") q")]
    [InlineData("SELECT N'it''s; DELETE' -- DELETE FROM t")]
    [InlineData("/* a /* b */ DELETE FROM t */ SELECT 1")]
    [InlineData("BEGIN TRAN SELECT * FROM t COMMIT")]
    [InlineData("IF EXISTS (SELECT * FROM t) SELECT 1; ELSE SELECT 2;")]
    [InlineData("BEGIN TRY SELECT 1; END TRY BEGIN CATCH THROW; END CATCH;")]
    [InlineData("SELECT dbo.update_date(), t.[delete] FROM t")]
    [InlineData("SELECT 1\nGO\nSELECT 2")]
    [InlineData("DECLARE c CURSOR FOR SELECT id FROM t FOR UPDATE OF id; OPEN c; FETCH NEXT FROM c; CLOSE c; DEALLOCATE c;")]
    public void ReadingIsNotChange(string sql)
    {
        Assert.Empty(Find(sql));
    }

    [Theory]
    [InlineData("INSERT t VALUES (9, 9)", "INSERT")]
    [InlineData("DECLARE @t TABLE (id int) INSERT INTO @t VALUES (1) SELECT * FROM @t", "INSERT", "INTO")]
    [InlineData("SELECT * INTO #x FROM t", "INTO")]
    [InlineData("EXEC sp_executesql N'SELECT 1'", "EXEC")]
    [InlineData("DECLARE @r int EXECUTE @r = p_write", "EXECUTE")]
    [InlineData("p_write", "P_WRITE")]
    [InlineData("[dbo].p_write 1", "[DBO]")]
    [InlineData("MERGE t USING (SELECT 1 AS id) x ON t.id = x.id WHEN MATCHED THEN DELETE;", "MERGE")]
    [InlineData("MERGE t USING u ON t.id = u.id WHEN MATCHED THEN UPDATE SET v = 1 WHEN NOT MATCHED THEN INSERT VALUES (1);", "MERGE")]
    [InlineData("CREATE TABLE c (id int REFERENCES t (id) ON DELETE CASCADE ON UPDATE NO ACTION)", "CREATE")]
    [InlineData("ALTER TABLE t ADD FOREIGN KEY (id) REFERENCES u (id) ON DELETE SET NULL", "ALTER")]
    [InlineData("SELECT 1 DROP TABLE t", "DROP")]
    [InlineData("TRUNCATE TABLE t", "TRUNCATE")]
    [InlineData("GRANT SELECT, UPDATE, DELETE ON t TO reader", "GRANT")]
    [InlineData("DENY EXECUTE ON p TO reader", "DENY")]
    [InlineData("UPDATE STATISTICS t", "UPDATE")]
    [InlineData("SELECT 1; DISABLE TRIGGER ALL ON t", "DISABLE")]
    [InlineData("SELECT NEXT VALUE FOR s", "NEXT VALUE FOR")]
    [InlineData("WAITFOR (RECEIVE * FROM q)", "RECEIVE")]
    [InlineData("END CONVERSATION @h", "CONVERSATION")]
    [InlineData("UPDATE t SET v = 1 WHERE id = 1", "UPDATE")]
    [InlineData("update t with (rowlock) set v = 1 output inserted.id into @x where id = 1", "UPDATE", "INTO")]
    [InlineData("UPDATE t SET v = CASE WHEN id = 1 THEN 1 ELSE CASE WHEN id = 2 THEN 2 ELSE 3 END END WHERE id = 1", "UPDATE")]
    [InlineData("DELETE TOP (10) FROM t WHERE id = 1", "DELETE")]
    [InlineData("WITH c AS (SELECT * FROM t) DELETE FROM c WHERE id = 1", "DELETE")]
    [InlineData("DECLARE c CURSOR FOR SELECT id FROM t OPEN c FETCH c UPDATE t SET v = 7 WHERE CURRENT OF c", "UPDATE")]
    [InlineData("CREATE PROCEDURE p AS BEGIN UPDATE t SET v = 1; DELETE FROM t; END", "CREATE")]
    [InlineData("create or alter trigger g on t after update as delete from u; delete from v", "CREATE")]
    [InlineData("ALTER VIEW v AS SELECT 1 AS a", "ALTER")]
    public void ChangeIsFound(string sql, params string[] keywords)
    {
        Assert.Equal(keywords.Select(static x => new StatementChange(x, false)), Find(sql));
    }

    [Theory]
    [InlineData("UPDATE t SET v = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = 1 SELECT * FROM t WHERE id = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = (SELECT MAX(v) FROM t WHERE id = 1)", "UPDATE")]
    [InlineData("UPDATE t SET v = CASE WHEN id = 1 THEN 1 ELSE 2 END", "UPDATE")]
    [InlineData("BEGIN UPDATE t SET v = CASE id WHEN 1 THEN 1 ELSE 2 END END SELECT 1 WHERE 1 = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = 1; SELECT 1 WHERE 1 = 1", "UPDATE")]
    [InlineData("DELETE t", "DELETE")]
    [InlineData("DELETE FROM t -- WHERE id = 1", "DELETE")]
    [InlineData("DELETE FROM t\nGO\nSELECT * FROM t WHERE id = 1", "DELETE")]
    [InlineData("SET NOCOUNT ON DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1 DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1.DELETE FROM t", "DELETE")]
    [InlineData("SELECT $.DELETE FROM t", "DELETE")]
    [InlineData("SELECT 'a'DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1eDELETE FROM t", "DELETE")]
    [InlineData("SELECT $1DELETE FROM t", "DELETE")]
    [InlineData("SELECT ¥1DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1\u3000DELETE FROM t", "DELETE")]
    [InlineData("SELECT 1\u00A0DELETE\u200BFROM t", "DELETE")]
    [InlineData("SELECT 1 -- a\rDELETE FROM t", "DELETE")]
    [InlineData("IF 1 = 1 DELETE FROM t ELSE SELECT 1 WHERE 1 = 1", "DELETE")]
    [InlineData("SELECT * FROM (DELETE FROM t OUTPUT deleted.id) d WHERE id = 1", "DELETE")]
    [InlineData("BEGIN TRY DELETE FROM t END TRY BEGIN CATCH END CATCH", "DELETE")]
    [InlineData("SELECT 1 UPDATE", "UPDATE")]
    public void ChangeWithoutWhereIsFound(string sql, string keyword)
    {
        Assert.Equal([new StatementChange(keyword, true)], Find(sql));
    }

    [Fact]
    public void WhereIsFoundForEachStatement()
    {
        Assert.Equal([new StatementChange("UPDATE", false), new StatementChange("DELETE", true)], Find("UPDATE t SET v = 1 WHERE id = 1 DELETE FROM t"));
        Assert.Equal([new StatementChange("A", false), new StatementChange("DELETE", true)], Find("a:DELETE FROM t"));
    }

    private static List<StatementChange> Find(string sql) =>
        BatchReader.Read(sql).SelectMany(SqlServerChangeFinder.Find).ToList();
}
