namespace BeaverKnife.ExecuteSql.Tools;

internal sealed class UnresponsiveStream : MemoryStream
{
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None).ConfigureAwait(true);
        return 0;
    }
}
