namespace BeaverKnife.ExecuteSql.Tools;

using System.Text;

internal sealed class NotifyingStream(Action<string> written) : MemoryStream
{
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        base.Write(buffer);
        written(Encoding.UTF8.GetString(buffer));
    }
}
