namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Connections;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;
using BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class ExecutionPresenterTests
{
    private const string FilePath = @"C:\App\query.sql";

    private readonly ResultModel model = new SqlExecutor(new OpenDocuments(new FakeDocumentService()), new ConnectionList(), new ConfigurationLocator(new FakeSolutionService())).Model;

    private readonly ExecutionPresenter presenter;

    public ExecutionPresenterTests()
    {
        model.Tabs[0].IsReady = true;
        presenter = new ExecutionPresenter(model, new SqlSource(FilePath, "x", 3, 5), DatabaseProvider.Sqlite, "dev: app.db", CreatePlanTab);
    }

    private static PlanTab CreatePlanTab(PlanEvent plan) => new(plan, FilePath, false, static _ => { });

    [Fact]
    public void MessagesAreShown()
    {
        presenter.Receive(new AffectedEvent(1, "INSERT"));
        presenter.Receive(new AffectedEvent(1234, "UPDATE"));
        presenter.Receive(new MessageEvent(MessageSeverity.Info, "info"));
        presenter.Receive(new MessageEvent(MessageSeverity.Warning, "warning"));
        presenter.Receive(new ErrorEvent("1", "text") { Line = 1, Column = 2 });
        presenter.Receive(new ErrorEvent(null, "text"));

        Assert.Equal(
            [
                (MessageKind.Information, "(1 row affected)", string.Empty),
                (MessageKind.Information, "(1,234 rows affected)", string.Empty),
                (MessageKind.Information, "info", string.Empty),
                (MessageKind.Warning, "warning", string.Empty),
                (MessageKind.Error, "Error 1: text", "3, 6"),
                (MessageKind.Error, "text", string.Empty)
            ],
            model.Messages.Select(static x => (x.Kind, x.Text, x.Position)));
        Assert.Equal(new FileLocation(FilePath, 3, 6), model.Messages[4].Location);
    }

    [Theory]
    [InlineData("ok", 12.4, "Completed  |  12 ms  |  dev: app.db")]
    [InlineData("canceled", 1234, "Canceled  |  1.2 s  |  dev: app.db")]
    [InlineData("error", 0, "Failed  |  0 ms  |  dev: app.db")]
    public void EndIsShownInStatus(string status, double elapsed, string expected)
    {
        presenter.Receive(EventReader.Read($$"""{"event":"end","status":"{{status}}","elapsedMs":{{elapsed}}}""")!);
        presenter.Complete(new ToolOutcome(0, string.Empty));

        Assert.Equal(expected, model.Status);
        Assert.Empty(model.Messages);
    }

    [Theory]
    [InlineData(1L, 1L, null, null, "1 row")]
    [InlineData(1000L, null, null, null, "1,000 rows (incomplete)")]
    [InlineData(1000L, 1000L, 2L, 2L, "1,002 rows in 2 results")]
    [InlineData(1000L, 1000L, 2L, 3L, "1,002 rows in 2 results (incomplete)")]
    public void RowsAreShownInStatus(long rows, long? total, long? secondRows, long? secondTotal, string expected)
    {
        presenter.Receive(new ResultSetEndEvent(0, rows, total));
        if (secondRows is { } value)
        {
            presenter.Receive(new ResultSetEndEvent(1, value, secondTotal));
        }

        presenter.Receive(new EndEvent(ExecutionStatus.Ok, 1));
        presenter.Complete(new ToolOutcome(0, string.Empty));

        Assert.Equal($"Completed  |  {expected}  |  1 ms  |  dev: app.db", model.Status);
    }

    [Theory]
    [InlineData(1000L, 1000L, "Result 1 (1,000)")]
    [InlineData(1000L, null, "Result 1 (1,000+)")]
    [InlineData(1000L, 3000L, "Result 1 (1,000 of 3,000)")]
    public void CountIsShownInTitle(long rows, long? total, string expected)
    {
        ReceiveResult(0, [["1"], [null]], rows, total);

        Assert.Equal([expected, "Messages"], model.Tabs.Select(static x => x.Title));
    }

    [Fact]
    public void FirstResultIsSelected()
    {
        ReceiveResult(0, [["1"], [null]]);
        ReceiveResult(1, []);
        Complete(ExecutionStatus.Ok);

        Assert.Equal(["Result 1 (2)", "Result 2 (0)", "Messages"], model.Tabs.Select(static x => x.Title));
        Assert.Equal([true, false, false], model.Tabs.Select(static x => x.IsSelected));
        Assert.Equal(["1", null], model.Tables.First().Rows.Select(static x => x.Cells[0]));
    }

    [Fact]
    public void RowsAreAddedToSameTable()
    {
        presenter.Receive(CreateResultSet(0));
        presenter.Receive(new RowsEvent(0, [["1"]]));
        presenter.Receive(new RowsEvent(0, [["2"], ["3"]]));
        presenter.Receive(new ResultSetEndEvent(0, 3, 3));

        var table = Assert.Single(model.Tables);
        Assert.Single(table.Rows);
        table.IsReady = true;
        Assert.Equal(["1", "2", "3"], table.Rows.Select(static x => x.Cells[0]));
        Assert.Equal("Result 1 (3)", table.Title);
    }

    [Fact]
    public void PlansAreShownInOneTab()
    {
        presenter.Receive(PlanSamples.CreateEvent());
        ReceiveResult(0, [["1"]]);
        presenter.Receive(PlanSamples.CreateEvent());
        ReceiveResult(1, [["1"]]);
        Complete(ExecutionStatus.Ok);

        Assert.Equal(["Result 1 (1)", "Result 2 (1)", "Plan", "Messages"], model.Tabs.Select(static x => x.Title));
        Assert.Equal([false, false, true, false], model.Tabs.Select(static x => x.IsSelected));
        model.Tabs[2].IsReady = true;
        Assert.Equal(2, Assert.IsType<PlanTab>(model.Tabs[2]).Statements.Count);
    }

    [Fact]
    public void PlanIsSelectedAfterResult()
    {
        ReceiveResult(0, [["1"]]);
        presenter.Receive(PlanSamples.CreateEvent());

        Assert.Equal([false, true, false], model.Tabs.Select(static x => x.IsSelected));
    }

    [Fact]
    public void PlansOverLimitAreCounted()
    {
        for (var i = 0; i < 101; i++)
        {
            presenter.Receive(PlanSamples.CreateEvent());
        }

        Complete(ExecutionStatus.Ok);

        model.Tabs[0].IsReady = true;
        Assert.Equal(100, Assert.IsType<PlanTab>(model.Tabs[0]).Statements.Count);
        Assert.Equal(["Only the first 100 execution plans are shown. 1 more plan was returned."], model.Messages.Select(static x => x.Text));
    }

    [Fact]
    public void SecondStartClearsPlans()
    {
        presenter.Receive(new StartEvent(1, 1, "1.0.0", "SQLite"));
        presenter.Receive(PlanSamples.CreateEvent());
        presenter.Receive(new StartEvent(1, 1, "1.0.0", "SQLite"));
        presenter.Receive(PlanSamples.CreateEvent());

        model.Tabs[0].IsReady = true;
        Assert.Single(Assert.IsType<PlanTab>(model.Tabs[0]).Statements);
        Assert.Equal(2, model.Tabs.Count);
    }

    [Fact]
    public void MessagesAreSelectedOnError()
    {
        ReceiveResult(0, [["1"]]);
        presenter.Receive(new ErrorEvent("1", "text"));
        Complete(ExecutionStatus.Error);

        Assert.Equal([false, true], model.Tabs.Select(static x => x.IsSelected));
    }

    [Fact]
    public void ResultsOverLimitAreCounted()
    {
        for (var i = 0; i < 102; i++)
        {
            ReceiveResult(i, [["1"]]);
        }

        Complete(ExecutionStatus.Ok);

        Assert.Equal(100, model.Tables.Count());
        Assert.Equal(["Only the first 100 results are shown. 2 more results were returned."], model.Messages.Select(static x => x.Text));
        Assert.StartsWith("Completed  |  102 rows in 102 results", model.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void CutValuesAreShown()
    {
        presenter.Receive(CreateResultSet(0));
        presenter.Receive(new RowsEvent(0, [["1"], ["2"]]) { Cut = [new CutCell(0, 0, 10), new CutCell(1, 0, 10)] });
        presenter.Receive(new ResultSetEndEvent(0, 2, 2));
        ReceiveResult(1, [["1"]]);

        Assert.Equal(["Result 1: 2 values were cut. The maximum length is 'maxCellLength' in the configuration file."], model.Messages.Select(static x => x.Text));
    }

    [Fact]
    public void SecondStartClearsResults()
    {
        presenter.Receive(new StartEvent(1, 1, "1.0.0", "SQLite"));
        ReceiveResult(0, [["1"]]);
        presenter.Receive(new MessageEvent(MessageSeverity.Info, "first"));
        presenter.Receive(new StartEvent(1, 1, "1.0.0", "SQLite"));
        ReceiveResult(0, [["2"]]);
        Complete(ExecutionStatus.Ok);

        Assert.Equal(["2"], Assert.Single(model.Tables).Rows.Select(static x => x.Cells[0]));
        Assert.Empty(model.Messages);
        Assert.StartsWith("Completed  |  1 row  |", model.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void ClearLeavesOnlyMessages()
    {
        ReceiveResult(0, [["1"]]);

        model.Clear();

        Assert.True(Assert.Single(model.Tabs).IsSelected);
    }

    private void ReceiveResult(int index, IReadOnlyList<string?[]> rows, long? count = null, long? total = -1)
    {
        presenter.Receive(CreateResultSet(index));
        if (rows.Count > 0)
        {
            presenter.Receive(new RowsEvent(index, rows));
        }

        presenter.Receive(new ResultSetEndEvent(index, count ?? rows.Count, total == -1 ? rows.Count : total));
        if (index < 100)
        {
            model.Tables.Last().IsReady = true;
        }
    }

    private static ResultSetEvent CreateResultSet(int index) => new(index, [new ResultColumn("a", "INTEGER", ColumnKind.Number, null)]);

    private void Complete(ExecutionStatus status)
    {
        presenter.Receive(new EndEvent(status, 1));
        presenter.Complete(new ToolOutcome(0, string.Empty));
    }

    [Fact]
    public void UnexpectedExitIsShown()
    {
        presenter.Complete(new ToolOutcome(-5, "detail"));

        Assert.Equal("Failed  |  dev: app.db", model.Status);
        Assert.Equal([(MessageKind.Error, $"The tool ended unexpectedly with exit code -5.{Environment.NewLine}detail")], model.Messages.Select(static x => (x.Kind, x.Text)));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(ProtocolVersion.Current - 1, true)]
    [InlineData(ProtocolVersion.Current, true)]
    [InlineData(ProtocolVersion.Current + 1, false)]
    public void RejectionIsShown(int? protocol, bool isUpdateRequired)
    {
        presenter.Receive(new ErrorEvent(ErrorEvent.ProtocolCode, "Unknown key 'a'.") { Protocol = protocol });
        Complete(ExecutionStatus.Error);

        Assert.Equal(isUpdateRequired, presenter.IsUpdateRequired);
        Assert.Equal(
            [
                "The tool did not accept the request. Nothing was executed. Unknown key 'a'.",
                .. isUpdateRequired ? Array.Empty<string>() : ["The tool is newer than the extension. Update the extension."]
            ],
            model.Messages.Select(static x => x.Text));
        Assert.Equal("Failed  |  1 ms  |  dev: app.db", model.Status);
    }

    [Fact]
    public void OtherErrorDoesNotRequireUpdate()
    {
        presenter.Receive(new ErrorEvent("14", "text"));

        Assert.False(presenter.IsUpdateRequired);
    }

    [Fact]
    public void ClearHidesSetup()
    {
        model.SetupTitle = "Install";

        model.Clear();

        Assert.Empty(model.SetupTitle);
    }

    [Fact]
    public void TerminationIsShown()
    {
        ReceiveResult(0, [["1"]]);
        presenter.Complete(new ToolOutcome(-1, "detail", true));

        Assert.Equal("Canceled  |  dev: app.db", model.Status);
        Assert.Equal([(MessageKind.Warning, "The tool did not respond to the cancellation and was terminated.")], model.Messages.Select(static x => (x.Kind, x.Text)));
        Assert.Equal([false, true], model.Tabs.Select(static x => x.IsSelected));
    }

    [Fact]
    public void ServerMayContinueAfterTermination()
    {
        new ExecutionPresenter(model, new SqlSource(FilePath, "x", 3, 5), DatabaseProvider.MySql, "dev: app", CreatePlanTab).Complete(new ToolOutcome(-1, string.Empty, true));

        Assert.Equal(
            [
                (MessageKind.Warning, "The tool did not respond to the cancellation and was terminated."),
                (MessageKind.Warning, "The statement may still be running on the server, and its changes may be kept.")
            ],
            model.Messages.Select(static x => (x.Kind, x.Text)));
    }

    [Fact]
    public void EndIsShownEvenIfTerminated()
    {
        presenter.Receive(new EndEvent(ExecutionStatus.Canceled, 1));
        presenter.Complete(new ToolOutcome(-1, string.Empty, true));

        Assert.Equal("Canceled  |  1 ms  |  dev: app.db", model.Status);
        Assert.Empty(model.Messages);
    }
}
