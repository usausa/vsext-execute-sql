namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PlanViewTests
{
    [Fact]
    public void SummaryIsShown()
    {
        var statement = PlanSamples.CreateStatement() with { Cost = 3.3893, PlanningMs = 1.234 };

        Assert.Equal("Actual plan  |  planning 1.23 ms  |  cost 3.3893  |  3 operators", new PlanView(PlanSamples.CreateEvent(statement)).Summary);
        Assert.Equal("Estimated plan  |  1 operator", new PlanView(PlanSamples.CreateEvent(PlanSamples.CreateStatement(root: PlanSamples.CreateOperator("a")), PlanMode.Estimated)).Summary);
    }

    [Fact]
    public void NotesAreShown()
    {
        var statement = PlanSamples.CreateStatement() with { Properties = [new PlanProperty("a", "1"), new PlanProperty("b", "2")], Warnings = ["w"], Suggestions = [new PlanSuggestion("s", "q"), new PlanSuggestion("t", null)] };
        var notes = new PlanView(PlanSamples.CreateEvent(statement)).Notes;

        Assert.Equal(["a: 1  |  b: 2", "w", "s", "t"], notes.Select(static x => x.Text));
        Assert.Equal([null, null, "q", "t"], notes.Select(static x => x.CopyText));
    }

    [Fact]
    public void ColumnsWithoutValuesHaveNoWidth()
    {
        var root = PlanSamples.CreateOperator("a", PlanSamples.CreateOperator("b") with { SelfCost = 1, EstimatedRows = 1 });
        var columns = new PlanView(PlanSamples.CreateEvent(PlanSamples.CreateStatement(root: root))).Columns;

        Assert.Equal("Cost %", columns.PercentageTitle);
        Assert.Equal([false, true, true, false, false, false, false], new[] { columns.Time, columns.Percentage, columns.EstimatedRows, columns.ActualRows, columns.Factor, columns.Loops, columns.Reads }.Select(static x => x > 0));
    }

    [Fact]
    public void OnlyOneOperatorIsSelected()
    {
        var view = new PlanView(PlanSamples.CreateEvent());
        Assert.Null(view.Selected);

        view.Root.Children[0].IsSelected = true;
        view.Root.Children[1].IsSelected = true;

        Assert.Same(view.Root.Children[1], view.Selected);
        Assert.Equal([false, false, true], view.Root.Enumerate().Select(static x => x.IsSelected));
    }

    [Fact]
    public async Task SelectCommandSelectsOperator()
    {
        var view = new PlanView(PlanSamples.CreateEvent()) { Root = { IsSelected = true } };

        await view.SelectCommand.ExecuteAsync(view.Root.Children[0], null!, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Same(view.Root.Children[0], view.Selected);
        Assert.False(view.Root.IsSelected);
    }
}
