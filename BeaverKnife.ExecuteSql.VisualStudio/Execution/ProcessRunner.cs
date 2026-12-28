namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.Diagnostics;
using System.Text;

internal static class ProcessRunner
{
    public static async Task<(int ExitCode, string Output)> RunAsync(string path, IEnumerable<string> arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(path, arguments)
        {
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        process.Start();
        var registration = cancellationToken.Register(process.Terminate);
        await using (registration.ConfigureAwait(false))
        {
            var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
            var text = $"{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}".Trim();
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return (process.ExitCode, text);
        }
    }
}
