namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ToolClientTests : IDisposable
{
    private readonly TempDirectory directory = new(" a&b%c^d");

    private readonly List<ExecutionEvent> events = [];

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task EventsAreReceived()
    {
        directory.Write("output.txt", """
            {"event":"start","id":1,"protocol":1,"tool":"1.0.0","server":"日本😀"}
            {"event":"unknown"}
            text
            {"event":"end","status":"ok","elapsedMs":1.5}
            """);

        var outcome = await RunAsync("""
            set /p request=
            type "%~dp0output.txt"
            exit /b 3
            """);

        Assert.Equal(new ToolOutcome(3, string.Empty), outcome);
        Assert.Equal(
            [
                new StartEvent(1, 1, "1.0.0", "日本😀"),
                new MessageEvent(MessageSeverity.Warning, "text"),
                new EndEvent(ExecutionStatus.Ok, 1.5)
            ],
            events);
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public async Task AnswerIsSent(bool answer, string expected)
    {
        directory.Write("output.txt", """{"event":"confirm","id":1,"reason":"withoutWhere","statements":["DELETE"],"dataSource":"a.db"}""" + "\r\n");

        var outcome = await RunAsync(
            """
            set /p request=
            type "%~dp0output.txt"
            set /p answer=
            set answer 1>&2
            """,
            answer);

        Assert.Equal($$"""answer={"id":1,"confirm":{{expected}}}""", outcome.ErrorOutput);
        Assert.Empty(events);
    }

    [Fact]
    public async Task EndOfErrorOutputIsKept()
    {
        var outcome = await RunAsync("for /l %%i in (1,1,25) do echo line %%i 1>&2");

        Assert.Equal(Enumerable.Range(6, 20).Select(static x => $"line {x} "), outcome.ErrorOutput.Split(Environment.NewLine));
    }

    [Fact]
    public async Task ToolMayExitWithoutReading()
    {
        var outcome = await RunAsync("exit /b 9", request: new string('x', 1_000_000));

        Assert.Equal(new ToolOutcome(9, string.Empty), outcome);
    }

    private Task<ToolOutcome> RunAsync(string script, bool answer = false, string request = "SELECT 1")
    {
        var path = directory.Write("tool.cmd", $"@echo off\r\n{script}\r\n");
        var client = new ToolClient(path, events.Add, _ => Task.FromResult(answer));
        return client.RunAsync(new ExecuteRequest
        {
            Id = 1,
            ConnectionString = "Data Source=a.db",
            BaseDirectory = directory.Path,
            Sql = request,
            MaxRows = 0,
            MaxCellLength = 0,
            CommandTimeout = 0,
            Plan = PlanMode.None,
            Confirm = ConfirmMode.Never,
            ContinueOnError = false
        });
    }
}
