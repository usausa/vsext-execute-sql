namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class DelimitedOutputTests
{
    private static readonly string NewLine = Environment.NewLine;

    [Fact]
    public void ResultsAreSeparatedByEmptyLine()
    {
        using var writer = new StringWriter();
        using var output = CreateOutput(writer, ',');

        WriteResult(output, 0, ["a", "b"], ["1", "x"], ["2", "日本 "]);
        WriteResult(output, 1, ["c"]);
        WriteResult(output, 2, ["d"], ["3"]);

        Assert.Equal($"a,b{NewLine}1,x{NewLine}2,日本 {NewLine}{NewLine}c{NewLine}{NewLine}d{NewLine}3{NewLine}", writer.ToString());
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "\"\"")]
    [InlineData("NULL", "NULL")]
    [InlineData("a b", "a b")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("a\tb", "a\tb")]
    [InlineData("\"a\"", "\"\"\"a\"\"\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    [InlineData("a\rb", "\"a\rb\"")]
    [InlineData("a\r\nb", "\"a\r\nb\"")]
    public void ValueIsQuotedForCsv(string? value, string expected)
    {
        Assert.Equal(expected, WriteValue(value, ','));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "\"\"")]
    [InlineData("a,b", "a,b")]
    [InlineData("a\tb", "\"a\tb\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    public void ValueIsQuotedForTsv(string? value, string expected)
    {
        Assert.Equal(expected, WriteValue(value, '\t'));
    }

    [Fact]
    public void NameIsQuoted()
    {
        using var writer = new StringWriter();
        using var output = CreateOutput(writer, ',');

        WriteResult(output, 0, ["a,b", string.Empty]);

        Assert.Equal($"\"a,b\",\"\"{NewLine}", writer.ToString());
    }

    [Fact]
    public void RowsAreSentImmediately()
    {
        using var stream = new MemoryStream();
        using var output = CreateOutput(OutputWriter.Create(stream), ',');

        output.Write(new ResultSetEvent(0, [new ResultColumn("a", "TEXT", ColumnKind.Text, null)]));
        output.Write(new RowsEvent(0, [["b"]]));

        Assert.Equal($"a{NewLine}b{NewLine}", Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void MessagesAreWrittenToOtherWriter()
    {
        using var writer = new StringWriter();
        using var error = new StringWriter();
        using var output = new DelimitedOutput(writer, new MessageWriter(error, string.Empty), ',');

        output.Write(new AffectedEvent(2, "UPDATE"));

        Assert.Equal(string.Empty, writer.ToString());
        Assert.Equal($"(2 rows affected){NewLine}", error.ToString());
    }

    private static string WriteValue(string? value, char delimiter)
    {
        using var writer = new StringWriter();
        using var output = CreateOutput(writer, delimiter);
        WriteResult(output, 0, ["a", "b"], [value, "end"]);
        return writer.ToString()[$"a{delimiter}b{NewLine}".Length..^$"{delimiter}end{NewLine}".Length];
    }

    private static DelimitedOutput CreateOutput(TextWriter writer, char delimiter) => new(writer, new MessageWriter(TextWriter.Null, string.Empty), delimiter);

    private static void WriteResult(DelimitedOutput output, int index, IEnumerable<string> names, params string?[][] rows)
    {
        output.Write(new ResultSetEvent(index, names.Select(static x => new ResultColumn(x, "TEXT", ColumnKind.Text, null)).ToArray()));
        output.Write(new RowsEvent(index, rows));
        output.Write(new ResultSetEndEvent(index, rows.Length, rows.Length));
    }
}
