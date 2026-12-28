namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class MessageWriterTests
{
    public static TheoryData<ExecutionEvent, string> Events => new()
    {
        { new ResultSetEndEvent(0, 1, null), "(first 1 row)" },
        { new ResultSetEndEvent(0, 2, null), "(first 2 rows)" },
        { new ResultSetEndEvent(0, 1, 2), "(first 1 of 2 rows)" },
        { new AffectedEvent(0, "UPDATE"), "(0 rows affected)" },
        { new AffectedEvent(1, "UPDATE"), "(1 row affected)" },
        { new AffectedEvent(3000000000, "UPDATE"), "(3000000000 rows affected)" },
        { new MessageEvent(MessageSeverity.Info, "日本"), "日本" },
        { new MessageEvent(MessageSeverity.Warning, "a"), "warning: a" },
        { new ErrorEvent("42601", "a") { Line = 3, Column = 8 }, "Sql/query.sql(3,8): error 42601: a" },
        { new ErrorEvent(null, "a") { Line = 1, Column = 2 }, "Sql/query.sql(1,2): error: a" },
        { new ErrorEvent("102", "a") { Line = 3 }, "Sql/query.sql(3): error 102: a" },
        { new ErrorEvent("14", "a"), "error 14: a" },
        { new ErrorEvent(null, "a"), "error: a" },
        { new EndEvent(ExecutionStatus.Canceled, 1), "Canceled." }
    };

    [Theory]
    [MemberData(nameof(Events), DisableDiscoveryEnumeration = true)]
    public void EventIsSentImmediatelyAsLine(ExecutionEvent value, string expected)
    {
        using var stream = new MemoryStream();
        using var writer = OutputWriter.Create(stream);

        new MessageWriter(writer, "Sql/query.sql").Write(value);

        Assert.Equal(expected + Environment.NewLine, Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void OtherEventsAreNotWritten()
    {
        using var writer = new StringWriter();
        var messages = new MessageWriter(writer, string.Empty);

        messages.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        messages.Write(new ResultSetEndEvent(0, 2, 2));
        messages.Write(new EndEvent(ExecutionStatus.Ok, 1));
        messages.Write(new EndEvent(ExecutionStatus.Error, 1));

        Assert.Equal(string.Empty, writer.ToString());
    }
}
