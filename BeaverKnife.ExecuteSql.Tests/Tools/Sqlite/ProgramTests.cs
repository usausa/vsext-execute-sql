namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Diagnostics;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ProgramTests
{
    [Fact]
    public async Task RequestIsExecutedInOtherProcess()
    {
        using var directory = new TempDirectory();
        var request = RequestClient.CreateRequest("SELECT '日本😀' AS \"列\";", "Data Source=データ.db;Mode=ReadWriteCreate", directory.Path);
        var startInfo = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "BeaverKnife.ExecuteSql.Tools.Sqlite.dll"), "request"])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo)!;
        await process.StandardInput.WriteAsync(RequestWriter.WriteRequest(request) + "\n");
        await process.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, process.ExitCode);
        Assert.Equal(
            [
                """{"event":"resultSet","index":0,"columns":[{"name":"列","type":"TEXT","kind":"text"}]}""",
                """{"event":"rows","index":0,"rows":[["日本\uD83D\uDE00"]]}""",
                """{"event":"resultSetEnd","index":0,"rows":1,"total":1}"""
            ],
            new RequestResult(process.ExitCode, RequestClient.ReadEvents(output)).Body);
        Assert.True(File.Exists(directory.Combine("データ.db")));
    }
}
