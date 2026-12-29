namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class PlanTabTests
{
    private readonly List<bool> views = [];

    private readonly PlanTab tab;

    public PlanTabTests()
    {
        tab = new PlanTab(PlanSamples.CreateEvent(PlanSamples.CreateStatement("SELECT\r\n  1") with { ElapsedMs = 1234.5 }), @"C:\App\query.sql", false, views.Add) { IsReady = true };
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
        Assert.Equal([true, false], views);
    }

    [Fact]
    public void GraphIsShownFirst()
    {
        var graph = new PlanTab(PlanSamples.CreateEvent(), "query.sql", true, views.Add);

        Assert.True(graph.IsGraph);
        Assert.NotNull(graph.Current.Graph);
        Assert.Empty(views);
    }

    [Fact]
    public void SelectedPlanIsSaved()
    {
        Assert.Equal("query.json", tab.CreateFile().Options.InitialFileName);

        tab.Add(PlanSamples.CreateEvent() with { Format = "sqlserver-xml", Raw = "<x />" });
        Assert.Equal("query-1.json", tab.CreateFile().Options.InitialFileName);

        tab.SelectedIndex = 1;
        var file = tab.CreateFile();
        Assert.Equal("query-2.sqlplan", file.Options.InitialFileName);
        Assert.Equal("<x />", file.Text);
    }
}
