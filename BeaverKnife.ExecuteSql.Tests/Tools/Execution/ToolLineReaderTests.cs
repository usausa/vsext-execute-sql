namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class ToolLineReaderTests
{
    [Theory]
    [InlineData(".mode csv", 0, ".mode")]
    [InlineData("SELECT 1;\n  .tables", 12, ".tables")]
    [InlineData(":setvar a b", 0, ":setvar")]
    [InlineData("-- a\n:connect b -P c", 5, ":connect")]
    [InlineData("!!dir", 0, "!!")]
    [InlineData("delimiter //", 0, "delimiter")]
    [InlineData("SELECT 1\n  \\gset", 11, "\\gset")]
    [InlineData("\\d+ t", 0, "\\d")]
    [InlineData("a\n\\.\nb", 2, "\\.")]
    [InlineData("\\! dir", 0, "\\!")]
    [InlineData("SELECT 1\nGO\nSELECT 2", 9, "GO")]
    [InlineData("GO 5\r\nSELECT 2", 0, "GO")]
    [InlineData("SELECT 1\r\ngo 5 -- a\r\nSELECT 2", 10, "go")]
    [InlineData("GO /* a */", 0, "GO")]
    public void CommandIsFound(string sql, int offset, string command)
    {
        Assert.Equal((offset, command), Find(sql));
    }

    [Theory]
    [InlineData("SELECT 1; .mode csv")]
    [InlineData("SELECT 1\n.5")]
    [InlineData("SELECT a\n.b FROM a")]
    [InlineData("SELECT\n:a")]
    [InlineData("SELECT 1; \\d")]
    [InlineData("\\")]
    [InlineData("\\.5")]
    [InlineData("! a")]
    [InlineData("SELECT\n  go\nFROM t")]
    [InlineData("SELECT a,\ngo, b")]
    [InlineData("SELECT 1 GO")]
    [InlineData("GO5")]
    [InlineData("SELECT 1 AS\ndelimiter")]
    [InlineData("SELECT '\nGO\n' /*\nGO\n*/")]
    [InlineData("")]
    public void SqlIsNotCommand(string sql)
    {
        Assert.Null(Find(sql));
    }

    [Theory]
    [InlineData("GO\nSELECT 1", 0, 3, null)]
    [InlineData("SELECT 1\nGO 2\n:setvar a b", 9, 14, ":setvar")]
    public void TextOutsideOfUnitsIsNotRead(string sql, int firstEnd, int secondStart, string? command)
    {
        ExecutionUnit[] units = [new(sql, 0, firstEnd) { CodeStart = 0 }, new(sql, secondStart, sql.Length) { CodeStart = secondStart }];

        Assert.Equal(command, ToolLineReader.Find(sql, units, SqlSyntax.Sqlite)?.Command);
    }

    private static (int Offset, string Command)? Find(string sql) =>
        ToolLineReader.Find(sql, StatementReader.Read(sql, SqlSyntax.Sqlite, static (_, _) => true), SqlSyntax.Sqlite);
}
