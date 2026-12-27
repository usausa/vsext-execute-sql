namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class ConfirmPromptTests : IDisposable
{
    private const string Question = "Are you sure? (y/n) ";

    private const string Canceled = "\nCanceled.\n";

    private readonly TempDirectory directory = new();

    private readonly FakeEngine engine = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Theory]
    [InlineData("changes", "a; some; some;", "SOME will be executed on 'prod' (Data Source=x, main).\n")]
    [InlineData("changes", "both;", "SOME, ALL will be executed on 'prod' (Data Source=x, main).\nThere is an UPDATE or DELETE without WHERE.\n")]
    [InlineData("withoutWhere", "both;", "ALL will be executed on 'prod' (Data Source=x, main).\nThere is an UPDATE or DELETE without WHERE.\n")]
    public async Task ChangesAreShown(string confirm, string sql, string expected)
    {
        WriteFiles($$""", "confirm": "{{confirm}}" """, sql);

        var result = await RunAsync("y\n");

        Assert.Equal(new CliResult(0, string.Empty, expected + Question), result);
        Assert.Contains("open Data Source=x 0", engine.Calls);
    }

    [Theory]
    [InlineData("y\n", true, 1)]
    [InlineData("Yes\n", true, 1)]
    [InlineData("\n yes \n", true, 2)]
    [InlineData("n\n", false, 1)]
    [InlineData("NO\n", false, 1)]
    [InlineData("ye\nn\ny\n", false, 2)]
    public async Task AnswerIsRead(string answer, bool isExecuted, int questions)
    {
        WriteFiles(""", "confirm": "changes" """, "some;");

        var result = await RunAsync(answer);

        Assert.Equal(isExecuted ? 0 : 130, result.ExitCode);
        Assert.Equal(isExecuted, engine.Calls.Count > 0);
        Assert.EndsWith(").\n" + String.Concat(Enumerable.Repeat(Question, questions)) + (isExecuted ? string.Empty : "Canceled.\n"), result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndOfInputIsNotConfirmed(bool isCanceled)
    {
        WriteFiles(""", "confirm": "changes" """, "some;");
        var input = new RequestInput();
        input.Close(isCanceled ? new OperationCanceledException() : null);

        var result = await RunAsync(new CliClient { CurrentDirectory = directory.Path, OpenInput = input.Open, IsTerminal = true });

        Assert.Equal(130, result.ExitCode);
        Assert.EndsWith(Question + Canceled, result.Error, StringComparison.Ordinal);
        Assert.Empty(engine.Calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public async Task CancelStopsWaiting(int delay)
    {
        WriteFiles(""", "confirm": "changes" """, "some;");
        using var source = new CancellationTokenSource();

        var result = await RunAsync(new CliClient { CurrentDirectory = directory.Path, OpenInput = CreateInput(source, delay), IsTerminal = true, CancellationToken = source.Token });

        Assert.Equal(130, result.ExitCode);
        Assert.EndsWith(Question + Canceled, result.Error, StringComparison.Ordinal);
        Assert.Empty(engine.Calls);
    }

    private static Func<Stream> CreateInput(CancellationTokenSource source, int delay) => () =>
    {
        source.CancelAfter(delay);
        return new UnresponsiveStream();
    };

    [Theory]
    [InlineData("table", "")]
    [InlineData("json", "{\"results\":[],\"affected\":[],\"messages\":[],\"errors\":[{\"text\":\"")]
    public async Task ConfirmationNeedsTerminal(string format, string output)
    {
        const string message = "SOME on 'prod' must be confirmed, but there is no terminal. Use '--yes' to execute without confirmation. Nothing was executed.";
        WriteFiles(""", "confirm": "changes" """, "some;");

        var result = await RunAsync(new CliClient { CurrentDirectory = directory.Path, Input = "y\n"u8.ToArray() }, "--format", format);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith(output + (output.Length == 0 ? string.Empty : message), result.Output, StringComparison.Ordinal);
        Assert.Equal(output.Length == 0 ? $"error: {message}\n" : string.Empty, result.Error);
        Assert.Empty(engine.Calls);
    }

    [Theory]
    [InlineData("", "both;")]
    [InlineData(""", "confirm": "never" """, "both;")]
    [InlineData(""", "confirm": "withoutWhere" """, "some;")]
    [InlineData(""", "confirm": "changes" """, "both;", "--yes")]
    [InlineData(""", "confirm": "changes" """, "both;", "--connection-string", "Data Source=x")]
    public async Task ConfirmationIsNotNeeded(string confirm, string sql, params string[] options)
    {
        WriteFiles(confirm, sql);

        var result = await RunAsync(new CliClient { CurrentDirectory = directory.Path }, options);

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Contains($"execute {sql}", engine.Calls);
    }

    private void WriteFiles(string confirm, string sql)
    {
        directory.Write(ConfigurationKeys.FileName, $$"""{ "connections": { "prod": { "provider": "sqlite", "connectionString": "Data Source=x"{{confirm}} } } }""");
        directory.Write("query.sql", sql);
    }

    private Task<CliResult> RunAsync(string answer) =>
        RunAsync(new CliClient { CurrentDirectory = directory.Path, Input = Encoding.UTF8.GetBytes(answer), IsTerminal = true });

    private async Task<CliResult> RunAsync(CliClient client, params string[] options)
    {
        var result = await client.RunAsync(engine, ["run", "query.sql", .. options]).ConfigureAwait(true);
        return result with { Error = result.Error.ReplaceLineEndings("\n") };
    }
}
