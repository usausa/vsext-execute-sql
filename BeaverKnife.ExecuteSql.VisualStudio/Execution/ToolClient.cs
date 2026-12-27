namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.Diagnostics;
using System.Text;
using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class ToolClient
{
    private const int MaxErrorLines = 20;

    private static readonly UTF8Encoding Encoding = new(false);

    private readonly string path;

    private readonly Action<ExecutionEvent> receive;

    private readonly Func<ConfirmEvent, Task<bool>> confirm;

    public ToolClient(string path, Action<ExecutionEvent> receive, Func<ConfirmEvent, Task<bool>> confirm)
    {
        this.path = path;
        this.receive = receive;
        this.confirm = confirm;
    }

    public async Task<ToolOutcome> RunAsync(ExecuteRequest request)
    {
        using var process = new Process();
        process.StartInfo = CreateStartInfo(path);
        process.Start();
        var error = ReadErrorAsync(process.StandardError);
        await SendAsync(process.StandardInput, RequestWriter.WriteRequest(request)).ConfigureAwait(false);
        await ReadEventsAsync(process).ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        return new ToolOutcome(process.ExitCode, await error.ConfigureAwait(false));
    }

    internal static ProcessStartInfo CreateStartInfo(string path)
    {
        var info = new ProcessStartInfo
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Encoding,
            StandardOutputEncoding = Encoding,
            StandardErrorEncoding = Encoding
        };
        if (Path.GetExtension(path).Equals(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            info.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            info.Arguments = $"/d /s /c \"\"{path}\" request\"";
        }
        else
        {
            info.FileName = path;
            info.Arguments = "request";
        }

        return info;
    }

    private static async Task<string> ReadErrorAsync(StreamReader reader)
    {
        var lines = new Queue<string>();
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (lines.Count == MaxErrorLines)
            {
                lines.Dequeue();
            }

            lines.Enqueue(line);
        }

        return String.Join(Environment.NewLine, lines);
    }

    private static async Task SendAsync(StreamWriter writer, string line)
    {
        try
        {
            await writer.WriteLineAsync(line).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
    }

    private async Task ReadEventsAsync(Process process)
    {
        while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (ReadEvent(line) is not { } value)
            {
                continue;
            }

            if (value is ConfirmEvent confirmation)
            {
                var answer = new ConfirmAnswer(confirmation.Id, await confirm(confirmation).ConfigureAwait(false));
                await SendAsync(process.StandardInput, RequestWriter.WriteAnswer(answer)).ConfigureAwait(false);
                continue;
            }

            receive(value);
        }
    }

    private static ExecutionEvent? ReadEvent(string line)
    {
        try
        {
            return EventReader.Read(line);
        }
        catch (JsonException)
        {
            return new MessageEvent(MessageSeverity.Warning, line);
        }
    }
}
