namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

public sealed class ExecutionPresenterTests
{
    private const string FilePath = @"C:\App\query.sql";

    private readonly ResultModel model = new SqlExecutor().Model;

    private readonly ExecutionPresenter presenter;

    public ExecutionPresenterTests()
    {
        model.Tabs[0].IsReady = true;
        presenter = new ExecutionPresenter(model, new SqlSource(FilePath, "x", 3, 5), "dev: app.db");
    }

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

    [Fact]
    public void UnexpectedExitIsShown()
    {
        presenter.Complete(new ToolOutcome(-5, "detail"));

        Assert.Equal("Failed  |  dev: app.db", model.Status);
        Assert.Equal([(MessageKind.Error, $"The tool ended unexpectedly with exit code -5.{Environment.NewLine}detail")], model.Messages.Select(static x => (x.Kind, x.Text)));
    }

    [Fact]
    public async Task ConfirmationIsRefused()
    {
        var answer = await presenter.ConfirmAsync(new ConfirmEvent(1, ConfirmReason.Changes, ["INSERT", "DELETE"], "app.db", null));

        Assert.False(answer);
        Assert.Equal(["INSERT, DELETE must be confirmed before execution. Nothing was executed."], model.Messages.Select(static x => x.Text));
    }
}
