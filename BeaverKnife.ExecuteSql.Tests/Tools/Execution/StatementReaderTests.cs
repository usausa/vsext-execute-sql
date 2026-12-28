namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class StatementReaderTests
{
    [Theory]
    [InlineData("SELECT 1; SELECT 2", "SELECT 1;", " SELECT 2")]
    [InlineData("SELECT 1;\r\nSELECT 2;\r\n", "SELECT 1;", "\r\nSELECT 2;")]
    [InlineData("-- a;\nSELECT 1 /* b; */;\n-- c\n", "-- a;\nSELECT 1 /* b; */;")]
    [InlineData("SELECT ';', \";\", [;], `;`;", "SELECT ';', \";\", [;], `;`;")]
    [InlineData(";; SELECT 1;; -- a\n;", " SELECT 1;")]
    [InlineData("SELECT 1 -- a", "SELECT 1")]
    [InlineData("SELECT 'a;", "SELECT 'a;")]
    [InlineData(" -- a\n /* b; */ ")]
    [InlineData("")]
    public void TextIsSplitIntoStatements(string sql, params string[] statements)
    {
        Assert.Equal(statements, StatementReader.Read(sql, SqlSyntax.Sqlite, static (_, _) => true).Select(static x => x.Text));
    }

    [Fact]
    public void StatementContinuesUntilComplete()
    {
        var units = StatementReader.Read("a; b; c; d", SqlSyntax.Sqlite, static (sql, tokens) => tokens[^2].IsWord(sql, "b"));

        Assert.Equal(["a; b;", " c; d"], units.Select(static x => x.Text));
    }

    [Theory]
    [InlineData("select 1", "SELECT")]
    [InlineData("/* a */ (Select 1)", "SELECT")]
    [InlineData("WITH a AS (SELECT 1) UPDATE t SET x = 1", "UPDATE")]
    [InlineData("with recursive a(x, y) as (select (1) x, (2) y), replace as materialized (select 1) delete from t", "DELETE")]
    [InlineData("WITH a AS (SELECT 1), delete AS (SELECT 2) VALUES (1)", "VALUES")]
    [InlineData("WITH RECURSIVE a(b) AS (SELECT 1) SEARCH DEPTH FIRST BY b SET c SELECT 1", "SELECT")]
    [InlineData("(WITH a AS (SELECT 1", "WITH")]
    [InlineData("1", "")]
    public void KeywordOfStatementIsFound(string sql, string keyword)
    {
        Assert.Equal(keyword, Assert.Single(StatementReader.Read(sql, SqlSyntax.Sqlite, static (_, _) => true)).Keyword);
    }

    [Fact]
    public void PositionIsInWholeText()
    {
        var unit = StatementReader.Read("SELECT 1;\n-- a\n  SELECT x;", SqlSyntax.Sqlite, static (_, _) => true)[1];

        Assert.Equal((3, 3), (unit.CreateError(null, "a").Line, unit.CreateError(null, "a").Column));
        Assert.Equal((3, 10), (unit.CreateError(null, "a", 15).Line, unit.CreateError(null, "a", 15).Column));
    }
}
