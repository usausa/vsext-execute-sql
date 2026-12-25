namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.IO.Pipelines;
using System.Text;

internal static class ConsoleStreams
{
    private const char EndOfInput = (char)0x1A;

    static ConsoleStreams()
    {
        if (OperatingSystem.IsWindows())
        {
            Console.InputEncoding = Encoding.Unicode;
            Console.OutputEncoding = Encoding.Unicode;
        }
    }

    public static Stream OpenInput() =>
        Console.IsInputRedirected || !OperatingSystem.IsWindows() ? Console.OpenStandardInput() : OpenTerminal();

    private static Stream OpenTerminal()
    {
        var pipe = new Pipe();
        _ = Task.Run(() => ReadLinesAsync(pipe.Writer));
        return pipe.Reader.AsStream();
    }

    private static async Task ReadLinesAsync(PipeWriter writer)
    {
        while (Console.ReadLine() is { } line)
        {
            if (line.StartsWith(EndOfInput))
            {
                await writer.CompleteAsync().ConfigureAwait(false);
                return;
            }

            await writer.WriteAsync(Encoding.UTF8.GetBytes(line + Environment.NewLine)).ConfigureAwait(false);
        }

        await writer.CompleteAsync(new OperationCanceledException()).ConfigureAwait(false);
    }

    public static Stream OpenOutput() => Transcode(Console.OpenStandardOutput(), Console.IsOutputRedirected);

    public static Stream OpenError() => Transcode(Console.OpenStandardError(), Console.IsErrorRedirected);

    private static Stream Transcode(Stream stream, bool isRedirected) =>
        isRedirected ? stream : Encoding.CreateTranscodingStream(stream, Console.OutputEncoding, Encoding.UTF8);
}
