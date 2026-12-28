namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class MySqlStatementReaderTests
{
    [Theory]
    [InlineData("SELECT 1; SELECT 2", "SELECT 1;", " SELECT 2")]
    [InlineData("SELECT ';', \";\", `;` /* ; */ -- ;\n# ;\n; SELECT 2;", "SELECT ';', \";\", `;` /* ; */ -- ;\n# ;\n;", " SELECT 2;")]
    [InlineData("SELECT '\\';'; SELECT 5--2;", "SELECT '\\';';", " SELECT 5--2;")]
    [InlineData("SELECT (1; SELECT 2", "SELECT (1;", " SELECT 2")]
    [InlineData("/*!40101 SET NAMES utf8 */; SELECT 1", "/*!40101 SET NAMES utf8 */;", " SELECT 1")]
    [InlineData("BEGIN; SELECT 1; COMMIT", "BEGIN;", " SELECT 1;", " COMMIT")]
    [InlineData("CREATE TABLE t (end int); SELECT 1", "CREATE TABLE t (end int);", " SELECT 1")]
    [InlineData("SELECT\nDELIMITER //\nFROM t; SELECT 1", "SELECT\nDELIMITER //\nFROM t;", " SELECT 1")]
    [InlineData("CREATE PROCEDURE p() BEGIN SELECT (1; END; SELECT 1", "CREATE PROCEDURE p() BEGIN SELECT (1; END;", " SELECT 1")]
    [InlineData(";; SELECT 1;;", " SELECT 1;")]
    public void StatementsAreSplit(string sql, params string[] texts)
    {
        Assert.Equal(texts, MySqlStatementReader.Read(sql).Select(static x => x.Text));
    }

    [Theory]
    [InlineData("DELIMITER //\nSELECT 1; SELECT 2//\nDELIMITER ;\nSELECT 3; SELECT 4", "\nSELECT 1;", " SELECT 2", "\nSELECT 3;", " SELECT 4")]
    [InlineData("SELECT 1; delimiter $$\r\nCREATE PROCEDURE p() BEGIN SELECT 1; END$$\r\nSELECT 2$$", "SELECT 1;", "\r\nCREATE PROCEDURE p() BEGIN SELECT 1; END", "\r\nSELECT 2")]
    [InlineData("DELIMITER ;;\nCREATE TRIGGER g BEFORE INSERT ON t FOR EACH ROW BEGIN SET @a = 1; END ;;\nDELIMITER ;", "\nCREATE TRIGGER g BEFORE INSERT ON t FOR EACH ROW BEGIN SET @a = 1; END")]
    [InlineData("DELIMITER // -- note\nSELECT '//', `//` /* // */ -- //\n//\nSELECT 2//", "\nSELECT '//', `//`", "\nSELECT 2")]
    [InlineData("DELIMITER '|'\nSELECT 1|SELECT 2", "\nSELECT 1", "SELECT 2")]
    [InlineData("DELIMITER go\nSELECT 1 go\nSELECT 2go", "\nSELECT 1", "\nSELECT 2")]
    [InlineData("DELIMITER //\nCREATE PROCEDURE p() SELECT 1; DELETE FROM t//", "\nCREATE PROCEDURE p() SELECT 1; DELETE FROM t")]
    [InlineData("DELIMITER $$\n$$ SELECT $a$ $$ $a$ $$", " SELECT $a$ $$ $a$")]
    public void DelimiterIsUsed(string sql, params string[] texts)
    {
        Assert.Equal(texts, MySqlStatementReader.Read(sql).Select(static x => x.Text));
    }

    [Theory]
    [InlineData("DELIMITER")]
    [InlineData("DELIMITER \n//")]
    [InlineData("DELIMITER ''\nSELECT 1")]
    [InlineData("DELIMITER a\\b\nSELECT 1")]
    [InlineData("DELIMITER -- a\nSELECT 1")]
    [InlineData("DELIMITER ' /'\nSELECT 1")]
    public void DelimiterWithoutUsableTextIsLeft(string sql)
    {
        var units = MySqlStatementReader.Read(sql);

        Assert.Equal([sql], units.Select(static x => x.Text));
        Assert.Equal((0, sql[..9]), ToolLineReader.Find(sql, units, SqlSyntax.MySql));
    }

    [Theory]
    [InlineData("SELECT delimiter FROM t")]
    [InlineData("DELIMITER $$\nSELECT 1$$\nSELECT '\nDELIMITER //\n'$$")]
    public void UsedDelimiterIsNotToolLine(string sql)
    {
        Assert.Null(ToolLineReader.Find(sql, MySqlStatementReader.Read(sql), SqlSyntax.MySql));
    }

    [Fact]
    public void ToolLineAfterDelimiterIsFound()
    {
        const string sql = "DELIMITER $$\nSELECT 1$$\nSELECT 2\nGO\n$$";

        Assert.Equal((sql.IndexOf("GO", StringComparison.Ordinal), "GO"), ToolLineReader.Find(sql, MySqlStatementReader.Read(sql), SqlSyntax.MySql));
    }

    [Theory]
    [InlineData("CREATE PROCEDURE p() BEGIN SELECT 1; SELECT 2; END")]
    [InlineData("create definer=`a`@`%` procedure d.p(in begin int) deterministic sql security invoker l1: begin select begin, end from t; end l1")]
    [InlineData("CREATE DEFINER=a@b.c FUNCTION f(a int) RETURNS varchar(10) CHARACTER SET utf8mb4 DETERMINISTIC BEGIN DECLARE x int; RETURN x; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN IF a THEN SELECT 1; ELSEIF b THEN SELECT 2; ELSE IF c THEN SELECT 3; END IF; END IF; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN CASE a WHEN 1 THEN SELECT 1; ELSE BEGIN END; END CASE; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN SELECT CASE WHEN a THEN IF(b, 1, 2) ELSE CASE b WHEN 1 THEN 2 END END; SELECT 1; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN l: LOOP LEAVE l; END LOOP l; WHILE a < CASE WHEN b THEN 1 END DO SET a = 1; END WHILE; REPEAT SET a = REPEAT('a', 1); UNTIL a END REPEAT; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; END; DECLARE CONTINUE HANDLER FOR NOT FOUND SET a = 1; SELECT 1; END")]
    [InlineData("CREATE PROCEDURE p() BEGIN DECLARE EXIT HANDLER FOR 1062, SQLSTATE '23000' IF a THEN SELECT 1; END IF; DO SLEEP(1); DROP TABLE IF EXISTS t; END")]
    [InlineData("CREATE PROCEDURE IF NOT EXISTS p() IF a THEN SELECT 1; END IF")]
    [InlineData("CREATE PROCEDURE p() DROP TABLE IF EXISTS t")]
    [InlineData("CREATE PROCEDURE p() BEGIN DECLARE EXIT HANDLER FOR 1062 CREATE TABLE IF NOT EXISTS t (a int); END")]
    [InlineData("CREATE PROCEDURE p() IF CASE WHEN a THEN 1 END = 1 THEN SELECT 1; END IF")]
    [InlineData("CREATE PROCEDURE p() BEGIN DO IF(a, 1, 2); END")]
    [InlineData("CREATE PROCEDURE p() SELECT begin FROM t")]
    [InlineData("CREATE FUNCTION f() RETURNS int RETURN CASE WHEN a THEN 1 END")]
    [InlineData("CREATE TRIGGER begin BEFORE UPDATE ON begin FOR EACH ROW FOLLOWS begin BEGIN SET NEW.end = 1; END")]
    [InlineData("CREATE TRIGGER g AFTER INSERT ON t FOR EACH ROW CASE NEW.a WHEN 1 THEN SET @a = 1; END CASE")]
    [InlineData("CREATE EVENT IF NOT EXISTS e ON SCHEDULE EVERY 1 DAY DO BEGIN DELETE FROM t; END")]
    [InlineData("ALTER EVENT e DO BEGIN DELETE FROM t; END")]
    [InlineData("/*!50003 CREATE*/ /*!50017 DEFINER=`a`@`b`*/ /*!50003 TRIGGER g BEFORE INSERT ON t FOR EACH ROW BEGIN SET @a = 1; END */")]
    [InlineData("CREATE PROCEDURE p() COMMENT 'BEGIN' BEGIN SELECT 'END', `END`; /* END */ END")]
    public void RoutineIsOneStatement(string sql)
    {
        var units = MySqlStatementReader.Read($"{sql}; SELECT 9; {sql}");

        Assert.Equal([$"{sql};", " SELECT 9;", $" {sql}"], units.Select(static x => x.Text));
        Assert.Equal("SELECT", units[1].Keyword);
    }

    [Fact]
    public void PositionAndKeywordAreGiven()
    {
        var units = MySqlStatementReader.Read("DELIMITER //\n/* a */ WITH a AS (SELECT 1) DELETE FROM t//\n/*!80000 SET @a = 1 */");

        Assert.Equal(["DELETE", "SET"], units.Select(static x => x.Keyword));
        Assert.Equal([21, 58], units.Select(static x => x.CodeStart));
    }
}
