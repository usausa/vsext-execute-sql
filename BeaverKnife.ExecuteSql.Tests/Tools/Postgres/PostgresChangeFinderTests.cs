namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class PostgresChangeFinderTests
{
    [Theory]
    [InlineData("SELECT * FROM t")]
    [InlineData("(SELECT 1) UNION (SELECT 2)")]
    [InlineData("WITH a AS (SELECT * FROM t), b(c) AS NOT MATERIALIZED (SELECT 1) SELECT * FROM a, b")]
    [InlineData("WITH RECURSIVE a(b) AS (SELECT 1 UNION ALL SELECT b + 1 FROM a) SEARCH DEPTH FIRST BY b SET c CYCLE b SET d USING e SELECT * FROM a")]
    [InlineData("WITH update AS (SELECT 1), delete AS (SELECT 2) TABLE update")]
    [InlineData("VALUES (1), (2)")]
    [InlineData("SHOW search_path; SET work_mem = '8MB'; RESET work_mem;")]
    [InlineData("BEGIN; SAVEPOINT a; RELEASE a; ROLLBACK; START TRANSACTION; ABORT; BEGIN; END; BEGIN; COMMIT;")]
    [InlineData("BEGIN; DECLARE c CURSOR FOR SELECT 1; FETCH c; MOVE c; CLOSE c; COMMIT;")]
    [InlineData("SELECT 'DELETE FROM t', \"update\", $$DELETE$$, $a$ $$ DELETE $a$, E'it\\'s; DELETE' FROM t")]
    [InlineData("/* a /* b */ DELETE FROM t */ SELECT 1 -- DELETE FROM t")]
    [InlineData("SELECT q.update, max(update), delete FROM (SELECT 1 AS update, 2 AS delete) q")]
    [InlineData("EXPLAIN DELETE FROM t")]
    [InlineData("EXPLAIN VERBOSE UPDATE t SET v = 1")]
    [InlineData("EXPLAIN (VERBOSE, FORMAT JSON) DELETE FROM t")]
    [InlineData("EXPLAIN (ANALYZE, BUFFERS) SELECT * FROM t")]
    [InlineData("EXPLAIN ANALYZE VERBOSE (SELECT 1)")]
    [InlineData("PREPARE p (int) AS SELECT $1")]
    [InlineData("SHOW default_transaction_read_only; SHOW transaction_read_only")]
    [InlineData("BEGIN READ ONLY; SET TRANSACTION READ ONLY; SET SESSION CHARACTERISTICS AS TRANSACTION READ ONLY")]
    [InlineData("SELECT read write FROM t")]
    [InlineData("RESET ALL; DISCARD ALL")]
    [InlineData("1 + 1")]
    [InlineData("EXPLAIN")]
    [InlineData("EXPLAIN (ANALYZE")]
    public void ReadingIsNotChange(string sql)
    {
        Assert.Empty(Find(sql));
    }

    [Theory]
    [InlineData("INSERT INTO t VALUES (9, 9)", "INSERT")]
    [InlineData("INSERT INTO t VALUES (1, 1) ON CONFLICT (id) DO UPDATE SET v = 2", "INSERT")]
    [InlineData("WITH d AS (SELECT 1) INSERT INTO t SELECT * FROM d", "INSERT")]
    [InlineData("WITH d AS (INSERT INTO t VALUES (1) RETURNING *) SELECT * FROM d", "INSERT")]
    [InlineData("MERGE INTO t USING u ON t.id = u.id WHEN MATCHED THEN UPDATE SET v = 1 WHEN NOT MATCHED THEN DELETE", "MERGE")]
    [InlineData("SELECT * INTO t2 FROM t", "INTO")]
    [InlineData("SELECT * FROM t FOR UPDATE", "FOR UPDATE")]
    [InlineData("SELECT * FROM t FOR NO KEY UPDATE SKIP LOCKED", "FOR UPDATE")]
    [InlineData("SELECT * FROM t FOR SHARE", "FOR SHARE")]
    [InlineData("SELECT * FROM t FOR KEY SHARE", "FOR SHARE")]
    [InlineData("CREATE TABLE t2 (id int REFERENCES t ON DELETE CASCADE ON UPDATE SET NULL)", "CREATE")]
    [InlineData("CREATE RULE r AS ON DELETE TO t DO INSTEAD (DELETE FROM u; UPDATE u SET v = 1)", "CREATE")]
    [InlineData("CREATE RULE r AS ON DELETE TO t DO INSTEAD SELECT * FROM u FOR UPDATE", "CREATE")]
    [InlineData("CREATE FUNCTION f() RETURNS void BEGIN ATOMIC WITH d AS (DELETE FROM t RETURNING *) SELECT 1; DELETE FROM t; END", "CREATE")]
    [InlineData("CREATE TRIGGER g AFTER UPDATE OR DELETE ON t EXECUTE FUNCTION f()", "CREATE")]
    [InlineData("GRANT SELECT, UPDATE, DELETE ON t TO reader", "GRANT")]
    [InlineData("TRUNCATE t", "TRUNCATE")]
    [InlineData("CALL p_write()", "CALL")]
    [InlineData("DO $$ BEGIN DELETE FROM t; END $$", "DO")]
    [InlineData("COPY t TO '/tmp/a'", "COPY")]
    [InlineData("EXECUTE p", "EXECUTE")]
    [InlineData("EXPLAIN ANALYZE EXECUTE p", "EXECUTE")]
    [InlineData("EXPLAIN (ANALYZE) CREATE TABLE t2 AS SELECT 1", "CREATE")]
    [InlineData("COMMIT PREPARED 'a'", "COMMIT")]
    [InlineData("BEGIN READ WRITE", "BEGIN")]
    [InlineData("START TRANSACTION ISOLATION LEVEL SERIALIZABLE, READ WRITE", "START")]
    [InlineData("SET TRANSACTION READ WRITE", "SET")]
    [InlineData("SET SESSION CHARACTERISTICS AS TRANSACTION READ WRITE", "SET")]
    [InlineData("SET default_transaction_read_only = off", "SET")]
    [InlineData("SET LOCAL Transaction_Read_Only TO off", "SET")]
    [InlineData("SELECT set_config('default_transaction_read_only', 'off', false)", "SELECT")]
    [InlineData("ROLLBACK PREPARED 'a'", "ROLLBACK")]
    [InlineData("PREPARE TRANSACTION 'a'", "PREPARE")]
    [InlineData("REFRESH MATERIALIZED VIEW m", "REFRESH")]
    [InlineData("NOTIFY a", "NOTIFY")]
    [InlineData("VACUUM", "VACUUM")]
    [InlineData("LOCK t", "LOCK")]
    [InlineData("UPDATE t SET v = 1 WHERE id = 1", "UPDATE")]
    [InlineData("DELETE FROM t USING u WHERE t.id = u.id", "DELETE")]
    [InlineData("UPDATE t SET v = 1 WHERE CURRENT OF c", "UPDATE")]
    [InlineData("WITH d AS (DELETE FROM t WHERE id = 1 RETURNING *) SELECT * FROM d", "DELETE")]
    [InlineData("WITH d AS (SELECT 1 AS id) UPDATE t SET v = 1 FROM d WHERE t.id = d.id", "UPDATE")]
    [InlineData("EXPLAIN (ANALYZE, BUFFERS) DELETE FROM t WHERE id = 1", "DELETE")]
    [InlineData("PREPARE p AS DELETE FROM t WHERE id = $1", "DELETE")]
    public void ChangeIsFound(string sql, params string[] keywords)
    {
        var changes = Find(sql);

        Assert.Equal(keywords, changes.Select(static x => x.Keyword));
        Assert.DoesNotContain(changes, static x => x.IsWithoutWhere);
    }

    [Theory]
    [InlineData("UPDATE t SET v = 1", "UPDATE")]
    [InlineData("delete from t", "DELETE")]
    [InlineData("DELETE FROM t RETURNING id", "DELETE")]
    [InlineData("UPDATE t SET v = (SELECT 1 FROM u WHERE id = 1)", "UPDATE")]
    [InlineData("UPDATE t SET v = x.where FROM x", "UPDATE")]
    [InlineData("WITH d AS (DELETE FROM t RETURNING *) SELECT * FROM d WHERE id = 1", "DELETE")]
    [InlineData("WITH d AS (DELETE FROM t RETURNING *), e AS (SELECT 1 WHERE true) SELECT * FROM d, e", "DELETE")]
    [InlineData("WITH d AS MATERIALIZED (UPDATE t SET v = 1 RETURNING *) SELECT * FROM d WHERE id = 1", "UPDATE")]
    [InlineData("WITH d AS (SELECT 1 WHERE true) DELETE FROM t", "DELETE")]
    [InlineData("WITH RECURSIVE a(b) AS (SELECT 1) SEARCH BREADTH FIRST BY b SET c DELETE FROM t", "DELETE")]
    [InlineData("EXPLAIN ANALYZE DELETE FROM t", "DELETE")]
    [InlineData("EXPLAIN ANALYSE VERBOSE DELETE FROM t", "DELETE")]
    [InlineData("EXPLAIN (BUFFERS, ANALYZE) WITH d AS (SELECT 1) UPDATE t SET v = 1", "UPDATE")]
    [InlineData("PREPARE p AS DELETE FROM t", "DELETE")]
    public void ChangeWithoutWhereIsFound(string sql, string keyword)
    {
        Assert.Equal([new StatementChange(keyword, true)], Find(sql));
    }

    [Fact]
    public void ChangesInCopyAndTableAreFound()
    {
        Assert.Equal([new StatementChange("COPY", false), new StatementChange("DELETE", true)], Find("COPY (DELETE FROM t RETURNING *) TO STDOUT"));
        Assert.Equal([new StatementChange("CREATE", false), new StatementChange("DELETE", true)], Find("CREATE TABLE u AS WITH d AS (DELETE FROM t RETURNING *) SELECT * FROM d"));
    }

    private static List<StatementChange> Find(string sql) => PostgresStatementReader.Read(sql).SelectMany(PostgresChangeFinder.Find).ToList();
}
