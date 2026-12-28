namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.ComponentModel;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal static class SelectionSaver
{
    private const int NotIgnoredExitCode = 1;

    public static (ConfigurationError? Error, bool IsCreated) Save(string directory, string name)
    {
        var isNew = !File.Exists(Path.Combine(directory, ConfigurationKeys.UserFileName));
        var error = SelectionWriter.Write(directory, name);
        return (error, isNew && (error is null));
    }

    public static async Task<string?> FindWarningAsync(string directory)
    {
        try
        {
            var (exitCode, _) = await ProcessRunner.RunAsync("git", ["check-ignore", "-q", "--", ConfigurationKeys.UserFileName], directory, CancellationToken.None).ConfigureAwait(false);
            return exitCode == NotIgnoredExitCode ? $"'{ConfigurationKeys.UserFileName}' is not ignored by git. Add '*.user' to '.gitignore'." : null;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }
}
