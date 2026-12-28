namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class MySqlChangeFinderTests
{
    [Theory]
    [InlineData("SELECT * FROM t")]
    [InlineData("(SELECT 1) UNION (SELECT 2)")]
    [InlineData("WITH a AS (SELECT * FROM t), b(c) AS (SELECT 1) SELECT * FROM a, b")]
    [InlineData("VALUES ROW(1), ROW(2); TABLE t; SHOW TABLES; DESC t; DESCRIBE t; HELP 'a'; DO SLEEP(1); USE d")]
    [InlineData("BEGIN; SAVEPOINT a; RELEASE SAVEPOINT a; ROLLBACK; START TRANSACTION; COMMIT; START TRANSACTION READ ONLY; COMMIT")]
    [InlineData("SELECT 'DELETE FROM t', \"DELETE FROM t\", `update`, 'it\\'s; DELETE FROM t' FROM t")]
    [InlineData("/* DELETE FROM t */ SELECT 1 -- DELETE FROM t\n# DELETE FROM t")]
    [InlineData("SELECT t.update, t.delete, REPLACE(a, 'b', 'c'), INSERT(a, 1, 1, 'b') FROM t")]
    [InlineData("EXPLAIN DELETE FROM t; EXPLAIN FORMAT=JSON UPDATE t SET v = 1; EXPLAIN ANALYZE SELECT * FROM t FOR UPDATE")]
    [InlineData("SELECT * FROM t FOR SHARE; SELECT * FROM t LOCK IN SHARE MODE")]
    [InlineData("SELECT v INTO @a FROM t")]
    [InlineData("SELECT dumpfile FROM t")]
    [InlineData("SET @a = 1, @b := 2; SET NAMES utf8mb4; SET SESSION sql_mode = ''; SET @@session.sql_mode = '', @@sql_mode = ''; SET ROLE a")]
    [InlineData("SET @a = @@global.sql_mode, @b = (SELECT global FROM t), @c = f(1, @@global.sql_mode)")]
    [InlineData("SET TRANSACTION READ ONLY; SET SESSION TRANSACTION ISOLATION LEVEL READ COMMITTED")]
    [InlineData("SHOW GLOBAL VARIABLES LIKE 'transaction_read_only'; SELECT @@transaction_read_only")]
    [InlineData("SELECT /*!80000 1, */ 2 /*! FROM t WHERE id = 1 */")]
    [InlineData("/*!40101 SET NAMES utf8 */")]
    [InlineData("PREPARE; DEALLOCATE PREPARE a", "PREPARE")]
    [InlineData("1 + 1")]
    [InlineData("EXPLAIN")]
    public void ReadingIsNotChange(string sql, params string[] keywords)
    {
        Assert.Equal(keywords, Find(sql).Select(static x => x.Keyword));
    }

    [Theory]
    [InlineData("INSERT INTO t VALUES (1) ON DUPLICATE KEY UPDATE v = 1", "INSERT")]
    [InlineData("REPLACE INTO t VALUES (1)", "REPLACE")]
    [InlineData("INSERT INTO t WITH d AS (SELECT 1) SELECT * FROM d", "INSERT")]
    [InlineData("SELECT * INTO OUTFILE '/tmp/a' FROM t", "INTO")]
    [InlineData("/*!80000 (SELECT 1 INTO OUTFILE '/tmp/a') */", "INTO")]
    [InlineData("TABLE t INTO DUMPFILE '/tmp/a'", "INTO")]
    [InlineData("SELECT 1 /*! INTO */ /*!99999 @a */ OUTFILE '/tmp/a'", "INTO")]
    [InlineData("SELECT * FROM t FOR UPDATE SKIP LOCKED", "FOR UPDATE")]
    [InlineData("CREATE TABLE a (id int REFERENCES t ON DELETE CASCADE ON UPDATE SET NULL)", "CREATE")]
    [InlineData("CREATE TABLE a AS SELECT * FROM t FOR UPDATE", "CREATE", "FOR UPDATE")]
    [InlineData("CREATE PROCEDURE p() BEGIN DELETE FROM t; SELECT 1 FOR UPDATE; END", "CREATE")]
    [InlineData("CREATE TRIGGER g AFTER DELETE ON t FOR EACH ROW DELETE FROM u", "CREATE")]
    [InlineData("/*!50003 CREATE*/ /*!50017 DEFINER=`a`@`b`*/ /*!50003 TRIGGER g BEFORE INSERT ON t FOR EACH ROW BEGIN DELETE FROM t; END */", "CREATE")]
    [InlineData("TRUNCATE t", "TRUNCATE")]
    [InlineData("CALL p()", "CALL")]
    [InlineData("LOAD DATA INFILE '/tmp/a' INTO TABLE t", "LOAD")]
    [InlineData("ANALYZE TABLE t", "ANALYZE")]
    [InlineData("LOCK TABLES t READ", "LOCK")]
    [InlineData("GRANT SELECT, UPDATE, DELETE ON t TO a", "GRANT")]
    [InlineData("PREPARE a FROM 'DELETE FROM t'", "PREPARE")]
    [InlineData("EXECUTE a", "EXECUTE")]
    [InlineData("START REPLICA", "START")]
    [InlineData("START TRANSACTION WITH CONSISTENT SNAPSHOT, READ WRITE", "START")]
    [InlineData("SET TRANSACTION READ WRITE", "SET")]
    [InlineData("SET SESSION TRANSACTION ISOLATION LEVEL SERIALIZABLE, READ WRITE", "SET")]
    [InlineData("SET @@session.Transaction_Read_Only = 0", "SET")]
    [InlineData("SET `transaction_read_only` = 0", "SET")]
    [InlineData("SET GLOBAL sql_mode = ''", "SET")]
    [InlineData("SET @a = f(1, 2), PERSIST sql_mode = ''", "SET")]
    [InlineData("SET @@global.sql_mode = ''", "SET")]
    [InlineData("SET @a = 1, @@persist_only.sql_mode = ''", "SET")]
    [InlineData("SET /*!80000 @@GLOBAL.sql_mode = '' */", "SET")]
    [InlineData("SET PASSWORD = 'a'", "SET")]
    [InlineData("SET DEFAULT ROLE a TO b", "SET")]
    [InlineData("UPDATE t SET v = 1 WHERE id = 1", "UPDATE")]
    [InlineData("DELETE t FROM t JOIN u USING (id) WHERE u.id = 1", "DELETE")]
    [InlineData("WITH d AS (SELECT 1 AS id) DELETE FROM t WHERE id IN (SELECT id FROM d)", "DELETE")]
    [InlineData("/*!80000 DELETE FROM t WHERE id = 1 */", "DELETE")]
    public void ChangeIsFound(string sql, params string[] keywords)
    {
        var changes = Find(sql);

        Assert.Equal(keywords, changes.Select(static x => x.Keyword));
        Assert.DoesNotContain(changes, static x => x.IsWithoutWhere);
    }

    [Theory]
    [InlineData("UPDATE t SET v = 1", "UPDATE")]
    [InlineData("delete from t limit 1", "DELETE")]
    [InlineData("UPDATE t, (SELECT 1 AS id FROM u WHERE id = 1) d SET t.v = 1", "UPDATE")]
    [InlineData("UPDATE t SET v = t.where", "UPDATE")]
    [InlineData("UPDATE t SET v = @where", "UPDATE")]
    [InlineData("WITH d AS (SELECT 1 WHERE true) UPDATE t SET v = 1", "UPDATE")]
    [InlineData("DELETE FROM t /*!99999 WHERE id = 1 */", "DELETE")]
    [InlineData("DELETE FROM t -- WHERE id = 1", "DELETE")]
    [InlineData("DELETE FROM t # WHERE id = 1", "DELETE")]
    [InlineData("/*!80000 DELETE FROM t */ /*!99999 WHERE id = 1 */", "DELETE")]
    [InlineData("DELETE t FROM t JOIN /*! ( SELECT 1 AS */ a WHERE true ) b ON true", "DELETE")]
    [InlineData("UPDATE t SET v = /*!50000 (SELECT 1 */ FROM u /*!99999 ) */ WHERE id = 1)", "UPDATE")]
    [InlineData("/*!80000 UPDATE t SET v = (SELECT 1 */ FROM u WHERE id = 1)", "UPDATE")]
    [InlineData("/*!99999 SELECT 1 */ DELETE FROM t", "DELETE")]
    [InlineData("/*!99999 SELECT 1 FROM */ /*!50000 WITH d AS (SELECT 1) DELETE FROM t */", "DELETE")]
    [InlineData("/*!99999 EXPLAIN */ DELETE FROM t", "DELETE")]
    [InlineData("/*!80000 WITH d AS (SELECT 1) */ DELETE FROM t", "DELETE")]
    public void ChangeWithoutWhereIsFound(string sql, string keyword)
    {
        Assert.Equal([new StatementChange(keyword, true)], Find(sql));
    }

    [Theory]
    [InlineData("DELIMITER //\nCREATE PROCEDURE p() BEGIN SELECT 1; END; DELETE FROM t//")]
    [InlineData("DELIMITER //\nCREATE PROCEDURE p() BEGIN SELECT 1; DELETE FROM t//")]
    [InlineData("CREATE PROCEDURE p() BEGIN SELECT 1; DELETE FROM t")]
    public void ChangeAfterRoutineIsFound(string sql)
    {
        Assert.Equal([new StatementChange("CREATE", false), new StatementChange("DELETE", true)], Find(sql));
    }

    private static List<StatementChange> Find(string sql) => MySqlStatementReader.Read(sql).SelectMany(MySqlChangeFinder.Find).ToList();
}
