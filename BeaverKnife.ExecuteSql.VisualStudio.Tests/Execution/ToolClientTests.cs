namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ToolClientTests : IDisposable
{
    private readonly TempDirectory directory = new(" a&b%c^d");

    private readonly List<ExecutionEvent> events = [];

    private readonly CancellationTokenSource source = new();

    private TimeSpan stopTimeout = TimeSpan.FromSeconds(30);

    public void Dispose()
    {
        source.Dispose();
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

    [Fact]
    public async Task InputIsClosedOnCancel()
    {
        directory.Write("start.txt", """{"event":"start","id":1,"protocol":1,"tool":"1.0.0","server":"SQLite"}""" + "\r\n");
        directory.Write("end.txt", """{"event":"end","status":"canceled","elapsedMs":1}""" + "\r\n");

        var outcome = await RunAsync(
            """
            set /p request=
            type "%~dp0start.txt"
            set /p wait=
            type "%~dp0end.txt"
            exit /b 130
            """,
            x =>
            {
                events.Add(x);
                source.Cancel();
            });

        Assert.Equal(new ToolOutcome(130, string.Empty), outcome);
        Assert.Equal([new StartEvent(1, 1, "1.0.0", "SQLite"), new EndEvent(ExecutionStatus.Canceled, 1)], events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnswerIsNotSentAfterCancel(bool isPromptClosed)
    {
        directory.Write("output.txt", """{"event":"confirm","id":1,"reason":"withoutWhere","statements":["DELETE"],"dataSource":"a.db"}""" + "\r\n");

        var outcome = await RunAsync(
            """
            set /p request=
            type "%~dp0output.txt"
            set answer=none
            set /p answer=
            set answer 1>&2
            """,
            events.Add,
            async token =>
            {
                await source.CancelAsync().ConfigureAwait(true);
                if (isPromptClosed)
                {
                    token.ThrowIfCancellationRequested();
                }

                return true;
            });

        Assert.Equal("answer=none", outcome.ErrorOutput);
        Assert.False(outcome.IsTerminated);
    }

    [Fact]
    public async Task UnresponsiveToolIsTerminated()
    {
        stopTimeout = TimeSpan.FromSeconds(0.5);
        await source.CancelAsync();
        var stopwatch = Stopwatch.StartNew();

        var outcome = await RunAsync("ping -n 21 127.0.0.1 > nul");

        Assert.True(outcome.IsTerminated);
        Assert.InRange(stopwatch.Elapsed.TotalSeconds, 0.5, 15);
    }

    private Task<ToolOutcome> RunAsync(string script, bool answer = false, string request = "SELECT 1") =>
        RunAsync(script, events.Add, _ => Task.FromResult(answer), request);

    private Task<ToolOutcome> RunAsync(string script, Action<ExecutionEvent> receive, Func<CancellationToken, Task<bool>>? confirm = null, string request = "SELECT 1")
    {
        var path = directory.Write("tool.cmd", $"@echo off\r\n{script}\r\n");
        var client = new ToolClient(path, receive, (_, token) => confirm is null ? Task.FromResult(false) : confirm(token)) { StopTimeout = stopTimeout };
        var value = new ExecuteRequest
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
        };
        return client.RunAsync(value, source.Token);
    }
}
