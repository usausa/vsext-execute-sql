namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Buffers;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class NdjsonOutput : IExecutionOutput
{
    private readonly ArrayBufferWriter<byte> buffer = new();

    private readonly Stream stream;

    public NdjsonOutput(Stream stream)
    {
        this.stream = stream;
    }

    public bool CanRestart => true;

    public void Dispose()
    {
        stream.Dispose();
    }

    public void Write(ExecutionEvent value)
    {
        buffer.ResetWrittenCount();
        EventWriter.Write(buffer, value);
        stream.Write(buffer.WrittenSpan);
        stream.Flush();
    }
}
