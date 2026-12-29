namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanNodeTests
{
    [Fact]
    public void ValuesAreShown()
    {
        var node = PlanSamples.CreateNode(new PlanOperator(1, PlanKind.IndexSeek, "Index Seek")
        {
            Detail = "Inner Join",
            Role = "SubPlan 1",
            Target = new PlanObject { Table = "t", Index = "i" },
            Condition = "a = 1",
            EstimatedRows = 10,
            ActualRows = 12340,
            Loops = 3,
            SelfMs = 1.5,
            LogicalReads = 7,
            Warnings = ["x", "y"],
            Properties = [new PlanProperty("p", "v")]
        });

        Assert.Equal(("Index Seek", "Inner Join [SubPlan 1]", "t.i", "a = 1", $"x{Environment.NewLine}y"), (node.Name, node.Detail, node.Target, node.Condition, node.Warning));
        Assert.Equal(("1.50", "100.0%", "10", "12,340", "↑ 1,234", "3", "7"), (node.Time, node.Percentage, node.EstimatedRows, node.ActualRows, node.Factor, node.Loops, node.Reads));
        Assert.Equal(("High", "High", 1), (node.Heat, node.Mismatch, node.Bar));
        Assert.Equal(["Self time (ms)", "Estimated rows", "Actual rows", "Loops", "Logical reads"], node.Figures.Select(static x => x.Name));
        Assert.Equal([("p", "v")], node.Properties.Select(static x => (x.Name, x.Value)));
    }

    [Fact]
    public void MissingValuesAreEmpty()
    {
        var node = PlanSamples.CreateNode(PlanSamples.CreateOperator("a"));

        Assert.All([node.Detail, node.Target, node.Condition, node.Warning, node.Time, node.Percentage, node.EstimatedRows, node.ActualRows, node.Factor, node.Loops, node.Reads], Assert.Empty);
        Assert.Empty(node.Figures);
        Assert.Null(node.Rows);
    }

    [Theory]
    [InlineData(0.0, 0.0, "1")]
    [InlineData(0.01, 1.0, "1")]
    [InlineData(20.0, 0.0, "↓ 20")]
    [InlineData(0.0, 30.0, "↑ 30")]
    [InlineData(1.0, null, "")]
    [InlineData(null, 1.0, "")]
    public void FactorCountsAtLeastOneRow(double? estimated, double? actual, string expected)
    {
        Assert.Equal(expected, PlanSamples.CreateNode(PlanSamples.CreateOperator("a") with { EstimatedRows = estimated, ActualRows = actual }).Factor);
    }

    [Fact]
    public void NodesAreEnumeratedFromTop()
    {
        var node = PlanSamples.CreateNode(PlanSamples.CreateOperator("a", PlanSamples.CreateOperator("b", PlanSamples.CreateOperator("c")), PlanSamples.CreateOperator("d")));

        Assert.Equal(["a", "b", "c", "d"], node.Enumerate().Select(static x => x.Name));
    }
}
