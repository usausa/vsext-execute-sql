namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;
using System.Threading.Channels;

internal sealed class InputLineReader
{
    private readonly Channel<string> lines = Channel.CreateUnbounded<string>();

    public InputLineReader(Stream stream)
    {
        Completion = ReadLinesAsync(stream);
    }

    public Task Completion { get; }

    private async Task ReadLinesAsync(Stream stream)
    {
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                lines.Writer.TryWrite(line);
            }
        }
        finally
        {
            lines.Writer.Complete();
        }
    }

    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        if (await lines.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false) && lines.Reader.TryRead(out var line))
        {
            return line;
        }

        await Completion.ConfigureAwait(false);
        return null;
    }
}
