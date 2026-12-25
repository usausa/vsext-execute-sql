namespace BeaverKnife.ExecuteSql.Tools.Commands;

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

        var result = await RequestClient.RunAsync(engine, input);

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
        var engine = new FakeEngine();

        var result = await RequestClient.RunAsync(engine, RequestWriter.WriteRequest(RequestClient.CreateRequest("'日本😀'")) + "\nx");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("execute '日本😀'", engine.Calls);
    }
}
