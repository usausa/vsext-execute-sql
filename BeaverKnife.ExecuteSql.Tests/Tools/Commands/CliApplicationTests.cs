namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class CliApplicationTests
{
    [Fact]
    public async Task HelpShowsDescriptionAndCommands()
    {
        var text = await RunAsync("--help");

        Assert.Contains("Execute SQL files.", text, StringComparison.Ordinal);
        Assert.Contains("request", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task VersionShowsOnlyNumber()
    {
        Assert.Equal(CliApplication.ToolVersion + Environment.NewLine, await RunAsync("--version"));
        Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", CliApplication.ToolVersion);
    }

    private static async Task<string> RunAsync(string argument)
    {
        var output = new StringWriter();
        await using var outputScope = output.ConfigureAwait(true);
        var error = new StringWriter();
        await using var errorScope = error.ConfigureAwait(true);
        var environment = new CliEnvironment(output, error, static () => Stream.Null, static () => Stream.Null, static _ => { });

        var exitCode = await new CliApplication("Execute SQL files.", new FakeEngine(), environment).RunAsync([argument], TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, error.ToString());
        return output.ToString();
    }
}
