namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class PlanTabTests
{
    private readonly PlanTab tab = new(PlanSamples.CreateEvent(PlanSamples.CreateStatement("SELECT\r\n  1") with { ElapsedMs = 1234.5 }));

    public PlanTabTests()
    {
        tab.IsReady = true;
    }

    [Fact]
    public void StatementsAreShown()
    {
        tab.Add(PlanSamples.CreateEvent(PlanSamples.CreateStatement(new string('x', 201))));

        Assert.Equal(["1:  1,234.50 ms  SELECT 1", $"2:  {new string('x', 200)}..."], tab.Statements);
    }

    [Fact]
    public void SelectedStatementIsShown()
    {
        tab.Add(PlanSamples.CreateEvent(PlanSamples.CreateStatement(root: PlanSamples.CreateOperator("x"))));
        var first = tab.Current;

        tab.SelectedIndex = -1;
        Assert.Same(first, tab.Current);

        tab.SelectedIndex = 1;
        Assert.Equal("x", tab.Current.Root.Name);
        Assert.Null(tab.Current.Graph);
    }

    [Fact]
    public void GraphIsCreatedWhenSelected()
    {
        tab.Add(PlanSamples.CreateEvent());
        Assert.Null(tab.Current.Graph);

        tab.IsGraph = true;
        tab.IsTree = false;
        Assert.NotNull(tab.Current.Graph);
        Assert.False(tab.IsTree);

        tab.SelectedIndex = 1;
        Assert.NotNull(tab.Current.Graph);

        tab.IsTree = true;
        Assert.False(tab.IsGraph);
    }
}
