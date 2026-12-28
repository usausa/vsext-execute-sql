namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Data;

using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;

internal sealed class SqlServerSession : IDatabaseSession
{
    private readonly SqlConnection connection;

    private readonly int commandTimeout;

    public SqlServerSession(SqlConnection connection, int commandTimeout)
    {
        this.connection = connection;
        this.commandTimeout = commandTimeout;
    }

    public string Server => $"SQL Server {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandTimeout = commandTimeout;
#pragma warning disable CA2100
        command.CommandText = unit.Text;
#pragma warning restore CA2100
        using var observer = new BatchObserver(connection, command, unit, writer);
        try
        {
            var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await using var readerScope = reader.ConfigureAwait(false);
            do
            {
                if (reader.FieldCount > 0)
                {
                    observer.StartResult(reader);
                    var schema = await reader.GetColumnSchemaAsync(cancellationToken).ConfigureAwait(false);
                    var columns = schema.Select(ColumnReader.Create).ToArray();
                    await writer.WriteResultAsync(reader, columns.Select(static x => x.Column).ToArray(), (ordinal, maxLength) => columns[ordinal].Read(reader, ordinal, maxLength), cancellationToken).ConfigureAwait(false);
                }
            }
            while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (SqlException ex) when (!cancellationToken.IsCancellationRequested)
        {
            observer.Write(ex.Errors);
        }
    }

    public async Task<bool> RollbackAsync()
    {
        if (connection.State != ConnectionState.Open)
        {
            return false;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SELECT @@TRANCOUNT; IF @@TRANCOUNT > 0 ROLLBACK;";
        return await command.ExecuteScalarAsync(CancellationToken.None).ConfigureAwait(false) is > 0;
    }
}
