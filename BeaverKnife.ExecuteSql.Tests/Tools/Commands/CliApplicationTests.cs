namespace BeaverKnife.ExecuteSql.Tools.Commands;

public sealed class CliApplicationTests
{
    [Fact]
    public async Task HelpShowsDescription()
    {
        var output = new StringWriter();
        await using var outputScope = output.ConfigureAwait(true);
        var error = new StringWriter();
        await using var errorScope = error.ConfigureAwait(true);

        var exitCode = await new CliApplication("Execute SQL files.", output, error).RunAsync(["--help"], TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Contains("Execute SQL files.", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, error.ToString());
    }
}
