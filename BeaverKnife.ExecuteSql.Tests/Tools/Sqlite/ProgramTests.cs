namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Diagnostics;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ProgramTests : IDisposable
{
    private readonly TempDirectory directory = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task RequestIsExecutedInOtherProcess()
    {
        var request = RequestClient.CreateRequest("SELECT '日本😀' AS \"列\";", "Data Source=データ.db;Mode=ReadWriteCreate", directory.Path);

        var result = await RunAsync(RequestWriter.WriteRequest(request) + "\n", "request");

        Assert.Equal((0, string.Empty), (result.ExitCode, result.Error));
        Assert.Equal(
            [
                """{"event":"resultSet","index":0,"columns":[{"name":"列","type":"TEXT","kind":"text"}]}""",
                """{"event":"rows","index":0,"rows":[["日本\uD83D\uDE00"]]}""",
                """{"event":"resultSetEnd","index":0,"rows":1,"total":1}"""
            ],
            new RequestResult(result.ExitCode, RequestClient.ReadEvents(result.Output)).Body);
        Assert.True(File.Exists(directory.Combine("データ.db")));
    }

    [Fact]
    public async Task FileIsExecutedInOtherProcess()
    {
        directory.Write(ConfigurationKeys.FileName, """{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=データ.db;Mode=ReadWriteCreate" } } }""");
        directory.Write("Sql/照会.sql", "SELECT '日本😀' AS \"列\";\nSELECT * FROM 表;");

        var result = await RunAsync(string.Empty, "run", "Sql/照会.sql", "--format", "csv");

        Assert.Equal(new CliResult(1, $"列{Environment.NewLine}日本😀{Environment.NewLine}", $"Sql/照会.sql(2,1): error 1: no such table: 表{Environment.NewLine}"), result);
        Assert.True(File.Exists(directory.Combine("データ.db")));
    }

    [Fact]
    public async Task ClosedInputCancelsOtherProcess()
    {
        var request = RequestClient.CreateRequest("WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 100000000) SELECT count(*) FROM n;", baseDirectory: directory.Path);
        using var process = Start("request");
        await process.StandardInput.WriteAsync(RequestWriter.WriteRequest(request) + "\n");
        await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);

        var start = await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken);
        process.StandardInput.Close();
        var end = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.IsType<StartEvent>(EventReader.Read(start!));
        Assert.Equal(ExecutionStatus.Canceled, Assert.IsType<EndEvent>(Assert.Single(RequestClient.ReadEvents(end))).Status);
        Assert.Equal(130, process.ExitCode);
    }

    private async Task<CliResult> RunAsync(string input, params string[] args)
    {
        using var process = Start(args);
        await process.StandardInput.WriteAsync(input).ConfigureAwait(true);
        await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var texts = await Task.WhenAll(ReadAsync(process.StandardOutput), ReadAsync(process.StandardError)).ConfigureAwait(true);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        return new CliResult(process.ExitCode, texts[0], texts[1]);
    }

    private Process Start(params string[] args)
    {
        var startInfo = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "BeaverKnife.ExecuteSql.Tools.Sqlite.dll"), .. args])
        {
            WorkingDirectory = directory.Path,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            CreateNoWindow = true
        };

        return Process.Start(startInfo)!;
    }

    private static async Task<string> ReadAsync(StreamReader reader)
    {
        using var stream = new MemoryStream();
        await reader.BaseStream.CopyToAsync(stream, TestContext.Current.CancellationToken).ConfigureAwait(true);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
