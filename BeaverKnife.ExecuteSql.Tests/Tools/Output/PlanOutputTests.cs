namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PlanOutputTests
{
    [Fact]
    public void ActualPlanIsWrittenAsTree()
    {
        var root = new PlanOperator(0, PlanKind.Limit, "Limit")
        {
            EstimatedRows = 20,
            ActualRows = 20,
            Loops = 1,
            SelfMs = 0,
            SelfCost = 1,
            Children =
            [
                new PlanOperator(1, PlanKind.Join, "Hash Join")
                {
                    Detail = "Inner",
                    Role = "CTE s",
                    Condition = "a.id = b.id",
                    EstimatedRows = 4,
                    ActualRows = 5,
                    Loops = 1,
                    SelfMs = 1.5,
                    Children =
                    [
                        new PlanOperator(2, PlanKind.TableScan, "Seq Scan")
                        {
                            Target = new PlanObject { Schema = "public", Table = "orders", Alias = "o" },
                            EstimatedRows = 1000,
                            ActualRows = 1234.4,
                            Loops = 3,
                            SelfMs = 498.5,
                            LogicalReads = 12,
                            Warnings = ["w1"]
                        },
                        new PlanOperator(3, PlanKind.IndexSeek, "Index Scan") { Target = new PlanObject { Table = "b", Index = "ix", Alias = "b" }, EstimatedRows = 0, ActualRows = 0, Loops = 0 }
                    ]
                },
                new PlanOperator(4, PlanKind.Constant, "Result") { Warnings = ["w2"] }
            ]
        };

        Assert.Equal(
            [
                "SELECT * FROM t",
                "          operation          |  object  | est  | actual |  x   | loops | self ms | time% | reads |  condition  ",
                "-----------------------------+----------+------+--------+------+-------+---------+-------+-------+-------------",
                " Limit                       |          |   20 |     20 |    1 |     1 |    0.00 |     0 |       | ",
                " ├ Hash Join (Inner) [CTE s] |          |    4 |      5 | 1.25 |     1 |    1.50 |     0 |       | a.id = b.id",
                " │ ├ Seq Scan                | orders o | 1000 |   1234 | 1.23 |     3 |  498.50 |   100 |    12 | ",
                " │ └ Index Scan              | b.ix     |    0 |      0 |      |     0 |         |       |       | ",
                " └ Result                    |          |      |        |      |       |         |       |       | ",
                "(actual plan, 500.00 ms, cost 123)",
                "a: 1",
                "warning: w0",
                "warning: Seq Scan orders o: w1",
                "warning: Result: w2",
                "suggestion: s",
                string.Empty,
                string.Empty
            ],
            Write(new PlanEvent(PlanMode.Actual, "a", string.Empty, new PlanStatement("SELECT *\r\n  FROM t", "SELECT", root)
            {
                ElapsedMs = 500,
                Cost = 123.4,
                Properties = [new PlanProperty("a", "1")],
                Warnings = ["w0"],
                Suggestions = [new PlanSuggestion("s", "q")]
            })));
    }

    [Fact]
    public void EstimatedPlanShowsCost()
    {
        var root = new PlanOperator(0, PlanKind.Sort, "Sort") { EstimatedRows = 0.5, SelfCost = 1, Children = [new PlanOperator(1, PlanKind.TableScan, "Scan") { EstimatedRows = 9.876, SelfCost = 3 }] };

        Assert.Equal(
            [
                "a",
                " operation | est  | cost% ",
                "-----------+------+-------",
                " Sort      |  0.5 |    25",
                " └ Scan    | 9.88 |    75",
                "(estimated plan, cost 0.0333)",
                string.Empty,
                string.Empty
            ],
            Write(new PlanEvent(PlanMode.Estimated, "a", string.Empty, new PlanStatement("a", "SELECT", root) { Cost = 0.0333 })));
    }

    [Fact]
    public void RatioOfZeroIsNotShown()
    {
        var root = new PlanOperator(0, PlanKind.Constant, "Result") { SelfCost = 0, SelfMs = 0 };

        Assert.Equal(" Result    |    0.00", Write(new PlanEvent(PlanMode.Actual, "a", string.Empty, new PlanStatement("a", "SELECT", root)))[3]);
    }

    [Theory]
    [InlineData(100, "")]
    [InlineData(101, "...")]
    public void LongTitleIsCut(int length, string end)
    {
        var title = Write(CreatePlan(new string('a', length)))[0];

        Assert.Equal(new string('a', 100 - end.Length) + end, title);
    }

    [Fact]
    public void WideTitleIsCut()
    {
        Assert.Equal(String.Concat(Enumerable.Repeat("😀", 48)) + "...", Write(CreatePlan(String.Concat(Enumerable.Repeat("😀", 51))))[0]);
    }

    [Fact]
    public void PlanAndResultAreSeparated()
    {
        Assert.Equal(
            ["a", " operation ", "-----------", " b", "(estimated plan)", string.Empty, " c ", "---", " 1", "(1 row)", string.Empty, "a", " operation ", "-----------", " b", "(estimated plan)", string.Empty, string.Empty],
            Write(CreatePlan("a"), new ResultSetEvent(0, [new ResultColumn("c", "INTEGER", ColumnKind.Number, null)]), new RowsEvent(0, [["1"]]), new ResultSetEndEvent(0, 1, 1), CreatePlan("a")));
    }

    [Fact]
    public void OutputCannotRestartAfterPlan()
    {
        using var output = new TableOutput(new StringWriter(), new MessageWriter(TextWriter.Null, string.Empty));
        Assert.True(output.CanRestart);

        output.Write(CreatePlan("a"));

        Assert.False(output.CanRestart);
    }

    private static PlanEvent CreatePlan(string text) => new(PlanMode.Estimated, "a", string.Empty, new PlanStatement(text, "SELECT", new PlanOperator(0, PlanKind.Other, "b")));

    private static string[] Write(params ExecutionEvent[] events)
    {
        using var writer = new StringWriter();
        using var output = new TableOutput(writer, new MessageWriter(TextWriter.Null, string.Empty));
        foreach (var value in events)
        {
            output.Write(value);
        }

        return writer.ToString().Split(Environment.NewLine);
    }
}
