namespace BeaverKnife.ExecuteSql.Tools.MySql;

using MySqlConnector;

internal static class ConnectionExtensions
{
    public static async Task SetReadOnlyAsync(this MySqlConnection connection, bool value)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET transaction_read_only = @value";
        command.Parameters.AddWithValue("@value", value);
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public static async Task SetRowLimitAsync(this MySqlConnection connection, long count)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET sql_select_limit = @count";
        command.Parameters.AddWithValue("@count", count);
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public static async Task SetJsonVersionAsync(this MySqlConnection connection, int version)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET explain_json_format_version = @version";
        command.Parameters.AddWithValue("@version", version);
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public static async Task RollbackAsync(this MySqlConnection connection)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "ROLLBACK";
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public static async Task ResetCharacterSetAsync(this MySqlConnection connection)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET character_set_client = utf8mb4, character_set_results = utf8mb4";
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
