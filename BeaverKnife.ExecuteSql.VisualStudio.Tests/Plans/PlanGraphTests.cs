namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanGraphTests
{
    [Fact]
    public void ChildrenArePlacedOnRight()
    {
        var graph = CreateGraph(
            PlanSamples.CreateOperator("b", PlanSamples.CreateOperator("c"), PlanSamples.CreateOperator("d")),
            PlanSamples.CreateOperator("e"));

        Assert.Equal(
            [[("a", 12.0), ("b", 296), ("c", 580)], [("d", 580)], [("e", 296)]],
            graph.Rows.Select(static x => x.Cards.Select(static y => (y.Node.Name, y.X))));
        Assert.Equal(792, graph.Width);
    }

    [Fact]
    public void SingleOperatorHasNoLines()
    {
        var row = Assert.Single(CreateGraph().Rows);

        Assert.Single(row.Cards);
        Assert.Empty(row.Lines);
        Assert.Empty(row.Arrows);
    }

    [Fact]
    public void RowsAreShownOnLines()
    {
        var graph = CreateGraph(
            PlanSamples.CreateOperator("b") with { ActualRows = 1000, EstimatedRows = 5 },
            PlanSamples.CreateOperator("c") with { EstimatedRows = 10 },
            PlanSamples.CreateOperator("d"));

        Assert.Equal([string.Empty, "1,000", "10", string.Empty], graph.Rows.SelectMany(static x => x.Cards).Select(static x => x.Label));
    }

    [Fact]
    public void LinesAreConnectedThroughRows()
    {
        var graph = CreateGraph(
            PlanSamples.CreateOperator("b", PlanSamples.CreateOperator("c"), PlanSamples.CreateOperator("d")),
            PlanSamples.CreateOperator("e"));

        Assert.Equal(
            [
                ["M 580,36 L 501,36", "M 529.6,36 L 529.6,72.5", "M 296,36 L 217,36", "M 245.6,36 L 245.6,72.5"],
                ["M 580,36 L 529.6,36 L 529.6,-0.5", "M 245.6,-0.5 L 245.6,72.5"],
                ["M 296,36 L 245.6,36 L 245.6,-0.5"]
            ],
            graph.Rows.Select(static x => x.Lines.Select(static y => y.Data)));
        Assert.Equal([2, 0, 0], graph.Rows.Select(static x => x.Arrows.Count));
    }

    [Fact]
    public void SharedLineHasMaximumThickness()
    {
        var graph = CreateGraph(
            PlanSamples.CreateOperator("b") with { ActualRows = 9 },
            PlanSamples.CreateOperator("c"),
            PlanSamples.CreateOperator("d") with { ActualRows = 99 });

        Assert.Equal(
            [
                [(2.0, "M 296,36 L 245.6,36"), (3, "M 245.6,72.5 L 245.6,36 L 219,36")],
                [(1, "M 296,36 L 245.6,36"), (3, "M 245.6,-0.5 L 245.6,72.5")],
                [(3, "M 296,36 L 245.6,36 L 245.6,-0.5")]
            ],
            graph.Rows.Select(static x => x.Lines.Select(static y => (y.Thickness, y.Data))));
    }

    private static PlanGraph CreateGraph(params PlanOperator[] children) => new(PlanSamples.CreateNode(PlanSamples.CreateOperator("a", children)));
}
