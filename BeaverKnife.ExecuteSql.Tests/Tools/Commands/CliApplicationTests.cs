namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class CliApplicationTests
{
    private readonly FakeEngine engine = new();

    [Fact]
    public async Task HelpShowsDescriptionAndCommands()
    {
        var result = await new CliClient().RunAsync(engine, "--help");

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.Contains("Test.", result.Output, StringComparison.Ordinal);
        Assert.Contains("run <file>", result.Output, StringComparison.Ordinal);
        Assert.Contains("request", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelpOfRunShowsOptions()
    {
        var result = await new CliClient().RunAsync(engine, "run", "--help");

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.All(
            ["<file>", "--connection <name>", "--connection-string <value>", "--format <csv|json|ndjson|table|tsv>", "[default: table]", "--max-rows <count>", "[default: 0]", "--plan <actual|estimated>", "--continue-on-error", "--yes"],
            x => Assert.Contains(x, result.Output, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("Actual")]
    [InlineData("1")]
    public async Task UnknownPlanIsRejected(string plan)
    {
        var result = await new CliClient().RunAsync(engine, "run", "a.sql", "--plan", plan);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith($"error: Argument '{plan}' not recognized.", result.Error, StringComparison.Ordinal);
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public async Task VersionShowsOnlyNumber()
    {
        Assert.Equal(new CliResult(0, CliApplication.ToolVersion + Environment.NewLine, string.Empty), await new CliClient().RunAsync(engine, "--version"));
        Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", CliApplication.ToolVersion);
    }

    [Theory]
    [InlineData("Required command was not provided.")]
    [InlineData("Required argument 'file' missing for command: 'run'.", "run")]
    [InlineData("Argument 3 is not recognized.", "run", "a.sql", "b.sql")]
    [InlineData("Argument 3 is not recognized.", "run", "a.sql", "a.sql")]
    [InlineData("Argument 3 is not recognized.", "run", "a.sql", "b", "--connection", "b")]
    [InlineData("Argument 3 is not recognized.", "run", "-", "-")]
    [InlineData("Unrecognized option '--conection'.", "run", "--conection")]
    [InlineData("Unrecognized option '--conection-string'.", "run", "--conection-string=Password=secret")]
    [InlineData("Unrecognized option '-x'.", "run", "-x")]
    [InlineData("Unrecognized option '--conection'.", "run", "a.sql", "--conection")]
    [InlineData("Unrecognized option '--conection-string'.", "run", "a.sql", "--conection-string=Password=secret")]
    [InlineData("Unrecognized option '--conection-string'.", "run", "a.sql", "--conection-string:secret")]
    [InlineData("Required argument missing for option: '--connection'.", "run", "a.sql", "--connection")]
    [InlineData("'--connection' cannot be used with '--connection-string'.", "run", "a.sql", "--connection", "a", "--connection-string", "b=c")]
    [InlineData("Invalid value for '--connection-string'. Format of the initialization string does not conform to specification starting at index 0.", "run", "a.sql", "--connection-string", "secret")]
    [InlineData("Required argument missing for option: '--max-rows'.", "run", "a.sql", "--max-rows")]
    [InlineData("Invalid value for '--max-rows'. Use an integer from 0 to 2147483647.", "run", "a.sql", "--max-rows", "a")]
    [InlineData("Invalid value for '--max-rows'. Use an integer from 0 to 2147483647.", "run", "a.sql", "--max-rows", "-1")]
    [InlineData("Invalid value for '--max-rows'. Use an integer from 0 to 2147483647.", "run", "a.sql", "--max-rows", "1,000")]
    [InlineData("Invalid value for '--max-rows'. Use an integer from 0 to 2147483647.", "run", "a.sql", "--max-rows", "2147483648")]
    [InlineData("Required argument missing for option: '--plan'.", "run", "a.sql", "--plan")]
    [InlineData("'--plan' cannot be used with '--format csv'.", "run", "a.sql", "--plan", "actual", "--format", "csv")]
    [InlineData("'--plan' cannot be used with '--format tsv'.", "run", "a.sql", "--format", "tsv", "--plan", "estimated")]
    [InlineData("Argument 2 is not recognized.", "request", "a")]
    public async Task InvalidArgumentsAreReported(string message, params string[] args)
    {
        var result = await new CliClient().RunAsync(engine, args);

        Assert.Equal(new CliResult(2, string.Empty, $"error: {message}{Environment.NewLine}"), result);
        Assert.Empty(engine.Calls);
    }

    [Theory]
    [InlineData("run", "a.sql", "Password=secret")]
    [InlineData("run", "a.sql", "--conection-string", "Password=secret")]
    [InlineData("run", "a.sql", "--connection-string", "User", "ID=a;Password=secret")]
    [InlineData("rnu", "a.sql", "--connection-string", "Password=secret")]
    public async Task ValueOfUnrecognizedArgumentIsNotShown(params string[] args)
    {
        var result = await new CliClient().RunAsync(engine, args);

        Assert.Equal((2, string.Empty), (result.ExitCode, result.Output));
        Assert.Contains($"error: Argument {args.Length} is not recognized.", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownFormatIsReported()
    {
        var result = await new CliClient().RunAsync(engine, "run", "a.sql", "--format", "Json");

        Assert.Equal((2, string.Empty), (result.ExitCode, result.Output));
        Assert.StartsWith("error: Argument 'Json' not recognized. Must be one of:", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("json", """{"results":[],"affected":[],"messages":[],"plans":[],"errors":[{"text":"Argument 3 is not recognized."}],"status":"error","elapsedMs":0}""")]
    [InlineData("ndjson", """{"event":"error","text":"Argument 3 is not recognized."}""", """{"event":"end","status":"error","elapsedMs":0}""")]
    public async Task InvalidArgumentsAreReportedInJson(string format, params string[] lines)
    {
        var result = await new CliClient().RunAsync(engine, "run", "a.sql", "b", "--format", format);

        Assert.Equal(new CliResult(2, String.Concat(lines.Select(static x => x + "\n")), string.Empty), result);
    }

    [Fact]
    public async Task ToolWithoutEngineHasNoCommands()
    {
        var help = await new CliClient().RunAsync(null, "--help");
        var run = await new CliClient().RunAsync(null, "run", "a.sql");

        Assert.Equal(0, help.ExitCode);
        Assert.DoesNotContain("run", help.Output, StringComparison.Ordinal);
        Assert.Equal(2, run.ExitCode);
    }
}
