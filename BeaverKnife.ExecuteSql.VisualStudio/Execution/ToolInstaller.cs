namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.ComponentModel;
using System.Globalization;

internal sealed class ToolInstaller
{
    private const int MinSdkVersion = 10;

    private readonly string dotnetPath;

    public ToolInstaller(string dotnetPath = "dotnet")
    {
        this.dotnetPath = dotnetPath;
    }

    public async Task<string?> RunAsync(ToolSetup setup, CancellationToken cancellationToken)
    {
        if (await FindSdkErrorAsync(cancellationToken).ConfigureAwait(false) is { } error)
        {
            return error;
        }

        var (exitCode, output) = await ExecuteAsync(setup.Arguments, cancellationToken).ConfigureAwait(false);
        return exitCode == 0 ? null : FormatFailure(setup.CommandLine, exitCode, output);
    }

    private async Task<string?> FindSdkErrorAsync(CancellationToken cancellationToken)
    {
        var required = String.Create(CultureInfo.InvariantCulture, $"The .NET SDK {MinSdkVersion} or later is required to install the tool.");
        try
        {
            var (exitCode, output) = await ExecuteAsync(["--version"], cancellationToken).ConfigureAwait(false);
            if (exitCode != 0)
            {
                return $"{required}{Environment.NewLine}{FormatFailure("dotnet --version", exitCode, output)}";
            }

            return IsSupported(output) ? null : $"{required} The current version is '{output}'.";
        }
        catch (Win32Exception)
        {
            return $"{required} 'dotnet' was not found. If it was installed after Visual Studio started, restart Visual Studio.";
        }
    }

    private static bool IsSupported(string version) =>
        Int32.TryParse(version.Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) && (major >= MinSdkVersion);

    private static string FormatFailure(string commandLine, int exitCode, string output) =>
        String.Create(CultureInfo.InvariantCulture, $"'{commandLine}' failed with exit code {exitCode}.{Environment.NewLine}{output}").TrimEnd();

    private Task<(int ExitCode, string Output)> ExecuteAsync(IEnumerable<string> arguments, CancellationToken cancellationToken) =>
        ProcessRunner.RunAsync(dotnetPath, arguments, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), cancellationToken);
}
