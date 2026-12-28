namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class ToolInstallerTests : IDisposable
{
    private const string RequiredText = "The .NET SDK 10 or later is required to install the tool.";

    private readonly TempDirectory directory = new();

    private readonly CancellationTokenSource source = new();

    public void Dispose()
    {
        source.Dispose();
        directory.Dispose();
    }

    [Theory]
    [InlineData("10.0.100")]
    [InlineData("11.0.100-preview.1.25120.13")]
    public async Task ToolIsInstalled(string version)
    {
        var error = await RunAsync(version, """
            echo %*> "%~dp0arguments.txt"
            exit /b 0
            """);

        Assert.Null(error);
        Assert.Equal(@"tool install BeaverKnife.ExecuteSql.Tool.Sqlite --tool-path ""C:\My Tools""", (await File.ReadAllTextAsync(Path.Combine(directory.Path, "arguments.txt"), TestContext.Current.CancellationToken)).Trim());
    }

    [Fact]
    public async Task OutputIsShownOnFailure()
    {
        directory.Write("output.txt", "見つかりません\r\n");

        var error = await RunAsync("10.0.100", """
            type "%~dp0output.txt"
            echo detail>&2
            exit /b 3
            """);

        Assert.Equal(
            """
            'dotnet tool install BeaverKnife.ExecuteSql.Tool.Sqlite --tool-path "C:\My Tools"' failed with exit code 3.
            見つかりません
            detail
            """,
            error);
    }

    [Theory]
    [InlineData("6.0.428")]
    [InlineData("9.0.300")]
    [InlineData("text")]
    public async Task UnsupportedSdkIsShown(string version)
    {
        Assert.Equal($"{RequiredText} The current version is '{version}'.", await RunAsync(version, "exit /b 0"));
    }

    [Fact]
    public async Task MissingSdkIsShown()
    {
        var path = directory.Write("dotnet.cmd", "@echo A compatible .NET SDK was not found.& exit /b 155\r\n");

        Assert.Equal($"{RequiredText}{Environment.NewLine}'dotnet --version' failed with exit code 155.{Environment.NewLine}A compatible .NET SDK was not found.", await RunAsync(path));
    }

    [Fact]
    public async Task MissingDotnetIsShown()
    {
        Assert.StartsWith($"{RequiredText} 'dotnet' was not found.", await RunAsync(Path.Combine(directory.Path, "dotnet.exe")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallationIsCanceled()
    {
        source.CancelAfter(TimeSpan.FromSeconds(0.5));
        var stopwatch = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync("10.0.100", "ping -n 21 127.0.0.1 > nul"));

        Assert.InRange(stopwatch.Elapsed.TotalSeconds, 0, 15);
    }

    private Task<string?> RunAsync(string version, string script) =>
        RunAsync(directory.Write("dotnet.cmd", $"@echo off\r\nif \"%1\"==\"--version\" (\r\necho {version}\r\nexit /b 0\r\n)\r\n{script}\r\n"));

    private Task<string?> RunAsync(string path) =>
        new ToolInstaller(path).RunAsync(new ToolSetup(DatabaseProvider.Sqlite, @"C:\My Tools", false), source.Token);
}
