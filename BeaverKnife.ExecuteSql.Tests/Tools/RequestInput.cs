namespace BeaverKnife.ExecuteSql.Tools;

using System.IO.Pipelines;
using System.Text;

internal sealed class RequestInput
{
    private readonly Pipe pipe = new(new PipeOptions(pauseWriterThreshold: 0));

    public Stream Open() => pipe.Reader.AsStream();

    public async Task WriteAsync(string text)
    {
        await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(text)).ConfigureAwait(true);
    }

    public void Close(Exception? exception = null)
    {
        pipe.Writer.Complete(exception);
    }
}
