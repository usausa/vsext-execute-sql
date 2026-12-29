namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Npgsql;

internal sealed class PostgresRelay : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    private readonly CancellationTokenSource cancellation = new();

    private readonly NpgsqlConnectionStringBuilder server = new(PostgresClient.ConnectionString);

    private readonly Func<string, string?> refuse;

    private readonly Task task;

    public PostgresRelay(Func<string, string?> refuse)
    {
        this.refuse = refuse;
        listener.Start();
        task = AcceptAsync();
    }

    public string Options => $";Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};SSL Mode=Disable;GSS Encryption Mode=Disable";

    public int Connections { get; private set; }

    public async ValueTask DisposeAsync()
    {
        await cancellation.CancelAsync().ConfigureAwait(true);
        await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        listener.Dispose();
        cancellation.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!cancellation.IsCancellationRequested)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellation.Token).ConfigureAwait(true);
            Connections++;
            await RelayAsync(client.GetStream()).ConfigureAwait(true);
        }
    }

    private async Task RelayAsync(NetworkStream client)
    {
        var length = new byte[4];
        await client.ReadExactlyAsync(length, cancellation.Token).ConfigureAwait(true);
        var body = new byte[BinaryPrimitives.ReadInt32BigEndian(length) - length.Length];
        await client.ReadExactlyAsync(body, cancellation.Token).ConfigureAwait(true);
        if (refuse(Encoding.UTF8.GetString(body)) is { } code)
        {
            await client.WriteAsync(CreateError(code), cancellation.Token).ConfigureAwait(true);
            return;
        }

        using var target = new TcpClient();
        await target.ConnectAsync(server.Host!, server.Port, cancellation.Token).ConfigureAwait(true);
        var stream = target.GetStream();
        await stream.WriteAsync((byte[])[.. length, .. body], cancellation.Token).ConfigureAwait(true);
        await Task.WhenAny(client.CopyToAsync(stream, cancellation.Token), stream.CopyToAsync(client, cancellation.Token)).ConfigureAwait(true);
    }

    private static byte[] CreateError(string code)
    {
        var fields = Encoding.UTF8.GetBytes($"SFATAL\0VFATAL\0C{code}\0Mrefused\0\0");
        var packet = new byte[fields.Length + 5];
        packet[0] = (byte)'E';
        BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(1), fields.Length + 4);
        fields.CopyTo(packet, 5);
        return packet;
    }
}
