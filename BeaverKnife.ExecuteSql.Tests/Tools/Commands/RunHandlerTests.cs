namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Globalization;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Sqlite;

public sealed class RunHandlerTests : IDisposable
{
    private const string First = """ "a": { "provider": "sqlite", "connectionString": "Data Source=a" } """;

    private const string Second = """ "b": { "provider": "sqlite", "connectionString": "Data Source=b" } """;

    private const string Other = """ "s": { "provider": "sqlserver", "connectionString": "Data Source=s" } """;

    private readonly TempDirectory directory = new();

    private readonly FakeEngine engine = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task ConfigurationIsFoundFromDirectoryOfFile()
    {
        WriteConfiguration(First, """, "commandTimeout": 5, "maxRows": 1, "maxCellLength": 1""");
        directory.Write("Current/" + ConfigurationKeys.FileName, $$"""{ "connections": { {{Second}} } }""");
        directory.Write("Sql/Sub/query.sql", "x;");

        var result = await RunAsync("Current", "run", "../Sql/Sub/query.sql");

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Equal([$"move {directory.Path}", "open Data Source=a 5", "execute x;", "close"], engine.Calls);
    }

    [Fact]
    public async Task ConfigurationForStandardInputIsFoundFromCurrentDirectory()
    {
        WriteConfiguration(First);
        directory.Write("Current/query.sql", string.Empty);

        var result = await RunAsync("Current", "run", "-");

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Equal([$"move {directory.Path}", "open Data Source=a 0", "execute x;", "close"], engine.Calls);
    }

    [Theory]
    [InlineData("a", null, First, Second, Other)]
    [InlineData("b", null, First, Second, Other)]
    [InlineData("a", "b", First, Second, Other)]
    [InlineData(null, "b", First, Second, Other)]
    [InlineData(null, "b", Second, Other)]
    [InlineData("s", "b", Second, Other)]
    [InlineData("x", "b", Second)]
    public async Task ConnectionIsSelected(string? selected, string? option, params string[] connections)
    {
        WriteConfiguration(String.Join(',', connections), selected is null ? string.Empty : $$""", "selectedConnection": "{{selected}}" """);

        var result = await RunAsync(".", option is null ? ["run", "-"] : ["run", "-", "--connection", option]);

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Contains($"open Data Source={option ?? selected} 0", engine.Calls);
    }

    [Theory]
    [InlineData("s", "b", Second, Other)]
    [InlineData("x", "b", Second, Other)]
    [InlineData(null, "b", Second, Other)]
    public async Task OnlyConnectionOfProviderIsUsed(string? selected, string expected, params string[] connections)
    {
        WriteConfiguration(String.Join(',', connections), selected is null ? string.Empty : $$""", "selectedConnection": "{{selected}}" """);

        var result = await RunAsync(".", "run", "-");

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Contains($"open Data Source={expected} 0", engine.Calls);
    }

    [Theory]
    [InlineData("There are two or more connections. Use '--connection' with one of 'a', 'b'.", null, null, First, Second, Other)]
    [InlineData("There are two or more connections. Use '--connection' with one of 'a', 'b'.", "s", null, First, Second, Other)]
    [InlineData("There is no connection for 'sqlite'.", "s", null, Other)]
    [InlineData("There is no connection for 'sqlite'.", null, null)]
    [InlineData("The connection 's' is for 'sqlserver'. Use 'execute-sql-sqlserver'.", null, "s", First, Other)]
    [InlineData("Unknown connection 'A'. Use '--connection' with one of 'a', 'b'.", "a", "A", First, Second, Other)]
    [InlineData("Unknown connection 'x'. There is no connection for 'sqlite'.", null, "x", Other)]
    public async Task ConnectionIsNotSelected(string message, string? selected, string? option, params string[] connections)
    {
        WriteConfiguration(String.Join(',', connections), selected is null ? string.Empty : $$""", "selectedConnection": "{{selected}}" """);

        var result = await RunAsync(".", option is null ? ["run", "-"] : ["run", "-", "--connection", option]);

        AssertFailure(result, message);
    }

    [Fact]
    public async Task InvalidConfigurationIsReported()
    {
        WriteConfiguration(First, ",\n\"maxRows\": -1,\n\"x\": 1");
        var path = directory.Combine(ConfigurationKeys.FileName);

        var result = await RunAsync(".", "run", "-");

        AssertFailure(result, $"{path}(2): Invalid value for 'maxRows'. Use an integer from 0 to 2147483647.", $"{path}(3): Unknown key 'x'.");
    }

    [Fact]
    public async Task UnreadableConfigurationIsReported()
    {
        WriteConfiguration(First);
        var path = directory.Combine(ConfigurationKeys.FileName);
        var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await using var streamScope = stream.ConfigureAwait(true);

        var result = await RunAsync(".", "run", "-");

        AssertFailure(result, $"{path}: The process cannot access the file '{path}' because it is being used by another process.");
    }

    [Fact]
    public async Task MissingConfigurationIsReported()
    {
        var result = await RunAsync(".", "run", "-");

        AssertFailure(result, $"No configuration file was found in '{directory.Path}' or its parent directories. Create '.execute-sql.json', or use '--connection-string'.");
    }

    [Fact]
    public async Task ConnectionStringIsUsedWithoutConfiguration()
    {
        directory.Write(ConfigurationKeys.FileName, "{");
        directory.Write("Sql/query.sql", "x;");

        var result = await RunAsync(".", "run", "Sql/query.sql", "--connection-string", "Data Source=c");

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Equal([$"move {directory.Path}", "open Data Source=c 0", "execute x;", "close"], engine.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnvironmentVariablesAreReplaced(bool isConfiguration)
    {
        const string name = "EXECUTE_SQL_TESTS_RUN";
        const string connectionString = $"Data Source=a;Password=${{env:{name}}}";
        Environment.SetEnvironmentVariable(name, "x y");
        WriteConfiguration($$""" "a": { "provider": "sqlite", "connectionString": "{{connectionString}}" } """);

        var result = await RunAsync(".", isConfiguration ? ["run", "-"] : ["run", "-", "--connection-string", connectionString]);

        Assert.Equal(new CliResult(0, string.Empty, string.Empty), result);
        Assert.Contains("open data source=a;password=\"x y\" 0", engine.Calls);
    }

    [Fact]
    public async Task MissingEnvironmentVariablesAreReported()
    {
        var result = await RunAsync(".", "run", "-", "--connection-string", "Data Source=${env:EXECUTE_SQL_TESTS_NONE_1};Password=${env:EXECUTE_SQL_TESTS_NONE_2}");

        AssertFailure(result, "The environment variable 'EXECUTE_SQL_TESTS_NONE_1' is not set.", "The environment variable 'EXECUTE_SQL_TESTS_NONE_2' is not set.");
    }

    [Fact]
    public async Task UnreadableFileIsReported()
    {
        directory.WriteBytes("query.sql", [0x82, 0xA0]);

        AssertFailure(await RunAsync(".", "run", "query.sql"), $"'{directory.Combine("query.sql")}' cannot be decoded. Use UTF-8, or UTF-16 with BOM.");
        AssertFailure(await RunAsync(".", "run", "none.sql"), $"Could not find file '{directory.Combine("none.sql")}'.");
        AssertFailure(await RunAsync(".", "run", "."), $"Access to the path '{directory.Path}' is denied.");
    }

    [Theory]
    [InlineData("none.sql", "Could not find file '{0}'.")]
    [InlineData("Sql", "Access to the path '{0}' is denied.")]
    public async Task UnreadableFileIsReportedInJson(string file, string message)
    {
        directory.Write("Sql/query.sql", "x;");

        var result = await RunAsync(".", "run", file, "--format", "ndjson");

        Assert.Equal((2, string.Empty), (result.ExitCode, result.Error));
        Assert.Equal(
            [new ErrorEvent(null, String.Format(CultureInfo.InvariantCulture, message, directory.Combine(file))), new EndEvent(ExecutionStatus.Error, 0)],
            RequestClient.ReadEvents(result.Output));
    }

    [Fact]
    public async Task UnreadableStandardInputIsReported()
    {
        var client = new CliClient { CurrentDirectory = directory.Path, Input = [0x82, 0xA0] };

        AssertFailure(await client.RunAsync(engine, "run", "-"), "'<stdin>' cannot be decoded. Use UTF-8, or UTF-16 with BOM.");
    }

    [Theory]
    [InlineData("table", " a |  b   \n---+------\n 1 | NULL\n(1 row)\n\n")]
    [InlineData("csv", "a,b\n1,\n")]
    [InlineData("tsv", "a\tb\n1\t\n")]
    [InlineData("json", "{\"server\":\"SQLite ")]
    [InlineData("ndjson", "{\"event\":\"start\",\"id\":1,")]
    public async Task OutputFollowsFormat(string format, string expected)
    {
        var result = await RunSqliteAsync("SELECT 1 AS a, NULL AS b;", "--format", format);

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.StartsWith(expected, result.Output.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllRowsAndValuesAreWritten()
    {
        var result = await RunSqliteAsync("WITH RECURSIVE n(a) AS (SELECT 1 UNION ALL SELECT a + 1 FROM n WHERE a < 1001) SELECT a FROM n; SELECT hex(zeroblob(40000)) AS b;", "--format", "csv");

        var lines = result.Output.Split(Environment.NewLine);
        Assert.Equal(["a", .. Enumerable.Range(1, 1001).Select(static x => x.ToString(CultureInfo.InvariantCulture)), string.Empty, "b", new string('0', 80000), string.Empty], lines);
    }

    [Theory]
    [InlineData("table", " a \n---\n 1\n 2\n(first 2 rows)\n\n b \n---\n 4\n(1 row)\n\n", "")]
    [InlineData("csv", "a\n1\n2\n\nb\n4\n", "(first 2 rows)\n")]
    [InlineData("tsv", "a\n1\n2\n\nb\n4\n", "(first 2 rows)\n")]
    public async Task RowsAreLimited(string format, string output, string error)
    {
        var result = await RunSqliteAsync("SELECT column1 AS a FROM (VALUES (1), (2), (3)); SELECT 4 AS b;", "--format", format, "--max-rows", "2");

        Assert.Equal(new CliResult(0, output, error), result with { Output = result.Output.ReplaceLineEndings("\n"), Error = result.Error.ReplaceLineEndings("\n") });
    }

    [Theory]
    [InlineData("estimated", "SELECT 1 AS a\n       operation       \n-----------------------\n SELECT\n └ SCAN (CONSTANT ROW)\n(estimated plan)\n\n")]
    [InlineData("actual", " a \n---\n 1\n(1 row)\n\nSELECT 1")]
    public async Task PlanIsWritten(string plan, string output)
    {
        var result = await RunSqliteAsync("SELECT 1 AS a;", "--plan", plan);

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.StartsWith(output, result.Output.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LimitsOfConfigurationAreNotUsed()
    {
        directory.Write(ConfigurationKeys.FileName, """{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=:memory:" } }, "maxRows": 1, "maxCellLength": 1 }""");
        var client = new CliClient { CurrentDirectory = directory.Path, Input = "SELECT column1 AS a FROM (VALUES ('bc'), ('de'));"u8.ToArray() };

        var result = await client.RunAsync(new SqliteEngine(), "run", "-", "--format", "csv");

        Assert.Equal(new CliResult(0, String.Join(Environment.NewLine, "a", "bc", "de", string.Empty), string.Empty), result);
    }

    [Theory]
    [InlineData(false, "<stdin>(2,1): error 1: near \"x\": syntax error\nwarning: 1 statement was not executed.\n", "")]
    [InlineData(true, "<stdin>(2,1): error 1: near \"x\": syntax error\n", "a\n1\n")]
    public async Task SqlErrorIsReported(bool continueOnError, string error, string output)
    {
        string[] options = continueOnError ? ["--format", "csv", "--continue-on-error"] : ["--format", "csv"];

        var result = await RunSqliteAsync(";\nx;\nSELECT 1 AS a;", options);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(error, result.Error.ReplaceLineEndings("\n"));
        Assert.Equal(output, result.Output.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task ErrorShowsPathAsSpecified()
    {
        directory.Write("Sql/query.sql", "x;");
        var client = new CliClient { CurrentDirectory = directory.Path };

        var result = await client.RunAsync(new SqliteEngine(), "run", "./Sql/query.sql", "--connection-string", "Data Source=:memory:");

        Assert.Equal(new CliResult(1, string.Empty, "./Sql/query.sql(1,1): error 1: near \"x\": syntax error" + Environment.NewLine), result);
    }

    [Fact]
    public async Task ConnectionErrorIsReported()
    {
        var result = await RunSqliteAsync("x;", "--connection-string", "Data Source=/none/a.db", "--format", "table");

        Assert.Equal((2, string.Empty), (result.ExitCode, result.Output));
        Assert.StartsWith("error 14: Cannot open '", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("table", "Canceled.", "")]
    [InlineData("csv", "Canceled.", "")]
    [InlineData("tsv", "Canceled.", "")]
    [InlineData("json", "", """{"results":[],"affected":[],"messages":[],"plans":[],"errors":[],"status":"canceled","elapsedMs":""")]
    [InlineData("ndjson", "", """{"event":"end","status":"canceled","elapsedMs":""")]
    public async Task CancelIsReported(string format, string error, string output)
    {
        using var source = new CancellationTokenSource();
        var canceled = CreateCanceledEngine(source);
        var client = new CliClient { Input = "x;"u8.ToArray(), CancellationToken = source.Token };

        var result = await client.RunAsync(canceled, "run", "-", "--connection-string", "Data Source=a", "--format", format);

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(error, result.Error.TrimEnd());
        Assert.StartsWith(output, result.Output, StringComparison.Ordinal);
        Assert.Equal(output.Length == 0, result.Output.Length == 0);
        Assert.Equal(["open Data Source=a 0"], canceled.Calls);
    }

    private static FakeEngine CreateCanceledEngine(CancellationTokenSource source) => new() { Opening = _ => source.CancelAsync() };

    [Fact]
    public async Task CancelWhileReadingInputWritesNothing()
    {
        using var source = new CancellationTokenSource(100);
        var client = new CliClient { OpenInput = static () => new UnresponsiveStream(), CancellationToken = source.Token };

        var result = await client.RunAsync(engine, "run", "-", "--connection-string", "Data Source=a", "--format", "json");

        Assert.Equal(new CliResult(130, string.Empty, string.Empty), result);
        Assert.Empty(engine.Calls);
    }

    [Fact]
    public async Task CancelInTerminalWritesNothing()
    {
        var input = new RequestInput();
        await input.WriteAsync("x;\n");
        input.Close(new OperationCanceledException());
        var client = new CliClient { OpenInput = input.Open };

        var result = await client.RunAsync(engine, "run", "-", "--connection-string", "Data Source=a", "--format", "json");

        Assert.Equal(new CliResult(130, string.Empty, string.Empty), result);
        Assert.Empty(engine.Calls);
    }

    [Theory]
    [InlineData("table", 1)]
    [InlineData("csv", 1)]
    [InlineData("json", 2)]
    [InlineData("ndjson", 2)]
    public async Task FailureOfOutputIsReported(string format, int exitCode)
    {
        var client = new CliClient { Input = "SELECT 1 AS a;"u8.ToArray(), CreateOutput = static () => new FailingStream() };

        var result = await client.RunAsync(new SqliteEngine(), "run", "-", "--connection-string", "Data Source=:memory:", "--format", format);

        Assert.Equal(exitCode, result.ExitCode);
        Assert.EndsWith($"error: The disk is full.{Environment.NewLine}", result.Error, StringComparison.Ordinal);
    }

    private void WriteConfiguration(string connections, string rest = "")
    {
        directory.Write(ConfigurationKeys.FileName, $$"""{ "connections": { {{connections}} }{{rest}} }""");
    }

    private Task<CliResult> RunAsync(string currentDirectory, params string[] args)
    {
        var client = new CliClient
        {
            CurrentDirectory = Path.GetFullPath(currentDirectory, directory.Path),
            Input = "x;"u8.ToArray(),
            ChangeDirectory = x => engine.Calls.Add($"move {x}")
        };
        return client.RunAsync(engine, args);
    }

    private static Task<CliResult> RunSqliteAsync(string sql, params string[] options)
    {
        string[] connection = options.Contains("--connection-string") ? [] : ["--connection-string", "Data Source=:memory:"];
        return new CliClient { Input = Encoding.UTF8.GetBytes(sql) }.RunAsync(new SqliteEngine(), ["run", "-", .. connection, .. options]);
    }

    private void AssertFailure(CliResult result, params string[] messages)
    {
        Assert.Equal(new CliResult(2, string.Empty, String.Concat(messages.Select(static x => $"error: {x}{Environment.NewLine}"))), result);
        Assert.Empty(engine.Calls);
    }

    private sealed class FailingStream : MemoryStream
    {
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("The disk is full.");

        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The disk is full.");
    }
}
