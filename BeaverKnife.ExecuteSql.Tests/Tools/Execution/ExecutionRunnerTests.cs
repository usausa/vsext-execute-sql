namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Commands;

public sealed class ExecutionRunnerTests
{
    private const string Script = "a;\n  b;\nc;\nd;";

    [Fact]
    public async Task StatementsAreExecutedInOrder()
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, "x", "base"), changeDirectory: x => engine.Calls.Add($"move {x}"));

        Assert.Equal(["move base", "open x 1", "execute a;", "execute b;", "execute c;", "execute d;", "close"], engine.Calls);
        Assert.Equal(0, result.ExitCode);
        Assert.Collection(
            result.Events,
            static x => Assert.Equal(new StartEvent(7, 1, CliApplication.ToolVersion, "Fake 1.0"), x),
            static x => Assert.Equal(ExecutionStatus.Ok, Assert.IsType<EndEvent>(x).Status));
    }

    [Theory]
    [InlineData("a;", "", 1)]
    [InlineData("b;", """{"event":"message","severity":"warning","text":"2 statements were not executed."}""", 2)]
    [InlineData("c;", """{"event":"message","severity":"warning","text":"1 statement was not executed."}""", 3)]
    [InlineData("d;", "", 4)]
    public async Task ExecutionStopsAtError(string failed, string message, int executed)
    {
        var engine = CreateFailingEngine(failed, new InvalidOperationException("failed"));
        var script = failed == "a;" ? "a;" : Script;

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(script));

        Assert.Equal(executed, engine.Calls.Count(static x => x.StartsWith("execute", StringComparison.Ordinal)));
        Assert.Equal("close", engine.Calls[^1]);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(message.Length == 0 ? [] : [message], result.Body.Skip(1));
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task ExecutionContinuesAfterError()
    {
        var engine = CreateFailingEngine("b;", new InvalidOperationException("failed"));

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, continueOnError: true));

        Assert.Equal(["execute a;", "execute b;", "execute c;", "execute d;"], engine.Calls[1..^1]);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"failed","line":2,"column":3}"""], result.Body);
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task MessagesOfInnerExceptionsAreIncluded()
    {
        var engine = CreateFailingEngine("a;", new InvalidOperationException("x.", new InvalidOperationException("y.", new InvalidOperationException("x."))));

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a;"));

        Assert.Equal(["""{"event":"error","text":"x. y.","line":1,"column":1}"""], result.Body);
    }

    [Fact]
    public async Task ConnectionErrorIsWritten()
    {
        var engine = new FakeEngine { Opening = static _ => Task.FromException(new ConnectionException("14", "Cannot open 'x'.", new InvalidOperationException("y"))) };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script));

        Assert.Equal(2, result.ExitCode);
        Assert.Equal(["""{"event":"error","code":"14","text":"Cannot open 'x'. y"}"""], result.Body);
        Assert.Equal(ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
        Assert.Equal(2, result.Events.Count);
    }

    [Theory]
    [InlineData("return", false)]
    [InlineData("return", true)]
    [InlineData("cancel", false)]
    [InlineData("fail", true)]
    public async Task CanceledStatementIsLast(string end, bool continueOnError)
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Execute = async (unit, token) =>
            {
                if (unit.Keyword != "B")
                {
                    return;
                }

                input.Close();
                await Task.Delay(Timeout.InfiniteTimeSpan, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (end != "return")
                {
                    throw end == "fail" ? new InvalidOperationException("failed") : new OperationCanceledException(token);
                }
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, continueOnError: continueOnError), input);

        Assert.Equal(["execute a;", "execute b;", "close"], engine.Calls[1..]);
        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"warning","text":"2 statements were not executed."}"""], result.Body);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task CanceledConnectionIsNotError()
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Opening = token =>
            {
                input.Close();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script), input);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(Assert.Single(result.Events)).Status);
    }

    [Fact]
    public async Task ErrorBeforeCancelIsKept()
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Execute = (unit, token) =>
            {
                if (unit.Keyword == "A")
                {
                    return Task.FromException(new InvalidOperationException("failed"));
                }

                input.Close();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a; b;", continueOnError: true), input);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"failed","line":1,"column":1}"""], result.Body);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task ElapsedTimeDoesNotIncludeConnection()
    {
        var watch = new Stopwatch();
        var engine = new FakeEngine
        {
            Opening = async token =>
            {
                await Task.Delay(500, token).ConfigureAwait(true);
                watch.Start();
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script));

        var elapsed = Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs;
        Assert.InRange(elapsed, 0, watch.Elapsed.TotalMilliseconds + 0.1);
        Assert.Equal(Math.Round(elapsed, 1), elapsed);
    }

    [Theory]
    [InlineData("a;\n.mode csv", """{"event":"error","text":"'.mode' is a command of another tool. Nothing was executed.","line":2,"column":1}""")]
    [InlineData("a;\n b\0", """{"event":"error","text":"The SQL contains a NUL character. Nothing was executed.","line":2,"column":3}""")]
    public async Task UnsupportedTextIsNotExecuted(string sql, string message)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(sql));

        Assert.Empty(engine.Calls);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal([message], result.Body);
    }

    [Fact]
    public async Task TextWithoutStatementIsNotExecuted()
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("-- a\n;"));

        Assert.Empty(engine.Calls);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["""{"event":"message","severity":"info","text":"There is no statement to execute."}"""], result.Body);
        Assert.Equal(ExecutionStatus.Ok, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Theory]
    [InlineData(PlanMode.Estimated)]
    [InlineData(PlanMode.Actual)]
    public async Task PlanIsNotSupported(PlanMode plan)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest(Script, plan: plan));

        Assert.Empty(engine.Calls);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"Execution plans are not supported. Nothing was executed."}"""], result.Body);
    }

    private static FakeEngine CreateFailingEngine(string statement, Exception exception) => new()
    {
        Execute = (unit, _) => unit.Text.Trim() == statement ? Task.FromException(exception) : Task.CompletedTask
    };
}
