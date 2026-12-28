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

    private readonly Func<ConfirmEvent, CancellationToken, Task<bool>> confirm;

    public ToolClient(string path, Action<ExecutionEvent> receive, Func<ConfirmEvent, CancellationToken, Task<bool>> confirm)
    {
        this.path = path;
        this.receive = receive;
        this.confirm = confirm;
    }

    internal TimeSpan StopTimeout { get; init; } = TimeSpan.FromSeconds(3);

    public async Task<ToolOutcome> RunAsync(ExecuteRequest request, CancellationToken cancellationToken)
    {
        using var process = new Process();
        process.StartInfo = CreateStartInfo(path);
        process.Start();
        using var limit = new CancellationTokenSource();
        var termination = limit.Token.Register(process.Terminate);
        await using (termination.ConfigureAwait(false))
        {
            return await ExecuteAsync(process, request, limit, cancellationToken).ConfigureAwait(false);
        }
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

    private async Task<ToolOutcome> ExecuteAsync(Process process, ExecuteRequest request, CancellationTokenSource limit, CancellationToken cancellationToken)
    {
        var registration = cancellationToken.Register(() => limit.CancelAfter(StopTimeout));
        await using (registration.ConfigureAwait(false))
        {
            var outcome = await ExecuteAsync(process, request, cancellationToken).ConfigureAwait(false);
            return outcome with { IsTerminated = limit.IsCancellationRequested };
        }
    }

    private async Task<ToolOutcome> ExecuteAsync(Process process, ExecuteRequest request, CancellationToken cancellationToken)
    {
        var error = ReadErrorAsync(process.StandardError);
        await SendAsync(process.StandardInput, RequestWriter.WriteRequest(request)).ConfigureAwait(false);
        while (await ReceiveAsync(process, cancellationToken).ConfigureAwait(false) is { } confirmation)
        {
            await AnswerAsync(process.StandardInput, confirmation, cancellationToken).ConfigureAwait(false);
        }

        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        return new ToolOutcome(process.ExitCode, await error.ConfigureAwait(false));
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

    private async Task<ConfirmEvent?> ReceiveAsync(Process process, CancellationToken cancellationToken)
    {
        var registration = cancellationToken.Register(() => Close(process.StandardInput));
        await using (registration.ConfigureAwait(false))
        {
            while (await process.StandardOutput.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
            {
                var value = ReadEvent(line);
                if (value is ConfirmEvent confirmation)
                {
                    return confirmation;
                }

                if (value is not null)
                {
                    receive(value);
                }
            }
        }

        return null;
    }

    private static void Close(StreamWriter writer)
    {
        try
        {
            writer.Close();
        }
        catch (IOException)
        {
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

    private async Task AnswerAsync(StreamWriter writer, ConfirmEvent confirmation, CancellationToken cancellationToken)
    {
        try
        {
            var answer = new ConfirmAnswer(confirmation.Id, await confirm(confirmation, cancellationToken).ConfigureAwait(false));
            cancellationToken.ThrowIfCancellationRequested();
            await SendAsync(writer, RequestWriter.WriteAnswer(answer)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }
}
