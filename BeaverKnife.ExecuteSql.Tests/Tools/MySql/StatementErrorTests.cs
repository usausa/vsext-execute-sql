namespace BeaverKnife.ExecuteSql.Tools.MySql;

public sealed class StatementErrorTests
{
    [Theory]
    [InlineData("SELECT 1,, 2", "syntax to use near ', 2' at line 1", 9)]
    [InlineData("\n\n SELECT 1,\n  2,, 3 ; \n", "syntax to use near ', 3' at line 2", 17)]
    [InlineData("SELECT 1 FROM\n", "syntax to use near '' at line 1", 13)]
    [InlineData("SELECT ',',, ','", "syntax to use near ', ','' at line 1", 11)]
    [InlineData("SELECT '😀',, '😀'", "syntax to use near ', '?'' at line 1", 12)]
    [InlineData("SELECT 1,, 2", "SQL構文エラーです。 : ', 2' 付近 1 行目", 9)]
    [InlineData("SELECT\n 1,, 2", "'SQL 구문에 오류가 있습니다.' 에러 같읍니다. (', 2' 명령어 라인 2)", 7)]
    [InlineData("SELECT\n 1,, 2", "syntax to use near 'x' at line 2", 7)]
    [InlineData("\nSELECT\n1,, 2", "syntax to use near 'x' at line 2", 8)]
    public void PositionIsReadFromMessage(string text, string message, int offset)
    {
        Assert.Equal(offset, StatementError.FindOffset(text, message));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("\u00E3", 0)]
    [InlineData("\u00E3\u0081", 0)]
    public void CutTextIsFoundInItsLine(string broken, int column)
    {
        var line = $"('{new string('a', 90)}'),\n";
        var text = $"INSERT INTO t VALUES\n{line}{line}{line}{line}";

        Assert.Equal(text.IndexOf(line, StringComparison.Ordinal) + (2 * line.Length) + column, StatementError.FindOffset(text, $"syntax to use near '{line[..(80 - broken.Length)]}{broken}' at line 4"));
    }

    [Fact]
    public void RepeatedTextIsFoundAtFirstPlace()
    {
        Assert.Equal(7, StatementError.FindOffset($"SELECT {new string(')', 200)}", $"syntax to use near '{new string(')', 80)}' at line 1"));
    }

    [Fact]
    public void MessageWithoutPositionIsIgnored()
    {
        Assert.Null(StatementError.FindOffset("SELECT 1", "You have an error in your SQL syntax"));
    }
}
