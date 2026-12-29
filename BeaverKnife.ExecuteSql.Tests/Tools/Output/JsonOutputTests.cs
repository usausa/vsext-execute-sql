namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class JsonOutputTests
{
    [Fact]
    public void ExecutionIsWrittenAsOneDocument()
    {
        using var stream = new MemoryStream();
        using var output = new JsonOutput(stream);

        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite 3"));
        output.Write(new AffectedEvent(2, "UPDATE"));
        output.Write(new ResultSetEvent(0, [new ResultColumn("a", "INTEGER", ColumnKind.Number, false), new ResultColumn("b", "TEXT", ColumnKind.Text, null)]));
        output.Write(new RowsEvent(0, [["1", "日本"]]));
        output.Write(new RowsEvent(0, [["2", null]]));
        output.Write(new ResultSetEndEvent(0, 2, 2));
        output.Write(new MessageEvent(MessageSeverity.Info, "c"));
        output.Write(new ResultSetEvent(1, []));
        output.Write(new ResultSetEndEvent(1, 0, null));
        output.Write(new PlanEvent(PlanMode.Actual, "a", "b", new PlanStatement("c", "d", new PlanOperator(0, PlanKind.Other, "e"))));
        output.Write(new ErrorEvent("1", "d") { Line = 3, Column = 4 });
        output.Write(new MessageEvent(MessageSeverity.Warning, "e"));
        output.Write(new EndEvent(ExecutionStatus.Error, 1.5));

        Assert.Equal(
            """{"server":"SQLite 3","results":[""" +
            """{"columns":[{"name":"a","type":"INTEGER","kind":"number","nullable":false},{"name":"b","type":"TEXT","kind":"text"}],"rows":[["1","日本"],["2",null]],"total":2},""" +
            """{"columns":[],"rows":[]}]""" +
            ""","affected":[{"rows":2,"statement":"UPDATE"}],"messages":[{"severity":"info","text":"c"},{"severity":"warning","text":"e"}]""" +
            ""","plans":[{"mode":"actual","format":"a","raw":"b","statement":{"text":"c","type":"d","root":{"id":0,"kind":"other","name":"e"}}}]""" +
            ""","errors":[{"code":"1","text":"d","line":3,"column":4}],"status":"error","elapsedMs":1.5}""" + "\n",
            GetText(stream));
    }

    [Fact]
    public void FailureBeforeStartIsWritten()
    {
        using var stream = new MemoryStream();
        using var output = new JsonOutput(stream);

        output.WriteFailure([new ErrorEvent(null, "a"), new ErrorEvent(null, "b")]);

        Assert.Equal("""{"results":[],"affected":[],"messages":[],"plans":[],"errors":[{"text":"a"},{"text":"b"}],"status":"error","elapsedMs":0}""" + "\n", GetText(stream));
    }

    [Fact]
    public void RowsAreSentImmediately()
    {
        using var stream = new MemoryStream();
        using var output = new JsonOutput(stream);

        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        output.Write(new ResultSetEvent(0, []));
        output.Write(new RowsEvent(0, [["a"]]));

        Assert.EndsWith("""[["a"]""", GetText(stream), StringComparison.Ordinal);
    }

    [Fact]
    public void PlansBeforeRestartAreRemoved()
    {
        using var stream = new MemoryStream();
        using var output = new JsonOutput(stream);

        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        output.Write(new PlanEvent(PlanMode.Actual, "a", "b", new PlanStatement("c", "d", new PlanOperator(0, PlanKind.Other, "e"))));
        Assert.True(output.CanRestart);
        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        output.Write(new EndEvent(ExecutionStatus.Ok, 1));

        Assert.Contains("""
            "plans":[],
            """, GetText(stream), StringComparison.Ordinal);
    }

    private static string GetText(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray());
}
