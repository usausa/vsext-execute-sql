namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class TableOutputTests
{
    [Fact]
    public void ResultIsWrittenAsTable()
    {
        Assert.Equal(
            [
                " id | name  |  price  | note  ",
                "----+-------+---------+-------",
                "  1 | 日本  |    1.10 | NULL",
                "  2 | Apple | 1234.50 | ",
                "  3 | ｱｲｳ   |    NULL | line1+",
                "    |       |         | line2",
                "(3 rows)",
                string.Empty,
                string.Empty
            ],
            Write(
                [CreateNumber("id"), CreateText("name"), CreateNumber("price"), CreateText("note")],
                ["1", "日本", "1.10", null],
                ["2", "Apple", "1234.50", string.Empty],
                ["3", "ｱｲｳ", null, "line1\nline2"]));
    }

    [Fact]
    public void NamesAreCentered()
    {
        Assert.Equal(
            [
                "  a   |  bc  |  あ  | d ",
                "------+------+------+---",
                " 1234 | 1234 | 1234 | 1",
                "(1 row)",
                string.Empty,
                string.Empty
            ],
            Write([CreateText("a"), CreateText("bc"), CreateNumber("あ"), CreateText("d")], ["1234", "1234", "1234", "1"]));
    }

    [Fact]
    public void ResultWithoutColumnsHasOnlyCount()
    {
        Assert.Equal(["--", "(2 rows)", string.Empty, string.Empty], Write([], [], []));
    }

    [Fact]
    public void LinesOfNamesAreWritten()
    {
        Assert.Equal(
            [
                " a+|  c  | long+",
                " b |     |  x  +",
                "   |     |  yz  ",
                "---+-----+------",
                "(0 rows)",
                string.Empty,
                string.Empty
            ],
            Write([CreateText("a\nb"), CreateText(" c "), CreateText("long\r\nx\nyz")]));
    }

    [Fact]
    public void LinesOfValuesAreWritten()
    {
        Assert.Equal(
            [
                "  n  |  a   | b ",
                "-----+------+---",
                "   1+| a   +| x+",
                " 234+|     +| ",
                "     | long | ",
                " 100 | b    | y",
                "(2 rows)",
                string.Empty,
                string.Empty
            ],
            Write([CreateNumber("n"), CreateText("a"), CreateText("b")], ["1\n234\n", "a\n\nlong", "x\n"], ["100", "b", "y"]));
    }

    [Fact]
    public void EmptyNumberIsPadded()
    {
        Assert.Equal([" a  ", "----", " 12", "   ", "(2 rows)", string.Empty, string.Empty], Write([CreateNumber("a")], ["12"], [string.Empty]));
    }

    [Theory]
    [InlineData("a\tb", "a       b")]
    [InlineData("\t", "        ")]
    [InlineData("日本\tb\tc", "日本    b       c")]
    [InlineData("12345678\tb", "12345678        b")]
    [InlineData("\u0001\tb", "\\x01    b")]
    [InlineData("a\rb", "a\\rb")]
    [InlineData("\u001B[31m\u007F", "\\x1B[31m\\x7F")]
    [InlineData("\u0085\u009F", "\\u0085\\u009F")]
    [InlineData("\u00A0\u2028", "\u00A0\u2028")]
    public void ControlCharactersAreEscaped(string value, string expected)
    {
        var lines = Write([CreateText("a")], [value]);

        Assert.Equal(new string('-', TextWidth.Measure(expected) + 2), lines[1]);
        Assert.Equal(" " + expected, lines[2]);
    }

    [Theory]
    [InlineData("a\nbc")]
    [InlineData("a\r\nbc")]
    public void LineBreakIsWritten(string value)
    {
        Assert.Equal([" a  ", "----", " a +", " bc", "(1 row)", string.Empty, string.Empty], Write([CreateText("a")], [value]));
    }

    [Fact]
    public void ResultsAreWrittenSeparately()
    {
        using var writer = new StringWriter();
        using var output = new TableOutput(writer, new MessageWriter(TextWriter.Null, string.Empty));

        WriteResult(output, [CreateText("a")], ["wide"]);
        WriteResult(output, [CreateText("b"), CreateNumber("c")], ["1", "2"], ["3", "4"]);

        Assert.Equal(
            [
                "  a   ",
                "------",
                " wide",
                "(1 row)",
                string.Empty,
                " b | c ",
                "---+---",
                " 1 | 2",
                " 3 | 4",
                "(2 rows)",
                string.Empty,
                string.Empty
            ],
            GetLines(writer));
    }

    [Theory]
    [InlineData(0, null, "(first 0 rows)")]
    [InlineData(1, null, "(first 1 row)")]
    [InlineData(2, null, "(first 2 rows)")]
    [InlineData(2, 3000000000L, "(first 2 of 3000000000 rows)")]
    public void UnfinishedResultIsMarked(int count, long? total, string expected)
    {
        using var writer = new StringWriter();
        using var output = new TableOutput(writer, new MessageWriter(TextWriter.Null, string.Empty));

        output.Write(new ResultSetEvent(0, [CreateText("a")]));
        output.Write(new RowsEvent(0, Enumerable.Repeat<string?[]>(["b"], count).ToList()));
        output.Write(new ResultSetEndEvent(0, count, total));

        Assert.Equal([expected, string.Empty, string.Empty], GetLines(writer)[^3..]);
    }

    [Fact]
    public void TableIsSentImmediately()
    {
        using var stream = new MemoryStream();
        using var output = new TableOutput(OutputWriter.Create(stream), new MessageWriter(TextWriter.Null, string.Empty));

        WriteResult(output, [CreateText("a")], ["日本"]);

        Assert.Equal(["  a   ", "------", " 日本", "(1 row)", string.Empty, string.Empty], Encoding.UTF8.GetString(stream.ToArray()).Split(Environment.NewLine));
    }

    [Fact]
    public void MessagesAreWrittenToOtherWriter()
    {
        using var writer = new StringWriter();
        using var error = new StringWriter();
        using var output = new TableOutput(writer, new MessageWriter(error, string.Empty));

        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        output.Write(new AffectedEvent(2, "UPDATE"));
        output.Write(new EndEvent(ExecutionStatus.Ok, 1));

        Assert.Equal(string.Empty, writer.ToString());
        Assert.Equal(["(2 rows affected)", string.Empty], GetLines(error));
    }

    private static ResultColumn CreateNumber(string name) => new(name, "INTEGER", ColumnKind.Number, null);

    private static ResultColumn CreateText(string name) => new(name, "TEXT", ColumnKind.Text, null);

    private static string[] Write(ResultColumn[] columns, params string?[][] rows)
    {
        using var writer = new StringWriter();
        using var output = new TableOutput(writer, new MessageWriter(TextWriter.Null, string.Empty));
        WriteResult(output, columns, rows);
        return GetLines(writer);
    }

    private static void WriteResult(TableOutput output, ResultColumn[] columns, params string?[][] rows)
    {
        output.Write(new ResultSetEvent(0, columns));
        foreach (var row in rows)
        {
            output.Write(new RowsEvent(0, [row]));
        }

        output.Write(new ResultSetEndEvent(0, rows.Length, rows.Length));
    }

    private static string[] GetLines(StringWriter writer) => writer.ToString().Split(Environment.NewLine);
}
