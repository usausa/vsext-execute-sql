namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Buffers;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class EventWriterTests
{
    [Fact]
    public void EventsAreWrittenInOneLine()
    {
        Assert.All(EventExamples.All, static x => Assert.Equal(x.Line + "\n", Write(x.Event)));
    }

    [Fact]
    public void EventsAreAppended()
    {
        Assert.Equal(
            """
            {"event":"affected","rows":1,"statement":"INSERT"}
            {"event":"end","status":"ok","elapsedMs":2}

            """.ReplaceLineEndings("\n"),
            Write(new AffectedEvent(1, "INSERT"), new EndEvent(ExecutionStatus.Ok, 2)));
    }

    [Fact]
    public void DeepPlanIsKept()
    {
        var root = Enumerable.Range(1, 496).Aggregate(new PlanOperator(0, PlanKind.Constant, "a"), static (child, id) => new PlanOperator(id, PlanKind.Union, "b") { Children = [child] });

        var plan = Assert.IsType<PlanEvent>(EventReader.Read(Write(new PlanEvent(PlanMode.Estimated, "a", string.Empty, new PlanStatement(string.Empty, string.Empty, root)))));

        Assert.Equal(root.Enumerate().Select(static x => x.Id), plan.Statement.Root.Enumerate().Select(static x => x.Id));
    }

    [Fact]
    public void TextIsKept()
    {
        string[] row = ["a\r\nb\tc\0", "\"\\/", "<&>'+", "日本 😀", "\u2028\u0085", " 1.10 ", string.Empty];

        var line = Write(new RowsEvent(0, [row]));

        Assert.Equal(line.Length - 1, line.IndexOf('\n', StringComparison.Ordinal));
        Assert.Equal(row, Assert.Single(Assert.IsType<RowsEvent>(EventReader.Read(line)).Rows));
    }

    [Fact]
    public void BrokenSurrogateIsReplaced()
    {
        var line = Write(new MessageEvent(MessageSeverity.Info, "a\uD83Db"));

        Assert.Equal(new MessageEvent(MessageSeverity.Info, "a\uFFFDb"), EventReader.Read(line));
    }

    private static string Write(params ReadOnlySpan<ExecutionEvent> values)
    {
        var output = new ArrayBufferWriter<byte>();
        foreach (var value in values)
        {
            EventWriter.Write(output, value);
        }

        return Encoding.UTF8.GetString(output.WrittenSpan);
    }
}
