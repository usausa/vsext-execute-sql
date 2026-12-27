namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class RequestHandlerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("{\n")]
    [InlineData("""{"protocol":2}""")]
    public async Task InvalidRequestIsRejected(string input)
    {
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, new CliClient { Input = Encoding.UTF8.GetBytes(input) });

        Assert.Empty(engine.Calls);
        Assert.Equal(2, result.ExitCode);
        Assert.Collection(
            result.Events,
            static x =>
            {
                var error = Assert.IsType<ErrorEvent>(x);
                Assert.Equal(ErrorEvent.ProtocolCode, error.Code);
                Assert.Equal(1, error.Protocol);
            },
            static x => Assert.Equal(new EndEvent(ExecutionStatus.Error, 0), x));
    }

    [Fact]
    public async Task FirstLineIsRead()
    {
        var input = new RequestInput();
        var engine = new FakeEngine { Execute = (_, _) => input.WriteAsync("x\n") };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("'日本😀'"), input);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("execute '日本😀'", engine.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosedInputCancelsExecution(bool isBroken)
    {
        var input = new RequestInput();
        var engine = new FakeEngine
        {
            Execute = (_, token) =>
            {
                input.Close(isBroken ? new IOException() : null);
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
        };

        var result = await RequestClient.RunAsync(engine, RequestClient.CreateRequest("a; b;"), input);

        Assert.Equal(["execute a;", "close"], engine.Calls[1..]);
        Assert.Equal(130, result.ExitCode);
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Theory]
    [InlineData("""{"id":7,"confirm":false}""", 130, "")]
    [InlineData(null, 130, "")]
    [InlineData("""{"id":8,"confirm":true}""", 2, "Invalid value for 'id'.")]
    [InlineData("""{"id":7}""", 2, "Missing key 'confirm'.")]
    public async Task UnconfirmedRequestIsNotExecuted(string? answer, int exitCode, string error)
    {
        var input = new RequestInput();
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(
            engine,
            RequestClient.CreateRequest("all;", confirm: ConfirmMode.WithoutWhere),
            input,
            x =>
            {
                if (!x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    return;
                }

                if (answer is null)
                {
                    input.Close();
                }
                else
                {
                    _ = input.WriteAsync(answer + "\n");
                }
            });

        Assert.Empty(engine.Calls);
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Equal(error.Length == 0 ? [] : [error], result.Events.OfType<ErrorEvent>().Select(static x => x.Text));
        Assert.Equal(exitCode == 130 ? ExecutionStatus.Canceled : ExecutionStatus.Error, Assert.IsType<EndEvent>(result.Events[^1]).Status);
    }

    [Fact]
    public async Task CancelStopsExecution()
    {
        using var source = new CancellationTokenSource();
        var input = new RequestInput();
        await input.WriteAsync(RequestWriter.WriteRequest(RequestClient.CreateRequest("a; b;")) + "\n");
        var engine = CreateEngine(source);

        var result = await RequestClient.RunAsync(engine, new CliClient { OpenInput = input.Open, CancellationToken = source.Token });

        Assert.Equal(["execute a;", "close"], engine.Calls[1..]);
        Assert.Equal(130, result.ExitCode);
    }

    private static FakeEngine CreateEngine(CancellationTokenSource source) => new()
    {
        Execute = (_, token) =>
        {
            source.CancelAfter(0);
            return Task.Delay(Timeout.InfiniteTimeSpan, token);
        }
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelBeforeRequestWritesNothing(bool isTerminal)
    {
        using var source = new CancellationTokenSource();
        var input = new RequestInput();
        if (isTerminal)
        {
            input.Close(new OperationCanceledException());
        }
        else
        {
            source.CancelAfter(100);
        }

        var result = await new CliClient { OpenInput = input.Open, CancellationToken = source.Token }.RunAsync(new FakeEngine(), "request");

        Assert.Equal(new CliResult(130, string.Empty, string.Empty), result);
    }
}
