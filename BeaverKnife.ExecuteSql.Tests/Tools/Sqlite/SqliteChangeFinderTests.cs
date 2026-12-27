namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class SqliteChangeFinderTests
{
    [Theory]
    [InlineData("SELECT * FROM t")]
    [InlineData("WITH c AS (SELECT * FROM t) SELECT * FROM c")]
    [InlineData("WITH c(a) AS MATERIALIZED (SELECT 1), d AS (SELECT 2) VALUES (1)")]
    [InlineData("VALUES (1), (2)")]
    [InlineData("EXPLAIN UPDATE t SET v = 1")]
    [InlineData("explain query plan delete from t")]
    [InlineData("PRAGMA table_info(t)")]
    [InlineData("pragma main . TABLE_INFO(t)")]
    [InlineData("PRAGMA integrity_check")]
    [InlineData("SELECT replace('a', 'a', 'b'), 'DELETE FROM t', \"update\", [delete], `insert` FROM u")]
    [InlineData("SELECT 1 -- DELETE FROM t")]
    [InlineData("/* a /* b */ SELECT 1 /* DELETE */")]
    [InlineData("BEGIN; COMMIT; END; ROLLBACK; SAVEPOINT a; RELEASE a")]
    public void ReadingIsNotChange(string sql)
    {
        Assert.Empty(Find(sql));
    }

    [Theory]
    [InlineData("INSERT INTO t VALUES (1)", "INSERT")]
    [InlineData("INSERT INTO t VALUES (1, 1) ON CONFLICT DO UPDATE SET v = 2", "INSERT")]
    [InlineData("replace into t values (1)", "REPLACE")]
    [InlineData("WITH c AS (SELECT 1) INSERT INTO t SELECT * FROM c", "INSERT")]
    [InlineData("/* a /* b */ INSERT INTO t VALUES (1)", "INSERT")]
    [InlineData("CREATE TRIGGER g AFTER UPDATE ON t BEGIN DELETE FROM u; END", "CREATE")]
    [InlineData("CREATE TEMP TABLE x(a)", "CREATE")]
    [InlineData("DROP TABLE t", "DROP")]
    [InlineData("ALTER TABLE t ADD COLUMN c", "ALTER")]
    [InlineData("REINDEX", "REINDEX")]
    [InlineData("ANALYZE", "ANALYZE")]
    [InlineData("VACUUM INTO 'a.db'", "VACUUM")]
    [InlineData("ATTACH 'a.db' AS a", "ATTACH")]
    [InlineData("PRAGMA user_version = 5", "PRAGMA")]
    [InlineData("PRAGMA table_info.user_version(5)", "PRAGMA")]
    [InlineData("PRAGMA optimize", "PRAGMA")]
    [InlineData("PRAGMA", "PRAGMA")]
    [InlineData("SELCT 1", "SELCT")]
    [InlineData("UPDATE t SET v = 1 WHERE id = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = (SELECT 1 FROM u) FROM (SELECT 1 AS id) AS d where t.id = d.id RETURNING *", "UPDATE")]
    [InlineData("DELETE FROM t WHERE id IN (SELECT id FROM u)", "DELETE")]
    [InlineData("WITH c AS (SELECT 1 AS id) DELETE FROM t WHERE id IN (SELECT id FROM c)", "DELETE")]
    public void ChangeIsFound(string sql, string keyword)
    {
        Assert.Equal([new StatementChange(keyword, false)], Find(sql));
    }

    [Theory]
    [InlineData("UPDATE t SET v = 1", "UPDATE")]
    [InlineData("update t set v = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = (SELECT max(v) FROM t WHERE id = 1)", "UPDATE")]
    [InlineData("UPDATE t SET v = CASE WHEN id = 1 THEN 1 ELSE 2 END", "UPDATE")]
    [InlineData("UPDATE t SET v = 'WHERE', \"where\" = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = 1 FROM u JOIN w ON u.id = w.id", "UPDATE")]
    [InlineData("DELETE FROM t -- WHERE id = 1", "DELETE")]
    [InlineData("DELETE FROM t /* WHERE id = 1 */ RETURNING *", "DELETE")]
    [InlineData("WITH c AS (SELECT 1 AS id WHERE 1) DELETE FROM t", "DELETE")]
    public void ChangeWithoutWhereIsFound(string sql, string keyword)
    {
        Assert.Equal([new StatementChange(keyword, true)], Find(sql));
    }

    [Fact]
    public void WhereOfOtherStatementIsNotUsed()
    {
        Assert.Equal([new StatementChange("DELETE", true), new StatementChange("UPDATE", false)], Find("DELETE FROM t; SELECT 1 WHERE 1; UPDATE t SET v = 1 WHERE id = 1;"));
    }

    private static List<StatementChange> Find(string sql)
    {
        var engine = new SqliteEngine();
        return engine.Split(sql).SelectMany(engine.FindChanges).ToList();
    }
}
