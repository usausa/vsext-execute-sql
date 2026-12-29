namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class PlanGraphTests
{
    [Fact]
    public void ChildrenArePlacedOnRight()
    {
        var graph = new PlanGraph(PlanSamples.CreateNode(PlanSamples.CreateOperator(
            "a",
            PlanSamples.CreateOperator("b", PlanSamples.CreateOperator("c"), PlanSamples.CreateOperator("d")),
            PlanSamples.CreateOperator("e"))));

        var first = graph.Cards[0];
        var step = graph.Cards[1].X - first.X;
        var line = graph.Cards[3].Y - first.Y;
        Assert.Equal(
            [("a", 0.0, 0.0), ("b", 1, 0), ("c", 2, 0), ("d", 2, 1), ("e", 1, 2)],
            graph.Cards.Select(x => (x.Node.Name, (x.X - first.X) / step, (x.Y - first.Y) / line)));
        Assert.True(line > first.Height);
        Assert.True(step > first.Width);
        Assert.Equal(graph.Width, graph.Cards.Max(static x => x.X + x.Width) + first.X);
        Assert.Equal(graph.Height, graph.Cards.Max(static x => x.Y + x.Height) + first.Y);
        Assert.Equal(4, graph.Edges.Count);
    }

    [Fact]
    public void EdgeShowsRows()
    {
        var graph = new PlanGraph(PlanSamples.CreateNode(PlanSamples.CreateOperator(
            "a",
            PlanSamples.CreateOperator("b") with { ActualRows = 1000, EstimatedRows = 5 },
            PlanSamples.CreateOperator("c") with { EstimatedRows = 10 },
            PlanSamples.CreateOperator("d"))));

        Assert.Equal(["1,000", "10", string.Empty], graph.Edges.Select(static x => x.Label));
        Assert.True(graph.Edges[0].Thickness > graph.Edges[1].Thickness);
        Assert.Equal(1, graph.Edges[2].Thickness);
    }
}
